// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (IL2CPP, Cpp2IL ISIL + ARM64).
// The sandbox room's hydraulic press: its button (GillaSandboxButton.Does.Press, sent to everyone by
// GillaSandbox.Use) sends it through a wind-up (a hiss), down onto its bed (eased in, a slam and a rumble), a
// hold, then back up (smoothly, a hiss). The ram moves along this object's Y between Top Y and Bottom Y
// (local), its rod hung from Rod Top down to it. Coming down, every frame it gathers what's under its face
// (your body's parts, the dummies' parts, other players' heads and the loose props) and meets each one its
// face sweeps past, once a press: an arm of yours or a dummy's is torn off, a head or body is crushed
// (yours on your headset, a dummy by its owner, a prop by its owner); standing where the sandbox keeps you
// safe you're shoved out from under it instead.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class GillaSandboxPress : MonoBehaviour
{
    private enum Phase
    {
        Up = 0,
        Windup = 1,
        Down = 2,
        Hold = 3,
        Rising = 4,
    }

    // A thing (or a part of one) under the ram's face: how high its top is (local Y) and what meeting it does.
    private struct Under
    {
        public float top;
        public UnityEngine.Object thing;
        public int part;
        public Action hit;
    }

    [Tooltip("The ram, moved along this object's Y.")]
    public Transform ram;
    [Tooltip("The rod over it, hung from Rod Top (its Y scale stretched down to the ram's top).")]
    public Transform rod;
    [Tooltip("Its button.")]
    public Transform button;
    [Tooltip("The ram's face across (x) and deep (z), m, in this object's space.")]
    public Vector2 footprint = new Vector2(1.9f, 1.8f);
    [Tooltip("The ram's Y up and down (local), and how thick it is (m).")]
    public float topY = 2.55f;
    public float bottomY = 0.36f;
    public float ramThick = 0.21f;
    [Tooltip("Where the rod's top is (local Y).")]
    public float rodTop = 3.1f;
    [Tooltip("Seconds: winding up, coming down, held down, going back up.")]
    public float windup = 0.45f;
    public float down = 0.3f;
    public float hold = 0.9f;
    public float rise = 1.8f;
    public AudioClip[] hissSounds;
    public AudioClip[] slamSounds;
    public AudioClip[] riseSounds;

    private Phase phase;
    private float t;
    private float ramY;
    private readonly HashSet<(UnityEngine.Object thing, int part)> met = new HashSet<(UnityEngine.Object thing, int part)>();
    private readonly List<Under> under = new List<Under>();
    private static readonly List<(GoreSection section, Vector3 a, Vector3 b, float radius)> shapes = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();

    public bool Busy
    {
        get { return phase != Phase.Up; }
    }

    private void Awake()
    {
        ramY = topY;
        Place();
    }

    public void Go()
    {
        if (phase != Phase.Up) return;
        phase = Phase.Windup;
        t = 0f;
        met.Clear();
        Sfx.Play(hissSounds, ram.position, 0.9f, 0.95f, 1.05f);
    }

    private void Update()
    {
        if (phase == Phase.Up) return;
        t += Time.deltaTime;
        switch (phase)
        {
            case Phase.Windup:
                if (t >= windup)
                {
                    phase = Phase.Down;
                    t = 0f;
                }
                break;
            case Phase.Down:
            {
                float k = Mathf.Clamp01(t / Mathf.Max(down, 0.05f));
                // eased in: slow off the top, fastest at the bed
                float y = Mathf.Lerp(topY, bottomY, 1f - Mathf.Cos(k * Mathf.PI * 0.5f));
                Meet(ramY, y);
                ramY = y;
                if (k >= 1f)
                {
                    phase = Phase.Hold;
                    t = 0f;
                    ramY = bottomY;
                    Sfx.Play(slamSounds, ram.position, 1f, 0.95f, 1.03f);
                    Rumble(0.7f);
                }
                break;
            }
            case Phase.Hold:
                if (t >= hold)
                {
                    phase = Phase.Rising;
                    t = 0f;
                    Sfx.Play(riseSounds, ram.position, 0.7f, 0.97f, 1.03f);
                }
                break;
            case Phase.Rising:
            {
                float k = Mathf.Clamp01(t / rise);
                ramY = Mathf.Lerp(bottomY, topY, Mathf.SmoothStep(0f, 1f, k));
                if (t >= rise)
                {
                    ramY = topY;
                    phase = Phase.Up;
                }
                break;
            }
        }
        Place();
    }

    private void Place()
    {
        if (ram != null)
        {
            ram.localPosition = new Vector3(0f, ramY, 0f);
        }
        if (rod != null)
        {
            rod.localPosition = new Vector3(0f, rodTop, 0f);
            rod.localScale = new Vector3(1f, Mathf.Max(rodTop - (ramY + ramThick), 0.02f), 1f);
        }
    }

    // The ram's face went from (its Y) to: everything whose top it swept past is met, highest first.
    private void Meet(float from, float to)
    {
        Gather();
        under.Sort((x, y) => y.top.CompareTo(x.top));
        foreach (Under u in under)
        {
            if (u.top <= to) continue;
            if (u.top > from + ramThick) continue;
            met.Add((u.thing, u.part));
            if (u.hit != null) u.hit();
        }
    }

    // What's under the ram's face now (within 4 m of it), not yet met this press.
    private void Gather()
    {
        under.Clear();
        Vector3 here = transform.position;

        // you: your body's parts (from your gore), else your head
        KillCam kc = KillCam.Local;
        if (kc != null && kc.head != null && !kc.Busy && !MonsterPlayer.IsMonster
            && (kc.head.position - here).sqrMagnitude < 16f)
        {
            Dismemberment body = YourBody();
            GillaWounds w = body != null ? GillaWounds.On(body) : null;
            if (w != null)
            {
                Parts(w, kc, (section, at) => YouMet(kc, section, at));
            }
            else if (Inside(kc.head.position, 0f))
            {
                Add(Local(kc.head.position).y + 0.1f, kc, 0, () => YouMet(kc, GoreSection.Head, kc.head.position));
            }
        }

        // the dummies: their parts (their gore, on their owner's headset), else their heads
        foreach (GillaDummy d in GillaDummy.All)
        {
            GillaDummy dd = d;
            if (dd == null || !dd.Alive || !dd.Standing || dd.head == null) continue;
            if ((dd.head.position - here).sqrMagnitude > 16f) continue;
            GillaWounds w = dd.Mine && dd.tearing != null ? GillaWounds.On(dd.tearing) : null;
            if (w != null)
            {
                Parts(w, dd, (section, at) => DummyMet(dd, section, at));
            }
            else if (Inside(dd.head.position, 0f))
            {
                Add(Local(dd.head.position).y + 0.1f, dd, 0, dd.Mine ? () => DummyMet(dd, GoreSection.Head, dd.head.position) : (Action)null);
            }
        }

        // the other players: their heads (their own headsets crush them)
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal) continue;
            if (ape.head == null || ape.Object == null) continue;
            if (!ape.Object.IsValid) continue;
            if (ape.Busy || ape.IsMonster) continue;
            if ((ape.head.position - here).sqrMagnitude > 16f) continue;
            if (!Inside(ape.head.position, 0f)) continue;
            Add(Local(ape.head.position).y + 0.1f, ape, 0, null);
        }

        // the loose props: their tops (their owner's headset crushes them)
        foreach (GillaSandboxProp p in GillaSandboxProp.All)
        {
            GillaSandboxProp pp = p;
            if (pp == null || pp.Broken || pp.item == null) continue;
            if (pp.item.Hand >= 0) continue;
            if ((pp.Middle - here).sqrMagnitude > 16f) continue;
            if (!Inside(pp.Middle, 0f)) continue;
            Renderer r = pp.GetComponentInChildren<Renderer>();
            if (r == null) continue;
            Vector3 mid = pp.Middle;
            float top = Local(new Vector3(mid.x, r.bounds.max.y, mid.z)).y;
            Add(top, pp, 0, pp.item.Mine ? () => pp.Crushed() : (Action)null);
        }
    }

    // One thing (or part) under it, if it's above the bed and not met this press yet.
    private void Add(float top, UnityEngine.Object thing, int part, Action hit)
    {
        if (bottomY >= top) return;
        if (met.Contains((thing, part))) return;
        under.Add(new Under { top = top, thing = thing, part = part, hit = hit });
    }

    // A body's parts (its gore's shapes), each by the highest point of it under the ram's face.
    private void Parts(GillaWounds w, UnityEngine.Object thing, Action<GoreSection, Vector3> hit)
    {
        w.Shapes(shapes);
        Dictionary<GoreSection, (float top, Vector3 at)> best = new Dictionary<GoreSection, (float top, Vector3 at)>();
        foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in shapes)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = Vector3.Lerp(s.a, s.b, i / 6f);
                if (!Inside(p, s.radius)) continue;
                float top = Local(p).y + s.radius;
                (float top, Vector3 at) have;
                if (best.TryGetValue(s.section, out have) && top <= have.top) continue;
                best[s.section] = (top, p + Vector3.up * s.radius);
            }
        }
        foreach (KeyValuePair<GoreSection, (float top, Vector3 at)> kv in best)
        {
            GoreSection section = kv.Key;
            Vector3 at = kv.Value.at;
            Add(kv.Value.top, thing, (int)section, () => hit(section, at));
        }
    }

    // You met it (on your headset): an arm is torn off; else you're crushed (or, where the sandbox keeps
    // you safe, shoved out from under it, once a press).
    private void YouMet(KillCam kc, GoreSection section, Vector3 at)
    {
        if (kc.Busy || MonsterPlayer.IsMonster) return;
        Vector3 away = Away(kc.head.position);
        if (GillaSandbox.SafeAt(kc.head.position))
        {
            if (met.Contains((this, -1))) return;
            met.Add((this, -1));
            kc.Shoved(away * 3.5f + Vector3.up);
            return;
        }
        if (section == GoreSection.ArmL || section == GoreSection.ArmR)
        {
            NetworkApe.TearYou(section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
            return;
        }
        NetworkApe.Crushed(at, away);
        GillaBlast.CrushYou(at + Vector3.up * 0.5f, away * 1.2f);
    }

    // A dummy met it (on its owner's headset): an arm is torn off, else it's crushed.
    private void DummyMet(GillaDummy d, GoreSection section, Vector3 at)
    {
        if (d == null || !d.Alive) return;
        if (section == GoreSection.ArmL || section == GoreSection.ArmR)
        {
            d.Tear(section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
            return;
        }
        Vector3 away = Away(d.head != null ? d.head.position : at);
        NetworkApe.Crushed(at, away);
        GillaBlast.CrushDummy(d, at + Vector3.up * 0.5f, away * 1.2f);
    }

    // Your own body (the first-person ape's tearing copy that sheds pieces, else the first live one).
    private static Dismemberment YourBody()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.tearing == null) return null;
        Dismemberment[] copies = boot.tearing.copies;
        if (copies == null) return null;
        Dismemberment first = null;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment c = copies[i];
            if (c == null || !c.isActiveAndEnabled) continue;
            if (c.spawnPieces) return c;
            if (first == null) first = c;
        }
        return first;
    }

    private Vector3 Local(Vector3 world)
    {
        return transform.InverseTransformPoint(world);
    }

    // Under the ram's face (across, give or take reach) and below its top.
    private bool Inside(Vector3 world, float reach)
    {
        Vector3 l = Local(world);
        if (Mathf.Abs(l.x) > footprint.x * 0.5f + reach) return false;
        if (Mathf.Abs(l.z) > footprint.y * 0.5f + reach) return false;
        return l.y < topY + ramThick;
    }

    // Out from under the ram: along whichever of its sides is nearer (by its footprint), flat.
    private Vector3 Away(Vector3 world)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        Vector3 way;
        if (Mathf.Abs(l.x) / footprint.x > Mathf.Abs(l.z) / footprint.y)
        {
            way = new Vector3(l.x < 0f ? -1f : 1f, 0f, 0f);
        }
        else
        {
            float z = l.z == 0f ? 1f : l.z;
            way = new Vector3(0f, 0f, z < 0f ? -1f : 1f);
        }
        return transform.TransformDirection(way);
    }

    // Felt in your hands, near it (fading out by 8 m from the ram).
    private void Rumble(float strength)
    {
        KillCam kc = KillCam.Local;
        if (kc == null || kc.head == null) return;
        float k = 1f - (kc.head.position - ram.position).magnitude * 0.125f;
        if (k <= 0f) return;
        float amp = k * strength;
        InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).SendHapticImpulse(0u, amp, 0.18f);
        InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0u, amp, 0.18f);
    }
}
