using System;
using System.Collections.Generic;
using System.Linq;

namespace LoadoutInjector;

[Serializable]
public class PresetData
{
	public float Fuel = 1f;

	public string Livery = "";

	public int Vanilla;

	
	public List<string> Stations = new List<string>();

	
	public List<string> Cargo = new List<string>();

	
	public List<string> Hardpoints = new List<string>();

	public void AddStation(string stationKey, WeaponMount mount, List<string> cargoUnits)
	{
		string mountKey = ((mount == null) ? "" : MountLookup.PreferredKey(mount));
		Hardpoints.Add(mountKey);
		Stations.Add(stationKey + "=" + mountKey);
		if (cargoUnits != null && cargoUnits.Count > 0)
		{
			Cargo.Add(stationKey + "=" + string.Join(",", cargoUnits));
		}
	}

	public string GetMountKey(HardpointSet[] hardpointSets, int index)
	{
		if (Stations.Count > 0)
		{
			return Find(Stations, hardpointSets, index) ?? "";
		}
		return (index < Hardpoints.Count) ? Hardpoints[index] : "";
	}

	public List<string> GetCargoUnits(HardpointSet[] hardpointSets, int index)
	{
		return SplitUnits(Find(Cargo, hardpointSets, index));
	}

	public static List<string> SplitUnits(string units)
	{
		return (units ?? "").Split(',').Select((string unit) => unit.Trim()).Where((string unit) => unit.Length > 0).ToList();
	}

	private static string Find(List<string> entries, HardpointSet[] hardpointSets, int index)
	{
		return Find(entries, GetStationKey(hardpointSets, index)) ?? Find(entries, hardpointSets[index]?.name);
	}

	private static string Find(List<string> entries, string stationKey)
	{
		string prefix = stationKey + "=";
		return entries.FindLast((string entry) => entry.StartsWith(prefix, StringComparison.Ordinal))?.Substring(prefix.Length);
	}

	
	public static string GetStationKey(HardpointSet[] hardpointSets, int index)
	{
		string name = hardpointSets[index]?.name;
		if (string.IsNullOrEmpty(name))
		{
			return "#" + index;
		}
		return (hardpointSets.Count((HardpointSet set) => set != null && set.name == name) > 1) ? (name + "#" + index) : name;
	}
}
