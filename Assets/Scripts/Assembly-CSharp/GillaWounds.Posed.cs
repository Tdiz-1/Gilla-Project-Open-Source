// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's wounds, the rest of what it kept (rebuilt from its metadata): where the skin is
// drawn right now (DrawnSkin: the skin's points posed as the bones are this frame, PoseOf, cached a frame;
// ForgetPoses), whether a point's already wounded (Has / Had), and a wound picked to bleed from (WoundNow).
using System.Collections.Generic;
using UnityEngine;

public partial class GillaWounds
{
    private class Posed
    {
        public int frame = -1;
        public Matrix4x4[] posing;   // each bone's skinning matrix this frame
        public Vector3[] at;         // the skin's points (SkinPoints) posed, world
    }

    // The bind poses of a mesh (mesh.bindposes makes a new array each time), and the skins posed this frame.
    private static readonly Dictionary<Mesh, Matrix4x4[]> bindsOf = new Dictionary<Mesh, Matrix4x4[]>();
    private static readonly Dictionary<SkinnedMeshRenderer, Posed> posedSkins = new Dictionary<SkinnedMeshRenderer, Posed>();
    private const int MostPosed = 32;
    private readonly List<(GoreSection section, Vector3 at)> hadAt = new List<(GoreSection, Vector3)>();
    private const float HadWithin = 0.03f;

    // Every skin's pose forgotten (a scene's gone; the meshes may be).
    public static void ForgetPoses()
    {
        posedSkins.Clear();
        bindsOf.Clear();
    }

    private static Matrix4x4[] BindsOf(Mesh m)
    {
        Matrix4x4[] b;
        if (!bindsOf.TryGetValue(m, out b))
        {
            b = m.bindposes;
            bindsOf[m] = b;
        }
        return b;
    }

    // The skin's points (points: indices of its vertices) where they're drawn now: each skinned by its
    // weights on the bones as they are this frame (once a frame a skin).
    private static Posed PoseOf(SkinnedMeshRenderer skin, Mesh mesh, BoneWeight[] weights, int[] points)
    {
        if (skin == null || mesh == null || weights == null || points == null)
        {
            return null;
        }
        Posed p;
        if (!posedSkins.TryGetValue(skin, out p))
        {
            if (posedSkins.Count >= MostPosed)
            {
                List<SkinnedMeshRenderer> gone = new List<SkinnedMeshRenderer>();
                foreach (var kv in posedSkins)
                {
                    if (kv.Key == null || Time.frameCount - kv.Value.frame > 2)
                    {
                        gone.Add(kv.Key);
                    }
                }
                for (int i = 0; i < gone.Count; i++)
                {
                    posedSkins.Remove(gone[i]);
                }
            }
            p = new Posed();
            posedSkins[skin] = p;
        }
        if (p.frame == Time.frameCount && p.at != null && p.at.Length == points.Length)
        {
            return p;
        }
        Transform[] bs = skin.bones;
        Matrix4x4[] binds = BindsOf(mesh);
        int n = Mathf.Min(bs.Length, binds.Length);
        if (p.posing == null || p.posing.Length != n)
        {
            p.posing = new Matrix4x4[n];
        }
        Matrix4x4 still = skin.transform.localToWorldMatrix;
        for (int i = 0; i < n; i++)
        {
            p.posing[i] = bs[i] != null ? bs[i].localToWorldMatrix * binds[i] : still;
        }
        Vector3[] rest = Vertices(mesh);
        if (p.at == null || p.at.Length != points.Length)
        {
            p.at = new Vector3[points.Length];
        }
        for (int k = 0; k < points.Length; k++)
        {
            int v = points[k];
            if (v < 0 || v >= rest.Length || v >= weights.Length)
            {
                p.at[k] = still.MultiplyPoint3x4(Vector3.zero);
                continue;
            }
            p.at[k] = Skinned(p.posing, weights[v], rest[v], still);
        }
        p.frame = Time.frameCount;
        return p;
    }

