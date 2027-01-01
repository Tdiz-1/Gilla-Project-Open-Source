// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System.Collections.Generic;
using UnityEngine;

// Squashes an ape (a live Dismemberment or a GillaCorpse) flat under something heavy (the crusher, the press,
// a stomp). Whoever does the pressing calls Say(ape, body, k) every frame it's pressing, k from 0 (not at all)
// to 1 (flat). The first time, the ape's torso gets a "trunk": a twin of the spine (and of the neck, the
// shoulders and each upper arm that has an elbow under it) that the skins are re-skinned onto, so the twins can
// be scaled flat without touching the real rig (which the ragdoll / IK keep driving). Each frame the squash
// springs toward what was said (GillaSqueeze's spring), the torso twin is pressed to Low and the "Pressed"
// helper above it to Top (Middle is where on the torso it presses about), and the arms are leant out to stay
// on the flattened shoulders. When nobody has said anything for a while and it has sprung back, the skins are
// put back on the real bones (Off) and the trunk is dropped. Done(...) ends it at once (a dying ape hands its
// squash on to its corpse through Carry), Pause(...) puts the real bones back but keeps the trunk.
[DefaultExecutionOrder(900)]
public class GillaSquish : MonoBehaviour
{
	private sealed class Trunk
	{
		public Dismemberment ape;

		public GillaCorpse body;

		public Transform root;

		public Transform spine;

		public Transform upper;

		// (real bone, the twin the skins are moved onto, the elbow under it for the leant arms or null)
		public readonly List<(Transform bone, Transform twin, Transform elbow)> pairs = new List<(Transform bone, Transform twin, Transform elbow)>();

		public bool on;

		// Where on the spine (in its space) it presses about, and how much of each local axis is "across",
		// "deep" (the way it gets flattened) and "along" the torso.
		public Vector3 at;

		public Vector3 across;

		public Vector3 deep;

		public Vector3 along;

		// Children already sorted (left on the real bone, or moved onto the twin).
		public readonly HashSet<Transform> stays = new HashSet<Transform>();

		public float want;

		public float by;

		public float byV;

		public float down;

		public int said = -1;
	}

	// Scale of the torso twin when fully pressed.
	private static readonly Vector3 Low = new Vector3(0.88f, 0.92f, 1.08f);

	// Scale of the "Pressed" helper above the torso when fully pressed.
	private static readonly Vector3 Top = new Vector3(0.58f, 0.68f, 1.05f);

	// The point on the torso (GoreSection.Torso space) it presses about.
	private static readonly Vector3 Middle = new Vector3(0f, 0.004f, 0.245f);

	private static readonly List<Trunk> trunks = new List<Trunk>();

	private static readonly Dictionary<Transform, Trunk> made = new Dictionary<Transform, Trunk>();

	// twin -> the real bone it stands in for
	private static readonly Dictionary<Transform, Transform> real = new Dictionary<Transform, Transform>();

	private static readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();

	private static readonly List<GillaWoundBend> bends = new List<GillaWoundBend>();

	private static readonly List<Transform> under = new List<Transform>();

	private static readonly HashSet<Transform> boned = new HashSet<Transform>();

	// The squash of the ape that was last Done, for Carry to hand on to its corpse that same frame.
	private static Dismemberment lastOf;

	private static float lastBy;

	private static float lastV;

	private static int lastAt;

	public static int About => trunks.Count;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Make()
	{
		trunks.Clear();
		made.Clear();
		real.Clear();
		lastOf = null;
		GameObject go = new GameObject("GillaSquish");
		Object.DontDestroyOnLoad(go);
		go.AddComponent<GillaSquish>();
	}

	public static void Say(Dismemberment ape, GillaCorpse body, float k)
	{
		Trunk found = null;
		foreach (Trunk t in trunks)
		{
			if (t != null && t.ape == ape && t.body == body)
			{
				found = t;
				break;
			}
		}
		if (found == null)
		{
			found = Of(ape, body);
			if (found == null)
			{
				return;
			}
		}
		float x = k < 0f ? 0f : (k <= 1f ? k : 1f);
		found.want = x * (2f - x);
		found.said = Time.frameCount;
	}

	public static float In(Dismemberment ape, GillaCorpse body = null)
	{
		foreach (Trunk t in trunks)
		{
			if (t != null && t.ape == ape && t.body == body)
			{
				return t.by;
			}
		}
		return 0f;
	}

	public static void Done(Dismemberment ape)
	{
		for (int i = trunks.Count - 1; i >= 0; i--)
		{
			Trunk t = trunks[i];
			if (t.ape != ape)
			{
				continue;
			}
			if (ape != null)
			{
				lastOf = ape;
				lastBy = t.by;
				lastV = t.byV;
				lastAt = Time.frameCount;
			}
			Off(t);
			trunks.RemoveAt(i);
		}
	}

