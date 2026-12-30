// SANABI Android port - the "Mobile settings" of the launcher, applied in the game (taken over from the Signalis port).
// The launcher writes mobile.ini (key=value) into the app's files folder before the game starts:
//   fps=true            small frame rate display
//   potato=true         the game's own low spec mode (GameStateManager.IsLowSpecMode)
//   limit=0|30|60|90    highest frame rate, 0 = as fast as the screen can show (the game itself stops at 60)
//   wide=true|false     picture as wide as the screen (PortWide.cs)
//   lines=0|1080|720|360  height of the picture the phone draws, 0 = full
// It also writes game.log (this start) and game.old.log (the start before), for problem reports, and keeps the last log
// of each graphics driver in game.gles.log and game.vulkan.log. Nothing here is written to the player's saves.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PortMobile : MonoBehaviour
{
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Make()
	{
		// Unity's Vulkan code sometimes writes a new picture into a wrong one when pictures are made in several threads while a level loads,
		// and the graphics device is lost (measured with the Vulkan checker, see PROGRESS.md 2026-12-30). Must be set before the first level loads.
		Texture.allowThreadedTextureCreation = false;
		if (Application.isEditor) return;
		var g = new GameObject("PortMobile") { hideFlags = HideFlags.HideAndDontSave };
		DontDestroyOnLoad(g);
		g.AddComponent<PortMobile>();
	}

	public static bool showFps, potato;
	public static int limit, lines;

	const int MaxLog = 700 * 1024, MaxSame = 20;
	static bool _started;
	static Vector2Int _full;
	static float _again;
	static StreamWriter _log;
	static int _written, _repeats;
	static string _last;
	static readonly Dictionary<string, int> _seen = new Dictionary<string, int>();
	static readonly object _lock = new object();
	static float _time, _worst;
	static int _frames;
	static string _text = "";
	static GUIStyle _style;

	public static void Read(string[] rows)
	{
		showFps = potato = false; PortWide.On = true; limit = lines = 0;
		foreach (string row in rows)
		{
			int at = row.IndexOf('=');
			if (at < 1) continue;
			string key = row.Substring(0, at).Trim(), value = row.Substring(at + 1).Trim();
			int n;
			if (key == "fps") showFps = value == "true";
			else if (key == "potato") potato = value == "true";
			else if (key == "limit" && int.TryParse(value, out n) && (n == 30 || n == 60 || n == 90)) limit = n;
			else if (key == "wide") PortWide.On = value != "false";
			else if (key == "lines" && int.TryParse(value, out n) && (n == 360 || n == 720 || n == 1080)) lines = n;
		}
	}

	/// <summary>The size to draw for a screen of w x h, or the same size when nothing has to change.</summary>
	public static Vector2Int Size(int w, int h, int want)
	{
		if (want <= 0 || w < h) return new Vector2Int(w, h);
		// never narrower than the game's own 640, so on 4:3 screens the picture gets a few more lines
		if (w * want < 640 * h) want = Mathf.CeilToInt(640f * h / w / 2f) * 2;
		if (h <= want) return new Vector2Int(w, h);
		return new Vector2Int(Mathf.CeilToInt((float)w * want / h / 2f) * 2, want);
	}

	static void Begin()
	{
		if (_started) return;
		_started = true;
		string dir = Application.persistentDataPath;
		try
		{
			string ini = Path.Combine(dir, "mobile.ini");
			if (File.Exists(ini)) Read(File.ReadAllLines(ini));
		}
		catch (Exception e) { Debug.LogWarning("[PortMobile] mobile.ini: " + e.Message); }
		try
		{
			string own = Path.Combine(dir, "controls.ini");
			if (File.Exists(own)) PortControls.Read(File.ReadAllLines(own));
		}
		catch (Exception e) { Debug.LogWarning("[PortMobile] controls.ini: " + e.Message); }
		// the game reads this number when it starts. Switched off here it goes back, but only if it was switched on here
		if (potato && PlayerPrefs.GetInt("LowSpecIndex", 0) != 1) { PlayerPrefs.SetInt("LowSpecIndex", 1); PlayerPrefs.SetInt("PortPotato", 1); PlayerPrefs.Save(); }
		else if (!potato && PlayerPrefs.GetInt("PortPotato", 0) == 1) { PlayerPrefs.SetInt("LowSpecIndex", 0); PlayerPrefs.DeleteKey("PortPotato"); PlayerPrefs.Save(); }
#if UNITY_ANDROID && !UNITY_EDITOR
		OpenLog(dir);
#endif
	}

	static void OpenLog(string dir)
	{
		try
		{
			string now = Path.Combine(dir, "game.log"), old = Path.Combine(dir, "game.old.log");
			if (File.Exists(now))
			{
				File.Delete(old);
				File.Move(now, old);
				// the last log of each driver stays, also when the player has used the other one since
				string head;
				using (var r = new StreamReader(old)) { var b = new char[600]; head = new string(b, 0, r.Read(b, 0, b.Length)); }
				if (head.Contains("OpenGLES")) File.Copy(old, Path.Combine(dir, "game.gles.log"), true);
				else if (head.Contains("Vulkan")) File.Copy(old, Path.Combine(dir, "game.vulkan.log"), true);
			}
			_log = new StreamWriter(now, false) { AutoFlush = true };
			_log.WriteLine("SANABI port " + Application.version + ", " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm") + " UTC");
			_log.WriteLine(SystemInfo.deviceModel + ", " + SystemInfo.operatingSystem);
			_log.WriteLine(SystemInfo.processorType + ", " + SystemInfo.systemMemorySize + " MB");
			_log.WriteLine(SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceType + ", " + SystemInfo.graphicsDeviceVersion);
			_log.WriteLine("screen " + Screen.width + "x" + Screen.height + " " + Screen.currentResolution.refreshRate + " Hz, compute " + SystemInfo.supportsComputeShaders);
			_log.WriteLine("mobile fps=" + showFps + " limit=" + limit + " lines=" + lines + " wide=" + PortWide.On + " potato=" + potato + " threaded pictures=" + Texture.allowThreadedTextureCreation + " low spec " + PlayerPrefs.GetInt("LowSpecIndex", 0));
			Application.logMessageReceivedThreaded += Log;
			SceneManager.sceneLoaded += (scene, mode) => Write("scene " + scene.name);
			Application.lowMemory += () => Write("LOW MEMORY");
			Write("scene " + SceneManager.GetActiveScene().name);
		}
		catch (Exception e) { _log = null; Debug.LogWarning("[PortMobile] game.log: " + e.Message); }
	}

	static void Log(string message, string stack, LogType type)
	{
		if (type == LogType.Log || type == LogType.Warning) Write(message);
		else Write(type + ": " + message + "\n" + stack);
	}

	static void Write(string s)
	{
		lock (_lock)
		{
			if (_log == null || _written > MaxLog) return;
			if (s == _last) { _repeats++; return; }
			// an error in every frame must not push out everything else
			int seen;
			_seen.TryGetValue(s, out seen);
			if (seen > MaxSame) return;
			if (_seen.Count < 5000) _seen[s] = seen + 1;
			try
			{
				if (_repeats > 0) _log.WriteLine("  (" + _repeats + " more)");
				_last = s; _repeats = 0;
				if (seen == MaxSame) s += "\n  (not written again)";
				if (s.Length > 4000) s = s.Substring(0, 4000);
				_log.WriteLine(DateTime.UtcNow.ToString("HH:mm:ss.f ") + s.TrimEnd());
				_written += s.Length + 12;
				if (_written > MaxLog) _log.WriteLine("(log full)");
			}
			catch (Exception) { _log = null; } // never disturb the game, e.g. when the storage is full
		}
	}

	void Awake()
	{
		if (Screen.width > Screen.height) _full = new Vector2Int(Screen.width, Screen.height);
		Begin();
	}

	void Update()
	{
#if UNITY_ANDROID && !UNITY_EDITOR
		// The game takes a size from its list of PC screens. A phone's is not in it, so it takes the first one, 640 x 360, which
		// Android then stretches over the whole screen. The size of the phone, or the player's choice, stays instead.
		if (_full.x == 0 && Screen.width > Screen.height) _full = new Vector2Int(Screen.width, Screen.height);
		if (_full.x > 0 && Time.unscaledTime >= _again)
		{
			Window();
			var s = Size(_full.x, _full.y, lines);
			if (s.x != Screen.width || s.y != Screen.height)
			{
				_again = Time.unscaledTime + 1f;
				Write("picture " + Screen.width + "x" + Screen.height + " -> " + s.x + "x" + s.y);
				Screen.SetResolution(s.x, s.y, true);
			}
		}
#endif
		Limit();
		if (showFps) Count(Time.unscaledDeltaTime);
		if (Time.unscaledTime >= _nextMemory) { _nextMemory = Time.unscaledTime + 30f; Memory(); }
	}

	static float _nextWindow;
	static AndroidJavaObject _view;

	// The place Android gives the game. It can be smaller than the screen (a strip beside the camera hole); drawing for the whole screen
	// would then be squeezed into it, and thin lines get blurred.
	static void Window()
	{
#if UNITY_ANDROID && !UNITY_EDITOR
		if (Time.unscaledTime < _nextWindow) return;
		_nextWindow = Time.unscaledTime + 1f;
		try
		{
			if (_view == null) _view = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity").Call<AndroidJavaObject>("getWindow").Call<AndroidJavaObject>("getDecorView");
			var v = new Vector2Int(_view.Call<int>("getWidth"), _view.Call<int>("getHeight"));
			if (v.x > v.y && v.y > 0 && v != _full) { Write("window " + _full.x + "x" + _full.y + " -> " + v.x + "x" + v.y); _full = v; }
		}
		catch (Exception e) { _nextWindow = float.MaxValue; Write("window: " + e.Message); }
#endif
	}

	static float _nextMemory;

	// Every half minute: how much memory the phone has left. Unity's Vulkan side can grow without Unity's own counts showing it.
	static void Memory()
	{
		if (_log == null) return;
		string free = "?";
		try { foreach (var row in File.ReadAllLines("/proc/meminfo")) if (row.StartsWith("MemAvailable:")) free = (long.Parse(row.Substring(13).Replace("kB", "").Trim()) / 1024).ToString(); }
		catch (Exception) { } // not every phone lets an app read it
		Write("memory: phone has " + free + " MB left, Unity " + UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576 + " MB, scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
	}

	static void Limit()
	{
		if (limit > 0)
		{
			// the game's options switch vertical sync back on, and Android ignores the limit then
			if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
			if (Application.targetFrameRate != limit) Application.targetFrameRate = limit;
		}
#if UNITY_ANDROID && !UNITY_EDITOR
		// the game sets 60 when it starts; "off" is as fast as the screen can show, as with VSync on a PC
		else if (Application.targetFrameRate != Fastest) Application.targetFrameRate = Fastest;
#endif
	}

	static int _fastest;

	/// <summary>The most pictures per second this screen can show. Asked once; the phone is also told to use that speed, or it stays at 60 for games.</summary>
	static int Fastest
	{
		get
		{
			if (_fastest > 0) return _fastest;
			_fastest = Mathf.Max(60, Screen.currentResolution.refreshRate);
#if UNITY_ANDROID && !UNITY_EDITOR
			try
			{
				var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
				var display = activity.Call<AndroidJavaObject>("getWindowManager").Call<AndroidJavaObject>("getDefaultDisplay");
				var now = display.Call<AndroidJavaObject>("getMode");
				int w = now.Call<int>("getPhysicalWidth"), h = now.Call<int>("getPhysicalHeight"), best = now.Call<int>("getModeId");
				float rate = now.Call<float>("getRefreshRate");
				foreach (var m in display.Call<AndroidJavaObject[]>("getSupportedModes"))
				{
					float r = m.Call<float>("getRefreshRate");
					if (m.Call<int>("getPhysicalWidth") == w && m.Call<int>("getPhysicalHeight") == h && r > rate + 0.5f) { rate = r; best = m.Call<int>("getModeId"); }
				}
				_fastest = Mathf.Max(60, Mathf.RoundToInt(rate));
				activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
				{
					var window = activity.Call<AndroidJavaObject>("getWindow");
					var a = window.Call<AndroidJavaObject>("getAttributes");
					a.Set("preferredDisplayModeId", best);
					window.Call("setAttributes", a);
				}));
				Write("screen up to " + _fastest + " Hz, mode " + best);
			}
			catch (Exception e) { Write("screen speed: " + e.Message); }
#endif
			return _fastest;
		}
	}

	public static void Count(float dt)
	{
		_time += dt; _frames++; _worst = Mathf.Max(_worst, dt);
		if (_time < 0.5f) return;
		_text = Mathf.RoundToInt(_frames / _time) + " FPS   " + Mathf.RoundToInt(_worst * 1000f) + " ms";
		_time = _worst = 0f; _frames = 0;
	}

	public static string Text { get { return _text; } }

	void OnGUI()
	{
		if (!showFps || _text.Length == 0) return;
		if (_style == null) { _style = new GUIStyle { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold }; }
		_style.fontSize = Mathf.Max(9, Mathf.RoundToInt(Screen.height * 0.03f));
		var r = new Rect(0, Screen.height * (Application.identifier.EndsWith(".controls") ? 0.09f : 0.008f), Screen.width, Screen.height * 0.05f);
		_style.normal.textColor = Color.black;
		GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), _text, _style);
		_style.normal.textColor = new Color(0.6f, 1f, 0.6f);
		GUI.Label(r, _text, _style);
	}
}
