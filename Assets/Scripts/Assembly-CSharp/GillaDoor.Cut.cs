// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's door cuts (rebuilt from its metadata: no method bodies survived). A door's slab
// coming down doesn't just crush the head under it: what its edge comes down through is judged by the
// body's own shapes (GillaWounds), and by whether the door's plane goes through that part's mesh:
//   - a body lying across the doorway (its torso through the door's plane) is cut in two there: you die
//     cut along it (KillCam.CutByDoor, so your body's made cut: NetworkApe's RPC_DoorCut), a dummy the
//     same (GillaDummy.CutByDoor);
//   - a head under it is crushed (GillaBlast.HeadCrushYou / HeadCrushDummy), a torso under it that
//     isn't across the doorway too (the whole body, as before);
//   - an arm the slab comes down on comes off whole, for everyone: torn (its skin hidden, its own arm
//     thrown), never a mesh cut on the spot (that's only for a body cut in two); a dummy's arm only grazed
//     under it is wounded (GillaBrokenArm's crunch either way).
// Only your own body (YourBody: the copy that sheds pieces) and the dummies you own are judged here;
// everyone else judges their own. CutUnder is what the door's CrushUnder runs first (while it's shutting).
using System.Collections.Generic;
using UnityEngine;

public partial class GillaDoor
{
    // The cut a door's plane makes in a body: the plane (points p with dot(normal, p) == off), and
    // whether it goes through the torso's mesh and the head's.
    private struct Cut
    {
        public Vector3 normal;
        public float off;
        public bool torso;
        public bool head;
    }

    private const float EdgeReach = 0.035f;   // the edge counts as in a shape this far over it (m)
    private const float EdgeStep = 0.07f;     // the edge is felt along every this far (m)
    private const float CutMargin = 0.025f;   // a mesh only this far past the plane isn't through it (m)
    private const float GrazeEvery = 0.75f;
    private const float JudgeNear = 2.5f;     // bodies further than this from the doorway aren't looked at
    private float grazedAt = -10f;
    private static readonly List<SkinnedMeshRenderer> shapes = new List<SkinnedMeshRenderer>();
    private readonly List<(GoreSection section, Vector3 at, float inside)> touching = new List<(GoreSection, Vector3, float)>();
    private static readonly List<Vector3> meshPoints = new List<Vector3>();
    private static Mesh cutBake;
    private Vector3 meetNear;   // whose body's next met: its eyes (only the edge near them is felt)
    private const float BodyAcross = 0.9f;

    // While shutting: your body and your dummies under the edge are met. False when there's no body of
    // yours to judge by (then the door crushes as before).
    private bool CutUnder()
    {
        Dismemberment you = YourBody();
        GillaWounds yours = you != null ? GillaWounds.On(you) : null;
        if (yours == null)
        {
            return false;
        }
        KillCam kc = KillCam.Local;
        if (kc != null && kc.head != null && !kc.Busy && !kc.IsDying && !MonsterPlayer.IsMonster && NearEdge(HeadOf()))
        {
            meetNear = HeadOf();
            if (TornInTwoBeforeShove(you, kc))
            {
                return true;
            }
            if (Meets(yours))
            {
                MeetYou(yours, you, kc);
            }
        }
        GillaDummy[] dummies = GillaDummy.All.ToArray();
        for (int i = 0; i < dummies.Length; i++)
        {
            GillaDummy d = dummies[i];
            if (d == null || !d.Alive || !d.Standing || !d.Mine || d.tearing == null || d.head == null)
            {
                continue;
            }
            if (!NearEdge(d.head.position))
            {
                continue;
            }
            GillaWounds w = GillaWounds.On(d.tearing);
            meetNear = d.head.position;
            if (w != null && Meets(w))
            {
                MeetDummy(w, d);
            }
        }
        return true;
    }

    // A head (eyes there) near enough the doorway, and the edge low enough, for the edge to reach it.
    private bool NearEdge(Vector3 head)
    {
        Vector3 d = head - Foot;
        Vector3 side = Vector3.Cross(Vector3.up, Through);
        if (Mathf.Abs(Vector3.Dot(d, Through)) > Thickness * 0.5f + JudgeNear)
        {
            return false;
        }
        if (Mathf.Abs(Vector3.Dot(d, side)) > Width * 0.5f + JudgeNear)
        {
            return false;
        }
        // Nothing of a body's over its eyes by much (the top of the head).
        return Gap < d.y + 0.3f;
    }

