using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// SANABI Android port - pictures for the touch buttons, drawn from lines so they are sharp in every size. NOT game code.
// A picture is a list of lines in a square of -16..16 (y down), made by icons.py for the game and for the launcher (TouchIcons.java).
public static class PortIcons
{
	public static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
	{
		// icons from converter/game/icons.py
		{ "HOOK", "7.5,-11 7.4,-10.4 7.2,-9.8 6.8,-9.2 6.2,-8.8 5.6,-8.6 5,-8.5 4.4,-8.6 3.8,-8.8 3.2,-9.2 2.8,-9.8 2.6,-10.4 2.5,-11 2.6,-11.6 2.8,-12.2 3.2,-12.8 3.7,-13.2 4.4,-13.4 5,-13.5 5.6,-13.4 6.2,-13.2 6.8,-12.8 7.2,-12.3 7.4,-11.6 7.5,-11|5,-8.5 5,4 4.8,5.6 4.2,7 3.2,8.2 2,9.2 0.6,9.8 -1,10 -2.6,9.8 -4,9.2 -5.2,8.2 -6.2,7 -6.8,5.6 -7,4 -7,-2 -3,2" },
		{ "JUMP", "-8,-1 0,-9 8,-1|0,-9 0,5|-7,10 7,10" },
		{ "DASH", "3,-8 11,0 3,8|11,0 -4,0|-9,-5 -1,-5|-12,0 -8,0|-9,5 -1,5" },
		{ "E", "-3,4 -3,-7 -3,-7 -2.9,-7.5 -2.7,-8 -2.4,-8.4 -2,-8.7 -1.5,-8.9 -1,-9 -0.5,-8.9 0,-8.7 0.4,-8.4 0.7,-8 0.9,-7.5 1,-7 1,-1 1.1,-1 1.2,-1.4 1.5,-1.8 1.9,-2 2.4,-2.2 2.8,-2.2 3.3,-2.2 3.7,-2 4.1,-1.6 4.3,-1.3 4.5,-0.8 4.5,0.5 4.6,0.5 4.7,0.1 5,-0.2 5.4,-0.5 5.8,-0.7 6.2,-0.8 6.7,-0.7 7.1,-0.5 7.5,-0.2 7.8,0.1 7.9,0.5 8,1 8,6 8,6 7.8,7.3 7.3,8.5 6.5,9.5 5.5,10.3 4.3,10.8 3,11 0,11 0,11 -0.6,11 -1.2,10.9 -1.7,10.7 -2.2,10.5 -2.7,10.2 -3.2,9.8 -8,4.5 -7.9,4.5 -8.2,4.1 -8.3,3.7 -8.4,3.2 -8.3,2.7 -8.2,2.3 -7.9,1.9 -7.5,1.6 -7.1,1.5 -6.6,1.4 -6.1,1.5 -5.7,1.6 -5.3,1.9 -3,4|-6.4,-6 -6.5,-7.5 -6.1,-9 -5.4,-10.2 -4.4,-11.3 -3.2,-12.1 -1.7,-12.5 -0.3,-12.5 1.2,-12.1 2.4,-11.3 3.4,-10.2 4.1,-9 4.5,-7.5 4.4,-6" },
		{ "F", "3,-12 -7,2 -0.5,2 -3,12 7,-2.5 0.5,-2.5 3,-12" },
		{ "TAB", "2,-11 -7,-11 -7,11 7,11 7,-6 2,-11 2,-6 7,-6|-3,-1 3,-1|-3,3 3,3|-3,7 1,7" },
		{ "MENU", "-3.5,-7 -3.5,7|3.5,-7 3.5,7" },
		{ "GUN", "-12,-6 11,-6 11,-1 1,-1 -1.5,2 -4,9.5 -10.5,9.5 -8,0 -12,-2.5 -12,-6|-7,-3.5 6,-3.5|3.5,-1 3.5,-0.5 3.4,0.2 3.1,0.9 2.6,1.4 2,1.8 1.3,2 0.6,2 -1.8,2.6" },
		{ "HEAL", "-3,-10 3,-10 3,-3 10,-3 10,3 3,3 3,10 -3,10 -3,3 -10,3 -10,-3 -3,-3 -3,-10" },
		{ "BURST", "0,-13 2,-4.8 7.4,-7.4 4.8,-2 13,0 4.8,2 7.4,7.4 2,4.8 0,13 -2,4.8 -7.4,7.4 -4.8,2 -13,0 -4.8,-2 -7.4,-7.4 -2,-4.8 0,-13" },
		{ "SWORD", "-4.9,2.1 7.1,-9.9 10.6,-10.6 9.9,-7.1 -2.1,4.9|-7.8,-0.7 0.7,7.8|-3.5,3.5 -9.2,9.2|7.1,-7.1 -0.7,0.7|-10.3,8.1 -8.1,10.3" },
		// icons end
	};

