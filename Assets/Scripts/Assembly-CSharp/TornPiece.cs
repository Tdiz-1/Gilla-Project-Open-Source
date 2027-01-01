// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Rebuilt from the decompiled build (round 3): every method body follows the build's code.
// A piece that came off (a torn part, a sawn piece): its own copies of the materials, a thud when it
// lands, gone when its life runs out; it drips a while from where it came off (TornPiece.Bleed.cs).
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public partial class TornPiece : MonoBehaviour
{
	public AudioClip[] dropSounds;
	[Tooltip("Seconds till it's gone.")]
	public float life = float.PositiveInfinity;
	// RECOVERY: compile-only shims for the banned GillaGoreBudget file until it's deleted (wave 4 cleanup);
	// not in the build, nothing else reads them. Delete them together with that file.
	[System.NonSerialized] internal float cameAt;
	internal bool HeldNow => false;

	[Tooltip("Impact speed (m/s) for a full-volume thud.")]
	public float hardHitSpeed = 4f;
	[Tooltip("Slower than this (m/s) is a roll, not a landing - no sound.")]
	public float minSpeed = 0.7f;
	[HideInInspector]
	public TornPiece thudsOn;
	private int thuds;
	private float cool;
	private Dictionary<Material, Material> own;

	// The pieces that own material copies, and the left-half furs made for them (LeftFur).
	private static readonly List<TornPiece> dressed = new List<TornPiece>();
	private static readonly List<Texture2D> left = new List<Texture2D>();
	private static readonly int Map = Shader.PropertyToID("_BaseMap");

	// Its own copies of the materials (destroyed with it), so it never draws with ones the body it came off
	// destroys as it goes.
	public Material[] Own(Material[] mats)
	{
		if (own == null)
		{
			own = new Dictionary<Material, Material>();
			dressed.Add(this);
		}
		if (mats == null)
		{
			return Array.Empty<Material>();
		}
		Material[] result = new Material[mats.Length];
		for (int i = 0; i < mats.Length; i++)
		{
			Material m = mats[i];
			if (m == null)
			{
				continue;
			}
			if (!own.TryGetValue(m, out Material copy))
			{
				copy = new Material(m);
				own[m] = copy;
			}
			result[i] = copy;
		}
		return result;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Fresh()
	{
		dressed.Clear();
		left.Clear();
	}

	// Every piece drawing this fur gets its left half instead (made once by GillaCorpse.HalfFur).
	public static bool LeftFur(Texture2D fur)
	{
		dressed.RemoveAll(t => t == null);
		Texture2D half = null;
		bool any = false;
		for (int i = 0; i < dressed.Count; i++)
		{
			TornPiece t = dressed[i];
			if (t.own == null)
			{
				continue;
			}
			foreach (Material m in t.own.Values)
			{
				if (m == null || !m.HasProperty(Map) || m.GetTexture(Map) != fur)
				{
					continue;
				}
				if (half == null)
				{
					half = GillaCorpse.HalfFur(fur, "_Left");
					if (half != null)
					{
						left.Add(half);
					}
				}
				if (half != null)
				{
					m.SetTexture(Map, half);
					any = true;
				}
			}
		}
		// RECOVERY: unsure — the build returns a bool; taken as "any material was changed".
		return any;
	}

	private bool In(Texture2D fur)
	{
		if (own == null)
		{
			return false;
		}
		foreach (Material m in own.Values)
		{
			if (m != null && m.HasProperty(Map) && m.GetTexture(Map) == fur)
			{
				return true;
			}
		}
		return false;
	}

	public void Again()
	{
		thuds = 0;
	}

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void OnDestroy()
	{
		dressed.Remove(this);
		for (int i = left.Count - 1; i >= 0; i--)
		{
			Texture2D tex = left[i];
			if (tex != null && dressed.Exists(t => t != null && t.In(tex)))
			{
				continue;
			}
			if (tex != null)
			{
				Destroy(tex);
			}
			left.RemoveAt(i);
		}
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
		life -= dt;
		if (life <= 0f)
		{
			Destroy(gameObject);
			return;
		}
		if (bledFrom >= 0f && Time.time >= nextDrip)
		{
			Drip();
		}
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
