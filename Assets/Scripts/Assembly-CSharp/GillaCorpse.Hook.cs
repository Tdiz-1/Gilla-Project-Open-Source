// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// GillaCorpse: shattering a part, skins of its own (CopyLoose / CopySkin / OwnMesh, the caps by joint), the
// ragdoll, cutting a part off (Cut, StumpFlesh, IsArms, BakedFlesh, OnSawnHead), making bodies (New, NewLive,
// Adopt), ripping in two (RipIt, RipSoon, PracticeRip, Apart, KeepBack, LetGoOn, Take) and grapple hooks
// (Hooks, HookOf, OnTheHook, OnAHook, OnHook, PutOnHook).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Fusion;
using UnityEngine;

public partial class GillaCorpse : MonoBehaviour
{
    // ---- shatter -------------------------------------------------------------------------------------
    // A part of the body blown to bits from `from` (world), pushed; seeded so every headset's the same.
    public void Shatter(ApePart which, Vector3 from, Vector3 push, int seed)
    {
        int i = (int)which + 1;
        if ((int)which > 2 || parts[i] == null || off[i])
        {
            return;
        }
        if (!parts[i].TryGetComponent<SkinnedMeshRenderer>(out SkinnedMeshRenderer skin) || !skin.enabled)
        {
            return;
        }
        // what the pieces mustn't knock about: the body itself and you
        List<Collider> notWith = new List<Collider>(GetComponentsInChildren<Collider>(true));
        GorillaLocomotion.Player you = GorillaLocomotion.Player.Instance;
        if (you != null)
        {
            notWith.AddRange(you.GetComponentsInChildren<Collider>(true));
        }
        if (which == ApePart.Head)
        {
            GillaSqueeze.AsSeen(null, this);
        }
        Material[] mats = skin.sharedMaterials;
        try
        {
            GillaShatter.Part(skin, mats, from, push, which == ApePart.Head ? 14 : 9, 0.012f, seed, dropSounds, notWith, blood, Vector3.zero, 0f, null, null, null);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogException(e);
        }
        if (which == ApePart.Head)
        {
            GillaSqueeze.PutBack();
        }
        off[i] = true;
        skin.enabled = false;
        parts[i] = null;
        CapsNow();
        // what goes with the part (gore bones, what it wears) goes with it
        if (limbs[i] != null)
        {
            foreach (Collider col in limbs[i])
            {
                if (col == null) continue;
                Transform t = col.transform;
                for (int k = t.childCount - 1; k >= 0; k--)
                {
                    if (GoesWith(t.GetChild(k)))
                    {
                        Destroy(t.GetChild(k).gameObject);
                    }
                }
            }
        }
        if (which == ApePart.Head)
        {
            foreach (Transform t in OnSawnHead())
            {
                Destroy(t.gameObject);
            }
        }
        if (limbs[i] != null)
        {
            for (int k = limbs[i].Count - 1; k >= 0; k--)
            {
                Collider col = limbs[i][k];
                if (col == null) continue;
                foreach (Joint j in col.gameObject.GetComponents<Joint>())
                {
                    DestroyImmediate(j);
                }
                if (col.gameObject.TryGetComponent<Rigidbody>(out Rigidbody rb))
                {
                    DestroyImmediate(rb);
                }
                DestroyImmediate(col);
            }
            limbs[i].Clear();
        }
        foreach (SkinnedMeshRenderer flesh in StumpFlesh(i))
        {
            if (hurtHere != null)
            {
                hurtHere.FleshGone(flesh.gameObject);
            }
            flesh.gameObject.SetActive(false);
            Destroy(flesh.gameObject);
        }
        Transform wound = wounds[i];
        if (wound == null)
        {
            return;
        }
        Sfx.Play(tearSounds, wound.position, 1f, 0.9f, 1.08f);
        if (blood != null)
        {
            Vector3 way = (Vector3.up + (wound.position - transform.position).normalized).normalized;
            Blood.Spray(wound, way, blood, 3f, 70, 4, 1f);
        }
    }

    public void Scratch(Vector3 at, Vector3 to, float width)
    {
        if (!Woundable) return;
        GillaBloodied bloodied = GillaBloodied.OnBody(gameObject);
        if (bloodied != null) bloodied.Scratch(at, to, width);
    }

