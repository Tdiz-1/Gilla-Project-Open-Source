// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// What NetworkApe checks of what other players send it (the shipped build's checks, reconstructed): that
// numbers are real, that a hit came from near enough and not too often, that the owner's own news really
// is the owner's. Anything that fails is only ignored here (GillaNetGuard says so in the log now and then);
// nobody is kicked or reported. Calls made here (IsInvokeLocal), and everything offline, always pass.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    // Slack on every reach check for lag: where they are here is a few ticks behind where they were (m).
    private const float LagSlack = 1.25f;
    private const float ArmSlack = 0.9f;
    // A jump this far between frames (or this far within half a second) is a teleport: for a moment
    // after one, where they are here says nothing about where they hit from.
    private const float JumpAtOnce = 2.5f;
    private const float JumpInSpan = 7f;
    private const float SpanSeconds = 0.5f;
    private const float JumpForgiven = 1.5f;
    private const float HolderGrace = 1.5f;

    // ---- numbers -----------------------------------------------------------------------------------
    private static bool Real(float f)
    {
        return !float.IsNaN(f) && !float.IsInfinity(f);
    }

    private static bool Real(Vector3 v)
    {
        return Real(v.x) && Real(v.y) && Real(v.z);
    }

    private static bool Real(Quaternion q)
    {
        return Real(q.x) && Real(q.y) && Real(q.z) && Real(q.w);
    }

    // A point or a way that's a real number and inside any map (well inside float precision).
    public static bool Sane(Vector3 v)
    {
        return Real(v) && v.sqrMagnitude < 1e8f;
    }

    // A real rotation (near unit length: Fusion's compression keeps it close).
    public static bool Sane(Quaternion q)
    {
        if (!Real(q)) return false;
        float m = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
        return m > 0.5f && m < 1.5f;
    }

    // A wound on a body: a section there is, at a point on (or near) the body (body space).
    public static bool SaneWound(byte section, Vector3 point)
    {
        return OnBody(section, point);
    }

    private static bool OnBody(byte section, Vector3 point)
    {
        if (section > (byte)GoreSection.LegR) return false;
        return Real(point) && point.sqrMagnitude < 9f;
    }

    private static bool IsPart(byte part)
    {
        return part <= (byte)ApePart.ArmR;
    }

    private static float SaneSize(float s)
    {
        if (!Real(s) || s < 0.01f) return 1f;
        return Mathf.Clamp(s, 0.05f, 3f);
    }

    // The size they may be: a monster is its own size; an ape no smaller or bigger than the sizes there are.
    private float SizeAllowed(float s)
    {
        if (IsMonster) return s;
        return Mathf.Clamp(s, SoldLeast, SoldMost);
    }

    // ---- where we are --------------------------------------------------------------------------------
    // A game mode's round is on here (its rules, not the lobby's).
    private static bool InGameMode
    {
        get
        {
            GillaModeRound round = GillaModeRound.Current;
            return round != null && round.Live;
        }
    }

    public static bool InMonsterLobby
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && boot.Kind == NetworkBootstrap.Lobby.Monster;
        }
    }

    // Whether harm reaches them in the lobby's safe places (a game's round, a monster: it does).
    public bool HarmsInBase
    {
        get
        {
            if (InGameMode || InMonsterLobby) return true;
            return IsMonster;
        }
    }

    // ---- budgets ------------------------------------------------------------------------------------
    // How much harm a player may send a second, to anyone (punches, stabs, crushes...).
    public static bool InBudget(PlayerRef from)
    {
        NetworkApe local = Local;
        if (local != null && local.Live && from == local.Runner.LocalPlayer) return true;
        return WithinBudget(from);
    }

    private static bool WithinBudget(PlayerRef from)
    {
        return Spend(harmBudgets, from, 16f, 40f);
    }

    // Mesh work (saw bites, cuts, slices) is heavy here: a few a second each.
    private static bool MeshWithin(PlayerRef from)
    {
        NetworkApe local = Local;
        if (local != null && local.Live && from == local.Runner.LocalPlayer) return true;
        return Spend(meshBudgets, from, 6f, 16f);
    }

    private static bool Spend(Dictionary<PlayerRef, Budget> budgets, PlayerRef from, float rate, float burst)
    {
        float now = Time.unscaledTime;
        Budget b;
        if (!budgets.TryGetValue(from, out b))
        {
            b.left = burst;
        }
        else
        {
            b.left = Mathf.Min(burst, b.left + Mathf.Max(0f, now - b.at) * rate);
        }
        b.at = now;
        bool ok = b.left >= 1f;
        if (ok) b.left -= 1f;
        budgets[from] = b;
        if (budgets.Count > 256) budgets.Clear();   // players come and go; never let it grow
        return ok;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetBudgets()
    {
        meshBudgets.Clear();
        harmBudgets.Clear();
        ownBudgets.Clear();
    }

    // ---- who sent it --------------------------------------------------------------------------------
    // Sent by this ape's owner (the RPCs only the owner sends about itself), not too often.
    private bool FromOwner(RpcInfo info)
    {
        if (info.IsInvokeLocal) return true;
        if (!Live) return false;
        if (info.Source != Object.StateAuthority)
        {
            GillaNetGuard.Ignore(this, "news about them from someone else", 2);
            return false;
        }
        if (GillaPeerCheck.Ignored(info)) return false;
        if (!Spend(ownBudgets, info.Source, 20f, 60f))
        {
            GillaNetGuard.Ignore(this, "too much news from them", 2);
            return false;
        }
        return true;
    }

    private bool FromOwner(RpcInfo info, Vector3 a)
    {
        if (!Sane(a))
        {
            GillaNetGuard.Ignore(this, "a point that isn't one", 2);
            return false;
        }
        return FromOwner(info);
    }

    private bool FromOwner(RpcInfo info, Vector3 a, Vector3 b)
    {
        if (!Sane(b))
        {
            GillaNetGuard.Ignore(this, "a point that isn't one", 2);
            return false;
        }
        return FromOwner(info, a);
    }

    // Whether a hit on them from that player may land: in budget, from near enough (reach, plus lag),
    // and not in the lobby's safe places.
    private bool Harms(PlayerRef from, float reach)
    {
        if (!Live) return true;
        if (from == Object.StateAuthority) return true;   // their own doing
        if (GillaPeerCheck.Ignored(from)) return false;
        if (!InBudget(from))
        {
            GillaNetGuard.Ignore(this, "harm, too often", 2);
            return false;
        }
        NetworkApe by;
        if (!Near(from, reach, out by))
        {
            GillaNetGuard.Ignore(this, "harm from too far", 2);
            return false;
        }
        if (BaseHarm(by))
        {
            GillaNetGuard.Ignore(this, "harm in a safe place", 2);
            return false;
        }
        NoteHarm(from);   // your own ape: if you die a moment from now, it was them (NetworkApe.Kills)
        return true;
    }

    // A hit in the lobby's safe places: the sandbox outside its PvP area (GillaSandbox.MayHurt), and the
    // spawn room, where harm is off for players (not in a game mode's round, not on a monster).
    private bool BaseHarm(NetworkApe by)
    {
        if (by == null || by == this) return false;
        Vector3 mine = head != null ? head.position : transform.position;
        Vector3 theirs = by.head != null ? by.head.position : by.transform.position;
        // the sandbox: nobody hurts anybody there but in its PvP area
        if (!GillaSandbox.MayHurt(theirs, mine, LagSlack)) return true;
        if (HarmsInBase || by.HarmsInBase) return false;
        return InBase(mine) || InBase(theirs);
    }

    // The spawn room (MonsterPlayer.InSpawnRoom: the base's box). A hitter's own side leaves such hits
    // out too (MonsterPlayer.SandboxLets), so nothing's shown there that's refused here.
    private static bool InBase(Vector3 at)
    {
        return MonsterPlayer.InSpawnRoom(at);
    }

    // Whether that player was near enough to have done it (benefit of the doubt with no ape of theirs here,
    // or just after they jumped).
    private bool Near(PlayerRef from, float reach)
    {
        NetworkApe by;
        return Near(from, reach, out by);
    }

    private bool Near(PlayerRef from, float reach, out NetworkApe by)
    {
        by = Find(from);
        if (by == null || by == this) return true;
        if (by.Jumped || Jumped) return true;
        return NearEnough(by, reach);
    }

    // Whether that player holds them (or just did: a throw's RPCs come after the let-go).
    private bool Holds(PlayerRef from)
    {
        if (!Live || from.IsNone) return false;
        bool holds = Holder == from || (lastHolder == from && Time.time - lastHeldAt < HolderGrace);
        if (holds) NoteHarm(from);   // what they do to you in their hand (a slam, a bite, a throw) is theirs
        return holds;
    }

    private void NoteHolder()
    {
        if (!Live) return;
        PlayerRef h = Holder;
        if (h.IsNone) return;
        lastHolder = h;
        lastHeldAt = Time.time;
    }

    // Their head, or a hand (an arm's length more), within reach of these, with lag's slack.
    private bool NearEnough(NetworkApe by, float reach)
    {
        Vector3 me = head != null ? head.position : transform.position;
        Vector3 middle = me + MiddleFromEyes;
        float size = Mathf.Max(1f, Mathf.Max(SizeNow, by.SizeNow));
        float most = (reach + LagSlack) * size;
        float armMost = most + ArmSlack * size;
        if (Close(by.head, me, most) || Close(by.head, middle, most)) return true;
        if (Hand(by, false, me, middle, armMost)) return true;
        if (Hand(by, true, me, middle, armMost)) return true;
        Transform monster = by.monsterBody != null ? by.monsterBody.transform : null;
        return Close(monster, middle, armMost + 2f);
    }

    private static bool Close(Transform t, Vector3 at, float most)
    {
        return t != null && (t.position - at).sqrMagnitude <= most * most;
    }

    private static bool Hand(NetworkApe by, bool right, Vector3 me, Vector3 middle, float most)
    {
        Transform t = by.HandOf(right);
        return Close(t, me, most) || Close(t, middle, most);
    }

    // They teleported a moment ago (respawn, a portal, the map changing): where they are here isn't
    // where they were.
    public bool Jumped
    {
        get { return Time.time - jumpedAt < JumpForgiven; }
    }

    private void WatchJumps()
    {
        if (head == null) return;
        Vector3 at = head.position;
        float now = Time.time;
        if (!headSeen)
        {
            headSeen = true;
            lastHeadAt = at;
            spanFrom = at;
            spanAt = now;
            jumpedAt = now;
            return;
        }
        if ((at - lastHeadAt).sqrMagnitude > JumpAtOnce * JumpAtOnce * Mathf.Max(1f, SizeNow))
        {
            jumpedAt = now;
        }
        lastHeadAt = at;
        if (now - spanAt >= SpanSeconds)
        {
            if ((at - spanFrom).sqrMagnitude > JumpInSpan * JumpInSpan * Mathf.Max(1f, SizeNow))
            {
                jumpedAt = now;
            }
            spanFrom = at;
            spanAt = now;
        }
    }

    // ---- punches and shoves ------------------------------------------------------------------------
    // Who shoves: an ape (a monster's swings are punches).
    private static bool Shoves(NetworkApe by)
    {
        return by == null || !by.IsMonster;
    }

    // They've said no to players' punches (GillaPlayerPunching), and this isn't a monster's.
    private bool NoPunchesFrom(PlayerRef from)
    {
        if (!Live) return false;
        if (from == Object.StateAuthority) return false;
        bool sayNo = Object.HasStateAuthority ? !GillaPlayerPunching.On : SaysNoToPunches;
        if (!sayNo) return false;
        NetworkApe by = Find(from);
        if (by != null && by.IsMonster) return false;
        if (InGameMode) return false;
        return true;
    }

    // No shoving in the shop: either of them in it.
    private bool ShoveInShop(NetworkApe by)
    {
        Vector3 mine = head != null ? head.position : transform.position;
        if (GillaBoombox.InShopArea(mine)) return true;
        return by != null && by.head != null && GillaBoombox.InShopArea(by.head.position);
    }

    // ---- bodies ----------------------------------------------------------------------------------------
    // The owner's body news (a corpse, blown apart, cut) at most once in a while.
    private bool BodyNotTooSoon(RpcInfo info)
    {
        if (!FromOwner(info)) return false;
        if (info.IsInvokeLocal) return true;
        if (Time.time - bodySaidAt < 1f)
        {
            GillaNetGuard.Ignore(this, "a second body too soon", 2);
            return false;
        }
        bodySaidAt = Time.time;
        return true;
    }

    // Whether this ape's owner may move, tear or cut that body: it's here and they're near it.
    private bool MayHandleBody(int corpse)
    {
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null) return true;   // nothing to do to it anyway
        if (NearBody(corpse)) return true;
        GillaNetGuard.Ignore(this, "a body handled from too far", 2);
        return false;
    }

    // Holding it: near it, or holding it already (it moves with their hand).
    private bool MayHoldBody(int corpse)
    {
        if (!Live) return true;
        GillaCorpse held = GillaCorpse.BodyIn(owner, false);
        if (held != null && held.Id == corpse) return true;
        held = GillaCorpse.BodyIn(owner, true);
        if (held != null && held.Id == corpse) return true;
        return MayHandleBody(corpse);
    }

    private bool NearBody(int corpse)
    {
        if (Jumped) return true;
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null) return true;
        Vector3 at = c.MiddleNow;
        float size = Mathf.Max(1f, SizeNow);
        float most = (2.5f + LagSlack) * size + (IsMonster ? 2.5f : 0f);
        if (Close(head, at, most)) return true;
        if (Close(HandOf(false), at, most)) return true;
        if (Close(HandOf(true), at, most)) return true;
        return Close(c.transform, head != null ? head.position : transform.position, most + 1f);
    }

    // ---- the owner, as the server knows them ---------------------------------------------------------
    // Whether their account is the game's owner's (their published titles say so): null while unknown.
    public bool? OwnerOnServer
    {
        get
        {
            string account = AccountId;
            if (string.IsNullOrEmpty(account)) return null;
            HashSet<string> known = GillaOwned.Known(account);
            if (known == null) return null;
            return known.Contains(NameTitles.Items[NameTitles.Owner - 1]);
        }
    }

    public static bool? OwnerSays(PlayerRef player)
    {
        NetworkApe a = Find(player);
        return a != null ? a.OwnerOnServer : null;
    }
}
