using System;
using System.IO;

namespace ShortMenuVanillaDatabase
{
	internal static class ArchiveCache
	{
		internal static CacheFile Read(string path)
		{
			return CacheStream.ReadCache(path, reader =>
			{
				var categories = new EnumNames<MPN>();
				var colors = new EnumNames<MaidParts.PARTS_COLOR>();
				var cache = new CacheFile();
				var archiveCount = reader.ReadCount(21);
				for (var i = 0; i < archiveCount; i++)
				{
					var source = reader.ReadString();
					var arc = new CacheFile.Archive
					{
						Modified = new DateTime(reader.ReadInt64(), DateTimeKind.Utc),
						Length = reader.ReadInt64()
					};
					if (source.Length == 0 || arc.Length < 0) throw new InvalidDataException("Invalid archive record");
					var menuCount = reader.ReadCount(33);
					arc.Menus.Capacity = menuCount;
					for (var j = 0; j < menuCount; j++)
					{
						var name = reader.ReadString();
						if (name.Length == 0) throw new InvalidDataException("Missing menu filename");
						arc.Menus.Add(new CacheFile.MenuStub(name)
						{
							PathInMenu = reader.ReadOptional(),
							Hash = reader.ReadUInt64(),
							Name = reader.ReadOptional(),
							Version = reader.ReadInt32(),
							Icon = reader.ReadOptional(),
							Description = reader.ReadOptional(),
							Category = categories.Read(reader),
							ColorSetMpn = categories.Read(reader),
							ColorSetMenu = reader.ReadOptional(),
							MultiColorId = colors.Read(reader),
							SaveItem = reader.ReadOptional(),
							Collabo = reader.ReadBoolean(),
							DelMenu = reader.ReadBoolean(),
							ManMenu = reader.ReadBoolean(),
							Priority = reader.ReadSingle(),
							LegacyMenu = reader.ReadBoolean()
						});
					}
					cache.Archives.Add(source, arc);
				}
				return cache;
			});
		}

		// Persist every candidate, including shadowed menus. ResolveMenus rebuilds
		// the winning list and SourceArc from the current mount order on each load.
		internal static void Write(string path, CacheFile cache)
		{
			CacheStream.WriteCache(path, writer =>
			{
				var categories = new EnumNames<MPN>();
				var colors = new EnumNames<MaidParts.PARTS_COLOR>();
				writer.Write(cache.Archives.Count);
				foreach (var pair in cache.Archives)
				{
					var arc = pair.Value;
					writer.Write(pair.Key);
					writer.Write(arc.Modified.Ticks);
					writer.Write(arc.Length);
					writer.Write(arc.Menus.Count);
					foreach (var item in arc.Menus)
					{
						writer.Write(item.FileName);
						CacheStream.WriteOptional(writer, item.PathInMenu);
						writer.Write(item.Hash);
						CacheStream.WriteOptional(writer, item.Name);
						writer.Write(item.Version);
						CacheStream.WriteOptional(writer, item.Icon);
						CacheStream.WriteOptional(writer, item.Description);
						categories.Write(writer, item.Category);
						categories.Write(writer, item.ColorSetMpn);
						CacheStream.WriteOptional(writer, item.ColorSetMenu);
						colors.Write(writer, item.MultiColorId);
						CacheStream.WriteOptional(writer, item.SaveItem);
						writer.Write(item.Collabo);
						writer.Write(item.DelMenu);
						writer.Write(item.ManMenu);
						writer.Write(item.Priority);
						writer.Write(item.LegacyMenu);
					}
				}
			});
		}
	}
}