    // ---- skins of its own ------------------------------------------------------------------------------
    // A skin not on the skeleton's bones (a loose one): drawn on an object of its own under the body, its bones
    // those of the skeleton it has.
    private SkinnedMeshRenderer CopyLoose(SkinnedMeshRenderer smr)
    {
        GameObject go = new GameObject(smr.name);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        SkinnedMeshRenderer copy = go.AddComponent<SkinnedMeshRenderer>();
        copy.sharedMesh = smr.sharedMesh;
        copy.sharedMaterials = Copies(smr.sharedMaterials);
        Transform[] src = smr.bones;
        Transform[] mapped = new Transform[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            if (src[i] != null)
            {
                skeleton.TryGetValue(src[i], out mapped[i]);
            }
        }
        copy.bones = mapped;
        if (smr.rootBone != null && skeleton.TryGetValue(smr.rootBone, out Transform root))
        {
            copy.rootBone = root;
        }
        copy.localBounds = smr.localBounds;
        copy.updateWhenOffscreen = true;
        copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return copy;
    }

    // A skin given a mesh of its own (the body's, which goes when it does).
    private void OwnMesh(SkinnedMeshRenderer r)
    {
        if (r == null || r.sharedMesh == null)
        {
            return;
        }
        Mesh own = Instantiate(r.sharedMesh);
        own.name = r.sharedMesh.name;
        r.sharedMesh = own;
        GillaOwnMeshes keeper = GetComponent<GillaOwnMeshes>();
        if (keeper == null)
        {
            keeper = gameObject.AddComponent<GillaOwnMeshes>();
        }
        keeper.meshes.Add(own);
    }

    // A skin of the ape copied onto the skeleton (its bone's copy draws it).
    private SkinnedMeshRenderer CopySkin(SkinnedMeshRenderer smr)
    {
        SkinnedMeshRenderer copy = skeleton[smr.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
        copy.sharedMesh = smr.sharedMesh;
        if (GillaWounds.IsCrushed(copy.sharedMesh))
        {
            // a dented mesh: its own copy, still dented
            OwnMesh(copy);
            GillaWounds.CrushedToo(copy.sharedMesh);
        }
        Transform[] src = smr.bones;
        Transform[] mapped = new Transform[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            if (src[i] != null)
            {
                skeleton.TryGetValue(src[i], out mapped[i]);
            }
        }
        copy.bones = mapped;
        copy.sharedMaterials = CapsByJoint(copy, Copies(Dismemberment.WithCaps(smr)));
        if (smr.rootBone != null && skeleton.TryGetValue(smr.rootBone, out Transform root))
        {
            copy.rootBone = root;
        }
        copy.localBounds = smr.localBounds;
        copy.updateWhenOffscreen = true;
        copy.shadowCastingMode = smr.shadowCastingMode;
        GillaSplatter.CarryOver(smr, copy);
        return copy;
    }

    // The skin's last material, when it's the joints' caps (or the flesh they're made from): kept, so the caps
    // over a joint open when the part's gone (CapsNow). A flesh one is given caps of its own first.
    private Material[] CapsByJoint(SkinnedMeshRenderer skin, Material[] mats)
    {
        if (skin == null || skin.sharedMesh == null)
        {
            return mats;
        }
        int last = skin.sharedMesh.subMeshCount - 1;
        if (last < 1 || mats == null || mats.Length != skin.sharedMesh.subMeshCount)
        {
            return mats;
        }
        Material caps = mats[last];
        if (caps == null)
        {
            return mats;
        }
        if (GillaWounds.IsCaps(caps))
        {
            GillaWounds.WoundsFrom(caps, mats);
            skin.sharedMesh = GillaWounds.SaysWhere(skin.sharedMesh);
            capsByJoint.Add(caps);
            return mats;
        }
        if (caps.name.Contains("Flesh"))
        {
            Material made = GillaWounds.CapCopy(caps, skin);
            if (GillaWounds.IsCaps(made))
            {
                capsMade.Add(made);
                mats = (Material[])mats.Clone();
                mats[last] = made;
                capsByJoint.Add(made);
            }
        }
        return mats;
    }

    // Caps another skin of the body drew (a worn one's, a sawn half's): kept with this body's, and opened as
    // they should be now.
    internal void TakeCaps(Material[] mats)
    {
        if (mats == null)
        {
            return;
        }
        bool any = false;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (GillaWounds.IsCaps(m) && !capsByJoint.Contains(m))
            {
                capsByJoint.Add(m);
                any = true;
            }
        }
        if (any)
        {
            CapsNow();
        }
    }

