// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3). The room connection: which lobby you're in (Kind),
// joining rooms (public by Photon's matchmaking, or by a code), your ape in the room, voice, and what
// happens when a room goes wrong.
//  - Joins go Ask -> Join (async void: catches what JoinCore throws) -> JoinCore (one at a time: one asked
//    for while joining waits as "queued", the newest wins; the runner, the start with a 45 s limit, and
//    what the result means).
//  - Words (OfflineWhy, JoinWhy...), rooms (places, gating, kicks, rejoining), the party and the mic are
//    in the other NetworkBootstrap.*.cs files.
// OPEN SOURCE: no sign-in of any kind. A join never waits on a login, never fetches a ticket and never sends
// Photon AuthValues; PlayFab is never asked before a join. Use your own Photon app id (PhotonAppSettings).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Fusion;
using Fusion.Photon.Realtime;
using Photon.Voice.Unity;

public partial class NetworkBootstrap : MonoBehaviour
{
    public enum Lobby
    {
        Regular = 0,
        Monster = 1,
        Splash = 2,
        Sandbox = 3,
        Pvp = 4
    }

    // What to do after a room turned you away (NextAfterRefused).
    public enum AfterRefused
    {
        Random = 0,
        OwnRoom = 1,
        Later = 2
    }

    // What a room's places say about it for a party (GateForParty).
    public enum PlacesGate
    {
        Leave = 0,
        Hide = 1,
        Show = 2
    }

    // Why a join was asked for.
    private enum Look
    {
        None = 0,     // the game's own (start-up, a mode button, the computer)
        Typed = 1,    // a code typed at the computer
        Before = 2,   // back to where you were (a dropped room, after idling, a party look that didn't fit)
        Probe = 3     // a friend's or the party's room, by its code
    }

    public NetworkObject apePrefab;
    [Tooltip("What every room's name starts with: this, the version, the kind of lobby and the code.")]
    public string roomName = "Gilla";
    public const int NetVersion = 93;   // v93 build 515899, as the owner set it (the shipped build put 95 in room names, "-v95-")
    public const int PublicCodeLength = 5;
    public const string CodeChars = "BCDFGHJKLMNPQRSTVWXZ23456789";
    public static int TestRoomSize;
    public static int FullRoomsMet;
    public const string PlayTestRooms = "Library/GillaPlayTestRooms.txt";
    [Header("Local rig (what the others see you do)")]
    public Transform head;
    [Tooltip("The collision-corrected hand followers, so your hands stop on walls for the others too.")]
    public Transform leftHand;
    [Tooltip("The collision-corrected hand followers, so your hands stop on walls for the others too.")]
    public Transform rightHand;
    public ApeColor localColor;
    public MicLevel mic;
    [Tooltip("Your ape's finger posers, left then right: what your fingers are doing.")]
    public HandPoser fingersL;
    [Tooltip("Your ape's finger posers, left then right: what your fingers are doing.")]
    public HandPoser fingersR;
    [Tooltip("Tears your own apes: which parts you have lost.")]
    public DismemberGroup tearing;
    [Tooltip("Sends your microphone to the room's voice chat. It owns the mic while you are in a room (the Quest lets one thing record at a time), so the mouth's MicLevel follows its loudness then.")]
    public Recorder voice;
    private const string KindProperty = "kind";
    private const string HomeProperty = "home";
    public const float SettleSeconds = 5;
    private const int MostFullTries = 5;
    // Build: Leave waits 10 s for Fusion's shutdown, a start gets 45 s.
    private const float LeaveTimeout = 10f;
    private const int StartTimeoutMs = 45000;
    // Build: after a room turned you away, the next public joins scatter (random matching) for 10 min.
    private const float ScatterSeconds = 600f;
    private const string PlayerIdKey = "GillaPlayerId";

    private NetworkRunner kept;
    private float askedAt = -1f;
    private float joinedAt;
    internal static string playerId;
    private NetworkRunner runner;
    private string joining;
    private string queued;
    private Lobby queuedKind;
    private Look queuedLook;
    private bool? queuedVisible;
    private int fullTries;
    // A group's public room to try first (JoinGroup), the rooms that turned you away in a row, and till when
    // public joins scatter.
    private string groupCode;
    private int refusedTries;
    private float scatterUntil;
    internal static readonly System.Random pick = new System.Random();
    private bool micAllowed;
    private bool quitting;
    private float joiningSince = -1f;
    private int joinTurn;
    // RECOVERY: kept for project callers (not in build): JoinSession's own wishes for the next join (seen in
    // a public list, must already exist).
    private bool? nextVisible;
    private bool nextMustExist;

