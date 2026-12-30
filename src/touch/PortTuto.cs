using System.Collections.Generic;
using UnityEngine;

// SANABI Android port - the game's tutorial cards and texts show the touch buttons. NOT game code.
// The cards are drawn animations with a gamepad's buttons in them. Our buttons are laid over those, pushed in the same frames.
public class PortTuto : MonoBehaviour
{
	// Card and button, its middle in pixels of the card from the upper left, and one sign for every frame: 0 = still, 1 = pressed, r l u d = stick pushed, e q c z = between them (e = up right).
	// Read from the game's animations "Spr_TutoPad_...". Changed: the hook is aimed with its stick, lifting fires; Jump lets go; reeling in is held.
	private static readonly Dictionary<string, (int x, int y, string states)> Buttons = new Dictionary<string, (int, int, string)>
	{
		{ "Jump JUMP", (44, 64, "01110") },
		{ "Rapelling HOOK", (49, 15, "e0000000000") },
		{ "Rapelling MOVE", (64, 90, "000000uuuuu") },
		{ "Move MOVE", (63, 81, "0rrrrrrrrrr0llllllllll") },
		{ "WallJump MOVE", (62, 107, "rlllllrrrr") },
		{ "WallJump JUMP", (95, 107, "0100001000") },
		{ "WallUpDown MOVE", (61, 96, "rrrrrrrrrrrruuuuuuuuudddddddd") },
		{ "WallUpDown JUMP", (94, 96, "00000011000000000000000000000") },
		{ "Winding JUMP", (63, 135, "00000000111111100000") },
		{ "SwingDash DASH", (61, 118, "0000000000111000000000000000000") },
		{ "CeilingStick MOVE", (80, 89, "rrrrrrrrrrrrrllllllllllllllllllllrrrrrrrr00000000000") },
		{ "AimAndSwing HOOK", (100, 128, "00000000000000000rruuulllllluuurrrrrr000000000000000000000000000000000000000000000") },
		{ "AimAndSwing MOVE", (57, 117, "rruuulllllluuurrr000000000000000000000000000000000000rrrllllrrrrrlllllrrr000000000") },
		{ "AimAndSwing JUMP", (135, 115, "0000000000000000000000000000000000000000000000000000000000000000000000011100000000") },
	};

	// Size of the cards in pixels, middle = the picture's own middle. Not taken from the picture: a converted one can be cut to what is visible.
	private static readonly Dictionary<string, Vector2> Cards = new Dictionary<string, Vector2>
	{
		{ "Jump", new Vector2(90, 85) }, { "Rapelling", new Vector2(128, 128) }, { "Move", new Vector2(127, 126) }, { "WallJump", new Vector2(156, 149) }, { "WallUpDown", new Vector2(160, 128) },
		{ "Winding", new Vector2(127, 167) }, { "AimAndSwing", new Vector2(160, 160) }, { "SwingDash", new Vector2(127, 155) }, { "CeilingStick", new Vector2(160, 128) }
	};

	private Vector2 size;

	// "Aim and swing" has a second button (the trigger) that touch does not need: what is behind it, 15 x 18 pixels, letter = colour, number = how often.
	private static readonly string[] Behind = { "a270", "a240b15c15", "a165b15c90", "a75b15c180", "c270" };

	private static readonly Color32[] Colours = { new Color32(212, 184, 166, 255), new Color32(179, 124, 91, 255), new Color32(225, 206, 194, 255) };

	// frames, which of them, x, y
	private static readonly (int frames, int what, int x, int y)[] Places = { (45, 0, 114, 15), (1, 0, 97, 15), (1, 0, 92, 15), (1, 0, 87, 15), (1, 0, 81, 15), (1, 0, 77, 15), (22, 0, 72, 15), (1, 1, 72, 15), (1, 2, 72, 15), (1, 3, 72, 15), (7, 4, 72, 15) };

	private const float Size = 26f;   // of a button, in pixels of the card

	private SpriteRenderer card, wall;

	private readonly Dictionary<string, SpriteRenderer> shown = new Dictionary<string, SpriteRenderer>();

	private static readonly Dictionary<int, Sprite> walls = new Dictionary<int, Sprite>();

	private Sprite last;

	private bool lastOn;

	public static void On(SpriteRenderer card)
	{
		if (card != null && card.GetComponent<PortTuto>() == null)
		{
			card.gameObject.AddComponent<PortTuto>().card = card;
		}
	}

