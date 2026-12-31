using System.Collections.Generic;
using UnityEngine;

// Port stand-in for Rewired (a paid library; only its signatures were recovered). NOT game code.
// The keys are the game's own defaults, read from Resources/Prefabs/UI/Rewired.prefab (keyboard map, mouse map).
// Touch: see converter/game/CONTROLS.md. In play the fingers count as a gamepad (aim arrow, wider aim help, slow motion); in menus a finger is the mouse.
[DefaultExecutionOrder(-10000)]
public class PortInput : MonoBehaviour
{
	private static readonly Dictionary<string, KeyCode[]> Keys = new Dictionary<string, KeyCode[]>
	{
		{ "Move Up", new[] { KeyCode.W } }, { "Move Down", new[] { KeyCode.S } }, { "Move Right", new[] { KeyCode.D } }, { "Move Left", new[] { KeyCode.A } },
		{ "Jump", new[] { KeyCode.Space } }, { "Winding", new[] { KeyCode.Space } }, { "UnRappelling", new[] { KeyCode.W } }, { "Rappelling", new[] { KeyCode.S } },
		{ "Dash", new[] { KeyCode.LeftShift } }, { "Charge", new[] { KeyCode.LeftShift } }, { "Interaction", new[] { KeyCode.E } }, { "Special Interaction", new[] { KeyCode.F } },
		{ "DLCBurst", new[] { KeyCode.LeftShift } }, { "DLCHealthRestore", new[] { KeyCode.F } }, { "Hook", new[] { KeyCode.Mouse0 } }, { "BulletTime", new[] { KeyCode.Mouse1 } },
		{ "DLCMeleeAttack", new[] { KeyCode.Mouse0 } }, { "DLCRangeAttack", new[] { KeyCode.Mouse1 } }, { "Menu", new[] { KeyCode.Escape } }, { "Cancel", new[] { KeyCode.Escape } },
		{ "UIUp", new[] { KeyCode.UpArrow, KeyCode.W } }, { "UIDown", new[] { KeyCode.DownArrow, KeyCode.S } }, { "UIRight", new[] { KeyCode.RightArrow, KeyCode.D } }, { "UILeft", new[] { KeyCode.LeftArrow, KeyCode.A } },
		{ "UIInput", new[] { KeyCode.Return, KeyCode.Space, KeyCode.E } }, { "Reset", new[] { KeyCode.R } }, { "Report", new[] { KeyCode.Tab } }, { "UISubInput", new[] { KeyCode.Tab } }
	};

	// Rewired's numbers of the keys, as they stand (number and name) in the game's "Key Board Glyph Map" and "Mouse Board Glyph Map".
	private static readonly Dictionary<KeyCode, int> Elements = new Dictionary<KeyCode, int>
	{
		{ KeyCode.A, 1 }, { KeyCode.D, 4 }, { KeyCode.E, 5 }, { KeyCode.F, 6 }, { KeyCode.R, 18 }, { KeyCode.S, 19 }, { KeyCode.W, 23 }, { KeyCode.Space, 54 }, { KeyCode.Tab, 56 }, { KeyCode.Return, 58 }, { KeyCode.Escape, 60 },
		{ KeyCode.UpArrow, 89 }, { KeyCode.DownArrow, 90 }, { KeyCode.RightArrow, 91 }, { KeyCode.LeftArrow, 92 }, { KeyCode.LeftShift, 117 }, { KeyCode.Mouse0, 3 }, { KeyCode.Mouse1, 4 }
	};

	// The first key of an action, for the key pictures: mouse or keyboard, and Rewired's number.
	public static bool ElementOf(string action, out bool mouse, out int element)
	{
		mouse = false;
		element = 0;
		foreach (KeyValuePair<string, KeyCode[]> pair in Keys)
		{
			if (!pair.Key.Equals(action, System.StringComparison.InvariantCultureIgnoreCase))
			{
				continue;
			}
			mouse = pair.Value[0] >= KeyCode.Mouse0;
			element = Elements[pair.Value[0]];
			return true;
		}
		return false;
	}

	// name in controls.ini, label, key, from the right edge, x and y of the centre and radius in heights of the screen (y from below).
	// The same table is in the launcher (ControlSettings.java).
	private static readonly (string id, string label, KeyCode key, bool right, float x, float y, float r)[] Pads =
	{
		("JUMP", "JUMP", KeyCode.Space, true, 0.20f, 0.20f, 0.11f), ("DASH", "DASH", KeyCode.LeftShift, true, 0.45f, 0.15f, 0.085f), ("E", "E", KeyCode.E, true, 0.16f, 0.45f, 0.08f), ("F", "F", KeyCode.F, true, 0.16f, 0.65f, 0.065f),
		("SLOW", "SLOW", KeyCode.Mouse1, true, 0.38f, 0.36f, 0.07f), ("JUMP2", "JUMP", KeyCode.Space, false, 0.80f, 0.14f, 0.085f), ("MENU", "MENU", KeyCode.Escape, true, 0.12f, 0.91f, 0.065f), ("TAB", "TAB", KeyCode.Tab, false, 0.12f, 0.91f, 0.065f)
	};

	// SLOW is only the DLC's gun: slow motion comes from holding the hook stick between aiming and firing.
	// In a menu only the way back is left (PortMenu).
	private static bool Shown(int i) => Starting ? false : PortMenu.Page != null ? Pads[i].key == KeyCode.Escape && PortMenu.CanGoBack : (Pads[i].key != KeyCode.Mouse1 || Dlc && !PortControls.Flick) && (!PortControls.Touch(Pads[i].id, out PortControls.Place p) || !p.hidden);

	private static int startFrame = -1;

	private static bool starting;

	// The game starts, or its title comes up: nobody is there to play with, so no buttons. A touch anywhere is then the "any key" the title waits for.
	public static bool Starting
	{
		get
		{
			if (startFrame != Time.frameCount)
			{
				startFrame = Time.frameCount;
				starting = PortMenu.Page == null && PlayerBase.DefaultPlayer == null && PlayerBase.DlcPlayer == null
					&& (UnityEngine.SceneManagement.SceneManager.GetSceneByName("MainScene").isLoaded || !began);
				began |= PlayerBase.DefaultPlayer != null || PlayerBase.DlcPlayer != null;
			}
			return starting;
		}
	}

	private static bool began;

	// One finger: what it was put on stays its job until it is lifted.
	private class Finger
	{
		public Vector2 start, at;
		public int pad = -1, age, aimed;
		// flick: a finger on the hook stick; fired: the hook is pressed; free: was outside all buttons since the hook holds
		public bool stick, seen, flick, fired, free, menu;
		// home: put down on the hook button itself; moved: has aimed; spent: its press has done something already
		public bool home, moved, spent;
		public float since, began;
		// on a button: since when, and whether the hook was holding then
		public float padFrom;
		public bool padHooked;
	}

	private static float lastPlay = -9f;

	// The player can act (short pauses, as when hit, still count).
	private static bool Playing
	{
		get
		{
			PlayerBase p = PlayerBase.DefaultPlayer;
			if (p == null && Dlc)
			{
				p = PlayerBase.DlcPlayer;
			}
			if (p == null || !p.isActiveAndEnabled)
			{
				return false;
			}
			if (!p.IsIgnoreAllInput)
			{
				lastPlay = Time.unscaledTime;
			}
			return Time.unscaledTime - lastPlay < 0.3f;
		}
	}

	private static bool playing;

	// Fingers count as a gamepad now.
	public static bool AsPad => playing && Touching && !PortPad.Active && PortControls.Flick;

	private static Vector2 touchAim;

	private static Vector2 Aiming => Aim != Vector2.zero ? Aim : touchAim;

	private static bool Hooked => PlayerBase.DefaultPlayer != null && PlayerBase.DefaultPlayer.state != Player.State.Holding;

	// The button under a point; a little more than its picture counts, the nearest wins.
	private static int PadAt(Vector2 at, float more)
	{
		int best = -1;
		float least = more;
		for (int i = 0; i < Pads.Length; i++)
		{
			if (!Shown(i))
			{
				continue;
			}
			Rect a = Area(i);
			float d = (at - a.center).magnitude / (a.width / 2f);
			if (d < least)
			{
				least = d;
				best = i;
			}
		}
		return best;
	}

