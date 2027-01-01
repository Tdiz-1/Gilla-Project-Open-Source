// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// The Christmas advent calendar (doors 11 to 25, December 2026). Pressing a door's key opens it when its
// day has come (it swings open and the HUD says what was inside), or knocks it and says how long is
// left. Doors that can be opened glow, and now and then one of them knocks by itself while you're near.
public class GillaAdventCalendar : MonoBehaviour
{
	public Transform[] doors = new Transform[15];

	public PressKey[] keys = new PressKey[15];

	public Renderer[] faces = new Renderer[15];

	public int[] slots = new int[15];

	public Material plain;

	public Material lit;

	public float openAngle = -110f;

	public AudioClip openSound;

	public AudioClip notYetSound;

	public AudioClip giftSound;

	public AudioSource voice;

	private Quaternion[] shut;

	private float[] swing;

	private bool[] open;

	private sbyte[] painted;

	private bool moving;

	private int knocking = -1;

	private float knockFrom;

	private float nextKnock;

	private float nextLook;

	private float giftSoundAt = -1f;

	public void Poke(int door)
	{
		if ((uint)(door - 11) > 14u)
		{
			return;
		}
		string said = GillaAdvent.Open(door);
		GillaHud hud = GillaHud.Instance;
		if (said == "")
		{
			Play(openSound);
			giftSoundAt = Time.time + 0.3f;
			if (hud != null)
			{
				Said(hud, door);
			}
			return;
		}
		if (said == "no-clock")
		{
			Play(notYetSound);
			if (hud != null)
			{
				hud.Show(DoorTitle(door), "OPENS ONCE YOU'RE ONLINE");
			}
			Knock(door - 11);
			return;
		}
		if (said == "not-yet")
		{
			Play(notYetSound);
			int days = GillaAdvent.DaysTill(door);
			if (hud != null)
			{
				hud.Show(DoorTitle(door), days < 2 ? "OPENS TOMORROW" : "OPENS IN " + days.ToString() + " DAYS");
			}
			Knock(door - 11);
			return;
		}
		if (said == "no-gift")
		{
			Play(notYetSound);
			if (hud != null)
			{
				hud.Show("MERRY CHRISTMAS", "YOUR GIFT COMES IN THE NEXT UPDATE");
			}
		}
	}

	private static string DoorTitle(int door)
	{
		return door == 25 ? "CHRISTMAS DAY" : "DAY " + door.ToString();
	}

	// What the door just opened gave.
	private static void Said(GillaHud hud, int door)
	{
		GillaAdvent.Gift gift = GillaAdvent.GiftOf(door);
		string title;
		if (door == 24)
		{
			title = "CHRISTMAS EVE";
		}
		else if (door == 25)
		{
			title = "CHRISTMAS DAY";
		}
		else
		{
			title = "ADVENT DAY " + door.ToString();
		}
		int lastAmount = GillaAdvent.LastAmount;
		string amount = lastAmount.ToString("N0", CultureInfo.InvariantCulture);
		string top = title;
		string bottom = "";
		bool levelUp = false;
		switch (gift.kind)
		{
			case GillaAdvent.Kind.Coins:
				bottom = "+" + amount + " COINS";
				break;
			case GillaAdvent.Kind.Xp:
				bottom = "+" + amount + " XP";
				if (GillaAdvent.LastLevelsUp >= 1)
				{
					top = "LEVEL " + GillaLevel.Level.ToString() + "!   " + title;
					levelUp = true;
				}
				break;
			case GillaAdvent.Kind.Bolts:
				bottom = "+" + amount + " BOLTS";
				break;
			case GillaAdvent.Kind.Cosmetic:
				top = "MERRY CHRISTMAS!";
				bottom = "A NEW COSMETIC IS YOURS";
				break;
		}
		hud.Gift(top, bottom, levelUp);
	}

