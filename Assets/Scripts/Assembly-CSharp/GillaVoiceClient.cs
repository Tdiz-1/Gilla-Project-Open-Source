// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The room's voice connection: Photon Voice following the Fusion runner (on the runner's object, in
// place of a plain FusionVoiceClient). On top of Photon's own:
//  - the voice client signs in as the same user as the game (or, where the game needs a ticket,
//    with a fresh ticket of its own: one ticket can't be used twice), and joins its voice room
//    with user ids published, so a voice can be matched to whoever sent it;
//  - a voice is only played from an ape whose owner really sent it (nobody can talk out of
//    someone else's ape): VoiceFrom / Theirs;
//  - every remote voice it links plays at your voice volume (GillaVoiceVolume);
//  - it puts the gate on your recorder (GillaVoiceGate: moderation mute and push to talk);
//  - it notices when voice is stuck outside the room for long and starts it over (StuckRestarts).
//  - every remote voice it hears is kept a minute for voice reports (Recall: GillaVoiceRecall.Listen,
//    in memory only).
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Realtime;
using Photon.Voice.Fusion;
using Photon.Voice.Unity;
using UnityEngine;

public class GillaVoiceClient : FusionVoiceClient
{
    private const float StuckAfter = 20f;
    private const float PruneEvery = 0.5f;

    private string ticket;
    private bool fetching;
    private float retryWait = 2f;
    private float nextRetry = -1f;
    private float nextPrune;
    private NetworkRunner game;
    private bool warned;
    private float notJoinedSince = -1f;
    private int refused;
    private readonly List<Speaker> linked = new List<Speaker>();
    private readonly Dictionary<Speaker, float> boostOf = new Dictionary<Speaker, float>();

    public static GillaVoiceClient Current { get; private set; }

    public static int StuckRestarts { get; private set; }

    // Remote voices not played because they came from someone other than the ape's owner.
    public int Refused { get { return refused; } }

    // Voice is worth keeping up: the game is in a room.
    private bool Kept
    {
        get { return game != null && game.IsRunning && LeaderInRoom && !LeaderOfflineMode; }
    }

    protected override void Awake()
    {
        base.Awake();
        Current = this;
        game = GetComponent<NetworkRunner>();
        GillaVoiceVolume.Ready();
        SpeakerLinked += Linked;
        RemoteVoiceAdded += Recall;
    }

    protected override void OnDestroy()
    {
        SpeakerLinked -= Linked;
        RemoteVoiceAdded -= Recall;
        if (Current == this) Current = null;
        linked.Clear();
        boostOf.Clear();
        base.OnDestroy();
    }

    // A remote voice in the room: its last minute kept for voice reports (once per link).
    private void Recall(RemoteVoiceLink link)
    {
        if (link == null) return;
        try
        {
            GillaVoiceRecall.Listen(link, VoiceUser(link.PlayerId));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[GillaVoiceClient] couldn't keep a voice for reports: " + e.Message);
        }
    }

    private void Linked(Speaker speaker)
    {
        if (speaker == null || linked.Contains(speaker)) return;
        linked.Add(speaker);
        Loudness(speaker);
    }

    // The voice player's user id, as the voice room publishes it ("" when unknown).
    private string VoiceUser(int voicePlayer)
    {
        Room room = Client != null ? Client.CurrentRoom : null;
        if (room == null) return "";
        Photon.Realtime.Player p = room.GetPlayer(voicePlayer);
        return p != null && p.UserId != null ? p.UserId : "";
    }

    protected override bool ConnectVoice()
    {
        if (PrimaryRecorder != null) GillaVoiceGate.On(PrimaryRecorder);
        if (NetworkBootstrap.ShiftAuthNeeded)
        {
            if (string.IsNullOrEmpty(ticket))
            {
                Fetch();
                return false;
            }
            UseFusionAuthValues = false;
            Photon.Realtime.AuthenticationValues auth = new Photon.Realtime.AuthenticationValues(UserOfGame());
            auth.AuthType = Photon.Realtime.CustomAuthenticationType.Custom;
            auth.AddAuthParameter("token", ticket);
            auth.AddAuthParameter("appId", "gilla");
            auth.AddAuthParameter("sessionId", ShiftAuth.SessionId ?? "");
            Client.AuthValues = auth;
            ticket = null;
        }
        else if (game == null || game.AuthenticationValues == null)
        {
            // Same user as the game's, so each voice can be matched to its ape.
            string user = UserOfGame();
            if (!string.IsNullOrEmpty(user)) Client.AuthValues = new Photon.Realtime.AuthenticationValues(user);
        }
        bool ok = base.ConnectVoice();
        if (ok) retryWait = 2f;
        else Later();
        return ok;
    }

    private string UserOfGame()
    {
        if (game == null) return null;
        try
        {
            string user = game.UserId;
            if (!string.IsNullOrEmpty(user)) return user;
            if (game.IsRunning) return game.GetPlayerUserId(game.LocalPlayer);
        }
        catch (System.Exception) { }
        return null;
    }

    private void Fetch()
    {
        if (fetching) return;
        fetching = true;
        StartCoroutine(Fetching(this));
    }

    private static IEnumerator Fetching(GillaVoiceClient client)
    {
        string got = null;
        yield return ShiftAuth.RefreshPhotonTicket((ok, fresh) => got = ok ? fresh : null);
        if (client != null) client.Fetched(got);
    }

