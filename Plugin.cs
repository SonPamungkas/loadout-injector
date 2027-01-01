using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace LoadoutInjector;

[BepInPlugin(PluginGuid, "Loadout Injector", PluginVersion)]
public class LoadoutInjectorPlugin : BaseUnityPlugin
{
	public const string PluginGuid = "neutral.loadoutinjector";

	public const string PluginVersion = "2.0.1";

	public static LoadoutInjectorPlugin i;

	public static ManualLogSource Log;

	public static ConfigEntry<bool> PresetsEnabled;

	public static ConfigEntry<bool> DebugLogging;

	public static ConfigEntry<bool> StrictWhitelist;

	public static ConfigEntry<bool> AlwaysRandomiseAI;

	public static ConfigEntry<bool> WriteDictionary;

	private void Awake()
	{
		i = this;
		Log = Logger;
		PresetsEnabled = Config.Bind("Integrations", "Loadout Presets UI", true, "Enables the per-aircraft saved presets UI in the hangar.");
		DebugLogging = Config.Bind("Debug", "Verbose Logging", false, "Enables extreme logging for troubleshooting. Keep OFF during normal gameplay for maximum performance.");
		StrictWhitelist = Config.Bind("Enforcement", "Strict Station Whitelist", true, "The station json fully defines that weapon station: mounts listed are added, mounts absent are removed and cannot be loaded by any route. Turn off to only ever add.");
		AlwaysRandomiseAI = Config.Bind("Enforcement", "AI Always Randomises Loadout", false, "Makes every AI aircraft build its loadout from the station jsons instead of the aircraft's authored standard loadouts, so AI actively flies injected weapons. Discards those authored loadouts and their fuel ratio (fuel reverts to default).");
		WriteDictionary = Config.Bind("Debug", "Write Hardpoint Dictionary", true, "Writes preset-loadout/hardpointdictionary_mounts.csv and _stations.csv listing every weapon mount and hardpoint set, with real ammo counts and the mod that contributed them. Turn off to skip the disk write.");
		Harmony harmony = new Harmony(PluginGuid);
		harmony.PatchAll();
		
		Type runner = AccessTools.TypeByName("Blueprinter.PatchRunner");
		MethodInfo applyAllOps = ((runner == null) ? null : AccessTools.Method(runner, "ApplyAllOps"));
		if (applyAllOps != null)
		{
			harmony.Patch(applyAllOps, postfix: new HarmonyMethod(typeof(LoadoutInjectorPlugin), nameof(Blueprinter_OnOpsApplied)));
		}
		Log.LogInfo("Loadout Injector " + PluginVersion + " loaded.");
	}

	
	public static void Guard(string failMessage, Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			Log.LogError(failMessage + ": " + ex);
		}
	}

	private static void Blueprinter_OnOpsApplied()
	{
		StationJson.ClearCache();
	}

	private void OnGUI()
	{
		if (!PresetMenuUI.IsOpen)
		{
			SnapshotUI.Reset();
			return;
		}
		GUISkin skin = GUI.skin;
		GUI.skin = UiTheme.Skin;
		if (PresetsEnabled.Value)
		{
			PresetMenuUI.Draw();
		}
		SnapshotUI.Draw();
		GUI.skin = skin;
	}
}
