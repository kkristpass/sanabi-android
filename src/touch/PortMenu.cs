using System.Collections.Generic;
using Sannabi._scripts.Jaeyun.UI.Base;
using Sannabi._scripts.Jaeyun.UI.Base.Interact;
using UnityEngine;
using UnityEngine.UI;

// SANABI Android port - fingers in the game's menus. NOT game code.
// A menu is a UIPage with lines (UIContent); each line has its own actions for left, right and press, which the keyboard uses as well.
// A tap chooses the line and does its action: on the left or right half of a value it goes one step back or on, on a slider it sets the place.
// Dragging along a slider moves it, swiping up or down goes from line to line (that also scrolls long pages).
public static class PortMenu
{
	private static UIPage found;

	private static float looked = -9f;

	private static int frame = -1;

	private static UIPage page;

	// The menu that is open, or null.
	public static UIPage Page
	{
		get
		{
			if (frame == Time.frameCount)
			{
				return page;
			}
			frame = Time.frameCount;
			page = UINavigation.Instance != null ? UINavigation.Instance.CurrentPage : null;
			if (page == null)
			{
				// pages that stand in a scene by themselves (title, end)
				if (Time.unscaledTime - looked > 0.25f && (found == null || !Open(found)))
				{
					looked = Time.unscaledTime;
					found = null;
					bool play = PlayerBase.DefaultPlayer != null && PlayerBase.DefaultPlayer.isActiveAndEnabled && !PlayerBase.DefaultPlayer.IsIgnoreAllInput;
					if (!play)
					{
						foreach (UIPage p in Object.FindObjectsOfType<UIPage>())
						{
							found = Open(p) ? p : found;
						}
					}
				}
				page = found != null && Open(found) ? found : null;
			}
			else if (!Open(page))
			{
				page = null;
			}
			return page;
		}
	}

	private static bool Open(UIPage p) => p.isActiveAndEnabled && p.isActivate && p.contents != null && p.contents.Length > 0;

	public static UIContent[] Lines => Page.contents;

	public static bool CanGoBack => Page != null && !Page.isLastPage;

	// The place of a part of the menu on the screen.
	public static Rect Place(RectTransform t)
	{
		Canvas canvas = t.GetComponentInParent<Canvas>();
		Camera cam = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
		Vector3[] c = new Vector3[4];
		t.GetWorldCorners(c);
		Vector2 least = Vector2.positiveInfinity, most = Vector2.negativeInfinity;
		foreach (Vector3 w in c)
		{
			Vector2 s = w;
			if (cam != null)
			{
				Vector2 v = cam.WorldToViewportPoint(w);
				Rect r = cam.targetTexture == null ? cam.pixelRect : Picture;
				s = r.min + Vector2.Scale(v, r.size);
			}
			least = Vector2.Min(least, s);
			most = Vector2.Max(most, s);
		}
		return Rect.MinMaxRect(least.x, least.y, most.x, most.y);
	}

	// 16:9 in the middle of the screen.
	private static Rect Picture
	{
		get
		{
			float w = Mathf.Min(Screen.width, Screen.height * 16f / 9f), h = w * 9f / 16f;
			return new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
		}
	}

	// All that is drawn of it.
	private static Rect Drawn(Component c)
	{
		bool any = false;
		Rect all = default;
		foreach (Graphic g in c.GetComponentsInChildren<Graphic>())
		{
			Rect r = Place(g.rectTransform);
			if (r.width < 1f || r.height < 1f)
			{
				continue;
			}
			all = any ? Rect.MinMaxRect(Mathf.Min(all.xMin, r.xMin), Mathf.Min(all.yMin, r.yMin), Mathf.Max(all.xMax, r.xMax), Mathf.Max(all.yMax, r.yMax)) : r;
			any = true;
		}
		return any ? all : Place((RectTransform)c.transform);
	}

	// The line under a finger: of several the smallest; next to all of them the nearest one, if it is close.
	public static UIContent At(Vector2 at)
	{
		UIContent best = null;
		float least = float.MaxValue, near = Screen.height * 0.03f;
		foreach (UIContent c in Page.contents)
		{
			if (c == null || !c.IsInteractable)
			{
				continue;
			}
			Rect r = Drawn(c);
			float dx = Mathf.Max(r.xMin - at.x, 0f, at.x - r.xMax), dy = Mathf.Max(r.yMin - at.y, 0f, at.y - r.yMax), off = Mathf.Max(dx, dy);
			if (off > near)
			{
				continue;
			}
			float size = r.width * r.height + off * 1e7f;
			if (size < least)
			{
				least = size;
				best = c;
			}
		}
		return best;
	}

