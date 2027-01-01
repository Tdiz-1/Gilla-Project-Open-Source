// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// The build has none of what this file held before (bodies flattened into loose pieces, a body budget, freed
// furs: an earlier reconstruction's). Only compile shims for the banned files are left.
using System.Collections.Generic;
using UnityEngine;

public partial class GillaCorpse : MonoBehaviour
{
    // RECOVERY: compile-only shims for the banned GillaChunks / GillaGoreBudget files, which still call these until
    // they're deleted (wave 4 cleanup). They do nothing; delete them together with those two files.
    internal static List<GillaPieceId> LoosenParts(GillaCorpse c, string name)
    {
        return null;
    }

    internal static bool Budget(int most)
    {
        return false;
    }

    internal static void FreeFurs()
    {
    }
}
