using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NuclearOption.SavedMission;

namespace LoadoutInjector;


[HarmonyPatch]
internal static class Encyclopedia_AfterLoad
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		return AccessTools.GetDeclaredMethods(typeof(Encyclopedia)).Where((MethodInfo method) => method.Name == "AfterLoad");
	}

	[HarmonyPriority(Priority.First)]
	private static void Prefix(Encyclopedia __instance, object[] __args)
	{
		LoadoutInjectorPlugin.Guard("[Attribution] Baseline capture failed", () => ModAttribution.CaptureBaseline((__args.Length == 0) ? __instance : ((Encyclopedia)__args[0])));
	}

	[HarmonyPriority(Priority.Last)]
	private static void Postfix()
	{
		LoadoutInjectorPlugin.Guard("[StationJson] AfterLoad failed", delegate
		{
			StationJson.EncyclopediaReady = true;
			StationJson.ClearCache();
		});
	}
}

[HarmonyPatch(typeof(MissionManager), "StartMission")]
internal static class MissionManager_StartMission
{
	private static void Prefix()
	{
		
		LoadoutInjectorPlugin.Guard("[StationJson] StartMission failed", () => StationJson.ClearCache(resetAttribution: false));
	}
}

[HarmonyPatch]
internal static class HardpointDictionary_Generate
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		yield return AccessTools.Method(typeof(GameManager), "SetupGame");
		yield return AccessTools.Method(typeof(AircraftSelectionMenu), "OnEnable");
	}

	private static void Postfix()
	{
		LoadoutInjectorPlugin.Guard("[Dictionary] Generate failed", () => HardpointDictionary.Generate());
	}
}

[HarmonyPatch]
internal static class WeaponManager_Inject
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		yield return AccessTools.Method(typeof(WeaponManager), "Awake");
		yield return AccessTools.Method(typeof(WeaponManager), "InitializeWeaponManager");
		yield return AccessTools.Method(typeof(WeaponManager), "SpawnWeapons");
	}

	private static void Prefix(WeaponManager __instance)
	{
		LoadoutInjectorPlugin.Guard("[StationJson] Inject failed", () => StationJson.Inject(__instance));
	}
}


[HarmonyPatch(typeof(LoadoutSelector), "AssignAircraft")]
internal static class LoadoutSelector_AssignAircraft
{
	private static void Prefix(Aircraft aircraft)
	{
		if (aircraft != null)
		{
			LoadoutInjectorPlugin.Guard("[StationJson] AssignAircraft failed", () => StationJson.Inject(aircraft.weaponManager));
		}
	}
}


[HarmonyPatch(typeof(WeaponManager), "LoadHardpointSet", new Type[] { typeof(HardpointSet), typeof(Loadout.Mount) })]
internal static class WeaponManager_LoadHardpointSet
{
	private static void Prefix(WeaponManager __instance, HardpointSet hardpointSet, ref Loadout.Mount mount)
	{
		try
		{
			if (mount.MountType == MountType.Empty || mount.WeaponMount == null)
			{
				return;
			}
			Aircraft aircraft = MenuRefs.AircraftOf(__instance);
			if (aircraft == null || aircraft == StationJson.SnapshotAircraft)
			{
				return;
			}
			int index = StationJson.IndexOf(__instance, hardpointSet);
			if (index < 0 || StationJson.IsMountAllowed(StationJson.GetLoadout(aircraft), index, mount.WeaponMount))
			{
				return;
			}
			if (LoadoutInjectorPlugin.DebugLogging.Value)
			{
				LoadoutInjectorPlugin.Log.LogInfo($"[StationJson] Blocked '{mount.WeaponMount.name}' on station {index} ({hardpointSet.name}): not in its json.");
			}
			mount = Loadout.Mount.Empty;
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[StationJson] LoadHardpointSet failed: " + ex);
		}
	}
}

[HarmonyPatch(typeof(WeaponChecker), "GetAvailableWeaponsNonAlloc")]
internal static class WeaponChecker_GetAvailableWeaponsNonAlloc
{
	private static void Prefix(HardpointSet hardpointSet, out List<WeaponMount> __state)
	{
		__state = null;
		try
		{
			if (hardpointSet == null || StationJson.IsSnapshotStation(hardpointSet))
			{
				return;
			}
			List<WeaponMount> whitelist = StationJson.GetWhitelist(hardpointSet);
			if (whitelist.Count > 0)
			{
				__state = hardpointSet.weaponOptions ?? new List<WeaponMount>();
				hardpointSet.weaponOptions = whitelist;
			}
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[StationJson] GetAvailableWeapons failed: " + ex);
		}
	}

	private static void Postfix(HardpointSet hardpointSet, List<WeaponMount> __state)
	{
		if (__state != null)
		{
			hardpointSet.weaponOptions = __state;
		}
	}
}


