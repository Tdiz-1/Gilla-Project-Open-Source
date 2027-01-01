// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): what a shutting door's slab does to a body under it.
// Meets: each of the body's shapes (GillaWounds.Shapes: capsules by section) is felt at 7 points along it; a
// shape is under the slab when one of them is within its radius of the slab's box (from the edge up). Where
// each is met is kept (touching). Then, for your body (MeetYou) or a dummy you own (MeetDummy):
//   - its head or torso met: the door's plane is put through the body (CutOf). Through the torso's mesh, the
//     body's cut in two along it (KillCam.CutByDoor / GillaDummy.CutByDoor); else through the head's mesh,
//     the head's crushed (GillaBlast.HeadCrushYou / HeadCrushDummy);
//   - otherwise each arm met comes off (NetworkApe.TearYou / GillaDummy.Tear), anything else met is wounded
//     where the slab grazed it (at most every half second).
using System.Collections.Generic;
using UnityEngine;

public partial class GillaDoor
{
    // The cut a door's plane makes in a body (in its rest pose): the plane (points p with dot(normal, p) ==
    // off), and whether it goes through the torso's mesh and the head's.
    private struct Cut
    {
        public Vector3 normal;
        public float off;
        public bool torso;
        public bool head;
    }

    private float grazedAt;
    private static readonly List<(GoreSection section, Vector3 a, Vector3 b, float radius)> shapes = new List<(GoreSection, Vector3, Vector3, float)>();
    private static readonly List<(GoreSection section, Vector3 at)> touching = new List<(GoreSection, Vector3)>();
    private static readonly Dictionary<Mesh, Vector3[]> meshPoints = new Dictionary<Mesh, Vector3[]>();

