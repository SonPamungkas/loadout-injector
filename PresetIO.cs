using BepInEx;
using BepInEx.Configuration;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace LoadoutInjector;

public static class PresetIO
{
	public const string DefaultPreset = "DEFAULT";

	private static readonly FieldInfo[] liveryFields = typeof(LiveryKey).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

	private static readonly List<WeaponMount> availableCache = new List<WeaponMount>();

	private static bool migrated;

	
	public static bool AutoSavePaused;

	private static string Normalize(string preset)
	{
		preset = Regex.Replace((preset ?? "").Trim(), "[=\\r\\n\\t\\\\\"'\\[\\]]", "_");
		return (preset.Length == 0) ? DefaultPreset : preset;
	}

	public static string GetAircraftDir(AircraftDefinition definition)
	{
		MigrateLegacyTree();
		return Path.Combine(StationJson.RootDir, StationJson.GetAircraftName(definition));
	}

	private static string GetPath(AircraftDefinition definition, string preset)
	{
		return Path.Combine(GetAircraftDir(definition), StationJson.SanitizeFileName(Normalize(preset)) + ".preset");
	}

	private static void MigrateLegacyTree()
	{
		if (migrated)
		{
			return;
		}
		migrated = true;
		string legacyRoot = Path.Combine(Paths.PluginPath, "loadout-preset");
		if (!Directory.Exists(legacyRoot))
		{
			return;
		}
		try
		{
			foreach (string file in Directory.GetDirectories(legacyRoot).SelectMany((string dir) => Directory.GetFiles(dir, "*.preset")))
			{
				string targetDir = Path.Combine(StationJson.RootDir, Path.GetFileName(Path.GetDirectoryName(file)));
				string target = Path.Combine(targetDir, Path.GetFileName(file));
				if (!File.Exists(target))
				{
					Directory.CreateDirectory(targetDir);
					File.Move(file, target);
					LoadoutInjectorPlugin.Log.LogInfo("[Presets] Migrated " + file);
				}
			}
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogWarning("[Presets] Legacy preset migration failed: " + ex.Message);
		}
	}

	public static PresetData Read(string path)
	{
		try
		{
			return JsonUtility.FromJson<PresetData>(File.ReadAllText(path)) ?? new PresetData();
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogWarning("[Presets] Failed to parse " + path + ": " + ex.Message);
			return new PresetData();
		}
	}

