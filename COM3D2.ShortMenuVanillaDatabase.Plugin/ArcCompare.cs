using BepInEx;
using System;
using System.Collections.Generic;

namespace ShortMenuVanillaDatabase
{
	public class ArcCompare : IComparer<string>
	{
		public static ArcCompare Instance = new ArcCompare();

		public int Compare(string path1, string path2)
		{
			if (path1 == null) throw new ArgumentNullException(nameof(path1));
			if (path2 == null) throw new ArgumentNullException(nameof(path2));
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
