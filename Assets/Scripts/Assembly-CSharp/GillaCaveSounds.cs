// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaCaveSounds, Drip's end read from the raw ARM64).
// The deep mines' sounds: while your head is in one of Where's boxes, water drips now and then at a drip spot
// within Reach of you (wet spots play the wet drips, dry spots the dry ones), and every so often the rock
// rumbles somewhere 25 m off. The spots and boxes are in the space of this object's parent (the cave's).
// With no clips given it stays quiet (the build makes no sounds of its own).
using System.Collections.Generic;
using UnityEngine;

public class GillaCaveSounds : MonoBehaviour
{
    [Tooltip("Drip spots over water (the parent's space).")]
    public Vector3[] wet = new Vector3[0];
    [Tooltip("Drip spots over rock (the parent's space).")]
    public Vector3[] dry = new Vector3[0];
    [Tooltip("Drips into water (one at random).")]
    public AudioClip[] wetDrips = new AudioClip[0];
    [Tooltip("Drips onto rock (one at random).")]
    public AudioClip[] dryDrips = new AudioClip[0];
    [Tooltip("The rock rumbling (one at random).")]
    public AudioClip[] rumbles = new AudioClip[0];
    [Tooltip("Where they're heard (the parent's space).")]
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

    private Transform frame;
    private Transform head;
    private float nextDrip;
    private float nextRumble;
    private float lookAgain;
    // The drip spots within reach: wet ones as their index, dry ones as wet.Length + theirs.
    private readonly List<int> near = new List<int>();

    public int Drips { get; private set; }
    public int Rumbles { get; private set; }

    private void Awake()
    {
        frame = transform.parent != null ? transform.parent : transform;
        nextDrip = Time.time + Random.Range(1f, 3f);
        nextRumble = Time.time + Random.Range(0.4f, 1f) * rumbleEvery;
    }

    private void Update()
    {
        if (head == null)
        {
            if (Time.unscaledTime < lookAgain)
            {
                return;
            }
            lookAgain = Time.unscaledTime + 1f;
            Camera cam = Camera.main;
            if (cam != null)
            {
                head = cam.transform;
            }
            if (head == null)
            {
                return;
            }
        }
        if (Time.time < nextDrip && Time.time < nextRumble)
        {
            return;
        }
        Vector3 local = frame.InverseTransformPoint(head.position);
        bool inside = false;
        for (int i = 0; !inside && i < where.Length; i++)
        {
            inside = where[i].Contains(local);
        }
        if (Time.time >= nextDrip)
        {
            nextDrip = Time.time + Random.Range(0.5f, 1.6f) * dripEvery;
            if (inside)
            {
                Drip(local);
            }
        }
        if (Time.time < nextRumble)
        {
            return;
        }
        nextRumble = Time.time + Random.Range(0.6f, 1.5f) * rumbleEvery;
        if (!inside || rumbles == null || rumbles.Length == 0)
        {
            return;
        }
        Vector2 way = Random.insideUnitCircle.normalized;
        Vector3 eyes = head.position;
        Vector3 at = new Vector3(eyes.x + way.x * 25f, eyes.y + Random.Range(-4f, 8f), eyes.z + way.y * 25f);
        Sfx.Play(rumbles, at, rumbleVolume, 0.8f, 1.05f);
        Rumbles++;
    }

    // A drip at one of the spots within reach of here (the parent's space).
    private void Drip(Vector3 here)
    {
        near.Clear();
        float r2 = reach * reach;
        if (wet != null)
        {
            for (int i = 0; i < wet.Length; i++)
            {
                if ((wet[i] - here).sqrMagnitude < r2)
                {
                    near.Add(i);
                }
            }
        }
        if (dry != null)
        {
            for (int i = 0; i < dry.Length; i++)
            {
                if ((dry[i] - here).sqrMagnitude < r2)
                {
                    near.Add(wet.Length + i);
                }
            }
        }
        if (near.Count == 0)
        {
            return;
        }
        int k = near[Random.Range(0, near.Count)];
        bool isWet = k < wet.Length;
        AudioClip[] clips = isWet ? wetDrips : dryDrips;
        if (clips == null || clips.Length == 0)
        {
            return;
        }
        Vector3 spot = isWet ? wet[k] : dry[k - wet.Length];
        Vector3 at = frame.TransformPoint(spot);
        Sfx.Play(clips, at, dripVolume * Random.Range(0.6f, 1f), 0.88f, 1.18f);
        Drips++;
    }
}
