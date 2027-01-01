using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LoadoutInjector;

public static class EventContent
{
	[Serializable]
	private class Overrides
	{
		public List<string> lockToEvent = new List<string>();

		public List<string> unlockFromEvent = new List<string>();
	}

	private static readonly AccessTools.FieldRef<WeaponMount, bool> isEventContent = AccessTools.FieldRefAccess<WeaponMount, bool>("isEventContent");

	private static readonly Dictionary<WeaponMount, bool> originals = new Dictionary<WeaponMount, bool>();

	private static string FilePath => Path.Combine(StationJson.RootDir, "eventcontent.json");

	public static bool IsEvent(WeaponMount mount)
	{
		return isEventContent(mount);
	}

	public static bool IsEventOriginally(WeaponMount mount)
	{
		return originals.TryGetValue(mount, out var value) ? value : isEventContent(mount);
	}

	public static void Apply()
	{
		foreach (KeyValuePair<WeaponMount, bool> original in originals)
		{
			if (original.Key != null)
			{
				isEventContent(original.Key) = original.Value;
			}
		}
		originals.Clear();
		try
		{
			Overrides overrides = Read();
			SetAll(overrides.lockToEvent, value: true);
			SetAll(overrides.unlockFromEvent, value: false);
		}
		catch (Exception ex)
		{
			LoadoutInjectorPlugin.Log.LogError("[EventContent] Failed to apply " + FilePath + ": " + ex.Message);
		}
	}

	public static void SetOverride(WeaponMount mount, bool value)
	{
		Overrides overrides = Read();
		overrides.lockToEvent.RemoveAll((string key) => MountLookup.Resolve(key) == mount);
		overrides.unlockFromEvent.RemoveAll((string key) => MountLookup.Resolve(key) == mount);
		if (value != IsEventOriginally(mount))
		{
			(value ? overrides.lockToEvent : overrides.unlockFromEvent).Add(MountLookup.PreferredKey(mount));
		}
		File.WriteAllText(FilePath, JsonUtility.ToJson(overrides, prettyPrint: true));
	}

	private static Overrides Read()
	{
		Overrides overrides = (File.Exists(FilePath) ? JsonUtility.FromJson<Overrides>(File.ReadAllText(FilePath)) : null);
		return overrides ?? new Overrides();
	}

	private static void SetAll(List<string> keys, bool value)
	{
		foreach (string key in keys)
		{
			WeaponMount mount = MountLookup.ResolveOrWarn(key, FilePath);
			if (mount != null)
			{
				originals.TryAdd(mount, isEventContent(mount));
				isEventContent(mount) = value;
			}
		}
	}
}