	private static readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>();

	// Every picture is made for the number of pixels it gets on this screen, so nothing is stretched. line: thickness in pixels.
	public static Texture2D Disc(int px) => Find("disc " + px, px, d => px / 2f - d);

	public static Texture2D Ring(int px, float line) => Find("ring " + px + " " + line.ToString("0.0"), px, d => line / 2f + 0.5f - Mathf.Abs(d - (px / 2f - line)));

	private static Texture2D Find(string key, int px, System.Func<float, float> inside)
	{
		if (made.TryGetValue(key, out Texture2D t) && t != null)
		{
			return t;
		}
		var c = new float[px * px];
		for (int i = 0; i < c.Length; i++)
		{
			float x = i % px + 0.5f - px / 2f, y = i / px + 0.5f - px / 2f;
			c[i] = Mathf.Clamp01(inside(Mathf.Sqrt(x * x + y * y)));
		}
		return Keep(key, px, c);
	}

	public static Texture2D Get(string name, int px, float line)
	{
		string key = name + " " + px + " " + line.ToString("0.0");
		if (made.TryGetValue(key, out Texture2D t) && t != null)
		{
			return t;
		}
		if (!Lines.TryGetValue(name, out string text))
		{
			return null;
		}
		var c = new float[px * px];
		Draw(c, px, line, text, px / 2f, px / 2f, px / 32f);
		return Keep(key, px, c);
	}