	public static void Done(GillaCorpse body)
	{
		for (int i = trunks.Count - 1; i >= 0; i--)
		{
			if (trunks[i].body == body && body != null)
			{
				Off(trunks[i]);
				trunks.RemoveAt(i);
			}
		}
	}

	public static void Pause(Dismemberment ape, GillaCorpse body)
	{
		foreach (Trunk t in trunks)
		{
			if (t != null && t.on && t.ape == ape && t.body == body)
			{
				Off(t);
				break;
			}
		}
	}

	// A corpse made from an ape that was squashed this very frame keeps the squash where it was.
	public static void Carry(Dismemberment ape, GillaCorpse body)
	{
		if (ape == null || body == null)
		{
			return;
		}
		if (ape != lastOf || lastAt != Time.frameCount || Mathf.Abs(lastBy) < 0.02f)
		{
			return;
		}
		lastOf = null;
		Trunk t = Of(null, body);
		if (t == null)
		{
			return;
		}
		t.by = lastBy;
		t.byV = lastV;
	}

	public static Transform Real(Transform bone)
	{
		if (bone != null && real.TryGetValue(bone, out Transform r))
		{
			return r;
		}
		return bone;
	}

	// Index of bone in a skin's bones, also when the skin is on a twin of it right now.
	public static int IndexOf(Transform[] bones, Transform bone)
	{
		int i = System.Array.IndexOf(bones, bone);
		if (i >= 0)
		{
			return i;
		}
		// RECOVERY: the build checks trunks.Count (not real.Count) before searching the twins.
		if (trunks.Count == 0 || bone == null)
		{
			return i;
		}
		for (int j = bones.Length - 1; j >= 0; j--)
		{
			if (bones[j] != null && real.TryGetValue(bones[j], out Transform r) && r == bone)
			{
				return j;
			}
		}
		return -1;
	}

	private static Trunk Of(Dismemberment ape, GillaCorpse body)
	{
		if (ape == null && body == null)
		{
			return null;
		}
		GillaWounds w = ape != null ? GillaWounds.On(ape) : body.Punchable;
		if (w == null)
		{
			return null;
		}
		if (!w.HasBone("spine"))
		{
			return null;
		}
		Transform spine = w.BoneAt(GoreSection.Torso, Middle, out Vector3 mid);
		if (spine == null)
		{
			return null;
		}
		if (!made.TryGetValue(spine, out Trunk t))
		{
			if (made.Count >= 25)
			{
				Forget();
			}
			t = new Trunk();
			t.spine = spine;
			t.at = mid;
			// Which way each of the spine's local axes points on the torso (across it, through it, up along it).
			Vector3 a = Way(Vector3.right);
			Vector3 b = Way(Vector3.up);
			Vector3 c = Way(Vector3.forward);
			for (int i = 0; i < 3; i++)
			{
				float x = a[i] * a[i];
				float y = b[i] * b[i];
				float z = c[i] * c[i];
				float sum = Mathf.Max(x + y + z, 1E-06f);
				t.across[i] = x / sum;
				t.deep[i] = y / sum;
				t.along[i] = z / sum;
			}
			t.pairs.Add((spine, Twin(spine, spine), null));
			GameObject go = new GameObject("Pressed");
			go.layer = spine.gameObject.layer;
			t.upper = go.transform;
			t.upper.SetParent(spine, false);
			string[] tops = new string[3] { "neck", "shoulder_L", "shoulder_R" };
			for (int i = 0; i < tops.Length; i++)
			{
				Transform bone = spine.Find(tops[i]);
				if (bone != null)
				{
					t.pairs.Add((bone, Twin(bone, t.upper), null));
				}
			}
			string[] sides = new string[2] { "_L", "_R" };
			for (int i = 0; i < sides.Length; i++)
			{
				string side = sides[i];
				Transform arm = spine.Find("shoulder" + side + "/upperarm" + side);
				Transform elbow = null;
				if (arm != null)
				{
					elbow = arm.Find("lowerarm" + side);
				}
				if (elbow != null)
				{
					t.pairs.Add((arm, Twin(arm, arm), elbow));
				}
			}
			made.Add(spine, t);
		}
		t.ape = ape;
		t.body = body;
		t.root = ape != null ? ape.transform : body.transform;
		t.said = -1;
		t.on = false;
		trunks.Add(t);
		return t;

		// The torso-space direction a step along the spine's local axis "to" goes.
		Vector3 Way(Vector3 to)
		{
			w.BoneAt(GoreSection.Torso, to + Middle, out Vector3 there);
			Vector3 d = there - mid;
			float m = d.magnitude;
			return m > 1E-05f ? d / m : Vector3.zero;
		}
	}

