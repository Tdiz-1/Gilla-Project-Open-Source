// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's fur-texture sharing (ApeColor.kept / madeWith / now / told, Forget, LateUpdate).
// A tinted fur texture is 1024x1024 with mips (about 5.6 MB): every ape the same colour (most keep the
// default green) now shares one, made once, and it goes when the last ape wearing it does. The texture
// is rebuilt at most once a frame, in LateUpdate, whatever set the colour (SetColor, or code writing
// furColor directly, as GillaDummy and NetworkApe do).
using System.Collections.Generic;
using UnityEngine;

public partial class ApeColor
{
    // The fur textures made so far, by tint texture and colour, with how many apes wear each.
    private static readonly Dictionary<long, (Texture2D tex, int users)> kept = new Dictionary<long, (Texture2D tex, int users)>();
    // The colour (key) this ape's texture was made with: -1 for none yet.
    private long madeWith = -1;
    // The pixels being made now: one buffer for every ape (not 4 MB of garbage each time a colour changes).
    private static Color32[] now;
    // Tint textures already reported as unreadable (said once, not every frame).
    private static readonly HashSet<int> told = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        kept.Clear();
        told.Clear();
        now = null;
        source = null;
        sourceTex = null;
    }

    private void LateUpdate()
    {
        if (mat == null || tintTexture == null) return;
        if (KeyOf(furColor) != madeWith || tex == null)
        {
            Make(furColor);
        }
    }

    private long KeyOf(Color c)
    {
        int r = Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f);
        int g = Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f);
        int b = Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f);
        long tint = tintTexture != null ? (uint)tintTexture.GetInstanceID() : 0u;
        return (tint << 24) | (long)((r << 16) | (g << 8) | b);
    }

    // Puts the fur texture for this colour on the material: an existing one if any ape wears it already.
    private void Make(Color c)
    {
        if (mat == null)
        {
            if (body == null) return;
            MakeMaterial();
        }
        if (tintTexture == null) return;
        long key = KeyOf(c);
        if (key == madeWith && tex != null)
        {
            if (mat.mainTexture != tex) mat.mainTexture = tex;
            return;
        }
        (Texture2D tex, int users) entry;
        if (kept.TryGetValue(key, out entry) && entry.tex != null)
        {
            Release();
            kept[key] = (entry.tex, entry.users + 1);
            tex = entry.tex;
            madeWith = key;
            mat.mainTexture = tex;
            return;
        }
        Texture2D made = Tinted(c);
        if (made == null) return;
        Release();
        kept[key] = (made, 1);
        tex = made;
        madeWith = key;
        mat.mainTexture = tex;
    }

    // A new texture: the tint texture's pixels, the masked part (alpha) tinted to this colour.
    private Texture2D Tinted(Color c)
    {
        if (source == null || sourceTex != tintTexture)
        {
            try
            {
                source = tintTexture.GetPixels32();
                sourceTex = tintTexture;
            }
            catch (UnityException e)
            {
                if (told.Add(tintTexture.GetInstanceID()))
                {
                    Debug.LogWarning("[ApeColor] the tint texture " + tintTexture.name + " can't be read (Read/Write off?), so fur keeps its colour: " + e.Message);
                }
                source = null;
                sourceTex = null;
                return null;
            }
        }
        int r = Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f);
        int g = Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f);
        int b = Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f);
        if (now == null || now.Length != source.Length)
        {
            now = new Color32[source.Length];
        }
        for (int i = 0; i < source.Length; i++)
        {
            Color32 s = source[i];
            int a = s.a;
            now[i] = new Color32(
                (byte)((a * (r - 255) + 65025) * s.r / 65025),
                (byte)((a * (g - 255) + 65025) * s.g / 65025),
                (byte)((a * (b - 255) + 65025) * s.b / 65025),
                255);
        }
        Texture2D t = new Texture2D(tintTexture.width, tintTexture.height, TextureFormat.RGBA32, true, false);
        t.name = "Gilla_Fur_" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
        t.filterMode = tintTexture.filterMode;
        t.wrapMode = tintTexture.wrapMode;
        t.SetPixels32(now);
        t.Apply(true);
        return t;
    }

    // This ape stops wearing its fur texture: the texture goes when nobody wears it any more.
    private void Release()
    {
        if (madeWith == -1) return;
        (Texture2D tex, int users) entry;
        if (kept.TryGetValue(madeWith, out entry))
        {
            if (entry.users <= 1)
            {
                kept.Remove(madeWith);
                if (entry.tex != null)
                {
                    if (Application.isPlaying) Destroy(entry.tex);
                    else DestroyImmediate(entry.tex);
                }
            }
            else
            {
                kept[madeWith] = (entry.tex, entry.users - 1);
            }
        }
        madeWith = -1;
    }
}
