// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// Someone else's LIV camera, as you see it: a copy of the local camera's looks (every mesh of it but its
// keys), in their hand or where they left it, its screen saying GillaCAM, whose camera it is and whether
// it's recording, its tally lamp blinking while it records. One per player (Of / Drop), fed by their
// NetworkApe from what their camera tells the others (GillaLivCamera.ForOthers -> Set):
//   state & 3: 0 nothing to show, 1 / 2 in their left / right hand (at/turn in that hand's space),
//              3 left in the world (at/turn are world space);
//   state & 4: it's recording.
using System;
using System.Collections.Generic;
using UnityEngine;

public class GillaLivCameraRemote : MonoBehaviour
{
    private const int W = 320;
    private const int H = 200;

    // The build has this static readonly and false.
    public static readonly bool ShowOthers = false;

    private static readonly Dictionary<int, GillaLivCameraRemote> byPlayer = new Dictionary<int, GillaLivCameraRemote>();
    private static ScreenFont titleFont;
    private static ScreenFont textFont;
    private static TextAsset titleFrom;
    private static TextAsset textFrom;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int PreviewOn = Shader.PropertyToID("_PreviewOn");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color32[] Silver = new Color32[] { C(255, 255, 255), G(200), G(140) };
    private static readonly Color32[] Orange = new Color32[] { C(255, 190, 105), C(240, 120, 25) };
    private static readonly Color32[] Lime = new Color32[] { C(140, 255, 110), C(40, 215, 40) };
    private static readonly Color32[] Red = new Color32[] { C(255, 110, 95), C(225, 35, 25) };
    private static readonly Color32 Shadow = G(48);

    private int player = -1;
    private Func<bool, Transform> handOf;
    private readonly List<Renderer> looks = new List<Renderer>();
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
    private string pageSays;
    private MaterialPropertyBlock screenBlock;
    private MaterialPropertyBlock tallyBlock;

    private static Color32 C(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    private static Color32 G(byte v)
    {
        return new Color32(v, v, v, 255);
    }

    public static IReadOnlyCollection<GillaLivCameraRemote> All { get { return byPlayer.Values; } }
    public int Player { get { return player; } }
    public bool Shown { get { return shown; } }
    public byte State { get { return state; } }
    public Texture2D Page { get { return page; } }
    public string PageSays { get { return pageSays; } }

    // RECOVERY: unsure — the dump doesn't list attributes; a static reset like the other Fresh()es.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        byPlayer.Clear();
        textFont = null;
        titleFont = null;
        textFrom = null;
        titleFrom = null;
    }

    // That player's camera copy, made the first time (null while there's no camera of yours to copy).
    public static GillaLivCameraRemote Of(int player, Func<bool, Transform> handOf)
    {
        GillaLivCameraRemote r;
        if (byPlayer.TryGetValue(player, out r))
        {
            if (r != null)
            {
                r.handOf = handOf;
                return r;
            }
            byPlayer.Remove(player);
        }
        GillaLivCamera source = GillaLivCamera.Yours;
        if (source == null) return null;
        GameObject go = new GameObject(string.Format("LIV camera (player {0})", player));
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
        Application.onBeforeRender += Place;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Place;
    }

    private void OnDestroy()
    {
        GillaLivCameraRemote mine;
        if (player >= 0 && byPlayer.TryGetValue(player, out mine) && mine == this) byPlayer.Remove(player);
        if (page != null) Destroy(page);
    }

