// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source), brought up to the shipped
// build's members. The room connection: which lobby you're in (Kind), joining rooms (public by Photon's
// matchmaking, or by a code), your ape in the room, voice, and what happens when a room goes wrong.
//  - Joins go through Ask (what was asked, typed at the computer or not) -> Join (one at a time, the
//    newest wins) -> JoinCore (the runner). A typed code that turns out to be a room of another lobby
//    takes you to that lobby (Hop, GillaModeButton.Arrival).
//  - A room that drops you is joined again (WatchForDrop / rejoin with backoff; RejoinPublicInstead).
//  - A party's leader at the computer takes the party along (NetworkBootstrap.Party.cs, GillaParty).
//  - Words for why you're offline (OfflineWhy, JoinWhy...), room places and gating (NetworkBootstrap.Rooms.cs),
//    the mic (NetworkBootstrap.Mic.cs).
// No auth server in this project: ShiftAuthNeeded stays false, rooms need no sign-in.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Android;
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
        Sandbox = 3
    }

    // Why a join was asked for.
    private enum Look
    {
        None = 0,     // the game's own (start-up, a mode button, going public)
        Typed = 1,    // a code typed at the computer
        Before = 2,   // back to where you were (a dropped room, after idling, a party look that didn't fit)
        Probe = 3     // a friend's or the party's room, by its code
    }

    public NetworkObject apePrefab;
    [Tooltip("What every room's name starts with: this, the version, the kind of lobby and the code.")]
    public string roomName = "Gilla";
    public const int NetVersion = 82;   // v82 build 487427 (Christmas update: SKEWER, Christmas state and saw cuts changed what goes over the network, so v70 rooms stay apart)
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
    public const float SettleSeconds = 5;
    private const int MostFullTries = 5;
    private const float LeaveTimeout = 5f;
    private const string PlayerIdKey = "GillaPlayerId";

    private NetworkRunner kept;
    private float askedAt = -999f;
    private float joinedAt;
    private static string playerId;
    private NetworkRunner runner;
    private string joining;
    private string queued;
    private Lobby queuedKind;
    private Look queuedLook;
    private bool? queuedVisible;
    private bool waitingOnAuth;
    private string pendingCode;
    private int fullTries;
    private static readonly System.Random pick = new System.Random();
    private bool micAllowed;
    private bool quitting;
    private float joiningSince = -1f;
    private bool authWas;
    private int joinTurn;
    // The next join's own wishes (JoinSession): seen in a public list, and must already exist.
    private bool? nextVisible;
    private bool nextMustExist;

    // Tests: the runner's app settings (null: the project's), a wait before starting (ms), and a
    // start that throws.
    public static FusionAppSettings TestAppSettings;
    public static int TestStartWait;
    public static bool TestJoinThrows;
    // Editor tests only (GillaSkewerVideoTest): the editor never joins a room, so a test can't land in a real one.
    public static bool TestStayOffline;

    // No auth server for this project: rooms never wait for a sign-in.
    public static bool ShiftAuthNeeded
    {
        get { return false; }
    }

    public static string KindCode(Lobby kind)
    {
        if (kind == Lobby.Monster) return "MONSTER";
        if (kind == Lobby.Splash) return "SPLASH";
        if (kind == Lobby.Sandbox) return "SANDBOX";
        return "";
    }

    public static Lobby KindOf(string code)
    {
        if (code == "MONSTER") return Lobby.Monster;
        if (code == "SPLASH") return Lobby.Splash;
        if (code == "SANDBOX") return Lobby.Sandbox;
        return Lobby.Regular;
    }

    public static string NewPublicCode()
    {
        char[] chars = new char[PublicCodeLength];
        lock (pick)
        {
            for (int i = 0; i < chars.Length; i++)
            {
                chars[i] = CodeChars[pick.Next(CodeChars.Length)];
            }
        }
        return new string(chars);
    }

    public static string RoomTag { get { return ""; } }

    private static bool InPlayTest { get { return false; } }

    public static NetworkBootstrap Instance { get; private set; }

    public string RoomLabel { get; private set; } = "OFFLINE";

    public bool IsPublicRoom
    {
        get
        {
            if (runner != null && runner.IsRunning)
            {
                SessionInfo info = runner.SessionInfo;
                if (info != null && info.IsValid) return info.IsVisible;
            }
            return false;
        }
    }

    public Lobby Kind { get; private set; }

    public string KindLabel { get { return LabelOf(Kind); } }

    public static string LabelOf(Lobby kind)
    {
        if (kind == Lobby.Monster) return "BE THE MONSTER";
        if (kind == Lobby.Splash) return "DON'T SPLASH";
        if (kind == Lobby.Sandbox) return "SANDBOX";
        return "REGULAR";
    }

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

    private Lobby RoomKind(Lobby otherwise)
    {
        if (runner != null)
        {
            SessionInfo info = runner.SessionInfo;
            if (info != null && info.IsValid && info.Properties != null && info.Properties.TryGetValue(KindProperty, out SessionProperty prop))
            {
                if (prop.IsInt)
                {
                    int k = (int)prop;
                    if (k >= 0 && k <= (int)Lobby.Sandbox) otherwise = (Lobby)k;
                }
            }
        }
        return otherwise;
    }

    public bool Joining { get; private set; }

    public NetworkRunner Runner { get { return runner; } }

    // Whether r is the room this keeps (not an old one being left, nor someone else's).
    public bool Kept(NetworkRunner r)
    {
        return r != null && r == kept && r == runner;
    }

    public int PlayerCount
    {
        get
        {
            if (runner != null && runner.IsRunning)
            {
                SessionInfo info = runner.SessionInfo;
                if (info != null && info.IsValid) return info.PlayerCount;
            }
            return 0;
        }
    }

    public bool Settled
    {
        get
        {
            if (!Joining && runner != null && runner.IsRunning)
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
        if (!string.IsNullOrEmpty(id) && id != playerId)
        {
            playerId = id;
            PlayerPrefs.SetString(PlayerIdKey, id);
            PlayerPrefs.Save();
        }
    }

    private void Awake()
    {
        Instance = this;
        ShiftAuth.OnSessionLost += OnAuthLost;
        if (GetComponent<GillaOnline>() == null)
        {
            gameObject.AddComponent<GillaOnline>();
        }
        // Restored from the shipped build: notes why rooms end (logs only, changes nothing).
        if (GetComponent<GillaNetWatch>() == null)
        {
            gameObject.AddComponent<GillaNetWatch>();
        }
    }

    private void OnDestroy()
    {
        ShiftAuth.OnSessionLost -= OnAuthLost;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnAuthLost()
    {
        Debug.LogWarning("[Network] auth session lost, leaving room");
        RoomLabel = "OFFLINE";
        wasIn = false;
        if (runner == null) return;
        if (runner.IsRunning)
        {
            runner.Shutdown(true, ShutdownReason.Ok, false);
            if (voice != null && mic != null)
            {
                mic.Restart();
            }
        }
    }

    private void Start()
    {
        micAllowed = Permission.HasUserAuthorizedPermission("android.permission.RECORD_AUDIO");
        if (!micAllowed)
        {
            Permission.RequestUserPermission("android.permission.RECORD_AUDIO");
        }
        if (tearing != null)
        {
            Dismemberment[] copies = tearing.copies;
            if (copies != null)
            {
                for (int i = 0; i < copies.Length; i++)
                {
                    Dismemberment copy = copies[i];
                    if (copy != null && copy.parts != null)
                    {
                        // Your own bodies wear what you're wearing (local). The first-person body has no head
                        // and wears only the skin (CosmeticWearer.skinOnly: your arms take the skin, nothing
                        // floats in front of your eyes); the mirror body wears everything.
                        CosmeticWearer wearer = copy.GetComponent<CosmeticWearer>();
                        if (wearer == null) wearer = copy.gameObject.AddComponent<CosmeticWearer>();
                        bool noHead = !Array.Exists(copy.parts, p => p != null && p.id == ApePart.Head && p.renderer != null);
                        wearer.local = true;
                        wearer.skinOnly = noHead;
                    }
                }
            }
        }
        if (ShiftAuth.HasDevKey)
        {
            ShiftAuth.Begin(null);
        }
        if (GillaIntegrity.Cleared)
        {
            WaitingCode = null;
            JoinLobby(Going, "");
            return;
        }
        StartCoroutine(JoinOnceCleared());
    }

    private IEnumerator JoinOnceCleared()
    {
        yield return GillaIntegrity.WaitForVerdict();
        if (GillaIntegrity.Cleared)
        {
            WaitingCode = null;
            JoinLobby(Going, "");
        }
    }

    private IEnumerator JoinAfterAuth()
    {
        while (!ShiftAuth.IsLoggedIn)
        {
            yield return new WaitForSecondsRealtime(0.5f);
        }
        waitingOnAuth = false;
        JoinLobby(Kind, pendingCode);
    }

    // Signing in again (no auth server here: nothing to do but say so).
    private static void Relogin()
    {
        ForgetWhy();
        if (ShiftAuthNeeded && !ShiftAuth.IsLoggedIn)
        {
            ShiftAuth.Begin(NoteLogin);
        }
    }

    private IEnumerator FetchTicket(TaskCompletionSource<string> ticket)
    {
        yield return ShiftAuth.RefreshPhotonTicket((ok, fresh) => ticket.TrySetResult(ok ? fresh : ShiftAuth.PhotonTicket));
    }

    public static Fusion.Photon.Realtime.AuthenticationValues TicketAuth(string ticket)
    {
        Fusion.Photon.Realtime.AuthenticationValues auth = new Fusion.Photon.Realtime.AuthenticationValues();
        auth.AuthType = Fusion.Photon.Realtime.CustomAuthenticationType.Custom;
        auth.AddAuthParameter("token", ticket ?? "");
        auth.AddAuthParameter("appId", "gilla");
        auth.AddAuthParameter("sessionId", ShiftAuth.SessionId ?? "");
        return auth;
    }

    private void Update()
    {
        if (!micAllowed && Permission.HasUserAuthorizedPermission("android.permission.RECORD_AUDIO"))
        {
            micAllowed = true;
            if (voice != null)
            {
                voice.RestartRecording();
            }
        }
        VoiceToMic();
        WatchMic();
        WatchForDrop();
        GateRoom();
        PartyTick();
        if (Joining && joiningSince > 0f && Time.unscaledTime - joiningSince > 90f)
        {
            joiningSince = Time.unscaledTime;
            Debug.LogWarning("[Network] still joining '" + joining + "' after a minute and a half");
        }
        bool auth = ShiftAuth.IsLoggedIn;
        if (auth != authWas)
        {
            authWas = auth;
            if (!auth) ForgetWhy();
        }
    }

    // A code typed at the computer (nothing typed: a public room) for the lobby you're going to.
    public void JoinRoom(string code)
    {
        bool typed = AtComputer();
        if (!typed && string.IsNullOrEmpty(code) && rejoining)
        {
            return;   // out of the computer's corner while a dropped room's being joined again: that goes on
        }
        WaitingCode = null;
        Ask(Going, code, typed);
    }

    // Leaves the room (you stay in none till you join one or leave the computer's corner).
    public void Disconnect()
    {
        Disconnect("NOT CONNECTED");
    }

    public async void Disconnect(string label)
    {
        if (Joining || runner == null || !runner.IsRunning) return;
        WaitingCode = null;
        Joining = true;
        wasIn = false;
        rejoining = false;
        int mine = ++joinTurn;
        await Leave(runner, "disconnecting");
        if (this == null) return;
        string code = queued;
        Joining = false;
        if (mine != joinTurn) return;
        if (code == null)
        {
            RoomLabel = string.IsNullOrEmpty(label) ? "NOT CONNECTED" : label;
            if (mic != null && voice != null)
            {
                mic.Restart();
            }
            Debug.Log("[Network] disconnected (" + RoomLabel + "): in no room till you join one or leave the computer's corner");
        }
        else
        {
            queued = null;
            Join(queuedKind, code, queuedLook);
        }
    }

    public void JoinLobby(Lobby kind, string code)
    {
        Ask(kind, code, false);
    }

    // A friend's or a party's room: by its code, seen in a public list or not; mustExist: don't make
    // it if it's gone.
    public void JoinSession(Lobby kind, string code, bool visible, bool mustExist)
    {
        rejoining = false;
        nextVisible = visible;
        nextMustExist = mustExist;
        Join(kind, code ?? "", Look.Probe);
    }

    // What was asked for: the checks, then the join (or the party's move).
    private void Ask(Lobby kind, string code, bool typed)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        askedAt = Time.unscaledTime;
        if (typed && code.Length > 0)
        {
            typedCode = code;
            GillaBotReport.LobbyCodeTyped(code);
        }
        if (GillaCloud.Banned)
        {
            Debug.LogWarning("[Network] not joining: this account is banned");
            return;
        }
        if (!GillaIntegrity.Cleared)
        {
            Debug.LogWarning(string.Format("[Network] not joining: the start-up checks haven't cleared this build ({0} {1})", GillaIntegrity.Result, GillaIntegrity.Codes));
            return;
        }
        if (GillaIdle.Away && !typed && code.Length == 0)
        {
            return;   // away: the room to come back to is kept (BackFromIdle)
        }
        Lobby? carried = CarriedKind(code);
        if (carried.HasValue)
        {
            kind = carried.Value;
        }
        if (typed && code.Length > 0)
        {
            string name = Prefix + code;
            if (GillaModeration.KeptOut != null && GillaModeration.KeptOut(name) && !GillaModeration.Avoided(name))
            {
                GillaModeration.SayKeptOut();
                return;
            }
        }
        // out of the Sandbox's room (to another lobby, or another room) only as a normal ape
        if (Runner != null && Runner.IsRunning && (kind != Lobby.Sandbox || code.Length > 0) && !GillaSandbox.MayLeave(true))
        {
            return;
        }
        rejoining = false;
        freshPublic = false;
        if (typed && PartyJoin(kind, code))
        {
            return;
        }
        Join(kind, code, typed ? Look.Typed : Look.None);
    }

    // One join at a time: one asked for while joining waits, and the newest asked wins.
    private async void Join(Lobby kind, string code, Look look)
    {
        if (code == null) code = "";
        if (TestStayOffline && Application.isEditor)
        {
            Debug.Log("[Network] editor test: staying offline");
            return;
        }
        if (ShiftAuthNeeded && !ShiftAuth.IsLoggedIn)
        {
            pendingCode = code;
            Kind = kind;
            if (!waitingOnAuth)
            {
                waitingOnAuth = true;
                Debug.Log("[Network] waiting on auth");
                StartCoroutine(JoinAfterAuth());
            }
            return;
        }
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
        int turnBefore = joinTurn;
        await JoinCore(kind, code, look);
        if (this == null) return;
        if (joinTurn != turnBefore + 1 || Joining) return;
        string next = queued;
        if (next != null)
        {
            queued = null;
            nextVisible = queuedVisible;
            queuedVisible = null;
            Join(queuedKind, next, queuedLook);
        }
    }

    private async Task JoinCore(Lobby kind, string code, Look look)
    {
        bool looking = look == Look.Probe;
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
        string kindCode = KindCode(kind);
        string prefix = Prefix;
        bool voiced = false;
        string failure = null;
        StartGameResult result = null;
        NetworkRunner mineRunner = null;
        try
        {
            if (runner != null)
            {
                NetworkRunner old = runner;
                kept = null;
                await Leave(old, "for " + (goingPublic ? "a public room" : "'" + code + "'"));
                if (this == null) return;
            }
            Fusion.Photon.Realtime.AuthenticationValues auth = null;
            if (ShiftAuthNeeded)
            {
                if (ShiftAuth.HasDevKey)
                {
                    SetPlayerId(ShiftAuth.PlayerId);
                }
                TaskCompletionSource<string> ticket = new TaskCompletionSource<string>();
                StartCoroutine(FetchTicket(ticket));
                string fresh = await ticket.Task;
                if (this == null) return;
                auth = TicketAuth(fresh);
            }
            GameObject runnerObject = new GameObject("Runner " + prefix + code);
            runnerObject.transform.SetParent(transform, false);
            mineRunner = runnerObject.AddComponent<NetworkRunner>();
            runner = mineRunner;
            kept = mineRunner;
            if (voice != null)
            {
                // Restored from the shipped build: the game's own voice client (owner checks, volume, gate).
                GillaVoiceClient voiceClient = runnerObject.AddComponent<GillaVoiceClient>();
                voiceClient.PrimaryRecorder = voice;
                if (mic != null)
                {
                    mic.externalOnly = true;
                }
                voiced = true;
            }
            Dictionary<string, SessionProperty> properties = new Dictionary<string, SessionProperty>();
            properties.Add(KindProperty, (SessionProperty)(int)kind);
            StartGameArgs args = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = goingPublic ? null : prefix + code,
                SessionNameGenerator = goingPublic ? new Func<string>(() => prefix + NewPublicCode()) : null,
                CustomLobbyName = LobbyName(kind),
                SessionProperties = properties,
                MatchmakingMode = new Fusion.Photon.Realtime.MatchmakingMode?((Fusion.Photon.Realtime.MatchmakingMode)0),
                IsVisible = new bool?(visible),
                PlayerCount = TestRoomSize < 1 ? (int?)null : new int?(TestRoomSize),
                AuthValues = auth,
                // Restored from the shipped build: Fusion's default, but rooms can't make you change scenes.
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
            result = await mineRunner.StartGame(args);
        }
        catch (Exception e)
        {
            failure = e.GetType().Name + ": " + e.Message;
            Debug.LogWarning("[Network] joining '" + prefix + code + "' threw: " + failure);
        }
        if (this == null) return;
        joiningSince = -1f;

        string next = queued;
        Joining = false;
        if (mine != joinTurn)
        {
            return;   // something newer took over
        }
        if (next != null)
        {
            return;   // Join starts what was asked for meanwhile (and leaves this one)
        }
        bool ok = failure == null && result != null && result.Ok && mineRunner != null && mineRunner.IsRunning;
        if (ok)
        {
            fullTries = 0;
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
            if (!goingPublic && roomKind != kind && (look == Look.Typed || looking))
            {
                Debug.Log(string.Concat(new string[] { "[Network] '", code, "' is a room of ", LabelOf(roomKind), ", and you were in ", LabelOf(kind) }));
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
            string region = runner.SessionInfo.Region;
            int playerNumber = runner.LocalPlayer.PlayerId;
            int count = runner.SessionInfo.PlayerCount;
            Debug.Log(string.Format("[Network] joined '{0}' (region {1}) as player {2}, {3} in the room", name, region, playerNumber, count));
            PartyJoined(kind, label, visible, cameFrom, cameFromPublic, cameFromKind);
            return;
        }

        ShutdownReason reason = result != null ? result.ShutdownReason : ShutdownReason.Error;
        string message = result != null ? result.ErrorMessage : failure;
        joinWhy = failure != null ? "THE GAME COULDN'T START THE ROOM" : JoinWhy(reason, message);
        JoinDetail = message ?? "";
        Debug.LogWarning(string.Format("[Network] could not join room '{0}{1}': {2} {3}", new object[] { prefix, code, reason, message }));
        if (PartyJoinFailed(kind, code, reason, cameFrom, cameFromPublic, cameFromKind))
        {
            return;
        }
        int r = (int)reason;
        if ((r - 5 >= 0 && r - 5 < 2 || reason == ShutdownReason.GameIsFull) && goingPublic && fullTries < MostFullTries)
        {
            fullTries++;
            if (reason == ShutdownReason.GameIsFull)
            {
                FullRoomsMet++;
            }
            Join(kind, "", Look.None);
            return;
        }
        if (mustExist && reason == ShutdownReason.GameNotFound)
        {
            // a friend's or the party's room that's gone: a public room of that lobby
            Join(kind, "", Look.None);
            return;
        }
        if (look == Look.Before && !quitting)
        {
            RetryLater(kind, code);
        }
        fullTries = 0;
        RoomLabel = reason == ShutdownReason.GameIsFull ? "ROOM FULL" : "OFFLINE";
        if (mic != null && voiced)
        {
            mic.Restart();
        }
    }

    // The lobby rooms of a kind are listed in (Photon's custom lobby).
    public string LobbyName(Lobby kind)
    {
        string kindCode = KindCode(kind);
        return Prefix + (kindCode.Length > 0 ? kindCode + "-" : "") + "lobby";
    }

    // Whether you (your head) are at the computer, in its corner.
    private bool AtComputer()
    {
        Vector3 at;
        if (head != null)
        {
            at = head.position;
        }
        else if (Camera.main != null)
        {
            at = Camera.main.transform.position;
        }
        else
        {
            return false;
        }
        Bounds corner = GillaComputer.Corner;
        corner.Expand(1f);
        at.y = corner.center.y;
        return corner.Contains(at);
    }

    private static async Task Leave(NetworkRunner r, string what)
    {
        if (r == null) return;
        Task done;
        try
        {
            done = r.Shutdown(true, ShutdownReason.Ok, false);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Network] leaving (" + what + ") threw: " + e.Message);
            return;
        }
        Task first = await Task.WhenAny(done, Task.Delay((int)(LeaveTimeout * 1000f)));
        if (first != done)
        {
            Debug.LogWarning("[Network] leaving the room (" + what + ") took over " + LeaveTimeout + " s: going on");
        }
    }
}
