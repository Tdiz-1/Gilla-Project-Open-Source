// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (method by method), on the project's Photon Voice (LoadBalancingTransport2,
// ExitGames EventData) where the build's newer Photon differs.
// The room's voice connection: Photon Voice following the Fusion runner. On top of Photon's own:
//  - it stands in front of Photon Voice on the room's events (Guard / Heard): every voice event and frame from
//    another player goes through GillaVoiceDoor first (rates, shapes, at most two voices each, each named for an
//    ape), and what the door refuses never reaches Photon Voice; voices it shut out are taken out (Tend);
//  - voice descriptions go through the door too (Described) before Photon Voice makes a decoder;
//  - a voice is only played from an ape whose owner really sent it (InstantiateSpeakerForRemoteVoice, Theirs);
//  - every remote voice is kept half a minute for voice reports (Recall: GillaVoiceRecall.Track);
//  - with voice chat off (GillaVoiceChat.Off) it leaves the voice room and takes nothing in (HoldOff);
//  - voice packets that can't be read are dropped at the door (GillaVoiceDoor), so a bad packet can't break it.
//
// OPEN SOURCE: no sign-in. The voice client always uses the game's own auth values (UseFusionAuthValues: no
// ticket, no custom auth); the old ticket path and the sign-in-only owner checks are gone.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ExitGames.Client.Photon;
using Fusion;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.Fusion;
using Photon.Voice.Unity;
using UnityEngine;

public class GillaVoiceClient : FusionVoiceClient
{

    private float nextPrune;
    private NetworkRunner game;
    private bool heldOff;
    private float nextLeave;
    private readonly GillaVoiceDoor door = new GillaVoiceDoor();
    private Action<EventData> voiceEvents;
    private VoiceClient.RemoteVoiceInfoDelegate voiceInfos;
    private readonly List<byte> theirs = new List<byte>(4);
    private readonly List<KeyValuePair<int, byte>> made = new List<KeyValuePair<int, byte>>(32);
    private float nextSweep;
    private float nextOddLog;

    public static GillaVoiceClient Current { get; private set; }


    // Photon Voice hears the room only through Heard.
    public bool Guarded { get; private set; }

    public bool HeldOff { get { return heldOff; } }

    public int Dropped { get { return door.Dropped; } }

    public int Hostile { get { return door.Hostile; } }

    public int ShutOut { get { return door.ShutOut; } }

    // RECOVERY: kept for project callers (not in build): voices not played or shut out here.
    public int Refused { get { return door.ShutOut; } }

    protected override void Awake()
    {
        base.Awake();
        game = GetComponent<NetworkRunner>();
        UseFusionAuthValues = true;
        Current = this;
        RemoteVoiceAdded += Recall;
        Guard();
    }

    protected override void OnDestroy()
    {
        RemoteVoiceAdded -= Recall;
        if (Current == this) Current = null;
        base.OnDestroy();
    }

    // A remote voice in the room: what it says is kept for voice reports.
    private void Recall(RemoteVoiceLink link)
    {
        string user = VoiceUser(link.PlayerId);
        if (string.IsNullOrEmpty(user) && link.VoiceInfo.UserData is NetworkId id && id.Raw != 0 && game != null)
        {
            NetworkObject obj = game.FindObject(id);
            NetworkApe ape = obj != null ? obj.GetComponent<NetworkApe>() : null;
            if (ape != null) user = ape.PhotonUser;
        }
        GillaVoiceRecall.Recording kept = GillaVoiceRecall.Track(user);
        if (kept == null) return;
        GillaVoiceReports.Refresh();
        int rate = link.VoiceInfo.SamplingRate;
        int channels = link.VoiceInfo.Channels;
        link.FloatFrameDecoded += f =>
        {
            if (f == null || f.Buf == null) return;
            if (GillaVoiceChat.Off) return;
            kept.Add(f.Buf, rate, channels);
        };
        link.RemoteVoiceRemoved += kept.Unlinked;
    }

    // The voice player's user id, as the voice room publishes it (null when unknown).
    private string VoiceUser(int voicePlayer)
    {
        Room room = Client != null ? Client.CurrentRoom : null;
        if (room == null) return null;
        Photon.Realtime.Player p = room.GetPlayer(voicePlayer);
        return p != null ? p.UserId : null;
    }

    protected override bool ConnectVoice()
    {
        if (!Guarded || GillaVoiceChat.Off) return false;
        if (game != null && game.AuthenticationValues == null)
        {
            // The game signs in with no auth values, so Photon Voice would
            // make up a user id of its own; the game's own user id is used instead, so each voice can be matched to
            // its ape and kept for reports under the leaderboard's id. Not in the build (its runner always had them).
            string user = UserOfGame();
            if (!string.IsNullOrEmpty(user)) Client.AuthValues = new Photon.Realtime.AuthenticationValues(user);
        }
        return base.ConnectVoice();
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
        catch (Exception) { }
        return null;
    }