    // The caps over each joint whose part is gone opened.
    private void CapsNow()
    {
        if (capsByJoint.Count == 0)
        {
            return;
        }
        int open = 0;
        for (ApePart p = ApePart.Head; (int)p < 3; p++)
        {
            int i = (int)p + 1;
            if (off[i] || parts[i] == null)
            {
                open |= Dismemberment.CapBit(p);
            }
        }
        foreach (Material m in capsByJoint)
        {
            GillaWounds.CapsOpen(m, open);
        }
    }

    // ---- ragdoll ---------------------------------------------------------------------------------------
    private void Ragdoll(Rigidbody torso, Vector3 velocity)
    {
        Transform head = null;
        Transform upper = null;
        Transform lower = null;
        Transform hand = null;
        List<Collider> all = new List<Collider>();
        all.Add(box);

        if (Has(1) && !off[1] && (sawnParts & 2) == 0)
        {
            if (bones.TryGetValue("head", out head))
            {
                SphereCollider sphere = head.gameObject.AddComponent<SphereCollider>();
                Matrix4x4 bind = binds["head"];
                sphere.center = bind.MultiplyPoint(new Vector3(0f, -0.04f, 0.35f));
                sphere.radius = 0.08f;
                Limb(head, 4f, velocity);
                CharacterJoint headJoint = head.gameObject.AddComponent<CharacterJoint>();
                Swing(headJoint, torso, 25f, 40f, 40f);
                List<Collider> headList = new List<Collider>();
                headList.Add(sphere);
                limbs[1] = headList;
                all.Add(sphere);
            }
        }

        ValueTuple<ApePart, string>[] arms = new ValueTuple<ApePart, string>[2];
        arms[0] = new ValueTuple<ApePart, string>(ApePart.ArmL, "_L");
        arms[1] = new ValueTuple<ApePart, string>(ApePart.ArmR, "_R");
        for (int a = 0; a < arms.Length; a++)
        {
            int part = (int)arms[a].Item1 + 1;
            string side = arms[a].Item2;
            if (!Has(part)) continue;
            if (off[part]) continue;
            if (!bones.TryGetValue("upperarm" + side, out upper)) continue;
            if (!bones.TryGetValue("lowerarm" + side, out lower)) continue;
            if (!bones.TryGetValue("hand" + side, out hand)) continue;

            CapsuleCollider upperCap = Capsule(upper, lower.localPosition.magnitude, 0.034f);
            CapsuleCollider lowerCap = Capsule(lower, hand.localPosition.magnitude + 0.05f, 0.03f);
            Vector3 upperArm = lower.position - upper.position;
            Vector3 foreArm = hand.position - lower.position;
            Rigidbody upperRb = Limb(upper, 3f, velocity);
            Limb(lower, 2f, velocity);
            CharacterJoint shoulder = upper.gameObject.AddComponent<CharacterJoint>();
            Swing(shoulder, torso, 45f, 105f, 75f);
            HingeJoint elbow = lower.gameObject.AddComponent<HingeJoint>();
            elbow.connectedBody = upperRb;
            elbow.anchor = Vector3.zero;
            Vector3 axis = Vector3.Cross(upperArm, foreArm);
            if (axis.magnitude <= 1e-05f)
            {
                // RECOVERY: unsure — a straight arm bends about the body's forward x its length.
                axis = Vector3.Cross(foreArm, transform.forward);
            }
            elbow.axis = lower.InverseTransformDirection(axis.normalized);
            float bent = Vector3.Angle(upperArm, foreArm);
            elbow.useLimits = true;
            JointLimits limits = new JointLimits();
            limits.min = -bent;
            limits.max = 140f - bent;
            elbow.limits = limits;

            List<Collider> armList = new List<Collider>();
            armList.Add(upperCap);
            armList.Add(lowerCap);
            limbs[part] = armList;
            all.Add(upperCap);
            all.Add(lowerCap);
        }

        for (int i = 0; i < all.Count; i++)
        {
            IgnoreYou(all[i]);
            for (int k = i + 1; k < all.Count; k++)
            {
                Physics.IgnoreCollision(all[i], all[k]);
            }
        }
    }

