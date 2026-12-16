// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's "unseen" pass (MirrorSurface.Loose / HideUnseen / HideIfUnseen / ShowUnseen / Sees /
// Drawn, fields thingsRange, loose, unseen, found, solid).
// The mirror camera draws every ape (and loose thing: torn-off parts, bodies, anything handed to Loose)
// in its view of the reflected world, though the glass can't show what's behind it, and a players-only
// mirror draws no walls, so an ape in the next room would show through them. Just before its pictures
// are made, everything the glass can't see - on the wrong side of it, further than thingsRange, or
// walled off from it - has its renderers switched off, and they go back on straight after (before the
// headset's own picture), so only the reflection leaves them out.
using System.Collections.Generic;
using UnityEngine;

public partial class MirrorSurface
{
    // Further from the glass than this (m) and a thing isn't drawn in it.
    private float thingsRange = 25f;
    // Loose things (not apes) a mirror may show, from Loose: torn parts, bodies, ...
    private static readonly List<Transform> loose = new List<Transform>();
    // Renderers switched off for this mirror's pictures, to switch back on.
    private readonly List<Renderer> unseen = new List<Renderer>();
    // One list for looking up a thing's renderers.
    private readonly List<Renderer> found = new List<Renderer>();
    // What blocks the glass's sight of a thing (world geometry).
    private int solid = -1;

    // The layers this mirror's camera draws: nothing else needs hiding.
    private int Drawn
    {
        get { return mirrorCam != null ? mirrorCam.cullingMask : reflectionMask.value; }
    }

    // Something loose (not an ape) that mirrors may show: they leave it out when they can't see it.
    public static void Loose(GameObject thing)
    {
        loose.RemoveAll(t => t == null);
        if (thing == null) return;
        Transform t2 = thing.transform;
        if (!loose.Contains(t2)) loose.Add(t2);
    }

    private void HideUnseen(Vector3 normal)
    {
        unseen.Clear();
        if (solid == -1)
        {
            solid = LayerMask.GetMask("Default");
        }
        int drawn = Drawn;
        List<NetworkApe> apes = NetworkApe.All;
        for (int i = 0; i < apes.Count; i++)
        {
            NetworkApe a = apes[i];
            if (a == null) continue;
            Transform body = a.ape != null ? a.ape.transform : a.transform;
            Vector3 at = a.head != null ? a.head.position : body.position;
            HideIfUnseen(body, at, normal, drawn);
        }
        for (int i = loose.Count - 1; i >= 0; i--)
        {
            Transform t = loose[i];
            if (t == null)
            {
                loose.RemoveAt(i);
                continue;
            }
            HideIfUnseen(t, normal, drawn);
        }
    }

    private void HideIfUnseen(Transform thing, Vector3 normal, int drawn)
    {
        if (thing == null) return;
        HideIfUnseen(thing, thing.position, normal, drawn);
    }

    private void HideIfUnseen(Transform thing, Vector3 at, Vector3 normal, int drawn)
    {
        if (thing == null || !thing.gameObject.activeInHierarchy) return;
        if (Sees(at, normal, thingsRange)) return;
        found.Clear();
        thing.GetComponentsInChildren(false, found);
        for (int i = 0; i < found.Count; i++)
        {
            Renderer r = found[i];
            if (r == null || !r.enabled) continue;
            if ((drawn & (1 << r.gameObject.layer)) == 0) continue;
            r.enabled = false;
            unseen.Add(r);
        }
        found.Clear();
    }

    private void ShowUnseen()
    {
        for (int i = 0; i < unseen.Count; i++)
        {
            if (unseen[i] != null) unseen[i].enabled = true;
        }
        unseen.Clear();
    }

    // Whether the glass can see this point: on the side it reflects (a body's width of slack, for one
    // half through it), within range, and not walled off from it.
    private bool Sees(Vector3 at, Vector3 normal, float range)
    {
        Vector3 pos = transform.position;
        Vector3 d = at - pos;
        if (d.sqrMagnitude > range * range) return false;
        if (Vector3.Dot(d, normal) < -0.35f) return false;
        if (glass == null || solid == 0) return true;
        Bounds b = glass.bounds;
        // Towards the glass a little in from its nearest point (its frame mustn't count as a wall).
        Vector3 on = Vector3.Lerp(b.ClosestPoint(at), b.center, 0.2f) + normal * 0.1f;
        if ((on - at).sqrMagnitude < 0.04f) return true;
        return !Physics.Linecast(at, on, solid, QueryTriggerInteraction.Ignore);
    }
}
