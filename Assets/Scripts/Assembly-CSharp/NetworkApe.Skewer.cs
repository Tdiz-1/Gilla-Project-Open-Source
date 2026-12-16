// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// NetworkApe.Skewer.cs: the SKEWER (Christmas update monster) over the network.
// - SkewerL / SkewerR: where along each of a SKEWER player's blades whatever's on it rides (0: nothing), from
//   theirs (CopySkewer, in CopyLocalRig) to everyone's copy of their body (ShowSkewer, in Render). A held
//   player's view, a held dummy and a held body all hang off that point (MonsterAvatar.Grip -> SkewerBlades).
//   Let go, a player's along goes to nothing on the SKEWER's side a moment before the one who was on it hears
//   it (their own Holder clears): till then the point's kept where it was (SkewerBlades.Keep), so nobody sees
//   them pulled in to the hand before they drop from where they were let go.
// - WatchSkewered: yours, held by a SKEWER that says (by its own state) it's holding nothing of you any more,
//   and the let-go never came: you're let go where you are.
// - RPC_Skewer: to a player, from the SKEWER that's just put a blade through them: they're held on the blade
//   (the grab's own hold, from the blade's point). A stab never kills: what kills on a blade is the SKEWER
//   chopping or tearing what's on it, or throwing it off hard (the grab's own throw), as for any monster.
// - RPC_SkewerHit: a blade going in, coming out or chopping, for everyone to see and hear.
// - RPC_SkewerCorpse: a blade into a body: its wound, on everyone's copy.
// - RPC_SkewerMonster: a blade into one of the map's monsters: its harm, where that monster's run.
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    [Networked] private byte SkewerL { get; set; }
    [Networked] private byte SkewerR { get; set; }

    // What a SKEWER's said to us directly (RPC_Skewer) about its blades, kept till the network's caught up.
    private readonly byte[] skewerSaid = new byte[2];
    private readonly float[] skewerSaidUntil = new float[2];
    private float skewerHitAt;
    private int skewerHits;

    // A blade whose along has just gone to nothing here: when (-1: it hasn't), and who was on it then.
    private readonly float[] skewerLetGoAt = { -1f, -1f };
    private readonly PlayerRef[] skewerRider = new PlayerRef[2];
    // Kept where they were for at most this long (s): their let-go is a round trip behind the SKEWER's.
    private const float SkewerKeptFor = 2f;
    // Yours: held by this SKEWER while it says it holds nothing of you, this long (s), and you're let go.
    private const float SkewerHoldLost = 2f;
    private float skewerLostFor;

    // Yours, for the others (CopyLocalRig).
    private void CopySkewer()
    {
        SkewerBlades b = MonsterPlayer.IsMonster ? SkewerBlades.Mine : null;
        byte l = b != null ? b.AlongByte(false) : (byte)0;
        byte r = b != null ? b.AlongByte(true) : (byte)0;
        if (SkewerL != l) SkewerL = l;
        if (SkewerR != r) SkewerR = r;
    }

    // Theirs, here (Render).
    private void ShowSkewer()
    {
        // yours: your MonsterPlayer places what's on your blades itself
        if (Object == null || Object.HasStateAuthority) return;
        SkewerBlades b = monsterBody != null ? monsterBody.Blades : null;
        if (b == null || !b.Ready)
        {
            skewerLostFor = 0f;
            return;
        }
        ShowBlade(b, false, Said(0, SkewerL));
        ShowBlade(b, true, Said(1, SkewerR));
        WatchSkewered();
    }

    // One blade's point, as said. Gone to nothing while a player was on it who hasn't heard they've been let go
    // (still held by this SKEWER on this side, by their own state): kept where it was till they have.
    private void ShowBlade(SkewerBlades b, bool right, byte along)
    {
        int i = right ? 1 : 0;
        if (along != 0)
        {
            skewerLetGoAt[i] = -1f;
            skewerRider[i] = PlayerRef.None;
            b.SetAlongByte(right, along);
            return;
        }
        if (b.Along(right) <= 0f)
        {
            skewerLetGoAt[i] = -1f;
            return;
        }
        if (skewerLetGoAt[i] < 0f)
        {
            skewerLetGoAt[i] = Time.time;
            skewerRider[i] = RiderOn(right);
        }
        if (!skewerRider[i].IsNone && Time.time - skewerLetGoAt[i] < SkewerKeptFor && Rides(skewerRider[i], right))
        {
            b.Keep(right);
            return;
        }
        skewerLetGoAt[i] = -1f;
        skewerRider[i] = PlayerRef.None;
        b.SetAlong(right, 0f);
    }

    // The player held by this ape on that side (by their own state), if any.
    private PlayerRef RiderOn(bool right)
    {
        for (int k = 0; k < All.Count; k++)
        {
            NetworkApe a = All[k];
            if (a == null || a == this || !a.Live) continue;
            if (a.Holder == ownerRef && (bool)a.HolderRight == right) return a.ownerRef;
        }
        return PlayerRef.None;
    }

    private bool Rides(PlayerRef who, bool right)
    {
        NetworkApe a = Find(who);
        return a != null && a != this && a.Live && a.Holder == ownerRef && (bool)a.HolderRight == right;
    }

    // Yours: you're held by this SKEWER (your view hangs off its hand or blade), but its own state says that hand
    // holds nothing of you and nothing's on that blade, and has for a while: its let-go never reached you (NetworkApe's
    // own watch only lets go when the holder says it holds someone else). Let go where you are.
    private void WatchSkewered()
    {
        NetworkApe you = Local;
        KillCam cam = KillCam.Local;
        if (you == null || you == this || cam == null || cam.HeldBy == null || cam.IsDying || !you.Live || you.Holder != ownerRef)
        {
            skewerLostFor = 0f;
            return;
        }
        bool right = you.HolderRight;
        byte along = right ? SkewerR : SkewerL;
        PlayerRef holds = right ? HoldsRight : HoldsLeft;
        if (along != 0 || holds == you.ownerRef)
        {
            skewerLostFor = 0f;
            return;
        }
        skewerLostFor += Time.deltaTime;
        if (skewerLostFor < SkewerHoldLost) return;
        skewerLostFor = 0f;
        Debug.Log("[Skewer] the SKEWER holding you isn't any more: let go where you are");
        Transform eyes = cam.head != null ? cam.head : you.head;
        cam.EndHeld(eyes != null ? eyes.position : you.transform.position, Vector3.zero);
    }

    private byte Said(int i, byte networked)
    {
        if (networked != 0 || Time.time > skewerSaidUntil[i]) return networked;
        return skewerSaid[i];
    }

    private void SaySkewer(bool right, byte along)
    {
        int i = right ? 1 : 0;
        skewerSaid[i] = along;
        skewerSaidUntil[i] = Time.time + 0.6f;
        SkewerBlades b = monsterBody != null ? monsterBody.Blades : null;
        if (b != null && b.Ready) b.SetAlongByte(right, along);
    }

    // To you, from the SKEWER whose blade's just gone through you: you're on it.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Skewer(PlayerRef holder, NetworkBool right, Vector3 eyesFromPoint, byte along, RpcInfo info = default)
    {
        if (!Sane(eyesFromPoint) || along == 0) return;
        if (!info.IsInvokeLocal)
        {
            if (info.Source != holder || GillaPeerCheck.Ignored(info))
            {
                GillaNetGuard.Ignore(this, "a skewer for someone else", 2);
                return;
            }
            // a blade reaches further than a hand
            if (!InBudget(info.Source) || !Near(info.Source, 3.2f)) return;
        }
        NetworkApe by = Find(holder);
        if (by == null) return;
        by.SaySkewer(right, along);
        TakeGrab(holder, right, eyesFromPoint);
    }

    // This ape's owner (a SKEWER) stabbed, pulled out of or chopped someone at `at`: kind 0 in, 1 out, 2 a chop,
    // 3 a chop to the bone, 4 a stab coming out of their far side (blood only). Blood and the sound, on everyone's
    // machine.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SkewerHit(Vector3 at, Vector3 way, byte kind, RpcInfo info = default)
    {
        if (!FromOwner(info, at, way) || kind > 4) return;
        if (head != null && (at - head.position).sqrMagnitude > 16f) return;
        if (Time.time - skewerHitAt > 1f)
        {
            skewerHitAt = Time.time;
            skewerHits = 0;
        }
        if (++skewerHits > 12) return;
        SkewerBlades b = info.IsInvokeLocal ? SkewerBlades.Mine : (monsterBody != null ? monsterBody.Blades : null);
        SkewerFx.Hit(b, at, way, kind);
    }

    // This ape's owner (a SKEWER) put a blade into a body.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SkewerCorpse(int corpse, byte section, Vector3 point, float radius, RpcInfo info = default)
    {
        if (!FromOwner(info) || !SaneWound(section, point) || !Real(radius)) return;
        if (!info.IsInvokeLocal && (!InBudget(info.Source) || !MayHandleBody(corpse))) return;
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (c == null || !c.Woundable) return;
        c.Stab((GoreSection)section, point, Mathf.Clamp(radius, 0f, 0.08f));
    }

    // This ape's owner (a SKEWER) put a blade into one of the map's monsters: harmed where it's run.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_SkewerMonster(NetworkId who, byte section, Vector3 point, float harm, RpcInfo info = default)
    {
        if (!FromOwner(info, point) || section > 5 || !Real(harm)) return;
        if (Runner == null) return;
        NetworkObject obj = Runner.FindObject(who);
        MonsterBrain brain = obj != null ? obj.GetComponent<MonsterBrain>() : null;
        if (brain == null || brain.Puppet || brain.Dead) return;
        if ((brain.transform.position - point).sqrMagnitude > 9f) return;
        brain.Stabbed(Mathf.Clamp(harm, 0f, 150f), (GoreSection)section, point);
    }
}

