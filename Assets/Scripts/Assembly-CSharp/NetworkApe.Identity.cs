// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's player identity and moderation on NetworkApe, the LIV camera others see, the
// sandbox's and the monsters' asks, and the name and title over their head.
//
// Restored project (no sign-in server, no store, "nothing kicks or blocks a normal player"): nobody has a
// peer pass to show (GillaPeerCheck isn't enforcing), Photon's user ids aren't bound to PlayFab ids here
// (so nobody's proof can look fake), and only a moderator's tools (none here) send RPC_Moderated or
// RPC_Hammered. All of that is here and checked, and does nothing to a normal player.
using System;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
    private const float PassLookEvery = 0.5f;
    private const float ModeratedEvery = 30f;
    private const float NickEvery = 1f;
    private const float TitleEvery = 2f;
    private const float FakeAfter = 5f;

    // ---- who they are --------------------------------------------------------------------------------
    // Their Photon user id (who Photon says they are).
    public string PhotonUser
    {
        get
        {
            if (photonUser == null && Live)
            {
                try { photonUser = Runner.GetPlayerUserId(Object.StateAuthority) ?? ""; }
                catch (Exception) { photonUser = ""; }
            }
            return photonUser ?? "";
        }
    }

    // Whether this room's Photon user ids are the players' PlayFab ids (custom auth bound them): only then
    // does a player's account id have to be their Photon user.
    private static bool ProofsBound(NetworkRunner runner)
    {
        if (runner == null || !runner.IsRunning) return false;
        string mine;
        try { mine = runner.UserId; }
        catch (Exception) { return false; }
        string account = NetworkBootstrap.PlayerId;
        return !string.IsNullOrEmpty(mine) && !string.IsNullOrEmpty(account) && mine == account;
    }

    public static bool ProofsBoundHere(NetworkRunner runner)
    {
        return ProofsBound(runner);
    }

    // Their account id is their Photon user's (a bound room): it can't be someone else's.
    public bool AccountBound
    {
        get
        {
            if (!Live || !ProofsBound(Runner)) return false;
            string account = AccountId;
            return !string.IsNullOrEmpty(account) && PhotonUser == account;
        }
    }

    // In a bound room, they claim an account that isn't their Photon user's (for a while: not just joining).
    public bool ProofFake { get { return proofFake; } }

    // What they say about themselves (their cosmetics, their title) is believed.
    private bool Trusted
    {
        get
        {
            if (proofFake) return false;
            if (!IdentityProven) return false;
            return GillaPeerCheck.Proven(Owner);
        }
    }

    // The id moderation knows them by (their PlayFab account).
    public string ModerationId
    {
        get
        {
            string account = AccountId;
            if (!string.IsNullOrEmpty(account)) return account;
            return PhotonUser;
        }
    }

    private void WeighProof()
    {
        string account = AccountId;
        if (account != accountId)
        {
            accountSince = Time.time;
            photonUser = null;
        }
        bool fake = false;
        if (!string.IsNullOrEmpty(account) && Time.time - accountSince > FakeAfter && ProofsBound(Runner))
        {
            string user = PhotonUser;
            fake = !string.IsNullOrEmpty(user) && user != account;
        }
        if (fake != proofFake)
        {
            proofFake = fake;
            if (fake) Debug.LogWarning("[Network] player " + owner + " says they're account " + account + ", but Photon says " + PhotonUser);
        }
    }

    // ---- the peer pass (GillaPeerCheck) ------------------------------------------------------------------
    // Yours, for the others: its bytes four to an int (it changes only when the sign-in server gives a new one).
    private void SendPass(byte[] pass)
    {
        if (!Live || !Object.HasStateAuthority) return;
        int length = pass != null ? Mathf.Min(pass.Length, MostPassBytes) : 0;
        for (int w = 0; w < PassWordsKept; w++)
        {
            int word = 0;
            for (int b = 0; b < 4; b++)
            {
                int i = w * 4 + b;
                if (i < length) word |= pass[i] << (b * 8);
            }
            if (PassWords[w] != word) PassWords.Set(w, word);
        }
        PassLength = (short)length;
    }

    // The pass to send and its version (ShiftAuth's attest pass in the shipped build). There's no sign-in
    // server in this project, so there's none.
    private static byte[] PassToSend(out int version)
    {
        version = 0;
        return null;
    }

    // Remote: what their pass says, when it changes and now and then (a pass runs out).
    private void PollPass()
    {
        float now = Time.unscaledTime;
        if (now < nextPassLook) return;
        nextPassLook = now + PassLookEvery;
        int length = Mathf.Clamp(PassLength, 0, MostPassBytes);
        int seen = length;
        for (int w = 0; w < (length + 3) / 4; w++)
        {
            seen = seen * 31 + PassWords[w];
        }
        if (seen != passSeen)
        {
            passSeen = seen;
            passSince = Time.unscaledTime;
            if (passBytes == null || passBytes.Length < MostPassBytes) passBytes = new byte[MostPassBytes];
            for (int i = 0; i < length; i++)
            {
                passBytes[i] = (byte)(PassWords[i / 4] >> ((i % 4) * 8));
            }
            GillaPeerCheck.Pass pass;
            int signed;
            if (length > 0 && GillaPeerCheck.Parse(passBytes, length, out pass, out signed))
            {
                passEnds = pass.expires;
                passIssued = pass.issued;
                passPlayFabId = pass.playFabId;
            }
            else
            {
                passEnds = 0;
                passIssued = 0;
                passPlayFabId = null;
            }
            passVerdict = GillaPeerCheck.Check(passBytes, length, PhotonUser, GillaPeerCheck.ServerNow);
            if (passVerdict == GillaPeerCheck.Verdict.Ok && !string.IsNullOrEmpty(passPlayFabId) && !string.IsNullOrEmpty(AccountId) && passPlayFabId != AccountId)
            {
                passVerdict = GillaPeerCheck.Verdict.NotTheirs;
            }
        }
        else if (passVerdict == GillaPeerCheck.Verdict.Ok && passEnds != 0 && GillaPeerCheck.Ended(passEnds))
        {
            passVerdict = GillaPeerCheck.Verdict.Expired;
        }
        GillaPeerCheck.Saw(Owner, passVerdict, passSince);
    }

    // Look at their pass again now (the key or the clock changed).
    public void LookAtPassNow()
    {
        passSeen = -1;
        nextPassLook = 0f;
    }

    public GillaPeerCheck.Verdict PassVerdict { get { return passVerdict; } }

    // ---- moderation --------------------------------------------------------------------------------------
    // A moderator has just done something to their account: they look at their moderation now (not in
    // up to two minutes). At most every half a minute.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Moderated(RpcInfo info = default)
    {
        if (GillaPeerCheck.Ignored(info)) return;
        if (Time.unscaledTime - moderatedAt < ModeratedEvery) return;
        moderatedAt = Time.unscaledTime;
        GillaModeration.CheckNow();
    }

    // The game owner's ban hammer came down on them (GillaBanHammer): only from the owner's ape with its
    // hammer out (GillaBanHammer.FromOwner), from beside them. They're blown apart, and look at their
    // moderation now. (Nobody's known to be the owner in this project, so it never comes.)
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Hammered(RpcInfo info = default)
    {
        if (info.IsInvokeLocal) return;   // never your own
        NetworkApe by = Find(info.Source);
        if (by == null || !by.Live || !by.HammerOut || !GillaBanHammer.FromOwner(info.Source))
        {
            GillaNetGuard.Ignore(this, "a hammer that isn't the owner's", 2);
            return;
        }
        if (!Near(info.Source, 1.5f)) return;
        if (Time.unscaledTime - moderatedAt < 5f) return;
        moderatedAt = Time.unscaledTime;
        GillaBanHammer.BlowYouApart();
        GillaModeration.CheckNow();
    }

    // Your voice can't be heard (a moderator's mute, push to talk not held): your mouth doesn't move for the others.
    private static float VoiceSent(MicLevel mic)
    {
        if (mic == null || !GillaVoiceGate.Open) return 0f;
        float level = Mathf.Clamp01(mic.Level);
        return Mathf.Round(level * 64f) / 64f;   // what the face can show; fewer changes to send
    }

    // Whether the voice playing from their head is the voice of their ape's own speaker.
    private bool VoiceTheirs()
    {
        if (voiceIn == null) voiceIn = GetComponent<VoiceNetworkObject>();
        if (voiceIn == null || voiceIn.SpeakerInUse == null) return true;
        AudioSource src = voiceIn.SpeakerInUse.GetComponent<AudioSource>();
        AudioSource vo = VoiceOut;
        return src == null || vo == null || src == vo;
    }

    private void MuteVoice(bool mute)
    {
        AudioSource vo = VoiceOut;
        if (vo != null && vo.mute != mute) vo.mute = mute;
        if (VoiceTheirs() || voiceIn == null || voiceIn.SpeakerInUse == null) return;
        AudioSource src = voiceIn.SpeakerInUse.GetComponent<AudioSource>();
        if (src != null && src.mute != mute) src.mute = mute;
    }

    // ---- asks ---------------------------------------------------------------------------------------------------
    // The owner asks the room's master to put a monster on its feet here (MonsterNet.SpawnFor: theirs).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_AskMonster(byte monster, Vector3 feet, Quaternion facing, RpcInfo info = default)
    {
        if (!Live) return;
        if (!GillaNetGuard.IsMaster(Runner, Runner.LocalPlayer)) return;
        if (!FromOwner(info, feet) || !Sane(facing)) return;
        if (MonsterCatalog.Of(monster) == null) return;
        if (!info.IsInvokeLocal)
        {
            if (!MeshWithin(info.Source)) return;
            if (!GillaNetGuard.Near(Owner, feet, 6f * Mathf.Max(1f, SizeNow), LagSlack))
            {
                GillaNetGuard.Ignore(this, "a monster asked for far away", 2);
                return;
            }
        }
        MonsterNet.SpawnFor(Runner, Owner, monster, feet, Quaternion.Normalize(facing));
    }

    // The owner pressed one of the sandbox's buttons (GillaSandbox.Use): everyone's sandbox does it
    // (GillaSandbox.Used, which checks they were near its button).
    public void SandboxUse(byte what)
    {
        if (Live && Object.HasStateAuthority)
        {
            RPC_SandboxUse(what);
            return;
        }
        SandboxUsed(what, this);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_SandboxUse(byte what, RpcInfo info = default)
    {
        if (!FromOwner(info)) return;
        SandboxUsed(what, this);
    }

    private static void SandboxUsed(byte what, NetworkApe by)
    {
        GillaSandbox.Used(what, by);
    }

    // You were finished off while down (the last punch): KillCam.Finished, you die.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Finished(RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            if (!Harms(info.Source, PunchReach) || NoPunchesFrom(info.Source)) return;
        }
        KillCam cam = KillCam.Local;
        if (cam == null || MonsterPlayer.IsMonster) return;
        if (!cam.Knocked && cam.Hits + 1 < cam.punchesToKill) return;
        cam.Finished();
    }

    // ---- the LIV camera --------------------------------------------------------------------------------
    // Yours as the others see it (0: not out).
    public byte LivCamSent
    {
        get
        {
            GillaLivCamera cam = GillaLivCamera.Yours;
            if (cam == null) return 0;
            return cam.ForOthers().state;
        }
    }

    private void SendLivCam()
    {
        GillaLivCamera cam = GillaLivCamera.Yours;
        byte state = 0;
        Vector3 at = Vector3.zero;
        Quaternion turn = Quaternion.identity;
        if (cam != null)
        {
            var said = cam.ForOthers();
            state = said.state;
            at = said.at;
            turn = said.turn;
        }
        if (LivCam != state) LivCam = state;
        if (state == 0) return;
        if ((LivCamAt - at).sqrMagnitude > 1e-6f) LivCamAt = at;
        if (Quaternion.Dot(LivCamTurn, turn) < 0.99999f) LivCamTurn = turn;
    }

    // Remote: their camera where they have it (in a hand or left somewhere), or gone.
    private void ShowLivCam()
    {
        byte state = LivCam;
        if (state == 0)
        {
            if (livCam != null)
            {
                GillaLivCameraRemote.Drop(owner);
                livCam = null;
            }
            return;
        }
        if (livCam == null)
        {
            livCam = GillaLivCameraRemote.Of(owner, LivCamHand);
            if (livCam == null) return;
        }
        NetworkString<_32> nick = Nick;
        if (!nick.Equals(livCamNick))
        {
            livCamNick = nick;
            livCamName = nick.Value;
        }
        livCam.Set(state, LivCamAt, LivCamTurn, livCamName);
    }

    private Transform LivCamHand(bool right)
    {
        return right ? rightHand : leftHand;
    }

    // ---- names and titles over their head -----------------------------------------------------------
    // Their title as it may be shown: a staff title only when their published list (once it's read) has it.
    private int TitleShown
    {
        get
        {
            if (!Live) return 0;
            int t = Title;
            if (t <= 0 || t > NameTitles.Count) return 0;
            if (t != NameTitles.Owner && t != NameTitles.Creator && t != NameTitles.Dev) return t;
            // (The shipped build also wanted the player proven by its own sign-in server, which this project
            // doesn't have: with that, nobody's staff title was ever shown.)
            HashSet<string> known = GillaOwned.Known(AccountId);
            if (known == null) return t;
            return known.Contains(NameTitles.Items[t - 1]) ? t : 0;
        }
    }

    public int TitleShownNow { get { return shownTitle < 0 ? 0 : shownTitle; } }

    // The name (at most once a second: a name changed over and over doesn't redraw every frame) and the
    // title (every two seconds) over their head.
    private void ShowNameAndTitle()
    {
        if (nameTag == null) return;
        float now = Time.time;
        NetworkString<_32> nick = Nick;
        if (!nick.Equals(shownNick) && now - nickShownAt >= NickEvery)
        {
            shownNick = nick;
            nickShownAt = now;
            nameTag.SetName(nick.Value);
        }
        if (now - titleShownAt >= TitleEvery || shownTitle < 0)
        {
            int title = TitleShown;
            if (title != shownTitle)
            {
                shownTitle = title;
                titleShownAt = now;
                nameTag.SetTitle(title);
            }
        }
    }

    // ---- fingers ---------------------------------------------------------------------------------------------
    // As PackFingers, as the hand is posed now (HandPoser.ReadNow: a toy's or a held thing's grip
    // too), to 16 steps each: what a hand shows, with fewer changes to send.
    private static int SentFingers(HandPoser p)
    {
        float tf, gf, thf;
        p.ReadNow(out tf, out gf, out thf);
        int t = Step(tf);
        int g = Step(gf);
        int th = Step(thf);
        return (t << 16) | (g << 8) | th;
    }

    private static int Step(float v)
    {
        int s = Mathf.RoundToInt(Mathf.Clamp01(v) * 15f);
        return s * 17;   // 0..255 in 16 steps
    }
}
