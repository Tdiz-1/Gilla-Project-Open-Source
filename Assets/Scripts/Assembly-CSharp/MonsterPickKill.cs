// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled newest build (ISIL + ARM64 disassembly of MonsterPickKill).
// The Pickaxe monster's kill with its pick (on Monster_Pickaxe; MonsterBrain adds one to a Pickaxe prefab
// without). Its kill clip's bite (MonsterBrain.OnBite: Stab) brings the pick into the dummy in its jaws
// (StabNow): a GillaWounds hit at the spike's tip, a dummy stab hole, blood (Bleed) and a stain, and a
// crunch or a stab (Sounds). The second stab on it blows the dummy's body apart and then watches (Watch)
// for the body's torn parts near the spike: the nearest one is stabbed, bled, and hung on the spike a
// moment (FixedUpdate pulls it to the tip), then shoved off the way the pick was going (Let). Victim /
// Handle / HandleWay / Floor say how a victim is held through the kill, by the kill clip's own clock.
using UnityEngine;

[DefaultExecutionOrder(5)]
public class MonsterPickKill : MonoBehaviour
{
	public enum Held
	{
		Waiting = 0,
		Down = 1,
		OnPick = 2
	}

	private MonsterBrain brain;

	private Transform hand;

	private int stabs;

	private int bodyId = -1;

	private bool stabDue;

	private bool watching;

	private float watchTill;

	private float hungTill;

	private Rigidbody hung;

	private Vector3 hungAt;

	private Vector3 tipWas;

	private Vector3 tipGoing;

	private static GillaPickaxe owners;

	private static GillaGoreAssets gore;

	// How a victim's held this far into the kill (by the kill clip's clock; up: how far it's lifted, 0 to 1).
	public Held Victim(float since, out float up)
	{
		up = 0f;
		float clock = brain != null ? KillClockStandIn(brain) : -1f;
		if (brain == null || clock < 0f)
		{
			return since >= 0.5f ? Held.OnPick : Held.Waiting;
		}
		if (clock < 0.1333333f)
		{
			return Held.Waiting;
		}
		if (clock < 1.4f)
		{
			return Held.Down;
		}
		float k = Mathf.Clamp01((clock - 1.4f) / 0.2666667f);
		float s = k * k * (3f - 2f * k);
		up = s;
		return up >= 1f ? Held.OnPick : Held.Down;
	}

	// How far it's let go (0 held to 1 let go), by the kill clip's clock.
	public float LetGo
	{
		get
		{
			float clock = brain != null ? KillClockStandIn(brain) : -1f;
			if (brain == null || clock < 0f)
			{
				return 1f;
			}
			float k = Mathf.Clamp01((clock - 2.5f) / 0.0999999f);
			return k * k * (3f - 2f * k);
		}
	}

	public bool Ready
	{
		get { return brain != null && hand != null; }
	}

	// The spike's tip, in the world.
	public Vector3 Tip
	{
		get { return hand.TransformPoint(MonsterPick.SpikeTip); }
	}

	// Up the handle from the hand, up m in the hand bone's space.
	public Vector3 Handle(float up)
	{
		return hand.TransformPoint(new Vector3(0f, up, 0f));
	}

	// Along the handle (the hand bone's up).
	public Vector3 HandleWay
	{
		get { return hand.up; }
	}

	// The floor under the monster: where it stands.
	public float Floor
	{
		get { return transform.position.y; }
	}

	// The way the spike points.
	private Vector3 Way
	{
		get
		{
			Vector3 w = hand.TransformDirection(MonsterPick.SpikeTip - MonsterPick.SpikeBase);
			float m = w.magnitude;
			return m > 1e-05f ? w / m : Vector3.zero;
		}
	}

	private void Awake()
	{
		brain = GetComponent<MonsterBrain>();
		Transform[] all = GetComponentsInChildren<Transform>(true);
		for (int i = 0; i < all.Length; i++)
		{
			if (all[i].name == "hand_R")
			{
				hand = all[i];
				return;
			}
		}
	}

