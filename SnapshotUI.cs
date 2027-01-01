using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LoadoutInjector;


public static class SnapshotUI
{
	private struct Item
	{
		public WeaponMount Mount;

		public bool Vanilla;

		public string Placement;

		public string Stats;

		public string Search;
	}

	private const float width = 510f;

	private const float rowHeight = 24f;

	private const float listHeight = 340f;

	private static readonly string[] filters = new string[4] { "All", "Vanilla", "Modded", "In station" };

	private static readonly List<Item> items = new List<Item>();

	private static readonly List<Item> shownItems = new List<Item>();

	private static HashSet<WeaponMount> listedMounts = new HashSet<WeaponMount>();

	private static Aircraft aircraft;

	private static WeaponMount[] savedMounts;

	private static int station;

	private static int filter;

	private static string search = "";

	private static string status = "";

	private static bool filterChanged;

	private static Vector2 scroll;

	private static Action pendingAction;

	private static HardpointSet[] HardpointSets => aircraft.weaponManager.hardpointSets;

	private static LoadoutSelector LoadoutSelector => MenuRefs.LoadoutSelector(PresetMenuUI.Menu);

	private static float TabsHeight => Mathf.Ceil((float)HardpointSets.Length / 2f) * rowHeight;

	public static void Reset()
	{
		aircraft = null;
		pendingAction = null;
		StationJson.SnapshotAircraft = null;
	}

	public static void Draw()
	{
		if (aircraft != null && MenuRefs.PreviewAircraft(PresetMenuUI.Menu) != aircraft)
		{
			Reset();
		}
		
		if (pendingAction != null && Event.current.type == EventType.Layout)
		{
			Action action = pendingAction;
			pendingAction = null;
			try
			{
				action();
			}
			catch (Exception ex)
			{
				status = "Failed, see log.";
				LoadoutInjectorPlugin.Log.LogError("[Snapshot] " + ex);
			}
		}
		if (aircraft != null)
		{
			GUI.Window(2083, new Rect(10f, (float)Screen.height * 0.1f, width, TabsHeight + listHeight + 130f), DrawWindow, "SNAPSHOT");
		}
		else if (GUI.Button(new Rect(10f, (float)Screen.height * 0.2f, 100f, 28f), "SNAPSHOT"))
		{
			pendingAction = Open;
		}
	}

	private static WeaponMount[] GetSelected()
	{
		return MenuRefs.WeaponSelectors(LoadoutSelector).Select((WeaponSelector selector) => selector.GetValue()).ToArray();
	}

	private static void Open()
	{
		Aircraft preview = MenuRefs.PreviewAircraft(PresetMenuUI.Menu);
		if (StationJson.GetHardpointSets(preview) == null)
		{
			return;
		}
		aircraft = preview;
		StationJson.SnapshotAircraft = preview;
		foreach (HardpointSet hardpointSet in HardpointSets)
		{
			StationJson.GetPristineOptions(hardpointSet);
		}
		savedMounts = GetSelected();
		status = "";
		items.Clear();
		foreach (WeaponMount mount in MountLookup.GetAll().Where((WeaponMount m) => !string.IsNullOrEmpty(m.mountName)).OrderBy((WeaponMount m) => m.mountName, StringComparer.OrdinalIgnoreCase))
		{
			string owner = ModAttribution.OwnerOf(mount);
			items.Add(new Item
			{
				Mount = mount,
				Vanilla = owner == ModAttribution.Vanilla,
				Placement = MountLookup.GetPlacement(mount),
				Stats = $"x{mount.ammo}  {mount.mass:0}kg  {owner}",
				Search = (mount.mountName + " " + mount.jsonKey + " " + mount.name).ToLowerInvariant()
			});
		}
		SelectStation(0);
	}

	
	public static void Close()
	{
		if (aircraft == null)
		{
			return;
		}
		Aircraft preview = aircraft;
		HardpointSet[] hardpointSets = HardpointSets;
		WeaponMount[] mounts = GetSelected();
		Reset();
		foreach (HardpointSet hardpointSet in hardpointSets)
		{
			hardpointSet.weaponOptions = new List<WeaponMount>(StationJson.GetPristineOptions(hardpointSet));
		}
		StationJson.Inject(preview.weaponManager);
		for (int i = 0; i < mounts.Length; i++)
		{
			if (mounts[i] != null && !hardpointSets[i].weaponOptions.Contains(mounts[i]))
			{
				mounts[i] = savedMounts[i];
			}
		}
		Apply(preview, mounts);
	}

