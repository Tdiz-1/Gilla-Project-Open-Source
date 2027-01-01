// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: the grapple hook and its prongs (#185-#233). Methods are in the build's order (#n = the method's place in the build's list).
// The GRAPPLE monster's hook (GrappleHook) is fired from the right hand. A swept shot that meets an ape or a dummy
// either catches it (trigger held: it's hung on the hook and reeled in) or stabs it and bounces off (trigger let go).
// A shot into the head kills: with the trigger held the dead body comes back on the hook. Every hit gashes the body:
// the hub's cut (HookCut) plus up to eight prong cuts (ProngCut), packed four to a word (ProngWord / ProngsOf) for the
// RPC. With the hook anchored in a wall and the trigger held you're zipped to it, then hung from it on a rope.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #185: the hook of the monster you wear (null: you aren't playing GRAPPLE). GrappleHook.Of(NetworkApe.Local) and
    // GrappleHook.Yours read this in the build.
    public GrappleHook Hook => hook;

    // #186
    public bool OnHook => hooked;

    // #187: a dead body is on the hook.
    public bool BodyOnHook => hooked && hookBody;

    // #200: being zipped to where the hook is anchored.
    public bool HookPulling => pulling && zipping;

    // #201: hung from where the hook is anchored.
    public bool HookHanging => pulling && !zipping;

    // #202
    public float HookRope => rope;

    // #203: once a frame: follow the worn monster's hook, let go of the head-killed ape once it's dropped, keep the
    // right hand gripping while something is on the hook.
    private void HookGrips()
    {
        if (worn != hookOf)
        {
            hookOf = worn;
            hook = GrappleHook.On(worn);
            hooked = false;
            hookBody = false;
            pulling = false;
            headKilled = null;
            HookStabs = 0;
            Hooks = 0;
            HookJabs = 0;
            HookHeadKills = 0;
        }
        if (hook == null || !hook.Has) return;
        if (headKilled != null)
        {
            bool forget;
            if (headKilled.SaidNotHeld(headKillAt) && headKilled.LastCatchSeen == headKillSeen)
            {
                if (headKilled.drawn != null) headKilled.drawn.Slip();
                if (hookBody && deadBody[1] == headKilled.owner) deadBody[1] = -1;
                forget = true;
            }
            else
            {
                forget = Time.time > headKillAt + heldDeadFor + 1f;
            }
            if (forget) headKilled = null;
        }
        if (hooked && !HookHolds())
        {
            hooked = false;
            hookBody = false;
            hook.LetGo();
        }
        gripR = hooked && hook.Holds;
    }

    // #204: a transform at the hook's point (what a head-killed ape's drawn copy hangs from).
    private Transform HookLeft()
    {
        if (hookLeft == null) hookLeft = new GameObject("GrappleLeft").transform;
        hookLeft.SetPositionAndRotation(hook.Point.position, hook.Point.rotation);
        return hookLeft;
    }

    // #205: something is still on the hook (in the right hand), or a dead body is on it or still to come.
    private bool HookHolds()
    {
        if ((held != null || heldDummy != null) && heldRight) return true;
        if ((second != null || secondDummy != null) && secondRight) return true;
        if (!hookBody) return false;
        if (deadBody[1] >= 0) return true;
        return bodyOf[1] >= 0;
    }

    // #206
    private void HookOut()
    {
        HookShot();
        HookPull();
    }

    // #207: the hook's swept shot this frame: what it meets is caught on it, or stabbed (and killed, in the head).
    private void HookShot()
    {
        if (hook == null || !hook.Has) return;
        if (hooked)
        {
            throwR = hook.LetGoSpeed;
            return;
        }
        if (held != null || heldDummy != null || HasSecond) return;
        if (!hook.Swept(out Vector3 from, out Vector3 to)) return;
        if (!HookInto(from, to, out NetworkApe who, out GillaDummy dummy, out GoreSection section, out Vector3 point, out Vector3 hit)) return;
        if (who != null && NetworkApe.Local == null) return;
        GillaWounds w = GillaWounds.On(who != null ? who.tearing : dummy.tearing);
        Vector3 inAt = HookIn(w, section, hit, to - from, out HookCut cut);
        bool kills = HookKills(section, cut);
        bool reels = false;
        if (kills)
        {
            if (hook.Holds)
            {
                hook.AwaitBody(inAt, heldDeadFor, true);
                reels = true;
            }
            else
            {
                hook.Bounce(inAt, true);
            }
        }
        else if (hook.Holds)
        {
            // Caught on the hook.
            Quaternion bodyTurn = who != null ? who.tearing.transform.rotation : dummy.BodyTurn;
            Vector3 eyes = who != null ? who.head.position
                : (dummy.head != null ? dummy.head.position : dummy.Middle + Vector3.up * 0.36f);
            if (who != null && who.Limp != null && who.Limp.IsDown && who.AvatarDriver != null)
            {
                // a limp ape is hung by its spine: the body as that lies, and its eyes from it
                bodyTurn = who.AvatarDriver.BodyBySpine;
                eyes = who.AvatarDriver.EyesBySpine(bodyTurn);
            }
            hook.Catch(who != null ? (UnityEngine.Object)who : dummy, inAt, true);
            Quaternion caught = hook.Caught;
            Gash(who, dummy, w, cut, hit, inAt, hook.Turn);
            Vector3 eyesFromPoint = eyes - inAt;
            if (who != null)
            {
                who.RPC_Hook(NetworkApe.Local.Owner, eyesFromPoint, caught, bodyTurn, who.CatchSeen());
                if (who.drawn != null) who.drawn.Take(hook.Point, eyesFromPoint, caught, bodyTurn);
                held = who;
            }
            else
            {
                dummy.Hook(You, eyesFromPoint);
                heldDummy = dummy;
            }
            hooked = true;
            heldRight = true;
            heldSince = Time.time;
            swung = Vector3.zero;
            Hooks++;
            ripping = false;
            gripR = true;
            LastHookPart = section;
            LastHook = string.Format("{0} {1} at {2}, {3:0.00} m out, {4:0} cm in",
                (who != null ? (UnityEngine.Object)who : dummy).name, section, hit.ToString("F2"),
                (hit - hook.Muzzle).magnitude, (inAt - hit).magnitude * 100f);
            Buzz(XRNode.RightHand, 1f, 0.2f);
            return;
        }
        else
        {
            hook.Bounce(inAt, false);
        }

        // Stabbed (and bounced off), or killed through the head.
        Gash(who, dummy, w, cut, hit, inAt, hook.Turn);
        if (kills)
        {
            HookKill(who, dummy, reels, inAt);
            HookHeadKills++;
            if (reels)
            {
                ExpectBody(who != null ? who.owner : dummy.BodyId, true);
                gripR = true;
                hooked = true;
                hookBody = true;
            }
        }
        else
        {
            HookStabs++;
        }
        LastHookPart = section;
        string said = string.Format("{0} {1} at {2}, {3:0.00} m out, ",
            (who != null ? (UnityEngine.Object)who : dummy).name, section, hit.ToString("F2"), (hit - hook.Muzzle).magnitude);
        string how;
        float amp, seconds;
        if (kills)
        {
            how = "into its head (" + (cut.ok ? cut.section.ToString() : "no gash") + " where its point is): dead"
                + (reels ? ", its body to come back on it" : "");
            amp = 1f;
            seconds = 0.25f;
        }
        else
        {
            how = "the trigger let go";
            amp = 0.6f;
            seconds = 0.12f;
        }
        LastHook = said + how;
        Buzz(XRNode.RightHand, amp, seconds);
    }

    // #208: how far the hook's point goes in where it hit, and the hub's cut along the bone there.
    private Vector3 HookIn(GillaWounds w, GoreSection section, Vector3 hit, Vector3 way, out HookCut cut)
    {
        cut = default;
        float scale = hook.Scale;
        Vector3 dir = way.sqrMagnitude > 1e-10f ? way.normalized : hook.Pointing;
        if (w == null) return hit;
        float s = Mathf.Max(scale, 0.1f);
        // Glancing in: tip the way in toward the skin (30 degrees past along it).
        if (w.Surface(hit, s * 0.1f, out _, out _, out _, out Vector3 normal, out _) && normal.sqrMagnitude > 1e-6f)
        {
            Vector3 n = normal.normalized;
            if (Vector3.Dot(dir, n) > -0.5f)
            {
                dir = Vector3.ProjectOnPlane(dir, n);
                dir = dir.sqrMagnitude > 1e-6f ? (dir.normalized * 0.8660254f - n * 0.5f).normalized : -n;
            }
        }
        // March in for how thick the body is along the way in.
        float step = s * 0.01f;
        float first = -1f, last = -1f;
        for (float t = s * -0.05f; t <= s * 0.8f; t += step) // RECOVERY: unsure -- whether the loop's end is inclusive
        {
            if (w.ShapeOff(hit + dir * t, s * 0.05f, out GoreSection on, out float off) && off <= 0f)
            {
                last = t;
                if (first < -0.5f)
                {
                    first = t;
                    section = on;
                }
            }
            else if (first > -0.5f)
            {
                break;
            }
        }
        float thick = first > -0.5f ? last + step - Mathf.Max(first, 0f) : 0f;
        float depthIn = Mathf.Clamp(thick * 0.55f, s * 0.04f, s * 0.22f);
        Vector3 p = hit + dir * depthIn;
        if (w.ShapeOff(p, s * 0.05f, out GoreSection deep, out float deepOff) && deepOff <= 0f) section = deep;
        string bone = w.SawBone(section, p);
        if (!w.HasBone(bone)) return p;
        Vector3 a = w.OnBody(bone, p);
        Vector3 b = w.OnBody(bone, p + dir * 0.05f);
        Vector3 bw = b - a;
        float len = bw.magnitude;
        if (len < 1e-7f) return p;
        float k = 0.05f / len;
        float hub = hook.HubRadius * hook.gashOfHub;
        float r0 = thick > 0f ? Mathf.Min(hub, thick * 0.4f) : hub;
        cut.ok = true;
        cut.section = section;
        cut.way = bw / len;
        cut.depth = Mathf.Clamp(depthIn / k, 0f, 0.6f);
        cut.entry = a - cut.way * cut.depth;
        cut.radius = Mathf.Clamp(r0 / k, 0.006f, 0.1f);
        cut.taper = 1.2f;
        cut.thick = Mathf.Clamp(Mathf.Max(thick / k, cut.depth), 0.01f, 0.6f);
        return p;
    }

    // #209: carve the hub's cut and the prongs' cuts, here and for everyone (an ape by RPC, a dummy by its own call).
    private void Gash(NetworkApe who, GillaDummy d, GillaWounds w, in HookCut cut, Vector3 hit, Vector3 at, Quaternion turn)
    {
        hook.StabSound(hit);
        prongCutCount = 0;
        if (!cut.ok || w == null) return;
        w.Carve(0, cut.section, cut.entry, cut.way, cut.radius, cut.taper, cut.depth, true, true);
        hook.Gashed(w, cut.section, cut.entry, cut.way);
        bool sent = false;
        if (who != null && who.Object != null && who.Object.Runner && who.Object.Runner.Exists(who.Object))
        {
            who.RPC_HookGash((byte)cut.section, cut.entry, cut.way, cut.radius, cut.taper, cut.thick, cut.depth);
            sent = true;
        }
        else if (who == null && d != null)
        {
            d.HookGash(cut.section, cut.entry, cut.way, cut.radius, cut.taper, cut.thick, cut.depth);
        }
        prongCutCount = ProngCuts(w, at, turn, cut);
        if (prongCutCount < 1) return;
        for (int i = 0; i < prongCutCount; i++)
        {
            ProngCut c = prongCuts[i];
            ProngGash(w, c.section, c.entry, c.way, c.radius, c.depth, c.wide);
            hook.ProngGashed(w, c.section, c.entry, c.way, c.comesOut);
        }
        for (int first = 0; first < prongCutCount; first += 4)
        {
            int parts = ProngWord(first, wordA, wordB, wordC);
            if (sent)
            {
                who.RPC_HookProngs(parts, wordA[0], wordB[0], wordC[0], wordA[1], wordB[1], wordC[1],
                    wordA[2], wordB[2], wordC[2], wordA[3], wordB[3], wordC[3]);
            }
            else if (who == null && d != null)
            {
                d.HookProngs(parts, wordA[0], wordB[0], wordC[0], wordA[1], wordB[1], wordC[1],
                    wordA[2], wordB[2], wordC[2], wordA[3], wordB[3], wordC[3]);
            }
        }
    }

    // #210: the shot went into the head (where it hit, or where its point ended up).
    private static bool HookKills(GoreSection section, in HookCut cut)
    {
        if (section == GoreSection.Head) return true;
        if (!cut.ok) return false;
        return cut.section == GoreSection.Head;
    }

    // #211: a head kill: the ape's drawn copy hangs off the hook a while (heldDeadFor), the kill is said to everyone.
    private void HookKill(NetworkApe who, GillaDummy d, bool reels, Vector3 inAt)
    {
        headKilled = who;
        if (who != null)
        {
            headKillAt = Time.time;
            headKillSeen = who.CatchSeen();
            if (who.drawn != null && who.head != null)
            {
                Transform left = HookLeft();
                left.position = inAt;
                who.drawn.Take(left, who.head.position - inAt);
                who.drawn.Take(left, heldDeadFor);
            }
            if (who.Object != null && who.Object.Runner && who.Object.Runner.Exists(who.Object))
                who.RPC_HookKill(reels, headKillSeen);
        }
        else if (d != null)
        {
            d.HookKill(You, reels);
        }
        Buzz(XRNode.LeftHand, 0.5f, 0.15f);
    }

    // #212
    public int ProngCutCount => prongCutCount;

    // #213
    public ProngCut ProngCutOf(int i)
    {
        return prongCuts[Mathf.Clamp(i, 0, 7)];
    }

    // #214: each prong's cuts: where its line from base to tip goes in or out of the skin (at most two a prong,
    // eight in all), each cut along the bone there.
    private int ProngCuts(GillaWounds w, Vector3 at, Quaternion turn, in HookCut hub)
    {
        int count = 0;
        if (w == null || !hub.ok || hook == null || !hook.Has) return 0;
        float s = Mathf.Max(hook.Scale, 0.1f);
        float step = s * 0.015f;
        float reach = s * 0.14f;
        float deep = s * -0.1f;
        for (int i = 0; i < 4 && count < 8; i++)
        {
            hook.Prong(i, at, turn, out Vector3 from, out Vector3 to, out Vector3 wide);
            Vector3 line = to - from;
            float len = line.magnitude;
            if (len < 0.0001f) continue;
            Vector3 dir = line / len;
            // Where the line crosses the skin (bisected), and which way.
            bool was = UnderSkin(w, from, s);
            int n = 0;
            float before = 0f;
            for (int k = 1; ; k++)
            {
                float t = Mathf.Min(step * k, len);
                bool now = UnderSkin(w, from + dir * t, s);
                if (now != was)
                {
                    float lo = before, hi = t;
                    for (int b = 0; b < 6; b++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (UnderSkin(w, from + dir * mid, s) != was) hi = mid;
                        else lo = mid;
                    }
                    if (n < crossAt.Length)
                    {
                        crossAt[n] = (lo + hi) * 0.5f;
                        crossOut[n] = was;
                        n++;
                    }
                }
                was = now;
                before = t;
                if (t >= len) break;
            }
            if (n < 1 || count > 7) continue;
            int made = 0;
            for (int j = 0; j < n && made < 2 && count < 8; j++)
            {
                float cross = crossAt[j];
                bool comesOut = crossOut[j];
                float thick;
                Vector3 wayIn;
                if (comesOut)
                {
                    thick = cross - (j == 0 ? 0f : crossAt[j - 1]);
                    wayIn = -dir;
                }
                else
                {
                    thick = (j + 1 < n ? crossAt[j + 1] : len) - cross;
                    wayIn = dir;
                }
                Vector3 p = from + dir * cross;
                if (!w.Surface(p, reach, out GoreSection section, out _, out _, out _, out _)) continue;
                if (w.ShapeOff(p, reach, out _, out float off) && off < deep) continue;
                string bone = w.SawBone(section, p);
                if (!w.HasBone(bone)) continue;
                Vector3 a = w.OnBody(bone, p);
                Vector3 bw = w.OnBody(bone, p + wayIn * 0.05f) - a;
                float blen = bw.magnitude;
                if (blen < 1e-7f) continue;
                Vector3 flat = Vector3.ProjectOnPlane(wide, wayIn);
                Vector3 way = bw / blen;
                Vector3 side;
                if (flat.sqrMagnitude > 1e-8f)
                {
                    side = w.OnBody(bone, p + flat.normalized * 0.05f) - a;
                    side = Vector3.ProjectOnPlane(side, way);
                }
                else
                {
                    side = Vector3.zero;
                }
                float k5 = 0.05f / blen;
                ProngCut c = default;
                c.section = section;
                c.entry = a;
                c.way = way;
                c.comesOut = comesOut;
                c.prong = i;
                c.radius = Mathf.Clamp(hub.radius * 0.32f, 0.006f, 0.1f);
                c.depth = Mathf.Clamp(Mathf.Min(thick, hook.Length * 0.08f) / k5, 0.004f, 0.3f);
                c.wide = side.sqrMagnitude > 1e-12f ? side.normalized * (c.radius * 0.8f) : Vector3.zero;
                prongCuts[count] = c;
                count++;
                made++;
            }
        }
        return count;
    }

    // #215: the point is under the skin (deep in the shape, or inside where it meets the surface).
    private static bool UnderSkin(GillaWounds w, Vector3 at, float hs)
    {
        float reach = hs * 0.14f;
        if (!w.ShapeOff(at, reach, out GoreSection section, out float off)) return false;
        if (off < hs * -0.1f) return true;
        if (!w.Surface(at, reach, out section, out _, out _, out _, out float inside)) return false;
        return inside > 0f;
    }

    // #216: carve one prong's cut (two side by side, wide apart, when it's wide).
    public static void ProngGash(GillaWounds w, GoreSection section, Vector3 entry, Vector3 way, float radius, float depth, Vector3 wide)
    {
        if (w == null) return;
        if (wide.sqrMagnitude > 1e-12f)
        {
            w.Carve(0, section, entry - wide, way, radius, 1.2f, depth, true, true);
            w.Carve(0, section, entry + wide, way, radius, 1.2f, depth, true, true);
        }
        else
        {
            w.Carve(0, section, entry, way, radius, 1.2f, depth, true, true);
        }
    }

    // #217: the four prong cuts from first packed into a, b and c; returns their parts word.
    public int ProngWord(int first, Vector4[] a, Vector4[] b, Vector3[] c)
    {
        for (int k = 0; k < 4; k++)
        {
            a[k] = ProngA(first + k);
            b[k] = ProngB(first + k);
            c[k] = ProngC(first + k);
        }
        return ProngParts(first);
    }

    // #218: unpack an RPC's prong cuts into cuts (the sane ones); returns how many.
    public static int ProngsOf(int parts, Vector4 a0, Vector4 b0, Vector3 c0, Vector4 a1, Vector4 b1, Vector3 c1, Vector4 a2, Vector4 b2, Vector3 c2, Vector4 a3, Vector4 b3, Vector3 c3, ProngCut[] cuts)
    {
        int n = 0;
        for (int k = 0; k < 4; k++)
        {
            Vector4 a, b;
            Vector3 c;
            switch (k)
            {
                case 0: a = a0; b = b0; c = c0; break;
                case 1: a = a1; b = b1; c = c1; break;
                case 2: a = a2; b = b2; c = c2; break;
                default: a = a3; b = b3; c = c3; break;
            }
            int nibble = (parts >> (4 * k)) & 15;
            if (nibble == 15) continue;
            if (!ProngSane(nibble, a, b, c, out GoreSection section, out Vector3 entry, out Vector3 way,
                    out float radius, out float depth, out Vector3 wide, out bool comesOut)) continue;
            cuts[n] = new ProngCut
            {
                section = section,
                entry = entry,
                way = way,
                wide = wide,
                radius = radius,
                depth = depth,
                comesOut = comesOut,
                prong = -1
            };
            n++;
        }
        return n;
    }

    // #219: four nibbles (section, comes-out bit) for the cuts from first; 15: none.
    private int ProngParts(int first)
    {
        int parts = 0;
        for (int k = 0; k < 4; k++)
        {
            int i = first + k;
            int part = 15;
            if (i < prongCutCount)
            {
                ProngCut c = prongCuts[i];
                part = ((int)c.section & 7) | ((c.comesOut ? 1 : 0) << 3);
            }
            parts |= part << (4 * k);
        }
        return parts;
    }

    // #220: entry and depth.
    private Vector4 ProngA(int i)
    {
        if (i >= prongCutCount) return Vector4.zero;
        ProngCut c = prongCuts[i];
        return new Vector4(c.entry.x, c.entry.y, c.entry.z, c.depth);
    }

    // #221: way and radius.
    private Vector4 ProngB(int i)
    {
        if (i >= prongCutCount) return Vector4.zero;
        ProngCut c = prongCuts[i];
        return new Vector4(c.way.x, c.way.y, c.way.z, c.radius);
    }

    // #222: wide.
    private Vector3 ProngC(int i)
    {
        if (i >= prongCutCount) return Vector3.zero;
        return prongCuts[i].wide;
    }

    // #223: one packed prong cut, unpacked and checked (false: drop it).
    public static bool ProngSane(int nibble, Vector4 a, Vector4 b, Vector3 c, out GoreSection section, out Vector3 entry, out Vector3 way, out float radius, out float depth, out Vector3 wide, out bool comesOut)
    {
        int part = nibble & 7;
        section = (GoreSection)part;
        comesOut = ((nibble >> 3) & 1) != 0;
        entry = new Vector3(a.x, a.y, a.z);
        way = new Vector3(b.x, b.y, b.z);
        radius = b.w;
        depth = a.w;
        wide = c;
        if (part > 3) return false;
        if (!NetworkApe.Sane(entry)) return false;
        if (entry.sqrMagnitude > 100f) return false;
        if (!NetworkApe.Sane(way)) return false;
        float ways = way.sqrMagnitude;
        if (ways < 0.5f || ways > 2f) return false;
        if (float.IsNaN(radius) || float.IsInfinity(radius)) return false;
        if (float.IsNaN(depth) || float.IsInfinity(depth)) return false;
        if (!NetworkApe.Sane(wide)) return false;
        way.Normalize();
        radius = Mathf.Clamp(radius, 0.006f, 0.1f);
        depth = Mathf.Clamp(depth, 0.004f, 0.3f);
        wide = Vector3.ProjectOnPlane(wide, way);
        wide = Vector3.ClampMagnitude(wide, radius * 0.8f);
        return true;
    }

    // #224
    private string ProngCutsSaid()
    {
        if (prongCutCount == 0) return "none";
        StringBuilder sb = new StringBuilder();
        sb.Append(prongCutCount).Append(':');
        for (int i = 0; i < prongCutCount; i++)
        {
            ProngCut c = prongCuts[i];
            sb.Append(string.Format(" {0} {1} {2:0.000} deep", c.section, c.comesOut ? "out" : "in", c.depth));
        }
        return sb.ToString();
    }

    // #225: the first ape (then dummy) the hook's sweep from..to meets: who, where on it (section, point on the body)
    // and where in the world (hit). Earliest along the sweep wins.
    private bool HookInto(Vector3 from, Vector3 to, out NetworkApe who, out GillaDummy dummy, out GoreSection section, out Vector3 point, out Vector3 hit)
    {
        who = null;
        dummy = null;
        section = GoreSection.Head;
        point = Vector3.zero;
        hit = Vector3.zero;
        float size = Mathf.Max(transform.localScale.x, 0.4f);
        Vector3 sweep = to - from;
        float len = sweep.magnitude;
        float s = Mathf.Max(hook.Scale, 0.1f);
        float big = size > s ? size : s;
        if (len < 1e-5f) return false;
        Vector3 muzzle = hook.Muzzle;
        if (head != null && Walled(head.position, muzzle)) return false;
        int steps = Mathf.Clamp(Mathf.CeilToInt(len / (s * 0.08f)), 1, 24);
        float reachOf = hook.reach;
        float touch = s * 0.3f;
        float ahead = Mathf.Clamp(s * reachOf - (to - muzzle).magnitude, touch, touch + Mathf.Max(s, 1f) * 1.5f);
        float near = big * 2.5f;
        int best = int.MaxValue;

        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a.head == null || a.tearing == null) continue;
            if (HookOff(a.head.position, from, to) > near) continue;
            if (!CanTouch(a, false)) continue;
            if (a.Busy && !a.LetGoHere && !a.DownHere) continue;
            if (a == held || a == second) continue;
            if (IsStacked(a)) continue;
            GillaWounds w = GillaWounds.On(a.tearing);
            if (w == null || best == 0) continue;
            int until = Mathf.Min(steps, best - 1) + 1;
            for (int k = 0; k < until; k++)
            {
                Vector3 p = from + sweep * Mathf.Clamp01(k / (float)steps);
                if (!w.Hit(p, touch, sweep, out GoreSection sec, out Vector3 on)) continue;
                HookNearest(w, from, to, k, steps, touch, ahead, to, ref sec, ref on);
                Vector3 world = w.WorldOn(sec, on);
                if (WalledBut(muzzle, world, a.transform)) continue;
                who = a;
                section = sec;
                point = on;
                hit = world;
                best = k;
                break;
            }
        }

        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || d.tearing == null || !d.tearing.gameObject.activeInHierarchy) continue;
            if (HookOff(d.Middle, from, to) > near) continue;
            if (!d.Standing) continue;
            if (IsStacked(d)) continue;
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null || best < 1) continue;
            int until = Mathf.Min(steps, best - 1) + 1;
            for (int k = 0; k < until; k++)
            {
                Vector3 p = from + sweep * Mathf.Clamp01(k / (float)steps);
                if (!w.Hit(p, touch, sweep, out GoreSection sec, out Vector3 on)) continue;
                HookNearest(w, from, to, k, steps, touch, ahead, to, ref sec, ref on);
                Vector3 world = w.WorldOn(sec, on);
                if (WalledBut(muzzle, world, d.transform)) continue;
                who = null;
                dummy = d;
                section = sec;
                point = on;
                hit = world;
                best = k;
                break;
            }
        }
        return best != int.MaxValue;
    }

    // #226: from the sweep step k that touched, look on (up to ahead) for where the line first goes under the shape
    // (bisected), else where it comes nearest, and take the body's hit there. (way isn't read in the build.)
    private static void HookNearest(GillaWounds w, Vector3 from, Vector3 to, int k, int n, float touch, float ahead, Vector3 way, ref GoreSection s, ref Vector3 p)
    {
        Vector3 step = (to - from) / n;
        float stepLen = step.magnitude;
        if (stepLen < 1e-5f) return;
        int last = k + Mathf.Min(Mathf.CeilToInt(ahead / stepLen), 64);
        if (last < k) return;
        float least = float.MaxValue;
        int at = -1;
        for (int i = k; i <= last; i++)
        {
            Vector3 q = from + step * i;
            if (!w.ShapeOff(q, touch, out _, out float off)) continue;
            if (off <= 0f)
            {
                Vector3 outside = q - step;
                for (int b = 0; b < 5; b++)
                {
                    Vector3 mid = (outside + q) * 0.5f;
                    if (w.ShapeOff(mid, touch, out _, out float midOff) && midOff <= 0f) q = mid;
                    else outside = mid;
                }
                if (w.Hit(q, touch, Vector3.zero, out GoreSection inSec, out Vector3 inP))
                {
                    s = inSec;
                    p = inP;
                }
                return;
            }
            if (off < least)
            {
                least = off;
                at = i;
            }
        }
        if (at < 0) return;
        if (w.Hit(from + step * at, touch, Vector3.zero, out GoreSection nearSec, out Vector3 nearP))
        {
            s = nearSec;
            p = nearP;
        }
    }

    // #227: hook anchored, trigger held: zipped to it fast, then hung from it on a rope (shortened, never paid out).
    private void HookPull()
    {
        if (hook == null || !hook.Has || !hook.Anchored || !hook.Holds || hooked || body == null || body.isKinematic
            || locomotion == null || !locomotion.enabled || locomotion.disableMovement || Time.time < snaredTill)
        {
            pulling = false;
            return;
        }
        float dt = Time.deltaTime;
        float scale = hook.Scale;
        Vector3 off = hook.AnchorAt - hook.Muzzle;
        float dist = off.magnitude;
        if (!pulling || Time.frameCount - pullFrame >= 3)
        {
            pullNear = dist;
            pulling = true;
            zipping = true;
            rope = dist;
            pullNearAt = Time.time;
        }
        pullFrame = Time.frameCount;
        if (dist < 0.001f) return;
        Vector3 dir = off / dist;
        float s = Mathf.Max(scale, 0.1f);
        Vector3 v = body.linearVelocity;
        float along = Vector3.Dot(dir, v);
        if (zipping)
        {
            if (dist < pullNear + s * -0.05f)
            {
                pullNear = dist;
                pullNearAt = Time.time;
            }
            float close = s * 0.9f;
            if (dist > close && Time.time - pullNearAt <= 0.4f)
            {
                float speed = Mathf.Min(s * 11f, s + s + (dist - close) * 6f);
                float step = Mathf.Max(dt, 0.0001f);
                float keep = Mathf.Exp(step * -4f);
                Vector3 side = v - dir * along;
                float now = Mathf.MoveTowards(along, speed, s * 40f * step);
                Vector3 vel = Vector3.ClampMagnitude(side * keep + dir * now, s * 11f * 1.15f);
                if (body.useGravity)
                {
                    float g = 1f;
                    if (ApeSize < 1f && crawling) g = ApeSize;
                    vel -= Physics.gravity * (step * g);
                }
                body.linearVelocity = vel;
                locomotion.HandsFree(0.08f);
                return;
            }
            zipping = false;
            rope = Mathf.Max(dist, s * 0.3f);
        }
        if (locomotion.wasLeftHandTouching || locomotion.wasRightHandTouching)
        {
            rope = Mathf.Max(dist, s * 0.3f);
            return;
        }
        rope = Mathf.Max(Mathf.Min(rope, dist), s * 0.3f);
        if (dist <= rope) return;
        if (along < 0f) v -= dir * along;
        body.linearVelocity = v + dir * Mathf.Min((dist - rope) * 12f, s * 6f);
    }

    // #228: the hook seated in the right hand: it punches.
    private bool HookFist => hook != null && hook.Has && !hook.Out && !hooked;

    // #229: from hand to knuckles (the seated hook's tip, for the right hand).
    private Vector3 Knuckles(bool right)
    {
        if (right && HookFist) return hook.TipAt - hook.Muzzle;
        if (worn != null) return worn.FistFromHand(right);
        return Vector3.zero;
    }

    // #230: a punch landed: a jab, with the seated hook.
    private void HookLanded(bool right, Vector3 at)
    {
        if (!right || !HookFist) return;
        HookJabs++;
        hook.StabSound(at);
    }

    // #231: a swing of the seated hook into a standing dummy stabs it.
    private bool HookStabsDummy(Vector3 real, Vector3 drawn, Vector3 swing, float size)
    {
        if (!HookFist) return false;
        if (head == null) return false;
        float reach = punchReach * size;
        foreach (GillaDummy d in GillaDummy.All)
        {
            if (d == null || !d.Alive || !d.Standing) continue;
            if (d.tearing == null || !d.tearing.gameObject.activeInHierarchy) continue;
            if (IsStacked(d)) continue;
            if ((d.Middle - drawn).sqrMagnitude > 6.25f) continue;
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w == null) continue;
            if (!w.Hit(real, reach, swing, out GoreSection section, out Vector3 point)
                && !w.Hit(drawn, reach, swing, out section, out point)) continue;
            if (WalledBut(head.position, drawn, d.transform)) continue;
            d.Stab(section, point, 0.03f, 17);
            HookLanded(true, w.WorldOn(section, point));
            LastHookPart = section;
            LastHook = string.Format("{0} {1}, the hook swung into it seated", d.name, section);
            return true;
        }
        return false;
    }

    // #232: how far p is from the segment a..b.
    private static float HookOff(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float l2 = ab.sqrMagnitude;
        float t = 0f;
        if (l2 > 1e-10f) t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
        return Vector3.Distance(p, a + ab * t);
    }

    // #233
    public string HookReport()
    {
        if (hook == null) return "no hook";
        object[] args = new object[5];
        args[0] = hook.Report();
        string on;
        if (!hooked) on = "no one";
        else if (held != null) on = held.name;
        else if (heldDummy != null) on = heldDummy.name;
        else if (hookBody)
            on = bodyOf[1] >= 0 ? string.Format("body {0}", bodyOf[1]) : string.Format("body {0} to come", deadBody[1]);
        else on = "?";
        args[1] = on;
        args[2] = Hooks;
        args[3] = HookStabs;
        args[4] = HookJabs;
        string said = string.Format("{0}, on it {1}, hooks {2}, stabs {3}, jabs {4}", args);
        return said + (pulling ? string.Format(", {0} on {1:0.00} m of line", zipping ? "pulled to it" : "hung from it", rope) : "");
    }
}
