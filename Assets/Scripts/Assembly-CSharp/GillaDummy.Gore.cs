// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaDummy's gore, rebuilt from the decompiled build: what each hurt does once it's arrived (for everyone,
// by the dummy's RPCs; offline, here): punches and stabs open wounds and count towards its death, tears and
// bites take parts off, saws, chops and drills cut into it and through it, crushes squash it, doors cut it in
// two, blasts and rips kill it, a monster eats it. When it dies its body is left as a corpse (GillaCorpse).
//   SawBite / SawThrough: the blade's plane (along) and the slot (middle, way, half) are in the body's own
//   space, as GillaSaw.Bite has them. CutByDoor: the plane's in the world; door is GillaDoor.Code (255: a
//   saw's, no door).
using System;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaDummy : NetworkBehaviour
{
    private const byte SawDoor = 255;

    private void Punched(GoreSection section, Vector3 point, bool counts)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds wounds = WoundsOn(tearing);
        if (wounds == null)
        {
            return;
        }
        if (!counts)
        {
            wounds.AddSoon(section, point, true);
            return;
        }
        wounds.Add(section, point, -1f);
        wounds.Burst(section, point);
        hits++;
        if (KillCam.Local != null && hits >= KillCam.Local.punchesToKill)
        {
            Die(Vector3.zero, false);
        }
    }

    // does: its low bits what it does to it (0 a wound only, 1 counts as a hit, 2 kills it), 16 it bursts,
    // 32 the wound opens a moment later (32 | 16: and bursts then).
    private void Stabbed(GoreSection section, Vector3 point, float radius, byte does)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds wounds = WoundsOn(tearing);
        if (wounds != null)
        {
            if ((does & 32) != 0)
            {
                wounds.AddSoon(section, point, radius, ((does >> 4) & 1) != 0);
            }
            else
            {
                wounds.Add(section, point, radius);
                if ((does & 16) != 0)
                {
                    wounds.Burst(section, point);
                }
            }
        }
        int kind = does & ~48;
        // RECOVERY: unsure: a plain wound (0) is taken not to count as a hit, as the project's had it
        if (kind == 0)
        {
            return;
        }
        hits++;
        if (kind == 2 || (KillCam.Local != null && hits >= KillCam.Local.punchesToKill))
        {
            Die(Vector3.zero, false);
        }
    }

    private void Torn(ApePart part)
    {
        if (mode == Mode.Gone || tearing == null || tearing.IsTorn(part))
        {
            return;
        }
        tearing.Tear(part, Vector3.up * 2f + UnityEngine.Random.insideUnitSphere);
        if (part == ApePart.Head)
        {
            Die(Vector3.zero, false);
        }
    }

    private void BittenOff()
    {
        if (mode == Mode.Gone || tearing == null || tearing.IsTorn(ApePart.Head))
        {
            return;
        }
        NetworkApe.BiteRipSound(head != null ? head.position : transform.position);
        // RECOVERY: unsure: the head's impulse is a static vector the decompiler didn't resolve (taken as up)
        tearing.Tear(ApePart.Head, Vector3.up, 1.5f);
        Die(Vector3.zero, false);
    }

    private void Ripped(PlayerRef by, byte seed, bool plusInRight, Quaternion rotRight, Quaternion rotLeft)
    {
        if (mode == Mode.Gone)
        {
            return;
        }
        Die(Vector3.zero, true);
        GillaCorpse.RipIt(by, BodyId, seed, plusInRight, rotRight, rotLeft, true);
    }

    // Blown apart: the parts the blast took go (with everything else's gore, a moment later), then it dies,
    // and is torn in two when it went apart.
    private void Blown(Vector3 velocity, byte torn, bool apart, byte seed)
    {
        if (mode == Mode.Gone || blown || tearing == null)
        {
            return;
        }
        blown = true;
        int id = BodyId;
        ApePart[] parts = { ApePart.Head, ApePart.ArmL, ApePart.ArmR };
        for (int i = 0; i < parts.Length; i++)
        {
            ApePart part = parts[i];
            if ((NetworkApe.TornBit(part) & torn) == 0)
            {
                continue;
            }
            WoundsLater(() =>
            {
                if (this == null || mode == Mode.Gone || tearing == null || tearing.IsTorn(part))
                {
                    return;
                }
                tearing.Tear(part, velocity * 0.5f + UnityEngine.Random.insideUnitSphere * 2f);
            });
        }
        WoundsLater(() =>
        {
            if (this != null)
            {
                Die(velocity, false);
            }
        });
        if (apart)
        {
            WoundsLater(() => GillaCorpse.RipSoon(id, seed));
        }
    }

    private void EatenBy(MonsterBrain brain)
    {
        if (mode != Mode.Standing || brain == null)
        {
            return;
        }
        mode = Mode.Eaten;
        eater = brain;
        eatenAt = Time.time;
        biteAt = -1f;
        pickFrontSet = false;
        floored = false;
    }

    // The dummy in that monster's jaws, if one is.
    public static GillaDummy InJawsOf(MonsterBrain brain)
    {
        foreach (GillaDummy d in All)
        {
            if (d != null && d.mode == Mode.Eaten && d.eater == brain)
            {
                return d;
            }
        }
        return null;
    }

    // The monster's bite landed: an arm off (arm), or its head (once).
    public static void BittenBy(MonsterBrain brain, bool arm)
    {
        GillaDummy[] dummies = All.ToArray();
        for (int i = 0; i < dummies.Length; i++)
        {
            GillaDummy d = dummies[i];
            if (d == null || d.mode != Mode.Eaten || d.eater != brain)
            {
                continue;
            }
            if (arm)
            {
                if (d.tearing != null && !d.tearing.IsTorn(ApePart.ArmR))
                {
                    d.tearing.Tear(ApePart.ArmR, Vector3.up * 2f);
                }
            }
            else if (d.biteAt < 0f)
            {
                d.biteAt = Time.time;
                if (d.tearing != null && !d.tearing.IsTorn(ApePart.Head))
                {
                    d.tearing.Tear(ApePart.Head, Vector3.up * 2f);
                }
            }
        }
    }

    private void Die(Vector3 velocity, bool quiet = false)
    {
        if (mode == Mode.Gone)
        {
            return;
        }
        mode = Mode.Gone;
        goneAt = Time.time;
        // A kill of it by you (within 10 s of your last hurt) counts toward your smashed dummies.
        if (Runner != null && lastBy == Runner.LocalPlayer && Time.time - lastByAt < 10f)
        {
            NetworkApe.SmashedOne();
        }
        if (tearing != null)
        {
            GillaCorpse corpse = GillaCorpse.Make(tearing, BodyId, NetworkApe.TornMask(tearing), velocity, quiet);
            GillaModeRound round = GillaModeRound.Current;
            if (corpse != null && (round == null || !round.Live || round.Phase != 1))
            {
                corpse.GoIn(GillaCorpse.OutOfHunt);
            }
            tearing.gameObject.SetActive(false);
        }
        All.Remove(this);
    }

    // ---- crushes ---------------------------------------------------------------------------------------
    // Squashed where it was hit (its skin, bones and guts: GillaWounds.Crush), the crunch heard there; it dies
    // once the crush's gore is on it.
    private void CrushedHere(GoreSection section, Vector3 point, Vector3 way)
    {
        if (mode == Mode.Gone || blown || tearing == null)
        {
            return;
        }
        Bursting = true;
        GillaWounds w = WoundsOn(tearing);
        string bone = CrushHammer.BoneOf(section);
        if (w != null)
        {
            w.Crush(section, point, way);
            CrushHammer.Crunch(w.World(bone, point));
        }
        else
        {
            CrushHammer.Crunch(Middle);
        }
        WoundsThenAll(() =>
        {
            if (this != null && mode != Mode.Gone && !blown)
            {
                Die(Vector3.zero, false);
            }
        });
    }

    // ---- saws, chops, drills ---------------------------------------------------------------------------
    private void SawBitten(GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        if (WoundsOn(tearing) == null)
        {
            return;
        }
        GillaSaw.Bite(tearing, section, slot, along, middle, way, half, bleed);
    }

    // Through a part: it comes off cut along the plane once the cut's worked out (flung; the head: it's
    // dead); through its middle, it dies cut in two (as a saw's door cut).
    private void SawnThrough(GoreSection section, GillaRip.Along along, Vector3 fling = default(Vector3))
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        ApePart part;
        if (!GillaSaw.PartOf(section, out part))
        {
            DoorCutHere(9, along.n, along.off, SawDoor);
            return;
        }
        Dismemberment copy = tearing;
        copy.pieceOwner = BodyId;
        GillaSaw.WhenCut(() => copy == null || GillaRip.Ready, () =>
        {
            if (this == null || mode == Mode.Gone || tearing == null)
            {
                return;
            }
            if (tearing.IsTorn(part) && !GillaSaw.Resawable(tearing, part))
            {
                return;
            }
            // flung the way it was going (else up and out a little)
            Vector3 impulse = fling.sqrMagnitude >= 0.00273437f ? fling : along.n * (part == ApePart.Head ? 1f : 1.5f);
            impulse += UnityEngine.Random.insideUnitSphere * 0.8f;
            GillaSaw.CutPart(tearing, part, along, impulse);
            if (part == ApePart.Head)
            {
                Die(Vector3.zero, false);
            }
        });
    }

    // A drill's hole carved in it (AugerDrill.Carve); null when it's gone.
    private GillaWounds Drilled(GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float depth, bool fresh, bool bleed, bool now)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return null;
        }
        return AugerDrill.Carve(tearing, section, slot, entry, way, radius, taper, depth, fresh, bleed, now);
    }

    // Drilled through: an arm comes off along the plane; through its head or body it dies (here: its own
    // drill carved it; elsewhere the hole's carved first).
    private void DrilledThrough(GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, Vector3 normal, float off, Vector3 fling, bool bleed, bool here)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        chopHeldTill = -10f;
        if (((int)section & 254) == 2)
        {
            if (normal.sqrMagnitude + off * off > 0.5f)
            {
                SawnThrough(section, GillaRip.Along.Across(normal, off), fling);
            }
            return;
        }
        if (!here)
        {
            Drilled(section, slot, entry, way, radius, taper, depth, false, bleed, true);
        }
        WoundsThenAll(() =>
        {
            if (this == null || mode == Mode.Gone || blown)
            {
                return;
            }
            Die(Vector3.zero, false);
            GillaCorpse corpse = GillaCorpse.Find(BodyId);
            if (corpse != null)
            {
                corpse.DrillHold(Time.time + 1.2f);
            }
        });
    }

    // ---- door cuts ---------------------------------------------------------------------------------------
    // Cut in two along the plane (dies quietly, then its corpse is cut: GillaCorpse.DoorCut).
    private void DoorCutHere(byte seed, Vector3 normal, float off, byte door)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        int id = BodyId;
        Die(Vector3.zero, true);
        GillaCorpse.DoorCut(id, seed, GillaRip.Along.Across(normal, off), door);
    }

    // ---- hooks and blades ------------------------------------------------------------------------------
    // Killed on a grapple's hook: its holder's hook reels the body in (reels) or bounces off it; it dies once
    // the hook's gore is on it.
    private void HookKilled(PlayerRef by, bool reels)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        if (Live && Runner != null && Runner.LocalPlayer == by)
        {
            GrappleHook hook = HookOf(by);
            Vector3 at = head != null ? head.position : Middle;
            if (hook != null)
            {
                if (reels)
                {
                    hook.AwaitBody(at, 1.5f, true);
                }
                else
                {
                    hook.Bounce(at, true);
                }
            }
        }
        WoundsThenAll(() =>
        {
            if (this != null && mode != Mode.Gone && !blown)
            {
                Die(Vector3.zero, false);
            }
        });
    }

    // A skewer's blade slit it open (in, and out the far side when comesOut); the holder's blades are heard.
    private void SlitOpen(GoreSection section, Vector3 point, Vector3 way, Vector3 wide, bool comesOut, GoreSection outSection, Vector3 outPoint, Vector3 outWay, float thick, PlayerRef by)
    {
        if (mode == Mode.Gone || tearing == null)
        {
            return;
        }
        GillaWounds wounds = WoundsOn(tearing);
        if (wounds != null)
        {
            wounds.Stabbed(section, point, way, wide, comesOut, outSection, outPoint, outWay, GillaWounds.ThroughAfter(thick));
        }
        SkewerBlades blades = BladesOf(by);
        if (blades != null)
        {
            blades.StabSound(comesOut ? outPoint : Middle);
        }
    }

    // ---- GillaWounds ---------------------------------------------------------------------------------
    private static GillaWounds WoundsOn(Dismemberment d)
    {
        return GillaWounds.On(d);
    }

    // Done with everything else's gore this frame (GillaWounds.Later).
    private static void WoundsLater(Action a)
    {
        GillaWounds.Later(a);
    }

    // Once all of the gore that's coming is on (GillaWounds.ThenAll).
    private static void WoundsThenAll(Action a)
    {
        GillaWounds.ThenAll(a);
    }
}