	// An empty stand-in for bone under "on", named as it, remembered in real.
	private static Transform Twin(Transform bone, Transform on)
	{
		GameObject go = new GameObject(bone.name);
		go.layer = bone.gameObject.layer;
		Transform t = go.transform;
		t.SetParent(on, false);
		real.Add(t, bone);
		return t;
	}

	// Drop the trunks (and twins) of apes that are gone.
	private static void Forget()
	{
		foreach (Transform key in new List<Transform>(made.Keys))
		{
			if (key == null)
			{
				made.Remove(key);
			}
		}
		foreach (Transform key in new List<Transform>(real.Keys))
		{
			if (key == null)
			{
				real.Remove(key);
			}
		}
	}

	// Move the skins (and wound bends) onto the twins.
	private static void On(Trunk t)
	{
		t.on = true;
		foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
		{
			if (p.bone != null && p.twin != null)
			{
				p.twin.name = p.bone.name;
			}
		}
		Skins(t);
		boned.Clear();
		foreach (SkinnedMeshRenderer skin in skins)
		{
			Transform[] bones = skin.bones;
			if (bones.Length < 1)
			{
				continue;
			}
			bool changed = false;
			for (int i = 0; i < bones.Length; i++)
			{
				Transform b = bones[i];
				if (b == null)
				{
					continue;
				}
				boned.Add(bones[i]);
				foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
				{
					if (bones[i] == p.bone && p.twin != null)
					{
						bones[i] = p.twin;
						changed = true;
						break;
					}
				}
			}
			if (changed)
			{
				skin.bones = bones;
			}
		}
		t.stays.Clear();
		t.stays.Add(t.upper);
		foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
		{
			t.stays.Add(p.twin);
		}
		// A child that has a skinned bone anywhere under it stays on the real bone (it's another limb).
		foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
		{
			if (p.bone == null)
			{
				continue;
			}
			for (int j = 0; j < p.bone.childCount; j++)
			{
				Transform child = p.bone.GetChild(j);
				child.GetComponentsInChildren(true, under);
				foreach (Transform x in under)
				{
					if (boned.Contains(x))
					{
						t.stays.Add(child);
						break;
					}
				}
			}
		}
		Along(t);
		Bends(t);
	}

	// The ape's skins, and the flesh sawn off it that is still skinned to it.
	private static void Skins(Trunk t)
	{
		t.root.GetComponentsInChildren(true, skins);
		GillaWounds w = t.ape != null ? GillaWounds.On(t.ape) : (t.body != null ? t.body.Punchable : null);
		if (w != null)
		{
			foreach (SkinnedMeshRenderer s in w.SawnFleshSkins())
			{
				skins.Add(s);
			}
		}
	}

	// Things newly stuck on a pressed bone (gore, bits) that are only to be seen go onto its twin, so they
	// squash with it. Says whether it moved any.
	private static bool Along(Trunk t)
	{
		bool moved = false;
		foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
		{
			if (p.bone == null || p.twin == null)
			{
				continue;
			}
			for (int j = p.bone.childCount - 1; j >= 0; j--)
			{
				Transform child = p.bone.GetChild(j);
				if (t.stays.Contains(child))
				{
					continue;
				}
				if (OnlySeen(child))
				{
					child.SetParent(p.twin, false);
					moved = true;
				}
				t.stays.Add(child);
			}
		}
		return moved;
	}

	// Only looks (a renderer, nothing physical, no script but wound bends).
	private static bool OnlySeen(Transform t)
	{
		// RECOVERY: unsure — the generic types of the GetComponentInChildren calls are metadata refs that
		// couldn't be resolved here except Collider (2nd) and GillaWoundBend (the "is" check). Renderer /
		// Rigidbody / Joint / MonoBehaviour are the plausible reading of "only seen".
		if (t.GetComponentInChildren<Renderer>(true) == null)
		{
			return false;
		}
		if (t.GetComponentInChildren<Collider>(true) != null)
		{
			return false;
		}
		if (t.GetComponentInChildren<Rigidbody>(true) != null)
		{
			return false;
		}
		if (t.GetComponentInChildren<Joint>(true) != null)
		{
			return false;
		}
		MonoBehaviour script = t.GetComponentInChildren<MonoBehaviour>(true);
		if (script == null)
		{
			return true;
		}
		return script is GillaWoundBend;
	}

	// Wound bends that bend toward a pressed bone bend toward its twin.
	private static void Bends(Trunk t)
	{
		t.root.GetComponentsInChildren(true, bends);
		foreach (GillaWoundBend b in bends)
		{
			foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
			{
				if (b.other != null && b.other == p.bone)
				{
					b.other = p.twin;
					break;
				}
			}
		}
	}

