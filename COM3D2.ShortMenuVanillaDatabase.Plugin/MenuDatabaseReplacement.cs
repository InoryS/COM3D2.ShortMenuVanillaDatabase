using BepInEx;
using CM3D2.Toolkit.Guest4168Branch.Arc;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Threading.Tasks;

namespace ShortMenuVanillaDatabase
{
	public class MenuDatabaseReplacement
	{
		public List<CacheFile.MenuStub> MenusList => _cache.MenusList;
		public bool Done { get; private set; }
		private bool _started;
		private readonly Dictionary<string, int> _mounts;

		public MenuDatabaseReplacement() : this(new Dictionary<string, int>()) { }

		internal MenuDatabaseReplacement(Dictionary<string, int> mounts)
		{
			_mounts = new Dictionary<string, int>(mounts, StringComparer.OrdinalIgnoreCase);
		}

		private CacheFile _cache = new CacheFile();
		private readonly string _cachePath = Path.Combine(Paths.CachePath, "ShortMenuVanillaDatabase.arcs.v4.bin");

		public IEnumerator StartLoading()
		{
			if (_started) yield break;
			_started = true;
			var watch = Stopwatch.StartNew();
			var linked = GameUty.IsEnabledCompatibilityMode ? GameMain.Instance.CMSystem.CM3D2Path : null;
			var worker = Task.Factory.StartNew(() => Load(linked, watch));
			while (!worker.IsCompleted) yield return null;
			if (worker.IsFaulted || worker.IsCanceled)
			{
				ShortMenuVanillaDatabase.PLogger.LogError($"Database load failed, starting game analysis: {worker.Exception}");
				ShortMenuVanillaDatabase.UseGameDatabase(this);
				yield break;
			}
			_cache = worker.Result;
			Done = true;
			ShortMenuVanillaDatabase.PLogger.LogInfo($"Database ready: {MenusList.Count} menus, main thread resumed at {watch.ElapsedMilliseconds} ms");
		}

		private CacheFile Load(string linked, Stopwatch watch)
		{
			var files = GetAllArcsToLoad(linked);
			var scanned = watch.ElapsedMilliseconds;
			var cache = ReadCache(out var writeRequired);
			var read = watch.ElapsedMilliseconds;
			var removed = cache.Archives.Keys.Where(path => !files.ContainsKey(path)).ToArray();
			foreach (var path in removed) cache.Archives.Remove(path);
			var updated = 0;
			foreach (var pair in files)
			{
				var info = pair.Value;
				if (cache.Archives.TryGetValue(pair.Key, out var arc)
					&& arc.Modified == info.LastWriteTimeUtc && arc.Length == info.Length) continue;
				cache.Archives[pair.Key] = ReadArchive(info);
				updated++;
			}
			var parsed = watch.ElapsedMilliseconds;
			cache.ResolveMenus(new ArcCompare(_mounts));
			ShortMenuVanillaDatabase.PLogger.LogInfo($"ARC scan={scanned} ms ({files.Count} paths, {_mounts.Count} mount records), cache read={read - scanned} ms, reload={parsed - read} ms ({updated} updated, {removed.Length} removed), index={watch.ElapsedMilliseconds - parsed} ms");
			if (writeRequired || updated != 0 || removed.Length != 0) SaveCache(cache);
			ShortMenuVanillaDatabase.PLogger.LogInfo($"Database worker finished at {watch.ElapsedMilliseconds} ms");
			return cache;
		}

		private CacheFile ReadCache(out bool writeRequired)
		{
			writeRequired = true;
			try
			{
				if (File.Exists(_cachePath))
				{
					var cache = ArchiveCache.Read(_cachePath);
					writeRequired = false;
					return cache;
				}
				var legacy = Path.Combine(Paths.CachePath, "ShortMenuVanillaDatabase.arcs.v3.json");
				return File.Exists(legacy) ? ImportJson(legacy) : new CacheFile();
			}
			catch (Exception error)
			{
				ShortMenuVanillaDatabase.PLogger.LogWarning($"Rebuilding unreadable ARC cache: {error.Message}");
				return new CacheFile();
			}
		}

