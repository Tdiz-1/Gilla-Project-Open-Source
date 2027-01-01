// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A body cut: in two along a plane (DoorCut / FirstHalf / SecondHalf, run by a GillaDoorCut), its wounds from
// punches, crushes, saws, chops and drills (…Bite / …Through), a part sawn off (SawPartNow, PastCut), held still
// on a drill (DrillHold), riding a skewer's blades (HoldOnBlade / PutOnBlades), fed to teeth (IntoTeeth), and the
// small what-it-is-now properties.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using Random = UnityEngine.Random;

public partial class GillaCorpse
{
    // ---- what it is ------------------------------------------------------------------------------------
    public int Id { get; private set; }
    public int Owner { get; private set; }

    // A half of a body (not a live player's body parts).
    public bool IsHalf
    {
        get { return Owner != Id && !live; }
    }

    // A live player's parts (Dismemberment's torn parts kept as a body of theirs).
    public bool HoldsLive
    {
        get { return live; }
    }

    public bool Ripped { get; private set; }
    public float MadeAt { get; private set; }
    public static float LastRipMs { get; private set; }

    public bool OnATimer
    {
        get { return goneAt != float.PositiveInfinity; }
    }

    internal GameObject[] StumpNubs
    {
        get { return stumps; }
    }

    public bool BonesComing
    {
        get { return coming.Count > 0; }
    }

    public bool Chewed { get; internal set; }

    // A live player's parts' body id.
    public static int LiveId(int id)
    {
        return id + 300000;
    }

    // A player's torn parts' body, or else the body itself.
    public static GillaCorpse PartsOf(int id)
    {
        GillaCorpse c = Find(LiveId(id));
        if (c != null)
        {
            return c;
        }
        return Find(id);
    }

    public static int HalfId(int id, int sign)
    {
        return (sign <= 0 ? 200000 : 100000) + id;
    }

    public void GoIn(float seconds)
    {
        goneAt = Time.time + seconds;
    }

    // Kept at least this long more (never sooner than its timer says; not when it has none).
    internal void KeepFor(float seconds)
    {
        if (goneAt == float.PositiveInfinity)
        {
            return;
        }
        float until = Time.time + seconds;
        // RECOVERY: unsure — the compare's branch target is lost; read as "only ever later".
        if (goneAt < until)
        {
            goneAt = until;
        }
    }

    public static int Part(ApePart p)
    {
        return (int)p + 1;
    }

    public bool IsSawn(int i)
    {
        if (i < 0 || i > 31)
        {
            return false;
        }
        return ((sawnParts >> i) & 1) != 0;
    }

    // The plane a part was sawn off on (normal xyz, off w; body space). Zero when it wasn't.
    internal Vector4 CutAcross(ApePart part)
    {
        return cutAcross[(int)part + 1];
    }

    internal Bounds BoxNow
    {
        get { return box != null ? WorldBox() : new Bounds(transform.position, Vector3.one * 0.4f); }
    }

