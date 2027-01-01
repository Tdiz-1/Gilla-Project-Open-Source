// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build.
using System;
using System.Collections.Generic;
using UnityEngine;

public class CosmeticSkin : MonoBehaviour
{
	[Tooltip("The body's look: replaces the ape's fur material on every piece of the body.")]
	public Material body;
	[Tooltip("Takes the wearer's fur colour (its _FurColor) where its texture's alpha says: the Dragon's scales.")]
	public bool furTint;
	[Tooltip("The eyes' look (none: the ape's own, or the eye cosmetic).")]
	public Material eyes;
	[Tooltip("What sprays out of a torn part instead of blood (none: blood).")]
	public Material blood;
	[Tooltip("Only the body pieces whose names have one of these in them (Torso, Arm, Head); none: every piece.")]
	public string[] pieces = new string[0];
	[Tooltip("A suit worn over the body, as Lethal Ape Redux's VIP suit: a mesh over each body piece it covers (made from that piece: the same bones), drawn on it in Suit Material. The fur under it stays as it is.")]
	public Mesh[] suitMeshes = new Mesh[0];
	[Tooltip("Which body piece each suit mesh goes over (its renderer's name: Gilla_Torso, Gilla_ArmL...).")]
	public string[] suitPieces = new string[0];
	public Material suitMaterial;
	[Tooltip("Worn with the suit over the torso piece, bent with it on its bones (its weights the suit's own where it lies): the VIP's jacket front, its first part in Suit Material (the lapels), its second in Suit Cloth (the shirt, its collar, the buttons, the pocket square). Not on your first-person body (your eyes are inside the suit's neck), nor on a body left behind.")]
	public Mesh suitTrim;
	public Material suitCloth;
	public Mesh suitHead;
	public Vector3 hatRise;
	[Tooltip("Cosmetics (their names) this one hides while it's worn.")]
	public string[] hides = new string[0];

	// Each renderer's answer, so names aren't searched every frame (in play only; cleared past 2048).
	[NonSerialized]
	private readonly Dictionary<Renderer, bool> covered = new Dictionary<Renderer, bool>();
	public static readonly int FurColor = Shader.PropertyToID("_FurColor");

	public bool Hides(string cosmetic)
	{
		if (hides == null || string.IsNullOrEmpty(cosmetic))
		{
			return false;
		}
		return Array.IndexOf(hides, cosmetic) >= 0;
	}

	public bool Covers(Renderer r)
	{
		if (pieces == null || pieces.Length == 0)
		{
			return true;
		}
		if (r == null)
		{
			return false;
		}
		bool playing = Application.isPlaying;
		bool known;
		if (playing && covered.TryGetValue(r, out known))
		{
			return known;
		}
		string name = r.name;
		bool result = false;
		for (int i = 0; i < pieces.Length; i++)
		{
			string piece = pieces[i];
			if (!string.IsNullOrEmpty(piece) && name.Contains(piece))
			{
				result = true;
				break;
			}
		}
		if (playing)
		{
			if (covered.Count > 2048)
			{
				covered.Clear();
			}
			covered[r] = result;
		}
		return result;
	}
}
