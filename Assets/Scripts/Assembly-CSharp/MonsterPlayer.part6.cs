// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: biting and XR input (#457-#472). Methods are in the build's order (#n = the method's place in the build's list).
// Biting: only the Rot bites. Hold a trigger (past 0.6, kept past 0.35) with the head of someone in your hands at your
// mouth: it's in your teeth. Chewed for 0.6 s, or pulled away from your mouth by mouthPull, the head comes off.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #457: only the Rot bites.
    private bool Bites => entry != null && entry.name == "Rot";

    // #458: where your mouth is: MouthFromEyes in eye spreads, off your head.
    public Vector3 MouthNow
    {
        get
        {
            float spread = worn != null ? worn.EyeSpread : 0f;
            if (!(spread > 0.0001f))
            {
                // no eyes to go by: an ape's eye spread at your size
                float size = worn != null ? worn.transform.lossyScale.x : transform.localScale.x;
                spread = size * 0.1116f;
            }
            return head.position + head.rotation * (MouthFromEyes * spread);
        }
    }

    // #459: a head in your teeth now.
    public bool BitingNow => bitten != null || bittenDummy != null;

    // #462: each frame you're a biting monster.
    private void Biting()
    {
        // a frame or more without biting: let go of what was in your teeth
        if (Time.frameCount - biteFrame >= 2)
        {
            bitten = null;
            bittenDummy = null;
        }
        biteFrame = Time.frameCount;
        float trigger = BiteTrigger();
        biteHeld = biteHeld ? trigger > 0.35f : trigger > 0.6f;
        if (!biteHeld)
        {
            bitten = null;
            bittenDummy = null;
            return;
        }
        float size = transform.localScale.x;
        Vector3 mouth = MouthNow;
        if (bitten == null && bittenDummy == null)
        {
            TakeBite(mouth, size * mouthReach);
            bitFor = 0f;
            return;
        }
        bitFor += Time.deltaTime;
        Transform headOf;
        if (bitten != null)
        {
            NetworkObject o = bitten.Object;
            if (o == null || !o.Runner || !o.Runner.Exists(o) || bitten.head == null || bitten.IsTorn(ApePart.Head))
            {
                bitten = null;
                return;
            }
            headOf = bitten.head;
        }
        else
        {
            if (!bittenDummy.Alive || bittenDummy.head == null || bittenDummy.IsTorn(ApePart.Head))
            {
                bittenDummy = null;
                return;
            }
            headOf = bittenDummy.head;
        }
        Vector3 headAt = headOf.position;
        float pulled = Vector3.Distance(mouth, headAt) - biteFrom;
        float tearAt = size * mouthPull;
        if (pulled > size * 0.75f + tearAt)
        {
            // pulled right out of your teeth
            bitten = null;
            bittenDummy = null;
            return;
        }
        float k = Mathf.Max(Mathf.Clamp01(pulled / tearAt), Mathf.Clamp01(bitFor / 0.6f));
        if (!chewed && Time.time >= chewAt)
        {
            chewed = true;
            GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
            if (gore != null) Sfx.Play(gore.chewSounds, mouth, 1f, 0.95f, 1.05f);
        }
        if (!spurted && bitFor >= 0.3f)
        {
            spurted = true;
            BiteBlood(headAt, mouth, false);
        }
        if (Time.time >= gnawAt)
        {
            gnawAt = Time.time + 0.12f;
            float amp = Mathf.Clamp01(k) * 0.55f + 0.35f;
            Buzz(XRNode.LeftHand, amp, 0.05f);
            Buzz(XRNode.RightHand, amp, 0.05f);
        }
        if (pulled >= tearAt || bitFor >= 0.6f) BiteOff(mouth);
    }

    // #463: the nearest head (still on, not behind a wall) of someone in your hands, within reach of your mouth.
    private void TakeBite(Vector3 mouth, float reach)
    {
        NetworkApe[] apes = new NetworkApe[] { held, second };
        NetworkApe ape = null;
        float best = reach;
        for (int i = 0; i < apes.Length; i++)
        {
            NetworkApe a = apes[i];
            if (a == null || a.head == null || a.IsTorn(ApePart.Head)) continue;
            float away = Vector3.Distance(a.head.position, mouth);
            if (away >= best) continue;
            if (Walled(head.position, a.head.position)) continue;
            best = away;
            ape = a;
        }
        GillaDummy[] dummies = new GillaDummy[] { heldDummy, secondDummy };
        GillaDummy dummy = null;
        for (int i = 0; i < dummies.Length; i++)
        {
            GillaDummy d = dummies[i];
            if (d == null || !d.Alive || d.head == null || d.IsTorn(ApePart.Head)) continue;
            float away = Vector3.Distance(d.head.position, mouth);
            if (away >= best) continue;
            if (Walled(head.position, d.head.position)) continue;
            best = away;
            ape = null;
            dummy = d;
        }
        if (ape == null && dummy == null) return;
        bitten = ape;
        bittenDummy = dummy;
        biteFrom = best;
        Buzz(XRNode.LeftHand, 0.9f, 0.15f);
        Buzz(XRNode.RightHand, 0.9f, 0.15f);
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        if (gore != null) Sfx.Play(gore.biteSounds, mouth, 1f, 0.94f, 1.06f);
        Vector3 headAt = ape != null ? ape.head.position : dummy.head.position;
        BiteBlood(headAt, mouth, true);
        chewed = false;
        spurted = false;
        chewAt = Time.time + 0.12f;
        gnawAt = Time.time + 0.12f;
    }

    // #464: blood from the bitten head, away from your mouth and down.
    private void BiteBlood(Vector3 head, Vector3 mouth, bool first)
    {
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        Transform at = bitten != null ? bitten.head : (bittenDummy != null ? bittenDummy.head : null);
        if (gore == null || gore.spray == null || at == null) return;
        Vector3 away = head - mouth;
        // RECOVERY: unsure — the build's threshold constant isn't in the dump; taken as 1e-6.
        Vector3 way = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.down;
        way = (way + Vector3.down * (first ? 0.4f : 0.8f)).normalized;
        Blood.Punch(at, way, gore.spray);
    }

    // #465: the head comes off in your teeth: they die (in whichever hand had them).
    private void BiteOff(Vector3 at)
    {
        if (bitten != null)
        {
            NetworkApe a = bitten;
            a.RPC_Bitten();
            if (a == held) HeldDied();
            else if (a == second) AsSecond(HeldDied);
        }
        else if (bittenDummy != null)
        {
            GillaDummy d = bittenDummy;
            d.Bitten();
            if (d == heldDummy) DummyDied(d);
            else if (d == secondDummy) AsSecond(() => DummyDied(d));
        }
        bitten = null;
        bittenDummy = null;
        HeadsBitten = HeadsBitten + 1;
        Buzz(XRNode.LeftHand, 1f, 0.3f);
        Buzz(XRNode.RightHand, 1f, 0.3f);
    }

    // #466: the harder pulled trigger (desktop tests set TestBite).
    private static float BiteTrigger()
    {
        if (TestBite >= 0f) return TestBite;
        return Mathf.Max(TriggerOf(XRNode.LeftHand), TriggerOf(XRNode.RightHand));
    }

    // #467
    private static float TriggerOf(XRNode node)
    {
        return GillaSticks.Trigger(node);
    }

    // #468
    private static bool Grip(XRNode node)
    {
        return GillaSticks.Grip(node) > 0.7f;
    }

    // #469
    private static bool Tracked(XRNode node)
    {
        return GillaSticks.Tracked(node);
    }

    // #470: the control's name for GillaSticks is the usage's name, first letter capital.
    private static bool Button(XRNode node, InputFeatureUsage<bool> usage)
    {
        string name = usage.name;
        // RECOVERY: unsure — the build upper-cases the first letter with a char helper; taken as ToUpperInvariant.
        string control = name.Length >= 1 ? char.ToUpperInvariant(name[0]).ToString() + name.Substring(1) : name;
        return GillaSticks.Button(node, usage, control);
    }

    // #471
    private static Vector2 Stick(XRNode node)
    {
        if (TestStick.HasValue) return GillaSticks.Dead(TestStick.Value, GillaSticks.Deadzone);
        return GillaSticks.Read(node, GillaSticks.Deadzone, true);
    }

    // #472
    private static void Buzz(XRNode node, float amp, float seconds)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid) device.SendHapticImpulse(0, amp, seconds);
    }
}
