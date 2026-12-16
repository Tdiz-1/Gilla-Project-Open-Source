// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// MonsterPlayer.Skewer.cs: playing the SKEWER (Christmas update). Its hands are hands until a trigger shoots
// that hand's blade out (SkewerBlades); a blade that's out doesn't grab.
//
// - Stab: a blade thrust (shot out, or driven point first) into a player, a dummy, a body or one of the map's
//   monsters goes in: a wound where it went in and, gone through, where it came out (where the blade's line
//   crosses their skin: Pierce; sent in the body's own space, on its skin, as every other hit's wound is, so it's
//   on the same place on everyone's copy of them and kept with their wounds). A player or a dummy is then held ON
//   the blade (the grab's own hold, hung off the blade's point instead of the hand) by where it went in, a body
//   is carried on it, a monster's only harmed. A stab NEVER kills.
// - On the blade: it's fixed to it as it went in (turned as it was then, and turning with the blade: tip it over
//   and it's upside down on it), and slides slowly along it: tipped point down toward the tip and off it, thrown
//   as the blade's going; tipped back, down toward the hand. The grip held clamps it where it is.
//   Let the trigger go and the blade comes out of it: it's let go, thrown as your hand's going (the grab's
//   throw: thrown hard into something, it dies, as from any monster's hand).
// - Both blades through the one held: it's pinned (no sliding); pull your hands apart and it tears in two.
// - Chop: a blade that's out, swung edge first across someone, cuts. Someone you're holding (on a blade or in
//   a hand) is cut through on the second chop to the same place: the head or an arm comes off, a chop
//   through the middle tears them in two. Someone you're not holding is only cut.
// Everything goes through the grab's own state (held / second, heldDummy / secondDummy, bodyOf), so letting
// go, throwing, slamming, smashing, tearing and a body arriving in the hand all work as for any monster.
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

public partial class MonsterPlayer
{
    [Header("SKEWER (Christmas update)")]
    [Tooltip("(m/s, at your size) A blade driven point first at least this fast goes in (as does one just shot out).")]
    public float skewerThrust = 1.2f;
    [Tooltip("(m/s, at your size) A blade swung edge first at least this fast chops.")]
    public float skewerChop = 3f;
    [Tooltip("How much of gravity's pull along a tipped blade moves what's on it (0 to 1).")]
    public float skewerSlide = 0.45f;
    [Tooltip("(fraction of the blade a second, a second) How quickly what's on it stops sliding.")]
    public float skewerFriction = 0.6f;
    [Tooltip("What's on a blade stays at least this far along it (0 at the hand, 1 at the tip).")]
    public float skewerLowest = 0.3f;
    [Tooltip("A blade into one of the map's monsters harms it this much (twice as much in the head).")]
    public float skewerMonsterHarm = 60f;

    // What's on a blade slides slowly (the user: "you should slowly slide down and off"): gravity's pull along it
    // times skewerSlide times this, and never faster than SlideMost of the blade a second.
    private const float SlideSlow = 0.3f;
    private const float SlideMost = 0.4f;
    private const float SkewerReach = 0.02f;
    private const float JustOut = 0.2f;
    private const int BladeSamples = 7;
    // Pierce: the blade's line walked in steps of about this (m), the crossing then halved down this many times.
    private const float PierceStep = 0.03f;
    private const int PierceHalvings = 6;

    private readonly bool[] onBlade = new bool[2];
    private readonly float[] bladeGoing = new float[2];
    private readonly float[] bladeFreeAt = new float[2];
    private readonly float[] chopAt = new float[2];
    private readonly float[] harmAt = new float[2];
    private readonly bool[] bladeIn = new bool[2];
    private readonly int[] chops = new int[6];
    private readonly List<Vector3> bladePoints = new List<Vector3>(BladeSamples);
    private bool bothBlades;
    private int pinBlade = -1;
    private float bothApart;
    private UnityEngine.Object chopsOn;

    private struct BladeHit
    {
        public NetworkApe ape;
        public GillaDummy dummy;
        public GillaCorpse corpse;
        public MonsterBrain brain;
        public GoreSection section;
        public Vector3 world;
        public Vector3 normal;
        public Vector3 on;
        public bool through;
        public GoreSection outSection;
        public Vector3 outWorld;
        // A player's or a dummy's wounds (null for a body or a monster), and where it went in and came out in
        // the body's own space (GillaWounds.Surface's), as the wounds take them once they're put on its skin.
        public GillaWounds wounds;
        public Vector3 body;
        public Vector3 outBody;
    }

