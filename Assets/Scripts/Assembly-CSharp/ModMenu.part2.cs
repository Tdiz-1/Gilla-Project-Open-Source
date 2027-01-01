// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The menu's pages: the owner's (MOVEMENT .. MENU, seven rows a page), the sold boards' (SIZE, OP MODS, PUNCH,
// the teleport board's in ModMenu.Teleport.cs) and the moderator's (ModMenu.Moderator.cs); and the row makers.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

public partial class ModMenu : MonoBehaviour
{
    private void BuildPages()
    {
        if (kind == Kind.Moderator)
        {
            ModeratorPage();
            return;
        }
        if (extra)
        {
            Page side;
            if (kind == Kind.OP) side = host.OpItems();
            else if (kind == Kind.Punch) side = host.PunchItems();
            else if (kind == Kind.Teleport) side = host.TeleportItems();
            else side = host.SizeItems(true);
            pages.Add(side);
            return;
        }
        switch (kind)
        {
            case Kind.Size:
                SizePage();
                return;
            case Kind.OP:
                OpPage();
                return;
            case Kind.SizeAndOP:
                OpPage();
                SizePage();
                return;
            case Kind.Punch:
                pages.Add(PunchItems());
                return;
            case Kind.Teleport:
                pages.Add(TeleportItems());
                return;
        }
        if (kind != Kind.Owner) return;

        Page p = AddPage("MOVEMENT");
        Toggle(p, "FLY  (RIGHT TRIGGER)", () => fly, on => fly = on);
        Toggle(p, "FAST FLY", () => fastFly, on => fastFly = on);
        Toggle(p, "SPEED BOOST", () => speed, on => { speed = on; ApplyJump(); });
        Toggle(p, "SUPER JUMP", () => superJumpOn, on => { superJumpOn = on; ApplyJump(); });
        Toggle(p, "LONG ARMS", () => longArms, SetLongArms);
        Toggle(p, "HOVER", () => hover, on => hover = on);
        Toggle(p, "NOCLIP", () => noclip, SetNoclip);
        SizePage();

        p = AddPage("TRAVEL");
        Toggle(p, "LOW GRAVITY", () => gravityMode == 1, on => GravityTo(on ? 1 : 0));
        Toggle(p, "NO GRAVITY", () => gravityMode == 2, on => GravityTo(on ? 2 : 0));
        Toggle(p, "UPSIDE DOWN GRAVITY", () => gravityMode == 3, on => GravityTo(on ? 3 : 0));
        Action(p, "TELEPORT FORWARD", TeleportForward);
        Action(p, "SET CHECKPOINT", SetCheckpoint, () => checkpoint.HasValue ? "SAVED" : "");
        Action(p, "GO TO CHECKPOINT", GoToCheckpoint);
        Action(p, "TP TO SPAWN", TeleportToSpawn);

        p = AddPage("FUN");
        Toggle(p, "PLATFORMS  (GRIPS)", () => platforms, SetPlatforms);
        Action(p, "DROP PLATFORM", DropPlatform);
        Action(p, "CLEAR PLATFORMS", ClearPlatforms, () => dropped.Count > 0 ? dropped.Count.ToString() : "");
        Held(p, "SPAWN DYNAMITE", () => SpawnItem(Spawnables()?.dynamite, "DYNAMITE - TOP BUTTON LIGHTS IT"));
        Held(p, "SPAWN EGG", () => SpawnItem(Spawnables()?.egg, "EGG - THROW IT"));
        Held(p, "SPAWN BEAR TRAP", () => SpawnItem(Spawnables()?.bearTrap, "BEAR TRAP - SETS WHEN IT LIES FLAT"));
        Held(p, "SPAWN PICKAXE", () => SpawnItem(Spawnables()?.pickaxe, "PICKAXE"));
        // build: GillaGlock.MayHave (GillaOwnerOnly's check, under the glock's name)
        Action(p, "SPAWN GLOCK", () => { if (GillaGlock.MayHave) SpawnItem(Spawnables()?.glock, "GLOCK - TRIGGER SHOOTS"); });
        Action(p, "SPAWN POGO", () => { if (GillaOwnerOnly.MayHave) SpawnItem(Spawnables()?.pogo, "POGO - LAND ON THE SPRING"); });
        Action(p, "SPAWN GRENADE", () => { if (GillaOwnerOnly.MayHave) SpawnItem(Spawnables()?.grenade, "GRENADE - TOP BUTTON PULLS THE PIN"); });
        Toggle(p, "SPAWN FORKLIFT", () => GillaForklift.Mine != null, on =>
        {
            string says = GillaForklift.Want(on);
            if (!string.IsNullOrEmpty(says))
            {
                toast = says;
                toastUntil = Time.unscaledTime + 2.2f;
            }
        });
        Action(p, "OPEN ALL DOORS", OpenAllDoors);

        p = AddPage("MONSTERS");
        Toggle(p, "FREEZE THEM", () => MonsterBrain.Frozen, SetFreeze); // build: MonsterBrain.FrozenHere
        Toggle(p, "IGNORE ME", () => MonsterBrain.IgnoreLocal, on => MonsterBrain.IgnoreLocal = on);
        Toggle(p, "MONSTER ESP", () => monsterEsp, on => { monsterEsp = on; if (!on) ClearMarkers(true); });

        MonsterCatalog catalog = MonsterCatalog.Get();
        p = AddPage("PLAY AS");
        if (catalog != null && catalog.monsters != null)
        {
            for (int i = 0; i < catalog.monsters.Length; i++)
            {
                MonsterCatalog.Entry e = catalog.monsters[i];
                if (e == null) continue;
                int index = i + 1;
                Action(p, "BE " + Label(e), () => BecomeMonster(index, Label(e)));
            }
        }
        Action(p, "BACK TO APE", () => BecomeMonster(0, "THE APE"));

        p = AddPage("PLAYERS");
        Toggle(p, "ANONYMOUS", () => GillaAnonymous.On, on =>
        {
            GillaAnonymous.Set(on);
            toast = on ? "ANONYMOUS: YOU'RE " + GillaName.Current.ToUpper() : "BACK TO YOU";
            toastUntil = Time.unscaledTime + 2.2f;
        });
        Toggle(p, "INVISIBLE", () => NetworkApe.InvisibleHere, NetworkApe.SetInvisible);
        Toggle(p, "PLAYER ESP", () => playerEsp, on => { playerEsp = on; if (!on) ClearMarkers(false); });
        Toggle(p, "TRACERS", () => tracers, on => { tracers = on; if (!on) ClearTracers(); });
        Toggle(p, "MONSTER PUNCHES", () => MonsterPlayer.OwnerPunches, on => MonsterPlayer.OwnerPunches = on);
        Action(p, "TP TO PLAYER", TeleportToPlayer);
        Action(p, "HEAL MY ARMS", HealArms);
        Action(p, "SPAWN DUMMY", SpawnDummy, () => GillaDummy.All.Count > 0 ? GillaDummy.All.Count.ToString() : "");
        Action(p, "CLEAR MY DUMMIES", ClearDummies);

        p = AddPage("WALLET");
        Action(p, "+1,000 COINS", () => Give(1000, 0, 0), () => Coins.ArcSwing);
        Action(p, "+10,000 COINS", () => Give(10000, 0, 0), () => Coins.ArcSwing);
        Action(p, "+100 BOLTS", () => Give(0, 100, 0), () => Coins.PhaseOutline);
        Action(p, "+1,000 BOLTS", () => Give(0, 1000, 0), () => Coins.PhaseOutline);
        Action(p, "+1,000 XP", () => Give(0, 0, 1000), () => "LEVEL " + GillaLevel.Level.ToString());
        Action(p, "+10,000 XP", () => Give(0, 0, 10000), () => "LEVEL " + GillaLevel.Level.ToString());
        Action(p, "+10,000 BOLTS", () => Give(0, 10000, 0), () => Coins.PhaseOutline);
        Action(p, "LEVEL 200", () => GiveLevel(200), () => "LEVEL " + GillaLevel.Level.ToString());

        p = AddPage("ROOM");
        // RECOVERY: unsure — the build shows a NetworkBootstrap string the project has no match for; RoomLabel used.
        Action(p, "JOIN PUBLIC ROOM", () => Join(null, ""), () => Net != null ? Net.RoomLabel : "");
        Action(p, "REJOIN THIS ROOM", Rejoin);
        Action(p, "REGULAR LOBBY", () => Join(NetworkBootstrap.Lobby.Regular, ""));
        Action(p, "MONSTER LOBBY", () => Join(NetworkBootstrap.Lobby.Monster, ""));
        Action(p, "SPLASH LOBBY", () => Join(NetworkBootstrap.Lobby.Splash, ""));

        p = AddPage("MENU");
        Setting(p, "SITS", () => PlaceNames[(int)place], () =>
        {
            place = (Place)(((int)place + 1) % PlaceNames.Length);
            SavePlacement();
        });
        Setting(p, "SIZE", () => Mathf.RoundToInt(sizeM * 100f).ToString() + " CM", () =>
        {
            sizeM = Cycle(sizeM, 0.18f, 0.34f, 0.02f);
            SavePlacement();
        });
        Setting(p, "UP / DOWN", () => Cm(upM), () =>
        {
            upM = Cycle(upM, -0.08f, 0.12f, 0.02f);
            SavePlacement();
        });
        Setting(p, "OFF THE PALM", () => Cm(outM), () =>
        {
            outM = Cycle(outM, 0.02f, 0.12f, 0.01f);
            SavePlacement();
        });
        Setting(p, "TURN", () => Mathf.RoundToInt(turnDeg).ToString() + "\u00B0", () =>
        {
            turnDeg = Mathf.Repeat(turnDeg + 15f, 360f);
            SavePlacement();
        });
        Setting(p, "FLY SPEED", () => flySpeed.ToString("0") + " M/S", () =>
        {
            flySpeed = Cycle(flySpeed, 5f, 25f, 2f);
            SavePlacement();
        });
        Action(p, "TURN EVERYTHING OFF", () =>
        {
            AllMods(false);
            toast = "EVERYTHING OFF";
            toastUntil = Time.unscaledTime + 2.2f;
        });

        // Seven rows a page: a longer page becomes "TITLE 1/2", "TITLE 2/2", ...
        List<Page> split = new List<Page>();
        foreach (Page src in pages)
        {
            int n = (int)Math.Ceiling(src.items.Count / 7d);
            if (n < 1) n = 1;
            for (int k = 0; k < n; k++)
            {
                Page part = new Page();
                part.title = n > 1 ? string.Format("{0} {1}/{2}", src.title, k + 1, n) : src.title;
                int end = Mathf.Min(k * 7 + 7, src.items.Count);
                for (int index = k * 7; index < end; index++) part.items.Add(src.items[index]);
                split.Add(part);
            }
        }
        pages.Clear();
        pages.AddRange(split);
    }

