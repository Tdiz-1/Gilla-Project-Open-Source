// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled shipped build (Cpp2IL ISIL + ARM64 of GillaSandboxMines); fields and signatures from the build export.
// The sandbox room's minefield. Each mine has a small convex shell collider (MineShell) it feels things by.
// Step on a mine (you, your hands, your dummies, your props; the leading headset also feels corpses) and it
// clicks down; step off and, after a moment (lets), it goes off: it sinks into the ground with a blast, then
// pops back up (popsBack, rises) with a spring. Its button arms the field: a few beeps (warns), then every
// mine still up goes off one after another from the button outwards (every seconds apart). Presses and
// blasts go to everyone through GillaSandboxMachine.Say (id: the mine's index * 2, +1 for a blast).
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

public class GillaSandboxMines : GillaSandboxMachine
{
	public Transform[] mines = new Transform[0];

	public Renderer[] lights = new Renderer[0];

	public Material lightOn;

	public GillaBlast blast;

	public AudioClip[] armSounds = new AudioClip[0];

	public AudioClip[] beepSounds = new AudioClip[0];

	public AudioClip[] clickSounds = new AudioClip[0];

	public float lets = 0.15f;

	public float popsBack;

	public float rises;

	public float sinks;

	public float warns = 0.9f;

	public float every;

	private static Mesh hull;

	private Vector3[] rest;

	private float[] downAt;

	private float[] onAt;

	private float[] heldAt;

	// 0: up (armed), 1: pressed down, 2: gone off (sunk, popping back)
	private byte[] state;

	private bool[] popping;

	private bool[] mineHere;

	private Collider[] shells;

	private Material[] lightOff;

	private int[] order;

	private int next;

	private float beepAt;

	public override byte Code => 8;

	private void Awake()
	{
		int n = mines.Length;
		rest = new Vector3[n];
		downAt = new float[n];
		onAt = new float[n];
		heldAt = new float[n];
		state = new byte[n];
		popping = new bool[n];
		mineHere = new bool[n];
		shells = new Collider[n];
		lightOff = new Material[lights.Length];
		for (int i = 0; i < n; i++)
		{
			rest[i] = mines[i] != null ? mines[i].localPosition : Vector3.zero;
			state[i] = 0;
			downAt[i] = -99f;
			if (Application.isPlaying)
			{
				shells[i] = Shell(mines[i]);
			}
		}
		for (int i = 0; i < lights.Length; i++)
		{
			lightOff[i] = lights[i] != null ? lights[i].sharedMaterial : null;
		}
	}

	// The mine's shell: its MineShell child's convex collider (made, from Hull, when it has none).
	private static Collider Shell(Transform mine)
	{
		if (mine == null) return null;
		Transform t = mine.Find("Shell");
		MeshCollider mc;
		if (t != null && t.TryGetComponent<MeshCollider>(out mc))
		{
			return mc;
		}
		GameObject go = new GameObject("Shell");
		go.layer = mine.gameObject.layer;
		go.transform.SetParent(mine, false);
		go.transform.SetPositionAndRotation(mine.position, Quaternion.identity);
		mc = go.AddComponent<MeshCollider>();
		mc.sharedMesh = Hull();
		mc.convex = true;
		return mc;
	}

	// A low round dome (16 sides, five rings from the ground up), shared by every mine's shell.
	private static Mesh Hull()
	{
		if (hull != null) return hull;
		Vector2[] rings =
		{
			new Vector2(0.27f, 0f),
			new Vector2(0.27f, 0.085f),
			new Vector2(0.255f, 0.1f),
			new Vector2(0.16f, 0.135f),
			new Vector2(0.13f, 0.15f),
		};
		int n = rings.Length;
		Vector3[] verts = new Vector3[n * 16 + 2];
		for (int r = 0; r < n; r++)
		{
			for (int j = 0; j < 16; j++)
			{
				float a = j * 0.0625f * (Mathf.PI * 2f);
				verts[r * 16 + j] = new Vector3(Mathf.Cos(a) * rings[r].x, rings[r].y, Mathf.Sin(a) * rings[r].x);
			}
		}
		int bottom = n * 16;
		int top = bottom + 1;
		verts[bottom] = Vector3.zero;
		verts[top] = new Vector3(0f, rings[n - 1].y, 0f);
		List<int> tris = new List<int>();
		for (int r = 0; r < n - 1; r++)
		{
			for (int j = 0; j < 16; j++)
			{
				int a = r * 16 + j;
				int b = r * 16 + ((j + 1) & 15);
				tris.AddRange(new[] { a, a + 16, b, b, a + 16, b + 16 });
			}
		}
		int last = (n - 1) * 16;
		for (int j = 0; j < 16; j++)
		{
			tris.AddRange(new[] { bottom, j, (j + 1) & 15 });
			tris.AddRange(new[] { top, ((j + 1) & 15) | last, last + j });
		}
		Mesh m = new Mesh();
		m.name = "MineShell";
		m.vertices = verts;
		m.triangles = tris.ToArray();
		hull = m;
		hull.RecalculateBounds();
		return hull;
	}

