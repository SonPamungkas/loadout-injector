using BepInEx;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LoadoutInjector;

public static class StationJson
{
	[Serializable]
	private class Options
	{
		public List<string> allowedWeapons = new List<string>();
	}

	
	private const string SchemaStamp = "2.0.0-k2";

	private static readonly char[] invalidChars = Path.GetInvalidFileNameChars();

	private static readonly Dictionary<string, Dictionary<int, List<WeaponMount>>> loadouts = new Dictionary<string, Dictionary<int, List<WeaponMount>>>();

	
	private static readonly HashSet<string> regenerated = new HashSet<string>(StringComparer.Ordinal);

	
	private static readonly ConditionalWeakTable<HardpointSet, List<WeaponMount>> pristineOptions = new ConditionalWeakTable<HardpointSet, List<WeaponMount>>();

	private static ConditionalWeakTable<HardpointSet, List<WeaponMount>> whitelistCache = new ConditionalWeakTable<HardpointSet, List<WeaponMount>>();

	private static bool schemaChecked;

	private static bool forceRegenerate;

	
	public static bool EncyclopediaReady;

	
	public static Aircraft SnapshotAircraft;

	public static string RootDir => Path.Combine(Paths.PluginPath, "preset-loadout");

	public static void ClearCache(bool resetAttribution = true)
	{
		loadouts.Clear();
		whitelistCache = new ConditionalWeakTable<HardpointSet, List<WeaponMount>>();
		MountLookup.ClearCache();
		HardpointDictionary.ClearCache();
		AiLoadoutPool.ClearCache();
		PresetMenuUI.SetDirty();
		if (resetAttribution)
		{
			ModAttribution.ClearCache();
		}
		if (EncyclopediaReady)
		{
			EventContent.Apply();
		}
	}

	public static string GetAircraftName(Aircraft aircraft)
	{
		if (aircraft == null)
		{
			return "unknown";
		}
		string name = GetAircraftName(aircraft.definition);
		if (name != "unknown")
		{
			return name;
		}
		return SanitizeFileName(string.IsNullOrEmpty(aircraft.unitName) ? TrimClone(aircraft.gameObject.name) : aircraft.unitName);
	}

	public static string GetAircraftName(UnitDefinition definition)
	{
		if (definition == null)
		{
			return "unknown";
		}
		return SanitizeFileName(string.IsNullOrEmpty(definition.jsonKey) ? definition.unitName : definition.jsonKey);
	}

	public static string TrimClone(string name)
	{
		return name.EndsWith("(Clone)", StringComparison.Ordinal) ? name.Substring(0, name.Length - 7) : name;
	}