	// For moving them about: also the two sticks, and hidden ones.
	public static string PadName(Vector2 at)
	{
		string best = null;
		float least = 1.25f;
		foreach (string id in Names)
		{
			Rect a = PadPlace(id);
			float d = (at - a.center).magnitude / (a.width / 2f);
			if (d < least)
			{
				least = d;
				best = id;
			}
		}
		return best;
	}

	private static IEnumerable<string> Names
	{
		get
		{
			for (int i = 0; i < Pads.Length; i++)
			{
				if (Pads[i].key != KeyCode.Mouse1 || !PortControls.Flick)
				{
					yield return Pads[i].id;
				}
			}
			yield return "MOVE";
			if (PortControls.Flick)
			{
				yield return "HOOK";
			}
		}
	}

	public static Rect PadPlace(string id)
	{
		if (id != "HOOK" && id != "MOVE")
		{
			return Area(System.Array.FindIndex(Pads, p => p.id == id));
		}
		float r = Screen.height * (id == "HOOK" ? PortControls.StickSize : PortControls.MoveSize * 1.2f);
		Vector2 c = Home(id == "HOOK");
		return new Rect(c.x - r, c.y - r, r * 2f, r * 2f);
	}

	// Puts a button somewhere else: centre in pixels, radius in heights of the screen.
	public static void PutPad(string id, Vector2 at, float r)
	{
		PortControls.Touch(id, out PortControls.Place p);
		float h = Screen.height;
		at.x = Mathf.Clamp(at.x, r * h, Screen.width - r * h);
		p.right = at.x > Screen.width / 2f;
		p.x = (p.right ? Screen.width - at.x : at.x) / h;
		p.y = Mathf.Clamp(at.y / h, r, 1f - r);
		p.r = r;
		if (id == "HOOK")
		{
			PortControls.StickSize = r;
		}
		if (id == "MOVE")
		{
			PortControls.MoveSize = r / 1.2f;
		}
		PortControls.Put(id, p);
	}

	// "Aim, then lift": the hook stays pressed after the thumb is gone, until it lands on the stick again.
	private static bool latched;

	private static float latchFrom;

	// "Flick": the hook button pressed without dragging. The hook goes along the line the game shows and holds until the walking stick is let go
	// (or the button is pressed again).
	private static bool byPress;

	private const float PressTime = 0.18f;

	// Where a stick is drawn while no thumb is on it.
	private static Vector2 Home(bool hook)
	{
		float h = Screen.height;
		(bool right, float x, float y) = hook ? (true, 0.52f, 0.42f) : (false, 0.30f, 0.30f);
		if (PortControls.Touch(hook ? "HOOK" : "MOVE", out PortControls.Place p))
		{
			(right, x, y) = (p.right, p.x, p.y);
		}
		return new Vector2(right ? Screen.width - x * h : x * h, y * h);
	}

	private static Vector2 HookHome => Home(true);

	// The walking stick appears where the thumb lands: in its corner of the screen, left or right.
	private static bool WalkSide(Vector2 at)
	{
		float h = Screen.height;
		Vector2 m = Home(false);
		bool right = m.x > Screen.width / 2f;
		return (right ? Screen.width - at.x : at.x) < Mathf.Max(h * 0.68f, (right ? Screen.width - m.x : m.x) + h * 0.3f) && at.y < Mathf.Max(h * 0.75f, m.y + h * 0.3f);
	}

	private static bool Drawn(string stick, out float alpha)
	{
		bool own = PortControls.Touch(stick, out PortControls.Place p);
		alpha = own && p.alpha > 0f ? p.alpha : PortControls.Alpha;
		return !own || !p.hidden;
	}

	// "Aim, then lift": a short tap does the same, but the hook then holds as after aiming (dash, jump or another tap lets go).
	private static bool OnlyPressed(Finger f) => f.flick && f.home && !f.moved && !f.spent && !f.fired && PortControls.Hook != PortControls.HookWay.Tap;

	private const float TapTime = 0.3f;

	private static void Press(Finger f)
	{
		f.spent = latched = true;
		byPress = PortControls.Hook == PortControls.HookWay.Flick;
		latchFrom = Time.unscaledTime;
	}

	private static bool Connected
	{
		get
		{
			Player p = PlayerBase.DefaultPlayer;
			return p != null && (p.state == Player.State.Hooked || p.state == Player.State.MoveConnection || p.state == Player.State.HoldingWindingAiming);
		}
	}

	// The DLC's gun is held until then after a short press.
	private static float gunUntil;

	private const float ShortPress = 0.25f, ShortDash = 0.35f;

	private static void Lifted(Finger f)
	{
		// "Aim, then lift": dash or jump pressed shortly while hooked lets the hook go (dash after its push); held longer the hook stays (jump reels in)
		if (f.pad >= 0)
		{
			if ((Pads[f.pad].key == KeyCode.LeftShift || Pads[f.pad].key == KeyCode.Space) && f.padHooked && latched && PortControls.Hook == PortControls.HookWay.Lift && Time.unscaledTime - f.padFrom < (Pads[f.pad].key == KeyCode.LeftShift ? ShortDash : ShortPress))
			{
				latched = false;
			}
			return;
		}
		if (f.stick && latched && byPress && Connected)
		{
			latched = false;
			return;
		}
		if (Dlc)
		{
			gunUntil = f.flick && f.home && !f.moved ? Time.unscaledTime + 0.05f : gunUntil;
			return;
		}
		if (OnlyPressed(f))
		{
			if (PortControls.Hook == PortControls.HookWay.Flick || Time.unscaledTime - f.began < TapTime)
			{
				Press(f);
			}
			return;
		}
		if (f.flick && !f.fired && f.aimed > 1 && PortControls.Hook == PortControls.HookWay.Lift)
		{
			latched = true;
			byPress = false;
			latchFrom = Time.unscaledTime;
		}
	}

	// The DLC's gun on the same stick: pushing aims, letting go shoots; pressed without dragging it shoots where the player walks or looks.
	private static void Gun(Finger f)
	{
		float size = Screen.height * PortControls.StickSize;
		Vector2 d = f.at - f.start;
		if (d.magnitude > size * 1.25f)
		{
			f.start = f.at - d.normalized * size * 1.25f;
			d = f.at - f.start;
		}
		if (d.magnitude / size >= PortControls.AimFrom)
		{
			f.moved = true;
			touchAim = d.normalized;
		}
		if (f.moved || f.home)
		{
			f.fired = true;
			now.Add(KeyCode.Mouse1);
		}
	}

	private static Vector2 walkAim;

	// As with a gamepad (Sub Mouse = left stick): without aiming, the line follows the walking stick. Only sideways it keeps its height and turns to that side,
	// because a level line meets nothing to hook in most places.
	private static void WalkAim(Vector2 d)
	{
		if (!playing || !PortControls.Flick || d.magnitude < 0.35f)
		{
			return;
		}
		Player p = PlayerBase.DefaultPlayer;
		if (p == null || p.state == Player.State.HoldingWindingAiming)
		{
			walkAim = d.normalized;
		}
		else if (p.state == Player.State.Holding && !latched)
		{
			if (Mathf.Abs(d.y) > 0.45f)
			{
				walkAim = d.normalized;
			}
			else if (p.grabIcon != null && p.grabIcon.MouseDir.x * d.x < 0f)
			{
				walkAim = new Vector2(-p.grabIcon.MouseDir.x, p.grabIcon.MouseDir.y);
			}
		}
	}

