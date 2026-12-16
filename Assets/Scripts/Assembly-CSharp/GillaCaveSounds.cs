// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The deep mines' sounds by place: while your head is in one of Where's boxes, water drips now and then
// from the roof at the drip spots near you (Wet: into the water, a plink and a ring on it; Dry: onto
// rock, a tick), one within Reach at random about every Drip Every seconds; and every Rumble Every
// seconds or so the rock rumbles somewhere off in the dark. The spots and boxes are in the space of
// this object (the cave's own, as the rest of its layout). With no clips given it makes its own.
using System.Collections.Generic;
using UnityEngine;

public class GillaCaveSounds : MonoBehaviour
{
    [Tooltip("Drip spots over water (this object's space: the water's surface under the drip).")]
    public Vector3[] wet = new Vector3[0];
    [Tooltip("Drip spots over rock (this object's space: the rock under the drip).")]
    public Vector3[] dry = new Vector3[0];
    [Tooltip("Drips into water (one at random; none: made here).")]
    public AudioClip[] wetDrips = new AudioClip[0];
    [Tooltip("Drips onto rock (one at random; none: made here).")]
    public AudioClip[] dryDrips = new AudioClip[0];
    [Tooltip("The rock rumbling (one at random; none: made here).")]
    public AudioClip[] rumbles = new AudioClip[0];
    [Tooltip("Where they're heard (this object's space).")]
    public Bounds[] where = new Bounds[0];
    [Tooltip("About how often a drip (s), and a rumble (s).")]
    public float dripEvery = 1.5f;
    public float rumbleEvery = 70f;
    [Tooltip("How near a drip spot must be to drip (m).")]
    public float reach = 18f;
    [Range(0f, 1f)]
    public float dripVolume = 0.35f;
    [Range(0f, 1f)]
    public float rumbleVolume = 0.5f;

    private const float LookEvery = 0.5f;

    private Transform frame;
    private Transform head;
    private float nextDrip;
    private float nextRumble;
    private float lookAgain;
    // The drip spots within reach: wet ones as their index, dry ones as wet.Length + theirs.
    private readonly List<int> near = new List<int>();

    private static AudioClip[] madeWet;
    private static AudioClip[] madeDry;
    private static AudioClip[] madeRumbles;

    public int Drips { get; private set; }
    public int Rumbles { get; private set; }

    private void Awake()
    {
        frame = transform;
        float now = Time.time;
        nextDrip = now + Random.Range(0.5f, 2f);
        nextRumble = now + Mathf.Max(5f, rumbleEvery) * Random.Range(0.3f, 1f);
    }

    private void Update()
    {
        float now = Time.time;
        if (head == null)
        {
            if (now < lookAgain) return;
            lookAgain = now + 1f;
            Camera cam = Camera.main;
            if (cam == null) return;
            head = cam.transform;
        }
        Vector3 local = frame.InverseTransformPoint(head.position);
        if (!Inside(local))
        {
            // Not in the mines: nothing to hear, and none due the moment you're back.
            if (near.Count > 0) near.Clear();
            nextDrip = Mathf.Max(nextDrip, now + 0.5f);
            nextRumble = Mathf.Max(nextRumble, now + 5f);
            return;
        }
        if (now >= lookAgain)
        {
            lookAgain = now + LookEvery;
            Gather(local);
        }
        if (now >= nextDrip)
        {
            nextDrip = now + Mathf.Max(0.1f, dripEvery) * Random.Range(0.35f, 1.65f);
            if (near.Count > 0)
            {
                int k = near[Random.Range(0, near.Count)];
                bool isWet = k < wet.Length;
                Vector3 spot = isWet ? wet[k] : dry[k - wet.Length];
                Drip(frame.TransformPoint(spot), isWet);
            }
        }
        if (now >= nextRumble)
        {
            nextRumble = now + Mathf.Max(5f, rumbleEvery) * Random.Range(0.6f, 1.4f);
            Rumble(head.position);
        }
    }

    private bool Inside(Vector3 local)
    {
        if (where == null || where.Length == 0) return true;
        for (int i = 0; i < where.Length; i++)
        {
            if (where[i].Contains(local)) return true;
        }
        return false;
    }

    private void Gather(Vector3 local)
    {
        near.Clear();
        float r2 = reach * reach;
        if (wet != null)
        {
            for (int i = 0; i < wet.Length; i++)
            {
                if ((wet[i] - local).sqrMagnitude <= r2) near.Add(i);
            }
        }
        if (dry != null)
        {
            int w = wet != null ? wet.Length : 0;
            for (int i = 0; i < dry.Length; i++)
            {
                if ((dry[i] - local).sqrMagnitude <= r2) near.Add(w + i);
            }
        }
    }