	private static void Write(string path, PresetData data)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		File.WriteAllText(path, JsonUtility.ToJson(data));
		PresetMenuUI.SetDirty();
	}

	private static ConfigEntry<string> GetActiveEntry(AircraftDefinition definition)
	{
		return LoadoutInjectorPlugin.i.Config.Bind("Aircraft:" + definition.unitName, "ActivePreset", DefaultPreset);
	}

	public static string GetActivePreset(AircraftDefinition definition)
	{
		return Normalize(GetActiveEntry(definition).Value);
	}

	public static void SetActivePreset(AircraftDefinition definition, string preset)
	{
		GetActiveEntry(definition).Value = Normalize(preset);
	}

	public static float GetFuel(PresetData data, AircraftDefinition definition)
	{
		if (data.Fuel > 0f)
		{
			return data.Fuel;
		}
		return (definition.aircraftParameters != null) ? definition.aircraftParameters.DefaultFuelLevel : 1f;
	}

	private static string SerializeLivery(LiveryKey liveryKey)
	{
		return string.Join(";", liveryFields.Select((FieldInfo field) => $"{field.Name}={field.GetValue(liveryKey)}"));
	}

	private static void ApplyLivery(Aircraft aircraft, string livery)
	{
		if (string.IsNullOrEmpty(livery))
		{
			return;
		}
		try
		{
			object liveryKey = default(LiveryKey);
			foreach (string part in livery.Split(';'))
			{
				int separator = part.IndexOf('=');
				FieldInfo field = ((separator < 0) ? null : Array.Find(liveryFields, (FieldInfo f) => f.Name == part.Substring(0, separator)));
				if (field != null)
				{
					string value = part.Substring(separator + 1);
					field.SetValue(liveryKey, field.FieldType.IsEnum ? Enum.Parse(field.FieldType, value) : Convert.ChangeType(value, field.FieldType));
				}
			}
			aircraft.SetLiveryKey((LiveryKey)liveryKey);
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogWarning("[Presets] Failed to restore livery: " + ex.Message);
		}
	}

	private static UnitCargo FindUnitCargo(HardpointSet hardpointSet)
	{
		foreach (Hardpoint hardpoint in hardpointSet.hardpoints)
		{
			
			GameObject spawnedPrefab = hardpoint?.GetSpawnedPrefab();
			UnitCargo unitCargo = ((spawnedPrefab == null) ? null : spawnedPrefab.GetComponent<UnitCargo>());
			if (unitCargo != null)
			{
				return unitCargo;
			}
		}
		return null;
	}

	public static void SaveCurrent(AircraftSelectionMenu menu, AircraftDefinition definition, string preset)
	{
		LoadoutSelector loadoutSelector = MenuRefs.LoadoutSelector(menu);
		List<WeaponSelector> weaponSelectors = MenuRefs.WeaponSelectors(loadoutSelector);
		Aircraft preview = MenuRefs.PreviewAircraft(menu);
		if (preview == null || preview.weaponManager == null)
		{
			return;
		}
		HardpointSet[] hardpointSets = preview.weaponManager.hardpointSets;
		string path = GetPath(definition, preset);
		Slider fuelSlider = MenuRefs.MenuFuelSlider(menu);
		if (fuelSlider == null)
		{
			fuelSlider = MenuRefs.LoadoutFuelSlider(loadoutSelector);
		}
		PresetData data = new PresetData
		{
			Fuel = ((fuelSlider == null) ? 1f : fuelSlider.value),
			Livery = SerializeLivery(preview.NetworkLiveryKey),
			
			Vanilla = (IsVanilla(definition, preset) ? 1 : 0)
		};
		for (int i = 0; i < weaponSelectors.Count && i < hardpointSets.Length; i++)
		{
			WeaponMount mount = weaponSelectors[i].GetValue();
			data.AddStation(PresetData.GetStationKey(hardpointSets, i), mount, (mount != null && mount.Cargo) ? GetLoadedUnits(preview, i) : null);
		}
		Write(path, data);
	}

	private static List<string> GetLoadedUnits(Aircraft aircraft, int index)
	{
		UnitCargo unitCargo = FindUnitCargo(aircraft.weaponManager.hardpointSets[index]);
		if (unitCargo != null)
		{
			return unitCargo.GetCargoDefinitions()?.Where((UnitDefinition unit) => unit != null && !string.IsNullOrEmpty(unit.jsonKey)).Select((UnitDefinition unit) => unit.jsonKey).ToList();
		}
		List<Loadout.Mount> mounts = aircraft.loadout?.mounts;
		return (mounts != null && index < mounts.Count) ? mounts[index].CargoLoad?.CarriedUnits : null;
	}

	
	public static WeaponMount ResolveForStation(HardpointSet hardpointSet, string key, LoadoutSelector loadoutSelector, out string failReason)
	{
		failReason = null;
		if (hardpointSet == null || string.IsNullOrEmpty(key))
		{
			return null;
		}
		WeaponMount mount = MountLookup.Resolve(key);
		if (mount == null)
		{
			mount = hardpointSet.weaponOptions?.Find((WeaponMount option) => option != null && (option.jsonKey == key || option.name == key));
		}
		if (mount == null)
		{
			failReason = "no longer exists";
			return null;
		}
		if (hardpointSet.weaponOptions == null || !hardpointSet.weaponOptions.Contains(mount))
		{
			failReason = "not in this station's json";
			return null;
		}
		Player localPlayer = null;
		FactionHQ hq = null;
		if (GameManager.gameState != GameState.Editor)
		{
			hq = MenuRefs.SelectorHQ(loadoutSelector);
			GameManager.GetLocalPlayer<Player>(out localPlayer);
		}
		WeaponChecker.GetAvailableWeaponsNonAlloc(localPlayer, hardpointSet, MenuRefs.SelectorAirbase(loadoutSelector), hq, allowEmpty: false, availableCache);
		if (availableCache.Contains(mount))
		{
			return mount;
		}
		failReason = ((hq != null && hq.restrictedWeapons.Contains(mount.name)) ? "restricted this mission" : "unavailable here");
		return null;
	}

	public static void Load(AircraftSelectionMenu menu, AircraftDefinition definition, string preset)
	{
		SetActivePreset(definition, preset);
		Aircraft preview = MenuRefs.PreviewAircraft(menu);
		HardpointSet[] hardpointSets = StationJson.GetHardpointSets(preview);
		string path = GetPath(definition, preset);
		if (hardpointSets == null || !File.Exists(path))
		{
			return;
		}
		PresetData data = Read(path);
		LoadoutSelector loadoutSelector = MenuRefs.LoadoutSelector(menu);
		List<WeaponSelector> weaponSelectors = MenuRefs.WeaponSelectors(loadoutSelector);
		int skipped = 0;
		for (int i = 0; i < weaponSelectors.Count && i < hardpointSets.Length; i++)
		{
			string key = data.GetMountKey(hardpointSets, i);
			weaponSelectors[i].SetValue(ResolveForStation(hardpointSets[i], key, loadoutSelector, out var failReason));
			if (failReason != null)
			{
				skipped++;
				if (LoadoutInjectorPlugin.DebugLogging.Value)
				{
					LoadoutInjectorPlugin.Log.LogInfo($"[Presets] {preset}:{definition.unitName} skipped {hardpointSets[i].name}: '{key}' {failReason}");
				}
			}
		}
		SetFuel(MenuRefs.MenuFuelSlider(menu), GetFuel(data, definition));
		SetFuel(MenuRefs.LoadoutFuelSlider(loadoutSelector), GetFuel(data, definition));
		ApplyLivery(preview, data.Livery);
		AutoSavePaused = true;
		try
		{
			loadoutSelector.UpdateWeapons(respawnWeapons: true);
		}
		finally
		{
			AutoSavePaused = false;
		}
		menu.StartCoroutine(RebuildWeaponsNextFrame(menu, preview, data));
		if (LoadoutInjectorPlugin.DebugLogging.Value)
		{
			LoadoutInjectorPlugin.Log.LogInfo($"[Presets] Loaded {preset}:{definition.unitName}, {skipped} station(s) unavailable");
		}
	}

	private static void SetFuel(Slider slider, float fuel)
	{
		if (slider != null)
		{
			slider.value = fuel;
		}
	}

	public static IEnumerator RebuildWeaponsNextFrame(AircraftSelectionMenu menu, Aircraft aircraft, PresetData data = null)
	{
		yield return null;
		WeaponManager weaponManager = aircraft.weaponManager;
		if (weaponManager == null)
		{
			yield break;
		}
		weaponManager.RemoveWeapons();
		weaponManager.SpawnWeapons();
		if (data != null && data.Cargo.Count > 0 && weaponManager.hardpointSets != null)
		{
			LoadCargo(aircraft, data);
		}
		MenuRefs.OnChange(menu);
	}

	private static void LoadCargo(Aircraft aircraft, PresetData data)
	{
		HardpointSet[] hardpointSets = aircraft.weaponManager.hardpointSets;
		Airbase airbase = null;
		if (aircraft.NetworkHQ != null)
		{
			aircraft.NetworkHQ.AnyNearAirbase(aircraft.transform.position, out airbase);
		}
		FactionHQ hq = ((airbase != null) ? airbase.CurrentHQ : aircraft.NetworkHQ);
		bool limitedSupply = GameManager.gameState != GameState.Editor && hq != null && !hq.ignoreCargoSupply;
		bool hasDepot = airbase != null && airbase.HasVehicleDepot();
		Dictionary<VehicleDefinition, int> requested = new Dictionary<VehicleDefinition, int>();
		for (int i = 0; i < hardpointSets.Length; i++)
		{
			List<string> units = data.GetCargoUnits(hardpointSets, i);
			UnitCargo unitCargo = ((units.Count == 0) ? null : FindUnitCargo(hardpointSets[i]));
			if (unitCargo == null)
			{
				continue;
			}
			unitCargo.Clear(notify: false);
			foreach (string unit in units)
			{
				if (!Encyclopedia.Lookup.TryGetValue(unit, out var definition))
				{
					continue;
				}
				if (limitedSupply && definition is VehicleDefinition vehicle)
				{
					requested.TryGetValue(vehicle, out var count);
					if (!hasDepot || !hq.CanWithdrawVehicles(vehicle, count + 1))
					{
						continue;
					}
					requested[vehicle] = count + 1;
				}
				unitCargo.TryAddUnit(definition);
			}
			MenuRefs.UpdateAmmo(unitCargo);
		}
	}

	public static bool IsVanilla(AircraftDefinition definition, string preset)
	{
		string path = GetPath(definition, preset);
		return File.Exists(path) && Read(path).Vanilla != 0;
	}

	
	public static int DumpVanilla(AircraftDefinition definition, bool force)
	{
		AircraftParameters parameters = ((definition == null) ? null : definition.aircraftParameters);
		if (parameters == null || parameters.StandardLoadouts == null || definition.unitPrefab == null)
		{
			return 0;
		}
		WeaponManager weaponManager = definition.unitPrefab.GetComponentInChildren<WeaponManager>(includeInactive: true);
		if (weaponManager == null || weaponManager.hardpointSets == null)
		{
			return 0;
		}
		HardpointSet[] hardpointSets = weaponManager.hardpointSets;
		int written = 0;
		foreach (StandardLoadout standardLoadout in parameters.StandardLoadouts)
		{
			if (standardLoadout?.loadout?.mounts == null)
			{
				continue;
			}
			string name = Normalize(standardLoadout.Name);
			string path = GetPath(definition, (name == DefaultPreset) ? "Standard" : name);
			
			if (File.Exists(path) && (!force || Read(path).Vanilla == 0))
			{
				continue;
			}
			PresetData data = new PresetData
			{
				Fuel = ((standardLoadout.FuelRatio > 0f) ? standardLoadout.FuelRatio : ((parameters.DefaultFuelLevel > 0f) ? parameters.DefaultFuelLevel : 1f)),
				Vanilla = 1
			};
			List<Loadout.Mount> mounts = standardLoadout.loadout.mounts;
			for (int i = 0; i < hardpointSets.Length; i++)
			{
				Loadout.Mount mount = ((i < mounts.Count) ? mounts[i] : Loadout.Mount.Empty);
				data.AddStation(PresetData.GetStationKey(hardpointSets, i), mount.WeaponMount, (mount.MountType == MountType.Cargo) ? mount.CargoLoad?.CarriedUnits : null);
			}
			Write(path, data);
			written++;
		}
		if (written > 0 && LoadoutInjectorPlugin.DebugLogging.Value)
		{
			LoadoutInjectorPlugin.Log.LogInfo($"[Presets] {definition.unitName}: {written} vanilla loadout(s) written.");
		}
		return written;
	}

	public static int DumpAllVanilla()
	{
		return (Encyclopedia.i == null) ? 0 : Encyclopedia.i.aircraft.Sum((AircraftDefinition definition) => DumpVanilla(definition, force: true));
	}

	private static bool IsProtected(AircraftDefinition definition, string preset)
	{
		return Normalize(preset) == DefaultPreset || IsVanilla(definition, preset);
	}

	public static void Delete(AircraftDefinition definition, string preset)
	{
		if (IsProtected(definition, preset))
		{
			return;
		}
		File.Delete(GetPath(definition, preset));
		if (GetActivePreset(definition) == Normalize(preset))
		{
			SetActivePreset(definition, DefaultPreset);
		}
	}

	public static bool Rename(AircraftDefinition definition, string oldPreset, string newPreset)
	{
		string oldPath = GetPath(definition, oldPreset);
		string newPath = GetPath(definition, newPreset);
		if (IsProtected(definition, oldPreset) || IsProtected(definition, newPreset) || oldPath == newPath || !File.Exists(oldPath))
		{
			return false;
		}
		if (!string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase))
		{
			File.Delete(newPath);
		}
		File.Move(oldPath, newPath);
		if (GetActivePreset(definition) == Normalize(oldPreset))
		{
			SetActivePreset(definition, newPreset);
		}
		return true;
	}

	public static List<string> GetPresets(AircraftDefinition definition)
	{
		List<string> presets = new List<string> { DefaultPreset };
		string dir = GetAircraftDir(definition);
		if (Directory.Exists(dir))
		{
			presets.AddRange(Directory.GetFiles(dir, "*.preset").Select(Path.GetFileNameWithoutExtension).Where((string name) => name != DefaultPreset).OrderBy((string name) => name, StringComparer.Ordinal));
		}
		return presets;
	}

	public static string GetTooltip(AircraftDefinition definition, string preset, out bool vanilla)
	{
		vanilla = false;
		string path = GetPath(definition, preset);
		if (!File.Exists(path))
		{
			return (preset == DefaultPreset) ? "Current live loadout (auto-saved)" : "No saved data";
		}
		PresetData data = Read(path);
		vanilla = data.Vanilla != 0;
		StringBuilder tooltip = new StringBuilder();
		tooltip.AppendLine("Preset: " + preset);
		tooltip.AppendLine($"Fuel: {(int)(GetFuel(data, definition) * 100f)}%");
		if (!string.IsNullOrEmpty(data.Livery))
		{
			tooltip.AppendLine("Livery: custom");
		}
		if (vanilla)
		{
			tooltip.AppendLine("Source: game default (editable, not deletable)");
		}
		IEnumerable<string> mountKeys = ((data.Hardpoints.Count > 0) ? data.Hardpoints : data.Stations.Select(GetValue));
		if (!AppendCounts(tooltip, "Weapons:", mountKeys, GetMountName))
		{
			tooltip.AppendLine("Weapons: None");
		}
		AppendCounts(tooltip, "Cargo:", data.Cargo.SelectMany((string entry) => PresetData.SplitUnits(GetValue(entry))), GetUnitName);
		return tooltip.ToString();
	}

	private static string GetValue(string entry)
	{
		return entry.Substring(entry.IndexOf('=') + 1);
	}

	private static bool AppendCounts(StringBuilder text, string header, IEnumerable<string> keys, Func<string, string> getName)
	{
		List<IGrouping<string, string>> groups = (from key in keys
			where !string.IsNullOrEmpty(key)
			group key by key into g
			orderby g.Count() descending
			select g).ToList();
		if (groups.Count == 0)
		{
			return false;
		}
		text.AppendLine(header);
		foreach (IGrouping<string, string> group in groups)
		{
			text.AppendLine($"  {getName(group.Key)} x{group.Count()}");
		}
		return true;
	}

	private static string GetMountName(string key)
	{
		WeaponMount mount = MountLookup.Resolve(key);
		return (mount == null) ? key : mount.mountName;
	}

	private static string GetUnitName(string key)
	{
		return (Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(key, out var definition)) ? definition.unitName : key;
	}
}