    private SkewerBlades Blades
    {
        get { return worn != null ? worn.Blades : null; }
    }

    // You're playing the SKEWER (its blades on your body).
    public bool Skewers
    {
        get
        {
            SkewerBlades b = Blades;
            return b != null && b.Ready;
        }
    }

    // Hands(): after the grips are read, before they're used.
    private void SkewerHands(float dt)
    {
        SkewerBlades b = Blades;
        if (b == null || !b.Ready)
        {
            onBlade[0] = onBlade[1] = false;
            bothBlades = false;
            return;
        }
        float size = Mathf.Max(transform.localScale.x, 0.4f);
        bool realL = gripL;
        bool realR = gripR;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            if (onBlade[i] && !HandHolds(right))
            {
                onBlade[i] = false;
                b.SetAlong(right, 0f);
                bladeFreeAt[i] = Time.time + 0.35f;
            }
        }
        if (bothBlades && (pinBlade < 0 || !onBlade[1 - pinBlade] || !b.Wanted(pinBlade == 1)))
        {
            if (pinBlade >= 0) Hit(b.At(pinBlade == 1, 0.6f), -b.Way(pinBlade == 1), 1);
            bothBlades = false;
            pinBlade = -1;
        }
        Slides(b, dt, size, realL, realR);
        if (TearOnBlades(b, size)) return;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            if (!b.Out(right) || HandHolds(right) || (bothBlades && pinBlade == i)) continue;
            if (GillaHands.Holding(i) != null) continue;
            Stab(b, right, size);
            if (!onBlade[i] && !(bothBlades && pinBlade == i)) Chop(b, right, size);
        }
        // the blades' hold, as the grab sees it: what went on by the blade stays for as long as the blade's out
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            bool grip;
            if (onBlade[i])
            {
                grip = b.Wanted(right) && b.Drawn(right) > 0.3f;
                if (!grip)
                {
                    Hit(b.At(right, Mathf.Max(b.Along(right), 0.5f)), -b.Way(right), 1);
                }
            }
            else if (b.Drawn(right) > 0.05f && !HandHolds(right))
            {
                // a blade that's out isn't a hand
                grip = false;
            }
            else
            {
                continue;
            }
            if (right) gripR = grip;
            else gripL = grip;
        }
    }

    // Something's in this hand (or on its blade): a player, a dummy, a body, or one coming.
    private bool HandHolds(bool right)
    {
        int i = right ? 1 : 0;
        if ((held != null || heldDummy != null) && heldRight == right) return true;
        if ((second != null || secondDummy != null) && secondRight == right) return true;
        return bodyOf[i] >= 0 || deadBody[i] >= 0;
    }

    // The player or dummy in this hand.
    private bool InHand(bool right, out NetworkApe ape, out GillaDummy dummy, out bool isSecond)
    {
        ape = null;
        dummy = null;
        isSecond = false;
        if ((held != null || heldDummy != null) && heldRight == right)
        {
            ape = held;
            dummy = heldDummy;
            return true;
        }
        if ((second != null || secondDummy != null) && secondRight == right)
        {
            ape = second;
            dummy = secondDummy;
            isSecond = true;
            return true;
        }
        return false;
    }

    // ---- riding a blade ----------------------------------------------------------------------------

    private void Slides(SkewerBlades b, float dt, float size, bool realL, bool realR)
    {
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1;
            if (!onBlade[i] || bodyOf[i] >= 0 || deadBody[i] >= 0) continue;
            NetworkApe ape;
            GillaDummy dummy;
            bool isSecond;
            if (!InHand(right, out ape, out dummy, out isSecond)) continue;
            float along = b.Along(right);
            if (along <= 0f) continue;
            float len = b.Length(right);
            if (len < 0.05f) continue;
            Vector3 way = b.Way(right);
            bool clamped = (right ? realR : realL) || (bothBlades && pinBlade == i) || ripping;
            float going = bladeGoing[i];
            if (clamped)
            {
                going = 0f;
            }
            else
            {
                going += Vector3.Dot(Physics.gravity, way) * skewerSlide * SlideSlow / len * dt;
                going = Mathf.MoveTowards(going, 0f, skewerFriction * dt);
                going = Mathf.Clamp(going, -SlideMost, SlideMost);   // slowly: a blade's length in 2.5 s at most
            }
            along += going * dt;
            if (along < skewerLowest)
            {
                along = skewerLowest;
                going = Mathf.Max(going, 0f);
            }
            bladeGoing[i] = going;
            if (along > 1.02f)
            {
                // off the tip: thrown as the blade's going
                Vector3 v = b.TipVelocity(right) + way * (going * len);
                OffBlade(right, isSecond, v);
                continue;
            }
            b.SetAlong(right, along);
        }
    }

    private void OffBlade(bool right, bool isSecond, Vector3 velocity)
    {
        int i = right ? 1 : 0;
        SkewerBlades b = Blades;
        if (b != null)
        {
            Hit(b.Tip(right), b.Way(right), 1);
            b.SetAlong(right, 0f);
        }
        if (isSecond) AsSecond(() => Drop(velocity));
        else Drop(velocity);
        onBlade[i] = false;
        bladeGoing[i] = 0f;
        bladeFreeAt[i] = Time.time + 0.35f;
        if (bothBlades) { bothBlades = false; pinBlade = -1; }
        Buzz(right ? XRNode.RightHand : XRNode.LeftHand, 0.5f, 0.1f);
    }

    // Both blades through the one you hold, and your hands pulled apart: torn in two.
    private bool TearOnBlades(SkewerBlades b, float size)
    {
        if (!bothBlades || pinBlade < 0) return false;
        int holder = 1 - pinBlade;
        NetworkApe ape;
        GillaDummy dummy;
        bool isSecond;
        if (!InHand(holder == 1, out ape, out dummy, out isSecond)) return false;
        float apart = (rightFollower.position - leftFollower.position).magnitude;
        if (apart - bothApart < pullApart * size * 1.5f) return false;
        bothBlades = false;
        pinBlade = -1;
        if (ape != null)
        {
            if (isSecond) AsSecond(RipHeld);
            else RipHeld();
        }
        else if (dummy != null)
        {
            if (isSecond) AsSecond(() => RipDummy(dummy));
            else RipDummy(dummy);
        }
        onBlade[0] = onBlade[1] = true;
        Buzz(XRNode.LeftHand, 1f, 0.4f);
        Buzz(XRNode.RightHand, 1f, 0.4f);
        return true;
    }

    // ---- going in ----------------------------------------------------------------------------------

    private void Stab(SkewerBlades b, bool right, float size)
    {
        int i = right ? 1 : 0;
        if (Time.time < bladeFreeAt[i]) return;
        Vector3 way = b.Way(right);
        bool thrust = b.OutFor(right) < JustOut || Vector3.Dot(b.TipVelocity(right), way) > skewerThrust * size;
        if (!thrust)
        {
            bladeIn[i] = false;
            return;
        }
        BladeHit h;
        if (!Into(b, right, out h))
        {
            bladeIn[i] = false;
            return;
        }
        // one stab per thrust: it has to come out of whatever it was in before it goes in again
        if (bladeIn[i]) return;
        bladeIn[i] = true;
        // where the blade went in (and came out): the wounds go there, and it rides the blade from where it went in
        Pierce(b, right, ref h);
        float along = Mathf.Clamp(b.AlongNearest(right, h.on), skewerLowest, 0.97f);
        NetworkApe local = NetworkApe.Local;
        XRNode node = right ? XRNode.RightHand : XRNode.LeftHand;

        if (h.ape != null)
        {
            // the one already on the other blade: both blades through them, pinned
            int other = 1 - i;
            NetworkApe inOther;
            GillaDummy dOther;
            bool sOther;
            if (onBlade[other] && InHand(!right, out inOther, out dOther, out sOther) && inOther == h.ape)
            {
                Wound(h, 0.025f);
                StabHit(h, way);
                bothBlades = true;
                pinBlade = i;
                bothApart = (rightFollower.position - leftFollower.position).magnitude;
                Buzz(node, 0.9f, 0.15f);
                return;
            }
            bool asSecond;
            if (!FreeSlot(out asSecond) || local == null)
            {
                Wound(h, 0.025f);
                StabHit(h, way);
                return;
            }
            Wound(h, 0.03f);
            StabHit(h, way);
            b.SetAlong(right, along);
            Vector3 eyes = h.ape.head.position - b.At(right, along);
            h.ape.RPC_Skewer(local.ownerRef, right, eyes, b.AlongByte(right));
            if (h.ape.drawn != null)
            {
                h.ape.drawn.Take(Holding(right), eyes);
            }
            if (asSecond)
            {
                second = h.ape;
                secondRight = right;
                secondSince = Time.time;
            }
            else
            {
                held = h.ape;
                heldRight = right;
                heldSince = Time.time;
                swung = Vector3.zero;
            }
            Took(i);
            Buzz(node, 0.9f, 0.18f);
            return;
        }

        if (h.dummy != null)
        {
            bool asSecond;
            Wound(h, 0.03f);
            StabHit(h, way);
            if (!h.dummy.Alive || !FreeSlot(out asSecond)) return;
            b.SetAlong(right, along);
            Vector3 eyes = h.dummy.head != null ? h.dummy.head.position - b.At(right, along) : Vector3.up * 0.36f;
            h.dummy.Grab(You, right, eyes);
            if (asSecond)
            {
                secondDummy = h.dummy;
                secondRight = right;
                secondSince = Time.time;
            }
            else
            {
                heldDummy = h.dummy;
                heldRight = right;
                heldSince = Time.time;
                swung = Vector3.zero;
            }
            Took(i);
            Buzz(node, 0.9f, 0.18f);
            return;
        }

        if (h.corpse != null)
        {
            Wound(h, 0.035f);
            StabHit(h, way);
            // carried on the blade (held where it is, against the hand the blade's on)
            int part;
            GillaCorpse c;
            if (GillaCorpse.Nearest(h.world, 0.35f, out c, out part) && c == h.corpse && bodyOf[i] < 0)
            {
                HoldBody(c, part, right, false);
                onBlade[i] = true;
                bladeGoing[i] = 0f;
            }
            Buzz(node, 0.6f, 0.12f);
            return;
        }

        if (h.brain != null)
        {
            if (Time.time < harmAt[i]) return;
            harmAt[i] = Time.time + 0.4f;
            float harm = h.section == GoreSection.Head ? skewerMonsterHarm * 2f : skewerMonsterHarm;
            HarmMonster(h.brain, h.section, h.world, harm);
            StabHit(h, way);
            Buzz(node, 0.7f, 0.12f);
        }
    }

    private void Took(int i)
    {
        onBlade[i] = true;
        bladeGoing[i] = 0f;
    }

    // A free slot for one more (the first, or the second with the first in the other hand).
    private bool FreeSlot(out bool asSecond)
    {
        asSecond = false;
        if (held == null && heldDummy == null) return true;
        if (!HasSecond)
        {
            asSecond = true;
            return true;
        }
        return false;
    }

    // ---- chopping ----------------------------------------------------------------------------------

    private void Chop(SkewerBlades b, bool right, float size)
    {
        int i = right ? 1 : 0;
        if (Time.time < chopAt[i] || b.Drawn(right) < 0.9f) return;
        Vector3 way = b.Way(right);
        Vector3 v = b.TipVelocity(right);
        Vector3 across = v - way * Vector3.Dot(v, way);
        if (across.magnitude < skewerChop * size) return;
        BladeHit h;
        if (!Into(b, right, out h)) return;
        chopAt[i] = Time.time + 0.3f;
        Vector3 swing = across.normalized;
        XRNode node = right ? XRNode.RightHand : XRNode.LeftHand;

        // who it's chopped, and whether you hold them (cut through on the second chop to the same place)
        NetworkApe heldApe = null;
        GillaDummy heldDum = null;
        bool isSecond = false;
        bool theirs = InHand(!right, out heldApe, out heldDum, out isSecond)
            && ((h.ape != null && h.ape == heldApe) || (h.dummy != null && h.dummy == heldDum));
        UnityEngine.Object who = h.ape != null ? (UnityEngine.Object)h.ape : h.dummy != null ? (UnityEngine.Object)h.dummy : h.corpse;
        if (who != chopsOn)
        {
            chopsOn = who;
            for (int k = 0; k < chops.Length; k++) chops[k] = 0;
        }
        int s = (int)h.section;
        int count = s < chops.Length ? ++chops[s] : 1;
        bool through = theirs && count >= 2;
        Wound(h, through ? 0.06f : 0.045f);
        Hit(h.world, swing, (byte)(count >= 2 ? 3 : 2));
        Buzz(node, through ? 1f : 0.7f, through ? 0.25f : 0.12f);
        if (h.brain != null)
        {
            if (Time.time >= harmAt[i])
            {
                harmAt[i] = Time.time + 0.3f;
                HarmMonster(h.brain, h.section, h.world, skewerMonsterHarm * (h.section == GoreSection.Head ? 1.5f : 0.75f));
            }
            return;
        }
        if (!through) return;
        chops[s] = 0;
        if (heldApe != null)
        {
            ChopThrough(heldApe, h.section, isSecond);
        }
        else if (heldDum != null)
        {
            ChopThroughDummy(heldDum, h.section, isSecond);
        }
    }

    private void ChopThrough(NetworkApe ape, GoreSection section, bool isSecond)
    {
        switch (section)
        {
            case GoreSection.Head:
                ape.RPC_Tear((byte)ApePart.Head);
                if (isSecond) AsSecond(HeldDied);
                else HeldDied();
                break;
            case GoreSection.ArmL:
                ape.RPC_Tear((byte)ApePart.ArmL);
                break;
            case GoreSection.ArmR:
                ape.RPC_Tear((byte)ApePart.ArmR);
                break;
            case GoreSection.Torso:
                if (isSecond) AsSecond(RipHeld);
                else RipHeld();
                onBlade[0] = onBlade[1] = true;
                break;
        }
    }

    private void ChopThroughDummy(GillaDummy d, GoreSection section, bool isSecond)
    {
        switch (section)
        {
            case GoreSection.Head:
                d.Tear(ApePart.Head);
                break;
            case GoreSection.ArmL:
                d.Tear(ApePart.ArmL);
                break;
            case GoreSection.ArmR:
                d.Tear(ApePart.ArmR);
                break;
            case GoreSection.Torso:
                if (isSecond) AsSecond(() => RipDummy(d));
                else RipDummy(d);
                onBlade[0] = onBlade[1] = true;
                break;
        }
    }

    // ---- what a blade's in -------------------------------------------------------------------------

    // The first thing (nearest the tip) the blade's in: its section and the nearest of its surface (a chop's cut
    // goes there). Where a stab went in and came out is Pierce's.
    private bool Into(SkewerBlades b, bool right, out BladeHit h)
    {
        h = default(BladeHit);
        bladePoints.Clear();
        for (int k = 0; k < BladeSamples; k++)
        {
            float f = 1f - k * (1f - skewerLowest) / (BladeSamples - 1);
            bladePoints.Add(b.At(right, f));
        }
        Vector3 root = b.Root(right);
        Vector3 from = Local != null && Local.head != null ? Local.head.position : root;
        for (int k = 0; k < bladePoints.Count; k++)
        {
            Vector3 p = bladePoints[k];
            if (Found(p, ref h))
            {
                if (Walled(from, h.world)) return false;
                h.on = p;
                return true;
            }
        }
        return false;
    }

    private bool Found(Vector3 p, ref BladeHit h)
    {
        GoreSection sec;
        Vector3 world;
        Vector3 body;
        Vector3 normal;
        float inside;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (!CanTouch(a) || a.tearing == null) continue;
            if ((a.head.position - p).sqrMagnitude > 4f) continue;
            if (a.Busy && !a.LetGoHere && !a.DownHere && a != held && a != second) continue;
            GillaWounds w = GillaWounds.On(a.tearing);
            if (w != null && w.Surface(p, SkewerReach, out sec, out world, out body, out normal, out inside))
            {
                h.ape = a;
                h.wounds = w;
                h.section = sec;
                h.world = world;
                h.body = body;
                h.normal = normal;
                return true;
            }
        }
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || d.tearing == null) continue;
            if ((d.transform.position - p).sqrMagnitude > 9f) continue;
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w != null && w.Surface(p, SkewerReach, out sec, out world, out body, out normal, out inside))
            {
                h.dummy = d;
                h.wounds = w;
                h.section = sec;
                h.world = world;
                h.body = body;
                h.normal = normal;
                return true;
            }
        }
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null || !c.Woundable) continue;
            if ((c.MiddleNow - p).sqrMagnitude > 9f) continue;
            if (c.Surface(p, SkewerReach, out sec, out world, out body, out normal, out inside))
            {
                h.corpse = c;
                h.section = sec;
                h.world = world;
                h.body = body;
                h.normal = normal;
                return true;
            }
        }
        foreach (MonsterBrain m in MonsterBrain.All)
        {
            if (m == null || m.Dead || m.Puppet) continue;
            CharacterController cc = m.GetComponent<CharacterController>();
            float s = m.transform.lossyScale.y;
            float height = cc != null ? cc.height * s : 1.8f;
            float radius = cc != null ? cc.radius * s * 1.2f : 0.35f;
            Vector3 feet = m.transform.position;
            Vector3 a0 = feet + Vector3.up * radius;
            Vector3 a1 = feet + Vector3.up * Mathf.Max(height - radius, radius);
            Vector3 near = a0 + Vector3.Project(p - a0, Vector3.up);
            float y = Mathf.Clamp(near.y, a0.y, a1.y);
            near.y = y;
            if ((p - near).sqrMagnitude > radius * radius) continue;
            h.brain = m;
            h.section = p.y > feet.y + height * 0.8f ? GoreSection.Head : GoreSection.Torso;
            h.world = p;
            h.normal = (p - near).sqrMagnitude > 1e-6f ? (p - near).normalized : Vector3.up;
            return true;
        }
        return false;
    }

    // Where the blade's line goes into what it found, walked from the hand out, and, gone right through it, where
    // it comes out again, walked from the tip back (by its parts' shapes, GillaWounds.Surface, to a millimetre or
    // so): the wounds go there, not at the surface nearest a point that's deep in them (which, the tip in them,
    // could be on their far side). It rides the blade from where it went in, so it's off the tip when that's
    // passed the tip. Found only touching them (never inside), or in them from the hand: left as found.
    private static void Pierce(SkewerBlades b, bool right, ref BladeHit h)
    {
        h.through = false;
        if (h.brain != null) return;
        Vector3 root = b.Root(right);
        Vector3 tip = b.Tip(right);
        float f;
        if (!FirstIn(root, tip, h, out f) || f <= 0f) return;
        Vector3 enter = Vector3.LerpUnclamped(root, tip, f);
        GoreSection sec;
        Vector3 world;
        Vector3 body;
        Vector3 normal;
        if (!SurfaceOf(h, enter, SkewerReach, out sec, out world, out body, out normal)) return;
        h.section = sec;
        h.world = enter;
        h.body = body;
        h.normal = normal;
        h.on = enter;
        // through: the tip's out of them again, past where it went in
        float back;
        if (In(tip, h) || !FirstIn(tip, enter, h, out back) || back <= 0f) return;
        Vector3 exit = Vector3.LerpUnclamped(tip, enter, back);
        if ((exit - enter).sqrMagnitude < SkewerReach * SkewerReach) return;
        if (!SurfaceOf(h, exit, SkewerReach, out sec, out world, out body, out normal)) return;
        h.through = true;
        h.outSection = sec;
        h.outWorld = exit;
        h.outBody = body;
    }

    // The first point on the way from a to b that's in it (f: how far along, 0 to 1). False: none is.
    private static bool FirstIn(Vector3 a, Vector3 b, BladeHit h, out float f)
    {
        f = 0f;
        if (In(a, h)) return true;
        int steps = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / PierceStep), 4, 64);
        float last = 0f;
        for (int k = 1; k <= steps; k++)
        {
            float t = (float)k / steps;
            if (!In(Vector3.LerpUnclamped(a, b, t), h))
            {
                last = t;
                continue;
            }
            float lo = last;
            float hi = t;
            for (int n = 0; n < PierceHalvings; n++)
            {
                float mid = (lo + hi) * 0.5f;
                if (In(Vector3.LerpUnclamped(a, b, mid), h)) hi = mid;
                else lo = mid;
            }
            f = hi;
            return true;
        }
        return false;
    }

    // Inside what it found (inside one of its parts' shapes, not only near it).
    private static bool In(Vector3 p, BladeHit h)
    {
        GoreSection sec;
        Vector3 world;
        Vector3 body;
        Vector3 normal;
        return SurfaceOf(h, p, 0f, out sec, out world, out body, out normal);
    }

    // What found it, asked of its shapes (a player's or a dummy's wounds, a body's own).
    private static bool SurfaceOf(BladeHit h, Vector3 p, float reach, out GoreSection sec, out Vector3 world, out Vector3 body, out Vector3 normal)
    {
        float inside;
        sec = GoreSection.Torso;
        world = p;
        body = Vector3.zero;
        normal = Vector3.up;
        if (h.wounds != null)
        {
            return h.wounds.Surface(p, reach, out sec, out world, out body, out normal, out inside);
        }
        if (h.corpse != null)
        {
            return h.corpse.Surface(p, reach, out sec, out world, out body, out normal, out inside);
        }
        return false;
    }

    // A point in a body's own space as its wounds take it: on its skin, as a punch's or a pick's is
    // (GillaWounds.Hit: NearestSkin), so it's on the same place on every copy of them.
    private static Vector3 Skin(GillaWounds w, GoreSection section, Vector3 body)
    {
        return w != null ? w.NearestSkin(section, body) : body;
    }

    // ---- what it does ------------------------------------------------------------------------------

    // The wound where it went in and, gone through, where it came out. Never a kill (does 0). A player's and a
    // dummy's go in the body's own space (their RPC_Stab takes nothing else: a world point is refused by their
    // SaneWound, or lands nowhere near them); a body's are put there by RPC_SkewerCorpse (GillaCorpse.OnBody).
    private void Wound(BladeHit h, float radius)
    {
        if (h.ape != null)
        {
            if (h.wounds == null) return;
            h.ape.RPC_Stab((byte)h.section, Skin(h.wounds, h.section, h.body), radius, 0);
            if (h.through) h.ape.RPC_Stab((byte)h.outSection, Skin(h.wounds, h.outSection, h.outBody), radius * 0.8f, 0);
        }
        else if (h.dummy != null)
        {
            if (h.wounds == null) return;
            h.dummy.Stab(h.section, Skin(h.wounds, h.section, h.body), radius, 0);
            if (h.through) h.dummy.Stab(h.outSection, Skin(h.wounds, h.outSection, h.outBody), radius * 0.8f, 0);
        }
        else if (h.corpse != null)
        {
            WoundBody(h.corpse, h.section, h.world, radius);
            if (h.through) WoundBody(h.corpse, h.outSection, h.outWorld, radius * 0.8f);
        }
    }

    private static void WoundBody(GillaCorpse c, GoreSection section, Vector3 world, float radius)
    {
        Vector3 p = c.OnBody(section, world);
        NetworkApe local = NetworkApe.Local;
        if (local != null && local.Object != null && local.Object.Runner && local.Object.Runner.IsRunning)
        {
            local.RPC_SkewerCorpse(c.Id, (byte)section, p, radius);
        }
        else
        {
            c.Stab(section, p, radius);
        }
    }

    private static void HarmMonster(MonsterBrain brain, GoreSection section, Vector3 at, float harm)
    {
        NetworkApe local = NetworkApe.Local;
        if (brain.net != null && brain.net.Live && local != null && local.Object != null && local.Object.Runner && local.Object.Runner.IsRunning)
        {
            local.RPC_SkewerMonster(brain.net.Object.Id, (byte)section, at, harm);
        }
        else
        {
            brain.Stabbed(harm, section, at);
        }
    }

    // Blood and the sound, for everyone (0 in, 1 out, 2 a chop, 3 to the bone, 4 out the far side: blood only).
    private void Hit(Vector3 at, Vector3 way, byte kind)
    {
        NetworkApe local = NetworkApe.Local;
        if (local != null && local.Object != null && local.Object.Runner && local.Object.Runner.IsRunning)
        {
            local.RPC_SkewerHit(at, way, kind);
        }
        else
        {
            SkewerFx.Hit(Blades, at, way, kind);
        }
    }

    // A stab's blood and sound where it went in, and, gone through, its blood out of the far side (no sound: the
    // stab's is enough), as the pick's goes on through (GillaPickaxe.Through).
    private void StabHit(BladeHit h, Vector3 way)
    {
        Hit(h.world, way, 0);
        if (h.through) Hit(h.outWorld, way, 4);
    }
}