    protected override void Update()
    {
        base.Update();
        float now = Time.unscaledTime;
        if (now >= nextPrune)
        {
            nextPrune = now + 10f;
            GillaVoiceRecall.Prune(DateTime.UtcNow.Ticks);
        }
        if (!Guarded) return;
        if (HoldOff()) return;
        Tend();
    }

    // Voice chat off: out of the voice room. Back on: in again.
    private bool HoldOff()
    {
        bool off = GillaVoiceChat.Off;
        float now = Time.unscaledTime;
        if (off)
        {
            if (!heldOff)
            {
                heldOff = true;
                nextLeave = 0f;
                Debug.Log("[Voice] voice chat is off: not in the voice room");
            }
            try
            {
                ClientState state = ClientState;
                if (state != ClientState.PeerCreated && state != ClientState.Disconnecting &&
                    state != ClientState.Disconnected && now >= nextLeave)
                {
                    nextLeave = now + 2f;
                    Client.Disconnect();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voice] couldn't leave the voice room with voice chat off: " + e.Message);
            }
        }
        else if (heldOff)
        {
            heldOff = false;
            Debug.Log("[Voice] voice chat is on: joining the voice room");
            if (game != null && game.IsRunning && game.SessionInfo.IsValid &&
                (ClientState == ClientState.PeerCreated || ClientState == ClientState.Disconnected))
            {
                ConnectAndJoinRoom();
            }
        }
        return off;
    }

    protected override bool JoinVoiceRoom(string voiceRoomName)
    {
        if (string.IsNullOrEmpty(voiceRoomName)) return base.JoinVoiceRoom(voiceRoomName);
        EnterRoomParams p = new EnterRoomParams
        {
            RoomName = voiceRoomName,
            RoomOptions = new RoomOptions { IsVisible = false, PlayerTtl = 2000, PublishUserId = true }
        };
        return Client.OpJoinOrCreateRoom(p);
    }

    protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId, byte voiceId, object userData)
    {
        if (!(userData is NetworkId id) || !id.IsValid) return null;
        if (game == null || !game.IsRunning) return null;
        return base.InstantiateSpeakerForRemoteVoice(playerId, voiceId, userData);
    }

    // Takes Photon Voice's place on the room's events and voice descriptions.
    private void Guard()
    {
        LoadBalancingTransport rt = Client;
        VoiceClient vc = VoiceClient;
        if (rt == null || vc == null)
        {
            Debug.LogError("[Voice] no voice client to guard: no voice");
            return;
        }
        FieldInfo f = typeof(LoadBalancingClient).GetField("EventReceived", BindingFlags.NonPublic | BindingFlags.Instance);
        Action<EventData> all = f != null ? f.GetValue(rt) as Action<EventData> : null;
        Action<EventData> theirsIs = null;
        if (all != null)
        {
            foreach (Delegate d in all.GetInvocationList())
            {
                if (d.Method.Name == "onEventActionVoiceClient" && d.Target == rt)
                {
                    theirsIs = (Action<EventData>)d;
                    break;
                }
            }
        }
        if (theirsIs == null)
        {
            Debug.LogError("[Voice] couldn't find Photon Voice's hearing of the room's events to stand in front of: no voice");
            return;
        }
        f.SetValue(rt, Delegate.Remove(all, theirsIs));
        voiceEvents = theirsIs;
        rt.EventReceived += Heard;
        all = f.GetValue(rt) as Action<EventData>;
        bool stillTheirs = false;
        bool ours = false;
        if (all != null)
        {
            foreach (Delegate d in all.GetInvocationList())
            {
                if (d.Method.Name == "onEventActionVoiceClient") stillTheirs = true;
                if (d.Target == (object)this && d.Method.Name == "Heard") ours = true;
            }
        }
        if (stillTheirs || !ours)
        {
            Debug.LogError("[Voice] the guard didn't take Photon Voice's place on the room's events: no voice");
            return;
        }
        door.UserOf = VoiceUser;
        door.IsPlayer = user => true;   // no sign-in: every voice user counts as a player
        door.NamesAnApe = what => what is NetworkId n && n.Raw != 0;
        door.Shutting = Shut;
        voiceInfos = vc.OnRemoteVoiceInfoAction;
        vc.OnRemoteVoiceInfoAction = Described;
        vc.SuppressInfoDuplicateWarning = true;
        rt.StateChanged += (from, to) =>
        {
            if (from == ClientState.Joined || to == ClientState.Joined) Forget();
        };
        if (VoiceLogger != null) VoiceLogger.LogLevel = (Photon.Voice.LogLevel)1;
        Guarded = true;
    }

    private void Forget()
    {
        door.Reset();
    }

    // Every room event, in front of Photon Voice: voice events and frames from others go through the door.
    private void Heard(EventData ev)
    {
        byte code = ev.Code;
        int from = ev.Sender;
        bool voice = code == 202 || code == 203;
        if (voice && !(Client != null && Client.LocalPlayer != null && from == Client.LocalPlayer.ActorNumber))
        {
            if (GillaVoiceChat.Off && code == 203) return;
            float now = Time.unscaledTime;
            if (code == 203)
            {
                object data = ev.CustomData;
                byte[] buf;
                int off, len;
                ByteArraySlice slice = data as ByteArraySlice;
                if (slice != null)
                {
                    buf = slice.Buffer;
                    off = slice.Offset;
                    len = slice.Count;
                }
                else
                {
                    buf = data as byte[];
                    off = 0;
                    len = buf != null ? buf.Length : 0;
                }
                try
                {
                    if (door.Frame(from, buf, off, len, now)) voiceEvents(ev);
                }
                catch (Exception e)
                {
                    door.Unreadable(from, e.GetType().Name);
                }
                return;
            }
            try
            {
                if (door.Event(from, ev.CustomData, now))
                {
                    voiceEvents(ev);
                    door.Handed(from);
                }
            }
            catch (Exception e)
            {
                door.Unreadable(from, e.GetType().Name);
            }
            return;
        }
        try
        {
            voiceEvents(ev);
        }
        catch (Exception e)
        {
            Odd("an event " + code + " Photon Voice couldn't take (" + e.GetType().Name + ")");
        }
        if (code == 254) door.Left(from);
    }

    private void Odd(string what)
    {
        float now = Time.unscaledTime;
        if (now < nextOddLog) return;
        nextOddLog = now + 10f;
        Debug.LogWarning("[Voice] " + what);
    }

    private void Described(int channelId, int playerId, byte voiceId, VoiceInfo info, ref RemoteVoiceOptions options)
    {
        if (!(Client != null && Client.LocalPlayer != null && Client.LocalPlayer.ActorNumber == playerId))
        {
            try
            {
                if (!door.Describe(playerId, voiceId, (int)info.Codec, info.SamplingRate, info.Channels, info.FrameDurationUs,
                        info.UserData, Time.unscaledTime))
                {
                    return;
                }
            }
            catch (Exception e)
            {
                Odd("a voice described that this headset couldn't set up (" + e.GetType().Name + ": " + e.Message + ")");
                return;
            }
        }
        if (voiceInfos != null) voiceInfos(channelId, playerId, voiceId, info, ref options);
    }

    // The door shut a voice player out.
    private void Shut(int actor, string user, string reason, string what)
    {
        user = user ?? "";
        Debug.LogWarning(string.Format("[Voice] voice player {0}{1} {2}: nothing more is taken from them here",
            actor, user.Length > 0 ? " (" + user + ")" : "", what));
    }

    // Takes out voices the door refused or shut out, and sweeps who's still there.
    private void Tend()
    {
        VoiceClient vc = VoiceClient;
        try
        {
            if (vc != null && (door.Unmade.Count > 0 || door.Emptied.Count > 0))
            {
                foreach (KeyValuePair<int, byte> kv in door.Unmade)
                {
                    if (Made(vc, kv.Key, kv.Value)) vc.onVoiceRemove(kv.Key, new byte[] { kv.Value });
                }
                foreach (int actor in door.Emptied)
                {
                    theirs.Clear();
                    foreach (RemoteVoiceInfo info in vc.RemoteVoiceInfos)
                    {
                        if (info.PlayerId == actor) theirs.Add(info.VoiceId);
                    }
                    if (theirs.Count > 0) vc.onVoiceRemove(actor, theirs.ToArray());
                    door.Emptying(actor);
                }
                door.Unmade.Clear();
                door.Emptied.Clear();
            }
        }
        catch (Exception e)
        {
            door.Unmade.Clear();
            door.Emptied.Clear();
            Debug.LogWarning("[Voice] couldn't take a refused voice out: " + e.Message);
        }
        float now = Time.unscaledTime;
        if (now < nextSweep) return;
        nextSweep = now + 1f;
        Room room = Client != null && ClientState == ClientState.Joined ? Client.CurrentRoom : null;
        if (vc == null || room == null) return;
        made.Clear();
        foreach (RemoteVoiceInfo info in vc.RemoteVoiceInfos) made.Add(new KeyValuePair<int, byte>(info.PlayerId, info.VoiceId));
        door.Sweep(a => room.GetPlayer(a) != null, made);
    }

    private static bool Made(VoiceClient vc, int actor, byte voiceId)
    {
        foreach (RemoteVoiceInfo info in vc.RemoteVoiceInfos)
        {
            if (info.PlayerId == actor && info.VoiceId == voiceId) return true;
        }
        return false;
    }
}
