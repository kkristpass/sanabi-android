using System.Collections.Generic;
using Sannabi._scripts.Jaeyun.UI.Base;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

// SANABI Android port - menu pages on a screen wider than 16:9. NOT game code.
// The pages are drawn for 640 x 360: frames and boxes are part of full-screen pictures, the text stands at fixed places over them. On a wider picture the
// pictures would be stretched away from their text, and pages of a fixed size would end before the sides. Here every page keeps the game's own 16:9 layout in
// the middle, and the outermost column of its background pictures goes on to both sides.
[DefaultExecutionOrder(9000)]
public class PortPage : MonoBehaviour
{
	private class Part
	{
		public RectTransform rect;
		public Vector2 min, max;
		public Image image;
		public RawImage left, right;
	}

	private readonly List<Part> parts = new List<Part>();

	private RectTransform canvas;

	private float extra;

	// Called for the menu that is open.
	public static void Fit(UIPage page)
	{
		if (page.GetComponent<PortPage>() == null)
		{
			page.gameObject.AddComponent<PortPage>();
		}
	}

	private void Awake()
	{
		Canvas c = GetComponentInParent<Canvas>();
		if (c == null)
		{
			enabled = false;
			return;
		}
		canvas = (RectTransform)c.rootCanvas.transform;
		RectTransform own = (RectTransform)transform;
		bool stretched = own.anchorMin.x == 0f && own.anchorMax.x == 1f;
		foreach (Transform t in transform)
		{
			RectTransform r = t as RectTransform;
			if (r == null)
			{
				continue;
			}
			bool full = r.anchorMin.x == 0f && r.anchorMax.x == 1f && Mathf.Abs(r.sizeDelta.x) < 1f;
			Part p = new Part { rect = stretched ? r : null, min = r.offsetMin, max = r.offsetMax };
			if (full || r.anchorMin == r.anchorMax && r.sizeDelta.x >= 640f && r.sizeDelta.y >= 360f)
			{
				p.image = r.GetComponent<Image>();
			}
			if (p.image != null)
			{
				p.left = Side(p.image, 0f);
				p.right = Side(p.image, 1f);
			}
			parts.Add(p);
		}
		LateUpdate();
	}

	private static RawImage Side(Image of, float x)
	{
		GameObject g = new GameObject("PortSide", typeof(RectTransform));
		g.layer = of.gameObject.layer;
		RectTransform r = (RectTransform)g.transform;
		r.SetParent(of.transform, false);
		r.SetAsFirstSibling();
		g.AddComponent<LayoutElement>().ignoreLayout = true;
		r.anchorMin = new Vector2(x, 0f);
		r.anchorMax = new Vector2(x, 1f);
		r.pivot = new Vector2(1f - x, 0.5f);
		r.anchoredPosition = Vector2.zero;
		RawImage i = g.AddComponent<RawImage>();
		i.raycastTarget = false;
		return i;
	}

	private void LateUpdate()
	{
		if (canvas == null)
		{
			return;
		}
		Rect all = canvas.rect;
		float now = Mathf.Max(0f, all.width - all.height * 16f / 9f);
		if (now < 1f)
		{
			now = 0f;
		}
		bool changed = Mathf.Abs(now - extra) > 0.01f;
		extra = now;
		foreach (Part p in parts)
		{
			if (changed && p.rect != null)
			{
				p.rect.offsetMin = p.min + new Vector2(extra * (0.5f - p.rect.anchorMin.x), 0f);
				p.rect.offsetMax = p.max + new Vector2(extra * (0.5f - p.rect.anchorMax.x), 0f);
			}
			if (p.image != null)
			{
				Show(p.image, p.left, 0);
				Show(p.image, p.right, 1);
			}
		}
	}

	private void Show(Image of, RawImage side, int end)
	{
		Sprite s = of.overrideSprite;
		// a picture with an empty border around it has nothing to go on with
		bool on = extra > 0f && of.enabled && (s == null || DataUtility.GetPadding(s)[end * 2] < 1f);
		if (side.enabled != on)
		{
			side.enabled = on;
		}
		if (!on)
		{
			return;
		}
		// the large pictures have some uneven columns at their right end (measured: at most 4); the side covers them
		float skip = end == 1 && s != null && s.rect.width > 2000f ? 5f : 0f, over = s == null ? 0f : skip * of.rectTransform.rect.width / s.rect.width;
		side.rectTransform.anchoredPosition = new Vector2(-over, 0f);
		side.rectTransform.sizeDelta = new Vector2(extra / 2f + 1f + over, 0f);
		side.color = of.color;
		if (side.material != of.material)
		{
			side.material = of.material;
		}
		side.texture = s == null ? Texture2D.whiteTexture : s.texture;
		if (s != null)
		{
			Vector4 uv = DataUtility.GetOuterUV(s);
			float half = 0.5f / s.texture.width;
			side.uvRect = new Rect(end == 0 ? uv.x + half : uv.z - half - skip / s.texture.width, uv.y, 0f, uv.w - uv.y);
		}
	}
}