	protected override void Begin()
	{
		// the mines still up go off in order, nearest the button first
		Vector3 from = button != null ? button.position : transform.position;
		next = 0;
		beepAt = -1f;
		Vector3 way = Vector3.ProjectOnPlane(transform.position - from, Vector3.up);
		float len = way.magnitude;
		way = len > 1e-05f ? way / len : Vector3.zero;
		order = Enumerable.Range(0, mines.Length)
			.Where(i => mines[i] != null && state[i] != 2)
			.OrderBy(i => Vector3.Dot(mines[i].position - from, way))
			.ToArray();
	}

	protected override bool Run(float dt)
	{
		if (T < warns)
		{
			// arming: beeps
			if (T - beepAt >= 0.3f)
			{
				beepAt = T;
				Sfx.Play(beepSounds, transform.position, 0.8f, 1.15f, 1.2f);
			}
			return true;
		}
		int due = (int)Mathf.Floor((T - warns) / every);
		while (true)
		{
			bool more = next < order.Length;
			if (next > due || !more) return more;
			int i = next;
			next++;
			Boom(order[i]);
		}
	}

	protected override void Park()
	{
		next = 0;
	}

	// Someone's mine was pressed (id even) or went off (id odd).
	protected override void Hear(int id, Vector3 at, NetworkApe by)
	{
		int i = id >> 1;
		if (i < 0 || mines == null || i >= mines.Length) return;
		if (mines[i] == null) return;
		if ((mines[i].position - at).sqrMagnitude > 2.25f) return;
		if ((id & 1) == 0) Press(i);
		else Boom(i);
	}

	private void Tell(int i, bool boom)
	{
		Say(Code, i * 2 + (boom ? 1 : 0), mines[i].position);
	}

	private void LateUpdate()
	{
		if (!Application.isPlaying || rest == null) return;
		float now = Time.time;
		bool leads = Leads;
		for (int i = 0; i < mines.Length; i++)
		{
			Transform m = mines[i];
			if (m == null) continue;
			if (state[i] == 2)
			{
				// gone off: down a while, then springs back up
				float since = now - downAt[i];
				if (since < popsBack) continue;
				if (!popping[i])
				{
					popping[i] = true;
					Sfx.Play(armSounds, m.position, 0.7f, 0.95f, 1.1f);
				}
				float k = (since - popsBack) / rises;
				if (k >= 1f)
				{
					state[i] = 0;
					m.localPosition = rest[i];
					continue;
				}
				float left = Mathf.Exp(k * -6f) * Mathf.Cos(k * 1.4f * Mathf.PI * 2f);
				m.localPosition = rest[i] + Vector3.down * sinks * left;
				continue;
			}
			Collider shell = shells[i];
			if (shell == null) continue;
			if (mineHere[i])
			{
				// something's on it: it goes off a moment after it's let go of
				if (OnIt(shell, 0.06f, leads))
				{
					onAt[i] = now;
					continue;
				}
				if (now - onAt[i] < lets) continue;
				mineHere[i] = false;
				Tell(i, true);
				continue;
			}
			if (state[i] == 1 && now - heldAt[i] > 30f)
			{
				// pressed long ago and nothing on it now: back up, unfired
				state[i] = 0;
				m.localPosition = rest[i];
			}
			if (!OnIt(shell, 0.025f, leads)) continue;
			mineHere[i] = true;
			onAt[i] = now;
			if (state[i] == 0) Tell(i, false);
		}
		Blink(now);
	}

	private void Press(int i)
	{
		if (state[i] != 0) return;
		state[i] = 1;
		heldAt[i] = Time.time;
		mines[i].localPosition = rest[i] + Vector3.down * 0.04f;
		Sfx.Play(clickSounds, mines[i].position, 1f, 1.15f, 1.25f);
	}

