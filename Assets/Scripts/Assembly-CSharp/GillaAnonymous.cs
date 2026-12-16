// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived;
// only On, Level, Set(bool), Put(look, name), Forget and three collections Hats/Others/Names).
// Anonymous mode: a disguise for you, for this session only. While on, what others should see of you
// is a made-up default-style name (like "GILLA4821", never one already in the room), no hats or
// other cosmetics, and a low made-up level, instead of your own. Your own name, cosmetics and level
// are never changed or saved over: turning it off (or restarting) is you again.
//
// The made-up colour is GillaComputer.Disguise's (your ape shows it, never saved; off: yours again).
// Use Shown / ShownLevel / Look where an identity is sent to apply the rest.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaAnonymous
{
    // What the disguise wears (nothing: an anonymous ape is a bare ape).
    private static readonly List<byte> Hats = new List<byte>();
    // Names already used by others in the room when the disguise was made.
    private static readonly List<string> Others = new List<string>();
    // What disguise names start with: the game's own default names, so a disguise looks like a
    // new player who never set a name.
    private static readonly string[] Names = { "GILLA" };
    private static readonly System.Random pick = new System.Random();
    private static string name = "";

    public static bool On { get; private set; }
    public static int Level { get; private set; }

    public static event Action Changed;

    public static string Name { get { return On ? name : ""; } }
    public static List<byte> Look { get { return new List<byte>(Hats); } }

    // The name to show for you: the disguise's while on.
    public static string Shown(string real)
    {
        return On && name.Length > 0 ? name : real;
    }

    public static int ShownLevel(int real)
    {
        return On ? Level : real;
    }

    public static void Set(bool on)
    {
        if (on == On) return;
        if (on)
        {
            Others.Clear();
            for (int i = 0; i < NetworkApe.All.Count; i++)
            {
                NetworkApe a = NetworkApe.All[i];
                if (a != null && a != NetworkApe.Local && !string.IsNullOrEmpty(a.PlayerName)) Others.Add(a.PlayerName.ToUpperInvariant());
            }
            string made = null;
            for (int tries = 0; tries < 20 && made == null; tries++)
            {
                string n = Names[pick.Next(Names.Length)] + pick.Next(10000).ToString("0000");
                if (!Others.Contains(n) && n != GillaName.Current.ToUpperInvariant()) made = n;
            }
            Put(new List<byte>(), made ?? Names[0] + pick.Next(10000).ToString("0000"));
            Level = 1 + pick.Next(9);
            On = true;
            // a made-up colour too, for now (GillaComputer.Disguise: never saved, every computer paints it)
            GillaComputer.Disguise(pick.Next(10) * 100 + pick.Next(10) * 10 + pick.Next(10));
            Debug.Log("[GillaAnonymous] anonymous as " + name);
        }
        else
        {
            On = false;
            Put(new List<byte>(), "");
            Level = 0;
            GillaComputer.Disguise(-1);   // your own colour again
            Debug.Log("[GillaAnonymous] yourself again");
        }
        if (Changed != null) Changed();
    }

    private static void Put(List<byte> look, string disguise)
    {
        Hats.Clear();
        if (look != null) Hats.AddRange(look);
        name = disguise ?? "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        On = false;
        Level = 0;
        name = "";
        Hats.Clear();
        Others.Clear();
        Changed = null;
    }
}
