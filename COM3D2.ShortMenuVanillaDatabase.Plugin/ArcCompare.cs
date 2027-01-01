using BepInEx;
using System;
using System.Collections.Generic;

namespace ShortMenuVanillaDatabase
{
	public class ArcCompare : IComparer<string>
	{
		public static ArcCompare Instance = new ArcCompare();

		private readonly Dictionary<string, int> _mounts;

		public ArcCompare() { }

		internal ArcCompare(Dictionary<string, int> mounts) => _mounts = mounts;

		public int Compare(string path1, string path2)
		{
			if (path1 == null) throw new ArgumentNullException(nameof(path1));
			if (path2 == null) throw new ArgumentNullException(nameof(path2));
			if (_mounts != null)
			{
				_mounts.TryGetValue(path1, out var first);
				_mounts.TryGetValue(path2, out var second);
				if (first != second) return first.CompareTo(second);
			}
			var priority = Priority(path1).CompareTo(Priority(path2));
			return priority != 0 ? priority : StringComparer.OrdinalIgnoreCase.Compare(path1, path2);
		}

		private static int Priority(string path)
		{
			if (path.StartsWith(Paths.GameRootPath + @"\GameData\", StringComparison.OrdinalIgnoreCase)) return 2;
			if (path.StartsWith(Paths.GameRootPath + @"\GameData_20\", StringComparison.OrdinalIgnoreCase)) return 1;
			return 0;
		}
	}
}
