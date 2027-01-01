using System.Collections.Generic;
using UnityEngine;

namespace LoadoutInjector;

public static class PresetMenuUI
{
	public static AircraftSelectionMenu Menu;

	private static bool dirty;

	private static bool editing;

	private static bool confirmDelete;

	private static string selected = "";

	private static string nameField = "";

	private static string unitName = "";

	private static string tooltip = "";

	private static float height;

	private static List<string> presets = new List<string>();

	
	private static readonly List<GUIContent> presetContents = new List<GUIContent>();

	private static readonly HashSet<string> vanillaPresets = new HashSet<string>();

	public static bool IsOpen => Menu != null && Menu.isActiveAndEnabled;

	public static void Attach(AircraftSelectionMenu menu)
	{
		Menu = menu;
		dirty = true;
	}

	public static void SetDirty()
	{
		dirty = true;
	}

	public static void Draw()
	{
		AircraftDefinition definition = Menu.GetSelectedType();
		if (definition == null)
		{
			return;
		}
		if (dirty || unitName != definition.unitName)
		{
			Refresh(definition);
		}
		float width = (editing ? 420f : 180f);
		Rect rect = new Rect((float)Screen.width - width - 5f, (float)Screen.height * 0.2f, width, height);
		GUI.Window(2082, rect, DrawWindow, "Loadout Presets");
		if (!string.IsNullOrEmpty(tooltip))
		{
			GUI.depth = -1000;
			Vector2 mouse = Event.current.mousePosition;
			Vector2 size = GUI.skin.box.CalcSize(new GUIContent(tooltip));
			GUI.Box(new Rect(mouse.x - size.x - 15f, mouse.y + 15f, size.x + 10f, size.y + 6f), tooltip);
		}
	}

	private static void Refresh(AircraftDefinition definition)
	{
		dirty = false;
		unitName = definition.unitName;
		presets = PresetIO.GetPresets(definition);
		presetContents.Clear();
		vanillaPresets.Clear();
		foreach (string preset in presets)
		{
			presetContents.Add(new GUIContent(preset, PresetIO.GetTooltip(definition, preset, out var vanilla)));
			if (vanilla)
			{
				vanillaPresets.Add(preset);
			}
		}
		if (string.IsNullOrWhiteSpace(selected))
		{
			selected = PresetIO.GetActivePreset(definition);
		}
		if (!presets.Contains(selected))
		{
			selected = presets[0];
		}
		if (!editing)
		{
			nameField = selected;
		}
	}

	private static void Select(string preset, bool changed = false)
	{
		selected = preset;
		nameField = preset;
		confirmDelete = false;
		dirty |= changed;
	}

	private static void DrawWindow(int id)
	{
		AircraftDefinition definition = Menu.GetSelectedType();
		GUILayout.BeginVertical();
		for (int i = 0; i < presets.Count; i++)
		{
			string preset = presets[i];
			if (GUILayout.Button(presetContents[i], (preset == selected) ? UiTheme.Selected : GUI.skin.button))
			{
				PresetIO.Load(Menu, definition, preset);
				Select(preset);
			}
		}
		GUILayout.Space(6f);
		if (editing)
		{
			DrawEditor(definition);
		}
		else
		{
			GUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button(new GUIContent("Edit", "Edit, create, or delete loadout presets"), GUILayout.Width(70f)))
			{
				editing = true;
				Select(PresetIO.GetActivePreset(definition));
			}
			GUILayout.EndHorizontal();
		}
		GUILayout.EndVertical();
		if (Event.current.type == EventType.Repaint)
		{
			height = Mathf.Max(80f, GUILayoutUtility.GetLastRect().yMax + 22f);
			tooltip = GUI.tooltip;
		}
	}

	private static void DrawEditor(AircraftDefinition definition)
	{
		GUILayout.BeginHorizontal();
		GUILayout.Label("Name:", GUILayout.ExpandWidth(expand: false));
		string text = GUILayout.TextField(nameField, 32, GUILayout.ExpandWidth(expand: true));
		confirmDelete &= text == nameField;
		nameField = text;
		GUILayout.EndHorizontal();
		string target = nameField.Trim();
		bool validName = target.Length != 0 && target != PresetIO.DefaultPreset;
		GUILayout.BeginHorizontal();
		if (GUILayout.Button("Add") && validName)
		{
			PresetIO.SetActivePreset(definition, target);
			PresetIO.SaveCurrent(Menu, definition, target);
			Select(target, changed: true);
		}
		if (GUILayout.Button("Overwrite"))
		{
			PresetIO.SaveCurrent(Menu, definition, selected);
			confirmDelete = false;
		}
		GUI.enabled = selected != PresetIO.DefaultPreset && !vanillaPresets.Contains(selected);
		if (GUILayout.Button("Rename") && validName && target != selected && PresetIO.Rename(definition, selected, target))
		{
			Select(target, changed: true);
		}
		if (GUILayout.Button(confirmDelete ? "Confirm" : "Delete"))
		{
			if (confirmDelete)
			{
				PresetIO.Delete(definition, selected);
				Select("", changed: true);
			}
			else
			{
				confirmDelete = true;
			}
		}
		GUI.enabled = true;
		GUILayout.EndHorizontal();
		GUILayout.BeginHorizontal();
		if (GUILayout.Button(new GUIContent("Dump Vanilla", "Writes every aircraft authored AI loadouts here so they can be edited. AI draws from these too."), GUILayout.Width(110f)))
		{
			LoadoutInjectorPlugin.Log.LogInfo("[Presets] Dump Vanilla wrote " + PresetIO.DumpAllVanilla() + " loadout(s).");
			StationJson.ClearCache();
			dirty = true;
		}
		GUILayout.FlexibleSpace();
		if (GUILayout.Button("Done", GUILayout.Width(70f)))
		{
			editing = false;
			confirmDelete = false;
		}
		GUILayout.EndHorizontal();
	}
}