	// The kill's begun: the pick's to come down.
	public void Started()
	{
		stabDue = false;
		stabs = 0;
		bodyId = -1;
		Let(false);
	}

	// The pick lands (the kill clip's bite): it goes in once the pose is set (LateUpdate).
	public void Stab()
	{
		stabDue = true;
	}

	private void LateUpdate()
	{
		if (hand == null)
		{
			return;
		}
		float dt = Time.deltaTime;
		Vector3 tip = Tip;
		if (dt > 0f)
		{
			Vector3 now = (tip - tipWas) / dt;
			tipGoing = tipGoing + (now - tipGoing) * 0.5f;
		}
		tipWas = tip;
		if (stabDue)
		{
			stabDue = false;
			StabNow();
		}
		if (watching)
		{
			Watch();
		}
	}

	private void StabNow()
	{
		int n = ++stabs;
		GillaDummy d = GillaDummy.InJawsOf(brain);
		if (d != null)
		{
			bodyId = d.BodyId;
		}
		if (n >= 2)
		{
			// the second stab: the body that's left is looked for (Watch)
			watching = true;
			watchTill = Time.time + 0.6f;
		}
		if (d == null || d.tearing == null)
		{
			return;
		}
		GillaWounds w = GillaWounds.On(d.tearing);
		GoreSection section;
		Vector3 point;
		if (w != null && w.Hit(Tip, 0.9f, Vector3.zero, out section, out point))
		{
			Vector3 local;
			Transform bone = w.BoneAt(section, point, out local);
			Vector3 at = bone != null ? bone.TransformPoint(local) : Tip;
			bool more = n > 1;
			Bleed(more ? null : bone, at, -Way, more);
			GillaSplatter.Stain(d.tearing, at, 0.05f, GillaSplatter.Stuff.Blood);
			Sounds(section == GoreSection.Head, at);
			if (!brain.Puppet)
			{
				d.Stab(section, point, more ? 0.03f : 0.025f, (byte)(more ? 2 : 1));
			}
			return;
		}
		if (n >= 2 && !brain.Puppet)
		{
			// RECOVERY: unsure — the velocity comes from an unnamed helper (0x312FBDC); read as zero.
			d.Blasted(Vector3.zero, 0, false);
		}
	}

	// After the second stab, the body's parts (the torso and any torn off) near the spike: the nearest is
	// stabbed and hung on the pick.
	private void Watch()
	{
		if (Time.time > watchTill)
		{
			watching = false;
			return;
		}
		GillaCorpse c = bodyId >= 0 ? GillaCorpse.Find(bodyId) : null;
		if (c == null)
		{
			return;
		}
		Vector3 tip = Tip;
		Collider best = null;
		Vector3 bestAt = tip;
		float most = 0.25f;
		for (int part = 0; part < 4; part++)
		{
			if (part != 0 && !c.IsOff(part))
			{
				continue;
			}
			Transform pt = c.PartTransform(part);
			if (pt == null)
			{
				continue;
			}
			Collider[] cols = pt.GetComponentsInChildren<Collider>();
			for (int i = 0; i < cols.Length; i++)
			{
				Collider col = cols[i];
				if (col == null || !col.enabled || col.attachedRigidbody == null || col.attachedRigidbody.isKinematic)
				{
					continue;
				}
				Vector3 p = col.ClosestPoint(tip);
				float s = (p - tip).sqrMagnitude;
				if (s < most)
				{
					most = s;
					best = col;
					bestAt = p;
				}
			}
		}
		if (best == null)
		{
			return;
		}
		watching = false;
		GoreSection section = SectionOf(best.transform);
		if (c.Woundable)
		{
			c.Stab(section, c.OnBody(section, bestAt), 0.03f);
		}
		c.Stain(bestAt, 0.06f);
		Bleed(best.transform, bestAt, -Way, true);
		Sounds(section == GoreSection.Head, bestAt);
		hung = best.attachedRigidbody;
		hungAt = hung.transform.InverseTransformPoint(bestAt);
		hungTill = Time.time + 0.7f;
	}

