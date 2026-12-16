// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's stains on what a body wears: a worn cosmetic's own shader knows nothing of
// GillaStains, so what lands on it is painted on a sheet of its own (one per worn item, by name, on
// the painting copy: its UVs aren't the body's) and drawn over it with Gilla/StainOverlay
// (Resources/GillaStainOverlay), an extra material on its renderer with that sheet in _StainMap.
// Taken off again when it's washed (Clear), it's taken off, or the body goes.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaBloodied
{
    private const int MostWorn = 8;   // worn renderers painted per job
    private CosmeticWearer wearer;
    // The painting copy's sheets for what it wears (key: the item and its renderer, by name).
    private readonly Dictionary<string, GillaStains.Sheet> wornSheets = new Dictionary<string, GillaStains.Sheet>();
    // What this copy shows the overlay on now (each holds its sheet: users).
    private readonly List<Shown> wornNow = new List<Shown>();
    private static Material overlay;
    private static bool overlayLooked;
    private static readonly Dictionary<Mesh, GillaStains.Shape> rigid = new Dictionary<Mesh, GillaStains.Shape>();
    private static readonly HashSet<Renderer> seen = new HashSet<Renderer>();
    private float nextWornShow;

    private class Shown
    {
        public string key;
        public Renderer renderer;
        public Mesh mesh;
        public GillaStains.Sheet sheet;
    }

    // Something has landed on it (it has a sheet).
    public bool Bloody
    {
        get { return sheet != null; }
    }

    // Its stains are on show: it has a sheet and a skin of it's drawn (or a worn item shows its own).
    public bool Showing
    {
        get
        {
            if (wornNow.Count > 0)
            {
                return true;
            }
            if (sheet == null || skins == null)
            {
                return false;
            }
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer r = skins[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }
            return false;
        }
    }

    private bool HasWorn
    {
        get
        {
            if (wearer == null)
            {
                return false;
            }
            foreach (GameObject go in wearer.Worn())
            {
                if (go != null)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Gilla/StainOverlay's material (Resources/GillaStainOverlay), looked for once.
    private static bool Overlay()
    {
        if (!overlayLooked)
        {
            overlayLooked = true;
            overlay = Resources.Load<Material>("GillaStainOverlay");
        }
        return overlay != null;
    }

    // The job that just went on the body goes on what it wears too, each on its own sheet.
    private void OnWorn(GillaStains.Job j)
    {
        if (j == null || !HasWorn || !Overlay())
        {
            return;
        }
        int made = 0;
        // what it wears that stains can land on (CosmeticWearer.Stainable: head, face, body, hands,
        // back, a skin's suit), each by the item it's part of
        List<Renderer> rs = StainableNow();
        {
            for (int i = 0; i < rs.Count && made < MostWorn; i++)
            {
                GameObject go = ItemOf(rs[i]);
                string key;
                GillaStains.Piece piece = WornPiece(go, rs[i], out key);
                if (piece == null)
                {
                    continue;
                }
                GillaStains.Sheet s;
                if (!wornSheets.TryGetValue(key, out s) || s == null || s.map == null)
                {
                    s = GillaStains.NewSheet();
                    s.users++;
                    wornSheets[key] = s;
                }
                GillaStains.Job w = new GillaStains.Job();
                w.sheet = s;
                w.pieces = new List<GillaStains.Piece>(1) { piece };
                w.point = j.point;
                w.to = j.to;
                w.radius = j.radius;
                w.reach = j.reach;
                w.strength = j.strength;
                w.big = j.big;
                w.line = j.line;
                w.stuff = j.stuff;
                w.seed = j.seed ^ key.GetHashCode();
                GillaStains.Add(w);
                made++;
            }
        }
        if (made > 0)
        {
            nextWornShow = Mathf.Min(nextWornShow, Time.time + 0.2f);
        }
    }

    // What of a worn renderer can be painted: a readable single-part mesh with normals and UVs, skinned
    // (posed by its bones) or rigid (posed by the renderer itself). Null when it can't.
    private static GillaStains.Piece WornPiece(GameObject item, Renderer r, out string key)
    {
        key = null;
        if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
        {
            return null;
        }
        Mesh mesh = MeshOf(r);
        if (mesh == null || !mesh.isReadable || mesh.subMeshCount != 1
            || !mesh.HasVertexAttribute(VertexAttribute.Normal) || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0)
            || mesh.vertexCount < 3 || mesh.vertexCount > 40000)
        {
            return null;
        }
        key = Key(item, r);
        GillaStains.Piece p = new GillaStains.Piece();
        p.mesh = mesh;
        SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
        if (smr != null)
        {
            Transform[] bones = smr.bones;
            if (bones == null || bones.Length == 0 || bones.Length != mesh.bindposeCount
                || !mesh.HasVertexAttribute(VertexAttribute.BlendIndices))
            {
                return null;
            }
            Matrix4x4[] mats = new Matrix4x4[bones.Length];
            for (int k = 0; k < bones.Length; k++)
            {
                mats[k] = bones[k] != null ? bones[k].localToWorldMatrix : Matrix4x4.identity;
            }
            p.name = "Worn_" + mesh.name;
            p.bones = mats;
            return p;
        }
        p.name = "WornRigid_" + mesh.name;
        p.shape = Rigid(mesh);
        if (p.shape == null)
        {
            return null;
        }
        p.bones = new Matrix4x4[] { r.localToWorldMatrix };
        return p;
    }

    private readonly List<Renderer> stainable = new List<Renderer>();
    private readonly HashSet<GameObject> wornItems = new HashSet<GameObject>();

    // The worn renderers stains can land on now (CosmeticWearer.Stainable).
    private List<Renderer> StainableNow()
    {
        stainable.Clear();
        wornItems.Clear();
        if (wearer == null)
        {
            return stainable;
        }
        wearer.Stainable(stainable);
        foreach (GameObject go in wearer.Worn())
        {
            if (go != null) wornItems.Add(go);
        }
        return stainable;
    }

    // The worn item a renderer is part of (itself when it's no item's: a skin's suit piece).
    private GameObject ItemOf(Renderer r)
    {
        Transform t = r.transform;
        while (t != null)
        {
            if (wornItems.Contains(t.gameObject))
            {
                return t.gameObject;
            }
            t = t.parent;
        }
        return r.gameObject;
    }

    private static Mesh MeshOf(Renderer r)
    {
        SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
        if (smr != null)
        {
            return smr.sharedMesh;
        }
        MeshFilter f;
        return r.TryGetComponent<MeshFilter>(out f) ? f.sharedMesh : null;
    }

    private static string Key(GameObject item, Renderer r)
    {
        string n = item.name;
        if (n.EndsWith("(Clone)"))
        {
            n = n.Substring(0, n.Length - 7);
        }
        return n + "/" + r.name;
    }

    // A rigid mesh as GillaStains reads a skinned one: every point on one bone (the renderer).
    private static GillaStains.Shape Rigid(Mesh mesh)
    {
        GillaStains.Shape s;
        if (rigid.TryGetValue(mesh, out s))
        {
            return s;
        }
        int[] tris = mesh.GetTriangles(0);
        HashSet<int> used = new HashSet<int>(tris);
        int[] fur = new int[used.Count];
        used.CopyTo(fur);
        Vector2[] uv = mesh.uv;
        for (int i = 0; i < uv.Length; i++)
        {
            uv[i] = uv[i] * GillaStains.Size;
        }
        BoneWeight[] weights = new BoneWeight[mesh.vertexCount];
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i].boneIndex0 = 0;
            weights[i].weight0 = 1f;
        }
        s = new GillaStains.Shape();
        s.at = mesh.vertices;
        s.faces = mesh.normals;
        s.uv = uv;
        s.weights = weights;
        s.binds = new Matrix4x4[] { Matrix4x4.identity };
        s.tris = tris;
        s.fur = fur;
        if (s.at.Length != weights.Length || s.faces.Length != weights.Length || uv.Length != weights.Length)
        {
            return null;
        }
        rigid[mesh] = s;
        return s;
    }

    // The overlay goes on what this copy wears that the painting copy has a sheet for, off what it
    // doesn't wear any more.
    private void ShowWorn()
    {
        Find();
        GillaBloodied painter = Painter();
        if (!Overlay() || painter.wornSheets.Count == 0 || !HasWorn)
        {
            NoneWorn();
            return;
        }
        if (block == null) block = new MaterialPropertyBlock();
        seen.Clear();
        List<Renderer> rs = StainableNow();
        {
            for (int i = 0; i < rs.Count; i++)
            {
                Renderer r = rs[i];
                if (r == null || r is ParticleSystemRenderer)
                {
                    continue;
                }
                string key = Key(ItemOf(r), r);
                GillaStains.Sheet s;
                if (!painter.wornSheets.TryGetValue(key, out s) || s == null || s.map == null)
                {
                    continue;
                }
                Mesh mesh = MeshOf(r);
                if (mesh == null || mesh.subMeshCount != 1)
                {
                    continue;
                }
                seen.Add(r);
                Shown shown = wornNow.Find(w => w.renderer == r && w.key == key);
                if (shown == null)
                {
                    shown = new Shown();
                    shown.key = key;
                    shown.renderer = r;
                    shown.mesh = mesh;
                    wornNow.Add(shown);
                }
                if (shown.sheet != s)
                {
                    if (shown.sheet != null) shown.sheet.users--;
                    shown.sheet = s;
                    s.users++;
                }
                int at = OverlayOn(r);
                if (at >= 0)
                {
                    r.GetPropertyBlock(block, at);
                    block.SetTexture(MapId, s.map);
                    r.SetPropertyBlock(block, at);
                }
            }
        }
        for (int i = wornNow.Count - 1; i >= 0; i--)
        {
            Shown w = wornNow[i];
            if (w.renderer != null && seen.Contains(w.renderer))
            {
                continue;
            }
            TakeOff(w);
            wornNow.RemoveAt(i);
        }
        seen.Clear();
    }

    // The overlay's index on that renderer (added last when it isn't there).
    private static int OverlayOn(Renderer r)
    {
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == overlay)
            {
                return i;
            }
        }
        Material[] more = new Material[mats.Length + 1];
        System.Array.Copy(mats, more, mats.Length);
        more[mats.Length] = overlay;
        r.sharedMaterials = more;
        return mats.Length;
    }

    private void TakeOff(Shown w)
    {
        if (w.sheet != null)
        {
            w.sheet.users--;
            w.sheet = null;
        }
        Renderer r = w.renderer;
        if (r == null || overlay == null)
        {
            return;
        }
        Material[] mats = r.sharedMaterials;
        int at = System.Array.IndexOf(mats, overlay);
        if (at < 0)
        {
            return;
        }
        r.SetPropertyBlock(null, at);
        Material[] fewer = new Material[mats.Length - 1];
        for (int i = 0, k = 0; i < mats.Length; i++)
        {
            if (i != at) fewer[k++] = mats[i];
        }
        r.sharedMaterials = fewer;
    }

    // The overlay off everything this copy wears.
    private void NoneWorn()
    {
        for (int i = 0; i < wornNow.Count; i++)
        {
            TakeOff(wornNow[i]);
        }
        wornNow.Clear();
    }

    // Washed, or gone: the worn items' sheets go too.
    private void ForgetWorn()
    {
        NoneWorn();
        foreach (GillaStains.Sheet s in wornSheets.Values)
        {
            if (s != null) s.users--;
        }
        wornSheets.Clear();
    }
}
