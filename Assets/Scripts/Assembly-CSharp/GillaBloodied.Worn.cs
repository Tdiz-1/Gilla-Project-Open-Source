// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// Stains on what a body wears: a worn cosmetic's own shader knows nothing of GillaStains, so what lands
// on it is painted on a sheet of its own (one per worn renderer, by key, on the painting copy) and drawn
// over it with Gilla/StainOverlay (Resources/GillaStainOverlay), an extra material on its renderer with
// that sheet in _StainMap (and _StainUV2 1 when the mesh has a second UV set to read it through).
using System.Collections.Generic;
using UnityEngine;

public partial class GillaBloodied
{
    private CosmeticWearer wearer;
    // The painting copy's sheets for what it wears, by key (the build's CosmeticWearer key).
    private readonly Dictionary<string, GillaStains.Sheet> wornSheets = new Dictionary<string, GillaStains.Sheet>();
    // What a wearer has on now that stains can land on: (key, renderer, mesh). Refilled before each use.
    private static readonly List<(string, Renderer, Mesh)> wornNow = new List<(string, Renderer, Mesh)>();
    private static Material overlay;
    private static bool overlayLooked;

    private bool HasWorn
    {
        get { return wornSheets.Count > 0; }
    }

    // Each worn piece the job may have landed on gets the same job on its own sheet; then every copy in
    // the group shows its overlays.
    private void OnWorn(GillaStains.Job j, List<(string, GillaStains.Piece)> worn)
    {
        if (worn == null || worn.Count == 0)
        {
            return;
        }
        GillaBloodied painter = Painter();
        foreach ((string, GillaStains.Piece) w in worn)
        {
            GillaStains.Sheet s;
            if (!painter.wornSheets.TryGetValue(w.Item1, out s))
            {
                s = GillaStains.NewSheet();
                s.users++;
                painter.wornSheets[w.Item1] = s;
            }
            GillaStains.Job on = new GillaStains.Job();
            on.sheet = s;
            on.pieces = new List<GillaStains.Piece> { w.Item2 };
            on.landOn = j.landOn;
            on.point = j.point;
            on.to = j.to;
            on.line = j.line;
            on.radius = j.radius;
            on.reach = j.reach;
            on.strength = j.strength;
            on.big = j.big;
            on.stuff = j.stuff;
            on.seed = j.seed;
            GillaStains.Add(on);
        }
        if (group != null && group.copies != null && System.Array.IndexOf(group.copies, body) >= 0)
        {
            Dismemberment[] copies = group.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] != null)
                {
                    On(copies[i]).ShowWorn();
                }
            }
        }
        else
        {
            ShowWorn();
        }
    }

    // The overlay goes on what this copy wears that the painting copy has a sheet for (the painting copy
    // first lets go of the sheets of what it no longer wears).
    private void ShowWorn()
    {
        if (wearer == null || !Overlay())
        {
            return;
        }
        GillaBloodied painter = Painter();
        Stainable(wearer, wornNow);
        if (painter == this && wornSheets.Count > 0)
        {
            List<string> gone = new List<string>();
            foreach (string key in wornSheets.Keys)
            {
                if (!wornNow.Exists(w => w.Item1 == key))
                {
                    gone.Add(key);
                }
            }
            foreach (string key in gone)
            {
                wornSheets[key].users--;
                wornSheets.Remove(key);
            }
        }
        if (block == null) block = new MaterialPropertyBlock();
        foreach ((string key, Renderer r, Mesh mesh) in wornNow)
        {
            GillaStains.Sheet s;
            if (!painter.wornSheets.TryGetValue(key, out s) || s.map == null)
            {
                continue;
            }
            Material[] mats = r.sharedMaterials;
            int at = System.Array.IndexOf(mats, overlay);
            if (at < 0)
            {
                at = mats.Length;
                System.Array.Resize(ref mats, at + 1);
                mats[at] = overlay;
                r.sharedMaterials = mats;
            }
            r.GetPropertyBlock(block, at);
            block.SetTexture(MapId, s.map);
            block.SetFloat(SecondId, SecondLayout(mesh) ? 1f : 0f);
            r.SetPropertyBlock(block, at);
        }
    }

    // The overlay off everything this copy wears.
    private void NoneWorn()
    {
        if (wearer == null || overlay == null)
        {
            return;
        }
        Stainable(wearer, wornNow);
        foreach ((string, Renderer, Mesh) w in wornNow)
        {
            Renderer r = w.Item2;
            Material[] mats = r.sharedMaterials;
            int at = System.Array.IndexOf(mats, overlay);
            if (at < 0)
            {
                continue;
            }
            r.SetPropertyBlock(null, at);
            List<Material> fewer = new List<Material>(mats);
            fewer.RemoveAt(at);
            r.sharedMaterials = fewer.ToArray();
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

    // What the painting copy wears now, each as a piece posed rigidly by its renderer.
    private List<(string, GillaStains.Piece)> WornPieces()
    {
        List<(string, GillaStains.Piece)> list = new List<(string, GillaStains.Piece)>();
        GillaBloodied painter = Painter();
        if (painter.wearer == null || !Overlay())
        {
            return list;
        }
        Stainable(painter.wearer, wornNow);
        foreach ((string key, Renderer r, Mesh mesh) in wornNow)
        {
            GillaStains.Piece p = new GillaStains.Piece();
            p.mesh = mesh;
            p.name = "Worn " + mesh.name;
            p.bones = new Matrix4x4[] { r.localToWorldMatrix };
            p.second = SecondLayout(mesh);
            list.Add((key, p));
        }
        return list;
    }

    // The mesh has its own stain layout in its second UV set.
    private static bool SecondLayout(Mesh mesh)
    {
        return mesh != null && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1);
    }

    // RECOVERY: stand-in for the build's CosmeticWearer.Stainable(List<(string, Renderer, Mesh)>), which this
    // project's CosmeticWearer doesn't have (it has Stainable(List<Renderer>)). The build fills the list
    // with each worn item's enabled MeshRenderers (readable mesh, names not starting "Glow_"/"Horizon_")
    // and SkinnedMeshRenderers, keyed slot + "/" + item + "/" + renderer. Here: the project's list, keyed
    // item + "/" + renderer (RECOVERY: unsure — no slot number to key by), readable meshes only.
    private static readonly List<Renderer> stainable = new List<Renderer>();
    private static void Stainable(CosmeticWearer from, List<(string, Renderer, Mesh)> into)
    {
        into.Clear();
        stainable.Clear();
        from.Stainable(stainable);
        HashSet<GameObject> items = new HashSet<GameObject>();
        foreach (GameObject go in from.Worn())
        {
            if (go != null) items.Add(go);
        }
        for (int i = 0; i < stainable.Count; i++)
        {
            Renderer r = stainable[i];
            if (r == null || r.name.StartsWith("Glow_") || r.name.StartsWith("Horizon_"))
            {
                continue;
            }
            Mesh mesh = null;
            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            if (smr != null)
            {
                mesh = smr.sharedMesh;
            }
            else
            {
                MeshFilter f;
                if (r.TryGetComponent<MeshFilter>(out f)) mesh = f.sharedMesh;
            }
            if (mesh == null || !mesh.isReadable)
            {
                continue;
            }
            Transform t = r.transform;
            while (t != null && !items.Contains(t.gameObject))
            {
                t = t.parent;
            }
            string item = t != null ? t.name : r.gameObject.name;
            into.Add((item + "/" + r.name, r, mesh));
        }
    }
}
