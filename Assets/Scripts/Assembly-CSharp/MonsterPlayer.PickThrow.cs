// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// What the Pickaxe's throw (MonsterPickThrow) asks of the monster you play: how its right arm's swinging,
// and whether its pick holds you on a wall.
using UnityEngine;

public partial class MonsterPlayer
{
    // The right arm's swing lately (world, m/s): your real hand against your body, the fastest of the last
    // moment (punchSwingLasts), as a punch measures it.
    internal Vector3 PickArmSwing
    {
        get { return armSwung[1]; }
    }

    // The pick's in a wall and its hand holds you there (MonsterPlayer.Climb).
    internal bool PickOnWall
    {
        get { return pickIn || holds[1]; }
    }
}
