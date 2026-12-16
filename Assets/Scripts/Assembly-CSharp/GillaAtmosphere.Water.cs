// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's GillaAtmosphere also carried the air under water: a static `Underwater` air that the
// cave water sets while your head is under (null when it isn't), and `Dry()`, which forgets it on
// load (fast enter-play-mode keeps statics). While it's set, LateUpdate eases into it instead of the
// space's air.
using UnityEngine;

public partial class GillaAtmosphere
{
	// The air your head is in under water (GillaCaveWater sets it; null: not under).
	public static Air? Underwater;
	private static bool wasUnder;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Dry()
	{
		Underwater = null;
		wasUnder = false;
	}

	// The water's air over the space's: its fog and density; its light only if it has any
	// (an Air left default has clear colours).
	private static Air UnderwaterIn(Air space)
	{
		Air w = Underwater.HasValue ? Underwater.Value : space;
		if (w.sky.a <= 0f && w.equator.a <= 0f && w.ground.a <= 0f)
		{
			w.sky = space.sky;
			w.equator = space.equator;
			w.ground = space.ground;
		}
		if (w.density <= 0f) w.density = space.density;
		return w;
	}
}
