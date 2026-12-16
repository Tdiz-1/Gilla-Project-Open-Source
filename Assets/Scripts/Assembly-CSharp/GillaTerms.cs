// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaTerms: the terms of service, on the loading screen the first time the game starts (and once
// more whenever Version is raised). GillaLoading brings the board up (Show) and waits till it's
// Done. You read them by pointing at the board and dragging (trigger held), by pushing a stick, or
// on the desktop with the mouse (drag or wheel) or the arrow keys; once you've reached the end, I
// AGREE and QUIT can be picked (point and pull the trigger, or A / X, or Enter). Only I AGREE records
// acceptance, kept on the headset as the version accepted; QUIT closes the game.
// The text is Gilla_Terms.txt: "# " a heading, "- " a point, an empty line a gap; "//" lines aren't
// shown.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class GillaTerms : MonoBehaviour
{
    [Tooltip("The board they're drawn on: a quad on Gilla/Dither under the loading screen's panel, off till they come up.")]
    public Renderer board;
    [Tooltip("Assets/Gilla/Gilla_Terms.txt: the terms. \"# \" a heading, \"- \" a point, an empty line a gap; // lines aren't shown.")]
    public TextAsset terms;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset titleFont;
    [Tooltip("Assets/Gilla/Fonts: the title's (PixelOperatorHB8), and everything else's (GillaLCD).")]
    public TextAsset textFont;
    [Tooltip("The space the controllers are tracked in: the loading scene's Rig (the head's parent). The head's parent if none.")]
    public Transform rig;
    [Tooltip("The pointers' lines: an unlit material (Assets/Gilla/Materials/Gilla_TermsPointer.mat). URP's Unlit made at run time if none.")]
    public Material pointerMaterial;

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

    // Raise it when a change to the terms needs everyone to agree again.
    public const int Version = 1;
    public const string AcceptedKey = "GillaTermsAccepted";
    private const string Title = "TERMS OF SERVICE";
    private const string ReadOn = "POINT AND DRAG OR PUSH A STICK DOWN TO READ ON";
    private const string AcceptedWords = "ACCEPTED";
    private const string Closing = "CLOSING GILLA";
    private const string AgreeWords = "I AGREE";
    private const string QuitWords = "QUIT";
    private const string Choose = "I AGREE / QUIT";

    private const int W = 256;
    private const int H = 213;
    private const int Margin = 8;
    private const int TopH = 22;      // the title strip
    private const int FootH = 40;     // the prompt and the buttons
    private const int BarW = 6;       // the scroll bar, right
    private const int LineH = 10;
    private const int GapH = 6;
    private const float RevealSeconds = 0.6f;
    private const float EndSeconds = 0.7f;
    private const float QuitSeconds = 1.2f;
    private const float StickSpeed = 260f;  // px a second at a full push
    private const float KeySpeed = 220f;

    // Tests: stand in for the stick, a button, a pointer and its trigger, and quitting.
    public static Func<Vector2> TestStick;
    public static Func<bool> TestButton;
    public static Func<Vector2?> TestAim;
    public static Func<bool> TestPress;
    public static Action TestQuit;

    private static readonly Color32[] Silver = { new Color32(236, 240, 244, 255), new Color32(178, 186, 196, 255) };
    private static readonly Color32[] Words = { new Color32(214, 214, 214, 255), new Color32(200, 200, 200, 255) };
    private static readonly Color32[] Orange = { new Color32(255, 196, 70, 255), new Color32(255, 140, 30, 255) };
    private static readonly Color32[] Help = { new Color32(160, 200, 255, 255), new Color32(120, 160, 230, 255) };
    private static readonly Color32[] Lime = { new Color32(170, 255, 140, 255), new Color32(90, 220, 90, 255) };
    private static readonly Color32[] Dim = { new Color32(130, 130, 130, 255), new Color32(110, 110, 110, 255) };
    private static readonly Color32[] Ink = { new Color32(12, 12, 12, 255), new Color32(12, 12, 12, 255) };
    private static readonly Color32 Shadow = new Color32(0, 0, 0, 200);
    private static readonly Color32 Frame = new Color32(90, 90, 90, 255);
    private static readonly Color32 Track = new Color32(36, 36, 36, 255);
    private static readonly Color32 Thumb = new Color32(200, 200, 200, 255);
    private static readonly Color32 Black = new Color32(6, 6, 6, 235);
    private static readonly Color32 ArrowFill = new Color32(150, 150, 150, 255);
    private static readonly Color32 ArrowHeld = new Color32(255, 196, 70, 255);
    private static readonly Color32 ArrowEdge = new Color32(60, 60, 60, 255);
    private static readonly Color RayColour = new Color(1f, 1f, 1f, 0.55f);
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
    private bool held;
    private string prompt = ReadOn;
    private string drawn;
    private Texture2D tex;
    private Color32[] px;
    private Color32[] basePx;
    private Color32[] bodyPx;
    private ScreenFont title;
    private ScreenFont text;
    private Material mat;
    private Material madePointer;
    private bool quitHere;
    private readonly List<UnityEngine.XR.InputDevice> devices = new List<UnityEngine.XR.InputDevice>();
    private static readonly InputFeatureUsage<Vector3> PointerPosition = new InputFeatureUsage<Vector3>("PointerPosition");
    private static readonly InputFeatureUsage<Quaternion> PointerRotation = new InputFeatureUsage<Quaternion>("PointerRotation");

    public static bool Accepted
    {
        get { return PlayerPrefs.GetInt(AcceptedKey, 0) >= Version; }
    }

    public bool Showing
    {
        get { return shownAt >= 0f && !Done; }
    }

    public bool AtEnd
    {
        get { return atEnd; }
    }

    public bool AcceptedHere
    {
        get { return acceptedAt >= 0f; }
    }

    // Nothing more for the loading screen to wait for: accepted (here, its board gone, or before).
    public bool Done
    {
        get
        {
            if (!Accepted)
            {
                return false;
            }
            if (shownAt < 0f)
            {
                return true;
            }
            return acceptedAt >= 0f && Time.time >= endAt;
        }
    }

    public float Scroll
    {
        get { return scroll; }
    }

    public int MaxScroll
    {
        get { return maxScroll; }
    }

    public int Lines
    {
        get { return rows.Count; }
    }

    public string Prompt
    {
        get { return prompt; }
    }

    public Texture2D Picture
    {
        get { return tex; }
    }

    public bool Dragging
    {
        get { return hands[0].dragging || hands[1].dragging; }
    }

    public bool Flicking
    {
        get { return Mathf.Abs(fling) > 5f; }
    }

    public int Choice
    {
        get { return choice; }
    }

    public bool Quitting
    {
        get { return quitAt >= 0f; }
    }

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    public bool Aimed(int hand)
    {
        return hand >= 0 && hand < 2 && hands[hand].aimed;
    }

    public Vector2 AimedAt(int hand)
    {
        return hand >= 0 && hand < 2 ? hands[hand].at : Vector2.zero;
    }

    public LineRenderer Ray(int hand)
    {
        return hand >= 0 && hand < 2 ? hands[hand].line : null;
    }

    public RectInt Button(int i)
    {
        return i >= 0 && i < 2 ? buttons[i] : default(RectInt);
    }

    private void Awake()
    {
        if (board != null && shownAt < 0f)
        {
            board.enabled = false;
        }
    }

    // Brings the board up (after this many seconds) and starts reading from the top.
    public void Show(float after)
    {
        if (board == null)
        {
            return;
        }
        // The board's object (Terms, under the loading screen's panel) is switched off in the scene: without this the
        // pointers came up with no board to accept, and a first launch never got past the loading screen.
        if (!board.gameObject.activeSelf)
        {
            board.enabled = false;   // Update brings it up when it's time
            board.gameObject.SetActive(true);
        }
        Lay();
        shownAt = Time.time + Mathf.Max(after, 0f);
        acceptedAt = -1f;
        quitAt = -1f;
        endAt = -1f;
        scroll = 0f;
        fling = 0f;
        atEnd = maxScroll <= 0;
        choice = 0;
        drawn = null;
        Compose();
    }

    private void Update()
    {
        if (shownAt < 0f || board == null)
        {
            return;
        }
        float now = Time.time;
        if (now < shownAt)
        {
            board.enabled = false;
            return;
        }
        if (Done)
        {
            board.enabled = false;
            Rays(false);
            return;
        }
        board.enabled = true;
        if (quitAt >= 0f)
        {
            if (now >= quitAt && !quitHere)
            {
                quitHere = true;
                if (TestQuit != null)
                {
                    TestQuit();
                }
                else
                {
                    Application.Quit();
                }
            }
        }
        else if (acceptedAt < 0f && now - shownAt >= RevealSeconds * 0.5f)
        {
            Steer(now);
            Point(now, Time.deltaTime);
        }
        else
        {
            Rays(false);
        }
        Look(now - shownAt, acceptedAt >= 0f ? now - acceptedAt : -1f);
        Compose();
    }

    // The sticks, the keys, the mouse wheel: scrolling, and picking at the end.
    private void Steer(float now)
    {
        float dt = Time.deltaTime;
        Vector2 stick = Vector2.zero;
        if (TestStick != null)
        {
            stick = TestStick();
        }
        else
        {
            for (int h = 0; h < 2; h++)
            {
                UnityEngine.XR.InputDevice d = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
                if (d.isValid && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 s))
                {
                    stick = Stronger(stick, s);
                }
            }
        }
        Keyboard kb = Keyboard.current;
        float keys = 0f;
        bool left = false;
        bool rightKey = false;
        bool enter = false;
        if (kb != null)
        {
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed || kb.pageDownKey.isPressed)
            {
                keys -= kb.pageDownKey.isPressed ? 3f : 1f;
            }
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed || kb.pageUpKey.isPressed)
            {
                keys += kb.pageUpKey.isPressed ? 3f : 1f;
            }
            if (kb.endKey.wasPressedThisFrame)
            {
                scroll = maxScroll;
            }
            if (kb.homeKey.wasPressedThisFrame)
            {
                scroll = 0f;
            }
            left = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
            rightKey = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
            enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
        }
        Mouse mouse = Mouse.current;
        if (mouse != null && !XRSettings.isDeviceActive)
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f)
            {
                scroll -= Mathf.Sign(wheel) * LineH * 3f;
                fling = 0f;
            }
        }
        if (Mathf.Abs(stick.y) > 0.2f)
        {
            scroll -= stick.y * StickSpeed * dt;
            fling = 0f;
        }
        if (Mathf.Abs(keys) > 0f)
        {
            scroll -= keys * KeySpeed * dt;
            fling = 0f;
        }
        if (heldWay != 0)
        {
            heldFor += dt;
            scroll += heldWay * KeySpeed * dt * (heldFor > 0.6f ? 2f : 1f);
        }
        scroll += fling * dt;
        fling = Mathf.MoveTowards(fling, 0f, Mathf.Max(600f, Mathf.Abs(fling) * 3f) * dt);
        scroll = Mathf.Clamp(scroll, 0f, Mathf.Max(maxScroll, 0));
        if (scroll >= maxScroll - 0.5f)
        {
            atEnd = true;
        }
        if (!atEnd)
        {
            prompt = ReadOn;
            return;
        }
        prompt = Choose;
        // Picking between the two at the end.
        bool side = Mathf.Abs(stick.x) > 0.6f;
        if (side && !sideHeld)
        {
            choice = stick.x > 0f ? 1 : 0;
        }
        sideHeld = side;
        if (left)
        {
            choice = 0;
        }
        if (rightKey)
        {
            choice = 1;
        }
        bool button = TestButton != null ? TestButton() : AnyButton(true, true);
        if (button && !held)
        {
            Press(choice, now);
        }
        held = button;
        if (enter)
        {
            Press(choice, now);
        }
    }

    private int ButtonAt(Vector2 at)
    {
        for (int i = 0; i < 2; i++)
        {
            RectInt r = buttons[i];
            if (at.x >= r.xMin && at.x < r.xMax && at.y >= r.yMin && at.y < r.yMax)
            {
                return i;
            }
        }
        return -1;
    }

    private void Press(int which, float now)
    {
        if (!atEnd || acceptedAt >= 0f || quitAt >= 0f)
        {
            return;
        }
        choice = which;
        if (which == 0)
        {
            Accept(now);
        }
        else
        {
            Quit(now);
        }
    }

    // Whether this hand's pointer's ray is on.
    private bool Points(int i)
    {
        return hands[i].tracked;
    }

    // The pointers: each hand's ray onto the board; drag to scroll, pull the trigger on a button.
    private void Point(float now, float dt)
    {
        Transform space = Space();
        bool mouseOn = !XRSettings.isDeviceActive && Mouse.current != null && Camera.main != null;
        for (int i = 0; i < 2; i++)
        {
            Hand hand = hands[i];
            Vector3 from;
            Vector3 dir;
            bool down;
            if (TestAim != null && i == 1)
            {
                Vector2? aim = TestAim();
                hand.tracked = aim.HasValue;
                down = TestPress != null && TestPress();
                if (aim.HasValue)
                {
                    hand.aimed = true;
                    hand.at = aim.Value;
                }
                else
                {
                    hand.aimed = false;
                }
                Act(hand, i, down, now, dt);
                continue;
            }
            if (i == 1 && mouseOn)
            {
                Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                from = ray.origin;
                dir = ray.direction;
                down = Mouse.current.leftButton.isPressed;
                hand.tracked = false;
            }
            else
            {
                hand.tracked = Aim(hand.right, space, out from, out dir);
                down = hand.tracked && PointerDown(hand.right);
                if (!hand.tracked)
                {
                    hand.aimed = false;
                    hand.dragging = false;
                    continue;
                }
            }
            hand.aimed = OnBoard(from, dir, out Vector2 at, out Vector3 point, out bool inside) && inside;
            if (hand.aimed)
            {
                hand.at = at;
            }
            if (hand.line != null || hand.tracked)
            {
                LineRenderer line = Ray(hand.right ? 1 : 0) ?? (hands[i].line = MakeRay(hand.right));
                if (line != null)
                {
                    line.enabled = hand.tracked;
                    line.SetPosition(0, from);
                    line.SetPosition(1, hand.aimed ? point : from + dir * 3f);
                }
            }
            Act(hand, i, down, now, dt);
        }
    }

    private void Act(Hand hand, int i, bool down, float now, float dt)
    {
        int over = hand.aimed ? ButtonAt(hand.at) : -1;
        hand.over = over;
        if (over >= 0 && atEnd)
        {
            choice = over;
        }
        bool pressed = down && !hand.down;
        bool released = !down && hand.down;
        hand.down = down;
        if (pressed && hand.aimed)
        {
            int arrow = ArrowAt(hand.at);
            if (over >= 0 && atEnd)
            {
                Press(over, now);
                return;
            }
            if (arrow != 0)
            {
                heldWay = arrow;
                heldFor = 0f;
                return;
            }
            hand.dragging = true;
            hand.grabY = hand.at.y;
            hand.lastY = hand.at.y;
            hand.grabScroll = scroll;
            hand.grabAt = now;
            hand.moved = 0f;
            hand.velocity = 0f;
            fling = 0f;
            tapped = false;
        }
        if (released)
        {
            heldWay = 0;
            if (hand.dragging)
            {
                hand.dragging = false;
                if (hand.moved < 3f && now - hand.grabAt < 0.35f)
                {
                    tapped = true;
                    tapAt = hand.at;
                }
                else
                {
                    fling = hand.velocity;
                }
            }
        }
        if (hand.dragging && hand.aimed && down)
        {
            float y = hand.at.y;
            hand.moved = Mathf.Max(hand.moved, Mathf.Abs(y - hand.grabY));
            scroll = Mathf.Clamp(hand.grabScroll - (y - hand.grabY), 0f, Mathf.Max(maxScroll, 0));
            if (dt > 0f)
            {
                hand.velocity = Mathf.Lerp(hand.velocity, -(y - hand.lastY) / dt, 0.4f);
            }
            hand.lastY = y;
        }
        if (tapped)
        {
            tapped = false;
            int b = ButtonAt(tapAt);
            if (b >= 0)
            {
                Press(b, now);
            }
        }
    }

    // -1 the up arrow at the scroll bar's top, 1 the down one at its bottom, 0 neither.
    private int ArrowAt(Vector2 at)
    {
        int x0 = W - Margin - BarW;
        if (at.x < x0 - 3 || at.x > W - Margin + 3)
        {
            return 0;
        }
        if (at.y >= TopH && at.y < TopH + 9)
        {
            return -1;
        }
        int bottom = H - FootH;
        if (at.y >= bottom - 9 && at.y < bottom)
        {
            return 1;
        }
        return 0;
    }

    private void Rays(bool on)
    {
        foreach (Hand h in hands)
        {
            if (h.line != null)
            {
                h.line.enabled = on && h.tracked;
            }
        }
    }

    private Transform Space()
    {
        if (rig != null)
        {
            return rig;
        }
        Camera cam = Camera.main;
        return cam != null ? cam.transform.parent : null;
    }

    // Where a hand's pointer is and which way it points, in the world.
    private static bool Aim(bool right, Transform space, out Vector3 from, out Vector3 dir)
    {
        from = Vector3.zero;
        dir = Vector3.forward;
        if (!PointerPose(right, out Vector3 pos, out Quaternion rot))
        {
            return false;
        }
        if (space != null)
        {
            from = space.TransformPoint(pos);
            dir = space.rotation * (rot * Vector3.forward);
        }
        else
        {
            from = pos;
            dir = rot * Vector3.forward;
        }
        return true;
    }

    private static bool PointerPose(bool right, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero;
        rot = Quaternion.identity;
        UnityEngine.XR.InputDevice d = InputDevices.GetDeviceAtXRNode(right ? XRNode.RightHand : XRNode.LeftHand);
        if (!d.isValid)
        {
            return false;
        }
        if (d.TryGetFeatureValue(PointerPosition, out pos) && d.TryGetFeatureValue(PointerRotation, out rot) && rot != new Quaternion(0f, 0f, 0f, 0f))
        {
            return true;
        }
        if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out pos) && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out rot))
        {
            // The grip's pose: the way a pointer points from it is tipped down a little.
            rot = rot * Quaternion.Euler(35f, 0f, 0f);
            return true;
        }
        return false;
    }

    private static bool PointerDown(bool right)
    {
        UnityEngine.XR.InputDevice d = InputDevices.GetDeviceAtXRNode(right ? XRNode.RightHand : XRNode.LeftHand);
        return d.isValid && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float t) && t > 0.55f;
    }

    // Where the ray meets the board: in its pixels (x right, y down), the world point, and whether
    // that's on it.
    private bool OnBoard(Vector3 from, Vector3 dir, out Vector2 at, out Vector3 point, out bool inside)
    {
        at = Vector2.zero;
        point = from;
        inside = false;
        if (board == null)
        {
            return false;
        }
        Transform t = board.transform;
        Plane plane = new Plane(t.forward, t.position);
        if (!plane.Raycast(new Ray(from, dir), out float enter) || enter <= 0f)
        {
            return false;
        }
        point = from + dir * enter;
        Vector3 local = t.InverseTransformPoint(point);
        float u = local.x + 0.5f;
        float v = 0.5f - local.y;
        at = new Vector2(u * W, v * H);
        inside = u >= 0f && u <= 1f && v >= 0f && v <= 1f;
        return true;
    }

    private LineRenderer MakeRay(bool right)
    {
        GameObject go = new GameObject(right ? "TermsPointerR" : "TermsPointerL");
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.widthMultiplier = 0.004f;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = PointerMaterial();
        line.startColor = RayColour;
        line.endColor = new Color(RayColour.r, RayColour.g, RayColour.b, RayColour.a * 0.3f);
        line.enabled = false;
        return line;
    }

    private Material PointerMaterial()
    {
        if (pointerMaterial != null)
        {
            return pointerMaterial;
        }
        if (madePointer == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null)
            {
                sh = Shader.Find("Sprites/Default");
            }
            if (sh != null)
            {
                madePointer = new Material(sh);
                madePointer.name = "TermsPointer (made)";
                if (madePointer.HasProperty(BaseColorId))
                {
                    madePointer.SetColor(BaseColorId, RayColour);
                }
            }
        }
        return madePointer;
    }

    private void Accept(float now)
    {
        acceptedAt = now;
        endAt = now + EndSeconds;
        prompt = AcceptedWords;
        PlayerPrefs.SetInt(AcceptedKey, Version);
        PlayerPrefs.Save();
        Rays(false);
        Debug.Log("[GillaTerms] the terms (version " + Version + ") were accepted");
    }

    private void Quit(float now)
    {
        quitAt = now + QuitSeconds;
        prompt = Closing;
        Rays(false);
        Debug.Log("[GillaTerms] QUIT picked: closing the game");
    }

    private static Vector2 Stronger(Vector2 a, Vector2 b)
    {
        return b.sqrMagnitude > a.sqrMagnitude ? b : a;
    }

    // A, B, X or Y on either hand (or just those of the pointing ones).
    private static bool AnyButton(bool pointsLeft, bool pointsRight)
    {
        bool any = false;
        if (pointsLeft)
        {
            any |= Pressed(InputDevices.GetDeviceAtXRNode(XRNode.LeftHand));
        }
        if (pointsRight)
        {
            any |= Pressed(InputDevices.GetDeviceAtXRNode(XRNode.RightHand));
        }
        return any;
    }

    private static bool Pressed(UnityEngine.XR.InputDevice d)
    {
        if (!d.isValid)
        {
            return false;
        }
        bool a = d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool p) && p;
        return a;
    }

    // The editor's look at it: shown this long, read this far (0 to 1), and whether it's at the end.
    public void Preview(float since, float fraction, bool end)
    {
        if (board == null)
        {
            return;
        }
        if (rows.Count == 0)
        {
            Lay();
        }
        shownAt = Time.time - Mathf.Max(since, 0f);
        scroll = Mathf.Clamp01(fraction) * Mathf.Max(maxScroll, 0);
        atEnd = end || maxScroll <= 0;
        prompt = atEnd ? Choose : ReadOn;
        drawn = null;
        board.enabled = true;
        Look(since, -1f);
        Compose();
    }

    // The board coming up (revealed from the middle, a glitch now and then), and going.
    private void Look(float since, float sinceAccepted)
    {
        Material m = Mat();
        if (m == null)
        {
            return;
        }
        float reveal = Mathf.Clamp01(since / RevealSeconds) * 1.5f;
        float gain = 1f;
        float glitch = 0f;
        float band = 0.5f;
        if (since < RevealSeconds)
        {
            glitch = (Hash(Mathf.Floor(since * 30f)) - 0.5f) * 12f;
            band = Hash(Mathf.Floor(since * 30f) + 7f);
        }
        else if (Hash(Mathf.Floor(Time.time * 6f)) > 0.97f)
        {
            glitch = (Hash(Time.time) - 0.5f) * 6f;
            band = Hash(Mathf.Floor(Time.time * 6f) + 3f);
        }
        if (sinceAccepted >= 0f)
        {
            float k = Mathf.Clamp01(sinceAccepted / EndSeconds);
            reveal = (1f - k) * 1.5f;
            gain = 1f - 0.4f * k;
        }
        if (quitAt >= 0f)
        {
            gain = Mathf.Clamp01((quitAt - Time.time) / QuitSeconds);
        }
        m.SetVector(CellsId, new Vector4(W, H, 0f, 0f));
        m.SetFloat(LodId, 0f);
        m.SetFloat(LevelsId, 6f);
        m.SetFloat(GainId, gain);
        m.SetFloat(RevealId, reveal);
        m.SetFloat(GlitchId, glitch);
        m.SetVector(BandId, new Vector4(band, 0.04f, 0f, 0f));
        m.SetColor(TintId, Color.white);
        if (tex != null)
        {
            m.SetTexture(MainTexId, tex);
        }
    }

    private static float Hash(float n)
    {
        float s = Mathf.Sin(n * 127.1f + 311.7f) * 43758.547f;
        return s - Mathf.Floor(s);
    }

    private Material Mat()
    {
        if (mat != null)
        {
            return mat;
        }
        if (board == null || board.sharedMaterial == null)
        {
            return null;
        }
        mat = new Material(board.sharedMaterial);
        mat.name = board.sharedMaterial.name + " (terms)";
        board.sharedMaterial = mat;
        return mat;
    }

    // The terms into rows, wrapped to the board, and drawn once into the tall body picture.
    private void Lay()
    {
        if (title == null && titleFont != null)
        {
            title = new ScreenFont(titleFont.text);
        }
        if (text == null && textFont != null)
        {
            text = new ScreenFont(textFont.text);
        }
        rows.Clear();
        int width = W - Margin * 2 - BarW - 4;
        int y = 4;
        string body = terms != null ? terms.text : "";
        string[] lines = body.Replace("\r", "").Split('\n');
        bool gap = false;
        foreach (string raw in lines)
        {
            string line = raw.TrimEnd();
            if (line.StartsWith("//"))
            {
                continue;
            }
            if (line.Trim().Length == 0)
            {
                if (!gap && rows.Count > 0)
                {
                    y += GapH;
                }
                gap = true;
                continue;
            }
            gap = false;
            if (line.StartsWith("# "))
            {
                string h = line.Substring(2).Trim().ToUpperInvariant();
                y += 2;
                foreach (string part in Wrap(h, width, true))
                {
                    rows.Add(new Row { y = y, x = 0, text = part, heading = true });
                    y += LineH + 1;
                }
                y += 2;
                continue;
            }
            if (line.StartsWith("- "))
            {
                bool first = true;
                foreach (string part in Wrap(line.Substring(2).Trim(), width - 10, false))
                {
                    rows.Add(new Row { y = y, x = 10, text = (first ? "\u0001" : "") + part, heading = false });
                    first = false;
                    y += LineH;
                }
                continue;
            }
            foreach (string part in Wrap(line.Trim(), width, false))
            {
                rows.Add(new Row { y = y, x = 0, text = part, heading = false });
                y += LineH;
            }
        }
        bodyH = y + 6;
        int view = H - TopH - FootH;
        maxScroll = Mathf.Max(0, bodyH - view);
        bodyPx = new Color32[W * Mathf.Max(bodyH, 1)];
        for (int i = 0; i < bodyPx.Length; i++)
        {
            bodyPx[i] = new Color32(0, 0, 0, 0);
        }
        foreach (Row r in rows)
        {
            string s = r.text;
            int x = Margin + r.x;
            if (s.Length > 0 && s[0] == '\u0001')
            {
                s = s.Substring(1);
                Put(bodyPx, bodyH, x - 7, r.y + 3, Orange[0]);
                Put(bodyPx, bodyH, x - 6, r.y + 3, Orange[0]);
                Put(bodyPx, bodyH, x - 7, r.y + 4, Orange[1]);
                Put(bodyPx, bodyH, x - 6, r.y + 4, Orange[1]);
            }
            ScreenFont font = r.heading && title != null ? title : text;
            ScreenFont.Style st = new ScreenFont.Style { scale = 1, colours = r.heading ? Orange : Words, shadow = Shadow };
            if (font != null)
            {
                font.Draw(bodyPx, W, bodyH, x, r.y, s, in st);
            }
            else
            {
                PixelFont.Draw(bodyPx, W, bodyH, x, r.y, s, st.colours[0], 1);
            }
        }
        if (tex == null)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "GillaTerms";
            tex.hideFlags = HideFlags.HideAndDontSave;
            px = new Color32[W * H];
            basePx = new Color32[W * H];
        }
        // The parts that don't move: the backing, the frame and the title.
        for (int i = 0; i < basePx.Length; i++)
        {
            basePx[i] = Black;
        }
        for (int x = 2; x < W - 2; x++)
        {
            Put(basePx, H, x, 2, Frame);
            Put(basePx, H, x, H - 3, Frame);
            Put(basePx, H, x, TopH - 2, Frame);
            Put(basePx, H, x, H - FootH, Frame);
        }
        for (int yy = 2; yy < H - 2; yy++)
        {
            Put(basePx, H, 2, yy, Frame);
            Put(basePx, H, W - 3, yy, Frame);
        }
        ScreenFont.Style ts = new ScreenFont.Style { scale = 1, colours = Silver, shadow = Shadow };
        if (title != null)
        {
            title.DrawCentred(basePx, W, H, W / 2, 7, Title, in ts);
        }
        else
        {
            PixelFont.Draw(basePx, W, H, W / 2 - PixelFont.Measure(Title) / 2, 7, Title, Silver[0], 1);
        }
        drawn = null;
    }

    // This frame's picture: the base, the body where it's scrolled to, the bar, the prompt, buttons.
    private void Compose()
    {
        if (tex == null || bodyPx == null)
        {
            return;
        }
        int s = Mathf.RoundToInt(scroll);
        int overA = hands[0].over;
        int overB = hands[1].over;
        string key = s + "|" + atEnd + "|" + choice + "|" + prompt + "|" + overA + overB + "|" + heldWay + "|" + (acceptedAt >= 0f) + (quitAt >= 0f) + "|" + (int)(Time.time * 2f) % 2;
        if (key == drawn)
        {
            return;
        }
        drawn = key;
        Array.Copy(basePx, px, px.Length);
        int view = H - TopH - FootH;
        for (int y = 0; y < view; y++)
        {
            int by = s + y;
            if (by < 0 || by >= bodyH)
            {
                continue;
            }
            int src = (bodyH - 1 - by) * W;
            int dst = (H - 1 - (TopH + y)) * W;
            for (int x = Margin; x < W - Margin - BarW - 2; x++)
            {
                Color32 c = bodyPx[src + x];
                if (c.a != 0)
                {
                    px[dst + x] = c;
                }
            }
        }
        // The scroll bar and its arrows.
        int bx = W - Margin - BarW;
        int top = TopH + 10;
        int bottom = H - FootH - 10;
        for (int y = top; y < bottom; y++)
        {
            for (int x = bx; x < bx + BarW; x++)
            {
                Put(px, H, x, y, Track);
            }
        }
        int trackH = bottom - top;
        int thumbH = maxScroll > 0 ? Mathf.Max(8, trackH * view / Mathf.Max(bodyH, 1)) : trackH;
        int thumbY = maxScroll > 0 ? top + Mathf.RoundToInt((trackH - thumbH) * scroll / maxScroll) : top;
        for (int y = thumbY; y < thumbY + thumbH; y++)
        {
            for (int x = bx + 1; x < bx + BarW - 1; x++)
            {
                Put(px, H, x, y, Thumb);
            }
        }
        DrawArrow(bx, TopH + 1, true, heldWay < 0);
        DrawArrow(bx, H - FootH - 9, false, heldWay > 0);
        // The prompt, and the buttons once they're to be had.
        bool blink = (int)(Time.time * 2f) % 2 == 0;
        Color32[] promptLook = acceptedAt >= 0f ? Lime : (quitAt >= 0f ? Orange : (atEnd ? Silver : (blink ? Help : Dim)));
        int py = H - FootH + 5;
        Line(text, W / 2, py, prompt, promptLook, true);
        int bw = 76;
        int bh = 15;
        int gapX = 16;
        int x0 = (W - (bw * 2 + gapX)) / 2;
        buttons[0] = new RectInt(x0, H - FootH + 17, bw, bh);
        buttons[1] = new RectInt(x0 + bw + gapX, H - FootH + 17, bw, bh);
        DrawButton(0, atEnd && choice == 0);
        DrawButton(1, atEnd && choice == 1);
        tex.SetPixels32(px);
        tex.Apply(false);
        Material m = Mat();
        if (m != null)
        {
            m.SetTexture(MainTexId, tex);
        }
    }

    private void DrawArrow(int x, int y, bool up, bool lit)
    {
        Color32 fill = lit ? ArrowHeld : ArrowFill;
        for (int r = 0; r < 4; r++)
        {
            int row = up ? y + 2 + r : y + 5 - r;
            int half = r;
            for (int c = -half; c <= half; c++)
            {
                Put(px, H, x + BarW / 2 + c - (BarW % 2 == 0 ? 1 : 0), row, c == -half || c == half ? ArrowEdge : fill);
            }
        }
    }

    private void DrawButton(int i, bool picked)
    {
        RectInt r = buttons[i];
        bool live = atEnd && acceptedAt < 0f && quitAt < 0f;
        bool hot = hands[0].over == i || hands[1].over == i;
        Color32 edge = !live ? G(60) : (picked ? (i == 0 ? Lime[1] : Orange[1]) : G(120));
        Color32 back = !live ? G(16) : (picked ? G(hot ? (byte)70 : (byte)48) : G(hot ? (byte)40 : (byte)24));
        for (int y = r.yMin; y < r.yMax; y++)
        {
            for (int x = r.xMin; x < r.xMax; x++)
            {
                bool rim = y == r.yMin || y == r.yMax - 1 || x == r.xMin || x == r.xMax - 1;
                Put(px, H, x, y, rim ? edge : back);
            }
        }
        string label = i == 0 ? AgreeWords : QuitWords;
        Color32[] look = !live ? Dim : (i == 0 ? (picked ? Lime : Silver) : (picked ? Orange : Silver));
        Line(text, r.xMin + r.width / 2, r.yMin + 4, label, look, true);
    }

    private void Line(ScreenFont font, int x, int y, string s, Color32[] colours, bool centred)
    {
        if (string.IsNullOrEmpty(s))
        {
            return;
        }
        ScreenFont.Style st = new ScreenFont.Style { scale = 1, colours = colours, shadow = Shadow };
        if (font == null)
        {
            int w = PixelFont.Measure(s);
            PixelFont.Draw(px, W, H, centred ? x - w / 2 : x, y, s, colours[0], 1);
            return;
        }
        if (centred)
        {
            font.DrawCentred(px, W, H, x, y, s, in st);
        }
        else
        {
            font.Draw(px, W, H, x, y, s, in st);
        }
    }

    private static void Put(Color32[] buf, int h, int x, int y, Color32 c)
    {
        if (x < 0 || x >= W || y < 0 || y >= h)
        {
            return;
        }
        buf[(h - 1 - y) * W + x] = c;
    }

    private int Measure(string s)
    {
        return text != null ? text.Measure(s, 1) : PixelFont.Measure(s, 1);
    }

    private IEnumerable<string> Wrap(string body, int width, bool heading)
    {
        ScreenFont font = heading && title != null ? title : text;
        string[] words = body.Split(' ');
        string line = "";
        foreach (string word in words)
        {
            if (word.Length == 0)
            {
                continue;
            }
            string tryLine = line.Length == 0 ? word : line + " " + word;
            int w = font != null ? font.Measure(tryLine, 1) : PixelFont.Measure(tryLine, 1);
            if (w <= width || line.Length == 0)
            {
                line = tryLine;
                continue;
            }
            yield return line;
            line = word;
        }
        if (line.Length > 0)
        {
            yield return line;
        }
    }

    private void OnDestroy()
    {
        if (tex != null)
        {
            Destroy(tex);
        }
        if (mat != null)
        {
            Destroy(mat);
        }
        if (madePointer != null)
        {
            Destroy(madePointer);
        }
        foreach (Hand h in hands)
        {
            if (h.line != null)
            {
                Destroy(h.line.gameObject);
            }
        }
    }
}
