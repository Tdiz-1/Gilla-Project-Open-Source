// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, ISIL).
// The build's GillaAtmosphere also carried the air under water: a static `Underwater` air that the
// cave water sets while your head is under (null when it isn't), and `Dry()`, which forgets it on
// load (fast enter-play-mode keeps statics). While it's set, LateUpdate applies it at once.
using UnityEngine;

public partial class GillaAtmosphere
{
	// The air your head is in under water (GillaCaveWater sets it; null: not under).
	public static Air? Underwater;
	private bool wasUnder;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Dry()
	{
		Underwater = null;
	}
}
