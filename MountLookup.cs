using System;
using System.Collections.Generic;
using UnityEngine;

namespace LoadoutInjector;

public static class MountLookup
{
	private static Dictionary<string, WeaponMount> index;

	private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

	public static bool IsBuilt => index != null;

	public static void ClearCache()
	{
		index = null;
		warned.Clear();
	}

	public static List<WeaponMount> GetAll()
	{
		List<WeaponMount> mounts = new List<WeaponMount>();
		HashSet<int> seen = new HashSet<int>();
		if (Encyclopedia.i != null && Encyclopedia.i.weaponMounts != null)
		{
			AddUnique(Encyclopedia.i.weaponMounts, mounts, seen);
		}
		if (Encyclopedia.WeaponLookup != null)
		{
			AddUnique(Encyclopedia.WeaponLookup.Values, mounts, seen);
		}
		AddUnique(Resources.FindObjectsOfTypeAll<WeaponMount>(), mounts, seen);
		return mounts;
	}

	private static void AddUnique(IEnumerable<WeaponMount> source, List<WeaponMount> mounts, HashSet<int> seen)
	{
		foreach (WeaponMount mount in source)
		{
			if (mount != null && seen.Add(mount.GetInstanceID()))
			{
				mounts.Add(mount);
			}
		}
	}

	
	public static void Build(List<WeaponMount> mounts)
	{
		index = new Dictionary<string, WeaponMount>(mounts.Count * 2, StringComparer.Ordinal);
		foreach (WeaponMount mount in mounts)
		{
			if (!string.IsNullOrEmpty(mount.name))
			{
				index[mount.name] = mount;
			}
			if (!string.IsNullOrEmpty(mount.jsonKey))
			{
				index[mount.jsonKey] = mount;
			}
		}
	}

	public static WeaponMount Resolve(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (index == null)
		{
			Build(GetAll());
		}
		if (index.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		if (Encyclopedia.WeaponLookup != null && Encyclopedia.WeaponLookup.TryGetValue(key, out value))
		{
			return value;
		}
		return Resources.Load<WeaponMount>(key);
	}

	public static WeaponMount ResolveOrWarn(string key, string path)
	{
		WeaponMount mount = Resolve(key);
		if (mount == null && warned.Add(key))
		{
			LoadoutInjectorPlugin.Log.LogWarning("[StationJson] Could not resolve mount '" + key + "' in " + path);
		}
		return mount;
	}

	public static string JsonKey(WeaponMount mount)
	{
		return string.IsNullOrEmpty(mount.jsonKey) ? mount.name : mount.jsonKey;
	}

	
	public static string PreferredKey(WeaponMount mount)
	{
		return HasStaleKey(mount) ? mount.name : JsonKey(mount);
	}

	
	public static string GetPlacement(WeaponMount mount)
	{
		if (mount.Cargo || mount.Troops || mount.tailHook || mount.slingloadHook)
		{
			return "";
		}
		return (mount.RCS == 0f && !mount.turret) ? "INT" : "EXT";
	}

	private static bool HasStaleKey(WeaponMount mount)
	{
		int count = TrailingCount(JsonKey(mount));
		return mount.ammo > 0 && count >= 0 && count != mount.ammo && TrailingCount(mount.name) == mount.ammo;
	}

	
	private static int TrailingCount(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return -1;
		}
		int end = name.Length - 1;
		while (end >= 1)
		{
			if (!IsDigit(name[end]))
			{
				end--;
				continue;
			}
			int start = end;
			while (start > 0 && IsDigit(name[start - 1]))
			{
				start--;
			}
			if (start > 0 && (name[start - 1] == 'x' || name[start - 1] == 'X'))
			{
				int count = 0;
				for (int j = start; j <= end; j++)
				{
					count = count * 10 + (name[j] - '0');
				}
				return count;
			}
			end = start - 1;
		}
		return -1;
	}

	private static bool IsDigit(char c)
	{
		return c >= '0' && c <= '9';
	}
}