	private static void Choose(UIContent c)
	{
		if (Page.CurrentContent != c)
		{
			Page.ActiveContent(c);
		}
	}

	private static bool Slide(UIContent c, Vector2 at, bool started)
	{
		UISlider s = c.GetComponentInChildren<UISlider>();
		if (s == null || s.slider == null)
		{
			return false;
		}
		Rect r = Place((RectTransform)s.slider.transform);
		float side = Screen.height * 0.04f;
		if (!started && (at.x < r.xMin - side || at.x > r.xMax + side))
		{
			return false;
		}
		Choose(c);
		s.slider.value = Mathf.Lerp(s.slider.minValue, s.slider.maxValue, Mathf.InverseLerp(r.xMin, r.xMax, at.x));
		return true;
	}

	private static void Tap(Vector2 at)
	{
		UIContent c = At(at);
		if (c == null || Sannabi._scripts.Jaeyun.Core.SceneTransition.SceneTransporter.IsSceneLoading)
		{
			return;
		}
		if (Slide(c, at, false))
		{
			return;
		}
		Choose(c);
		if (c.GetComponentInChildren<UISlider>() != null)
		{
			return;
		}
		UIInteractable value = null;
		foreach (UIInteractable i in c.GetComponentsInChildren<UIInteractable>())
		{
			value = i is UIButton ? value : i;
		}
		if (value == null)
		{
			c.OnPressDownInput();
			return;
		}
		Rect r = Drawn(value);
		if (value is UIChapterSelectButton)
		{
			float x = Mathf.InverseLerp(r.xMin, r.xMax, at.x);
			if (x < 0.25f)
			{
				c.OnLeftInput();
			}
			else if (x > 0.75f)
			{
				c.OnRightInput();
			}
			else
			{
				c.OnPressDownInput();
			}
			return;
		}
		// the value stands in the right part of its line
		Rect line = Drawn(c);
		if (r.width > line.width * 0.7f)
		{
			Text(value, ref r);
		}
		if (at.x < r.xMin - Screen.height * 0.05f)
		{
			return;   // on the name of the line: only choose it
		}
		if (at.x < r.center.x)
		{
			c.OnLeftInput();
		}
		else
		{
			c.OnRightInput();
		}
	}

	private static void Text(UIInteractable value, ref Rect r)
	{
		Component t = value is UISelectButton s ? s.selectTextUI : value is UIPushButton p ? p.selectTextUI : null;
		if (t != null)
		{
			Rect m = Place((RectTransform)t.transform);
			float half = Mathf.Max(m.width / 2f, Screen.height * 0.16f);
			r = Rect.MinMaxRect(m.center.x - half, r.yMin, m.center.x + half, r.yMax);
		}
	}

	private class Hand
	{
		public Vector2 start, last;
		public UIContent slider;
		public bool moved;
	}

	private static readonly Dictionary<int, Hand> Hands = new Dictionary<int, Hand>();

	public static void Put(int id, Vector2 at)
	{
		if (Page == null)
		{
			return;
		}
		if (!Hands.TryGetValue(id, out Hand h))
		{
			Hands[id] = h = new Hand { start = at, last = at };
			UIContent c = At(at);
			h.slider = c != null && Slide(c, at, false) ? c : null;
		}
		if (h.slider != null)
		{
			if (at != h.last && h.slider.isActiveAndEnabled)
			{
				Slide(h.slider, at, true);
			}
			h.last = at;
			return;
		}
		h.moved |= (at - h.start).magnitude > Screen.height * 0.035f;
		float step = Screen.height * 0.07f;
		if (Mathf.Abs(at.y - h.last.y) > step)
		{
			// the page follows the finger: pushed up, the next line comes
			if (at.y > h.last.y)
			{
				Page.ActiveLowerContent();
			}
			else
			{
				Page.ActiveUpperContent();
			}
			h.last = at;
		}
	}

	public static void Lift(int id, Vector2 at)
	{
		if (!Hands.TryGetValue(id, out Hand h))
		{
			return;
		}
		Hands.Remove(id);
		if (Page != null && h.slider == null && !h.moved)
		{
			Tap(at);
		}
	}
}