	private static void Flick(Finger f)
	{
		float size = Screen.height * PortControls.StickSize;
		Vector2 d = f.at - f.start;
		// the stick follows the thumb
		if (d.magnitude > size * 1.25f)
		{
			f.start = f.at - d.normalized * size * 1.25f;
			d = f.at - f.start;
		}
		float push = d.magnitude / size;
		f.moved |= push >= PortControls.AimFrom;
		if (latched && f.spent)
		{
			// the hook holds by itself: the thumb may aim (at a caught enemy) or slide onto a button
			if (push >= PortControls.AimFrom)
			{
				touchAim = d.normalized;
			}
			int slid = PadAt(f.at, 1.1f);
			if (slid >= 0)
			{
				now.Add(Pads[slid].key);
			}
			return;
		}
		if (f.fired)
		{
			now.Add(KeyCode.Mouse0);
			// a miss: back to the middle makes it ready again without lifting the thumb
			if (!Hooked && push < PortControls.AimFrom)
			{
				f.fired = f.free = false;
				f.aimed = 0;
				return;
			}
			if (Hooked)
			{
				int i = PadAt(f.at, 1.1f);
				if (i < 0)
				{
					f.free = true;
				}
				else if (f.free)
				{
					now.Add(Pads[i].key);   // the thumb slides onto a button, the hook keeps holding
				}
				return;
			}
		}
		if (push < PortControls.AimFrom)
		{
			f.aimed = 0;
			if (PortControls.Hook == PortControls.HookWay.Flick && OnlyPressed(f) && Time.unscaledTime - f.began > PressTime)
			{
				Press(f);
			}
			return;
		}
		touchAim = d.normalized;
		if (f.fired)
		{
			return;
		}
		if (f.aimed++ == 0)
		{
			f.since = Time.unscaledTime;
		}
		// the game looks at the direction first, the hook is pressed two frames later
		bool lift = PortControls.Hook == PortControls.HookWay.Lift;
		if (!lift && push >= PortControls.FireFrom && f.aimed > 2)
		{
			f.fired = true;
			now.Add(KeyCode.Mouse0);
		}
		else if ((lift || push < PortControls.FireFrom) && PortControls.SlowAfter < 0.99f && Time.unscaledTime - f.since > PortControls.SlowAfter)
		{
			now.Add(KeyCode.Mouse1);   // slow motion while the player takes aim
		}
	}

	private static readonly Dictionary<int, Finger> Fingers = new Dictionary<int, Finger>();

	// Fingers of a test (number, place in pixels); null = the real screen.
	public static Dictionary<int, Vector2> TestFingers;

	private static bool Touching => TestFingers != null || Application.isMobilePlatform;

	// The game shows the touch buttons in its texts and tutorials (PortTuto).
	public static bool TouchIcons => Touching && !PortPad.Active;

	public static bool SwordOnE => Dlc && PortControls.Flick;

	private static Vector2 pointer = new Vector2(-1f, -1f);

	// Where the game takes the mouse to be: on a phone the last place touched for the hook.
	public static Vector3 Pointer => !Touching ? Input.mousePosition : pointer.x < 0f ? new Vector3(Screen.width / 2f, Screen.height / 2f, 0f) : (Vector3)pointer;

	private static void Put(int id, Vector2 at)
	{
		if (!Fingers.TryGetValue(id, out Finger f))
		{
			Fingers[id] = f = new Finger { start = at };
			f.pad = PadAt(at, 1.25f);
			f.menu = f.pad < 0 && (PortMenu.Page != null || Starting);
			f.stick = f.pad < 0 && !f.menu && WalkSide(at) && !(playing && PortControls.Flick && (at - HookHome).magnitude < Screen.height * PortControls.StickSize);
			f.flick = f.pad < 0 && !f.menu && !f.stick && playing && PortControls.Flick;
			f.home = f.flick && (at - HookHome).magnitude < Screen.height * Mathf.Max(PortControls.StickSize, 0.1f) * 1.15f;
			f.began = Time.unscaledTime;
			f.spent = f.flick && latched;   // this press only lets go
			latched &= !f.flick;
		}
		f.at = at;
		f.seen = true;
		if (f.menu)
		{
			PortMenu.Put(id, at);
		}
	}

	// The DLC's player has a sword (tap), a gun, a burst and healing on the same keys.
	private static bool Dlc => !PlayerBase.IsNull && PlayerBase.DlcPlayer != null;

	private static bool GunHeld { get { foreach (Finger f in Fingers.Values) { if (f.pad >= 0 && Pads[f.pad].key == KeyCode.Mouse1) { return true; } } return false; } }

	private static void Touches()
	{
		foreach (Finger f in Fingers.Values)
		{
			f.seen = false;
		}
		if (TestFingers != null)
		{
			foreach (KeyValuePair<int, Vector2> pair in TestFingers)
			{
				Put(pair.Key, pair.Value);
			}
		}
		else if (!PortTest.Open)
		{
			for (int i = 0; i < Input.touchCount; i++)
			{
				Touch touch = Input.GetTouch(i);
				if (touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled)
				{
					Put(touch.fingerId, touch.position);
				}
			}
		}
		foreach (int id in new List<int>(Fingers.Keys))
		{
			if (!Fingers[id].seen)
			{
				if (Fingers[id].menu)
				{
					PortMenu.Lift(id, Fingers[id].at);
				}
				else
				{
					Lifted(Fingers[id]);
				}
				Fingers.Remove(id);
			}
		}
		if (latched)
		{
			// a miss, or the hook came back by itself: nothing to hold any more
			latched = Time.unscaledTime - latchFrom < 0.2f || Hooked;
			now.Add(KeyCode.Mouse0);
		}
		if (Time.unscaledTime < gunUntil)
		{
			now.Add(KeyCode.Mouse1);
		}
		foreach (Finger f in Fingers.Values)
		{
			if (f.pad >= 0)
			{
				// a thumb may slide from one button to the next
				int next = PadAt(f.at, 1f);
				if (next >= 0 && next != f.pad || f.padFrom == 0f)
				{
					f.pad = next >= 0 ? next : f.pad;
					f.padFrom = Time.unscaledTime;
					f.padHooked = latched && Connected;
				}
				now.Add(Pads[f.pad].key);
				if (Dlc && PortControls.Flick && Pads[f.pad].key == KeyCode.E)
				{
					now.Add(KeyCode.Mouse0);   // use and sword share a button, as on a gamepad
				}
			}
			else if (f.menu || PortMenu.Page != null)
			{
				// PortMenu; a thumb that was on a stick when the menu opened does nothing
			}
			else if (f.flick && Dlc)
			{
				Gun(f);
			}
			else if (f.flick)
			{
				Flick(f);
			}
			else if (f.stick)
			{
				Vector2 d = (f.at - f.start) / (Screen.height * PortControls.MoveSize);
				WalkAim(d);
				if (Mathf.Abs(d.x) > 0.35f)
				{
					now.Add(d.x > 0f ? KeyCode.D : KeyCode.A);
				}
				if (Mathf.Abs(d.y) > 0.55f)
				{
					now.Add(d.y > 0f ? KeyCode.W : KeyCode.S);
				}
			}
			else
			{
				// the aim goes there first; the hook is pressed two frames later, when the game has looked at the new place
				pointer = f.at;
				if (f.age++ >= 2 && !(Dlc && GunHeld))   // DLC: while the gun button is held, a finger only aims
				{
					now.Add(KeyCode.Mouse0);
				}
			}
		}
	}

	private static readonly HashSet<KeyCode> now = new HashSet<KeyCode>();

	private static readonly HashSet<KeyCode> before = new HashSet<KeyCode>();

	// Keys held by a test, in place of a hand on the keyboard.
	public static readonly HashSet<KeyCode> Held = new HashSet<KeyCode>();

	// Aiming stick (right stick of a gamepad in the game); set by a test.
	public static Vector2 Aim;

	public static readonly List<Rewired.Joystick> Joysticks = new List<Rewired.Joystick>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Begin()
	{
		DontDestroyOnLoad(new GameObject("PortInput").AddComponent<PortInput>().gameObject);
	}

	private void Update()
	{
		before.Clear();
		before.UnionWith(now);
		now.Clear();
		now.UnionWith(Held);
		PortPad.Poll();
		foreach (KeyCode[] codes in Keys.Values)
		{
			foreach (KeyCode code in codes)
			{
				// On a phone a touch also counts as the left mouse button; fingers are handled in Touches().
				if (Input.GetKey(code) && !(Application.isMobilePlatform && code >= KeyCode.Mouse0))
				{
					now.Add(code);
				}
			}
		}
		touchAim = walkAim = Vector2.zero;
		if (PortMenu.Page != null)
		{
			PortPage.Fit(PortMenu.Page);
		}
		if (Touching)
		{
			playing = PortMenu.Page == null && Playing;
			Touches();
			if (Fingers.Count > 0)
			{
				if (Starting)
				{
					now.Add(KeyCode.Space);
				}
				PortPad.Active = false;
			}
		}
	}

	private static Rect Area(int i)
	{
		float h = Screen.height, x = Pads[i].x, y = Pads[i].y, r = Pads[i].r;
		bool right = Pads[i].right;
		if (PortControls.Touch(Pads[i].id, out PortControls.Place p))
		{
			(right, x, y, r) = (p.right, p.x, p.y, p.r);
		}
		return new Rect((right ? Screen.width - x * h : x * h) - r * h, (y - r) * h, r * h * 2f, r * h * 2f);
	}

