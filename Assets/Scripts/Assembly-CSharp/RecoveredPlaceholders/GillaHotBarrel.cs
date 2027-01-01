// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// REBUILT from the decompiled build (Gilla 515899, IL2CPP/ISIL): the hot barrel round's barrel, riding on the
// holder's back with its fuse burning down, jumping to whoever the holder touches, and going off at the end.
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

[DefaultExecutionOrder(160)]
public class GillaHotBarrel : MonoBehaviour
{
	private struct Someone
	{
		public Transform head;

		public Transform left;

		public Transform right;

		public float size;
	}

	public MeshRenderer drum;

	public MeshRenderer strap;

	public Mesh[] fits = new Mesh[0];

	public MeshFilter cord;

	public Vector3[] line = new Vector3[0];

	public int[] corners = new int[0];

	public Vector3 middle;

	public Transform fire;

	public MeshRenderer[] buds = new MeshRenderer[0];

	public AudioSource hiss;

	public AudioClip beepSound;

	public AudioClip[] landSounds = new AudioClip[0];

	public float throwSpeed = 19f;

	public float throwLift = 0.9f;

	private static readonly int BudAge = Shader.PropertyToID("_Age");

	private static readonly int BudTurn = Shader.PropertyToID("_Turn");

	private static readonly int BudSize = Shader.PropertyToID("_Scale");

	private static readonly int BudCell = Shader.PropertyToID("_Cell");

	private GillaPvpBarrel kind;

	private GillaPvpRound of;

	private int number = -1;

	private int blown;

	private int rings = -1;

	private PlayerRef on;

	private bool shown;

	private bool landed;

	private bool dropping;

	private float movedAt;

	private float nextTag;

	private float nextBeep;

	private float budClock;

	private float hurry;

	private Vector3 fromAt;

	private Quaternion fromTurn = Quaternion.identity;

	private float fromSize = 1f;

	private Mesh fuse;

	private float[] budWas;

	private MaterialPropertyBlock budBlock;

	// Where the head is over the spine, for someone with no back frame (in the head's flat facing).
	private static readonly Vector3 HeadOverSpine = new Vector3(0f, 0.296f, 0.078f);

	// How long the barrel takes to jump to the next holder, and to drop onto the first one.
	private const float MoveSeconds = 0.32f;

	private const float DropSeconds = 0.42f;

	public static GillaHotBarrel One { get; private set; }

	// You run a little faster while it's on your back.
	public static float YouFaster
	{
		get
		{
			GillaPvpRound round = GillaPvpRound.Current;
			if (round == null || !round.FuseBurning) return 1f;
			if (round.HotHolder == PlayerRef.None) return 1f;
			if (round.Runner == null) return 1f;
			return round.HotHolder == round.Runner.LocalPlayer ? 1.06f : 1f;
		}
	}

	public PlayerRef On => on;

	public bool Landed => shown && landed;

	public float FuseDrawn
	{
		get
		{
			if (line.Length < 2) return 0f;
			return Mathf.Clamp01((float)rings / (float)(line.Length - 1));
		}
	}

