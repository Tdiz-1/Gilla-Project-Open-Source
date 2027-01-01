// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): Cpp2IL ISIL + raw ARM64 of GillaSinkPlatform.
// A Splash platform that sinks and comes back up each round. In DEEP END it floats and bobs
// (Buoy / Press / Bob). A "drops" platform hanging from rods snaps one support: its hanger mesh
// is split into rods, a stub and a falling top are made per cut rod, and the platform swings down.
using System;
using System.Collections.Generic;
using UnityEngine;

public class GillaSinkPlatform : MonoBehaviour
{
    private sealed class Rod
    {
        public Vector3 foot;
        public float tall;
        public float slope;
        public Vector3[] at;
        public Vector3[] faces;
        public Vector2[] grain;
        public Vector4[] bends;
        public int[][] tris;
        public Mesh whole;
    }

    private sealed class Hung
    {
        public Mesh rest;
        public Rod[] rods;
        public int[][] supports;
        public Vector2[] middles;
        public Vector2 middle;
    }

    private static readonly Dictionary<Mesh, Hung> hungs = new Dictionary<Mesh, Hung>();
    private static AudioClip[] snapSounds;
    private static AudioClip[] groanSounds;

    private MeshRenderer hangerLook;
    private Collider hangerSolid;
    private Hung hung;
    private bool snapped;
    private bool looked;
    private int broken = -1;
    private float snapLast = -1f;
    private float snapT;
    private float mended;
    private float stubAt;
    private Vector3 pivot;
    private Vector3 axis;
    private float sag;
    private Transform restPiece;
    private Transform[] rodPieces;
    private Transform[] stubPieces;
    private Transform[] topPieces;
    private Mesh[] stubMeshes;
    private Mesh[] topMeshes;

    public int index;
    [Tooltip("Its place in the map (local), floating or standing where the map put it.")]
    public Vector3 home;
    public Quaternion homeTurn = Quaternion.identity;
    public float depth = 0.85f;
    public float over = 0.2f;
    public float sway = 1f;
    public float keel;
    public bool drops;

    public float UnderNow { get; private set; }
    public bool Went { get; private set; }
    public bool Rose { get; private set; }
    public bool Carries { get; private set; } = true;

    private float lastT = -1f;
    private float lastDown;
    private Collider[] solids;
    private bool solid = true;
    public bool floats;
    private Vector2 size = Vector2.one;
    private float dip;
    private float dipSpeed;
    private float pitch;
    private float pitchSpeed;
    private float roll;
    private float rollSpeed;
    private float landed;
    private int weight;
    private Vector2 lean;
    private Vector2 kick;

    public int SnappedSupport => snapped ? broken : -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetSnaps()
    {
        snapSounds = null;
        groanSounds = null;
        hungs.Clear();
    }

    private static AudioClip[] Clips(string name, int most)
    {
        List<AudioClip> list = new List<AudioClip>(most);
        for (int i = 1; i <= most; i++)
        {
            AudioClip c = GillaContent.ScaleFogGroup<AudioClip>(name + i);
            if (c != null) list.Add(c);
        }
        return list.ToArray();
    }

    // ---------------------------------------------------------------- snapping (drops)

    private bool Snapping(float t, int round, ref Vector3 at, ref Quaternion turn)
    {
        ValueTuple<float, float, float, float> T = Times(round);
        if (t < 0f || t >= T.Item4)
        {
            if (snapped) Mend();
            snapLast = -1f;
            return false;
        }
        if ((!snapped || snapLast - 0.05f > t) && !Snap(t, round))
        {
            snapLast = t;
            return false;
        }
        snapLast = t;
        snapT = t;
        float m = Mathf.Clamp01((t - (T.Item4 - 4f)) * 0.25f);
        mended = m * m * (3f - 2f * m);
        float angle;
        if (t < T.Item1)
        {
            angle = (1f - Mathf.Exp(t / -0.06f) * Mathf.Cos(t * 24f)) * sag
                + (1f - t / Mathf.Max(T.Item1, 0.01f)) * Mathf.Sin(t * 53f + index) * 0.6f;
        }
        else
        {
            float k = Mathf.Clamp01((t - T.Item1) / 0.9f);
            angle = sag + (30f - sag) * Mathf.Clamp01(k * k * (3f - 2f * k));
        }
        angle *= 1f - mended;
        Quaternion q = Quaternion.AngleAxis(angle, axis);
        at += homeTurn * (pivot - q * pivot);
        turn = homeTurn * q;
        return true;
    }