	public static string SanitizeFileName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "unknown";
		}
		return (name.IndexOfAny(invalidChars) < 0) ? name : string.Join("_", name.Split(invalidChars));
	}

	private static void CheckSchema()
	{
		if (schemaChecked)
		{
			return;
		}
		schemaChecked = true;
		string path = Path.Combine(RootDir, ".schema-version");
		try
		{
			string stamp = (File.Exists(path) ? File.ReadAllText(path).Trim() : "(none)");
			if (stamp != SchemaStamp)
			{
				Directory.CreateDirectory(RootDir);
				File.WriteAllText(path, SchemaStamp);
				forceRegenerate = true;
				LoadoutInjectorPlugin.Log.LogInfo("[StationJson] Schema " + stamp + " -> " + SchemaStamp + ": regenerating preset-loadout in place.");
			}
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[StationJson] Schema check failed, keeping existing jsons: " + ex.Message);
		}
	}

	public static Dictionary<int, List<WeaponMount>> GetLoadout(Aircraft aircraft)
	{
		string aircraftName = GetAircraftName(aircraft);
		if (loadouts.TryGetValue(aircraftName, out var stations))
		{
			return stations;
		}
		
		CheckSchema();
		HardpointDictionary.Generate();
		stations = new Dictionary<int, List<WeaponMount>>();
		loadouts[aircraftName] = stations;
		HardpointSet[] hardpointSets = GetHardpointSets(aircraft);
		if (hardpointSets == null)
		{
			return stations;
		}
		bool regenerate = forceRegenerate && EncyclopediaReady && regenerated.Add(aircraftName);
		for (int i = 0; i < hardpointSets.Length; i++)
		{
			HardpointSet hardpointSet = hardpointSets[i];
			if (hardpointSet == null)
			{
				continue;
			}
			string stationDir = GetStationDir(aircraftName, i);
			Directory.CreateDirectory(stationDir);
			string[] files = Directory.GetFiles(stationDir, "*.json");
			if (files.Length == 0 || regenerate)
			{
				WriteDefault(stationDir, i, hardpointSet, files);
			}
			List<WeaponMount> mounts = ReadStation(stationDir);
			if (mounts.Count > 0)
			{
				stations[i] = mounts;
			}
		}
		if (aircraft.definition != null)
		{
			try
			{
				PresetIO.DumpVanilla(aircraft.definition, force: false);
			}
			catch (Exception ex)
			{
				LoadoutInjectorPlugin.Log.LogError("[StationJson] Vanilla preset seed failed: " + ex);
			}
		}
		if (LoadoutInjectorPlugin.DebugLogging.Value)
		{
			LoadoutInjectorPlugin.Log.LogInfo($"[StationJson] Cached {stations.Count} stations for {aircraftName}");
		}
		return stations;
	}

	public static void ExtractAllAircraft()
	{
		if (Encyclopedia.i == null || Encyclopedia.i.aircraft == null || !EncyclopediaReady)
		{
			return;
		}
		HardpointDictionary.Suspended = true;
		try
		{
			foreach (AircraftDefinition definition in Encyclopedia.i.aircraft)
			{
				Aircraft aircraft = GetPrefabAircraft(definition);
				if (aircraft == null)
				{
					continue;
				}
				try
				{
					GetLoadout(aircraft);
				}
				catch (Exception ex)
				{
					LoadoutInjectorPlugin.Log.LogError("[StationJson] Extraction failed for " + definition.jsonKey + ": " + ex);
				}
			}
		}
		finally
		{
			HardpointDictionary.Suspended = false;
		}
		HardpointDictionary.Generate();
	}

	public static Aircraft GetPrefabAircraft(AircraftDefinition definition)
	{
		return (definition == null || definition.unitPrefab == null) ? null : definition.unitPrefab.GetComponent<Aircraft>();
	}

	public static HardpointSet[] GetHardpointSets(Aircraft aircraft)
	{
		return (aircraft == null || aircraft.weaponManager == null) ? null : aircraft.weaponManager.hardpointSets;
	}

	private static string GetStationDir(string aircraftName, int index)
	{
		return Path.Combine(RootDir, aircraftName, "weaponstation" + index);
	}

	private static Options ReadOptions(string path)
	{
		return JsonUtility.FromJson<Options>(File.ReadAllText(path)) ?? new Options();
	}

	private static void WriteOptions(string path, Options options)
	{
		File.WriteAllText(path, JsonUtility.ToJson(options, prettyPrint: true));
	}

	private static void WriteDefault(string stationDir, int index, HardpointSet hardpointSet, string[] oldFiles)
	{
		string path = Path.Combine(stationDir, (string.IsNullOrEmpty(hardpointSet.name) ? ("weaponstation" + index) : SanitizeFileName(hardpointSet.name)) + ".json");
		Options options = new Options();
		options.allowedWeapons.AddRange(GetPristineKeys(hardpointSet));
		try
		{
			foreach (string oldFile in oldFiles)
			{
				if (!string.Equals(oldFile, path, StringComparison.OrdinalIgnoreCase))
				{
					File.Delete(oldFile);
				}
			}
			WriteOptions(path, options);
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[StationJson] Error generating " + path + ": " + ex.Message);
		}
	}

	private static List<WeaponMount> ReadStation(string stationDir)
	{
		List<WeaponMount> mounts = new List<WeaponMount>();
		foreach (string path in Directory.GetFiles(stationDir, "*.json"))
		{
			try
			{
				foreach (string key in ReadOptions(path).allowedWeapons)
				{
					WeaponMount mount = MountLookup.ResolveOrWarn(key, path);
					if (mount != null && !mounts.Contains(mount))
					{
						mounts.Add(mount);
					}
				}
			}
			catch (Exception ex)
			{
				LoadoutInjectorPlugin.Log.LogError("[StationJson] Failed to parse " + path + ": " + ex.Message);
			}
		}
		return mounts;
	}

	public static List<WeaponMount> GetPristineOptions(HardpointSet hardpointSet)
	{
		return pristineOptions.GetValue(hardpointSet, (HardpointSet set) => new List<WeaponMount>(set.weaponOptions ?? new List<WeaponMount>()));
	}

	private static IEnumerable<string> GetPristineKeys(HardpointSet hardpointSet)
	{
		return GetPristineOptions(hardpointSet).Where((WeaponMount mount) => mount != null).Select(MountLookup.PreferredKey).Distinct();
	}

	
	
	public static List<WeaponMount> BuildWhitelist(HardpointSet hardpointSet, List<WeaponMount> allowed)
	{
		if (allowed == null || allowed.Count == 0)
		{
			return null;
		}
		List<WeaponMount> pristine = GetPristineOptions(hardpointSet);
		List<WeaponMount> whitelist = new List<WeaponMount>(allowed.Count + 1);
		bool hasCargo = false;
		foreach (WeaponMount mount in LoadoutInjectorPlugin.StrictWhitelist.Value ? allowed : pristine.Union(allowed))
		{
			
			if (mount != null && !(mount.Cargo && hasCargo))
			{
				hasCargo |= mount.Cargo;
				whitelist.Add(mount);
			}
		}
		if (whitelist.Count == 0)
		{
			return null;
		}
		if (pristine.Count > 0 && pristine[0] == null)
		{
			whitelist.Insert(0, null);
		}
		return whitelist;
	}

	public static bool IsMountAllowed(Dictionary<int, List<WeaponMount>> stations, int index, WeaponMount mount)
	{
		return mount == null || !LoadoutInjectorPlugin.StrictWhitelist.Value || !stations.TryGetValue(index, out var allowed) || allowed.Contains(mount);
	}

	public static void Inject(WeaponManager weaponManager)
	{
		if (weaponManager == null || weaponManager.hardpointSets == null)
		{
			return;
		}
		Aircraft aircraft = MenuRefs.AircraftOf(weaponManager);
		if (aircraft == null || aircraft == SnapshotAircraft)
		{
			return;
		}
		foreach (KeyValuePair<int, List<WeaponMount>> station in GetLoadout(aircraft))
		{
			HardpointSet hardpointSet = ((station.Key < weaponManager.hardpointSets.Length) ? weaponManager.hardpointSets[station.Key] : null);
			List<WeaponMount> whitelist = ((hardpointSet == null) ? null : BuildWhitelist(hardpointSet, station.Value));
			if (whitelist != null)
			{
				hardpointSet.weaponOptions = whitelist;
			}
		}
	}

	
	public static List<WeaponMount> GetWhitelist(HardpointSet hardpointSet)
	{
		if (whitelistCache.TryGetValue(hardpointSet, out var whitelist))
		{
			return whitelist;
		}
		if (hardpointSet.hardpoints != null && hardpointSet.hardpoints.Count > 0 && hardpointSet.hardpoints[0].part != null)
		{
			
			UnitPart part = hardpointSet.hardpoints[0].part;
			Aircraft aircraft = (part.parentUnit as Aircraft) ?? part.GetComponentInParent<Aircraft>();
			int index = ((aircraft == null) ? (-1) : IndexOf(aircraft.weaponManager, hardpointSet));
			if (index >= 0)
			{
				GetLoadout(aircraft).TryGetValue(index, out var mounts);
				whitelist = BuildWhitelist(hardpointSet, mounts);
			}
		}
		whitelist = whitelist ?? new List<WeaponMount>();
		whitelistCache.Add(hardpointSet, whitelist);
		return whitelist;
	}

	public static int IndexOf(WeaponManager weaponManager, HardpointSet hardpointSet)
	{
		return (weaponManager == null || weaponManager.hardpointSets == null) ? (-1) : Array.IndexOf(weaponManager.hardpointSets, hardpointSet);
	}

	public static bool IsSnapshotStation(HardpointSet hardpointSet)
	{
		return SnapshotAircraft != null && IndexOf(SnapshotAircraft.weaponManager, hardpointSet) >= 0;
	}

	private static string[] GetStationFiles(Aircraft aircraft, int index)
	{
		string stationDir = GetStationDir(GetAircraftName(aircraft), index);
		string[] files = (Directory.Exists(stationDir) ? Directory.GetFiles(stationDir, "*.json") : new string[0]);
		Array.Sort(files, StringComparer.OrdinalIgnoreCase);
		return files;
	}

	public static HashSet<WeaponMount> GetListedMounts(Aircraft aircraft, int index)
	{
		HashSet<WeaponMount> listed = new HashSet<WeaponMount>(GetStationFiles(aircraft, index).SelectMany((string path) => ReadOptions(path).allowedWeapons).Select(MountLookup.Resolve));
		listed.RemoveWhere((WeaponMount mount) => mount == null);
		return listed;
	}

	
	public static bool AddToStation(Aircraft aircraft, int index, WeaponMount mount, out string failReason)
	{
		failReason = null;
		HashSet<WeaponMount> listed = GetListedMounts(aircraft, index);
		if (listed.Contains(mount))
		{
			return false;
		}
		if (mount.Cargo && listed.Any((WeaponMount other) => other.Cargo))
		{
			failReason = "already has a cargo mount";
			return false;
		}
		string[] files = GetStationFiles(aircraft, index);
		if (files.Length == 0)
		{
			failReason = "no station json";
			return false;
		}
		Options options = ReadOptions(files[0]);
		string key = MountLookup.PreferredKey(mount);
		if (listed.Count == 0)
		{
			
			options.allowedWeapons.AddRange(GetPristineKeys(aircraft.weaponManager.hardpointSets[index]).Where((string other) => other != key));
		}
		options.allowedWeapons.Add(key);
		WriteOptions(files[0], options);
		return true;
	}

	public static void RemoveFromStation(Aircraft aircraft, int index, WeaponMount mount)
	{
		foreach (string path in GetStationFiles(aircraft, index))
		{
			Options options = ReadOptions(path);
			if (options.allowedWeapons.RemoveAll((string key) => MountLookup.Resolve(key) == mount) > 0)
			{
				WriteOptions(path, options);
			}
		}
	}
}