    private static Vector3 Skinned(Matrix4x4[] posing, BoneWeight w, Vector3 rest, Matrix4x4 still)
    {
        Vector3 at = Vector3.zero;
        float sum = 0f;
        AddPosed(posing, w.boneIndex0, w.weight0, rest, ref at, ref sum);
        AddPosed(posing, w.boneIndex1, w.weight1, rest, ref at, ref sum);
        AddPosed(posing, w.boneIndex2, w.weight2, rest, ref at, ref sum);
        AddPosed(posing, w.boneIndex3, w.weight3, rest, ref at, ref sum);
        return sum > 1e-5f ? at / sum : still.MultiplyPoint3x4(rest);
    }

    private static void AddPosed(Matrix4x4[] posing, int bone, float weight, Vector3 rest, ref Vector3 at, ref float sum)
    {
        if (weight <= 0f || bone < 0 || bone >= posing.Length)
        {
            return;
        }
        at += posing[bone].MultiplyPoint3x4(rest) * weight;
        sum += weight;
    }

    // The nearest of the section's skin points to `at` (world) where it's drawn now: the point, its way
    // out (from the bone it moves with), how far it is, and whether that's further than a wound reaches.
    private bool DrawnSkin(GoreSection section, Vector3 at, out Vector3 surface, out Vector3 normal, out float d, out bool far)
    {
        Find();
        surface = at;
        normal = Vector3.up;
        d = float.MaxValue;
        far = true;
        List<SkinnedMeshRenderer> on = SectionSkins(section);
        bool any = false;
        for (int s = 0; s < on.Count; s++)
        {
            SkinnedMeshRenderer skin = on[s];
            if (!Drawn(skin) || !skin.sharedMesh.isReadable)
            {
                continue;
            }
            Mesh mesh = skin.sharedMesh;
            int[] points = SkinPoints(mesh, skin.sharedMaterials);
            BoneWeight[] weights;
            if (!boneWeights.TryGetValue(mesh, out weights))
            {
                weights = mesh.boneWeights;
                boneWeights[mesh] = weights;
            }
            Posed p = PoseOf(skin, mesh, weights, points);
            if (p == null)
            {
                continue;
            }
            for (int k = 0; k < p.at.Length; k++)
            {
                float dd = (p.at[k] - at).sqrMagnitude;
                if (dd < d)
                {
                    d = dd;
                    surface = p.at[k];
                    any = true;
                }
            }
        }
        if (!any)
        {
            d = 0f;
            return false;
        }
        d = Mathf.Sqrt(d);
        string bone = SawBone(section, surface);
        Vector3 middle = bone != null && bones.ContainsKey(bone) ? bones[bone].bone.position : transform.position;
        Vector3 way = surface - middle;
        normal = way.sqrMagnitude > 1e-10f ? way.normalized : Vector3.up;
        far = d > RadiusOf(section) * 1.5f * Mathf.Max(0.05f, transform.lossyScale.y);
        return true;
    }

    // Whether the section's already wounded there (body space): in a wound, or hit there just now.
    public bool Has(GoreSection section, Vector3 point)
    {
        for (int i = 0; i < count && i < wounds.Length; i++)
        {
            Vector4 w = wounds[i];
            if (w.w <= 0f || landedOn[i] != section)
            {
                continue;
            }
            if ((new Vector3(w.x, w.y, w.z) - point).sqrMagnitude < w.w * w.w)
            {
                return true;
            }
        }
        for (int i = 0; i < hadAt.Count; i++)
        {
            if (hadAt[i].section == section && (hadAt[i].at - point).sqrMagnitude < HadWithin * HadWithin)
            {
                return true;
            }
        }
        return false;
    }

    // Hit there (kept a while: the last few).
    private void Had(GoreSection section, Vector3 point)
    {
        hadAt.Add((section, point));
        if (hadAt.Count > 8)
        {
            hadAt.RemoveAt(0);
        }
    }

    // One of the open wounds (pick wraps round them), where it is now (world). False when there are none.
    public bool WoundNow(int pick, out Vector3 at)
    {
        at = transform.position;
        int n = Mathf.Min(count, wounds.Length);
        if (n <= 0)
        {
            return false;
        }
        int start = ((pick % n) + n) % n;
        for (int k = 0; k < n; k++)
        {
            int i = (start + k) % n;
            Vector4 w = wounds[i];
            if (w.w <= 0f || Gone(landedOn[i]))
            {
                continue;
            }
            at = WorldOn(landedOn[i], new Vector3(w.x, w.y, w.z));
            return true;
        }
        return false;
    }
}
