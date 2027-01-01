// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64 of GillaBlast), not the original source.
// A head crushed (a door's slab come down on it: GillaDoor), not the whole body thrown apart as
// CrushYou does: four wounds on the head, and you're knocked down where you stand (a dummy the same).
using UnityEngine;

public partial class GillaBlast
{
	private const int HeadWounds = 4;

	// Your head (eyes at head) crushed by something come from `from`.
	public static void HeadCrushYou(Vector3 head, Vector3 from)
	{
		KillCam cam = KillCam.Local;
		if (cam == null)
		{
			return;
		}
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		if (boot != null && boot.tearing != null && boot.tearing.copies != null)
		{
			Dismemberment copy = null;
			for (int i = 0; i < boot.tearing.copies.Length; i++)
			{
				Dismemberment c = boot.tearing.copies[i];
				if (c != null && c.spawnPieces)
				{
					copy = c;
					break;
				}
			}
			if (copy != null)
			{
				PlaceWounds(GillaWounds.On(copy), head, from, HeadWounds, MonsterPlayer.ApeSize * 0.5f, (s, p) => { NetworkApe.WoundYou((byte)s, p); });
			}
		}
		cam.Blasted(Vector3.down * 0.5f, cam.punchesToKill, false);
	}

	// A dummy's head crushed the same way.
	public static void HeadCrushDummy(GillaDummy d, Vector3 head, Vector3 from)
	{
		GillaWounds wounds = GillaWounds.On(d.tearing);
		PlaceWounds(wounds, head, from, HeadWounds, 0.5f, d.Wound);
		d.Blasted(Vector3.down * 0.5f, 0, false);
	}
}