	private void Awake()
	{
		shut = new Quaternion[15];
		swing = new float[15];
		open = new bool[15];
		painted = new sbyte[15];
		for (int i = 0; i < 15; i++)
		{
			painted[i] = -1;
			if (doors != null && i < doors.Length && doors[i] != null)
			{
				shut[i] = doors[i].localRotation;
			}
			if (keys != null && i < keys.Length && keys[i] != null)
			{
				int door = i + 11;
				keys[i].Pressed += _ => Poke(door);
			}
		}
		SnowOnTop();
	}

	// Gives the calendar's snowy top its own snow collider (snow footsteps, snowballs pick it up).
	private void SnowOnTop()
	{
		MeshCollider[] cols = GetComponentsInChildren<MeshCollider>(true);
		if (cols == null)
		{
			return;
		}
		for (int c = 0; c < cols.Length; c++)
		{
			MeshCollider mc = cols[c];
			Mesh mesh = mc.sharedMesh;
			MeshRenderer mr = mc.GetComponent<MeshRenderer>();
			if (mesh == null || mr == null || !mesh.isReadable)
			{
				continue;
			}
			if (mc.transform.Find(SnowName) != null)
			{
				continue;
			}
			Material[] mats = mr.sharedMaterials;
			if (mats == null)
			{
				continue;
			}
			Mesh part = null;
			for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
			{
				if (mats[s] == null || !mats[s].name.StartsWith(SnowMaterial))
				{
					continue;
				}
				part = Part(mesh, s);
				if (part != null)
				{
					break;
				}
			}
			if (part == null)
			{
				continue;
			}
			GameObject go = new GameObject(SnowName);
			go.layer = mc.gameObject.layer;
			go.transform.SetParent(mc.transform, false);
			go.AddComponent<MeshCollider>().sharedMesh = part;
			go.AddComponent<GillaSurface>().kind = SurfaceKind.Snow;
			go.AddComponent<GillaSnow>();
		}
	}

	private const string SnowName = "Snow";

	private const string SnowMaterial = "XmasSnow";

	// One submesh as its own mesh (only the vertices it uses).
	private static Mesh Part(Mesh mesh, int sub)
	{
		int[] tris = mesh.GetTriangles(sub);
		if (tris.Length < 3)
		{
			return null;
		}
		Vector3[] verts = mesh.vertices;
		Dictionary<int, int> map = new Dictionary<int, int>();
		List<Vector3> used = new List<Vector3>();
		for (int t = 0; t < tris.Length; t++)
		{
			int j;
			if (!map.TryGetValue(tris[t], out j))
			{
				j = used.Count;
				map[tris[t]] = j;
				used.Add(verts[tris[t]]);
			}
			tris[t] = j;
		}
		Mesh m = new Mesh();
		m.name = mesh.name + "_Snow";
		m.SetVertices(used);
		m.SetTriangles(tris, 0);
		m.RecalculateBounds();
		return m;
	}

	private void OnEnable()
	{
		GillaAdvent.Changed += Look;
		Look();
		for (int i = 0; i < swing.Length; i++)
		{
			swing[i] = open[i] ? 1f : 0f;
		}
		for (int i = 0; i < swing.Length; i++)
		{
			Draw(i, Time.time);
		}
		moving = false;
		nextKnock = Time.time + UnityEngine.Random.Range(2f, 5f);
	}

	private void OnDisable()
	{
		GillaAdvent.Changed -= Look;
	}

	private void Look()
	{
		nextLook = Time.unscaledTime + 30f;
		if (open == null)
		{
			return;
		}
		for (int i = 0; i < open.Length; i++)
		{
			int door = i + 11;
			bool isOpen = GillaAdvent.IsOpen(door);
			if (open[i] != isOpen)
			{
				open[i] = isOpen;
				moving = true;
			}
			Paint(i, !isOpen && GillaAdvent.CanOpen(door));
			if (keys != null && i < keys.Length && keys[i] != null && keys[i].enabled == isOpen)
			{
				keys[i].enabled = !isOpen;
			}
		}
	}

