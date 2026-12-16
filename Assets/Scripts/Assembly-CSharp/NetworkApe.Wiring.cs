// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// What a round of BE THE MONSTER shows on someone (the shipped build's, from GillaModeRound): a mimic
// (the monster disguised as an ape: Disguised) gives itself away by the veins in its eyes (ApeFace.Mimic),
// and the infected (BaresEyes) show their eyes bare, nothing worn over them (CosmeticWearer.EyesBare).
// Out of a round (or offline) neither shows.
using UnityEngine;

public partial class NetworkApe
{
    private void ShowRound()
    {
        GillaModeRound round = GillaModeRound.Current;
        bool mimic = false;
        bool bare = false;
        if (round != null && !ownerRef.IsNone)
        {
            mimic = round.Disguised(ownerRef);
            bare = round.BaresEyes(ownerRef);
        }
        if (face != null && face.Mimic != mimic)
        {
            face.Mimic = mimic;
        }
        if (wearer != null && wearer.EyesBare != bare)
        {
            wearer.EyesBare = bare;
        }
    }
}