// What a SKEWER's blade does that everyone sees and hears.
public static class SkewerFx
{
    private static GillaGoreAssets gore;
    private static bool looked;

    private static Material Spray
    {
        get
        {
            if (!looked)
            {
                looked = true;
                gore = Resources.Load<GillaGoreAssets>("GillaGore");
            }
            return gore != null ? gore.spray : null;
        }
    }

    public static void Hit(SkewerBlades b, Vector3 at, Vector3 way, byte kind)
    {
        if (b != null)
        {
            if (kind == 0) b.StabSound(at);
            else if (kind == 1) b.PullSound(at);
            else if (kind != 4) b.ChopSound(at, kind == 3);
        }
        Material mat = Spray;
        if (mat == null) return;
        Vector3 dir = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up;
        var go = new GameObject("SkewerBlood");
        Transform t = go.transform;
        t.position = at;
        Object.Destroy(go, 4f);
        if (kind != 1) Blood.Punch(t, (dir + Vector3.up * 0.15f).normalized, mat);
        float seconds = kind == 0 ? 1.4f : kind == 4 ? 1f : kind == 1 ? 0.8f : 0.6f;
        int burst = kind == 3 ? 16 : 10;
        Blood.Spray(t, dir, mat, seconds, burst, kind == 0 ? 3 : kind == 4 ? 2 : 1, 0.45f);
    }
}
