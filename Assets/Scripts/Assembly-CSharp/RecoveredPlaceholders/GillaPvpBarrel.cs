// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP ISIL + ARM64 of GillaPvpBarrel), not the original source.
// BARREL PVP's barrel: picked up and thrown like any item (GillaItem), it arms when thrown hard enough
// and blows up on anyone it flies near, on hitting something while armed, or when another barrel's blast
// reaches it (ChainFrom). The blast knocks players back (and wounds them), with the thrower's blast look
// (a cosmetic in the blast slot). Its owner decides; everyone sees the blast (RPC_Blew).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Fusion;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.XR;

[RequireComponent(typeof(GillaItem))]
public class GillaPvpBarrel : NetworkBehaviour
{
	[Serializable]
	public class BlastLook
	{
		public string cosmetic;

		public Material voxels;

		public Mesh mesh;

		public Color flash;

		public float flashDelay;
	}

	public GillaItem item;

	public GillaBlast blast;

	public float knockRadius;

	public Vector2 knockSpeed;

	public float knockLift;

	public Vector3 woundRadii;

	public float armSpeed;

	public AudioClip[] hitSounds;

	public GillaHotBarrel hotBarrel;

	public BlastLook[] looks;

	public static readonly List<GillaPvpBarrel> All = new List<GillaPvpBarrel>();

	private Renderer[] renderers;

	private Vector3 middle;

	private float reach;

	// When this barrel goes off from another's blast (Time.time; below 0: not coming).
	private float chainAt = -1f;

	// When it was armed here (Time.time; -10: not armed).
	private float armedHere = -10f;

	private float offPhaseFor;

	private float lastClang;

	private bool broken;

	private bool wasHeld;

	private bool armedLocal;

	private byte armedLook;

	[Networked]
	public NetworkBool Armed { get; set; }

	[Networked]
	public PlayerRef Thrower { get; set; }

	[Networked]
	public float ArmedAt { get; set; }

	public bool Live
	{
		get
		{
			if (Object == null) return false;
			NetworkObject obj = Object;
			if (!obj.Runner) return false;
			return obj.Runner.Exists(obj);
		}
	}

	public bool Broken => broken || item == null;

	public Vector3 Middle => transform.TransformPoint(middle);

	public bool IsArmed => Live ? (bool)Armed : armedLocal;

	// You threw it a moment ago (it doesn't go off on you as it leaves your hand).
	private bool ThrownByMeJustNow
	{
		get
		{
			if (Time.time - armedHere >= 0.35f) return false;
			if (!Live) return true;
			return Thrower == Runner.LocalPlayer;
		}
	}

	// The look of a blast cosmetic (CosmeticSlot.Blast), if this barrel has one.
	public BlastLook LookFor(byte id)
	{
		CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
		if (e == null || e.slot != CosmeticSlot.Blast) return null;
		if (looks == null) return null;
		for (int i = 0; i < looks.Length; i++)
		{
			BlastLook l = looks[i];
			if (l != null && l.cosmetic == e.name) return l;
		}
		return null;
	}

	private void Awake()
	{
		if (item == null) item = GetComponent<GillaItem>();
		item.ForMonsters = true;
		renderers = GetComponentsInChildren<Renderer>();
		// how far its middle reaches (half its biggest side), from the drum's mesh
		reach = 0.45f;
		MeshFilter mf = GetComponentInChildren<MeshFilter>();
		if (mf != null && mf.sharedMesh != null)
		{
			Bounds b = mf.sharedMesh.bounds;
			middle = transform.InverseTransformPoint(mf.transform.TransformPoint(b.center));
			Vector3 scale = mf.transform.lossyScale;
			float[] sides = new float[3]
			{
				(b.extents.x + b.extents.x) * scale.x,
				(b.extents.y + b.extents.y) * scale.y,
				(b.extents.z + b.extents.z) * scale.z
			};
			float most = sides[0];
			for (int i = 1; i < sides.Length; i++)
			{
				if (sides[i] > most) most = sides[i];
			}
			reach = most * 0.5f;
		}
	}

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Update()
	{
		if (Broken) return;
		if (item.Swallowed || !item.Mine) return;
		Vector3 c = Middle;
		int hand = item.Hand;
		if (hand >= 0)
		{
			if (IsArmed) SetArmed(false);
			wasHeld = true;
		}
		else if (wasHeld)
		{
			// just let go: thrown hard enough, it's armed
			wasHeld = false;
			if (!item.Body.isKinematic && item.Body.linearVelocity.magnitude >= armSpeed)
			{
				SetArmed(true);
			}
		}
		if (chainAt >= 0f && hand < 0 && Time.time >= chainAt)
		{
			chainAt = -1f;
			Blow(c);
			return;
		}
		if (TooLow(c) || OffPhase())
		{
			Clear();
			return;
		}
		if (hand >= 0 || !IsArmed) return;
		// armed too long (or lying still a while): it's a plain barrel again
		if (Time.time - armedHere > 6f && (item.Still || Time.time - armedHere > 12f))
		{
			SetArmed(false);
			return;
		}
		if (NearAnyone(c))
		{
			Blow(c);
		}
	}

	// Out of a fight (no round fighting, or not in the PvP room) for 1.5 s.
	private bool OffPhase()
	{
		GillaPvpRound round = GillaPvpRound.Current;
		if (round != null && round.Live && round.Phase == 1 && GillaPvpVote.InPvpRoom)
		{
			offPhaseFor = 0f;
		}
		else
		{
			offPhaseFor += Time.deltaTime;
		}
		return offPhaseFor > 1.5f;
	}

	private bool TooLow(Vector3 c)
	{
		GillaPvpVote vote = GillaPvpVote.Instance;
		if (vote != null) return vote.LostAt(c);
		return false;
	}

