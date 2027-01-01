// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// SlideOrb (rebuilt from the decompiled build): an orb you grab (grip, near it) and drag along a straight
// track (from -> to, in its parent's space) to its end: the shop stands' and the ATM's slide-to-buy orb. It
// ticks as it goes, magnets and snaps near the end, swells while held and springs back home when let go.
// Let go while snapped at the end: Dropped(hand) is called, and whoever made it answers with Pop() (it went
// through: a burst) or Reject() (it didn't: a shake). While Locked it can't be taken. On the desktop (no
// headset) the left mouse button drags it. A thin ring shows round it while it's free at home.
// When it's settled, no hand is near and it's out of sight, it skips its update.
//
// Make one with SlideOrb.On(orb, trackFrame, from, to, grabSound, tickSound).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;

public class SlideOrb : MonoBehaviour
{
    public Transform frame;
    public Vector3 from;
    public Vector3 to;
    public float reach = 0.1f;
    public float lean;
    public AudioClip grabSound;
    public AudioClip tickSound;
    // Let go while snapped at the end: told the hand that had it. Answer with Pop() or Reject().
    public Action<int> Dropped;
    public bool Locked;

    private static readonly List<SlideOrb> all = new List<SlideOrb>();
    private static readonly bool[] gripWas = new bool[2];
    private static int gripFrame = -1;
    private static readonly bool[] gripNow = new bool[2];
    private static readonly bool[] gripDown = new bool[2];
    // Its scale at rest (taken in OnEnable).
    private Vector3 rest;
    private int hand = -1;
    private float x;
    private float v;
    private float swell = 1f;
    private float swellV;
    private Vector3 off;
    private Vector3 offV;
    private float ticked;
    private float shake;
    private float popT = -1f;
    private float appear;
    private float appearV;
    private bool snapped;
    private Transform ring;
    private Renderer look;
    private Renderer ringLook;
    private float ringShow = 1f;

    public float Along
    {
        get { return x; }
    }

    // The hand that has it: 0 left, 1 right, 2 the mouse, -1 none.
    public int Hand
    {
        get { return hand; }
    }

    // Held and snapped at the end.
    public bool AtEnd
    {
        get { return hand >= 0 && snapped; }
    }

    public static SlideOrb On(Transform orb, Transform frame, Vector3 from, Vector3 to, AudioClip grab, AudioClip tick)
    {
        SlideOrb s = orb.GetComponent<SlideOrb>();
        if (s == null)
        {
            s = orb.gameObject.AddComponent<SlideOrb>();
        }
        s.frame = frame;
        s.from = from;
        s.to = to;
        s.grabSound = grab;
        s.tickSound = tick;
        return s;
    }

