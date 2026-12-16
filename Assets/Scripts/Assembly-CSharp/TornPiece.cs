// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public partial class TornPiece : MonoBehaviour
{
	public AudioClip[] dropSounds;
	[Tooltip("Seconds till it's gone.")]
	public float life = float.PositiveInfinity;
	[Tooltip("Impact speed (m/s) for a full-volume thud.")]
	public float hardHitSpeed = 4f;
	[Tooltip("Slower than this (m/s) is a roll, not a landing - no sound.")]
	public float minSpeed = 0.7f;
	[HideInInspector]
	public TornPiece thudsOn;
	private int thuds;
	private float cool;
	private Dictionary<Material, Material> own;
	// When it came out (the gore budget's oldest go first), and what says it's in someone's hand.
	[NonSerialized] internal float cameAt;
	private GillaPieceId idOn;
	private TornArm armOn;
	private bool looked;

	// Its own copies of the materials (destroyed with it), so it never draws with ones the body it came off
	// destroys as it goes. A slot with no material, or one whose shader isn't in the build (stripped on Quest),
	// draws the plain particle material (GillaParticleMaterial) instead of pink.
	public Material[] Own(Material[] mats)
	{
		if (mats == null)
		{
			return new Material[0];
		}
		if (own == null)
		{
			own = new Dictionary<Material, Material>();
		}
		Material[] result = new Material[mats.Length];
		for (int i = 0; i < mats.Length; i++)
		{
			Material source = GillaParticleMaterial.Or(mats[i]);
			if (source == null)
			{
				continue;
			}
			Material copy;
			if (!own.TryGetValue(source, out copy) || copy == null)
			{
				copy = new Material(source);
				own[source] = copy;
			}
			result[i] = copy;
		}
		return result;
	}

	public void Again()
	{
		thuds = 0;
	}

	// Held in someone's hand now (a sliced piece, a torn arm): it doesn't time out of a hand.
	internal bool HeldNow
	{
		get
		{
			if (!looked)
			{
				looked = true;
				idOn = GetComponent<GillaPieceId>();
				armOn = GetComponent<TornArm>();
			}
			if (idOn == null)
			{
				idOn = GetComponent<GillaPieceId>();   // named later (a saw or a fist touched it)
			}
			return (idOn != null && idOn.Held) || (armOn != null && armOn.InHand);
		}
	}

	private void OnDestroy()
	{
		if (own != null)
		{
			foreach (Material m in own.Values)
			{
				if (m != null)
				{
					Destroy(m);
				}
			}
		}
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		cool -= dt;
		// the gore budget's lifetime: no loose piece lies about longer than this (GillaGoreBudget)
		float most = GillaGoreBudget.LifeOf(this);
		if (life > most)
		{
			life = most;
		}
		life -= dt;
		if (bledFrom > 0f && nextDrip <= Time.time)
		{
			Drip();
		}
		if (life > 0f)
		{
			return;
		}
		if (HeldNow)
		{
			// not taken out of someone's hand: it goes once it's let go of
			life = 1f;
			return;
		}
		Destroy(gameObject);
	}

	private void OnCollisionEnter(Collision c)
	{
		TornPiece piece = this;
		while (piece.thudsOn != null)
		{
			piece = piece.thudsOn;
		}
		Vector3 v = c.relativeVelocity;
		float speed = v.magnitude;
		if (piece.thuds < 3 && piece.cool <= 0f && speed >= piece.minSpeed && c.contactCount != 0)
		{
			float strength = Math.Clamp(speed / piece.hardHitSpeed, 0f, 1f);
			float scale = piece.thuds != 0 ? 0.5f : 1f;
			ContactPoint contact = c.GetContact(0);
			float volume = Mathf.Max(0.25f, strength * scale);
			Sfx.Play(piece.dropSounds, contact.point, volume, 0.9f, 1.1f);
			piece.thuds++;
			piece.cool = 0.15f;
		}
	}
}
