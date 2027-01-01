// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A body made from an ape (Make, Limp), what it is now (HeadNow, MiddleNow, FrontNow, ...), its box and weight
// (Measure, Weigh, WorldBox, OutByHead), its skeleton (CopySkeleton and its two local functions), what it wears
// (Wear, InWorn, TakeWorn, KnockOff), and its wounds (Woundable, Hurt, Surface, WorldOn, OnBody, Stab, Stain).
using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public partial class GillaCorpse
{
    // ---- made ---------------------------------------------------------------------------------------
    public static GillaCorpse Make(Dismemberment from, int id, byte torn, Vector3 velocity = default(Vector3), bool quiet = false)
    {
        using (MakeMark.Auto())
        {
            if (from == null)
            {
                return null;
            }
            // a body already here under that id that's been made (or torn in two) goes first
            GillaCorpse old = Find(id);
            if (old != null && (old.parts[0] != null || old.Ripped))
            {
                ClearBody(id);
            }
            GillaPull.Done(from);
            GillaSqueeze.Done(from, false);

            // what the message says is torn but isn't here yet is torn now (its piece only made when no part of
            // that body's already lying about)
            bool spawn = from.spawnPieces;
            foreach (ApePart p in Enum.GetValues(typeof(ApePart)))
            {
                if ((NetworkApe.TornBit(p) & torn) != 0 && !from.IsTorn(p))
                {
                    from.spawnPieces = spawn && !HasPart(id, p);
                    // RECOVERY: unsure — the tear's push is partly lost in the ISIL (up, up and a 0.8 random).
                    from.Tear(p, Vector3.up + Vector3.up + Random.insideUnitSphere * 0.8f);
                }
            }
            from.spawnPieces = spawn;

            GillaCorpse c;
            using (NewMark.Auto())
            {
                c = Find(id);
                if (c == null)
                {
                    c = Adopt(id);
                }
                if (c == null)
                {
                    c = New(id);
                }
            }

            GameObject go = c.gameObject;
            go.transform.SetPositionAndRotation(from.transform.position, from.transform.rotation);
            c.parts[0] = go.transform;
            c.MadeAt = Time.time;
            c.blood = from.bloodMaterial;
            c.tearSounds = from.tearSounds;
            c.dropSounds = from.dropSounds;
            GillaWounds w = from.GetComponent<GillaWounds>();
            if (w != null)
            {
                w.Finish();
                w.Holes(out c.holes, out c.holeWays, out c.holeSides, out c.holeCount);
            }

            Dictionary<SkinnedMeshRenderer, int> ids = new Dictionary<SkinnedMeshRenderer, int>();
            Dismemberment.Part[] fromParts = from.parts;
            for (int i = 0; i < fromParts.Length; i++)
            {
                Dismemberment.Part part = fromParts[i];
                if (part.renderer != null)
                {
                    ids[part.renderer] = (int)part.id + 1;
                }
            }

            using (SkeletonMark.Auto())
            {
                c.CopySkeleton(from, true);
            }

            Bounds bounds = default(Bounds);
            bool any = false;
            HashSet<SkinnedMeshRenderer> skinned = new HashSet<SkinnedMeshRenderer>();
            using (SkinsMark.Auto())
            {
                SkinnedMeshRenderer[] skins = from.GetComponentsInChildren<SkinnedMeshRenderer>();
                for (int i = 0; i < skins.Length; i++)
                {
                    SkinnedMeshRenderer smr = skins[i];
                    if (!smr.enabled) continue;
                    if (smr.name == "SonarGhost") continue;
                    if (smr.name == "SuitTrim") continue;
                    if (smr.GetComponentInParent<CosmeticToy>() != null) continue;
                    SkinnedMeshRenderer copy = c.CopySkin(smr);
                    // a skin the saw made is the wounds' own: the body keeps its own copy
                    if (w != null && w.MadeBySaw(copy.sharedMesh))
                    {
                        c.OwnMesh(copy);
                    }
                    skinned.Add(smr);
                    if (ids.TryGetValue(smr, out int slot))
                    {
                        c.parts[slot] = copy.transform;
                    }
                    else
                    {
                        c.Measure(smr, ref bounds, ref any);
                    }
                }
            }
            // the flesh at a saw's cut (what it left of a part) goes along as it is
            if (w != null)
            {
                foreach (SkinnedMeshRenderer flesh in w.SawnFleshSkins())
                {
                    SkinnedMeshRenderer loose = c.CopyLoose(flesh);
                    c.OwnMesh(loose);
                }
            }

            using (WearMark.Auto())
            {
                c.Wear(from, skinned);
            }

            using (PartsMark.Auto())
            {
                for (int k = 0; k < fromParts.Length; k++)
                {
                    Dismemberment.Part part = fromParts[k];
                    int i = (int)part.id + 1;
                    if (part.joint != null)
                    {
                        GameObject wound = new GameObject("Wound_" + part.id.ToString());
                        Transform wt = wound.transform;
                        wt.SetParent(go.transform, false);
                        wt.SetPositionAndRotation(part.joint.position, part.joint.rotation);
                        c.wounds[i] = wt;
                    }
                    if (part.stump != null)
                    {
                        GameObject stump = Instantiate(part.stump, part.stump.transform.position, part.stump.transform.rotation, go.transform);
                        stump.transform.localScale = part.stump.transform.lossyScale;
                        Transform[] all = stump.GetComponentsInChildren<Transform>(true);
                        for (int j = 0; j < all.Length; j++)
                        {
                            all[j].gameObject.layer = 2;
                        }
                        // RECOVERY: unsure — read as: shown when torn, unless it was sawn and burst
                        stump.SetActive(part.torn && (!part.sawn || !part.burst));
                        c.stumps[i] = stump;
                    }
                    if (part.sawn)
                    {
                        c.cutAcross[i] = part.sawPlane;
                        c.sawnParts |= 1 << i;
                    }
                    if (!part.torn && part.renderer != null && part.renderer.enabled && !any)
                    {
                        Vector3 center = go.transform.InverseTransformPoint(part.renderer.bounds.center);
                        bounds = new Bounds(center, Vector3.zero);
                        any = true;
                    }
                }
            }

            if (w != null && w.HasStumps)
            {
                c.Hurt.TakeStumps(w);
            }

            foreach (GameObject piece in from.TakePieces())
            {
                if (piece == null) continue;
                string name = piece.name;
                // RECOVERY: unsure — a sawn piece ("Sawn_...") is left lying loose as it is (the ISIL's branch is cut).
                if (name != null && name.StartsWith("Sawn_")) continue;
                int i;
                if (name == "Torn_Head") i = Part(ApePart.Head);
                else if (name == "Torn_ArmL") i = Part(ApePart.ArmL);
                else if (name == "Torn_ArmR") i = Part(ApePart.ArmR);
                else
                {
                    Destroy(piece);
                    continue;
                }
                if (c.parts[i] != null && c.parts[i] != piece.transform)
                {
                    Destroy(piece);
                    continue;
                }
                c.Keep(i, piece);
            }

            // the saw's open kerfs and the carve go along to the body's own wounds
            if (w != null)
            {
                GillaWounds sawable = c.Sawable;
                if (sawable != null)
                {
                    foreach ((int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3) k in (IEnumerable<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)>)w.OpenKerfs())
                    {
                        sawable.Kerf(k.Item1, k.Item2, k.Item3, k.Item4, k.Item5, k.Item6, true);
                    }
                }
            }
            if (w != null && w.Carved)
            {
                GillaWounds sawable = c.Sawable;
                if (sawable != null)
                {
                    sawable.CarveFrom(w);
                }
            }

            Vector3 spin = go.transform.right * Random.Range(-1f, 1f) * 3f + go.transform.forward * Random.Range(-1f, 1f) * 1.5f;
            if (spin.sqrMagnitude < 1f)
            {
                spin = go.transform.right * 2.5f;
            }
            using (WeighMark.Auto())
            {
                c.Weigh(bounds, velocity, spin);
            }
            c.OutByHead(from.transform.root);

            using (DoorsMark.Auto())
            {
                Rigidbody rb = go.GetComponent<Rigidbody>();
                c.outOfDoor = GillaDoor.OutOfSlabs(go.transform, c.WorldBox(), rb, out Vector3 outOf) ? outOf : Vector3.zero;
            }

            if (!quiet && (torn == 0 || velocity.sqrMagnitude > 0.25f))
            {
                using (NoiseMark.Auto())
                {
                    Vector3 at = go.transform.TransformPoint(bounds.center);
                    Sfx.Play(c.tearSounds, at, 1f, 0.7f, 0.9f);
                    if (c.blood != null)
                    {
                        Blood.Burst(at, Vector3.up, c.blood, 1f);
                    }
                }
            }

            for (int i = 1; i < 4; i++)
            {
                if (c.off[i])
                {
                    IgnorePart(c.box, c.parts[i]);
                }
            }
            c.CapsNow();
            TornPiece tp = go.AddComponent<TornPiece>();
            tp.dropSounds = c.dropSounds;
            TakeOnHookLate(id);
            GillaSquish.Carry(from, c);
            return c;
        }
    }

    // An ape gone limp (knocked out, not torn): its body laid down as it is, falling flat the way it went.
    public static GillaCorpse Limp(Dismemberment from, int id, Vector3 velocity, Vector3 way)
    {
        GillaSqueeze.Done(from, false);
        GillaCorpse c = New(id);
        All.Remove(c);
        GameObject go = c.gameObject;
        go.name = "Limp_" + id.ToString();
        go.transform.SetPositionAndRotation(from.transform.position, from.transform.rotation);
        c.parts[0] = go.transform;
        c.MadeAt = Time.time;
        c.dropSounds = from.dropSounds;

        Dictionary<SkinnedMeshRenderer, int> ids = new Dictionary<SkinnedMeshRenderer, int>();
        Dismemberment.Part[] fromParts = from.parts;
        for (int i = 0; i < fromParts.Length; i++)
        {
            if (fromParts[i].renderer != null)
            {
                ids[fromParts[i].renderer] = (int)fromParts[i].id + 1;
            }
        }

        c.CopySkeleton(from, false);
        Bounds bounds = default(Bounds);
        bool any = false;
        SkinnedMeshRenderer[] skins = from.GetComponentsInChildren<SkinnedMeshRenderer>();
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer smr = skins[i];
            if (!smr.enabled) continue;
            if (smr.name == "SonarGhost") continue;
            if (smr.GetComponentInParent<CosmeticToy>() != null) continue;
            if (ids.TryGetValue(smr, out int slot))
            {
                c.parts[slot] = c.skeleton[smr.transform];
            }
            else
            {
                c.Measure(smr, ref bounds, ref any);
            }
        }

        c.Weigh(bounds, velocity, Vector3.zero);
        c.OutByHead(from.transform.root);
        TornPiece tp = go.AddComponent<TornPiece>();
        tp.dropSounds = c.dropSounds;
        c.weights = go.GetComponentsInChildren<Rigidbody>();
        c.FallsFlat(way);
        return c;
    }

    public void FallsFlat(Vector3 way)
    {
        flatWay = Vector3.ProjectOnPlane(way, Vector3.up);
        flatWay = flatWay.sqrMagnitude > 0.0001f ? flatWay.normalized : Vector3.zero;
        flatTill = Time.time + 1.5f;
    }

    // Falling flat: its back turned to lie along the ground (and the way it went, when it's upright).
    private void FixedUpdate()
    {
        if (flatTill < 0f) return;
        if (flatTill < Time.time
            || !bones.TryGetValue("spine", out Transform spine)
            || !TryGetComponent(out Rigidbody rb)
            || rb.isKinematic)
        {
            flatTill = -1f;
            return;
        }
        Matrix4x4 bind = binds["spine"];
        Vector3 fwd = spine.TransformVector(bind.MultiplyVector(Vector3.forward)).normalized;
        Vector3 flat = Vector3.ProjectOnPlane(fwd, Vector3.up);
        if (fwd.y > 0.3f && flatWay != Vector3.zero)
        {
            flat = flatWay;
        }
        if (flat.sqrMagnitude < 0.0001f) return;
        Vector3 axis = Vector3.Cross(fwd, flat);
        if (axis.sqrMagnitude < 1e-06f) return;
        Vector3 dir = axis.normalized;
        float angle = Vector3.Angle(fwd, flat);
        rb.angularVelocity = dir * Mathf.Min(angle * Mathf.Deg2Rad * 6f, 5f);
    }

    // ---- what it is now -----------------------------------------------------------------------------
    public Dictionary<Transform, Transform> Skeleton
    {
        get { return skeleton; }
    }

    public Vector3 HeadNow
    {
        get
        {
            if (bones.TryGetValue("head", out Transform head) && head != null)
            {
                Matrix4x4 bind = binds["head"];
                // RECOVERY: unsure — the point in the head's bind space is lost in the ISIL (kept from before).
                return head.TransformPoint(bind.MultiplyPoint3x4(new Vector3(0f, -0.04f, 0.35f)));
            }
            return MiddleNow;
        }
    }

    public Vector3 MiddleNow
    {
        get
        {
            if (box != null)
            {
                return box.bounds.center;
            }
            return FirstPartAt();
        }
    }

    // The first part still on it (head, then arms), or where it is.
    private Vector3 FirstPartAt()
    {
        for (int i = 1; i < 4; i++)
        {
            if (!off[i] && parts[i] != null)
            {
                return PartAt(i);
            }
        }
        return transform.position;
    }

    // Where a part is: an arm's first link's weight, a part's weight, or the part.
    private Vector3 PartAt(int i)
    {
        Transform t = parts[i];
        if (t.TryGetComponent(out TornArm arm) && arm != null)
        {
            Transform link = arm.Link(0);
            if (link != null)
            {
                t = link;
            }
        }
        if (t.TryGetComponent(out Rigidbody rb) && rb != null)
        {
            return rb.worldCenterOfMass;
        }
        return t.position;
    }

    // How far a point is from what's coded (a part that's off: from it; else from the body).
    public float AwayFrom(int coded, Vector3 at)
    {
        int part = coded & PartOnly;
        if (part >= 1 && part <= 3 && off[part] && parts[part] != null)
        {
            return HowFar(part, at);
        }
        return Vector3.Distance(MiddleNow, at);
    }

    public Vector3 FrontNow
    {
        get
        {
            if (bones.TryGetValue("spine", out Transform spine))
            {
                Matrix4x4 bind = binds["spine"];
                Vector3 front = spine.TransformVector(bind.MultiplyVector(Vector3.down));
                if (front.magnitude > 1e-05f)
                {
                    return front.normalized;
                }
            }
            return transform.forward;
        }
    }

    public Vector3 HandNow(bool right)
    {
        if (bones.TryGetValue(right ? "hand_R" : "hand_L", out Transform hand))
        {
            return hand.position;
        }
        return MiddleNow;
    }

    public Vector3 GoingNow
    {
        get
        {
            if (TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
            {
                return rb.linearVelocity;
            }
            return Vector3.zero;
        }
    }

    public void Shove(Vector3 by)
    {
        Rigidbody[] all = weights;
        if (all == null) return;
        for (int i = 0; i < all.Length; i++)
        {
            Rigidbody rb = all[i];
            if (rb != null && !rb.isKinematic)
            {
                rb.AddForce(by, ForceMode.VelocityChange);
            }
        }
    }

    // ---- its box and weight -------------------------------------------------------------------------
    private void Measure(SkinnedMeshRenderer smr, ref Bounds bounds, ref bool any)
    {
        Mesh mesh = new Mesh();
        smr.BakeMesh(mesh, false);
        mesh.RecalculateBounds();
        foreach (Vector3 corner in Corners(mesh.bounds))
        {
            Vector3 p = transform.InverseTransformPoint(smr.transform.position + smr.transform.rotation * corner);
            if (!any)
            {
                bounds = new Bounds(p, Vector3.zero);
                any = true;
            }
            else
            {
                bounds.Encapsulate(p);
            }
        }
        Destroy(mesh);
    }

    private void Weigh(Bounds bounds, Vector3 velocity, Vector3 spin)
    {
        box = gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = Vector3.Max(bounds.extents * 2f * 0.85f, Vector3.one * 0.15f);
        Rigidbody rb = gameObject.AddComponent<Rigidbody>();
        rb.mass = 12f;
        rb.solverIterations = 20;
        rb.solverVelocityIterations = 8;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxDepenetrationVelocity = 3f;
        rb.linearVelocity = velocity;
        rb.angularVelocity = spin;
        IgnoreYou(box);
        Ragdoll(rb, velocity);
    }

    // Made with its middle inside something (a wall it was against): brought out on its head's side.
    private void OutByHead(Transform skip)
    {
        Vector3 middle = transform.TransformPoint(box.center);
        Vector3 to = GillaSlice.HeadsSide(HeadNow, middle, gameObject.layer, skip);
        Vector3 by = to - middle;
        if (by == Vector3.zero)
        {
            return;
        }
        transform.position = transform.position + by;
        if (TryGetComponent(out Rigidbody rb))
        {
            rb.position = transform.position;
        }
        BroughtOut++;
        LastBroughtOut = string.Format("{0}: its middle {1:0} cm out of what it was made in", name, by.magnitude * 100f);
    }

    // RECOVERY: private in the build; public kept for project callers (GillaDoorCut).
    public Bounds WorldBox()
    {
        Bounds b = new Bounds(transform.TransformPoint(box.center), Vector3.zero);
        for (int k = 0; k < 8; k++)
        {
            Vector3 c = box.center;
            Vector3 s = box.size;
            Vector3 corner = new Vector3(
                c.x + s.x * 0.5f * (((k * 2) & 2) - 1),
                c.y + s.y * 0.5f * ((k & 2) - 1),
                c.z + s.z * 0.5f * (((k >> 1) & 2) - 1));
            b.Encapsulate(transform.TransformPoint(corner));
        }
        return b;
    }

    // ---- its skeleton -------------------------------------------------------------------------------
    // The build's closure for CopySkeleton's local functions (<>c__DisplayClass202_0).
    private struct CopySkeletonScope
    {
        public Dismemberment from;
        public HashSet<Transform> wanted;
        public bool inside;
        public List<(GillaWoundBend made, Transform other, Matrix4x4 bind)> bends;
    }

    // The bones its skins hang from, copied (with what of the gore is inside it, when `inside`).
    private void CopySkeleton(Dismemberment from, bool inside = true)
    {
        CopySkeletonScope scope = new CopySkeletonScope();
        scope.from = from;
        scope.inside = inside;
        using (CopyMark.Auto())
        {
            scope.wanted = new HashSet<Transform>();
            SkinnedMeshRenderer[] skins = from.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer smr = skins[i];
                if (smr.name == "SonarGhost") continue;
                if (smr.name == "SuitTrim") continue;
                if (smr.GetComponentInParent<CosmeticToy>() != null) continue;
                CopySkeleton_Want(smr.transform, ref scope);
                Transform[] smrBones = smr.bones;
                for (int j = 0; j < smrBones.Length; j++)
                {
                    CopySkeleton_Want(smrBones[j], ref scope);
                }
                if (smr.sharedMesh == null) continue;
                Matrix4x4[] poses = smr.sharedMesh.bindposes;
                smrBones = smr.bones;
                for (int j = 0; j < smrBones.Length; j++)
                {
                    if (j >= poses.Length) break;
                    if (smrBones[j] != null)
                    {
                        binds[smrBones[j].name] = poses[j];
                    }
                }
            }
            GameObject root = new GameObject("Skeleton");
            root.layer = 2;
            Transform rootT = root.transform;
            rootT.SetParent(transform, false);
            rootT.localScale = from.transform.lossyScale;
            scope.bends = new List<(GillaWoundBend made, Transform other, Matrix4x4 bind)>();
            CopySkeleton_Copy(from.transform, rootT, ref scope);
            foreach ((GillaWoundBend made, Transform other, Matrix4x4 bind) bend in scope.bends)
            {
                Transform mapped = null;
                if (bend.other != null && skeleton != null)
                {
                    if (!skeleton.TryGetValue(bend.other, out mapped))
                    {
                        mapped = null;
                    }
                }
                bend.made.other = mapped;
                bend.made.bind = bend.bind;
                bend.made.Bend();
            }
        }
    }

    // <CopySkeleton>g__Want|202_0: a bone and what it hangs from (up to the ape) are wanted.
    private static void CopySkeleton_Want(Transform t, ref CopySkeletonScope scope)
    {
        while (t != null && t != scope.from.transform)
        {
            if (!scope.wanted.Add(t))
            {
                return;
            }
            t = t.parent;
        }
    }

    // <CopySkeleton>g__Copy|202_1: the wanted children of `src` copied under `dst`, and the gore's walls and
    // bones inside it ("GoreBone_...") copied as they are, when inside.
    private void CopySkeleton_Copy(Transform src, Transform dst, ref CopySkeletonScope scope)
    {
        foreach (Transform child in src)
        {
            if (child.name.StartsWith("GoreBone_")
                && child.TryGetComponent(out MeshFilter filter)
                && child.TryGetComponent(out MeshRenderer renderer))
            {
                // RECOVERY: unsure — read as: only inside, and only what's shown now
                if (scope.inside && child.gameObject.activeSelf)
                {
                    GameObject go = new GameObject(child.name);
                    go.layer = 2;
                    go.transform.SetParent(dst, false);
                    go.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                    go.transform.localScale = child.localScale;
                    Mesh mesh = filter.sharedMesh;
                    if (mesh != null && (mesh.name == "Gore_Wall" || mesh.name == "Gore_Bone"))
                    {
                        mesh = Instantiate(mesh);
                        mesh.name = "Corpse_Wall";
                    }
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer made = go.AddComponent<MeshRenderer>();
                    made.sharedMaterials = Copies(renderer.sharedMaterials);
                    made.shadowCastingMode = renderer.shadowCastingMode;
                    made.enabled = renderer.enabled;
                    if (child.TryGetComponent(out GillaWoundBend bend))
                    {
                        GillaWoundBend madeBend = go.AddComponent<GillaWoundBend>();
                        scope.bends.Add((madeBend, bend.other, bend.bind));
                    }
                }
                continue;
            }
            if (scope.wanted == null || !scope.wanted.Contains(child))
            {
                continue;
            }
            GameObject copy = new GameObject(child.name);
            copy.layer = 2;
            Transform t = copy.transform;
            t.SetParent(dst, false);
            t.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
            t.localScale = child.localScale;
            if (ApeFace.Held(child, out Vector3 heldPos, out Vector3 heldScale))
            {
                t.localPosition = heldPos;
                t.localScale = heldScale;
            }
            skeleton[child] = t;
            bones[child.name] = t;
            CopySkeleton_Copy(child, t, ref scope);
        }
    }

    // ---- what it wears ------------------------------------------------------------------------------
    // What the ape wears (CosmeticWearer.Worn) copied onto its bones as "Worn_..." things; what of it was
    // already copied as the body's own skins (`skinned`) isn't copied twice.
    private void Wear(Dismemberment from, HashSet<SkinnedMeshRenderer> skinned)
    {
        CosmeticWearer wearer = from.GetComponent<CosmeticWearer>();
        if (wearer == null)
        {
            return;
        }
        GameObject holder = new GameObject("Wearing");
        holder.SetActive(false);
        foreach (GameObject worn in wearer.Worn())
        {
            if (worn == null || !worn.activeInHierarchy) continue;
            if (worn.GetComponentInChildren<CosmeticToy>(true) != null) continue;
            if (worn.transform.parent == null) continue;
            if (!skeleton.TryGetValue(worn.transform.parent, out Transform onto)) continue;

            // all of it already the body's skins: nothing to copy
            SkinnedMeshRenderer[] its = worn.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool allSkinned = its.Length != 0;
            for (int i = 0; i < its.Length; i++)
            {
                allSkinned &= skinned != null && skinned.Contains(its[i]) || its[i].name == "SonarGhost";
            }
            Renderer[] drawn = worn.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < drawn.Length; i++)
            {
                allSkinned &= drawn[i] is SkinnedMeshRenderer;
            }
            if (allSkinned) continue;

            GameObject copy = Instantiate(worn, holder.transform);
            SkinnedMeshRenderer[] copied = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < copied.Length && i < its.Length; i++)
            {
                if (skinned != null && skinned.Contains(its[i]))
                {
                    DestroyImmediate(copied[i]);
                }
            }
            copy.name = "Worn_" + worn.name;
            Joint[] joints = copy.GetComponentsInChildren<Joint>(true);
            for (int i = 0; i < joints.Length; i++) DestroyImmediate(joints[i]);
            MonoBehaviour[] behaviours = copy.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = behaviours.Length - 1; i >= 0; i--) DestroyImmediate(behaviours[i]);
            Rigidbody[] rbs = copy.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++) DestroyImmediate(rbs[i]);
            Collider[] cols = copy.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) DestroyImmediate(cols[i]);
            Transform[] all = copy.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) all[i].gameObject.layer = 2;
            }
            // its own skins hang from the body's bones now
            SkinnedMeshRenderer[] left = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < left.Length; i++)
            {
                SkinnedMeshRenderer s = left[i];
                if (s == null) continue;
                if (s.name == "SonarGhost")
                {
                    DestroyImmediate(s.gameObject);
                    continue;
                }
                Transform[] src = s.bones;
                Transform[] mapped = new Transform[src.Length];
                for (int j = 0; j < src.Length; j++)
                {
                    if (src[j] != null && skeleton != null && skeleton.TryGetValue(src[j], out Transform m))
                    {
                        mapped[j] = m;
                    }
                }
                s.bones = mapped;
                if (s.rootBone != null && skeleton.TryGetValue(s.rootBone, out Transform root))
                {
                    s.rootBone = root;
                }
                s.updateWhenOffscreen = true;
            }
            copy.transform.SetParent(onto, false);
            copy.transform.SetLocalPositionAndRotation(worn.transform.localPosition, worn.transform.localRotation);
            copy.transform.localScale = worn.transform.localScale;
        }
        Destroy(holder);
    }

    // Whether t is (in) something it wears.
    private bool InWorn(Transform t)
    {
        while (t != null && t != transform)
        {
            if (t.name.StartsWith("Worn_"))
            {
                return true;
            }
            t = t.parent;
        }
        return false;
    }

    // A cut through c (along, body space): what c wears (and its skins that can't be cut) that's across the
    // cut on this half's side (sign) is knocked off.
    private void TakeWorn(GillaCorpse c, int sign, GillaRip.Along along, Vector3 velocity)
    {
        if (c.bones == null || !c.bones.TryGetValue("spine", out Transform spine))
        {
            return;
        }
        Vector3 n = c.WorldWay(along.n);
        Vector3 p = along.IsMiddle ? spine.position : c.WorldPoint(along.n * along.off);
        List<Transform> worn = new List<Transform>();
        Transform[] all = c.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name.StartsWith("Worn_")) worn.Add(all[i]);
        }
        SkinnedMeshRenderer[] skins = c.GetComponentsInChildren<SkinnedMeshRenderer>();
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer s = skins[i];
            if (s == null || !s.enabled || s.sharedMesh == null) continue;
            if (c.InWorn(s.transform)) continue;
            if (GillaRip.Cuttable(s.sharedMesh)) continue;
            worn.Add(s.transform);
        }
        Vector3 push = velocity * 0.6f + n * (sign * 1.3f);
        foreach (Transform t in worn)
        {
            if (t == null) continue;
            Bounds b = new Bounds(t.position, Vector3.zero);
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length != 0 && rs[0] != null)
            {
                b = rs[0].bounds;
            }
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] != null) b.Encapsulate(rs[i].bounds);
            }
            float d = Vector3.Dot(b.center - p, n);
            float reach = Mathf.Abs(n.x) * b.extents.x + Mathf.Abs(n.y) * b.extents.y + Mathf.Abs(n.z) * b.extents.z;
            // RECOVERY: unsure — read as: what the cut goes through is knocked off, once (by the half on the
            // side its middle is on).
            if (Mathf.Abs(d) >= reach) continue;
            int side = d >= 0f ? 1 : -1;
            if (side != sign) continue;
            KnockOff(t, push + Vector3.up * 1.6f);
        }
    }

    // Something it wore knocked off it: an "Off_..." thing of its own, its skins baked as they are, falling.
    private void KnockOff(Transform worn, Vector3 velocity)
    {
        if (worn == null)
        {
            return;
        }
        string wornName = worn.name;
        string bare = wornName.StartsWith("Worn_") ? wornName.Substring("Worn_".Length) : wornName;
        GameObject off = new GameObject("Off_" + bare);
        off.layer = 2;
        off.transform.SetPositionAndRotation(worn.position, worn.rotation);
        GillaWornOff gone = off.AddComponent<GillaWornOff>();
        gone.body = this;
        Renderer[] rs = worn.GetComponentsInChildren<Renderer>(true);
        int made = 0;
        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            Vector3 scale = r.transform.lossyScale;
            Mesh mesh;
            if (r is SkinnedMeshRenderer s)
            {
                if (s.sharedMesh == null) continue;
                mesh = new Mesh();
                mesh.name = "Corpse_Off_" + s.name;
                s.BakeMesh(mesh, true);
                gone.baked.Add(mesh);
                scale = Vector3.one;   // baked with its scale
            }
            else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && mf != null && mf.sharedMesh != null)
            {
                mesh = mf.sharedMesh;
            }
            else
            {
                continue;
            }
            GameObject piece = new GameObject(r.name);
            piece.layer = 2;
            piece.transform.SetParent(off.transform, false);
            piece.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            piece.transform.localScale = scale;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = piece.AddComponent<MeshRenderer>();
            mr.sharedMaterials = r.sharedMaterials;
            mr.shadowCastingMode = r.shadowCastingMode;
            made++;
        }
        Destroy(worn.gameObject);
        List<Collider> hull = made > 0 ? GillaLooseHull.Add(off.transform) : null;
        if (hull == null || hull.Count == 0)
        {
            Destroy(off);
            return;
        }
        foreach (Collider col in hull)
        {
            IgnoreYou(col);
        }
        Rigidbody rb = off.AddComponent<Rigidbody>();
        rb.mass = 0.4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.angularDamping = 0.5f;
        rb.linearVelocity = velocity + Random.insideUnitSphere * 0.8f;
        rb.angularVelocity = Random.insideUnitSphere * 7f;
    }

    // ---- its wounds ---------------------------------------------------------------------------------
    // It can be wounded: a whole body (not a half, not a limp one, not being torn, not chewed).
    public bool Woundable
    {
        get
        {
            if (Owner != Id || live || Ripped || ripping || Chewed)
            {
                return false;
            }
            return Has(0);
        }
    }

    private GillaWounds Hurt
    {
        get
        {
            if (hurtHere != null)
            {
                return hurtHere;
            }
            hurtHere = GillaWounds.OnBody(this, holes, holeWays, holeSides, holeCount);
            return hurtHere;
        }
    }

    public bool Surface(Vector3 at, float reach, out GoreSection section, out Vector3 world, out Vector3 body, out Vector3 normal, out float inside)
    {
        section = GoreSection.Torso;
        normal = Vector3.zero;
        body = Vector3.zero;
        world = Vector3.zero;
        inside = 0f;
        if (!Woundable)
        {
            return false;
        }
        return Hurt.Surface(at, reach, out section, out world, out body, out normal, out inside);
    }

    public Vector3 WorldOn(GoreSection section, Vector3 point)
    {
        if (Woundable)
        {
            return Hurt.WorldOn(section, point);
        }
        return point;
    }

    // A world point on the body as where it is on the bone it's nearest (in its bind space).
    public Vector3 OnBody(GoreSection section, Vector3 world)
    {
        if (!Woundable)
        {
            return world;
        }
        string name;
        if (section == GoreSection.Torso)
        {
            name = "spine";
        }
        else if (section == GoreSection.Head)
        {
            name = "head";
        }
        else
        {
            string side = section == GoreSection.ArmL ? "_L" : "_R";
            bones.TryGetValue("upperarm" + side, out Transform upper);
            bones.TryGetValue("lowerarm" + side, out Transform lower);
            string part = "upperarm";
            if (upper != null && lower != null)
            {
                Vector3 toLower = world - lower.position;
                Vector3 mid = upper.position + (lower.position - upper.position) * 0.5f;
                Vector3 toMid = world - mid;
                if (toMid.sqrMagnitude >= toLower.sqrMagnitude)
                {
                    part = "lowerarm";
                }
            }
            name = part + side;
        }
        return Hurt.OnBody(name, world);
    }

    public void Stab(GoreSection section, Vector3 point, float radius)
    {
        Stab(section, point, radius, false, false);
    }

    // A wound on it (now, or soon: with the next batch), and its holes kept as they are now.
    public void Stab(GoreSection section, Vector3 point, float radius, bool soon, bool burst)
    {
        if (!Woundable)
        {
            return;
        }
        GillaWounds hurt = Hurt;
        if (soon)
        {
            hurt.AddSoon(section, hurt.NearestSkin(section, point), radius, burst);
            return;
        }
        hurt.Add(section, hurt.NearestSkin(section, point), radius);
        hurt.Holes(out holes, out holeWays, out holeSides, out holeCount);
    }

    public void Stain(Vector3 at, float radius)
    {
        if (!Woundable)
        {
            return;
        }
        GillaBloodied bloodied = GillaBloodied.OnBody(gameObject);
        if (bloodied != null)
        {
            bloodied.Hit(at, radius, GillaSplatter.Stuff.Blood);
        }
    }

    public AudioClip[] DropSounds
    {
        get { return dropSounds; }
    }
}
