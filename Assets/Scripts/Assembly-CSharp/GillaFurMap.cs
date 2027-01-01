// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Gilla/ApeFur has an optional "Seamless Tiling Mode" (_FUR_TRIPLANAR) for plain tiling fur
// textures, which maps the fur from the mesh's rest-pose shape. For materials using that mode,
// this copies each mesh's rest-pose positions and normals into UV channels 2 and 3 (once per
// mesh), so the fur stays put on the body while it animates. The default mode uses the mesh UVs
// and needs nothing from this script.
//
// Looking through every mesh in the map (over 13,000) once a second was a steady hitch, so the
// whole map is looked through only when something new may have come in: a scene loading, the
// player's rig changing, an ape joining or leaving (and once more a few seconds later, when its
// cosmetics have loaded), or when Look() is called. In between, every 2 seconds it only looks at
// the skinned meshes and at the meshes under the apes, which is where worn cosmetics end up.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaFurMap : MonoBehaviour
{
    private static readonly Dictionary<Mesh, Mesh> done = new Dictionary<Mesh, Mesh>();
    private static readonly HashSet<Mesh> made = new HashSet<Mesh>();
    private static readonly HashSet<int> seen = new HashSet<int>();
    private static readonly List<MeshFilter> filters = new List<MeshFilter>();
    private static Shader fur;
    private static GillaFurMap me;
    private const float ApeLook = 2f;          // how often the apes and skinned meshes are looked at
    private const float CosmeticsLater = 4f;   // the second whole look after an ape comes or goes
    private float next;                        // the next whole look (0: at once)
    private float later = float.MaxValue;      // a second whole look, once cosmetics have had time to load
    private float nextApes;
    private int apes = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        done.Clear();
        made.Clear();
        seen.Clear();
        GameObject go = new GameObject("GillaFurMap");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaFurMap>();
    }

    // Asks for a look through the whole map on the next frame (e.g. after spawning something with fur on it).
    public static void Look()
    {
        if (me != null) me.next = 0f;
    }

    private void OnEnable()
    {
        me = this;
        SceneManager.sceneLoaded += Loaded;
        MonsterPlayer.RigChanged += RigChanged;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= Loaded;
        MonsterPlayer.RigChanged -= RigChanged;
        if (me == this) me = null;
    }

    private void Loaded(Scene s, LoadSceneMode m) { Soon(); }
    private void RigChanged() { Soon(); }

    // A whole look now, and another once anything that loads a moment later has come in.
    private void Soon()
    {
        next = 0f;
        later = Time.unscaledTime + CosmeticsLater;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        int count = NetworkApe.All.Count;
        if (count != apes)
        {
            apes = count;
            Soon();
        }
        if (now >= later)
        {
            later = float.MaxValue;
            next = 0f;
        }
        if (now >= next)
        {
            next = float.MaxValue;
            nextApes = now + ApeLook;
            if (!FindFur()) return;
            foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Skinned(r);
            foreach (MeshFilter f in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Filter(f);
            return;
        }
        if (now < nextApes) return;
        nextApes = now + ApeLook;
        if (!FindFur()) return;
        foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Skinned(r);
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe ape = NetworkApe.All[i];
            if (ape == null) continue;
            ape.GetComponentsInChildren(true, filters);
            for (int j = 0; j < filters.Count; j++) Filter(filters[j]);
        }
        filters.Clear();
    }

    private static bool FindFur()
    {
        if (fur == null) fur = Shader.Find("Gilla/ApeFur");
        return fur != null;
    }

    private static void Skinned(SkinnedMeshRenderer r)
    {
        if (r == null || !seen.Add(r.GetInstanceID()) || !UsesFur(r)) return;
        Mesh m = Baked(r.sharedMesh);
        if (m != null) r.sharedMesh = m;
    }

    private static void Filter(MeshFilter f)
    {
        if (f == null || !seen.Add(f.GetInstanceID())) return;
        Renderer r = f.GetComponent<Renderer>();
        if (r == null || !UsesFur(r)) return;
        Mesh m = Baked(f.sharedMesh);
        if (m != null) f.sharedMesh = m;
    }

    // Only materials in the shader's seamless tiling mode read UV2/UV3. The default mode follows
    // the mesh UVs (the fur textures are UV-unwrapped skins), so those meshes need no copy.
    private static bool UsesFur(Renderer r)
    {
        foreach (Material m in r.sharedMaterials) if (m != null && m.shader == fur && m.IsKeywordEnabled("_FUR_TRIPLANAR")) return true;
        return false;
    }

    private static Mesh Baked(Mesh src)
    {
        if (src == null) return null;
        if (made.Contains(src)) return null;                // already ours
        Mesh m;
        if (done.TryGetValue(src, out m)) return m;
        if (!src.isReadable) { done[src] = null; return null; }
        m = Instantiate(src);
        m.name = src.name;
        m.SetUVs(2, new List<Vector3>(src.vertices));
        m.SetUVs(3, new List<Vector3>(src.normals));
        done[src] = m;
        made.Add(m);
        return m;
    }
}