    // The TRAVEL / OP MODS gravity toggles: a new mode, applied only when it changes.
    private void GravityTo(int mode)
    {
        if (gravityMode == mode) return;
        gravityMode = mode;
        ApplyGravity();
    }

    private void SizePage()
    {
        pages.Add(SizeItems(kind != Kind.Owner));
    }

    // SIZE: the sold sizes ("0.5x Size") on a sold board, the owner's named sizes ("TINY   0.1X") on the owner's.
    private Page SizeItems(bool sold)
    {
        Page p = new Page();
        p.title = "SIZE";
        List<ValueTuple<string, float>> sizes = new List<ValueTuple<string, float>>();
        if (sold)
        {
            foreach (float s in SoldSizes)
                sizes.Add((s.ToString("0.##", CultureInfo.InvariantCulture) + "x Size", s));
        }
        else
        {
            sizes.AddRange(OwnerSizes);
        }
        foreach (ValueTuple<string, float> t in sizes)
        {
            string label = t.Item1;
            float size = t.Item2;
            Item item = new Item();
            item.label = sold ? label : label + "   " + size.ToString("0.##") + "X";
            item.on = () => Mathf.Abs(MonsterPlayer.ApeSize - size) < 0.001f;
            item.press = () => PickSize(label, size, sold);
            p.items.Add(item);
        }
        return p;
    }

