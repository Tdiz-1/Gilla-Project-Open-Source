// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the shipped build's decompiled code (Cpp2IL ISIL).
// The backrooms under the base (as GillaCaveSwitch is the base cave's): what's down there is only on
// while you're down there (below, but not in a notBelow box), in the locked room, or in front of its door
// while it's open, and goes off (a few parts a frame) a little after you've gone. While it's on only
// for a monster player down there (ForMonster), what it draws is hidden from you (forceRenderingOff).
// SameSide / OnYourSide: whether two points are both down there or both not (sound and monsters use it).
using System.Collections.Generic;
using UnityEngine;

public class GillaBackroomsSwitch : MonoBehaviour
{
	[Tooltip("What's switched, nearest the hole first.")]
	public GameObject[] parts = new GameObject[0];
	[Tooltip("All of it, and the hole, world: you're down there.")]
	public Bounds below;
	[Tooltip("Inside below's box but not the backrooms, world: the base's cave under the dig site (GillaCaveSwitch), which doesn't switch them on.")]
	public Bounds[] notBelow = new Bounds[0];
	[Tooltip("The locked room and its doorway, world.")]
	public Bounds room;
	[Tooltip("In front of the door, world: they're on from here while it's open.")]
	public Bounds store;
	public GillaDoor door;
	[Tooltip("How many parts a frame.")]
	public int perFrame = 40;
	[Tooltip("Seconds after you've gone before they go off.")]
	public float offAfter = 3f;
	// Something keeps it on (the freecam, a test).
	public static bool Held;
	// A monster this copy runs is down there with someone to go after (MonsterBrain): kept on for it.
	public static bool ForMonster;
	private int on;
	// When it was last wanted (by you, Held, or ForMonster), and last wanted by you or Held.
	private float wantedAt = float.NegativeInfinity;
	private float seenAt = float.NegativeInfinity;
	private bool hidden;
	private Renderer[] drawn;
	private readonly List<Renderer> hid = new List<Renderer>();

	public static GillaBackroomsSwitch Instance { get; private set; }

	public bool AllOn
	{
		get { return on >= parts.Length; }
	}

	public bool AllOff
	{
		get { return on < 1; }
	}

	private void Awake()
	{
		Instance = this;
		on = parts.Length;
	}

	private void OnDestroy()
	{
		if (Instance == this) Instance = null;
	}

	private void Start()
	{
		if (Wanted(Eyes()))
		{
			wantedAt = seenAt = Time.time;
			return;
		}
		All(false);
	}

	// Both in below's box, or both not.
	public static bool SameSide(Vector3 a, Vector3 b)
	{
		if (Instance == null) return true;
		return Instance.below.Contains(a) == Instance.below.Contains(b);
	}

	// Near your eyes (3 m), or on the same side as them.
	public static bool OnYourSide(Vector3 at)
	{
		if (Instance == null) return true;
		Vector3 eyes = Eyes();
		if ((at - eyes).sqrMagnitude < 9f) return true;
		return Instance.below.Contains(at) == Instance.below.Contains(eyes);
	}

	public bool Wanted(Vector3 at)
	{
		if (below.Contains(at) && !Elsewhere(at)) return true;
		if (room.Contains(at)) return true;
		if (door != null && door.IsOpen) return store.Contains(at);
		return false;
	}

	// In one of the notBelow boxes: inside below's box, but not the backrooms (the base's cave).
	private bool Elsewhere(Vector3 at)
	{
		for (int i = 0; i < notBelow.Length; i++)
		{
			if (notBelow[i].Contains(at)) return true;
		}
		return false;
	}

	// Something's about to be seen at this point (a teleport, a respawn): switch it all on now.
	public static void Prepare(Vector3 at)
	{
		if (Instance == null || !Instance.Wanted(at)) return;
		Instance.wantedAt = Instance.seenAt = Time.time;
		Instance.All(true);
		Instance.Hide(false);
	}

	private void LateUpdate()
	{
		if (Held || Wanted(Eyes()))
		{
			seenAt = Time.time;
			wantedAt = Time.time;
		}
		else if (ForMonster)
		{
			wantedAt = Time.time;
		}
		if (Time.time - wantedAt < offAfter)
		{
			// on for the monster only: hidden from you
			Hide(Time.time - seenAt >= offAfter);
			if (on >= parts.Length || perFrame < 1) return;
			for (int n = 0; n < perFrame && on < parts.Length; n++)
			{
				if (parts[on] != null) parts[on].SetActive(true);
				on++;
			}
			return;
		}
		if (on < 1 || perFrame < 1) return;
		for (int n = 0; n < perFrame && on > 0; n++)
		{
			on--;
			if (parts[on] != null) parts[on].SetActive(false);
		}
	}

	private void Hide(bool hide)
	{
		if (hidden == hide) return;
		hidden = hide;
		if (!hide)
		{
			foreach (Renderer r in hid)
			{
				if (r != null) r.forceRenderingOff = false;
			}
			hid.Clear();
			return;
		}
		if (drawn == null)
		{
			List<Renderer> all = new List<Renderer>();
			for (int i = 0; i < parts.Length; i++)
			{
				if (parts[i] != null) all.AddRange(parts[i].GetComponentsInChildren<Renderer>(true));
			}
			drawn = all.ToArray();
		}
		hid.Clear();
		for (int i = 0; i < drawn.Length; i++)
		{
			Renderer r = drawn[i];
			if (r != null && !r.forceRenderingOff)
			{
				r.forceRenderingOff = true;
				hid.Add(r);
			}
		}
	}

	private void All(bool state)
	{
		for (int i = 0; i < parts.Length; i++)
		{
			GameObject part = parts[i];
			if (part != null && part.activeSelf != state) part.SetActive(state);
		}
		on = state ? parts.Length : 0;
	}

	private static Vector3 Eyes()
	{
		Camera cam = Camera.main;
		if (cam != null) return cam.transform.position;
		return Vector3.positiveInfinity;
	}
}
