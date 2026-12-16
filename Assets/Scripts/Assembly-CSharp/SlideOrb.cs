// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// SlideOrb: an orb you grab (grip, near it) and drag along a straight track to its end: the shop
// stands' slide-to-buy orb, made a thing of its own. It ticks as it goes, snaps at the end, and
// springs back home when you let go; whoever made it is told (Dropped) and answers with Pop() (it
// went through: a burst) or Reject() (it didn't: a shake). While Locked it can't be taken.
// On the desktop (no headset) the left mouse button drags it.
//
// Make one with SlideOrb.On(orb, trackFrame, from, to, grabSound, tickSound): from and to are in
// trackFrame's space; the orb is moved in its parent's.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class SlideOrb : MonoBehaviour
{
    public Transform frame;
    public Vector3 from;
    public Vector3 to;
    [Tooltip("How near a hand has to be to take it (m).")]
    public float reach = 0.1f;
    [Tooltip("How far it leans off its track toward the hand that holds it (m).")]
    public float lean = 0.02f;
    public AudioClip grabSound;
    public AudioClip tickSound;
    // Let go: how far along it was (0 to 1). Answer with Pop() or Reject().
    [NonSerialized] public Action<SlideOrb, float> Dropped;
    [NonSerialized] public bool Locked;

    private static readonly List<SlideOrb> all = new List<SlideOrb>();
    private static readonly bool[] gripWas = new bool[2];
    private static int gripFrame = -1;
    private static readonly bool[] gripNow = new bool[2];
    private static readonly bool[] gripDown = new bool[2];
    private static readonly int[] nearestFrame = new int[] { -1, -1 };
    private static readonly SlideOrb[] nearestOrb = new SlideOrb[2];
    private const float EndAt = 0.92f;
    private Vector3 rest;
    private int hand = -1;
    private float x;
    private float v;
    private float swell;
    private float swellV;
    private Vector3 off;
    private Vector3 offV;
    private float ticked;
    private float shake;
    private float popT = -1f;
    private float appear = 1f;
    private float appearV;
    private bool snapped;
    private Transform ring;
    private float ringShow;
    private Vector3 restScale = Vector3.one;

    public float Along
    {
        get { return x; }
    }

    // The hand that has it: 0 left, 1 right, 2 the mouse, -1 none.
    public int Hand
    {
        get { return hand; }
    }

    public bool AtEnd
    {
        get { return x >= EndAt; }
    }

    public static SlideOrb On(Transform orb, Transform frame, Vector3 from, Vector3 to, AudioClip grab, AudioClip tick)
    {
        if (orb == null)
        {
            return null;
        }
        SlideOrb s = orb.GetComponent<SlideOrb>();
        if (s == null)
        {
            s = orb.gameObject.AddComponent<SlideOrb>();
        }
        s.frame = frame != null ? frame : orb.parent;
        s.from = from;
        s.to = to;
        s.grabSound = grab;
        s.tickSound = tick;
        s.restScale = orb.localScale;
        s.Place();
        return s;
    }

    private void OnEnable()
    {
        all.Add(this);
        restScale = transform.localScale;
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (hand >= 0)
        {
            hand = -1;
        }
        if (ring != null)
        {
            ring.gameObject.SetActive(false);
        }
    }

    private Vector3 TrackPoint(float t)
    {
        Vector3 p = Vector3.Lerp(from, to, Mathf.Clamp01(t));
        Vector3 world = frame != null ? frame.TransformPoint(p) : p;
        Transform parent = transform.parent;
        return parent != null ? parent.InverseTransformPoint(world) : world;
    }

    private void Place()
    {
        rest = TrackPoint(0f);
        transform.localPosition = rest;
    }

    private void Update()
    {
        ReadGrips();
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        bool mouse = !XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null && !GillaFreecam.On;
        if (hand < 0 && !Locked && popT < 0f)
        {
            for (int h = 0; h < 2 && hand < 0; h++)
            {
                if (gripDown[h] && gt != null && Nearest(HandOf(gt, h), h) == this)
                {
                    Grab(h);
                }
            }
            if (hand < 0 && mouse && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Collider col = GetComponent<Collider>();
                Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (col != null && col.Raycast(ray, out RaycastHit hit, 6f))
                {
                    Grab(2);
                }
            }
        }
        if (hand >= 0)
        {
            bool held = hand == 2 ? mouse && Mouse.current.leftButton.isPressed : gripNow[hand];
            if (Locked || !held)
            {
                Release();
            }
            else
            {
                Vector3 at = HandAt(gt, hand == 2);
                Vector3 local = frame != null ? frame.InverseTransformPoint(at) : at;
                Vector3 dir = to - from;
                float t = dir.sqrMagnitude > 1e-8f ? Vector3.Dot(local - from, dir) / dir.sqrMagnitude : 0f;
                float want = Mathf.Clamp01(t);
                v = (want - x) / Mathf.Max(dt, 1e-4f);
                x = want;
                // Off its track toward the hand, a little.
                Vector3 onTrack = Vector3.Lerp(from, to, x);
                Vector3 away = local - onTrack;
                away -= dir.sqrMagnitude > 1e-8f ? Vector3.Project(away, dir) : Vector3.zero;
                Vector3 leanTo = Vector3.ClampMagnitude(away, lean / Mathf.Max(LossyScale(), 1e-4f));
                Spring3(ref off, ref offV, leanTo, 30f, 0.8f, dt);
                Ticks();
                Snap(x >= EndAt);
            }
        }
        else
        {
            // Home again, springing.
            Spring(ref x, ref v, 0f, 14f, 0.75f, dt);
            if (x < 0f)
            {
                x = 0f;
                v = Mathf.Abs(v) * 0.2f;
            }
            Spring3(ref off, ref offV, Vector3.zero, 20f, 0.7f, dt);
            ticked = Mathf.Min(ticked, x);
            snapped = false;
        }
        Popping(dt);
        Vector3 shakeBy = Vector3.zero;
        if (shake > 0f)
        {
            shake -= dt;
            float s = Mathf.Max(shake, 0f) / 0.4f;
            Vector3 dir = to - from;
            shakeBy = (dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.right) * Mathf.Sin(Time.time * 70f) * 0.012f * s / Mathf.Max(LossyScale(), 1e-4f);
        }
        Vector3 p = Vector3.Lerp(from, to, Mathf.Clamp01(x)) + off + shakeBy;
        Vector3 world = frame != null ? frame.TransformPoint(p) : p;
        // Only written when it moved: an orb at rest (most of them, most of the time) would otherwise move
        // its transform, and its collider with it, every frame for nothing.
        Transform self = transform;
        if ((self.position - world).sqrMagnitude > 1e-12f)
        {
            self.position = world;
        }
        Spring(ref swell, ref swellV, hand >= 0 ? 1f : 0f, 22f, 0.55f, dt);
        Vector3 scale = restScale * (appear * (1f + 0.18f * swell));
        if ((self.localScale - scale).sqrMagnitude > 1e-14f)
        {
            self.localScale = scale;
        }
        ShowRing(dt);
    }

    private float LossyScale()
    {
        return frame != null ? Mathf.Abs(frame.lossyScale.x) : 1f;
    }

    private void Ticks()
    {
        if (Mathf.Abs(x - ticked) < 0.1f)
        {
            return;
        }
        ticked = Mathf.Round(x * 10f) / 10f;
        if (tickSound != null)
        {
            float pitch = 0.75f + ticked * 0.7f;
            Sfx.Play(new[] { tickSound }, transform.position, 0.6f, pitch, pitch + 0.01f);
        }
        Buzz(0.15f + ticked * 0.3f, 0.02f);
    }

    // It went through: a burst, then home.
    public void Pop()
    {
        popT = 0f;
        Buzz(0.7f, 0.12f);
    }

    // It didn't: a shake.
    public void Reject()
    {
        shake = 0.4f;
        Buzz(0.5f, 0.2f);
    }

    private void Grab(int h)
    {
        hand = h;
        snapped = false;
        if (grabSound != null)
        {
            Sfx.Play(new[] { grabSound }, transform.position, 0.6f, 1f, 1.05f);
        }
        Buzz(0.4f, 0.05f);
    }

    private void Release()
    {
        int was = hand;
        float at = x;
        Buzz(0.2f, 0.03f);
        hand = -1;
        snapped = false;
        if (Dropped != null)
        {
            try
            {
                Dropped(this, at);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
        _ = was;
    }

    private void Snap(bool on)
    {
        if (on == snapped)
        {
            return;
        }
        snapped = on;
        if (on)
        {
            Buzz(0.6f, 0.06f);
            if (tickSound != null)
            {
                Sfx.Play(new[] { tickSound }, transform.position, 0.8f, 1.6f, 1.62f);
            }
        }
    }

    // A pop: it shrinks away from the end, then grows back in at home.
    private void Popping(float dt)
    {
        if (popT < 0f)
        {
            Spring(ref appear, ref appearV, 1f, 18f, 0.7f, dt);
            return;
        }
        popT += dt;
        if (popT < 0.18f)
        {
            appear = 1f + Smooth(0f, 0.6f, popT / 0.18f);
        }
        else if (popT < 0.32f)
        {
            appear = Mathf.Lerp(1.6f, 0f, Smooth(0f, 1f, (popT - 0.18f) / 0.14f));
        }
        else
        {
            appear = 0f;
            appearV = 0f;
            x = 0f;
            v = 0f;
            off = Vector3.zero;
            popT = -1f;
        }
    }

    private Vector3 HandAt(GorillaLocomotion.Player gt, bool mouse)
    {
        if (mouse)
        {
            Camera cam = Camera.main;
            if (cam != null && Mouse.current != null)
            {
                Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                Vector3 normal = frame != null ? -frame.forward : Vector3.forward;
                Plane plane = new Plane(normal, transform.position);
                if (plane.Raycast(ray, out float enter) && enter > 0f)
                {
                    return ray.GetPoint(enter);
                }
            }
            return transform.position;
        }
        return HandOf(gt, hand);
    }

    private static Vector3 HandOf(GorillaLocomotion.Player gt, int h)
    {
        if (gt == null)
        {
            return new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        }
        Transform t = h == 0 ? gt.leftHandFollower : gt.rightHandFollower;
        return t != null ? t.position : new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
    }

    private void Buzz(float amplitude, float seconds)
    {
        if (hand < 0 || hand > 1)
        {
            return;
        }
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand == 0 ? XRNode.LeftHand : XRNode.RightHand);
        if (device.isValid)
        {
            device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
        }
    }

    // The orb a hand would take: worked out once per hand per frame for all the orbs (every orb working it out
    // again, each time checking every orb against every orb, made a grip near a shop of dozens of orbs slow),
    // and again only when a grab since then has taken that orb or that hand.
    private static SlideOrb Nearest(Vector3 at, int h)
    {
        SlideOrb cached = nearestOrb[h];
        if (nearestFrame[h] == Time.frameCount && (cached == null || cached.Free) && !Taken(h))
        {
            return cached;
        }
        nearestFrame[h] = Time.frameCount;
        nearestOrb[h] = null;
        if (Taken(h))
        {
            return null;
        }
        SlideOrb best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < all.Count; i++)
        {
            SlideOrb s = all[i];
            if (s == null || !s.Free)
            {
                continue;
            }
            float d = (s.transform.position - at).sqrMagnitude;
            float r = s.reach;
            if (d <= r * r && d < bestD)
            {
                bestD = d;
                best = s;
            }
        }
        nearestOrb[h] = best;
        return best;
    }

    // Whether it could be taken now.
    private bool Free
    {
        get { return !Locked && hand < 0 && popT < 0f; }
    }

    // Whether this hand already has an orb.
    private static bool Taken(int h)
    {
        for (int i = 0; i < all.Count; i++)
        {
            SlideOrb o = all[i];
            if (o != null && o.hand == h)
            {
                return true;
            }
        }
        return false;
    }

    private static void ReadGrips()
    {
        if (gripFrame == Time.frameCount)
        {
            return;
        }
        gripFrame = Time.frameCount;
        for (int h = 0; h < 2; h++)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
            bool now = false;
            if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float g))
            {
                now = g > (gripWas[h] ? 0.45f : 0.6f);
            }
            gripDown[h] = now && !gripWas[h];
            gripNow[h] = now;
            gripWas[h] = now;
        }
    }

    private static void Spring(ref float p, ref float vel, float target, float w, float z, float dt)
    {
        vel += (w * w * (target - p) - 2f * z * w * vel) * dt;
        p += vel * dt;
    }

    private static void Spring3(ref Vector3 p, ref Vector3 vel, Vector3 target, float w, float z, float dt)
    {
        vel += (w * w * (target - p) - 2f * z * w * vel) * dt;
        p += vel * dt;
    }

    private static float Smooth(float a, float b, float t)
    {
        t = Mathf.Clamp01(t);
        return Mathf.Lerp(a, b, t * t * (3f - 2f * t));
    }

    // A thin ring round it while a hand's near enough to take it.
    private void MakeRing()
    {
        GameObject go = new GameObject("SlideOrbRing");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        const int n = 32;
        line.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.75f);
        }
        line.widthMultiplier = 0.003f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh != null)
        {
            Material m = new Material(sh);
            m.color = new Color(1f, 1f, 1f, 0.8f);
            line.sharedMaterial = m;
        }
        ring = go.transform;
    }

    private void ShowRing(float dt)
    {
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        bool near = false;
        if (hand < 0 && !Locked && gt != null)
        {
            for (int h = 0; h < 2; h++)
            {
                float d = (HandOf(gt, h) - transform.position).sqrMagnitude;
                float r = reach * 1.6f;
                near |= d <= r * r;
            }
        }
        ringShow = Mathf.MoveTowards(ringShow, near ? 1f : 0f, dt * 6f);
        if (ringShow <= 0f)
        {
            if (ring != null)
            {
                ring.gameObject.SetActive(false);
            }
            return;
        }
        if (ring == null)
        {
            MakeRing();
        }
        ring.gameObject.SetActive(true);
        Camera cam = Camera.main;
        if (cam != null)
        {
            ring.rotation = Quaternion.LookRotation(ring.position - cam.transform.position);
        }
        ring.localScale = Vector3.one * (0.9f + 0.1f * ringShow);
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (ring != null)
        {
            LineRenderer line = ring.GetComponent<LineRenderer>();
            if (line != null && line.sharedMaterial != null)
            {
                Destroy(line.sharedMaterial);
            }
            Destroy(ring.gameObject);
        }
    }
}
