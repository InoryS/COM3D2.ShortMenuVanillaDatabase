using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace ShortMenuVanillaDatabase
{
	[BepInPlugin("ShortMenuVanillaDatabase", "ShortMenuVanillaDatabase", PluginVersion)]
	public class ShortMenuVanillaDatabase : BaseUnityPlugin
	{
		public const string PluginVersion = "1.4.0";
		public static ShortMenuVanillaDatabase This;

		public static ManualLogSource PLogger;

		public static MenuDatabaseReplacement Database;

		private static readonly Dictionary<MenuDataBase, int> IndexToRead = new Dictionary<MenuDataBase, int>();

		private void Awake()
		{
			This = this;
			PLogger = Logger;
			try
			{
				// Use the runtime resolver so shared dependencies can live outside plugins.
				Assembly.Load("CM3D2.Toolkit.Guest4168Branch");
				Assembly.Load("Newtonsoft.Json");
#if COM3D2
				Assembly.Load("System.Threading");
#endif
			}
			catch (Exception error)
			{
				Logger.LogWarning($"Using the game menu database: {error.Message}");
				return;
			}
			Harmony.CreateAndPatchAll(typeof(ShortMenuVanillaDatabase));
		}

		private static MenuDataBase _owner;

		[HarmonyPatch(typeof(MenuDataBase), MethodType.Constructor, typeof(IntPtr), typeof(EnumData), typeof(EnumData))]
		[HarmonyPrefix]
		private static void BuildingDatabase(MenuDataBase __instance)
		{
			PLogger.LogDebug("Created the database...");

			_owner = __instance;
			Database = new MenuDatabaseReplacement();
		}

		internal static void UseGameDatabase(MenuDatabaseReplacement failed)
		{
			if (!ReferenceEquals(failed, Database) || _owner == null) return;
			var owner = _owner;
			_owner = null;
			Database = null;
			owner.StartAnalysis();
		}

		[HarmonyPatch(typeof(MenuDataBase), "JobFinished")]
		[HarmonyPrefix]
		private static bool IsFinished(MenuDataBase __instance, ref bool __result)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.Done;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "StartAnalysis")]
		[HarmonyPrefix]
		private static bool StartLoad(MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			PLogger.LogDebug("Starting Vanilla Menu Files Analysis...");

			This.StartCoroutine(Database.StartLoading());
			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "Dispose", typeof(bool))]
		[HarmonyPrefix]
		private static void DisposeVar(MenuDataBase __instance)
		{
			IndexToRead.Remove(__instance);
			if (!ReferenceEquals(__instance, _owner)) return;
			_owner = null;
			Database = null;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetDataSize")]
		[HarmonyPrefix]
		private static bool GiveDataSize(MenuDataBase __instance, ref int __result)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList.Count;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "SetIndex")]
		[HarmonyPrefix]
		private static bool SetIndexToRead(ref int __0, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			IndexToRead[__instance] = __0;
			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "IsHeaderCheck")]
		[HarmonyPrefix]
		private static bool HeaderCheck(MenuDataBase __instance, ref bool __result)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = true;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetVersion")]
		[HarmonyPrefix]
		private static bool GetVersion(ref int __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Version;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetNativeHash")]
		[HarmonyPrefix]
		private static bool HashGet(ref ulong __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = 0;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetMenuFileName")]
		[HarmonyPrefix]
		private static bool MenuName(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].FileName;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetParentMenuFileName")]
		[HarmonyPrefix]
		private static bool ParentMenuName(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = "";

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetSrcFileName")]
		[HarmonyPrefix]
		private static bool GetSrcFileName(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].PathInMenu;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetItemName")]
		[HarmonyPrefix]
		private static bool GetName(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Name;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetCategoryName")]
		[HarmonyPrefix]
		private static bool GetCategory(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Category.ToString();

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetInfoText")]
		[HarmonyPrefix]
		private static bool GetInfoText(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Description;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetMenuName")]
		[HarmonyPrefix]
		private static bool GetMenuName(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Name;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetItemInfoText")]
		[HarmonyPrefix]
		private static bool GetItemInfoText(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Description;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetCategoryMpnText")]
		[HarmonyPrefix]
		private static bool GetCategoryMpnText(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Category.ToString();

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetCategoryMpn")]
		[HarmonyPrefix]
		private static bool GetCategoryMpn(ref int __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = (int)Database.MenusList[IndexToRead[__instance]].Category;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetColorSetMpn")]
		[HarmonyPrefix]
		private static bool GetColorSetMpn(ref int __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = (int)Database.MenusList[IndexToRead[__instance]].ColorSetMpn;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetMenuNameInColorSet")]
		[HarmonyPrefix]
		private static bool GetMenuNameInColorSet(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].ColorSetMenu;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetMultiColorId")]
		[HarmonyPrefix]
		private static bool GetMultiColorId(ref int __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = (int)Database.MenusList[IndexToRead[__instance]].MultiColorId;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetIconS")]
		[HarmonyPrefix]
		private static bool GetIconS(ref string __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Icon;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetSaveItem")]
		[HarmonyPrefix]
		private static bool GetSaveItem(MenuDataBase __instance, ref string __result)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].SaveItem ?? string.Empty;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetBoDelOnly")]
		[HarmonyPrefix]
		private static bool GetBoDelOnly(ref bool __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].DelMenu;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetPriority")]
		[HarmonyPrefix]
		private static bool GetPriority(ref float __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Priority;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetIsMan")]
		[HarmonyPrefix]
		private static bool GetIsMan(ref bool __result, ref MenuDataBase __instance)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].ManMenu;

			return false;
		}

		[HarmonyPatch(typeof(MenuDataBase), "GetIsCollabo")]
		[HarmonyPrefix]
		private static bool GetIsCollabo(MenuDataBase __instance, ref bool __result)
		{
			if (!ReferenceEquals(__instance, _owner)) return true;
			__result = Database.MenusList[IndexToRead[__instance]].Collabo;

			return false;
		}
	}
}
