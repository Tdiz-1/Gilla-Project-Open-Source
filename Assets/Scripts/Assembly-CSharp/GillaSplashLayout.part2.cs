// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP static constructor, read from the ARM64). Values are the shipped ones.

// The platform kinds per style and, per style and round (1..7+), which kinds a hall picks from.
public static partial class GillaSplashLayout
{
	public static readonly Kind[] Kinds = new Kind[]
	{
		new Kind("S20", "Gilla_TileSlab20x20", 2f, 2f),
		new Kind("S30", "Gilla_TileSlab30x30", 3f, 3f),
		new Kind("S40", "Gilla_TileSlab40x40", 4f, 4f),
		new Kind("S50", "Gilla_TileSlab50x50", 5f, 5f),
		new Kind("S60", "Gilla_TileSlab60x60", 6f, 6f),
		new Kind("S80", "Gilla_TileSlab80x80", 8f, 8f),
		new Kind("R35", "Gilla_TileSlab30x50", 3f, 5f),
		new Kind("R47", "Gilla_TileSlab40x70", 4f, 7f),
		new Kind("R38", "Gilla_TileSlab30x80", 3f, 8f),
		new Kind("R58", "Gilla_TileSlab50x80", 5f, 8f),
		new Kind("B6", "Gilla_TileSlab15x60", 1.5f, 6f),
		new Kind("B8", "Gilla_TileSlab15x80", 1.5f, 8f),
		new Kind("B10", "Gilla_TileSlab20x100", 2f, 10f),
		new Kind("B12", "Gilla_TileSlab15x120", 1.5f, 12f),
		new Kind("K30", "Gilla_TileRim30x30", 3f, 3f, true),
		new Kind("K40", "Gilla_TileRim40x40", 4f, 4f, true),
		new Kind("K50", "Gilla_TileRim50x50", 5f, 5f, true),
		new Kind("K60", "Gilla_TileRim60x60", 6f, 6f, true),
		new Kind("K38", "Gilla_TileRim30x80", 3f, 8f, true),
		new Kind("K58", "Gilla_TileRim50x80", 5f, 8f, true),
		new Kind("K80", "Gilla_TileRim80x80", 8f, 8f, true),
		new Kind("L316", "Gilla_TileSlab30x160", 3f, 16f),
		new Kind("L414", "Gilla_TileSlab40x140", 4f, 14f),
		new Kind("L516", "Gilla_TileSlab50x160", 5f, 16f),
		new Kind("L620", "Gilla_TileSlab60x200", 6f, 20f),
		new Kind("L820", "Gilla_TileSlab80x200", 8f, 20f),
		new Kind("KL414", "Gilla_TileRim40x140", 4f, 14f, true),
		new Kind("KL516", "Gilla_TileRim50x160", 5f, 16f, true),
	};

	public static readonly Kind[] SkyKinds = new Kind[]
	{
		new Kind("S20", "Gilla_TileSlab20x20", 2f, 2f),
		new Kind("S30", "Gilla_TileSlab30x30", 3f, 3f),
		new Kind("S40", "Gilla_TileSlab40x40", 4f, 4f),
		new Kind("S50", "Gilla_TileSlab50x50", 5f, 5f),
		new Kind("S60", "Gilla_TileSlab60x60", 6f, 6f),
		new Kind("R35", "Gilla_TileSlab30x50", 3f, 5f),
		new Kind("R47", "Gilla_TileSlab40x70", 4f, 7f),
		new Kind("R38", "Gilla_TileSlab30x80", 3f, 8f),
		new Kind("R58", "Gilla_TileSlab50x80", 5f, 8f),
		new Kind("L414", "Gilla_TileSlab40x140", 4f, 14f),
		new Kind("L516", "Gilla_TileSlab50x160", 5f, 16f),
		new Kind("K30", "Gilla_TileRim30x30", 3f, 3f, true),
		new Kind("K40", "Gilla_TileRim40x40", 4f, 4f, true),
		new Kind("K50", "Gilla_TileRim50x50", 5f, 5f, true),
		new Kind("K60", "Gilla_TileRim60x60", 6f, 6f, true),
		new Kind("K38", "Gilla_TileRim30x80", 3f, 8f, true),
		new Kind("K58", "Gilla_TileRim50x80", 5f, 8f, true),
		new Kind("KL414", "Gilla_TileRim40x140", 4f, 14f, true),
		new Kind("P4", "Gilla_Duct", 1.35f, 4f),
		new Kind("P6", "Gilla_Duct", 1.35f, 6f),
		new Kind("P8", "Gilla_Duct", 1.35f, 8f),
		new Kind("P12", "Gilla_Duct", 1.35f, 12f),
	};