	// Draws lines into c (1 = full): cx, cy = middle (y down), k = pixels for one step of the picture.
	private static void Draw(float[] c, int px, float line, string text, float cx, float cy, float k)
	{
		float reach = line / 2f + 1f;
		var mid = new Vector2(cx, cy);
		foreach (string part in text.Split('|'))
		{
			string[] p = part.Split(' ');
			for (int i = 1; i < p.Length; i++)
			{
				Vector2 a = Point(p[i - 1]) * k + mid, d = Point(p[i]) * k + mid - a;
				float len = Mathf.Max(1e-6f, d.sqrMagnitude);
				int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, a.x + d.x) - reach)), x1 = Mathf.Min(px - 1, Mathf.CeilToInt(Mathf.Max(a.x, a.x + d.x) + reach));
				int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, a.y + d.y) - reach)), y1 = Mathf.Min(px - 1, Mathf.CeilToInt(Mathf.Max(a.y, a.y + d.y) + reach));
				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++)
					{
						Vector2 q = new Vector2(x + 0.5f, y + 0.5f) - a;
						float v = line / 2f + 0.5f - (q - d * Mathf.Clamp01(Vector2.Dot(q, d) / len)).magnitude;
						int at = (px - 1 - y) * px + x;
						c[at] = Mathf.Max(c[at], Mathf.Clamp01(v));
					}
				}
			}
		}
	}

	private static readonly Dictionary<string, Sprite> badges = new Dictionary<string, Sprite>();

	// A whole button as a picture for the game's own texts and tutorial cards. dir: where a stick is pushed (0,0 = not), card: in the colours of the tutorial cards.
	// perUnit: pixels for one unit of the game's world.
	public static Sprite Badge(string name, int px, float perUnit, bool stick, Vector2 dir, bool pressed, bool card)
	{
		string key = name + px + " " + perUnit + stick + dir + pressed + card;
		if (badges.TryGetValue(key, out Sprite s) && s != null)
		{
			return s;
		}
		Color dark = card ? new Color(0.23f, 0.14f, 0.11f) : Color.white, face = card ? new Color(0.95f, 0.89f, 0.84f) : new Color(0.13f, 0.15f, 0.19f), knob = card ? new Color(0.45f, 0.28f, 0.19f) : new Color(0.36f, 0.4f, 0.47f), light = card ? face : Color.white;
		var o = new Color[px * px];
		float r = px / 2f - 1f, line = Mathf.Max(2f, px * (card ? 0.07f : 0.055f));
		dir = dir.sqrMagnitude > 0f ? dir.normalized : dir;
		Paint(o, px, px / 2f, px / 2f, r, pressed && !stick ? knob : face);
		Edge(o, px, px / 2f, px / 2f, r, line * (card ? 1f : 0.7f), dark);
		float x = px / 2f, y = px / 2f, k = px / 32f * 0.8f;
		Color ink = card && !pressed ? dark : light;
		if (stick)
		{
			float small = name == "MOVE" ? 0.52f : 0.66f;
			x += dir.x * r * (1f - small);
			y -= dir.y * r * (1f - small);
			Paint(o, px, x, y, r * small, knob);
			Edge(o, px, x, y, r * small, line * 0.7f, dark);
			k *= small * 1.05f;
			ink = light;
		}
		string text = null;
		if (name != "MOVE")
		{
			Lines.TryGetValue(name, out text);
		}
		else if (dir != Vector2.zero)   // an arrow the way the stick is pushed
		{
			Vector2 n = new Vector2(dir.x, -dir.y), w = new Vector2(-n.y, n.x);
			text = Text(-n * 5f + w * 9f) + " " + Text(n * 5f) + " " + Text(-n * 5f - w * 9f);
		}
		if (text != null)
		{
			var c = new float[px * px];
			Draw(c, px, line, text, x, y, k);
			for (int i = 0; i < c.Length; i++)
			{
				o[i] = Over(o[i], ink, c[i]);
			}
		}
		var t = new Texture2D(px, px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave, name = "Port " + name };
		t.SetPixels(o);
		t.Apply(true, false);   // the texts copy it into their own sheet, so it stays readable
		s = Sprite.Create(t, new Rect(0f, 0f, px, px), new Vector2(0.5f, 0.5f), perUnit, 0, SpriteMeshType.FullRect);
		s.hideFlags = HideFlags.HideAndDontSave;
		s.name = "Port " + name;
		return badges[key] = s;
	}

	private static string Text(Vector2 v) => v.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.0", CultureInfo.InvariantCulture);

	private static Color Over(Color under, Color c, float a)
	{
		float all = a + under.a * (1f - a);
		if (all <= 0f)
		{
			return new Color(c.r, c.g, c.b, 0f);
		}
		Color m = Color.Lerp(under, c, a / all);
		m.a = all;
		return m;
	}

	private static void Paint(Color[] o, int px, float cx, float cy, float r, Color c) => Round(o, px, cx, cy, c, d => r + 0.5f - d);

	private static void Edge(Color[] o, int px, float cx, float cy, float r, float line, Color c) => Round(o, px, cx, cy, c, d => Mathf.Min(r + 0.5f - d, d - (r - line) + 0.5f));

	private static void Round(Color[] o, int px, float cx, float cy, Color c, System.Func<float, float> inside)
	{
		for (int i = 0; i < o.Length; i++)
		{
			float x = i % px + 0.5f - cx, y = px - 1 - i / px + 0.5f - cy;
			o[i] = Over(o[i], c, Mathf.Clamp01(inside(Mathf.Sqrt(x * x + y * y))));
		}
	}

	private static Vector2 Point(string s)
	{
		int at = s.IndexOf(',');
		return new Vector2(float.Parse(s.Substring(0, at), CultureInfo.InvariantCulture), float.Parse(s.Substring(at + 1), CultureInfo.InvariantCulture));
	}

	private static Texture2D Keep(string key, int px, float[] v)
	{
		if (made.Count > 90)   // sizes tried out in the editor
		{
			foreach (Texture2D old in made.Values)
			{
				Object.Destroy(old);
			}
			made.Clear();
		}
		var c = new Color32[v.Length];
		for (int i = 0; i < c.Length; i++)
		{
			c[i] = new Color32(255, 255, 255, (byte)(255f * v[i] + 0.5f));
		}
		var t = new Texture2D(px, px, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
		t.SetPixels32(c);
		t.Apply(false, true);
		return made[key] = t;
	}
}
