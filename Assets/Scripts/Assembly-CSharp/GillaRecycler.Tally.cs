// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// The recycler counts what goes in as one batch: the next thing waiting starts it, and everything after it
// that pays the same side (yours, or someone else's) joins it. The counter runs up to the batch's bolts
// (ticking as it goes) and then what's yours is paid in one go (Pay). A held thing (live in a room) is
// counted on the screen but paid later, once the room's sure it's gone (ConfirmPaid).
//
// TUNING: what each thing is worth is not here. It's that thing's GillaItem.coins (see GillaRecycler.cs).
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class GillaRecycler
{
    // What the batch is: the one kind (how many of it), or how many things.
    private string Shown
    {
        get
        {
            if (kinds.Count == 1)
            {
                foreach (KeyValuePair<string, int> kv in kinds)
                {
                    return Many(kv.Key, kv.Value);
                }
            }
            int n = 0;
            foreach (KeyValuePair<string, int> kv in kinds)
            {
                n += kv.Value;
            }
            return n.ToString() + " ITEMS";
        }
    }

    private static string Many(string label, int n)
    {
        if (n < 2)
        {
            return label;
        }
        return label + " X" + n.ToString();
    }

    // The batch's kind there's most of (its icon's logged with it).
    private string Most
    {
        get
        {
            string best = "";
            int bestN = 0;
            foreach (KeyValuePair<string, int> kv in kinds)
            {
                if (kv.Value > bestN)
                {
                    best = kv.Key;
                    bestN = kv.Value;
                }
            }
            return best;
        }
    }

    private void Count(float dt)
    {
        if (shown < 0f)
        {
            if (waiting.Count == 0)
            {
                return;
            }
            // a new batch, begun by the next thing waiting
            (string label, int coins, bool mine, bool held) first = waiting.Dequeue();
            kinds.Clear();
            unpaid.Clear();
            mine = first.mine;
            heldCoins = 0;
            heldShown = 0;
            counted = 0;
            total = 0;
            paidOut = 0;
            paidAt = -1f;
            countedF = 0f;
            Add(first);
            shown = 0f;
            dirty = true;
        }
        // what's after it, paying the same side, joins it
        while (waiting.Count > 0 && waiting.Peek().mine == mine)
        {
            Add(waiting.Dequeue());
            dirty = true;
        }
        shown += dt;
        if (shown >= 1f && counted < total)
        {
            countedF = Mathf.Min(countedF + Mathf.Max((total - countedF) * 2f, 40f) * dt, total);
            int n = Mathf.Max(counted, Mathf.Min(total, Mathf.FloorToInt(countedF) + 1));
            if (n > counted)
            {
                counted = n;
                tickIn -= dt;
                if (tickIn <= 0f && tickSound != null)
                {
                    tickIn = 0.045f;
                    float p = counted * 0.6f / Mathf.Max(total, 1) + 0.8f;
                    Sfx.Play(new AudioClip[] { tickSound }, screen.transform.position, 0.3f, p, p + 0.02f);
                }
            }
        }
        if (shown >= 1f && counted >= total && paidOut < total)
        {
            Pay();
        }
        float hold = waiting.Count > 0 ? 0.9f : 4f;
        if (paidOut >= total && paidAt >= 0f && shown >= paidAt + hold)
        {
            shown = -1f;
            dirty = true;
        }
    }

    // One more thing in the batch.
    private void Add((string label, int coins, bool mine, bool held) thing)
    {
        total += thing.coins;
        int n;
        kinds.TryGetValue(thing.label, out n);
        kinds[thing.label] = n + 1;
        if (thing.held)
        {
            heldCoins += thing.coins;
        }
        else
        {
            unpaid.Add(thing.label);
        }
    }

    // What's yours of the batch (less what's held: that's paid by ConfirmPaid), paid in one go; the quests
    // hear of each thing. The batch logged as one line (kept up to date as it grows).
    private void Pay()
    {
        int wasHeld = heldShown;
        heldShown = heldCoins;
        if (mine)
        {
            int amount = total - paidOut + (wasHeld - heldCoins);
            if (amount >= 1)
            {
                Coins.AddBolts(amount);
                foreach (string label in unpaid)
                {
                    GillaQuests.Report(GillaQuests.Stat.Recycle, 1);
                    if (label == "GOLD BAR")
                    {
                        GillaQuests.Report(GillaQuests.Stat.RecycleGold, 1);
                    }
                    else if (label == "DIAMOND")
                    {
                        GillaQuests.Report(GillaQuests.Stat.RecycleDiamond, 1);
                    }
                }
                GillaQuests.Report(GillaQuests.Stat.RecycleBolts, amount);
            }
        }
        unpaid.Clear();
        (string label, int coins, string icon) line = (Shown, total, Most);
        if (paidOut >= 1 && log.Count >= 1)
        {
            log[0] = line;
        }
        else
        {
            log.Insert(0, line);
        }
        if (log.Count >= 4)
        {
            log.RemoveAt(3);
        }
        paidOut = total;
        paidAt = shown;
        if (Time.time - chimedAt >= 0.8f)
        {
            chimedAt = Time.time;
            Play(coinSound, 0.45f);
            Play(sparkleSound, 0.3f);
        }
        flash = 1f;
        dirty = true;
    }

    // The held things' bolts, paid once their room's been sure for a while they've gone (a few seconds past
    // its timeout); dropped if the room went first, or someone else took the thing over.
    private static void ConfirmPaid()
    {
        for (int i = confirming.Count - 1; i >= 0; i--)
        {
            Paying p = confirming[i];
            if (p.runner == null || !p.runner.IsRunning)
            {
                Debug.LogWarning("[GillaRecycler] " + p.label + " not paid: its room went before it was sure it had gone from it");
                confirming.RemoveAt(i);
                continue;
            }
            if (p.net != null && p.net.Live && (p.net.Object == null || !p.net.Object.HasStateAuthority || p.net.Swallows != p.eats))
            {
                Debug.LogWarning("[GillaRecycler] " + p.label + " not paid: another player took it over before it was out of the room");
                confirming.RemoveAt(i);
                continue;
            }
            if (GillaRoomWord.CameBack(p.runner))
            {
                // the room went quiet and came back: sure again from now
                p.fromTick = p.runner.LatestServerTick.Raw;
            }
        }
        while (confirming.Count > 0)
        {
            Paying p = confirming[0];
            if ((p.runner.LatestServerTick.Raw - p.fromTick) * p.runner.DeltaTime < GillaRoomWord.Sure(p.runner))
            {
                break;
            }
            confirming.RemoveAt(0);
            Coins.AddBolts(p.coins);
            GillaQuests.Report(GillaQuests.Stat.Recycle, 1);
            if (p.label == "GOLD BAR")
            {
                GillaQuests.Report(GillaQuests.Stat.RecycleGold, 1);
            }
            else if (p.label == "DIAMOND")
            {
                GillaQuests.Report(GillaQuests.Stat.RecycleDiamond, 1);
            }
            GillaQuests.Report(GillaQuests.Stat.RecycleBolts, p.coins);
        }
    }

    // The rollers' grind, while anything's going down (another clip each time), eased off after.
    private void Grind()
    {
        if (grind == null || grind.Length == 0 || mouth == null)
        {
            return;
        }
        bool busy = going.Count > 0 || eating.Count > 0;
        if (grinding == null)
        {
            if (!busy)
            {
                return;
            }
            GameObject go = new GameObject("Grind");
            go.transform.SetParent(transform, false);
            go.transform.position = mouth.position;
            grinding = go.AddComponent<AudioSource>();
            GillaAudioVolume.Route(grinding);
            grinding.playOnAwake = false;
            grinding.spatialBlend = 1f;
            grinding.minDistance = 1f;
            grinding.maxDistance = 18f;
            grinding.rolloffMode = AudioRolloffMode.Linear;
            grinding.dopplerLevel = 0f;
        }
        if (busy && !grinding.isPlaying && GillaBackroomsSwitch.OnYourSide(mouth.position))
        {
            if (grindClip >= 0 && grind.Length >= 2)
            {
                grindClip = (grindClip + Random.Range(0, grind.Length - 1) + 1) % grind.Length;
            }
            else
            {
                grindClip = Random.Range(0, grind.Length);
            }
            grinding.clip = grind[grindClip];
            grinding.pitch = Random.Range(0.9f, 1.05f);
            grinding.volume = 0.4f;
            grinding.Play();
        }
        if (!grinding.isPlaying)
        {
            return;
        }
        if (busy)
        {
            grinding.volume = 0.4f;
            return;
        }
        grinding.volume = Mathf.Clamp01(work) * 0.4f;
        if (work < 0.03f)
        {
            grinding.Stop();
        }
    }
}
