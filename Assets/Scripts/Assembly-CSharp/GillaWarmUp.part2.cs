// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// This file: the practice ape. A hidden copy of the ape's body is drawn whole, capped, shattered, wounded, with
// a rip half, sawn flesh, bone and slice faces (Practice / SawPractice / Piece / Plain / Four); its body is torn
// into a practice corpse (KillPractice), crushed and ripped a frame later (CrushPractice / RipPractice); its
// sounds are loaded (Sounds) and the blood and chunk particles drawn once (PracticeParticles).
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class GillaWarmUp
{
    private Dismemberment crushFrom;

    public static bool KilledPractice { get; private set; }

    private void Practice()
    {
        NetworkObject prefab = Object.FindObjectsByType<NetworkBootstrap>(FindObjectsSortMode.InstanceID).Select(n => n.apePrefab).FirstOrDefault(p => p != null);
        NetworkApe ape = prefab != null ? prefab.GetComponent<NetworkApe>() : null;
        if (ape == null || ape.tearing == null)
        {
            return;
        }
        Dismemberment from = ape.tearing;
        GameObject root = new GameObject("Practice");
        root.SetActive(false);
        root.transform.SetParent(transform, false);
        Dismemberment copy = Instantiate(from, root.transform);
        foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (b != copy)
            {
                DestroyImmediate(b);
            }
        }
        copy.tearSounds = null;
        copy.dropSounds = null;
        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = 0;
        }
        root.SetActive(true);
        SkinnedMeshRenderer[] skins = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null && s.name != "SonarGhost").ToArray();
        foreach (SkinnedMeshRenderer skin in skins)
        {
            Piece(skin, Dismemberment.WithCaps(skin));
        }
        Material[][] caps = skins.Select(Dismemberment.WithCaps).ToArray();
        GillaWounds.On(copy).Practice();
        foreach (SkinnedMeshRenderer skin in skins)
        {
            GillaShatter.Practice(skin, Dismemberment.WithCaps(skin), root.transform);
        }
        for (int i = 0; i < skins.Length; i++)
        {
            GameObject go = new GameObject("PracticeUnhurt");
            go.transform.SetParent(root.transform, false);
            SkinnedMeshRenderer unhurt = go.AddComponent<SkinnedMeshRenderer>();
            unhurt.sharedMesh = skins[i].sharedMesh;
            unhurt.bones = skins[i].bones;
            unhurt.rootBone = skins[i].rootBone;
            unhurt.sharedMaterials = caps[i];
            Piece(unhurt, caps[i]);
        }
        unhurtMats = caps.FirstOrDefault(m => m != null && m.Length != 0);
        Material source = null;
        foreach (SkinnedMeshRenderer skin in skins)
        {
            Piece(skin, skin.sharedMaterials);
            if (source == null)
            {
                source = skin.sharedMaterial;
            }
        }
        if (source != null)
        {
            Vector3[] verts = { Vector3.zero, Vector3.up, Vector3.right };
            ripSkin = new Mesh();
            ripSkin.name = "GillaWarmUpRip";
            ripSkin.SetVertices(verts);
            ripSkin.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back });
            ripSkin.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.right });
            ripSkin.SetUVs(1, new[] { Vector2.zero, Vector2.up, Vector2.right });
            ripSkin.SetUVs(2, new List<Vector3>(verts));
            ripSkin.SetUVs(3, new List<Vector3>(verts));
            BoneWeight one = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            ripSkin.boneWeights = new[] { one, one, one };
            ripSkin.bindposes = new[] { Matrix4x4.identity };
            ripSkin.SetTriangles(new[] { 0, 1, 2 }, 0);
            ripSkin.RecalculateBounds();
            GameObject half = new GameObject("PracticeHalf");
            half.transform.SetParent(root.transform, false);
            SkinnedMeshRenderer halfSkin = half.AddComponent<SkinnedMeshRenderer>();
            halfSkin.sharedMesh = ripSkin;
            halfSkin.bones = new[] { half.transform };
            halfSkin.rootBone = half.transform;
            ripMat = new Material(source);
            ripMat.SetFloat("_RipOn", 1f);
            halfSkin.sharedMaterial = ripMat;
        }
        MonsterWounds.WarmUp(root.transform);
        SawPractice(root.transform);
        KillPractice(root.transform, from);
    }

    // The ape torn into a practice corpse (out of sight, kept still under the practice), after its meshes'
    // rips are begun; the ape's body is kept to be crushed next frame.
    private void KillPractice(Transform under, Dismemberment from)
    {
        KilledPractice = false;
        crushFrom = from;
        if (from == null)
        {
            return;
        }
        foreach (SkinnedMeshRenderer s in from.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string name = s.name;
            if (name.EndsWith("ArmL") || name.EndsWith("ArmR") || name == "SonarGhost")
            {
                continue;
            }
            Mesh mesh = s.sharedMesh;
            if (!GillaRip.Cuttable(mesh) || cutting.Contains(mesh))
            {
                continue;
            }
            GillaRip.Begin(mesh, 7, GillaRip.Along.Middle);
            cutting.Add(mesh);
        }
        Dismemberment copy = Instantiate(from, new Vector3(0f, -5000f, 0f), Quaternion.identity);
        foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (b != copy)
            {
                DestroyImmediate(b);
            }
        }
        copy.tearSounds = null;
        copy.dropSounds = null;
        copy.spawnPieces = true;
        GillaCorpse corpse = null;
        // RECOVERY: unsure — where the build's try starts (taken to cover the tear and the corpse only).
        try
        {
            copy.Tear(ApePart.Head, Vector3.up);
            byte torn = NetworkApe.TornBit(ApePart.Head);
            corpse = GillaCorpse.Make(copy, -77777, torn, Vector3.zero, true);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaWarmUp] the practice kill: " + e.Message);
        }
        if (corpse != null)
        {
            GillaCorpse.All.Remove(corpse);
            foreach (Rigidbody rb in corpse.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
            }
            corpse.transform.SetParent(under, false);
            corpse.transform.localPosition = Vector3.zero;
            foreach (Transform t in corpse.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 0;
            }
            KilledPractice = true;
        }
        Destroy(copy.gameObject);
    }

    // Another copy of the ape's body, wounded and crushed on the chest; once the wounds are done, ripped.
    private void CrushPractice()
    {
        if (crushFrom == null)
        {
            return;
        }
        Dismemberment copy = null;
        try
        {
            copy = Instantiate(crushFrom, new Vector3(0f, -5200f, 0f), Quaternion.identity);
            foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b != copy)
                {
                    DestroyImmediate(b);
                }
            }
            copy.tearSounds = null;
            copy.dropSounds = null;
            copy.spawnPieces = true;
            Destroy(copy.gameObject, 20f);
            GillaWounds wounds = GillaWounds.On(copy);
            wounds.Practice();
            Vector3 at = wounds.NearestSkin(GoreSection.Torso, new Vector3(0f, -0.08f, 0.14f));
            wounds.Crush(GoreSection.Torso, at, Vector3.back);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaWarmUp] the practice crush: " + e.Message);
        }
        practising = true;
        List<Mesh> cuts = cutting;
        float until = Time.realtimeSinceStartup + 6f;
        GillaWounds.ThenAll(() => RipPractice(copy, cuts, until));
    }

    // The crushed copy torn into a practice corpse and ripped, once the rips begun are ready (or 6 s on).
    private static void RipPractice(Dismemberment copy, List<Mesh> cuts, float until)
    {
        if (copy == null)
        {
            practising = false;
            return;
        }
        if (KillCam.Local != null && Time.realtimeSinceStartup < until && !cuts.All(m => GillaRip.IsReady(m, 7, GillaRip.Along.Middle)))
        {
            GillaWounds.Later(() => RipPractice(copy, cuts, until));
            return;
        }
        try
        {
            byte torn = 0;
            foreach (ApePart id in new[] { ApePart.Head, ApePart.ArmL, ApePart.ArmR })
            {
                Dismemberment.Part part = copy.Find(id);
                if (part != null && part.torn)
                {
                    torn |= NetworkApe.TornBit(id);
                }
            }
            GillaCorpse corpse = GillaCorpse.Make(copy, -77778, torn, Vector3.zero, true);
            GillaCorpse.PracticeRip(corpse);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaWarmUp] the practice rip: " + e.Message);
            GillaRip.Drop(7);
        }
        practising = false;
        Destroy(copy.gameObject);
    }

    // Sawn flesh (skinned, baked, own, sliced), the slice face, sawn bone, and the rip half's sawn pieces, each
    // drawn plainly once.
    private void SawPractice(Transform under)
    {
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        if (gore == null || gore.lump == null)
        {
            return;
        }
        fleshMat = new Material(gore.lump);
        fleshMat.name = "GillaWarmUpFlesh";
        fleshMat.SetFloat("_Open", 1f);
        Vector3[] verts = { Vector3.zero, Vector3.up, Vector3.right };

        Mesh flesh = Tri("GillaWarmUpFlesh", verts);
        GillaRip.FleshChannels(flesh);
        BoneWeight one = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
        flesh.boneWeights = new[] { one, one, one };
        flesh.bindposes = new[] { Matrix4x4.identity };
        flesh.SetTriangles(new[] { 0, 1, 2 }, 0);
        flesh.RecalculateBounds();
        baked.Add(flesh);
        GameObject go = new GameObject("PracticeSawFlesh");
        go.transform.SetParent(under, false);
        SkinnedMeshRenderer skin = go.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = flesh;
        skin.bones = new[] { go.transform };
        skin.rootBone = go.transform;
        skin.sharedMaterial = fleshMat;
        Mesh fleshBaked = new Mesh();
        fleshBaked.name = "GillaWarmUpFleshBaked";
        skin.BakeMesh(fleshBaked, false);
        GillaRip.FleshChannels(fleshBaked);
        Plain("PracticeSawFleshBaked", fleshBaked, fleshMat);
        Mesh own = Instantiate(flesh);
        own.name = "GillaWarmUpFleshOwn";
        own.bindposes = new Matrix4x4[0];
        own.boneWeights = new BoneWeight[0];
        Plain("PracticeSawFleshOwn", own, fleshMat);
        Plain("PracticeSawFleshSliced", Four(own), fleshMat);
        Plain("PracticeSawFleshBakedSliced", Four(fleshBaked), fleshMat);

        Mesh face = Tri("GillaWarmUpSliceFace", verts);
        GillaRip.FleshChannels(face);
        face.SetTriangles(new[] { 0, 1, 2 }, 0);
        face.RecalculateBounds();
        Plain("PracticeSawSliceFace", face, fleshMat);

        if (gore.bone != null)
        {
            boneMat = new Material(gore.bone);
            boneMat.name = "GillaWarmUpBone";
            boneMat.SetFloat("_Open", 1f);
            Mesh bone = Tri("GillaWarmUpBone", verts);
            bone.SetTriangles(new[] { 0, 1, 2 }, 0);
            bone.RecalculateBounds();
            Plain("PracticeSawBone", bone, boneMat);
            Plain("PracticeSawBoneSliced", Four(bone), boneMat);
        }

        if (ripSkin == null || ripMat == null)
        {
            return;
        }
        Transform half = under.Find("PracticeHalf");
        SkinnedMeshRenderer halfSkin = half != null ? half.GetComponent<SkinnedMeshRenderer>() : null;
        if (halfSkin == null)
        {
            return;
        }
        Mesh ripBaked = new Mesh();
        ripBaked.name = "GillaWarmUpRipBaked";
        halfSkin.BakeMesh(ripBaked, false);
        Plain("PracticeSawPiece", ripBaked, ripMat);
        Plain("PracticeSawPieceSliced", Four(ripBaked), ripMat);
        if (unhurtMats == null)
        {
            return;
        }
        GameObject stump = new GameObject("PracticeSawStumpUnhurt");
        stump.transform.SetParent(under, false);
        SkinnedMeshRenderer stumpSkin = stump.AddComponent<SkinnedMeshRenderer>();
        stumpSkin.sharedMesh = ripSkin;
        stumpSkin.bones = new[] { stump.transform };
        stumpSkin.rootBone = stump.transform;
        stumpSkin.sharedMaterials = unhurtMats;
        foreach (Material mat in unhurtMats)
        {
            Plain("PracticeSawPieceUnhurt", ripBaked, mat);
            Plain("PracticeSawPieceUnhurtSliced", Four(ripBaked), mat);
        }
    }

    // The saw meshes' shared start (the build writes it out for each): one triangle facing back with the gore
    // shaders' uv channels (uv1 = (0,0,0,1), uv2 = (0.1,1), uv3 = the vertices).
    // RECOVERY: unsure — a helper of the rebuild (not in the build), so the three copies read as one.
    private static Mesh Tri(string name, Vector3[] verts)
    {
        Mesh m = new Mesh();
        m.name = name;
        m.SetVertices(verts);
        m.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back });
        m.SetUVs(0, new List<Vector2> { Vector2.zero, Vector2.up, Vector2.right });
        m.SetUVs(1, new List<Vector4> { new Vector4(0f, 0f, 0f, 1f), new Vector4(0f, 0f, 0f, 1f), new Vector4(0f, 0f, 0f, 1f) });
        m.SetUVs(2, new List<Vector2> { new Vector2(0.1f, 1f), new Vector2(0.1f, 1f), new Vector2(0.1f, 1f) });
        m.SetUVs(3, new List<Vector3>(verts));
        return m;
    }

    // A plain renderer of mesh with mat under the warm-up (the mesh is destroyed with it).
    private void Plain(string name, Mesh mesh, Material mat)
    {
        if (mesh == null)
        {
            return;
        }
        if (!baked.Contains(mesh))
        {
            baked.Add(mesh);
        }
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // A whole copy of a mesh without its skinning (as a sliced piece is).
    private Mesh Four(Mesh from)
    {
        Mesh m = new Mesh();
        m.name = from.name + "_Four";
        m.SetVertices(from.vertices);
        Vector3[] normals = from.normals;
        if (normals.Length == from.vertexCount)
        {
            m.SetNormals(normals);
        }
        Vector4[] tangents = from.tangents;
        if (tangents.Length == from.vertexCount)
        {
            m.SetTangents(tangents);
        }
        Color[] colors = from.colors;
        if (colors.Length == from.vertexCount)
        {
            m.SetColors(colors);
        }
        for (int ch = 0; ch < 8; ch++)
        {
            if (from.HasVertexAttribute((UnityEngine.Rendering.VertexAttribute)(ch + 4)))
            {
                List<Vector4> uvs = new List<Vector4>();
                from.GetUVs(ch, uvs);
                m.SetUVs(ch, uvs);
            }
        }
        m.subMeshCount = from.subMeshCount;
        for (int i = 0; i < from.subMeshCount; i++)
        {
            m.SetTriangles(from.GetTriangles(i), i);
        }
        m.RecalculateBounds();
        baked.Add(m);
        return m;
    }

    // Every sound the gore, the ape's tearing and the dynamite play, loaded now.
    private static void Sounds()
    {
        List<AudioClip> clips = new List<AudioClip>();

        void Add(AudioClip[] these)
        {
            if (these != null)
            {
                clips.AddRange(these);
            }
        }

        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        if (gore != null)
        {
            Add(gore.punchSounds);
        }
        foreach (NetworkBootstrap n in Object.FindObjectsByType<NetworkBootstrap>(FindObjectsSortMode.InstanceID))
        {
            NetworkApe ape = n.apePrefab != null ? n.apePrefab.GetComponent<NetworkApe>() : null;
            if (ape != null && ape.tearing != null)
            {
                Add(ape.tearing.tearSounds);
                Add(ape.tearing.dropSounds);
            }
            if (n.tearing != null && n.tearing.copies != null)
            {
                foreach (Dismemberment d in n.tearing.copies)
                {
                    if (d != null)
                    {
                        Add(d.tearSounds);
                        Add(d.dropSounds);
                    }
                }
            }
        }
        GillaSpawnables spawnables = GillaSpawnables.Get();
        GillaDynamite dynamite = spawnables != null && spawnables.dynamite != null ? spawnables.dynamite.GetComponent<GillaDynamite>() : null;
        if (dynamite != null)
        {
            clips.Add(dynamite.lightSound);
            if (dynamite.hiss != null)
            {
                clips.Add(dynamite.hiss.clip);
            }
            if (dynamite.blast != null)
            {
                Add(dynamite.blast.booms);
            }
        }
        foreach (AudioClip clip in clips)
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }
    }

    // The skin baked as it stands, drawn whole and as a sliced piece.
    private void Piece(SkinnedMeshRenderer skin, Material[] mats)
    {
        Mesh mesh = new Mesh();
        mesh.name = "GillaWarmUpPiece";
        skin.BakeMesh(mesh, false);
        baked.Add(mesh);
        GameObject go = new GameObject("PracticePiece");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        GameObject sliced = new GameObject("PracticePieceSliced");
        sliced.transform.SetParent(transform, false);
        sliced.AddComponent<MeshFilter>().sharedMesh = Four(mesh);
        sliced.AddComponent<MeshRenderer>().sharedMaterials = mats;
    }

    // The gore's blood spray and chunks, fired once at the warm-up (too small and short to see).
    private void PracticeParticles()
    {
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        if (gore == null)
        {
            return;
        }
        if (gore.spray != null)
        {
            Blood.Spray(transform, Vector3.up, gore.spray, 0.3f, 2, 1, 0.001f);
        }
        if (gore.chunk == null)
        {
            return;
        }
        if (gore.chunkMaterial != null)
        {
            GillaWounds.Chunks(transform.position, Vector3.up, gore.chunk, gore.chunkMaterial, 1, 0.0001f, 0.0001f, 0.01f, 38f);
        }
        if (gore.chipMaterial != null)
        {
            GillaWounds.Chunks(transform.position, Vector3.up, gore.chunk, gore.chipMaterial, 1, 0.0001f, 0.0001f, 0.01f, 38f);
        }
    }
}