	// Put everything back on the real bones.
	private static void Off(Trunk t)
	{
		if (!t.on)
		{
			return;
		}
		t.on = false;
		if (t.spine == null)
		{
			return;
		}
		if (t.root != null)
		{
			Skins(t);
			foreach (SkinnedMeshRenderer skin in skins)
			{
				Transform[] bones = skin.bones;
				if (bones.Length < 1)
				{
					continue;
				}
				bool changed = false;
				for (int i = 0; i < bones.Length; i++)
				{
					if (bones[i] != null && real.TryGetValue(bones[i], out Transform r))
					{
						bones[i] = r;
						changed = true;
					}
				}
				if (changed)
				{
					skin.bones = bones;
				}
			}
			t.root.GetComponentsInChildren(true, bends);
			foreach (GillaWoundBend b in bends)
			{
				if (b.other != null && real.TryGetValue(b.other, out Transform r))
				{
					b.other = r;
				}
			}
		}
		foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
		{
			if (p.bone == null || p.twin == null)
			{
				continue;
			}
			for (int j = p.twin.childCount - 1; j >= 0; j--)
			{
				p.twin.GetChild(j).SetParent(p.bone, false);
			}
		}
		Pose(t, 0f);
		foreach ((Transform bone, Transform twin, Transform elbow) p in t.pairs)
		{
			if (p.twin != null)
			{
				p.twin.name = "Pressed";
			}
		}
	}

	private void LateUpdate()
	{
		for (int i = trunks.Count - 1; i >= 0; i--)
		{
			Trunk t = trunks[i];
			if (t.spine == null || t.root == null)
			{
				trunks.RemoveAt(i);
				continue;
			}
			if (!Step(t, Time.deltaTime))
			{
				Off(t);
				trunks.RemoveAt(i);
				continue;
			}
			if (!t.on)
			{
				On(t);
			}
			else if (Along(t))
			{
				Bends(t);
			}
			Pose(t, t.by);
		}
	}

	// Spring the squash toward what was said this frame (or back to nothing). False when it's done.
	private static bool Step(Trunk t, float dt)
	{
		int said = t.said;
		int now = Time.frameCount;
		float to;
		if (said == now)
		{
			to = t.want;
			t.down = 0f;
		}
		else
		{
			to = 0f;
			t.want = 0f;
			t.down += dt;
		}
		GillaSqueeze.Springs(ref t.by, ref t.byV, to, dt);
		if (said == now)
		{
			return true;
		}
		if (Mathf.Abs(t.by) < 0.01f && Mathf.Abs(t.byV) < 0.1f)
		{
			return false;
		}
		return t.down < 0.8f;
	}

	private static void Pose(Trunk t, float by)
	{
		(Transform bone, Transform twin, Transform elbow) first = t.pairs[0];
		Press(first.twin, t, Vector3.one + (Low - Vector3.one) * by);
		Press(t.upper, t, Vector3.one + (Top - Vector3.one) * by);
		for (int i = 1; i < t.pairs.Count; i++)
		{
			(Transform bone, Transform twin, Transform elbow) p = t.pairs[i];
			if (p.bone == null || p.twin == null)
			{
				continue;
			}
			if (p.elbow != null)
			{
				if (t.upper == null)
				{
					continue;
				}
				// Where the shoulder is on the pressed torso.
				Vector3 shoulder = t.upper.TransformPoint(t.spine.InverseTransformPoint(p.bone.position));
				Lean(p.bone, p.twin, p.elbow, shoulder, by);
			}
			else
			{
				p.twin.localPosition = p.bone.localPosition;
				p.twin.localRotation = p.bone.localRotation;
				p.twin.localScale = p.bone.localScale;
			}
		}
	}

	// Lean (and stretch) the upper arm's twin from the pressed shoulder to the elbow, which stays put.
	private static void Lean(Transform arm, Transform twin, Transform elbow, Vector3 shoulder, float by)
	{
		Vector3 from = arm.InverseTransformPoint(shoulder);
		Vector3 e = elbow.localPosition;
		if (by != 0f)
		{
			float m = e.magnitude;
			if (m >= 1E-05f)
			{
				Vector3 d = e - from;
				float dm = d.magnitude;
				if (dm >= 1E-05f)
				{
					float stretch = dm / m - 1f;
					Vector3 n = e / m;
					twin.localPosition = from;
					twin.localRotation = Quaternion.FromToRotation(e, d);
					twin.localScale = Vector3.Scale(n, n * stretch) + Vector3.one;
					return;
				}
			}
		}
		twin.localPosition = Vector3.zero;
		twin.localRotation = Quaternion.identity;
		twin.localScale = Vector3.one;
	}

	// Scale "on" by size (across, deep, along the torso) about the pressing point.
	private static void Press(Transform on, Trunk t, Vector3 size)
	{
		if (on == null)
		{
			return;
		}
		Vector3 s = t.across * size.x + t.deep * size.y + t.along * size.z;
		on.localScale = s;
		on.localPosition = t.at - Vector3.Scale(s, t.at);
	}
}