		private static CacheFile ImportJson(string path)
		{
			var serializer = new JsonSerializer { CheckAdditionalContent = true };
			serializer.Converters.Add(new Newtonsoft.Json.Converters.StringEnumConverter { AllowIntegerValues = false });
			using (var reader = File.OpenText(path))
			using (var json = new JsonTextReader(reader))
			{
				var cache = serializer.Deserialize<CacheFile>(json);
				if (cache == null || cache.Archives.Values.Any(arc => arc == null || arc.Menus.Exists(menu => string.IsNullOrEmpty(menu?.FileName))))
					throw new InvalidDataException("Invalid archive or menu entry");
				return cache;
			}
		}

		private void SaveCache(CacheFile cache)
		{
			var timer = Stopwatch.StartNew();
			var temporary = _cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				ArchiveCache.Write(temporary, cache);
				var serialized = timer.ElapsedMilliseconds;
				if (File.Exists(_cachePath)) File.Replace(temporary, _cachePath, null);
				else File.Move(temporary, _cachePath);
				ShortMenuVanillaDatabase.PLogger.LogInfo($"ARC cache write={serialized} ms, publish={timer.ElapsedMilliseconds - serialized} ms");
			}
			catch (Exception error)
			{
				ShortMenuVanillaDatabase.PLogger.LogWarning($"ARC cache write failed: {error.Message}");
				try { File.Delete(temporary); }
				catch (Exception cleanup) { ShortMenuVanillaDatabase.PLogger.LogWarning(cleanup.Message); }
			}
		}

		private static CacheFile.Archive ReadArchive(FileInfo info)
		{
			var archive = new CacheFile.Archive { Modified = info.LastWriteTimeUtc, Length = info.Length };
			// MultiArcLoader merges duplicates before exposing the files. Keep each ARC separate
			// so a removed override can reveal a previously hidden menu on the next launch.
			var filesystem = new ArcFileSystem();
			try
			{
				if (!filesystem.LoadArc(info.FullName))
				{
					// Pending WARP patches have no standalone menu tree. The game converts them
					// to WARC when mounted. A changed stamp or size will re-index that archive.
					using (var reader = new BinaryReader(info.OpenRead()))
					{
						if (reader.ReadUInt32() != 0x70726177) throw new InvalidDataException("Could not load " + info.FullName);
					}
				}
				foreach (var file in filesystem.Files.Values)
				{
					var name = file.Name;
					if (!name.EndsWith(".menu", StringComparison.OrdinalIgnoreCase)
						|| name.IndexOf("_mekure_", StringComparison.OrdinalIgnoreCase) >= 0
						|| name.IndexOf("_zurashi_", StringComparison.OrdinalIgnoreCase) >= 0) continue;
					var data = file.Pointer.Decompress();
					try
					{
						if (ReadInternalMenuFile(name, data.Data, out var menu)) archive.Menus.Add(menu);
						else ShortMenuVanillaDatabase.PLogger.LogWarning($"Skipping invalid menu {name} in {info.Name}");
					}
					finally { if (!ReferenceEquals(data, file.Pointer)) data.Dispose(); }
				}
			}
			finally
			{
				foreach (var file in filesystem.Files.Values) file.Pointer?.Dispose();
			}
			info.Refresh();
			if (archive.Modified != info.LastWriteTimeUtc || archive.Length != info.Length)
				throw new IOException("Archive changed during indexing: " + info.FullName);
			return archive;
		}

