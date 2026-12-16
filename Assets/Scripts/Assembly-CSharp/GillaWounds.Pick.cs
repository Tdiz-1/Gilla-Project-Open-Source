// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The Pickaxe monster's pick, stabbed in hard (GillaPickaxe.Hard.cs): the wound's a monster's punch's, and
// so is the burst from it.
using UnityEngine;

public partial class GillaWounds
{
    // A punch's burst from the wound at point (the body's own space) on section: its spray, its chunks and
    // its sound (Burst, as a punch that lands has).
    internal void PunchBurst(GoreSection section, Vector3 point)
    {
        Burst(section, point);
    }
}
