// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// What you've killed as a monster (the user, 2026-12-16: "change the leaderboard in sandbox instead of level it
// should show the amount of dummy and real player you have killed and stuff as monster"): the dummies and the
// players, kept on this headset (PlayerPrefs, as GillaLevel keeps your XP) and sent with your level
// (NetworkApe.DummiesKilled / PlayersKilled), so the sandbox's board (GillaLeaderboard) shows everyone's.
//  - a dummy: whatever your monster does to it that can kill it marks it yours for a moment (Struck: called by
//    MonsterPlayer and CrushHammer as they hit it; and every frame the dummies in your monster's hands, so a throw,
//    a slam, a smash, a rip, a bite or a blade through one in your hand count). If it dies while it's marked, that's
//    one, once. The hit's sent from your headset only, so only yours marks it: nobody else counts your kill.
//  - a player: their own headset says who killed them, once a death (NetworkApe.TellKiller: who held them or last
//    hurt them a moment before), and tells that player if they're a monster (NetworkApe.RPC_YouKilled).
using System;
using System.Collections.Generic;
using UnityEngine;

public class GillaMonsterKills : MonoBehaviour
{
    private const string DummiesKey = "Gilla.MonsterKills.Dummies";
    private const string PlayersKey = "Gilla.MonsterKills.Players";
    // How long a dummy stays yours after your monster last touched it (s): the gore's delay before a crushed or
    // sawn dummy dies (GillaWounds.Later, GillaSaw.WhenCut). Short, so one let go of and then killed by someone
    // else is theirs, not yours too (a throw that kills does it as it's let go: GillaDummy.Released).
    private const float MarkedFor = 2f;
    // A dummy that's dying (blown apart: it dies once its gore is done) is waited for this long at most (s).
    private const float DyingFor = 15f;

    private struct Mark
    {
        public float at;
        public float dyingSince;
    }

    private static GillaMonsterKills instance;
    private static bool loaded;
    private static int dummies;
    private static int players;
    // Your own death's been told to its killer (once a death: KillCam.Dying can come twice, a bite then a tear),
    // till you're back (KillCam.Died); and when, should you never come back (the room left as you died).
    private static bool told;
    private static float toldAt = -100f;
    private const float ToldFor = 30f;
    private static readonly Dictionary<GillaDummy, Mark> marked = new Dictionary<GillaDummy, Mark>();
    // The dummies already counted (till they're gone), so none is counted twice.
    private static readonly HashSet<GillaDummy> counted = new HashSet<GillaDummy>();
    private static readonly List<GillaDummy> looking = new List<GillaDummy>();
    private static readonly Predicate<GillaDummy> Forgotten = d => d == null || d.Alive;

    public static event Action Changed;

    public static int Dummies
    {
        get
        {
            Load();
            return dummies;
        }
    }

    public static int Players
    {
        get
        {
            Load();
            return players;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        loaded = false;
        told = false;
        toldAt = -100f;
        marked.Clear();
        counted.Clear();
        looking.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Ensure();
    }

    private static void Ensure()
    {
        if (instance != null || !Application.isPlaying)
        {
            return;
        }
        GameObject go = new GameObject("GillaMonsterKills");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaMonsterKills>();
    }

    private static void Load()
    {
        if (loaded)
        {
            return;
        }
        loaded = true;
        dummies = Mathf.Max(PlayerPrefs.GetInt(DummiesKey, 0), 0);
        players = Mathf.Max(PlayerPrefs.GetInt(PlayersKey, 0), 0);
    }

    // Your monster has just done something to the dummy that can kill it (before the hit's sent): if it dies a
    // moment from now, it's yours. Nothing while you're no monster, nor for one that's already dead.
    public static void Struck(GillaDummy d)
    {
        if (d == null || !MonsterPlayer.IsMonster || !d.Alive)
        {
            return;
        }
        Ensure();
        Mark m;
        m.at = Time.time;
        m.dyingSince = -1f;
        marked[d] = m;
    }

    // A player you killed as a monster said so (NetworkApe.RPC_YouKilled).
    internal static void KilledPlayer()
    {
        Load();
        if (players < int.MaxValue) players++;
        PlayerPrefs.SetInt(PlayersKey, players);
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    private static void KilledDummy(GillaDummy d)
    {
        if (!counted.Add(d))
        {
            return;
        }
        Load();
        if (dummies < int.MaxValue) dummies++;
        PlayerPrefs.SetInt(DummiesKey, dummies);
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    // Dead here: gone (GillaDummy.Die takes it out of All), not just left out on this headset (too many of one
    // player's: not Alive, still in All).
    private static bool Dead(GillaDummy d)
    {
        return !d.Alive && !GillaDummy.All.Contains(d);
    }

    private void OnEnable()
    {
        KillCam.Dying += OnDying;
        KillCam.Died += OnBack;
    }

    private void OnDisable()
    {
        KillCam.Dying -= OnDying;
        KillCam.Died -= OnBack;
    }

    // You're dying: whoever did it is told, if they're a monster player (once a death).
    private static void OnDying()
    {
        if (told && Time.unscaledTime - toldAt < ToldFor)
        {
            return;
        }
        told = true;
        toldAt = Time.unscaledTime;
        NetworkApe me = NetworkApe.Local;
        if (me != null)
        {
            me.TellKiller();
        }
    }

    private static void OnBack()
    {
        told = false;
    }

    private void LateUpdate()
    {
        // what's in your monster's hands is yours while it's there (and for a moment after it's let go: a throw)
        MonsterPlayer mp = MonsterPlayer.Local;
        if (mp != null && MonsterPlayer.IsMonster)
        {
            Struck(mp.HeldDummyNow);
            Struck(mp.SecondDummyNow);
        }
        if (counted.Count > 0)
        {
            counted.RemoveWhere(Forgotten);
        }
        if (marked.Count == 0)
        {
            return;
        }
        float now = Time.time;
        looking.Clear();
        looking.AddRange(marked.Keys);
        for (int i = 0; i < looking.Count; i++)
        {
            GillaDummy d = looking[i];
            if (d == null)
            {
                marked.Remove(d);   // gone without dying here (its owner left)
                continue;
            }
            if (Dead(d))
            {
                marked.Remove(d);
                KilledDummy(d);
                continue;
            }
            Mark m = marked[d];
            if (!d.Alive)
            {
                // dying (blown apart): it dies once its gore is done
                if (m.dyingSince < 0f)
                {
                    m.dyingSince = now;
                    marked[d] = m;
                }
                else if (now - m.dyingSince > DyingFor)
                {
                    marked.Remove(d);
                }
                continue;
            }
            if (now - m.at > MarkedFor)
            {
                marked.Remove(d);
            }
        }
        looking.Clear();
    }
}
