// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaCorpse : MonoBehaviour
{
    static GillaCorpse()
    {
        All = new List<GillaCorpse>();
        OutOfHunt = 45f;
        AfterHunt = 20f;
        MakeMark = new ProfilerMarker("Gilla.Corpse.Make");
        CopyMark = new ProfilerMarker("Gilla.Corpse.Copy");
        RipMark = new ProfilerMarker("Gilla.Corpse.Rip");
        HalfMark = new ProfilerMarker("Gilla.Corpse.Half");
        InsideMark = new ProfilerMarker("Gilla.Corpse.Inside");
        CopyBonesMark = new ProfilerMarker("Gilla.Corpse.CopyBones");
        BoneMark = new ProfilerMarker("Gilla.Corpse.Bone");
        holds = new Dictionary<ValueTuple<int, bool>, Hold>();
        blastRips = new List<float>();
    }

}
