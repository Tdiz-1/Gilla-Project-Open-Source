// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// What each player has killed as a monster (GillaMonsterKills), for the sandbox's board (GillaLeaderboard): the
// owner sends their counts with their level (SendKills, from CopyLocalRig), the others read them here.
// And who killed you: your own ape notes who last held you or got a hit through its checks (NoteHarm, from
// Harms / Holds in NetworkApe.Guard, and the holder each tick); as you die (KillCam.Dying) that player is told
// (TellKiller -> RPC_YouKilled on their ape), once a death, if they're a monster player. A map's monster
// (MonsterBrain), a fall or a door with no player's hit a moment before, is nobody's kill.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    // A hit or a hold this long before you die (s) makes it theirs: thrown and slammed, knocked down and finished.
    private const float KilledWithin = 5f;
    // The killer's side: a kill's news is taken this long after you stopped being a monster (s; it comes after
    // the victim's gore), and once a second at most from any one player.
    private const float MonsterGrace = 5f;
    private const float KillNewsEvery = 1f;

    [Networked] private int DummyKills { get; set; }
    [Networked] private int PlayerKills { get; set; }

    private PlayerRef harmedBy = PlayerRef.None;
    private float harmedAt = -100f;
    private float monsterAt = -100f;
    private static readonly Dictionary<PlayerRef, float> killNews = new Dictionary<PlayerRef, float>();

    public int DummiesKilled
    {
        get { return Live ? DummyKills : 0; }
    }

    public int PlayersKilled
    {
        get { return Live ? PlayerKills : 0; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetKills()
    {
        killNews.Clear();
    }

    // The owner's counts (GillaAnonymous: none while it's on, as its level's made up).
    private void SendKills()
    {
        bool hide = GillaAnonymous.On;
        DummyKills = hide ? 0 : GillaMonsterKills.Dummies;
        PlayerKills = hide ? 0 : GillaMonsterKills.Players;
        if (MonsterPlayer.IsMonster)
        {
            monsterAt = Time.time;
        }
        // held (a monster's hand or blade): theirs, if you die in it or just after they throw you
        if (!Holder.IsNone)
        {
            NoteHarm(Holder);
        }
    }

    // A hit or a hold on your own ape from that player got through: if you die soon, it was them.
    private void NoteHarm(PlayerRef from)
    {
        if (!Live || from.IsNone || !Object.HasStateAuthority || from == Object.StateAuthority)
        {
            return;
        }
        harmedBy = from;
        harmedAt = Time.time;
    }

    // You're dying (GillaMonsterKills, on KillCam.Dying): the monster player who did it is told.
    internal void TellKiller()
    {
        if (!Live || !Object.HasStateAuthority)
        {
            return;
        }
        PlayerRef by = harmedBy;
        bool recent = Time.time - harmedAt <= KilledWithin;
        harmedBy = PlayerRef.None;
        harmedAt = -100f;
        KillCam cam = KillCam.Local;
        if (cam != null && cam.Killer != null)
        {
            return;   // a map's monster's (MonsterBrain): nobody's kill
        }
        if (by.IsNone || !recent)
        {
            return;
        }
        NetworkApe killer = Find(by);
        if (killer == null || killer == this || !killer.Live || !killer.IsMonster)
        {
            return;
        }
        killer.RPC_YouKilled();
    }

    // To your ape, from a player who's just died: you killed them as a monster.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_YouKilled(RpcInfo info = default)
    {
        if (info.IsInvokeLocal || info.Source.IsNone)
        {
            return;   // never your own
        }
        if (!Live || !Object.HasStateAuthority || GillaPeerCheck.Ignored(info))
        {
            return;
        }
        if (!MonsterPlayer.IsMonster && Time.time - monsterAt > MonsterGrace)
        {
            return;
        }
        NetworkApe victim = Find(info.Source);
        if (victim == null || victim == this)
        {
            return;
        }
        float now = Time.unscaledTime;
        float last;
        if (killNews.TryGetValue(info.Source, out last) && now - last < KillNewsEvery)
        {
            GillaNetGuard.Ignore(this, "kills, too often", 2);
            return;
        }
        if (killNews.Count > 256) killNews.Clear();   // players come and go; never let it grow
        killNews[info.Source] = now;
        GillaMonsterKills.KilledPlayer();
    }
}
