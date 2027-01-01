// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// Wears an ape's cosmetics: one per slot (CosmeticSlot), put on its bones; a skin swaps the fur, eyes and
// blood, can add suit pieces over the body and effects (FX_*) on its bones; a toy sits on the spine or in a
// hand. Your own ape wears what you're wearing (local: Cosmetics), others are told (Show / HoldToy).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticWearer : MonoBehaviour
{
    [Tooltip("Wears what you're wearing (Cosmetics), for your own ape; else whoever owns it calls Show.")]
    public bool local;
    [Tooltip("Wears only the skin (your first-person body).")]
    public bool skinOnly;
    private Dismemberment body;
    private SkinnedMeshRenderer skin;
    private SkinnedMeshRenderer eyes;
    private readonly List<(SkinnedMeshRenderer suit, Renderer under)> suits = new List<(SkinnedMeshRenderer, Renderer)>();
    private int eyeSlot = -1;
    private Transform headBone;
    private Transform spineBone;
    private Transform handL;
    private Transform handR;
    private Transform knucklesL;
    private Transform pinkieL;
    private Transform forearmL;
    private readonly byte[] ids = new byte[Cosmetics.Slots];
    private readonly List<GameObject>[] worn = new List<GameObject>[Cosmetics.Slots];
    private readonly List<Renderer> onHead = new List<Renderer>();
    private bool headChanged = true;
    private MaterialPropertyBlock eyeBlock;
    private MaterialPropertyBlock furBlock;
    private readonly List<(Transform bone, Vector3 rest)> eyeBones = new List<(Transform, Vector3)>();
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private readonly List<(Renderer r, int slot)> furSlots = new List<(Renderer, int)>();
    private readonly Dictionary<Renderer, Material[]> beforeSkin = new Dictionary<Renderer, Material[]>();
    private CosmeticSkin look;
    private Material eyeBefore;
    private Material bloodBefore;
    private Material eyeMat;
    private Texture2D eyeTex;
    private float eyeSize = 1f;
    private float eyeOut;
    private ApeColor colour;
    private float colourLookAt;
    private Color shownFur;
    private bool earsTucked;
    private CosmeticToy toy;
    private int toyState;
    private int toyBites;
    private int toyBitesShown;
    private int toyTwirlHand;
    private Transform toyLeft;
    private Transform toyRight;
    private Vector3 toyFromPos;
    private Quaternion toyFromRot;
    private Quaternion toyRest;
    private float toyHome;
    private float toyPop = 1f;
    private bool toyOnBody = true;
    private bool toyWasAway;
    private bool toyWasEaten;
    private GillaHotDog dog;
    private HandPoser fingersL;
    private HandPoser fingersR;
    // What's worn over the body that's been made without the arms when they're torn off (and its whole mesh).
    private readonly List<(SkinnedMeshRenderer smr, Mesh whole)> trims = new List<(SkinnedMeshRenderer, Mesh)>();
    private static readonly Dictionary<(Mesh, int), Mesh> armless = new Dictionary<(Mesh, int), Mesh>();
    // The skin-coloured parts of what's worn (Skin_*), in the fur's material with their own texture.
    private readonly Dictionary<Texture, Material> skinLooks = new Dictionary<Texture, Material>();
    private static readonly int FurMask = Shader.PropertyToID("_FurMask");
    private CosmeticSkin fittedTo;
    private static readonly List<Material> matsNow = new List<Material>();

    public ApeFace Face { get; private set; }

    private void Awake()
    {
        for (int i = 0; i < worn.Length; i++)
        {
            worn[i] = new List<GameObject>();
        }
        body = GetComponent<Dismemberment>();
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin == null)
            {
                foreach (Transform b in smr.bones)
                {
                    if (b != null && b.name == "head")
                    {
                        skin = smr;
                        break;
                    }
                }
            }
            Material[] mats = smr.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null)
                {
                    continue;
                }
                if (mats[m].name.Contains("Eye"))
                {
                    if (smr.name.Contains("Head"))
                    {
                        eyes = smr;
                        eyeSlot = m;
                    }
                }
                else
                {
                    furSlots.Add((smr, m));
                }
            }
        }
        if (skin != null)
        {
            foreach (Transform b in skin.bones)
            {
                if (b == null)
                {
                    continue;
                }
                if (b.name == "head") headBone = b;
                else if (b.name == "spine") spineBone = b;
                else if (b.name == "hand_L") handL = b;
                else if (b.name == "hand_R") handR = b;
                else if (b.name == "lowerarm_L") forearmL = b;
                else if (b.name == "index1_L") knucklesL = b;
                else if (b.name == "pinkie1_L") pinkieL = b;
                else if (b.name == "eye_L" || b.name == "eye_R") eyeBones.Add((b, b.localScale));
            }
        }
        Face = GetComponentInChildren<ApeFace>(true);
        if (Face == null)
        {
            Face = GetComponentInParent<ApeFace>();
        }
        if (body != null)
        {
            body.PartTorn += OnTorn;
            body.PartsReset += PutBack;
        }
        // Another player's ape: its hands close round the toy it holds (HandPoser.toyGrip).
        NetworkApe ape = GetComponentInParent<NetworkApe>(true);
        if (ape != null)
        {
            if (ape.fingersL != null && ape.fingersL.remote)
            {
                fingersL = ape.fingersL;
            }
            if (ape.fingersR != null && ape.fingersR.remote)
            {
                fingersR = ape.fingersR;
            }
        }
    }

    private void OnDestroy()
    {
        if (body != null)
        {
            body.PartTorn -= OnTorn;
            body.PartsReset -= PutBack;
        }
        foreach (Material m in skinLooks.Values)
        {
            if (m != null)
            {
                Gone(m);
            }
        }
    }

    private void Update()
    {
        if (!local)
        {
            return;
        }
        for (int slot = 0; slot < Cosmetics.Slots; slot++)
        {
            Put((CosmeticSlot)slot, Cosmetics.In((CosmeticSlot)slot));
        }
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb != null)
        {
            byte state = GillaToys.NetState;
            toyState = state & 3;
            toyBites = (state >> 2) & 63;
            toyLeft = nb.leftHand;
            toyRight = nb.rightHand;
        }
    }

    private void LateUpdate()
    {
        HideBack(backHidden != null ? backHidden() : (local && GillaBackpack.WornByYou));
        if (eyesBared != EyesBare)
        {
            BareEyes(EyesBare);
        }
        if (look != null)
        {
            KeepSkin();
        }
        KeepEars();
        foreach ((SkinnedMeshRenderer suit, Renderer under) in suits)
        {
            if (suit != null && under != null && suit.enabled != under.enabled)
            {
                suit.enabled = under.enabled;
            }
        }
        Tint();
        if (toy != null)
        {
            PoseToy(Time.deltaTime);
        }
    }

    public void Show(byte head, byte face)
    {
        Put(CosmeticSlot.Head, head);
        Put(CosmeticSlot.Face, face);
    }

    public void Show(byte[] bySlot)
    {
        for (int i = 0; i < bySlot.Length && i != Cosmetics.Slots; i++)
        {
            Put((CosmeticSlot)i, bySlot[i]);
        }
    }

    public byte In(CosmeticSlot slot)
    {
        return ids[(int)slot];
    }

    public IEnumerable<GameObject> Worn()
    {
        foreach (List<GameObject> list in worn)
        {
            foreach (GameObject go in list)
            {
                if (go != null)
                {
                    yield return go;
                }
            }
        }
    }

    // The top of what's worn on the head, in world height.
    public bool TopOfHead(out float top)
    {
        top = float.MinValue;
        if (headChanged)
        {
            headChanged = false;
            onHead.Clear();
            if (headBone != null)
            {
                foreach (GameObject go in Worn())
                {
                    if (go.transform.IsChildOf(headBone))
                    {
                        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r is MeshRenderer || r is SkinnedMeshRenderer)
                            {
                                onHead.Add(r);
                            }
                        }
                    }
                }
            }
        }
        foreach (Renderer r in onHead)
        {
            if (r != null && r.enabled && r.gameObject.activeInHierarchy)
            {
                Bounds b = r.bounds;
                top = Mathf.Max(top, b.center.y + b.extents.y);
            }
        }
        return float.MinValue < top;
    }

    // Something worn covers the eyes.
    public bool CoversEyes
    {
        get
        {
            for (int i = 0; i < ids.Length; i++)
            {
                if (OverTheEyes(CosmeticCatalog.Of(ids[i])))
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Worn over the eyes: anything on the face but what's clear of them, and glasses, goggles and the like.
    public static bool OverTheEyes(CosmeticCatalog.Entry e)
    {
        if (e == null)
        {
            return false;
        }
        if (e.slot == CosmeticSlot.Face && Array.IndexOf(ClearOfEyes, e.name) < 0)
        {
            return true;
        }
        return Array.Exists(OverEyes, w => e.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    // How bulky what's on the chest is (0 nothing, 1 a top or a suit, 2 the Santa jacket, 3 the snowman suit):
    // what a strap over it fits round (GillaHotBarrel).
    public int ChestBulk
    {
        get
        {
            CosmeticCatalog.Entry s = CosmeticCatalog.Of(ids[(int)CosmeticSlot.Skin]);
            if (s != null)
            {
                if (s.name == "SnowmanSuit")
                {
                    return 3;
                }
                if (s.name == "SantaJacket")
                {
                    return 2;
                }
            }
            if (look != null && (look.suitTrim != null || (look.suitMeshes != null && look.suitMeshes.Length != 0)))
            {
                return 1;
            }
            CosmeticCatalog.Entry b = CosmeticCatalog.Of(ids[(int)CosmeticSlot.Body]);
            if (b == null)
            {
                return 0;
            }
            return Array.IndexOf(ClearOfChest, b.name) < 0 ? 1 : 0;
        }
    }

    // Something worn shuts the mouth.
    private bool ShutsMouth
    {
        get
        {
            for (int i = 0; i < ids.Length; i++)
            {
                CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[i]);
                if (e != null && e.shutsMouth)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Where the toy is (bits 0-1: 0 on the body, 1 left hand, 2 right hand, 3 away; the rest the hot dog's
    // bites out of it), and the hands it can be in.
    public void HoldToy(int state, Transform left, Transform right)
    {
        toyState = state & 3;
        toyBites = state >> 2;
        toyLeft = left;
        toyRight = right;
    }

    public void Put(CosmeticSlot slot, byte id, bool again = false)
    {
        int s = (int)slot;
        // Your first-person body wears only what it sees (the body, back and skin).
        byte want = skinOnly && !FirstPersonSees(slot) ? (byte)0 : id;
        CosmeticCatalog.Entry e0 = CosmeticCatalog.Of(want);
        // What comes with a skin (wornWith) is only worn by it.
        byte newId = e0 != null && string.IsNullOrEmpty(e0.wornWith) ? want : (byte)0;
        if (ids[s] == newId && !again)
        {
            return;
        }
        ids[s] = newId;
        headChanged = true;
        if (Face != null)
        {
            Face.EyesCovered = !eyesBared && CoversEyes;
        }
        foreach (GameObject go in worn[s])
        {
            if (go != null)
            {
                Gone(go);
            }
        }
        worn[s].Clear();
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(newId);
        bool isToy = false;
        bool hat = false;
        switch (slot)
        {
            case CosmeticSlot.Head:
            case CosmeticSlot.Face:
                if (Face != null)
                {
                    Face.MouthShut = ShutsMouth;
                }
                if (slot == CosmeticSlot.Head)
                {
                    earsTucked = e != null && e.tucksEars;
                    KeepEars();
                    hat = true;
                }
                if (e == null)
                {
                    return;
                }
                break;
            case CosmeticSlot.Eyes:
                eyeTex = e != null ? e.eyeTexture : null;
                eyeMat = e != null ? e.eyeMaterial : null;
                eyeSize = e != null ? e.eyeScale : 1f;
                eyeOut = e != null ? e.eyeTurn : 0f;
                Eyes();
                return;
            case CosmeticSlot.Skin:
                Skin(e);
                if (ArmsOff)
                {
                    TrimArms();
                }
                return;
            case CosmeticSlot.Toy:
                toy = null;
                dog = null;
                toyTwirlHand = 0;
                ToyFingers(-1);
                CloseShown(null);
                isToy = true;
                break;
        }
        if (e == null || e.prefab == null || skin == null)
        {
            return;
        }
        // A skin that has its own (a hood) hides what would sit there.
        if (look != null && look.Hides(e.name))
        {
            return;
        }
        GameObject made = Instantiate(e.prefab);
        made.name = e.prefab.name;
        CosmeticToy madeToy = isToy ? made.GetComponent<CosmeticToy>() : null;
        Transform bone;
        if (madeToy != null && madeToy.onArm)
        {
            bone = forearmL;
        }
        else if (slot == CosmeticSlot.Body || slot == CosmeticSlot.Back || isToy)
        {
            bone = spineBone;
        }
        else
        {
            bone = headBone;
        }
        Attach(made, bone);
        // A skin that's taller on top (hatRise) lifts the hat.
        if (hat && look != null && look.hatRise != Vector3.zero && headBone != null)
        {
            made.transform.localPosition = OnBone(skin, headBone) * look.hatRise;
        }
        OnSkeleton(made);
        DressSkinParts(made);
        if (Face != null)
        {
            FaceFollow(Face, made);
        }
        worn[s].Add(made);
        if (isToy)
        {
            toy = made.GetComponent<CosmeticToy>();
            dog = made.GetComponent<GillaHotDog>();
            toyBitesShown = 0;
            toyRest = made.transform.localRotation;
            toyHome = 1f;
            toyOnBody = true;
        }
        // The head's, face's and mouth's go with a torn-off head.
        bool hide = body != null && body.IsTorn(ApePart.Head) && OnHead(slot);
        foreach (GameObject g in worn[s])
        {
            g.SetActive(!hide);
        }
        if (eyesBared && OverTheEyes(e))
        {
            foreach (GameObject g in worn[s])
            {
                if (g.activeSelf)
                {
                    g.SetActive(false);
                    hiddenEyes.Add(g);
                }
            }
        }
        shownFur = default;
        if (ArmsOff)
        {
            TrimArms();
        }
    }

    // What's worn follows the face (its mouth shapes move with the face's: ApeFace.Follow).
    private static void FaceFollow(ApeFace face, GameObject go)
    {
        if (face != null) face.Follow(go);
    }

    // What your own first-person body shows (the body, back and skin).
    private static bool FirstPersonSees(CosmeticSlot slot)
    {
        return slot == CosmeticSlot.Body || slot == CosmeticSlot.Back || slot == CosmeticSlot.Skin;
    }

    private bool ArmsOff
    {
        get { return body != null && (body.IsTorn(ApePart.ArmL) || body.IsTorn(ApePart.ArmR)); }
    }

    // What's worn over the body (that your first-person body sees) loses its triangles on a torn-off arm.
    private void TrimArms()
    {
        int off = body == null ? 0 : (body.IsTorn(ApePart.ArmL) ? 1 : 0) | (body.IsTorn(ApePart.ArmR) ? 2 : 0);
        trims.RemoveAll(t => t.smr == null);
        for (int s = 0; s < worn.Length; s++)
        {
            foreach (GameObject go in worn[s])
            {
                if (go == null || !FirstPersonSees((CosmeticSlot)s))
                {
                    continue;
                }
                foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (suits.Exists(x => x.suit == smr))
                    {
                        continue;
                    }
                    int i = trims.FindIndex(t => t.smr == smr);
                    Mesh want;
                    if (i < 0)
                    {
                        if (off == 0 || smr.sharedMesh == null)
                        {
                            continue;
                        }
                        trims.Add((smr, smr.sharedMesh));
                        want = Armless(trims[trims.Count - 1].whole, smr.bones, off);
                    }
                    else
                    {
                        want = off == 0 ? trims[i].whole : Armless(trims[i].whole, smr.bones, off);
                    }
                    if (smr.sharedMesh != want)
                    {
                        smr.sharedMesh = want;
                    }
                }
            }
        }
    }

    // The mesh without its triangles on the arms that are off (1 left, 2 right), made once and shared.
    private static Mesh Armless(Mesh whole, Transform[] bones, int off)
    {
        if (whole == null || !whole.isReadable)
        {
            return whole;
        }
        if (armless.TryGetValue((whole, off), out Mesh made) && made != null)
        {
            return made;
        }
        bool[] gone = new bool[bones.Length];
        bool any = false;
        for (int i = 0; i < bones.Length; i++)
        {
            for (Transform t = bones[i]; t != null; t = t.parent)
            {
                if (((off & 1) != 0 && t.name == "upperarm_L") || ((off & 2) != 0 && t.name == "upperarm_R"))
                {
                    gone[i] = true;
                    any = true;
                    break;
                }
            }
        }
        if (!any)
        {
            return whole;
        }
        BoneWeight[] w = whole.boneWeights;
        if (w.Length != whole.vertexCount)
        {
            return whole;
        }
        made = Instantiate(whole);
        made.name = whole.name + " (armless)";
        made.hideFlags = HideFlags.DontSave;
        List<int> keep = new List<int>();
        for (int sub = 0; sub < whole.subMeshCount; sub++)
        {
            int[] tris = whole.GetTriangles(sub);
            keep.Clear();
            for (int k = 2; k < tris.Length; k += 3)
            {
                if (OnArm(w[tris[k - 2]], gone) || OnArm(w[tris[k - 1]], gone) || OnArm(w[tris[k]], gone))
                {
                    continue;
                }
                keep.Add(tris[k - 2]);
                keep.Add(tris[k - 1]);
                keep.Add(tris[k]);
            }
            made.SetTriangles(keep, sub, false);
        }
        armless[(whole, off)] = made;
        return made;
    }

    private static bool OnArm(BoneWeight w, bool[] gone)
    {
        return w.boneIndex0 >= 0 && w.boneIndex0 < gone.Length && gone[w.boneIndex0];
    }

    // The skin-coloured parts of a cosmetic (Skin_*) drawn in the ape's fur material with their own texture,
    // tinted the ape's colour.
    private void DressSkinParts(GameObject go)
    {
        Material fur = null;
        foreach ((Renderer r, int slot) in furSlots)
        {
            if (r == null)
            {
                continue;
            }
            Material[] mats = r.sharedMaterials;
            if (slot < mats.Length && mats[slot] != null)
            {
                fur = mats[slot];
                break;
            }
        }
        if (fur == null)
        {
            return;
        }
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
            {
                continue;
            }
            if (!r.name.StartsWith("Skin_") || r.sharedMaterial == null)
            {
                continue;
            }
            Texture tex = r.sharedMaterial.mainTexture;
            if (tex == null)
            {
                continue;
            }
            if (!skinLooks.TryGetValue(tex, out Material m) || m == null || m.shader != fur.shader)
            {
                if (m != null)
                {
                    Gone(m);
                }
                m = new Material(fur);
                m.name = fur.name + " " + tex.name;
                m.mainTexture = tex;
                m.SetFloat(FurMask, 1f);
                if (colour == null)
                {
                    colour = FindColour();
                }
                m.SetColor(CosmeticSkin.FurColor, colour != null ? colour.furColor : new Color(0.3f, 0.585f, 0.155f, 1f));
                skinLooks[tex] = m;
            }
            r.sharedMaterial = m;
        }
    }

    private static void Gone(UnityEngine.Object go)
    {
        if (Application.isPlaying)
        {
            Destroy(go);
            return;
        }
        DestroyImmediate(go);
    }

    // A cosmetic rigged to its own copy of the skeleton (a "Bones" child) is moved onto the ape's bones.
    private void OnSkeleton(GameObject go)
    {
        Transform root = go.transform.Find("Bones");
        if (root == null || skin == null)
        {
            return;
        }
        Dictionary<string, Transform> byName = new Dictionary<string, Transform>();
        foreach (Transform b in skin.bones)
        {
            if (b != null && !byName.ContainsKey(b.name))
            {
                byName.Add(b.name, b);
            }
        }
        foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform[] bones = smr.bones;
            bool all = bones.Length != 0;
            for (int i = 0; i < bones.Length && all; i++)
            {
                all = bones[i] != null && bones[i].IsChildOf(root);
            }
            if (!all)
            {
                continue;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                if (byName.TryGetValue(bones[i].name, out Transform t) && t != null)
                {
                    bones[i] = t;
                }
            }
            smr.bones = bones;
            if (smr.rootBone != null && byName.TryGetValue(smr.rootBone.name, out Transform rt) && rt != null)
            {
                smr.rootBone = rt;
            }
            smr.updateWhenOffscreen = true;
        }
    }

    private void Attach(GameObject go, Transform bone)
    {
        if (bone == null)
        {
            Gone(go);
            return;
        }
        go.transform.SetParent(bone, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = OnBone(skin, bone);
        go.transform.localScale = Vector3.one;
        Layer(go, skin.gameObject.layer);
    }

    private void Skin(CosmeticCatalog.Entry e)
    {
        foreach (KeyValuePair<Renderer, Material[]> kv in beforeSkin)
        {
            if (kv.Key != null)
            {
                kv.Key.sharedMaterials = kv.Value;
            }
        }
        beforeSkin.Clear();
        if (body != null)
        {
            body.SetCaps();
        }
        foreach ((Renderer r, int slot) in furSlots)
        {
            if (r == null)
            {
                continue;
            }
            if (furBlock == null)
            {
                furBlock = new MaterialPropertyBlock();
            }
            r.GetPropertyBlock(furBlock, slot);
            furBlock.Clear();
            r.SetPropertyBlock(furBlock, slot);
        }
        if (eyes != null && eyeBefore != null)
        {
            Material[] mats = eyes.sharedMaterials;
            mats[eyeSlot] = eyeBefore;
            eyes.sharedMaterials = mats;
        }
        eyeBefore = null;
        if (body != null && bloodBefore != null)
        {
            body.bloodMaterial = bloodBefore;
        }
        bloodBefore = null;
        look = null;
        shownFur = default;
        suits.Clear();
        GameObject prefab = e != null ? e.prefab : null;
        CosmeticSkin info = prefab != null ? prefab.GetComponent<CosmeticSkin>() : null;
        // A skin that lifts the hat or hides things (or the one it replaces did): what's on the head goes on again.
        bool refit = (Refits(fittedTo) || Refits(info)) && !skinOnly;
        fittedTo = info;
        if (info == null || skin == null)
        {
            Eyes();
            if (refit)
            {
                Refit();
            }
            return;
        }
        look = info;
        if (refit)
        {
            Refit();
        }
        if (colour == null)
        {
            colour = FindColour();
        }
        KeepSkin();
        if (body != null && info.blood != null)
        {
            bloodBefore = body.bloodMaterial;
            body.bloodMaterial = info.blood;
        }
        Eyes();
        WearSuit(info);
        foreach (Transform fx in prefab.transform)
        {
            Transform bone;
            if (fx.name == "FX_Head") bone = headBone;
            else if (fx.name == "FX_Spine") bone = spineBone;
            else if (fx.name == "FX_Hand_L") bone = handL;
            else if (fx.name == "FX_Hand_R") bone = handR;
            else continue;
            if (bone == null)
            {
                continue;
            }
            GameObject go = Instantiate(fx.gameObject);
            go.name = fx.name;
            go.transform.SetParent(bone, false);
            go.transform.localPosition = OnBone(skin, bone) * fx.localPosition;
            go.transform.localRotation = OnBone(skin, bone) * fx.localRotation;
            go.transform.localScale = fx.localScale;
            Layer(go, skin.gameObject.layer);
            go.SetActive(!TornFor(fx.name));
            worn[(int)CosmeticSlot.Skin].Add(go);
        }
        // What comes with the skin (its wornWith cosmetics).
        foreach (CosmeticCatalog.Entry with in CosmeticCatalog.WornWith(e.name))
        {
            if (skinOnly && !FirstPersonSees(with.slot))
            {
                continue;
            }
            GameObject go = Instantiate(with.prefab);
            go.name = with.prefab.name;
            Transform bone = (with.slot == CosmeticSlot.Body || with.slot == CosmeticSlot.Back || with.slot == CosmeticSlot.Toy) ? spineBone : headBone;
            Attach(go, bone);
            worn[(int)CosmeticSlot.Skin].Add(go);
        }
    }

    // Worn over the eyes (when it isn't on the face).
    private static readonly string[] OverEyes = new string[] { "Glasses", "Goggles", "Shades", "Visor", "Mask" };
    // Worn on the face but clear of the eyes.
    private static readonly string[] ClearOfEyes = new string[] { "ClownNose", "RudolphNose", "CarrotNose", "ElfEars", "Blush" };
    // Worn on the body but clear of the chest (a strap fits over them).
    private static readonly string[] ClearOfChest = new string[] { "BowTie", "Necktie", "GoldChain", "IcedChain", "Scarf", "Bandana", "OGBadge", "DragonTail", "Diaper", "DuckFloat", "TangledLights", "Bandages" };
}