    // Tests: the runner's app settings (null: the project's), a wait before starting (ms), and a
    // start that throws.
    public static FusionAppSettings TestAppSettings;
    public static int TestStartWait;
    public static bool TestJoinThrows;
    // Editor tests only (GillaSkewerVideoTest): the editor never joins a room, so a test can't land in a real one.
    public static bool TestStayOffline;

    public static string KindCode(Lobby kind)
    {
        if (kind == Lobby.Monster) return "MONSTER";
        if (kind == Lobby.Splash) return "SPLASH";
        if (kind == Lobby.Sandbox) return "SANDBOX";
        if (kind == Lobby.Pvp) return "PVP";
        return "";
    }

    public static Lobby KindOf(string code)
    {
        if (code == "MONSTER") return Lobby.Monster;
        if (code == "SPLASH") return Lobby.Splash;
        if (code == "SANDBOX") return Lobby.Sandbox;
        if (code == "PVP") return Lobby.Pvp;
        return Lobby.Regular;
    }

    // A fresh code for a public room of your own: five of CodeChars.
    public static string NewPublicCode()
    {
        char[] chars = new char[PublicCodeLength];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = CodeChars[pick.Next(CodeChars.Length)];
        }
        return new string(chars);
    }

    // Build: "" (a play-test build's rooms had their own tag; this one has none).
    public static string RoomTag { get { return ""; } }

    private static bool InPlayTest { get { return false; } }

    public static NetworkBootstrap Instance { get; private set; }

    public string RoomLabel { get; private set; } = "OFFLINE";

    // In a room the public can find: visible, or hidden only while its places are held for a party.
    public bool IsPublicRoom
    {
        get
        {
            if (runner == null || !runner.IsRunning) return false;
            SessionInfo info = runner.SessionInfo;
            if (info == null) return false;
            if (info.IsVisible || HeldForParty) return true;
            return Marked(info);
        }
    }

    public Lobby Kind { get; private set; }

    public string KindLabel { get { return LabelOf(Kind); } }

    public static string LabelOf(Lobby kind)
    {
        if (kind == Lobby.Monster) return "BE THE MONSTER";
        if (kind == Lobby.Splash) return "DON'T SPLASH";
        if (kind == Lobby.Sandbox) return "SANDBOX";
        if (kind == Lobby.Pvp) return "BARREL PVP";
        return "REGULAR";
    }

    // The lobby you're in, or the one a queued join goes to.
    public Lobby Going { get { return queued != null ? queuedKind : Kind; } }

    public string WaitingCode { get; private set; }

    public Lobby WaitingKind { get; private set; }

    public string TakeWaiting(Lobby kind)
    {
        string code = WaitingCode;
        string result = "";
        if (code != null && WaitingKind == kind)
        {
            WaitingCode = null;
            result = code;
        }
        return result;
    }

    // The room's "kind" property (the lobby it belongs to), or otherwise.
    private Lobby RoomKind(Lobby otherwise)
    {
        if (runner != null)
        {
            SessionInfo info = runner.SessionInfo;
            if (info != null && info.Properties != null && info.Properties.TryGetValue(KindProperty, out SessionProperty prop) && prop.IsInt)
            {
                return (Lobby)(int)prop;
            }
        }
        return otherwise;
    }

    public bool Joining { get; private set; }

    public NetworkRunner Runner { get { return runner; } }

    // Whether r is the room this keeps (not an old one being left, nor someone else's).
    public bool Kept(NetworkRunner r)
    {
        return r != null && r == kept;
    }

    // Whether this client is the room's master (or alone, single player).
    public static bool MasterHere(NetworkRunner r)
    {
        return r != null && (r.IsSharedModeMasterClient || r.GameMode == GameMode.Single);
    }

    public int PlayerCount
    {
        get
        {
            if (runner != null && runner.IsRunning)
            {
                SessionInfo info = runner.SessionInfo;
                if (info != null) return info.PlayerCount;
            }
            return 0;
        }
    }

    // In a room for at least SettleSeconds.
    public bool Settled
    {
        get
        {
            if (runner != null && runner.IsRunning)
            {
                return Time.unscaledTime - joinedAt >= SettleSeconds;
            }
            return false;
        }
    }

    public static string PlayerId
    {
        get
        {
            if (playerId == null)
            {
                if (PlayerPrefs.HasKey(PlayerIdKey))
                {
                    playerId = PlayerPrefs.GetString(PlayerIdKey);
                    return playerId;
                }
                if (!Application.isPlaying)
                {
                    return "0000000000000000";
                }
                Guid guid = Guid.NewGuid();
                playerId = BitConverter.ToString(guid.ToByteArray(), 0, 8).Replace("-", "");
                PlayerPrefs.SetString(PlayerIdKey, playerId);
                PlayerPrefs.Save();
            }
            return playerId;
        }
    }

    public static void SetPlayerId(string id)
    {
        if (string.IsNullOrEmpty(id) || id == playerId) return;
        playerId = id;
        PlayerPrefs.SetString(PlayerIdKey, id);
        PlayerPrefs.Save();
    }

    // Photon's matchmaking: random while rooms keep turning you away, else the fullest room first.
    private static Fusion.Photon.Realtime.MatchmakingMode Matching(bool scattered)
    {
        return scattered ? Fusion.Photon.Realtime.MatchmakingMode.RandomMatching : Fusion.Photon.Realtime.MatchmakingMode.FillRoom;
    }

    // What to do after this many rooms in a row turned you away: another random room twice, then a room of
    // your own, then wait and try again.
    public static AfterRefused NextAfterRefused(int refused)
    {
        if (refused < 3) return AfterRefused.Random;
        return refused == 3 ? AfterRefused.OwnRoom : AfterRefused.Later;
    }

    // Whether the start failed because the room turned you away (Photon's plugin error 32752).
    public static bool RoomRefused(ShutdownReason why, string message)
    {
        if (why != ShutdownReason.Error) return false;
        return Has(message ?? "", "32752");
    }

    // Whether code names one of the game's own public rooms.
    public bool IsPublicCode(string code)
    {
        if (string.IsNullOrEmpty(code)) return false;
        return IsGamesPublicRoom(Prefix + code);
    }

    private void Awake()
    {
        Instance = this;
        if (GetComponent<GillaOnline>() == null)
        {
            gameObject.AddComponent<GillaOnline>();
        }
        if (voice != null && voice.GetComponent<GillaVoiceGate>() == null)
        {
            voice.gameObject.AddComponent<GillaVoiceGate>();
        }
        if (voice != null && voice.MicrophoneType != Recorder.MicType.Unity)
        {
            voice.RecordingEnabled = false;
            voice.MicrophoneType = Recorder.MicType.Unity;
        }
        if (voice != null)
        {
            voice.Bitrate = 16000;
            voice.FrameDuration = Photon.Voice.OpusCodec.FrameDuration.Frame60ms;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        MicLevel.AskOnce();
        micAllowed = MicLevel.Allowed;
        if (tearing != null)
        {
            Dismemberment[] copies = tearing.copies;
            if (copies != null)
            {
                for (int i = 0; i < copies.Length; i++)
                {
                    Dismemberment copy = copies[i];
                    if (copy == null) continue;
                    // Your own bodies wear what you're wearing (local). The first-person body has no head
                    // and wears only the skin (CosmeticWearer.skinOnly); the mirror body wears everything.
                    CosmeticWearer wearer = copy.GetComponent<CosmeticWearer>();
                    if (wearer == null) wearer = copy.gameObject.AddComponent<CosmeticWearer>();
                    wearer.local = true;
                    wearer.skinOnly = copy.parts == null || !Array.Exists(copy.parts, p => p != null && p.id == ApePart.Head && p.renderer != null);
                }
            }
        }
        JoinFirstRoom();
    }

    // The first join: a public room of the lobby you're going to.
    private void JoinFirstRoom()
    {
        JoinRoom("");
    }

    private void Update()
    {
        WatchForDrop();
        GateRoom();
        PartyTick();
        // RECOVERY: the build's Update also checks once a second whether the voice chat may record
        // (MicLevel.Allowed, GillaVoiceChat.On), restarts the mic a beat after the headset gives the game focus
        // back, and feeds the mouth from the Recorder's level meter; here those are the Mic.cs pieces.
        if (!micAllowed && MicLevel.Allowed)
        {
            micAllowed = true;
            Debug.Log("[Network] the microphone's allowed now: your voice goes to the voice chat");
            if (voice != null)
            {
                voice.RestartRecording();
            }
        }
        VoiceToMic();
        WatchMic();
    }

    // The computer's code (nothing typed: a public room) for the lobby you're going to.
    public void JoinRoom(string code)
    {
        WaitingCode = null;
        Ask(Going, code, true);
    }

    // Leaves the room (you stay in none till you join one or leave the computer's corner).
    public void Disconnect()
    {
        Disconnect("NOT CONNECTED");
    }

    public async void Disconnect(string label)
    {
        if (Joining || runner == null || !runner.IsRunning) return;
        Joining = true;
        WaitingCode = null;
        joiningSince = Time.unscaledTime;
        int mine = ++joinTurn;
        carrying = "";
        wasIn = false;
        rejoining = false;
        await Leave(runner, "leaving the room");
        if (this == null) return;
        Joining = false;
        if (mine != joinTurn) return;
        string code = queued;
        if (code != null)
        {
            queued = null;
            Join(queuedKind, code, Look.None);
            return;
        }
        RoomLabel = label;
        if (mic != null && voice != null)
        {
            mic.Restart();
        }
        Debug.Log("[Network] disconnected: in no room till you join one or leave the computer's corner");
    }

    public void JoinLobby(Lobby kind, string code)
    {
        Ask(kind, code, false);
    }

    // A group's room (GillaFriends): one of the game's public rooms is tried first, then a public room.
    public void JoinGroup(Lobby kind, string code)
    {
        if (IsPublicCode(code))
        {
            groupCode = code;
        }
        Ask(kind, "", false);
    }

    // RECOVERY: kept for project callers (not in build): a friend's or a party's room by its code, seen in a
    // public list or not; mustExist: don't make it if it's gone.
    public void JoinSession(Lobby kind, string code, bool visible, bool mustExist)
    {
        rejoining = false;
        nextVisible = visible;
        nextMustExist = mustExist;
        Join(kind, code ?? "", Look.Probe);
    }

    // What was asked for. Build: no longer a rejoin, no hop pending, when, and the code typed (if typed).
    private void Ask(Lobby kind, string code, bool typed)
    {
        rejoining = false;
        hopCode = null;
        askedAt = Time.unscaledTime;
        typedCode = typed && !string.IsNullOrEmpty(code) ? code : null;
        // RECOVERY: kept for project callers (not in build's Ask): a party's leader at the computer takes the
        // party along (Party.cs). The build does this inside JoinCore through GillaGroupJoin, which the project
        // doesn't have.
        if (typed && PartyJoin(kind, (code ?? "").Trim().ToUpperInvariant()))
        {
            return;
        }
        Join(kind, code, Look.None);
    }

    // The join and what to do if it threw.
    private async void Join(Lobby kind, string code, Look look)
    {
        if (code == null) code = "";
        int turn = joinTurn;
        try
        {
            await JoinCore(kind, code, look);
        }
        catch (Exception e)
        {
            Debug.LogWarning(string.Format("[Network] joining {0} went wrong: {1}", code.Length > 0 ? "'" + code + "'" : "the public rooms", e));
            if (this == null) return;
            if (Joining)
            {
                if (joinTurn != turn + 1) return;
                Joining = false;
                joinTurn++;
            }
            if (runner != null && runner.IsRunning) return;
            string next = queued;
            if (next != null)
            {
                queued = null;
                Join(queuedKind, next, Look.None);
                return;
            }
            RoomLabel = "OFFLINE";
            joinWhy = "COULDN'T JOIN: ERROR";
            RetryLater(kind, code);
        }
    }

    private async Task JoinCore(Lobby kind, string code, Look look)
    {
        if (TestStayOffline && Application.isEditor)
        {
            Debug.Log("[Network] editor test: staying offline");
            return;
        }
        // Moderation, before anything is left.
        if (GillaCloud.Banned)
        {
            Debug.LogWarning("[Network] not joining: this account is banned");
            RoomLabel = BanSaid();
            return;
        }
        if (GillaModeration.Kicked)
        {
            Debug.LogWarning("[Network] not joining: kicked by a moderator for " + GillaModeration.Left(GillaModeration.KickUntil - GillaModeration.ServerNowMs) + " more");
            RoomLabel = "KICKED";
            return;
        }
        // A code that's a room of another lobby, carried in its name (Carried), takes you to that lobby.
        if (code.Length > 0)
        {
            Lobby? carried = CarriedKind(code);
            if (carried.HasValue)
            {
                carryingHome = kind;   // the lobby it was carried from, the room's "home"
                kind = carried.Value;
            }
        }
        string prefix = Prefix;
        if (code.Length > 0 && GillaModeration.KeptOut != null && GillaModeration.KeptOut(prefix + code) && !GillaModeration.Avoided(prefix + code))
        {
            Debug.LogWarning("[Network] not joining '" + code + "': a moderator kicked you from that room");
            GillaModeration.SayKeptOut();
            return;
        }
        // One join at a time: one asked for meanwhile waits, the newest wins.
        if (Joining)
        {
            queued = (code == joining && kind == Kind && !nextVisible.HasValue) ? null : code;
            queuedKind = kind;
            queuedLook = look;
            queuedVisible = nextVisible;
            nextVisible = null;
            nextMustExist = false;
            return;
        }
        // A group's public room is tried first (JoinGroup).
        if (code.Length == 0 && !string.IsNullOrEmpty(groupCode) && look != Look.Before)
        {
            code = groupCode;
            groupCode = null;
            nextVisible = true;
        }
        bool looking = look == Look.Probe;
        bool typed = typedCode != null && code.Length > 0 && code == typedCode;
        if (typed) typedCode = null;
        bool goingPublic = code.Length == 0;
        bool visible = nextVisible ?? goingPublic;
        bool mustExist = nextMustExist;
        nextVisible = null;
        nextMustExist = false;
        bool ownRoom = !goingPublic && !visible;
        int mine = ++joinTurn;
        joining = code;
        Joining = true;
        joiningSince = Time.unscaledTime;
        wasIn = false;
        string cameFrom = "";
        bool cameFromPublic = false;
        Lobby cameFromKind = Kind;
        if (runner != null && runner.IsRunning)
        {
            cameFrom = RoomCode;
            cameFromPublic = IsPublicRoom;
        }
        Kind = kind;
        float askedFrom = Time.unscaledTime;
        float leftAt = askedFrom;
        bool voiced = false;
        string failure = null;
        StartGameResult result = null;
        NetworkRunner mineRunner = null;
        bool gaveUp = false;
        try
        {
            if (runner != null)
            {
                NetworkRunner old = runner;
                kept = null;
                await Leave(old, "leaving the old room");
                if (this == null) return;
            }
            leftAt = Time.unscaledTime;
            GameObject runnerObject = new GameObject("Runner " + prefix + code);
            runnerObject.transform.SetParent(transform, false);
            mineRunner = runnerObject.AddComponent<NetworkRunner>();
            runner = mineRunner;
            kept = mineRunner;
            if (voice != null)
            {
                // The game's own voice client (owner checks, volume, gate).
                GillaVoiceClient voiceClient = runnerObject.AddComponent<GillaVoiceClient>();
                voiceClient.PrimaryRecorder = voice;
                if (mic != null)
                {
                    mic.externalOnly = true;
                    voiced = true;
                }
            }
            Dictionary<string, SessionProperty> properties = new Dictionary<string, SessionProperty>();
            properties.Add(KindProperty, (SessionProperty)(int)kind);
            if (CarriedKind(code).HasValue)
            {
                properties.Add(HomeProperty, (SessionProperty)(int)carryingHome);
            }
            StartGameArgs args = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = goingPublic ? null : prefix + code,
                SessionNameGenerator = goingPublic ? new Func<string>(() => prefix + NewPublicCode()) : null,
                CustomLobbyName = PublicLobbyOf(kind),
                SessionProperties = properties,
                MatchmakingMode = new Fusion.Photon.Realtime.MatchmakingMode?(Matching(Time.unscaledTime < scatterUntil)),
                IsVisible = new bool?(visible),
                PlayerCount = TestRoomSize < 1 ? (int?)null : new int?(TestRoomSize),
                // Fusion's default, but rooms can't make you change scenes.
                SceneManager = runnerObject.AddComponent<GillaNetworkScenes>(),
                ObjectProvider = runnerObject.AddComponent<NetworkObjectProviderDefault>()
            };
            if (mustExist)
            {
                args.EnableClientSessionCreation = false;
            }
            if (TestAppSettings != null)
            {
                args.CustomPhotonAppSettings = TestAppSettings;
            }
            if (TestStartWait > 0)
            {
                await Task.Delay(TestStartWait);
                if (this == null) return;
            }
            if (TestJoinThrows)
            {
                throw new InvalidOperationException("test: the start throws");
            }
            Task<StartGameResult> start = mineRunner.StartGame(args);
            Task done = await Task.WhenAny(start, Task.Delay(StartTimeoutMs));
            if (this == null) return;
            if (done != start)
            {
                gaveUp = true;
                Debug.LogWarning(string.Format("[Network] joining '{0}{1}' hadn't got anywhere after {2:0.#} s: given up on", prefix, code, StartTimeoutMs / 1000f));
                failure = "Timeout";
                await Leave(mineRunner, "giving up on the join");
                if (this == null) return;
            }
            else
            {
                result = start.Result;
            }
        }
        catch (Exception e)
        {
            failure = e.GetType().Name + ": " + e.Message;
            Debug.LogWarning("[Network] joining '" + prefix + code + "' went wrong: " + failure);
        }
        if (this == null) return;
        joiningSince = -1f;

        string next = queued;
        Joining = false;
        if (mine != joinTurn || next != null)
        {
            // let go of: something newer took over (or was asked for meanwhile)
            if (mineRunner != null && mineRunner.IsRunning && mineRunner != runner)
            {
                Debug.Log("[Network] the join to '" + prefix + code + "' came back after it was let go of: leaving whatever it got");
                await Leave(mineRunner, "leaving a join that was let go of");
            }
            if (mine == joinTurn && next != null)
            {
                queued = null;
                nextVisible = queuedVisible;
                queuedVisible = null;
                Join(queuedKind, next, queuedLook);
            }
            return;
        }
        bool ok = !gaveUp && failure == null && result != null && result.Ok && mineRunner != null && mineRunner.IsRunning;
        if (ok)
        {
            fullTries = 0;
            refusedTries = 0;
            joinWhy = "";
            JoinDetail = "";
            joinedAt = Time.unscaledTime;
            wasIn = true;
            if (look == Look.Before)
            {
                rejoining = false;
                rejoinFails = 0;
            }
            Lobby roomKind = RoomKind(kind);
            string name = runner.SessionInfo.Name ?? "";
            string label = name.StartsWith(prefix) ? name.Substring(prefix.Length) : name;
            // A public room the game didn't make (someone made one with a public room's name): kept out of
            // it for an hour, on to one of your own.
            if (goingPublic && !IsGamesPublicRoom(name))
            {
                Debug.LogWarning("[Network] '" + name + "' isn't a public room the game makes: on to one of your own");
                GillaModeration.Avoid(name, 3600f);
                freshPublic = true;
                Join(kind, "", Look.None);
                return;
            }
            if (goingPublic && GillaModeration.KeptOut != null && GillaModeration.KeptOut(name))
            {
                Debug.LogWarning("[Network] '" + name + "' is a room a moderator kicked you from: on to another");
                freshPublic = true;
                Join(kind, "", Look.None);
                return;
            }
            if (!goingPublic && roomKind != kind && (typed || looking))
            {
                Debug.Log("[Network] '" + code + "' is a room of " + LabelOf(roomKind) + ", and you're in " + LabelOf(kind) + ": looking for anyone who's brought it here");
                if (Hop(code, roomKind, kind))
                {
                    kind = roomKind;
                }
                else
                {
                    WaitingCode = code;
                    WaitingKind = roomKind;
                    nextVisible = cameFromPublic;
                    Join(kind, cameFromPublic ? cameFrom : (cameFromKind == kind ? cameFrom : ""), Look.Before);
                    return;
                }
            }
            else if (!goingPublic && roomKind != kind)
            {
                // back somewhere that's now another lobby's room: to a public room of yours instead
                WaitingCode = code;
                WaitingKind = roomKind;
                Join(kind, "", Look.None);
                return;
            }
            Kind = kind;
            RoomLabel = Shown(label);
            Carry(label, kind, ownRoom);
            runner.Spawn(apePrefab, new Vector3?(Vector3.zero), new Quaternion?(Quaternion.identity), new PlayerRef?(runner.LocalPlayer), null, (NetworkSpawnFlags)0);
            float now = Time.unscaledTime;
            string line = string.Format("[Network] joined '{0}' (region {1}) as player {2}, ", name, runner.SessionInfo.Region, runner.LocalPlayer.PlayerId)
                + string.Format("{0} in the room; this join {1:0.0} s (leaving {2:0.0}, ", runner.SessionInfo.PlayerCount, now - askedFrom, leftAt - askedFrom)
                + string.Format("Photon {0:0.0})", now - leftAt)
                + (askedAt >= 0f ? string.Format(", {0:0.0} s since it was asked for", now - askedAt) : "");
            Debug.Log(line);
            askedAt = -1f;
            PartyJoined(kind, label, visible, cameFrom, cameFromPublic, cameFromKind);
            return;
        }

        ShutdownReason reason = result != null ? result.ShutdownReason : ShutdownReason.Error;
        string message = result != null ? result.ErrorMessage : failure;
        Debug.LogWarning(string.Format("[Network] could not join room '{0}{1}': {2} {3}", new object[] { prefix, code, reason, message }));
        if (PartyJoinFailed(kind, code, reason, cameFrom, cameFromPublic, cameFromKind))
        {
            return;
        }
        if ((reason == ShutdownReason.GameClosed || reason == ShutdownReason.GameNotFound || reason == ShutdownReason.GameIsFull) && goingPublic && fullTries < MostFullTries)
        {
            fullTries++;
            if (reason == ShutdownReason.GameIsFull)
            {
                FullRoomsMet++;
            }
            Join(kind, "", Look.None);
            return;
        }
        fullTries = 0;
        if (RoomRefused(reason, message))
        {
            refusedTries++;
            scatterUntil = Time.unscaledTime + ScatterSeconds;
            AfterRefused after = NextAfterRefused(refusedTries);
            Debug.LogWarning(string.Format("[Network] that room turned you away ({0} in a row): {1}", refusedTries, after));
            if (after == AfterRefused.Later)
            {
                refusedTries = 0;
                RetryLater(kind, "");
            }
            else
            {
                // RECOVERY: unsure how the build picks "a room of your own": a fresh public code, seen in the list.
                if (after == AfterRefused.OwnRoom) nextVisible = true;
                Join(kind, after == AfterRefused.OwnRoom ? NewPublicCode() : "", Look.None);
            }
            return;
        }
        if (mustExist && reason == ShutdownReason.GameNotFound)
        {
            // a friend's or the party's room that's gone: a public room of that lobby
            Join(kind, "", Look.None);
            return;
        }
        if (!goingPublic && typed && reason == ShutdownReason.GameIsFull)
        {
            Debug.Log("[Network] '" + code + "' is full in " + LabelOf(kind) + ": back where you were");
            nextVisible = cameFromPublic;
            Join(cameFromKind, cameFrom, Look.Before);
            RoomLabel = "ROOM FULL";
            return;
        }
        if (look == Look.Before && !quitting)
        {
            RetryLater(kind, code);
        }
        RoomLabel = reason == ShutdownReason.GameIsFull ? "ROOM FULL" : "OFFLINE";
        joinWhy = failure != null && !gaveUp ? "" : JoinWhy(reason, message);
        JoinDetail = ((goingPublic ? "PUBLIC " : "CODE ") + (goingPublic ? LabelOf(kind) : code) + " " + reason + " " + (message ?? "")).Trim();
        if (mic != null && voiced)
        {
            mic.Restart();
        }
    }

    // The Photon lobby a kind's public rooms are listed in: prefix, the kind's code, "lobby".
    public string PublicLobbyOf(Lobby kind)
    {
        string kindCode = KindCode(kind);
        return Prefix + (kindCode.Length > 0 ? kindCode + "-" : "") + "lobby";
    }

    // RECOVERY: kept for project callers (not in build): PublicLobbyOf.
    public string LobbyName(Lobby kind)
    {
        return PublicLobbyOf(kind);
    }

    // Shuts a runner down, waiting at most LeaveTimeout for Fusion.
    private static async Task Leave(NetworkRunner r, string what)
    {
        if (r == null) return;
        Task done = r.Shutdown(true, ShutdownReason.Ok, false);
        Task first = await Task.WhenAny(done, Task.Delay((int)(LeaveTimeout * 1000f)));
        if (first != done)
        {
            Debug.LogWarning(string.Format("[Network] {0}: Fusion's shutdown hadn't finished after {1} s, so on without it", what, LeaveTimeout));
        }
        else if (done.IsFaulted)
        {
            Debug.LogWarning("[Network] " + what + " went wrong: " + done.Exception.GetBaseException().Message);
        }
    }
}
