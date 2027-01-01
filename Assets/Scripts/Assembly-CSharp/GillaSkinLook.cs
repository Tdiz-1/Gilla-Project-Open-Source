// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (the build has only the fields and a constructor that sets emissionColor to black).
// GillaSkinLook: what one monster skin looks like (Resources/gillaskins/<skin id>, one per GillaSkinCatalog
// entry). GillaMonsterSkins.Apply puts it on a monster: its body's material (the one carrying the body's own
// texture, never the eyes) is drawn with a copy whose albedo is this one's, glowing with the emission map
// and colour when it has them; a Legendary's extra pieces (`parts`: a skinned mesh on the monster's own rig,
// Crush_Executioner_Parts, Grinner_BoneKing_Parts...) are put on its bones.
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Monster Skin Look")]
public class GillaSkinLook : ScriptableObject
{
	[Tooltip("Replaces the monster body's texture (its _BaseMap / _MainTex), laid out on the same UVs.")]
	public Texture2D albedo;

	[Tooltip("Where it glows (none: all over, when Emission Colour isn't black).")]
	public Texture2D emission;

	[Tooltip("How bright and what colour it glows (black: it doesn't).")]
	[ColorUsage(false, true)]
	public Color emissionColor = new Color(0f, 0f, 0f, 0f);

	[Tooltip("Extra pieces worn with it (a Legendary's): a prefab holding a SkinnedMeshRenderer made on the monster's own rig (its bones found by name).")]
	public GameObject parts;

	// RECOVERY: kept for project callers (not in build) - GillaMonsterSkins reads it.
	public bool Glows
	{
		get { return emissionColor.maxColorComponent > 0.001f; }
	}
}
