// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL of the newest build), not the original source.
// The Pickaxe monster's own pick (fierce; on the monster's arm, OnAnArm) in someone:
//  - going in it cracks (GoneIn: the stab, a punch's thud, a hard buzz);
//  - its harm (HarmsFierce): in the head it kills, elsewhere it counts toward the hits that kill; the third
//    hit on the same one inside 1.5 s bursts them (ThirdQuickHit, BurstsThem: crushed, a blowout of gore);
//  - left in a player a moment it holds them on it (HoldsThem: carried on the monster's hand, NetworkApe.RPC_Grab);
//    twisting or levering it pries at them (Pries, Pry, RPC_Pried: the crack and blood of it, the third pry
//    kills); torn out it throws them off (TearsOut, LetGoOfThem); pulled back out before it holds, it pops
//    out with a shove (Popped);
//  - in your monster's hand, the hand is pinned to it while it's in (PinsHand).
// Several decompiled bodies here lost their vector maths (NEON), marked RECOVERY where guessed.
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
    // The pries this time in; how far it's been twisted and levered toward the next (degrees), and from
    // what turn and lever; when a pry may come next.
    private int pries;
    private float pried;
    private Quaternion pryWas = Quaternion.identity;
    private Vector3 leverWas;
    private bool pryKnown;
    private float pryAt;
    // The deepest the hand's wanted it this time in (m).
    private float wantedMost = float.MinValue;
    // The way they're thrown off it as it comes out.
    private Vector3 letGoGoing;
    // Whether it's a monster's arm's pick (0: not looked yet, 1 yes, -1 no); the monster wearing it.
    private int onAnArm;
    private MonsterAvatar wearer;
    // Who it's landed on lately (their id, when): for the third quick hit.
    private readonly List<(int who, float at)> lately = new List<(int who, float at)>();

    // It holds someone on it.
    public bool HoldsSomeone
    {
        get { return heldOnIt != null; }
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
            if (p == null || p.heldOnIt == null)
            {
                return PlayerRef.None;
            }
            return p.heldOnIt.ownerRef;
        }
    }

    // Whether it's the Pickaxe monster's own pick (on its arm).
    private bool OnAnArm
    {
        get
        {
            if (onAnArm == 0)
            {
                MonsterPick mp;
                onAnArm = TryGetComponent<MonsterPick>(out mp) ? 1 : -1;
            }
            return onAnArm > 0;
        }
    }

    // Whether a monster's pick may harm that ape here.
    // RECOVERY: unsure — the build's body was cut short by the decompile after checking the ape, you
    // (NetworkApe.Local) and your runner; the rest (someone else's ape, a safe place, out of the round) is
    // the old project's.
    private static bool MayHarm(NetworkApe a)
    {
        NetworkApe you = NetworkApe.Local;
        if (a == null || you == null || a == you || a.IsMonster || a.head == null) return false;
        if (!MonsterPlayer.SandboxLets(a)) return false;
        GillaModeRound round = GillaModeRound.Current;
        return round == null || !round.IsOut(a.Owner);
    }

    // It's gone into someone, this hard: a fresh time in, and the crack of it.
    private void GoneIn(Vector3 hole, float hard)
    {
        pryAt = 0f;
        pryKnown = false;
        holdTried = false;
        wantedMost = float.MinValue;
        // RECOVERY: unsure — the build doesn't visibly reset these here; a fresh time in starts them over.
        killed = false;
        pries = 0;
        pried = 0f;
        letGoGoing = Vector3.zero;
        float h = Mathf.Clamp01(hard);
        AudioClip[] clips = section != GoreSection.Head ? stabSounds : skullSounds;
        Sfx.Play(clips, hole, h * 0.25f + 0.75f, 0.72f, 0.82f);
        GillaGoreAssets g = Gore;
        if (g != null)
        {
            Sfx.Play(g.punchSounds, hole, h * 0.4f + 0.6f, 0.62f, 0.75f);
        }
        Buzz(1f, h * 0.14f + 0.16f);
    }

    // Its harm, as a fierce pick: the head kills; elsewhere it counts (a dummy's stab marked a fierce
    // pick's); the third quick hit bursts them instead.
    private void HarmsFierce()
    {
        if (ThirdQuickHit() && BurstsThem())
        {
            return;
        }
        float radius = end != 0 ? chiselRadius : holeRadius;
        byte does = section != GoreSection.Head ? Counts : Kills;
        if (into == Into.Player)
        {
            if (ape != null)
            {
                ape.RPC_PickStab((byte)section, point, radius, does, NetworkApe.PickIn, Vector3.zero);
                killed = section == GoreSection.Head;
            }
        }
        else if (into == Into.Dummy)
        {
            if (dummy != null)
            {
                dummy.Stab(section, point, radius, (byte)(does | 16));
            }
        }
        else if (into == Into.Body)
        {
            BodyChunk();
        }
        if (Live)
        {
            RPC_Bled();
        }
        else
        {
            Bled();
        }
    }

    // Whether this hit's the third on the same one inside 1.5 s (then they're forgotten).
    private bool ThirdQuickHit()
    {
        int who;
        if (into == Into.Body)
        {
            who = targetId;
        }
        else if (into == Into.Dummy)
        {
            if (dummy == null) return false;
            who = dummy.BodyId;
        }
        else if (into == Into.Player)
        {
            who = targetId;
        }
        else
        {
            return false;
        }
        if (who == int.MinValue)
        {
            return false;
        }
        float now = Time.time;
        lately.RemoveAll(h => now - h.at > 1.5f);
        int before = 0;
        foreach ((int who, float at) h in lately)
        {
            if (h.who == who) before++;
        }
        if (before >= 2)
        {
            lately.RemoveAll(h => h.who == who);
            return true;
        }
        lately.Add((who, now));
        return false;
    }

    // The third quick hit: they're crushed where it is (a blowout of gore), and it comes out of them.
    private bool BurstsThem()
    {
        if (on == null)
        {
            return false;
        }
        Vector3 hole = on.TransformPoint(onLocal);
        Vector3 inward = transform.rotation * Along(end);
        if (into == Into.Player)
        {
            if (ape == null || copy == null) return false;
            Vector3 way = CrushHammer.WayOn(GillaWounds.On(copy), section, point, inward);
            ape.RPC_PickBurst((byte)section, point, way);
        }
        else if (into == Into.Dummy)
        {
            if (dummy == null || dummy.tearing == null) return false;
            Blows(hole, -inward);
            Vector3 way = CrushHammer.WayOn(GillaWounds.On(dummy.tearing), section, point, inward);
            dummy.Crush(section, point, way);
        }
        else if (into == Into.Body)
        {
            GillaCorpse c = GillaCorpse.Find(targetId);
            if (c == null) return false;
            GillaWounds w = c.Punchable;
            if (w == null) return false;
            Vector3 p = c.OnBody(section, hole);
            Vector3 way = CrushHammer.WayOn(w, section, p, inward);
            Blows(hole, -inward);
            if (Live)
            {
                NetworkApe you = NetworkApe.Local;
                if (you != null && you.Object != null && you.Object.IsValid)
                {
                    you.RPC_CrushCorpse(targetId, (byte)section, p, way);
                }
            }
            else
            {
                GillaCorpse.Crush(targetId, section, p, way);
            }
        }
        else
        {
            return false;
        }
        killed = true;
        Buzz(1f, 0.4f);
        ComesOut(false);
        return true;
    }

    // A chunk punched out of the body it's in (everyone's copy).
    private void BodyChunk()
    {
        GillaCorpse c = GillaCorpse.Find(targetId);
        if (c == null || !c.Woundable || on == null)
        {
            return;
        }
        Vector3 p = c.OnBody(section, on.TransformPoint(onLocal));
        if (Live)
        {
            NetworkApe you = NetworkApe.Local;
            if (you != null && you.Object != null && you.Object.IsValid)
            {
                you.RPC_PunchCorpse(targetId, (byte)section, p);
            }
            return;
        }
        GillaCorpse.PunchBite(targetId, section, p);
    }

    // A blowout from the hole (way: out of it), for everyone.
    private void Blows(Vector3 at, Vector3 way)
    {
        if (Live)
        {
            RPC_Blowout(at, way);
            return;
        }
        Blowout(at, way);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Blowout(Vector3 at, Vector3 way, RpcInfo info = default)
    {
        if (!Fine(at) || !Fine(way)) return;
        Blowout(at, way);
    }

    // The blowout itself: gore thrown out of the hole (where it is on this headset's copy).
    private void Blowout(Vector3 at, Vector3 way)
    {
        if (on != null)
        {
            at = on.TransformPoint(onLocal);
        }
        GillaWounds.Blowout(at, way, 1f);
    }

    // Held in someone by the hand: the hold taken once it's been in a moment; pulled back out before it
    // holds, it pops out; held, a twist or a lever pries. True when it's out of them.
    private bool Fiercely(float wanted, Vector3 went, Vector3 wants, Quaternion handTurn, float most)
    {
        if (!item.Mine)
        {
            return false;
        }
        float since = Time.time - stuckAt;
        // RECOVERY: unsure — how the deepest wanted is kept (a phi the decompile lost): from 0.15 s in.
        if (wantedMost < wanted && since >= 0.15f)
        {
            wantedMost = wanted;
        }
        if (heldOnIt == null)
        {
            if (wantedMost - wanted > 0.03f)
            {
                Popped();
                return true;
            }
            HoldsThem(since);
            return false;
        }
        // their monster player doesn't take them (refused, or let go of on their side): they aren't held
        if (MonsterPlayer.NotTaking(heldOnIt, heldOnSince))
        {
            NetworkApe a = heldOnIt;
            heldOnIt = null;
            if (a != null && a.drawn != null)
            {
                a.drawn.LetGo(a.head != null ? a.head.position : a.transform.position, Vector3.zero);
            }
            return false;
        }
        Pries(went, wants, handTurn, most);
        return into == Into.Nothing;
    }

    // Pulled back out of someone it doesn't hold: it pops out with a shove.
    private void Popped()
    {
        if (on != null && !killed)
        {
            Vector3 way = on.TransformDirection(axisOn);
            way = way.sqrMagnitude > 1e-10f ? way.normalized : Vector3.zero;
            // RECOVERY: unsure — the shove's size (vector maths lost): out of them and up, 0.9 + a bit with
            // how hard it went in.
            Vector3 shove = (-way * 0.9f + Vector3.up * 0.35f) * (Mathf.Clamp01(hardIn) + 1f);
            if (into == Into.Player)
            {
                KillCam cam = KillCam.Local;
                int most = cam != null ? cam.punchesToKill : 3;
                if (ape != null && ape.Punches < most && ape.HolderNow == PlayerRef.None)
                {
                    ape.RPC_PickStab((byte)section, point, 0f, JustHurts, 3, shove);
                }
            }
            else if (into == Into.Dummy && dummy != null && dummy.Alive)
            {
                dummy.Shove(shove);
            }
        }
        ComesOut(false);
    }

    // Twisted about its spike, or levered round: enough of it (25 degrees) is a pry, at most three a second.
    private void Pries(Vector3 went, Vector3 wants, Quaternion handTurn, float most)
    {
        if (on == null || into == Into.Monster)
        {
            return;
        }
        float dt = Time.deltaTime;
        Vector3 axis = transform.rotation * Along(end);
        if (!pryKnown)
        {
            if (dt <= 0f) return;
            pryKnown = true;
            pryWas = handTurn;
            leverWas = wants;
            return;
        }
        // RECOVERY: unsure — the twist and lever maths (NEON, mostly lost): the twist about the spike since
        // last time, and how far the hand's wanted lever has swung, each in degrees, both counted.
        float twist = Mathf.Abs(TwistAbout(handTurn * Quaternion.Inverse(pryWas), axis));
        float lever = Vector3.Angle(leverWas, wants);
        float add = twist + lever;
        if (add > 0f)
        {
            pried = Mathf.Min(pried + add, 50f);
        }
        pryWas = handTurn;
        leverWas = wants;
        if (pried < 25f || Time.time < pryAt)
        {
            return;
        }
        pried -= 25f;
        pryAt = Time.time + 0.3333333f;
        Pry();
    }

    // How far q turns about axis (degrees, -180 to 180).
    private static float TwistAbout(Quaternion q, Vector3 axis)
    {
        float d = q.x * axis.x + q.y * axis.y + q.z * axis.z;
        float angle = 2f * Mathf.Atan2(d, q.w) * Mathf.Rad2Deg;
        angle -= Mathf.Floor(angle / 360f) * 360f;
        if (angle > 180f)
        {
            angle -= 360f;
        }
        return angle;
    }

    // A pry: it hurts them (the third kills a player), for everyone to see and hear.
    private void Pry()
    {
        if (on == null)
        {
            return;
        }
        pries++;
        bool kills = pries > 2;
        if (into == Into.Player)
        {
            if (ape != null && !killed)
            {
                ape.RPC_PickStab((byte)section, point, 0.06f, (byte)(kills ? Kills : JustHurts), 1, Vector3.zero);
                killed = kills;
            }
        }
        else if (into == Into.Dummy)
        {
            if (dummy != null)
            {
                // RECOVERY: unsure — the dummy's does byte on the third pry (a register lost): a fierce kill.
                dummy.Stab(section, point, 0.06f, (byte)(kills ? (Kills | 16) : 16));
            }
        }
        else if (into == Into.Body)
        {
            BodyChunk();
        }
        if (Live)
        {
            RPC_Pried();
        }
        else
        {
            Pried();
        }
        Buzz(1f, 0.14f);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Pried(RpcInfo info = default)
    {
        Pried();
    }

    // A pry heard and seen: blood out of the hole, the wet tear of it.
    private void Pried()
    {
        if (on == null)
        {
            return;
        }
        Vector3 hole = on.TransformPoint(onLocal);
        Vector3 way = -(transform.rotation * Along(end));
        BloodAt(hole, way, 1.4f, 18, 2, true);
        Sfx.Play(pullSounds, hole, loudness * 0.85f + 0.15f, 0.7f, 0.85f);
        GillaGoreAssets g = Gore;
        if (g != null)
        {
            Sfx.Play(g.ripSounds, hole, 0.75f, 0.8f, 0.95f);
        }
    }

    // Whether it takes hold of them now (in a player alive, a moment in, not by the head of one already
    // beaten, nobody else has them, and they may be caught): carried on the monster's hand.
    private bool HoldsThem(float since)
    {
        if (holdTried || heldOnIt != null || killed || into != Into.Player || ape == null || ape.head == null)
        {
            return false;
        }
        if (since < 0.15f)
        {
            return false;
        }
        if (!item.Bound && item.Hand < 0)
        {
            return false;
        }
        holdTried = true;
        KillCam cam = KillCam.Local;
        if (cam != null && ape.Punches >= cam.punchesToKill)
        {
            return false;
        }
        NetworkApe you = NetworkApe.Local;
        if (you == null)
        {
            return false;
        }
        // Not one already in either of your hands.
        MonsterPlayer mp = MonsterPlayer.Local;
        if (mp != null && (mp.HeldIn(true) == ape.ownerRef || mp.HeldIn(false) == ape.ownerRef))
        {
            return false;
        }
        Transform grip = Grip();
        if (grip == null)
        {
            return false;
        }
        if (ape.HolderNow != PlayerRef.None || ape.Busy || !ape.DownHere || ape.LetGoHere)
        {
            return false;
        }
        // RECOVERY: unsure — the build checks HeldIn(right) against None here; read as: your pick hand already has someone.
        if (mp != null && mp.HeldIn(true) != PlayerRef.None)
        {
            return false;
        }
        if (!MonsterPlayer.CanTouch(ape, false) || !ape.HarmableBy(you.ownerRef))
        {
            return false;
        }
        Vector3 eyes = ape.head.position - grip.position;
        if (eyes.sqrMagnitude > 2.5f * 2.5f)
        {
            return false;
        }
        // The last argument: when you saw them (NetworkApe.CatchSeen), for their catch check.
        ape.RPC_Grab(you.ownerRef, true, eyes, ape.CatchSeen());
        if (ape.drawn != null)
        {
            ape.drawn.Take(grip);
        }
        heldOnIt = ape;
        heldOnSince = Time.time;
        Buzz(0.9f, 0.15f);
        return true;
    }

    // Off it: thrown off with velocity, or (died) let go of where they hang, their body to be made there.
    private void LetGoOfThem(Vector3 velocity, bool died = false)
    {
        NetworkApe a = heldOnIt;
        heldOnIt = null;
        if (a == null || a.head == null)
        {
            return;
        }
        // RECOVERY: unsure — the rest of the build's body was lost after its online check; the old project's
        // release is kept.
        Vector3 v = died ? Vector3.zero : Vector3.ClampMagnitude(velocity, 12f);
        if (a.Object != null && a.Object.IsValid)
        {
            a.RPC_Release(a.head.position, v);
        }
        if (a.drawn != null)
        {
            a.drawn.LetGo(a.head.position, v);
        }
    }

    // Torn out of them by the hand: it rips (a player with a pry in them dies), they're thrown on.
    private void TearsOut()
    {
        if (on == null)
        {
            return;
        }
        int p = pries;
        // thrown off the way the hand was going, and up a little (at most 12 m/s)
        Vector3 v = handGoing + Vector3.up * 1.5f;
        if (v.sqrMagnitude > 144f)
        {
            v = v / Mathf.Sqrt(v.sqrMagnitude / 144f);
        }
        if (into == Into.Player)
        {
            if (ape != null && !killed)
            {
                ape.RPC_PickStab((byte)section, point, 0.085f, (byte)(p > 0 ? Kills : JustHurts), NetworkApe.PickTorn, Vector3.zero);
                killed = p > 0;
            }
            if (heldOnIt != null)
            {
                if (p < 1)
                {
                    letGoGoing = v;
                }
                else
                {
                    LetGoOfThem(Vector3.zero, true);
                }
            }
        }
        else if (into == Into.Dummy)
        {
            if (dummy != null)
            {
                dummy.Stab(section, point, 0.085f, (byte)(p < 1 ? 16 : 18));
                if (dummy.Alive)
                {
                    dummy.Shove(v);
                }
            }
            letGoGoing = v;
        }
        else if (into == Into.Body)
        {
            BodyChunk();
        }
        if (Live)
        {
            RPC_Pried();
        }
        else
        {
            Pried();
        }
        Buzz(1f, 0.3f);
    }

    private void OnDisable()
    {
        // gone with someone on it: they're let go of where they are
        if (heldOnIt != null && item != null)
        {
            LetGoOfThem(Vector3.zero, false);
        }
    }

    // In your monster's hand while it's in someone: the hand's pinned to the pick.
    private void PinsHand()
    {
        if (into == Into.Nothing || !OnAnArm)
        {
            return;
        }
        MonsterAvatar m = Wearer();
        if (m != null)
        {
            m.PinRight(transform.position, transform.rotation);
        }
    }

    // The monster whose arm it's on (its body, the one following it), if it's yours.
    private MonsterAvatar Wearer()
    {
        if (!item.Bound || item.Follow == null)
        {
            return null;
        }
        if (wearer == null || wearer.transform != item.Follow)
        {
            wearer = item.Follow.GetComponentInParent<MonsterAvatar>();
        }
        if (wearer != null)
        {
            return MonsterPick.For(wearer.entry) ? wearer : null;
        }
        // RECOVERY: unsure — otherwise the build finds its holder's monster through its GillaItemNet's HeldBy
        // (NetworkApe.MonsterBody).
        GillaItemNet net = item.Net;
        if (net == null || !net.Live || net.HeldBy == PlayerRef.None)
        {
            return null;
        }
        NetworkApe a = NetworkApe.Find(net.HeldBy);
        return a != null ? a.MonsterBody : null;
    }

    // What it's held by: the monster's right grip, else what it follows.
    private Transform Grip()
    {
        MonsterAvatar m = Wearer();
        if (m != null)
        {
            Transform g = m.Grip(true);
            if (g != null)
            {
                return g;
            }
        }
        return item.Follow;
    }
}
