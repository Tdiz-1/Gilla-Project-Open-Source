// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP), not the original source.
// The ape's fur colour. The fur texture (the tint texture with its masked part tinted) is painted off the
// main thread (GillaThreads), one ape at a time, with its mips made by hand. Meanwhile, where the GPU can
// copy textures, the ape wears the plain tint texture with the colour put on it by a property block
// (_FurColor, _FurMask). An ape the same colour as one already painted just copies that one's texture.
// Every few frames the renderers are checked for materials that were destroyed under them; those are
// put back (and said once).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

public partial class ApeColor : MonoBehaviour
{
    private sealed class Painting
    {
        public Texture2D on;
        public Color32 colour;
        public Task task;
    }

    public Renderer body;
    [Tooltip("The other body pieces (dismemberment parts): they share the same coloured material.")]
    public Renderer[] parts;
    public int materialIndex;
    public Texture2D tintTexture;
    public Color furColor = new Color(0.298f, 0.585f, 0.155f, 1f);
    private static Color32[] source;
    private static Texture2D sourceTex;
    private Texture2D tex;
    private Material mat;
    // The body and parts, and the materials each was drawn with when the fur material was made.
    private Renderer[] kept;
    private Material[][] madeWith;
    private static readonly List<Material> now = new List<Material>();
    // (renderer, slot) already said to have lost a material.
    private static readonly HashSet<(int, int)> told = new HashSet<(int, int)>();
    private Color32 painted;
    private Color32 wanted;
    private bool isPainted;
    private bool asked;
    private bool meanwhile;
    private Painting doing;
    private static readonly List<ApeColor> all = new List<ApeColor>();
    private static MaterialPropertyBlock block;
    private static readonly int FurMask = Shader.PropertyToID("_FurMask");
    private static readonly int StainMap = Shader.PropertyToID("_StainMap");
    // Paintings running now, and the last frame one was shown (one a frame).
    private static int inHand;
    private static int shownFrame = -1;
    // The material in the body's slot as the prefab has it (put back before the copy is made).
    private Material own;

    public bool Painted
    {
        get { return asked && isPainted && Same(wanted, painted); }
    }