	// The part a bone's in, by its name.
	private static GoreSection SectionOf(Transform t)
	{
		string n = t.name;
		if (n.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return GoreSection.Head;
		}
		if (n.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("hand", System.StringComparison.OrdinalIgnoreCase) < 0)
		{
			return GoreSection.Torso;
		}
		return n.EndsWith("_R") || n.EndsWith("ArmR") ? GoreSection.ArmR : GoreSection.ArmL;
	}

	// The pickaxe's own crunch on a skull, or its stab.
	private static void Sounds(bool skull, Vector3 at)
	{
		if (owners == null)
		{
			GillaSpawnables sp = GillaSpawnables.Get();
			if (sp != null && sp.pickaxe != null)
			{
				owners = sp.pickaxe.GetComponent<GillaPickaxe>();
			}
		}
		if (owners == null)
		{
			return;
		}
		Sfx.Play(skull ? owners.skullSounds : owners.stabSounds, at, 0.9f, 0.9f, 1.05f);
	}

	// Blood from the hole: a punch out of it, and a spray that beats three times.
	private static void Bleed(Transform on, Vector3 at, Vector3 way, bool big)
	{
		if (gore == null)
		{
			gore = GillaContent.Load<GillaGoreAssets>("GillaGore");
		}
		Material mat = gore != null ? gore.spray : null;
		if (mat == null)
		{
			return;
		}
		Transform t = new GameObject("PickBlood").transform;
		if (on != null)
		{
			t.SetParent(on, true);
		}
		t.position = at;
		Destroy(t.gameObject, 6f);
		Vector3 d = way + Vector3.up * 0.15f;
		float m = d.magnitude;
		d = m > 1e-05f ? d / m : Vector3.zero;
		Blood.Punch(t, d, mat);
		Blood.Spray(t, way, mat, big ? 2.8f : 2f, big ? 30 : 18, 3, 0.45f);
	}

	// The body part hung on the spike: pulled to the tip every physics step, till it's let go.
	private void FixedUpdate()
	{
		if (hung == null)
		{
			return;
		}
		if (Time.time > hungTill || hung.isKinematic || hand == null)
		{
			Let(true);
			return;
		}
		Vector3 point = hung.transform.TransformPoint(hungAt);
		Vector3 tip = Tip;
		Vector3 force = (tip - point) * 300f + (tipGoing - hung.GetPointVelocity(point)) * 20f;
		if (force.sqrMagnitude > 8100f)
		{
			force = force.normalized * 90f;
		}
		hung.AddForceAtPosition(force * hung.mass, point, ForceMode.Force);
		hung.WakeUp();
	}

	// Off the pick: the body's shoved on the way the pick was going (at most 9 m/s).
	private void Let(bool fling)
	{
		if (hung != null && fling)
		{
			GillaCorpse c = hung.GetComponentInParent<GillaCorpse>();
			Vector3 v = tipGoing;
			if (v.sqrMagnitude > 81f)
			{
				v = v.normalized * 9f;
			}
			if (c != null)
			{
				c.Shove(v - hung.linearVelocity);
			}
		}
		hung = null;
	}

	private static readonly int KillState = Animator.StringToHash("Kill");

	// RECOVERY: stand-in for the build's MonsterBrain.KillClock (missing in the project): seconds into the
	// "Kill" state on the monster's animator (its next state while it's blending into it), or -1.
	private static float KillClockStandIn(MonsterBrain b)
	{
		Animator a = b.animator;
		if (a == null)
		{
			return -1f;
		}
		AnimatorStateInfo now = a.GetCurrentAnimatorStateInfo(0);
		if (now.shortNameHash == KillState)
		{
			return now.normalizedTime * now.length;
		}
		if (a.IsInTransition(0))
		{
			AnimatorStateInfo next = a.GetNextAnimatorStateInfo(0);
			return next.shortNameHash == KillState ? next.normalizedTime * next.length : -1f;
		}
		return -1f;
	}
}