	private void SetArmed(bool on)
	{
		armedLocal = on;
		if (on)
		{
			armedHere = Time.time;
			armedLook = GillaPvpBlasts.Mine;
		}
		else
		{
			armedHere = -10f;
			armedLook = 0;
		}
		if (!Live) return;
		Armed = on;
		if (on)
		{
			Thrower = Runner.LocalPlayer;
			ArmedAt = Runner.SimulationTime;
		}
		else
		{
			Thrower = PlayerRef.None;
			ArmedAt = 0f;
		}
	}

	// Whether an ape (not you as you throw it) or a dummy is within reach of the barrel.
	private bool NearAnyone(Vector3 c)
	{
		float near = reach + 0.45f;
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null || ape.head == null) continue;
			if (ape == NetworkApe.Local)
			{
				if (ThrownByMeJustNow) continue;
				if (Live && Thrower == Runner.LocalPlayer && Time.time - armedHere < 0.7f) continue;
			}
			if (FromBody(c, ape.head, ape.SizeNow) <= near) return true;
		}
		foreach (GillaDummy d in GillaDummy.All)
		{
			if (d == null || !d.Alive || d.head == null) continue;
			if (FromBody(c, d.head, 1f) <= near) return true;
		}
		return false;
	}

	// How far c is from a body: a line from the head down 0.45 (times its size).
	private static float FromBody(Vector3 c, Transform head, float size)
	{
		Vector3 top = head.position;
		Vector3 bottom = head.position + Vector3.down * 0.45f * Mathf.Max(size, 0.5f);
		return DistanceToSegment(c, top, bottom);
	}

	private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
	{
		Vector3 ab = b - a;
		float length2 = ab.x * ab.x + ab.y * ab.y + ab.z * ab.z;
		float t = 0f;
		if (length2 > 1e-6f)
		{
			t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / length2);
		}
		return (p - (a + ab * t)).magnitude;
	}

	private void OnCollisionEnter(Collision hit)
	{
		if (Broken) return;
		if (item.Hand >= 0 || !item.Mine) return;
		Vector3 rel = hit.relativeVelocity;
		if (IsArmed)
		{
			// armed, it goes off on whatever it hits (but not on you as you throw it)
			KillCam cam = KillCam.Local;
			bool onMe = cam != null && hit.collider != null
				&& hit.collider.transform.IsChildOf(cam.transform.root) && ThrownByMeJustNow;
			if (!onMe)
			{
				Blow(Middle);
				return;
			}
		}
		float speed = rel.magnitude;
		if (speed < 1.2f) return;
		if (Time.time - lastClang <= 0.15f) return;
		lastClang = Time.time;
		ContactPoint contact = hit.GetContact(0);
		Sfx.Play(hitSounds, contact.point, Mathf.Clamp(speed * 0.125f, 0.25f, 1f), 0.9f, 1.1f);
	}

	// A blast at: your barrels near it (not held, within 2.8 m and not behind a wall) go off soon after.
	public static void ChainFrom(Vector3 at)
	{
		foreach (GillaPvpBarrel b in All)
		{
			if (b == null || b.Broken) continue;
			if (b.chainAt >= 0f) continue;
			if (b.item == null || !b.item.Mine) continue;
			if (b.item.Hand >= 0) continue;
			Vector3 m = b.Middle;
			float far = (m - at).magnitude;
			if (far < 0.05f || far > 2.8f) continue;
			if (GillaBlastThrough.Shielded(at, m, GillaBlast.Solid)) continue;
			b.chainAt = Time.time + far * 0.06f + UnityEngine.Random.Range(0.05f, 0.12f);
		}
	}

	private void Blow(Vector3 at)
	{
		if (broken) return;
		if (item.Hand >= 0) GillaHands.Drop(item);
		PlayerRef by = Live && Armed ? Thrower : PlayerRef.None;
		byte look = IsArmed ? armedLook : (byte)0;
		int hand = item.Hand;
		if ((uint)hand <= 1u)
		{
			InputDevice device = InputDevices.GetDeviceAtXRNode(hand != 0 ? XRNode.RightHand : XRNode.LeftHand);
			device.SendHapticImpulse(0u, 1f, 0.2f);
		}
		if (Live)
		{
			RPC_Blew(at, by, look);
		}
		else
		{
			BlewHere(at, by, look);
		}
		Gone();
	}

	// Gone without a blast (fell out of the map, or the fight's over).
	private void Clear()
	{
		if (broken) return;
		if (item.Hand >= 0) GillaHands.Drop(item);
		broken = true;
		Hide();
		Gone();
	}

	private void Gone()
	{
		item.Recycle();
		item.Body.isKinematic = true;
		Collider[] colliders = item.Colliders;
		for (int i = 0; i < colliders.Length; i++)
		{
			if (colliders[i] != null) colliders[i].enabled = false;
		}
	}

	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	private void RPC_Blew(Vector3 at, PlayerRef by, byte look, RpcInfo info = default(RpcInfo))
	{
		if (!info.IsInvokeLocal && !isActiveAndEnabled) return;
		if (!GillaPvpVote.InPvpRoom) return;
		if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return;
		BlewHere(at, by, look);
	}

	private void BlewHere(Vector3 at, PlayerRef by, byte look)
	{
		if (broken) return;
		broken = true;
		Hide();
		if (blast != null)
		{
			GillaBlast.GoPvp(blast, this, at, at, by, look);
		}
	}

	private void Hide()
	{
		if (renderers != null)
		{
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null) renderers[i].enabled = false;
			}
		}
		Collider[] colliders = item.Colliders;
		for (int i = 0; i < colliders.Length; i++)
		{
			if (colliders[i] != null) colliders[i].enabled = false;
		}
	}
}
