// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaItem state (rebuilt from its metadata: no method bodies survived):
// floating, laid down, parked (worn on a body), passing through things while held, staff-only, worn,
// how loud its knocks are, how it sits in the hand (sent to everyone by GillaItemNet so it's glued to
// the holder's hand on their screens), and going into a stash (GillaStash) and back out.
using System.Collections.Generic;
using UnityEngine;

public partial class GillaItem
{
	// The mouse hand (GillaHands' third, on a PC): held this far in front of the eyes (as GillaHands.Point).
	internal static readonly Vector3 MouseHandFromEyes = new Vector3(0.1f, -0.12f, 0.45f);

	private bool passes;
	private List<Renderer> hidden;
	private bool gravityWas = true;
	private bool floatsShown;
	private bool laidShown;
	private bool stashedHere;
	private float knockedAt = -10f;
	private bool caveFrozen;
	private float caveAskAt;

	// It floats: gravity doesn't take it (the black hole's, a prop's in the sandbox...).
	public bool Floats { get; set; }
	// Laid where it lies (a spot of GillaItemDirector's, a stash's tray): it's put to rest there till
	// something takes it.
	public bool Laid { get; set; }
	// Parked on a body (worn): nothing of the world moves it, and it moves nothing.
	public bool Parked { get; private set; }
	// Held, it passes through things: it's no hand of yours to climb with, and it doesn't knock.
	public bool Passes
	{
		get { return passes; }
		set { passes = value; }
	}
	// Only staff (the owner's account: ModMenuAccess) may take it.
	public bool StaffOnly { get; set; }
	// Worn on someone (the backpack on your back): parked there, never lost, never tidied away.
	public bool Worn { get; set; }
	// Redux: it's never Lost however deep it's carried (below where it came into the world), so
	// nothing tidies it away for that (the LIV camera, carried down a mine). keeps still decides the rest.
	public bool KeepsWhenDeep { get; set; }
	// Its knocks' loudness, times what they'd be (0: it makes none).
	public float KnockLoudness { get; set; } = 1f;
	// How it sits in the hand holding it (from the hand: GillaHands.Point and the hand's turn).
	public Vector3 InHandAt { get; set; }
	public Quaternion InHandTurn { get; set; } = Quaternion.identity;

	// It's just knocked on something (its knock's still sounding).
	public bool JustKnocked
	{
		get { return Time.time - knockedAt < 0.12f; }
	}

	// The last to hold it was you (or it's only here).
	public bool HeldLastByMe
	{
		get
		{
			if (Net == null || !Net.Live)
			{
				return true;
			}
			return Net.HeldLastByMe;
		}
	}

	// It's gone into a stash (here, or anywhere in the room).
	public bool InAStash
	{
		get
		{
			if (stashedHere)
			{
				return true;
			}
			if (Net != null && Net.Live)
			{
				return Net.InAStash;
			}
			return false;
		}
	}

	// Once a frame, before the rest of Update: floating, laying down, parking as it's worn.
	private void Settle()
	{
		if (Body == null)
		{
			return;
		}
		if (floatsShown != Floats)
		{
			floatsShown = Floats;
			Body.useGravity = Floats ? false : gravityWas;
			if (Floats && !Body.isKinematic)
			{
				Body.linearVelocity *= 0.25f;
			}
		}
		if (Worn != Parked)
		{
			Park(Worn);
		}
		if (Worn)
		{
			stirred = Time.time;
		}
		if (Laid && !laidShown && Hand < 0)
		{
			Lay();
		}
		laidShown = Laid;
		Cave();
	}

	// Lying in the cave under the dig site (GillaCaveSwitch): where it's switched off here there's
	// nothing to lie on, so a thing of yours there is held still till it's back (it doesn't fall
	// through); and a thing someone else has down there, who can't see it, is taken over here.
	private void Cave()
	{
		bool lying = Hand < 0 && !Gone && !Swallowed && !Parked && !InAStash;
		bool frozen = lying && Mine && GillaCaveSwitch.Unsolid(transform.position);
		if (frozen != caveFrozen)
		{
			caveFrozen = frozen;
			if (frozen)
			{
				if (!Body.isKinematic)
				{
					Body.linearVelocity = Vector3.zero;
					Body.angularVelocity = Vector3.zero;
				}
				Body.isKinematic = true;
			}
			else if (lying && Mine && !Pinned && !throwWaits)
			{
				Body.isKinematic = false;
				Body.WakeUp();
			}
			stirred = Time.time;
		}
		if (!lying || Mine || Net == null || !Net.Live || Time.unscaledTime < caveAskAt)
		{
			return;
		}
		caveAskAt = Time.unscaledTime + 1f;
		if (GillaCaveSwitch.TakesOver(transform.position, Net.Object.StateAuthority))
		{
			Net.TakeOver();
		}
	}