    private void OnEnable()
    {
        all.Add(this);
        rest = transform.localScale;
        MakeRing();
        look = GetComponent<Renderer>();
        if (ring != null)
        {
            ringLook = ring.GetComponent<Renderer>();
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (hand >= 0)
        {
            hand = -1;
        }
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        ReadGrips();
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        // Nothing to do: at rest, no hand near and not seen.
        if (Settled() && !NearAHand(gt) && !InSight())
        {
            return;
        }
        bool mouse = !XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null;
        if (hand < 0 && !Locked && popT < 0f)
        {
            for (int h = 0; h < 2; h++)
            {
                if (gt == null)
                {
                    break;
                }
                Transform t = h == 0 ? gt.leftHandFollower : gt.rightHandFollower;
                if (!gripDown[h] || t == null || GillaOneArm.Resting(h))
                {
                    continue;
                }
                if (Nearest(t.position, h) == this)
                {
                    Grab(h);
                    break;
                }
            }
            if (hand < 0 && mouse && Mouse.current.leftButton.wasPressedThisFrame && TryGetComponent(out Collider col))
            {
                Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (col.Raycast(ray, out RaycastHit hit, 6f))
                {
                    Grab(2);
                }
            }
        }

        // Where it wants to be along the track, how it leans, and how stiff its spring is.
        float goal = 0f;
        Vector3 leanTo = Vector3.zero;
        float w = 11f;
        float z = 0.42f;
        if (hand >= 0)
        {
            bool held = hand == 2 ? mouse && Mouse.current.leftButton.isPressed : gripNow[hand];
            Vector3 local = frame.InverseTransformPoint(HandAt(gt, mouse));
            Vector3 dir = to - from;
            float want = Mathf.Clamp(Vector3.Dot(local - from, dir) / Vector3.Dot(dir, dir), -0.05f, 1.05f);
            if (want > 0.9f && !snapped)
            {
                Snap(true);
            }
            else if (want < 0.8f && snapped)
            {
                Snap(false);
            }
            // Pulled the rest of the way near the end; held at it once snapped.
            goal = snapped ? 1f : Mathf.Lerp(want, 1f, Smooth(0.78f, 0.9f, want));
            Vector3 side = Vector3.ClampMagnitude((local - Vector3.Lerp(from, to, want)) * 0.35f, lean);
            // RECOVERY: unsure — the build drops the x part of the lean (only y and z are kept).
            leanTo = new Vector3(0f, side.y, side.z);
            if (!held)
            {
                Release();
            }
            if (hand >= 0)
            {
                w = snapped ? 26f : 20f;
                z = 0.8f;
            }
        }
        Spring(ref x, ref v, goal, w, z, dt);
        if (hand >= 0)
        {
            if (Mathf.Abs(x - ticked) >= 0.1f)
            {
                ticked = Mathf.Round(Mathf.Clamp01(x) * 10f) / 10f;
                if (tickSound != null)
                {
                    Sfx.Play(new AudioClip[] { tickSound }, transform.position, 0.55f, 0.75f + ticked * 0.7f, 0.76f + ticked * 0.7f);
                }
                Buzz(0.12f + ticked * 0.3f, 0.02f);
            }
            if (Mathf.Abs(v) > 0.2f)
            {
                Buzz(Mathf.Min(Mathf.Abs(v) * 0.05f + 0.08f, 0.25f), dt);
            }
        }
        else if (x < -0.06f)
        {
            // Home again: a small bounce off the start.
            x = -0.06f;
            v = Mathf.Abs(v) * 0.4f;
        }
        Spring3(ref off, ref offV, hand >= 0 ? leanTo : Vector3.zero, 16f, 0.55f, dt);
        Spring(ref swell, ref swellV, hand >= 0 ? (snapped ? 1.38f : 1.25f) : 1f, 14f, 0.45f, dt);
        if (popT < 0f)
        {
            Spring(ref appear, ref appearV, 1f, 11f, 0.58f, dt);
        }
        else
        {
            Popping(dt);
        }
        if (shake > 0f)
        {
            shake = Mathf.Max(shake - dt, 0f);
        }
        float pulse = 1f;
        if (hand >= 0)
        {
            pulse = 1f + Mathf.Sin(Time.time * 2.4f) * 0.05f;
        }
        // Stretched along its track by its speed, thinner across.
        float stretch = 1f + Mathf.Min(Mathf.Abs(v) * 0.12f, 0.35f);
        float size = pulse * swell * Mathf.Max(appear, 0f);
        float across = Mathf.Sqrt(stretch);
        transform.localScale = new Vector3(rest.x * size * stretch, rest.y * size / across, rest.z * size / across);
        Vector3 shakeBy = Vector3.zero;
        if (shake > 0f)
        {
            shakeBy = Vector3.right * (shake * Mathf.Sin(shake * 55f) * 0.04f);
        }
        transform.localPosition = shakeBy + (off + Vector3.LerpUnclamped(from, to, x));
        ShowRing(dt);
    }

    // It went through: a burst (it's home at once, and grows back in).
    public void Pop()
    {
        popT = 0f;
        x = 0f;
        v = 0f;
        Buzz(0.7f, 0.12f);
    }

    // It didn't: a shake, and a push back.
    public void Reject()
    {
        shake = 0.45f;
        v = -2f;
        Buzz(0.5f, 0.08f);
    }

    private void Grab(int h)
    {
        hand = h;
        ticked = 0f;
        snapped = false;
        swellV += 6f;
        if (grabSound != null)
        {
            Sfx.Play(new AudioClip[] { grabSound }, transform.position, 0.6f, 1f, 1.05f);
        }
        Buzz(0.4f, 0.05f);
    }

    private void Release()
    {
        bool was = snapped;
        int h = hand;
        hand = -1;
        snapped = false;
        if (was && Dropped != null)
        {
            Dropped(h);
        }
    }

    private void Snap(bool on)
    {
        snapped = on;
        if (!on)
        {
            return;
        }
        Buzz(0.65f, 0.06f);
        if (tickSound != null)
        {
            Sfx.Play(new AudioClip[] { tickSound }, transform.position, 0.8f, 1.55f, 1.6f);
        }
    }

    // A pop: it grows, shrinks away, stays gone a moment, then grows back in (appear springs to 1).
    private void Popping(float dt)
    {
        popT += dt;
        if (popT < 0.12f)
        {
            appear = 1f + Mathf.Clamp01(popT / 0.12f) * 0.7f;
        }
        else if (popT < 0.24f)
        {
            appear = 1.7f - Mathf.Clamp01((popT - 0.12f) / 0.12f) * 1.7f;
        }
        else if (popT < 0.7f)
        {
            appear = 0f;
        }
        else
        {
            appearV = 0f;
            popT = -1f;
            appear = 0f;
        }
    }

    private Vector3 HandAt(GorillaLocomotion.Player gt, bool mouse)
    {
        if (hand == 2 && mouse)
        {
            Camera cam = Camera.main;
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(-frame.forward, frame.position);
            if (plane.Raycast(ray, out float enter))
            {
                return ray.GetPoint(enter);
            }
            return transform.position;
        }
        Transform t = null;
        if (gt != null)
        {
            t = hand == 0 ? gt.leftHandFollower : gt.rightHandFollower;
        }
        if (t != null)
        {
            return t.position;
        }
        return transform.position;
    }

    private void Buzz(float amplitude, float seconds)
    {
        if (hand < 0 || hand > 1)
        {
            return;
        }
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand == 0 ? XRNode.LeftHand : XRNode.RightHand);
        device.SendHapticImpulse(0u, amplitude, seconds);
    }

