// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A body's halves (MakeHalf, CopyBones, AddBone, AddInside, ArmStump, Hollow), torn parts kept or dropped
// (Torn, HasPart, Keep, Drop), the body's own copies of its looks (Copies, Own, HalfFur, Torn(mats),
// WoundedOwn, Baked), what it doesn't collide with (IgnorePart, IgnoreYou), and bodies going (Clear,
// ClearBody, ClearAll, ClearHunts, Gone, OnDestroy, Find).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaCorpse
{
    // ---- halves ------------------------------------------------------------------------------------------
    // A half cut down the body's middle.
    private GillaCorpse MakeHalf(int sign, int seed, Vector3 velocity)
    {
        return MakeHalf(sign, seed, velocity, GillaRip.Along.Middle);
    }

    // A half cut along the plane (sign: which side of it), its meshes the body's cut there.
    private GillaCorpse MakeHalf(int sign, int seed, Vector3 velocity, GillaRip.Along along)
    {
        using (HalfMark.Auto())
        {
            // the holes in it (its crush/stab wounds), so its bones are cut with them
            if (hurtHere != null)
            {
                hurtHere.Holes(out holes, out holeWays, out holeSides, out holeCount);
            }
            float into = Mathf.Min(Vector3.Dot(velocity, outOfDoor), 0f);
            int halfId = Id + (sign > 0 ? 100000 : 200000);
            // a half already made with that id goes first
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (All[i] != null && All[i].Id == halfId)
                {
                    Gone(i);
                }
            }
            GillaCorpse half = New(halfId);
            half.Owner = Id;
            half.goneAt = goneAt;
            half.MadeAt = Time.time;
            half.blood = blood;
            half.tearSounds = tearSounds;
            half.dropSounds = dropSounds;
            GameObject go = half.gameObject;
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            half.parts[0] = go.transform;
            half.CopyBones(this, sign, seed, along);
            Array.Copy(cutAcross, half.cutAcross, 4);
            if ((sawnParts & 2) != 0)
            {
                half.sawnParts |= 2;
            }
            Vector3 vel = velocity - outOfDoor * into;
            half.TakeWorn(this, sign, along, vel);
            GillaGoreAssets gore = GillaContent.Load<GillaGoreAssets>("GillaGore");
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>();
            GillaRip.Half headCut = null;
            GillaRip.Half bodyCut = null;
            Bounds local = default;
            bool any = false;
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer r = skins[i];
                if (!r.enabled || r.sharedMesh == null) continue;
                if (InWorn(r.transform)) continue;
                if (r.name == "SawnFlesh")
                {
                    // a saw cut's own flesh: whole to the side it's on (an arm's at its shoulder)
                    Vector3 at = r.sharedMesh.bounds.center;
                    if (ArmShoulder(at, out Vector3 shoulder)) at = shoulder;
                    int side = along.In(at).x < 0f ? -1 : 1;
                    if (side == sign)
                    {
                        half.OwnMesh(half.CopyLoose(r));
                    }
                    continue;
                }
                bool isHead = r.name.EndsWith("Head");
                bool armL = r.name.EndsWith("ArmL");
                bool armR = r.name.EndsWith("ArmR");
                if (armL || armR)
                {
                    // an arm goes whole with the half its shoulder's on
                    int part = armL ? 2 : 3;
                    Vector3 at;
                    if (binds.TryGetValue(armL ? "upperarm_L" : "upperarm_R", out Matrix4x4 bind))
                    {
                        at = bind.inverse.MultiplyPoint3x4(Vector3.zero);
                    }
                    else
                    {
                        at = r.sharedMesh.bounds.center;
                    }
                    int side = along.In(at).x < 0f ? -1 : 1;
                    if (side == sign)
                    {
                        half.parts[part] = half.CopySkin(r).transform;
                        half.ArmStump(this, part);
                    }
                    continue;
                }
                if (!GillaRip.Cuttable(r.sharedMesh)) continue;
                GillaRip.Half cut = GillaRip.Cut(r.sharedMesh, sign, seed, along);
                // RECOVERY: unsure — the build has no null check here (a null cut would throw); kept so one
                // uncuttable skin doesn't lose the whole half.
                if (cut == null || cut.skin == null) continue;
                SkinnedMeshRenderer copy = half.CopySkin(r);
                copy.sharedMesh = cut.skin;
                copy.sharedMaterials = half.Torn(r.sharedMaterials);
                copy.localBounds = cut.skin.bounds;
                if (isHead)
                {
                    half.parts[1] = copy.transform;
                    headCut = cut;
                }
                else
                {
                    Mesh baked = new Mesh();
                    copy.BakeMesh(baked, false);
                    baked.RecalculateBounds();
                    foreach (Vector3 corner in Corners(baked.bounds))
                    {
                        Vector3 p = go.transform.InverseTransformPoint(copy.transform.position + copy.transform.rotation * corner);
                        if (any)
                        {
                            local.Encapsulate(p);
                        }
                        else
                        {
                            local = new Bounds(p, Vector3.zero);
                            any = true;
                        }
                    }
                    Destroy(baked);
                    bodyCut = cut;
                }
                if (cut.inside != null && gore != null)
                {
                    half.AddInside(cut, copy, isHead ? "head" : "spine", gore);
                }
            }

            // the bones in it, cut along the same plane (made off the main thread: AddBone puts them on)
            if (gore != null && gore.pieces != null)
            {
                for (int i = 0; i < gore.pieces.Length; i++)
                {
                    GillaGoreAssets.Piece piece = gore.pieces[i];
                    if (piece.section == GoreSection.ArmL || piece.section == GoreSection.ArmR) continue;
                    if (piece.mesh == null || piece.material != gore.bone) continue;
                    GillaRip.Half cut = piece.section == GoreSection.Head ? headCut : bodyCut;
                    if (cut == null) continue;
                    if (!half.bones.TryGetValue(piece.bone, out Transform on)) continue;
                    if (!half.binds.TryGetValue(piece.bone, out Matrix4x4 bind)) continue;
                    int count = holes != null ? holeCount : 0;
                    var made = GillaRip.Bones(piece.mesh, piece.gone, 0.0045f, sign, seed, holes, holeWays, holeSides, count, cut.middle, cut.across, along);
                    half.coming.Add((made, on, bind, piece.mesh.name, piece.material));
                }
            }

            half.box = go.AddComponent<BoxCollider>();
            half.box.center = local.center;
            half.box.size = Vector3.Max(local.size * 0.85f, Vector3.one * 0.1f);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 7f;
            rb.solverIterations = 20;
            rb.solverVelocityIterations = 8;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.maxDepenetrationVelocity = 3f;
            rb.linearVelocity = vel;
            rb.angularVelocity = go.transform.forward * (float)sign * 2.5f + go.transform.right * UnityEngine.Random.Range(-1f, 1f);
            IgnoreYou(half.box);
            half.Ragdoll(rb, vel);
            for (int i = 0; i < 3; i++)
            {
                if (off[i + 1])
                {
                    IgnorePart(half.box, parts[i + 1]);
                }
            }
            TornPiece torn = go.AddComponent<TornPiece>();
            torn.dropSounds = dropSounds;
            // the half is a piece the slicers know (Body, its id, part 0)
            GillaSlice.Name(go, new PieceKey(PieceKey.Body, halfId, 0, 1), half);
            // a carve in the body goes on in its half
            if (hurtHere != null && hurtHere.Carved)
            {
                GillaWounds w = half.Hurt;
                if (w != null)
                {
                    w.CarveFrom(hurtHere);
                }
            }
            return half;
        }
    }

    // Whether a point (body space) is on an arm, and its shoulder: nearer an arm's line (shoulder, elbow,
    // past the hand) than the head's, at an end of the shoulders' line.
    private bool ArmShoulder(Vector3 at, out Vector3 shoulder)
    {
        shoulder = at;
        if (!binds.TryGetValue("upperarm_L", out Matrix4x4 upL) || !binds.TryGetValue("upperarm_R", out Matrix4x4 upR))
        {
            return false;
        }
        Vector3 l = upL.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 r = upR.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 across = r - l;
        float sq = Vector3.Dot(across, across);
        // RECOVERY: unsure — the least squared shoulder width is a float constant the build reads from its
        // data (not resolved); a tiny one is used.
        if (sq < 1e-6f)
        {
            return false;
        }
        float t = Vector3.Dot(at - l, across) / sq;
        if (t > 0.25f && t < 0.75f)
        {
            return false;
        }
        bool left = t <= 0.25f;
        string side = left ? "_L" : "_R";
        Vector3 top = left ? l : r;
        if (!binds.TryGetValue("head", out Matrix4x4 headBind)
            || !binds.TryGetValue("lowerarm" + side, out Matrix4x4 lowBind)
            || !binds.TryGetValue("hand" + side, out Matrix4x4 handBind))
        {
            return false;
        }
        Vector3 head = headBind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 elbow = lowBind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 hand = handBind.inverse.MultiplyPoint3x4(Vector3.zero);
        // RECOVERY: unsure — the head's line runs 0.3 along a direction the build gets from a call that isn't
        // resolved (most likely Vector3.up).
        float toHead = ToLine(at, head, head + Vector3.up * 0.3f);
        float toUpper = ToLine(at, top, elbow);
        float toLower = ToLine(at, elbow, hand + (hand - elbow) * 0.45f);
        float toArm = Mathf.Min(toUpper, toLower);
        if (toHead < toArm)
        {
            return false;
        }
        shoulder = top;
        return true;
    }

    // A bone mesh made for a half (GillaRip.Bones, off the main thread) put on its bone.
    private void AddBone(object made, Transform on, Matrix4x4 bind, string name, Material material)
    {
        using (BoneMark.Auto())
        {
            Mesh mesh = GillaRip.BoneMesh(made);
            if (mesh == null)
            {
                return;
            }
            GameObject go = new GameObject("GoreBone_" + name);
            go.layer = 2;
            go.transform.SetParent(on, false);
            go.transform.SetLocalPositionAndRotation(new Vector3(bind.m03, bind.m13, bind.m23), bind.rotation);
            go.transform.localScale = bind.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Copies(new Material[] { material });
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = !keptBack;
            renderer.sharedMaterial.SetFloat("_Open", 1f);
            renderer.sharedMaterial.SetColor("_Marrow", new Color(0.3f, 0.09f, 0.08f, 1f));
            // a carve already in the body is cut into the new bone too
            if (hurtHere != null && hurtHere.Carved)
            {
                hurtHere.CarveRetell();
            }
        }
    }

    // The body's skeleton copied for a half, the gore on its bones cut to its side.
    private void CopyBones(GillaCorpse c, int sign, int seed, GillaRip.Along along)
    {
        using (CopyBonesMark.Auto())
        {
            foreach (KeyValuePair<string, Matrix4x4> pair in c.binds)
            {
                binds[pair.Key] = pair.Value;
            }
            Transform src = c.transform.Find("Skeleton");
            GameObject skel = new GameObject("Skeleton");
            skel.layer = 2;
            Transform skelT = skel.transform;
            skelT.SetParent(transform, false);
            skelT.localScale = src.localScale;
            List<(GillaWoundBend made, Transform other, Matrix4x4 bind)> bends = new List<(GillaWoundBend, Transform, Matrix4x4)>();
            CopyBonesCopy(src, skelT, sign, seed, along, bends);
            foreach (var bend in bends)
            {
                Transform mapped = null;
                if (bend.other != null)
                {
                    skeleton.TryGetValue(bend.other, out mapped);
                }
                bend.made.other = mapped;
                bend.made.bind = bend.bind;
                bend.made.Bend();
            }
        }
    }

    // RECOVERY: kept for project callers (not in build) — the old 3-argument form; the build cuts down the middle
    // with Along.Middle.
    private void CopyBones(GillaCorpse c, int sign, int seed)
    {
        CopyBones(c, sign, seed, GillaRip.Along.Middle);
    }

    // The build's <CopyBones>g__Copy|268_0: a bone's children copied under its copy. A crater's walls and an
    // arm's gore (made in the body's space) are trimmed to this side; blood and what it wears aren't copied.
    private void CopyBonesCopy(Transform src, Transform dst, int sign, int seed, GillaRip.Along along, List<(GillaWoundBend made, Transform other, Matrix4x4 bind)> bends)
    {
        foreach (Transform child in src)
        {
            if (child.name.StartsWith("GoreBone_"))
            {
                if (child.name != "GoreBone_Wall" && !child.name.Contains("arm_"))
                {
                    continue;
                }
                if (!child.TryGetComponent(out MeshFilter filter) || !child.TryGetComponent(out MeshRenderer renderer))
                {
                    continue;
                }
                Mesh trimmed = GillaRip.Trim(filter.sharedMesh, sign, seed, along);
                if (trimmed == null)
                {
                    continue;
                }
                GameObject go = new GameObject(child.name);
                go.layer = 2;
                go.transform.SetParent(dst, false);
                go.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                go.transform.localScale = child.localScale;
                go.AddComponent<MeshFilter>().sharedMesh = trimmed;
                MeshRenderer made = go.AddComponent<MeshRenderer>();
                made.sharedMaterials = Copies(renderer.sharedMaterials);
                made.shadowCastingMode = renderer.shadowCastingMode;
                if (child.TryGetComponent(out GillaWoundBend bend))
                {
                    GillaWoundBend madeBend = go.AddComponent<GillaWoundBend>();
                    bends.Add((madeBend, bend.other, bend.bind));
                }
                continue;
            }
            if (child.name.StartsWith("Blood") || child.name.StartsWith("Worn_"))
            {
                continue;
            }
            GameObject copy = new GameObject(child.name);
            copy.layer = 2;
            Transform t = copy.transform;
            t.SetParent(dst, false);
            t.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
            t.localScale = child.localScale;
            skeleton[child] = t;
            bones[child.name] = t;
            CopyBonesCopy(child, t, sign, seed, along, bends);
        }
    }

    // The body's materials copied for a half: drawn wounded, ripped open, no saw kerfs.
    private Material[] Torn(Material[] mats)
    {
        Material[] result = Copies(mats);
        for (int i = 0; i < result.Length; i++)
        {
            if (result[i] == null) continue;
            if (result[i].shader.name != "Gilla/ApeWounded")
            {
                result[i] = WoundedOwn(result[i]);
            }
            result[i].SetFloat("_RipOn", 1f);
            result[i].SetVector("_Kerf0C", Vector4.zero);
            result[i].SetVector("_Kerf1C", Vector4.zero);
        }
        return result;
    }

    // A material's wounded copy (one a material).
    private Material WoundedOwn(Material from)
    {
        if (!copies.TryGetValue(from, out Material m))
        {
            m = GillaWounds.WoundedCopy(from);
            copies[from] = m;
        }
        return m;
    }

    // The half's inside (the cut's flesh cap), baked as posed, under its bone.
    private void AddInside(GillaRip.Half cut, SkinnedMeshRenderer skin, string on, GillaGoreAssets gore)
    {
        using (InsideMark.Auto())
        {
            if (!bones.TryGetValue(on, out Transform bone) || !binds.TryGetValue(on, out Matrix4x4 bind))
            {
                return;
            }
            GameObject posing = new GameObject("Posing");
            posing.transform.SetParent(skin.transform, false);
            SkinnedMeshRenderer temp = posing.AddComponent<SkinnedMeshRenderer>();
            temp.sharedMesh = cut.inside;
            temp.bones = skin.bones;
            temp.rootBone = skin.rootBone;
            Mesh baked = new Mesh();
            temp.BakeMesh(baked, false);
            Matrix4x4 m = bind.inverse * bone.worldToLocalMatrix;
            m = m * Matrix4x4.TRS(posing.transform.position, posing.transform.rotation, Vector3.one);
            Vector3[] verts = baked.vertices;
            Vector3[] normals = baked.normals;
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = m.MultiplyPoint3x4(verts[i]);
                normals[i] = m.MultiplyVector(normals[i]).normalized;
            }
            DestroyImmediate(baked);
            DestroyImmediate(posing);
            Mesh mesh = Instantiate(cut.inside);
            mesh.name = "Corpse_Inside";
            mesh.bindposes = new Matrix4x4[0];
            mesh.boneWeights = new BoneWeight[0];
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            // its rest shape (the flesh shader's channels read it)
            mesh.SetUVs(5, cut.inside.vertices);
            GillaRip.FleshChannels(mesh);
            GameObject go = new GameObject("GoreBone_Inside");
            go.layer = 2;
            go.transform.SetParent(bone, false);
            go.transform.SetLocalPositionAndRotation(new Vector3(bind.m03, bind.m13, bind.m23), bind.rotation);
            go.transform.localScale = bind.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Copies(new Material[] { gore.lump });
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Material mat = renderer.sharedMaterial;
            mat.SetFloat("_Open", 1f);
            mat.SetFloat("_Film", 0.26f);
            mat.SetFloat("_Runs", 0.3f);
            mat.SetFloat("_Least", 0.1f);
            mat.SetFloat("_Pool", 0.45f);
        }
    }

    // An arm a half took: its wound marker and its stump (hidden) copied from the body.
    private void ArmStump(GillaCorpse c, int part)
    {
        if (c.wounds[part] != null)
        {
            GameObject w = new GameObject(c.wounds[part].name);
            Transform t = w.transform;
            t.SetParent(transform, false);
            t.SetPositionAndRotation(c.wounds[part].position, c.wounds[part].rotation);
            wounds[part] = t;
        }
        if (c.stumps[part] == null) return;
        GameObject stump = Instantiate(c.stumps[part], c.stumps[part].transform.position, c.stumps[part].transform.rotation, transform);
        stump.transform.localScale = c.stumps[part].transform.lossyScale;
        stump.SetActive(false);
        stumps[part] = stump;
    }

    // The body once its halves are made: emptied (its meshes, children, physics), its torn-off parts kept.
    private void Hollow(GillaCorpse plus, GillaCorpse minus)
    {
        Ripped = true;
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> pair in holds)
        {
            if (pair.Value.corpse == this && !IsOff(pair.Value.part))
            {
                drop.Add(pair.Key);
            }
        }
        foreach ((int, bool) key in drop)
        {
            holds.Remove(key);
        }
        MeshFilter[] filters = GetComponentsInChildren<MeshFilter>();
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter f = filters[i];
            if (f.sharedMesh != null && f.sharedMesh.name.StartsWith("Corpse_"))
            {
                Destroy(f.sharedMesh);
            }
        }
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        if (TryGetComponent(out TornPiece torn))
        {
            DestroyImmediate(torn);
        }
        if (TryGetComponent(out Rigidbody rb))
        {
            DestroyImmediate(rb);
        }
        if (box != null)
        {
            DestroyImmediate(box);
        }
        box = null;
        for (int i = 0; i < 4; i++)
        {
            if (i == 0 || !off[i])
            {
                parts[i] = null;
                limbs[i] = null;
            }
        }
        Array.Clear(wounds, 0, wounds.Length);
        Array.Clear(stumps, 0, stumps.Length);
    }

    // ---- torn parts --------------------------------------------------------------------------------------
    // A part torn off a live body (its piece). In a game round's hunt it's kept on the body's live corpse
    // (the body takes it back off the ape: Dismemberment.Take); a piece a body already holds stays; any other
    // one a body has the part for is dropped. Sawn pieces are left alone.
    public static void Torn(Dismemberment from, int id, ApePart part, GameObject piece)
    {
        if (piece == null || piece.name.StartsWith("Sawn_")) return;
        int i = (int)part + 1;
        if (HasPart(id, part))
        {
            bool held = false;
            foreach (GillaCorpse body in All)
            {
                if (body != null && body.Owner == id && body.parts[i] == piece.transform)
                {
                    held = true;
                }
            }
            if (!held)
            {
                Drop(piece);
            }
            return;
        }
        // the body's live corpse (its LiveId), made when it has none
        GillaCorpse c = Find(id + 300000);
        if (c == null)
        {
            c = NewLive(id);
        }
        c.parts[i] = piece.transform;
        c.off[i] = true;
        c.told[i] = false;
        if (from != null)
        {
            c.dropSounds = from.dropSounds;
        }
        GillaModeRound round = GillaModeRound.Current;
        if (round != null && round.Live && (int)round.Phase == 1 && from != null)
        {
            from.Take(piece);
        }
    }

    // RECOVERY: kept for project callers (not in build) — the part as an int (ApePart's value).
    public static void Torn(Dismemberment from, int id, int part, GameObject piece)
    {
        Torn(from, id, (ApePart)part, piece);
    }

    // Whether a body of that id already has that part kept (only in a game round's hunt).
    public static bool HasPart(int id, ApePart part)
    {
        GillaModeRound round = GillaModeRound.Current;
        // RECOVERY: unsure — outside a live round's hunt the build's branch target wasn't traced; read as false.
        if (round == null || !round.Live || (int)round.Phase != 1)
        {
            return false;
        }
        int i = (int)part + 1;
        foreach (GillaCorpse c in All)
        {
            if (c != null && c.Owner == id && c.parts[i] != null)
            {
                return true;
            }
        }
        return false;
    }

    // A piece not wanted: gone, its own meshes with it.
    private static void Drop(GameObject piece)
    {
        List<MeshFilter> meshes = new List<MeshFilter>(piece.GetComponentsInChildren<MeshFilter>());
        if (piece.TryGetComponent(out TornArm arm))
        {
            arm.AddMeshes(meshes);
        }
        foreach (MeshFilter mf in meshes)
        {
            if (mf != null && mf.sharedMesh != null && (mf.sharedMesh.name.StartsWith("Corpse_") || mf.sharedMesh.name.StartsWith("Torn_")))
            {
                Destroy(mf.sharedMesh);
            }
        }
        Destroy(piece);
    }

    // A torn part kept on the body: its looks the body's own copies, never timed out, not hitting the body,
    // and named for the slicers (Part, the body's id, the part).
    private void Keep(int i, GameObject piece)
    {
        parts[i] = piece.transform;
        off[i] = true;
        CapsNow();
        if (piece.TryGetComponent(out TornArm arm))
        {
            arm.CopyMaterials(Copies);
        }
        else
        {
            // RECOVERY: unsure — the renderer type of this GetComponentsInChildren is shared generic code; Renderer read.
            Renderer[] renderers = piece.GetComponentsInChildren<Renderer>();
            for (int k = 0; k < renderers.Length; k++)
            {
                renderers[k].sharedMaterials = Copies(renderers[k].sharedMaterials);
            }
        }
        if (piece.TryGetComponent(out TornPiece tp))
        {
            tp.life = float.PositiveInfinity;
        }
        IgnorePart(box, piece.transform);
        GillaSlice.Name(piece, new PieceKey(2, Id, (byte)i, 1), this);
    }

    // A skin baked as it's posed, a loose mesh under the body.
    private GameObject Baked(SkinnedMeshRenderer smr, string name)
    {
        Mesh mesh = new Mesh();
        mesh.name = "Corpse_" + name;
        smr.BakeMesh(mesh, false);
        mesh.RecalculateBounds();
        GameObject go = new GameObject(name);
        go.layer = 2;
        go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
        go.transform.SetParent(transform, true);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = Copies(smr.sharedMaterials);
        GillaSplatter.CarryOver(smr, go.GetComponent<MeshRenderer>());
        return go;
    }

    // The body's own (smaller) copy of a fur texture; the fur itself when it can't be copied.
    private Texture Own(Texture2D fur)
    {
        if (furs.TryGetValue(fur, out Texture have))
        {
            return have;
        }
        Texture2D made = HalfFur(fur, "_Corpse");
        if (made == null)
        {
            return fur;
        }
        furs[fur] = made;
        return made;
    }

    // A fur texture copied a mip level down (half the size), on the GPU. Null when textures can't be copied.
    internal static Texture2D HalfFur(Texture2D fur, string named)
    {
        if (SystemInfo.copyTextureSupport == CopyTextureSupport.None)
        {
            return null;
        }
        int shift = fur.mipmapCount > 1 ? 1 : 0;
        int w = Mathf.Max(1, fur.width >> shift);
        int h = Mathf.Max(1, fur.height >> shift);
        Texture2D tex = new Texture2D(w, h, fur.format, fur.mipmapCount - shift, false);
        tex.name = fur.name + named;
        tex.filterMode = fur.filterMode;
        tex.wrapMode = fur.wrapMode;
        for (int m = 0; m < tex.mipmapCount; m++)
        {
            Graphics.CopyTexture(fur, 0, shift + m, tex, 0, m);
        }
        return tex;
    }

    // The body's own copies of materials (one a material), their fur its own copy.
    private Material[] Copies(Material[] mats)
    {
        Material[] result = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            if (!copies.TryGetValue(mats[i], out Material copy))
            {
                copy = new Material(mats[i]);
                copies[mats[i]] = copy;
                if (copy.mainTexture is Texture2D main && main.name.StartsWith("Gilla_Fur_"))
                {
                    copy.mainTexture = Own(main);
                }
            }
            result[i] = copy;
        }
        return result;
    }

    // The 8 corners of a box.
    private static IEnumerable<Vector3> Corners(Bounds b)
    {
        for (int k = 0; k < 8; k++)
        {
            yield return new Vector3(
                b.center.x + b.extents.x * ((k & 1) != 0 ? 1f : -1f),
                b.center.y + b.extents.y * ((k & 2) != 0 ? 1f : -1f),
                b.center.z + b.extents.z * ((k & 4) != 0 ? 1f : -1f));
        }
    }

    // ---- not colliding -----------------------------------------------------------------------------------
    private static void IgnorePart(Collider with, Transform part)
    {
        if (with == null || part == null) return;
        if (part.TryGetComponent(out TornArm arm))
        {
            arm.Ignore(with);
            return;
        }
        Collider[] cols = part.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            Physics.IgnoreCollision(with, cols[i]);
        }
    }

    // A collider of the body's not hitting your own rig. (Private in the build; GillaWornOff calls it.)
    public void IgnoreYou(Collider col)
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null) return;
        Collider[] cols = player.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            Physics.IgnoreCollision(col, cols[i]);
        }
    }

    // ---- going -------------------------------------------------------------------------------------------
    // Every body (and half) of that player's gone.
    public static void Clear(int id)
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (All[i] == null || All[i].Owner == id)
            {
                Gone(i);
            }
        }
    }

    // That player's bodies gone, but not the live one their torn parts are kept on.
    private static void ClearBody(int id)
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (All[i] == null)
            {
                Gone(i);
            }
            else if (All[i].Owner == id && !All[i].live)
            {
                Gone(i);
            }
        }
    }

    public static void ClearAll()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            Gone(i);
        }
        holds.Clear();
        lateHooks.Clear();
    }

    // A hunt's over: its bodies go a while later.
    public static void ClearHunts()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (All[i] == null)
            {
                Gone(i);
            }
            else if (All[i].goneAt == float.PositiveInfinity)
            {
                All[i].goneAt = Time.time + AfterHunt;
            }
        }
    }

    // A body gone: its holds let go, its slices with it, its own meshes, materials and textures destroyed.
    private static void Gone(int i)
    {
        GillaCorpse c = All[i];
        All.RemoveAt(i);
        if (c == null) return;
        GillaSlice.GoneWith(c);
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == c)
            {
                drop.Add(kv.Key);
            }
        }
        foreach ((int, bool) key in drop)
        {
            holds.Remove(key);
        }
        List<MeshFilter> meshes = new List<MeshFilter>(c.GetComponentsInChildren<MeshFilter>());
        for (int p = 1; p < 4; p++)
        {
            if (c.off[p] && c.parts[p] != null)
            {
                meshes.AddRange(c.parts[p].GetComponentsInChildren<MeshFilter>());
                if (c.parts[p].TryGetComponent(out TornArm arm))
                {
                    arm.AddMeshes(meshes);
                }
                Destroy(c.parts[p].gameObject);
            }
        }
        foreach (MeshFilter mf in meshes)
        {
            if (mf != null && mf.sharedMesh != null && (mf.sharedMesh.name.StartsWith("Corpse_") || mf.sharedMesh.name.StartsWith("Torn_")))
            {
                Destroy(mf.sharedMesh);
            }
        }
        foreach (Material m in c.copies.Values)
        {
            if (m != null) Destroy(m);
        }
        foreach (Material m in c.capsMade)
        {
            if (m != null) Destroy(m);
        }
        foreach (Texture t in c.furs.Values)
        {
            if (t != null) Destroy(t);
        }
        Destroy(c.gameObject);
    }

    private void OnDestroy()
    {
        All.Remove(this);
    }

    public static GillaCorpse Find(int id)
    {
        foreach (GillaCorpse c in All)
        {
            if (c != null && c.Id == id)
            {
                return c;
            }
        }
        return null;
    }
}
