using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace ShortMenuVanillaDatabase
{
	public class CacheFile
	{
		[JsonProperty(Required = Required.Always)]
		public Dictionary<string, Archive> Archives = new Dictionary<string, Archive>(StringComparer.OrdinalIgnoreCase);

		public class Archive
		{
			[JsonProperty(Required = Required.Always)] public DateTime Modified;
			[JsonProperty(Required = Required.Always)] public long Length;
			[JsonProperty(Required = Required.Always)] public List<MenuStub> Menus = new List<MenuStub>();
		}

		[JsonIgnore] public List<MenuStub> MenusList = new List<MenuStub>();

		private ArcCompare _priority = ArcCompare.Instance;

		internal void ResolveMenus(ArcCompare priority = null)
		{
			if (priority != null) _priority = priority;
			_byName = null;
			MenusList.Clear();
			var paths = new List<string>(Archives.Keys);
			paths.Sort(_priority);
			foreach (var path in paths)
			{
				foreach (var menu in Archives[path].Menus)
					TryAddMenuFile(menu, path);
			}
		}

		private Dictionary<string, int> _byName;

		private Dictionary<string, int> ByName
		{
			get
			{
				if (_byName == null)
				{
					_byName = new Dictionary<string, int>(MenusList.Count, StringComparer.OrdinalIgnoreCase);
					for (var i = 0; i < MenusList.Count; i++) _byName.Add(MenusList[i].FileName, i);
				}
				return _byName;
			}
		}

		public bool RemoveAllTracesOfArc(string arc)
		{
			if (!Archives.Remove(arc)) return false;
			ResolveMenus();
			return true;
		}

		public bool ShouldAddMenuFile(string filename, string sourceArc)
		{
			return !ByName.TryGetValue(filename, out var index)
				|| _priority.Compare(sourceArc, MenusList[index].SourceArc) >= 0;
		}

		public bool TryAddMenuFile(MenuStub cacheEntry, string sourceArc)
		{
			if (ByName.TryGetValue(cacheEntry.FileName, out var index))
			{
				if (_priority.Compare(sourceArc, MenusList[index].SourceArc) < 0) return false;
				MenusList[index] = cacheEntry;
			}
			else
			{
				ByName.Add(cacheEntry.FileName, MenusList.Count);
				MenusList.Add(cacheEntry);
			}
			cacheEntry.SourceArc = sourceArc;
			return true;
		}

		public class MenuStub
		{
			public MenuStub(string fileName)
			{
				FileName = fileName;
			}

			[JsonProperty(Required = Required.Always)] public string FileName { get; set; }
			public string PathInMenu { get; set; }
			public ulong Hash { get; set; }
			public string Name { get; set; }
			public int Version { get; set; }
			public string Icon { get; set; }
			public string Description { get; set; }

			[JsonProperty(Required = Required.Always)]
			public MPN Category { get; set; }

			[JsonProperty(Required = Required.Always)]
			public MPN ColorSetMpn { get; set; }

			public string ColorSetMenu { get; set; }

			[JsonProperty(Required = Required.Always)]
			public MaidParts.PARTS_COLOR MultiColorId { get; set; } = MaidParts.PARTS_COLOR.NONE;
			public string SaveItem { get; set; }
			public bool Collabo { get; set; }

			public bool DelMenu { get; set; }
			public bool ManMenu { get; set; }
			public float Priority { get; set; }
			public bool LegacyMenu { get; set; }
			[JsonIgnore] public string SourceArc { get; set; }
		}
	}
}
