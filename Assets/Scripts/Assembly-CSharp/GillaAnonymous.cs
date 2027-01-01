// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build. Anonymous mode: a disguise for this session only. While on,
// you wear a random hat and a random other cosmetic of the ones you own (Cosmetics.Disguise), a random
// colour (GillaComputer.Disguise), a made-up name from a list of ordinary-looking player names
// (GillaName.Disguise) and a random level 1..100 (Level, sent by NetworkApe). Nothing of yours is changed
// or saved over: turning it off (or restarting) is you again.
using System;

public static class GillaAnonymous
{
    // The hats a disguise may wear (only the ones you own).
    private static readonly string[] Hats = new string[]
    {
        "TopHat", "PartyHat", "CowboyHat", "BaseballCap", "VikingHelmet", "ChefHat",
        "Beanie", "BunnyEars", "WizardHat", "PropellerCap"
    };
    // The other cosmetics it may wear (only the ones you own).
    private static readonly string[] Others = new string[]
    {
        "Shades", "BowTie", "Necktie", "Scarf", "Bandana"
    };
    // The names it may go by.
    private static readonly string[] Names = new string[]
    {
        "SleepyWalrus4821", "BouncyPenguin207", "QuietLynx5590", "FuzzyNarwhal0938", "GrumpyOtter3307", "SpeedyBadger118",
        "MightyGecko6204", "CurlyMoose4410", "JollyHedgehog915", "BraveSquid2286", "SneakyFerret740", "HappyBison5093",
        "CleverToucan3851", "LazyPanda0627", "TinyRaccoon8142", "WildCoyote2974", "noodlebrain404", "rio._.vr",
        "monkeboy44", "pizzaboi3000", "sockgoblin12", "tacotuesday31", "chickennugget91", "potatochip_77",
        "frogsonlog23", "wobblyspoon", "mothlamp_", "crunchwrapp.exe", "Glitchfrog", "zorbo_",
        "lowbattery22", "skrimbly", "dustbunny.vr", "cheesedrawer", "Vexl0", "moss.goblin",
        "toastghost", "blorpington", "Kraterz", "spaghettiyeti", "nightcrawlr", "sleepynapz",
        "jellybeanz_", "FrostbyteGT", "pebble.wizard", "CaptainCrumb", "quackattack3", "biscuitboss",
        "zippyzap", "Grimble", "sirfloppington", "mangoslush_", "NotAGhost_", "thunderpants",
        "pixelpudding", "Sn0wcone", "bogwalker", "wafflecone.vr", "orbitjelly", "cactusjuice",
        "Tumbleweedz", "lilgremlin", "BonkSquad", "hollowlog", "fizzpop_", "ChunkyMonke",
        "vroomvroom31", "sludgepuppy", "RustyBucket", "zapzorp", "kiwi.claws", "ShadowNoodle",
        "gummyshark", "bananapeel.vr", "lostremote", "ScrapKid", "murkle", "icetray.vr",
        "TurboSnail", "cloudsandwich", "hiccup_", "greenbeanz", "clumsyape", "fridgelight",
        "TaterTot52", "Wiggleworm", "zoomzoomz", "picklejar_", "lazersheep", "JunkyardJr",
        "crumbtoes"
    };

    public static bool On { get; private set; }
    public static int Level { get; private set; }

    public static void Set(bool on)
    {
        if (On == on) return;
        if (on)
        {
            On = true;
            Random rng = new Random();
            byte[] look = new byte[9];
            Put(look, Owned(Hats, rng));
            Put(look, Owned(Others, rng));
            Cosmetics.Disguise = look;
            int a = rng.Next(1, 10);
            int b = rng.Next(1, 10);
            int c = rng.Next(1, 10);
            GillaComputer.Disguise(a * 100 + b * 10 + c);
            GillaName.Disguise = Names[rng.Next(Names.Length)];
            Level = rng.Next(1, 101);
        }
        else
        {
            On = false;
            Cosmetics.Disguise = null;
            GillaComputer.Disguise(-1);
            GillaName.Disguise = null;
        }
    }

    // One of these you own, at random (null if you own none).
    private static string Owned(string[] from, Random rng)
    {
        var owned = new System.Collections.Generic.List<string>();
        for (int i = 0; i < from.Length; i++)
        {
            byte id = CosmeticCatalog.IdOf(from[i]);
            if (Coins.Owns(id)) owned.Add(from[i]);
        }
        if (owned.Count < 1) return null;
        return owned[rng.Next(owned.Count)];
    }

    // Puts a cosmetic (by name) in its slot of the look.
    private static void Put(byte[] look, string name)
    {
        if (name == null) return;
        byte id = CosmeticCatalog.IdOf(name);
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
        if (e == null) return;
        look[(int)e.slot] = id;
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        On = false;
        Level = 1;
    }
}