	private void OnGUI()
	{
		if (!Touching || PortPad.Active)   // a gamepad needs no buttons on the screen; a touch brings them back
		{
			return;
		}
		if (Event.current.type != EventType.Repaint)
		{
			return;
		}
		for (int i = 0; i < Pads.Length; i++)
		{
			if (!Shown(i))
			{
				continue;
			}
			Rect r = Area(i);
			r.y = Screen.height - r.y - r.height;
			Button(r, Picture(i), PortControls.Touch(Pads[i].id, out PortControls.Place p) && p.alpha > 0f ? p.alpha : PortControls.Alpha, Pressed(i), Color.white);
		}
		float h = Screen.height, k = h * PortControls.MoveSize * 1.2f;
		Vector2 c = Home(false), knob = c;
		bool hook = playing && PortControls.Flick;
		float s = h * PortControls.StickSize;
		Vector2 hc = HookHome, hk = hc;
		bool aiming = latched || Time.unscaledTime < gunUntil;
		foreach (Finger f in Fingers.Values)
		{
			if (f.stick)
			{
				c = f.start;
				knob = f.at;
			}
			if (f.flick)
			{
				hc = f.start;
				hk = f.at;
				aiming |= f.fired;
			}
		}
		if (Drawn("MOVE", out float a) && PortMenu.Page == null && !Starting)
		{
			Circle(false, c, k, 0.22f * a, Color.black);
			Circle(true, c, k, 0.45f * a, Color.white);
			Circle(false, c + Vector2.ClampMagnitude(knob - c, k), k * 0.42f, 0.28f * a, Color.white);
			Circle(true, c + Vector2.ClampMagnitude(knob - c, k), k * 0.42f, 0.8f * a, Color.white);
		}
		if (hook && Drawn("HOOK", out a))
		{
			Circle(true, hc, s, 0.55f * a, Green);
			Vector2 at = hc + Vector2.ClampMagnitude(hk - hc, s);
			Button(new Rect(at.x - s * 0.6f, h - at.y - s * 0.6f, s * 1.2f, s * 1.2f), Dlc ? "GUN" : "HOOK", a, aiming, Green);
		}
		GUI.color = Color.white;
	}

	private static readonly Color Green = new Color(0.36f, 0.79f, 0.65f);

	private static string Picture(int i) => !Dlc ? Pads[i].label == "JUMP" ? "JUMP" : Pads[i].id : Pads[i].key == KeyCode.Mouse1 ? "GUN" : Pads[i].key == KeyCode.LeftShift ? "BURST" : Pads[i].key == KeyCode.F ? "HEAL" : Pads[i].id == "JUMP2" ? "JUMP" : Pads[i].key == KeyCode.E && PortControls.Flick ? "SWORD" : Pads[i].id;

	private static bool Pressed(int i)
	{
		foreach (Finger f in Fingers.Values)
		{
			if (f.pad == i)
			{
				return true;
			}
		}
		return Held.Contains(Pads[i].key);
	}

	// Whole pixels, so the thin lines stay sharp.
	private static Rect Whole(Vector2 middle, float r)
	{
		int px = Mathf.Max(8, Mathf.RoundToInt(r * 2f));
		return new Rect(Mathf.Round(middle.x - px / 2f), Mathf.Round(middle.y - px / 2f), px, px);
	}

	private static float Line(float r) => Mathf.Max(1.5f, r * 0.02f);

	private static void Circle(bool ring, Vector2 at, float r, float alpha, Color c)
	{
		Rect a = Whole(new Vector2(at.x, Screen.height - at.y), r);
		GUI.color = new Color(c.r, c.g, c.b, alpha);
		GUI.DrawTexture(a, ring ? PortIcons.Ring((int)a.width, Line(r)) : PortIcons.Disc((int)a.width));
	}

	// c: colour of the ring; a pressed button is filled and ringed in green.
	private static void Button(Rect r, string picture, float alpha, bool pressed, Color c)
	{
		Rect a = Whole(r.center, r.width / 2f);
		int px = (int)a.width;
		GUI.color = pressed ? new Color(Green.r, Green.g, Green.b, 0.4f * alpha) : new Color(0.04f, 0.05f, 0.07f, 0.42f * alpha);
		GUI.DrawTexture(a, PortIcons.Disc(px));
		c = pressed ? Green : c;
		GUI.color = new Color(c.r, c.g, c.b, (pressed ? 1f : 0.55f) * alpha);
		GUI.DrawTexture(a, PortIcons.Ring(px, Line(px / 2f)));
		int inner = Mathf.RoundToInt(px * 0.56f);
		inner -= (px - inner) % 2;
		Texture2D t = PortIcons.Get(picture, inner, Mathf.Max(2f, px * 0.016f));
		if (t != null)
		{
			GUI.color = new Color(1f, 1f, 1f, 0.95f * alpha);
			GUI.DrawTexture(new Rect(a.x + (px - inner) / 2, a.y + (px - inner) / 2, inner, inner), t);
		}
	}

	private static bool Any(HashSet<KeyCode> set, string action)
	{
		if (Keys.TryGetValue(action, out KeyCode[] codes))
		{
			foreach (KeyCode code in codes)
			{
				if (set.Contains(code))
				{
					return true;
				}
			}
		}
		return false;
	}

	public static bool GetButton(string action) => Any(now, action) || PortPad.Now.Contains(action);

	private static bool Was(string action) => Any(before, action) || PortPad.Before.Contains(action);

	public static bool GetButtonDown(string action) => GetButton(action) && !Was(action);

	public static bool GetButtonUp(string action) => !GetButton(action) && Was(action);

	public static bool GetAnyButton() => now.Count > 0 || PortPad.Now.Count > 0;

	// While the aiming stick is used the buttons count as gamepad buttons, so the game stays in gamepad mode.
	public static bool AnyKeyDown() => Aim == Vector2.zero && !AsPad && !now.IsSubsetOf(before);

	public static bool GetAnyButtonDown() => !now.IsSubsetOf(before) || !PortPad.Now.IsSubsetOf(PortPad.Before);

	public static bool GetAnyButtonUp() => !before.IsSubsetOf(now) || !PortPad.Before.IsSubsetOf(PortPad.Now);

	// The game binds the axes to a gamepad only.
	public static float GetAxis(string action) => Aiming == Vector2.zero ? walkAim == Vector2.zero ? PortPad.Axis(action) : action == "Sub Mouse Horizontal" ? walkAim.x : action == "Sub Mouse Vertical" ? walkAim.y : 0f : action == "Mouse Horizontal" ? Aiming.x : action == "Mouse Vertical" ? Aiming.y : 0f;

	public static float GetAxisRaw(string action) => PortPad.Axis(action);
}