[HarmonyPatch(typeof(WeaponChecker), "VetLoadout")]
internal static class WeaponChecker_VetLoadout
{
	private static void Prefix(AircraftDefinition definition, out List<(HardpointSet hardpointSet, List<WeaponMount> options)> __state)
	{
		__state = new List<(HardpointSet, List<WeaponMount>)>();
		try
		{
			Aircraft aircraft = StationJson.GetPrefabAircraft(definition);
			HardpointSet[] hardpointSets = StationJson.GetHardpointSets(aircraft);
			if (hardpointSets == null)
			{
				return;
			}
			foreach (KeyValuePair<int, List<WeaponMount>> station in StationJson.GetLoadout(aircraft))
			{
				HardpointSet hardpointSet = hardpointSets[station.Key];
				List<WeaponMount> whitelist = StationJson.BuildWhitelist(hardpointSet, station.Value);
				if (whitelist != null)
				{
					__state.Add((hardpointSet, hardpointSet.weaponOptions ?? new List<WeaponMount>()));
					hardpointSet.weaponOptions = whitelist;
				}
			}
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[StationJson] VetLoadout failed: " + ex);
		}
	}

	private static void Postfix(List<(HardpointSet hardpointSet, List<WeaponMount> options)> __state)
	{
		foreach ((HardpointSet hardpointSet, List<WeaponMount> options) in __state)
		{
			hardpointSet.weaponOptions = options;
		}
	}
}


[HarmonyPatch(typeof(AircraftParameters), "GetRandomStandardLoadout")]
internal static class AircraftParameters_GetRandomStandardLoadout
{
	private static void Postfix(AircraftDefinition definition, FactionHQ hq, ref StandardLoadout __result)
	{
		try
		{
			if (LoadoutInjectorPlugin.AlwaysRandomiseAI.Value)
			{
				__result = null;
				return;
			}
			Aircraft prefab = StationJson.GetPrefabAircraft(definition);
			if (StationJson.GetHardpointSets(prefab) != null)
			{
				__result = AiLoadoutPool.Pick(definition, prefab, hq);
			}
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[AiLoadoutPool] Pick failed: " + ex);
		}
	}
}


[HarmonyPatch]
internal static class EncyclopediaBrowser_EventContent
{
	public static bool Browsing;

	private static IEnumerable<MethodBase> TargetMethods()
	{
		return new string[5] { "SelectAircraft", "SelectVehicles", "SelectBuildings", "SelectMissiles", "NextUnit" }.Select((string name) => AccessTools.Method(typeof(EncyclopediaBrowser), name));
	}

	private static void Prefix()
	{
		Browsing = true;
	}

	private static void Finalizer()
	{
		Browsing = false;
	}
}

[HarmonyPatch(typeof(UnitDefinition), "IsAllowed")]
internal static class UnitDefinition_IsAllowed
{
	private static void Prefix(ref bool includeEventContent)
	{
		includeEventContent |= EncyclopediaBrowser_EventContent.Browsing;
	}
}

[HarmonyPatch(typeof(EncyclopediaBrowser), "SelectAircraft")]
internal static class EncyclopediaBrowser_SelectAircraft
{
	private static void Postfix()
	{
		LoadoutInjectorPlugin.Guard("[StationJson] Extraction failed", () => StationJson.ExtractAllAircraft());
	}
}


[HarmonyPatch(typeof(AircraftSelectionMenu), "FlyAircraft")]
internal static class AircraftSelectionMenu_FlyAircraft
{
	private static void Prefix()
	{
		LoadoutInjectorPlugin.Guard("[Snapshot] Close before deploy failed", () => SnapshotUI.Close());
	}
}

[HarmonyPatch(typeof(LoadoutSelector), "LoadDefaults")]
internal static class LoadoutSelector_LoadDefaults
{
	
	private static void Prefix()
	{
		PresetIO.AutoSavePaused = true;
	}

	private static void Finalizer()
	{
		PresetIO.AutoSavePaused = false;
	}

	private static void Postfix(LoadoutSelector __instance)
	{
		AircraftSelectionMenu menu = __instance.GetComponentInParent<AircraftSelectionMenu>();
		if (menu == null)
		{
			return;
		}
		PresetMenuUI.Attach(menu);
		if (LoadoutInjectorPlugin.PresetsEnabled.Value)
		{
			AircraftDefinition definition = menu.GetSelectedType();
			PresetIO.Load(menu, definition, PresetIO.GetActivePreset(definition));
		}
	}
}

[HarmonyPatch(typeof(LoadoutSelector), "UpdateWeapons")]
internal static class LoadoutSelector_UpdateWeapons
{
	private static void Postfix(LoadoutSelector __instance)
	{
		AircraftSelectionMenu menu = __instance.GetComponentInParent<AircraftSelectionMenu>();
		if (PresetIO.AutoSavePaused || !LoadoutInjectorPlugin.PresetsEnabled.Value || menu == null || menu.GetSelectedType() == null)
		{
			return;
		}
		
		bool snapshot = StationJson.SnapshotAircraft != null && MenuRefs.PreviewAircraft(menu) == StationJson.SnapshotAircraft;
		if (!snapshot && MenuRefs.WeaponSelectors(__instance).Exists((WeaponSelector selector) => selector.GetValue() != null))
		{
			PresetIO.SaveCurrent(menu, menu.GetSelectedType(), PresetIO.DefaultPreset);
			if (LoadoutInjectorPlugin.DebugLogging.Value)
			{
				LoadoutInjectorPlugin.Log.LogInfo("[Presets] Auto-saved last used.");
			}
		}
	}
}
