// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (Cpp2IL ISIL + ARM64 of GillaStreakBoard): not in the project before.
// The WIN STREAKS board: made at runtime beside BE THE MONSTER's leaderboard (MonsterLeaderboard), wearing its
// plate, frame and screen materials. It shows the server's top win streaks (a wheel scrolls them, 9 rows at a
// time), your own streak and best, and, after you lose a streak, how long is left to buy it back at the
// RECOVER STREAK stand (GillaStreakStand). The buy-back itself (checking with the server, paying, then asking
// the server until the streak is given back) lives here too, so the stand only has to call Buy().
using System;
using System.Collections.Generic;
using System.Text;
using Fusion;
using PlayFab;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class GillaStreakBoard : MonoBehaviour
{
	public struct Entry
	{
		public int rank;

		public int streak;

		public string name;

		public string id;
	}

	[Serializable]
	private class TopReply
	{
		public TopRow[] top;

		public string refused;
	}

	[Serializable]
	private class TopRow
	{
		public int r;

		public int s;

		public int y;

		public string n;
	}

	public Renderer screen;

	public ScrollDrum drum;

	public TextAsset titleFont;

	public TextAsset textFont;

	// Set to show made-up rows (in place of the server's).
	public static List<Entry> Preview;

	private static readonly List<Entry> best = new List<Entry>();

	private static float askedAt = -1000f;

	private static float nextAsk;

	private static bool asking;

	private static bool heard;

	private static string problem = "";

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private Texture2D tex;

	private Color32[] px;

	private MaterialPropertyBlock block;

	private ScreenFont title;

	private ScreenFont text;

	private string shown;

	private float nextDraw;

	private static readonly Dictionary<Vector3, Mesh> boxes = new Dictionary<Vector3, Mesh>();

	// The buy-back paid for, while asking the server for the streak back ("" when none).
	private static string paidSku = "";

	private static float nextChase;

	private static int chaseStep;

	private static int gaveAt;

	private static int chasedFrame = -1;

	// Buy-backs paid for that the server kept for the next streak lost.
	private static readonly HashSet<string> held = new HashSet<string>();

	// Seconds between asks for a paid-for streak to come back.
	private static readonly float[] ChaseAfter = new float[] { 2f, 4f, 8f, 15f, 30f, 60f, 120f, 240f };

	// Asks the server for the latest streak before a buy-back (true: it answered).
	public static Action<Action<bool>> AskServer = AskTheServer;

	private static bool checking;

	private static int checks;

	private static float checkedAt;

	private static Action<string, bool> checkSaid;

	// A 5x7 flame, a bit a pixel (bit 4 the left column), and its pale heart.
	public static readonly byte[] FlameRows = new byte[] { 4, 12, 14, 30, 31, 31, 14 };

	public static readonly byte[] FlameHeart = new byte[] { 0, 0, 0, 4, 14, 14, 0 };

	public static readonly Color32 FlameTip = new Color32(235, 60, 20, 255);

	public static readonly Color32 FlameFoot = new Color32(255, 215, 60, 255);

	public static readonly Color32 FlamePale = new Color32(255, 245, 170, 255);

	public static int Version { get; private set; }

	public static List<Entry> Best => Preview ?? best;

	public static bool Heard => heard;

	public static string Problem => problem;

	public static bool Paying => paidSku.Length > 0;

	public static bool Held => held.Count > 0;

	public string Showing => shown ?? "";

	public int Top
	{
		get
		{
			if (drum == null)
			{
				return 0;
			}
			int step = drum.Step;
			if (step < 0)
			{
				return 0;
			}
			return Mathf.Min(step, Mathf.Max(0, Best.Count - 9));
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		Preview = null;
		best.Clear();
		problem = "";
		askedAt = -1000f;
		nextAsk = 0f;
		asking = false;
		heard = false;
		paidSku = "";
		checking = false;
		checks++;
		checkedAt = 0f;
		checkSaid = null;
		AskServer = AskTheServer;
		held.Clear();
		chaseStep = 0;
		gaveAt = 0;
		chasedFrame = -1;
		Version = 0;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Hook()
	{
		SceneManager.sceneLoaded -= Loaded;
		SceneManager.sceneLoaded += Loaded;
		GillaCloud.Redeemed -= OnRedeemed;
		GillaCloud.Redeemed += OnRedeemed;
		GillaWinStreak.ServerChanged -= Changed;
		GillaWinStreak.ServerChanged += Changed;
		Make();
	}

	private static void Loaded(Scene scene, LoadSceneMode mode)
	{
		Make();
	}

	private static void Changed()
	{
		Version++;
	}

	// Makes the board beside MonsterLeaderboard (once: the one there already is returned).
	public static GillaStreakBoard Make()
	{
		GillaLeaderboard source = null;
		GillaLeaderboard[] all = UnityEngine.Object.FindObjectsByType<GillaLeaderboard>(FindObjectsSortMode.InstanceID);
		for (int i = 0; i < all.Length; i++)
		{
			if (all[i] != null && all[i].name == "MonsterLeaderboard")
			{
				source = all[i];
				break;
			}
		}
		if (source == null)
		{
			return null;
		}
		Transform there = source.transform.Find("StreakBoard");
		if (there != null)
		{
			return there.GetComponent<GillaStreakBoard>();
		}
		Material plate = Of(source, "Plate");
		Material frame = Of(source, "FrameTop");
		if (frame == null)
		{
			frame = plate;
		}
		Material screenMat = Of(source, "Screen");
		ScrollDrum drumFrom = source.drum != null ? source.drum : source.GetComponentInChildren<ScrollDrum>(true);
		Renderer wheelFrom = drumFrom != null && drumFrom.wheel != null ? drumFrom.wheel.GetComponent<Renderer>() : null;
		if (plate == null || screenMat == null)
		{
			Debug.LogWarning("[GillaStreakBoard] BE THE MONSTER's leaderboard has no plate or screen to match: no WIN STREAKS board");
			return null;
		}
		GameObject go = new GameObject("StreakBoard");
		go.SetActive(false);
		Transform root = go.transform;
		root.SetParent(source.transform, false);
		root.localPosition = new Vector3(3.25f, 0f, 0f);
		root.localRotation = Quaternion.identity;
		go.layer = source.gameObject.layer;
		Box(root, "Plate", new Vector3(-0.07f, 1.13f, -0.015f), new Vector3(1.26f, 0.93f, 0.03f), plate, true);
		Box(root, "Bezel", new Vector3(-0.07f, 1.12f, -0.035f), new Vector3(1.22f, 0.83f, 0.02f), plate, false);
		Box(root, "FrameTop", new Vector3(-0.07f, 1.595f, -0.025f), new Vector3(1.32f, 0.04f, 0.05f), frame, true);
		Box(root, "FrameFoot", new Vector3(-0.07f, 0.665f, -0.025f), new Vector3(1.32f, 0.04f, 0.05f), frame, true);
		foreach (int s in new int[] { -1, 1 })
		{
			Box(root, "FrameSide", new Vector3(s * 0.65f - 0.07f, 1.13f, -0.025f), new Vector3(0.04f, 0.97f, 0.05f), frame, true);
		}
		GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
		quad.name = "Screen";
		quad.layer = go.layer;
		Transform qt = quad.transform;
		qt.SetParent(root, false);
		qt.localPosition = new Vector3(0f, 1.12f, -0.0465f);
		qt.localRotation = Quaternion.identity;
		qt.localScale = new Vector3(1f, 0.75f, 1f);
		UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
		Renderer shownOn = quad.GetComponent<Renderer>();
		shownOn.sharedMaterial = screenMat;
		shownOn.shadowCastingMode = ShadowCastingMode.Off;
		// The wheel: a big drum (radius 0.8 m) with only a thin sliver of it out in front of the plate.
		GameObject wheel = new GameObject("ScrollWheel");
		wheel.layer = go.layer;
		wheel.transform.SetParent(root, false);
		wheel.transform.localPosition = new Vector3(-0.59f, 1.14969f, 0.7206545f);
		ScrollDrum scroll = wheel.AddComponent<ScrollDrum>();
		scroll.min = 0f;
		scroll.max = 0f;
		scroll.radius = 0.8f;
		scroll.length = 0.09f;
		scroll.stepsPerTurn = 160;
		scroll.arc = 16.84977f;
		scroll.wrapDegrees = 2.25f;
		scroll.fingertips = drumFrom != null && drumFrom.fingertips != null && drumFrom.fingertips.Length != 0 ? drumFrom.fingertips : SharedFingertips();
		scroll.tick = drumFrom != null ? drumFrom.tick : null;
		GameObject face = new GameObject("Drum");
		face.layer = go.layer;
		face.transform.SetParent(wheel.transform, false);
		face.AddComponent<MeshFilter>().sharedMesh = DialFront(0.8f, 0.09f, 16.84977f);
		face.AddComponent<MeshRenderer>().sharedMaterial = plate;
		GameObject slats = new GameObject("Slats");
		slats.layer = go.layer;
		slats.transform.SetParent(wheel.transform, false);
		slats.AddComponent<MeshFilter>().sharedMesh = DialSlats(0.8f, 0.09f, -13.98379f, 11.73379f, 2.25f);
		MeshRenderer slatsShown = slats.AddComponent<MeshRenderer>();
		slatsShown.sharedMaterial = wheelFrom != null ? wheelFrom.sharedMaterial : frame;
		slatsShown.shadowCastingMode = ShadowCastingMode.Off;
		scroll.wheel = slats.transform;
		foreach (int s in new int[] { -1, 1 })
		{
			Box(root, "DialLip", new Vector3(-0.59f, s * 0.2118906f + 1.14969f, -0.057f), new Vector3(0.12f, 0.05f, 0.025f), frame, false);
		}
		GillaStreakBoard board = go.AddComponent<GillaStreakBoard>();
		board.screen = shownOn;
		board.drum = scroll;
		board.titleFont = source.titleFont;
		board.textFont = source.textFont;
		go.SetActive(true);
		Debug.Log("[GillaStreakBoard] the WIN STREAKS board, beside MonsterLeaderboard at " + root.position.ToString());
		return board;

		static Material Of(GillaLeaderboard from, string child)
		{
			Transform t = from.transform.Find(child);
			Renderer r = t != null ? t.GetComponent<Renderer>() : null;
			return r != null ? r.sharedMaterial : null;
		}
	}

	// RECOVERY: unsure — the build reads PressKey.Fingertips (the keys' shared fingertips: the first-person ape's
	// index fingertips), which the project's PressKey doesn't expose yet. Found here the way the keys find them.
	private static Transform[] SharedFingertips()
	{
		PressKey[] all = UnityEngine.Object.FindObjectsByType<PressKey>(FindObjectsSortMode.None);
		for (int i = 0; i < all.Length; i++)
		{
			PressKey k = all[i];
			if (k == null || k.fingertips == null)
			{
				continue;
			}
			Transform[] f = k.fingertips;
			for (int j = 0; j < f.Length; j++)
			{
				if (f[j] != null && f[j].gameObject.activeInHierarchy)
				{
					return f;
				}
			}
		}
		return null;
	}

	private static void Box(Transform parent, string name, Vector3 at, Vector3 size, Material mat, bool collide)
	{
		GameObject go = new GameObject(name);
		go.layer = parent.gameObject.layer;
		go.transform.SetParent(parent, false);
		go.transform.localPosition = at;
		go.transform.localRotation = Quaternion.identity;
		go.AddComponent<MeshFilter>().sharedMesh = MetreBox(size);
		go.AddComponent<MeshRenderer>().sharedMaterial = mat;
		if (collide)
		{
			go.AddComponent<BoxCollider>().size = size;
		}
	}

	// A box of this size (m), its UVs in metres so the plate's texture keeps its scale. One mesh a size.
	private static Mesh MetreBox(Vector3 s)
	{
		if (boxes.TryGetValue(s, out Mesh had) && had != null)
		{
			return had;
		}
		Vector3 hs = s * 0.5f;
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<Vector2> uv = new List<Vector2>();
		List<int> tris = new List<int>();
		Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
		Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
		Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
		Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
		Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
		Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
		Mesh mesh = new Mesh();
		mesh.name = "GillaStreakBox";
		mesh.SetVertices(v);
		mesh.SetNormals(n);
		mesh.SetUVs(0, uv);
		mesh.SetTriangles(tris, 0);
		mesh.RecalculateBounds();
		mesh.RecalculateTangents();
		boxes[s] = mesh;
		return mesh;

		void Face(Vector3 normal, Vector3 u, Vector3 w, float su, float sw)
		{
			int b = v.Count;
			for (int i = 0; i < 4; i++)
			{
				float a = (i == 1 || i == 2) ? 1f : -1f;
				float c = (i >= 2) ? 1f : -1f;
				v.Add(Vector3.Scale(normal, hs) + u * (a * su * 0.5f) + w * (c * sw * 0.5f));
				n.Add(normal);
				uv.Add(new Vector2((a * 0.5f + 0.5f) * su, (c * 0.5f + 0.5f) * sw));
			}
			if (Vector3.Dot(normal, Vector3.Cross(u, w)) > 0f)
			{
				tris.Add(b);
				tris.Add(b + 1);
				tris.Add(b + 2);
				tris.Add(b);
				tris.Add(b + 2);
				tris.Add(b + 3);
			}
			else
			{
				tris.Add(b);
				tris.Add(b + 2);
				tris.Add(b + 1);
				tris.Add(b);
				tris.Add(b + 3);
				tris.Add(b + 2);
			}
		}
	}

	// The front of the drum: the strip of its curve that shows (arc degrees each way), and its two end caps.
	private static Mesh DialFront(float radius, float length, float arc)
	{
		float a0 = -arc * Mathf.Deg2Rad;
		float a1 = arc * Mathf.Deg2Rad;
		float chordZ = -radius * Mathf.Cos(a1);
		float x0 = -length * 0.5f;
		float x1 = length * 0.5f;
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<int> tris = new List<int>();
		for (int i = 0; i <= 48; i++)
		{
			float ang = Mathf.Lerp(a0, a1, i / 48f);
			float sin = Mathf.Sin(ang);
			float cos = Mathf.Cos(ang);
			v.Add(new Vector3(x0, sin * radius, -cos * radius));
			n.Add(new Vector3(0f, sin, -cos));
			v.Add(new Vector3(x1, sin * radius, -cos * radius));
			n.Add(new Vector3(0f, sin, -cos));
		}
		for (int k = 3; k < 99; k += 2)
		{
			tris.Add(k - 3);
			tris.Add(k - 1);
			tris.Add(k - 2);
			tris.Add(k - 2);
			tris.Add(k - 1);
			tris.Add(k);
		}
		foreach (int side in new int[] { -1, 1 })
		{
			float x = side * length * 0.5f;
			int b = v.Count;
			for (int i = 0; i <= 48; i++)
			{
				float ang = Mathf.Lerp(a0, a1, i / 48f);
				float sin = Mathf.Sin(ang);
				float cos = Mathf.Cos(ang);
				v.Add(new Vector3(x, radius * sin, -radius * cos));
				n.Add(new Vector3(side, 0f, 0f));
				v.Add(new Vector3(x, radius * sin, chordZ));
				n.Add(new Vector3(side, 0f, 0f));
			}
			for (int k = 0; k < 96; k += 2)
			{
				tris.Add(b + k);
				tris.Add(b + k + 2);
				tris.Add(b + k + 1);
				tris.Add(b + k + 1);
				tris.Add(b + k + 2);
				tris.Add(b + k + 3);
				tris.Add(b + k);
				tris.Add(b + k + 1);
				tris.Add(b + k + 2);
				tris.Add(b + k + 1);
				tris.Add(b + k + 3);
				tris.Add(b + k + 2);
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "GillaStreakDial";
		mesh.SetVertices(v);
		mesh.SetNormals(n);
		mesh.SetTriangles(tris, 0);
		mesh.RecalculateBounds();
		return mesh;
	}

	// The ribs on the drum: a thin bar every step degrees from one angle to the other, just off its surface.
	private static Mesh DialSlats(float radius, float length, float from, float to, float step)
	{
		int[] T = new int[]
		{
			6, 5, 4, 7, 6, 4, 5, 1, 0, 4, 5, 0, 6, 7, 3, 2, 6, 3,
			7, 4, 0, 3, 7, 0, 6, 2, 1, 5, 6, 1
		};
		float rOut = radius + 0.003f;
		float hl = length * 0.46f;
		const float w = 0.005f;
		const float d = 0.004f;
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<int> tris = new List<int>();
		for (float a = from; a <= to + 0.001f; a += step)
		{
			float sin = Mathf.Sin(a * Mathf.Deg2Rad);
			float cos = Mathf.Cos(a * Mathf.Deg2Rad);
			Vector3 t = new Vector3(0f, cos, sin);
			Vector3 r = new Vector3(0f, sin, -cos);
			Vector3 at = new Vector3(0f, rOut * sin, -rOut * cos);
			Vector3 normal = new Vector3(0f, sin, -cos);
			int b = v.Count;
			Vector3[] c = new Vector3[]
			{
				new Vector3(-hl, 0f, 0f) - w * t - d * r,
				new Vector3(hl, 0f, 0f) - w * t - d * r,
				new Vector3(hl, 0f, 0f) + w * t - d * r,
				new Vector3(-hl, 0f, 0f) + w * t - d * r,
				new Vector3(-hl, 0f, 0f) - w * t + d * r,
				new Vector3(hl, 0f, 0f) - w * t + d * r,
				new Vector3(hl, 0f, 0f) + w * t + d * r,
				new Vector3(-hl, 0f, 0f) + w * t + d * r
			};
			for (int i = 0; i < 8; i++)
			{
				v.Add(c[i] + at);
				n.Add(normal);
			}
			for (int k = 0; k < T.Length; k++)
			{
				tris.Add(T[k] + b);
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "GillaStreakDialSlats";
		mesh.SetVertices(v);
		mesh.SetNormals(n);
		mesh.SetTriangles(tris, 0);
		mesh.RecalculateBounds();
		return mesh;
	}

	// Asks the server for the top streaks: at most every 3 minutes unless forced, and only signed in (the board
	// needs PlayFab to read the table; playing doesn't).
	public static void Ask(bool force = false)
	{
		if (asking)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (!force && now < nextAsk)
		{
			return;
		}
		if (!PlayFabClientAPI.IsClientLoggedIn())
		{
			return;
		}
		asking = true;
		askedAt = now;
		nextAsk = now + 180f;
		GillaCloud.FlushBoundsRipple("StreakTop", new Dictionary<string, object>(), delegate(string json)
		{
			TopReply reply;
			try
			{
				reply = JsonUtility.FromJson<TopReply>(json);
			}
			catch (ArgumentException)
			{
				reply = null;
			}
			if (reply == null)
			{
				Missed("no answer", "CAN'T REACH THE SERVER");
			}
			else if (!string.IsNullOrEmpty(reply.refused))
			{
				Missed(reply.refused, "CAN'T REACH THE SERVER");
			}
			else
			{
				Take(reply.top);
			}
		}, delegate(string why)
		{
			Missed(why, why.StartsWith("no ") ? "THE SERVER NEEDS ITS UPDATE" : "CAN'T REACH THE SERVER");
		});
	}

	private static void Take(TopRow[] rows)
	{
		asking = false;
		heard = true;
		problem = "";
		best.Clear();
		string me = GillaCloud.CornerArm;
		if (rows != null)
		{
			foreach (TopRow row in rows)
			{
				if (row == null || row.s < 1 || best.Count > 99)
				{
					continue;
				}
				best.Add(new Entry
				{
					rank = row.r > 0 ? row.r : best.Count + 1,
					streak = row.s,
					name = NameOf(row.n),
					id = row.y == 1 ? me : ""
				});
			}
		}
		Version++;
	}

	private static void Missed(string why, string said)
	{
		asking = false;
		problem = said;
		nextAsk = Time.unscaledTime + 30f;
		Debug.LogWarning("[GillaStreakBoard] couldn't read the top win streaks: " + why);
		Version++;
	}

	public static string NameOf(string displayName)
	{
		string s = (displayName ?? "").TrimEnd('~').Trim();
		return s.Length >= 1 ? s : "NO NAME";
	}

	private static void AskTheServer(Action<bool> done)
	{
		if (Application.isEditor && !GillaCloud.BeatStyle)
		{
			done(true);
			return;
		}
		GillaCloud.WidenCycle(done);
	}

	// Why the streak can't be bought back now (shown on the stand's button), or null when it can.
	public static string Why()
	{
		if (checking && Time.unscaledTime - checkedAt > 30f)
		{
			CheckGone();
		}
		if (Paying || checking)
		{
			return "CHECKING...";
		}
		if (GillaPurchases.LineWrist)
		{
			return "PAYING...";
		}
		if (!GillaWinStreak.CanBuyBack)
		{
			return "NOTHING TO BUY BACK";
		}
		if (Application.isEditor)
		{
			return null;
		}
		return GillaPurchases.MergeStage(GillaWinStreak.BackSku) == null ? "SOON" : null;
	}

	// Buys back the lost streak: asks the server first (the streak may be gone, or its price changed), then pays.
	// said gets what to show (and whether it's bad news). False: it can't now (Why()).
	public static bool Buy(Action<string, bool> said = null)
	{
		if (Why() != null)
		{
			return false;
		}
		string sku = GillaWinStreak.BackSku;
		checking = true;
		checkSaid = said;
		checkedAt = Time.unscaledTime;
		int check = ++checks;
		Version++;
		AskServer(delegate(bool answered)
		{
			if (check != checks || !checking)
			{
				return;
			}
			checking = false;
			checkSaid = null;
			Version++;
			if (!answered)
			{
				said?.Invoke("COULDN'T CHECK - TRY AGAIN", true);
			}
			else if (!GillaWinStreak.CanBuyBack)
			{
				said?.Invoke("TOO LATE - THE 12 HOURS ARE UP", true);
			}
			else if (GillaWinStreak.BackSku != sku)
			{
				said?.Invoke("THE PRICE CHANGED - TRY AGAIN", true);
			}
			else if (GillaPurchases.LineWrist || Paying)
			{
				said?.Invoke("ONE MOMENT", true);
			}
			else
			{
				Pay(sku, GillaWinStreak.Lost, said);
			}
		});
		return true;
	}

	private static void CheckGone()
	{
		checking = false;
		checks++;
		Version++;
		Action<string, bool> s = checkSaid;
		checkSaid = null;
		s?.Invoke("COULDN'T CHECK - TRY AGAIN", true);
	}

	private static void Pay(string sku, int lost, Action<string, bool> said)
	{
		GillaPurchases.ShowShape(sku, delegate(bool? listed)
		{
			if (listed == true)
			{
				StartPaying(sku, lost, "paid before: used for this one");
				said?.Invoke("YOU'D PAID FOR ONE: CHECKING...", false);
				return;
			}
			if (GillaPurchases.LineWrist || Paying)
			{
				said?.Invoke("ONE MOMENT", true);
				return;
			}
			int givenBefore = GillaWinStreak.Gave;
			GillaPurchases.PackBatch(sku, delegate(GillaPurchases.Result result)
			{
				if (result == GillaPurchases.Result.Cancelled)
				{
					said?.Invoke("", false);
				}
				else if (GillaWinStreak.Gave != givenBefore)
				{
					said?.Invoke("YOUR STREAK IS BACK!", false);
				}
				else if (result != GillaPurchases.Result.Bought)
				{
					GillaPurchases.ShowShape(sku, delegate(bool? had)
					{
						if (had == true)
						{
							StartPaying(sku, lost, "paid before: used for this one");
							said?.Invoke("YOU'D PAID FOR ONE: CHECKING...", false);
						}
						else
						{
							said?.Invoke("PURCHASE FAILED - TRY AGAIN", true);
						}
					});
				}
				else
				{
					StartPaying(sku, lost, "bought");
					said?.Invoke("PAID: CHECKING...", false);
				}
			});
		});
	}

	private static void StartPaying(string sku, int lost, string why)
	{
		paidSku = sku ?? "";
		held.Remove(paidSku);
		chaseStep = 0;
		nextChase = Time.unscaledTime + ChaseAfter[0];
		gaveAt = GillaWinStreak.Gave;
		Version++;
		Debug.Log(string.Format("[GillaStreakBoard] the streak of {0} lost, bought back with {1} ({2}): asking the server till it's back", lost, sku, why));
		if (!Application.isEditor)
		{
			GillaCloud.QueuePulse(paidSku);
		}
	}

	private static void StopPaying(string why)
	{
		if (!Paying)
		{
			return;
		}
		Debug.Log("[GillaStreakBoard] the buy-back " + paidSku + ": " + why);
		paidSku = "";
		Version++;
	}

	private static void OnRedeemed(string sku, string refused)
	{
		if (!GillaWinStreak.IsBackSku(sku))
		{
			return;
		}
		if (refused == "streak-held")
		{
			if (held.Add(sku))
			{
				Debug.Log("[GillaStreakBoard] " + sku + ": paid, and kept by the server for the next streak lost");
			}
			if (paidSku == sku)
			{
				StopPaying("kept for the next streak lost");
			}
		}
		Version++;
	}

	// Once a frame at most (the board and the stand both call it).
	public static void Chase()
	{
		if (chasedFrame == Time.frameCount)
		{
			return;
		}
		chasedFrame = Time.frameCount;
		ChaseNow();
	}

	private static void ChaseNow()
	{
		float now = Time.unscaledTime;
		if (Paying)
		{
			if (GillaWinStreak.Gave != gaveAt)
			{
				StopPaying("it's back");
				return;
			}
			if (now < nextChase)
			{
				return;
			}
			if (chaseStep >= ChaseAfter.Length)
			{
				string sku = paidSku;
				StopPaying("asked " + chaseStep + " times");
				GillaPurchases.ShowShape(sku, delegate(bool? listed)
				{
					if (listed == true && held.Add(sku))
					{
						Version++;
					}
				});
				return;
			}
			if (!Application.isEditor)
			{
				GillaCloud.QueuePulse(paidSku);
			}
			chaseStep++;
			nextChase = now + ChaseAfter[Mathf.Min(chaseStep, ChaseAfter.Length - 1)];
			return;
		}
		if (held.Count == 0 || !GillaWinStreak.CanBuyBack || GillaPurchases.LineWrist)
		{
			return;
		}
		// A buy-back kept from before brings this lost streak back: the dearest one that covers it first.
		int tier = GillaWinStreak.TierOf(GillaWinStreak.Buys);
		string[] skus = GillaWinStreak.BackSkus;
		for (int i = skus.Length - 1; i >= tier; i--)
		{
			if (held.Contains(skus[i]))
			{
				StartPaying(skus[i], GillaWinStreak.Lost, "kept from before: used for this one");
				return;
			}
		}
	}

	private void OnEnable()
	{
		nextDraw = 0f;
		Version++;
	}

	private void Update()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		Chase();
		bool near = Near();
		if (near)
		{
			Ask();
		}
		if (drum != null)
		{
			drum.max = Mathf.Max(0, Best.Count - 9);
			if (drum.Value > drum.max + 0.5f)
			{
				drum.Set(drum.max);
			}
		}
		if (!near && tex != null)
		{
			return;
		}
		if (Time.unscaledTime < nextDraw)
		{
			return;
		}
		nextDraw = Time.unscaledTime + 0.1f;
		Redraw(false);
	}

	private bool Near()
	{
		if (screen == null)
		{
			return false;
		}
		Camera cam = Camera.main;
		if (cam == null)
		{
			return true;
		}
		return (cam.transform.position - screen.transform.position).sqrMagnitude < 64f;
	}

	// RECOVERY: unsure — the build reads NetworkBootstrap.WristDrift (the room's name while connected, else ""),
	// which the project's NetworkBootstrap doesn't have yet: read here from the runner.
	private static string RoomName()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		if (boot == null)
		{
			return "";
		}
		NetworkRunner runner = boot.Runner;
		if (runner == null || !runner.IsRunning)
		{
			return "";
		}
		SessionInfo session = runner.SessionInfo;
		return session != null && session.IsValid ? session.Name ?? "" : "";
	}

	public void Redraw(bool force)
	{
		if (screen == null)
		{
			return;
		}
		List<Entry> rows = Best;
		int top = Top;
		string me = GillaCloud.CornerArm;
		int mine = GillaWinStreak.Mine;
		int bestEver = Mathf.Max(GillaWinStreak.Best, mine);
		bool canBack = GillaWinStreak.CanBuyBack;
		string clock = canBack ? Clock(GillaWinStreak.BackLeft) : "";
		string room = RoomName();
		bool isPrivate = room.Length >= 1 && !GillaWinStreak.PublicRoom(room);
		StringBuilder sb = new StringBuilder();
		for (int i = top; i < Mathf.Min(rows.Count, top + 9); i++)
		{
			sb.Append(rows[i].rank).Append(rows[i].name).Append(rows[i].streak).Append(rows[i].id == me).Append('|');
		}
		// RECOVERY: unsure — the " heard " part of the key: read as (Preview set, or heard from the server).
		string key = string.Concat(new string[]
		{
			sb.ToString(), "@", top.ToString(), "/", rows.Count.ToString(),
			" mine ", mine.ToString(), " best ", bestEver.ToString(),
			" lost ", (canBack ? GillaWinStreak.Lost : 0).ToString(), " left ", clock,
			" held ", Held.ToString(), " paying ", Paying.ToString(),
			" heard ", (Preview != null || heard).ToString(), " problem ", problem,
			" private ", isPrivate.ToString(),
			" gave ", GillaWinStreak.Gave.ToString(), "/", GillaWinStreak.LastGiven.ToString(),
			" v", Version.ToString()
		});
		if (!force && key == shown && tex != null)
		{
			return;
		}
		shown = key;
		if (tex == null)
		{
			tex = new Texture2D(320, 240, TextureFormat.RGBA32, true);
			tex.filterMode = FilterMode.Point;
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.hideFlags = HideFlags.HideAndDontSave;
			tex.name = "GillaStreakBoard";
			px = new Color32[320 * 240];
		}
		GillaBoardLook.Clear(px, 320, 240);
		GillaBoardLook.Frame(px, 320, 240, 3);
		if (title == null)
		{
			title = titleFont != null ? new ScreenFont(titleFont.text) : null;
		}
		if (text == null)
		{
			text = textFont != null ? new ScreenFont(textFont.text) : null;
		}
		Line(title, 12, 8, "Win Streaks", new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, false);
		string topOf = "TOP " + 100;
		Line(text, 308 - Measure(text, topOf), 8, topOf, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, false);
		string rooms = isPrivate ? "PRIVATE ROOMS DON'T COUNT" : "PUBLIC ROOMS ONLY";
		Line(text, 308 - Measure(text, rooms), 18, rooms, new ScreenFont.Style { scale = 1, colours = isPrivate ? GillaBoardLook.Red : GillaBoardLook.Dim }, false);
		GillaBoardLook.Rule(px, 320, 240, 8, 311, 30);
		int count = rows.Count;
		int right = count > 9 ? 300 : 311;
		if (count == 0)
		{
			string say;
			if (Preview != null || heard)
			{
				say = "NO STREAKS OF " + 3 + " OR MORE YET";
			}
			else if (problem.Length > 0)
			{
				say = problem;
			}
			else
			{
				say = PlayFabClientAPI.IsClientLoggedIn() ? "LOADING..." : "NOT SIGNED IN";
			}
			Line(text, 160, 102, say, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, true);
		}
		int y = 38;
		for (int i = 0; i < 9; i++, y += 17)
		{
			int at = top + i;
			if (at >= rows.Count)
			{
				break;
			}
			Entry e = rows[at];
			bool you = !string.IsNullOrEmpty(me) && e.id == me;
			Fill(8, y - 4, right - 8, 15, you ? GillaBoardLook.PickedBand : (at % 2 != 0 ? GillaBoardLook.Band : GillaBoardLook.OtherBand));
			string rank = e.rank.ToString();
			Line(text, 30 - Measure(text, rank), y, rank, new ScreenFont.Style { scale = 1, colours = e.rank < 4 ? GillaBoardLook.Gold : GillaBoardLook.Dim }, false);
			string streak = e.streak.ToString();
			int sx = right - 4 - Measure(text, streak);
			Flame(sx - 9, y);
			Line(text, sx, y, streak, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Gold }, false);
			Line(text, 38, y, Cut(e.name, sx - 52), new ScreenFont.Style { scale = 1, colours = you ? GillaBoardLook.White : GillaBoardLook.Soft }, false);
		}
		if (count >= 10)
		{
			int thumb = Mathf.Max(1359 / count, 8);
			int range = count - 9;
			int pos = (151 - thumb) * top / (range > 1 ? range : 1);
			Fill(307, 34, 5, 151, GillaBoardLook.Band);
			Fill(307, pos + 34, 5, thumb, GillaBoardLook.Dots);
		}
		GillaBoardLook.Rule(px, 320, 240, 8, 311, 191);
		if (canBack || Paying)
		{
			string lostLine = Paying ? "BUYING BACK YOUR STREAK OF " + Mathf.Max(0, GillaWinStreak.Lost) : "YOUR STREAK OF " + GillaWinStreak.Lost + " ENDED";
			Line(text, 12, 200, Cut(lostLine, 186), new ScreenFont.Style { scale = 1, colours = Paying ? GillaBoardLook.White : GillaBoardLook.Red }, false);
			string backLine = Paying ? "PAID: GETTING IT BACK..." : "BUY IT BACK WITHIN " + clock;
			Line(text, 12, 213, Cut(backLine, 186), new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, false);
			Line(text, 12, 226, "AT THE RECOVER STREAK STAND", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
			Mine(mine, bestEver, 204);
		}
		else if (Held)
		{
			Line(text, 12, 200, "PAID FOR A BUY-BACK", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White }, false);
			Line(text, 12, 213, "IT BRINGS BACK YOUR NEXT LOST STREAK", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, false);
			Line(text, 12, 226, "OF " + 3 + " OR MORE, WITHIN 12 HOURS", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
			Mine(mine, bestEver, 204);
		}
		else
		{
			Mine(mine, bestEver, 12);
		}
		tex.SetPixels32(px);
		tex.Apply(true);
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		screen.GetPropertyBlock(block);
		block.SetTexture(BaseMap, tex);
		screen.SetPropertyBlock(block);
	}

	// Your streak (and, with room, your best and a hint) along the foot, from x.
	private void Mine(int mine, int bestEver, int x)
	{
		Line(text, x, 202, "YOUR STREAK", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, false);
		string count = mine.ToString();
		int after = Measure(text, "YOUR STREAK") + x;
		if (mine > 0)
		{
			Flame(after + 7, 202);
		}
		Line(text, after + 16, 202, count, new ScreenFont.Style { scale = 1, colours = mine > 0 ? GillaBoardLook.Gold : GillaBoardLook.Dim }, false);
		if (x > 100)
		{
			return;
		}
		Line(text, x, 218, "YOUR BEST", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
		Line(text, after + 16, 218, bestEver.ToString(), new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, false);
		string hint = Best.Count > 9 ? "ROLL THE WHEEL FOR THE TOP " + 100 : "WIN A HUNT IN A ROW TO CLIMB";
		Line(text, 308 - Measure(text, hint), 218, hint, new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
	}

	// The flame, a pixel a bit, shaded from its tip down to its foot.
	private void Flame(int x, int y)
	{
		for (int r = 0; r < FlameRows.Length; r++)
		{
			Color32 c = Color32.Lerp(FlameTip, FlameFoot, r / (float)(FlameRows.Length - 1));
			int xx = x;
			for (int b = 4; b >= 0; b--, xx++)
			{
				int bit = 1 << b;
				if ((FlameRows[r] & bit) == 0)
				{
					continue;
				}
				Fill(xx, y + r, 1, 1, (FlameHeart[r] & bit) != 0 ? FlamePale : c);
			}
		}
	}

	// h:mm:ss, or m:ss under an hour.
	public static string Clock(float seconds)
	{
		int total = Math.Max(0, (int)Math.Ceiling(seconds));
		int s = total % 60;
		int m = total / 60 % 60;
		if (total > 3599)
		{
			return string.Format("{0}:{1:00}:{2:00}", total / 3600, m, s);
		}
		return string.Format("{0}:{1:00}", m, s);
	}

	// s, cut with ".." to fit width px.
	private string Cut(string s, int width)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		if (Measure(text, s) <= width)
		{
			return s;
		}
		while (s.Length >= 2 && Measure(text, s + "..") > width)
		{
			s = s.Substring(0, s.Length - 1);
		}
		return s + "..";
	}

	private static int Measure(ScreenFont font, string s)
	{
		return font != null ? font.Measure(s, 1) : PixelFont.Measure(s, 1);
	}

	private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred)
	{
		if (font != null)
		{
			if (centred)
			{
				font.DrawCentred(px, 320, 240, x, y, line, in style);
			}
			else
			{
				font.Draw(px, 320, 240, x, y, line, in style);
			}
			return;
		}
		int scale = Mathf.Max(1, style.scale);
		if (centred)
		{
			x -= PixelFont.Measure(line, scale) / 2;
		}
		PixelFont.Draw(px, 320, 240, x, y, line, style.colours[0], scale);
	}

	private void Fill(int x, int y, int w, int h, Color32 colour)
	{
		PixelFont.Fill(px, 320, 240, x, y, w, h, colour);
	}

	private void OnDestroy()
	{
		if (tex != null)
		{
			UnityEngine.Object.Destroy(tex);
		}
	}
}