// Gamepads. The tables are the game's own (Rewired): the button layout from Rewired.prefab (dual analog gamepad template), the Android rows of its
// controller files, dead zones from its input behaviours. How a stick value counts was read in GameAssembly.dll (GetCalibratedAxisValueClamped, InputActionData).
public static class PortPad
{
	// action, element, range (0 whole, 1 plus, 2 minus), contribution (1 = minus), a button from this value on
	private static readonly (string action, int element, int range, int minus, float dead)[] Layout =
	{
		("Move Right", 0, 1, 0, 0.1f), ("Move Left", 0, 2, 0, 0.1f), ("Move Up", 1, 1, 0, 0.1f), ("UnRappelling", 1, 1, 0, 0.1f),
		("Move Down", 1, 2, 0, 0.1f), ("Rappelling", 1, 2, 0, 0.1f), ("Mouse Horizontal", 2, 0, 0, 0.1f), ("Sub Mouse Horizontal", 0, 0, 0, 0.1f),
		("D Pad Mouse Horizontal", 20, 0, 0, 0.1f), ("D Pad Mouse Horizontal", 22, 0, 1, 0.1f), ("Mouse Vertical", 3, 0, 0, 0.1f), ("Sub Mouse Vertical", 1, 0, 0, 0.1f),
		("D Pad Mouse Vertical", 19, 0, 0, 0.1f), ("D Pad Mouse Vertical", 21, 0, 1, 0.1f), ("Dash", 11, 0, 0, 0.1f), ("Charge", 11, 0, 0, 0.1f),
		("Left Shoulder 2", 11, 0, 0, 0.1f), ("Hook", 13, 0, 0, 0.1f), ("DLCRangeAttack", 13, 0, 0, 0.1f), ("Right Shoulder 2", 13, 0, 0, 0.1f),
		("Move Up", 19, 0, 0, 0.1f), ("Move Right", 20, 0, 0, 0.1f), ("Move Down", 21, 0, 0, 0.1f), ("Move Left", 22, 0, 0, 0.1f),
		("Winding", 4, 0, 0, 0.1f), ("Jump", 4, 0, 0, 0.1f), ("Interaction", 7, 0, 0, 0.1f), ("Special Interaction", 8, 0, 0, 0.1f),
		("BulletTime", 2, 1, 0, 0.1f), ("BulletTime", 2, 2, 0, 0.1f), ("BulletTime", 3, 1, 0, 0.1f), ("BulletTime", 3, 2, 0, 0.1f),
		("DLCBurst", 11, 0, 0, 0.1f), ("DLCHealthRestore", 8, 0, 0, 0.1f), ("DLCMeleeAttack", 7, 0, 0, 0.1f), ("Aim", 2, 1, 0, 0.5f),
		("Aim", 3, 1, 0, 0.5f), ("Aim", 2, 2, 0, 0.5f), ("Aim", 3, 2, 0, 0.5f), ("UIUp", 19, 0, 0, 0.95f),
		("UIRight", 20, 0, 0, 0.95f), ("UIDown", 21, 0, 0, 0.95f), ("UILeft", 22, 0, 0, 0.95f), ("UIInput", 4, 0, 0, 0.5f),
		("Report", 14, 0, 0, 0.5f), ("Menu", 15, 0, 0, 0.5f), ("Cancel", 15, 0, 0, 0.5f), ("UIRight", 0, 1, 0, 0.95f),
		("UILeft", 0, 2, 0, 0.95f), ("UIUp", 1, 1, 0, 0.95f), ("UIDown", 1, 2, 0, 0.95f), ("Back", 5, 0, 0, 0.5f),
		("UISubInput", 11, 0, 0, 0.5f)
	};

