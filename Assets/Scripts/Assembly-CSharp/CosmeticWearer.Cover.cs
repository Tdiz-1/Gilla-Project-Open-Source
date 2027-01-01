// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// CosmeticWearer's covering rules:
// - BackFrame: the frame back cosmetics are modelled in (the spine, turned as they're attached), for things
//   that sit there instead (GillaBackpack).
// - With a backpack on its back (backHidden, or GillaBackpack.WornByYou for your own ape) the back cosmetic is
//   hidden; it shows again when the backpack comes off.
// - EyesBare: everything worn over the eyes is hidden (a mimic baring its eyes).
// - Stainable: the worn meshes blood and egg can land on (GillaBloodied).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticWearer
{
    // Whether the back is covered (a backpack on it); unset, your own ape's is GillaBackpack.WornByYou.
    public Func<bool> backHidden;
    private readonly List<GameObject> hiddenBack = new List<GameObject>();
    private bool eyesBared;
    private readonly List<GameObject> hiddenEyes = new List<GameObject>();
    // The slots whose cosmetics take stains.
    private static readonly CosmeticSlot[] Stains = new CosmeticSlot[] { CosmeticSlot.Head, CosmeticSlot.Face, CosmeticSlot.Mouth, CosmeticSlot.Body, CosmeticSlot.Back, CosmeticSlot.Toy };
    // The slots worn on the head (they go with it when it's torn off).
    private static readonly CosmeticSlot[] HeadSlots = new CosmeticSlot[] { CosmeticSlot.Head, CosmeticSlot.Face, CosmeticSlot.Mouth };

    // Nothing worn over the eyes shows (applied in LateUpdate, and undone when cleared).
    public bool EyesBare { get; set; }

    public bool BackFrame(out Vector3 at, out Quaternion turn)
    {
        at = Vector3.zero;
        turn = Quaternion.identity;
        if (spineBone == null || skin == null)
        {
            return false;
        }
        at = spineBone.position;
        turn = spineBone.rotation * OnBone(skin, spineBone);
        return true;
    }

    public bool BackFrame(out Vector3 at, out Quaternion turn, out float scale)
    {
        scale = spineBone != null ? Mathf.Abs(spineBone.lossyScale.x) : 1f;
        return BackFrame(out at, out turn);
    }

    private void HideBack(bool hide)
    {
        if (hide)
        {
            foreach (GameObject go in worn[(int)CosmeticSlot.Back])
            {
                if (go != null && go.activeSelf)
                {
                    go.SetActive(false);
                    hiddenBack.Add(go);
                }
            }
            return;
        }
        if (hiddenBack.Count == 0)
        {
            return;
        }
        foreach (GameObject go in hiddenBack)
        {
            if (go != null)
            {
                go.SetActive(true);
            }
        }
        hiddenBack.Clear();
    }

    private void BareEyes(bool bare)
    {
        eyesBared = bare;
        if (Face != null)
        {
            Face.EyesCovered = !bare && CoversEyes;
        }
        if (bare)
        {
            for (int s = 0; s < worn.Length; s++)
            {
                if (!OverTheEyes(CosmeticCatalog.Of(ids[s])))
                {
                    continue;
                }
                foreach (GameObject go in worn[s])
                {
                    if (go != null && go.activeSelf)
                    {
                        go.SetActive(false);
                        hiddenEyes.Add(go);
                    }
                }
            }
            return;
        }
        bool headTorn = body != null && body.IsTorn(ApePart.Head);
        foreach (GameObject go in hiddenEyes)
        {
            if (go != null)
            {
                go.SetActive(!headTorn);
            }
        }
        hiddenEyes.Clear();
    }

    // The worn meshes that take stains, each keyed slot / item / renderer.
    public void Stainable(List<(string, Renderer, Mesh)> into)
    {
        into.Clear();
        foreach (CosmeticSlot slot in Stains)
        {
            foreach (GameObject go in worn[(int)slot])
            {
                if (go == null || !go.activeInHierarchy)
                {
                    continue;
                }
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh mesh = mf.sharedMesh;
                    if (mesh == null || !mesh.isReadable)
                    {
                        continue;
                    }
                    if (mf.name.StartsWith("Glow_") || mf.name.StartsWith("Horizon_"))
                    {
                        continue;
                    }
                    if (!mf.TryGetComponent<MeshRenderer>(out MeshRenderer r) || !r.enabled)
                    {
                        continue;
                    }
                    into.Add((((int)slot).ToString() + "/" + go.name + "/" + mf.name, r, mesh));
                }
                foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    Mesh mesh = smr.sharedMesh;
                    if (mesh == null || !mesh.isReadable || !smr.enabled)
                    {
                        continue;
                    }
                    into.Add((((int)slot).ToString() + "/" + go.name + "/" + smr.name, smr, mesh));
                }
            }
        }
    }

    // RECOVERY: kept for project callers (not in build) — the renderers Stainable lists.
    private readonly List<(string, Renderer, Mesh)> stainableNow = new List<(string, Renderer, Mesh)>();
    public void Stainable(List<Renderer> into)
    {
        into.Clear();
        Stainable(stainableNow);
        foreach ((string _, Renderer r, Mesh _) in stainableNow)
        {
            into.Add(r);
        }
    }

    private static bool OnHead(CosmeticSlot slot)
    {
        return Array.IndexOf(HeadSlots, slot) >= 0;
    }
}
