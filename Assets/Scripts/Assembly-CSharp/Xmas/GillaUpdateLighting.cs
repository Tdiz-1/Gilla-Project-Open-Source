// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the update's own baked lighting, with no baking here. The update (Gilla 1.0.37) is lit by 24
// directional lightmaps and a light-probe set; those are copied from it into
// Assets/Xmas/UpdateLighting/Resources/GillaUpdateLighting. Which object uses which patch of which lightmap can't be
// exported, so it was read out of the update's APK into GillaUpdateLighting.bytes: the GameObject name, world
// position and rotation of each of its 13,581 lightmapped objects with its lightmap and patch, the bake state of its
// 2,559 lamps, and where its 5,293 unlightmapped objects are. Each patch was re-fitted to our own mesh's lightmap UVs
// (our meshes are the same unwraps, scaled a little differently), and the row records which mesh (name + vertex count)
// that was; 66 objects whose mesh here isn't the update's (the ModeCave shell, the Sandbox warehouse plates, the Tunnels
// evaporators and a few more) can't take the update's lightmap, so they're marked to keep their own baked lighting. An
// object whose mesh has changed since the fit (another name or vertex count) also keeps its own lighting, so a later
// mesh swap can't put a patch in the wrong place; re-run the extraction scripts to fit it again.
// When Main loads (in Play and on the headset), this finds each of those objects in our scene by name and position
// (within 3 mm; closest rotation breaks ties), hands Unity the update's lightmaps and probes, puts each found object on
// its patch, and marks the update's baked lamps as baked (so they aren't drawn a second time in real time). Objects the
// update doesn't lightmap are taken off the old lightmaps (they're lit by the probes, as in the update). Objects that
// aren't in the update at all, and the 63 above, keep their own (Bakery) lightmap and placement: those old lightmaps are
// appended after the update's. Bakery's loader is stopped for that scene so it can't put the old lighting back.
// Nothing in the scene is changed. In the editor (not playing), GillaUpdateLightingSceneView shows the same lighting in
// the Scene view and puts the scene's own back before every save. To go back to the scene's own (Bakery) lighting, set
// On to false or delete Assets/Xmas/UpdateLighting.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

[DefaultExecutionOrder(32000)]
public class GillaUpdateLighting : MonoBehaviour
{
    public static bool On = true;
    // The 74 MB probe set. The old GillaLightmaps skipped probes in the editor (it seemed to stall Play); this one
    // hands them over in the editor too, so Play looks like the headset. Set false if Play stalls.
    public static bool ProbesInEditor = true;
    public const string Folder = "GillaUpdateLighting";
    public const string SceneName = "Main";
    private const float Near = 0.003f;
    private const string Tag = "[GillaUpdateLighting] ";

    public static string LastReport { get; private set; }

    private static Table cachedTable;
    private static LightmapData[] cachedMaps;
    private static LightProbes cachedProbes;
    private static Texture2D neutralDir;