    // The slab (from its edge up) is in one of the body's shapes: which, and where (touching).
    private bool Meets(GillaWounds w)
    {
        touching.Clear();
        w.Shapes(shapes);
        Vector3 through = Through;
        Vector3 side = Vector3.Cross(Vector3.up, through);
        Vector3 foot = Foot;
        float halfWide = Width * 0.5f;
        float halfThick = Thickness * 0.5f;
        float low = rise * Height();
        float high = rise * Height() + tall;
        foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in shapes)
        {
            float best = float.MaxValue;
            Vector3 at = s.a;
            for (int i = 0; i < 7; i++)
            {
                float t = Mathf.Clamp01(i / 6f);
                Vector3 p = s.a + (s.b - s.a) * t;
                Vector3 d = p - foot;
                float across = Vector3.Dot(d, side);
                float along = Vector3.Dot(d, through);
                float x = Mathf.Clamp(across, -halfWide, halfWide);
                float y = Mathf.Clamp(d.y, low, high);
                float z = Mathf.Clamp(along, -halfThick, halfThick);
                float gap = Mathf.Sqrt((across - x) * (across - x) + (d.y - y) * (d.y - y) + (along - z) * (along - z)) - s.radius;
                if (gap < best)
                {
                    best = gap;
                    at = foot + side * x + Vector3.up * y + through * z;
                }
            }
            if (best <= 0f)
            {
                touching.Add((s.section, at));
            }
        }
        return touching.Count > 0;
    }

    // The door's plane through the body: put through the torso's middle (moved into the slab), taken to the
    // body's rest pose by the spine; whether it goes through the torso's mesh and the head's.
    private Cut CutOf(GillaWounds w, Dismemberment body)
    {
        Vector3 mid = Vector3.zero;
        foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in shapes)
        {
            if (s.section == GoreSection.Torso)
            {
                mid = (s.a + s.b) * 0.5f;
            }
        }
        float halfThick = Thickness * 0.5f;
        float inSlab = Mathf.Clamp(Vector3.Dot(mid - Foot, Through), -halfThick, halfThick);
        Vector3 onPlane = mid - Through * (Vector3.Dot(mid - Foot, Through) - inSlab);
        Vector3 a0 = w.OnBody("spine", onPlane);
        Vector3 a1 = w.OnBody("spine", onPlane + Through);
        Vector3 n = a1 - a0;
        float m = n.magnitude;
        n = m > 1e-5f ? n / m : Vector3.zero;
        float off = Vector3.Dot(a0, n);
        Cut cut;
        cut.normal = n;
        cut.off = off;
        cut.torso = Crosses(body, "Torso", n, off, 0.12f);
        cut.head = Crosses(body, "Head", n, off, 0.15f);
        return cut;
    }

    // The plane goes through the body's mesh for this part (its first Gilla_...<part> skin that's on), and not
    // only through its edge (margin: the share of its depth along n that doesn't count, either side).
    private static bool Crosses(Dismemberment body, string part, Vector3 n, float off, float margin)
    {
        SkinnedMeshRenderer[] skins = body.GetComponentsInChildren<SkinnedMeshRenderer>();
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer skin = skins[i];
            if (skin.sharedMesh == null || !skin.enabled || !skin.name.StartsWith("Gilla_") || !skin.name.EndsWith(part))
            {
                continue;
            }
            Extent(skin.sharedMesh, n, out float lo, out float hi);
            float edge = (hi - lo) * margin;
            return lo + edge < off && hi - edge > off;
        }
        return false;
    }

    // How far the mesh goes along n (its vertices, kept for up to 65 meshes; its bounds' corners when it
    // isn't readable).
    private static void Extent(Mesh mesh, Vector3 n, out float lo, out float hi)
    {
        if (!meshPoints.TryGetValue(mesh, out Vector3[] points))
        {
            if (meshPoints.Count > 64)
            {
                meshPoints.Clear();
            }
            points = mesh.isReadable ? mesh.vertices : null;
            meshPoints[mesh] = points;
        }
        lo = float.MaxValue;
        hi = float.MinValue;
        if (points != null && points.Length > 0)
        {
            for (int i = 0; i < points.Length; i++)
            {
                float d = Vector3.Dot(n, points[i]);
                if (d < lo)
                {
                    lo = d;
                }
                if (d > hi)
                {
                    hi = d;
                }
            }
            return;
        }
        Bounds b = mesh.bounds;
        for (int k = 0; k < 8; k++)
        {
            Vector3 corner = b.center + new Vector3((k & 1) != 0 ? b.extents.x : -b.extents.x,
                                                    (k & 2) != 0 ? b.extents.y : -b.extents.y,
                                                    (k & 4) != 0 ? b.extents.z : -b.extents.z);
            float d = Vector3.Dot(n, corner);
            lo = Mathf.Min(lo, d);
            hi = Mathf.Max(hi, d);
        }
    }

    // Your own body met by the slab (see the top).
    private void MeetYou(GillaWounds w, Dismemberment you, KillCam kc)
    {
        if (kc == null || kc.head == null)
        {
            return;
        }
        Vector3 away = Vector3.Dot(Through, kc.head.position - Foot) < 0f ? -Through : Through;
        if (InHeadOrTorso(out bool head, out bool torso, out Vector3 at) && (head || torso))
        {
            Cut cut = CutOf(w, you);
            if (cut.torso)
            {
                NetworkApe.Crushed(at, away);
                kc.CutByDoor(cut.normal, cut.off, Code);
                return;
            }
            if (head && cut.head)
            {
                NetworkApe.Crushed(at, away);
                GillaBlast.HeadCrushYou(HeadOf(), at + Vector3.up * 0.2f);
                return;
            }
        }
        foreach ((GoreSection section, Vector3 at) t in touching)
        {
            if (((int)t.section & 0xFE) == 2)
            {
                NetworkApe.TearYou(t.section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
                continue;
            }
            if (Time.time - grazedAt < 0.5f)
            {
                continue;
            }
            if (w.Hit(t.at, 0.08f, Vector3.down, out GoreSection hitSection, out Vector3 point))
            {
                grazedAt = Time.time;
                NetworkApe.WoundYou(hitSection, point);
            }
        }
    }

    // A dummy of yours met by the slab: the same as your body.
    private void MeetDummy(GillaWounds w, GillaDummy d)
    {
        if (InHeadOrTorso(out bool head, out bool torso, out Vector3 at) && (head || torso))
        {
            Cut cut = CutOf(w, d.tearing);
            Vector3 away = Vector3.Dot(Through, d.head.position - Foot) < 0f ? -Through : Through;
            if (cut.torso)
            {
                NetworkApe.Crushed(at, away);
                d.CutByDoor(cut.normal, cut.off, Code);
                return;
            }
            if (head && cut.head)
            {
                NetworkApe.Crushed(at, away);
                GillaBlast.HeadCrushDummy(d, HeadOf(), at + Vector3.up * 0.2f);
                return;
            }
        }
        foreach ((GoreSection section, Vector3 at) t in touching)
        {
            if (((int)t.section & 0xFE) == 2)
            {
                d.Tear(t.section == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
                continue;
            }
            if (Time.time - grazedAt < 0.5f)
            {
                continue;
            }
            if (w.Hit(t.at, 0.08f, Vector3.down, out GoreSection hitSection, out Vector3 point))
            {
                grazedAt = Time.time;
                d.Wound(hitSection, point);
            }
        }
    }

    // Whether the head or the torso was met, and where (the head's place before the torso's).
    private bool InHeadOrTorso(out bool head, out bool torso, out Vector3 at)
    {
        head = false;
        torso = false;
        at = touching.Count > 0 ? touching[0].at : Foot;
        foreach ((GoreSection section, Vector3 at) t in touching)
        {
            if (t.section == GoreSection.Torso)
            {
                torso = true;
                if (!head)
                {
                    at = t.at;
                }
            }
            else if (t.section == GoreSection.Head)
            {
                head = true;
                at = t.at;
            }
        }
        return head || torso;
    }

    // The middle of the head's shape (else where the body was first met).
    private static Vector3 HeadOf()
    {
        foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in shapes)
        {
            if (s.section == GoreSection.Head)
            {
                return (s.a + s.b) * 0.5f;
            }
        }
        return touching.Count > 0 ? touching[0].at : Vector3.zero;
    }
}