    // Its top (world height): its box's, or a shown renderer's higher.
    internal float TopNow
    {
        get
        {
            float top = BoxNow.max.y;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                float y = r.bounds.max.y;
                if (y > top) top = y;
            }
            return top;
        }
    }

    internal Material BloodMaterial
    {
        get { return blood; }
    }

    internal AudioClip[] TearSounds
    {
        get { return tearSounds; }
    }

    public GillaWounds Punchable
    {
        get { return Sawable; }
    }

    // Its wounds, when it can be cut (whole, not torn, not being torn or chewed).
    public GillaWounds Sawable
    {
        get
        {
            if (IsHalf || Ripped || ripping || Chewed || !Has(0))
            {
                return null;
            }
            return Hurt;
        }
    }

    // It can be sliced now (whole, not being torn, not held back, not chewed).
    internal bool SliceReady
    {
        get
        {
            if (IsHalf || ripping || keptBack)
            {
                return false;
            }
            return !Chewed;
        }
    }

    // ---- cut in two along a plane ----------------------------------------------------------------------
    // The body (id) cut in two along the plane by a door's slab (door: its GillaDoor number), or by a saw through
    // its middle (door 255, seed 9: SawThrough).
    public static void DoorCut(int id, int seed, GillaRip.Along along, byte door)
    {
        GillaCorpse c = Find(id);
        if (c == null || c.IsHalf || c.Ripped || c.ripping || !c.Has(0))
        {
            return;
        }
        // RECOVERY: unsure — the build tests door == 255 and seed == 9 together for the sawn cut.
        bool sawn = door == 255 && seed == 9;
        if (!sawn)
        {
            // near enough the middle: the middle (its cut's made ahead)
            if (Mathf.Abs(along.off) < 0.012f && Mathf.Abs(along.n.x) > 0.985f)
            {
                along = GillaRip.Along.Middle;
            }
            // too many cuts at once: the middle (no meshes to cut)
            if (!along.IsMiddle && (GillaDoorCut.Cutting >= 2 || !GillaDoorCut.MayGoMiddle))
            {
                along = GillaRip.Along.Middle;
            }
        }
        c.ripping = true;
        GillaDoorCut cut = c.gameObject.AddComponent<GillaDoorCut>();
        int s = Mathf.Abs(seed) % 3;
        GillaDoor by = GillaDoor.Number(door);
        cut.Begin(c, s, along, by, sawn);
    }

    // Held still (kinematic, stopped) while it's cut, or let go.
    internal void Pin(bool held)
    {
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
        {
            if (rb == null) continue;
            if (held && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = held;
        }
    }

    // The meshes a cut in two cuts: its shown skins but the arms, the sawn flesh and what it wears.
    internal List<Mesh> CutMeshes()
    {
        List<Mesh> meshes = new List<Mesh>();
        foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (r == null || !r.enabled) continue;
            Mesh m = r.sharedMesh;
            if (m == null) continue;
            if (r.name.EndsWith("ArmL") || r.name.EndsWith("ArmR")) continue;
            if (r.name == "SawnFlesh") continue;
            if (InWorn(r.transform)) continue;
            if (meshes.Contains(r.sharedMesh)) continue;
            if (!GillaRip.Cuttable(r.sharedMesh)) continue;
            meshes.Add(r.sharedMesh);
        }
        return meshes;
    }

    // The first half (the plane's + side), held back unseen till the second.
    internal GillaCorpse FirstHalf(int seed, GillaRip.Along along, out List<ValueTuple<Rigidbody, Vector3, Vector3>> kept)
    {
        kept = null;
        GillaCorpse plus;
        using (HalfMark.Auto())
        {
            plus = MakeHalf(1, seed, Vector3.zero, along);
        }
        if (plus != null)
        {
            kept = plus.KeepBack();
        }
        return plus;
    }

    // The second half: the body's gone, the halves apart (way: the way the slab or blade went through); both
    // halves pinned till the cut lets them go.
    internal GillaCorpse SecondHalf(GillaCorpse plus, List<ValueTuple<Rigidbody, Vector3, Vector3>> kept, int seed, GillaRip.Along along, Vector3 way)
    {
        GillaCorpse minus;
        using (HalfMark.Auto())
        {
            minus = MakeHalf(-1, seed, Vector3.zero, along);
        }
        if (plus != null)
        {
            plus.LetGoOn(kept);
        }
        Apart(plus, minus, way);
        plus.Pin(true);
        if (minus != null)
        {
            minus.Pin(true);
        }
        return minus;
    }

    // The cut didn't happen: its halves dropped, it's as it was.
    internal void CutGivenUp()
    {
        DropHalves();
        ripping = false;
        Pin(false);
    }

    internal void DropHalves()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            GillaCorpse c = All[i];
            if (c == null || c == this) continue;
            if (c.Id == Id + 100000 || c.Id == Id + 200000)
            {
                Gone(i);
            }
        }
    }

    // The halves shown and let go where they are (the cut gave up opening them).
    internal void InTwoAsItIs()
    {
        int[] signs = { 1, -1 };
        for (int k = 0; k < signs.Length; k++)
        {
            GillaCorpse half = Find(HalfId(Id, signs[k]));
            if (half == null) continue;
            half.keptBack = false;
            foreach (Renderer r in half.GetComponentsInChildren<Renderer>())
            {
                r.enabled = true;
            }
            half.Pin(false);
        }
        ripping = false;
    }

    // ---- wounds ----------------------------------------------------------------------------------------
    public static void PunchBite(int id, GoreSection section, Vector3 point)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return;
        }
        w.Add(section, point, -1f);
        w.Burst(section, point);
    }

    public static void Crush(int id, GoreSection section, Vector3 point, Vector3 way)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return;
        }
        w.Crush(section, point, way);
        string bone;
        switch (section)
        {
            case GoreSection.Head: bone = "head"; break;
            case GoreSection.Torso: bone = "spine"; break;
            case GoreSection.ArmL: bone = "upperarm_L"; break;
            default: bone = "upperarm_R"; break;
        }
        CrushHammer.Crunch(w.World(bone, point));
    }

    public static void SawBite(int id, GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return;
        }
        w.Kerf(slot, section, along, middle, way, half, false);
        if (bleed)
        {
            GillaSaw.Spurt(w, section, middle, way, half, c.blood);
        }
    }

    // A chop is a saw's bite.
    public static GillaWounds ChopBite(int id, GoreSection section, int slot, GillaRip.Along along, Vector3 middle, Vector3 way, Vector3 half, bool bleed)
    {
        SawBite(id, section, slot, along, middle, way, half, bleed);
        GillaCorpse c = Find(id);
        return c != null ? c.Sawable : null;
    }

    public static GillaWounds DrillBite(int id, GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, bool fresh, bool bleed)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return null;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return null;
        }
        w.Carve(slot, section, entry, way, radius, taper, depth, fresh, false);
        if (bleed)
        {
            AugerDrill.Spray(w, section, entry, way, false);
        }
        return w;
    }

    // ---- held on a drill -------------------------------------------------------------------------------
    // Held still (kinematic) while a drill's in it, till then (later calls only make it longer). Not while a
    // hand holds the whole body.
    public void DrillHold(float until)
    {
        if (drillStill != null)
        {
            if (until > drillHeldTill)
            {
                drillHeldTill = until;
            }
            return;
        }
        drillHeldTill = until;
        if (!Has(0))
        {
            return;
        }
        if (!TryGetComponent(out Rigidbody root) || root == null || root.isKinematic)
        {
            return;
        }
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.part == 0)
            {
                return;
            }
        }
        List<Rigidbody> still = new List<Rigidbody>();
        still.Add(root);
        Transform skeletonRoot = transform.Find("Skeleton");
        if (skeletonRoot != null)
        {
            foreach (Rigidbody rb in skeletonRoot.GetComponentsInChildren<Rigidbody>())
            {
                if (rb != null && !rb.isKinematic)
                {
                    still.Add(rb);
                }
            }
        }
        foreach (Rigidbody rb in still)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        drillStill = still.ToArray();
    }

    public void DrillLetGo()
    {
        Rigidbody[] still = drillStill;
        drillStill = null;
        drillHeldTill = -1f;
        if (still == null)
        {
            return;
        }
        // held whole in a hand: its root stays as the hand has it
        bool held = false;
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.part == 0)
            {
                held = true;
                break;
            }
        }
        for (int i = 0; i < still.Length; i++)
        {
            Rigidbody rb = still[i];
            if (rb == null) continue;
            if (held && rb.gameObject == gameObject) continue;
            rb.isKinematic = false;
            rb.WakeUp();
        }
        if (told != null && told.Length > 0)
        {
            told[0] = false;
        }
    }

    // Once a frame: let go when the drill's hold has run out.
    private void DrillHoldRuns()
    {
        if (drillStill != null && Time.time > drillHeldTill)
        {
            DrillLetGo();
        }
    }

    // The room's word on a drill in a body (stage bit 4: it's in, held a moment longer).
    public static void DrillHeld(int id, byte stage)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        if ((stage & 4) != 0)
        {
            c.DrillHold(Time.time + 0.45f);
        }
        else
        {
            c.DrillLetGo();
        }
    }

    // A drill through it: the hole carved (here: on this headset too), and cut through when asked (a chop along cut).
    public static void DrillThrough(int id, GoreSection section, int slot, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, bool cutIt, GillaRip.Along cut, Vector3 fling, bool here = true, GoreSection? part = null)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w != null && here)
        {
            w.Carve(slot, section, entry, way, radius, taper, depth, false, true);
            AugerDrill.Spray(w, section, entry, way, true);
        }
        if (cutIt)
        {
            // A DRILL's cut (GillaDoorCut.Begin reads it), as the build does.
            GillaDoorCut.ByDrill = true;
            ChopThrough(id, part.GetValueOrDefault(section), cut, fling);
            GillaDoorCut.ByDrill = false;
        }
    }

    public static void ChopThrough(int id, GoreSection section, GillaRip.Along along, Vector3 fling)
    {
        SawThrough(id, section, along, fling);
    }

    // A saw through the section: a part comes off cut there once its cut's ready (SawPartNow); through the
    // middle, the body's cut in two along it (a sawn DoorCut).
    public static void SawThrough(int id, GoreSection section, GillaRip.Along along, Vector3 fling = default(Vector3))
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return;
        }
        ApePart part;
        if (GillaSaw.PartOf(section, out part))
        {
            int i = (int)part + 1;
            if (c.parts == null || c.parts[i] == null)
            {
                return;
            }
            SkinnedMeshRenderer skin = c.parts[i].GetComponent<SkinnedMeshRenderer>();
            if (skin == null || c.off[i])
            {
                return;
            }
            // RECOVERY: unsure — the build also skips an arm (part > Head) already sawn; read as "already sawn".
            if ((c.sawnParts >> i & 1) != 0 && (int)part > 0)
            {
                return;
            }
            GillaSaw.WhenCut(() => skin == null || GillaWounds.SawSkinReady(skin, along), () => SawPartNow(id, part, along, fling));
            return;
        }
        w.EndKerf(0);
        w.EndKerf(1);
        DoorCut(id, 9, along, 255);
    }

    // RECOVERY: kept for project callers (not in build). GillaSandboxSaw lays a world plane in the body's space with it.
    internal GillaRip.Along SawAlong(GoreSection section, Vector3 normal, float off, Vector3 middle)
    {
        if (normal.sqrMagnitude < 1e-10f)
        {
            return GillaRip.Along.Middle;
        }
        Vector3 n = normal.normalized;
        Vector3 mid = WorldOn(section, middle);
        Vector3 on = mid - n * (Vector3.Dot(n, mid) - off);
        Vector3 bn = BodyOf(on + n) - BodyOf(on);
        if (bn.sqrMagnitude < 1e-12f)
        {
            return GillaRip.Along.Middle;
        }
        bn.Normalize();
        return GillaRip.Along.Across(bn, Vector3.Dot(bn, BodyOf(on)));
    }

    // RECOVERY: kept for project callers (not in build): a world point in the body's rest-pose space.
    private Vector3 BodyOf(Vector3 world)
    {
        Transform spine;
        Matrix4x4 bind;
        if (bones.TryGetValue("spine", out spine) && binds.TryGetValue("spine", out bind))
        {
            return bind.inverse.MultiplyPoint3x4(spine.InverseTransformPoint(world));
        }
        return transform.InverseTransformPoint(world);
    }

    // A part sawn off along the blade (body space), thrown (fling; none given: up and a little about).
    private static void SawPartNow(int id, ApePart part, GillaRip.Along along, Vector3 fling = default(Vector3))
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w == null)
        {
            return;
        }
        int i = (int)part + 1;
        SkinnedMeshRenderer skin = c.parts[i] != null ? c.parts[i].GetComponent<SkinnedMeshRenderer>() : null;
        if (skin == null || c.off[i])
        {
            return;
        }
        if (fling.sqrMagnitude < 0.00273437f)
        {
            // RECOVERY: unsure — the build's two up-throw speeds (head / arm) are in a constant table not resolved.
            fling = Vector3.up * (part == ApePart.Head ? 1.5f : 1.2f) + Random.onUnitSphere * 0.7f;
        }
        GillaSquish.Pause(null, c);
        GameObject piece;
        Vector3 cutAt;
        Vector3 outWay;
        if (!w.SawBodyPart(part, skin, along, fling, c.dropSounds, c.transform, out piece, out cutAt, out outWay))
        {
            return;
        }
        // sawn before: a stump cut again, its piece known by how many times
        bool again = (c.sawnParts & (1 << i)) != 0;
        int code = 0;
        if (again)
        {
            c.sawnAgain[i]++;
            code = c.sawnAgain[i] << 2;
        }
        if (part != ApePart.Head || !again)
        {
            if (piece != null)
            {
                GillaSlice.Name(piece, new PieceKey(4, id, (byte)(code + (int)part), 1), c);
            }
        }
        else
        {
            return;
        }
        c.sawnParts |= 1 << i;
        c.cutAcross[i] = new Vector4(along.n.x, along.n.y, along.n.z, along.off);
        c.PastCut(part, along, w, piece);
        if (part == ApePart.Head)
        {
            c.HeadLimbGone();
        }
        Sfx.Play(c.tearSounds, cutAt, 1f, 0.9f, 1.08f);
        if (c.blood != null)
        {
            Blood.Burst(cutAt, (outWay + Vector3.up * 0.5f).normalized, c.blood, 0.7f);
        }
    }

    // What the cut took with it: the gore bones past it are cut through (flesh / kerf walls), what else is past
    // it goes with the piece.
    private void PastCut(ApePart part, GillaRip.Along along, GillaWounds w, GameObject piece)
    {
        string bone = part == ApePart.Head ? "head" : (part == ApePart.ArmL ? "upperarm_L" : "upperarm_R");
        Transform at;
        if (!bones.TryGetValue(bone, out at) || at == null || w == null)
        {
            return;
        }
        Transform[] all = at.GetComponentsInChildren<Transform>(true);
        for (int k = 0; k < all.Length; k++)
        {
            Transform t = all[k];
            if (t == null) continue;
            if (!GoesWith(t)) continue;
            string n = t.name;
            if (n != "GoreBone_Carve" && n.StartsWith("GoreBone_"))
            {
                w.CutThrough(part, along, t.gameObject, piece);
                continue;
            }
            if (w.PastCut(part, along, t))
            {
                w.GoneWith(t.gameObject, piece);
            }
        }
    }

    // The head sawn off: its limb's physics (joints, body, colliders) gone from the body.
    private void HeadLimbGone()
    {
        if (limbs == null || limbs.Length < 2)
        {
            return;
        }
        List<Collider> head = limbs[1];
        if (head != null)
        {
            for (int k = head.Count - 1; k >= 0; k--)
            {
                Collider col = head[k];
                if (col == null) continue;
                GameObject go = col.gameObject;
                foreach (Joint j in go.GetComponents<Joint>())
                {
                    DestroyImmediate(j);
                }
                if (go.TryGetComponent(out Rigidbody rb))
                {
                    DestroyImmediate(rb);
                }
                DestroyImmediate(col);
            }
        }
        limbs[1] = null;
    }

    // A part (a piece off it, or the body, 0) sliced in two (GillaSlice): no hand holds it, it's hidden.
    internal void Sliced(int part)
    {
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && (part == 0 || kv.Value.part == part))
            {
                drop.Add(kv.Key);
            }
        }
        foreach ((int, bool) key in drop)
        {
            holds.Remove(key);
        }
        Transform t = part == 0 ? transform : (part <= 3 && parts != null && part < parts.Length ? parts[part] : null);
        if (t != null)
        {
            t.gameObject.SetActive(false);
        }
    }

    // ---- on a skewer's blades --------------------------------------------------------------------------
    // That player's skewer blades.
    private static SkewerBlades BladesOf(int by)
    {
        foreach (NetworkApe a in NetworkApe.All)
        {
            // RECOVERY: unsure — the build compares NetworkApe's private owner field (0x78C); PlayerId stands in.
            if (a != null && a.PlayerId == by)
            {
                return SkewerBlades.Of(a);
            }
        }
        return null;
    }

    // A player's hand took the body on a blade (along it, thick: how wide it is there; drive: driven on).
    public static void HoldOnBlade(PlayerRef by, bool right, int id, int part, Vector3 pos, Quaternion rot, float along, float thick, bool drive)
    {
        SkewerBlades blades = BladesOf(by.PlayerId);
        if (blades == null || !blades.Has(right))
        {
            HoldIt(by, right, id, part, pos, rot);
            return;
        }
        SkewerBlades.Ride ride = default(SkewerBlades.Ride);
        ride.Begin(along, thick);
        GillaCorpse c = HoldAs(by, right, id, part, pos, rot, true, ride);
        if (c == null)
        {
            return;
        }
        blades.SetAlong(right, ride.along);
        Transform point = blades.Point(right);
        Hold h;
        if (holds.TryGetValue((by.PlayerId, right), out h) && h.part == 0 && c.Woundable)
        {
            GillaWounds w = c.Hurt;
            c.HeadOn(w.LineInHead(blades.Root(right), blades.Way(right)));
        }
        if (point != null)
        {
            // where the body's middle sits off the blade's line (at most a metre)
            Vector3 seam = c.transform.position - (point.position + point.rotation * pos);
            if (seam.sqrMagnitude > 1f)
            {
                seam /= seam.magnitude;
            }
            c.holdSeam = seam;
        }
    }

    // Its head held on (a blade through it): the head's limb held still with the body.
    private void HeadOn(bool on)
    {
        if (headOn == on)
        {
            return;
        }
        headOn = on;
        LimbStill(1, on);
    }

    private bool OnABlade()
    {
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.blade)
            {
                return true;
            }
        }
        return false;
    }

    // Once a frame for a skewer: what's on its blades slides along them and is placed on them.
    public static void PutOnBlades(SkewerBlades blades)
    {
        if (holds.Count == 0)
        {
            return;
        }
        onThese.Clear();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            onThese.Add(kv.Key);
        }
        for (int k = 0; k < onThese.Count; k++)
        {
            (int, bool) key = onThese[k];
            if (BladesOf(key.Item1) != blades)
            {
                continue;
            }
            Hold h;
            if (!holds.TryGetValue(key, out h) || h.corpse == null || !h.blade || blades == null)
            {
                continue;
            }
            bool right = key.Item2;
            if (!blades.Has(right))
            {
                continue;
            }
            float lo;
            float hi;
            blades.Room(right, h.corpse, h.ride.along, h.ride.thick, h.ride.Pushing, out lo, out hi);
            float f = h.ride.Step(blades.Root(right), blades.Tip(right), blades.FullLength(right), Time.deltaTime, lo, hi);
            blades.SetAlong(right, f);
            blades.SetAlong(right, h.corpse, f, h.ride.thick);
            holds[key] = h;
            if (h.ride.Off)
            {
                // slid off the tip: your own monster's told
                // RECOVERY: unsure — the build checks the local MonsterPlayer's blades field (0x4E0) before telling it.
                MonsterPlayer me = MonsterPlayer.Local;
                if (me != null && SkewerBlades.Of(me.GetComponent<NetworkApe>()) == blades)
                {
                    me.BodySlidOff(right, 0f);
                }
                continue;
            }
            Transform t = h.corpse.Thing(h.part);
            if (t == null)
            {
                continue;
            }
            Rigidbody rb;
            if (t.TryGetComponent(out rb) && !rb.isKinematic)
            {
                continue;
            }
            Transform point = blades.Point(right);
            if (point == null)
            {
                continue;
            }
            Vector3 at = point.position + point.rotation * h.pos;
            if (h.part == 0)
            {
                // RECOVERY: unsure — the build eases the body's seam off the line over time; added as it is.
                at += h.corpse.holdSeam;
            }
            t.SetPositionAndRotation(at, point.rotation * h.rot);
        }
    }

    // Where a part sits on a point (local to it) so its middle is on the point.
    public (Vector3, Quaternion) ThroughMiddle(int part, Transform point)
    {
        Transform t = Thing(part);
        Quaternion inv = Quaternion.Inverse(point.rotation);
        Quaternion rot = inv * t.rotation;
        Vector3 mid = Vector3.zero;
        Renderer r;
        if (IsOff(part) && t.TryGetComponent(out r))
        {
            mid = Quaternion.Inverse(t.rotation) * (r.bounds.center - t.position);
        }
        else if (box != null)
        {
            mid = Vector3.Scale(box.center, t.lossyScale);
        }
        return (-(rot * mid), rot);
    }

    // A skewer's stab into the body (by that player), and out the other side when it comes out.
    public static void SkewerStab(int by, int id, GoreSection section, Vector3 point, Vector3 way, Vector3 wide, bool comesOut, GoreSection outSection, Vector3 outPoint, Vector3 outWay, float thick)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        GillaWounds w = c.Sawable;
        if (w != null)
        {
            w.Stabbed(section, point, way, wide, comesOut, outSection, outPoint, outWay, GillaWounds.ThroughAfter(thick));
        }
        SkewerBlades blades = BladesOf(by);
        if (blades != null && c != null)
        {
            blades.StabSound(comesOut ? outPoint : c.MiddleNow);
        }
    }

    // ---- teeth, weights, hands, skins ------------------------------------------------------------------
    // A part fed to teeth (a recycler): no hand holds it any more, it's let loose to fall in.
    internal Transform IntoTeeth(int part)
    {
        Transform t = Thing(part);
        recycling[part] = true;
        told[part] = true;
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && Thing(kv.Value.part) == t)
            {
                drop.Add(kv.Key);
            }
        }
        foreach ((int, bool) key in drop)
        {
            holds.Remove(key);
        }
        if (t == null)
        {
            return null;
        }
        // RECOVERY: unsure — the build also reads a torn arm's held link pose here (it's in a hand); its use is lost.
        foreach (Rigidbody rb in WeightsOf(part))
        {
            if (rb == null) continue;
            rb.isKinematic = false;
            rb.WakeUp();
        }
        return t;
    }

    // A part's rigidbodies (a torn arm's three links, or what's under it).
    internal List<Rigidbody> WeightsOf(int part)
    {
        List<Rigidbody> list = new List<Rigidbody>();
        TornArm arm = ArmOf(part);
        if (arm != null)
        {
            for (int k = 0; k < 3; k++)
            {
                Transform link = arm.Link(k);
                if (link != null && link.TryGetComponent(out Rigidbody rb))
                {
                    list.Add(rb);
                }
            }
            return list;
        }
        Transform t = Thing(part);
        if (t != null)
        {
            list.AddRange(t.GetComponentsInChildren<Rigidbody>());
        }
        return list;
    }

    // What that player holds of the bodies (body, part, which hand).
    internal static void HeldBy(int player, List<(GillaCorpse corpse, int part, bool right)> into)
    {
        into.Clear();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Key.Item1 != player) continue;
            Hold h = kv.Value;
            if (h.corpse != null && h.corpse.Has(h.part))
            {
                into.Add((h.corpse, h.part, kv.Key.Item2));
            }
        }
    }

    // A part's skins (slot: which skin of the body, or the part's own) and what else is drawn on it.
    internal void SkinsOf(int part, List<(int slot, Renderer skin)> skins, List<Renderer> others)
    {
        skins.Clear();
        others.Clear();
        Transform t = Thing(part);
        if (t == null)
        {
            return;
        }
        if (part != 0)
        {
            Renderer own;
            if (t.TryGetComponent(out own) && own.enabled && GillaShreds.MeshOf(own) != null)
            {
                skins.Add((part, own));
            }
            else
            {
                own = null;
            }
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (r != own && Shown(r))
                {
                    others.Add(r);
                }
            }
            TornArm arm = ArmOf(part);
            if (arm != null)
            {
                for (int k = 0; k < 3; k++)
                {
                    Transform link = arm.Link(k);
                    if (link == null) continue;
                    foreach (Renderer r in link.GetComponentsInChildren<Renderer>())
                    {
                        if (r != own && Shown(r) && !others.Contains(r))
                        {
                            others.Add(r);
                        }
                    }
                }
            }
            return;
        }
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!Shown(r)) continue;
            int slot = -1;
            if (r is SkinnedMeshRenderer && r.name.StartsWith("Gilla_") && !InWorn(r.transform))
            {
                slot = 0;
                for (int k = 1; k <= 3; k++)
                {
                    if (parts[k] == r.transform && !off[k])
                    {
                        slot = k;
                    }
                }
            }
            if (slot >= 0 && !skins.Exists(s => s.slot == slot))
            {
                skins.Add((slot, r));
            }
            else
            {
                others.Add(r);
            }
        }
    }

    private static bool Shown(Renderer r)
    {
        if (!r.enabled)
        {
            return false;
        }
        if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
        {
            return false;
        }
        return GillaShreds.MeshOf(r) != null;
    }

    internal bool WornOn(Transform t)
    {
        return InWorn(t);
    }

    // Its box fitted to what's left of it (any: anything is), slimmer by slim.
    internal void FitBox(Bounds here, bool any, float slim)
    {
        if (box == null)
        {
            return;
        }
        box.enabled = any;
        if (!any)
        {
            return;
        }
        box.center = here.center;
        // RECOVERY: unsure — the build scales the size by slim * 0.85 with a 0.05 floor; which axes it slims is lost.
        box.size = Vector3.Max(here.size * (slim * 0.85f), Vector3.one * 0.05f);
    }

}