    // The slab's edge is in the body somewhere: where, by section (touching).
    private bool Meets(GillaWounds w)
    {
        touching.Clear();
        if (w == null || panel == null)
        {
            return false;
        }
        Vector3 foot = Foot;
        Vector3 through = Through;
        Vector3 side = Vector3.Cross(Vector3.up, through);
        float half = Width * 0.5f;
        if (seam > 0.1f && seam < half)
        {
            half = seam;
        }
        float edge = foot.y + Gap;
        // Only along the edge within a body's reach of its eyes.
        float mid = Vector3.Dot(meetNear - foot, side);
        float from = Mathf.Max(-half, mid - BodyAcross);
        float to = Mathf.Min(half, mid + BodyAcross);
        if (to <= from)
        {
            return false;
        }
        int across = Mathf.Clamp(Mathf.CeilToInt((to - from) / EdgeStep), 2, 64);
        float thick = Thickness * 0.5f;
        for (int row = -1; row <= 1; row++)
        {
            Vector3 rowAt = new Vector3(foot.x, edge, foot.z) + through * (row * thick * 0.8f);
            for (int i = 0; i <= across; i++)
            {
                Vector3 p = rowAt + side * Mathf.Lerp(from, to, i / (float)across);
                GoreSection section;
                string bone;
                Vector3 world;
                Vector3 normal;
                float inside;
                if (!w.SawSurface(p, EdgeReach + 0.05f, out section, out bone, out world, out normal, out inside))
                {
                    continue;
                }
                if (inside < -EdgeReach || w.Gone(section))
                {
                    continue;
                }
                int had = -1;
                for (int k = 0; k < touching.Count; k++)
                {
                    if (touching[k].section == section)
                    {
                        had = k;
                        break;
                    }
                }
                if (had < 0)
                {
                    touching.Add((section, p, inside));
                }
                else if (inside > touching[had].inside)
                {
                    touching[had] = (section, p, inside);
                }
            }
        }
        return touching.Count > 0;
    }

    // The door's plane, and what of the body it goes through.
    private Cut CutOf(GillaWounds w, Dismemberment body)
    {
        Cut c;
        c.normal = Through;
        c.off = Vector3.Dot(Through, Foot);
        c.torso = Crosses(body, "Torso", c.normal, c.off, CutMargin);
        c.head = Crosses(body, "Head", c.normal, c.off, CutMargin);
        return c;
    }

    // Whether the plane goes through the mesh of the body's part (the skin whose name ends so, as it's
    // posed now), past the margin on both sides.
    private static bool Crosses(Dismemberment body, string part, Vector3 n, float off, float margin)
    {
        float lo;
        float hi;
        if (!PartAlong(body, part, n, out lo, out hi))
        {
            return false;
        }
        return lo + margin < off && off < hi - margin;
    }

    // How far the body's part (the skin whose name ends so, as it's posed now) goes along n, in the
    // world: its points' least and most dot with n. False when there's no such skin.
    private static bool PartAlong(Dismemberment body, string part, Vector3 n, out float worldLo, out float worldHi)
    {
        worldLo = 0f;
        worldHi = 0f;
        if (body == null)
        {
            return false;
        }
        shapes.Clear();
        body.GetComponentsInChildren(false, shapes);
        SkinnedMeshRenderer skin = null;
        for (int i = 0; i < shapes.Count; i++)
        {
            SkinnedMeshRenderer s = shapes[i];
            if (s != null && s.enabled && s.sharedMesh != null && s.name.EndsWith(part, System.StringComparison.Ordinal))
            {
                skin = s;
                break;
            }
        }
        shapes.Clear();
        if (skin == null)
        {
            return false;
        }
        if (cutBake == null)
        {
            cutBake = new Mesh();
            cutBake.name = "GillaDoor.Cut";
            cutBake.MarkDynamic();
        }
        skin.BakeMesh(cutBake, false); // world size: the extents are measured against world positions
        Transform t = skin.transform;
        Vector3 ln = Quaternion.Inverse(t.rotation) * n;
        float lo;
        float hi;
        Extent(cutBake, ln, out lo, out hi);
        if (lo > hi)
        {
            return false;
        }
        float at = Vector3.Dot(n, t.position);
        worldLo = lo + at;
        worldHi = hi + at;
        return true;
    }

