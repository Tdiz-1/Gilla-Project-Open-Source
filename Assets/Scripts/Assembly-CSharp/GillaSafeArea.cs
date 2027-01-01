// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source). The base's safe area: nine boxes
// (floor -0.9 or -0.5 up to 7.6) where monsters don't go. The numbers are the build's own (read from the
// shipped binary), turned back from centre/extents into corners.
using UnityEngine;

public static class GillaSafeArea
{
    private const float Top = 7.6f;

    private static readonly Bounds[] boxes = new Bounds[]
    {
        Box(-13f, 45.8f, 21.5f, 68.4f),
        Box(-9.8f, 68.4f, 7.2f, 71.3f, -0.5f),
        Box(-10.8f, 31.65f, 3.3f, 45.8f),
        Box(2.3f, 36.7f, 7.3f, 40.7f),
        Box(6.3f, 31.2f, 17.8f, 46.2f),
        Box(-14.8f, 36.7f, -9.8f, 40.7f),
        Box(-23.6f, 30.2f, -13.8f, 50.2f),
        Box(-5.95f, 26.15f, -1.55f, 32.65f),
        Box(-11.5f, 2.55f, 4f, 27.15f),
    };

    // A box from its corners on the ground (x0, z0)..(x1, z1), from low up to the top.
    private static Bounds Box(float x0, float z0, float x1, float z1, float low = -0.9f)
    {
        Vector3 extents = new Vector3((x1 - x0) * 0.5f, (Top - low) * 0.5f, (z1 - z0) * 0.5f);
        Vector3 centre = new Vector3(x0 + extents.x, low + extents.y, z0 + extents.z);
        Bounds b = new Bounds();
        b.center = centre;
        b.extents = extents;
        return b;
    }

    // Whether the point is in one of the boxes.
    public static bool Holds(Vector3 at)
    {
        if (boxes == null) return false;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].Contains(at)) return true;
        }
        return false;
    }

    // Whether monsters stay away from the point: the point's in the base, and this map has the base.
    public static bool NoMonsters(Vector3 at)
    {
        if (!Holds(at)) return false;
        Bounds area;
        return GillaPlaces.AreaNamed("the base", out area);
    }
}
