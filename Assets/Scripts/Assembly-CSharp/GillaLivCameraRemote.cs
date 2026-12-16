// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Someone else's LIV camera, as you see it: a copy of the camera's looks (the local camera's mesh
// and materials), in their hand or where they left it, its screen saying whose it is and whether
// it's filming, its tally lamp lit while it records. One per player (Of / Drop), fed by their
// NetworkApe from what their camera tells the others (GillaLivCamera.ForOthers -> Set):
//   state & Where: 0 nothing to show, 1 left in the world (at/turn are world space),
//                  2 / 3 in their left / right hand (at/turn are in that hand's space);
//   state & Recording, Live, Awake: what its screen and lamp show.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaLivCameraRemote : MonoBehaviour
{
    public const byte Where = 3;
    public const byte Free = 1;
    public const byte InLeft = 2;
    public const byte InRight = 3;
    public const byte Recording = 4;
    public const byte Live = 8;
    public const byte Awake = 16;
    private const int W = 320;
    private const int H = 200;

    // Whether others' cameras are shown at all (a setting).
    public static bool ShowOthers = true;

    private static readonly Dictionary<int, GillaLivCameraRemote> byPlayer = new Dictionary<int, GillaLivCameraRemote>();
    private static ScreenFont titleFont;
    private static ScreenFont textFont;
    private static TextAsset titleFrom;
    private static TextAsset textFrom;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int PreviewOn = Shader.PropertyToID("_PreviewOn");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly Color32[] Silver = new Color32[] { C(236, 238, 244), C(170, 174, 186) };
    private static readonly Color32[] Orange = new Color32[] { C(255, 214, 120), C(255, 140, 30) };
    private static readonly Color32[] Lime = new Color32[] { C(170, 255, 140), C(60, 215, 60) };
    private static readonly Color32[] Red = new Color32[] { C(255, 140, 120), C(235, 40, 30) };
    private static readonly Color32 Shadow = new Color32(0, 0, 0, 200);

    private int player;
    private Func<bool, Transform> handOf;
    private Renderer[] looks = new Renderer[0];
    private Renderer body;
    private int screenSlot = -1;
    private int tallySlot = -1;
    private byte state;
    private Vector3 at;
    private Quaternion turn = Quaternion.identity;
    private string whose = "";
    private bool shown;
    private Texture2D page;
    private Color32[] px;
    private string pageSays = "";
    private MaterialPropertyBlock screenBlock;
    private MaterialPropertyBlock tallyBlock;
    private Color tallyOff = new Color(0.3f, 0.03f, 0.02f, 1f);
    private Color tallyGlowOff = new Color(0.175f, 0.015f, 0.01f, 1f);
    private bool lampLit;
    private bool lampSet;

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    public static IReadOnlyDictionary<int, GillaLivCameraRemote> All { get { return byPlayer; } }
    public int Player { get { return player; } }
    public bool Shown { get { return shown; } }
    public byte State { get { return state; } }
    public Texture2D Page { get { return page; } }
    public string PageSays { get { return pageSays; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        byPlayer.Clear();
        titleFont = null;
        textFont = null;
        titleFrom = null;
        textFrom = null;
        ShowOthers = true;
    }

    // That player's camera copy, made the first time (null while there's no camera to copy).
    public static GillaLivCameraRemote Of(int player, Func<bool, Transform> handOf)
    {
        GillaLivCameraRemote r;
        if (byPlayer.TryGetValue(player, out r) && r != null)
        {
            if (handOf != null) r.handOf = handOf;
            return r;
        }
        byPlayer.Remove(player);
        GillaLivCamera source = GillaLivCamera.Yours;
        if (source == null) source = UnityEngine.Object.FindAnyObjectByType<GillaLivCamera>();
        if (source == null || source.body == null) return null;
        GameObject go = new GameObject("LivCamera of player " + player);
        r = go.AddComponent<GillaLivCameraRemote>();
        r.player = player;
        r.handOf = handOf;
        r.CopyLooks(source);
        byPlayer[player] = r;
        return r;
    }

    public static void Drop(int player)
    {
        GillaLivCameraRemote r;
        if (!byPlayer.TryGetValue(player, out r)) return;
        byPlayer.Remove(player);
        if (r != null) Destroy(r.gameObject);
    }

    private void OnEnable()
    {
        if (shown) Show(true);
    }

    private void OnDisable()
    {
        for (int i = 0; i < looks.Length; i++)
        {
            if (looks[i] != null) looks[i].enabled = false;
        }
    }

    private void OnDestroy()
    {
        GillaLivCameraRemote mine;
        if (byPlayer.TryGetValue(player, out mine) && mine == this) byPlayer.Remove(player);
        if (page != null) Destroy(page);
    }

    // Its body as the local camera's (mesh, materials, size), without its keys and colliders.
    private void CopyLooks(GillaLivCamera source)
    {
        Renderer from = source.body;
        MeshFilter mf = from.GetComponent<MeshFilter>();
        GameObject b = new GameObject("Body");
        b.transform.SetParent(transform, false);
        Transform cam = source.transform;
        b.transform.localPosition = cam.InverseTransformPoint(from.transform.position);
        b.transform.localRotation = Quaternion.Inverse(cam.rotation) * from.transform.rotation;
        Vector3 ls = from.transform.lossyScale;
        Vector3 cs = cam.lossyScale;
        b.transform.localScale = new Vector3(ls.x / Nonzero(cs.x), ls.y / Nonzero(cs.y), ls.z / Nonzero(cs.z));
        transform.localScale = cs;
        MeshFilter f = b.AddComponent<MeshFilter>();
        if (mf != null) f.sharedMesh = mf.sharedMesh;
        MeshRenderer r = b.AddComponent<MeshRenderer>();
        r.sharedMaterials = from.sharedMaterials;
        r.shadowCastingMode = from.shadowCastingMode;
        r.receiveShadows = from.receiveShadows;
        r.enabled = false;
        body = r;
        looks = new Renderer[] { r };
        screenSlot = source.screenSlot;
        tallySlot = source.tallySlot;
        Material[] mats = from.sharedMaterials;
        if (tallySlot >= 0 && tallySlot < mats.Length && mats[tallySlot] != null)
        {
            Material m = mats[tallySlot];
            if (m.HasProperty(BaseColor)) tallyOff = m.GetColor(BaseColor);
            if (m.HasProperty(EmissionColor)) tallyGlowOff = m.GetColor(EmissionColor);
        }
        if (titleFrom != source.titleFont)
        {
            titleFrom = source.titleFont;
            titleFont = titleFrom != null ? new ScreenFont(titleFrom.text) : null;
        }
        if (textFrom != source.textFont)
        {
            textFrom = source.textFont;
            textFont = textFrom != null ? new ScreenFont(textFrom.text) : null;
        }
        // The others' cameras aren't in your recording's way: LIV films them like anything else.
    }

    private static float Nonzero(float f)
    {
        return Mathf.Abs(f) < 1e-6f ? 1f : f;
    }

    // What their camera said: its state, where it is, and whose it is.
    public void Set(byte said, Vector3 where, Quaternion how, string name)
    {
        if (Real(where)) at = where;
        if (Real(how) && (how.x != 0f || how.y != 0f || how.z != 0f || how.w != 0f)) turn = Quaternion.Normalize(how);
        string clean = Clean(name);
        bool redraw = said != state || clean != whose || page == null;
        state = said;
        whose = clean;
        bool on = ShowOthers && (said & Where) != 0;
        if (on != shown) Show(on);
        if (!on) return;
        Place();
        if (redraw) Screen();
        Tally();
    }

    private void Show(bool on)
    {
        shown = on;
        for (int i = 0; i < looks.Length; i++)
        {
            if (looks[i] != null) looks[i].enabled = on && isActiveAndEnabled;
        }
        if (on)
        {
            Screen();
            lampSet = false;
            Tally();
        }
    }

    private void LateUpdate()
    {
        if (!shown) return;
        Place();
        Tally();
    }

    private void Place()
    {
        int where = state & Where;
        if (where == Free)
        {
            transform.SetPositionAndRotation(at, turn);
            return;
        }
        Transform hand = null;
        if (handOf != null)
        {
            try { hand = handOf(where == InRight); } catch (Exception) { hand = null; }
        }
        if (hand == null)
        {
            if (body != null) body.enabled = false;
            return;
        }
        if (body != null && !body.enabled) body.enabled = true;
        transform.SetPositionAndRotation(hand.TransformPoint(at), hand.rotation * turn);
    }

    private static bool Real(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z)
            && v.sqrMagnitude < 1e10f;
    }

    private static bool Real(Quaternion q)
    {
        return !float.IsNaN(q.x) && !float.IsNaN(q.y) && !float.IsNaN(q.z) && !float.IsNaN(q.w)
            && !float.IsInfinity(q.x) && !float.IsInfinity(q.y) && !float.IsInfinity(q.z) && !float.IsInfinity(q.w);
    }

    // Its screen: whose camera it is and what it's doing (no picture: theirs isn't sent).
    private void Screen()
    {
        if (body == null) return;
        if (page == null)
        {
            page = new Texture2D(W, H, TextureFormat.RGBA32, false);
            page.name = "LivCameraRemote";
            page.filterMode = FilterMode.Point;
            page.wrapMode = TextureWrapMode.Clamp;
            px = new Color32[W * H];
        }
        Color32 back = new Color32(6, 6, 8, 255);
        for (int i = 0; i < px.Length; i++) px[i] = back;
        bool rec = (state & Recording) != 0;
        bool live = (state & Live) != 0;
        bool awake = (state & Awake) != 0;
        string top = whose.Length > 0 ? whose + "'S" : "SOMEONE'S";
        string mid = "GillaCAM";
        string low = live ? "LIVE" : rec ? "REC" : awake ? "ON" : "STANDBY";
        Line(titleFont, 52, top, new ScreenFont.Style { scale = 2, colours = Silver, shadow = Shadow });
        Line(titleFont, 100, mid, new ScreenFont.Style { scale = 2, slant = 0.25f, colours = Silver, shadow = Shadow });
        Line(titleFont, 140, low, new ScreenFont.Style { scale = 2, colours = live ? Red : rec ? Red : awake ? Lime : Silver, shadow = Shadow });
        if (rec || live)
        {
            int cx = W / 2 - Measure(titleFont, low, 2) / 2 - 16;
            for (int y = -6; y <= 6; y++)
            {
                for (int x = -6; x <= 6; x++)
                {
                    if (x * x + y * y <= 36) Put(cx + x, 152 + y, Red[1]);
                }
            }
        }
        page.SetPixels32(px);
        page.Apply(false);
        pageSays = top + " " + mid + " " + low;
        if (screenBlock == null) screenBlock = new MaterialPropertyBlock();
        if (screenSlot >= 0 && screenSlot < body.sharedMaterials.Length)
        {
            body.GetPropertyBlock(screenBlock, screenSlot);
            screenBlock.SetTexture(BaseMap, page);
            screenBlock.SetFloat(PreviewOn, 0f);
            body.SetPropertyBlock(screenBlock, screenSlot);
        }
    }

    // A name fit for its screen: capitals, letters and digits, short.
    private static string Clean(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (char ch in name.ToUpperInvariant())
        {
            if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == ' ' || ch == '_' || ch == '-' || ch == '.')
            {
                sb.Append(ch);
                if (sb.Length >= 12) break;
            }
        }
        return sb.ToString().Trim();
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        return font != null ? font.Measure(s, scale) : PixelFont.Measure(s, scale);
    }

    private void Line(ScreenFont font, int y, string text, ScreenFont.Style style)
    {
        if (font != null)
        {
            font.DrawCentred(px, W, H, W / 2, y, text, style);
            return;
        }
        int scale = Mathf.Max(1, style.scale);
        PixelFont.Draw(px, W, H, W / 2 - PixelFont.Measure(text, scale) / 2, y, text, style.colours[style.colours.Length - 1], scale);
    }

    private void Put(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        px[(H - 1 - y) * W + x] = c;
    }

    // The red lamp: lit, blinking once a second, while it records.
    private void Tally()
    {
        if (body == null || tallySlot < 0 || tallySlot >= body.sharedMaterials.Length) return;
        bool rec = (state & (Recording | Live)) != 0;
        bool lit = rec && (Time.time % 1f) < 0.7f;
        if (lampSet && lit == lampLit) return;
        lampSet = true;
        lampLit = lit;
        if (tallyBlock == null) tallyBlock = new MaterialPropertyBlock();
        body.GetPropertyBlock(tallyBlock, tallySlot);
        tallyBlock.SetColor(BaseColor, lit ? new Color(1f, 0.12f, 0.08f, 1f) : tallyOff);
        tallyBlock.SetColor(EmissionColor, lit ? new Color(4f, 0.35f, 0.2f, 1f) : tallyGlowOff);
        body.SetPropertyBlock(tallyBlock, tallySlot);
    }

    // For tests: whether it's on target, within mm and degrees (and by how much it's off).
    public bool On(Transform target, float mm, float degrees, out Vector3 offBy, out float turnedBy)
    {
        offBy = Vector3.zero;
        turnedBy = 0f;
        if (target == null) return false;
        offBy = transform.position - target.position;
        turnedBy = Quaternion.Angle(transform.rotation, target.rotation);
        return offBy.magnitude * 1000f <= mm && turnedBy <= degrees;
    }
}
