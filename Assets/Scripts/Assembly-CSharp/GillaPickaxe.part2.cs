// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL of the newest build), not the original source.
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaPickaxe : NetworkBehaviour
{
    private static void MakeSparks()
    {
        Material material = Resources.Load<Material>("Gilla_PickSpark");
        if (material == null)
        {
            material = Resources.Load<Material>("Gilla_Spark");
        }
        if (material == null)
        {
            return;
        }

        sparks = Particles("PickSparks", material, 300);
        ParticleSystem.MainModule main = sparks.main;
        main.gravityModifier = 1.1f;

        ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
        col.enabled = true;
        Gradient gradient = new Gradient();
        GradientColorKey[] colorKeys = new GradientColorKey[4];
        colorKeys[0] = new GradientColorKey(new Color(1f, 0.97f, 0.86f, 1f), 0f);
        colorKeys[1] = new GradientColorKey(new Color(1f, 0.82f, 0.42f, 1f), 0.25f);
        colorKeys[2] = new GradientColorKey(new Color(1f, 0.5f, 0.12f, 1f), 0.6f);
        colorKeys[3] = new GradientColorKey(new Color(0.7f, 0.18f, 0.02f, 1f), 1f);
        GradientAlphaKey[] alphaKeys = new GradientAlphaKey[3];
        alphaKeys[0] = new GradientAlphaKey(1f, 0f);
        alphaKeys[1] = new GradientAlphaKey(1f, 0.55f);
        alphaKeys[2] = new GradientAlphaKey(0f, 1f);
        gradient.SetKeys(colorKeys, alphaKeys);
        col.color = gradient;

        ParticleSystem.SizeOverLifetimeModule size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));

        ParticleSystem.LimitVelocityOverLifetimeModule limit = sparks.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.drag = 1.6f;

        ParticleSystem.CollisionModule collision = sparks.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.collidesWith = -0x1705;
        collision.bounce = 0.3f;
        collision.dampen = 0.5f;
        collision.lifetimeLoss = 0.35f;

        ParticleSystemRenderer sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>();
        sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        sparkRenderer.velocityScale = 0.016f;
        sparkRenderer.lengthScale = 1.5f;

        flash = Particles("PickFlash", material, 16);
        ParticleSystem.ColorOverLifetimeModule flashCol = flash.colorOverLifetime;
        flashCol.enabled = true;
        Gradient flashGradient = new Gradient();
        GradientColorKey[] flashColors = new GradientColorKey[2];
        flashColors[0] = new GradientColorKey(new Color(1f, 0.95f, 0.8f, 1f), 0f);
        flashColors[1] = new GradientColorKey(new Color(1f, 0.6f, 0.2f, 1f), 1f);
        GradientAlphaKey[] flashAlphas = new GradientAlphaKey[2];
        flashAlphas[0] = new GradientAlphaKey(1f, 0f);
        flashAlphas[1] = new GradientAlphaKey(0f, 1f);
        flashGradient.SetKeys(flashColors, flashAlphas);
        flashCol.color = flashGradient;

        ParticleSystem.SizeOverLifetimeModule flashSize = flash.sizeOverLifetime;
        flashSize.enabled = true;
        flashSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.2f));

        ParticleSystemRenderer flashRenderer = flash.GetComponent<ParticleSystemRenderer>();
        flashRenderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private static ParticleSystem Particles(string name, Material material, int most)
    {
        GameObject go = new GameObject(name);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = most;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }


    // Whether an end landed on anyone along where it went this frame (a few steps along it; a fierce pick's
    // spike a third of the blade back too), and if it did, what it did there.
    private bool Looks(int e, Vector3 from, Vector3 to, Vector3 going, float speed)
    {
        Vector3 d = to - from;
        int steps = Mathf.CeilToInt(d.magnitude / 0.03f);
        if (steps >= 6) steps = 6;
        if (steps <= 1) steps = 1;
        // a fierce pick's long spike: a third of the way back along the blade lands too
        Vector3 back = Vector3.zero;
        float backIn = 0f;
        if (fierce)
        {
            back = -transform.TransformVector((Tip(e) - Base(e)) * 0.3333333f);
            backIn = back.magnitude;
        }
        Landed l;
        for (int i = 0; i < steps; i++)
        {
            Vector3 at = from + d * Mathf.Clamp01((float)(i + 1) / steps);
            if (LandsOn(at, going, out l) && Clear(at))
            {
                return Lands(e, l, at, going, speed, 0f);
            }
            if (fierce && LandsOn(at + back, going, out l) && Clear(at + back))
            {
                return Lands(e, l, at, going, speed, backIn);
            }
        }
        if (OnABody(from, to, out l) && Clear(l.point))
        {
            return Lands(e, l, to, going, speed, 0f);
        }
        return false;
    }

    // Whether nothing's between it (its middle, in your hand) and there: no stabbing through a wall.
    private bool Clear(Vector3 at)
    {
        if (item.Hand < 0)
        {
            return true;
        }
        return !Physics.Linecast(transform.position, at, -5893, QueryTriggerInteraction.Ignore);
    }

    // Whether at is on their skin, coming at it (not drawn out of it), and where on it.
    private static bool OnTheSkin(GillaWounds w, Vector3 at, Vector3 going, float within, out GoreSection s, out Vector3 p)
    {
        p = Vector3.zero;
        s = GoreSection.Head;
        if (w == null)
        {
            return false;
        }
        Vector3 world;
        Vector3 body;
        Vector3 normal;
        float inside;
        if (!w.Surface(at, within, out s, out world, out body, out normal, out inside))
        {
            return false;
        }
        // RECOVERY: unsure — the build compares going with the surface's normal (a sign test the decompile
        // half lost): going away from the skin isn't landing on it.
        if (Vector3.Dot(going, normal) >= 0f)
        {
            s = GoreSection.Head;
            return false;
        }
        p = w.NearestSkin(s, body);
        return true;
    }

    private bool LandsOn(Vector3 at, Vector3 going, out Landed l)
    {
        l = default(Landed);
        KillCam cam = KillCam.Local;
        int most = cam != null ? cam.punchesToKill : 3;
        // players: anyone else's ape, not a monster, not already beaten
        List<NetworkApe> apes = NetworkApe.All;
        for (int i = 0; i < apes.Count; i++)
        {
            NetworkApe a = apes[i];
            if (a == null || a == NetworkApe.Local || a.IsMonster) continue;
            if (a.tearing == null || a.head == null) continue;
            if (most <= a.Punches) continue;
            if (!a.tearing.gameObject.activeInHierarchy) continue;
            if ((a.head.position - at).sqrMagnitude > 9f) continue;
            GoreSection s;
            Vector3 p;
            if (!OnTheSkin(GillaWounds.On(a.tearing), at, going, reach, out s, out p)) continue;
            // the Pickaxe monster's pick only where they may be harmed
            if (fierce && !MayHarm(a)) continue;
            l.into = Into.Player;
            l.id = a.owner;
            l.thing = default(NetworkId);
            l.section = s;
            l.point = p;
            return true;
        }
        // dummies
        List<GillaDummy> dummies = GillaDummy.All;
        for (int i = 0; i < dummies.Count; i++)
        {
            GillaDummy dm = dummies[i];
            if (dm == null || !dm.Alive || dm.tearing == null || dm.head == null) continue;
            if (!dm.tearing.gameObject.activeInHierarchy) continue;
            if ((dm.head.position - at).sqrMagnitude > 9f) continue;
            GoreSection s;
            Vector3 p;
            if (!OnTheSkin(GillaWounds.On(dm.tearing), at, going, reach, out s, out p)) continue;
            l.into = Into.Dummy;
            l.id = dummies.IndexOf(dm);
            l.thing = dm.Object != null && dm.Object.IsValid ? dm.Object.Id : default(NetworkId);
            l.section = s;
            l.point = p;
            return true;
        }
        // monsters
        // RECOVERY: unsure — this part of the build's LandsOn didn't survive the decompile; the old project's
        // monster loop is kept, reading the monster's wounds as FacingAt does (MonsterBrain.Hurt.Wounds).
        List<MonsterBrain> monsters = MonsterBrain.All;
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterBrain m = monsters[i];
            if (m == null || !m.isActiveAndEnabled || m.Hurt == null) continue;
            GillaWounds w = m.Hurt.Wounds;
            if (w == null) continue;
            if ((m.Middle - at).sqrMagnitude > 36f) continue;
            GoreSection s;
            Vector3 p;
            if (!OnTheSkin(w, at, going, reach, out s, out p)) continue;
            l.into = Into.Monster;
            l.id = i;
            l.thing = m.net != null && m.net.Live ? m.net.Object.Id : default(NetworkId);
            l.section = s;
            l.point = p;
            return true;
        }
        return false;
    }

    // Whether it went into a body (a corpse's parts' colliders) between from and to this frame.
    private static bool OnABody(Vector3 from, Vector3 to, out Landed l)
    {
        l = default(Landed);
        Vector3 d = to - from;
        float distance = d.magnitude;
        Vector3 dir = distance > 1e-05f ? d / distance : Vector3.zero;
        List<GillaCorpse> all = GillaCorpse.All;
        for (int i = 0; i < all.Count; i++)
        {
            GillaCorpse corpse = all[i];
            if (corpse == null) continue;
            if ((corpse.MiddleNow - to).sqrMagnitude > 16f) continue;
            for (int part = 0; part != 4; part++)
            {
                if (part != 0 && !corpse.IsOff(part)) continue;
                Transform t = corpse.PartTransform(part);
                if (t == null) continue;
                t.GetComponentsInChildren<Collider>(found);
                for (int k = 0; k < found.Count; k++)
                {
                    Collider c = found[k];
                    if (c == null || !c.enabled) continue;
                    Vector3 p;
                    RaycastHit hit;
                    if (c.Raycast(new Ray(from, dir), out hit, distance))
                    {
                        p = hit.point;
                    }
                    else
                    {
                        if ((c.ClosestPoint(to) - to).sqrMagnitude > 1e-06f) continue;
                        p = to;
                    }
                    l.into = Into.Body;
                    l.id = corpse.Id;
                    l.thing = default(NetworkId);
                    l.section = SectionOf(c.transform);
                    l.point = p;
                    return true;
                }
            }
        }
        return false;
    }

    // Pushed slowly onto a body, point first (going no faster than it): it goes in.
    private bool ComesOnto(int e, Vector3 tip, Vector3 going)
    {
        if (Time.time < againAt)
        {
            return false;
        }
        List<GillaCorpse> all = GillaCorpse.All;
        for (int i = 0; i < all.Count; i++)
        {
            GillaCorpse corpse = all[i];
            if (corpse == null) continue;
            if ((corpse.MiddleNow - tip).sqrMagnitude > 9f) continue;
            for (int part = 0; part != 4; part++)
            {
                if (part != 0 && !corpse.IsOff(part)) continue;
                Transform t = corpse.PartTransform(part);
                if (t == null) continue;
                t.GetComponentsInChildren<Collider>(found);
                for (int k = 0; k < found.Count; k++)
                {
                    Collider c = found[k];
                    if (c == null || !c.enabled) continue;
                    Vector3 p = c.ClosestPoint(tip);
                    if ((p - tip).sqrMagnitude > 0.0009f) continue;
                    // a body flying about isn't pushed onto
                    Vector3 v = Vector3.zero;
                    Rigidbody rb = c.attachedRigidbody;
                    if (rb != null && !rb.isKinematic)
                    {
                        v = rb.GetPointVelocity(tip);
                        if (v.sqrMagnitude >= 4f) continue;
                    }
                    Landed l = default(Landed);
                    l.into = Into.Body;
                    l.id = corpse.Id;
                    l.section = SectionOf(c.transform);
                    l.point = p;
                    Vector3 rel = going - v;
                    return Lands(e, l, tip, rel, rel.magnitude, 0f);
                }
            }
        }
        return false;
    }

    // How fast an ape's head is going (from where it was seen last), kept a moment for each.
    private static Vector3 HeadGoing(NetworkApe a)
    {
        float now = Time.time;
        if (a == null || a.head == null)
        {
            return Vector3.zero;
        }
        Vector3 at = a.head.position;
        (Vector3 at, float when, Vector3 going) h;
        if (!heads.TryGetValue(a, out h))
        {
            if (heads.Count >= 41)
            {
                // forget the apes that are gone
                gone.Clear();
                foreach (NetworkApe k in heads.Keys)
                {
                    if (k == null) gone.Add(k);
                }
                for (int i = 0; i < gone.Count; i++) heads.Remove(gone[i]);
                gone.Clear();
            }
            heads[a] = (at, now, Vector3.zero);
            return Vector3.zero;
        }
        float since = now - h.when;
        if (since < 0.0001f)
        {
            return h.going;
        }
        Vector3 going = since > 0.25f ? Vector3.zero : Vector3.Lerp(h.going, (at - h.at) / since, 0.6f);
        heads[a] = (at, now, going);
        return going;
    }

    // Which part a body's collider is on, by its bone's name.
    private static GoreSection SectionOf(Transform t)
    {
        string name = t.name;
        if (name.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return GoreSection.Head;
        }
        if (name.IndexOf("arm", System.StringComparison.OrdinalIgnoreCase) < 0 &&
            name.IndexOf("hand", System.StringComparison.OrdinalIgnoreCase) < 0)
        {
            return GoreSection.Torso;
        }
        if (name.EndsWith("_R") || name.EndsWith("ArmR"))
        {
            return GoreSection.ArmR;
        }
        return GoreSection.ArmL;
    }

    // It landed (l) going that fast: point first it goes in (as far as how hard it went, and at least
    // already), any other way it's a knock on them (a thrown one bounces off).
    private bool Lands(int e, Landed l, Vector3 at, Vector3 going, float speed, float already)
    {
        Vector3 axis = transform.TransformDirection(Along(e));
        float hard = pushSpeed != hardSpeed ? Mathf.Clamp01((speed - pushSpeed) / (hardSpeed - pushSpeed)) : 1f;
        Vector3 dir = going.sqrMagnitude > 1e-10f ? going.normalized : axis;
        bool thrown = item.Hand < 0;
        float cos = Vector3.Dot(axis, dir);
        bool pointFirst = cos >= inLine;
        Vector3 normal = -dir;
        Vector3 skinNormal;
        if (FacingAt(l, at, out skinNormal))
        {
            normal = skinNormal;
            // RECOVERY: unsure — the build also wants the point to face into the skin there (a 0.3 cosine
            // test against its normal, partly lost); taken as: the point aimed less than that into the skin
            // glances off.
            if (pointFirst && Vector3.Dot(axis, -skinNormal) < 0.3f && Vector3.Dot(dir, -skinNormal) <= 0f)
            {
                pointFirst = false;
            }
        }
        if (!pointFirst)
        {
            if (speed < knockSpeed)
            {
                return false;
            }
            againAt = Time.time + knockAgain;
            if (Live)
            {
                RPC_Knock(at, hard);
            }
            else
            {
                Knock(at, hard);
            }
            if (thrown)
            {
                Bounce(normal);
            }
            return true;
        }
        if (speed < stabSpeed)
        {
            return false;
        }
        float first = Mathf.Lerp(firstIn.x, firstIn.y, hard);
        if (e == Chisel)
        {
            first *= chiselIn;
        }
        if (first <= already)
        {
            first = already;
        }
        if (first > firstIn.y)
        {
            first = firstIn.y;
        }
        if (Live)
        {
            RPC_In((byte)e, (byte)l.into, l.id, l.thing, (byte)l.section, l.point, axis, first, hard);
        }
        else
        {
            In(e, (byte)l.into, l.id, l.thing, (byte)l.section, l.point, axis, first, hard);
        }
        return true;
    }

    // The skin's normal where it landed on them (their copy here).
    private bool FacingAt(Landed l, Vector3 at, out Vector3 normal)
    {
        normal = Vector3.zero;
        GoreSection s;
        Vector3 world;
        Vector3 body;
        float inside;
        GillaWounds w = null;
        if (l.into == Into.Player)
        {
            NetworkApe a = NetworkApe.All.Find(x => x != null && x.owner == l.id);
            if (a != null && a.tearing != null)
            {
                w = GillaWounds.On(a.tearing);
            }
        }
        else if (l.into == Into.Dummy)
        {
            if (l.id >= 0 && l.id < GillaDummy.All.Count)
            {
                GillaDummy d = GillaDummy.All[l.id];
                if (d != null && d.tearing != null)
                {
                    w = GillaWounds.On(d.tearing);
                }
            }
        }
        else if (l.into == Into.Body)
        {
            GillaCorpse c = GillaCorpse.Find(l.id);
            if (c != null)
            {
                return c.Surface(at, 0.3f, out s, out world, out body, out normal, out inside);
            }
            return false;
        }
        else if (l.into == Into.Monster)
        {
            if (l.id >= 0 && l.id < MonsterBrain.All.Count)
            {
                MonsterBrain m = MonsterBrain.All[l.id];
                if (m != null && m.Hurt != null)
                {
                    w = m.Hurt.Wounds;
                }
            }
        }
        if (w == null)
        {
            return false;
        }
        return w.Surface(at, 0.3f, out s, out world, out body, out normal, out inside);
    }

    // A thrown one knocked off them: it bounces back off the skin, slowed.
    private void Bounce(Vector3 skin)
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null || body.isKinematic)
        {
            return;
        }
        Vector3 v = body.linearVelocity;
        float d = Vector3.Dot(v, skin);
        if (d < 0f)
        {
            v += skin * (-2f * d);
        }
        body.linearVelocity = v * 0.3f;
        body.angularVelocity = body.angularVelocity * 0.4f;
    }

    // Drawn along their skin, too slow to go in: a line of blood where the point went (every
    // ScratchStep of the way; a jump further than ScratchJump starts a fresh line). Kept on the skin,
    // not through it.
    private void Scrapes(int e, Vector3 tip)
    {
        Skin s;
        // further to keep a line going than to start one
        if (!OnSkin(tip, ScratchReaches[scraping[e] ? 0 : 1], out s))
        {
            scraping[e] = false;
            return;
        }
        if (s.inside > 0f)
        {
            // RECOVERY: unsure — the build lifts it back out by at most a little (an FMINNM whose other
            // operand was lost); the whole way in, at most ScratchStep, is taken.
            Transform tr = transform;
            tr.position = tr.position + s.normal * Mathf.Min(s.inside, ScratchStep);
        }
        Skin was = scrapedFrom[e];
        if (scraping[e] && s.into == was.into && s.id == was.id && s.section == was.section)
        {
            Vector3 then;
            if (was.corpse != null)
            {
                then = was.corpse.WorldOn(was.section, was.body);
            }
            else if (was.wounds != null)
            {
                then = was.wounds.WorldOn(was.section, was.body);
            }
            else
            {
                scraping[e] = false;
                return;
            }
            float moved = (s.world - then).magnitude;
            if (moved < ScratchStep)
            {
                return;
            }
            scrapedFrom[e] = s;
            if (moved > ScratchJump)
            {
                return;
            }
            if (Live)
            {
                RPC_Scratch((byte)s.into, s.id, s.thing, (byte)s.section, was.body, s.body);
            }
            else
            {
                Scratch((byte)s.into, s.id, s.thing, (byte)s.section, was.body, s.body);
            }
            Buzz(0.22f, 0.04f);
            return;
        }
        scraping[e] = true;
        scrapedFrom[e] = s;
    }
}
