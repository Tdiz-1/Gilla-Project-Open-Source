// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaServerPanel's members; no method bodies survived).
// The server panel (ServerPanelFit/ServerPanel) in the BE THE MONSTER lobby: in a private room, whoever
// holds it (GillaModeRound.PanelBy: by itself the first VIP bundle owner in the room, the master client
// first) sets up the rounds on its pixel screen, poked with a fingertip (or clicked, at a desk). It's laid
// out as the shipped panel, in the boards' look (GillaBoardLook: a dark ground in a dotted frame):
//  - the top: SERVER PANEL big, at its right who has control (YOU HAVE CONTROL / PANEL FREE / PANEL IN
//    USE, and NAME HAS CONTROL along the foot) and whether the announcer's on; a dotted rule under them.
//  - four tabs: MAP (PLAYERS VOTE, or a map), MODE (PLAYERS PICK, or a mode the room has the players
//    for), LENGTH (a slider from 1 to 30 minutes, dragged along with a finger, and USUAL LENGTH) and
//    MONSTERS (RANDOM DRAW, or players picked, as many as the mode has). The list's rows are striped,
//    the one that's set marked SET at its end; a long list scrolls with the arrows.
//  - the buttons: ANNOUNCER (off: no sonar pings, no hunt clock on the HUD), CONTROL (take it when it's
//    FREE, poke it again to give it up), the list's up and down arrows, and under them the wide START THE
//    HUNT NOW (the vote's cut short: GillaModeRound.StartNow).
//  - under a dotted rule what the next round will be (NEXT: ...), and the last thing the panel said or
//    how it's used (POKE ONE TO SET IT).
// Only VIP bundle owners may use it (IsVip: what their game says, NetworkApe.Vip.cs, or the server's
// published list where there is one); anyone else is told VIP ONLY. Every change is asked of the round's
// state authority (GillaModeRound.RPC_Panel), which checks it again. It never shows in a public room nor
// outside BE THE MONSTER, but the owner's menu (ModMenu.Control.cs) can show it to the owner anywhere in
// BE THE MONSTER (OwnerShown). Where it shows, the stand is always there; its screen's picture burns in
// (Gilla/Fade: fadeMaterial's _PanelFade on the screen) as you come within nearIn of its front, and away
// again past nearOut, leaving the screen dark; also while someone else is at it and you're within
// othersWithin. Its screen is drawn only when what it shows changes.
using System.Collections.Generic;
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

    // What the screen shows (ViewOf), kept and filled again each frame: nothing's made for it.
    private sealed class View
    {
        public bool live;
        public bool mine;
        public bool free;
        public bool can;
        public bool announcerOff;
        public bool minutesSet;
        public string holder;
        public int mapSet = -1;
        public int modeSet = -1;
        public int minutes;
        public int normalMinutes;
        public int picked;
        public int players;
        public int slots = 1;           // monsters the next round has
        public bool canStart;           // START THE HUNT NOW does something: yours, the vote's on, players enough
        public bool huntOn;             // the hunt's on (or just over)
        public byte phase;
        public readonly List<string> names = new List<string>();
        public readonly List<bool> picks = new List<bool>();
    }

    public static readonly string[] TabNames = new string[] { "MAP", "MODE", "LENGTH", "MONSTERS" };

    // The MODE tab's modes, in the vote boards' order: 1 MONSTER, 2 MONSTERS, SHAPESHIFTER, INFECTION.
    private static readonly byte[] ModeRows = new byte[] { GillaModeRound.OneMonster, GillaModeRound.TwoMonsters, GillaModeRound.Mimic, GillaModeRound.Infection };

    private static int RowMode(int k)
    {
        return k >= 0 && k < ModeRows.Length ? ModeRows[k] : k;
    }

    // The screen (320 x 240, from its top left), as the shipped panel's picture has it.
    private const int W = 320;
    private const int H = 240;
    private const int FrameInset = 2;     // the dotted frame
    private const int TitleLeft = 12;
    private const int TitleTop = 7;
    private const int StatusRight = 308;  // YOU HAVE CONTROL / ANNOUNCER ON, ending here
    private const int ControlLine = 6;
    private const int AnnouncerLine = 17;
    private const int HeadRule = 29;      // the dotted rule under the top
    private const int TabLeft = 8;
    private const int TabTop = 33;
    private const int TabWidth = 74;
    private const int TabPitch = 76;
    private const int TabHeight = 18;
    private const int ListLeft = 8;
    private const int ListTop = 57;
    private const int ListWidth = 304;
    private const int RowHeight = 17;
    private const int RowPitch = 18;
    private const int VisibleRows = 6;
    private const int ScrollBy = 3;
    private const int SliderLeft = 22;
    private const int SliderRight = 298;
    private const int SliderLine = 124;
    private const int FootRule = 216;     // the dotted rule over the foot
    private const int NextLine = 219;
    private const int HintLine = 229;
    private static readonly RectInt AnnouncerRect = new RectInt(8, 170, 97, 22);
    private static readonly RectInt ControlRect = new RectInt(109, 170, 99, 22);
    private static readonly RectInt UpRect = new RectInt(213, 170, 48, 22);
    private static readonly RectInt DownRect = new RectInt(264, 170, 48, 22);
    private static readonly RectInt StartRect = new RectInt(8, 196, 304, 18);
    private static readonly RectInt NormalRect = new RectInt(110, 146, 100, 16);
    private static readonly RectInt SliderRect = new RectInt(SliderLeft - 10, SliderLine - 28, SliderRight - SliderLeft + 20, 42);

    private const float FadeIn = 0.7f;        // s to burn in
    private const float FadeOut = 0.5f;       // s to burn away
    private const float SayFor = 5f;          // s a message stays
    private const float SendEvery = 0.12f;    // the slider's sends, at most this often (s)
    private const float SlideHold = 1.5f;     // your slider value's shown this long after you let go (s)
    private const float PlayersEvery = 0.5f;  // s between looks at who's in the room
    private const float OthersEvery = 0.25f;  // s between looks at who else is at it
    private const float PressDepth = 0.02f;   // a fingertip this near the screen's front presses it (m)
    private const float PressBehind = 0.04f;  // or this far through it
    private const float HoverDepth = 0.08f;   // this near, what's under it lights up

    // What's under a finger (Hit): one string each, made once.
    private const string ThingAnnouncer = "announcer";
    private const string ThingControl = "control";
    private const string ThingUp = "up";
    private const string ThingDown = "down";
    private const string ThingSlider = "slider";
    private const string ThingStart = "start";
    private const string ThingNormal = "normal";
    private static readonly string[] TabThings = new string[] { "tab:0", "tab:1", "tab:2", "tab:3" };
    private static readonly string[] RowThings = new string[] { "row:0", "row:1", "row:2", "row:3", "row:4", "row:5" };

    // Shown in the editor (Preview).
    private static readonly string[] SampleNames = new string[] { "YOU", "GRINNER", "BANANA" };
    private static readonly bool[] SamplePicks = new bool[] { false, false, false };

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
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PanelFade = Shader.PropertyToID("_PanelFade");
    private static readonly System.Comparison<PlayerRef> ByNumber = (a, b) => a.PlayerId.CompareTo(b.PlayerId);

    // The look: the boards' (GillaBoardLook): a dark ground, rows striped in two near-blacks, the tab that's
    // on a grey one, boxes with crossed corners, white and greys.
    private static readonly Color32 Band = GillaBoardLook.Band;
    private static readonly Color32 OtherBand = GillaBoardLook.OtherBand;
    private static readonly Color32 BandLit = new Color32(34, 34, 34, 255);
    private static readonly Color32 TabOn = GillaBoardLook.PickedBand;
    private static readonly Color32 Edge = GillaBoardLook.Edge;
    private static readonly Color32 Dots = GillaBoardLook.Dots;
    private static readonly Color32 Solid = GillaBoardLook.Solid;
    private static readonly Color32 Greyed = new Color32(84, 84, 84, 255);
    private static readonly Color32[] Ink = GillaBoardLook.White;
    private static readonly Color32[] Soft = GillaBoardLook.Soft;
    private static readonly Color32[] Faint = GillaBoardLook.Dim;
    private static readonly Color32[] Black = new Color32[] { new Color32(0, 0, 0, 255), new Color32(20, 20, 20, 255) };

    private static bool vip;
    private static float vipAt = -1f;

    private Tab tab;
    private int top;
    private int sliding = -1;
    private int slideValue = 2;
    private int lastSent = 2;
    private float slidAt = -99f;
    private float nextSend;
    private float saidUntil;
    private float nextPlayers;
    private float nextOthers;
    private string said;
    private bool saidBold;
    private string hovered;
    private bool near;
    private bool othersNear;
    private bool mouseDown;
    private readonly bool[] down = new bool[3];   // the left and right fingertips, the mouse
    private Texture2D tex;
    private Color32[] px;
    private Color32[] ground;   // the dark ground, made once (Ground)
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private int shown;          // what was last drawn (Key)
    private bool dirty = true;
    private readonly List<PlayerRef> players = new List<PlayerRef>();
    private readonly View view = new View();
    private PlayerRef holderRef = PlayerRef.None;
    private string holderName;
    private int namesVersion;
    // the body: its renderers with their own materials and the fade's, and its colliders
    private Renderer[] parts = new Renderer[0];
    private Material[][] own = new Material[0][];
    private Material[][] faded = new Material[0][];
    private Color[] partColour = new Color[0];
    private Texture[] partTex = new Texture[0];
    private Collider[] solids = new Collider[0];
    private float fade = 1f;        // 0 all there, 1 gone
    private float fadeShown = -1f;
    private bool swapped;
    private bool bodyOn = true;
    // what was last seen of the round, for what the panel says when it changes
    private GillaModeRound followed;
    private bool wasMine;
    private bool wasQuiet;
    private bool gaveUp;
    private Transform[] borrowed;
    private float nextBorrow;
    private AudioClip[] ticks;
    private AudioClip[] dones;
    private AudioClip[] nopes;

    // The owner's menu (ModMenu.Control.cs, ENABLE SERVER PANEL): the panel shows for you in any BE THE
    // MONSTER room, and you may use it without VIP (staff only: OwnerOn).
    public static bool OwnerShown { get; set; }

    // Whether you own the VIP bundle (NameTitles.OwnsVip: its pieces, or its name tag), looked at again
    // every couple of seconds (it builds a list).
    public static bool YouAreVip
    {
        get
        {
            if (vipAt < 0f || Time.unscaledTime >= vipAt)
            {
                vip = NameTitles.OwnsVip;
                vipAt = Time.unscaledTime + 2f;
            }
            return vip;
        }
    }

    // Whether you're on the server's admin list (as the owner menu's AdminOnly).
    public static bool YouAreStaff
    {
        get { return GillaCloud.AdminConfirmed; }
    }

    // The owner's menu has the panel on for you, and you're staff.
    public static bool OwnerOn
    {
        get { return OwnerShown && YouAreStaff; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        OwnerShown = false;
        vip = false;
        vipAt = -1f;
    }

    private void OnEnable()
    {
        title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        text = textFont != null ? new ScreenFont(textFont.text) : null;
        MakeScreen();
        FindParts();
        dirty = true;
        if (!Application.isPlaying)
        {
            // the editor: a made-up room, so it can be seen
            Preview(0, true, false, 2, false, SampleNames, SamplePicks, null, -1, -1, null, null, true);
        }
    }

    private void OnDisable()
    {
        // the body as it was (its own materials, all there)
        ApplyFade(0f);
        fadeShown = -1f;
        for (int i = 0; i < down.Length; i++) down[i] = false;
        sliding = -1;
    }

    private void OnDestroy()
    {
        if (tex == null) return;
        if (Application.isPlaying) Destroy(tex);
        else DestroyImmediate(tex);
    }

    // BE THE MONSTER's round, when you're in a BE THE MONSTER room and it's there.
    private static GillaModeRound Round()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Joining || boot.Kind != NetworkBootstrap.Lobby.Monster) return null;
        NetworkRunner runner = boot.Runner;
        if (runner == null || !runner.IsRunning) return null;
        GillaModeRound round = GillaModeRound.Current;
        if (round == null || !round.Live || round.Runner != runner) return null;
        return round;
    }

    // Whether that player owns the VIP bundle: you by your account (YouAreVip); anyone else by the
    // server's published list of what their account owns, where the server publishes it (GillaOwned:
    // the bundle's pieces or its name tag), else by what their game says (NetworkApe.SaysVip), or the
    // VIP title over their head.
    public static bool IsVip(NetworkRunner runner, PlayerRef p)
    {
        if (runner == null || p.IsNone) return false;
        if (p == runner.LocalPlayer) return YouAreVip;
        NetworkApe ape = NetworkApe.Find(p);
        if (ape == null) return false;
        string account = ape.AccountId;
        if (!string.IsNullOrEmpty(account) && GillaOwned.Checking != null && GillaOwned.Checking() == true)
        {
            if (GillaOwned.Republished(account))
            {
                HashSet<string> known = GillaOwned.Known(account);
                return known != null && ListHasVip(known);
            }
            GillaOwned.Look(account);   // read it; till then, what their game says
        }
        return ape.SaysVip || ape.TitleShownNow == NameTitles.Vip;
    }

    // Whether a published list has the VIP bundle (every piece of it, a piece that comes with another
    // by that one) or its name tag.
    private static bool ListHasVip(HashSet<string> known)
    {
        if (known.Contains(NameTitles.Items[NameTitles.Vip - 1])) return true;
        CosmeticCatalog.Bundle b = CosmeticCatalog.BundleNamed("VIP");
        if (b == null) return false;
        List<byte> ids = CosmeticCatalog.IdsOf(b);
        if (ids.Count == 0) return false;
        for (int i = 0; i < ids.Count; i++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[i]);
            if (e == null) return false;
            if (known.Contains(e.name)) continue;
            if (!string.IsNullOrEmpty(e.comesWith) && known.Contains(e.comesWith)) continue;
            return false;
        }
        return true;
    }

    // The owner's menu's TAKE CONTROL: the panel's yours, whoever had it (checked by the round's state
    // authority). What to say back.
    public static string ForceTake()
    {
        if (!YouAreStaff) return GillaCloud.SignedIn ? "ADMINS ONLY" : "NOT SIGNED IN";
        GillaModeRound round = Round();
        if (round == null) return "ONLY IN A BE THE MONSTER ROOM";
        round.RPC_Panel(GillaModeRound.AskForce, 1, PlayerRef.None, default(RpcInfo));
        return "ASKED FOR THE SERVER PANEL";
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        float now = Time.unscaledTime;
        // your VIP, for the others (the round's state authority gives the panel by it)
        NetworkApe me = NetworkApe.Local;
        if (me != null)
        {
            me.ShowVip(YouAreVip);
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null && !boot.Joining && boot.Kind == NetworkBootstrap.Lobby.Monster ? boot.Runner : null;
        bool show = runner != null && runner.IsRunning && (GillaModeRound.PanelRoom(runner) || OwnerOn);
        SetBody(show);
        if (!show)
        {
            near = false;
            othersNear = false;
            LetGo(null);
            return;
        }
        GillaModeRound round = Round();
        Approach(now);
        float target = near || othersNear ? 0f : 1f;
        fade = Mathf.MoveTowards(fade, target, Time.deltaTime / (target < fade ? FadeIn : FadeOut));
        if (fade != fadeShown)
        {
            fadeShown = fade;
            ApplyFade(fade);
        }
        if (fade >= 1f)
        {
            LetGo(round);
            return;
        }
        Follow(round);
        if (near && fade <= 0.05f)
        {
            Touch(round);
        }
        else
        {
            LetGo(round);
        }
        if (round != null && (sliding >= 0 || lastSent != slideValue))
        {
            SendSlide(round);
        }
        if (said != null && now >= saidUntil)
        {
            said = null;
        }
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || !bodyOn || fade >= 1f)
        {
            return;
        }
        Redraw(Round());
    }

    // The body shown (a private BE THE MONSTER room) or hidden and left alone; shown again, it burns in.
    private void SetBody(bool show)
    {
        if (bodyOn == show) return;
        bodyOn = show;
        if (body != null) body.SetActive(show);
        if (show)
        {
            fade = 1f;
            fadeShown = -1f;
            dirty = true;
        }
    }

    // Whether you're at its front (nearIn, till you're past nearOut), or someone else is while you're
    // within othersWithin of it.
    private void Approach(float now)
    {
        Vector3 at = front != null ? front.position : transform.position;
        float d = Flat(Head() - at);
        near = near ? d < nearOut : d < nearIn;
        if (now < nextOthers) return;
        nextOthers = now + OthersEvery;
        othersNear = false;
        if (d >= othersWithin) return;
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe a = all[i];
            if (a == null || a.IsLocal) continue;
            Transform h = a.head != null ? a.head : a.transform;
            if (Flat(h.position - at) < nearIn)
            {
                othersNear = true;
                return;
            }
        }
    }

    // Your head (the camera); with none, far away.
    private static Vector3 Head()
    {
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : new Vector3(100000f, 0f, 100000f);
    }

    // How far, on the floor.
    private static float Flat(Vector3 v)
    {
        v.y = 0f;
        return v.magnitude;
    }

    // ------------------------------------------------------------------ the body's burn

    private void FindParts()
    {
        // only the screen's picture burns in and away: the stand (its frame, post and foot, and what you bump
        // into) is always there where the panel shows
        parts = screen != null ? new Renderer[] { screen } : new Renderer[0];
        solids = new Collider[0];
        own = new Material[parts.Length][];
        faded = new Material[parts.Length][];
        partColour = new Color[parts.Length];
        partTex = new Texture[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            Material[] m = parts[i] != null ? parts[i].sharedMaterials : new Material[0];
            own[i] = m;
            faded[i] = new Material[m.Length];
            for (int j = 0; j < m.Length; j++) faded[i][j] = fadeMaterial;
            Material first = m.Length > 0 ? m[0] : null;
            // the fade draws each piece in its own colour and texture
            partColour[i] = first != null && first.HasProperty(BaseColor) ? first.GetColor(BaseColor) : Color.white;
            partTex[i] = first != null && first.HasProperty(BaseMap) ? first.GetTexture(BaseMap) : null;
        }
        swapped = false;
    }

    // The screen's picture: f 0 all there (its own material, the drawn screen), 1 off (the screen dark);
    // between, the fade material burning the picture in or away in blotches.
    private void ApplyFade(float f)
    {
        if (parts == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        bool off = f >= 1f;
        bool swap = !off && f > 0f && fadeMaterial != null;
        for (int i = 0; i < parts.Length; i++)
        {
            Renderer r = parts[i];
            if (r == null) continue;
            if (!r.enabled) r.enabled = true;
            if (swap != swapped && i < own.Length) r.sharedMaterials = swap ? faded[i] : own[i];
            r.GetPropertyBlock(block);
            block.SetFloat(PanelFade, swap ? f : 0f);
            if (off)
            {
                block.SetTexture(BaseMap, Texture2D.blackTexture);
            }
            else if (r == screen && tex != null)
            {
                block.SetTexture(BaseMap, tex);
            }
            else if (swap && partTex[i] != null)
            {
                block.SetTexture(BaseMap, partTex[i]);
            }
            if (swap)
            {
                block.SetColor(BaseColor, partColour[i]);
            }
            r.SetPropertyBlock(block);
        }
        swapped = swap;
    }

    // ------------------------------------------------------------------ what it says

    // What changed in the round that the panel tells you: control yours or gone, the announcer.
    private void Follow(GillaModeRound round)
    {
        if (round != followed)
        {
            followed = round;
            wasMine = false;
            wasQuiet = false;
            gaveUp = false;
        }
        if (round == null) return;
        bool mine = Mine(round);
        if (mine != wasMine)
        {
            wasMine = mine;
            if (mine)
            {
                Say("THE PANEL'S YOURS");
                saidBold = true;
                Play(doneSound, 0.6f);
            }
            else if (gaveUp)
            {
                Say("YOU GAVE UP THE PANEL");
            }
            else
            {
                Say(round.Chose == GillaModeRound.ChoseStaff ? "THE OWNER TOOK THE PANEL" : "YOU LOST THE PANEL");
            }
            gaveUp = false;
        }
        bool quiet = round.AnnouncerOff;
        if (quiet != wasQuiet)
        {
            wasQuiet = quiet;
            Say(quiet ? "ANNOUNCER OFF: NO PINGS, NO TIME ON SCREEN" : "ANNOUNCER ON");
        }
    }

    private void Say(string s)
    {
        said = s;
        saidBold = false;
        saidUntil = Time.unscaledTime + SayFor;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null || !Application.isPlaying) return;
        // an array each (Sfx keeps how many of each are playing by it)
        AudioClip[] clips;
        if (clip == tickSound) clips = ticks ?? (ticks = new AudioClip[] { clip });
        else if (clip == doneSound) clips = dones ?? (dones = new AudioClip[] { clip });
        else clips = nopes ?? (nopes = new AudioClip[] { clip });
        Sfx.Play(clips, screen != null ? screen.transform.position : transform.position, volume, 0.97f, 1.03f);
    }

    private static void Buzz(int finger, float amplitude, float seconds)
    {
        if (finger < 0) return;
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(finger != 0 ? XRNode.RightHand : XRNode.LeftHand);
        device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), Mathf.Max(seconds, 0.01f));
    }

    // ------------------------------------------------------------------ pokes

    // The fingertips (and the mouse at a desk) on the screen.
    private void Touch(GillaModeRound round)
    {
        if (screen == null) return;
        Transform st = screen.transform;
        float depth = Mathf.Abs(st.lossyScale.z);
        string hover = null;
        for (int i = 0; i < 2; i++)
        {
            Vector3 tip;
            bool on = false;
            string thing = null;
            int x = 0;
            if (Tip(i, out tip))
            {
                Vector3 local = st.InverseTransformPoint(tip);
                float z = local.z * depth;   // its front is its -Z side
                if (Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f && z > -HoverDepth && z < PressBehind)
                {
                    Vector2Int at = ToPixel(local);
                    x = at.x;
                    thing = Hit(at);
                    if (thing != null && hover == null) hover = thing;
                    on = z > -PressDepth;
                }
            }
            Poke(round, i, on, thing, x);
        }
        if (!XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null && !GillaFreecam.On)
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(-st.forward, st.position);
            bool pressed = Mouse.current.leftButton.isPressed;
            float enter;
            string thing = null;
            int x = 0;
            if (plane.Raycast(ray, out enter) && enter < 6f)
            {
                Vector3 local = st.InverseTransformPoint(ray.GetPoint(enter));
                if (Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f)
                {
                    Vector2Int at = ToPixel(local);
                    x = at.x;
                    thing = Hit(at);
                    if (thing != null && hover == null) hover = thing;
                }
            }
            Poke(round, 2, pressed && (thing != null || sliding == 2), thing, x);
            mouseDown = pressed;
        }
        else
        {
            mouseDown = false;
            Poke(round, 2, false, null, 0);
        }
        hovered = hover;
    }

    // One poker (a fingertip, the mouse): on the screen now or not, on what, at which pixel across.
    private void Poke(GillaModeRound round, int p, bool on, string thing, int x)
    {
        if (!on)
        {
            if (down[p] && sliding == p)
            {
                sliding = -1;
                slidAt = Time.unscaledTime;
                if (round != null) SendSlide(round);
            }
            down[p] = false;
            return;
        }
        if (!down[p])
        {
            down[p] = true;
            if (thing == ThingSlider)
            {
                if (!Refused(round) && Holding(round))
                {
                    sliding = p;
                    slideValue = Minutes(round);
                    lastSent = slideValue;   // only a move sends
                    Play(tickSound, 0.3f);
                    Drag(x, p);
                }
            }
            else if (thing != null)
            {
                Press(round, thing, p < 2 ? p : -1);
            }
        }
        else if (sliding == p)
        {
            Drag(x, p);
        }
    }

    // Lets go of the screen (hidden, or you're too far): a slide in hand is sent.
    private void LetGo(GillaModeRound round)
    {
        if (sliding >= 0)
        {
            sliding = -1;
            slidAt = Time.unscaledTime;
            if (round != null) SendSlide(round);
        }
        for (int i = 0; i < down.Length; i++) down[i] = false;
        hovered = null;
    }

    // A fingertip: your monster's when you're one, else the ape's (borrowed from the keys if this has none).
    private bool Tip(int i, out Vector3 tip)
    {
        if (MonsterPlayer.IsMonster && MonsterPlayer.Fingertip(i == 1, out tip))
        {
            return true;
        }
        tip = Vector3.zero;
        Transform[] tips = Pointing(fingertips) ? fingertips : Borrowed();
        if (tips == null || i >= tips.Length || tips[i] == null || !tips[i].gameObject.activeInHierarchy)
        {
            return false;
        }
        tip = tips[i].position;
        return true;
    }

    private Transform[] Borrowed()
    {
        if (Pointing(borrowed)) return borrowed;
        borrowed = null;
        if (Time.unscaledTime < nextBorrow) return null;
        nextBorrow = Time.unscaledTime + 1f;
        PressKey[] keys = FindObjectsByType<PressKey>(FindObjectsSortMode.None);
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i] != null && Pointing(keys[i].fingertips))
            {
                borrowed = keys[i].fingertips;
                return borrowed;
            }
        }
        return null;
    }

    private static bool Pointing(Transform[] tips)
    {
        if (tips == null) return false;
        for (int i = 0; i < tips.Length; i++)
        {
            if (tips[i] != null && tips[i].gameObject.activeInHierarchy) return true;
        }
        return false;
    }

    // What's at a pixel (null: nothing).
    private string Hit(Vector2Int at)
    {
        for (int i = 0; i < TabThings.Length; i++)
        {
            if (Inside(TabRect(i), at)) return TabThings[i];
        }
        if (Inside(AnnouncerRect, at)) return ThingAnnouncer;
        if (Inside(ControlRect, at)) return ThingControl;
        if (Inside(UpRect, at)) return ThingUp;
        if (Inside(DownRect, at)) return ThingDown;
        if (Inside(StartRect, at)) return ThingStart;
        if (tab == Tab.Length)
        {
            if (Inside(NormalRect, at)) return ThingNormal;
            return Inside(SliderRect, at) ? ThingSlider : null;
        }
        int rows = Rows(ListCount());
        for (int k = 0; k < rows; k++)
        {
            if (Inside(RowRect(k), at)) return RowThings[k];
        }
        return null;
    }

    private static RectInt TabRect(int i)
    {
        return new RectInt(TabLeft + i * TabPitch, TabTop, TabWidth, TabHeight);
    }

    private static RectInt RowRect(int k)
    {
        return new RectInt(ListLeft, ListTop + k * RowPitch, ListWidth, RowHeight);
    }

    private static bool Inside(RectInt r, Vector2Int p)
    {
        return p.x >= r.xMin && p.x < r.xMax && p.y >= r.yMin && p.y < r.yMax;
    }

    // A point on the screen (its own space, a 1 x 1 quad) to its pixel, from the top left.
    private static Vector2Int ToPixel(Vector3 local)
    {
        return new Vector2Int(Mathf.FloorToInt((local.x + 0.5f) * W), Mathf.FloorToInt((0.5f - local.y) * H));
    }

    private void Press(GillaModeRound round, string thing, int finger)
    {
        Buzz(finger, 0.3f, 0.04f);
        dirty = true;
        for (int i = 0; i < TabThings.Length; i++)
        {
            if (thing != TabThings[i]) continue;
            tab = (Tab)i;
            top = 0;
            Play(tickSound, 0.4f);
            return;
        }
        if (thing == ThingUp || thing == ThingDown)
        {
            int by = thing == ThingUp ? -ScrollBy : ScrollBy;
            if (CanScroll(by))
            {
                Scroll(by);
                Play(tickSound, 0.4f);
            }
            else
            {
                Play(nopeSound, 0.3f);
            }
            return;
        }
        if (thing == ThingControl)
        {
            OnControl(round);
            return;
        }
        if (thing == ThingAnnouncer)
        {
            OnAnnouncer(round);
            return;
        }
        if (thing == ThingStart)
        {
            OnStart(round);
            return;
        }
        if (thing == ThingNormal)
        {
            OnNormal(round);
            return;
        }
        int k = System.Array.IndexOf(RowThings, thing);
        if (k < 0) return;
        int row = top + k;
        if (tab == Tab.Monsters)
        {
            PickRow(round, row);
            return;
        }
        if (Refused(round) || !Holding(round)) return;
        if (tab == Tab.Map)
        {
            if (row == 0)
            {
                Send(round, GillaModeRound.AskMap, GillaModeRound.NoChoice);
                Say("THE PLAYERS VOTE FOR THE MAP");
            }
            else
            {
                Send(round, GillaModeRound.AskMap, (byte)(row - 1));
                Say("NEXT MAP: " + MapName(row - 1));
            }
            Play(doneSound, 0.5f);
        }
        else if (tab == Tab.Mode)
        {
            if (row == 0)
            {
                Send(round, GillaModeRound.AskMode, GillaModeRound.NoChoice);
                Say("THE PLAYERS PICK THE MODE");
                Play(doneSound, 0.5f);
                return;
            }
            int mode = RowMode(row - 1);
            if (!GillaModeRound.ModeAllowed(mode, view.players))
            {
                Say(GillaMapVote.ModeLabel(mode) + " NEEDS " + Least(mode) + " PLAYERS");
                Play(nopeSound, 0.5f);
                return;
            }
            Send(round, GillaModeRound.AskMode, (byte)mode);
            Say("NEXT MODE: " + GillaMapVote.ModeLabel(mode));
            Play(doneSound, 0.5f);
        }
    }

    // Whether control's yours.
    private bool Mine(GillaModeRound round)
    {
        return round != null && round.Live && round.Runner != null && !round.PanelBy.IsNone && round.PanelBy == round.Runner.LocalPlayer;
    }

    // Whether you may use it: VIP in a private room, or staff with the owner's menu's panel on.
    private static bool Allowed(GillaModeRound round)
    {
        if (OwnerOn) return true;
        return round != null && YouAreVip && GillaModeRound.PanelRoom(round.Runner);
    }

    // Whether the panel won't do anything for you (no round, or no VIP): said, with the nope.
    private bool Refused(GillaModeRound round)
    {
        if (round == null || !round.Live)
        {
            Say("NO ROUND YET");
            Play(nopeSound, 0.5f);
            return true;
        }
        if (!Allowed(round))
        {
            Say("VIP ONLY: THE VIP BUNDLE LETS YOU USE IT");
            Play(nopeSound, 0.5f);
            return true;
        }
        return false;
    }

    // Whether you hold the panel (else said, with the nope).
    private bool Holding(GillaModeRound round)
    {
        if (Mine(round)) return true;
        Say(view.free ? "POKE CONTROL FIRST" : (view.holder ?? "SOMEONE") + " HAS CONTROL");
        Play(nopeSound, 0.5f);
        return false;
    }

    // CONTROL: take it when it's FREE, give it up when it's yours.
    private void OnControl(GillaModeRound round)
    {
        if (Refused(round)) return;
        if (Mine(round))
        {
            gaveUp = true;
            Send(round, GillaModeRound.AskTake, 0);
            Play(doneSound, 0.5f);
            return;
        }
        if (view.free)
        {
            Send(round, GillaModeRound.AskTake, 1);
            Say("TAKING CONTROL...");
            Play(tickSound, 0.5f);
            return;
        }
        Say((view.holder ?? "SOMEONE") + " HAS CONTROL");
        Play(nopeSound, 0.5f);
    }

    // ANNOUNCER: off (no sonar pings, no hunt clock on the HUD) or on again.
    private void OnAnnouncer(GillaModeRound round)
    {
        if (Refused(round) || !Holding(round)) return;
        Send(round, GillaModeRound.AskQuiet, round.AnnouncerOff ? (byte)0 : (byte)1);
        Play(doneSound, 0.5f);
    }

    // START THE HUNT NOW: while the room votes, the round's state authority cuts the vote short and starts
    // the hunt (GillaModeRound.StartNow: the map and mode set here, else the votes so far).
    private void OnStart(GillaModeRound round)
    {
        if (Refused(round) || !Holding(round)) return;
        if (round.Phase != GillaModeRound.Vote)
        {
            Say(round.Phase == GillaModeRound.Hunt ? "THE HUNT'S ALREADY ON" : "THE HUNT'S JUST ENDED");
            Play(nopeSound, 0.5f);
            return;
        }
        if (view.players < GillaModeRound.LeastPlayers)
        {
            Say("THE HUNT NEEDS " + GillaModeRound.LeastPlayers + " PLAYERS");
            Play(nopeSound, 0.5f);
            return;
        }
        Send(round, GillaModeRound.AskStart, 1);
        Say("STARTING THE HUNT");
        saidBold = true;
        Play(doneSound, 0.6f);
    }

    // USUAL LENGTH (the LENGTH tab): the hunt's length back to the usual for the room.
    private void OnNormal(GillaModeRound round)
    {
        if (Refused(round) || !Holding(round)) return;
        sliding = -1;
        slidAt = -99f;
        slideValue = NormalMinutes(view.players);
        lastSent = slideValue;
        Send(round, GillaModeRound.AskMinutes, 0);
        Say("THE HUNT: THE USUAL LENGTH");
        Play(doneSound, 0.5f);
    }

    private void Scroll(int by)
    {
        top = Mathf.Clamp(top + by, 0, Mathf.Max(0, ListCount() - VisibleRows));
        dirty = true;
    }

    private bool CanScroll(int by)
    {
        if (tab == Tab.Length) return false;
        if (by < 0) return top > 0;
        return top + VisibleRows < ListCount();
    }

    // A MONSTERS row poked: RANDOM DRAW, or a player picked (or not any more).
    private void PickRow(GillaModeRound round, int i)
    {
        if (Refused(round) || !Holding(round)) return;
        if (i == 0)
        {
            Send(round, GillaModeRound.AskDraw, 0);
            Say("THE MONSTERS BY THE RANDOM DRAW");
            Play(doneSound, 0.5f);
            return;
        }
        int at = i - 1;
        if (at >= players.Count || at >= view.names.Count) return;
        PlayerRef p = players[at];
        string name = view.names[at];
        if (round.PanelPicks(p))
        {
            Send(round, GillaModeRound.AskPick, 0, p);
            Say(name + " WON'T BE A MONSTER");
            Play(doneSound, 0.5f);
            return;
        }
        int slots = round.PanelSlots;
        if (round.PanelPicked >= slots && slots > 1)
        {
            Say("ONLY " + slots + " MONSTERS: TAKE ONE OFF FIRST");
            Play(nopeSound, 0.5f);
            return;
        }
        Send(round, GillaModeRound.AskPick, 1, p);
        Say(name + " WILL BE A MONSTER");
        Play(doneSound, 0.5f);
    }

    private void Send(GillaModeRound round, byte what, byte value, PlayerRef who = default(PlayerRef))
    {
        if (round == null || !round.Live) return;
        round.RPC_Panel(what, value, who, default(RpcInfo));
    }

    // How many of count rows show from the top one.
    private int Rows(int count)
    {
        return Mathf.Clamp(count - top, 0, VisibleRows);
    }

    // How many rows the tab's list has (LENGTH: none).
    private int ListCount()
    {
        switch (tab)
        {
            case Tab.Map: return 1 + GillaModeRound.MapsHere;
            case Tab.Mode: return 1 + GillaModeRound.Modes;
            case Tab.Monsters: return 1 + view.names.Count;
        }
        return 0;
    }

    // ------------------------------------------------------------------ the length

    // The minutes to show: your slide while it's in hand (or just let go), else the round's.
    private int Minutes(GillaModeRound round)
    {
        if (sliding >= 0 || Time.unscaledTime - slidAt < SlideHold) return slideValue;
        int m = round != null ? round.PanelMinutesNow : 0;
        return m > 0 ? m : NormalMinutes(view.players);
    }

    private static int NormalMinutes(int players)
    {
        return Mathf.Max(1, Mathf.RoundToInt(GillaModeRound.NormalLength(players) / 60f));
    }

    // A finger along the slider (x: its pixel across).
    private void Drag(int x, int hand)
    {
        if (sliding != hand) return;
        int span = SliderRight - SliderLeft;
        int m = Mathf.Clamp(Mathf.RoundToInt((x - SliderLeft) * (GillaModeRound.PanelMostMinutes - GillaModeRound.PanelLeastMinutes) / (float)span) + GillaModeRound.PanelLeastMinutes,
            GillaModeRound.PanelLeastMinutes, GillaModeRound.PanelMostMinutes);
        slidAt = Time.unscaledTime;
        if (m == slideValue) return;
        slideValue = m;
        dirty = true;
        Play(tickSound, 0.15f);
        if (hand < 2) Buzz(hand, 0.1f, 0.01f);
    }

    // The slide to the round: at most every SendEvery while it's dragged, and once more as it's let go.
    private void SendSlide(GillaModeRound round)
    {
        if (slideValue == lastSent) return;
        float now = Time.unscaledTime;
        if (sliding >= 0 && now < nextSend) return;
        if (!Mine(round))
        {
            lastSent = slideValue;
            return;
        }
        nextSend = now + SendEvery;
        lastSent = slideValue;
        Send(round, GillaModeRound.AskMinutes, (byte)slideValue);
        if (sliding < 0) Say("THE HUNT: " + slideValue + (slideValue == 1 ? " MINUTE" : " MINUTES"));
    }

    // ------------------------------------------------------------------ the view

    // A player's name as the panel shows it (yours: YOU).
    private string NameOf(GillaModeRound round, PlayerRef p)
    {
        if (round != null && round.Runner != null && p == round.Runner.LocalPlayer) return "YOU";
        NetworkApe ape = NetworkApe.Find(p);
        string name = ape != null ? ape.PlayerName : null;
        return string.IsNullOrEmpty(name) ? "PLAYER " + p.PlayerId : name.ToUpperInvariant();
    }

    private static string MapName(int map)
    {
        GillaMapVote vote = GillaMapVote.Instance;
        if (vote != null && vote.maps != null && map >= 0 && map < vote.maps.Length && vote.maps[map] != null && !string.IsNullOrEmpty(vote.maps[map].label))
        {
            return vote.maps[map].label;
        }
        return "MAP " + (map + 1);
    }

    private static int Least(int mode)
    {
        switch (mode)
        {
            case GillaModeRound.Infection: return GillaModeRound.InfectionLeast;
            case GillaModeRound.Mimic: return GillaModeRound.MimicLeast;
            case GillaModeRound.TwoMonsters: return GillaModeRound.TwoMonstersLeast;
        }
        return 1;
    }

    // Who's in the room and their names, looked at every PlayersEvery (names are made then, not each frame).
    private void LookAtPlayers(GillaModeRound round)
    {
        float now = Time.unscaledTime;
        if (now < nextPlayers && holderRef == round.PanelBy) return;
        nextPlayers = now + PlayersEvery;
        players.Clear();
        foreach (PlayerRef p in round.Runner.ActivePlayers)
        {
            players.Add(p);
        }
        players.Sort(ByNumber);
        List<string> names = view.names;
        bool changed = names.Count != players.Count;
        for (int i = 0; i < players.Count; i++)
        {
            string n = NameOf(round, players[i]);
            if (i >= names.Count)
            {
                names.Add(n);
                changed = true;
            }
            else if (names[i] != n)
            {
                names[i] = n;
                changed = true;
            }
        }
        if (names.Count > players.Count)
        {
            names.RemoveRange(players.Count, names.Count - players.Count);
        }
        if (changed) namesVersion++;
        holderRef = round.PanelBy;
        holderName = holderRef.IsNone ? null : NameOf(round, holderRef);
        // the next round's monsters (it counts the mode votes: looked at here, not every frame)
        view.slots = round.PanelSlots;
    }

    private View ViewOf(GillaModeRound round)
    {
        View v = view;
        v.live = round != null && round.Live && round.Runner != null;
        if (!v.live)
        {
            return v;
        }
        LookAtPlayers(round);
        NetworkRunner runner = round.Runner;
        PlayerRef by = round.PanelBy;
        v.free = by.IsNone || !runner.IsPlayerValid(by);
        v.mine = !v.free && by == runner.LocalPlayer;
        v.holder = v.free ? null : holderName;
        v.can = Allowed(round);
        v.announcerOff = round.AnnouncerOff;
        v.mapSet = round.PanelMapNow;
        v.modeSet = round.PanelModeNow;
        v.players = players.Count;
        v.normalMinutes = NormalMinutes(v.players);
        v.minutesSet = round.PanelMinutesNow > 0 || sliding >= 0 || Time.unscaledTime - slidAt < SlideHold;
        v.minutes = Minutes(round);
        v.phase = round.Phase;
        v.huntOn = round.Phase != GillaModeRound.Vote;
        v.canStart = v.mine && v.can && round.Phase == GillaModeRound.Vote && v.players >= GillaModeRound.LeastPlayers;
        v.picked = 0;
        List<bool> picks = v.picks;
        for (int i = 0; i < players.Count; i++)
        {
            bool p = round.PanelPicks(players[i]);
            if (p) v.picked++;
            if (i < picks.Count) picks[i] = p;
            else picks.Add(p);
        }
        if (picks.Count > players.Count) picks.RemoveRange(players.Count, picks.Count - players.Count);
        top = Mathf.Clamp(top, 0, Mathf.Max(0, ListCount() - VisibleRows));
        return v;
    }

    // What the screen shows, as a number: drawn again only when it changes.
    private int Key(View v)
    {
        unchecked
        {
            int h = v.live ? 7 : 3;
            h = h * 31 + (int)tab;
            h = h * 31 + top;
            h = h * 31 + (v.mine ? 1 : 0) + (v.free ? 2 : 0) + (v.can ? 4 : 0) + (v.announcerOff ? 8 : 0) + (v.minutesSet ? 16 : 0) + (sliding >= 0 ? 32 : 0) + (saidBold ? 64 : 0);
            h = h * 31 + v.mapSet;
            h = h * 31 + v.modeSet;
            h = h * 31 + v.minutes;
            h = h * 31 + v.normalMinutes;
            h = h * 31 + v.players;
            h = h * 31 + v.picked;
            h = h * 31 + v.slots;
            h = h * 31 + v.phase + (v.canStart ? 8 : 0) + (v.huntOn ? 16 : 0);
            h = h * 31 + namesVersion;
            for (int i = 0; i < v.picks.Count; i++)
            {
                h = h * 3 + (v.picks[i] ? 1 : 0);
            }
            h = h * 31 + (v.holder != null ? v.holder.GetHashCode() : 0);
            h = h * 31 + (hovered != null ? hovered.GetHashCode() : 0);
            h = h * 31 + (said != null ? said.GetHashCode() : 0);
            h = h * 31 + (v.live ? 0 : (YouAreVip ? 1 : 2));
            return h;
        }
    }

    private void Redraw(GillaModeRound round)
    {
        if (tex == null) MakeScreen();
        View v = ViewOf(round);
        int key = Key(v);
        if (!dirty && key == shown) return;
        shown = key;
        dirty = false;
        if (!v.live)
        {
            DrawIdle();
            return;
        }
        Draw(v);
    }

    // Draws a made-up room (the editor, tests): which tab, yours or someone's (holder), the announcer,
    // the minutes, who's in it and who's picked, the map and mode set, what's under a finger, a message,
    // whether START THE HUNT NOW can be poked and whether the hunt's on.
    public void Preview(int tabIndex, bool mine, bool announcerOff, int minutes, bool minutesSet, string[] names, bool[] picks, string holder = null, int mapSet = -1, int modeSet = -1, string hover = null, string saying = null, bool canStart = false, bool huntOn = false)
    {
        if (tex == null) MakeScreen();
        if (title == null && titleFont != null) title = new ScreenFont(titleFont.text);
        if (text == null && textFont != null) text = new ScreenFont(textFont.text);
        tab = (Tab)Mathf.Clamp(tabIndex, 0, TabNames.Length - 1);
        top = 0;
        View v = view;
        v.live = true;
        v.mine = mine;
        v.free = !mine && string.IsNullOrEmpty(holder);
        v.holder = mine ? null : holder;
        v.can = true;
        v.announcerOff = announcerOff;
        v.minutes = Mathf.Clamp(minutes, GillaModeRound.PanelLeastMinutes, GillaModeRound.PanelMostMinutes);
        v.minutesSet = minutesSet;
        v.mapSet = mapSet;
        v.modeSet = modeSet;
        v.names.Clear();
        v.picks.Clear();
        v.picked = 0;
        if (names != null)
        {
            for (int i = 0; i < names.Length; i++)
            {
                bool p = picks != null && i < picks.Length && picks[i];
                v.names.Add(names[i] ?? "");
                v.picks.Add(p);
                if (p) v.picked++;
            }
        }
        v.players = v.names.Count;
        v.normalMinutes = NormalMinutes(v.players);
        v.slots = Mathf.Clamp(GillaModeRound.MonstersFor(modeSet >= 0 ? (byte)modeSet : GillaModeRound.Classic, v.players), 1, Mathf.Max(1, v.players - 1));
        v.canStart = canStart;
        v.huntOn = huntOn;
        v.phase = huntOn ? GillaModeRound.Hunt : GillaModeRound.Vote;
        hovered = hover;
        said = saying;
        saidBold = false;
        saidUntil = Time.unscaledTime + SayFor;
        Draw(v, saying != null);
        dirty = true;   // the room's own view draws over it next
    }

    // ------------------------------------------------------------------ drawing

    private void Draw(View v)
    {
        Draw(v, said != null);
    }

    private void Draw(View v, bool saying)
    {
        Begin();
        Header(v);
        for (int i = 0; i < TabNames.Length; i++)
        {
            DrawTab(i);
        }
        if (tab == Tab.Length) DrawLength(v);
        else DrawList(v);
        Button(AnnouncerRect, v.announcerOff ? "ANNOUNCER OFF" : "ANNOUNCER ON", !v.announcerOff, hovered == ThingAnnouncer, !v.can);
        Button(ControlRect, "CONTROL", v.mine, hovered == ThingControl, !v.can);
        Arrow(UpRect, true, CanScroll(-1));
        Arrow(DownRect, false, CanScroll(1));
        // START THE HUNT NOW: white while it can be poked; dark while the hunt's on, or it isn't yours
        string start = !v.huntOn ? "START THE HUNT NOW" : (v.phase == GillaModeRound.Hunt ? "THE HUNT IS ON" : "THE HUNT IS OVER");
        Button(StartRect, start, v.canStart, v.canStart && hovered == ThingStart, !v.canStart);
        GillaBoardLook.Rule(px, W, H, FrameInset + 5, W - FrameInset - 6, FootRule);
        // what the next round will be: NEXT: BACKROOMS, 1 MONSTER, 2 MIN, 2 MONSTERS
        int minutes = v.minutesSet ? v.minutes : v.normalMinutes;
        string next = "NEXT: " + (v.mapSet >= 0 ? MapName(v.mapSet) : "MAP VOTE") + ", "
            + (v.modeSet >= 0 ? GillaMapVote.ModeLabel(v.modeSet) : "MODE VOTE") + ", "
            + minutes + " MIN, " + (v.picked > 0 ? v.picked + " PICKED" : v.slots + (v.slots == 1 ? " MONSTER" : " MONSTERS"));
        Line(text, W / 2, NextLine, Cut(next, W - 16), new ScreenFont.Style { scale = 1, colours = Ink }, true);
        // the last thing it said, else how it's used
        if (saying && said != null)
        {
            Line(text, W / 2, HintLine, Cut(said, W - 16), new ScreenFont.Style { scale = 1, bold = saidBold, colours = Ink }, true);
        }
        else
        {
            Line(text, W / 2, HintLine, Cut(Hint(v), W - 16), new ScreenFont.Style { scale = 1, colours = Faint }, true);
        }
        Show();
    }

    // SERVER PANEL big at the top left; at the right who has control and whether the announcer's on; a
    // dotted rule under them.
    private void Header(View v)
    {
        Line(title, TitleLeft, TitleTop, "SERVER PANEL", new ScreenFont.Style { scale = 2, colours = Ink }, false);
        // (who else has it is said along the foot: there's room for their name there)
        string control;
        if (v.mine) control = "YOU HAVE CONTROL";
        else if (v.free) control = "PANEL FREE";
        else control = "PANEL IN USE";
        RightLine(control, StatusRight, ControlLine, new ScreenFont.Style { scale = 1, bold = v.mine || v.free, colours = v.mine || v.free ? Ink : Soft });
        RightLine(v.announcerOff ? "ANNOUNCER OFF" : "ANNOUNCER ON", StatusRight, AnnouncerLine, new ScreenFont.Style { scale = 1, colours = Faint });
        GillaBoardLook.Rule(px, W, H, FrameInset + 5, W - FrameInset - 6, HeadRule);
    }

    // How the panel's used, under NEXT (when it's said nothing lately).
    private string Hint(View v)
    {
        if (!v.can) return "ONLY VIP BUNDLE OWNERS CAN USE IT";
        if (v.free) return "POKE CONTROL TO USE IT";
        if (!v.mine) return (v.holder ?? "SOMEONE") + " HAS CONTROL";
        if (tab == Tab.Length) return "DRAG ALONG IT TO SET IT";
        return "POKE ONE TO SET IT";
    }

    // No round to set up yet (it's being made, or you're joining).
    private void DrawIdle()
    {
        Begin();
        Line(title, TitleLeft, TitleTop, "SERVER PANEL", new ScreenFont.Style { scale = 2, colours = Ink }, false);
        GillaBoardLook.Rule(px, W, H, FrameInset + 5, W - FrameInset - 6, HeadRule);
        Line(text, W / 2, 104, "WAITING FOR THE ROUND", new ScreenFont.Style { scale = 2, colours = Soft }, true);
        Line(text, W / 2, 128, YouAreVip || OwnerOn ? "YOU CAN USE IT ONCE IT'S HERE" : "ONLY VIP BUNDLE OWNERS CAN USE IT", new ScreenFont.Style { scale = 1, colours = Faint }, true);
        Show();
    }

    // The screen blank: the boards' dark ground, a dotted frame round it.
    private void Begin()
    {
        if (px == null) return;
        Ground(px, W, H, ref ground);
        GillaBoardLook.Frame(px, W, H, FrameInset);
    }

    // The boards' dark ground (GillaBoardLook.Clear's, lighter at the middle), kept by each screen in cache:
    // GillaBoardLook keeps one size only, and boards of other sizes drawing between would make it again.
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
        System.Array.Copy(cache, px, px.Length);
    }

    // The pixels to the screen.
    private void Show()
    {
        if (tex == null || px == null) return;
        tex.SetPixels32(px);
        tex.Apply(true);
        if (screen == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        block.SetTexture(BaseMap, tex);
        screen.SetPropertyBlock(block);
    }

    private void MakeScreen()
    {
        if (tex != null) return;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.name = "GillaServerPanel";
        t.hideFlags = Application.isPlaying ? HideFlags.None : (HideFlags)0x34;
        tex = t;
        px = new Color32[W * H];
    }

    // A tab: the one that's on a grey box in a light frame with bold white words; the others near-black in
    // grey frames with grey words (the frames' crossed corners make the double lines between them).
    private void DrawTab(int i)
    {
        RectInt r = TabRect(i);
        bool on = (int)tab == i;
        bool hover = hovered == TabThings[i];
        Fill(r.x, r.y, r.width, r.height, on ? TabOn : (hover ? BandLit : Band));
        Box(r, on || hover ? Dots : Edge);
        Line(text, r.x + r.width / 2, r.y + (r.height - 7) / 2 + 1, TabNames[i], new ScreenFont.Style { scale = 1, bold = on, colours = on ? Ink : (hover ? Soft : Faint) }, true);
    }

    // A button: lit, white with black words; else near-black in a grey frame with grey words (dim: you
    // can't use it).
    private void Button(RectInt r, string label, bool lit, bool hover, bool dim = false)
    {
        Fill(r.x, r.y, r.width, r.height, lit ? Solid : (hover ? BandLit : Band));
        Box(r, hover || lit ? Solid : Edge);
        Line(text, r.x + r.width / 2, r.y + (r.height - 7) / 2, label, new ScreenFont.Style { scale = 1, bold = true, colours = lit ? Black : (dim ? Faint : Soft) }, true);
    }

    // A scroll arrow: white when the list can go that way, grey when it can't.
    private void Arrow(RectInt r, bool up, bool on)
    {
        bool hover = on && hovered == (up ? ThingUp : ThingDown);
        Fill(r.x, r.y, r.width, r.height, hover ? BandLit : Band);
        Box(r, hover ? Solid : Edge);
        Color32 c = on ? Solid : Greyed;
        int cx = r.x + r.width / 2;
        int cy = r.y + r.height / 2;
        for (int row = 0; row < 6; row++)
        {
            int y = up ? cy - 3 + row : cy + 2 - row;
            Fill(cx - row, y, row * 2 + 1, 1, c);
        }
    }

    // MAP, MODE or MONSTERS: the rows striped (two near-blacks in turn), small words at their left, the set
    // ones white with SET at their end; a thin bar at the right when there's more than fits.
    private void DrawList(View v)
    {
        int count = ListCount();
        int rows = Rows(count);
        for (int k = 0; k < rows; k++)
        {
            int i = top + k;
            RectInt r = RowRect(k);
            bool set = RowSet(v, i);
            bool hover = hovered == RowThings[k];
            Fill(r.x, r.y, r.width, r.height, hover ? BandLit : ((i & 1) == 0 ? OtherBand : Band));
            string label;
            string extra = null;
            Color32[] ink = set ? Ink : Soft;
            if (tab == Tab.Map)
            {
                label = i == 0 ? "PLAYERS VOTE" : MapName(i - 1);
            }
            else if (tab == Tab.Mode)
            {
                label = i == 0 ? "PLAYERS PICK" : GillaMapVote.ModeLabel(RowMode(i - 1));
                if (i > 0 && !GillaModeRound.ModeAllowed(RowMode(i - 1), v.players))
                {
                    ink = Faint;
                    extra = "(" + Least(RowMode(i - 1)) + "+ PLAYERS)";
                }
            }
            else
            {
                label = i == 0 ? "RANDOM DRAW" : (i - 1 < v.names.Count ? v.names[i - 1] : "");
            }
            int textY = r.y + (r.height - 7) / 2;
            int room = r.width - 12 - (set ? 28 : 0) - (extra != null ? Measure(text, extra, 1) + 6 : 0);
            int w = Line(text, r.x + 6, textY, Cut(label, room), new ScreenFont.Style { scale = 1, colours = ink }, false);
            if (extra != null)
            {
                Line(text, r.x + 6 + w + 6, textY, extra, new ScreenFont.Style { scale = 1, colours = Faint }, false);
            }
            if (set)
            {
                int sw = Measure(text, "SET", 1);
                Line(text, r.xMax - 6 - sw, textY, "SET", new ScreenFont.Style { scale = 1, bold = true, colours = Ink }, false);
            }
        }
        if (count > VisibleRows)
        {
            int trackY = ListTop;
            int trackH = VisibleRows * RowPitch - (RowPitch - RowHeight);
            int trackX = ListLeft + ListWidth + 1;
            Fill(trackX, trackY, 2, trackH, Edge);
            int thumbH = Mathf.Max(8, trackH * VisibleRows / count);
            int thumbY = trackY + (trackH - thumbH) * top / Mathf.Max(1, count - VisibleRows);
            Fill(trackX, thumbY, 2, thumbH, Solid);
        }
    }

    // Whether a row of the list is the one set.
    private bool RowSet(View v, int i)
    {
        switch (tab)
        {
            case Tab.Map: return i == 0 ? v.mapSet < 0 : v.mapSet == i - 1;
            case Tab.Mode: return i == 0 ? v.modeSet < 0 : v.modeSet == RowMode(i - 1);
            case Tab.Monsters: return i == 0 ? v.picked == 0 : (i - 1 < v.picks.Count && v.picks[i - 1]);
        }
        return false;
    }

    // LENGTH: the minutes big across the middle, under them a tick for each minute from 1 to 30 (a
    // taller one every 5) with a white handle at the minutes, and USUAL LENGTH (lit while it's the usual).
    private void DrawLength(View v)
    {
        int m = v.minutesSet ? v.minutes : v.normalMinutes;
        Line(title, W / 2, 66, m == 1 ? "1 MINUTE" : m + " MINUTES", new ScreenFont.Style { scale = 3, colours = Ink }, true);
        Button(NormalRect, "USUAL LENGTH", !v.minutesSet, v.minutesSet && hovered == ThingNormal, false);
        int least = GillaModeRound.PanelLeastMinutes;
        int most = GillaModeRound.PanelMostMinutes;
        Fill(SliderLeft, SliderLine, SliderRight - SliderLeft + 1, 1, Edge);
        for (int t = least; t <= most; t++)
        {
            int x = TickX(t);
            int h = t % 5 == 0 ? 12 : 6;
            Fill(x, SliderLine - h, 1, h, t <= m ? Solid : Greyed);
        }
        int hx = TickX(Mathf.Clamp(m, least, most));
        Fill(hx - 3, SliderLine - 16, 7, 21, Solid);
        Line(text, SliderLeft, SliderLine + 8, least.ToString(), new ScreenFont.Style { scale = 1, colours = Soft }, false);
        string last = most.ToString();
        Line(text, SliderRight + 1 - Measure(text, last, 1), SliderLine + 8, last, new ScreenFont.Style { scale = 1, colours = Soft }, false);
    }

    // Where a minute's tick is across the slider.
    private static int TickX(int minutes)
    {
        int least = GillaModeRound.PanelLeastMinutes;
        int most = GillaModeRound.PanelMostMinutes;
        return SliderLeft + (minutes - least) * (SliderRight - SliderLeft) / Mathf.Max(1, most - least);
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    // s cut down (with a dot) to width at the text font's size.
    private string Cut(string s, int width)
    {
        return CutAt(s, width, 1);
    }

    private string CutAt(string s, int width, int scale)
    {
        if (string.IsNullOrEmpty(s) || Measure(text, s, scale) <= width) return s ?? "";
        int n = s.Length;
        while (n > 1 && Measure(text, s.Substring(0, n - 1) + ".", scale) > width) n--;
        return s.Substring(0, n - 1) + ".";
    }

    // A line of words at x (or centred on it), y from the top. Its width.
    private int Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (px == null || string.IsNullOrEmpty(line)) return 0;
        if (font == null)
        {
            int scale = Mathf.Max(1, style.scale);
            int width = PixelFont.Measure(line, scale);
            if (centred) x -= width / 2;
            PixelFont.Draw(px, W, H, x, y, line, style.colours != null && style.colours.Length > 0 ? style.colours[0] : Solid, scale);
            return width;
        }
        return centred ? font.DrawCentred(px, W, H, x, y, line, style) : font.Draw(px, W, H, x, y, line, style);
    }

    // A line ending at right.
    private void RightLine(string line, int right, int y, ScreenFont.Style style)
    {
        Line(text, right - Measure(text, line, Mathf.Max(1, style.scale)), y, line, style, false);
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        if (px == null) return;
        PixelFont.Fill(px, W, H, x, y, w, h, colour);
    }

    // A frame round r with crossed corners (the boards' box: its lines run on two pixels past each corner).
    private void Box(RectInt r, Color32 c)
    {
        if (px == null) return;
        GillaBoardLook.Box(px, W, H, r.x, r.y, r.width, r.height, c);
    }

    private void Outline(RectInt r, Color32 c)
    {
        Fill(r.x, r.y, r.width, 1, c);
        Fill(r.x, r.yMax - 1, r.width, 1, c);
        Fill(r.x, r.y, 1, r.height, c);
        Fill(r.xMax - 1, r.y, 1, r.height, c);
    }
}
