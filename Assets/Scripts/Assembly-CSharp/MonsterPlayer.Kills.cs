// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The dummies in your monster's hands, for GillaMonsterKills: one that dies in them (slammed, smashed, punched,
// ripped, bitten, a blade through it) or just after they've let it go (thrown) is your kill.
public partial class MonsterPlayer
{
    internal GillaDummy HeldDummyNow
    {
        get { return heldDummy; }
    }

    internal GillaDummy SecondDummyNow
    {
        get { return secondDummy; }
    }
}