	// Parks it (worn on a body: still, out of the world's way, its colliders off) or lets it go again.
	private void Park(bool on)
	{
		Parked = on;
		if (on)
		{
			if (Hand >= 0)
			{
				GillaHands.Drop(this);
			}
			throwWaits = false;
			Body.isKinematic = true;
			Body.interpolation = RigidbodyInterpolation.None;
			for (int i = 0; i < Colliders.Length; i++)
			{
				if (Colliders[i] != null)
				{
					Colliders[i].enabled = false;
				}
			}
			return;
		}
		bool showing = !Gone && !Swallowed && !InAStash;
		for (int i = 0; i < Colliders.Length; i++)
		{
			if (Colliders[i] != null)
			{
				Colliders[i].enabled = showing && Hand < 0;
			}
		}
		if (showing && Hand < 0 && Mine && !Pinned)
		{
			Body.isKinematic = false;
			Body.interpolation = RigidbodyInterpolation.Interpolate;
			Body.WakeUp();
		}
		bornY = transform.position.y;
		stirred = Time.time;
	}

	// Laid down where it is: put to rest, so it lies there till it's taken (or knocked about).
	private void Lay()
	{
		laidShown = true;
		bornY = transform.position.y;
		stirred = Time.time;
		if (!Mine || Body.isKinematic)
		{
			return;
		}
		Body.linearVelocity = Vector3.zero;
		Body.angularVelocity = Vector3.zero;
		Body.Sleep();
	}

	// Out of sight and out of the world: its renderers (those showing) and colliders off, its body still.
	private void Hide()
	{
		if (hidden == null)
		{
			hidden = new List<Renderer>();
		}
		for (int i = 0; i < renderers.Length; i++)
		{
			Renderer r = renderers[i];
			if (r != null && r.enabled)
			{
				r.enabled = false;
				if (!hidden.Contains(r))
				{
					hidden.Add(r);
				}
			}
		}
		for (int i = 0; i < Colliders.Length; i++)
		{
			if (Colliders[i] != null)
			{
				Colliders[i].enabled = false;
			}
		}
		throwWaits = false;
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
	}

	// It's gone into a stash (GillaStash): out of your hand and out of sight; the room's told (it's
	// eaten as a stash's, paid to you: GillaItemNet.StashedFor).
	public void Stashed()
	{
		if (stashedHere)
		{
			return;
		}
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		stashedHere = true;
		Hide();
		// the room's told (unless it has it as a stash's already: the stash swallowed it going in)
		if (Net != null && Net.Live && Mine && !Net.InAStash)
		{
			Net.Swallowed(GillaItemNet.InStash);
		}
	}

	// Back out of a stash it didn't stay in (it was turned away): seen, and in the world again.
	public void Unstashed()
	{
		if (!stashedHere && !InAStash)
		{
			return;
		}
		if (Net != null && Net.Live && Mine)
		{
			Net.Unstash();
		}
		stashedHere = false;
		Swallowed = false;
		Gone = false;
		if (hidden != null)
		{
			for (int i = 0; i < hidden.Count; i++)
			{
				if (hidden[i] != null)
				{
					hidden[i].enabled = true;
				}
			}
			hidden.Clear();
		}
		for (int i = 0; i < Colliders.Length; i++)
		{
			if (Colliders[i] != null)
			{
				Colliders[i].enabled = Hand < 0 && !Parked;
			}
		}
		if (Mine && Hand < 0 && !Parked && !Pinned)
		{
			Body.isKinematic = false;
			Body.interpolation = RigidbodyInterpolation.Interpolate;
			Body.WakeUp();
		}
		bornY = transform.position.y;
		stirred = Time.time;
		Hush(0.4f);
	}

	// It's gone here (into a backpack, ...): out of sight and out of the world, and out of the room
	// soon after (GillaItemNet sees it Gone and despawns it).
	public void GoneHere()
	{
		if (Gone)
		{
			return;
		}
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		Swallowed = false;
		Gone = true;
		Hide();
	}

	// No knocks for a moment (it's just been put down somewhere it would clatter).
	public void Hush(float seconds)
	{
		if (knockCool < seconds)
		{
			knockCool = seconds;
		}
	}

	// It's been put somewhere new (spawned and thrown out here: GillaItemNet.ThrownHere): where it's
	// lost from (30 m under) is from here.
	public void BornHere()
	{
		bornY = transform.position.y;
		stirred = Time.time;
	}

	// GillaHands: only staff take a StaffOnly thing.
	internal static bool StaffHere
	{
		get { return ModMenuAccess.IsOwner; }
	}
}
