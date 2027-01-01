// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaTerms (rebuilt from the decompiled build): the terms of service on a 384 x 320 board under the
// loading screen. GillaLoading brings it up (Show) and waits till it's Done. You read by pointing a
// controller at the board and dragging, by pushing a stick, or with the keys / mouse wheel; once the
// bottom is reached I AGREE and QUIT can be picked. Only I AGREE records acceptance, on this headset
// (PlayerPrefs "GillaTermsAccepted" = 4); QUIT closes the game.
// OWNER: no sign-in (kept off on purpose) — accepting or quitting needs no Meta / PlayFab / entitlement
// check; the build has none here either.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using XRDevices = UnityEngine.XR.InputDevices;
using XRUsages = UnityEngine.XR.CommonUsages;

public class GillaTerms : MonoBehaviour
{
    private struct Row
    {
        public int y;
        public int x;
        public string text;
        public bool heading;
    }

    private class Hand
    {
        public bool right;
        public LineRenderer line;
        public bool tracked;
        public bool aimed;
        public bool down;
        public Vector2 at;
        public bool dragging;
        public float grabY;
        public float grabScroll;
        public float grabAt;
        public float moved;
        public float lastY;
        public float velocity;
        public int over = -1;
    }

    [Tooltip("The board they're drawn on: a quad on Gilla/Dither under the loading screen's panel, off till they come up.")]
    public Renderer board;
    [Tooltip("Assets/Gilla/Gilla_Terms.txt: the terms. \"# \" a heading, \"- \" a point, an empty line a gap; // lines aren't shown.")]
    public TextAsset terms;
    [Tooltip("Assets/Gilla/Fonts: the title's font.")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: everything else's font.")]
    public TextAsset textFont;
    [Tooltip("The space the controllers are tracked in (the head's parent if none).")]
    public Transform rig;
    [Tooltip("The pointers' lines: an unlit material. URP's Unlit made at run time if none.")]
    public Material pointerMaterial;

    public static Vector2? TestStick;
    public static bool? TestButton;
    public static readonly Pose?[] TestAim = new Pose?[2];
    public static readonly bool[] TestPress = new bool[2];
    public static Action TestQuit;

    private static readonly Color32[] Silver = { G(255), G(200), G(140) };
    private static readonly Color32[] Words = { G(204) };
    private static readonly Color32[] Orange = { C(255, 153, 51) };
    private static readonly Color32[] Help = { C(255, 204, 102) };
    private static readonly Color32[] Lime = { C(102, 255, 102) };
    private static readonly Color32[] Dim = { G(153) };
    private static readonly Color32[] Ink = { G(0) };
    private static readonly Color32 Shadow = G(51);
    private static readonly Color32 Frame = G(51);
    private static readonly Color32 Track = G(51);
    private static readonly Color32 Thumb = G(153);
    private static readonly Color32 Black = G(0);
    private static readonly Color32 ArrowFill = G(255);
    private static readonly Color32 ArrowHeld = C(102, 255, 102);
    private static readonly Color32 ArrowEdge = G(0);
    private static readonly Color RayColour = new Color(0.7f, 0.7f, 0.7f, 1f);
    private static readonly string[] Arrow =
    {
        "X      ",
        "XX     ",
        "XoX    ",
        "XooX   ",
        "XoooX  ",
        "XooooX ",
        "XoooooX",
        "XooXXXX",
        "XoX    ",
        "XX     ",
        "X      ",
    };
    private static readonly int CellsId = Shader.PropertyToID("_Cells");
    private static readonly int LodId = Shader.PropertyToID("_Lod");
    private static readonly int LevelsId = Shader.PropertyToID("_Levels");
    private static readonly int GainId = Shader.PropertyToID("_Gain");
    private static readonly int RevealId = Shader.PropertyToID("_Reveal");
    private static readonly int GlitchId = Shader.PropertyToID("_Glitch");
    private static readonly int BandId = Shader.PropertyToID("_GlitchBand");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<Row> rows = new List<Row>();
    private readonly Hand[] hands = { new Hand { right = false }, new Hand { right = true } };
    // RECOVERY: unsure — the build's constructor stores a vector FMOV the disassembler prints as 0;
    // FMOV can't encode 0, and every "not yet" test is `< 0`, so these start at -1.
    private float shownAt = -1f;
    private float acceptedAt = -1f;
    private float quitAt = -1f;
    private float endAt = -1f;
    private float scroll;
    private float heldFor;
    private int heldWay;
    private float fling;
    private bool tapped;
    private Vector2 tapAt;
    private int choice;
    private bool sideHeld;
    private readonly RectInt[] buttons = new RectInt[2];
    private int maxScroll;
    private int bodyH;
    private bool atEnd;
    private bool held = true;
    private string prompt = "POINT AND DRAG OR PUSH A STICK DOWN TO READ ON";
    private string drawn;
    private Texture2D tex;
    private Color32[] px;
    private Color32[] basePx;
    private Color32[] bodyPx;
    private ScreenFont title;
    private ScreenFont text;
    private Material mat;
    private Material madePointer;

    private static readonly List<XRDevice> devices = new List<XRDevice>();
    private static readonly InputFeatureUsage<bool>[] Usages =
    {
        XRUsages.primaryButton,
        XRUsages.secondaryButton,
        XRUsages.triggerButton,
        XRUsages.gripButton,
        XRUsages.primary2DAxisClick,
        XRUsages.menuButton,
    };
    private static readonly string[] Named =
    {
        "primaryButton", "secondaryButton", "triggerPressed", "triggerButton", "gripPressed",
        "gripButton", "thumbstickClicked", "primary2DAxisClick", "menu", "menuButton",
    };
    private static readonly string[] PointerNamed = { "triggerPressed", "triggerButton", "gripPressed", "gripButton" };

    public static bool Accepted
    {
        get { return PlayerPrefs.GetInt("GillaTermsAccepted", 0) > 3; }
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    public bool Showing => shownAt >= 0f;
    public bool AtEnd => atEnd;
    public bool AcceptedHere => acceptedAt >= 0f;
    public bool Done => acceptedAt >= 0f && Time.unscaledTime - acceptedAt >= 0.9f;
    public float Scroll => scroll;
    public int MaxScroll => maxScroll;
    public int Lines => rows.Count;
    public string Prompt => prompt;
    public Texture2D Picture => tex;

    public bool Aimed(int hand)
    {
        return hands[hand].aimed;
    }

    public Vector2 AimedAt(int hand)
    {
        return hands[hand].at;
    }

    public LineRenderer Ray(int hand)
    {
        return hands[hand].line;
    }

    public bool Dragging => hands[0].dragging || hands[1].dragging;
    public bool Flicking => fling != 0f;
    public int Choice => choice;

    public RectInt Button(int i)
    {
        return buttons[i];
    }

    public bool Quitting => quitAt >= 0f;

    public void Show(float after = 0f)
    {
        if (shownAt >= 0f) return;
        shownAt = Time.unscaledTime + (after < 0f ? 0f : after);
        Lay();
        Debug.Log(string.Format("[GillaTerms] the terms (version {0}) up: {1} lines, {2} px to scroll through", 4, rows.Count, maxScroll));
    }

    private void Update()
    {
        if (shownAt < 0f || board == null) return;
        float now = Time.unscaledTime;
        float since = now - shownAt;
        bool on = since >= 0f && (acceptedAt < 0f || Time.unscaledTime - acceptedAt < 0.9f);
        if (board.gameObject.activeSelf != on) board.gameObject.SetActive(on);
        if (!on)
        {
            Rays(false);
            return;
        }
        if (acceptedAt < 0f && since >= 0.35f && quitAt < 0f) Steer(now);
        else Rays(false);
        Look(since, acceptedAt < 0f ? -1f : now - acceptedAt);
    }

    private void Steer(float now)
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        Point(now, dt);
        bool dragging = Dragging;
        Vector2 l = Vector2.zero;
        Vector2 r = Vector2.zero;
        if (!TestStick.HasValue)
        {
            l = GillaSticks.Read(XRNode.LeftHand, 0.3f, false);
            r = GillaSticks.Read(XRNode.RightHand, 0.3f, false);
        }
        float y = TestStick.HasValue ? TestStick.Value.y : (Mathf.Abs(l.y) < Mathf.Abs(r.y) ? r.y : l.y);
        float x = TestStick.HasValue ? TestStick.Value.x : (Mathf.Abs(l.x) < Mathf.Abs(r.x) ? r.x : l.x);
        if (dragging)
        {
            x = 0f;
            y = 0f;
        }
        float way = -y;
        float jump = 0f;
        int pick = -1;
        if (!TestStick.HasValue)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) way = 1f;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) way = -1f;
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) pick = 0;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) pick = 1;
                jump = kb.pageDownKey.wasPressedThisFrame ? 223.2f : 0f;
                if (kb.pageUpKey.wasPressedThisFrame) jump += -223.2f;
                if (kb.endKey.wasPressedThisFrame) jump += maxScroll;
                if (kb.homeKey.wasPressedThisFrame) jump -= maxScroll;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                float notches = Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
                jump += notches * -3f * 10f;
            }
        }

        int dir;
        if (way > 0.001f) dir = 1;
        else if (way < -0.001f) dir = -1;
        else dir = 0;
        if (dir != 0)
        {
            heldFor = dir == heldWay ? heldFor + dt : 0f;
            heldWay = dir;
            fling = 0f;
        }
        else
        {
            heldFor = 0f;
            heldWay = 0;
            if (jump != 0f) fling = 0f;
        }
        float t = Mathf.Clamp01(heldFor / 3f);
        scroll = Mathf.Clamp(jump + (scroll + dt * (way * Mathf.Abs(way) * 210f * (1f + t * t * 7f))), 0f, maxScroll);
        if (!atEnd && scroll >= maxScroll - 0.5f)
        {
            endAt = now;
            atEnd = true;
            Debug.Log("[GillaTerms] read to the bottom");
        }

        float ax = Mathf.Abs(x);
        if (sideHeld && ax < 0.3f) sideHeld = false;
        if (!sideHeld && ax >= 0.6f && ax > Mathf.Abs(y))
        {
            sideHeld = true;
            pick = x > 0f ? 1 : 0;
        }
        if (atEnd && pick >= 0) choice = pick;

        bool button = AnyButton(Points(0), Points(1));
        if (atEnd && now - endAt >= 0.35f)
        {
            if (tapped)
            {
                int b = ButtonAt(tapAt);
                if (b >= 0) Press(b, now);
            }
            else if (button && !held)
            {
                Press(choice, now);
            }
        }
        held = button;
    }

    private int ButtonAt(Vector2 at)
    {
        Vector2Int p = new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].width >= 1 && buttons[i].Contains(p)) return i;
        }
        return -1;
    }

    private void Press(int which, float now)
    {
        if (which == 0) Accept(now);
        else Quit(now);
    }

    private bool Points(int i)
    {
        return hands[i].aimed || hands[i].dragging;
    }

    private void Point(float now, float dt)
    {
        tapped = false;
        Transform space = Space();
        float k = Mathf.Clamp01(1f - Mathf.Exp(-12f * dt));
        foreach (Hand h in hands)
        {
            bool wasDown = h.down;
            h.tracked = Aim(h.right, space, out Vector3 from, out Vector3 dir);
            bool down = h.tracked && PointerDown(h.right);
            h.down = down;
            h.aimed = false;
            Vector3 end = from + dir * 1.5f;
            if (h.tracked && OnBoard(from, dir, out Vector2 at, out Vector3 point, out bool inside))
            {
                h.at = at;
                h.aimed = inside;
                if (inside || h.dragging) end = point;
            }
            if (!wasDown && h.down && h.aimed)
            {
                h.dragging = true;
                h.moved = 0f;
                h.lastY = h.at.y;
                h.grabY = h.at.y;
                h.grabScroll = scroll;
                h.velocity = 0f;
                h.grabAt = now;
                fling = 0f;
            }
            if (h.dragging)
            {
                if (down)
                {
                    h.moved = Mathf.Max(h.moved, Mathf.Abs(h.at.y - h.grabY));
                    if (h.moved >= 6f) scroll = Mathf.Clamp(h.grabY - h.at.y + h.grabScroll, 0f, maxScroll);
                    float v = dt > 0f ? (h.lastY - h.at.y) / dt : 0f;
                    h.velocity += (v - h.velocity) * k;
                    h.lastY = h.at.y;
                }
                else
                {
                    h.dragging = false;
                    if (h.moved < 6f && now - h.grabAt <= 0.45f)
                    {
                        tapped = true;
                        tapAt = h.at;
                    }
                    else if (Mathf.Abs(h.velocity) >= 40f)
                    {
                        fling = h.velocity;
                    }
                }
            }
            int over = -1;
            if (atEnd && h.aimed)
            {
                over = ButtonAt(h.at);
                if (over >= 0 && over != h.over) choice = over;
            }
            h.over = over;
            if (h.line == null && h.tracked) h.line = MakeRay(h.right);
            if (h.line != null)
            {
                if (h.line.enabled != h.tracked) h.line.enabled = h.tracked;
                if (h.tracked)
                {
                    h.line.SetPosition(0, from);
                    h.line.SetPosition(1, end);
                }
            }
        }
        if (fling != 0f && !Dragging)
        {
            float f = fling;
            float s = Mathf.Clamp(scroll + f * dt, 0f, maxScroll);
            scroll = s;
            float next = Mathf.Exp(-3f * dt) * f;
            fling = s > 0f && Mathf.Abs(next) >= 20f && s < maxScroll ? next : 0f;
        }
    }

    private void Rays(bool on)
    {
        foreach (Hand h in hands)
        {
            if (!on)
            {
                h.aimed = false;
                h.dragging = false;
            }
            if (h.line != null && h.line.enabled != on) h.line.enabled = on;
        }
        if (!on) fling = 0f;
    }

    private Transform Space()
    {
        if (rig != null) return rig;
        GillaLoading loading = GetComponent<GillaLoading>();
        if (loading != null && loading.head != null)
        {
            rig = loading.head.parent;
        }
        else if (Camera.main != null)
        {
            rig = Camera.main.transform.parent;
        }
        return rig;
    }

    private static bool Aim(bool right, Transform space, out Vector3 from, out Vector3 dir)
    {
        Pose? test = TestAim[right ? 1 : 0];
        if (test.HasValue)
        {
            from = test.Value.position;
            dir = test.Value.rotation * Vector3.forward;
            return true;
        }
        from = Vector3.zero;
        dir = Vector3.forward;
        if (!PointerPose(right, out Vector3 pos, out Quaternion rot)) return false;
        from = space != null ? space.TransformPoint(pos) : pos;
        Quaternion spaceRot = space != null ? space.rotation : Quaternion.identity;
        dir = spaceRot * (rot * Vector3.forward);
        return true;
    }

    private static bool PointerPose(bool right, out Vector3 pos, out Quaternion rot)
    {
        XRController c = right ? XRController.rightHand : XRController.leftHand;
        if (c != null)
        {
            ButtonControl isTracked = c.TryGetChildControl<ButtonControl>("isTracked");
            Vector3Control p = c.TryGetChildControl<Vector3Control>("pointerPosition");
            QuaternionControl q = c.TryGetChildControl<QuaternionControl>("pointerRotation");
            if (p != null && q != null && (isTracked == null || isTracked.isPressed))
            {
                pos = p.ReadValue();
                rot = q.ReadValue();
                if (rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w > 0.5f) return true;
            }
        }
        XRDevice d = XRDevices.GetDeviceAtXRNode(right ? XRNode.RightHand : XRNode.LeftHand);
        if (d.isValid)
        {
            bool known = d.TryGetFeatureValue(XRUsages.isTracked, out bool tracked);
            if ((tracked || !known)
                && d.TryGetFeatureValue(XRUsages.devicePosition, out pos)
                && d.TryGetFeatureValue(XRUsages.deviceRotation, out rot)
                && rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w > 0.5f)
            {
                // the build turns the device pose by 60 degrees about x (1.0471976 rad)
                rot = rot * Quaternion.Euler(60f, 0f, 0f);
                return true;
            }
        }
        pos = Vector3.zero;
        rot = Quaternion.identity;
        return false;
    }

    private static bool PointerDown(bool right)
    {
        int i = right ? 1 : 0;
        if (TestAim[i].HasValue) return TestPress[i];
        XRDevice d = XRDevices.GetDeviceAtXRNode(right ? XRNode.RightHand : XRNode.LeftHand);
        if (d.isValid)
        {
            if (d.TryGetFeatureValue(XRUsages.triggerButton, out bool trigger) && trigger) return true;
            if (d.TryGetFeatureValue(XRUsages.gripButton, out bool grip) && grip) return true;
        }
        XRController c = right ? XRController.rightHand : XRController.leftHand;
        if (c == null) return false;
        foreach (string name in PointerNamed)
        {
            ButtonControl b = c.TryGetChildControl<ButtonControl>(name);
            if (b != null && b.isPressed) return true;
        }
        return false;
    }

    private bool OnBoard(Vector3 from, Vector3 dir, out Vector2 at, out Vector3 point, out bool inside)
    {
        at = Vector2.zero;
        point = Vector3.zero;
        inside = false;
        Transform t = board.transform;
        Vector3 d = dir.normalized;
        Vector3 n = t.forward.normalized;
        Vector3 p = t.position;
        float denom = Vector3.Dot(d, n);
        if (Mathf.Approximately(denom, 0f)) return false;
        float dist = (Vector3.Dot(p, n) - Vector3.Dot(from, n)) / denom;
        if (dist <= 0f) return false;
        point = from + d * dist;
        Vector3 local = t.InverseTransformPoint(point);
        at = new Vector2((local.x + 0.5f) * 384f, (0.5f - local.y) * 320f);
        inside = at.x >= 0f && at.x < 384f && at.y >= 0f && at.y < 320f;
        return true;
    }

    private LineRenderer MakeRay(bool right)
    {
        GameObject go = new GameObject(right ? "PointerRight" : "PointerLeft");
        go.layer = board.gameObject.layer;
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = 0.003f;
        line.endWidth = 0.0018f;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        line.sharedMaterial = PointerMaterial();
        line.enabled = false;
        return line;
    }

    private Material PointerMaterial()
    {
        if (pointerMaterial != null) return pointerMaterial;
        if (madePointer == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                madePointer = new Material(shader);
                madePointer.name = "GillaTermsPointer";
                madePointer.SetColor(BaseColorId, RayColour);
            }
        }
        return madePointer;
    }

    // OWNER: no sign-in (kept off on purpose) — acceptance is kept on the headset only; nothing here
    // asks for an account, entitlement or login before the lobby comes in.
    private void Accept(float now)
    {
        acceptedAt = now;
        PlayerPrefs.SetInt("GillaTermsAccepted", 4);
        PlayerPrefs.Save();
        Rays(false);
        Debug.Log(string.Format("[GillaTerms] accepted (version {0}), kept on this headset: the lobby comes in", 4));
    }

    private void Quit(float now)
    {
        Debug.Log("[GillaTerms] QUIT pressed: not accepted, nothing kept, the game closes");
        if (TestQuit != null)
        {
            TestQuit();
            return;
        }
        quitAt = now;
        Rays(false);
        Application.Quit();
    }

    private static Vector2 Stronger(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.y) < Mathf.Abs(b.y) ? b : a;
    }

    private static bool AnyButton(bool pointsLeft, bool pointsRight)
    {
        if (TestButton.HasValue) return TestButton.Value;
        devices.Clear();
        XRDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devices);
        foreach (XRDevice d in devices)
        {
            if (!d.isValid) continue;
            InputDeviceCharacteristics ch = d.characteristics;
            bool points = (pointsLeft && (ch & InputDeviceCharacteristics.Left) != 0)
                || (pointsRight && (ch & InputDeviceCharacteristics.Right) != 0);
            foreach (InputFeatureUsage<bool> usage in Usages)
            {
                if (points && (usage == XRUsages.triggerButton || usage == XRUsages.gripButton)) continue;
                if (d.TryGetFeatureValue(usage, out bool on) && on) return true;
            }
        }
        if (Pressed(XRController.leftHand, pointsLeft)) return true;
        if (Pressed(XRController.rightHand, pointsRight)) return true;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.anyKey.isPressed)
        {
            foreach (KeyControl key in kb.allKeys)
            {
                if (key != null && key.isPressed && !Steers(key.keyCode)) return true;
            }
        }
        Mouse mouse = Mouse.current;
        if (mouse == null) return false;
        return mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed;
    }

    private static bool Pressed(XRController c, bool points)
    {
        if (c == null) return false;
        foreach (string name in Named)
        {
            if (points && Array.IndexOf(PointerNamed, name) >= 0) continue;
            ButtonControl b = c.TryGetChildControl<ButtonControl>(name);
            if (b != null && b.isPressed) return true;
        }
        return false;
    }

    // The keys that move the page or pick a button (so they don't count as "press").
    private static bool Steers(Key k)
    {
        switch (k)
        {
            case Key.A:
            case Key.D:
            case Key.S:
            case Key.W:
            case Key.LeftArrow:
            case Key.RightArrow:
            case Key.UpArrow:
            case Key.DownArrow:
            case Key.PageDown:
            case Key.PageUp:
            case Key.Home:
            case Key.End:
                return true;
            default:
                return false;
        }
    }

    public void Preview(float since, float fraction, bool end)
    {
        Lay();
        atEnd = end;
        choice = 0;
        // RECOVERY: unsure — stored as a vector FMOV the disassembler prints as 0; taken as -1 (not accepted, not quitting).
        acceptedAt = -1f;
        quitAt = -1f;
        scroll = Mathf.Clamp01(fraction) * maxScroll;
        Look(since, -1f);
    }

    private void Look(float since, float sinceAccepted)
    {
        Compose();
        Material m = Mat();
        if (m == null) return;
        float rise = Mathf.Clamp01(since / 0.7f);
        float eased = Mathf.Clamp01(1f - (1f - rise) * (1f - rise));
        float gain = eased * 0.7f + 0.3f;
        float reveal = Mathf.Min((since < 0f ? 0f : since) * 2.5f + 0.35f, 1.5f);
        float levels;
        float glitch = 0f;
        float band = 0.5f;
        float bandWidth = 0f;
        if (sinceAccepted >= 0f)
        {
            float t = Mathf.Clamp01(sinceAccepted / 0.9f);
            reveal = Mathf.Min(reveal, (1f - t * t) * 1.5f);
            gain *= 1f - t;
            levels = 3f;
        }
        else if (since >= 0.7f)
        {
            levels = 6f;
        }
        else
        {
            levels = 3f;
            float step = Mathf.Floor(since / 0.11f);
            if (Hash(step * 1.7f + 5f) < 0.35f)
            {
                glitch = (Hash(step + 13f) * 2f - 1f) * 0.05f * 384f;
                band = Hash(step + 29f);
                bandWidth = Hash(step + 37f) * 0.06f + 0.02f;
            }
        }
        if (m.GetTexture(MainTexId) != tex) m.SetTexture(MainTexId, tex);
        m.SetVector(CellsId, new Vector4(384f, 320f, 0f, 0f));
        m.SetFloat(LodId, 0f);
        m.SetFloat(LevelsId, levels);
        m.SetFloat(GainId, gain);
        m.SetFloat(RevealId, reveal);
        m.SetFloat(GlitchId, glitch);
        m.SetVector(BandId, new Vector4(band, bandWidth, 0f, 0f));
        m.SetColor(TintId, new Color(1f, 1f, 1f, 1f));
    }

    private static float Hash(float n)
    {
        float v = Mathf.Sin(n * 12.9898f) * 43758.55f;
        return Mathf.Clamp01(v - Mathf.Floor(v));
    }

    private Material Mat()
    {
        if (board == null) return null;
        if (!Application.isPlaying) return board.sharedMaterial;
        if (mat != null) return mat;
        mat = board.material;
        return mat;
    }

    // Lays the text out once: the body (384 wide, as tall as it needs) and the frame around it.
    private void Lay()
    {
        if (bodyPx != null) return;
        if (title == null) title = titleFont != null ? new ScreenFont(titleFont.text) : null;
        if (text == null) text = textFont != null ? new ScreenFont(textFont.text) : null;
        rows.Clear();
        string all = terms != null ? terms.text : "The terms are missing from this copy of Gilla. Reinstall the game.";
        string[] lines = all.Split('\n');
        int y = 6;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd(new[] { '\r', ' ', '\t' });
            if (line.StartsWith("//")) continue;
            if (line.Length == 0)
            {
                y += 5;
                continue;
            }
            if (line.StartsWith("# "))
            {
                int top = rows.Count < 1 ? y : y + 6;
                rows.Add(new Row { y = top, x = 10, text = line.Substring(2).Trim(), heading = true });
                y = top + 12;
                continue;
            }
            bool point = line.StartsWith("- ");
            string body;
            int indent;
            if (point)
            {
                body = line.Substring(2).Trim();
                indent = Measure("- ");
            }
            else
            {
                body = line.Trim();
                indent = 0;
            }
            bool first = true;
            foreach (string piece in Wrap(body, 358 - indent))
            {
                if (point && first) rows.Add(new Row { y = y, x = 10, text = "- " + piece, heading = false });
                else rows.Add(new Row { y = y, x = indent + 10, text = piece, heading = false });
                first = false;
                y += 10;
            }
        }
        maxScroll = Mathf.Max(0, y - 236);
        bodyH = y + 12;
        bodyPx = new Color32[bodyH * 384];
        for (int i = 0; i < bodyPx.Length; i++) bodyPx[i] = Black;
        if (text != null)
        {
            foreach (Row row in rows)
            {
                ScreenFont.Style s = default;
                s.scale = 1;
                if (row.heading)
                {
                    s.bold = true;
                    s.colours = Orange;
                }
                else
                {
                    s.colours = Words;
                }
                text.Draw(bodyPx, 384, bodyH, row.x, row.y, row.text, in s);
            }
        }

        basePx = new Color32[384 * 320];
        for (int i = 0; i < basePx.Length; i++) basePx[i] = Black;
        for (int x = 0; x < 384; x++)
        {
            Put(basePx, 320, x, 0, Frame);
            Put(basePx, 320, x, 319, Frame);
            Put(basePx, 320, x, 36, Frame);
            Put(basePx, 320, x, 291, Frame);
        }
        for (int yy = 0; yy < 320; yy++)
        {
            Put(basePx, 320, 0, yy, Frame);
            Put(basePx, 320, 383, yy, Frame);
        }
        if (title != null)
        {
            ScreenFont.Style s = default;
            s.scale = 2;
            s.slant = 0.25f;
            s.colours = Silver;
            s.shadow = Shadow;
            title.DrawCentred(basePx, 384, 320, 192, 5, "TERMS OF SERVICE", in s);
        }
        if (text != null)
        {
            ScreenFont.Style s = default;
            s.scale = 1;
            s.colours = Dim;
            text.DrawCentred(basePx, 384, 320, 192, 26, "GILLA  -  READ TO THE BOTTOM TO PLAY", in s);
        }
        int w = Mathf.Max(Measure("I AGREE"), Measure("QUIT"));
        int bw = w + 21;
        int left = 192 - (bw * 2 + 24) / 2;
        buttons[0] = new RectInt(left, 298, bw, 15);
        buttons[1] = new RectInt(left + bw + 24, 298, bw, 15);
        for (int yy = 41; yy < 287; yy++)
        {
            for (int x = 374; x < 377; x++) Put(basePx, 320, x, yy, Track);
        }
        if (tex == null)
        {
            tex = new Texture2D(384, 320, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            tex.name = "GillaTerms";
        }
        px = new Color32[384 * 320];
        drawn = null;
    }

    // Draws the board into the texture, if anything shown changed since last time.
    private void Compose()
    {
        if (px == null) Lay();
        int top = Mathf.Clamp(Mathf.FloorToInt(scroll), 0, maxScroll);
        int pct = maxScroll < 1 ? 100 : Mathf.RoundToInt(scroll * 100f / maxScroll);
        prompt = acceptedAt >= 0f ? "ACCEPTED"
            : quitAt >= 0f ? "CLOSING GILLA"
            : atEnd ? "I AGREE / QUIT"
            : "POINT AND DRAG OR PUSH A STICK DOWN TO READ ON";
        StringBuilder key = new StringBuilder();
        key.Append(top).Append('|').Append(prompt).Append('|').Append(pct).Append('|').Append(choice);
        foreach (Hand h in hands)
        {
            if (h.aimed && acceptedAt < 0f)
            {
                key.Append('|').Append(Mathf.FloorToInt(h.at.x)).Append(',').Append(Mathf.FloorToInt(h.at.y)).Append(h.down ? '+' : '-');
            }
        }
        string now = key.ToString();
        if (now == drawn) return;
        drawn = now;

        Array.Copy(basePx, px, px.Length);
        for (int r = 0; r < 248; r++)
        {
            if (top + r >= bodyH) break;
            Array.Copy(bodyPx, (bodyH - 1 - (top + r)) * 384 + 1, px, (319 - (40 + r)) * 384 + 1, 372);
        }
        int thumbY = 0;
        int thumbH = 246;
        if (maxScroll >= 1)
        {
            thumbH = Mathf.Max(246 * 248 / bodyH, 12);
            thumbY = Mathf.RoundToInt((float)top / maxScroll * (246 - thumbH));
        }
        for (int y = thumbY + 41; y < thumbY + 41 + thumbH; y++)
        {
            for (int x = 374; x < 377; x++) Put(px, 320, x, y, Thumb);
        }

        if (text != null)
        {
            if (prompt == "I AGREE / QUIT")
            {
                for (int i = 0; i < buttons.Length; i++) DrawButton(i, i == choice);
            }
            else
            {
                ScreenFont.Style s = default;
                s.scale = 1;
                s.bold = acceptedAt >= 0f;
                s.colours = acceptedAt >= 0f ? Lime : Help;
                text.DrawCentred(px, 384, 320, 192, 299, prompt, in s);
                if (prompt == "POINT AND DRAG OR PUSH A STICK DOWN TO READ ON")
                {
                    int w = text.Measure(pct.ToString() + "%", 1);
                    ScreenFont.Style d = default;
                    d.scale = 1;
                    d.colours = Dim;
                    text.Draw(px, 384, 320, 372 - w, 299, pct.ToString() + "%", in d);
                }
            }
        }

        foreach (Hand h in hands)
        {
            if (!h.aimed || acceptedAt >= 0f) continue;
            int ax = Mathf.FloorToInt(h.at.x);
            int ay = Mathf.FloorToInt(h.at.y);
            for (int r = 0; r < Arrow.Length; r++)
            {
                for (int c = 0; c < Arrow[r].Length; c++)
                {
                    char ch = Arrow[r][c];
                    if (ch == 'o') Put(px, 320, ax + c, ay + r, h.down ? ArrowHeld : ArrowFill);
                    else if (ch == 'X') Put(px, 320, ax + c, ay + r, ArrowEdge);
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false);
    }

    private void DrawButton(int i, bool picked)
    {
        RectInt r = buttons[i];
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++)
            {
                if (picked) Put(px, 320, x, y, Lime[0]);
                else if (y == r.yMin || y == r.yMax - 1 || x == r.xMin || x == r.xMax - 1) Put(px, 320, x, y, Thumb);
            }
        }
        ScreenFont.Style s = default;
        s.scale = 1;
        s.bold = picked;
        s.colours = picked ? Ink : Words;
        text.DrawCentred(px, 384, 320, r.x + r.width / 2, r.y + 4, i == 0 ? "I AGREE" : "QUIT", in s);
    }

    // y counts down from the top; the texture's rows run up from the bottom.
    private static void Put(Color32[] buf, int h, int x, int y, Color32 c)
    {
        if (y < 0 || y >= h || x < 0 || x > 383) return;
        buf[(h - 1 - y) * 384 + x] = c;
    }

    private int Measure(string s)
    {
        if (text != null) return text.Measure(s, 1);
        return s.Length * 4;
    }

    // Splits a paragraph into lines no wider than width (in the text font's pixels).
    private IEnumerable<string> Wrap(string body, int width)
    {
        StringBuilder line = new StringBuilder();
        foreach (string word in body.Split(' '))
        {
            if (word.Length == 0) continue;
            if (line.Length >= 1 && Measure(line.ToString() + " " + word) > width)
            {
                yield return line.ToString();
                line.Clear();
            }
            if (line.Length >= 1) line.Append(' ');
            line.Append(word);
        }
        if (line.Length >= 1) yield return line.ToString();
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            if (Application.isPlaying) Destroy(tex);
            else DestroyImmediate(tex);
        }
        if (mat != null) Destroy(mat);
        if (madePointer != null) Destroy(madePointer);
    }
}