    private bool Snap(float t, int round)
    {
        if (snapped) Mend();
        if (!looked)
        {
            looked = true;
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Hanger" && r.GetComponent<MeshCollider>() != null)
                {
                    hangerLook = r;
                    hangerSolid = r.GetComponent<Collider>();
                    break;
                }
            }
            MeshFilter mf = hangerLook != null ? hangerLook.GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable && hangerLook.transform.parent == transform)
            {
                Mesh mesh = mf.sharedMesh;
                if (!hungs.TryGetValue(mesh, out hung))
                {
                    hung = Split(mesh, transform.Find("Pipe") != null);
                    hungs[mesh] = hung;
                }
                if (hung != null && hung.supports.Length <= 1) hung = null;
            }
        }
        if (hung == null) return false;

        // Pick one of the outermost supports, the same one for this platform / round / place.
        int cell = (int)Math.Round((double)(home.x * 4f));
        float far = 0f;
        for (int i = 0; i < hung.middles.Length; i++)
        {
            far = Mathf.Max(far, (hung.middles[i] - hung.middle).magnitude);
        }
        far *= 0.9f;
        List<int> pick = new List<int>();
        for (int i = 0; i < hung.middles.Length; i++)
        {
            if ((hung.middles[i] - hung.middle).magnitude >= far) pick.Add(i);
        }
        uint h = unchecked((uint)index * 0x9E3779B1u ^ (uint)round * 0x85EBCA77u ^ (uint)cell * 0xC2B2AE3Du);
        h ^= h >> 15;
        h = unchecked(h * 0x27D4EB2Fu);
        h ^= h >> 13;
        broken = pick[(int)(h % (uint)pick.Count)];
        stubAt = Mathf.Min(((h >> 8) & 0xFFu) / 255f, 1f) * 0.65f + 0.45f;

        // Which way it tips: away from the other supports.
        Vector2 mid = hung.middles[broken];
        Vector2 c = Vector2.zero;
        int others = 0;
        for (int j = 0; j < hung.middles.Length; j++)
        {
            if (j == broken) continue;
            c += hung.middles[j];
            others++;
        }
        if (others > 0) c /= others;
        Vector2 d = mid - c;
        if (d.sqrMagnitude < 0.01f) d = mid - hung.middle;
        if (d.sqrMagnitude < 0.01f) d = Vector2.right;
        Vector2 n = d.normalized;
        float lo = float.MaxValue;
        for (int j = 0; j < hung.middles.Length; j++)
        {
            if (j == broken) continue;
            lo = Mathf.Min(lo, Vector2.Dot(n, hung.middles[j] - c));
        }
        Vector2 edge = c + n * lo;
        float reach = Mathf.Max(Vector2.Dot(n, mid - edge), 0.3f);
        sag = Mathf.Min(Mathf.Atan2(Mathf.Clamp(reach * 0.25f, 0.4f, 0.9f), reach) * Mathf.Rad2Deg, 14f);
        Rod r0 = hung.rods[hung.supports[broken][0]];
        pivot = new Vector3(edge.x, r0.foot.y, edge.y);
        axis = Vector3.Cross(Vector3.up, new Vector3(n.x, 0f, n.y)).normalized;
        Pieces();
        snapped = true;
        if (t < 0.35f)
        {
            snapSounds ??= Clips("Gilla_RodSnap_", 3);
            groanSounds ??= Clips("Gilla_RodGroan_", 3);
            Sfx.Play(snapSounds, transform.TransformPoint(r0.foot + Vector3.up * stubAt), 1f, 0.94f, 1.06f);
            Sfx.Play(groanSounds, transform.position, 0.85f, 0.88f, 1.04f);
        }
        return true;
    }

    private void Pieces()
    {
        Transform hl = hangerLook.transform;
        if (restPiece == null)
        {
            restPiece = Piece(hung.rest);
            restPiece.SetLocalPositionAndRotation(hl.localPosition, hl.localRotation);
            rodPieces = new Transform[hung.rods.Length];
            for (int i = 0; i < hung.rods.Length; i++)
            {
                Rod rod = hung.rods[i];
                if (rod.whole == null)
                {
                    rod.whole = new Mesh { name = "Gilla_SplashRod", hideFlags = (HideFlags)52 };
                    Fill(rod.whole, rod, float.MinValue, float.MaxValue, 0);
                }
                rodPieces[i] = Piece(rod.whole);
            }
            int most = 0;
            for (int j = 0; j < hung.supports.Length; j++)
            {
                most = Mathf.Max(most, hung.supports[j].Length);
            }
            stubPieces = new Transform[most];
            topPieces = new Transform[most];
            stubMeshes = new Mesh[most];
            topMeshes = new Mesh[most];
            for (int k = 0; k < most; k++)
            {
                stubMeshes[k] = new Mesh { name = "Gilla_SplashRodStub", hideFlags = (HideFlags)52 };
                topMeshes[k] = new Mesh { name = "Gilla_SplashRodTop", hideFlags = (HideFlags)52 };
                stubPieces[k] = Piece(stubMeshes[k]);
                topPieces[k] = Piece(topMeshes[k]);
            }
        }
        hangerLook.enabled = false;
        if (hangerSolid != null) hangerSolid.enabled = false;
        restPiece.gameObject.SetActive(true);
        int[] cut = hung.supports[broken];
        for (int i = 0; i < rodPieces.Length; i++)
        {
            rodPieces[i].gameObject.SetActive(Array.IndexOf(cut, i) < 0);
        }
        for (int k = 0; k < stubPieces.Length; k++)
        {
            bool on = k < cut.Length;
            stubPieces[k].gameObject.SetActive(on);
            topPieces[k].gameObject.SetActive(on);
            if (!on) continue;
            Rod rod = hung.rods[cut[k]];
            int seed = k + 31 * index;
            Fill(stubMeshes[k], rod, float.MinValue, stubAt, seed);
            Fill(topMeshes[k], rod, stubAt + 0.04f, float.MaxValue, seed);
            stubPieces[k].SetLocalPositionAndRotation(hl.localPosition + hl.localRotation * rod.foot, hl.localRotation);
        }
    }

    private Transform Piece(Mesh mesh)
    {
        GameObject go = new GameObject("Hanger");
        go.layer = hangerLook.gameObject.layer;
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = hangerLook.sharedMaterials;
        r.shadowCastingMode = hangerLook.shadowCastingMode;
        r.receiveShadows = hangerLook.receiveShadows;
        r.lightProbeUsage = hangerLook.lightProbeUsage;
        r.reflectionProbeUsage = hangerLook.reflectionProbeUsage;
        r.probeAnchor = hangerLook.probeAnchor;
        r.allowOcclusionWhenDynamic = false;
        go.SetActive(false);
        return go.transform;
    }

    // Keeps the standing rods upright and swings the falling tops while the platform tips.
    private void Hang()
    {
        if (!snapped) return;
        Transform parent = transform.parent;
        Transform hl = hangerLook.transform;
        Quaternion P = parent != null ? parent.rotation : Quaternion.identity;
        Quaternion R = P * homeTurn * hl.localRotation;
        for (int i = 0; i < rodPieces.Length; i++)
        {
            Transform rp = rodPieces[i];
            if (rp == null || !rp.gameObject.activeSelf) continue;
            rp.SetPositionAndRotation(hl.TransformPoint(hung.rods[i].foot), R);
        }
        Matrix4x4 M = (parent != null ? parent.localToWorldMatrix : Matrix4x4.identity)
            * Matrix4x4.TRS(home, homeTurn, Vector3.one)
            * Matrix4x4.TRS(hl.localPosition, hl.localRotation, Vector3.one);
        float t = snapT;
        float drop = 0.22f * Mathf.Exp(-6f * t) * (1f - Mathf.Exp(-60f * t));
        float swing = (1f - mended) * 5f * Mathf.Exp(-0.6f * t) * Mathf.Sin(2f * Mathf.PI * t / 3.4f);
        int[] cut = hung.supports[broken];
        for (int k = 0; k < cut.Length && k < topPieces.Length; k++)
        {
            Rod rod = hung.rods[cut[k]];
            float h = Mathf.Max(stubAt, rod.tall - depth - 0.8f);
            Vector3 v = M.MultiplyVector(new Vector3(rod.foot.x - hung.middle.x, 0f, rod.foot.z - hung.middle.y));
            v.y = 0f;
            if (v.x * v.x + v.z * v.z < 0.0001f) v = R * Vector3.right;
            Vector3 n = v.normalized;
            Quaternion q = Quaternion.AngleAxis(swing, Vector3.Cross(Vector3.up, n));
            Vector3 pW = M.MultiplyPoint3x4(rod.foot + Vector3.up * h);
            Vector3 fW = M.MultiplyPoint3x4(rod.foot);
            topPieces[k].SetPositionAndRotation(pW + q * (fW - pW) + Vector3.up * drop, q * R);
        }
    }

    private void Mend()
    {
        snapped = false;
        broken = -1;
        if (hangerLook != null) hangerLook.enabled = true;
        if (hangerSolid != null) hangerSolid.enabled = solid;
        if (restPiece != null) restPiece.gameObject.SetActive(false);
        Hide(rodPieces);
        Hide(stubPieces);
        Hide(topPieces);
    }

    // RECOVERY: helper for Mend's three identical loops (inlined in the build).
    private static void Hide(Transform[] pieces)
    {
        if (pieces == null) return;
        foreach (Transform p in pieces)
        {
            if (p != null) p.gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (snapped) Mend();
        snapLast = -1f;
    }

    private void OnDestroy()
    {
        if (stubMeshes != null)
        {
            foreach (Mesh m in stubMeshes) if (m != null) Destroy(m);
        }
        if (topMeshes != null)
        {
            foreach (Mesh m in topMeshes) if (m != null) Destroy(m);
        }
    }

    // ---------------------------------------------------------------- hanger mesh split

    // Welds the hanger mesh, finds its connected parts, makes each part at least 2 m tall a Rod
    // (vertices relative to its foot) and the rest one "_Rest" mesh, then groups rods into supports
    // (with a "Pipe": rods within 0.3 m in z make one support; otherwise one rod each).
    private static Hung Split(Mesh mesh, bool pipe)
    {
        Vector3[] verts = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector2[] uv = mesh.uv;
        Vector4[] tangents = mesh.tangents;
        int n = verts.Length;
        int subs = mesh.subMeshCount;
        if (normals.Length != n) normals = null;
        if (uv.Length != n) uv = null;
        if (tangents.Length != n) tangents = null;

        int[] up = new int[n];
        for (int i = 0; i < n; i++) up[i] = i;
        int Top(int x)
        {
            while (up[x] != x)
            {
                up[x] = up[up[x]];
                x = up[x];
            }
            return x;
        }

        Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < n; i++)
        {
            Vector3Int key = Vector3Int.RoundToInt(verts[i] * 1000f);
            if (weld.TryGetValue(key, out int first))
            {
                up[Top(i)] = Top(first);
            }
            else
            {
                weld[key] = i;
            }
        }

        int[][] tris = new int[subs][];
        for (int s = 0; s < subs; s++)
        {
            int[] t = mesh.GetTriangles(s);
            tris[s] = t;
            for (int i = 2; i < t.Length; i += 3)
            {
                up[Top(t[i - 1])] = Top(t[i - 2]);
                up[Top(t[i])] = Top(t[i - 2]);
            }
        }

        Dictionary<int, Vector3> lo = new Dictionary<int, Vector3>();
        Dictionary<int, Vector3> hi = new Dictionary<int, Vector3>();
        for (int i = 0; i < n; i++)
        {
            int r = Top(i);
            if (lo.TryGetValue(r, out Vector3 l))
            {
                lo[r] = Vector3.Min(l, verts[i]);
                hi[r] = Vector3.Max(hi[r], verts[i]);
            }
            else
            {
                hi[r] = verts[i];
                lo[r] = verts[i];
            }
        }

        Dictionary<int, int> rodOf = new Dictionary<int, int>();
        List<Rod> rods = new List<Rod>();
        foreach (KeyValuePair<int, Vector3> kv in lo)
        {
            Vector3 l = kv.Value;
            Vector3 h = hi[kv.Key];
            float tall = h.y - l.y;
            if (tall < 2f) continue;
            rodOf[kv.Key] = rods.Count;
            rods.Add(new Rod
            {
                foot = new Vector3((h.x + l.x) * 0.5f, l.y, (h.z + l.z) * 0.5f),
                tall = tall,
            });
        }
        if (rods.Count <= 1) return null;

        int groups = rods.Count + 1;
        int[] group = new int[n];
        int[] local = new int[n];
        int[] counts = new int[groups];
        for (int v = 0; v < n; v++)
        {
            group[v] = rodOf.TryGetValue(Top(v), out int g) ? g : rods.Count;
            local[v] = counts[group[v]]++;
        }
        List<int>[] members = new List<int>[groups];
        for (int g = 0; g < groups; g++) members[g] = new List<int>(counts[g]);
        for (int v = 0; v < n; v++) members[group[v]].Add(v);

        for (int g = 0; g < groups; g++)
        {
            List<int> list = members[g];
            Vector3 origin = g < rods.Count ? rods[g].foot : Vector3.zero;
            int m = list.Count;
            Vector3[] at = new Vector3[m];
            Vector3[] faces = new Vector3[m];
            Vector2[] grain = new Vector2[m];
            Vector4[] bends = new Vector4[m];
            for (int k = 0; k < m; k++)
            {
                int v = list[k];
                at[k] = verts[v] - origin;
                faces[k] = normals != null ? normals[v] : Vector3.up;
                grain[k] = uv != null ? uv[v] : Vector2.zero;
                bends[k] = tangents != null ? tangents[v] : new Vector4(1f, 0f, 0f, 1f);
            }
            int[][] parts = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                List<int> keep = new List<int>();
                int[] t = tris[s];
                for (int i = 2; i < t.Length; i += 3)
                {
                    if (group[t[i - 2]] != g) continue;
                    keep.Add(local[t[i - 2]]);
                    keep.Add(local[t[i - 1]]);
                    keep.Add(local[t[i]]);
                }
                parts[s] = keep.ToArray();
            }

            if (g < rods.Count)
            {
                Rod rod = rods[g];
                rod.at = at;
                rod.faces = faces;
                rod.grain = grain;
                rod.bends = bends;
                rod.tris = parts;
                // How the texture runs up the rod's sides: least-squares uv.y per metre of height.
                int cnt = 0;
                double sx = 0, sy = 0, sxx = 0, sxy = 0;
                for (int k = 0; k < m; k++)
                {
                    if (Mathf.Abs(faces[k].y) > 0.5f) continue;
                    float x = at[k].y;
                    float y = grain[k].y;
                    cnt++;
                    sx += x;
                    sy += y;
                    sxx += x * x;
                    sxy += x * y;
                }
                float slope = 0f;
                if (cnt > 1)
                {
                    double den = sxx * cnt - sx * sx;
                    if (den > 1e-6) slope = (float)((sxy * cnt - sy * sx) / den);
                }
                rod.slope = slope;
            }
            else
            {
                Mesh rest = new Mesh();
                rest.name = mesh.name + "_Rest";
                rest.hideFlags = (HideFlags)52;
                rest.SetVertices(at);
                rest.SetNormals(faces);
                rest.SetUVs(0, grain);
                rest.SetTangents(bends);
                rest.subMeshCount = subs;
                for (int s = 0; s < subs; s++) rest.SetTriangles(parts[s], s, false);
                rest.RecalculateBounds();
                Hung made = new Hung { rest = rest, rods = rods.ToArray() };
                members[g] = null;
                hungs[mesh] = made;
            }
        }

        Hung hung = hungs[mesh];
        List<List<int>> clusters = new List<List<int>>();
        for (int j = 0; j < rods.Count; j++)
        {
            List<int> into = null;
            if (pipe)
            {
                foreach (List<int> c in clusters)
                {
                    if (Mathf.Abs(rods[c[0]].foot.z - rods[j].foot.z) < 0.3f)
                    {
                        into = c;
                        break;
                    }
                }
            }
            if (into == null)
            {
                into = new List<int>();
                clusters.Add(into);
            }
            into.Add(j);
        }
        hung.supports = new int[clusters.Count][];
        hung.middles = new Vector2[clusters.Count];
        hung.middle = Vector2.zero;
        for (int i = 0; i < clusters.Count; i++)
        {
            hung.supports[i] = clusters[i].ToArray();
            Vector2 sum = Vector2.zero;
            foreach (int j in clusters[i])
            {
                sum += new Vector2(rods[j].foot.x, rods[j].foot.z);
            }
            hung.middles[i] = sum / clusters[i].Count;
            hung.middle += hung.middles[i];
        }
        hung.middle /= clusters.Count;
        return hung;
    }

    // Fills `into` with the rod, its vertices squashed to between low and high (a torn edge at
    // each cut), and caps each cut. float.MinValue / float.MaxValue = no cut on that side.
    private static Mesh Fill(Mesh into, Rod rod, float low, float high, int seed)
    {
        int n = rod.at.Length;
        List<Vector3> at = new List<Vector3>(n + 32);
        List<Vector3> faces = new List<Vector3>(n + 32);
        List<Vector2> grain = new List<Vector2>(n + 32);
        List<Vector4> bends = new List<Vector4>(n + 32);
        List<Vector3> bottomRing = new List<Vector3>();
        List<Vector3> topRing = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            Vector3 p = rod.at[i];
            float y = p.y;
            if (high < float.MaxValue && p.y > high)
            {
                y = high - Torn(p, seed);
                topRing.Add(new Vector3(p.x, y, p.z));
            }
            else if (low > float.MinValue && p.y < low)
            {
                y = Torn(p, seed) + low;
                bottomRing.Add(new Vector3(p.x, y, p.z));
            }
            Vector2 g = rod.grain[i];
            if (Mathf.Abs(rod.faces[i].y) < 0.5f) g.y += (y - p.y) * rod.slope;
            at.Add(new Vector3(p.x, y, p.z));
            faces.Add(rod.faces[i]);
            grain.Add(g);
            bends.Add(rod.bends[i]);
        }
        int subs = rod.tris.Length;
        int first = 0;
        for (int s = 0; s < subs; s++)
        {
            if (rod.tris[s].Length != 0)
            {
                first = s;
                break;
            }
        }
        List<int>[] tris = new List<int>[subs];
        for (int s = 0; s < subs; s++) tris[s] = new List<int>(rod.tris[s]);
        if (high < float.MaxValue)
        {
            Cap(topRing, Vector3.up, at, faces, grain, bends, tris[first]);
        }
        if (low > float.MinValue)
        {
            Cap(bottomRing, Vector3.down, at, faces, grain, bends, tris[first]);
        }
        into.Clear();
        into.SetVertices(at);
        into.SetNormals(faces);
        into.SetUVs(0, grain);
        into.SetTangents(bends);
        into.subMeshCount = subs;
        for (int s = 0; s < subs; s++) into.SetTriangles(tris[s], s, false);
        into.RecalculateBounds();
        return into;
    }

    // 0..3.5 cm of jagged height per (x, z), the same for the stub and its top.
    private static float Torn(Vector3 p, int seed)
    {
        int x = (int)Math.Round((double)(p.x * 2000f));
        int z = (int)Math.Round((double)(p.z * 2000f));
        uint h = unchecked((uint)x * 0x4660F45Du ^ (uint)seed * 0x4F9FFB7u ^ (uint)z * 0x127409Fu);
        h ^= h >> 13;
        h = unchecked(h * 0x4BF19F61u);
        h ^= h >> 16;
        return (h & 0x3FFu) / 1023f * 0.035f;
    }

    // A fan over the cut: the ring's distinct (x, z) points sorted round the rod's axis, plus a middle.
    private static void Cap(List<Vector3> ring, Vector3 face, List<Vector3> at, List<Vector3> faces, List<Vector2> grain, List<Vector4> bends, List<int> tris)
    {
        List<Vector3> points = new List<Vector3>();
        foreach (Vector3 p in ring)
        {
            bool seen = false;
            foreach (Vector3 q in points)
            {
                float dx = q.x - p.x;
                float dz = q.z - p.z;
                if (dx * dx + dz * dz < 1e-8f)
                {
                    seen = true;
                    break;
                }
            }
            if (!seen) points.Add(p);
        }
        if (points.Count <= 2) return;
        points.Sort((a, b) => Mathf.Atan2(a.z, a.x).CompareTo(Mathf.Atan2(b.z, b.x)));
        float y = 0f;
        foreach (Vector3 p in points) y += p.y;
        int c = at.Count;
        at.Add(new Vector3(0f, y / points.Count, 0f));
        faces.Add(face);
        grain.Add(Vector2.zero);
        bends.Add(new Vector4(1f, 0f, 0f, 1f));
        foreach (Vector3 p in points)
        {
            at.Add(p);
            faces.Add(face);
            grain.Add(new Vector2(p.x * 4f, p.z * 4f));
            bends.Add(new Vector4(1f, 0f, 0f, 1f));
        }
        int count = points.Count;
        for (int i = 1; i <= count; i++)
        {
            int a = c + i;
            int b = i % count + c + 1;
            Vector3 o = at[c];
            float side = Vector3.Dot(face, Vector3.Cross(at[a] - o, at[b] - o));
            tris.Add(c);
            if (side < 0f)
            {
                tris.Add(b);
                tris.Add(a);
            }
            else
            {
                tris.Add(a);
                tris.Add(b);
            }
        }
    }

    // ---------------------------------------------------------------- floating (DEEP END)

    public void Buoy(bool on, Vector2 across)
    {
        floats = on;
        size = Vector2.Max(across, new Vector2(0.5f, 0.5f));
        dip = 0f;
        dipSpeed = 0f;
        pitch = 0f;
        pitchSpeed = 0f;
        roll = 0f;
        rollSpeed = 0f;
        landed = 0f;
        weight = 0;
        lean = Vector2.zero;
        kick = Vector2.zero;
    }

    public void Press(Vector3 at, float speed)
    {
        Vector3 l = transform.InverseTransformPoint(at);
        float x = Mathf.Clamp(l.x / (size.x * 0.5f), -1f, 1f);
        float z = Mathf.Clamp(l.z / (size.y * 0.5f), -1f, 1f);
        lean += new Vector2(x, z);
        weight++;
        if (speed > 0f)
        {
            kick += new Vector2(x, z) * speed;
            landed += speed;
        }
    }

    // (dip, pitch, roll): springs pushed by who stands on it, plus a slow wave.
    private ValueTuple<float, float, float> Bob(float dt)
    {
        float area = size.x * size.y;
        float per = Mathf.Clamp(0.5f / area, 0.03f, 0.12f);
        float sq = Mathf.Sqrt(area);
        float maxDip = Mathf.Max(over * 0.4f, 0.03f);
        float tip = Mathf.Clamp(6f / area, 0.3f, 5f);
        float maxPitch = Mathf.Min(over * Mathf.Rad2Deg * 0.13f / (size.y * 0.5f), 8f);
        float maxRoll = Mathf.Min(over * Mathf.Rad2Deg * 0.13f / (size.x * 0.5f), 8f);
        float step = Mathf.Min(dt, 0.05f);
        float w = Mathf.Clamp(9f / sq, 2.5f, 6.5f);

        float targetDip = Mathf.Min(per * weight, maxDip);
        dipSpeed += per * landed * 2.5f;
        dipSpeed += step * (w * w * (targetDip - dip) - 0.6f * w * dipSpeed);
        rollSpeed -= w * tip * kick.x * 1.5f;
        pitchSpeed += w * tip * kick.y * 1.5f;
        float targetPitch = Mathf.Clamp(tip * lean.y, -0.8f * maxPitch, 0.8f * maxPitch);
        pitchSpeed += step * (w * w * (targetPitch - pitch) - 0.6f * w * pitchSpeed);
        float targetRoll = Mathf.Clamp(-lean.x * tip, -0.8f * maxRoll, 0.8f * maxRoll);
        rollSpeed += step * (w * w * (targetRoll - roll) - 0.6f * w * rollSpeed);
        pitch = Mathf.Clamp(pitch + step * pitchSpeed, -maxPitch, maxPitch);
        dip += step * dipSpeed;
        roll = Mathf.Clamp(roll + step * rollSpeed, -maxRoll, maxRoll);
        if (dip > maxDip)
        {
            dip = maxDip;
            if (dipSpeed > 0f) dipSpeed *= -0.3f;
        }
        else if (dip < -0.1f)
        {
            dip = -0.1f;
            if (dipSpeed < 0f) dipSpeed *= -0.3f;
        }
        landed = 0f;
        weight = 0;
        lean = Vector2.zero;
        kick = Vector2.zero;

        float time = Time.time;
        float amp = Mathf.Clamp(0.15f / sq, 0.025f, 0.05f);
        float f = 2f * Mathf.PI / ((index % 5) * 0.3f + 3.2f);
        float ph = index * 1.37f;
        float tf = time * f;
        return new ValueTuple<float, float, float>(
            dip + Mathf.Sin(ph + tf) * Mathf.Min(amp, over * 0.1f),
            Mathf.Min(maxPitch * 0.5f, 1.5f) * Mathf.Sin(2f * ph + 0.7f * tf) + pitch,
            Mathf.Min(maxRoll * 0.5f, 1.5f) * Mathf.Sin(3f * ph + 0.55f * tf) + roll);
    }

    // ---------------------------------------------------------------- timing

    // (shake ends, sunk, rise starts, back up) for a round.
    public static ValueTuple<float, float, float, float> Times(int round)
    {
        float n = Mathf.Max(Mathf.Min(round - 2, 5), 0);
        float shake = Mathf.Max(n * -0.1f + 0.8f, 0.3f);
        float sink = Mathf.Max(n * -0.12f + 1.2f, 0.6f);
        float down = shake + sink;
        float rise = n * 1.2f + (down + 4.5f);
        return new ValueTuple<float, float, float, float>(shake, down, rise, rise + 1.7f);
    }

    public static float Cycle(int round)
    {
        return Times(round).Item4 + 0.8f;
    }

    public static float Cycle(int round, bool deep)
    {
        if (!deep) return Cycle(round);
        ValueTuple<float, float> d = DeepRound(round);
        return d.Item1 + 6.5f + d.Item2 + 4f + 2.6f + 0.8f;
    }

    private static ValueTuple<float, float> DeepRound(int round)
    {
        ValueTuple<float, float, float, float> T = Times(round);
        return new ValueTuple<float, float>(T.Item1, Mathf.Max(T.Item3 - T.Item2 - 2.5f, 1f));
    }

    // (shake, go under, hold, come up) for this platform's size.
    private ValueTuple<float, float, float, float> DeepTimes(int round)
    {
        ValueTuple<float, float> d = DeepRound(round);
        float s = Mathf.Sqrt(size.x * size.y);
        return new ValueTuple<float, float, float, float>(
            d.Item1,
            Mathf.Clamp(s * 0.7f + 1.6f, 2f, 6.5f),
            d.Item2,
            Mathf.Clamp(s * 0.5f + 1.8f, 2f, 4f));
    }

    // 0..1 easing: speeds up over `a`, steady, slows down over the last `b`.
    private static float Glide(float k, float a, float b)
    {
        float v = 1f / (1f - a * 0.5f - b * 0.5f);
        if (k < a) return v * k * k / (2f * a);
        if (k <= 1f - b) return (k - a + a * 0.5f) * v;
        return 1f - (1f - k) * (1f - k) * v / (2f * b);
    }

    private float DeepAt(float t, int round)
    {
        if (t < 0f) return 0f;
        ValueTuple<float, float, float, float> D = DeepTimes(round);
        if (t < D.Item1)
        {
            float k = t / D.Item1;
            return k * k * 0.05f;
        }
        t -= D.Item1;
        if (t < D.Item2) return (depth - 0.05f) * Mathf.Clamp01(Glide(t / D.Item2, 0.25f, 0.12f)) + 0.05f;
        t -= D.Item2;
        if (t < D.Item3) return depth;
        t -= D.Item3;
        if (t < D.Item4) return depth * (1f - Glide(t / D.Item4, 0.35f, 0f));
        t -= D.Item4;
        if (t >= 2.6f) return 0f;
        // Settling after it pops back up.
        float s = Mathf.Sqrt(size.x * size.y);
        float amp = depth / (D.Item4 * 0.825f);
        float W = Mathf.Max(2f * Mathf.PI / (s * 0.16f + 1.1f), amp / 0.45f);
        float e = Mathf.Clamp01((2.6f - t) / 0.78f);
        return -amp / W * Mathf.Exp(t / -0.75f) * Mathf.Sin(t * W) * (e * e * (3f - 2f * e));
    }

    public static float Under(float t, int round, float depth = 0.85f, float over = 0.2f)
    {
        if (t < 0f) return 0f;
        return Mathf.Clamp01((At(t, 0, round, depth).Item1 - over) / 0.15f);
    }

    // (how far down, wobble). The build never reads `seed`, and its wobble is always 0 (kept as built).
    public static ValueTuple<float, float> At(float t, int seed, int round, float depth = 0.85f, bool drops = false)
    {
        ValueTuple<float, float, float, float> T = Times(round);
        float sink;
        if (t < 0f || t >= T.Item4)
        {
            sink = 0f;
        }
        else if (t < T.Item1)
        {
            float k = t / T.Item1;
            sink = k * k * 0.03f;
        }
        else if (drops)
        {
            float s = Mathf.Clamp01((t - T.Item3 + 4f) * 0.25f);
            float e = Mathf.Clamp01(s * s * (3f - 2f * s));
            float fall = t - T.Item1;
            sink = Mathf.Min(fall * fall * 5.5f + 0.03f, depth * (1f - e));
        }
        else if (t < T.Item2)
        {
            float k = (t - T.Item1) / (T.Item2 - T.Item1);
            sink = (depth - 0.03f) * Mathf.Clamp01(k * k * (3f - 2f * k)) + 0.03f;
        }
        else if (t < T.Item3)
        {
            sink = depth;
        }
        else
        {
            float k = (t - T.Item3) / (T.Item4 - T.Item3);
            sink = depth - depth * Mathf.Clamp01(k * k * (3f - 2f * k));
        }
        return new ValueTuple<float, float>(sink, 0f);
    }

    public bool Show(float t, int round)
    {
        float down;
        float wobble;
        if (floats)
        {
            down = DeepAt(t, round);
            wobble = 0f;
        }
        else
        {
            ValueTuple<float, float> a = At(t, index, round, depth, drops);
            down = a.Item1;
            wobble = a.Item2;
        }
        ValueTuple<float, float, float, float> T = Times(round);
        if (floats)
        {
            ValueTuple<float, float, float, float> D = DeepTimes(round);
            Went = t >= D.Item1 && t < D.Item1 + D.Item2 && lastT < D.Item1;
            Rose = t >= D.Item1 + D.Item2 && lastDown > over && down <= over;
            Carries = t < 0f || t < D.Item1 || down < over + 0.02f || t >= D.Item1 + D.Item2 + D.Item3;
        }
        else
        {
            Went = t >= T.Item1 && t < T.Item2 && lastT < T.Item1;
            Rose = false;
            Carries = t < 0f || !drops || t < T.Item1 || t >= T.Item4;
        }
        lastT = t;
        lastDown = down;
        UnderNow = t < 0f ? 0f : Mathf.Clamp01((down - over) / (floats ? 2f : 0.15f));

        // RECOVERY: unsure — branch order read from the ARM; a dropping platform is solid until it falls.
        bool on = !drops || (t < 0f || down >= 1f ? down < 1f : (t < T.Item2 || t >= T.Item4));
        if (solid != on)
        {
            solid = on;
            solids ??= GetComponentsInChildren<Collider>(true);
            foreach (Collider c in solids)
            {
                if (c != null) c.enabled = on;
            }
        }

        ValueTuple<float, float, float> bob = floats ? Bob(Time.deltaTime) : new ValueTuple<float, float, float>(0f, 0f, 0f);
        float fade = 1f - Mathf.Clamp01((down - over) * 2f);
        bob.Item1 *= fade;
        bob.Item2 *= fade;
        bob.Item3 *= fade;
        Vector3 pos = home + Vector3.down * (down + bob.Item1);
        Quaternion rot = homeTurn * Quaternion.Euler(wobble * sway + bob.Item2, 0f, wobble * sway * 0.6f + bob.Item3);
        if (drops && Snapping(t, round, ref pos, ref rot))
        {
            transform.SetLocalPositionAndRotation(pos, rot);
            Hang();
            return true;
        }
        if ((transform.localPosition - pos).sqrMagnitude < 1e-08f && Quaternion.Angle(transform.localRotation, rot) < 0.01f)
        {
            return false;
        }
        transform.SetLocalPositionAndRotation(pos, rot);
        return true;
    }
}
