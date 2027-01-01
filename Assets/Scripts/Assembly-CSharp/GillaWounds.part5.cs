// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the saw's piece (what's past a saw cut comes off: the skin cut, the flesh capping it, the piece thrown),
// the flesh caps of earlier cuts split by a later one, and the stab side of the wounds (a skewer's or a pickaxe's line
// through the body, the slit it leaves where it goes in, and where it comes out the other side a moment later).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWounds
{
    // ---- the saw's piece ------------------------------------------------------------------------------

    // Saw a part off along the plane (body space): the skin keeps its side (its own mesh, its materials ripped, a flesh
    // cap on the same bones), and what's past the plane comes off as a piece baked where it is (unless not thrown).
    // cutAt/outWay: where the cut is (world) and the way out of it to the piece; cut: the skin was cut.
    private GameObject SawPiece(ApePart part, SkinnedMeshRenderer skin, GillaRip.Along along, Vector3 impulse, bool throwIt, AudioClip[] dropSounds, float life, Transform owner, out Vector3 cutAt, out Vector3 outWay, out bool cut)
    {
        cutAt = Vector3.zero;
        outWay = Vector3.zero;
        cut = false;
        if (skin == null)
        {
            return null;
        }

        // a bone's rest point (body space)
        Vector3 Bind(string bone)
        {
            return bones[bone].bind.inverse.MultiplyPoint3x4(Vector3.zero);
        }

        // a mesh on the skin's bones, baked where it is now
        Mesh Bake(Mesh m)
        {
            GameObject temp = new GameObject("Posing");
            temp.transform.SetParent(skin.transform, false);
            SkinnedMeshRenderer s = temp.AddComponent<SkinnedMeshRenderer>();
            s.sharedMesh = m;
            s.bones = skin.bones;
            s.rootBone = skin.rootBone;
            Mesh baked = new Mesh();
            baked.name = "Sawn_" + part.ToString();
            s.BakeMesh(baked, false);
            baked.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(temp);
            return baked;
        }

        GoreSection section = part == ApePart.Head ? GoreSection.Head : (part == ApePart.ArmL ? GoreSection.ArmL : GoreSection.ArmR);

        // the part's bones, body side out, and a point past its end
        Vector3[] chain;
        string[] names;
        if (part != ApePart.Head)
        {
            string side = part == ApePart.ArmL ? "_L" : "_R";
            if (!bones.ContainsKey("upperarm" + side) || !bones.ContainsKey("lowerarm" + side) || !bones.ContainsKey("hand" + side))
            {
                return null;
            }
            Vector3 upper = Bind("upperarm" + side);
            Vector3 lower = Bind("lowerarm" + side);
            Vector3 hand = Bind("hand" + side);
            chain = new Vector3[4] { upper, lower, hand, hand + (hand - lower) * 0.45f };
            names = new string[3] { "upperarm" + side, "lowerarm" + side, "hand" + side };
        }
        else
        {
            if (!bones.ContainsKey("head"))
            {
                return null;
            }
            string from = bones.ContainsKey("neck") ? "neck" : "head";
            Vector3 a = Bind(from);
            Vector3 b = Bind("head");
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-8f)
            {
                d = Vector3.forward * 0.1f;
            }
            chain = new Vector3[3] { a, b, b + d.normalized * Mathf.Max(d.magnitude * 2.5f, 0.3f) };
            names = new string[2] { from, "head" };
        }

        Open();
        Mesh source = Unwounded(skin.sharedMesh);
        if (source == null || !source.isReadable)
        {
            LastSawRefused = string.Format("{0}: its skin's mesh can't be read", part);
            return null;
        }

        // the side the body keeps: the spine's
        Vector3 middle = bones.ContainsKey("spine") ? Bind("spine") : chain[0];
        int keep = along.In(middle).x < 0f ? -1 : 1;

        // where the plane crosses the part's bones (else the nearest of them to it)
        Vector3 cutBody = chain[0];
        string bone = names[0];
        float best = float.MaxValue;
        for (int i = 0; i + 1 < chain.Length; i++)
        {
            Vector3? crossed = Crossing(along, chain[i], chain[i + 1], out bool found);
            if (found && crossed.HasValue)
            {
                cutBody = crossed.Value;
                bone = names[i];
                break;
            }
            float off = Mathf.Abs(along.In(chain[i + 1]).x);
            if (off < best)
            {
                best = off;
                cutBody = chain[i + 1];
                bone = names[i];
            }
        }
        // the part's root, when it's clearly on one side, says the side kept
        float rootSide = along.In(chain[0]).x;
        if (Mathf.Abs(rootSide) > 1e-6f)
        {
            keep = rootSide > 0f ? 1 : -1;
        }
        cutAt = World(bone, cutBody);
        outWay = (World(bone, cutBody + along.n * (-keep) * 0.05f) - cutAt).normalized;

        int kerf = KerfOn(section, along);
        if (kerf >= 0)
        {
            EndKerf(kerf);
        }
        if (!GillaRip.IsReady(source, 9, along))
        {
            GillaRip.Begin(source, 9, along, default);
        }
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        GillaRip.Half kept = GillaRip.Cut(source, keep, 9, along);
        GillaRip.Half gone = GillaRip.Cut(source, -keep, 9, along);
        LastSawWaitMs = (float)clock.Elapsed.TotalMilliseconds;
        WorstSawWaitMs = Mathf.Max(WorstSawWaitMs, LastSawWaitMs);
        if (kept == null || kept.skin == null)
        {
            LastSawRefused = string.Format("{0}: nothing on its body's side of the cut", part);
            return null;
        }
        // a part sawn before (a stump): its earlier flesh caps are cut too, so there must be something past this cut
        bool fresh = true;
        if (part != ApePart.Head && Stump(part))
        {
            if (gone == null || gone.skin == null || gone.skin.vertexCount == 0)
            {
                string past = gone == null ? "no cut" : (gone.skin == null ? "no skin" : gone.skin.vertexCount + " points");
                LastSawRefused = string.Format("{0}: nothing of its stump past the cut ({1}; its mesh {2}, {3} points)", part, past, source.name, source.vertexCount);
                return null;
            }
            fresh = false;
        }
        cut = true;
        LastSawRefused = "";
        if (part != ApePart.Head)
        {
            sawnAt[(int)part].Add((along, keep));
        }
        List<Mesh> earlier = fresh ? null : EarlierFlesh(part, skin, along, keep);

        // what stays: the skin's own cut mesh, its materials ripped
        Mesh own = UnityEngine.Object.Instantiate(kept.skin);
        own.name = part != ApePart.Head ? "Sawn" + along.Key + "|" + BaseName(source.name) : source.name;
        sawnMade.Add(own);
        skin.sharedMesh = own;
        if (!Told(skin.sharedMaterials))
        {
            skin.sharedMaterials = Ripped(skin.sharedMaterials, true);
        }
        if (corpse != null)
        {
            corpse.TakeCaps(skin.sharedMaterials);
        }
        skin.localBounds = own.bounds;

        // the flesh capping the cut end, on the same bones
        GillaGoreAssets assets = Assets;
        if (kept.inside != null && assets != null && assets.lump != null)
        {
            // one name for the flesh mesh, its material and its object
            Mesh flesh = UnityEngine.Object.Instantiate(kept.inside);
            flesh.name = "SawnFlesh";
            flesh.SetUVs(5, flesh.vertices);
            sawnMade.Add(flesh);
            Material fleshMat = FleshOpen(assets.lump, "SawnFlesh");
            sawnMade.Add(fleshMat);
            GameObject fleshGo = Skinned("SawnFlesh", flesh, skin, fleshMat);
            if (corpse != null)
            {
                fleshGo.transform.SetParent(transform, true);
            }
            sawnFlesh.Add((fleshGo, skin));
        }
        KerfUniforms();
        Uniforms();
        if (carve != null)
        {
            CarveUniforms();
        }

        if (!throwIt || gone == null || gone.skin == null)
        {
            if (earlier != null)
            {
                foreach (Mesh m in earlier)
                {
                    UnityEngine.Object.Destroy(m);
                }
            }
            CarveSawn(section, along, keep, null, null);
            return null;
        }

        // the piece
        GameObject go = new GameObject("Sawn_" + part.ToString());
        go.layer = 2;
        go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        Mesh piece = Bake(gone.skin);
        go.AddComponent<MeshFilter>().sharedMesh = piece;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Rigidbody rb = go.AddComponent<Rigidbody>();
        TornPiece tp = go.AddComponent<TornPiece>();
        GillaOwnMeshes owns = go.AddComponent<GillaOwnMeshes>();
        owns.meshes.Add(piece);
        mr.sharedMaterials = tp.Own(skin.sharedMaterials);
        PieceCapsOpen(mr.sharedMaterials, part);
        CarveSawn(section, along, keep, go, gone.skin.bounds);

        // flesh on the piece's cut end (and the earlier caps' cut-off sides), the flesh material opened
        void FleshChild(Mesh f, string childName)
        {
            GameObject fo = new GameObject(childName);
            fo.layer = 2;
            fo.transform.SetParent(go.transform, false);
            fo.AddComponent<MeshFilter>().sharedMesh = f;
            MeshRenderer fr = fo.AddComponent<MeshRenderer>();
            fr.sharedMaterials = tp.Own(new Material[1] { assets.lump });
            Material fm = fr.sharedMaterial;
            fm.SetFloat("_Open", 1f);
            fm.SetFloat("_Film", 0.3f);
            fm.SetFloat("_Runs", 0.35f);
            fm.SetFloat("_Least", 0.15f);
            fm.SetFloat("_Pool", 0.45f);
            fr.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (gone.inside != null && assets != null && assets.lump != null)
        {
            Mesh f = Bake(gone.inside);
            GillaRip.FleshChannels(f);
            f.SetUVs(5, gone.inside.vertices);
            owns.meshes.Add(f);
            FleshChild(f, "SawnFlesh");
        }
        if (earlier != null)
        {
            foreach (Mesh e in earlier)
            {
                Mesh f = Bake(e);
                GillaRip.FleshChannels(f);
                f.SetUVs(5, e.vertices);
                UnityEngine.Object.Destroy(e);
                if (assets == null || assets.lump == null)
                {
                    UnityEngine.Object.Destroy(f);
                    continue;
                }
                owns.meshes.Add(f);
                FleshChild(f, "SawnFleshBefore");
            }
        }

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = piece.bounds.center;
        box.size = Vector3.Max(piece.bounds.size * 0.85f, Vector3.one * 0.03f);
        rb.mass = 1.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = impulse;
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f;
        // the piece doesn't hit the body it came off, nor you
        if (owner != null)
        {
            Collider[] cs = owner.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cs.Length; i++)
            {
                Physics.IgnoreCollision(box, cs[i]);
            }
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player != null)
        {
            Collider[] cs = player.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cs.Length; i++)
            {
                Physics.IgnoreCollision(box, cs[i]);
            }
        }
        tp.dropSounds = dropSounds;
        tp.life = life;
        tp.BleedsFrom(cutAt);
        GillaDoor.OutOfSlabs(go.transform, mr.bounds, rb);
        // out of the floor toward the head's side of the cut
        Vector3 open = cutAt;
        if (bones.TryGetValue("head", out (Transform bone, Matrix4x4 bind) head) && head.bone != null)
        {
            open = GillaSlice.HeadsSide(head.bone.position, cutAt, box.gameObject.layer, owner);
        }
        GillaSlice.OutOfFloor(rb, box, open, owner);
        CarveSnapshot(go, tp);
        return go;
    }

    // A made mesh's name back to its source's (what follows the last '|').
    private static string BaseName(string name)
    {
        int i = name.LastIndexOf('|');
        return i >= 0 ? name.Substring(i + 1) : name;
    }

    // Whether these materials already draw the rip (the skin's own, ripped).
    private bool Told(Material[] mats)
    {
        if (mats == null || mats.Length == 0)
        {
            return false;
        }
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null || !m.HasProperty(RipOnId) || m.GetFloat(RipOnId) < 0.5f || !skinMats.Contains(m))
            {
                return false;
            }
        }
        return true;
    }

    // The flesh caps of earlier cuts on this skin, split by this one: the side the body keeps stays on (its mesh cut),
    // the other side is handed back (to go on the piece); a cap with nothing left on the kept side goes.
    private List<Mesh> EarlierFlesh(ApePart part, SkinnedMeshRenderer skin, GillaRip.Along along, int keep)
    {
        List<Mesh> past = new List<Mesh>();

        void Split(SkinnedMeshRenderer r, Action gone)
        {
            if (r == null || r.sharedMesh == null)
            {
                return;
            }
            Mesh off = FleshSide(r.sharedMesh, along, -keep, "SawnFleshBefore");
            Mesh here = FleshSide(r.sharedMesh, along, keep, "SawnFlesh");
            if (off != null)
            {
                past.Add(off);
            }
            if (here == null)
            {
                gone();
                return;
            }
            sawnMade.Add(here);
            r.sharedMesh = here;
            r.localBounds = here.bounds;
        }

        HashSet<SkinnedMeshRenderer> seen = new HashSet<SkinnedMeshRenderer>();
        for (int i = sawnFlesh.Count - 1; i >= 0; i--)
        {
            (GameObject go, SkinnedMeshRenderer s) = sawnFlesh[i];
            if (go == null || s != skin)
            {
                continue;
            }
            SkinnedMeshRenderer r = go.GetComponent<SkinnedMeshRenderer>();
            seen.Add(r);
            int at = i;
            Split(r, () =>
            {
                UnityEngine.Object.Destroy(go);
                sawnFlesh.RemoveAt(at);
            });
        }
        // a corpse's caps (made before it was a corpse, so not in the list): the ones on this part
        if (corpse != null)
        {
            SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                SkinnedMeshRenderer r = all[i];
                // the caps' object name, as made in SawPiece
                if (r.name != "SawnFlesh" || seen.Contains(r) || r.sharedMesh == null)
                {
                    continue;
                }
                if (!corpse.IsArms(part, r.sharedMesh.bounds.center))
                {
                    continue;
                }
                GameObject g = r.gameObject;
                Split(r, () => UnityEngine.Object.Destroy(g));
            }
        }
        return past;
    }

    // The part of a mesh on one side of the plane (sign: +1 the frame's +x), the triangles across it cut at it:
    // positions, normals, weights and every UV channel (its own dimension) carried. Null when nothing's on that side.
    private static Mesh FleshSide(Mesh m, GillaRip.Along along, int sign, string name)
    {
        Vector3[] at = m.vertices;
        int n = at.Length;
        Vector3[] normals = m.normals;
        bool hasN = normals != null && normals.Length == n;
        BoneWeight[] weights = m.boneWeights;
        bool hasW = weights != null && weights.Length == n;
        List<Vector4>[] uvIn = new List<Vector4>[8];
        int[] dims = new int[8];
        for (int c = 0; c < 8; c++)
        {
            VertexAttribute a = VertexAttribute.TexCoord0 + c;
            if (!m.HasVertexAttribute(a))
            {
                continue;
            }
            dims[c] = m.GetVertexAttributeDimension(a);
            List<Vector4> l = new List<Vector4>(n);
            m.GetUVs(c, l);
            uvIn[c] = l.Count == n ? l : null;
        }
        float[] d = new float[n];
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            d[i] = along.In(at[i]).x * sign;
            any |= d[i] >= 0f;
        }
        if (!any)
        {
            return null;
        }
        List<Vector3> oAt = new List<Vector3>();
        List<Vector3> oN = new List<Vector3>();
        List<BoneWeight> oW = new List<BoneWeight>();
        List<Vector4>[] uvs = new List<Vector4>[8];
        for (int c = 0; c < 8; c++)
        {
            uvs[c] = uvIn[c] != null ? new List<Vector4>() : null;
        }
        int[] map = new int[n];
        for (int i = 0; i < n; i++)
        {
            map[i] = -1;
        }
        Dictionary<long, int> crossed = new Dictionary<long, int>();

        int Keep(int i)
        {
            if (map[i] >= 0)
            {
                return map[i];
            }
            map[i] = oAt.Count;
            oAt.Add(at[i]);
            if (hasN)
            {
                oN.Add(normals[i]);
            }
            if (hasW)
            {
                oW.Add(weights[i]);
            }
            for (int c = 0; c < 8; c++)
            {
                if (uvs[c] != null)
                {
                    uvs[c].Add(uvIn[c][i]);
                }
            }
            return map[i];
        }

        int Cross(int inside, int outside)
        {
            long key = ((long)inside << 32) | (uint)outside;
            if (crossed.TryGetValue(key, out int found))
            {
                return found;
            }
            float t = d[inside] / (d[inside] - d[outside]);
            if (t < 0f)
            {
                t = 0f;
            }
            else if (t > 1f)
            {
                t = 1f;
            }
            found = oAt.Count;
            oAt.Add(at[inside] + (at[outside] - at[inside]) * t);
            if (hasN)
            {
                oN.Add((normals[inside] + (normals[outside] - normals[inside]) * t).normalized);
            }
            if (hasW)
            {
                oW.Add(GillaRip.MixWeights(weights[inside], weights[outside], t));
            }
            for (int c = 0; c < 8; c++)
            {
                if (uvs[c] != null)
                {
                    Vector4 a = uvIn[c][inside];
                    uvs[c].Add(a + (uvIn[c][outside] - a) * t);
                }
            }
            crossed[key] = found;
            return found;
        }

        int subs = m.subMeshCount;
        List<int>[] tris = new List<int>[subs];
        bool anyTris = false;
        for (int s = 0; s < subs; s++)
        {
            int[] t = m.GetTriangles(s);
            List<int> now = new List<int>(t.Length);
            // RECOVERY: unsure — the triangle split is the old project's (the build's has the same Keep/Cross shape).
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                bool ia = d[a] >= 0f, ib = d[b] >= 0f, ic = d[c] >= 0f;
                int count = (ia ? 1 : 0) + (ib ? 1 : 0) + (ic ? 1 : 0);
                if (count == 0)
                {
                    continue;
                }
                if (count == 3)
                {
                    now.Add(Keep(a));
                    now.Add(Keep(b));
                    now.Add(Keep(c));
                    continue;
                }
                // turn the triangle so its odd one out comes first (winding kept)
                int p = a, q = b, r = c;
                bool odd = count == 1;
                if (ia != odd)
                {
                    if (ib == odd)
                    {
                        p = b; q = c; r = a;
                    }
                    else
                    {
                        p = c; q = a; r = b;
                    }
                }
                if (count == 1)
                {
                    // p in, q and r out
                    int kp = Keep(p);
                    int pq = Cross(p, q);
                    int pr = Cross(p, r);
                    now.Add(kp);
                    now.Add(pq);
                    now.Add(pr);
                }
                else
                {
                    // p out, q and r in
                    int qp = Cross(q, p);
                    int rp = Cross(r, p);
                    int kq = Keep(q);
                    int kr = Keep(r);
                    now.Add(qp);
                    now.Add(kq);
                    now.Add(kr);
                    now.Add(qp);
                    now.Add(kr);
                    now.Add(rp);
                }
            }
            tris[s] = now;
            anyTris |= now.Count > 0;
        }
        if (!anyTris)
        {
            return null;
        }
        Mesh made = new Mesh();
        made.name = name;
        if (oAt.Count > 65000)
        {
            made.indexFormat = IndexFormat.UInt32;
        }
        made.SetVertices(oAt);
        if (hasN)
        {
            made.SetNormals(oN);
        }
        for (int c = 0; c < 8; c++)
        {
            if (uvs[c] == null)
            {
                continue;
            }
            if (dims[c] == 2)
            {
                List<Vector2> two = new List<Vector2>(uvs[c].Count);
                foreach (Vector4 v in uvs[c])
                {
                    two.Add(v);
                }
                made.SetUVs(c, two);
            }
            else if (dims[c] == 3)
            {
                List<Vector3> three = new List<Vector3>(uvs[c].Count);
                foreach (Vector4 v in uvs[c])
                {
                    three.Add(v);
                }
                made.SetUVs(c, three);
            }
            else
            {
                made.SetUVs(c, uvs[c]);
            }
        }
        if (hasW)
        {
            made.boneWeights = oW.ToArray();
            made.bindposes = m.bindposes;
        }
        made.subMeshCount = subs;
        for (int s = 0; s < subs; s++)
        {
            made.SetTriangles(tris[s], s);
        }
        made.RecalculateBounds();
        return made;
    }

    // Where the segment a..b crosses the plane (body space); found false (and null) when it doesn't.
    private static Vector3? Crossing(GillaRip.Along along, Vector3 a, Vector3 b, out bool found)
    {
        float da = along.In(a).x;
        float db = along.In(b).x;
        found = da * db <= 0f && Mathf.Abs(da - db) > 1e-6f;
        if (!found)
        {
            return null;
        }
        float t = Mathf.Clamp01(da / (da - db));
        return a + (b - a) * t;
    }

    // The skin's materials ripped: its own copies drawing the flesh at the cut (_RipOn; never the caps). told: they
    // become the skin's (made by the saw, and getting the wounds as the skin's materials do).
    private Material[] Ripped(Material[] mats, bool told)
    {
        if (mats == null)
        {
            return null;
        }
        Material[] now = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null)
            {
                continue;
            }
            now[i] = UnityEngine.Object.Instantiate(mats[i]);
            now[i].name = mats[i].name;
            if (now[i].HasProperty(RipOnId) && !IsCaps(now[i]))
            {
                now[i].SetFloat(RipOnId, 1f);
            }
            if (told)
            {
                sawnMade.Add(now[i]);
                if (now[i].shader == mats[i].shader && skinMats.Contains(mats[i]))
                {
                    skinMats.Add(now[i]);
                }
            }
        }
        return now;
    }

    // ---- stabs ----------------------------------------------------------------------------------------

    // A straight line through the body (a skewer's, a pickaxe's): where it goes in and comes out (the skin there, by
    // section), and how thick the body is along it. False when it misses.
    public bool SkewerLine(Vector3 from, Vector3 dir, float length, out Through t)
    {
        t = default;
        if (length < 0.02f || dir.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        dir = dir.normalized;

        bool In(float d, out GoreSection section, out Vector3 point)
        {
            return InUnder(from + dir * d, out section, out point);
        }

        // coarse: where along the line the body's shapes are near
        float first = -1f;
        float last = -1f;
        for (float d = 0f; d <= length; d += 0.03f)
        {
            if (Shape(from + dir * d, 0.07f, out GoreSection _, out string _, out Vector3 _, out Vector3 _, out float _, null))
            {
                last = d;
                if (first < 0f)
                {
                    first = d;
                }
            }
            else if (last >= 0f && d - last > 0.25f)
            {
                break;
            }
        }
        if (first < 0f)
        {
            return false;
        }
        float lo = Mathf.Max(0f, first - 0.03f);
        float hi = Mathf.Min(last + 0.03f, length) + 0.0001f;
        if (lo > hi)
        {
            return false;
        }
        // fine: under the skin from where to where
        float inD = -1f;
        float outD = -1f;
        for (float d = lo; d <= hi; d += 0.02f)
        {
            if (In(d, out GoreSection s, out Vector3 p))
            {
                if (inD < 0f)
                {
                    t.inSection = s;
                    t.inPoint = p;
                    inD = d;
                }
                outD = d;
                t.outSection = s;
                t.outPoint = p;
            }
        }
        if (inD < 0f)
        {
            return false;
        }
        // the way in, closer
        float a = Mathf.Max(0f, inD - 0.02f);
        float b = inD;
        if (b > a)
        {
            int k = 0;
            do
            {
                float mid = (b + a) * 0.5f;
                if (In(mid, out GoreSection s, out Vector3 p))
                {
                    t.inSection = s;
                    t.inPoint = p;
                    b = mid;
                }
                else
                {
                    a = mid;
                }
                if (k > 2)
                {
                    break;
                }
                k++;
            }
            while (b > a);
        }
        inD = b;
        // the way out, closer
        float c = Mathf.Min(outD + 0.02f, length);
        if (c > outD)
        {
            int k = 0;
            do
            {
                float mid = (c + outD) * 0.5f;
                if (In(mid, out GoreSection s, out Vector3 p))
                {
                    t.outSection = s;
                    t.outPoint = p;
                    outD = mid;
                }
                else
                {
                    c = mid;
                }
                if (k > 2)
                {
                    break;
                }
                k++;
            }
            while (c > outD);
        }
        float o = Mathf.Max(outD, inD);
        t.thick = o - inD;
        t.inAt = from + dir * inD;
        t.outAt = from + dir * o;
        return true;
    }

    // Whether a world point is under the skin: the section and the point on the body (body space).
    private bool InUnder(Vector3 at, out GoreSection section, out Vector3 point)
    {
        if (Surface(at, 0.02f, out section, out Vector3 _, out point, out Vector3 _, out float inside) && inside > 0f)
        {
            return true;
        }
        for (int i = 0; i < near.Count; i++)
        {
            bool again = false;
            for (int j = 0; j < i; j++)
            {
                again |= near[j].section == near[i].section;
            }
            if (again)
            {
                continue;
            }
            if (DrawnSkin(near[i].section, at, out Vector3 _, out Vector3 _, out float d, out float _, out Vector3 onBody) && d < 0f)
            {
                section = near[i].section;
                point = onBody;
                return true;
            }
        }
        section = default;
        point = default;
        return false;
    }

    // How far a line (world) misses the body's middle (the spine's core, or the head's when it's the head): the push
    // that brings it in to the core's edge, zero when it's in already.
    public Vector3 TowardMiddle(GoreSection section, Vector3 from, Vector3 dir)
    {
        Find();
        bool body = section != GoreSection.Head || !bones.ContainsKey("head") || Off(ApePart.Head);
        if (!bones.ContainsKey("spine") || dir.sqrMagnitude < 1e-8f)
        {
            return Vector3.zero;
        }
        dir = dir.normalized;
        float scale = bones["spine"].bone.lossyScale.x;
        float radius;
        Vector3 a;
        Vector3 b;
        if (body)
        {
            radius = 0.078f;
            a = World("spine", new Vector3(0f, 0.004f, 0.075f));
            b = World("spine", new Vector3(0f, 0.004f, 0.205f));
        }
        else
        {
            radius = 0.082f;
            a = World("head", new Vector3(0f, -0.04f, 0.345f));
            b = World("head", new Vector3(0f, -0.02f, 0.37f));
        }
        float reach = radius * scale * 0.55f;
        float best = float.MaxValue;
        Vector3 bestV = Vector3.zero;
        for (int i = 0; i <= 6; i++)
        {
            float t = Mathf.Clamp01(i / 6f);
            Vector3 v = Vector3.ProjectOnPlane(a + (b - a) * t - from, dir);
            float d = v.magnitude;
            if (d < best)
            {
                best = d;
                bestV = v;
            }
        }
        if (best > reach)
        {
            return bestV * (1f - reach / best);
        }
        return Vector3.zero;
    }

    // Whether a line (world) goes through the head.
    public bool LineInHead(Vector3 from, Vector3 dir)
    {
        Find();
        if (!bones.ContainsKey("head") || Off(ApePart.Head))
        {
            return false;
        }
        if (dir.sqrMagnitude < 1e-8f)
        {
            return false;
        }
        dir = dir.normalized;
        float r = bones["head"].bone.lossyScale.x * 0.105f;
        Vector3 a = World("head", new Vector3(0f, -0.04f, 0.345f));
        Vector3 b = World("head", new Vector3(0f, -0.02f, 0.37f));
        for (int i = 0; i <= 3; i++)
        {
            Vector3 p = a + (b - a) * Mathf.Clamp01(i / 3f);
            if (Vector3.ProjectOnPlane(p - from, dir).magnitude < r)
            {
                return true;
            }
        }
        return false;
    }

    // A world way as a way on the body (rest pose), at a point of a section.
    public Vector3 WayOnBody(GoreSection section, Vector3 point, Vector3 world)
    {
        Find();
        (Transform bone, Matrix4x4 bind) = BoneOf(section, point);
        if (bone == null)
        {
            return Vector3.forward;
        }
        Vector3 v = bind.inverse.MultiplyVector(bone.InverseTransformDirection(world));
        if (v.sqrMagnitude <= 1e-10f)
        {
            return Vector3.forward;
        }
        return v.normalized;
    }

    // A slit: the narrow wound a blade or a point leaves going in (point body space, way in, wide across it).
    public void Slit(GoreSection section, Vector3 point, Vector3 way, Vector3 wide, float radius = 0.017f)
    {
        using (AddMark.Auto())
        {
            Had(section, point);
            int w = LandSlit(section, point, way, wide, radius);
            if (w < 0)
            {
                return;
            }
            // a crater on its way to this slot is over
            foreach (Soon s in soons)
            {
                if (s.at == w)
                {
                    s.gone = true;
                }
            }
            using (CraterMark.Auto())
            {
                Wall(w, section);
            }
            Draw(w, wounds[w], axes[w], sides[w]);
            Uniforms();
            KnockOutEyes(section, w);
        }
    }

    // Where a slit goes (its slot, a slit there already made deeper), or -1. A slit is a long narrow wound along the
    // way in (mostly inward), flat across wide; its side's w negative marks it a slit (the rest is its turn).
    private int LandSlit(GoreSection section, Vector3 point, Vector3 way, Vector3 wide, float radius)
    {
        Find();
        if ((section == GoreSection.Head && Headless) || Gone(section))
        {
            return -1;
        }
        Open();
        System.Random rng = new System.Random((int)Math.Round((double)(point.x * 9000f)) * 397 + (int)Math.Round((double)(point.y * 9000f)) * 619 + (int)Math.Round((double)(point.z * 9000f)) * 1021);
        float R()
        {
            return (float)rng.NextDouble();
        }
        Vector3 inward = Inward(section, point);
        Vector3 w = way.sqrMagnitude > 1e-6f ? way.normalized : inward;
        if (Vector3.Dot(inward, w) < 0.4f)
        {
            // too flat to the skin: tipped in
            w = Vector3.ProjectOnPlane(w, inward);
            w = w.sqrMagnitude > 1e-6f ? (inward * 0.4f + w.normalized * 0.9165f).normalized : inward;
        }
        wide = Vector3.ProjectOnPlane(wide, w);
        if (wide.sqrMagnitude < 1e-4f)
        {
            wide = Vector3.Cross(w, Mathf.Abs(w.z) < 0.9f ? Vector3.forward : Vector3.right);
        }
        wide = wide.normalized;
        radius = Mathf.Clamp(radius, 0.006f, 0.024f);
        float length = 0.075f / (radius * 1.12f);
        if (fitted != null)
        {
            FitToLimb(section, point, ref radius, ref length);
        }
        else if ((int)section >= 2)
        {
            FitToBody(point, w, ref radius, ref length);
        }
        Vector3 center = point + w * (radius * length * 0.12f);
        Vector3 probe = point + w * (radius * 0.5f);
        for (int i = 0; i < count; i++)
        {
            if (wounds[i].w <= 0f)
            {
                continue;
            }
            if (sides[i].w < 0f)
            {
                // a slit here already, along the same way: deeper
                if (Vector3.Distance(wounds[i], center) > radius * 0.8f)
                {
                    continue;
                }
                if (Mathf.Abs(Vector3.Dot(w, axes[i])) < 0.5f)
                {
                    continue;
                }
                wounds[i].w = Mathf.Min(wounds[i].w * 1.15f, 0.024f);
                return i;
            }
            if (OutOf(probe, i) < 0.92f)
            {
                // inside a crater already
                return -1;
            }
        }
        int slot;
        if (fitted != null)
        {
            slot = FreeSlot();
            if (slot < 0)
            {
                return -1;
            }
            landedOn[slot] = section;
            stumps[slot] = false;
        }
        else if (count >= 6)
        {
            // full: the oldest slit's slot
            slot = -1;
            for (int k = 0; k < 6; k++)
            {
                int j = (next + k) % 6;
                if (sides[j].w < 0f)
                {
                    slot = j;
                }
                if (slot >= 0)
                {
                    break;
                }
            }
            if (slot < 0)
            {
                return -1;
            }
        }
        else
        {
            slot = count;
            next = (next + 1) % 6;
            count++;
        }
        wounds[slot] = new Vector4(center.x, center.y, center.z, radius);
        axes[slot] = new Vector4(w.x, w.y, w.z, length);
        sides[slot] = new Vector4(wide.x, wide.y, wide.z, -(R() * Mathf.PI * 2f + 0.05f));
        return slot;
    }

    // Stabbed: a slit where it went in (and its blood), and where it comes out, a moment later, if it goes through.
    public void Stabbed(GoreSection section, Vector3 point, Vector3 way, Vector3 wide, bool comesOut, GoreSection outSection, Vector3 outPoint, Vector3 outWay, float after)
    {
        Slit(section, point, way, wide);
        StabBlood(section, point, way, false);
        if (comesOut && isActiveAndEnabled)
        {
            // the out side's section, point and way (checked against the call's registers)
            StartCoroutine(ComesOut(outSection, outPoint, outWay, wide, after));
        }
    }

    // The way out: a slit (and its blood, coming out) a moment after, if there's no wound there yet.
    private IEnumerator ComesOut(GoreSection section, Vector3 point, Vector3 way, Vector3 wide, float after)
    {
        yield return new WaitForSeconds(after);
        if (!Has(section, point))
        {
            Slit(section, point, way, wide);
            StabBlood(section, point, way, true);
        }
    }

    // How long the way out waits after the way in, by how thick the body is there.
    public static float ThroughAfter(float thick)
    {
        return Mathf.Clamp(thick / 2.2f, 0.05f, 0.25f);
    }

    // Whether a slot is a slit.
    public bool IsSlit(int i)
    {
        return i >= 0 && i < count && sides[i].w < 0f;
    }
}