	private void Boom(int i)
	{
		mineHere[i] = false;
		if (state[i] == 2) return;
		if (mines[i] == null) return;
		state[i] = 2;
		popping[i] = false;
		downAt[i] = Time.time;
		Vector3 at = mines[i].position;
		mines[i].localPosition = rest[i] + Vector3.down * sinks;
		if (blast != null)
		{
			Vector3 from = at + Vector3.up * 0.12f;
			// it hurts even in the sandbox's safe parts
			GillaBlast.Go(blast, from, from, true);
		}
	}

	// Whether anything that sets mines off is on this shell: you (head, hands, body; not while the kill cam
	// has you), your living dummies, your props lying loose, and (on the leading headset) any corpse.
	private bool OnIt(Collider shell, float gap, bool leads)
	{
		if (shell == null) return false;
		Bounds b = shell.bounds;
		GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
		KillCam kc = KillCam.Local;
		if (gt != null && (kc == null || !kc.Busy))
		{
			if (!gt.leftHandDisabled && gt.leftHandFollower != null && Near(shell, b, gt.leftHandFollower.position, gap + 0.05f)) return true;
			if (!gt.rightHandDisabled && gt.rightHandFollower != null && Near(shell, b, gt.rightHandFollower.position, gap + 0.05f)) return true;
			CapsuleCollider body = gt.bodyCollider;
			if (body != null)
			{
				// the body capsule's bottom sphere
				float scale = body.transform.lossyScale.y;
				float r = body.radius * scale;
				Vector3 centre = body.transform.TransformPoint(body.center);
				Vector3 up = body.transform.up;
				float h = Mathf.Max(body.height * 0.5f * scale - r, 0f);
				if (Near(shell, b, centre - up * h, r + gap)) return true;
			}
			SphereCollider head = gt.headCollider;
			if (head != null)
			{
				Vector3 centre = head.transform.TransformPoint(head.center);
				float r = head.radius * head.transform.lossyScale.y;
				if (Near(shell, b, centre, r + gap)) return true;
			}
		}
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null || !d.Mine || !d.Alive) continue;
			if (Near(shell, b, d.transform.position, gap + 0.1f)) return true;
			if (Near(shell, b, d.Middle, gap + 0.24f)) return true;
		}
		foreach (GillaSandboxProp p in GillaSandboxProp.All)
		{
			if (p == null || p.Broken) continue;
			if (p.item == null || !p.item.Mine) continue;
			if (p.item.Hand >= 0) continue;
			if (Near(shell, b, p.Middle, PropReach(p) * 0.75f + gap)) return true;
		}
		if (!leads) return false;
		foreach (GillaCorpse c in GillaCorpse.All)
		{
			if (c == null || !c.Has(0)) continue;
			if (Near(shell, b, c.MiddleNow, gap + 0.22f)) return true;
		}
		return false;
	}

	// Within reach of the shell: first by its bounds (cheap), then by the collider itself.
	private static bool Near(Collider shell, Bounds b, Vector3 p, float reach)
	{
		float rr = reach * reach;
		if ((b.ClosestPoint(p) - p).sqrMagnitude > rr) return false;
		return (shell.ClosestPoint(p) - p).sqrMagnitude < rr;
	}

	// The lamps: on while pressed; otherwise a slow wandering blink, or a fast one while the field is armed.
	private void Blink(float now)
	{
		float fastBlink = (now * 8f) % 1f;
		float slow = now * 0.7f;
		for (int i = 0; i < lights.Length && i < state.Length; i++)
		{
			Renderer r = lights[i];
			if (r == null) continue;
			Material m;
			if (state[i] == 1)
			{
				m = lightOn;
			}
			else
			{
				bool on = Busy ? fastBlink < 0.5f : (slow + i * 0.37f) % 1f < 0.14f;
				m = on ? lightOn : lightOff[i];
			}
			if (m != null && r.sharedMaterial != m)
			{
				r.sharedMaterial = m;
			}
		}
	}

	// The build reads GillaSandboxProp.Reach (half its biggest size); this project's GillaSandboxProp keeps it
	// private (reach), so it's read once per prop here.
	private static readonly Dictionary<GillaSandboxProp, float> reaches = new Dictionary<GillaSandboxProp, float>();

	private static FieldInfo reachField;

	private static float PropReach(GillaSandboxProp p)
	{
		float r;
		if (reaches.TryGetValue(p, out r)) return r;
		if (reachField == null)
		{
			reachField = typeof(GillaSandboxProp).GetField("reach", BindingFlags.Instance | BindingFlags.NonPublic);
		}
		r = reachField != null ? (float)reachField.GetValue(p) : 0.3f;
		if (reaches.Count > 256) reaches.Clear();
		reaches[p] = r;
		return r;
	}
}
