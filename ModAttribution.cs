using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace LoadoutInjector;



public static class ModAttribution
{
	public const string Vanilla = "vanilla";

	private const string LoaderGuid = "com.nikkorap.blueprinter";

	private static HashSet<int> vanillaMounts;

	private static Dictionary<string, int> vanillaStationCounts;

	private static Dictionary<string, string> bundleOwners;

	private static string codeModLabel;

	public static void ClearCache()
	{
		bundleOwners = null;
	}

	public static void CaptureBaseline(Encyclopedia encyclopedia)
	{
		if (vanillaMounts != null)
		{
			return;
		}
		vanillaMounts = new HashSet<int>(Resources.FindObjectsOfTypeAll<WeaponMount>().Select((WeaponMount mount) => mount.GetInstanceID()));
		vanillaStationCounts = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (AircraftDefinition definition in encyclopedia.aircraft)
		{
			if (definition == null || definition.unitPrefab == null || GetDefinitionOwner(definition) != null)
			{
				continue;
			}
			WeaponManager weaponManager = definition.unitPrefab.GetComponentInChildren<WeaponManager>(includeInactive: true);
			if (weaponManager != null && weaponManager.hardpointSets != null)
			{
				vanillaStationCounts[GetKey(definition)] = weaponManager.hardpointSets.Length;
			}
		}
		if (LoadoutInjectorPlugin.DebugLogging.Value)
		{
			LoadoutInjectorPlugin.Log.LogInfo($"[Attribution] Vanilla baseline: {vanillaMounts.Count} mounts, {vanillaStationCounts.Count} aircraft.");
		}
	}

	public static string OwnerOf(WeaponMount mount)
	{
		string owner = GetBundleOwner(mount.name);
		if (owner != null)
		{
			return owner;
		}
		return (vanillaMounts == null || vanillaMounts.Contains(mount.GetInstanceID())) ? Vanilla : GetCodeModLabel();
	}

	public static string OwnerOfStation(Aircraft aircraft, int index, HardpointSet hardpointSet)
	{
		string owner = GetDefinitionOwner(aircraft.definition) ?? GetBundleOwner(StationJson.TrimClone(aircraft.gameObject.name));
		if (owner != null)
		{
			return owner;
		}
		if (HasModdedHardpoint(hardpointSet))
		{
			return GetCodeModLabel();
		}
		if (vanillaStationCounts == null || (vanillaStationCounts.TryGetValue(GetKey(aircraft.definition), out var count) && index < count))
		{
			return Vanilla;
		}
		return GetCodeModLabel();
	}

	private static string GetKey(UnitDefinition definition)
	{
		if (definition == null)
		{
			return "unknown";
		}
		return string.IsNullOrEmpty(definition.jsonKey) ? (definition.unitName ?? "unknown") : definition.jsonKey;
	}

	private static string GetDefinitionOwner(UnitDefinition definition)
	{
		if (definition == null)
		{
			return null;
		}
		return GetBundleOwner(definition.jsonKey) ?? GetBundleOwner(definition.name) ?? ((definition.unitPrefab == null) ? null : GetBundleOwner(definition.unitPrefab.name));
	}

	private static string GetBundleOwner(string assetName)
	{
		
		if (string.IsNullOrEmpty(assetName) || (bundleOwners == null && Encyclopedia.i == null))
		{
			return null;
		}
		bundleOwners = bundleOwners ?? ScanBundles();
		return (bundleOwners != null && bundleOwners.TryGetValue(assetName, out var owner)) ? owner : null;
	}

	
	private static Dictionary<string, string> ScanBundles()
	{
		Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
			{
				if (bundle == null || bundle.isStreamedSceneAssetBundle)
				{
					continue;
				}
				string label = GetBundleLabel(bundle.name);
				foreach (string assetPath in bundle.GetAllAssetNames())
				{
					owners[Path.GetFileNameWithoutExtension(assetPath)] = label;
				}
			}
		}
		catch (Exception ex)
		{
			if (LoadoutInjectorPlugin.DebugLogging.Value)
			{
				LoadoutInjectorPlugin.Log.LogWarning("[Attribution] Bundle scan deferred: " + ex.Message);
			}
			return null;
		}
		return (owners.Count == 0) ? null : owners;
	}

	
	private static string GetBundleLabel(string bundleName)
	{
		if (string.IsNullOrEmpty(bundleName))
		{
			return "unnamed bundle";
		}
		string token = Simplify(bundleName);
		List<string> guids = Chainloader.PluginInfos.Values.Where((PluginInfo plugin) => plugin?.Metadata != null && (SharesPrefix(token, Path.GetFileNameWithoutExtension(plugin.Location)) || SharesPrefix(token, plugin.Metadata.Name))).Select((PluginInfo plugin) => plugin.Metadata.GUID).Distinct().ToList();
		return (guids.Count == 1) ? (guids[0] + " (" + bundleName + ")") : bundleName;
	}

	private static bool SharesPrefix(string token, string name)
	{
		name = Simplify(name);
		return token.Length >= 4 && name.Length >= 4 && (name.StartsWith(token, StringComparison.Ordinal) || token.StartsWith(name, StringComparison.Ordinal));
	}

	private static string Simplify(string name)
	{
		return new string((name ?? "").ToLowerInvariant().Where((char c) => c >= 'a' && c <= 'z').ToArray());
	}

	
	private static string GetCodeModLabel()
	{
		if (codeModLabel != null)
		{
			return codeModLabel;
		}
		List<string> owners = new List<string>();
		foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(Encyclopedia)).Where((MethodInfo m) => m.Name == "AfterLoad"))
		{
			Patches patches = Harmony.GetPatchInfo(method);
			if (patches != null)
			{
				owners.AddRange(patches.Prefixes.Concat(patches.Postfixes).Select((Patch patch) => patch.owner));
			}
		}
		owners = owners.Distinct().Where((string guid) => guid != LoadoutInjectorPlugin.PluginGuid && guid != LoaderGuid).Select(Describe).ToList();
		codeModLabel = owners.Count switch
		{
			0 => "modded(code)", 
			1 => owners[0], 
			_ => "modded(code; candidates: " + string.Join("|", owners) + ")", 
		};
		return codeModLabel;
	}

	private static string Describe(string guid)
	{
		return Chainloader.PluginInfos.TryGetValue(guid, out var plugin) ? (guid + " (" + plugin.Metadata.Name + ")") : guid;
	}

	
	private static bool HasModdedHardpoint(HardpointSet hardpointSet)
	{
		return hardpointSet.hardpoints != null && hardpointSet.hardpoints.Exists((Hardpoint hardpoint) => hardpoint?.transform != null && IsGuidName(hardpoint.transform.name));
	}

	private static bool IsGuidName(string name)
	{
		const string prefix = "Hardpoint_";
		return name.Length == prefix.Length + 8 && name.StartsWith(prefix, StringComparison.Ordinal) && name.Skip(prefix.Length).All(Uri.IsHexDigit);
	}
}
