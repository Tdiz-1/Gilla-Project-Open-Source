// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// A body that blood (and yolk, snow, water) has landed on: its Gilla_ skins share one GillaStains sheet
// (with every copy of it in its DismemberGroup), shown on them through _StainMap. Jobs are painted on
// the copy that spawns pieces (Painter) and on what it wears (GillaBloodied.Worn). Washed by Clear
// (Dismemberment.PartsReset); torn-off parts keep their stains (CarryOver, GillaStainKept).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GillaBloodied : MonoBehaviour
{
    private static readonly int MapId = Shader.PropertyToID("_StainMap");
    // 1 when a worn item's overlay reads its stains through the mesh's second UV set
    private static readonly int SecondId = Shader.PropertyToID("_StainUV2");
    private static MaterialPropertyBlock block;
    private Dismemberment body;
    private DismemberGroup group;
    private SkinnedMeshRenderer[] skins;
    private Transform[][] bonesOf;
    private GillaStains.Sheet sheet;
    private float nextShow;

    public GillaStains.Sheet Sheet { get { return sheet; } }

    // Something has landed on it (on its skins or on what it wears).
    public bool Bloody
    {
        get { return sheet != null || wornSheets.Count > 0; }
    }

    // A skin of its painting copy is drawn.
    public bool Showing
    {
        get
        {
            Find();
            SkinnedMeshRenderer[] arr = Painter().skins;
            for (int i = 0; i < arr.Length; i++)
            {
                SkinnedMeshRenderer r = arr[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy && r.sharedMesh != null)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public static GillaBloodied On(Dismemberment copy)
    {
        GillaBloodied b = copy.GetComponent<GillaBloodied>();
        if (b == null)
        {
            b = copy.gameObject.AddComponent<GillaBloodied>();
        }
        b.Find();
        return b;
    }

    // A body that isn't a Dismemberment (a corpse): takes the sheet its skins already show, or a new one.
    public static GillaBloodied OnBody(GameObject body)
    {
        if (body == null)
        {
            return null;
        }
        GillaBloodied b = body.GetComponent<GillaBloodied>();
        if (b == null)
        {
            b = body.AddComponent<GillaBloodied>();
        }
        b.Find();
        if (b.sheet == null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            SkinnedMeshRenderer[] arr = b.skins;
            for (int i = 0; i < arr.Length; i++)
            {
                SkinnedMeshRenderer r = arr[i];
                if (r == null) continue;
                r.GetPropertyBlock(block, 0);
                if (block.HasTexture(MapId))
                {
                    b.sheet = GillaStains.OfMap(block.GetTexture(MapId));
                }
                if (b.sheet != null) break;
            }
            if (b.sheet == null)
            {
                b.sheet = GillaStains.NewSheet();
            }
            b.sheet.users++;
            b.Show(b.sheet);
        }
        return b;
    }

    public void Scratch(Vector3 at, Vector3 to, float width)
    {
        GillaStains.Job j = new GillaStains.Job();
        j.point = at;
        j.to = to;
        j.radius = width;
        j.line = true;
        j.stuff = GillaSplatter.Stuff.Blood;
        Send(j);
    }

    private void Find()
    {
        if (skins != null) return;
        body = GetComponent<Dismemberment>();
        if (body != null)
        {
            body.PartsReset += Clear;
            body.PartTorn += OnTorn;
        }
        group = GetComponentInParent<DismemberGroup>();
        wearer = GetComponent<CosmeticWearer>();
        List<SkinnedMeshRenderer> list = new List<SkinnedMeshRenderer>();
        SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            SkinnedMeshRenderer r = all[i];
            if (r.sharedMesh != null && r.name.StartsWith("Gilla_"))
            {
                list.Add(r);
            }
        }
        skins = list.ToArray();
        bonesOf = new Transform[skins.Length][];
        for (int i = 0; i < skins.Length; i++)
        {
            bonesOf[i] = skins[i].bones;
        }
    }

    private void OnDestroy()
    {
        if (body != null)
        {
            body.PartsReset -= Clear;
            body.PartTorn -= OnTorn;
        }
        LetGo(false);
    }

    public void Clear()
    {
        LetGo(true);
    }

    // Gives up its sheets (the worn items' too); drawn: washes its skins (keeping their fur colour).
    private void LetGo(bool drawn)
    {
        foreach (GillaStains.Sheet s in wornSheets.Values)
        {
            s.users--;
        }
        wornSheets.Clear();
        if (drawn)
        {
            NoneWorn();
        }
        if (sheet == null) return;
        sheet.users--;
        sheet = null;
        if (!drawn || skins == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        SkinnedMeshRenderer[] arr = skins;
        for (int i = 0; i < arr.Length; i++)
        {
            SkinnedMeshRenderer r = arr[i];
            if (r == null) continue;
            r.GetPropertyBlock(block, 0);
            bool hasFur = block.HasColor(CosmeticSkin.FurColor);
            Color fur = new Color(0f, 0f, 0f, 0f);
            if (hasFur) fur = block.GetColor(CosmeticSkin.FurColor);
            block.Clear();
            MaterialPropertyBlock pb = null;
            if (hasFur)
            {
                block.SetColor(CosmeticSkin.FurColor, fur);
                pb = block;
            }
            r.SetPropertyBlock(pb, 0);
        }
    }

    // A torn-off part's piece keeps the stains its skin had.
    private void OnTorn(ApePart part, GameObject piece)
    {
        if (piece == null || sheet == null) return;
        if (body == null) return;
        Dismemberment.Part p = Array.Find(body.parts, x => x.id == part);
        if (p != null && p.renderer != null)
        {
            Renderer to;
            if (piece.TryGetComponent<Renderer>(out to))
            {
                CarryOver(p.renderer, to);
            }
        }
    }

    // The stains drawn on one renderer go on another (a torn or chopped piece), kept while it lasts.
    public static void CarryOver(Renderer from, Renderer to)
    {
        if (from == null || to == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        to.GetPropertyBlock(block, 0);
        if (block.HasTexture(MapId)) return;
        from.GetPropertyBlock(block, 0);
        if (!block.HasTexture(MapId)) return;
        GillaStains.Sheet s = GillaStains.OfMap(block.GetTexture(MapId));
        if (s == null) return;
        to.SetPropertyBlock(block, 0);
        s.users++;
        to.gameObject.AddComponent<GillaStainKept>().sheet = s;
    }

    // The same onto a material of the piece's own (its fur material has _StainMap), kept by keeper.
    public static void CarryOver(Renderer from, Material fur, GameObject keeper)
    {
        if (from == null || fur == null || keeper == null) return;
        if (!fur.HasProperty(MapId)) return;
        if (block == null) block = new MaterialPropertyBlock();
        from.GetPropertyBlock(block, 0);
        if (!block.HasTexture(MapId)) return;
        GillaStains.Sheet s = GillaStains.OfMap(block.GetTexture(MapId));
        if (s == null) return;
        fur.SetTexture(MapId, s.map);
        s.users++;
        keeper.AddComponent<GillaStainKept>().sheet = s;
    }

    // Every copy in its group gets the one sheet (a copy's own if it has one, else a new one).
    private void Share()
    {
        if (sheet != null) return;
        Dismemberment[] copies;
        if (group != null && group.copies != null && Array.IndexOf(group.copies, body) >= 0)
        {
            copies = group.copies;
        }
        else
        {
            copies = new Dismemberment[] { body };
        }
        GillaStains.Sheet s = null;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment c = copies[i];
            if (c == null) continue;
            GillaBloodied b = On(c);
            if (b.sheet != null) s = b.sheet;
        }
        if (s == null) s = GillaStains.NewSheet();
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment c = copies[i];
            if (c == null) continue;
            GillaBloodied b = On(c);
            if (b.sheet == null)
            {
                b.sheet = s;
                s.users++;
                b.Show(s);
            }
        }
    }

    private void Show(GillaStains.Sheet s)
    {
        if (block == null) block = new MaterialPropertyBlock();
        SkinnedMeshRenderer[] arr = skins;
        for (int i = 0; i < arr.Length; i++)
        {
            SkinnedMeshRenderer r = arr[i];
            if (r == null) continue;
            r.GetPropertyBlock(block, 0);
            block.SetTexture(MapId, s.map);
            r.SetPropertyBlock(block, 0);
        }
    }

    // Once a second: shows its sheet again (something may have reset the skins' blocks) and its worn
    // items' overlays.
    private void Update()
    {
        if (Time.time < nextShow) return;
        nextShow = Time.time + 1f;
        if (sheet != null)
        {
            Show(sheet);
        }
        if (wornSheets.Count > 0 || Painter().HasWorn)
        {
            ShowWorn();
        }
    }

    // The copy jobs are painted on: the first active copy in its group that spawns pieces.
    private GillaBloodied Painter()
    {
        if (group != null && group.copies != null && Array.IndexOf(group.copies, body) >= 0)
        {
            Dismemberment[] copies = group.copies;
            for (int i = 0; i < copies.Length; i++)
            {
                Dismemberment c = copies[i];
                if (c != null && c.spawnPieces && c.isActiveAndEnabled)
                {
                    return On(c);
                }
            }
        }
        return this;
    }

    // Its enabled skins, each posed by its bones now (skins on the same bones share one pose).
    private List<GillaStains.Piece> Pieces()
    {
        List<GillaStains.Piece> list = new List<GillaStains.Piece>(skins.Length);
        Matrix4x4[] mats = null;
        Transform[] last = null;
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer r = skins[i];
            if (r == null || !r.enabled || r.sharedMesh == null) continue;
            Transform[] bones = bonesOf[i];
            if (bones == null) continue;
            if (mats == null || !SameBones(bones, last))
            {
                mats = new Matrix4x4[bones.Length];
                last = bones;
                for (int k = 0; k < bones.Length; k++)
                {
                    mats[k] = bones[k] != null ? bones[k].localToWorldMatrix : Matrix4x4.identity;
                }
            }
            GillaStains.Piece piece = new GillaStains.Piece();
            piece.mesh = r.sharedMesh;
            piece.name = r.name;
            piece.bones = mats;
            list.Add(piece);
        }
        return list;
    }

    private static bool SameBones(Transform[] x, Transform[] y)
    {
        if (x.Length != y.Length) return false;
        for (int i = 0; i < x.Length; i++)
        {
            if (x[i] != y[i]) return false;
        }
        return true;
    }

    public void Splash(Vector3 from, float reach, float strength)
    {
        GillaStains.Job j = new GillaStains.Job();
        j.point = from;
        j.reach = reach;
        j.strength = strength;
        j.stuff = GillaSplatter.Stuff.Blood;
        Send(j);
    }

    public void Hit(Vector3 at, float radius, GillaSplatter.Stuff stuff)
    {
        GillaStains.Job j = new GillaStains.Job();
        j.point = at;
        j.radius = radius;
        j.stuff = stuff;
        Send(j);
    }

    // Paints the job on the painting copy's skins (thrown blood may land on what it wears too), then
    // on each worn item's own sheet.
    private void Send(GillaStains.Job j)
    {
        Find();
        j.pieces = Painter().Pieces();
        if (j.pieces.Count == 0) return;
        Share();
        j.sheet = sheet;
        j.big = Mathf.Max(0.05f, transform.lossyScale.y);
        j.seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
        List<(string, GillaStains.Piece)> worn = WornPieces();
        if (worn.Count > 0)
        {
            j.landOn = new List<GillaStains.Piece>(j.pieces);
            foreach ((string, GillaStains.Piece) w in worn)
            {
                j.landOn.Add(w.Item2);
            }
        }
        GillaStains.Add(j);
        OnWorn(j, worn);
    }
}
