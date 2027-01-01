// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source): rebuilt method by method
// from the build's code. The base's computer: a 320x240 screen (GillaOS) worked by its keys. Pages CODE
// (join a room by its code), COLOR (your fur, three digits), SETTINGS, PARTY and AUDIO; UP / DOWN go
// through them. This file: the fields, the keys and the room / colour code; the drawing is in part2, the
// other pages in their own files.
using System;
using UnityEngine;

[ExecuteAlways]
[DefaultExecutionOrder(300)]
public partial class GillaComputer : MonoBehaviour
{
    public Renderer screen;
    public ApeColor[] targets;
    public PressKey[] keys;
    public TextAsset titleFont;
    public TextAsset textFont;

    private static readonly string[] PageNames = new[] { "CODE", "COLOR", "SETTINGS", "PARTY", "AUDIO" };
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static int page;
    private static readonly int[] rgb = new[] { 3, 6, 1 };
    private static int channel;
    private static string typed = "";
    private static bool loaded;
    private static event Action Changed;

    private string shown;
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private float nextRefresh;
    private ScreenFont title;
    private ScreenFont text;

    private static readonly Color32[] Silver = new[] { G(255), G(200), G(140) };
    private static readonly Color32[] Heading = new[] { G(170), G(205), G(232), G(252) };
    private static readonly Color32[] Milk = new[] { G(255), G(205) };
    private static readonly Color32[] Orange = new[] { C(255, 190, 105), C(240, 120, 25) };
    private static readonly Color32[] Lime = new[] { C(140, 255, 110), C(40, 215, 40) };
    private static readonly Color32[] Grey = new[] { G(226), G(196) };
    private static readonly Color32[] Dim = new[] { G(124), G(94) };
    private static readonly Color32 Shadow = G(48);
    private static readonly Color32 Divider = G(56);
    private static readonly Color32 Cursor = G(116);
    private static readonly Color32[][] Channels = new[]
    {
        new[] { C(255, 120, 70), C(255, 60, 20) },
        new[] { C(120, 255, 100), C(40, 225, 30) },
        new[] { C(90, 90, 255), C(40, 40, 245) }
    };
    public static readonly Bounds Corner = new Bounds(new Vector3(-9.25f, 1.2f, 62.575f), new Vector3(4.9f, 3.6f, 4.75f));
    private static float nextCornerLook;

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    private void OnEnable()
    {
        if (Application.isPlaying && !loaded && PlayerPrefs.HasKey("GillaColour"))
        {
            int saved = PlayerPrefs.GetInt("GillaColour");
            rgb[0] = saved / 100 % 10;
            rgb[1] = saved / 10 % 10;
            rgb[2] = saved % 10;
        }
        if (Application.isPlaying) loaded = true;
        Redraw(true);
        if (keys != null)
        {
            foreach (PressKey key in keys)
            {
                if (key != null) key.Pressed += OnKey;
            }
        }
        Changed += OnChanged;
    }

    private void OnDisable()
    {
        if (keys != null)
        {
            foreach (PressKey key in keys)
            {
                if (key != null) key.Pressed -= OnKey;
            }
        }
        Changed -= OnChanged;
    }