	// names are patterns; only for old Android (before 8, no key map); names; element=source
	// source: A stick or trigger, B button; a axis, b button, k key; + - half of it, ! turned round; d dead zone; c zero/min/max
	private static readonly (bool pattern, bool old, string names, string map)[] Pads =
	{
		(false, false, "NES30              NES30 Joystick\tFC30              FC30 Joystick", "0=Ba0+ d0.1;1=Ba1- d0.1;4=Bb16;5=Bb15;7=Bb19;8=Bb18"),   // 8Bitdo NES30: Wired mode
		(false, false, "8Bitdo NES30 GamePad Joystick\t8Bitdo FC30 GamePad Joystick\t8Bitdo NES30 GamePad\t8Bitdo FC30 GamePad", "0=Ba0+ d0.1;1=Ba1- d0.1;4=Bb1;5=Bb0;7=Bb3;8=Bb2;11=Bb4;13=Bb5;14=Bb11;15=Bb10"),   // 8Bitdo NES30: Joystick mode, Mode 1
		(false, false, "8Bitdo NES30 Pro    8Bitdo NES30 Pro\t8Bitdo FC30 Pro    8Bitdo FC30 Pro\t8Bitdo NES30 Pro\t8Bitdo FC30 Pro\t8Bitdo N30 Pro    8Bitdo N30 Pro\t8Bitdo F30 Pro    8Bitdo F30 Pro\t8Bitdo N30 Pro\t8Bitdo F30 Pro\t8Bitdo AP40 GamePad\t8Bitdo AP40    8Bitdo AP40\t8Bitdo AP40\t8Bitdo AP40    8Bitdo AP40", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb1;5=Bb0;7=Bb3;8=Bb2;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // 8Bitdo FC30 Pro: Wired mode, Mode 1
		(false, false, "8Bitdo N64         8Bitdo N64     \t8Bitdo N64 GamePad", "0=Aa0 d0.01;1=Aa1! d0.01;4=Bb0;5=Bb2;6=Bb7;7=Bb1;8=Bb3;9=Bb6;11=Bb4;12=Bb5;13=Bb11;15=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // 8Bitdo RB8-64: Wired mode (mode 5), Joystick mode (mode1)
		(false, false, "8Bitdo SN30 Pro  8Bitdo SN30 Pro\t8Bitdo SF30 Pro  8Bitdo SF30 Pro\t8Bitdo SN30 Pro\t8Bitdo SF30 Pro\t8BitDo SN30 Pro+  8BitDo SN30 Pro+\t8BitDo SN30 Pro+", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb1;5=Bb0;7=Bb3;8=Bb2;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // 8Bitdo SN30 Pro / SF30 Pro: Android mode
		(false, false, "SNES30              SNES30 Joy\tFC30              FC30 Joy", "0=Ba0+ d0.1;1=Ba1- d0.1;4=Bb16;5=Bb15;7=Bb19;8=Bb18"),   // 8Bitdo SNES30 and SFC30: Wired mode
		(false, false, "8Bitdo SNES30 GamePad Joystick\t8Bitdo SFC30 GamePad Joystick\t8Bitdo SNES30 GamePad\t8Bitdo SFC30 GamePad", "0=Ba0+ d0.1;1=Ba1- d0.1;4=Bb1;5=Bb0;7=Bb3;8=Bb2;11=Bb4;13=Bb5;14=Bb11;15=Bb10"),   // 8Bitdo SNES30 and SFC30: Joystick mode, Mode 1
		(false, false, "8Bitdo Zero GamePad", "4=Bb0;5=Bb1;7=Bb2;8=Bb3;11=Bb4;13=Bb5;14=Bb11;15=Bb10;25=Bb10"),   // 8Bitdo Zero (wireless): 
		(true, false, "Amazon Fire Game Controller.*", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.05;12=Bb5;13=Aa11 d0.05;14=Bb11;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Amazon Fire Game Controller: 
		(false, false, "BUFFALO INC. BUFFALO BGC-FC801 USB Gamepad", "0=Ba0+ d0.01;1=Ba1- d0.01;4=Bb16;5=Bb15;7=Bb17;8=Bb18;11=Bb19"),   // Buffalo BGCFC801 NES Gamepad: 
		(false, false, "USB,2-axis 8-button gamepad  ", "0=Ba4+ d0.1;1=Ba5- d0.1;4=Bb1;5=Bb0;7=Bb3;8=Bb2;11=Bb6;13=Bb7;14=Bb4;15=Bb5"),   // Buffalo BSGP801 SNES Gamepad: 
		(false, false, "Sysgration Ltd. Elecom Wired Gamepad", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb13;5=Bb2;7=Bb0;8=Bb1;10=Bb3;11=Bb4;12=Bb14;13=Bb5;14=Bb6;15=Bb7;17=Bb11;18=Bb10;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba4- d0.1;22=Ba5+ d0.1"),   // Elecom JC-U3312: 
		(false, false, "HuiJia  USB GamePad\tmayflash limited MAYFLASH GameCube Controller Adapter\tMAYFLASH GameCube Controller Adapter", "0=Aa0 d0.15 c0/-0.75/0.75;1=Aa1! d0.15 c0/-0.75/0.75;2=Aa3 d0.15 c0/-0.65/0.73;3=Aa2! d0.15 c0/-0.73/0.65;4=Bb17;5=Bb16;7=Bb18;8=Bb15;11=Aa13 d0.1 c-0.68/-0.68/0.77;13=Aa14 d0.1 c-0.68/-0.68/0.77;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Gamecube Controller (Mayflash USB 2-port): 
		(true, false, "^([xX]iaoji )?Gamesir-G3[svw]?($| [0-9]+.*)", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa11 d0;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // GameSir G3 Series: 
		(true, false, "^([xX]iaoji )?Gamesir-G4[svw]?($| [0-9]+.*)", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa11 d0;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // GameSir G4 Series: 
		(true, false, "GameStick Controller.*", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;11=Bb4;13=Bb5;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // GameStick Controller: 
		(false, false, "Jess Tech GGE909 PC Recoil Pad", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa3 d0.05;3=Aa2! d0.05;4=Bb17;5=Bb16;7=Bb18;8=Bb15;10=Bb19;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // GGE909 Recoil: 
		(false, false, "ASUS Gamepad", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa2 d0.05;3=Aa3! d0.05;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa11 d0;14=Bk27;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Google Nexus Player Gamepad: 
		(false, false, "idroid:con", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa2 d0.05;3=Aa3! d0.05;4=Bb16;5=Bb17;7=Bb15;8=Bb18;10=Bb19;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // idroid:con Snakebyte (M1): 
		(false, false, "ipega classic gamepad", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.01;12=Bb5;13=Aa11 d0.01;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // ipega BLUETOOTH Classic GamePad: 
		(false, false, "PG-9021", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb2;5=Bb1;7=Bb3;8=Bb0;10=Bb6;11=Aa12 d0.01;12=Bb7;13=Aa11 d0.01;14=Bb8;15=Bb9;17=Bb10;18=Bb11;19=Bb12;20=Bb13;21=Bb14;22=Bb15"),   // ipega BLUETOOTH Classic GamePad: PG-9021 new firmware / model
		(false, false, "ipega media gamepad controller", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // ipega Multi-Media Bluetooth Controller: 
		(false, false, "ipega gamepad controller", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;11=Bb4;13=Bb5;14=Bb6;15=Bb7;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // ipega Wireless Gamepad Controller: 
		(false, false, "Logitech Logitech Dual Action", "0=Aa0 d0.25;1=Aa1! d0.25;2=Aa2 d0.25;3=Aa3! d0.25;4=Bb2;5=Bb3;7=Bb0;8=Bb1;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Logitech Dual Action: 
		(false, false, "Generic X-Box pad", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa13 d0.15;3=Aa14! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa2 d0.05 c-1/-1/1;12=Bb5;13=Aa3 d0.05 c-1/-1/1;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Logitech F310 (X): 
		(false, false, "Logitech Logitech Cordless RumblePad 2", "0=Aa0 d0.25;1=Aa1! d0.25;2=Aa2 d0.25;3=Aa3! d0.25;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Logitech F710 (D): 
		(false, false, "Generic X-Box pad", ""),   // Logitech F710 (X): 
		(false, false, "Mad Catz C.T.R.L.R ", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa2 d0.05;3=Aa3! d0.05;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.01;12=Bb5;13=Aa11 d0.01;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Mad Catz C.T.R.L.R: 
		(false, false, "Mad Catz Micro C.T.R.L.R", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa2 d0.05;3=Aa3! d0.05;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.02;12=Bb5;13=Aa11 d0.02;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.01;20=Ba4+ d0.01;21=Ba5+ d0.01;22=Ba4- d0.01"),   // MadCatz Micro C.T.R.L.R: 
		(true, false, "Microsoft X-Box 360 pad\tXbox 360 Wireless Receiver\tGeneric X-Box pad\t.*x[\\-]*box[ ]*360.*\tMad Catz, Inc\\. Street Fighter IV FightStick TE", "0=Aa0 d0.25;1=Aa1! d0.25;2=Aa2 d0.25;3=Aa3! d0.25;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;12=Bb5;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1;11=Aa6 d0.05;13=Aa7 d0.05"),   // Xbox 360 Controller: 
		(true, false, "Xbox Wireless Controller.*", "0=Aa0 d0.2;1=Aa1! d0.2;2=Aa2 d0.2;3=Aa3! d0.2;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12+ d0.05;12=Bb5;13=Aa11+ d0.05;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.25;20=Ba4+ d0.25;21=Ba5+ d0.25;22=Ba4- d0.25"),   // Xbox One Controller: Xbox One S Controller (orig fw)
		(true, true, "Xbox Wireless Controller.*", "0=Aa0 d0.2;1=Aa1! d0.2;2=Aa2 d0.2;3=Aa3! d0.2;4=Bb0;5=Bb1;7=Bb13;8=Bb2;10=Bb3;11=Aa13+ d0.05 c-1/-1/1;12=Bb14;13=Aa14+ d0.05 c-1/-1/1;14=Bb4;15=Bb5;16=Bk319;17=Bb6;18=Bb7;19=Ba5- d0.25;20=Ba4+ d0.25;21=Ba5+ d0.25;22=Ba4- d0.25"),   // Xbox One Controller: Xbox One S Controller (fw 3.1.1221.0) U4.5+
		(false, false, "Moga 2 HID", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa11 d0;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Moga Hero Power: 
		(false, false, "Moga Pro 2 HID", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa11 d0;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Moga Pro Power: 
		(false, false, "Joy-Con (L)", "0=Aa4 d0;1=Aa5! d0;17=Bb11;4=Bb0;5=Bb1;7=Bb13;8=Bb2;11=Bb3;13=Bb14;15=Bb6;14=Bb8;10=Bb9"),   // Nintendo Switch 2 Joy-Con (L): 
		(false, false, "Joy-Con (R)", "0=Aa4 d0;1=Aa5! d0;17=Bb10;4=Bb0;5=Bb1;7=Bb13;8=Bb2;11=Bb4;13=Bb14;15=Bb7;14=Bb12;10=Bb9"),   // Nintendo Switch 2 Joy-Con (R): 
		(false, false, "Pro Controller", "0=Aa0 d0.2 c0/-0.66/0.76;1=Aa1! d0.2 c0/-0.74/0.72;2=Aa2 d0.2 c0/-0.71/0.73;3=Aa3! d0.2 c0/-0.8/0.69;4=Bb0;5=Bb1;7=Bb13;8=Bb2;10=Bb3;11=Bb4;12=Bb14;13=Bb5;14=Bb6;15=Bb7;16=Bb8;17=Bb11;18=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nintendo Switch 2 Pro Controller: 
		(false, false, "Joy-Con (L)", "0=Aa4 d0;1=Aa5! d0;17=Bb11;4=Bb0;5=Bb1;7=Bb13;8=Bb2;11=Bb3;13=Bb14;15=Bb6;14=Bb8;10=Bb9"),   // Nintendo Switch Joy-Con (L): 
		(false, false, "Joy-Con (R)", "0=Aa4 d0;1=Aa5! d0;17=Bb10;4=Bb0;5=Bb1;7=Bb13;8=Bb2;11=Bb4;13=Bb14;15=Bb7;14=Bb12;10=Bb9"),   // Nintendo Switch Joy-Con (R): 
		(false, false, "Pro Controller", "0=Aa0 d0.2 c0/-0.66/0.76;1=Aa1! d0.2 c0/-0.74/0.72;2=Aa2 d0.2 c0/-0.71/0.73;3=Aa3! d0.2 c0/-0.8/0.69;4=Bb0;5=Bb1;7=Bb13;8=Bb2;10=Bb3;11=Bb4;12=Bb14;13=Bb5;14=Bb6;15=Bb7;16=Bb8;17=Bb11;18=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nintendo Switch Pro Controller: 
		(false, false, "Nintendo Switch Pro Controller", "0=Aa0 d0.2 c0/-0.66/0.76;1=Aa1! d0.2 c0/-0.74/0.72;2=Aa2 d0.2 c0/-0.71/0.73;3=Aa3! d0.2 c0/-0.8/0.69;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nintendo Switch Pro Controller: 
		(false, false, "NVIDIA Corporation NVIDIA Controller v01.00\tNVIDIA Corporation NVIDIA Controller v01.01\tNVIDIA Corporation NVIDIA Controller v01.02\tNVIDIA Corporation NVIDIA Controller v01.03", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa6 d0.05;12=Bb5;13=Aa7 d0.05;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nvidia Shield Controller (original): Nvidia Android build
		(true, false, "NVIDIA Corporation NVIDIA Controller v01.*", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa6 d0.05;12=Bb5;13=Aa7 d0.05;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nvidia Shield Controller (2017 model): Nvidia Android build
		(true, false, "NVIDIA Controller v01.*", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.05;12=Bb5;13=Aa11 d0.05;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nvidia Shield Controller (2017 model): Non-Nvidia Android build
		(false, false, "Honey Bee           AIRFLO             ", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa3 d0.05;3=Aa2! d0.05;4=Bb15;5=Bb16;7=Bb17;8=Bb18;10=Bb19;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Nyko AirFlo EX: 
		(false, false, "NYKO PLAYPAD", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa2 d0.05;3=Aa3! d0.05;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;12=Bb5;14=Bk27;15=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nyko Playpad: 
		(false, false, "NYKO PLAYPAD PRO", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa2 d0.15;3=Aa3! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;12=Bb5;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Nyko Playpad Pro: 
		(false, false, "Oculus Touch Controller - Left", "0=Aa0 d0.01;1=Aa1! d0.01;7=Bb2;8=Bb3;10=Aa10 d0.01;11=Aa8 d0.01;15=Bb6;17=Bb8"),   // Oculus Touch - Left: 
		(false, false, "Oculus Touch Controller - Right", "2=Aa3 d0.01;3=Aa4! d0.01;4=Bb0;5=Bb1;12=Aa11 d0.01;13=Aa9 d0.01;18=Bb9"),   // Oculus Touch - Right: 
		(false, false, "OUYA Game Controller", "0=Aa0 d0.2;1=Aa1! d0.2;2=Aa13 d0.2;3=Aa14! d0.2;4=Bb0;5=Bb2;7=Bb1;8=Bb13;10=Bb3;11=Aa2 d0 c-1/-1/1;12=Bb14;13=Aa3 d0 c-1/-1/1;15=Bb9;17=Bb4;18=Bb5;19=Bb6;20=Bb10;21=Bb7;22=Bb11"),   // OUYA Gamepad: 
		(false, false, "2603666 CONTROLLER", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb17;5=Bb16;7=Bb18;8=Bb15;10=Bb19;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Radio Shack PC Gaming Controller: 
		(false, false, "Razer Serval", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa6 d0.05;12=Bb5;13=Aa7 d0.05;14=Bb11;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Razer Serval: 
		(false, false, "GS gamepad", "0=Aa0 d0.18;1=Aa1! d0.18;2=Aa2 d0.18;3=Aa3! d0.18;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Red Samurai Wireless Gamepad: 
		(false, false, "SAITEK P880", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa3 d0.15;3=Aa2! d0.15;4=Bb17;5=Bb18;7=Bb15;8=Bb16;9=Bb19;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Saitek P880: 
		(false, false, "Saitek P990 Dual Analog Pad", "0=Aa0 d0.02;1=Aa1! d0.02;2=Aa3 d0.02;3=Aa2! d0.02;4=Bb16;5=Bb17;7=Bb15;8=Bb18;10=Bb19;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Saitek P990: 
		(false, false, "Samsung Game Pad EI-GP20", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;11=Bb4;13=Bb5;14=Bb11;15=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Samsung Smartphone GamePad: Unity 4.5+
		(false, false, "ST-UBGC", "0=Aa0 d0.02;1=Aa1! d0.02;2=Aa2 d0.02;3=Aa3! d0.02;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Satechi ST-UBGC: 
		(true, true, "[dD]+ual[ ]*[sS]+ense", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa13 d0.15;3=Aa14! d0.15;4=Bb1;5=Bb13;7=Bb0;8=Bb2;10=Bb3;11=Aa2 d0 c-1/-1/1;12=Bb14;13=Aa3 d0 c-1/-1/1;14=Bb6;15=Bb7;16=Bb12;17=Bb11;18=Bb10;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Sony DualSense: No keymap
		(true, false, "[dD]+ual[ ]*[sS]+ense", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa2 d0.15;3=Aa3! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.05;12=Bb5;13=Aa11 d0.05;14=Bb11;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Sony DualSense: Keymap
		(false, false, "Twin USB Joystick", "0=Aa0 d0.25;1=Aa1! d0.25;2=Aa3 d0.25;3=Aa2! d0.25;4=Bb17;5=Bb16;7=Bb18;8=Bb15;11=Bb19;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Sony DualShock 2 (PS2 Adapter): Insten PS2 adapter
		(false, false, "Sony PLAYSTATION(R)3 Controller\tPLAYSTATION(R)3 Controller", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa2 d0.15;3=Aa3! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Sony DualShock 3: Sony DualShock 3
		(false, false, "Gasia Co.,Ltd PS(R) Gamepad", "0=Aa0 d0.1;1=Aa1! d0.1;2=Aa2 d0.1;3=Aa3! d0.1;4=Bb17;5=Bb16;7=Bb18;8=Bb15;10=Bb18;18=Ba5- d0;19=Ba4+ d0;20=Ba5+ d0;21=Ba4- d0"),   // Sony DualShock 3: Gasia Co.,Ltd PS3 Adapter
		(false, true, "Sony Computer Entertainment Wireless Controller\tSony Interactive Entertainment DUALSHOCK®4 USB Wireless Adaptor\tWireless Controller\tSony Interactive Entertainment Wireless Controller\tWireless Controller Touchpad", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa13 d0.15;3=Aa14! d0.15;4=Bb1;5=Bb13;7=Bb0;8=Bb2;10=Bb3;11=Aa2 d0 c-1/-1/1;12=Bb14;13=Aa3 d0 c-1/-1/1;14=Bb6;15=Bb7;16=Bb12;17=Bb11;18=Bb10;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Sony DualShock 4: No keymap
		(false, false, "Sony Computer Entertainment Wireless Controller\tSony Interactive Entertainment DUALSHOCK®4 USB Wireless Adaptor\tWireless Controller\tSony Interactive Entertainment Wireless Controller\tWireless Controller Touchpad", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa2 d0.15;3=Aa3! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.05;12=Bb5;13=Aa11 d0.05;14=Bb11;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Sony DualShock 4: Keymap
		(false, false, "Stadia Controller\tStadia Controller rev. A", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12+ d0;12=Bb5;13=Aa11+ d0;14=Bb11;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Stadia Gamepad: 
		(false, false, "[STANDARDIZED GAMEPAD]", "0=Aa0 d0.2;1=Aa1! d0.2;2=Aa2 d0.2;3=Aa3! d0.2;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.05;12=Bb5;13=Aa11 d0.05;14=Bk27;15=Bb10;16=Bb12;17=Bb8;18=Bb9;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // [STANDARDIZED GAMEPAD]: 
		(false, false, "Zeemote: SteelSeries FREE", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa2 d0.15;3=Aa3! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;11=Bb4;13=Bb5;14=Bb11;15=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // SteelSeries Free: 
		(false, false, "SteelSeries Stratus XL", "0=Aa0 d0.03;1=Aa1! d0.03;2=Aa2 d0.03;3=Aa3! d0.03;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0.01;12=Bb5;13=Aa11 d0.01;14=Bk27;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.01;20=Ba4+ d0.01;21=Ba5+ d0.01;22=Ba4- d0.01"),   // SteelSeries Stratus XL (HID): 
		(false, false, "Thrustmaster gamepad", "0=Aa0 d0.05;1=Aa1! d0.05;2=Aa2 d0.05;3=Aa3! d0.05;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Bb6;12=Bb5;13=Bb7;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Thrustmaster Score-A: 
		(false, false, "小米蓝牙手柄", "0=Aa0 d0.15;1=Aa1! d0.15;2=Aa13 d0.15;3=Aa14! d0.15;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa8 d0;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // XiaoMi Wireless Game Controller: Unity 4.5+
		(false, false, "ZD ZD-N+ Android", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12 d0;12=Bb5;13=Aa11 d0;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Zhidong N (Android Mode): 
		(false, false, "ZD ZD-N+", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb13;5=Bb1;7=Bb2;8=Bb0;10=Bb3;11=Bb4;12=Bb14;13=Bb5;14=Bb6;15=Bb7;17=Bb11;18=Bb10;19=Ba5- d0;20=Ba4+ d0;21=Ba5+ d0;22=Ba4- d0"),   // Zhidong N: 
		(false, false, "HJC Game ZD - V", "0=Aa0 d0.01;1=Aa1! d0.01;2=Aa2 d0.01;3=Aa3! d0.01;4=Bb13;5=Bb1;7=Bb2;8=Bb0;10=Bb3;11=Bb4;12=Bb14;13=Bb5;14=Bb6;15=Bb6;17=Bb11;18=Bb10;19=Ba5- d0.1;20=Ba4+ d0.1;21=Ba5+ d0.1;22=Ba4- d0.1"),   // Zhidong V+ (Direct Input mode): 
	};

	// Android's own order of the buttons; the game has it for the Xbox One pad and, the same, for DualSense and DualShock 4. For pads it does not know.
	private const string Standard = "0=Aa0 d0.2;1=Aa1! d0.2;2=Aa2 d0.2;3=Aa3! d0.2;4=Bb0;5=Bb1;7=Bb2;8=Bb3;10=Bb4;11=Aa12+ d0.05;12=Bb5;13=Aa11+ d0.05;14=Bb11;15=Bb10;17=Bb8;18=Bb9;19=Ba5- d0.25;20=Ba4+ d0.25;21=Ba5+ d0.25;22=Ba4- d0.25";

	// Numbers of these elements in the game's button pictures (its Xbox One controller file).
	private static readonly Dictionary<int, int> Pictures = new Dictionary<int, int> { { 0, 0 }, { 1, 1 }, { 2, 2 }, { 3, 3 }, { 4, 6 }, { 5, 7 }, { 7, 8 }, { 8, 9 }, { 10, 10 }, { 11, 4 }, { 12, 11 }, { 13, 5 }, { 14, 12 }, { 15, 13 }, { 16, 22 }, { 17, 14 }, { 18, 15 }, { 19, 16 }, { 20, 17 }, { 21, 18 }, { 22, 19 } };

	private class Source { public int element, number, range; public bool axis, turned, calibrated, moved; public char kind; public float dead, zero, min = -1f, max = 1f; }

	private static readonly Dictionary<string, List<Source>> Known = new Dictionary<string, List<Source>>();

	public static HashSet<string> Now = new HashSet<string>(), Before = new HashSet<string>();

	private static readonly Dictionary<string, float> Axes = new Dictionary<string, float>();

	private static readonly float[] element = new float[26];

	private static int held, heldBefore;

	// The pad was used last (not the screen).
	public static bool Active;

	// A test's pad: its name, and values such as "b0" or "a1" of joystick 1.
	public static string TestName;

	public static readonly Dictionary<string, float> TestRaw = new Dictionary<string, float>();

	public static bool AnyDown => (held & ~heldBefore) != 0;

	public static float Axis(string action) => Axes.TryGetValue(action, out float v) ? v : 0f;

	public static bool ElementOf(string action, out int picture)
	{
		picture = -1;
		foreach ((string action, int element, int range, int minus, float dead) l in Layout)
		{
			if (l.action.Equals(action, System.StringComparison.InvariantCultureIgnoreCase))
			{
				return Pictures.TryGetValue(PortControls.Element(l.action, l.element), out picture);
			}
		}
		return false;
	}

	private static int android = -1;

	private static bool OldAndroid
	{
		get
		{
			if (android < 0)
			{
				android = 26;
#if UNITY_ANDROID && !UNITY_EDITOR
				using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION")) android = version.GetStatic<int>("SDK_INT");
#endif
			}
			return android < 26;
		}
	}

	private static List<Source> Find(string name)
	{
		if (Known.TryGetValue(name, out List<Source> found))
		{
			return found;
		}
		string map = null;
		for (int pass = 0; pass < 2 && map == null; pass++)   // first the rows for this Android, then any row with the name
		{
			foreach ((bool pattern, bool old, string names, string map) p in Pads)
			{
				if (map != null || (pass == 0 && p.old != OldAndroid))
				{
					continue;
				}
				foreach (string n in p.names.Split('\t'))
				{
					if (p.pattern ? System.Text.RegularExpressions.Regex.IsMatch(name, n) : name == n)
					{
						map = p.map;
						break;
					}
				}
			}
		}
		Debug.Log("PORT PAD " + name + (map == null ? ": not in the game's list, Android's own order" : ": in the game's list"));
		found = new List<Source>();
		foreach (string s in (map ?? Standard).Split(';'))
		{
			string[] part = s.Substring(s.IndexOf('=') + 1).Split(' ');
			Source o = new Source { element = int.Parse(s.Substring(0, s.IndexOf('='))), axis = part[0][0] == 'A', kind = part[0][1], turned = part[0].Contains("!"), range = part[0].Contains("+") ? 1 : part[0].Contains("-") ? 2 : 0 };
			o.number = int.Parse(part[0].Substring(2).TrimEnd('+', '-', '!'));
			for (int i = 1; i < part.Length; i++)
			{
				if (part[i][0] == 'd')
				{
					o.dead = Number(part[i].Substring(1));
				}
				else
				{
					string[] c = part[i].Substring(1).Split('/');
					o.calibrated = true;
					o.zero = Number(c[0]);
					o.min = Number(c[1]);
					o.max = Number(c[2]);
				}
			}
			found.Add(o);
		}
		Known[name] = found;
		return found;
	}

	private static float Number(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

	private static float Raw(int pad, Source s)
	{
		if (TestName != null)
		{
			return TestRaw.TryGetValue(s.kind + s.number.ToString(), out float t) ? t : s.calibrated ? s.zero : 0f;
		}
		if (s.kind == 'k')
		{
			return Input.GetKey((KeyCode)s.number) ? 1f : 0f;
		}
		if (s.kind == 'b')
		{
			return s.number < 20 && pad < 8 && Input.GetKey(KeyCode.Joystick1Button0 + pad * 20 + s.number) ? 1f : 0f;
		}
		float v = Input.GetAxisRaw(AxisName(pad, s.number));
		s.moved |= v != 0f;
		return s.calibrated && !s.moved ? s.zero : v;   // Android says 0 until a trigger that rests at -1 is touched the first time
	}

	private static readonly string[,] AxisNames = new string[8, 28];

	private static string AxisName(int pad, int axis) => AxisNames[pad, axis] ?? (AxisNames[pad, axis] = "Joy" + (pad + 1) + "Axis" + (axis + 1));

	private static float Value(int pad, Source s)
	{
		float v = Raw(pad, s);
		if (s.kind != 'a')
		{
			return v;
		}
		if (!s.axis)
		{
			return s.range == 1 ? v > s.dead ? 1f : 0f : v < -s.dead ? 1f : 0f;
		}
		// the game's dead zone: nothing up to it, the rest stretched to 0..1
		v = Mathf.Clamp(v, s.min, s.max);
		v = v > s.zero + s.dead ? (v - s.zero - s.dead) / (s.max - s.zero - s.dead) : v < s.zero - s.dead ? -(s.zero - s.dead - v) / (s.zero - s.dead - s.min) : 0f;
		v = s.range == 1 ? Mathf.Max(0f, v) : s.range == 2 ? Mathf.Min(0f, v) : v;
		return s.turned ? -v : v;
	}

	public static void Poll()
	{
		HashSet<string> last = Before;
		Before = Now;
		Now = last;
		Now.Clear();
		Axes.Clear();
		heldBefore = held;
		held = 0;
		System.Array.Clear(element, 0, element.Length);
		if (TestName != null)
		{
			Read(0, TestName);
		}
		else
		{
			string[] names = Names();
			for (int pad = 0; pad < names.Length && pad < 8; pad++)
			{
				if (!string.IsNullOrEmpty(names[pad]))
				{
					Read(pad, names[pad]);
				}
			}
		}
		bool used = false;
		for (int i = 0; i < element.Length; i++)
		{
			if (Mathf.Abs(element[i]) > 0.5f)
			{
				used = true;
				held |= i > 3 ? 1 << i : 0;
			}
		}
		if (used)
		{
			Active = true;
		}
		foreach ((string action, int element, int range, int minus, float dead) l in Layout)
		{
			float v = element[PortControls.Element(l.action, l.element)];
			if (l.range == 1 ? v <= 0f : l.range == 2 && v >= 0f)
			{
				continue;
			}
			if (Mathf.Abs(v) > l.dead)
			{
				Now.Add(l.action);
			}
			v = l.minus == 1 ? -v : v;
			if (v != 0f)
			{
				Axes.TryGetValue(l.action, out float sum);
				Axes[l.action] = Mathf.Clamp(sum + v, -1f, 1f);
			}
		}
	}

	private static string[] joysticks = new string[0];

	private static float asked = -10f;

	private static string[] Names()
	{
		if (Time.unscaledTime - asked > 1f || Time.unscaledTime < asked)
		{
			asked = Time.unscaledTime;
			joysticks = Input.GetJoystickNames();
		}
		return joysticks;
	}

	private static void Read(int pad, string name)
	{
		foreach (Source s in Find(name))
		{
			float v = Value(pad, s);
			if (Mathf.Abs(v) > Mathf.Abs(element[s.element]))
			{
				element[s.element] = v;
			}
		}
	}
}