	private void Paint(int i, bool glow)
	{
		if (faces == null || i >= faces.Length || faces[i] == null)
		{
			return;
		}
		bool glowing = glow && lit != null;
		Material want = glowing ? lit : plain;
		if (want == null)
		{
			return;
		}
		sbyte state = (sbyte)(glowing ? 1 : 0);
		if (painted[i] == state)
		{
			return;
		}
		painted[i] = state;
		int slot = slots != null && i < slots.Length ? slots[i] : 0;
		Material[] mats = faces[i].sharedMaterials;
		if (slot < 0 || slot >= mats.Length || mats[slot] == want)
		{
			return;
		}
		mats[slot] = want;
		faces[i].sharedMaterials = mats;
	}

	private void Update()
	{
		float now = Time.time;
		if (Time.unscaledTime >= nextLook)
		{
			Look();
		}
		if (giftSoundAt >= 0f && now >= giftSoundAt)
		{
			giftSoundAt = -1f;
			Play(giftSound);
		}
		if (now >= nextKnock)
		{
			nextKnock = now + UnityEngine.Random.Range(4f, 7f);
			if (knocking < 0 && Near())
			{
				Knock(Lit());
			}
		}
		if (!moving)
		{
			return;
		}
		moving = false;
		float step = Time.deltaTime / 0.7f;
		for (int i = 0; i < swing.Length; i++)
		{
			float want = open[i] ? 1f : 0f;
			if (swing[i] == want && i != knocking)
			{
				continue;
			}
			swing[i] = Mathf.MoveTowards(swing[i], want, step);
			if (i == knocking && now - knockFrom >= 0.45f)
			{
				knocking = -1;
			}
			Draw(i, now);
			if (swing[i] != want || i == knocking)
			{
				moving = true;
			}
		}
	}

	private void Draw(int i, float now)
	{
		if (doors == null || i >= doors.Length || doors[i] == null)
		{
			return;
		}
		float t = swing[i];
		float eased;
		if (t <= 0f)
		{
			eased = 0f;
		}
		else if (t >= 1f)
		{
			eased = 1f;
		}
		else
		{
			// Back-out ease: overshoots a little, then settles.
			float x = t - 1f;
			eased = 1f + 2.2f * Cube(x) + 1.2f * x * x;
		}
		float angle = openAngle * eased;
		if (knocking == i)
		{
			float k = Mathf.Clamp01((now - knockFrom) / 0.45f);
			float rattle = Mathf.Abs(Mathf.Sin(k * 3.141593f * 2f)) * (openAngle < 0f ? -4f : 4f);
			angle += (1f - k) * rattle;
		}
		doors[i].localRotation = Quaternion.AngleAxis(angle, Vector3.up) * shut[i];
	}

	private static float Cube(float x)
	{
		return x * x * x;
	}

	private void Knock(int i)
	{
		if (i < 0 || swing == null || i >= swing.Length || open == null || open[i])
		{
			return;
		}
		int was = knocking;
		knocking = i;
		knockFrom = Time.time;
		if (was >= 0 && was != i)
		{
			Draw(was, Time.time);
		}
		moving = true;
	}

	// A random closed door that could be opened now, or -1.
	private int Lit()
	{
		int pick = -1;
		int seen = 0;
		for (int i = 0; i < open.Length; i++)
		{
			if (open[i] || !GillaAdvent.CanOpen(i + 11))
			{
				continue;
			}
			seen++;
			if (UnityEngine.Random.Range(0, seen) == 0)
			{
				pick = i;
			}
		}
		return pick;
	}

	private bool Near()
	{
		Camera cam = Camera.main;
		if (cam == null)
		{
			return false;
		}
		Vector3 d = cam.transform.position - transform.position;
		return d.x * d.x + d.y * d.y + d.z * d.z < 49f;
	}

	private void Play(AudioClip clip)
	{
		if (clip != null && voice != null)
		{
			voice.PlayOneShot(clip);
		}
	}
}
