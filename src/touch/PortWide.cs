using System.Reflection;
using Cinemachine;
using Sannabi._03.Scripts.Core.Camera;
using Sannabi._03.Scripts.Core.Camera.Pixel_Perfect;
using UnityEngine;

// SANABI Android port - picture as wide as the phone ("wide=" in mobile.ini). NOT game code.
// The game's camera draws 960 x 540 parts (16:9) and leaves black bars at the sides of a wider screen. Here it gets as many columns as fit;
// height, zoom and the middle of the picture stay as they are, so nothing is stretched or cut.
// Story levels (their names end in _E) are paintings that can end at the borders of the camera, as in CHAP5_S04_E: a room narrower than the picture keeps the game's own
// width there. Levels to play in are painted far beyond their borders (looked at: temp test PORT_ROOMS), so they stay wide.
[DefaultExecutionOrder(-9000)]
public class PortWide : MonoBehaviour
{
	public const int Game = 960, High = 540, Most = 1296;   // at most 21.6:9

	public static bool On = true;

	// Columns a test wants instead of the screen's.
	public static int Test;

	public static bool TestNoRooms;

	private static readonly FieldInfo Camera = typeof(CameraManager).GetField("pixelPerfectCamera", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

	private CameraManager manager;

	private PixelPerfectCameraCopy cam;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Begin()
	{
		if (Application.isEditor && System.Environment.GetEnvironmentVariable("PORT_WIDE") == null && System.Environment.GetEnvironmentVariable("PORT_PHONE") == null)
		{
			return;
		}
		DontDestroyOnLoad(new GameObject("PortWide").AddComponent<PortWide>().gameObject);
	}

	public static int Fit(int w, int h) => h <= 0 ? Game : Mathf.Clamp(Mathf.CeilToInt((float)High * w / h / 2f) * 2, Game, Most);

	private CinemachineVirtualCamera view;

	private CinemachineConfiner borders;

	private Collider2D shape;

	private bool painting;

	// Levels to play in with small rooms whose painting ends too (all 68 levels looked at on 2026-12-31).
	private static readonly string[] Ends = { "CHAP3_S06", "CHAP5_S01", "PRLG2_S02_Boss" };

	// Width of the room the camera is in, in columns of the picture.
	private int Room()
	{
		CinemachineVirtualCamera now = manager.GetActiveVirtualCam();
		if (now != view)
		{
			view = now;
			borders = now == null ? null : now.GetComponent<CinemachineConfiner>();
		}
		if (borders == null || !borders.enabled || borders.m_BoundingShape2D == null || cam.zoomScale <= 0f)
		{
			return Most;
		}
		if (borders.m_BoundingShape2D != shape)
		{
			shape = borders.m_BoundingShape2D;
			string level = shape.gameObject.scene.name;
			painting = level.EndsWith("_E") || System.Array.IndexOf(Ends, level) >= 0;
		}
		if (shape.gameObject.scene.name == "CHAP3_S02")   // the wall behind it ends in its large rooms as well
		{
			return Game;
		}
		if (!painting)
		{
			return Most;
		}
		return Mathf.FloorToInt(borders.m_BoundingShape2D.bounds.size.x * cam.assetsPPU / cam.zoomScale / 2f) * 2;
	}

	private void Update()
	{
		if (manager != CameraManager.Instance || cam == null)
		{
			manager = CameraManager.Instance;
			cam = manager == null ? null : (PixelPerfectCameraCopy)Camera.GetValue(manager);
		}
		// either the whole screen or the game's own width: steps in between would make new render pictures in every frame of a zoom
		int wide = Test > 0 ? Test : Fit(Screen.width, Screen.height), want = On && cam != null && (TestNoRooms || Room() >= wide * 0.97f) ? wide : Game;
		if (cam != null && cam.refResolutionX != want)
		{
			Debug.Log("PORT WIDE " + cam.refResolutionX + " -> " + want + ", screen " + Screen.width + "x" + Screen.height);
			cam.refResolutionX = want;
		}
	}
}