    public static CapsuleCollider Capsule(Transform bone, float length, float radius)
    {
        CapsuleCollider capsule = bone.gameObject.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.center = new Vector3(0f, length * 0.5f, 0f);
        capsule.height = radius + radius + length;
        capsule.radius = radius;
        return capsule;
    }

    private static Rigidbody Limb(Transform bone, float mass, Vector3 velocity)
    {
        Rigidbody rb = bone.gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.6f;
        rb.maxDepenetrationVelocity = 3f;
        rb.linearVelocity = velocity;
        rb.solverIterations = 20;
        rb.solverVelocityIterations = 8;
        rb.maxAngularVelocity = 15f;
        rb.inertiaTensor = mass * 0.02f * Vector3.one;
        return rb;
    }

    public static void Swing(CharacterJoint j, Rigidbody to, float twist, float swing1, float swing2)
    {
        j.connectedBody = to;
        j.anchor = Vector3.zero;
        j.axis = Vector3.up;
        j.swingAxis = Vector3.right;
        j.lowTwistLimit = new SoftJointLimit { limit = -twist };
        j.highTwistLimit = new SoftJointLimit { limit = twist };
        j.swing1Limit = new SoftJointLimit { limit = swing1 };
        j.swing2Limit = new SoftJointLimit { limit = swing2 };
        j.enableProjection = true;
        j.projectionDistance = 0.06f;
    }

    private float LimbDistance(int part, Vector3 at)
    {
        if (limbs[part] != null)
        {
            float best = float.MaxValue;
            foreach (Collider col in limbs[part])
            {
                if (col != null)
                {
                    float d = Distance(col, at);
                    if (d < best)
                    {
                        best = d;
                    }
                }
            }
            return best;
        }
        return Distance(parts[part], at);
    }

    // ---- a part cut off ---------------------------------------------------------------------------------
    // The part's skin made a piece of its own (an arm: a TornArm; the head: a baked mesh), with its stump's flesh,
    // the gore and what it wears; its ragdoll bones go. The piece's transform.
    private Transform Cut(int part, SkinnedMeshRenderer skin)
    {
        string name = ((ApePart)(part - 1)).ToString();
        TornArm arm = null;
        if (part != 1)
        {
            Material[] mats = skin.sharedMaterials;
            Vector3 front = transform.forward;
            arm = TornArm.Make(skin, name, part == 2, mats, front, Vector3.zero, Vector3.zero);
        }
        Transform root = arm != null ? arm.transform : Baked(skin, name).transform;

        List<SkinnedMeshRenderer> flesh = StumpFlesh(part);
        foreach (SkinnedMeshRenderer f in flesh)
        {
            if (hurtHere != null)
            {
                hurtHere.FleshGone(f.gameObject);
            }
        }
        if (arm == null)
        {
            foreach (SkinnedMeshRenderer f in flesh)
            {
                BakedFlesh(f, root);
            }
        }
        else
        {
            arm.CutShort(flesh, ArmLeft(part));
        }
        skin.enabled = false;

        if (arm != null && ArmBones(part, out Transform upper, out Transform lower, out Transform hand))
        {
            for (int i = hand.childCount - 1; i >= 0; i--)
            {
                if (GoesWith(hand.GetChild(i)))
                {
                    GillaWoundBend.Settle(hand.GetChild(i), hand);
                    arm.TakeGore(hand.GetChild(i), hand);
                }
            }
        }

        if (limbs[part] != null)
        {
            foreach (Collider col in limbs[part])
            {
                if (col == null) continue;
                Transform t = col.transform;
                for (int i = t.childCount - 1; i >= 0; i--)
                {
                    if (!GoesWith(t.GetChild(i))) continue;
                    GillaWoundBend.Settle(t.GetChild(i), t);
                    if (arm != null)
                    {
                        arm.TakeGore(t.GetChild(i), t);
                    }
                    else
                    {
                        t.GetChild(i).SetParent(root, true);
                    }
                }
            }
            for (int i = limbs[part].Count - 1; i >= 0; i--)
            {
                Collider col = limbs[part][i];
                if (col == null) continue;
                GameObject go = col.gameObject;
                Joint[] joints = go.GetComponents<Joint>();
                for (int k = 0; k < joints.Length; k++)
                {
                    DestroyImmediate(joints[k]);
                }
                if (go.TryGetComponent<Rigidbody>(out Rigidbody rb))
                {
                    DestroyImmediate(rb);
                }
                DestroyImmediate(col);
            }
            limbs[part] = null;
        }
        if (part == 1)
        {
            // what the head wears, and its gore, go with it
            foreach (Transform t in OnSawnHead())
            {
                GillaWoundBend.Settle(t, null);
                t.SetParent(root, true);
            }
        }
        return root;
    }

