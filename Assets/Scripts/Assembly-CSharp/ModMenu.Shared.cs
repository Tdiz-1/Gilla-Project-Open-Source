// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Redux: lets other panels (the jukebox's music panel) use the mod menu's own look.
using UnityEngine;

public partial class ModMenu
{
    public static Sprite PanelBack(int w, int h) { return MakeSimpleBack(w, h, true); }
    public static Sprite RoundedSprite(int size, float radius, float feather, bool point) { return MakeRounded(size, radius, feather, point); }
    public static readonly Color RowOff = new Color(0.078431375f, 0.078431375f, 0.078431375f, 1f);
    public static readonly Color RowEdge = new Color(0.47058824f, 0.47058824f, 0.47058824f, 1f);
    public static readonly Color FaintText = new Color(1f, 1f, 1f, 0.55f);
}
