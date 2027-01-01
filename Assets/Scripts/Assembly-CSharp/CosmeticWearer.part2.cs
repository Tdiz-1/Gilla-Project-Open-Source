// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// CosmeticWearer's skins (suit pieces over the body, the fur and eye looks, the fur's tint), tearing
// (what goes with a torn part, what comes back when the parts are reset) and how things sit on bones.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticWearer
{
    // A skin's suit: a mesh over each of its named body pieces (on the same bones) in the suit's material, a
    // jacket front over the torso (in the suit's material and cloth) and a hood over the head; not on your own
    // first-person body (skinOnly) but for the pieces.
    private void WearSuit(CosmeticSkin info)
    {
        SkinnedMeshRenderer[] renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; info.suitMeshes != null && info.suitPieces != null && i < info.suitMeshes.Length && i < info.suitPieces.Length; i++)
        {
            int index = i;
            SkinnedMeshRenderer under = Array.Find(renderers, p => p.name == info.suitPieces[index]);
            if (under == null || info.suitMeshes[i] == null)
            {
                continue;
            }
            Over(under, "Suit_" + under.name, info.suitMeshes[i], new Material[] { info.suitMaterial });
        }
        SkinnedMeshRenderer torso = Array.Find(renderers, p => p.name == "Gilla_Torso");
        if (!skinOnly && info.suitTrim != null && torso != null)
        {
            Material[] mats = info.suitTrim.subMeshCount > 1
                ? new Material[] { info.suitMaterial, info.suitCloth != null ? info.suitCloth : info.suitMaterial }
                : new Material[] { info.suitMaterial };
            Over(torso, "SuitTrim", info.suitTrim, mats);
        }
        SkinnedMeshRenderer head = Array.Find(renderers, p => p.name == "Gilla_Head");
        if (!skinOnly && info.suitHead != null && head != null)
        {
            Over(head, "SuitHead", info.suitHead, new Material[] { info.suitMaterial });
            // The hood stands out round the head: its bounds made bigger to match.
            SkinnedMeshRenderer hood = suits[suits.Count - 1].suit;
            Bounds b = head.localBounds;
            b.Expand(b.size.magnitude * 0.6f);
            hood.localBounds = b;
        }
    }

    // A skin that changes how what's on the head sits (lifts the hat, or hides some).
    private static bool Refits(CosmeticSkin s)
    {
        return s != null && (s.hatRise != Vector3.zero || (s.hides != null && s.hides.Length != 0));
    }

    // What's on the head, face and mouth put on again.
    private void Refit()
    {
        Put(CosmeticSlot.Head, ids[(int)CosmeticSlot.Head], true);
        Put(CosmeticSlot.Face, ids[(int)CosmeticSlot.Face], true);
        Put(CosmeticSlot.Mouth, ids[(int)CosmeticSlot.Mouth], true);
    }

    // A suit piece drawn over a body piece, moving with its bones.
    private void Over(SkinnedMeshRenderer under, string name, Mesh mesh, Material[] materials)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under.transform.parent, false);
        go.transform.localPosition = under.transform.localPosition;
        go.transform.localRotation = under.transform.localRotation;
        go.transform.localScale = under.transform.localScale;
        go.layer = under.gameObject.layer;
        SkinnedMeshRenderer suit = go.AddComponent<SkinnedMeshRenderer>();
        suit.sharedMesh = mesh;
        suit.bones = under.bones;
        suit.rootBone = under.rootBone;
        suit.localBounds = under.localBounds;
        suit.sharedMaterials = materials;
        suit.shadowCastingMode = under.shadowCastingMode;
        suit.updateWhenOffscreen = under.updateWhenOffscreen;
        suit.quality = under.quality;
        suit.skinnedMotionVectors = under.skinnedMotionVectors;
        suit.enabled = under.enabled;
        suits.Add((suit, under));
        worn[(int)CosmeticSlot.Skin].Add(go);
    }

    // The material without the wounds GillaWounds has put on it.
    private Material Unwounded(Material m)
    {
        if (body != null && body.TryGetComponent<GillaWounds>(out GillaWounds wounds))
        {
            return wounds.Unwounded(m);
        }
        return m;
    }

    // The skin's look kept on the pieces it covers (tearing and the wounds put new materials on them):
    // what they wore before it remembered (unwounded) for when it comes off.
    private void KeepSkin()
    {
        foreach ((Renderer r, int slot) in furSlots)
        {
            if (r == null || !look.Covers(r))
            {
                continue;
            }
            r.GetSharedMaterials(matsNow);
            if (slot >= matsNow.Count || matsNow[slot] == look.body || look.body == null)
            {
                continue;
            }
            Material[] mats = matsNow.ToArray();
            if (beforeSkin.ContainsKey(r))
            {
                if (Unwounded(mats[slot]) != look.body)
                {
                    beforeSkin[r][slot] = Unwounded(mats[slot]);
                }
            }
            else
            {
                beforeSkin[r] = Array.ConvertAll(mats, Unwounded);
            }
            mats[slot] = look.body;
            r.sharedMaterials = mats;
            shownFur = default;
        }
    }

    // The ape's fur colour (ApeColor) on a skin that takes it (furTint) and on what's worn that does.
    private void Tint()
    {
        if (colour == null && Time.unscaledTime >= colourLookAt)
        {
            colour = FindColour();
            if (colour == null)
            {
                colourLookAt = Time.unscaledTime + 1f;
            }
        }
        Color fur = colour != null ? colour.furColor : new Color(0.3f, 0.585f, 0.155f, 1f);
        if (fur == shownFur)
        {
            return;
        }
        shownFur = fur;
        if (furBlock == null)
        {
            furBlock = new MaterialPropertyBlock();
        }
        if (look != null && look.furTint)
        {
            foreach ((Renderer r, int slot) in furSlots)
            {
                if (r == null)
                {
                    continue;
                }
                r.GetPropertyBlock(furBlock, slot);
                furBlock.SetColor(CosmeticSkin.FurColor, fur);
                r.SetPropertyBlock(furBlock, slot);
            }
        }
        for (int i = 0; i < worn.Length; i++)
        {
            if (i == (int)CosmeticSlot.Skin)
            {
                continue;
            }
            foreach (GameObject go in worn[i])
            {
                if (go == null)
                {
                    continue;
                }
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(CosmeticSkin.FurColor))
                    {
                        continue;
                    }
                    r.GetPropertyBlock(furBlock);
                    furBlock.SetColor(CosmeticSkin.FurColor, fur);
                    r.SetPropertyBlock(furBlock);
                }
            }
        }
    }

    // The ApeColor that colours this ape.
    private ApeColor FindColour()
    {
        ApeColor found = GetComponentInParent<ApeColor>();
        if (found == null)
        {
            found = GetComponentInChildren<ApeColor>(true);
        }
        if (found != null)
        {
            return found;
        }
        foreach (ApeColor c in FindObjectsByType<ApeColor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.body != null && c.body.transform.IsChildOf(transform))
            {
                return c;
            }
            if (c.parts == null)
            {
                continue;
            }
            foreach (Renderer p in c.parts)
            {
                if (p != null && p.transform.IsChildOf(transform))
                {
                    return c;
                }
            }
        }
        return null;
    }

    // The eyes worn (their size, how far out, their material or texture), or the skin's.
    private void Eyes()
    {
        foreach ((Transform bone, Vector3 rest) in eyeBones)
        {
            if (bone != null)
            {
                bone.localScale = rest * eyeSize;
            }
        }
        if (Face != null)
        {
            Face.EyesOut = eyeOut;
        }
        if (eyes == null || eyeSlot < 0)
        {
            return;
        }
        Material[] mats = eyes.sharedMaterials;
        Material mat = look != null && look.eyes != null ? look.eyes : eyeMat;
        if (mat != null)
        {
            if (eyeBefore == null)
            {
                eyeBefore = mats[eyeSlot];
            }
            mats[eyeSlot] = mat;
            eyes.sharedMaterials = mats;
        }
        else if (eyeBefore != null)
        {
            mats[eyeSlot] = eyeBefore;
            eyes.sharedMaterials = mats;
            eyeBefore = null;
        }
        if (eyeBlock == null)
        {
            eyeBlock = new MaterialPropertyBlock();
        }
        eyes.GetPropertyBlock(eyeBlock, eyeSlot);
        if (eyeTex != null && mat == null)
        {
            eyeBlock.SetTexture(BaseMap, eyeTex);
        }
        else
        {
            eyeBlock.Clear();
        }
        eyes.SetPropertyBlock(eyeBlock, eyeSlot);
    }

    // A skin's effect on a part that's torn off.
    private bool TornFor(string fx)
    {
        if (body == null)
        {
            return false;
        }
        if (fx == "FX_Head" && body.IsTorn(ApePart.Head))
        {
            return true;
        }
        if (fx == "FX_Hand_L" && body.IsTorn(ApePart.ArmL))
        {
            return true;
        }
        return fx == "FX_Hand_R" && body.IsTorn(ApePart.ArmR);
    }

    // A part torn off: the skin's effects on it go, an arm's takes what's worn over it with it, and the head
    // takes what's worn on the head, face and mouth with it (onto the piece, or hidden) unless it was sawn
    // below all of it.
    private void OnTorn(ApePart part, GameObject piece)
    {
        foreach (GameObject go in worn[(int)CosmeticSlot.Skin])
        {
            if (go != null && TornFor(go.name))
            {
                go.SetActive(false);
            }
        }
        if (part == ApePart.ArmL || part == ApePart.ArmR)
        {
            TrimArms();
            return;
        }
        if (part != ApePart.Head)
        {
            return;
        }
        Dismemberment.Part p = body.Find(ApePart.Head);
        GillaWounds wounds = p != null && p.sawn && p.renderer != null ? GillaWounds.On(body) : null;
        GillaRip.Along along = wounds != null ? GillaRip.Along.Across(p.sawPlane, p.sawPlane.w) : default;
        foreach (CosmeticSlot slot in HeadSlots)
        {
            List<GameObject> list = worn[(int)slot];
            // Sawn through below everything worn there: it stays.
            if (wounds != null && list.TrueForAll(g => g == null || !wounds.PastCut(ApePart.Head, along, g.transform)))
            {
                continue;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null)
                {
                    continue;
                }
                if (piece != null)
                {
                    list[i].transform.SetParent(piece.transform, true);
                    Layer(list[i], piece.layer);
                    if (piece.TryGetComponent<TornPiece>(out TornPiece torn))
                    {
                        foreach (Renderer r in list[i].GetComponentsInChildren<Renderer>(true))
                        {
                            r.sharedMaterials = torn.Own(r.sharedMaterials);
                        }
                    }
                }
                else
                {
                    list[i].SetActive(false);
                }
            }
            if (piece != null)
            {
                list.Clear();
            }
        }
    }

    // The parts put back: what's worn shows again, and what went with a torn part is put on again.
    public void PutBack() // RECOVERY: kept public for project callers (private in the build)
    {
        for (int slot = 0; slot < worn.Length; slot++)
        {
            if (worn[slot].Count > 0)
            {
                foreach (GameObject go in worn[slot])
                {
                    if (go != null)
                    {
                        go.SetActive(true);
                    }
                }
                continue;
            }
            if (slot != (int)CosmeticSlot.Eyes && slot != (int)CosmeticSlot.Skin && ids[slot] != 0)
            {
                Put((CosmeticSlot)slot, ids[slot], true);
            }
        }
        TrimArms();
    }

    private static void Layer(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.allowOcclusionWhenDynamic = false;
        }
    }

    // The turn that puts something modelled upright onto a bone of the skin (its bind pose undone).
    public static Quaternion OnBone(SkinnedMeshRenderer skin, Transform bone)
    {
        int index = GillaSquish.IndexOf(skin.bones, bone);
        if (index < 0 || skin.sharedMesh == null)
        {
            return Quaternion.identity;
        }
        Matrix4x4 m = skin.sharedMesh.bindposes[index].inverse;
        return Quaternion.Inverse(m.rotation) * Quaternion.Inverse(skin.transform.localRotation);
    }

    public static Quaternion OnHead(SkinnedMeshRenderer skin, Transform head)
    {
        return OnBone(skin, head);
    }
}