	public static readonly Kind[] DeepKinds = new Kind[]
	{
		new Kind("Boxcar", "Gilla_BoxcarShut", 3.18f, 12.12f, false, 0.81f),
		new Kind("Raft4", "Gilla_Raft4x4", 4.2f, 4.2f, false, 0.28f),
		new Kind("Raft3", "Gilla_Raft3x3", 3.2f, 3.2f, false, 0.28f),
		new Kind("Raft23", "Gilla_Raft2x3", 2.2f, 3.2f, false, 0.28f),
		new Kind("RaftLong", "Gilla_RaftLong", 1.5f, 5f, false, 0.28f),
		new Kind("Bleachers", "Gilla_Bleachers", 4.8f, 1.75f, false, 1.1f),
		new Kind("BigDoor", "Gilla_HazardDoorBig", 4.6f, 2.7f, false, 0.22f),
		new Kind("Boiler", "Gilla_Boiler", 1.7f, 4.2f, false, 0.95f),
		new Kind("Tank", "Gilla_Tank", 1.7f, 3f, false, 0.69f),
		new Kind("Cooling", "Gilla_CoolingUnit", 2.4f, 2.2f, false, 0.48f),
		new Kind("Sofa", "Gilla_Sofa", 2.46f, 0.94f, false, 0.86f),
		new Kind("SofaNavy", "Gilla_SofaNavy", 2.46f, 0.94f, false, 0.86f),
		new Kind("Bed", "Gilla_Bed", 1.6f, 2.14f, false, 0.8f),
		new Kind("Cafe", "Gilla_CafeteriaTable", 2.4f, 1.55f, false, 0.54f),
		new Kind("Picnic", "Gilla_PicnicTable", 1.8f, 1.54f, false, 0.55f),
		new Kind("Library", "Gilla_LibraryTable", 2.4f, 1.1f, false, 0.41f),
		new Kind("Counter", "Gilla_LibraryCounter", 3.3f, 0.88f, false, 0.5f),
		new Kind("Lockers", "Gilla_Lockers", 1.35f, 1.9f, false, 0.35f),
		new Kind("Wardrobe", "Gilla_Wardrobe", 1.2f, 2.05f, false, 0.37f),
		new Kind("Piano", "Gilla_Piano", 1.57f, 0.7f, false, 0.67f),
		new Kind("Serving", "Gilla_ServingCounter", 3f, 1.02f, false, 0.86f),
		new Kind("GiftBox", "Xmas/Gilla_X_PresentBoxRed", 2.17f, 2.24f, false, 0.95f, true),
		new Kind("GiftCube", "Xmas/Gilla_X_PresentCube", 1.92f, 1.92f, false, 0.9f, true),
		new Kind("GiftFlat", "Xmas/Gilla_X_PresentFlat", 2f, 2.8f, false, 0.46f, true),
		new Kind("GiftRound", "Xmas/Gilla_X_PresentRound", 2.04f, 2.04f, false, 0.87f, true),
		new Kind("GiftWhite", "Xmas/Gilla_X_PresentBoxWhite", 1.05f, 1.12f, false, 0.57f, true),
		new Kind("GiftBlue", "Xmas/Gilla_X_PresentBoxBlue", 1.26f, 1.26f, false, 0.37f, true),
		new Kind("GiftGold", "Xmas/Gilla_X_PresentBoxGold", 0.95f, 1f, false, 0.62f, true),
		new Kind("GiftTall", "Xmas/Gilla_X_PresentTall", 0.88f, 0.94f, false, 0.69f, true),
		new Kind("CandyCane", "Xmas/Gilla_X_CandyCane", 1.44f, 3.96f, false, 0.16f, true),
		new Kind("Barrel", "/Gilla_Barrel", 0.96f, 1.41f, false, 0.51f),
		new Kind("Crate", "Gilla_WoodCrate", 1.19f, 1.19f, false, 0.59f),
	};

	private static readonly string[][][] Picks = new string[][][]
	{
		new string[][]
		{
			new string[] { "L620", "L516", "L414" },
			new string[] { "L516", "L414", "R58" },
			new string[] { "L414", "R58", "R47", "S60" },
			new string[] { "R58", "R47", "R38", "S50" },
			new string[] { "R47", "R38", "S50", "S40" },
			new string[] { "R38", "S40", "R35", "S30" },
			new string[] { "S40", "R35", "S30", "S20" },
		},
		new string[][]
		{
			new string[] { "L414", "R58", "R47", "P12", "P8" },
			new string[] { "R58", "R47", "S60", "P12", "P8" },
			new string[] { "R47", "R38", "S50", "P8", "P6" },
			new string[] { "R38", "S50", "S40", "P8", "P6" },
			new string[] { "R35", "S40", "S30", "P6", "P4" },
			new string[] { "R35", "S30", "S20", "P6", "P4" },
			new string[] { "S30", "S20", "S20", "P4", "P4" },
		},
		new string[][]
		{
			new string[] { "Boxcar", "Raft4", "Bleachers", "BigDoor", "GiftBox", "GiftFlat", "GiftRound", "Raft3", "GiftCube", "Crate", "Barrel", "GiftWhite", "GiftBlue", "CandyCane" },
			new string[] { "Raft4", "BigDoor", "Boiler", "GiftBox", "GiftFlat", "GiftRound", "GiftCube", "Raft3", "Cooling", "Crate", "Barrel", "GiftWhite", "GiftBlue", "GiftGold", "CandyCane" },
			new string[] { "Raft3", "RaftLong", "Boiler", "Cooling", "Serving", "GiftFlat", "GiftRound", "GiftCube", "Crate", "Crate", "Barrel", "GiftWhite", "GiftBlue", "GiftGold", "GiftTall", "CandyCane" },
			new string[] { "RaftLong", "Raft23", "Tank", "Bed", "Cafe", "GiftCube", "GiftRound", "Crate", "Crate", "Barrel", "Barrel", "GiftWhite", "GiftBlue", "GiftGold", "GiftTall", "CandyCane" },
			new string[] { "Sofa", "SofaNavy", "Bed", "Picnic", "Tank", "GiftCube", "Crate", "Crate", "Barrel", "Barrel", "GiftWhite", "GiftBlue", "GiftGold", "GiftTall", "CandyCane" },
			new string[] { "Sofa", "Lockers", "Library", "Counter", "Serving", "Crate", "Crate", "Barrel", "Barrel", "GiftWhite", "GiftBlue", "GiftGold", "GiftTall", "CandyCane" },
			new string[] { "Sofa", "SofaNavy", "Lockers", "Wardrobe", "Piano", "Picnic", "Library", "Crate", "Barrel", "Barrel", "GiftWhite", "GiftBlue", "GiftGold", "GiftTall" },
		},
	};
}