    private Session session;
    private int checks;
    private bool recheck = true;
    private bool toldBack;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }

    // after the scene's Awake/OnEnable (so after Bakery's Awake) and before any Start
    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (!On || scene.name != SceneName)
        {
            return;
        }
        Stopwatch watch = Stopwatch.StartNew();
        Session s = Session.Begin(scene, ProbesInEditor || !Application.isEditor);
        if (s == null)
        {
            return;
        }
        int bakery = StopBakery(scene);
        GameObject go = new GameObject("GillaUpdateLighting");
        SceneManager.MoveGameObjectToScene(go, scene);
        GillaUpdateLighting me = go.AddComponent<GillaUpdateLighting>();
        me.session = s;
        int batched = s.Apply();
        watch.Stop();
        LastReport = s.Describe() + "; Bakery's loader stopped: " + bakery
            + (batched > 0 ? "; " + batched + " found objects are static-batched, so their patch can't be placed (turn off Static Batching for this platform)" : "")
            + "; " + watch.ElapsedMilliseconds + " ms";
        Debug.Log(Tag + LastReport);
        if (batched > 0)
        {
            Debug.LogWarning(Tag + batched + " objects were static-batched before their lighting could be set: they keep the old lightmap placement. The Quest build has static batching off; for Play in the editor turn it off in Player Settings (this platform).");
        }
    }

    private void Start()
    {
        // Unity can put the scene's own lighting data back after Awake, and any Bakery loader still on would in its
        // Start: this runs after both (execution order 32000).
        session.Apply();
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += SceneChanged;
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= SceneChanged;
    }

    private void SceneChanged(Scene from, Scene to)
    {
        recheck = true;
    }

    private void LateUpdate()
    {
        if (session == null)
        {
            return;
        }
        // Bakery puts its own (non-directional) mode back whenever the active scene changes: keep the update's
        session.KeepMode();
        // and the lightmaps themselves: every half second for the first ten seconds, and after a scene change
        if (recheck || (checks < 20 && Time.frameCount % 30 == 0))
        {
            recheck = false;
            checks++;
            if (!session.Ours())
            {
                session.Apply();
                if (!toldBack)
                {
                    toldBack = true;
                    Debug.Log(Tag + "the lighting had been changed back after load: put the update's on again");
                }
            }
        }
    }

    // a direction map that changes nothing (direction 0, rebalancing 1), for old non-directional lightmaps kept while
    // the update's directional mode is on
    private static Texture2D NeutralDir()
    {
        if (neutralDir == null)
        {
            neutralDir = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            neutralDir.name = "GillaUpdateLighting neutral direction";
            neutralDir.hideFlags = HideFlags.DontSave;
            Color32[] c = new Color32[16];
            for (int i = 0; i < c.Length; i++)
            {
                c[i] = new Color32(128, 128, 128, 128);
            }
            neutralDir.SetPixels32(c);
            neutralDir.Apply(false, true);
        }
        return neutralDir;
    }

    // One application of the update's lighting to a loaded Main scene: used by the component above (Play and the
    // headset) and by the editor's Scene-view preview (GillaUpdateLightingSceneView). Begin must run while the scene
    // still has its own lighting (it reads the old placement of the objects that keep it).
    public sealed class Session
    {
        public Table table;
        public Result result;
        public LightmapData[] maps;      // the update's, then the old ones kept
        public LightProbes probes;       // null: leave the probes alone
        public int oldMaps;
        public int oldLoaded;            // old lightmaps (with a texture) loaded when the scene started
        public int keptMissing;          // objects that keep their own lighting but whose old lightmap isn't there

        public static Session Begin(Scene scene, bool withProbes)
        {
            Table t = cachedTable ?? (cachedTable = Table.Load());
            LightmapData[] m = cachedMaps ?? (cachedMaps = LoadMaps(t));
            if (t == null || m == null)
            {
                return null;
            }
            if (withProbes && cachedProbes == null)
            {
                cachedProbes = Resources.Load<LightProbes>(Folder + "/LightProbes");
            }
            Session s = new Session();
            s.table = t;
            s.probes = withProbes ? cachedProbes : null;
            s.result = Match(scene, t);
            s.oldMaps = s.Keep(m);
            return s;
        }

        public string Describe()
        {
            Result r = result;
            return r.renderers.Length + " of the update's " + table.RendererCount + " lightmapped objects found, "
                + (r.renderers.Length - r.keptMesh) + " lit by its " + table.Slots + " lightmaps; " + r.keptMesh
                + " keep their own baked lighting (their mesh here isn't the update's" + (r.meshChanged > 0 ? ", " + r.meshChanged + " of them changed since the fit" : "") + "); " + r.unlitLit
                + " that the update doesn't lightmap taken off the old lightmaps; " + r.ownLit + " not in the update keep their own baked lighting ("
                + oldMaps + " old lightmaps kept for these); "
                + r.lights.Length + " lamps set as in the update (" + r.lightsBaked + " baked, " + (r.lights.Length - r.lightsBaked)
                + " real-time); probes " + (probes != null ? "on" : "left as they were") + "; old lightmaps loaded at start: " + oldLoaded
                + (keptMissing > 0 ? "; WARNING " + keptMissing + " objects that keep their own lighting have no old lightmap (left unlit)" : "");
        }

        // the objects that keep their own baked lighting: the found ones marked so in the table (their mesh isn't the
        // update's) and ours that aren't in the update. Their current lightmaps (Bakery's, applied in its Awake) are
        // put after the update's. Returns how many old lightmaps that keeps.
        private int Keep(LightmapData[] updateMaps)
        {
            LightmapData[] old = LightmapSettings.lightmaps;
            for (int i = 0; i < old.Length; i++)
            {
                if (old[i] != null && old[i].lightmapColor != null)
                {
                    oldLoaded++;
                }
            }
            Dictionary<int, int> slotOf = new Dictionary<int, int>();
            List<LightmapData> all = new List<LightmapData>(updateMaps);
            List<MeshRenderer> kr = new List<MeshRenderer>();
            List<int> ks = new List<int>();
            List<Vector4> kst = new List<Vector4>();
            Texture2D dir = table.Mode == (int)LightmapsMode.CombinedDirectional ? NeutralDir() : null;
            int Slot(MeshRenderer m)
            {
                int i = m.lightmapIndex;
                if (i < 0 || i >= old.Length || old[i] == null || old[i].lightmapColor == null)
                {
                    if (i >= 0 && i < old.Length)
                    {
                        keptMissing++;
                    }
                    return -1;
                }
                if (!slotOf.TryGetValue(i, out int slot))
                {
                    slot = all.Count;
                    slotOf[i] = slot;
                    LightmapData d = new LightmapData();
                    d.lightmapColor = old[i].lightmapColor;
                    d.lightmapDir = old[i].lightmapDir != null ? old[i].lightmapDir : dir;
                    d.shadowMask = old[i].shadowMask;
                    all.Add(d);
                }
                return slot;
            }
            for (int i = 0; i < result.renderers.Length; i++)
            {
                MeshRenderer m = result.renderers[i];
                if (m != null && !result.Placed(table, i))
                {
                    kr.Add(m);
                    ks.Add(Slot(m));
                    kst.Add(m.lightmapScaleOffset);
                }
            }
            foreach (MeshRenderer m in result.own)
            {
                int slot = m != null ? Slot(m) : -1;
                if (slot >= 0)
                {
                    kr.Add(m);
                    ks.Add(slot);
                    kst.Add(m.lightmapScaleOffset);
                }
            }
            result.kept = kr.ToArray();
            result.keptSlot = ks.ToArray();
            result.keptScaleOffset = kst.ToArray();
            maps = all.ToArray();
            return all.Count - updateMaps.Length;
        }

        public bool Ours()
        {
            LightmapData[] now = LightmapSettings.lightmaps;
            return now.Length == maps.Length && now.Length > 0 && now[0].lightmapColor == maps[0].lightmapColor
                && LightmapSettings.lightmapsMode == (LightmapsMode)table.Mode;
        }

        public void KeepMode()
        {
            if (LightmapSettings.lightmapsMode != (LightmapsMode)table.Mode)
            {
                LightmapSettings.lightmapsMode = (LightmapsMode)table.Mode;
            }
        }

        // returns how many found objects are static-batched (their patch is baked into the batch and can't be moved)
        public int Apply()
        {
            LightmapSettings.lightmapsMode = (LightmapsMode)table.Mode;
            LightmapSettings.lightmaps = maps;
            if (probes != null && LightmapSettings.lightProbes != probes)
            {
                LightmapSettings.lightProbes = probes;
            }
            int batched = 0;
            MeshRenderer[] rs = result.renderers;
            for (int i = 0; i < rs.Length; i++)
            {
                MeshRenderer r = rs[i];
                if (r == null)
                {
                    continue;
                }
                int e = result.entry[i];
                if (!result.Placed(table, i))
                {
                    continue;   // keeps its own lighting: below
                }
                r.lightmapIndex = table.rLightmap[e];
                if (r.isPartOfStaticBatch)
                {
                    batched++;
                }
                else
                {
                    r.lightmapScaleOffset = table.rScaleOffset[e];
                }
            }
            MeshRenderer[] unlit = result.unlit;
            for (int i = 0; i < unlit.Length; i++)
            {
                MeshRenderer r = unlit[i];
                if (r != null && r.lightmapIndex >= 0 && r.lightmapIndex < 0xFFFE)
                {
                    r.lightmapIndex = -1;
                }
            }
            MeshRenderer[] kept = result.kept;
            for (int i = 0; kept != null && i < kept.Length; i++)
            {
                MeshRenderer r = kept[i];
                if (r == null)
                {
                    continue;
                }
                r.lightmapIndex = result.keptSlot[i];
                if (result.keptSlot[i] >= 0 && !r.isPartOfStaticBatch)
                {
                    r.lightmapScaleOffset = result.keptScaleOffset[i];
                }
            }
            Light[] ls = result.lights;
            for (int i = 0; i < ls.Length; i++)
            {
                Light l = ls[i];
                if (l == null)
                {
                    continue;
                }
                int e = result.lightEntry[i];
                LightBakingOutput o = new LightBakingOutput();
                o.probeOcclusionLightIndex = table.lProbe[e];
                o.occlusionMaskChannel = table.lMask[e];
                o.lightmapBakeType = (LightmapBakeType)table.lBake[e];
                o.mixedLightingMode = (MixedLightingMode)table.lMixed[e];
                o.isBaked = table.lBaked[e];
                l.bakingOutput = o;
            }
            return batched;
        }
    }

    private static LightmapData[] LoadMaps(Table t)
    {
        if (t == null)
        {
            return null;
        }
        LightmapData[] m = new LightmapData[t.Slots];
        for (int i = 0; i < m.Length; i++)
        {
            Texture2D light = Resources.Load<Texture2D>(Folder + "/Lightmap-" + i + "_comp_light");
            Texture2D dir = Resources.Load<Texture2D>(Folder + "/Lightmap-" + i + "_comp_dir");
            if (light == null)
            {
                Debug.LogError(Tag + "missing Lightmap-" + i + "_comp_light in Resources/" + Folder + ": not using the update's lighting");
                return null;
            }
            LightmapData d = new LightmapData();
            d.lightmapColor = light;
            d.lightmapDir = dir;
            m[i] = d;
        }
        return m;
    }

    private static int StopBakery(Scene scene)
    {
        int n = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour b in root.GetComponents<MonoBehaviour>())
            {
                if (b != null && b.enabled && b.GetType().Name == "ftLightmapsStorage")
                {
                    b.enabled = false;
                    n++;
                }
            }
        }
        return n;
    }

    // ---- matching (also used by the editor check, GillaUpdateLightingCheck) ----------------------------------------

    public sealed class Result
    {
        public MeshRenderer[] renderers;   // found: entry[i] is its row in the table
        public int[] entry;
        public bool[] meshOk;              // its mesh is the one the patch was fitted to
        public int keptMesh;               // of those, how many keep their own lighting (mesh differs from the update's)
        public int meshChanged;            // of those, how many because their mesh changed since the fit
        public MeshRenderer[] others;      // ours, not in the update's lightmapped list (unlit + own)
        public int othersLit;              // of those, how many were on a lightmap
        public MeshRenderer[] unlit;       // ours that the update has but doesn't lightmap
        public int unlitLit;
        public MeshRenderer[] own;         // ours that aren't in the update at all
        public int ownLit;
        public MeshRenderer[] kept;        // set by the component: keep their own lightmap, in slot keptSlot[i]
        public int[] keptSlot;
        public Vector4[] keptScaleOffset;
        public Light[] lights;
        public int[] lightEntry;
        public int lightsBaked;
        public Light[] otherLights;
        public bool[] rendererUsed;        // per table row: found in this scene
        public bool[] lightUsed;

        // found object i goes on the update's lightmap
        public bool Placed(Table t, int i)
        {
            return t.rLightmap[entry[i]] >= 0 && meshOk[i];
        }
    }

    public static Result Match(Scene scene, Table t)
    {
        List<MeshRenderer> all = new List<MeshRenderer>(20000);
        List<Light> lamps = new List<Light>(4000);
        List<MeshRenderer> buf = new List<MeshRenderer>();
        List<Light> lbuf = new List<Light>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            root.GetComponentsInChildren(true, buf);
            all.AddRange(buf);
            root.GetComponentsInChildren(true, lbuf);
            lamps.AddRange(lbuf);
        }
        Result res = new Result();
        res.rendererUsed = new bool[t.RendererCount];
        res.lightUsed = new bool[t.LightCount];
        Grid rg = new Grid(t.rName, t.rPos);
        List<MeshRenderer> found = new List<MeshRenderer>(t.RendererCount);
        List<int> entry = new List<int>(t.RendererCount);
        List<bool> meshOk = new List<bool>(t.RendererCount);
        List<MeshRenderer> others = new List<MeshRenderer>();
        List<MeshRenderer> unlit = new List<MeshRenderer>();
        List<MeshRenderer> own = new List<MeshRenderer>();
        Grid ug = new Grid(t.uName, t.uPos);
        bool[] uUsed = new bool[t.uName.Length];
        Quaternion[] uRot = new Quaternion[t.uName.Length];
        for (int i = 0; i < all.Count; i++)
        {
            MeshRenderer r = all[i];
            int e = Find(t, rg, t.rPos, t.rRot, res.rendererUsed, r.transform, r.gameObject.name);
            if (e >= 0)
            {
                res.rendererUsed[e] = true;
                found.Add(r);
                entry.Add(e);
                bool ok = true;
                int mn = t.rMeshName[e];
                if (t.rLightmap[e] >= 0 && mn >= 0)
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Mesh mesh = mf != null ? mf.sharedMesh : null;
                    ok = mesh != null && mesh.vertexCount == t.rMeshVerts[e] && mesh.name == t.Strings[mn];
                    if (!ok)
                    {
                        res.meshChanged++;
                    }
                }
                meshOk.Add(ok);
                if (t.rLightmap[e] < 0 || !ok)
                {
                    res.keptMesh++;
                }
                continue;
            }
            bool lit = r.lightmapIndex >= 0 && r.lightmapIndex < 0xFFFE;
            others.Add(r);
            if (lit)
            {
                res.othersLit++;
            }
            int u = Find(t, ug, t.uPos, uRot, uUsed, r.transform, r.gameObject.name);
            if (u >= 0)
            {
                uUsed[u] = true;
                unlit.Add(r);
                if (lit)
                {
                    res.unlitLit++;
                }
            }
            else
            {
                own.Add(r);
                if (lit)
                {
                    res.ownLit++;
                }
            }
        }
        Grid lg = new Grid(t.lName, t.lPos);
        List<Light> lfound = new List<Light>();
        List<int> lentry = new List<int>();
        List<Light> lothers = new List<Light>();
        for (int i = 0; i < lamps.Count; i++)
        {
            Light l = lamps[i];
            int e = Find(t, lg, t.lPos, t.lRot, res.lightUsed, l.transform, l.gameObject.name);
            if (e >= 0)
            {
                res.lightUsed[e] = true;
                lfound.Add(l);
                lentry.Add(e);
                if (t.lBaked[e])
                {
                    res.lightsBaked++;
                }
            }
            else
            {
                lothers.Add(l);
            }
        }
        res.renderers = found.ToArray();
        res.entry = entry.ToArray();
        res.meshOk = meshOk.ToArray();
        res.others = others.ToArray();
        res.unlit = unlit.ToArray();
        res.own = own.ToArray();
        res.lights = lfound.ToArray();
        res.lightEntry = lentry.ToArray();
        res.otherLights = lothers.ToArray();
        return res;
    }

    private static int Find(Table t, Grid grid, Vector3[] pos, Quaternion[] rot, bool[] used, Transform tr, string name)
    {
        if (!t.Names.TryGetValue(name, out int id))
        {
            return -1;
        }
        Vector3 p = tr.position;
        Quaternion q = tr.rotation;
        Cell c = Cell.Of(id, p);
        int best = -1;
        float bestScore = float.MaxValue;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int i = grid.Head(new Cell(id, c.x + dx, c.y + dy, c.z + dz)); i >= 0; i = grid.Next(i))
                    {
                        if (used[i])
                        {
                            continue;
                        }
                        float d = Vector3.Distance(pos[i], p);
                        if (d > Near)
                        {
                            continue;
                        }
                        float score = d + (1f - Mathf.Abs(Quaternion.Dot(rot[i], q)));
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = i;
                        }
                    }
                }
            }
        }
        return best;
    }

    public struct Cell : IEquatable<Cell>
    {
        public readonly int n, x, y, z;

        public Cell(int n, int x, int y, int z)
        {
            this.n = n; this.x = x; this.y = y; this.z = z;
        }

        // centimetre cells; a lookup also tries the 26 around, so 3 mm always lands
        public static Cell Of(int n, Vector3 p)
        {
            return new Cell(n, Mathf.FloorToInt(p.x * 100f + 0.5f), Mathf.FloorToInt(p.y * 100f + 0.5f), Mathf.FloorToInt(p.z * 100f + 0.5f));
        }

        public bool Equals(Cell o)
        {
            return n == o.n && x == o.x && y == o.y && z == o.z;
        }

        public override bool Equals(object o)
        {
            return o is Cell c && Equals(c);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = n;
                h = h * 397 ^ x;
                h = h * 397 ^ y;
                h = h * 397 ^ z;
                return h;
            }
        }
    }

    // table rows bucketed by name + centimetre cell, each bucket in table order
    public sealed class Grid
    {
        private readonly Dictionary<Cell, int> head = new Dictionary<Cell, int>();
        private readonly int[] next;

        public Grid(int[] names, Vector3[] pos)
        {
            next = new int[names.Length];
            for (int i = names.Length - 1; i >= 0; i--)
            {
                Cell c = Cell.Of(names[i], pos[i]);
                next[i] = head.TryGetValue(c, out int h) ? h : -1;
                head[c] = i;
            }
        }

        public int Head(Cell c)
        {
            return head.TryGetValue(c, out int h) ? h : -1;
        }

        public int Next(int i)
        {
            return next[i];
        }
    }

    // ---- the table read out of the update's APK (layout written by the extraction script, see the file header) ----

    public sealed class Table
    {
        public int Mode;
        public int Slots;
        public string[] Strings;
        public Dictionary<string, int> Names;
        public int[] rName, rPath, rLightmap;
        public int[] rMeshName, rMeshVerts;   // the mesh each patch was fitted to (version 3; -1: not checked)
        public Vector3[] rPos;
        public Quaternion[] rRot;
        public Vector4[] rScaleOffset;
        public int[] lName, lPath, lProbe, lMask, lBake, lMixed;
        public Vector3[] lPos;
        public Quaternion[] lRot;
        public bool[] lBaked;
        public int[] uName;                // the update's objects that aren't lightmapped (version 2)
        public Vector3[] uPos;

        public int RendererCount { get { return rName.Length; } }
        public int LightCount { get { return lName.Length; } }

        public static Table Load()
        {
            TextAsset asset = Resources.Load<TextAsset>(Folder + "/GillaUpdateLighting");
            if (asset == null)
            {
                return null;
            }
            try
            {
                return Read(asset.bytes);
            }
            catch (Exception ex)
            {
                Debug.LogError(Tag + "couldn't read the table: " + ex.Message);
                return null;
            }
            finally
            {
                Resources.UnloadAsset(asset);
            }
        }

        public static Table Read(byte[] bytes)
        {
            using (BinaryReader b = new BinaryReader(new MemoryStream(bytes)))
            {
                if (new string(b.ReadChars(4)) != "GULT")
                {
                    throw new InvalidDataException("not a lighting table");
                }
                int version = b.ReadInt32();
                if (version < 1 || version > 3)
                {
                    throw new InvalidDataException("table version " + version + " isn't known");
                }
                Table t = new Table();
                t.Mode = b.ReadInt32();
                t.Slots = b.ReadInt32();
                int ns = b.ReadInt32();
                t.Strings = new string[ns];
                t.Names = new Dictionary<string, int>(ns);
                for (int i = 0; i < ns; i++)
                {
                    t.Strings[i] = b.ReadString();
                    t.Names[t.Strings[i]] = i;
                }
                int nr = b.ReadInt32();
                t.rName = new int[nr]; t.rPath = new int[nr]; t.rLightmap = new int[nr];
                t.rPos = new Vector3[nr]; t.rRot = new Quaternion[nr]; t.rScaleOffset = new Vector4[nr];
                t.rMeshName = new int[nr]; t.rMeshVerts = new int[nr];
                for (int i = 0; i < nr; i++)
                {
                    t.rName[i] = b.ReadInt32();
                    t.rPath[i] = b.ReadInt32();
                    t.rPos[i] = new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                    t.rRot[i] = new Quaternion(b.ReadSingle(), b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                    t.rLightmap[i] = b.ReadInt32();
                    t.rScaleOffset[i] = new Vector4(b.ReadSingle(), b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                    t.rMeshName[i] = version >= 3 ? b.ReadInt32() : -1;
                    t.rMeshVerts[i] = version >= 3 ? b.ReadInt32() : 0;
                }
                int nl = b.ReadInt32();
                t.lName = new int[nl]; t.lPath = new int[nl]; t.lProbe = new int[nl]; t.lMask = new int[nl];
                t.lBake = new int[nl]; t.lMixed = new int[nl]; t.lPos = new Vector3[nl]; t.lRot = new Quaternion[nl];
                t.lBaked = new bool[nl];
                for (int i = 0; i < nl; i++)
                {
                    t.lName[i] = b.ReadInt32();
                    t.lPath[i] = b.ReadInt32();
                    t.lPos[i] = new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                    t.lRot[i] = new Quaternion(b.ReadSingle(), b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                    t.lProbe[i] = b.ReadInt32();
                    t.lMask[i] = b.ReadInt32();
                    t.lBake[i] = b.ReadInt32();
                    t.lMixed[i] = b.ReadInt32();
                    t.lBaked[i] = b.ReadByte() != 0;
                }
                int nu = version >= 2 ? b.ReadInt32() : 0;
                t.uName = new int[nu];
                t.uPos = new Vector3[nu];
                for (int i = 0; i < nu; i++)
                {
                    t.uName[i] = b.ReadInt32();
                    t.uPos[i] = new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                }
                return t;
            }
        }
    }
}
