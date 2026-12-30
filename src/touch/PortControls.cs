using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// SANABI Android port - the player's own controls, chosen on the start page of the app (taken over from the Signalis port). NOT game code.
// The launcher writes controls.ini into the app's files folder, and the game reads it once at the start:
//   pad.<group>=<button>              gamepad: group of actions (Groups below), button number as in PortPad.Layout
//   touch.<LABEL>=<L|R>,x,y,r,<0|1>,s touch button: distance from the left or right edge, height, radius (all in heights
//                                     of the screen), 1 = hidden, and its own strength in percent (0 = as all)
//   alpha=<10..100>                   how strongly the touch buttons are drawn, in percent
//                                     HOOK and MOVE are the two sticks: their sizes are stick= and move=, hidden only means not drawn
//   hook=lift|flick|tap               aim with the hook stick and lift to fire (normal, "B"); push it to fire ("A"); or touch the place itself
//   stick, aim, fire=<number>         size of the hook stick in heights of the screen; aims / fires from this part of it on
//   slow, move=<number>               seconds of aiming before slow motion (1 = never); size of the move stick
// Lines that make no sense are left out, so a damaged file gives the normal controls.
public static class PortControls
{
	public struct Place { public bool right, hidden; public float x, y, r, alpha; }

	// What shares one button in the game's own layout moves together. Menus and "Cancel" always keep their buttons.
	private static readonly Dictionary<string, int> Groups = new Dictionary<string, int>
	{
		{ "Jump", 1 }, { "Winding", 1 }, { "Hook", 2 }, { "DLCRangeAttack", 2 }, { "Dash", 3 }, { "Charge", 3 }, { "DLCBurst", 3 },
		{ "Interaction", 4 }, { "DLCMeleeAttack", 4 }, { "Special Interaction", 5 }, { "DLCHealthRestore", 5 }, { "Report", 6 }, { "Menu", 7 }
	};

	// A B X Y, L1 L2 R1 R2, Back Start, L3 R3, cross. No sticks and no guide button.
	private static readonly int[] Buttons = { 4, 5, 7, 8, 10, 11, 12, 13, 14, 15, 17, 18, 19, 20, 21, 22 };

	public enum HookWay { Flick, Lift, Tap }

	public static HookWay Hook = HookWay.Lift;

	// The hook has a stick (else: touch the place itself).
	public static bool Flick => Hook != HookWay.Tap;

	public static float StickSize = 0.13f, AimFrom = 0.337f, FireFrom = 0.7361f, SlowAfter = 0.22f, MoveSize = 0.1f;

	public static float Alpha = 1f;
	private static readonly Dictionary<int, int> pad = new Dictionary<int, int>();
	private static readonly Dictionary<string, Place> touch = new Dictionary<string, Place>();

	public static void Read(string[] rows)
	{
		pad.Clear();
		touch.Clear();
		Alpha = 1f;
		Hook = System.Array.IndexOf(rows, "hook=flick") >= 0 ? HookWay.Flick : HookWay.Lift;
		(StickSize, AimFrom, FireFrom, SlowAfter, MoveSize) = Hook == HookWay.Flick ? (0.13f, 0.25f, 0.7f, 0.15f, 0.1f) : (0.13f, 0.337f, 0.7361f, 0.22f, 0.1f);
		foreach (string row in rows)
		{
			int at = row.IndexOf('=');
			if (at < 1)
			{
				continue;
			}
			string key = row.Substring(0, at).Trim(), value = row.Substring(at + 1).Trim();
			int a, b;
			if (key == "alpha")
			{
				if (int.TryParse(value, out a) && a >= 10 && a <= 100)
				{
					Alpha = a / 100f;
				}
			}
			else if (key == "hook")
			{
				Hook = value == "tap" ? HookWay.Tap : value == "flick" ? HookWay.Flick : HookWay.Lift;
			}
			else if (key == "stick" || key == "aim" || key == "fire" || key == "slow" || key == "move")
			{
				if (Number(value, out float n))
				{
					if (key == "stick") StickSize = Mathf.Clamp(n, 0.05f, 0.3f);
					else if (key == "aim") AimFrom = Mathf.Clamp(n, 0.05f, 0.6f);
					else if (key == "slow") SlowAfter = Mathf.Clamp(n, 0f, 1f);
					else if (key == "move") MoveSize = Mathf.Clamp(n, 0.04f, 0.3f);
					else FireFrom = Mathf.Clamp(n, 0.3f, 1f);
				}
			}
			else if (key.StartsWith("pad."))
			{
				if (int.TryParse(key.Substring(4), out a) && int.TryParse(value, out b) && a >= 1 && a <= 7 && System.Array.IndexOf(Buttons, b) >= 0)
				{
					pad[a] = b;
				}
			}
			else if (key.StartsWith("touch."))
			{
				string[] v = value.Split(',');
				var p = new Place();
				if (v.Length < 5 || v.Length > 6 || (v[0] != "L" && v[0] != "R") || !Number(v[1], out p.x) || !Number(v[2], out p.y) || !Number(v[3], out p.r))
				{
					continue;
				}
				p.right = v[0] == "R";
				p.hidden = v[4] == "1";
				p.x = Mathf.Clamp(p.x, 0f, 3f);
				p.y = Mathf.Clamp(p.y, 0.02f, 0.98f);
				p.r = Mathf.Clamp(p.r, 0.03f, 0.2f);
				if (v.Length == 6 && int.TryParse(v[5], out a) && a >= 10 && a <= 100)
				{
					p.alpha = a / 100f;
				}
				touch[key.Substring(6)] = p;
			}
		}
	}

	public static void Put(string label, Place p) => touch[label] = p;

	// All buttons and sticks back to their places, sizes and strength; the way to hook stays.
	public static void Reset()
	{
		touch.Clear();
		(Alpha, StickSize, MoveSize) = (1f, 0.13f, 0.1f);
	}

	// The lines of controls.ini for what is set now.
	public static List<string> Write()
	{
		string N(float f) => f.ToString("0.####", CultureInfo.InvariantCulture);
		var o = new List<string> { "alpha=" + Mathf.RoundToInt(Alpha * 100f), "hook=" + Hook.ToString().ToLowerInvariant(), "stick=" + N(StickSize), "aim=" + N(AimFrom), "fire=" + N(FireFrom), "slow=" + N(SlowAfter), "move=" + N(MoveSize) };
		foreach (KeyValuePair<int, int> p in pad) o.Add("pad." + p.Key + "=" + p.Value);
		foreach (KeyValuePair<string, Place> t in touch) o.Add("touch." + t.Key + "=" + (t.Value.right ? "R" : "L") + "," + N(t.Value.x) + "," + N(t.Value.y) + "," + N(t.Value.r) + "," + (t.Value.hidden ? 1 : 0) + "," + Mathf.RoundToInt(t.Value.alpha * 100f));
		return o;
	}

	private static bool Number(string s, out float f)
	{
		return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f) && !float.IsInfinity(f);
	}

	public static bool Touch(string label, out Place p) => touch.TryGetValue(label, out p);

	// The button of an action: the player's own, or the game's.
	public static int Element(string action, int normal) => Groups.TryGetValue(action, out int g) && pad.TryGetValue(g, out int own) ? own : normal;
}
