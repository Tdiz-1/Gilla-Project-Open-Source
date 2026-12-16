// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the newer build's metadata (no method bodies survived).
// The Pickaxe monster's kill with its pick (on Monster_Pickaxe; MonsterBrain adds one to a Pickaxe prefab
// without). Its kill (MonsterBrain.PlayKill: Started) has it bring the pick down (its kill clip's bite:
// MonsterBrain.OnBite, Stab): where the pick's spike is as it lands (Tip: the model's spike,
// MonsterPick.SpikeTip in its hand bone's space) it goes into whoever it holds, a crunch of skull or a stab
// (Sounds) and blood from the hole (Bleed). The body left after (KillCam's, a dummy's) is hung on the pick
// a moment (Watch: the nearest bone to the spike, pulled along with it, FixedUpdate), then flung off it the
// way the pick was going (Let). Victim / Handle say how a victim is held through it: waiting for the pick,
// on it (lifted up its handle), or down under it. It plays on every headset as the kill clip does.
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

	private const float WatchFor = 4f;       // s after the stab it looks for the body to hang
	private const float HangFor = 1.1f;      // s a body hangs on the pick
	private const float HangReach = 0.45f;   // m from the spike a body's bone may be to be hung
	private const float LiftFor = 0.35f;     // s to lift a body up the handle
	private const float FlingMost = 8f;      // m/s it throws a body off it at most
	private const float PullStiff = 220f;
	private const float PullDamp = 20f;
	private const float PullHardest = 60f;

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

	private float startedAt = -100f;

	private float stabbedAt = -100f;

	private float floorY;

	private float floorAt = -100f;

	private static GillaPickaxe owners;

	private static GillaGoreAssets gore;

	// When the victim's let go (s after the kill began).
	public float LetGo
	{
		get
		{
			float hold = brain != null && brain.killHoldAfterBite > 0f ? brain.killHoldAfterBite : 0.9f;
			return (stabbedAt > startedAt ? stabbedAt - startedAt : 1.2f) + hold;
		}
	}

	public bool Ready
	{
		get { return brain != null && hand != null; }
	}

	// The spike's tip, in the world.
	public Vector3 Tip
	{
		get { return hand != null ? hand.TransformPoint(MonsterPick.SpikeTip) : transform.position + Vector3.up; }
	}

	// Along the handle from the head toward the hand (the way a body slides down it).
	public Vector3 HandleWay
	{
		get
		{
			if (hand == null)
			{
				return Vector3.down;
			}
			Vector3 head = hand.TransformPoint(MonsterPick.SpikeBase);
			Vector3 w = hand.position - head;
			return w.sqrMagnitude > 1e-8f ? w.normalized : Vector3.down;
		}
	}

	// The floor under the monster.
	public float Floor
	{
		get
		{
			if (Time.time - floorAt > 0.5f)
			{
				floorAt = Time.time;
				RaycastHit hit;
				Vector3 from = transform.position + Vector3.up * 0.5f;
				floorY = Physics.Raycast(from, Vector3.down, out hit, 4f, -5893, QueryTriggerInteraction.Ignore) ? hit.point.y : transform.position.y;
			}
			return floorY;
		}
	}

	// The way the spike points.
	private Vector3 Way
	{
		get
		{
			if (hand == null)
			{
				return Vector3.down;
			}
			Vector3 w = Tip - hand.TransformPoint(MonsterPick.SpikeBase);
			return w.sqrMagnitude > 1e-8f ? w.normalized : Vector3.down;
		}
	}

	// How a victim's held this long into the kill (up: how far up the handle, 0 to 1).
	public Held Victim(float since, out float up)
	{
		up = 0f;
		if (stabs <= 0 || stabbedAt < startedAt)
		{
			return Held.Waiting;
		}
		if (since >= LetGo)
		{
			return Held.Down;
		}
		float on = Time.time - stabbedAt;
		up = Mathf.Clamp01(on / LiftFor);
		return Held.OnPick;
	}

	// Where on the handle a body hangs, up of the way from the spike to the hand.
	public Vector3 Handle(float up)
	{
		if (hand == null)
		{
			return Tip;
		}
		return Vector3.Lerp(Tip, hand.position, Mathf.Clamp01(up) * 0.6f);
	}

	private void Awake()
	{
		brain = GetComponent<MonsterBrain>();
		foreach (Transform t in GetComponentsInChildren<Transform>(true))
		{
			if (t.name == "hand_R")
			{
				hand = t;
				break;
			}
		}
		if (gore == null)
		{
			gore = Resources.Load<GillaGoreAssets>("GillaGore");
		}
		if (owners == null)
		{
			GillaSpawnables sp = GillaSpawnables.Get();
			if (sp != null)
			{
				GameObject p = sp.monsterPick != null ? sp.monsterPick : sp.pickaxe;
				owners = p != null ? p.GetComponent<GillaPickaxe>() : null;
			}
		}
		tipWas = Tip;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		owners = null;
		gore = null;
	}

	// The kill's begun: the pick's to come down.
	public void Started()
	{
		if (hung != null)
		{
			Let(false);
		}
		startedAt = Time.time;
		stabbedAt = -100f;
		stabs = 0;
		stabDue = false;
		watching = true;
		watchTill = Time.time + 8f;
		bodyId = -1;
	}

	// The pick lands (the kill clip's bite): it goes in where its spike is, once the pose is set.
	public void Stab()
	{
		stabDue = true;
	}

	private void LateUpdate()
	{
		float dt = Time.deltaTime;
		Vector3 tip = Tip;
		if (dt > 0f)
		{
			Vector3 now = (tip - tipWas) / dt;
			tipGoing = Vector3.Lerp(tipGoing, Vector3.ClampMagnitude(now, 30f), 1f - Mathf.Exp(-dt * 20f));
		}
		tipWas = tip;
		if (stabDue)
		{
			StabNow();
		}
		if (watching)
		{
			Watch();
		}
	}

	private void StabNow()
	{
		stabDue = false;
		stabs++;
		stabbedAt = Time.time;
		watchTill = Time.time + WatchFor;
		Vector3 at = Tip;
		Vector3 way = Way;
		// what it's in: the one it holds (yours, as KillCam has you; a dummy it's eating), by the spike
		Transform on = null;
		bool skull = false;
		KillCam cam = KillCam.Local;
		if (cam != null && cam.Killer == brain && cam.head != null)
		{
			on = cam.head;
			skull = (cam.head.position - at).sqrMagnitude < 0.2f * 0.2f;
		}
		else
		{
			Transform best = null;
			float most = 0.6f * 0.6f;
			foreach (GillaDummy d in GillaDummy.All)
			{
				if (d == null || d.tearing == null) continue;
				foreach (Transform t in d.tearing.GetComponentsInChildren<Transform>(false))
				{
					float s = (t.position - at).sqrMagnitude;
					if (s < most)
					{
						most = s;
						best = t;
					}
				}
			}
			foreach (NetworkApe a in NetworkApe.All)
			{
				if (a == null || a.head == null || a.IsMonster) continue;
				float s = (a.head.position - at).sqrMagnitude;
				if (s < most)
				{
					most = s;
					best = a.head;
				}
			}
			on = best;
			skull = best != null && SectionOf(best) == GoreSection.Head;
		}
		Sounds(skull, at);
		Bleed(on != null ? on : transform, at, way, true);
	}

	// After the stab, the body that's left (KillCam's, a dummy's) is hung on the pick, by its bone nearest
	// the spike.
	private void Watch()
	{
		if (Time.time > watchTill)
		{
			watching = false;
			return;
		}
		if (stabs <= 0 || hung != null)
		{
			return;
		}
		Vector3 tip = Tip;
		GillaCorpse corpse;
		int part;
		if (!GillaCorpse.Nearest(tip, HangReach * 1.5f, out corpse, out part) || corpse == null)
		{
			return;
		}
		if (corpse.MadeAt < stabbedAt - 1f)
		{
			return;   // an old body lying about, not this kill's
		}
		Rigidbody best = null;
		float most = HangReach * HangReach;
		foreach (Rigidbody rb in corpse.GetComponentsInChildren<Rigidbody>(false))
		{
			if (rb == null || rb.isKinematic) continue;
			float s = (rb.worldCenterOfMass - tip).sqrMagnitude;
			if (s < most)
			{
				most = s;
				best = rb;
			}
		}
		if (best == null)
		{
			return;
		}
		hung = best;
		hungAt = best.transform.InverseTransformPoint(tip);
		hungTill = Time.time + HangFor;
		bodyId = corpse.Id;
		watching = false;
		Bleed(best.transform, tip, Way, false);
	}

	// The part a bone's in, by its name.
	private static GoreSection SectionOf(Transform t)
	{
		string n = t != null ? t.name.ToLowerInvariant() : "";
		if (n.Contains("head") || n.Contains("neck") || n.Contains("jaw") || n.Contains("eye"))
		{
			return GoreSection.Head;
		}
		bool left = n.EndsWith("_l") || n.EndsWith(".l") || n.Contains("left");
		if (n.Contains("arm") || n.Contains("hand") || n.Contains("shoulder") || n.Contains("finger") || n.Contains("thumb"))
		{
			return left ? GoreSection.ArmL : GoreSection.ArmR;
		}
		if (n.Contains("thigh") || n.Contains("calf") || n.Contains("leg") || n.Contains("foot") || n.Contains("shin"))
		{
			return left ? GoreSection.LegL : GoreSection.LegR;
		}
		return GoreSection.Torso;
	}

	private static void Sounds(bool skull, Vector3 at)
	{
		if (owners != null)
		{
			AudioClip[] clips = skull && owners.skullSounds != null && owners.skullSounds.Length > 0 ? owners.skullSounds : owners.stabSounds;
			Sfx.Play(clips, at, Mathf.Clamp01(owners.loudness * 2.2f), 0.85f, 0.95f);
		}
		if (gore != null)
		{
			Sfx.Play(gore.punchSounds, at, 0.8f, 0.6f, 0.75f);
		}
	}

	// Blood from the hole: a burst out the way it went in, and a spray that beats a few times.
	private static void Bleed(Transform on, Vector3 at, Vector3 way, bool big)
	{
		if (gore == null || gore.spray == null)
		{
			return;
		}
		Material mat = gore.spray;
		Blood.Burst(at, (-way + Vector3.up * 0.25f).normalized, mat, big ? 0.16f : 0.09f);
		if (on == null)
		{
			return;
		}
		GameObject go = new GameObject("PickKillBlood");
		Transform t = go.transform;
		t.SetParent(on, true);
		t.position = at;
		Destroy(go, (big ? 2.6f : 1.6f) + 3f);
		Blood.Spray(t, -way, mat, big ? 2.6f : 1.6f, big ? 24 : 10, big ? 4 : 2, 0.45f);
	}

	// The body held on the spike: pulled every frame, as the physics steps every frame (MovementFeel:
	// Physics.simulationMode = Update). In FixedUpdate (50 a second) some frames' steps had the pull and
	// some didn't, which shook the body on the spike. The force is per second (ForceMode.Force), so the
	// step's own time scales it.
	private void Update()
	{
		if (hung == null)
		{
			return;
		}
		if (Time.time >= hungTill || hung.isKinematic || !hung.gameObject.activeInHierarchy)
		{
			Let(Time.time >= hungTill);
			return;
		}
		// lifted up the handle, then held on the spike as the pick moves
		float lift = Mathf.Clamp01((Time.time - (hungTill - HangFor)) / LiftFor);
		Vector3 to = Vector3.Lerp(Tip, Handle(1f), lift * 0.35f);
		Vector3 point = hung.transform.TransformPoint(hungAt);
		Vector3 delta = to - point;
		Vector3 vel = hung.GetPointVelocity(point);
		Vector3 force = Vector3.ClampMagnitude(delta * PullStiff - (vel - tipGoing) * PullDamp, PullHardest);
		hung.AddForceAtPosition(force * hung.mass, point, ForceMode.Force);
		hung.WakeUp();
	}

	// Off the pick: flung the way it was going (or just let drop).
	private void Let(bool fling)
	{
		Rigidbody was = hung;
		hung = null;
		if (!fling || was == null)
		{
			return;
		}
		GillaCorpse corpse = GillaCorpse.Find(bodyId);
		Vector3 v = Vector3.ClampMagnitude(tipGoing * 1.2f + Vector3.up * 1.5f, FlingMost);
		if (corpse != null)
		{
			corpse.Shove(v);
		}
		else if (!was.isKinematic)
		{
			was.AddForce(v, ForceMode.VelocityChange);
		}
		if (owners != null)
		{
			Sfx.Play(owners.pullSounds, was.position, Mathf.Clamp01(owners.loudness * 2f), 0.85f, 0.95f);
		}
	}
}
