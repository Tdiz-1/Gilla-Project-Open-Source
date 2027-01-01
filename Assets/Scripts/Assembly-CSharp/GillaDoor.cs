// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaDoor : MonoBehaviour
{
    public const int PunchesToBreak = 3;
    private const int RoundStep = 65536;
    private static int modeRound = -1;
    private static int roundSeenAt = -1;
    private static bool modeHeard;
    private static readonly float[] KnockIn = new float[] { 0f, 0.025f, 0.06f };
    private static readonly float[] KnockOver = new float[] { 0f, 1.2f, 3f };
    private const float ShakeFor = 0.35f;
    private Quaternion shutTurn = Quaternion.identity;
    private int punches;
    private Vector3 knockWay;
    private float shakeFrom = -1f;
    private Collider slabBox;
    private int heldBy = -1;
    private bool heldRight;
    private Vector3 heldPos;
    private Quaternion heldRot = Quaternion.identity;
    private bool toldAtRest = true;
    private float stillSince;
    private Vector3 stillAt;
    private Quaternion stillTurned;
    [Tooltip("This door's bit in the doors' states (NetworkApe's Doors): each door in the map its own, from 0 to 15 (the top half says which were pried).")]
    public int index;
    [Tooltip("What slides: the door itself, with its collider.")]
    public Transform panel;
    [Tooltip("The locked room's: it opens for the keycard (GillaKeycardReader). No monster forces it or tries.")]
    public bool keycardOnly;
    [Tooltip("How far it slides up to open, metres.")]
    public float rise = 2.25f;
    [Tooltip("How long it takes to open or shut, seconds.")]
    public float seconds = 1.3f;
    [Tooltip("Played from the door as it starts to move (one of them).")]
    public AudioClip[] moveSounds;
    [Tooltip("Played as it lands shut or comes to a stop open (one of them).")]
    public AudioClip[] stopSounds;
    [Tooltip("Played from its foot as a monster pries it open, timed to its pried way up, slam included (one of them).")]
    public AudioClip[] prySounds;
    [Tooltip("Played as a monster blows it off its frame (one of them).")]
    public AudioClip[] blowSounds;
    [Tooltip("Blown off its frame, it's back (a new one sliding down into the frame) after this long (s).")]
    public float blownResetSeconds = 15f;
    [Tooltip("A monster forcing it: yellow sparks a second while it strains, however slowly it's going.")]
    public float prySparksPerSecond = 45f;
    [Tooltip("A monster forcing it: more yellow sparks a second for each m/s it jerks up or slips back.")]
    public float prySparksPerSpeed = 160f;
    [Tooltip("BE THE MONSTER's map's (GillaSetup.ModeDoors): its own states, open as each hunt starts; a monster player's fists knock it off its frame (PunchesToBreak), and it stays off till the next hunt, for the monster to pick up. No monster of the map's own forces it.")]
    public bool modeMap;
    [Tooltip("BE THE MONSTER's map's: played as a monster player's fist lands on it (one of them).")]
    public AudioClip[] punchSounds;
    [Tooltip("Made standing open, its slab up by rise (BE THE MONSTER's map's, GillaSetup.ModeDoors: open's how they start). Where it comes down to is under where it's been put.")]
    public bool madeOpen;
    private static readonly List<GillaDoor> doors = new List<GillaDoor>();
    private const int PriedShift = 16;
    private const int BlownShift = 24;
    private static readonly float[] PryT;
    private static readonly float[] PryH;
    private Vector3 shut;
    private float open;
    private bool moving;
    private bool prying;
    private float tall = 2.7f;
    private float seam = 1.24f;
    private float top = 2.5f;
    private ParticleSystem prySparks;
    private bool blownShown;
    private float blownAt;
    private Vector3 blowAway;
    private GameObject flying;
    private float pryDue;
    private static Material sparkMaterial;
    private Renderer[] slabRenderers;
    private Collider[] slabColliders;

    public static int ModeShut { get; private set; }
    public static int ModeBroken { get; private set; }
    public static int ModeVersion { get; private set; }
    public static int ModeBy { get; private set; } = -1;

    public Collider SlabBox
    {
        get
        {
            if (slabBox != null)
                return slabBox;
            Collider c = null;
            if (panel != null)
                c = panel.GetComponentInChildren<Collider>();
            slabBox = c;
            return c;
        }
    }

    public Transform Loose
    {
        get
        {
            if (modeMap && Blown && flying != null)
                return flying.transform;
            return null;
        }
    }

    public Collider LooseBox
    {
        get
        {
            if (Loose != null)
                return flying.GetComponent<Collider>();
            return null;
        }
    }

    public bool HeldNow { get { return heldBy >= 0; } }

    public static int Mask { get; private set; }
    public static int Version { get; private set; }
    public static int By { get; private set; } = -1;

    public static IReadOnlyList<GillaDoor> All { get { return doors; } }

    public static float PrySeconds { get { return PryT[PryT.Length - 1]; } }

    public bool IsOpen
    {
        get
        {
            if (!modeMap)
                return ((Mask >> index) & 1) != 0;
            return ((ModeShut >> index) & 1) == 0;
        }
    }

    private bool Pried
    {
        get
        {
            if (!modeMap)
                return ((Mask >> (index + PriedShift)) & 1) != 0;
            return false;
        }
    }

    public bool Blown
    {
        get
        {
            if (!modeMap)
            {
                if (index > 7)
                    return false;
                return ((Mask >> (index + BlownShift)) & 1) != 0;
            }
            return ((ModeBroken >> index) & 1) != 0;
        }
    }

    public bool IsMoving { get { return open != (IsOpen ? 1f : 0f); } }

    // Blown off, on its way, or standing open with a monster in its doorway.
    public bool Busy
    {
        get
        {
            if (Blown)
                return true;
            if (open != (IsOpen ? 1f : 0f))
                return true;
            if (!IsOpen)
                return false;
            return MonsterInDoorway();
        }
    }

    public float Gap { get { return rise * Height(); } }

    public Vector3 Foot
    {
        get
        {
            if (panel.parent != null)
                return panel.parent.TransformPoint(shut);
            return shut;
        }
    }

    public Vector3 Through { get; private set; } = Vector3.forward;
    public float Width { get; private set; } = 2.8f;
    public float Thickness { get; private set; } = 0.3f;

private IEnumerator Unignore(Collider box, Collider[] frame, float after)
    {
        yield return new WaitForSeconds(after);
        if (box == null)
            yield break;
        for (int i = 0; i < frame.Length; i++)
        {
            Collider c = frame[i];
            if (c != null && c != box)
                Physics.IgnoreCollision(box, c, false);
        }
    }

    private void Awake()
    {

        Vector3 local = panel.localPosition;
        Vector3 up = madeOpen ? Vector3.up * rise : Vector3.zero;
        shut = local - up;
        shutTurn = panel.localRotation;
        Vector3 fwd = panel.forward;
        Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
        if (flat.sqrMagnitude > 0.0001f)
            Through = flat.normalized;
        Collider[] cols = panel.GetComponentsInChildren<Collider>();
        if (cols.Length == 0)
            return;
        Bounds b = cols[0].bounds;
        for (int i = 0; i < cols.Length; i++)
            b.Encapsulate(cols[i].bounds);
        Vector3 size = b.size;
        Vector3 through = Through;
        Vector3 side = Vector3.Cross(Vector3.up, through);
        tall = size.y;
        Width = Mathf.Abs(size.x * side.x) + Mathf.Abs(size.z * side.z);
        Thickness = Mathf.Abs(size.x * through.x) + Mathf.Abs(size.z * through.z);
        top = size.y - 0.2f;
        Vector3 foot = Foot;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        float best = float.MaxValue;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r.transform.IsChildOf(panel))
                continue;
            if (r.name.StartsWith("Guide"))
            {
                Bounds rb = r.bounds;
                float d = Mathf.Abs(Vector3.Dot(rb.center - foot, side))
                          - (Mathf.Abs(side.x * rb.extents.x) + Mathf.Abs(side.z * rb.extents.z));
                if (d > 0.2f && d <= best)
                    best = d;
            }
            else if (r.name == "Track")
            {
                float t = top;
                Bounds rb = r.bounds;
                float m = rb.min.y - foot.y;
                if (m <= t)
                    t = m;
                top = t;
            }
        }
        if (best >= float.MaxValue)
            best = Width * 0.5f - 0.16f;
        seam = best;
    }

    private void OnEnable()
    {

        doors.Add(this);
        if (modeMap)
            Snap();
    }

    private void OnDisable()
    {
        doors.Remove(this);
    }

    // The button's: shut it if it's open, open it if it's shut (no longer pried). Not while it's busy.
    public void Press()
    {
        if (Busy)
            return;
        if (modeMap)
        {
            ModeShut = (1 << index) ^ ModeShut;
            ModeChanged();
            return;
        }
        Mask = (1 << index) ^ Mask;
        Mask = Mask & ~(1 << ((index & 31) ^ PriedShift));
        Changed();
    }

    public bool Pry()
    {
        if (!keycardOnly && !modeMap && !IsOpen)
        {
            if (open == (IsOpen ? 1f : 0f))
            {
                Mask = (1 << index) | (1 << ((index & 31) ^ PriedShift)) | Mask;
                Changed();
                return true;
            }
        }
        return false;
    }
}