	private static void Apply(Aircraft preview, WeaponMount[] mounts)
	{
		LoadoutSelector loadoutSelector = LoadoutSelector;
		loadoutSelector.ShowHardpoints();
		List<WeaponSelector> weaponSelectors = MenuRefs.WeaponSelectors(loadoutSelector);
		for (int i = 0; i < weaponSelectors.Count; i++)
		{
			weaponSelectors[i].SetValue(preview.weaponManager.hardpointSets[i].weaponOptions.Contains(mounts[i]) ? mounts[i] : null);
		}
		foreach (WeaponSelector weaponSelector in weaponSelectors)
		{
			weaponSelector.UpdateSymmetry();
		}
		loadoutSelector.UpdateWeapons(respawnWeapons: true);
		PresetMenuUI.Menu.StartCoroutine(PresetIO.RebuildWeaponsNextFrame(PresetMenuUI.Menu, preview));
	}

	
	private static void ApplyStations(WeaponMount[] mounts)
	{
		HardpointSet[] hardpointSets = HardpointSets;
		Dictionary<int, List<WeaponMount>> stations = StationJson.GetLoadout(aircraft);
		for (int i = 0; i < hardpointSets.Length; i++)
		{
			stations.TryGetValue(i, out var allowed);
			List<WeaponMount> options = StationJson.BuildWhitelist(hardpointSets[i], allowed) ?? new List<WeaponMount>(StationJson.GetPristineOptions(hardpointSets[i]));
			if (mounts[i] != null && !options.Contains(mounts[i]))
			{
				options.Add(mounts[i]);
			}
			hardpointSets[i].weaponOptions = options;
		}
		Apply(aircraft, mounts);
	}

	
	private static List<int> GetLinkedStations(WeaponMount[] mounts)
	{
		HardpointSet[] hardpointSets = HardpointSets;
		int partner = (hardpointSets[station].SymmetryWithPrev ? (station - 1) : ((station + 1 < hardpointSets.Length && hardpointSets[station + 1].SymmetryWithPrev) ? (station + 1) : station));
		List<int> linked = new List<int> { station };
		if (partner != station && mounts[partner] == mounts[station])
		{
			linked.Add(partner);
		}
		return linked;
	}

	private static void Equip(WeaponMount mount)
	{
		HardpointSet[] hardpointSets = HardpointSets;
		WeaponMount[] mounts = GetSelected();
		foreach (int index in GetLinkedStations(mounts))
		{
			HardpointSet hardpointSet = hardpointSets[index];
			if (!hardpointSet.weaponOptions.Contains(mount))
			{
				hardpointSet.weaponOptions = new List<WeaponMount>(hardpointSet.weaponOptions) { mount };
			}
			if (PresetIO.ResolveForStation(hardpointSet, MountLookup.PreferredKey(mount), LoadoutSelector, out var failReason) == null)
			{
				status = mount.mountName + ": " + (mount.NotAllowed(MissionManager.AllowEventContent) ? "event content is off in this mission (use EVT)" : failReason);
				return;
			}
			mounts[index] = mount;
		}
		status = "Equipped " + mount.mountName;
		Apply(aircraft, mounts);
	}

	private static void Snap()
	{
		int added = 0;
		string refused = "";
		WeaponMount[] mounts = GetSelected();
		for (int i = 0; i < mounts.Length; i++)
		{
			string failReason = null;
			if (mounts[i] != null && StationJson.AddToStation(aircraft, i, mounts[i], out failReason))
			{
				added++;
			}
			if (failReason != null)
			{
				
				refused += " " + HardpointSets[i].name + ": " + failReason + ".";
				continue;
			}
			savedMounts[i] = mounts[i];
		}
		StationJson.ClearCache(resetAttribution: false);
		SelectStation(station);
		ApplyStations(mounts);
		status = $"SNAP: {added} added." + refused;
	}

	private static void Remove(WeaponMount mount)
	{
		WeaponMount[] mounts = GetSelected();
		foreach (int index in GetLinkedStations(mounts))
		{
			StationJson.RemoveFromStation(aircraft, index, mount);
			mounts[index] = ((mounts[index] == mount) ? null : mounts[index]);
			savedMounts[index] = ((savedMounts[index] == mount) ? null : savedMounts[index]);
		}
		StationJson.ClearCache(resetAttribution: false);
		SelectStation(station);
		ApplyStations(mounts);
		status = ((listedMounts.Count == 0) ? "Station list is now empty: it falls back to vanilla." : ("Removed " + mount.mountName));
	}

	private static void ToggleEvent(WeaponMount mount)
	{
		WeaponMount[] mounts = GetSelected();
		EventContent.SetOverride(mount, !EventContent.IsEvent(mount));
		StationJson.ClearCache(resetAttribution: false);
		status = mount.mountName + (EventContent.IsEvent(mount) ? " is now event content" : " is no longer event content");
		Apply(aircraft, mounts);
	}

