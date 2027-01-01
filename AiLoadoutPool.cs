using NuclearOption.SavedMission;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LoadoutInjector;

public static class AiLoadoutPool
{
	private static readonly Dictionary<string, List<StandardLoadout>> cache = new Dictionary<string, List<StandardLoadout>>(StringComparer.Ordinal);

	public static void ClearCache()
	{
		cache.Clear();
	}

	
	public static StandardLoadout Pick(AircraftDefinition definition, Aircraft prefab, FactionHQ hq)
	{
		WeaponManager weaponManager = prefab.weaponManager;
		Dictionary<int, List<WeaponMount>> stations = StationJson.GetLoadout(prefab);
		Dictionary<VehicleDefinition, int> cargoLookup = new Dictionary<VehicleDefinition, int>();
		List<StandardLoadout> candidates = new List<StandardLoadout>();
		if (definition.aircraftParameters != null && definition.aircraftParameters.StandardLoadouts != null)
		{
			foreach (StandardLoadout standardLoadout in definition.aircraftParameters.StandardLoadouts)
			{
				if (standardLoadout != null && !standardLoadout.disabled && standardLoadout.loadout != null && AllowedByHQ(standardLoadout, weaponManager, hq, cargoLookup) && AllowedByStations(standardLoadout.loadout, stations))
				{
					candidates.Add(standardLoadout);
				}
			}
		}
		foreach (StandardLoadout preset in GetPresets(definition, prefab))
		{
			
			if (AllowedByHQ(preset, weaponManager, hq, cargoLookup) && !candidates.Exists((StandardLoadout other) => IsSame(other.loadout, preset.loadout)))
			{
				candidates.Add(preset);
			}
		}
		if (candidates.Count == 0)
		{
			return null;
		}
		StandardLoadout picked = candidates[UnityEngine.Random.Range(0, candidates.Count)];
		if (LoadoutInjectorPlugin.DebugLogging.Value)
		{
			LoadoutInjectorPlugin.Log.LogInfo($"[AiLoadoutPool] {definition.unitName}: {candidates.Count} candidate(s), picked '{picked.Name}'.");
		}
		return picked;
	}

	private static bool AllowedByHQ(StandardLoadout standardLoadout, WeaponManager weaponManager, FactionHQ hq, Dictionary<VehicleDefinition, int> cargoLookup)
	{
		if (hq == null)
		{
			return true;
		}
		return standardLoadout.AllowedByHQ(weaponManager, hq) && standardLoadout.loadout.mounts.All((Loadout.Mount mount) => mount.MountType != MountType.Cargo || mount.CargoLoad == null || mount.CargoLoad.AvailableFromHQ(hq, cargoLookup));
	}

	private static bool AllowedByStations(Loadout loadout, Dictionary<int, List<WeaponMount>> stations)
	{
		for (int i = 0; i < loadout.mounts.Count; i++)
		{
			if (!StationJson.IsMountAllowed(stations, i, loadout.mounts[i].WeaponMount))
			{
				return false;
			}
		}
		return true;
	}

	private static bool IsSame(Loadout a, Loadout b)
	{
		if (a.mounts.Count != b.mounts.Count)
		{
			return false;
		}
		for (int i = 0; i < a.mounts.Count; i++)
		{
			if (a.mounts[i].WeaponMount != b.mounts[i].WeaponMount || !GetUnits(a.mounts[i]).SequenceEqual(GetUnits(b.mounts[i])))
			{
				return false;
			}
		}
		return true;
	}

	private static IEnumerable<string> GetUnits(Loadout.Mount mount)
	{
		return ((mount.MountType == MountType.Cargo) ? mount.CargoLoad?.CarriedUnits : null) ?? Enumerable.Empty<string>();
	}

	private static List<StandardLoadout> GetPresets(AircraftDefinition definition, Aircraft prefab)
	{
		string aircraftName = StationJson.GetAircraftName(definition);
		if (cache.TryGetValue(aircraftName, out var presets))
		{
			return presets;
		}
		presets = new List<StandardLoadout>();
		cache[aircraftName] = presets;
		string dir = PresetIO.GetAircraftDir(definition);
		if (!Directory.Exists(dir))
		{
			return presets;
		}
		HardpointSet[] hardpointSets = prefab.weaponManager.hardpointSets;
		Dictionary<int, List<WeaponMount>> stations = StationJson.GetLoadout(prefab);
		foreach (string path in Directory.GetFiles(dir, "*.preset"))
		{
			string name = Path.GetFileNameWithoutExtension(path);
			try
			{
				PresetData data = PresetIO.Read(path);
				if (TryCompose(data, hardpointSets, stations, out var loadout, out var failReason))
				{
					presets.Add(new StandardLoadout
					{
						Name = name,
						loadout = loadout,
						FuelRatio = PresetIO.GetFuel(data, definition)
					});
				}
				else if (LoadoutInjectorPlugin.DebugLogging.Value)
				{
					LoadoutInjectorPlugin.Log.LogInfo("[AiLoadoutPool] Dropped '" + name + "' for " + aircraftName + ": " + failReason);
				}
			}
			catch (Exception ex)
			{
				LoadoutInjectorPlugin.Log.LogWarning("[AiLoadoutPool] Could not compose " + path + ": " + ex.Message);
			}
		}
		return presets;
	}

	
	private static bool TryCompose(PresetData data, HardpointSet[] hardpointSets, Dictionary<int, List<WeaponMount>> stations, out Loadout loadout, out string failReason)
	{
		loadout = null;
		failReason = null;
		WeaponMount[] chosen = new WeaponMount[hardpointSets.Length];
		HashSet<int> precluded = new HashSet<int>();
		for (int i = 0; i < hardpointSets.Length; i++)
		{
			string key = ((hardpointSets[i] == null) ? null : data.GetMountKey(hardpointSets, i));
			if (string.IsNullOrEmpty(key))
			{
				continue;
			}
			chosen[i] = MountLookup.Resolve(key);
			if (chosen[i] == null || !StationJson.IsMountAllowed(stations, i, chosen[i]))
			{
				failReason = "'" + key + "' on " + hardpointSets[i].name + ((chosen[i] == null) ? " no longer exists" : " is not in its json");
				return false;
			}
			if (hardpointSets[i].precludingHardpointSets != null)
			{
				precluded.UnionWith(hardpointSets[i].precludingHardpointSets.Select((byte index) => (int)index));
			}
		}
		List<Loadout.Mount> mounts = new List<Loadout.Mount>(hardpointSets.Length);
		for (int i = 0; i < hardpointSets.Length; i++)
		{
			if (chosen[i] == null || precluded.Contains(i))
			{
				mounts.Add(Loadout.Mount.Empty);
			}
			else if (chosen[i].Cargo)
			{
				mounts.Add(new Loadout.Mount(chosen[i], new CargoLoad(data.GetCargoUnits(hardpointSets, i))));
			}
			else
			{
				mounts.Add(new Loadout.Mount(chosen[i]));
			}
		}
		loadout = new Loadout(mounts);
		return true;
	}
}