    // SizeItems' press (the build's <>c__DisplayClass194_1.<SizeItems>b__1).
    private void PickSize(string label, float size, bool sold)
    {
        if (MonsterPlayer.Local == null) return;
        string text;
        if (MonsterPlayer.IsMonster && !Owners)
        {
            text = "NOT WHILE YOU'RE A MONSTER";
        }
        else if (MonsterPlayer.Local.SetApeSize(size, true))
        {
            if (size == 1f) text = "NORMAL SIZE";
            else if (sold) text = size.ToString("0.##", CultureInfo.InvariantCulture) + "X SIZE";
            else text = label + "  " + size.ToString("0.##") + "X";
        }
        else
        {
            text = "NO ROOM FOR THAT HERE";
        }
        Toast(text);
    }

    private void OpPage()
    {
        pages.Add(OpItems());
    }

    private Page OpItems()
    {
        Page p = new Page();
        p.title = "OP MODS";
        Toggle(p, "Fly", () => fly, on => fly = on);
        Toggle(p, "Fast Fly", () => fastFly, on => fastFly = on);
        Toggle(p, "Speed Boost", () => speed, on => { speed = on; ApplyJump(); });
        Toggle(p, "Super Jump", () => superJumpOn, on => { superJumpOn = on; ApplyJump(); });
        Toggle(p, "Platforms", () => platforms, SetPlatforms);
        Toggle(p, "Long Arms", () => longArms, SetLongArms);
        Toggle(p, "Low Gravity", () => gravityMode == 1, on => GravityTo(on ? 1 : 0));
        Toggle(p, "No Gravity", () => gravityMode == 2, on => GravityTo(on ? 2 : 0));
        Toggle(p, "Hover", () => hover, on => hover = on);
        Toggle(p, "Upside Down Gravity", () => gravityMode == 3, on => GravityTo(on ? 3 : 0));
        return p;
    }

