using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace LoadoutInjector;

public static class HardpointDictionary
{
	private static readonly AccessTools.FieldRef<UnitDefinition, bool> isEventUnit = AccessTools.FieldRefAccess<UnitDefinition, bool>("isEventContent");

	private static int lastMountCount = -1;

	public static bool Suspended;

	public static void ClearCache()
	{
		lastMountCount = -1;
	}

	public static void Generate()
	{
		
		if (Suspended || Encyclopedia.i == null)
		{
			return;
		}
		List<WeaponMount> mounts = MountLookup.GetAll();
		if (mounts.Count == 0)
		{
			return;
		}
		if (!MountLookup.IsBuilt || mounts.Count != lastMountCount)
		{
			MountLookup.Build(mounts);
		}
		if (mounts.Count != lastMountCount)
		{
			lastMountCount = mounts.Count;
			if (LoadoutInjectorPlugin.WriteDictionary.Value && StationJson.EncyclopediaReady)
			{
				Write(mounts);
			}
		}
	}

	private static void Write(List<WeaponMount> mounts)
	{
		StringBuilder mountsCsv = new StringBuilder("owner,jsonKey,displayName,assetName,ammo,eventContent,placement\n");
		foreach (WeaponMount mount in mounts.OrderBy(MountLookup.JsonKey, StringComparer.Ordinal))
		{
			AppendRow(mountsCsv, ModAttribution.OwnerOf(mount), MountLookup.JsonKey(mount), mount.mountName, mount.name, mount.ammo, EventContent.IsEventOriginally(mount) ? 1 : 0, MountLookup.GetPlacement(mount));
		}
		try
		{
			StringBuilder stationsCsv = BuildStations(out int stationCount);
			Directory.CreateDirectory(StationJson.RootDir);
			File.WriteAllText(Path.Combine(StationJson.RootDir, "hardpointdictionary_mounts.csv"), mountsCsv.ToString());
			File.WriteAllText(Path.Combine(StationJson.RootDir, "hardpointdictionary_stations.csv"), stationsCsv.ToString());
			File.WriteAllText(Path.Combine(StationJson.RootDir, "hardpointdictionary_units.csv"), BuildUnits().ToString());
			File.Delete(Path.Combine(StationJson.RootDir, "hardpointdictionary.log"));
			if (LoadoutInjectorPlugin.DebugLogging.Value)
			{
				LoadoutInjectorPlugin.Log.LogInfo($"[Dictionary] Wrote {mounts.Count} mounts, {stationCount} stations.");
			}
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[Dictionary] Could not write: " + ex.Message);
		}
	}

	
	private static StringBuilder BuildStations(out int count)
	{
		count = 0;
		StringBuilder csv = new StringBuilder("aircraft,index,name,symmetryName,hardpointCount,precluding,owner,cargoWidth,cargoHeight,cargoLength,cargoMassLimit\n");
		foreach (Aircraft aircraft in Encyclopedia.i.aircraft.Select(StationJson.GetPrefabAircraft).Where((Aircraft prefab) => prefab != null).OrderBy(StationJson.GetAircraftName, StringComparer.Ordinal))
		{
			HardpointSet[] hardpointSets = aircraft.GetComponentInChildren<WeaponManager>(includeInactive: true)?.hardpointSets;
			for (int i = 0; hardpointSets != null && i < hardpointSets.Length; i++)
			{
				HardpointSet hardpointSet = hardpointSets[i];
				if (hardpointSet != null)
				{
					string precluding = ((hardpointSet.precludingHardpointSets == null) ? null : string.Join(",", hardpointSet.precludingHardpointSets));
					AppendRow(csv, StationJson.GetAircraftName(aircraft), i, hardpointSet.name, hardpointSet.SymmetryName, hardpointSet.hardpoints?.Count ?? 0, precluding, ModAttribution.OwnerOfStation(aircraft, i, hardpointSet), hardpointSet.dimensions.x, hardpointSet.dimensions.y, hardpointSet.dimensions.z, hardpointSet.massLimit);
					count++;
				}
			}
		}
		return csv;
	}

	
	private static StringBuilder BuildUnits()
	{
		StringBuilder csv = new StringBuilder("jsonKey,displayName,code,mass,width,height,length,airdroppable,eventContent\n");
		foreach (UnitDefinition unit in Encyclopedia.Lookup.Values.Where((UnitDefinition u) => u != null && u.IsAllowed(includeEventContent: true) && u.mass > 0f).Distinct().OrderBy((UnitDefinition u) => u.jsonKey, StringComparer.Ordinal))
		{
			if (!(unit is MissileDefinition || unit is BuildingDefinition || unit is SceneryDefinition || unit is AircraftDefinition))
			{
				AppendRow(csv, unit.jsonKey, unit.unitName, unit.code, unit.mass, unit.width, unit.height, unit.length, unit.IsAirdroppable ? 1 : 0, isEventUnit(unit) ? 1 : 0);
			}
		}
		return csv;
	}

	private static void AppendRow(StringBuilder csv, params object[] fields)
	{
		csv.Append(string.Join(",", fields.Select(Escape))).Append('\n');
	}

	private static string Escape(object field)
	{
		
		string text = Convert.ToString(field, CultureInfo.InvariantCulture) ?? "";
		return (text.IndexOfAny(new char[4] { '"', ',', '\n', '\r' }) < 0) ? text : ("\"" + text.Replace("\"", "\"\"") + "\"");
	}
}