	private static void SelectStation(int index)
	{
		station = index;
		listedMounts = StationJson.GetListedMounts(aircraft, index);
		filterChanged = true;
	}

	private static bool IsShown(Item item, string query)
	{
		bool matchesFilter = filter switch
		{
			1 => item.Vanilla, 
			2 => !item.Vanilla, 
			3 => listedMounts.Contains(item.Mount), 
			_ => true, 
		};
		return matchesFilter && item.Search.Contains(query);
	}

	private static void DrawWindow(int id)
	{
		float inner = width - 16f;
		float half = inner / 2f;
		float y = 22f;
		DrawTabs(y, half);
		y += TabsHeight + 4f;
		string newSearch = GUI.TextField(new Rect(8f, y, inner, 22f), search, 64);
		y += 26f;
		int newFilter = GUI.Toolbar(new Rect(8f, y, inner, 22f), filter, filters);
		y += 26f;
		if (newSearch != search || newFilter != filter)
		{
			search = newSearch;
			filter = newFilter;
			scroll = Vector2.zero;
			filterChanged = true;
		}
		if (filterChanged && Event.current.type == EventType.Layout)
		{
			filterChanged = false;
			string query = search.Trim().ToLowerInvariant();
			shownItems.Clear();
			shownItems.AddRange(items.Where((Item item) => IsShown(item, query)));
		}
		Rect view = new Rect(0f, 0f, inner - 18f, (float)shownItems.Count * rowHeight);
		scroll = GUI.BeginScrollView(new Rect(8f, y, inner, listHeight), scroll, view);
		int first = Mathf.Max(0, (int)(scroll.y / rowHeight));
		int last = Mathf.Min(shownItems.Count, first + (int)(listHeight / rowHeight) + 2);
		for (int i = first; i < last; i++)
		{
			DrawRow(i, view.width);
		}
		GUI.EndScrollView();
		y += listHeight + 4f;
		GUI.Label(new Rect(8f, y, inner, 22f), status, UiTheme.Status);
		y += 24f;
		if (GUI.Button(new Rect(8f, y, half - 2f, 26f), "SNAP", UiTheme.Primary))
		{
			pendingAction = Snap;
		}
		if (GUI.Button(new Rect(8f + half, y, half - 2f, 26f), "Close"))
		{
			pendingAction = Close;
		}
	}

	private static void DrawTabs(float y, float tabWidth)
	{
		List<WeaponSelector> weaponSelectors = MenuRefs.WeaponSelectors(LoadoutSelector);
		for (int i = 0; i < HardpointSets.Length; i++)
		{
			WeaponMount mount = ((i < weaponSelectors.Count) ? weaponSelectors[i].GetValue() : null);
			Rect rect = new Rect(8f + (float)(i % 2) * tabWidth, y + (float)(i / 2) * rowHeight, tabWidth - 2f, rowHeight - 2f);
			if (GUI.Toggle(rect, i == station, HardpointSets[i].name + ": " + ((mount == null) ? "-" : mount.mountName), GUI.skin.button) && i != station)
			{
				int index = i;
				pendingAction = delegate
				{
					SelectStation(index);
				};
			}
		}
	}

	private static void DrawRow(int index, float rowWidth)
	{
		Item item = shownItems[index];
		WeaponMount mount = item.Mount;
		bool listed = listedMounts.Contains(mount);
		bool isEvent = EventContent.IsEvent(mount);
		float y = (float)index * rowHeight;
		float height = rowHeight - 2f;
		float mainWidth = rowWidth - 90f;
		if (GUI.Button(new Rect(0f, y, mainWidth, height), GUIContent.none, (index % 2 == 0) ? UiTheme.Row : UiTheme.RowAlt))
		{
			pendingAction = delegate
			{
				Equip(mount);
			};
		}
		GUI.Label(new Rect(6f, y, 30f, height), item.Placement, (item.Placement == "INT") ? UiTheme.Status : UiTheme.External);
		GUI.Label(new Rect(40f, y, mainWidth * 0.57f - 40f, height), mount.mountName, listed ? UiTheme.Listed : UiTheme.Name);
		GUI.Label(new Rect(mainWidth * 0.57f, y, mainWidth * 0.43f - 6f, height), item.Stats, UiTheme.Stats);
		if (GUI.Button(new Rect(rowWidth - 88f, y, 60f, height), isEvent ? "EVENT" : "evt", isEvent ? UiTheme.Selected : GUI.skin.button))
		{
			pendingAction = delegate
			{
				ToggleEvent(mount);
			};
		}
		if (listed && GUI.Button(new Rect(rowWidth - 26f, y, 26f, height), "-", UiTheme.Danger))
		{
			pendingAction = delegate
			{
				Remove(mount);
			};
		}
	}
}
