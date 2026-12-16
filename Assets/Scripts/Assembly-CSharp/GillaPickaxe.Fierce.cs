// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The Pickaxe monster's pick in someone (the newer build's fierce pick), on top of the pickaxe's own going in:
//  - its stab (HarmsFierce, NetworkApe.RPC_PickStab): in the head it kills; anywhere else it counts
//    toward the hits that kill, and left in them a moment they're held on it (HoldsThem, PinsHand:
//    carried on your pick hand, as a grab carries them) till it comes out (LetGoOfThem: thrown off it
//    with your hand's speed, or let go of dead);
//  - held on it, twisting the pick about its spike or levering it hard past where it gives pries at
//    them (Pry, RPC_Pried: the crack and the blood of it); the second pry tears it out of them with a
//    blowout of gore (TearsOut, RPC_Blowout, GillaWounds.Blowout), and that kills them;
//  - the third hit that lands on someone within a moment of the first bursts them (ThirdQuickHit,
//    BurstsThem, NetworkApe.RPC_PickBurst: broken into chunks).
// Only where they may be harmed (MayHarm: someone else's ape, no monster, not in a safe place nor out
// of the round); their own headset judges it again (NetworkApe.HarmableBy).
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class GillaPickaxe
{
    // Who's held on it (it's in them, alive), since when; the hold's been tried this time in.
    private NetworkApe heldOnIt;
    private float heldOnSince;
    private bool holdTried;
    // This time in, it's killed them.
    private bool killed;
    // The pries this time in; the pick's turn when the twist's measured from; the last pry; how far the
    // hand wants it levered (degrees off the way it went in) against how far it gives, and a lever
    // that's already counted.
    private int pries;
    private Quaternion pryWas = Quaternion.identity;
    private bool pryKnown;
    private float pryAt = -10f;
    private float leverWanted;
    private float leverGives = 90f;
    private bool leverPrying;
    // Who it's landed on lately (their id, when): for the third quick hit.
    private readonly List<(int who, float at)> lately = new List<(int who, float at)>(8);

    // In someone this long (s), they're held on it (a jab in and out isn't a hold).
    private const float HoldsAfter = 0.35f;
    // Three hits on someone inside this (s): the third bursts them.
    private const float QuickHits = 2.5f;
    // A twist this far about its spike (degrees) is a pry; so is levering it this much past where it gives.
    private const float PryTwist = 55f;
    private const float PryLever = 22f;
    private const int PriesToTear = 2;
    // A pry can't follow another closer than this (s).
    private const float PryEvery = 0.3f;
    // With no word from their headset that they're held after this long (s), they aren't.
    private const float NeverHeldAfter = 3f;

    // It holds someone on it.
    public bool HoldsSomeone
    {
        get { return heldOnIt != null; }
    }

    // It's in something (someone, a body, a monster).
    public bool StuckIn
    {
        get { return into != Into.Nothing; }
    }

    // How many times it's been pried this time in.
    public int PriesSoFar
    {
        get { return pries; }
    }

    // Who's held on your monster's pick (None: nobody).
    public static PlayerRef HeldOnYours
    {
        get
        {
            GillaPickaxe p = MonsterPick.Yours;
            return p != null && p.heldOnIt != null ? p.heldOnIt.ownerRef : PlayerRef.None;
        }
    }

    // Whether a monster's pick may harm that ape here.
    private static bool MayHarm(NetworkApe a)
    {
        if (a == null || a.IsLocal || a.IsMonster || a.head == null) return false;
        if (!MonsterPlayer.SandboxLets(a)) return false;
        GillaModeRound round = GillaModeRound.Current;
        return round == null || !round.IsOut(a.Owner);
    }

    // A fresh time in: nothing held, nothing pried.
    private void FreshIn()
    {
        heldOnIt = null;
        holdTried = false;
        killed = false;
        pries = 0;
        pryKnown = false;
        leverWanted = 0f;
        leverPrying = false;
    }

    // Its stab in someone, as a fierce pick: the head, it kills; elsewhere it counts (unless it's the
    // third quick hit: they burst). In hard, its wound's a monster's punch's (HoleSize). True when it left
    // its wound in them.
    private bool HarmsFierce()
    {
        if (!MayHarm(ape)) return false;
        if (ThirdQuickHit() && BurstsThem()) return false;
        float radius = HoleSize();
        Vector3 going = transform.rotation * Along(end);
        byte does = section == GoreSection.Head ? Kills : Counts;
        ape.RPC_PickStab((byte)section, point, radius, does, NetworkApe.PickIn, going);
        if (does == Kills)
        {
            killed = true;
            Buzz(1f, 0.2f);
        }
        return true;
    }

    // Whether this landing's the third on them inside QuickHits (the landings are kept as they come).
    private bool ThirdQuickHit()
    {
        float now = Time.time;
        for (int i = lately.Count - 1; i >= 0; i--)
        {
            if (now - lately[i].at > QuickHits) lately.RemoveAt(i);
        }
        int n = 1;
        for (int i = 0; i < lately.Count; i++)
        {
            if (lately[i].who == targetId) n++;
        }
        if (lately.Count >= 8) lately.RemoveAt(0);
        lately.Add((targetId, now));
        return n >= 3;
    }

    // The third quick hit: they burst (broken into chunks on their own headset; a blowout here).
    private bool BurstsThem()
    {
        if (ape == null) return false;
        Vector3 way = handGoing.sqrMagnitude > 0.25f ? handGoing * 1.6f : transform.rotation * Along(end) * 5f;
        ape.RPC_PickBurst((byte)section, point, way);
        killed = true;
        for (int i = lately.Count - 1; i >= 0; i--)
        {
            if (lately[i].who == targetId) lately.RemoveAt(i);
        }
        BodyChunk();
        return true;
    }

    // The burst, felt and heard in your hand.
    private void BodyChunk()
    {
        Vector3 at = on != null ? on.TransformPoint(onLocal) : transform.position;
        GillaPull.WetSnap(at);
        Sfx.Play(stabSounds, at, loudness, 0.7f, 0.8f);
        Buzz(1f, 0.25f);
    }

    // Whether it holds them now: in someone alive (not just killed), not by the head, a while in, and
    // nobody else has them.
    private bool HoldsThem(float since)
    {
        if (into != Into.Player || ape == null || killed || section == GoreSection.Head) return false;
        if (since < HoldsAfter || !MayHarm(ape)) return false;
        if (ape.Drawn != null && ape.Drawn.InHand) return false;
        GillaCorpse c = GillaCorpse.Find(ape.owner);
        return c == null || !c.Has(0) || Time.time - c.MadeAt > 3f;
    }

    // They're held on it: carried on the hand that has it (NetworkApe.RPC_Grab, as a grab carries them),
    // drawn there on your screen.
    private void PinsHand()
    {
        Transform hand = Grip();
        NetworkApe you = NetworkApe.Local;
        if (hand == null || ape == null || ape.head == null || you == null) return;
        Vector3 off = ape.head.position - hand.position;
        ape.RPC_Grab(you.ownerRef, item.Hand == 1, off);
        if (ape.drawn != null)
        {
            ape.drawn.Take(hand, off);
        }
        heldOnIt = ape;
        heldOnSince = Time.time;
        pries = 0;
        pryKnown = false;
        Buzz(0.7f, 0.12f);
    }

    // The hand that has it (the monster's grip, else your hand).
    private Transform Grip()
    {
        MonsterPlayer m = MonsterPlayer.Local;
        if (m != null && MonsterPlayer.IsMonster && item.Hand >= 0)
        {
            return m.HoldPoint(item.Hand == 1);
        }
        return transform;
    }

    // Off it: thrown off with velocity, or (died) their body's left to be made where they hang.
    private void LetGoOfThem(Vector3 velocity, bool died)
    {
        NetworkApe a = heldOnIt;
        heldOnIt = null;
        if (a == null || a.head == null) return;
        if (died)
        {
            if (a.drawn != null)
            {
                Transform hand = Grip();
                if (hand != null) a.drawn.Take(hand, 1.5f);
            }
            return;
        }
        Vector3 v = Vector3.ClampMagnitude(velocity, 12f);
        if (a.Object != null && a.Object.IsValid)
        {
            a.RPC_Release(a.head.position, v);
        }
        if (a.drawn != null)
        {
            a.drawn.LetGo(a.head.position, v);
        }
    }

    // Held on it: the hold asked for once it's been in them a moment; twisting or levering pries.
    // True when it tore out of them (nothing's in them any more).
    private bool Holding(float dt)
    {
        if (!fierce || !byMonster || !item.Mine) return false;
        if (heldOnIt != null && (heldOnIt != ape || !MayHarm(heldOnIt)))
        {
            LetGoOfThem(handGoing, false);
            return false;
        }
        // their headset never said they're held (it refused): they aren't
        NetworkApe you = NetworkApe.Local;
        if (heldOnIt != null && Time.time - heldOnSince > NeverHeldAfter && you != null && heldOnIt.HolderNow != you.ownerRef)
        {
            LetGoOfThem(Vector3.zero, false);
            return false;
        }
        if (heldOnIt == null)
        {
            if (!holdTried && harmed && HoldsThem(Time.time - stuckAt))
            {
                holdTried = true;
                PinsHand();
            }
            return false;
        }
        return PryCheck();
    }

    // A pry: the pick twisted about its spike from where the last pry left it, or levered hard past
    // where it gives.
    private bool PryCheck()
    {
        Quaternion r = transform.rotation;
        if (!pryKnown)
        {
            pryKnown = true;
            pryWas = r;
            return false;
        }
        Vector3 axis = r * Along(end);
        float twist = Mathf.Abs(TwistAbout(r * Quaternion.Inverse(pryWas), axis));
        bool lever = leverWanted > leverGives + PryLever;
        bool pry = twist >= PryTwist || (lever && !leverPrying);
        leverPrying = lever;
        if (!pry || Time.time - pryAt < PryEvery) return false;
        pryWas = r;
        return Pry();
    }

    // How far q turns about axis (degrees, signed by the axis).
    private static float TwistAbout(Quaternion q, Vector3 axis)
    {
        if (axis.sqrMagnitude < 1e-8f) return 0f;
        axis.Normalize();
        Vector3 v = new Vector3(q.x, q.y, q.z);
        Vector3 p = Vector3.Project(v, axis);
        float m = Mathf.Sqrt(p.sqrMagnitude + q.w * q.w);
        if (m < 1e-6f) return 0f;
        float w = Mathf.Clamp(q.w / m, -1f, 1f);
        float angle = 2f * Mathf.Acos(w) * Mathf.Rad2Deg;
        if (angle > 180f) angle -= 360f;
        return Vector3.Dot(p, axis) < 0f ? -angle : angle;
    }

    // A pry, for everyone to see and hear; the last of them tears it out. True when it did.
    private bool Pry()
    {
        pries++;
        pryAt = Time.time;
        if (Live)
        {
            RPC_Pried();
        }
        else
        {
            Pried();
        }
        if (pries < PriesToTear) return false;
        TearsOut();
        return true;
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Pried(RpcInfo info = default)
    {
        if (!FromHolder(info, false)) return;
        if (!info.IsInvokeLocal && !GillaNetGuard.Spend(info.Source, GillaNetGuard.Kind.Clang, 4f, 6f)) return;
        Pried();
    }

    // A pry heard and seen: the wet crack of it and blood out of the hole.
    private void Pried()
    {
        if (on == null) return;
        Vector3 hole = on.TransformPoint(onLocal);
        Vector3 way = -(transform.rotation * Along(end));
        GillaPull.WetSnap(hole);
        Sfx.Play(slideSounds, hole, 0.9f * loudness, 0.75f, 0.9f);
        BloodAt(hole, way, 1.2f, 18, 2, true);
        Buzz(0.8f, 0.1f);
    }

    // Pried enough: it tears out of them in a blowout of gore, and that kills them.
    private void TearsOut()
    {
        if (on == null) return;
        Vector3 hole = on.TransformPoint(onLocal);
        Vector3 inward = transform.rotation * Along(end);
        if (ape != null && MayHarm(ape))
        {
            float radius = (end != 0 ? chiselRadius : holeRadius) * 3f;
            ape.RPC_PickStab((byte)section, point, radius, Kills, NetworkApe.PickTorn, inward);
            killed = true;
        }
        Blowout(hole, -inward);
        LetGoOfThem(Vector3.zero, killed);
        ComesOut(true);
    }

    // A blowout from the hole (way: out of it), for everyone.
    private void Blowout(Vector3 at, Vector3 way)
    {
        if (Live)
        {
            RPC_Blowout(at, way);
            return;
        }
        Blows(at, way);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Blowout(Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!FromHolder(info, false) || !ByIt(at) || float.IsNaN(way.x + way.y + way.z)) return;
        if (!info.IsInvokeLocal && !GillaNetGuard.Spend(info.Source, GillaNetGuard.Kind.Clang, 4f, 6f)) return;
        Blows(at, Vector3.ClampMagnitude(way, 1f));
    }

    // The blowout itself: gore thrown out of the hole, the pick's tearing sound, a hard buzz.
    private void Blows(Vector3 at, Vector3 way)
    {
        GillaWounds.Blowout(at, way, 1f);
        Sfx.Play(pullSounds, at, loudness, 0.75f, 0.85f);
        Buzz(1f, 0.2f);
    }

    private void OnDisable()
    {
        // gone from your hand with someone on it: they're let go of where they are
        if (heldOnIt != null) LetGoOfThem(Vector3.zero, false);
    }
}
