// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (GillaServerPanel: every method, string and number as the build has them).
// The server panel (ServerPanelFit/ServerPanel) in the BE THE MONSTER lobby: a 320x240 pixel screen poked with
// a fingertip (or clicked with the mouse off VR). It shows while GillaModeRound.Current is live and its panel is
// on (PanelOn) and you own the VIP bundle (YouAreVip). Four tabs (MAP, MODE, LENGTH, MONSTERS), the ANNOUNCER and
// CONTROL buttons, the list's up/down arrows (NORMAL on the LENGTH tab), START THE HUNT NOW, and under a rule what
// the next round will be and the last thing the panel said. Every change is asked of the round's state authority
// (GillaModeRound.RPC_Panel). Others near the panel fade out (GillaFadeOthers) while you stand at it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[ExecuteAlways]
public class GillaServerPanel : MonoBehaviour
{
    public enum Tab
    {
        Map = 0,
        Mode = 1,
        Length = 2,
        Monsters = 3
    }

    // What the screen shows (ViewOf / Preview).
    private sealed class View
    {
        public bool mine;
        public bool free;
        public bool announcerOff;
        public bool minutesSet;
        public bool canStart;
        public bool huntOn;
        public string holder;
        public int mapSet;
        public int modeSet;
        public int minutes;
        public int picked;
        public readonly List<string> names = new List<string>();
        public readonly List<bool> picks = new List<bool>();
        public string phase;
    }

    public static readonly string[] TabNames = new string[] { "MAP", "MODE", "LENGTH", "MONSTERS" };

    private static readonly RectInt AnnouncerRect = new RectInt(8, 170, 98, 22);
    private static readonly RectInt ControlRect = new RectInt(111, 170, 98, 22);
    private static readonly RectInt UpRect = new RectInt(214, 170, 47, 22);
    private static readonly RectInt DownRect = new RectInt(265, 170, 47, 22);
    private static readonly RectInt NormalRect = new RectInt(214, 170, 98, 22);
    private static readonly RectInt StartRect = new RectInt(8, 195, 304, 18);
    private static readonly RectInt SliderRect = new RectInt(8, 96, 304, 56);

    public GameObject body;
    public Renderer screen;
    public Transform[] fingertips = new Transform[0];
    public Transform front;
    public float nearIn = 1.6f;
    public float nearOut = 2.1f;
    public float othersWithin = 5f;
    public Material fadeMaterial;
    public TextAsset titleFont;
    public TextAsset textFont;
    public AudioClip tickSound;
    public AudioClip doneSound;
    public AudioClip nopeSound;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly Color32[] Ink = new Color32[] { new Color32(8, 8, 8, 255), new Color32(8, 8, 8, 255) };

    private const int W = 320;
    private const int H = 240;

    private Tab tab;
    private int top;
    private int sliding;
    private int lastSent;
    private float slidAt;
    private float nextSend;
    private float saidUntil;
    private float nextPlayers;
    private string said = "";
    private string hovered = "";
    private bool near;
    private bool mouseDown;
    private readonly bool[] down = new bool[2];
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    private readonly List<PlayerRef> players = new List<PlayerRef>();

    // ------------------------------------------------------------------ project callers

    // RECOVERY: kept for project callers (not in build). The owner's menu (ModMenu.Control.cs) flips it; the build's
    // panel shows only where GillaModeRound.PanelOn says, so this changes nothing on the panel.
    public static bool OwnerShown { get; set; }

    // RECOVERY: kept for project callers (not in build): GillaModeRound.Panel.cs asks it.
    public static bool YouAreStaff
    {
        get { return GillaCloud.AdminConfirmed; }
    }

    // RECOVERY: kept for project callers (not in build): the owner's menu's TAKE CONTROL.
    public static string ForceTake()
    {
        if (!YouAreStaff) return GillaCloud.SignedIn ? "ADMINS ONLY" : "NOT SIGNED IN";
        GillaModeRound round = Round();
        if (round == null) return "ONLY IN A BE THE MONSTER ROOM";
        round.RPC_Panel(GillaModeRound.AskForce, 1, PlayerRef.None, default(RpcInfo));
        return "ASKED FOR THE SERVER PANEL";
    }