    private void OnChanged()
    {
        Redraw(false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        typed = "";
        loaded = false;
        page = 0;
        channel = 0;
        partyRow = 0;
        partyTop = 0;
        modeRow = 0;
        groupView = false;
        leaveArmedAt = -100f;
    }

    private void Start()
    {
        if (Application.isPlaying && PlayerPrefs.HasKey("GillaColour")) Paint();
    }

    private void Update()
    {
        if (Application.isPlaying) LookAtCorner();
        if (Application.isPlaying && page == 3 && Near) GillaParty.Watched();
        if (Application.isPlaying && Time.time - nextRefresh >= 0f)
        {
            nextRefresh = Time.time + 1f;
            Redraw(false);
        }
    }

    // The computer stands in the base's corner (Corner).
    private bool InCorner
    {
        get { return screen != null && Corner.Contains(screen.bounds.center); }
    }

    // Someone at this computer (the camera within 3 m of its screen).
    private bool Near
    {
        get
        {
            Camera cam = Camera.main;
            if (cam == null || screen == null) return false;
            return (cam.transform.position - screen.bounds.center).sqrMagnitude < 9f;
        }
    }

    // In no room and out of the computer's corner: off to the public rooms (looked at twice a second).
    private void LookAtCorner()
    {
        if (Time.unscaledTime < nextCornerLook || !InCorner) return;
        nextCornerLook = Time.unscaledTime + 0.5f;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        Camera cam = Camera.main;
        if (boot == null || cam == null) return;
        // RECOVERY: the build's second check is an obfuscated NetworkBootstrap getter (TrailCone): taken as Rejoining.
        if (boot.Joining || boot.Rejoining) return;
        if (boot.Runner != null && boot.Runner.IsRunning) return;
        if (GillaIdle.Away) return;
        Vector3 at = cam.transform.position;
        at.y = Corner.center.y;
        if (Corner.Contains(at)) return;
        Debug.Log("[Network] out of the computer's corner in no room: off to the public rooms");
        nextCornerLook = Time.unscaledTime + 10f;
        boot.JoinRoom("");
    }

    private void OnKey(PressKey key)
    {
        int before = Code;
        string id = key.id;
        bool digit = id.Length == 1 && char.IsDigit(id[0]);
        if (id == "UP" || id == "DOWN")
        {
            page = id == "UP" ? (page + PageNames.Length - 1) % PageNames.Length : (page + 1) % PageNames.Length;
            if (page == 3) OpenParty();
        }
        else
        {
            switch (page)
            {
                case 0: CodeKey(id, InCorner); break;
                case 1: ColourKey(id, digit); break;
                case 3: PartyKey(id, digit); break;
                case 4: AudioKey(id, digit); break;
                default: SettingsKey(id, digit); break;
            }
        }
        if (Code != before)
        {
            Paint();
            PlayerPrefs.SetInt("GillaColour", Code);
            PlayerPrefs.Save();
            GillaCloud.PoseSize();
        }
        Changed?.Invoke();
    }

    private static bool InRoom
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            return boot != null && !boot.Joining && boot.Runner != null && boot.Runner.IsRunning && boot.Runner.SessionInfo != null;
        }
    }

    private static void CodeKey(string id, bool cornered)
    {
        if (id == "BACK")
        {
            if (typed.Length >= 1) typed = typed.Substring(0, typed.Length - 1);
            return;
        }
        if (id == "ENTER")
        {
            if (NetworkBootstrap.Instance != null) NetworkBootstrap.Instance.JoinRoom(typed);
            typed = "";
            return;
        }
        if (id == "OPTION 1")
        {
            if (InRoom) NetworkBootstrap.Instance.Disconnect("NOT CONNECTED");
            typed = "";
            return;
        }
        if (id.Length == 1 && char.IsLetterOrDigit(id[0]) && typed.Length <= 7) typed += id;
    }

    private static void ColourKey(string id, bool digit)
    {
        switch (id)
        {
            case "OPTION 1": channel = 0; return;
            case "OPTION 2": channel = 1; return;
            case "OPTION 3": channel = 2; return;
            case "ENTER": channel = (channel + 1) % 3; return;
            case "LEFT": rgb[channel] = Mathf.Max(rgb[channel] - 1, 0); return;
            case "RIGHT": rgb[channel] = Mathf.Min(rgb[channel] + 1, 9); return;
        }
        if (digit) rgb[channel] = id[0] - '0';
    }

    // The colour code kept on this device (-1: none yet).
    public static int SavedCode
    {
        get { return PlayerPrefs.GetInt("GillaColour", -1); }
    }

    // Your colour code: hundreds red, tens green, ones blue (0-9 each).
    public static int Code
    {
        get { return rgb[0] * 100 + rgb[1] * 10 + rgb[2]; }
    }

    public static int Channel
    {
        get { return channel; }
    }

    public static int Page
    {
        get { return page; }
    }

    public static string Typed
    {
        get { return typed; }
    }

    // Takes a colour code from elsewhere (the cloud's saved profile): kept, and every computer repaints.
    public static void Adopt(int code)
    {
        if ((uint)code > 999u) return;
        rgb[0] = code / 100 % 10;
        rgb[1] = code / 10 % 10;
        rgb[2] = code % 10;
        loaded = true;
        PlayerPrefs.SetInt("GillaColour", code);
        PlayerPrefs.Save();
        foreach (GillaComputer c in FindObjectsByType<GillaComputer>(FindObjectsSortMode.None))
        {
            c.Paint();
        }
        Changed?.Invoke();
    }

    private void Paint()
    {
        if (targets == null) return;
        foreach (ApeColor target in targets)
        {
            if (target == null) continue;
            if (disguise >= 0) target.SetColorCode(disguise / 100 % 10, disguise / 10 % 10, disguise % 10);
            else target.SetColorCode(rgb[0], rgb[1], rgb[2]);
        }
    }
}