    // How far the mesh goes along n (its points' least and most dot with n).
    private static void Extent(Mesh mesh, Vector3 n, out float lo, out float hi)
    {
        lo = float.MaxValue;
        hi = float.MinValue;
        if (mesh == null)
        {
            return;
        }
        mesh.GetVertices(meshPoints);
        for (int i = 0; i < meshPoints.Count; i++)
        {
            float d = Vector3.Dot(meshPoints[i], n);
            if (d < lo)
            {
                lo = d;
            }
            if (d > hi)
            {
                hi = d;
            }
        }
        meshPoints.Clear();
    }

    // The edge met your body.
    private void MeetYou(GillaWounds w, Dismemberment you, KillCam kc)
    {
        bool head;
        bool torso;
        Vector3 at;
        if (InHeadOrTorso(out head, out torso, out at))
        {
            // Under the slab (your torso under it, whatever it met first): you die torn in two, as dynamite
            // tears you (NetworkApe.RPC_DoorCut: GillaCorpse.RipSoon). Only a head poked in from outside
            // the doorway is crushed (below).
            float bodyOff;
            if ((torso || head) && CutInSlab(you, "Torso", out bodyOff))
            {
                kc.CutByDoor(Through, bodyOff, Code);
                return;
            }
            if (head)
            {
                GillaBlast.HeadCrushYou(HeadOf(), at + Vector3.up * 0.4f);
                return;
            }
            Vector3 away = Away(at);
            NetworkApe.Crushed(at, away);
            GillaBlast.CrushYou(at + Vector3.up * 0.3f, away + Vector3.up * 0.5f);
            return;
        }
        for (int i = 0; i < touching.Count; i++)
        {
            GoreSection s = touching[i].section;
            ApePart part;
            if (!GillaSaw.ArmOf(s, out part) || you.IsTorn(part))
            {
                continue;
            }
            int hand = part == ApePart.ArmR ? 1 : 0;
            if (Time.time - armOffAt[hand] < ArmOffAgain)
            {
                continue;   // already coming off (the cut lands a moment later, after any wounds)
            }
            armOffAt[hand] = Time.time;
            // An arm the slab comes down on comes off whole (the user: never a mesh made on the spot for a
            // door's arms): torn off, for everyone, so its skin (Gilla_ArmL / Gilla_ArmR) is hidden and the
            // arm itself (its own mesh, PlayerAvatar_Mirror_ArmL / ArmR) falls (Dismemberment.Tear). A cut
            // along the slab's plane is only for a body across the doorway (cut in two: CutByDoor).
            GillaBrokenArm.Snap(touching[i].at);
            NetworkApe.TearYou(part);
        }
    }

    // The edge met a dummy (one of yours: it tells everyone).
    private void MeetDummy(GillaWounds w, GillaDummy d)
    {
        bool head;
        bool torso;
        Vector3 at;
        if (InHeadOrTorso(out head, out torso, out at))
        {
            float bodyOff;
            if ((torso || head) && CutInSlab(d.tearing, "Torso", out bodyOff))
            {
                d.CutByDoor(Through, bodyOff, Code);
                return;
            }
            if (head)
            {
                GillaBlast.HeadCrushDummy(d, d.head.position, at + Vector3.up * 0.4f);
                return;
            }
            Vector3 away = Away(at);
            GillaBlast.CrushDummy(d, at + Vector3.up * 0.3f, away + Vector3.up * 0.5f);
            return;
        }
        for (int i = 0; i < touching.Count; i++)
        {
            GoreSection s = touching[i].section;
            ApePart part;
            if (!GillaSaw.ArmOf(s, out part) || d.IsTorn(part))
            {
                continue;
            }
            Vector3 point = touching[i].at;
            string bone = w.SawBone(s, point);
            Vector3 n;
            float off;
            if (ArmCut(d.tearing, part, point, out n, out off))
            {
                // through the door's plane: off whole, for everyone (its own arm, not a mesh made on the spot)
                GillaBrokenArm.Snap(point);
                d.Tear(part);
                continue;
            }
            if (Time.time - grazedAt > GrazeEvery)
            {
                grazedAt = Time.time;
                GillaBrokenArm.Snap(point);
                d.Wound(s, w.BodyPoint(bone, point));
            }
        }
    }

    private const float ArmOffAgain = 1.5f;
    // How far over the top of your head the slab's edge is when you're torn in two (before it can touch you).
    private const float ShoveAhead = 0.15f;