    private Page PunchItems()
    {
        Page p = new Page();
        p.title = "PUNCH";
        Toggle(p, "Punching", () => MonsterPlayer.MenuPunches, on => GillaMenuPunching.On = on);
        return p;
    }

    private static string Label(MonsterCatalog.Entry e)
    {
        string s = string.IsNullOrEmpty(e.label) ? e.name : e.label;
        return s.ToUpper();
    }

    private static string Cm(float m)
    {
        int cm = Mathf.RoundToInt(m * 100f);
        return (m >= 0f ? "+" : "") + cm.ToString() + " CM";
    }

    private static float Cycle(float v, float min, float max, float step)
    {
        float n = v + step;
        return n <= max + 0.0001f ? n : min;
    }

    private Page AddPage(string title)
    {
        Page p = new Page();
        p.title = title;
        pages.Add(p);
        return p;
    }

    private void Toggle(Page p, string label, Func<bool> on, Action<bool> set)
    {
        Item item = new Item();
        item.label = label;
        item.on = on;
        item.press = () => Flip(label, on, set);
        p.items.Add(item);
    }

    // Toggle's press (the build's <>c__DisplayClass207_0.<Toggle>b__0): flip it, then say so, with a hint.
    private void Flip(string label, Func<bool> on, Action<bool> set)
    {
        set(!on());
        string name = Clean(label).ToUpperInvariant();
        bool flying = name == "FLY" || name == "FAST FLY";
        string state = on() ? " ON" : " OFF";
        string hint;
        if (flying && on()) hint = " - HOLD THE RIGHT TRIGGER";
        else if (on() && name == "PLATFORMS") hint = " - HOLD A GRIP";
        else if (on() && name == "PUNCHING")
        {
            if (MonsterPlayer.FistsOffInSpawn) hint = " - PAST THE GLASS";
            else if (MonsterPlayer.FistsOffInShop) hint = " - OUTSIDE THE SHOP";
            else hint = " - MAKE A FIST";
        }
        else hint = "";
        Toast(name + state + hint);
    }

    private void Action(Page p, string label, Action press, Func<string> value = null)
    {
        Item item = new Item();
        item.label = label;
        item.press = press;
        item.value = value;
        p.items.Add(item);
    }

    private void Held(Page p, string label, Action press)
    {
        Item item = new Item();
        item.label = label;
        item.press = press;
        item.repeats = true;
        p.items.Add(item);
    }

    private static void Setting(Page p, string label, Func<string> value, Action press)
    {
        Item item = new Item();
        item.label = label;
        item.value = value;
        item.press = press;
        p.items.Add(item);
    }

    // "PLATFORMS  (GRIPS)" -> "PLATFORMS".
    private static string Clean(string label)
    {
        int i = label.IndexOf("  (");
        return i > 0 ? label.Substring(0, i) : label;
    }

    private void Toast(string text)
    {
        toast = text;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    // ---- stand-ins for build classes/fields the project doesn't have yet ----

    private static GillaSpawnables Spawnables()
    {
        return GillaSpawnables.Get();
    }
}