	public Vector3 Middle => transform.TransformPoint(middle);

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		One = null;
	}

	// Called by the vote board every frame: the hot barrel is there in a hot barrel round's fight (and while it's
	// over), else it's gone.
	public static void Tick(GillaPvpBarrel barrel, GillaPvpRound round)
	{
		if (round == null || round.Mode != 2 || (round.Phase != 1 && round.Phase != 2))
		{
			if (One != null) Destroy(One.gameObject);
			One = null;
			return;
		}
		if (One == null)
		{
			if (barrel == null || barrel.hotBarrel == null) return;
			One = Instantiate(barrel.hotBarrel);
			One.name = barrel.hotBarrel.name;
			One.kind = barrel;
		}
		One.Follow(round);
	}

	private void Awake()
	{
		if (cord != null && cord.sharedMesh != null)
		{
			// Its own copy of the cord, so the burnt part can be cut off it.
			fuse = Instantiate(cord.sharedMesh);
			cord.sharedMesh = fuse;
		}
		shown = true;
		Show(false);
	}

	private void OnDestroy()
	{
		if (fuse != null) Destroy(fuse);
		if (One == this) One = null;
	}

	private void Follow(GillaPvpRound round)
	{
		if (round != of || (round != null && round.Round != number))
		{
			of = round;
			if (round == null) return;
			number = round.Round;
			blown = round.BlownTurn;
			on = PlayerRef.None;
		}
		if (round == null) return;
		if (round.BlownTurn > blown)
		{
			blown = round.BlownTurn;
			GoOff(round, round.LastBlown);
		}
		PlayerRef holder = round.FuseBurning ? round.HotHolder : PlayerRef.None;
		if (holder != on) Move(round, holder);
		if (on == PlayerRef.None)
		{
			Show(false);
			return;
		}
		hurry = 1f - Mathf.Clamp01(round.FuseLeft / 10f);
		Cut(round.FuseLength);
		Tag(round);
	}

	private void Move(GillaPvpRound round, PlayerRef who)
	{
		// It drops on from above when it wasn't on anyone still in the round (the first holder).
		dropping = !shown || on == PlayerRef.None || (round != null && !round.IsIn(on));
		fromAt = Middle;
		fromTurn = transform.rotation;
		fromSize = transform.localScale.x;
		on = who;
		landed = false;
		movedAt = Time.time;
		nextBeep = 0f;
	}

	private void LateUpdate()
	{
		if (on == PlayerRef.None || of == null || !of.Live) return;
		Vector3 at;
		Quaternion turn;
		float size;
		CosmeticWearer wearer;
		if (!Shoulder(on, of.Runner.LocalPlayer, out at, out turn, out size, out wearer))
		{
			Show(false);
			return;
		}
		Vector3 target = at + turn * (middle * size);
		float t = (Time.time - movedAt) / (dropping ? DropSeconds : MoveSeconds);
		Vector3 pos = target;
		Quaternion rot = turn;
		float scale = size;
		if (t >= 1f)
		{
			t = 1f;
		}
		else
		{
			if (t < 0f) t = 0f;
			if (dropping)
			{
				// Falls onto the shoulder from above.
				pos = target + Vector3.up * ((1f - t * t) * 1.7f * size);
			}
			else
			{
				// Hops over from the last holder in an arc, turning over once.
				float e = Mathf.Clamp01(t);
				pos = Vector3.Lerp(fromAt, target, e) + Vector3.up * (t * 2.2f * (1f - t));
				scale = fromSize + (size - fromSize) * e;
				rot = Quaternion.Slerp(fromTurn, turn, e) * Quaternion.AngleAxis(t * 360f, Vector3.right);
			}
		}
		transform.localScale = Vector3.one * scale;
		transform.SetPositionAndRotation(pos - rot * (middle * scale), rot);
		if (t >= 1f && !landed)
		{
			landed = true;
			Fit(wearer);
			Sfx.Play(landSounds, pos, 0.8f, 0.95f, 1.1f);
			if (of.Runner != null && on == of.Runner.LocalPlayer) Buzz(0.8f, 0.2f);
		}
		Show(true);
		Burn();
	}

	// The strap that fits over what the holder wears on their chest (fits: slimmest first).
	public int Fit(CosmeticWearer wearer)
	{
		int bulk = wearer != null ? wearer.ChestBulk : 0;
		int i = Mathf.Clamp(bulk, 0, Mathf.Max(fits.Length - 1, 0));
		if (strap != null && i < fits.Length && fits[i] != null && strap.TryGetComponent(out MeshFilter f))
		{
			f.sharedMesh = fits[i];
		}
		return i;
	}

	private void Show(bool now)
	{
		if (strap != null) strap.enabled = now && landed;
		if (shown == now) return;
		shown = now;
		if (drum != null) drum.enabled = now;
		if (cord != null && cord.TryGetComponent(out MeshRenderer r)) r.enabled = now;
		for (int i = 0; i < buds.Length; i++)
		{
			if (buds[i] != null) buds[i].enabled = now;
		}
		if (hiss == null) return;
		if (now)
		{
			if (hiss.clip != null) hiss.time = Random.Range(0f, hiss.clip.length);
			hiss.Play();
		}
		else
		{
			hiss.Stop();
		}
	}

	// The fuse burnt down to left (1 full, 0 gone): the flame along the line, the cord cut at it.
	private void Cut(float left)
	{
		if (line == null || line.Length < 2 || fire == null) return;
		float f = Mathf.Clamp01(left) * (line.Length - 1);
		int i = Mathf.Min((int)f, line.Length - 2);
		float t = Mathf.Clamp01(f - i);
		fire.localPosition = Vector3.Lerp(line[i], line[i + 1], t);
		if (i == rings) return;
		rings = i;
		if (fuse == null || corners == null || i >= corners.Length) return;
		SubMeshDescriptor d = new SubMeshDescriptor(0, corners[i], MeshTopology.Triangles);
		d.bounds = fuse.bounds;
		d.firstVertex = 0;
		d.vertexCount = fuse.vertexCount;
		fuse.SetSubMesh(0, d, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
	}

	// The hiss, the sparks and the beeps, all faster as the fuse runs out.
	private void Burn()
	{
		float h = Mathf.Clamp01(hurry);
		if (hiss != null) hiss.pitch = h * 0.45f + 0.95f;
		budClock += Time.deltaTime * (h * 2.5f + 1f);
		ShowBuds();
		if (!landed) return;
		float now = Time.time;
		if (now < nextBeep) return;
		if (nextBeep > 0f)
		{
			if (beepSound != null)
			{
				float pitch = hurry * 0.3f + 1f;
				Sfx.Play(new AudioClip[] { beepSound }, Middle, h * 0.4f + 0.55f, pitch, pitch);
			}
			if (hurry > 0f && of != null && of.Runner != null && on == of.Runner.LocalPlayer)
			{
				Buzz(h * 0.4f + 0.2f, 0.05f);
			}
		}
		nextBeep = now + (Mathf.Clamp01(Mathf.Pow(hurry, 1.3f)) * -0.88f + 1f);
	}

	// The sparks off the fuse: each bud grows and fades over 0.85 s, spun to a new angle each time round.
	private void ShowBuds()
	{
		if (buds == null || buds.Length == 0) return;
		if (budBlock == null) budBlock = new MaterialPropertyBlock();
		if (budWas == null || budWas.Length != buds.Length) budWas = new float[buds.Length];
		float k = Mathf.Clamp01(hurry) * 0.35f + 1f;
		float size = k * 1.7f;
		float cell = k * 0.017f;
		for (int i = 0; i < buds.Length; i++)
		{
			MeshRenderer bud = buds[i];
			if (bud == null) continue;
			float a = budClock + i * 0.85f / buds.Length;
			float age = Mathf.Clamp(a - Mathf.Floor(a / 0.85f) * 0.85f, 0f, 0.85f);
			if (age < budWas[i])
			{
				bud.transform.localEulerAngles = Vector3.up * Random.Range(0f, 360f);
			}
			budWas[i] = age;
			float spin = bud.transform.localEulerAngles.y * 0.01745329f;
			budBlock.SetFloat(BudAge, age);
			budBlock.SetVector(BudTurn, new Vector4(Mathf.Cos(spin), Mathf.Sin(spin), 0f, 0f));
			budBlock.SetFloat(BudSize, size);
			budBlock.SetFloat(BudCell, cell);
			bud.SetPropertyBlock(budBlock);
		}
	}

	private static void Buzz(float hard, float seconds)
	{
		InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
		left.SendHapticImpulse(0u, hard, seconds);
		InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
		right.SendHapticImpulse(0u, hard, seconds);
	}

	// The fuse ran out on who: the blast where the barrel is, and who is thrown off.
	private void GoOff(GillaPvpRound round, PlayerRef who)
	{
		Transform head = GillaPvpDummies.HeadOf(who);
		bool wasShown = shown;
		Vector3 at = wasShown ? Middle : (head != null ? head.position : Vector3.zero);
		on = PlayerRef.None;
		Show(false);
		if (!wasShown && head == null) return;
		if (kind != null && kind.blast != null)
		{
			// it hits only the holder
			GillaBlast.GoPvp(kind.blast, kind, at, at, PlayerRef.None, 0, who);
		}
		if (round != null && round.Runner != null && round.Runner.LocalPlayer == who)
		{
			Launch(at);
		}
		// a solo-test dummy holder is thrown too
		GillaDummy d = GillaPvpDummies.Find(who);
		if (d != null && d.head != null)
		{
			d.Fling(Throw(at, d.head));
		}
	}

	// You held it when it went off: thrown off and up, away from it.
	private void Launch(Vector3 at)
	{
		KillCam cam = KillCam.Local;
		if (cam == null || cam.head == null) return;
		Vector3 v = Throw(at, cam.head);
		if (MonsterPlayer.IsMonster)
		{
			cam.Shoved(v * 0.5f);
			return;
		}
		cam.Blasted(v, 0, false);
	}

	private Vector3 Throw(Vector3 at, Transform head)
	{
		Vector3 flat = Vector3.ProjectOnPlane(head.position - at, Vector3.up);
		if (flat.sqrMagnitude < 0.0025f)
		{
			flat = Vector3.ProjectOnPlane(-head.forward, Vector3.up);
		}
		if (flat.sqrMagnitude < 0.0001f) flat = Vector3.forward;
		flat = Vector3.Normalize(flat);
		return Vector3.Normalize(flat + Vector3.up * throwLift) * throwSpeed;
	}

	// The holder passes it on by touching someone (and someone touched by the holder takes it): whoever has
	// it, or is touched, asks the round for it.
	private void Tag(GillaPvpRound round)
	{
		if (Time.time < nextTag) return;
		if (round == null) return;
		if (round.Now - round.LastPass < 2f) return;
		if (round.Runner == null) return;
		PlayerRef me = round.Runner.LocalPlayer;
		// the solo-test dummies (GillaPvpDummies) run on the round's state authority, and are tagged there
		// RECOVERY: unsure — read as: no dummies off the state authority, else GillaPvpDummies.None.
		bool noDummies = round.Object == null || !round.Object.HasStateAuthority || GillaPvpDummies.None;
		if (on == me || (!noDummies && GillaPvpRound.IsDummy(on)))
		{
			foreach (NetworkApe ape in NetworkApe.All)
			{
				if (ape != null && Tagged(round, ape.Owner)) return;
			}
			if (noDummies) return;
			for (int i = 0; i <= 6; i++)
			{
				if (Tagged(round, GillaPvpRound.DummyRef(i))) return;
			}
			return;
		}
		Tagged(round, me);
	}

	private bool Tagged(GillaPvpRound round, PlayerRef who)
	{
		if (on == who) return false;
		if (!round.IsIn(who)) return false;
		if (!Touching(on, who)) return false;
		nextTag = Time.time + 0.25f;
		round.RPC_Hot(who);
		return true;
	}

	// by's hands on who's body (or, for a dummy holder, who's hands on it), or their bodies up against each other.
	private static bool Touching(PlayerRef by, PlayerRef who)
	{
		Someone a;
		Someone b;
		if (!Body(by, out a)) return false;
		if (!Body(who, out b)) return false;
		if (OnBody(a.left, in b) || OnBody(a.right, in b)) return true;
		if (GillaPvpRound.IsDummy(by))
		{
			if (OnBody(b.left, in a) || OnBody(b.right, in a)) return true;
		}
		float near = Mathf.Max(a.size, b.size) * 0.5f;
		for (int i = 0; i <= 2; i++)
		{
			Vector3 p = a.head.position + Vector3.down * (a.size * 0.45f * i * 0.5f);
			if (FromPole(p, in b) < near) return true;
		}
		return false;
	}

	private static bool Body(PlayerRef who, out Someone s)
	{
		s = default(Someone);
		if (GillaPvpRound.IsDummy(who))
		{
			// a live solo-test dummy's head and hands (size 1)
			GillaDummy d = GillaPvpDummies.Find(who);
			if (d == null || !d.Alive) return false;
			s.head = d.head;
			s.left = d.leftHand;
			s.right = d.rightHand;
			s.size = 1f;
			return s.head != null;
		}
		NetworkApe ape = NetworkApe.Find(who);
		if (ape == null) return false;
		s.head = ape.head;
		s.left = ape.HandOf(false);
		s.right = ape.HandOf(true);
		s.size = Mathf.Max(ape.SizeNow, 0.5f);
		return s.head != null;
	}

	private static bool OnBody(Transform hand, in Someone body)
	{
		if (hand == null) return false;
		return FromPole(hand.position, in body) < body.size * 0.36f;
	}

	// How far at is from the body's pole: from the head down 0.45 per size.
	private static float FromPole(Vector3 at, in Someone body)
	{
		Vector3 top = body.head.position;
		float down = Mathf.Clamp(top.y - at.y, 0f, body.size * 0.45f);
		return Vector3.Distance(at, top + Vector3.down * down);
	}

	// Where the barrel rides on who: their back frame (your own from your mirror body, which wears everything),
	// else under their head, facing their way.
	private static bool Shoulder(PlayerRef who, PlayerRef me, out Vector3 at, out Quaternion turn, out float size, out CosmeticWearer wearer)
	{
		wearer = null;
		if (GillaPvpRound.IsDummy(who))
		{
			// a solo-test dummy's back frame
			GillaDummy d = GillaPvpDummies.Find(who);
			if (d != null && d.BackFrame(out at, out turn, out size))
			{
				return true;
			}
		}
		else if (who == me)
		{
			NetworkBootstrap boot = NetworkBootstrap.Instance;
			if (boot != null && boot.tearing != null && boot.tearing.copies != null)
			{
				Dismemberment[] copies = boot.tearing.copies;
				for (int i = 0; i < copies.Length; i++)
				{
					Dismemberment c = copies[i];
					if (c == null) continue;
					if (!c.TryGetComponent(out CosmeticWearer w)) continue;
					if (!w.local || w.skinOnly) continue;
					if (w.BackFrame(out at, out turn, out size))
					{
						wearer = w;
						return true;
					}
				}
			}
		}
		else
		{
			NetworkApe ape = NetworkApe.Find(who);
			if (ape != null && ape.Wearer != null && ape.Wearer.BackFrame(out at, out turn, out size))
			{
				wearer = ape.Wearer;
				return true;
			}
		}
		at = Vector3.zero;
		turn = Quaternion.identity;
		size = 1.8f;
		Transform head = GillaPvpDummies.HeadOf(who);
		if (head == null) return false;
		Vector3 facing = Vector3.ProjectOnPlane(head.forward, Vector3.up);
		if (facing.sqrMagnitude <= 0.0001f) facing = Vector3.forward;
		turn = Quaternion.LookRotation(facing, Vector3.up);
		at = head.position + turn * (-HeadOverSpine * size);
		return true;
	}
}
