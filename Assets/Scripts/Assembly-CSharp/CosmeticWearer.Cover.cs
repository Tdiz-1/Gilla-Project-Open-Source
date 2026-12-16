// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's covering rules (CosmeticWearer.BackFrame / HideBack / EyesBare / BareEyes / ShutsMouth /
// Stainable, fields backHidden, hiddenBack, eyesBared, hiddenEyes, UnderEyes, Stains):
// - BackFrame: the frame back cosmetics are modelled in (the spine, turned as they're attached), for things
//   that sit there instead (GillaBackpack's onBack / onBackTurn are in it).
// - With a backpack on its back (GillaBackpack.WornBy / WornByYou), the ape's back cosmetic is hidden so the
//   two don't sit inside each other; it's back when the backpack comes off.
// - EyesBare: everything worn over the eyes is hidden (a mimic baring its veined eyes:
//   GillaModeRound.BaresEyes), and the eyes swell on a scream as if nothing covered them.
// - A mouth is shut by anything worn that shuts it (a ski mask's a hat), not only by what's on the face,
//   unless it's hidden.
// - Stainable: the worn renderers blood and egg can land on (GillaBloodied).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticWearer
{
    // Worn on the face but under the eyes: they don't cover them.
    private static readonly string[] UnderEyes = new string[] { "Pacifier", "Mustache", "Moustache", "Beard", "Pipe", "Grill" };
    // The slots whose cosmetics take stains (not the eyes, toys or a skin's effects).
    private static readonly CosmeticSlot[] Stains = new CosmeticSlot[] { CosmeticSlot.Head, CosmeticSlot.Face, CosmeticSlot.Body, CosmeticSlot.Hands, CosmeticSlot.Back };

    // Whether the back is hidden now (null: not worked out since what's there changed).
    private bool? backHidden;
    private readonly List<GameObject> hiddenBack = new List<GameObject>();
    private bool eyesBared;
    private readonly List<GameObject> hiddenEyes = new List<GameObject>();
    private NetworkApe ofApe;
    private bool apeLooked;

    // Nothing worn over the eyes shows (applied in LateUpdate, and undone when cleared).
    public bool EyesBare { get; set; }

    // Something worn shuts the mouth (and isn't hidden).
    private bool ShutsMouth
    {
        get
        {
            for (int i = 0; i < ids.Length; i++)
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[i]);
                if (e == null || !e.shutsMouth) continue;
                if (EyesBare && OverTheEyes(e)) continue;
                return true;
            }
            return false;
        }
    }

    private static bool UnderTheEyes(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        for (int i = 0; i < UnderEyes.Length; i++)
        {
            if (name.IndexOf(UnderEyes[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    // The frame what's worn on the back is modelled in: the spine bone, turned as back cosmetics are put on it.
    public bool BackFrame(out Vector3 at, out Quaternion turn)
    {
        float scale;
        return BackFrame(out at, out turn, out scale);
    }

    // The same, and the ape's size there (what's worn on the back grows with a bigger ape).
    public bool BackFrame(out Vector3 at, out Quaternion turn, out float scale)
    {
        at = transform.position;
        turn = transform.rotation;
        scale = 1f;
        if (spineBone == null || skin == null) return false;
        at = spineBone.position;
        turn = spineBone.rotation * OnBone(skin, spineBone);
        scale = spineBone.lossyScale.x;
        if (scale <= 0.01f) scale = 1f;
        return true;
    }

    // Whether a backpack is on this ape's back.
    private bool BackCovered()
    {
        if (skinOnly) return false;
        if (local) return GillaBackpack.WornByYou;
        if (!apeLooked)
        {
            apeLooked = true;
            ofApe = GetComponentInParent<NetworkApe>();
        }
        if (ofApe == null) return false;
        return GillaBackpack.WornBy(ofApe.Owner);
    }

    private void HideBack(bool hide)
    {
        if (backHidden.HasValue && backHidden.Value == hide) return;
        backHidden = hide;
        if (hide)
        {
            hiddenBack.Clear();
            List<GameObject> back = worn[(int)CosmeticSlot.Back];
            for (int i = 0; i < back.Count; i++)
            {
                GameObject go = back[i];
                if (go != null && go.activeSelf)
                {
                    go.SetActive(false);
                    hiddenBack.Add(go);
                }
            }
            return;
        }
        for (int i = 0; i < hiddenBack.Count; i++)
        {
            if (hiddenBack[i] != null) hiddenBack[i].SetActive(true);
        }
        hiddenBack.Clear();
    }

    private void BareEyes(bool bare)
    {
        if (bare)
        {
            for (int s = 0; s < worn.Length; s++)
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[s]);
                if (e == null || !OverTheEyes(e)) continue;
                List<GameObject> list = worn[s];
                for (int i = 0; i < list.Count; i++)
                {
                    GameObject go = list[i];
                    if (go != null && go.activeSelf && !hiddenEyes.Contains(go))
                    {
                        go.SetActive(false);
                        hiddenEyes.Add(go);
                    }
                }
            }
        }
        else
        {
            for (int i = 0; i < hiddenEyes.Count; i++)
            {
                if (hiddenEyes[i] != null) hiddenEyes[i].SetActive(true);
            }
            hiddenEyes.Clear();
        }
        eyesBared = bare;
        headChanged = true;
        if (Face != null)
        {
            Face.EyesCovered = CoversEyes;
            Face.MouthShut = ShutsMouth;
        }
    }

    // Adds the worn renderers stains can land on: what's worn on the head, face, body, hands and back,
    // and a skin's suit pieces.
    public void Stainable(List<Renderer> into)
    {
        if (into == null) return;
        for (int k = 0; k < Stains.Length; k++)
        {
            List<GameObject> list = worn[(int)Stains[k]];
            for (int i = 0; i < list.Count; i++)
            {
                GameObject go = list[i];
                if (go == null || !go.activeInHierarchy) continue;
                Renderer[] rs = go.GetComponentsInChildren<Renderer>(false);
                for (int j = 0; j < rs.Length; j++)
                {
                    Renderer r = rs[j];
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    if (!r.enabled || into.Contains(r)) continue;
                    into.Add(r);
                }
            }
        }
        foreach (var (suit, under) in suits)
        {
            if (suit != null && !into.Contains(suit)) into.Add(suit);
        }
    }
}