    // The free orb nearest this hand within its reach; none if this hand already has one.
    private static SlideOrb Nearest(Vector3 at, int h)
    {
        SlideOrb best = null;
        float bestD = float.MaxValue;
        foreach (SlideOrb o in all)
        {
            if (o.hand == h)
            {
                return null;
            }
            if (o.hand >= 0 || o.Locked || o.popT >= 0f)
            {
                continue;
            }
            float d = Vector3.Distance(o.transform.position, at);
            if (d <= o.reach && d < bestD)
            {
                bestD = d;
                best = o;
            }
        }
        return best;
    }

    // Both grips, read once a frame for all the orbs.
    private static void ReadGrips()
    {
        if (gripFrame == Time.frameCount)
        {
            return;
        }
        gripFrame = Time.frameCount;
        for (int h = 0; h < 2; h++)
        {
            gripNow[h] = GillaSticks.Grip(h == 0 ? XRNode.LeftHand : XRNode.RightHand) > 0.6f;
            gripDown[h] = gripNow[h] && !gripWas[h];
            gripWas[h] = gripNow[h];
        }
    }

    private static void Spring(ref float p, ref float vel, float target, float w, float z, float dt)
    {
        vel += (-2f * z * w * vel - w * w * (p - target)) * dt;
        p += vel * dt;
    }

    private static void Spring3(ref Vector3 p, ref Vector3 vel, Vector3 target, float w, float z, float dt)
    {
        vel += (-2f * z * w * vel - w * w * (p - target)) * dt;
        p += vel * dt;
    }