    // A drip landing here: into the water (a plink, and a small ring on it) or onto rock (a tick).
    private void Drip(Vector3 here, bool isWet)
    {
        AudioClip[] clips = isWet ? (Has(wetDrips) ? wetDrips : MadeWet()) : (Has(dryDrips) ? dryDrips : MadeDry());
        Sfx.Play(clips, here, dripVolume, 0.85f, 1.2f);
        if (isWet) GillaWaterSim.Drop(here, 0.12f);
        Drips++;
    }

    // The rock rumbling somewhere off in the dark round you, a little under you.
    private void Rumble(Vector3 eyes)
    {
        Vector2 way = Random.insideUnitCircle.normalized;
        if (way.sqrMagnitude < 0.5f) way = Vector2.right;
        Vector3 at = eyes + new Vector3(way.x, 0f, way.y) * Random.Range(6f, 12f) + Vector3.down * Random.Range(1f, 4f);
        Sfx.Play(Has(rumbles) ? rumbles : MadeRumbles(), at, rumbleVolume, 0.8f, 1.1f);
        Rumbles++;
    }

    private static bool Has(AudioClip[] clips)
    {
        if (clips == null) return false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) return true;
        }
        return false;
    }

    // ---- sounds made here, when none are given ----------------------------------------------------
    private const int Rate = 22050;

    // A drop into still water: a short tone that slides up as the cavity it makes closes, and a tick.
    private static AudioClip[] MadeWet()
    {
        if (madeWet != null) return madeWet;
        madeWet = new AudioClip[3];
        float[] from = { 700f, 900f, 1150f };
        for (int c = 0; c < madeWet.Length; c++)
        {
            int n = (int)(Rate * 0.32f);
            float[] d = new float[n];
            System.Random rng = new System.Random(11 + c);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float f = from[c] * (1f + 1.4f * (1f - Mathf.Exp(-t * 28f)));
                phase += 2f * Mathf.PI * f / Rate;
                float tone = Mathf.Sin(phase) * Mathf.Exp(-t * 16f) * Mathf.Clamp01(t * 900f);
                float tick = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 600f) * 0.35f;
                d[i] = (tone * 0.8f + tick) * 0.9f;
            }
            madeWet[c] = Clip("CaveDripWet" + c, d);
        }
        return madeWet;
    }

    // A drop onto rock: a dull tick.
    private static AudioClip[] MadeDry()
    {
        if (madeDry != null) return madeDry;
        madeDry = new AudioClip[3];
        for (int c = 0; c < madeDry.Length; c++)
        {
            int n = (int)(Rate * 0.12f);
            float[] d = new float[n];
            System.Random rng = new System.Random(31 + c);
            float last = 0f;
            float body = 1800f + 500f * c;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float hp = noise - last;   // a crude high pass: the sharp edge of it
                last = noise;
                float knock = Mathf.Sin(2f * Mathf.PI * body * t) * Mathf.Exp(-t * 90f);
                d[i] = (hp * 0.45f * Mathf.Exp(-t * 260f) + knock * 0.5f) * 0.9f;
            }
            madeDry[c] = Clip("CaveDripDry" + c, d);
        }
        return madeDry;
    }

    // The rock settling: low rolling noise that swells and fades, with a crumble of small knocks in it.
    private static AudioClip[] MadeRumbles()
    {
        if (madeRumbles != null) return madeRumbles;
        madeRumbles = new AudioClip[2];
        for (int c = 0; c < madeRumbles.Length; c++)
        {
            float length = 3.5f + c;
            int n = (int)(Rate * length);
            float[] d = new float[n];
            System.Random rng = new System.Random(71 + c);
            float lp1 = 0f, lp2 = 0f, peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp1 += (noise - lp1) * 0.012f;   // about 40 Hz
                lp2 += (lp1 - lp2) * 0.02f;
                float env = Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01((length - t) / (length * 0.6f));
                float swell = 0.7f + 0.3f * Mathf.Sin(t * 2.3f + c);
                float v = lp2 * env * swell;
                if (rng.NextDouble() < 0.0006 * env) v += ((float)rng.NextDouble() - 0.5f) * 0.25f;
                d[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            float k = 0.9f / peak;
            for (int i = 0; i < n; i++) d[i] *= k;
            madeRumbles[c] = Clip("CaveRumble" + c, d);
        }
        return madeRumbles;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetMade()
    {
        madeWet = null;
        madeDry = null;
        madeRumbles = null;
    }

    private static AudioClip Clip(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