		private Dictionary<string, FileInfo> GetAllArcsToLoad(string linked)
		{
			var result = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
			// Visit the highest priority mount first so a linked GameData_20 keeps its logical path.
			var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			var roots = new List<string> { Path.Combine(Paths.GameRootPath, "GameData"), Path.Combine(Paths.GameRootPath, "GameData_20") };
			if (!string.IsNullOrEmpty(linked)) roots.Add(Path.Combine(linked, "GameData"));
			foreach (var root in roots)
			{
				if (!Directory.Exists(root)) continue;
				var physical = PhysicalRoot(root);
				if (seen.TryGetValue(physical, out var preferred))
				{
					// A physical directory may be mounted via both linked roots at different times.
					foreach (var file in result.Values)
					{
						if (!string.Equals(file.DirectoryName, preferred, StringComparison.OrdinalIgnoreCase)) continue;
						if (_mounts.TryGetValue(Path.Combine(root, file.Name), out var alias)
							&& (!_mounts.TryGetValue(file.FullName, out var rank) || rank < alias)) _mounts[file.FullName] = alias;
					}
					continue;
				}
				seen.Add(physical, Path.GetFullPath(root));
				foreach (var file in new DirectoryInfo(root).GetFiles("*.arc"))
				{
					if (!file.Name.EndsWith(".arc", StringComparison.OrdinalIgnoreCase)) continue;
					if (file.Name.StartsWith("menu", StringComparison.OrdinalIgnoreCase) || file.Name.StartsWith("parts", StringComparison.OrdinalIgnoreCase))
						result[file.FullName] = file;
				}
			}
			return result;
		}

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
		private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
			IntPtr security, FileMode mode, uint flags, IntPtr template);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
		private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder path, uint length, uint flags);

		private static string PhysicalRoot(string root)
		{
			const uint backupSemantics = 0x02000000; // Open a directory handle without reading its contents.
			var full = Path.GetFullPath(root);
			if (Environment.OSVersion.Platform != PlatformID.Win32NT) return full;
			try
			{
				using (var handle = CreateFileW(full, 0, FileShare.ReadWrite | FileShare.Delete,
					IntPtr.Zero, FileMode.Open, backupSemantics, IntPtr.Zero))
				{
					if (handle.IsInvalid) return full;
					var path = new StringBuilder(1024);
					var size = GetFinalPathNameByHandleW(handle, path, (uint)path.Capacity, 0);
					return size > 0 && size < path.Capacity ? path.ToString() : full;
				}
			}
			catch (EntryPointNotFoundException) { return full; }
			catch (DllNotFoundException) { return full; }
		}

		private static bool ReadInternalMenuFile(string fStrMenuFileName, byte[] data, out CacheFile.MenuStub menuStub)
		{
			if (fStrMenuFileName == null) throw new ArgumentNullException(nameof(fStrMenuFileName));
			menuStub = null;

			var cacheEntry = new CacheFile.MenuStub(fStrMenuFileName);

			try
			{
				using var binaryReader = new BinaryReader(new MemoryStream(data, false), Encoding.UTF8);
				var text = binaryReader.ReadString();

				if (!text.Equals("CM3D2_MENU"))
				{
					ShortMenuVanillaDatabase.PLogger.LogError("ProcScriptBin (例外 : ヘッダーファイルが不正です。) The header indicates a file type that is not a menu file!" + text + " @ " + fStrMenuFileName);

					return false;
				}

				cacheEntry.Version = binaryReader.ReadInt32();
				var path = binaryReader.ReadString();

				cacheEntry.PathInMenu = path;

				binaryReader.ReadString();
				binaryReader.ReadString();
				binaryReader.ReadString();
				binaryReader.ReadInt32();

				while (true)
				{
					int num4 = binaryReader.ReadByte();
					var text6 = string.Empty;
					if (num4 == 0)
					{
						break;
					}
					for (var i = 0; i < num4; i++)
					{
						text6 = text6 + "\"" + binaryReader.ReadString() + "\" ";
					}
					if (text6 != string.Empty)
					{
						var stringCom = UTY.GetStringCom(text6);
						var stringList = UTY.GetStringList(text6);
						switch (stringCom)
						{
							case "name" when stringList.Length > 1:
								{
									var text8 = stringList[1];
									var text9 = string.Empty;
									var j = 0;
									while (j < text8.Length && text8[j] != '\u3000' && text8[j] != ' ')
									{
										text9 += text8[j];
										j++;
									}
									while (j < text8.Length)
									{
										j++;
									}
									cacheEntry.Name = text9;
									break;
								}
							case "name":
								ShortMenuVanillaDatabase.PLogger.LogWarning("Menu file has no name and an empty name will be used instead." + " @ " + fStrMenuFileName);

								cacheEntry.Name = "";
								break;

							case "setumei" when stringList.Length > 1:
								cacheEntry.Description = stringList[1];
								cacheEntry.Description = cacheEntry.Description.Replace("《改行》", "\n");
								break;

							case "setumei":
								ShortMenuVanillaDatabase.PLogger.LogWarning("Menu file has no description (setumei) and an empty description will be used instead." + " @ " + fStrMenuFileName);

								cacheEntry.Description = "";
								break;

							case "category" when stringList.Length > 1:
								{
									var strCatName = stringList[1].ToLower();
									try
									{
										cacheEntry.Category = (MPN)Enum.Parse(typeof(MPN), strCatName);
									}
									catch
									{
										cacheEntry.Category = MPN.null_mpn;
									}

									break;
								}
							case "category":
								ShortMenuVanillaDatabase.PLogger.LogWarning("The following menu file has a category parent with no category: " + fStrMenuFileName);
								return false;

							case "color_set" when stringList.Length > 1:
								{
									try
									{
										cacheEntry.ColorSetMpn = (MPN)Enum.Parse(typeof(MPN), stringList[1].ToLower());
									}
									catch
									{
										ShortMenuVanillaDatabase.PLogger.LogWarning("There is no category called(カテゴリがありません。): " + stringList[1].ToLower() + " @ " + fStrMenuFileName);

										return false;
									}
									if (stringList.Length >= 3)
									{
										cacheEntry.ColorSetMenu = stringList[2].ToLower();
									}

									break;
								}
							case "color_set":
								ShortMenuVanillaDatabase.PLogger.LogWarning("A color_set entry exists but is otherwise empty" + " @ " + fStrMenuFileName);
								break;

							case "tex":
							case "テクスチャ変更":
								{
									if (stringList.Length == 6)
									{
										var text10 = stringList[5];
										MaidParts.PARTS_COLOR pcMultiColorId;
										try
										{
											pcMultiColorId = (MaidParts.PARTS_COLOR)Enum.Parse(typeof(MaidParts.PARTS_COLOR), text10.ToUpper());
										}
										catch
										{
											ShortMenuVanillaDatabase.PLogger.LogError("無限色IDがありません。(The following free color ID does not exist: )" + text10 + " @ " + fStrMenuFileName);

											return false;
										}
										cacheEntry.MultiColorId = pcMultiColorId;
									}

									break;
								}
							case "icon":
							case "icons":
								{
									if (stringList.Length > 1)
									{
										cacheEntry.Icon = stringList[1];
									}
									else
									{
										ShortMenuVanillaDatabase.PLogger.LogError("The following menu file has an icon entry but no field set: " + fStrMenuFileName);

										return false;
									}

									break;
								}
							case "saveitem" when stringList.Length > 1:
								{
									cacheEntry.SaveItem = stringList[1];
									if (string.IsNullOrEmpty(cacheEntry.SaveItem))
									{
										ShortMenuVanillaDatabase.PLogger.LogWarning("SaveItem is either null or empty." + " @ " + fStrMenuFileName);
									}

									break;
								}
							case "saveitem":
								ShortMenuVanillaDatabase.PLogger.LogWarning("A saveitem entry exists with nothing set in the field @ " + fStrMenuFileName);
								break;

							case "collabo":
								cacheEntry.Collabo = true;
								break;

							case "unsetitem":
								cacheEntry.DelMenu = true;
								break;

							case "priority" when stringList.Length > 1:
								cacheEntry.Priority = float.Parse(stringList[1]);
								break;

							case "priority":
								ShortMenuVanillaDatabase.PLogger.LogError("The following menu file has a priority entry but no field set. A default value of 10000 will be used: " + fStrMenuFileName);

								cacheEntry.Priority = 10000f;
								break;

							case "メニューフォルダ" when stringList.Length > 1:
								{
									if (stringList[1].ToLower().Equals("man"))
									{
										cacheEntry.ManMenu = true;
									}

									break;
								}
							case "メニューフォルダ":
								ShortMenuVanillaDatabase.PLogger.LogError("A menu with a menu folder setting (メニューフォルダ) has an entry but no field set: " + fStrMenuFileName);

								menuStub = null;
								return false;
						}
					}
				}
			}
			catch
			{
				ShortMenuVanillaDatabase.PLogger.LogError("Encountered some error while reading a vanilla menu file...");
				return false;
			}

			menuStub = cacheEntry;
			return true;
		}
	}
}
