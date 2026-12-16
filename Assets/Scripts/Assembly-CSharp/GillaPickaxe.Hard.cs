// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The Pickaxe monster's pick stabbed in hard (the user: "stabbing them with it hard leave those type of
// wounds from when you punch as a monster"): gone in at HardAt or harder (of the way from pushSpeed to
// hardSpeed: about 3.4 m/s at its point), the wound it leaves in a player, a dummy or a body is a monster's
// punch's, not the pick's own small hole. Its size goes with the stab's own news (radius -1, the wound's
// own size for that part, as a punch's: NetworkApe.RPC_PickStab, GillaDummy.Stab, RPC_BodyStab), so every
// copy of them has it; the punch's burst from it (its spray, its chunks, its sound: GillaWounds.PunchBurst)
// is told by the pick (RPC_PunchBurst) and played on every headset on their copy there. How hard it went in
// every headset knows from RPC_In (hardIn).
// Its scratches (drawn along someone, too slow to go in: Scrapes) are at most ScratchesASecond a second.
using Fusion;
using UnityEngine;

public partial class GillaPickaxe
{
    // How hard it has to go in (0 to 1, as Lands measures it) to leave a punch's wound.
    private const float HardAt = 0.5f;

    // Scratch lines sent a second at most (under the scratch budget every headset keeps for it: 30).
    private const float ScratchesASecond = 24f;

    // How hard it went in this time (0 to 1).
    private float hardIn;

    // When the next scratch line may go.
    private float scratchAt;

    // In hard, and the monster's own pick (Gilla_Item_MonsterPick, on every headset): a punch's wound.
    private bool HardIn
    {
        get { return monsterPick != null && hardIn >= HardAt; }
    }

    // The hole it leaves: a monster's punch's when it went in hard (-1: the wound's own size for the part
    // it's in), else the spike's or the chisel's.
    private float HoleSize()
    {
        if (HardIn)
        {
            return -1f;
        }
        return end != 0 ? chiselRadius : holeRadius;
    }

    // The punch's burst from the wound it's left, for everyone.
    private void PunchesThem()
    {
        if (Live)
        {
            RPC_PunchBurst();
            return;
        }
        PunchBurst();
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_PunchBurst(RpcInfo info = default)
    {
        if (!FromHolder(info, false)) return;
        if (!info.IsInvokeLocal && !GillaNetGuard.Spend(info.Source, GillaNetGuard.Kind.Clang, 4f, 6f)) return;
        PunchBurst();
    }

    // The burst, from where it's in them on this headset's copy of them (in your own body: every copy of
    // you, as a punch on you bursts; the copy that shows pieces is the one that does).
    private void PunchBurst()
    {
        if (on == null || !HardIn)
        {
            return;
        }
        if (into == Into.Body)
        {
            GillaCorpse corpse = GillaCorpse.Find(targetId);
            if (corpse != null && corpse.Woundable)
            {
                GillaWounds hurt = corpse.Hurt;
                if (hurt != null)
                {
                    hurt.PunchBurst(section, corpse.OnBody(section, on.TransformPoint(onLocal)));
                }
            }
            return;
        }
        if (into != Into.Player && into != Into.Dummy)
        {
            return;
        }
        if (into == Into.Player && ape != null && ape == NetworkApe.Local)
        {
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            Dismemberment[] copies = rig != null && rig.tearing != null ? rig.tearing.copies : null;
            if (copies == null)
            {
                return;
            }
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] == null) continue;
                GillaWounds w = GillaWounds.On(copies[i]);
                if (w != null) w.PunchBurst(section, point);
            }
            return;
        }
        if (copy != null)
        {
            GillaWounds w = GillaWounds.On(copy);
            if (w != null) w.PunchBurst(section, point);
        }
    }
}
