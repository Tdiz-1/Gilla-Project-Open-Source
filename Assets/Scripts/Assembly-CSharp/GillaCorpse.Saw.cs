// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's bodies sawn, cut in two along a plane, punched, crushed, blown apart and fed to the
// recycler (rebuilt from its metadata: no method bodies survived).
//  * DoorCut: a body cut in two along a plane (world) by a door's slab or a saw through its middle: a
//    GillaDoorCut runs it (its meshes cut on worker threads, GillaRip.Begin), then makes the halves here,
//    one a frame: FirstHalf (held back, unseen) and SecondHalf (the body's gone, the halves apart), each
//    half the body's own meshes cut along the plane (MakeHalf / CopyBones / TakeWorn along it). The plane's
//    in the body's rest-pose (mesh) space by then, as GillaRip cuts in.
//  * SawBite / SawThrough: a saw's kerf in a section (GillaWounds.Kerf), and through it: a part comes off
//    cut along the blade (SawPartNow: GillaWounds.SawBodyPart, the stump left on), the middle cuts the body
//    in two (a sawn DoorCut). Planes and boxes in the body's own space (as RPC_SawCorpse sends them).
//  * PunchBite / Crush: a punch's wound, a crush's dent (GillaWounds.Crush), knocking off what's worn there.
//  * Shatter: a part blown to bits (GillaShatter).
//  * ThrownBy / InHand / Recycling / GoingIn / Recycled: what the recycler asks of a body and its parts.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Fusion;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

public partial class GillaCorpse
{
    // Debug: bodies never go on their own (no timers).
    public static bool StayPut;
    private const byte SawDoor = 255;
    private int sawnParts;
    private readonly int[] sawnAgain = new int[4];
    private readonly int[] thrownBy = new int[4];
    private readonly bool[] recycling = new bool[4];
    private static readonly ProfilerMarker NewMark = new ProfilerMarker("Gilla.Corpse.New");
    private static readonly ProfilerMarker SkinsMark = new ProfilerMarker("Gilla.Corpse.Skins");
    private static readonly ProfilerMarker WearMark = new ProfilerMarker("Gilla.Corpse.Wear");
    private static readonly ProfilerMarker PartsMark = new ProfilerMarker("Gilla.Corpse.Parts");
    private static readonly ProfilerMarker WeighMark = new ProfilerMarker("Gilla.Corpse.Weigh");
    private static readonly ProfilerMarker DoorsMark = new ProfilerMarker("Gilla.Corpse.Doors");
    private static readonly ProfilerMarker NoiseMark = new ProfilerMarker("Gilla.Corpse.Noise");
    private static readonly ProfilerMarker SkeletonMark = new ProfilerMarker("Gilla.Corpse.Skeleton");

}