	private void LateUpdate()
	{
		bool on = PortInput.TouchIcons;
		foreach (SpriteRenderer r in shown.Values)
		{
			r.color = card.color;
		}
		if (card.sprite == last && on == lastOn)
		{
			return;
		}
		last = card.sprite;
		lastOn = on;
		foreach (SpriteRenderer r in shown.Values)
		{
			r.enabled = false;
		}
		const string pad = "Spr_TutoPad_";
		string name = last != null ? last.name : "";
		int open = name.IndexOf(" (");
		if (!on || !name.StartsWith(pad) || open < 0 || !int.TryParse(name.Substring(open + 2, name.IndexOf(')') - open - 2), out int frame))
		{
			return;
		}
		string clip = name.Substring(pad.Length, open - pad.Length);
		frame--;
		if (!Cards.TryGetValue(clip, out size))
		{
			return;
		}
		foreach (string b in new[] { "MOVE", "HOOK", "JUMP", "DASH" })
		{
			if (!Buttons.TryGetValue(clip + " " + b, out (int x, int y, string states) s))
			{
				continue;
			}
			char c = s.states[Mathf.Clamp(frame, 0, s.states.Length - 1)];
			bool stick = b == "MOVE" || b == "HOOK";
			Vector2 dir = new Vector2("rec".IndexOf(c) >= 0 ? 1f : "lqz".IndexOf(c) >= 0 ? -1f : 0f, "ueq".IndexOf(c) >= 0 ? 1f : "dcz".IndexOf(c) >= 0 ? -1f : 0f);
			Lay(b, PortIcons.Badge(b, 104, 104f / Size * last.pixelsPerUnit, stick, dir, c == '1', true), s.x, s.y, 2);
		}
		if (clip == "AimAndSwing")
		{
			foreach ((int frames, int what, int x, int y) p in Places)
			{
				if ((frame -= p.frames) < 0)
				{
					Lay("wall", Wall(p.what), p.x + 7.5f, p.y + 9f, 1);
					break;
				}
			}
		}
	}

	private void Lay(string key, Sprite sprite, float x, float y, int above)
	{
		if (!shown.TryGetValue(key, out SpriteRenderer r))
		{
			var g = new GameObject("Port " + key) { layer = gameObject.layer };
			g.transform.SetParent(transform, false);
			shown[key] = r = g.AddComponent<SpriteRenderer>();
			r.sharedMaterial = card.sharedMaterial;
			r.maskInteraction = card.maskInteraction;
		}
		r.sprite = sprite;
		r.color = card.color;
		r.sortingLayerID = card.sortingLayerID;
		r.sortingOrder = card.sortingOrder + above;
		r.enabled = true;
		r.transform.localPosition = new Vector3((x - size.x / 2f) / last.pixelsPerUnit, (size.y / 2f - y) / last.pixelsPerUnit, 0f);
	}

	private Sprite Wall(int what)
	{
		if (walls.TryGetValue(what, out Sprite s) && s != null)
		{
			return s;
		}
		var c = new Color32[15 * 18];
		int at = 0, n = 0;
		string text = Behind[what];
		for (int i = 0; i < text.Length;)
		{
			Color32 k = Colours[text[i++] - 'a'];
			for (n = 0; i < text.Length && char.IsDigit(text[i]); i++)
			{
				n = n * 10 + text[i] - '0';
			}
			for (n = Mathf.Max(1, n); n > 0; n--, at++)
			{
				c[(17 - at / 15) * 15 + at % 15] = k;
			}
		}
		var t = new Texture2D(15, 18, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
		t.SetPixels32(c);
		t.Apply();
		s = Sprite.Create(t, new Rect(0f, 0f, 15f, 18f), new Vector2(0.5f, 0.5f), last.pixelsPerUnit, 0, SpriteMeshType.FullRect);
		s.hideFlags = HideFlags.HideAndDontSave;
		return walls[what] = s;
	}

	// The game's name of an action -> the button on the screen (as in PortInput). Also three names that stand in the texts by mistake.
	private static readonly Dictionary<string, string> Actions = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
	{
		{ "Move Up", "u" }, { "UnRappelling", "u" }, { "UIUp", "u" }, { "Move Down", "d" }, { "Rappelling", "d" }, { "UIDown", "d" }, { "Move Left", "l" }, { "UILeft", "l" }, { "Move Right", "r" }, { "UIRight", "r" },
		{ "Jump", "JUMP" }, { "Winding", "JUMP" }, { "Dash", "DASH" }, { "Charge", "DASH" }, { "Hook", "HOOK" }, { "BulletTime", "HOOK" }, { "Interaction", "E" }, { "UIInput", "E" }, { "Special Interaction", "F" },
		{ "DLCMeleeAttack", "SWORD" }, { "Melee Attack", "SWORD" }, { "DLCRangeAttack", "GUN" }, { "Right Click", "GUN" }, { "DLCBurst", "BURST" }, { "DLCHealthRestore", "HEAL" }, { "Restore", "HEAL" },
		{ "Report", "TAB" }, { "UISubInput", "TAB" }, { "Menu", "MENU" }, { "Cancel", "MENU" }
	};

	// The picture of a button for texts and signs: four times as fine as the game's; in the world 1.3 units wide.
	public static bool Glyph(string action, out Sprite sprite)
	{
		sprite = null;
		if (!PortInput.TouchIcons || string.IsNullOrEmpty(action) || !Actions.TryGetValue(action.Trim(), out string b))
		{
			return false;
		}
		Vector2 dir = b == "u" ? Vector2.up : b == "d" ? Vector2.down : b == "l" ? Vector2.left : b == "r" ? Vector2.right : Vector2.zero;
		sprite = PortIcons.Badge(dir != Vector2.zero ? "MOVE" : b == "E" && PortInput.SwordOnE ? "SWORD" : b, 128, 100f, dir != Vector2.zero, dir, false, false);
		return true;
	}
}
