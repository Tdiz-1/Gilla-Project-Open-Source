// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// GillaMenuPages: a menu stand's board (its Menu renderer) with pages of its own: what the menu does, in
// pictures drawn with a page key on them. Poking the key over that drawn button turns to the next page
// (a click), round to the first; left alone on a later page, it turns back to the first by itself after
// backAfter seconds. A board with one page just shows it (and hides its key). The page goes in through a
// property block (_BaseMap), so the board's material (e.g. Gilla/MenuRainbow) stays shared.
using UnityEngine;

public class GillaMenuPages : MonoBehaviour
{
	[Tooltip("The board picture's renderer (the stand's Menu).")]
	public Renderer board;

	[Tooltip("Its pages, in order; each one draws its own page key.")]
	public Texture2D[] pages;

	[Tooltip("The key over the drawn page button.")]
	public PressKey key;

	public AudioClip clickSound;

	[Tooltip("Seconds a page stays up before it turns back to the first one by itself (0: it never does).")]
	public float backAfter = 30f;

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private MaterialPropertyBlock block;

	private int page;

	private float turnedAt;

	private AudioClip[] clicks;

	public int Page
	{
		get { return page; }
	}

	private int Count
	{
		get { return pages != null ? pages.Length : 0; }
	}

	private void OnEnable()
	{
		if (key != null)
		{
			key.Pressed += OnPress;
			// only worth pressing with more than one page
			bool use = Count > 1;
			if (key.gameObject.activeSelf != use)
			{
				key.gameObject.SetActive(use);
			}
		}
		Show(page < Count ? page : 0);
	}

	private void OnDisable()
	{
		if (key != null)
		{
			key.Pressed -= OnPress;
		}
	}

	private void Update()
	{
		if (page != 0 && backAfter > 0f && Time.time - turnedAt > backAfter)
		{
			Show(0);
		}
	}

	private void OnPress(PressKey pressed)
	{
		if (Count < 2)
		{
			return;
		}
		Turn();
		if (clickSound != null)
		{
			if (clicks == null || clicks.Length != 1 || clicks[0] != clickSound)
			{
				clicks = new AudioClip[] { clickSound };
			}
			Component from = pressed != null ? (Component)pressed : this;
			Sfx.Play(clicks, from.transform.position, 0.8f, 0.95f, 1.05f);
		}
	}

	// The next page, round to the first.
	public void Turn()
	{
		int n = Count;
		if (n == 0)
		{
			return;
		}
		Show((page + 1) % n);
	}

	private void Show(int which)
	{
		int n = Count;
		page = n == 0 ? 0 : Mathf.Clamp(which, 0, n - 1);
		turnedAt = Time.time;
		if (board == null || n == 0)
		{
			return;
		}
		Texture2D picture = pages[page];
		if (picture == null)
		{
			return;
		}
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		board.GetPropertyBlock(block);
		block.SetTexture(BaseMap, picture);
		board.SetPropertyBlock(block);
	}
}
