using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;

namespace ShortMenuVanillaDatabase
{
	public class CacheFile
	{
		public Dictionary<string, DateTime> CachedLoadedAndDatedArcs;
		public List<MenuStub> MenusList;

		public CacheFile()
		{
			CachedLoadedAndDatedArcs = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
			MenusList = new List<MenuStub>();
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
			_byName = null;
			var removed = CachedLoadedAndDatedArcs.Remove(arc);
			return MenusList.RemoveAll(menu => string.Equals(menu.SourceArc, arc, StringComparison.OrdinalIgnoreCase)) > 0 || removed;
		}

		public bool ShouldAddMenuFile(string filename, string sourceArc)
		{
			return !ByName.TryGetValue(filename, out var index)
				|| ArcCompare.Instance.Compare(sourceArc, MenusList[index].SourceArc) >= 0;
		}

		public bool TryAddMenuFile(MenuStub cacheEntry, string sourceArc)
		{
			if (ByName.TryGetValue(cacheEntry.FileName, out var index))
			{
				if (ArcCompare.Instance.Compare(sourceArc, MenusList[index].SourceArc) < 0) return false;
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

			public string FileName { get; set; }
			public string PathInMenu { get; set; }
			public ulong Hash { get; set; }
			public string Name { get; set; }
			public int Version { get; set; }
			public string Icon { get; set; }
			public string Description { get; set; }

			[JsonConverter(typeof(StringEnumConverter))]
			public MPN Category { get; set; }

			[JsonConverter(typeof(StringEnumConverter))]
			public MPN ColorSetMpn { get; set; }

			public string ColorSetMenu { get; set; }

			[JsonConverter(typeof(StringEnumConverter))]
			public MaidParts.PARTS_COLOR MultiColorId { get; set; }

			public bool DelMenu { get; set; }
			public bool ManMenu { get; set; }
			public float Priority { get; set; }
			public bool LegacyMenu { get; set; }
			public string SourceArc { get; set; }
		}
	}
}
