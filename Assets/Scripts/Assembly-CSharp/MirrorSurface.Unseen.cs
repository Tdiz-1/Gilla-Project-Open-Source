// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: the shipped MirrorSurface's "unseen" pass (Loose, HideUnseen,
// HideIfUnseen, ShowUnseen, Sees).
// A players-only mirror (the shop mirrors) draws no walls, so an ape in the next room would show through
// them. Just before its pictures are made, every ape (not you), item, torn piece, body and loose thing the
// glass can't see - behind it, too far, or walled off from it - has its renderers forced off, and they come
// back straight after (before the headset's own picture), so only the reflection leaves them out.
using System.Collections.Generic;
using UnityEngine;

public partial class MirrorSurface
{
    // Loose things (not apes) a mirror may show, from Loose: blood, torn parts, ...
    private static readonly List<Transform> loose = new List<Transform>();
    // Renderers forced off for a mirror's pictures, to switch back on.
    private static readonly List<Renderer> unseen = new List<Renderer>();
    // One list for looking up a thing's renderers.
    private static readonly List<Renderer> found = new List<Renderer>();
    // What blocks the glass's sight of a thing: everything but the apes, rigs, buttons and mirror-only layers.
    private static int solid = -1;

    // The layers this mirror's camera draws (a players-only mirror also draws the loose things' layer 2).
    private int Drawn
    {
        get { return playersOnly ? reflectionMask | 4 : reflectionMask; }
    }

    // Something loose (not an ape) that mirrors may show: put on layer 2 (Ignore Raycast) so a players-only
    // mirror draws it, and left out when the glass can't see it.
    public static void Loose(GameObject thing)
    {
        if (thing == null) return;
        if (thing.layer != 2) thing.layer = 2;
        if (loose.Count >= 256) loose.RemoveAll(t => t == null);
        if (!loose.Contains(thing.transform)) loose.Add(thing.transform);
    }

    private void HideUnseen(Vector3 normal)
    {
        if (solid == -1)
            solid = ~LayerMask.GetMask("PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes", "Ignore Raycast");
        int drawn = Drawn;

        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal) continue;
            Vector3 at = ape.head != null ? ape.head.position : ape.transform.position;
            // Its head, or a little below it (its chest).
            if (Sees(at, normal, farClip)) continue;
            if (Sees(at - Vector3.up * 0.4f, normal, farClip)) continue;
            ape.GetComponentsInChildren(found);
            foreach (Renderer r in found)
            {
                if (r.forceRenderingOff) continue;
                if (((drawn >> r.gameObject.layer) & 1) == 0) continue;
                r.forceRenderingOff = true;
                unseen.Add(r);
            }
        }
        foreach (GillaItem item in GillaItem.All)
            if (item != null) HideIfUnseen(item.transform, normal, drawn);
        foreach (TornPiece piece in TornPiece.All)
            if (piece != null) HideIfUnseen(piece.transform, normal, drawn);
        foreach (GillaCorpse corpse in GillaCorpse.All)
            if (corpse != null) HideIfUnseen(corpse.transform, normal, drawn);
        for (int i = loose.Count; i > 0; )
        {
            i--;
            if (loose[i] == null) loose.RemoveAt(i);
            else HideIfUnseen(loose[i], normal, drawn);
        }
    }

    // Hides a thing's drawn renderers when the glass can't see the middle of them.
    private void HideIfUnseen(Transform thing, Vector3 normal, int drawn)
    {
        thing.GetComponentsInChildren(found);
        bool any = false;
        Bounds b = default(Bounds);
        foreach (Renderer r in found)
        {
            if (r.forceRenderingOff || !r.enabled) continue;
            if (((drawn >> r.gameObject.layer) & 1) == 0) continue;
            if (any) b.Encapsulate(r.bounds);
            else b = r.bounds;
            any = true;
        }
        if (!any) return;
        if (Sees(b.center, normal, thingsRange)) return;
        foreach (Renderer r in found)
        {
            if (r.forceRenderingOff) continue;
            if (((drawn >> r.gameObject.layer) & 1) == 0) continue;
            r.forceRenderingOff = true;
            unseen.Add(r);
        }
    }

    private void ShowUnseen()
    {
        foreach (Renderer r in unseen)
            if (r != null) r.forceRenderingOff = false;
        unseen.Clear();
    }

    // Whether the glass can see this point: in front of it, within range of it, and with a clear line from
    // it to the middle of the glass or to one of four points out towards its corners.
    private bool Sees(Vector3 at, Vector3 normal, float range)
    {
        if (Vector3.Dot(normal, at - transform.position) <= 0f) return false;
        if ((glass.bounds.ClosestPoint(at) - at).sqrMagnitude > range * range) return false;
        Bounds local = glass.localBounds;
        Transform t = glass.transform;
        Vector3 off = normal * 0.08f;
        for (int i = 0; i < 5; i++)
        {
            Vector3 p = Vector3.zero;
            if (i != 0)
                p = new Vector3(local.extents.x * ((i & 1) == 0 ? -0.7f : 0.7f),
                                local.extents.y * (i < 3 ? -0.7f : 0.7f), 0f);
            Vector3 on = t.TransformPoint(local.center + p);
            if (!Physics.Linecast(on + off, at, solid, QueryTriggerInteraction.Ignore))
                return true;
        }
        return false;
    }
}
