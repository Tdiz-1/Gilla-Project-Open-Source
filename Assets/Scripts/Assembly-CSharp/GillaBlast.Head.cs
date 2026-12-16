// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaBlast (rebuilt from its metadata): a head crushed (a door's slab come
// down on it: GillaDoor), not the whole body thrown apart as CrushYou does: the wounds go on the head,
// the head comes off, and you're dead where you stand (a dummy the same).
using UnityEngine;

public partial class GillaBlast
{
	private const int HeadWounds = 3;

	// The ore it's in reach of breaks (GillaOreVeins: counted by whoever owns the ore).
	private void HitOre(Vector3 at)
	{
		GillaOreVeins veins = GillaOreVeins.Instance;
		if (veins != null)
		{
			veins.Blast(at, killRadius);
		}
	}

	// Your head (eyes at head) crushed by something come from `from`.
	public static void HeadCrushYou(Vector3 head, Vector3 from)
	{
		KillCam cam = KillCam.Local;
		if (cam == null || cam.head == null)
		{
			return;
		}
		if (MonsterPlayer.IsMonster)
		{
			return;
		}
		float size = MonsterPlayer.ApeSize;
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
				PlaceWounds(GillaWounds.On(copy), head, from, HeadWounds, size * 0.5f, (s, p) => { NetworkApe.WoundYou((byte)s, p); });
			}
		}
		NetworkApe.TearYou(ApePart.Head);
		Vector3 down = head - from;
		down = down.sqrMagnitude > 1e-4f ? down.normalized : Vector3.down;
		cam.Blasted(down * 1.5f, cam.punchesToKill, false);
	}

	// A dummy's head crushed the same way.
	public static void HeadCrushDummy(GillaDummy d, Vector3 head, Vector3 from)
	{
		if (d == null || d.tearing == null)
		{
			return;
		}
		GillaWounds wounds = GillaWounds.On(d.tearing);
		PlaceWounds(wounds, head, from, HeadWounds, 0.5f, d.Wound);
		Vector3 down = head - from;
		down = down.sqrMagnitude > 1e-4f ? down.normalized : Vector3.down;
		d.Blasted(down * 1.5f, NetworkApe.TornBit(ApePart.Head), false);
	}
}