    // You're standing in the doorway (head and torso under the slab, within its width) and its edge has come
    // down to just over your head: you die torn in two now. Waiting for the edge to touch your head is too
    // late: the slab's collider meets your head's first and shoves you out from under it.
    private bool TornInTwoBeforeShove(Dismemberment you, KillCam kc)
    {
        float headLo;
        float headHi;
        if (!PartAlong(you, "Head", Vector3.up, out headLo, out headHi))
        {
            return false;
        }
        float edge = Foot.y + Gap;
        if (edge > headHi + ShoveAhead || edge < headLo)
        {
            return false;
        }
        Vector3 through = Through;
        Vector3 side = Vector3.Cross(Vector3.up, through).normalized;
        float half = Width * 0.5f;
        if (seam > 0.1f && seam < half)
        {
            half = seam;
        }
        if (Mathf.Abs(Vector3.Dot(HeadOf() - Foot, side)) > half)
        {
            return false;
        }
        float mid = Vector3.Dot(through, Foot);
        float slab = Thickness * 0.5f;
        float lo;
        float hi;
        if (!PartAlong(you, "Head", through, out lo, out hi) || hi < mid - slab || lo > mid + slab)
        {
            return false;   // your head isn't under the slab
        }
        float off;
        if (!CutInSlab(you, "Torso", out off))
        {
            return false;
        }
        kc.CutByDoor(through, off, Code);
        return true;
    }
    private readonly float[] armOffAt = { -10f, -10f };

    // A plane parallel to the door's, inside the slab (its Thickness), through the body's part: the
    // part's middle along Through, kept within the slab. False when no plane in the slab goes through it
    // past the margin (the part isn't under the slab).
    private bool CutInSlab(Dismemberment body, string part, out float off)
    {
        Vector3 n = Through;
        float mid = Vector3.Dot(n, Foot);
        float half = Thickness * 0.5f;
        off = mid;
        float lo;
        float hi;
        if (!PartAlong(body, part, n, out lo, out hi))
        {
            return false;
        }
        off = Mathf.Clamp((lo + hi) * 0.5f, mid - half, mid + half);
        return lo + CutMargin < off && off < hi - CutMargin;
    }

    // A cut across the arm where the slab's edge met it (point): a plane through the point facing along
    // the door (Through) or across it, whichever runs more across the arm, that goes through the arm's
    // mesh. False when neither does.
    private bool ArmCut(Dismemberment body, ApePart part, Vector3 point, out Vector3 n, out float off)
    {
        string name = part == ApePart.ArmL ? "ArmL" : "ArmR";
        Vector3 through = Through;
        Vector3 side = Vector3.Cross(Vector3.up, through).normalized;
        Dismemberment.Part p = body != null ? body.Find(part) : null;
        Vector3 axis = p != null && p.joint != null && p.jointOut != null ? p.jointOut.position - p.joint.position : through;
        bool throughFirst = Mathf.Abs(Vector3.Dot(axis, through)) >= Mathf.Abs(Vector3.Dot(axis, side));
        for (int k = 0; k < 2; k++)
        {
            n = (k == 0) == throughFirst ? through : side;
            off = Vector3.Dot(n, point);
            if (Crosses(body, name, n, off, CutMargin))
            {
                return true;
            }
        }
        n = through;
        off = 0f;
        float inSlab;
        if (CutInSlab(body, name, out inSlab))
        {
            off = inSlab;
            return true;
        }
        return false;
    }

    // Whether the edge met the head or the torso (the last Meets), and where (the head first).
    private bool InHeadOrTorso(out bool head, out bool torso, out Vector3 at)
    {
        head = false;
        torso = false;
        at = Vector3.zero;
        bool atSet = false;
        for (int i = 0; i < touching.Count; i++)
        {
            GoreSection s = touching[i].section;
            if (s == GoreSection.Head)
            {
                head = true;
                at = touching[i].at;
                atSet = true;
            }
            else if (s == GoreSection.Torso)
            {
                torso = true;
                if (!atSet)
                {
                    at = touching[i].at;
                }
            }
        }
        return head || torso;
    }

    // Your eyes.
    private static Vector3 HeadOf()
    {
        KillCam kc = KillCam.Local;
        if (kc != null && kc.head != null)
        {
            return kc.head.position;
        }
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        if (rig != null && rig.head != null)
        {
            return rig.head.position;
        }
        return Vector3.zero;
    }

    // Out from under the slab, the way the point is from its plane.
    private Vector3 Away(Vector3 at)
    {
        float along = Vector3.Dot(at - Foot, Through);
        return along >= 0f ? Through : -Through;
    }
}