    // Whether any ape still has its fur to paint.
    public static bool AnyToPaint
    {
        get
        {
            foreach (ApeColor a in all)
            {
                if (a != null && a.asked && a.isActiveAndEnabled && !a.Painted)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // How many fur textures were painted since the game started.
    public static int Paintings { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        told.Clear();
        all.Clear();
        inHand = 0;
        shownFrame = -1;
        Paintings = 0;
    }

    private void Awake()
    {
        if (body != null && body.sharedMaterials != null && materialIndex < body.sharedMaterials.Length)
        {
            own = body.sharedMaterials[materialIndex];
        }
    }

    private void Start()
    {
        if (mat == null)
        {
            SetColor(furColor);
        }
    }

    private void MakeMaterial()
    {
        Material[] shared = body.sharedMaterials;
        if (own != null && materialIndex < shared.Length && shared[materialIndex] != own)
        {
            shared[materialIndex] = own;
            body.sharedMaterials = shared;
        }
        mat = body.materials[materialIndex];
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                Renderer part = parts[i];
                if (part == null) continue;
                Material[] theirs = part.sharedMaterials;
                if (materialIndex < theirs.Length)
                {
                    theirs[materialIndex] = mat;
                    part.sharedMaterials = theirs;
                }
            }
        }
        List<Renderer> list = new List<Renderer>();
        list.Add(body);
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] != null && parts[i] != body)
                {
                    list.Add(parts[i]);
                }
            }
        }
        kept = list.ToArray();
        madeWith = new Material[kept.Length][];
        for (int i = 0; i < kept.Length; i++)
        {
            madeWith[i] = kept[i].sharedMaterials;
        }
    }

    private void LateUpdate()
    {
        if (doing != null || (asked && !Painted))
        {
            Paint();
        }
        if (kept == null || ((GetHashCode() + Time.frameCount) & 3) != 0)
        {
            return;
        }
        for (int i = 0; i < kept.Length; i++)
        {
            Renderer r = kept[i];
            if (r == null) continue;
            r.GetSharedMaterials(now);
            bool broken = false;
            for (int j = 0; j < now.Count; j++)
            {
                broken |= (object)now[j] != null && now[j] == null;
            }
            if (!broken) continue;
            Material[] mats = now.ToArray();
            for (int j = 0; j < mats.Length; j++)
            {
                Material m = mats[j];
                if ((object)m == null || m != null) continue;   // only the destroyed ones
                Material[] had = madeWith[i];
                Material back = j < had.Length ? had[j] : null;
                if (j == materialIndex && mat != null)
                {
                    back = mat;
                }
                else if (back == null)
                {
                    back = null;
                }
                mats[j] = back;
                if (told.Add((r.GetHashCode(), j)))
                {
                    Debug.LogWarning(string.Format("[ApeColor] {0}'s {1} was drawn with a material that's gone (slot {2}): {3}",
                        name, r.name, j, mats[j] != null ? "put back " + mats[j].name : "none to put back"));
                }
            }
            r.sharedMaterials = mats;
        }
    }

    public void SetColorCode(int r, int g, int b)
    {
        r = Mathf.Max(Mathf.Min(r, 9), 0);
        g = Mathf.Max(Mathf.Min(g, 9), 0);
        b = Mathf.Max(Mathf.Min(b, 9), 0);
        SetColor(new Color(r / 9f, g / 9f, b / 9f, 1f));
    }

    public bool SetColorHex(string hex)
    {
        if (!hex.StartsWith("#"))
        {
            hex = "#" + hex;
        }
        Color c;
        bool ok = ColorUtility.TryParseHtmlString(hex, out c);
        if (ok)
        {
            SetColor(c);
        }
        return ok;
    }

    public void SetColor(Color c)
    {
        furColor = c;
        byte r = Whole(c.r);
        byte g = Whole(c.g);
        byte b = Whole(c.b);
        if (mat != null && asked && (uint)(r | (g << 8) | (b << 16)) == Rgb(wanted))
        {
            return;
        }
        if (mat == null)
        {
            MakeMaterial();
            if (tex != null)
            {
                mat.mainTexture = tex;
            }
        }
        if (!all.Contains(this))
        {
            all.Add(this);
        }
        asked = true;
        wanted = new Color32(r, g, b, 255);
        if (Painted || CopyAlike())
        {
            return;
        }
        if (!Application.isPlaying || !isActiveAndEnabled || !Copies)
        {
            PaintNow();
            return;
        }
        if (tex != null)
        {
            if (meanwhile)
            {
                Meanwhile(true);
            }
            return;
        }
        // until it's painted: the plain tint texture, coloured by the property block
        tex = Blank("Gilla_Fur_" + name);
        tex.Apply(false, true);
        if (tintTexture.graphicsFormat != tex.graphicsFormat || tintTexture.mipmapCount != tex.mipmapCount)
        {
            PaintNow();
            return;
        }
        Graphics.CopyTexture(tintTexture, tex);
        mat.mainTexture = tex;
        Meanwhile(true);
    }

    // The colour put on by the property block while the fur is being painted (on), or taken off (off).
    private void Meanwhile(bool on)
    {
        if (kept == null || (!on && !meanwhile))
        {
            return;
        }
        meanwhile = on;
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        float mask = on ? 1f : 0f;
        for (int i = 0; i < kept.Length; i++)
        {
            Renderer r = kept[i];
            if (r == null) continue;
            r.GetPropertyBlock(block, materialIndex);
            if (on)
            {
                block.SetColor(CosmeticSkin.FurColor, furColor);
            }
            block.SetFloat(FurMask, mask);
            r.GetSharedMaterials(now);
            // off, with nothing else in the block (no stains) and our own material there: no block at all
            bool none = !block.HasTexture(StainMap) && materialIndex < now.Count && !(now[materialIndex] != mat) && !on;
            r.SetPropertyBlock(none ? null : block, materialIndex);
        }
    }

    private static bool Copies
    {
        get { return SystemInfo.copyTextureSupport != UnityEngine.Rendering.CopyTextureSupport.None; }
    }

    private static byte Whole(float v)
    {
        return (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
    }

    private static bool Same(Color32 a, Color32 b)
    {
        return ((Pack(a) ^ Pack(b)) & 0xFFFFFF) == 0;
    }

    private static uint Pack(Color32 c)
    {
        return (uint)(c.r | (c.g << 8) | (c.b << 16) | (c.a << 24));
    }

    private static uint Rgb(Color32 c)
    {
        return Pack(c) & 0xFFFFFF;
    }

    private void Paint()
    {
        if (doing != null)
        {
            if (!doing.task.IsCompleted)
            {
                return;
            }
            if (!Painted && Same(wanted, doing.colour))
            {
                if (shownFrame == Time.frameCount)
                {
                    return;   // one shown a frame
                }
                shownFrame = Time.frameCount;
                Show();
                return;
            }
            Drop();
        }
        if (!asked || Painted || CopyAlike() || Coming() || inHand > 1)
        {
            return;
        }
        Begin();
    }

    // Another ape already wears this colour: its texture is copied.
    private bool CopyAlike()
    {
        if (!Copies)
        {
            return false;
        }
        foreach (ApeColor o in all)
        {
            if (o == null || o == this || !o.isPainted || o.tex == null || o.tintTexture != tintTexture || !Same(wanted, o.painted))
            {
                continue;
            }
            if (tex == null)
            {
                tex = Blank("Gilla_Fur_" + name);
                tex.Apply(false, true);
            }
            Graphics.CopyTexture(o.tex, tex);
            IsNow(wanted);
            return true;
        }
        return false;
    }

    // Another ape is painting this colour now (this one copies it when it's done).
    private bool Coming()
    {
        foreach (ApeColor o in all)
        {
            if (o != null && o != this && o.isActiveAndEnabled && o.doing != null && o.tintTexture == tintTexture && Same(wanted, o.doing.colour))
            {
                return true;
            }
        }
        return false;
    }

    private void PaintNow()
    {
        Drop();
        Begin();
        doing.task.Wait();
        Show();
    }

    private unsafe void Begin()
    {
        if (source == null || sourceTex != tintTexture)
        {
            source = tintTexture.GetPixels32();
            sourceTex = tintTexture;
        }
        Color32[] from = source;
        // painted in place where it can't be copied on the GPU, else into a texture of its own
        Texture2D on = !Copies && tex != null ? tex : Blank("Gilla_FurPaint");
        IntPtr[] sizes = new IntPtr[on.mipmapCount];
        for (int i = 0; i < sizes.Length; i++)
        {
            sizes[i] = (IntPtr)NativeArrayUnsafeUtility.GetUnsafePtr(on.GetPixelData<Color32>(i));
        }
        int w = on.width;
        int h = on.height;
        Color32 to = wanted;
        Painting p = new Painting();
        p.on = on;
        p.colour = to;
        p.task = GillaThreads.Run(() => Fill(from, sizes, w, h, to));
        doing = p;
        inHand++;
        Paintings++;
    }

    private static byte Middle(int a, int b, int c, int d)
    {
        return (byte)((((d + c) >> 1) + ((b + a) >> 1)) >> 1);
    }

    // The tinted pixels into mip 0, then each smaller mip from the one above (2x2 to 1).
    private static unsafe void Fill(Color32[] from, IntPtr[] sizes, int w, int h, Color32 to)
    {
        uint* o = (uint*)(void*)sizes[0];
        int tr = to.r - 255;
        int tg = to.g - 255;
        int tb = to.b - 255;
        for (int i = 0; i < from.Length; i++)
        {
            Color32 s = from[i];
            int a = s.a;
            uint r = (uint)((65025 + a * tr) * s.r / 65025);
            uint g = (uint)((65025 + a * tg) * s.g / 65025);
            uint b = (uint)((65025 + a * tb) * s.b / 65025);
            *o++ = (r & 255) | ((g & 255) << 8) | ((b & 255) << 16) | 0xFF000000u;
        }
        for (int m = 1; m < sizes.Length; m++)
        {
            byte* above = (byte*)(void*)sizes[m - 1];
            uint* dst = (uint*)(void*)sizes[m];
            int aw = Mathf.Max(1, w >> (m - 1));
            int ah = Mathf.Max(1, h >> (m - 1));
            int dw = Mathf.Max(1, w >> m);
            int dh = Mathf.Max(1, h >> m);
            // RECOVERY: unsure — the build's loop is vectorized; read as a 2x2 box (edges clamped), alpha 255
            for (int y = 0; y < dh; y++)
            {
                int y0 = Mathf.Min(2 * y, ah - 1);
                int y1 = ah > 1 ? Mathf.Min(2 * y + 1, ah - 1) : y0;
                for (int x = 0; x < dw; x++)
                {
                    int x0 = Mathf.Min(2 * x, aw - 1);
                    int x1 = aw > 1 ? Mathf.Min(2 * x + 1, aw - 1) : x0;
                    byte* p00 = above + (y0 * aw + x0) * 4;
                    byte* p10 = above + (y0 * aw + x1) * 4;
                    byte* p01 = above + (y1 * aw + x0) * 4;
                    byte* p11 = above + (y1 * aw + x1) * 4;
                    uint r = Middle(p00[0], p10[0], p01[0], p11[0]);
                    uint g = Middle(p00[1], p10[1], p01[1], p11[1]);
                    uint b = Middle(p00[2], p10[2], p01[2], p11[2]);
                    *dst++ = r | (g << 8) | (b << 16) | 0xFF000000u;
                }
            }
        }
    }

    // The painting is done: it goes on (copied into the texture worn meanwhile, if there's one).
    private void Show()
    {
        Painting p = doing;
        doing = null;
        inHand--;
        if (p.task.IsFaulted)
        {
            Debug.LogException(p.task.Exception);
            if (p.on != tex)
            {
                Gone(p.on);
            }
            asked = false;
            return;
        }
        p.on.Apply(false, Copies);
        if (tex == null)
        {
            tex = p.on;
            tex.name = "Gilla_Fur_" + name;
        }
        else if (p.on != tex)
        {
            Graphics.CopyTexture(p.on, tex);
            Gone(p.on);
        }
        IsNow(p.colour);
    }

    private void IsNow(Color32 colour)
    {
        painted = colour;
        isPainted = true;
        mat.mainTexture = tex;
        Meanwhile(false);
    }

    // The painting being done is let go (waited for first: its thread writes into the texture).
    private void Drop()
    {
        if (doing == null)
        {
            return;
        }
        doing.task.Wait();
        if (doing.on != tex)
        {
            Gone(doing.on);
        }
        doing = null;
        inHand--;
    }

    private static void Gone(UnityEngine.Object o)
    {
        if (Application.isPlaying)
        {
            Destroy(o);
        }
        else
        {
            DestroyImmediate(o);
        }
    }

    private Texture2D Blank(string called)
    {
        Texture2D t = new Texture2D(tintTexture.width, tintTexture.height, TextureFormat.RGBA32, true, false, true);
        t.name = called;
        t.filterMode = tintTexture.filterMode;
        t.wrapMode = tintTexture.wrapMode;
        return t;
    }

    private void OnDisable()
    {
        Drop();
    }

    private void OnDestroy()
    {
        all.Remove(this);
        Drop();
        // RECOVERY: as the build: destroyed only when TornPiece.LeftFur says so (the project's LeftFur
        // returns "any torn piece was moved to a left-half fur"; the build's meaning may differ)
        if (tex != null && TornPiece.LeftFur(tex))
        {
            Destroy(tex);
        }
        if (mat != null)
        {
            Destroy(mat);
        }
    }
}
