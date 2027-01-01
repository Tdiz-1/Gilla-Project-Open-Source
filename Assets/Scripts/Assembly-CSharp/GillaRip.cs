// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// GillaRip tears an ape's skinned mesh in two along a jagged rip line (Line / Into), on worker threads:
// the skin half (Skin) and the flesh bowl that fills the hole (Bowl), for a corpse's torso/head
// (the prepared middle cuts, keyed by mesh name, side and seed) or along any plane (Along: a saw, a door).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

public static partial class GillaRip
{
    // RECOVERY: kept for project callers (not in build) - the build inlines 3 (seeds 0..2 are the prepared tears).
    public const int Seeds = 3;

    // One line per cut made along a plane (Work), newest last, at most 64 (diagnostics).
    public static readonly ConcurrentQueue<string> OwnCutTimes = new ConcurrentQueue<string>();
    private static readonly Dictionary<ValueTuple<string, int, int>, Task<Half>> cuts = new Dictionary<ValueTuple<string, int, int>, Task<Half>>();
    private static Task queue = Task.CompletedTask;
    private static readonly ProfilerMarker CutMark = new ProfilerMarker("Gilla.Rip.Cut");
    private static readonly ProfilerMarker MeshMark = new ProfilerMarker("Gilla.Rip.Mesh");
    private static int made;
    public static int RimGridMisses;
    // Cuts whose flesh bowl had nothing to fill (Bowl).
    public static int NothingToFill;

    public class Half
    {
        internal Built builtSkin;
        internal Built builtInside;
        private Mesh skin_;
        private Mesh inside_;
        public Vector3 middle;
        public float across;
        public float took;
        public int loops;
        public int covered;
        public int open;
        public int slivers;
        public int crossed;
        // How long each stage of the cut took, ms (Work: 0-3, Bowl: 4-8).
        public readonly float[] laps = new float[9];
        public int rimEdges;
        public int fleshPoints;

        public Mesh skin
        {
            get
            {
                if (skin_ != null)
                {
                    return skin_;
                }
                skin_ = Make(builtSkin);
                return skin_;
            }
        }

        public Mesh inside
        {
            get
            {
                if (inside_ == null && builtInside != null)
                {
                    inside_ = Make(builtInside);
                }
                return inside_;
            }
        }

        // The meshes made from this half aren't wanted any more (Drop).
        internal void Gone()
        {
            if (skin_ != null)
            {
                UnityEngine.Object.Destroy(skin_);
            }
            if (inside_ != null)
            {
                UnityEngine.Object.Destroy(inside_);
            }
            inside_ = null;
            skin_ = null;
        }
    }

    internal class Built
    {
        public string name;
        public List<Vector3> at;
        public List<Vector3> normals;
        public List<Vector3> third;
        public List<Vector3> fourth;
        public List<Vector2> uv;
        public List<Vector4> second;
        public List<Vector2> secondShort;
        public BoneWeight[] weights;
        public Matrix4x4[] binds;
        public List<int>[] tris;
        public bool workOutNormals;
        public float flipNormals = 1f;
        public List<Vector2> thirdShort;
    }

    private class Source
    {
        public string name;
        public Vector3[] at;
        public Vector3[] faces;
        public Vector2[] uv;
        public BoneWeight[] weights;
        public Matrix4x4[] binds;
        public int[][] tris;
    }

    // RECOVERY: kept for project callers (not in build) - OwnCutTimes is the build's ConcurrentQueue<string>;
    // the editor test GillaMonsterKillTest still formats its entries with ToString("F0"), so a line is
    // returned as it is.
    public static string ToString(this string line, string format)
    {
        return line;
    }
}