    // Its looks as the local camera's: every mesh renderer under it but its keys', each placed, turned and
    // sized as there, all hidden until it's shown.
    private void CopyLooks(GillaLivCamera source)
    {
        Transform src = source.transform;
        gameObject.layer = source.gameObject.layer;
        transform.localScale = src.lossyScale;
        MeshRenderer[] parts = source.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < parts.Length; i++)
        {
            MeshRenderer from = parts[i];
            if (from.GetComponentInParent<PressKey>(true) != null) continue;
            MeshFilter mf = from.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            GameObject part = new GameObject(from.name);
            part.layer = from.gameObject.layer;
            Transform t = part.transform;
            t.SetParent(transform, false);
            t.localPosition = src.InverseTransformPoint(from.transform.position);
            t.localRotation = Quaternion.Inverse(src.rotation) * from.transform.rotation;
            Vector3 ls = from.transform.lossyScale;
            Vector3 cs = src.lossyScale;
            t.localScale = new Vector3(ls.x / Nonzero(cs.x), ls.y / Nonzero(cs.y), ls.z / Nonzero(cs.z));
            MeshFilter f = part.AddComponent<MeshFilter>();
            f.sharedMesh = mf.sharedMesh;
            MeshRenderer r = part.AddComponent<MeshRenderer>();
            r.sharedMaterials = from.sharedMaterials;
            r.shadowCastingMode = from.shadowCastingMode;
            r.receiveShadows = from.receiveShadows;
            r.lightProbeUsage = from.lightProbeUsage;
            r.enabled = false;
            looks.Add(r);
            if (from == source.body)
            {
                body = r;
                screenSlot = source.screenSlot;
                tallySlot = source.tallySlot;
            }
        }
        if (source.titleFont != null && source.titleFont != titleFrom)
        {
            titleFrom = source.titleFont;
            titleFont = new ScreenFont(titleFrom.text);
        }
        if (source.textFont != null && source.textFont != textFrom)
        {
            textFrom = source.textFont;
            textFont = new ScreenFont(textFrom.text);
        }
    }

    private static float Nonzero(float f)
    {
        return Mathf.Abs(f) < 1e-6f ? 1f : f;
    }

    // What their camera said: its state, where it is, and whose it is. Nonsense (NaNs, a bad turn, or
    // farther than 1.5 m from the hand / 20 km away) hides it.
    public void Set(byte said, Vector3 where, Quaternion how, string name)
    {
        int place = said & 3;
        if (place == 0 || !Real(where) || !Real(how))
        {
            state = 0;
            Show(false);
            return;
        }
        float limit = place == 3 ? 4e8f : 2.25f;
        if (where.sqrMagnitude > limit)
        {
            state = 0;
            Show(false);
            return;
        }
        state = said;
        at = where;
        float length = Mathf.Sqrt(how.x * how.x + how.y * how.y + how.z * how.z + how.w * how.w);
        turn = length < Mathf.Epsilon ? Quaternion.identity : new Quaternion(how.x / length, how.y / length, how.z / length, how.w / length);
        whose = name ?? "";
        Show(true);
        Screen();
        Tally();
    }

    private void Show(bool on)
    {
        if (shown == on) return;
        shown = on;
        foreach (Renderer r in looks)
        {
            if (r != null) r.enabled = on;
        }
        if (on) Place();
    }

    // Where it is now: in the world, or in their hand (run before each render, so it keeps up with the hand).
    private void Place()
    {
        if (!shown) return;
        int place = state & 3;
        if (place == 3)
        {
            transform.SetPositionAndRotation(at, turn);
            return;
        }
        Transform hand = handOf != null ? handOf(place == 2) : null;
        if (hand == null) return;
        transform.SetPositionAndRotation(hand.position + hand.rotation * at, hand.rotation * turn);
    }

    private static bool Real(Vector3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    private static bool Real(Quaternion q)
    {
        if (!float.IsFinite(q.x) || !float.IsFinite(q.y) || !float.IsFinite(q.z) || !float.IsFinite(q.w)) return false;
        return q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f;
    }

    // Its screen: GillaCAM, whose camera it is, and REC / NOT RECORDING (their picture isn't sent).
    private void Screen()
    {
        if (body == null || screenSlot < 0) return;
        bool rec = (state & 4) != 0;
        string name = Clean(whose);
        string says = name + "|" + rec.ToString();
        if (says == pageSays && page != null) return;
        pageSays = says;
        if (page == null)
        {
            page = new Texture2D(W, H, TextureFormat.RGBA32, true);
            page.filterMode = FilterMode.Point;
            page.wrapMode = TextureWrapMode.Clamp;
            page.name = "GillaLivCameraRemote";
            px = new Color32[W * H];
        }
        GillaBoardLook.Clear(px, W, H);
        GillaBoardLook.Frame(px, W, H, 3);
        Line(titleFont, 52, "GillaCAM", new ScreenFont.Style { scale = 3, slant = 0.25f, colours = Silver, shadow = Shadow });
        Line(textFont, 98, name.Length > 0 ? name + "'S CAMERA" : "SOMEONE'S CAMERA", new ScreenFont.Style { scale = 1, bold = true, colours = Orange });
        Line(textFont, 120, rec ? "REC" : "NOT RECORDING", new ScreenFont.Style { scale = rec ? 2 : 1, bold = rec, colours = rec ? Red : Lime });
        page.SetPixels32(px);
        page.Apply(true);
        if (screenBlock == null) screenBlock = new MaterialPropertyBlock();
        screenBlock.SetTexture(BaseMap, page);
        screenBlock.SetFloat(PreviewOn, 0f);
        body.SetPropertyBlock(screenBlock, screenSlot);
    }

    // A name fit for its screen: trimmed, in capitals, at most 16 letters.
    private static string Clean(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        string s = name.Trim().ToUpperInvariant();
        return s.Length > 16 ? s.Substring(0, 16) : s;
    }

    private void Line(ScreenFont font, int y, string text, ScreenFont.Style style)
    {
        if (font != null)
        {
            font.DrawCentred(px, W, H, W / 2, y, text, style);
            return;
        }
        int scale = style.scale > 1 ? style.scale : 1;
        int w = PixelFont.Measure(text, scale);
        PixelFont.Draw(px, W, H, W / 2 - w / 2, y, text, style.colours[0], scale);
    }

    // The red lamp: while it records, lit three quarters of each second; otherwise dark.
    private void Tally()
    {
        if (body == null || tallySlot < 0) return;
        if (tallyBlock == null) tallyBlock = new MaterialPropertyBlock();
        bool dark = (state & 4) == 0 || Mathf.Repeat(Time.unscaledTime, 1f) >= 0.75f;
        tallyBlock.SetColor(BaseColor, dark ? new Color(0.3f, 0.03f, 0.02f, 1f) : new Color(3f, 0.18f, 0.12f, 1f));
        body.SetPropertyBlock(tallyBlock, tallySlot);
    }

    // For tests: whether it's on target, within mm and degrees (and by how much it's off).
    public bool On(Transform target, float mm, float degrees, out float offBy, out float turnedBy)
    {
        offBy = Vector3.Distance(transform.position, target.position) * 1000f;
        turnedBy = Quaternion.Angle(transform.rotation, target.rotation);
        return turnedBy <= degrees && offBy <= mm;
    }
}