    // RECOVERY: kept for project callers (not in build): GillaMapVote's board ground (a dark ground, lighter at
    // the middle), kept by each screen in cache.
    internal static void Ground(Color32[] px, int w, int h, ref Color32[] cache)
    {
        if (px == null) return;
        if (cache == null || cache.Length != px.Length)
        {
            cache = new Color32[px.Length];
            for (int y = 0; y < h; y++)
            {
                float dy = (y - h * 0.55f) / (h / 2f);
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - w / 2f) / (w / 2f);
                    float t = Mathf.Clamp01((dy * dy + dx * dx) * 0.75f);
                    byte v = (byte)Mathf.RoundToInt(24f - 15f * t);
                    cache[y * w + x] = new Color32(v, v, v, 255);
                }
            }
        }
        Array.Copy(cache, px, px.Length);
    }

    // ------------------------------------------------------------------ life

    private void OnDisable()
    {
        near = false;
        GillaFadeOthers.Release();
    }

    private void OnDestroy()
    {
        if (tex == null) return;
        if (Application.isPlaying) Destroy(tex);
        else DestroyImmediate(tex);
    }

    private static GillaModeRound Round()
    {
        GillaModeRound round = GillaModeRound.Current;
        return round != null && round.Live && round.PanelOn ? round : null;
    }

    public static bool YouAreVip
    {
        get { return Application.isEditor || NameTitles.OwnsVip; }
    }

    // Whether that player owns the VIP bundle: you by YouAreVip; anyone else by their account's owned list
    // (anyone, while the owned lists aren't being checked).
    public static bool IsVip(NetworkRunner runner, PlayerRef p)
    {
        if (runner != null && runner.LocalPlayer == p) return YouAreVip;
        if (!OwnedChecking().GetValueOrDefault()) return true;
        NetworkApe ape = NetworkApe.Find(p);
        if (ape == null || !ape.AccountBound) return false;
        return OwnedHas(ape.AccountId, NameTitles.Items[3]);
    }

    // RECOVERY: stand-in — the build calls GillaOwned.beamFrame() (bool?: whether owned lists are checked); the
    // project's GillaOwned has Checking for it.
    private static bool? OwnedChecking()
    {
        return GillaOwned.Checking != null ? GillaOwned.Checking() : null;
    }

    // RECOVERY: stand-in — the build calls GillaOwned.FadeRing(account, item); the project's GillaOwned.HasItem.
    private static bool OwnedHas(string account, string item)
    {
        return GillaOwned.HasItem(account, item);
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            DrawIdle();
            return;
        }
        GillaModeRound round = Round();
        bool show = round != null && YouAreVip;
        if (body != null && body.activeSelf != show) body.SetActive(show);
        if (show)
        {
            if (Time.unscaledTime >= nextPlayers || players.Count == 0)
            {
                nextPlayers = Time.unscaledTime + 0.25f;
                players.Clear();
                players.AddRange(GillaModeRound.InOrder(round.Runner.ActivePlayers));
            }
            Touch(round);
            SendSlide(round);
            Draw(ViewOf(round), Time.time < saidUntil);
            return;
        }
        hovered = "";
        sliding = 0;
        mouseDown = false;
        down[0] = false;
        down[1] = false;
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;
        GillaModeRound round = Round();
        Vector3 at = front != null ? front.position : transform.position;
        float d = Flat(Head() - at);
        if (round != null && body != null && body.activeSelf)
        {
            near = d <= (near ? nearOut : nearIn);
        }
        else
        {
            near = false;
        }
        if (!near && !GillaFadeOthers.Any) return;
        GillaFadeOthers.Step(fadeMaterial, ape =>
        {
            if (!near) return false;
            Transform t = ape.head != null ? ape.head : ape.transform;
            return Flat(t.position - at) <= othersWithin;
        }, Time.deltaTime);
    }

    private static Vector3 Head()
    {
        GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance;
        if (p != null && p.headCollider != null) return p.headCollider.transform.position;
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : Vector3.zero;
    }

    private static float Flat(Vector3 v)
    {
        return Mathf.Sqrt(v.x * v.x + v.z * v.z);
    }

    // ------------------------------------------------------------------ poking

    private void Touch(GillaModeRound round)
    {
        if (screen == null) return;
        Transform st = screen.transform;
        string hover = "";
        for (int i = 0; i < 2; i++)
        {
            Transform tip = fingertips != null && i < fingertips.Length ? fingertips[i] : null;
            bool pressing = false;
            if (tip != null && !GillaOneArm.Resting(i))
            {
                Vector3 local = st.InverseTransformPoint(tip.position);
                Vector2Int at = ToPixel(local);
                string thing = Hit(at);
                bool any = thing.Length > 0;
                pressing = any && local.z > -0.015f && local.z < 0.03f;
                if (any && local.z > -0.08f && local.z < 0.03f) hover = thing;
                if (pressing)
                {
                    if (thing == "slider")
                    {
                        if (Mine(round)) Drag(at.x, i);
                        else if (!down[i]) Refused(round);
                    }
                    else if (!down[i])
                    {
                        Press(round, thing, i);
                    }
                }
            }
            down[i] = pressing;
        }
        if (XRSettings.isDeviceActive)
        {
            hovered = hover;
            return;
        }
        Mouse mouse = Mouse.current;
        Camera cam = Camera.main;
        if (mouse == null || cam == null)
        {
            hovered = hover;
            return;
        }
        Vector2 mp = mouse.position.ReadValue();
        Ray ray = cam.ScreenPointToRay(new Vector3(mp.x, mp.y, 0f));
        Vector3 n = -st.forward.normalized;
        Vector3 o = st.position;
        bool pressed = mouse.leftButton.isPressed;
        float facing = Vector3.Dot(ray.direction, n);
        if (!Mathf.Approximately(facing, 0f))
        {
            float t = (Vector3.Dot(o, n) - Vector3.Dot(ray.origin, n)) / facing;
            if (t > 0f && t < 6f)
            {
                Vector3 local = st.InverseTransformPoint(ray.origin + ray.direction * t);
                Vector2Int at = ToPixel(local);
                string thing = Hit(at);
                if (thing.Length >= 1) hover = thing;
                if (pressed)
                {
                    if (thing == "slider")
                    {
                        if (Mine(round)) Drag(at.x, -1);
                        else if (!mouseDown) Refused(round);
                    }
                    else if (!mouseDown && thing.Length >= 1)
                    {
                        Press(round, thing, -1);
                    }
                }
            }
        }
        mouseDown = pressed;
        hovered = hover;
    }

    private string Hit(Vector2Int at)
    {
        for (int i = 0; i < TabNames.Length; i++)
        {
            if (Inside(TabRect(i), at)) return "tab" + i;
        }
        if (Inside(AnnouncerRect, at)) return "announcer";
        if (Inside(ControlRect, at)) return "control";
        if (Inside(StartRect, at)) return "start";
        if (tab == Tab.Length)
        {
            if (Inside(SliderRect, at)) return "slider";
            if (Inside(NormalRect, at)) return "normal";
            return "";
        }
        if (Inside(UpRect, at)) return "up";
        if (Inside(DownRect, at)) return "down";
        for (int k = 0; k < 6; k++)
        {
            if (Inside(RowRect(k), at)) return "row" + k;
        }
        return "";
    }

    private static RectInt TabRect(int i)
    {
        return new RectInt(8 + 76 * i, 34, 74, 18);
    }

    private static RectInt RowRect(int k)
    {
        return new RectInt(8, 58 + 18 * k, 304, 16);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.x && p.x < r.x + r.width && p.y >= r.y && p.y < r.y + r.height;
    }

    private static Vector2Int ToPixel(Vector3 local)
    {
        return new Vector2Int(Mathf.FloorToInt((local.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y) * H));
    }

    private void Press(GillaModeRound round, string thing, int finger)
    {
        if (finger >= 0)
        {
            InputDevices.GetDeviceAtXRNode(finger == 0 ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0, 0.35f, 0.04f);
        }
        if (thing == "control")
        {
            OnControl(round);
            return;
        }
        if (thing == "announcer")
        {
            OnAnnouncer(round);
            return;
        }
        if (thing == "start")
        {
            OnStart(round);
            return;
        }
        if (Refused(round)) return;
        if (thing.StartsWith("tab"))
        {
            tab = (Tab)int.Parse(thing.Substring(3));
            top = 0;
            sliding = 0;
            Play(tickSound, 0.5f);
            return;
        }
        if (thing == "up" || thing == "down")
        {
            Scroll(thing == "up" ? -1 : 1);
            return;
        }
        if (thing == "normal")
        {
            sliding = 0;
            Send(round, 4, 0);
            Say("NORMAL LENGTH");
            Play(doneSound, 0.5f);
            return;
        }
        if (thing.StartsWith("row"))
        {
            PickRow(round, int.Parse(thing.Substring(3)) + top);
        }
    }

    private static bool Mine(GillaModeRound round)
    {
        return round != null && round.Runner != null && round.PanelBy == round.Runner.LocalPlayer;
    }

    private bool Refused(GillaModeRound round)
    {
        if (round == null) return true;
        if (Mine(round)) return false;
        said = round.PanelBy == PlayerRef.None ? "POKE CONTROL TO USE THE PANEL" : NameOf(round, round.PanelBy) + " HAS THE PANEL";
        saidUntil = Time.time + 2.5f;
        Play(nopeSound, 0.6f);
        return true;
    }

    private void OnControl(GillaModeRound round)
    {
        if (round == null) return;
        if (!YouAreVip)
        {
            said = "VIP ONLY";
            saidUntil = Time.time + 2.5f;
            Play(nopeSound, 0.6f);
            return;
        }
        if (round.PanelBy == round.Runner.LocalPlayer)
        {
            Ask(round, 1, 0, PlayerRef.None);
            said = "YOU GAVE UP THE PANEL";
            saidUntil = Time.time + 2.5f;
            Play(doneSound, 0.6f);
            return;
        }
        if (round.PanelBy != PlayerRef.None && round.Runner.ActivePlayers.Contains(round.PanelBy))
        {
            said = NameOf(round, round.PanelBy) + " HAS THE PANEL";
            saidUntil = Time.time + 2.5f;
            Play(nopeSound, 0.6f);
            return;
        }
        Ask(round, 0, 0, PlayerRef.None);
        said = "THE PANEL'S YOURS";
        saidUntil = Time.time + 2.5f;
        Play(doneSound, 0.6f);
    }

    private void OnAnnouncer(GillaModeRound round)
    {
        if (Refused(round)) return;
        bool off = round.AnnouncerOff;
        Send(round, 8, (byte)(off ? 0 : 1));
        said = off ? "ANNOUNCER ON" : "ANNOUNCER OFF";
        saidUntil = Time.time + 2.5f;
        Play(doneSound, 0.5f);
    }

    private void OnStart(GillaModeRound round)
    {
        if (Refused(round)) return;
        bool ok = false;
        if (round.Phase == 1)
        {
            said = "THE HUNT'S ALREADY ON";
        }
        else if (round.Phase == 2)
        {
            said = "WAIT FOR THE NEXT VOTE";
        }
        else if (round.Enough)
        {
            Send(round, 9, 0);
            said = "STARTING THE HUNT";
            ok = true;
        }
        else
        {
            said = "YOU NEED ANOTHER PLAYER";
        }
        saidUntil = Time.time + 2.5f;
        Play(ok ? doneSound : nopeSound, 0.6f);
    }

    private void Scroll(int by)
    {
        int most = Mathf.Max(Rows(players.Count) - 6, 0);
        int to = Mathf.Clamp(top + by + by, 0, most);
        if (to == top)
        {
            Play(nopeSound, 0.4f);
            return;
        }
        top = to;
        Play(tickSound, 0.4f);
    }

    private void PickRow(GillaModeRound round, int i)
    {
        if (i < 0) return;
        int count = players.Count;
        if (i >= Rows(count)) return;
        if (tab == Tab.Monsters)
        {
            if (i == 0)
            {
                Send(round, 7, 0);
                Say("RANDOM MONSTERS");
                Play(doneSound, 0.5f);
                return;
            }
            PlayerRef p = players[i - 1];
            if (round.PanelPicks(p))
            {
                Send(round, 6, 0, p);
                Play(doneSound, 0.5f);
                return;
            }
            if (round.PanelPicked < players.Count - 1)
            {
                Send(round, 5, 0, p);
                Play(doneSound, 0.5f);
                return;
            }
            Say(players.Count < 2 ? "YOU NEED ANOTHER PLAYER" : string.Format("MAX {0}", players.Count - 1));
            Play(nopeSound, 0.6f);
            return;
        }
        if (tab == Tab.Mode)
        {
            if (i != 0 && !GillaModeRound.ModeAllowed(i - 1, count))
            {
                Say(string.Format("{0} NEEDS {1} PLAYERS: 1 MONSTER TILL THEN", GillaMapVote.ModeLabel(i - 1), Needs(i - 1)));
            }
            Send(round, 3, (byte)(i < 4 ? i : 4));
            Play(doneSound, 0.5f);
            return;
        }
        if (tab == Tab.Map)
        {
            Send(round, 2, (byte)(i < 5 ? i : 5));
            Play(doneSound, 0.5f);
        }
    }

    private static void Send(GillaModeRound round, byte what, byte value, PlayerRef who = default(PlayerRef))
    {
        Ask(round, what, value, who);
    }

    // The build's RPC_Panel numbers: 0 take, 1 give up, 2 map (0 vote, n map n-1), 3 mode (0 pick, n mode n-1),
    // 4 minutes, 5 pick who, 6 unpick who, 7 random draw, 8 announcer off (value), 9 start.
    private static void Ask(GillaModeRound round, byte what, byte value, PlayerRef who)
    {
        if (round == null) return;
        round.RPC_Panel(what, value, who);
    }

    private int Rows(int count)
    {
        switch (tab)
        {
            case Tab.Map: return 6;
            case Tab.Mode: return 5;
            case Tab.Monsters: return count + 1;
            default: return 0;
        }
    }

    private static int Needs(int mode)
    {
        if (mode == 2) return GillaModeRound.MimicLeast;
        if (mode == 3) return GillaModeRound.TwoMonstersLeast;
        return 1;
    }

    private void Say(string s)
    {
        said = s;
        saidUntil = Time.time + 2.5f;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null || screen == null) return;
        Sfx.Play(new AudioClip[] { clip }, screen.transform.position, volume, 0.97f, 1.03f);
    }

    // ------------------------------------------------------------------ the length

    private int Minutes(GillaModeRound round)
    {
        if (sliding > 0) return sliding;
        int set = round.PanelMinutesNow;
        int mode = round.PanelModeNow >= 0 ? round.PanelModeNow : 0;
        if (set > 0) return set;
        int m = (int)Math.Round(GillaModeRound.NormalLength(players.Count, (byte)mode) / 60f);
        return Mathf.Clamp(m, 1, 30);
    }

    private void Drag(int x, int hand)
    {
        float t = Mathf.Clamp01((x - 22) / 276f);
        int m = (int)Math.Round(t * 29.0) + 1;
        if (m == sliding) return;
        if (sliding >= 1)
        {
            if (hand >= 0)
            {
                InputDevices.GetDeviceAtXRNode(hand == 0 ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0, 0.25f, 0.02f);
            }
            Play(tickSound, 0.35f);
        }
        sliding = m;
        slidAt = Time.time;
    }

    private void SendSlide(GillaModeRound round)
    {
        if (!Mine(round))
        {
            sliding = 0;
            return;
        }
        if (sliding >= 1 && Time.time - slidAt > 0.6f && round.PanelMinutes == sliding) sliding = 0;
        if (sliding >= 1 && Time.time - slidAt > 2.4f) sliding = 0;
        if (sliding >= 1 && sliding != lastSent && Time.time >= nextSend)
        {
            Send(round, 4, (byte)sliding);
            lastSent = sliding;
            nextSend = Time.time + 0.1f;
        }
        if (sliding == 0) lastSent = 0;
    }

    // ------------------------------------------------------------------ what's shown

    private static string NameOf(GillaModeRound round, PlayerRef p)
    {
        if (round.Runner != null && round.Runner.LocalPlayer == p) return "YOU";
        NetworkApe ape = NetworkApe.Find(p);
        string name = ape != null ? ape.PlayerName : "";
        if (string.IsNullOrEmpty(name)) return "PLAYER " + p.PlayerId;
        return name.ToUpperInvariant();
    }

    private static string MapName(int map)
    {
        GillaMapVote vote = GillaMapVote.Instance;
        if (vote != null && map >= 0 && map < vote.maps.Length) return vote.maps[map].label;
        return "MAP " + map;
    }

    private View ViewOf(GillaModeRound round)
    {
        View v = new View();
        v.mine = Mine(round);
        v.free = round.PanelBy == PlayerRef.None || !round.Runner.ActivePlayers.Contains(round.PanelBy);
        v.announcerOff = round.AnnouncerOff;
        v.mapSet = round.PanelMapNow;
        v.modeSet = round.PanelModeNow;
        v.minutes = Minutes(round);
        v.minutesSet = round.PanelMinutesNow > 0 || sliding > 0;
        v.picked = round.PanelPicked;
        v.phase = round.Phase.ToString();
        v.canStart = (round.Phase == 0 || round.Phase == 3) && round.Enough;
        v.huntOn = round.Phase == 1 || round.Phase == 2;
        // RECOVERY: unsure — the holder's name may be filled whenever it isn't yours (only shown when not free).
        v.holder = !v.mine && !v.free ? NameOf(round, round.PanelBy) : "";
        foreach (PlayerRef p in players)
        {
            v.names.Add(NameOf(round, p));
            v.picks.Add(round.PanelPicks(p));
        }
        return v;
    }

    // The screen as it would be (the editor, previews).
    public void Preview(int tabIndex, bool mine, bool announcerOff, int minutes, bool minutesSet, string[] names, bool[] picks, string holder = null, int mapSet = -1, int modeSet = -1, string hover = null, string saying = null, bool canStart = true, bool huntOn = false)
    {
        tab = (Tab)Mathf.Clamp(tabIndex, 0, TabNames.Length - 1);
        hovered = hover ?? "";
        said = saying ?? "";
        if (saying != null) saidUntil = Time.realtimeSinceStartup + 9999f;
        View v = new View();
        v.mine = mine;
        v.free = !mine && string.IsNullOrEmpty(holder);
        v.holder = holder ?? "";
        v.phase = "PREVIEW";
        v.minutes = Mathf.Clamp(minutes, 1, 30);
        v.announcerOff = announcerOff;
        v.minutesSet = minutesSet;
        v.mapSet = mapSet;
        v.modeSet = modeSet;
        v.canStart = canStart;
        v.huntOn = huntOn;
        if (names != null)
        {
            for (int i = 0; i < names.Length; i++)
            {
                v.names.Add(names[i]);
                v.picks.Add(picks != null && i < picks.Length && picks[i]);
            }
        }
        v.picked = v.picks.Count(b => b);
        shown = null;
        Draw(v, saying != null);
    }

    private void Draw(View v)
    {
        Draw(v, Time.time < saidUntil);
    }

    private void Draw(View v, bool saying)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < v.names.Count; i++)
        {
            sb.Append(v.picks[i] ? '*' : '-').Append(v.names[i]).Append('|');
        }
        string key = string.Format("{0}{1}|{2}{3}{4}|{5}|{6},{7},{8},{9},{10}|{11}|{12}|{13}|{14}|{15}{16}",
            tab, top, v.mine, v.free, v.holder, v.announcerOff, v.mapSet, v.modeSet, v.minutes, v.minutesSet, v.picked,
            sb, hovered, saying ? said : "", v.phase, v.canStart, v.huntOn);
        if (key == shown && tex != null) return;
        shown = key;
        Begin();

        Line(title, 12, 8, "SERVER PANEL", new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, false);
        string status = v.mine ? "YOU HAVE CONTROL" : v.free ? "FREE: POKE CONTROL" : "IN USE: " + v.holder;
        status = Cut(status, 108);
        int w = Measure(text, status, 1);
        Line(text, 308 - w, 7, status, new ScreenFont.Style { scale = 1, bold = v.mine, colours = v.mine ? GillaBoardLook.White : GillaBoardLook.Soft }, false);
        string ann = v.announcerOff ? "ANNOUNCER OFF" : "ANNOUNCER ON";
        w = Measure(text, ann, 1);
        Line(text, 308 - w, 19, ann, new ScreenFont.Style { scale = 1, bold = v.announcerOff, colours = v.announcerOff ? GillaBoardLook.White : GillaBoardLook.Dim }, false);
        GillaBoardLook.Rule(px, W, H, 8, 311, 30);

        for (int i = 0; i < TabNames.Length; i++)
        {
            bool on = (int)tab == i;
            bool hov = hovered == "tab" + i;
            Fill(76 * i + 8, 34, 74, 18, on ? GillaBoardLook.PickedBand : hov ? GillaBoardLook.OtherBand : GillaBoardLook.Band);
            GillaBoardLook.Box(px, W, H, 76 * i + 8, 34, 74, 18, on || hov ? GillaBoardLook.Solid : GillaBoardLook.Edge);
            Line(text, 76 * i + 45, 40, TabNames[i], new ScreenFont.Style { scale = 1, bold = on, colours = on ? GillaBoardLook.White : hov ? GillaBoardLook.Soft : GillaBoardLook.Dim }, true);
        }

        if (tab == Tab.Length) DrawLength(v);
        else DrawList(v);

        Button(AnnouncerRect, v.announcerOff ? "ANNOUNCER OFF" : "ANNOUNCER ON", !v.announcerOff, hovered == "announcer");
        Button(ControlRect, "CONTROL", v.mine, hovered == "control");
        if (tab == Tab.Length)
        {
            Button(NormalRect, "NORMAL", !v.minutesSet, hovered == "normal");
        }
        else
        {
            int most = Rows(v.names.Count) - 6;
            Button(UpRect, null, false, hovered == "up", top < 1);
            Arrow(UpRect, true, top > 0);
            Button(DownRect, null, false, hovered == "down", top >= most);
            Arrow(DownRect, false, top < most);
        }
        string start = v.huntOn ? "THE HUNT'S ON" : v.canStart ? "START THE HUNT NOW" : "START: NEEDS ANOTHER PLAYER";
        Button(StartRect, start, v.mine && v.canStart, hovered == "start", !v.canStart);
        GillaBoardLook.Rule(px, W, H, 8, 311, 215);

        string monsters = v.picked > 0 ? v.picked + (v.picked == 1 ? " MONSTER" : " MONSTERS") : "DRAWN";
        string next = "NEXT: " + (v.mapSet >= 0 ? MapName(v.mapSet) : "VOTED MAP") + ", "
            + (v.modeSet >= 0 ? GillaMapVote.ModeLabel(v.modeSet) : "PICKED MODE") + ", " + v.minutes + " MIN, " + monsters;
        Line(text, 160, 218, Cut(next, 300), new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, true);

        string foot;
        if (saying) foot = said;
        else if (v.mine)
        {
            if (tab == Tab.Length) foot = "DRAG THE BLOCK ALONG THE LINES";
            else if (tab == Tab.Monsters) foot = v.names.Count >= 2 ? string.Format("POKE A NAME TO ADD OR TAKE OFF. UP TO {0}", v.names.Count - 1) : "NEEDS ANOTHER PLAYER";
            else foot = "POKE ONE TO SET IT";
        }
        else foot = v.free ? "POKE CONTROL" : "ONLY " + v.holder + " CAN CHANGE THIS";
        Line(text, 160, 228, Cut(foot, 300), new ScreenFont.Style { scale = 1, bold = saying, colours = saying ? GillaBoardLook.White : GillaBoardLook.Dim }, true);
        Show();
    }

    // Outside play (the editor): what the panel is.
    private void DrawIdle()
    {
        if (shown == "idle" && tex != null) return;
        shown = "idle";
        Begin();
        Line(title, 12, 8, "SERVER PANEL", new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, false);
        GillaBoardLook.Rule(px, W, H, 8, 311, 30);
        Line(title, 160, 84, "VIP ONLY", new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, true);
        Line(text, 160, 102, "IN PRIVATE ROOMS", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, true);
        Line(text, 160, 116, "POKE CONTROL TO USE IT", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, true);
        Line(text, 160, 132, "SET THE MAP, THE MODE, THE LENGTH AND THE MONSTERS", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, true);
        Line(text, 160, 146, "TURN THE ANNOUNCER OFF OR ON", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, true);
        Show();
    }

    private void Begin()
    {
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            tex.name = "GillaServerPanel";
            px = new Color32[W * H];
        }
        if (title == null) title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        if (text == null) text = textFont != null ? new ScreenFont(textFont.text) : null;
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
    }

    private void Show()
    {
        tex.SetPixels32(px);
        tex.Apply(true);
        if (screen == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void Button(RectInt r, string label, bool lit, bool hover, bool dim = false)
    {
        bool hot = hover && !dim;
        Fill(r.x, r.y, r.width, r.height, lit ? GillaBoardLook.Solid : hot ? GillaBoardLook.PickedBand : GillaBoardLook.Band);
        GillaBoardLook.Box(px, W, H, r.x, r.y, r.width, r.height, lit || hot ? GillaBoardLook.Solid : dim ? GillaBoardLook.Edge : GillaBoardLook.Dots);
        if (string.IsNullOrEmpty(label)) return;
        Line(text, r.x + r.width / 2, r.y + (r.height - 7) / 2, label,
            new ScreenFont.Style { scale = 1, bold = lit, colours = lit ? Ink : dim ? GillaBoardLook.Dim : GillaBoardLook.White }, true);
    }

    private void Arrow(RectInt r, bool up, bool on)
    {
        Color32 c = on ? GillaBoardLook.Solid : GillaBoardLook.Edge;
        int cx = r.x + r.width / 2;
        int cy = r.y + r.height / 2;
        int high = cy - 3;
        int low = cy + 3;
        for (int w = 1; w != 13; w += 2)
        {
            Fill(cx, up ? high : low, w, 1, c);
            cx--;
            low--;
            high++;
        }
    }

    private void DrawList(View v)
    {
        int rows = Rows(v.names.Count);
        int most = Mathf.Max(rows - 6, 0);
        top = top < most ? top : most;
        if (top < 0) top = 0;
        for (int k = 0; k < 6; k++)
        {
            int idx = top + k;
            if (idx >= rows) break;
            bool hov = hovered == "row" + k;
            int y = 58 + 18 * k;
            if (hov)
            {
                Fill(8, y, 304, 16, GillaBoardLook.PickedBand);
                GillaBoardLook.Box(px, W, H, 8, y, 304, 16, GillaBoardLook.Solid);
            }
            else
            {
                Fill(8, y, 304, 16, (idx & 1) != 0 ? GillaBoardLook.Band : GillaBoardLook.OtherBand);
            }
            string label;
            string right = "";
            bool needs = false;
            if (tab == Tab.Mode)
            {
                if (idx == 0)
                {
                    label = "PLAYERS PICK";
                    if (v.modeSet < 0) right = "SET";
                }
                else
                {
                    int m = idx - 1;
                    label = GillaMapVote.ModeLabel(m);
                    if (v.modeSet == m) right = "SET";
                    if (!GillaModeRound.ModeAllowed(m, v.names.Count))
                    {
                        label += string.Format(" ({0}+ PLAYERS)", Needs(m));
                        needs = true;
                    }
                }
            }
            else if (tab == Tab.Map)
            {
                if (idx == 0)
                {
                    label = "PLAYERS VOTE";
                    if (v.mapSet < 0) right = "SET";
                }
                else
                {
                    label = MapName(idx - 1);
                    if (v.mapSet == idx - 1) right = "SET";
                }
            }
            else
            {
                if (idx == 0)
                {
                    label = "RANDOM DRAW";
                    if (v.picked == 0) right = "SET";
                }
                else
                {
                    label = v.names[idx - 1];
                    if (v.picks[idx - 1]) right = "MONSTER";
                }
            }
            int rw = right.Length >= 1 ? Measure(text, right, 1) : 0;
            label = Cut(label, 280 - rw);
            Line(text, 14, y + 4, label, new ScreenFont.Style { scale = 1, bold = hov, colours = needs ? GillaBoardLook.Dim : hov ? GillaBoardLook.White : GillaBoardLook.Soft }, false);
            if (right.Length >= 1)
            {
                Line(text, 306 - rw, y + 4, right, new ScreenFont.Style { scale = 1, bold = true, colours = GillaBoardLook.White }, false);
            }
        }
        if (rows >= 7)
        {
            int thumb = Mathf.Max(636 / rows, 8);
            int at = (106 - thumb) * top / (rows - 6);
            Fill(314, 58, 2, 106, GillaBoardLook.Edge);
            Fill(314, 58 + at, 2, thumb, GillaBoardLook.Solid);
        }
    }

    private void DrawLength(View v)
    {
        const int most = 30;
        int minutes = v.minutes;
        string big = minutes + (minutes == 1 ? " MINUTE" : " MINUTES");
        Line(title, 160, 64, big, new ScreenFont.Style { scale = 3, colours = v.mine ? GillaBoardLook.White : GillaBoardLook.Soft }, true);
        Fill(22, 124, 276, 1, GillaBoardLook.Edge);
        for (int i = 0; i < most; i++)
        {
            int m = i + 1;
            int h = m % 5 == 0 || i == 0 ? 24 : 14;
            Fill(X(m), 112 + (24 - h) / 2, 2, h, m <= minutes ? GillaBoardLook.Solid : GillaBoardLook.Dots);
        }
        int cx = X(minutes);
        bool hov = hovered == "slider";
        Fill(cx - 6, 104, 14, 40, GillaBoardLook.Band);
        Fill(cx - 5, 105, 12, 38, hov || sliding > 0 ? GillaBoardLook.White[0] : GillaBoardLook.Solid);
        Line(text, X(1), 148, "1", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
        int w = Measure(text, most.ToString(), 1);
        Line(text, X(most) - w + 2, 148, most.ToString(), new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim }, false);
        Line(text, 160, 158, v.minutesSet ? "SET ON THE PANEL" : "THE NORMAL LENGTH", new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Soft }, true);

        int X(int m)
        {
            return (int)Math.Round((double)((m * 276 - 276) / (float)(most - 1))) + 22;
        }
    }

    // ------------------------------------------------------------------ pixels

    private static int Measure(ScreenFont font, string s, int scale)
    {
        return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    private string Cut(string s, int width)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (Measure(text, s, 1) <= width) return s;
        string t = s;
        while (t.Length >= 2 && Measure(text, t + "..", 1) > width)
        {
            t = t.Substring(0, t.Length - 1);
        }
        return t + "..";
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (font != null)
        {
            if (centred) font.DrawCentred(px, W, H, x, y, line, style);
            else font.Draw(px, W, H, x, y, line, style);
            return;
        }
        int scale = style.scale > 1 ? style.scale : 1;
        if (centred) x -= PixelFont.Measure(line, scale) / 2;
        PixelFont.Draw(px, W, H, x, y, line, style.colours[0], scale);
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, W, H, x, y, w, h, colour);
    }
}
