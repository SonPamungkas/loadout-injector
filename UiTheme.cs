using UnityEngine;

namespace LoadoutInjector;


public static class UiTheme
{
	private static readonly Color text = Hex(0xE2EBE2);

	private static readonly Color line = Hex(0x2E3D31);

	private static readonly Color green = Hex(0x4ADE80);

	private static readonly Color amber = Hex(0xFBBF24);

	private static readonly Color well = Hex(0x0A0E0B);

	private static GUISkin skin;

	public static GUIStyle Selected;

	public static GUIStyle Row;

	public static GUIStyle RowAlt;

	public static GUIStyle Name;

	public static GUIStyle Listed;

	public static GUIStyle Stats;

	public static GUIStyle External;

	public static GUIStyle Danger;

	public static GUIStyle Primary;

	public static GUIStyle Status;

	
	public static GUISkin Skin
	{
		get
		{
			if (skin == null)
			{
				Build();
			}
			return skin;
		}
	}

	private static void Build()
	{
		skin = Object.Instantiate(GUI.skin);
		skin.hideFlags = HideFlags.HideAndDontSave;
		Texture2D panel = CreateFrame(Hex(0x111712), line);
		Texture2D field = CreateFrame(well, line);
		Texture2D fieldActive = CreateFrame(well, green);
		SetFrame(skin.window);
		SetState(skin.window.normal, panel, amber);
		SetState(skin.window.onNormal, panel, amber);
		SetFrame(skin.textField);
		SetState(skin.textField.normal, field, text);
		SetState(skin.textField.hover, fieldActive, text);
		SetState(skin.textField.focused, fieldActive, Color.white);
		SetFrame(skin.box);
		SetState(skin.box.normal, fieldActive, text);
		skin.box.alignment = TextAnchor.UpperLeft;
		SetFrame(skin.verticalScrollbar);
		skin.verticalScrollbar.normal.background = field;
		SetFrame(skin.verticalScrollbarThumb);
		skin.verticalScrollbarThumb.normal.background = CreateFrame(Hex(0x3F5544), line);
		skin.label.normal.textColor = text;
		skin.button = CreateButton(Hex(0x1A231C), line, text);
		Selected = CreateButton(Hex(0x33260E), amber, amber);
		Danger = CreateButton(Hex(0x3B1515), Hex(0xEF4444), Hex(0xF87171));
		Primary = CreateButton(Hex(0x143322), green, green);
		Row = CreateButton(Hex(0x141B15), Hex(0x141B15), text);
		RowAlt = CreateButton(Hex(0x1A231C), Hex(0x1A231C), text);
		Name = CreateLabel(text, TextAnchor.MiddleLeft);
		Listed = CreateLabel(green, TextAnchor.MiddleLeft);
		Stats = CreateLabel(Hex(0x94A896), TextAnchor.MiddleRight);
		External = CreateLabel(Hex(0x94A896), TextAnchor.MiddleLeft);
		Status = CreateLabel(amber, TextAnchor.MiddleLeft);
	}

	private static Color Hex(int rgb)
	{
		return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, byte.MaxValue);
	}

	private static Texture2D CreateFrame(Color fill, Color frame)
	{
		Texture2D texture = new Texture2D(3, 3)
		{
			hideFlags = HideFlags.HideAndDontSave,
			filterMode = FilterMode.Point
		};
		texture.SetPixels(new Color[9] { frame, frame, frame, frame, fill, frame, frame, frame, frame });
		texture.Apply();
		return texture;
	}

	private static void SetFrame(GUIStyle style)
	{
		style.border = new RectOffset(1, 1, 1, 1);
	}

	private static void SetState(GUIStyleState state, Texture2D background, Color textColor)
	{
		state.background = background;
		state.textColor = textColor;
	}

	private static GUIStyle CreateButton(Color fill, Color frame, Color textColor)
	{
		GUIStyle style = new GUIStyle(skin.button)
		{
			clipping = TextClipping.Clip,
			padding = new RectOffset(3, 3, 3, 3)
		};
		Texture2D normal = CreateFrame(fill, frame);
		Texture2D pressed = CreateFrame(Hex(0x33260E), amber);
		SetFrame(style);
		SetState(style.normal, normal, textColor);
		SetState(style.focused, normal, textColor);
		SetState(style.hover, CreateFrame(Hex(0x26362A), green), Color.white);
		foreach (GUIStyleState state in new GUIStyleState[5] { style.active, style.onNormal, style.onHover, style.onActive, style.onFocused })
		{
			SetState(state, pressed, amber);
		}
		return style;
	}

	private static GUIStyle CreateLabel(Color textColor, TextAnchor alignment)
	{
		GUIStyle style = new GUIStyle(skin.label)
		{
			alignment = alignment,
			wordWrap = false,
			clipping = TextClipping.Clip
		};
		style.normal.textColor = textColor;
		return style;
	}
}