    // The sawn stumps' flesh on the body that's that part's (the head's: not at a shoulder; an arm's: at its).
    private List<SkinnedMeshRenderer> StumpFlesh(int part)
    {
        List<SkinnedMeshRenderer> found = new List<SkinnedMeshRenderer>();
        SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer s = skins[i];
            if (s == null || s.name != "SawnFlesh" || s.sharedMesh == null)
            {
                continue;
            }
            Vector3 middle = s.sharedMesh.bounds.center;
            bool mine = part == 1 ? !ArmShoulder(middle, out Vector3 _) : IsArms((ApePart)(part - 1), middle);
            if (mine)
            {
                found.Add(s);
            }
        }
        return found;
    }

    // Whether a body-space point (a stump's middle) is at that arm's shoulder.
    internal bool IsArms(ApePart arm, Vector3 at)
    {
        string bone = arm == ApePart.ArmL ? "upperarm_L" : "upperarm_R";
        if (!binds.TryGetValue(bone, out Matrix4x4 bind))
        {
            return false;
        }
        if (!ArmShoulder(at, out Vector3 shoulder))
        {
            return false;
        }
        Vector3 joint = bind.inverse.MultiplyPoint3x4(Vector3.zero);
        return (joint - shoulder).sqrMagnitude < 1e-06f;
    }

    // A stump's flesh baked as it's posed, onto the cut-off piece; the skinned one goes.
    private void BakedFlesh(SkinnedMeshRenderer flesh, Transform piece)
    {
        GameObject baked = Baked(flesh, flesh.name);
        baked.transform.SetParent(piece, true);
        Mesh m = baked.GetComponent<MeshFilter>().sharedMesh;
        GillaRip.FleshChannels(m);
        m.SetUVs(5, flesh.sharedMesh.vertices);
        baked.GetComponent<MeshRenderer>().shadowCastingMode = flesh.shadowCastingMode;
        flesh.gameObject.SetActive(false);
        Destroy(flesh.gameObject);
    }

    // What rides on the head bone that goes with the head (gore, what it wears).
    private List<Transform> OnSawnHead()
    {
        List<Transform> found = new List<Transform>();
        if (limbs[1] != null)
        {
            return found;
        }
        if (bones.TryGetValue("head", out Transform head) && head != null)
        {
            foreach (Transform t in head)
            {
                if (GoesWith(t))
                {
                    found.Add(t);
                }
            }
        }
        return found;
    }

    private static bool GoesWith(Transform t)
    {
        return t.name.StartsWith("GoreBone_") || t.name.StartsWith("Worn_") || t.name.StartsWith("Cos_");
    }

    // ---- bodies made ---------------------------------------------------------------------------------
    private static GillaCorpse New(int id)
    {
        GameObject go = new GameObject("Corpse_" + id.ToString());
        go.layer = 2;
        GillaCorpse corpse = go.AddComponent<GillaCorpse>();
        corpse.Id = id;
        corpse.Owner = id;
        All.Add(corpse);
        return corpse;
    }

    // A live ape's parts (its body still walking about): kept under 300000 + its id until it dies (Adopt).
    private static GillaCorpse NewLive(int id)
    {
        GillaCorpse c = New(id + 300000);
        c.Owner = id;
        c.live = true;
        c.gameObject.name = "Parts_" + id.ToString();
        return c;
    }

    // A live ape's parts taken over by its body when it dies: re-keyed under its id.
    private static GillaCorpse Adopt(int id)
    {
        GillaCorpse c = Find(id + 300000);
        if (c == null)
        {
            return null;
        }
        c.Id = id;
        c.live = false;
        c.gameObject.name = "Corpse_" + id.ToString();
        BodyRekeyedStandIn(id + 300000, id);
        for (byte k = 1; k <= 3; k++)
        {
            if (c.off[k] && c.parts[k] != null && c.parts[k].TryGetComponent<GillaPieceId>(out GillaPieceId _))
            {
                GillaSlice.Name(c.parts[k].gameObject, new PieceKey(2, id, (byte)k, 1), null);
            }
        }
        return c;
    }

    // ---- ripped in two -------------------------------------------------------------------------------
    public bool RipsHere(Vector3 at, float reach)
    {
        if (Owner != Id || Ripped || !Has(0) || box == null)
        {
            return false;
        }
        float d = Distance(box, at);
        if (d >= reach)
        {
            return false;
        }
        for (int p = 1; p <= 3; p++)
        {
            if (parts[p] != null && !off[p] && LimbDistance(p, at) * RipBias < d)
            {
                return false;
            }
        }
        return true;
    }

    public Vector3 PlusX()
    {
        if (bones.TryGetValue("spine", out Transform spine) && spine != null)
        {
            Matrix4x4 bind = binds["spine"];
            return spine.TransformVector(bind.MultiplyVector(Vector3.right)).normalized;
        }
        return transform.right;
    }

    // ---- body space (rest pose: what its meshes are made in) ------------------------------------------
    public Vector3 WorldWay(Vector3 body)
    {
        if (bones.TryGetValue("spine", out Transform spine) && spine != null)
        {
            Matrix4x4 bind = binds["spine"];
            return spine.TransformVector(bind.MultiplyVector(body)).normalized;
        }
        return transform.TransformDirection(body).normalized;
    }

    public Vector3 WorldPoint(Vector3 body)
    {
        if (bones.TryGetValue("spine", out Transform spine) && spine != null)
        {
            Matrix4x4 bind = binds["spine"];
            return spine.TransformPoint(bind.MultiplyPoint3x4(body));
        }
        return transform.TransformPoint(body);
    }

    public static bool RipIt(PlayerRef by, int id, int seed, bool plusInRight, Quaternion rotRight, Quaternion rotLeft, bool inHands = true)
    {
        GillaCorpse c = Find(id);
        if (c == null || c.Owner != c.Id || c.Ripped || c.ripping || !c.Has(0))
        {
            return false;
        }
        seed = Mathf.Abs(seed) % 3;
        if (!inHands && !GillaRip.Ready)
        {
            return false;
        }
        using (RipMark.Auto())
        {
            Stopwatch clock = Stopwatch.StartNew();
            GillaPull.Done(c);
            GillaSqueeze.Done(c);
            Vector3 going = Vector3.zero;
            if (c.TryGetComponent<Rigidbody>(out Rigidbody rb) && !rb.isKinematic)
            {
                going = rb.linearVelocity;
            }
            Vector3 plusX = c.PlusX();
            GillaCorpse plus = c.MakeHalf(1, seed, going + plusX * 1.6f + Vector3.up * 0.5f);
            GillaCorpse minus = c.MakeHalf(-1, seed, going - plusX * 1.6f + Vector3.up * 0.5f);
            c.Apart(plus, minus, plusX);
            if (inHands)
            {
                // a hand holding a grapple hook holds no half
                if (!Hooks(by))
                {
                    Take(by, true, plusInRight ? plus : minus, rotRight);
                }
                Take(by, false, plusInRight ? minus : plus, rotLeft);
            }
            LastRipMs = clock.ElapsedMilliseconds;
        }
        return true;
    }

    // ---- grapple hooks -------------------------------------------------------------------------------
    // Whether that player's right hand holds a grapple hook (they're playing GRAPPLE).
    private static bool Hooks(PlayerRef by)
    {
        return HookOf(by.PlayerId) != null;
    }

    // That player's grapple hook (theirs while they're playing GRAPPLE), or null.
    private static GrappleHook HookOf(int by)
    {
        NetworkApe local = NetworkApe.Local;
        int mine = local != null ? local.Owner.PlayerId : PlayerRef.None.PlayerId;
        if (mine == by && local != null)
        {
            // RECOVERY: the build reads MonsterPlayer.Local's grapple field here; the project has none, so the
            // hook GrappleHook keeps for you stands in (GrappleHook.Of).
            GrappleHook yours = GrappleHook.Of(local);
            if (yours != null && yours.Has)
            {
                return yours;
            }
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.owner != by) continue;
            GrappleHook g = GrappleHook.Of(ape);
            if (g != null && g.Has)
            {
                return g;
            }
        }
        return null;
    }

    // Whether a hold is a body on a grapple hook (the right hand's, holding the body itself, not on a blade).
    private static bool OnTheHook((int, bool) who, Hold h)
    {
        if (!who.Item2 || h.part != 0 || h.blade || h.corpse == null)
        {
            return false;
        }
        return HookOf(who.Item1) != null;
    }

    private bool OnAHook()
    {
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && OnTheHook(kv.Key, kv.Value))
            {
                return true;
            }
        }
        return false;
    }

    // The body held on that hook, and where the hook's point is with it; null when there's none.
    public static GillaCorpse OnHook(GrappleHook hook, out Vector3 at)
    {
        at = Vector3.zero;
        if (holds.Count == 0 || hook == null)
        {
            return null;
        }
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            Hold h = kv.Value;
            if (!OnTheHook(kv.Key, h) || HookOf(kv.Key.Item1) != hook || h.corpse == null)
            {
                continue;
            }
            Transform thing = h.corpse.Thing(0);
            if (thing == null)
            {
                continue;
            }
            at = thing.position - hook.Point.rotation * h.pos;
            return h.corpse;
        }
        return null;
    }

    // The body held on that hook put where the hook's point has it (each frame the hook moves).
    public static void PutOnHook(GrappleHook hook)
    {
        if (holds.Count == 0 || hook == null)
        {
            return;
        }
        Transform point = hook.Point;
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            Hold h = kv.Value;
            if (!OnTheHook(kv.Key, h) || HookOf(kv.Key.Item1) != hook || h.corpse == null)
            {
                continue;
            }
            Transform thing = h.corpse.Thing(0);
            if (thing == null)
            {
                continue;
            }
            h.corpse.HeadOn(true);
            Quaternion turn = point.rotation;
            thing.SetPositionAndRotation(point.position + turn * h.pos + h.corpse.holdSeam, turn * h.rot);
        }
    }

    // ---- ripped in two, a bit at a time ----------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshRips()
    {
        blastRips.Clear();
    }

    // Whether a blast may rip a body now: a few at most in a while (always in a round's hunt).
    private static bool PileUpRip()
    {
        GillaModeRound round = GillaModeRound.Current;
        if (round != null && round.Live && round.Phase == 1)
        {
            return true;
        }
        float now = Time.time;
        blastRips.RemoveAll(t => now - t > RipWindow);
        if (blastRips.Count > RipsAtOnce - 1)
        {
            return false;
        }
        blastRips.Add(now);
        return true;
    }

    // A body ripped in two by a blast: one half now, the other a moment later (GillaWounds.Later).
    public static void RipSoon(int id, int seed)
    {
        GillaCorpse c = Find(id);
        if (c == null || c.Owner != c.Id || c.Ripped || c.ripping || !c.Has(0))
        {
            return;
        }
        seed = Mathf.Abs(seed) % 3;
        if (!GillaRip.Ready || !PileUpRip())
        {
            return;
        }
        Stopwatch clock = Stopwatch.StartNew();
        Vector3 going = Vector3.zero;
        if (c.TryGetComponent<Rigidbody>(out Rigidbody rb) && !rb.isKinematic)
        {
            going = rb.linearVelocity;
        }
        Vector3 plusX = c.PlusX();
        c.ripping = true;
        foreach (Rigidbody body in c.GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = true;
        }
        GillaCorpse plus;
        using (RipMark.Auto())
        {
            plus = c.MakeHalf(1, seed, going + plusX * 1.6f + Vector3.up * 0.5f);
        }
        List<(Rigidbody rb, Vector3 going, Vector3 spin)> kept = plus.KeepBack();
        float first = clock.ElapsedMilliseconds;
        GillaWounds.Later(() =>
        {
            if (c == null || plus == null)
            {
                if (c != null) c.CutGivenUp();
                return;
            }
            using (RipMark.Auto())
            {
                clock.Restart();
                GillaCorpse minus = c.MakeHalf(-1, seed, going - plusX * 1.6f + Vector3.up * 0.5f);
                plus.LetGoOn(kept);
                c.Apart(plus, minus, plusX);
                LastRipMs = Mathf.Max(first, clock.ElapsedMilliseconds);
            }
        });
    }

    // The warm-up's practice body ripped in two where it stands (down its middle, no blood seed).
    public static void PracticeRip(GillaCorpse c)
    {
        if (c == null)
        {
            return;
        }
        Vector3 plusX = c.PlusX();
        GillaCorpse plus = c.MakeHalf(1, 7, Vector3.zero, GillaRip.Along.Middle);
        GillaCorpse minus = c.MakeHalf(-1, 7, Vector3.zero, GillaRip.Along.Middle);
        c.Apart(plus, minus, plusX);
    }

    // The two halves pulled apart: kept off each other, hollowed, then (a moment later) strands between them,
    // the tear's sounds and blood.
    private void Apart(GillaCorpse plus, GillaCorpse minus, Vector3 plusX)
    {
        Vector3 middle = box != null ? box.bounds.center : transform.position;
        Collider[] plusCols = plus.GetComponentsInChildren<Collider>();
        for (int i = 0; i < plusCols.Length; i++)
        {
            Collider[] minusCols = minus.GetComponentsInChildren<Collider>();
            for (int k = 0; k < minusCols.Length; k++)
            {
                Physics.IgnoreCollision(plusCols[i], minusCols[k]);
            }
        }
        Hollow(plus, minus);
        ripping = false;
        // RECOVERY: unsure — the build's height when there's no box isn't readable (1 here).
        float tall = box != null ? box.bounds.extents.y + box.bounds.extents.y : 1f;
        float scale = transform.lossyScale.y;
        Material spilt = blood;
        AudioClip[] tears = tearSounds;
        GillaWounds.Later(() =>
        {
            if (plus == null || minus == null)
            {
                return;
            }
            GillaStrands.Between(plus.transform, minus.transform, middle, plusX, Vector3.up, scale, tall * 0.09f, 30, tall * 0.34f);
            GillaSplatter.Around(middle, 1.6f, null);
            Sfx.Play(tears, middle, 1f, 0.62f, 0.72f);
            Sfx.Play(tears, middle, 0.9f, 0.85f, 1f);
            GillaGoreAssets gore = GillaContent.Load<GillaGoreAssets>("GillaGore");
            if (gore != null)
            {
                Sfx.Play(gore.punchSounds, middle, 0.8f, 0.8f, 0.9f);
            }
            if (spilt == null)
            {
                return;
            }
            Blood.Burst(middle, Vector3.up, spilt, 1.6f);
            (GillaCorpse half, Vector3 way)[] sides = new (GillaCorpse, Vector3)[]
            {
                (plus, -plusX),
                (minus, plusX),
            };
            for (int i = 0; i < sides.Length; i++)
            {
                Transform anchor = new GameObject("BloodAnchor").transform;
                anchor.SetParent(sides[i].half.transform, false);
                anchor.position = middle;
                Blood.Spray(anchor, (sides[i].way + Vector3.up * 0.5f).normalized, spilt, 3.5f, 90, 5, 1f);
            }
        });
    }

    // The half kept still and unseen until its other half's made (LetGoOn): what each of its bodies was doing.
    private List<(Rigidbody, Vector3, Vector3)> KeepBack()
    {
        keptBack = true;
        List<(Rigidbody, Vector3, Vector3)> kept = new List<(Rigidbody, Vector3, Vector3)>();
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
        {
            kept.Add((rb, rb.linearVelocity, rb.angularVelocity));
            rb.isKinematic = true;
        }
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            r.enabled = false;
        }
        return kept;
    }

    private void LetGoOn(List<(Rigidbody rb, Vector3 going, Vector3 spin)> kept)
    {
        keptBack = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            r.enabled = true;
        }
        if (kept == null)
        {
            return;
        }
        foreach ((Rigidbody rb, Vector3 going, Vector3 spin) k in kept)
        {
            if (k.rb == null) continue;
            k.rb.isKinematic = false;
            k.rb.linearVelocity = k.going;
            k.rb.angularVelocity = k.spin;
        }
    }

    // A half put in a player's hand as it's held (by its middle, turned so).
    private static void Take(PlayerRef by, bool right, GillaCorpse half, Quaternion rot)
    {
        Vector3 center = half.box != null ? half.box.center : Vector3.zero;
        Vector3 offset = rot * center;
        HoldIt(by, right, half.Id, 0, -offset, rot);
        Transform hand = Hand(by.PlayerId, right);
        if (hand != null)
        {
            half.holdSeam = half.transform.position - (hand.position + hand.rotation * -offset);
        }
    }

    // ---- stand-ins for build members other scripts don't have yet ---------------------------------------
    // RECOVERY: stand-in for MonsterPlayer.BodyRekeyed(from, to) (the build tells MonsterPlayer a live ape's
    // parts are now its body's); MonsterPlayer has no such member in the project yet.
    private static void BodyRekeyedStandIn(int from, int to)
    {
    }
}
