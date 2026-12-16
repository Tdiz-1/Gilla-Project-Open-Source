// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using UnityEngine;

public class GillaGoreAssets : ScriptableObject
{
    [Serializable]
    public class Piece
    {
        [Tooltip("The bone it goes on.")]
        public string bone;
        public GoreSection section;
        public Mesh mesh;
        public Material material;
        [Tooltip("How much of a wound's radius it's gone from, in the middle of it. Past that, it's left standing in the hole.")]
        public float gone;
    }

    [Tooltip("Gilla/ApeWounded, with its flesh and noise photos: a wounded body's fur is a copy of this.")]
    public Material wound;
    [Tooltip("Gilla/GoreInside, its bone photo: what the bones are drawn with, on each wounded body a copy of it.")]
    public Material bone;
    public Piece[] pieces;
    [Tooltip("The bits that fly out of a punch.")]
    public Mesh chunk;
    public Material chunkMaterial;
    [Tooltip("The chips of bone that fly out with them.")]
    public Material chipMaterial;
    [Tooltip("Gilla/GoreCrater, the flesh photo: a wound's walls.")]
    public Material lump;
    [Tooltip("Gilla/GoreSpray: the droplets of a punch's blood.")]
    public Material spray;
    [Tooltip("Gilla/GoreStrand: the strands still joining what's come apart (GillaStrands).")]
    public Material strand;
    [Tooltip("Gilla/BloodSplat: blood on the floors and walls (GillaSplatter).")]
    public Material splat;
    [Tooltip("Gilla/BloodSplat, lit by its own probes: blood on someone's fur (GillaBloodied).")]
    public Material stain;
    [Tooltip("The sound of a punch landing, one at random (Tools/gilla_punch_sounds.py).")]
    public AudioClip[] punchSounds;

    // The later build's bite, chew and rip sounds. This project's gore asset (Resources/GillaGore) has
    // only the punch sounds in its layout, so these aren't serialized: set from code if ever, else
    // they're the punch sounds (a wet crunch either way).
    [NonSerialized] private AudioClip[] ownBite;
    [NonSerialized] private AudioClip[] ownChew;
    [NonSerialized] private AudioClip[] ownRip;

    public AudioClip[] biteSounds
    {
        get { return ownBite != null && ownBite.Length > 0 ? ownBite : punchSounds; }
        set { ownBite = value; }
    }

    public AudioClip[] chewSounds
    {
        get { return ownChew != null && ownChew.Length > 0 ? ownChew : punchSounds; }
        set { ownChew = value; }
    }

    public AudioClip[] ripSounds
    {
        get { return ownRip != null && ownRip.Length > 0 ? ownRip : punchSounds; }
        set { ownRip = value; }
    }
}