    private static float Smooth(float a, float b, float t)
    {
        t = Mathf.Clamp01((t - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // A dashed ring (ten short double-sided arcs) beside the orb, in its parent, with the orb's material.
    private void MakeRing()
    {
        if (ring != null)
        {
            return;
        }
        GameObject go = new GameObject("GrabRing");
        go.transform.SetParent(transform.parent, false);
        Mesh mesh = new Mesh();
        mesh.name = "SlideOrbRing";
        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        for (int s = 0; s < 10; s++)
        {
            float a0 = (s + 0.15f) / 10f * Mathf.PI * 2f;
            float a1 = (s + 0.65f) / 10f * Mathf.PI * 2f;
            int start = verts.Count;
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.Lerp(a0, a1, k / 4f);
                float c = Mathf.Cos(a);
                float sn = Mathf.Sin(a);
                verts.Add(new Vector3(c * 0.92f, sn * 0.92f, 0f));
                verts.Add(new Vector3(c * 1.08f, sn * 1.08f, 0f));
            }
            for (int j = 0; j < 8; j += 2)
            {
                int b = start + j;
                tris.AddRange(new int[] { b, b + 1, b + 3, b, b + 3, b + 2 });
                tris.AddRange(new int[] { b, b + 3, b + 1, b, b + 2, b + 3 });
            }
        }
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        Renderer mine = GetComponent<Renderer>();
        r.sharedMaterial = mine != null ? mine.sharedMaterial : null;
        r.shadowCastingMode = ShadowCastingMode.Off;
        ring = go.transform;
    }

    // The ring shows while it's free and at home, turning slowly and breathing.
    private void ShowRing(float dt)
    {
        if (ring == null)
        {
            return;
        }
        float want = hand < 0 && popT < 0f && !Locked && x < 0.05f ? 1f : 0f;
        ringShow = Mathf.MoveTowards(ringShow, want, dt * 4f);
        ring.gameObject.SetActive(ringShow > 0.01f);
        if (ringShow <= 0.01f)
        {
            return;
        }
        ring.localPosition = transform.localPosition;
        ring.localRotation = Quaternion.Euler(0f, 0f, Time.time * -60f);
        float big = Mathf.Max(rest.x, rest.y);
        float breathe = Mathf.Sin(Time.time * 2.4f + 1f);
        ring.localScale = Vector3.one * (ringShow * (big * (breathe * 0.06f + 0.75f)));
    }

    // At rest: nobody has it, nothing moving, and its ring where it should be.
    private bool Settled()
    {
        if (hand >= 0 || popT >= 0f || shake > 0f)
        {
            return false;
        }
        if (Mathf.Abs(x) > 0.0001f || Mathf.Abs(v) > 0.001f)
        {
            return false;
        }
        if (Mathf.Abs(swell - 1f) > 0.001f || Mathf.Abs(swellV) > 0.01f)
        {
            return false;
        }
        if (Mathf.Abs(appear - 1f) > 0.001f || Mathf.Abs(appearV) > 0.01f)
        {
            return false;
        }
        if (off.sqrMagnitude > 1e-8f || offV.sqrMagnitude > 1e-6f)
        {
            return false;
        }
        return ringShow == (x < 0.05f && !Locked ? 1f : 0f);
    }

    // A hand within 1.5 m.
    private bool NearAHand(GorillaLocomotion.Player gt)
    {
        if (gt == null)
        {
            return false;
        }
        Vector3 p = transform.position;
        if (gt.leftHandFollower != null && (gt.leftHandFollower.position - p).sqrMagnitude < 2.25f)
        {
            return true;
        }
        return gt.rightHandFollower != null && (gt.rightHandFollower.position - p).sqrMagnitude < 2.25f;
    }

    private bool InSight()
    {
        if (look == null || look.isVisible)
        {
            return true;
        }
        return ringLook != null && ringLook.isVisible;
    }

    private void OnDestroy()
    {
        if (ring != null)
        {
            Destroy(ring.gameObject);
        }
    }
}