    private void Fetched(string got)
    {
        fetching = false;
        if (string.IsNullOrEmpty(got))
        {
            Later();
            return;
        }
        ticket = got;
        retryWait = 2f;
        nextRetry = Time.unscaledTime;
    }

    // Try again after a while, longer each time.
    private void Later()
    {
        nextRetry = Time.unscaledTime + retryWait;
        retryWait = Mathf.Min(retryWait * 2f, 60f);
    }

    protected override void Update()
    {
        base.Update();
        float now = Time.unscaledTime;
        if (nextRetry >= 0f && now >= nextRetry && !fetching)
        {
            nextRetry = -1f;
            if (Kept && (ClientState == ClientState.Disconnected || ClientState == ClientState.PeerCreated))
            {
                ConnectAndJoinRoom();
            }
        }
        Watch();
        if (now >= nextPrune)
        {
            nextPrune = now + PruneEvery;
            Prune();
        }
    }

    // Voice should be in the room whenever the game is: if it isn't for long, start it over.
    private void Watch()
    {
        float now = Time.unscaledTime;
        if (!Kept || ClientState == ClientState.Joined)
        {
            notJoinedSince = -1f;
            warned = false;
            return;
        }
        if (notJoinedSince < 0f)
        {
            notJoinedSince = now;
            return;
        }
        if (now - notJoinedSince < StuckAfter || fetching) return;
        notJoinedSince = now;
        StuckRestarts++;
        if (!warned)
        {
            warned = true;
            Debug.LogWarning(string.Format("[GillaVoiceClient] voice is out of the room ({0}) while the game is in it: starting it over", ClientState));
        }
        if (Client.IsConnected)
        {
            Client.Disconnect();   // the follow-the-game logic connects again from Disconnected
        }
        else
        {
            ConnectAndJoinRoom();
        }
    }

    // Forget speakers that are gone, and keep the rest at your voice volume.
    private void Prune()
    {
        for (int i = linked.Count - 1; i >= 0; i--)
        {
            Speaker s = linked[i];
            if (s == null || !s.IsLinked)
            {
                if (s != null) boostOf.Remove(s);
                else CleanBoosts();
                linked.RemoveAt(i);
                continue;
            }
            Loudness(s);
        }
    }

    private void CleanBoosts()
    {
        List<Speaker> dead = null;
        foreach (KeyValuePair<Speaker, float> kv in boostOf)
        {
            if (kv.Key == null) (dead ?? (dead = new List<Speaker>())).Add(kv.Key);
        }
        if (dead != null) for (int i = 0; i < dead.Count; i++) boostOf.Remove(dead[i]);
    }

    private void Loudness(Speaker s)
    {
        float f = GillaVoiceVolume.Factor;
        AudioSource src = s.GetComponent<AudioSource>();
        if (src != null)
        {
            float v = Mathf.Clamp01(f);
            if (!Mathf.Approximately(src.volume, v)) src.volume = v;
        }
        VoiceBoost boost = s.GetComponent<VoiceBoost>();
        if (boost != null)
        {
            float baseGain;
            if (!boostOf.TryGetValue(s, out baseGain))
            {
                baseGain = boost.gain;
                boostOf[s] = baseGain;
            }
            float g = Mathf.Clamp(baseGain * Mathf.Max(1f, f), 1f, 6f);
            if (!Mathf.Approximately(boost.gain, g)) boost.gain = g;
        }
    }

    protected override bool JoinVoiceRoom(string voiceRoomName)
    {
        if (string.IsNullOrEmpty(voiceRoomName)) return false;
        EnterRoomParams p = new EnterRoomParams
        {
            RoomName = voiceRoomName,
            RoomOptions = new RoomOptions { IsVisible = false, PlayerTtl = 2000, PublishUserId = true }
        };
        return Client.OpJoinOrCreateRoom(p);
    }

    protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId, byte voiceId, object userData)
    {
        if (userData is NetworkId && game != null && game.IsRunning)
        {
            NetworkId id = (NetworkId)userData;
            NetworkObject obj = id.IsValid ? game.FindObject(id) : null;
            if (obj != null)
            {
                string owner = null;
                try { owner = game.GetPlayerUserId(obj.StateAuthority); } catch (System.Exception) { }
                if (!VoiceFrom(playerId, owner))
                {
                    refused++;
                    if (refused <= 3)
                    {
                        Debug.LogWarning(string.Format("[GillaVoiceClient] voice {0}/{1} claims an ape that isn't its sender's: not played", playerId, voiceId));
                    }
                    return null;
                }
            }
        }
        return base.InstantiateSpeakerForRemoteVoice(playerId, voiceId, userData);
    }

    // The voice player is that user, or one of them isn't known (then it can't be told apart).
    private bool VoiceFrom(int voicePlayer, string user)
    {
        if (string.IsNullOrEmpty(user)) return true;
        string sender = VoiceUser(voicePlayer);
        if (string.IsNullOrEmpty(sender)) return true;
        return sender == user;
    }

    // This speaker plays that user's own voice (false only when it's known to be someone else's).
    public static bool Theirs(Speaker speaker, string user)
    {
        if (speaker == null || speaker.RemoteVoice == null) return false;
        GillaVoiceClient c = Current;
        if (c == null) return true;
        return c.VoiceFrom(speaker.RemoteVoice.PlayerId, user);
    }
}
