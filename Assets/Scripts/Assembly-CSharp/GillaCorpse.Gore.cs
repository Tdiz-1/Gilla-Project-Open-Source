// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// A body's gore beyond its wounds (the user, 2026-12: "multiple cuts", "a gore budget", saws and the sledge on
// dead bodies and their halves):
//  * SawSkin: the skin a saw cuts for a part: the part's own while it's on, and once it's sawn off what's
//    left of it (its stump), so a sawn part is sawn again, shorter, as a live player's is.
//  * Loosen: a body made one loose piece where it lies (its skins baked as they're posed, GillaChunks.Flatten)
//    and gone itself. LoosenParts: made a loose piece a part (its middle, head and arms, each with what's
//    drawn by it: GillaChunks.FlattenParts): what a body broken into chunks bursts into (Crush's fist), and
//    what a half a saw touches is made (LoosenHalf), so the blade cuts the part it's in, each part few enough
//    triangles to be cut on Quest. Its parts that were off lie loose from then.
//  * Budget: too many bodies about (GillaGoreBudget), the oldest goes, unless someone's holding, cutting or
//    recycling it.
//  * Knock: a hit on a body that can't be wounded (a half): pushed there, bleeding where it was hit.
using System.Collections.Generic;
using UnityEngine;

public partial class GillaCorpse
{
    // A body's halves' loose piece, in its key: not one of its parts (GillaChunks' chunks are 7).
    public const byte HalfPart = 8;

    // The skins of parts sawn off, kept on the body cut (what a saw cuts again).
    private readonly SkinnedMeshRenderer[] stumpSkins = new SkinnedMeshRenderer[4];
    // How many times each part's stump has been sawn again (its pieces' keys).
    private readonly int[] recuts = new int[4];

    private static readonly Dictionary<int, float> oldestOf = new Dictionary<int, float>();
    // Fur copies of bodies made loose pieces, let go once their pieces have had time to go.
    private static readonly List<Texture> fursLeft = new List<Texture>();
    private static float fursFreeAt = float.MaxValue;
    private static readonly List<MeshFilter> meshesOf = new List<MeshFilter>();

    // ---- sawn again -----------------------------------------------------------------------------------
    // The skin a saw cuts for part i: its own while it's on; sawn off, its stump while there's one.
    private SkinnedMeshRenderer SawSkin(int i, ApePart part)
    {
        if (i < 1 || i > 3)
        {
            return null;
        }
        if (!off[i] && parts[i] != null)
        {
            return parts[i].GetComponent<SkinnedMeshRenderer>();
        }
        if (!IsSawn(i))
        {
            return null;
        }
        SkinnedMeshRenderer s = stumpSkins[i];
        if (s == null || !s.enabled || s.sharedMesh == null || !s.gameObject.activeInHierarchy)
        {
            return null;
        }
        GillaWounds w = Hurt;
        return w != null && w.Stump(part) ? s : null;
    }

    // ---- made a loose piece ----------------------------------------------------------------------------
    // The body as one loose piece (key: what it's known as on every headset), and the body gone. Null when
    // none could be made (it's left as it was).
    internal static GillaPieceId Loosen(GillaCorpse c, string name, PieceKey key)
    {
        if (!MayLoosen(c))
        {
            return null;
        }
        GillaPieceId whole = GillaChunks.Flatten(c.gameObject, name, c.blood);
        if (whole == null)
        {
            return null;
        }
        GillaSlice.Name(whole.gameObject, key, null);
        whole.blood = c.blood;
        loosened.Clear();
        loosened.Add(whole);
        LetGoOf(c, loosened);
        loosened.Clear();
        return whole;
    }

    private static readonly List<GillaPieceId> loosened = new List<GillaPieceId>();

    // Gone, or being torn or cut (its halves are being made from it): left as it is.
    private static bool MayLoosen(GillaCorpse c)
    {
        return c != null && !c.ripping && c.GetComponent<GillaDoorCut>() == null;
    }

    // The body as loose pieces, one a part (GillaChunks.FlattenParts: its middle, head and arms, each with
    // what's drawn by it), and the body gone. Each is known on every headset as (Body, its id,
    // GillaChunks.PartsFrom + which part, 0). Null when none could be made (it's left as it was).
    internal static List<GillaPieceId> LoosenParts(GillaCorpse c, string name)
    {
        if (!MayLoosen(c))
        {
            return null;
        }
        List<GillaPieceId> made = GillaChunks.FlattenParts(c.gameObject, name, c.blood, out List<int> kinds);
        if (made == null || made.Count == 0)
        {
            return null;
        }
        for (int i = 0; i < made.Count; i++)
        {
            GillaSlice.Name(made[i].gameObject, new PieceKey(PieceKey.Body, c.Id, (byte)(GillaChunks.PartsFrom + kinds[i]), 0), null);
            made[i].blood = c.blood;
            // they thud as the body did when they land (and the chunks cut from them, which take their sounds)
            TornPiece tp = made[i].GetComponent<TornPiece>();
            if (tp != null) tp.dropSounds = c.dropSounds;
        }
        LetGoOf(c, made);
        return made;
    }

    // The body's let go of as the pieces made of it take its place: what they share with it theirs, its
    // holds, pulls and loose parts let go, and the body gone.
    private static void LetGoOf(GillaCorpse c, List<GillaPieceId> pieces)
    {
        for (int k = 0; k < pieces.Count; k++)
        {
            GillaPieceId piece = pieces[k];
            if (piece == null)
            {
                continue;
            }
            // the baked meshes it shares with the body are the piece's from now (destroyed with it)
            meshesOf.Clear();
            piece.GetComponentsInChildren(true, meshesOf);
            for (int i = 0; i < meshesOf.Count; i++)
            {
                Mesh m = meshesOf[i] != null ? meshesOf[i].sharedMesh : null;
                if (m != null && (m.name.StartsWith("Corpse_") || m.name.StartsWith("Torn_")))
                {
                    GillaOwnMeshes.Own(piece.gameObject, m);
                }
            }
            meshesOf.Clear();
            // and any the body's own pieces would have destroyed with it
            GillaChunks.HandOver(c.gameObject, piece);
        }
        c.LetPartsLoose();
        // its pulls and holds let go; what was sliced off it is nobody's body's now
        GillaPull.Done(c);
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == c) drop.Add(kv.Key);
        }
        foreach ((int, bool) k in drop) holds.Remove(k);
        for (int i = 0; i < GillaPieceId.All.Count; i++)
        {
            GillaPieceId p = GillaPieceId.All[i];
            if (p != null && p.body == c) p.body = null;
        }
        All.Remove(c);
        // its own copies of the materials: nothing draws with them now (the piece and its parts own theirs)
        foreach (Material m in c.copies.Values)
        {
            if (m != null) Destroy(m);
        }
        c.copies.Clear();
        // its furs' copies are drawn by the piece's materials (and its pieces' after it's cut): let go when
        // every piece that could have them is gone (FreeFurs)
        foreach (Texture t in c.furs.Values)
        {
            if (t != null) fursLeft.Add(t);
        }
        c.furs.Clear();
        if (fursLeft.Count > 0)
        {
            fursFreeAt = Time.time + GillaGoreBudget.PieceLife * 2f + 5f;
        }
        c.gameObject.SetActive(false);
        Destroy(c.gameObject, 0.5f);
    }

    // Its parts that were off (lying by it, or in a hand) are loose pieces of their own from now: their own
    // materials and meshes, and timing out as loose pieces do.
    private void LetPartsLoose()
    {
        for (int p = 1; p < 4; p++)
        {
            Transform t = parts[p];
            if (!off[p] || t == null || t.IsChildOf(transform))
            {
                continue;
            }
            parts[p] = null;
            TornPiece tp = t.GetComponent<TornPiece>();
            if (tp == null)
            {
                continue;
            }
            TornArm arm = t.GetComponent<TornArm>();
            meshesOf.Clear();
            t.GetComponentsInChildren(true, meshesOf);
            if (arm != null)
            {
                arm.CopyMaterials(tp.Own);
                arm.AddMeshes(meshesOf);
            }
            else
            {
                MeshRenderer[] rs = t.GetComponentsInChildren<MeshRenderer>(true);
                for (int k = 0; k < rs.Length; k++)
                {
                    rs[k].sharedMaterials = tp.Own(rs[k].sharedMaterials);
                }
            }
            for (int k = 0; k < meshesOf.Count; k++)
            {
                Mesh m = meshesOf[k] != null ? meshesOf[k].sharedMesh : null;
                if (m != null && (m.name.StartsWith("Corpse_") || m.name.StartsWith("Torn_")))
                {
                    GillaOwnMeshes.Own(t.gameObject, m);
                }
            }
            meshesOf.Clear();
            tp.enabled = true;
        }
    }

    // A half (or any body that can't be wounded as one) as loose pieces a saw can slice, a part each (its
    // middle, head, arms: LoosenParts), going as it was: the blade cuts the part it's in, not every part of the
    // half its plane goes through, and each is few enough triangles to be cut on Quest (a whole half could be
    // more than GillaSlice's cap there: made one stiff piece the saw then couldn't cut). Their keys are
    // (Body, its id, GillaChunks.PartsFrom + the part, 0) on every headset. Null when none could be made.
    internal static List<GillaPieceId> LoosenHalf(GillaCorpse c)
    {
        if (c == null || !c.gameObject.activeInHierarchy || !MayLoosen(c))
        {
            return null;
        }
        for (int i = 0; i < 4; i++)
        {
            if (c.InHand(i)) return null;   // someone's holding it: it stays a body till they let go
        }
        Vector3 going = c.GoingNow;
        List<GillaPieceId> made = LoosenParts(c, "Half_" + c.Id);
        if (made == null)
        {
            return null;
        }
        for (int i = 0; i < made.Count; i++)
        {
            GillaPieceId p = made[i];
            Rigidbody rb = p.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.linearVelocity = going;
            }
            p.bornAt = Time.time - 10f;   // it's no new piece: a saw cuts it at once
        }
        return made;
    }

    // Whether this body is one a saw slices as a piece (a half), not wounds as a body.
    internal bool SlicedAsPiece
    {
        get { return IsHalf && !ripping && gameObject.activeInHierarchy && GetComponent<GillaDoorCut>() == null; }
    }

    // ---- hit where it can't be wounded --------------------------------------------------------------
    // A blow on a half (or a body being cut): the nearest of its bones pushed the way it was hit, and blood
    // where it landed. Here only (a body's physics is each headset's own).
    internal void Knock(Vector3 at, Vector3 push)
    {
        Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>();
        Rigidbody best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < rbs.Length; i++)
        {
            Rigidbody rb = rbs[i];
            if (rb == null || rb.isKinematic) continue;
            float d = (rb.worldCenterOfMass - at).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = rb;
            }
        }
        if (best != null)
        {
            best.AddForceAtPosition(Vector3.ClampMagnitude(push, 14f) * best.mass * 0.6f, at, ForceMode.Impulse);
        }
        if (blood != null)
        {
            Vector3 way = push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.up;
            Blood.Burst(at, (way + Vector3.up * 0.4f).normalized, blood, 0.6f);
        }
        GillaSplatter.Around(at, 0.8f, null);
    }

    // The nearest point on it to `at` (its colliders), within reach; false when it's further off (or it's
    // being torn or cut).
    internal bool Touches(Vector3 at, float reach, out Vector3 on)
    {
        on = at;
        if (ripping || GetComponent<GillaDoorCut>() != null)
        {
            return false;   // being torn or cut: left to it
        }
        float best = reach * reach;
        bool any = false;
        Collider[] cs = GetComponentsInChildren<Collider>();
        for (int i = 0; i < cs.Length; i++)
        {
            Collider col = cs[i];
            if (col == null || !col.enabled || col.isTrigger) continue;
            Vector3 p = col.ClosestPoint(at);
            float d = (p - at).sqrMagnitude;
            if (d <= best)
            {
                best = d;
                on = p;
                any = true;
            }
        }
        return any;
    }

    // ---- the budget ----------------------------------------------------------------------------------
    // More than `most` bodies about (a body and its halves count once): the oldest that may go is gone.
    // True when one went.
    internal static bool Budget(int most)
    {
        oldestOf.Clear();
        for (int i = 0; i < All.Count; i++)
        {
            GillaCorpse c = All[i];
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            float at;
            if (!oldestOf.TryGetValue(c.Owner, out at) || c.MadeAt < at)
            {
                oldestOf[c.Owner] = c.MadeAt;
            }
        }
        if (oldestOf.Count <= most || StayPut)
        {
            return false;
        }
        int pick = 0;
        float pickAt = float.MaxValue;
        bool found = false;
        foreach (KeyValuePair<int, float> kv in oldestOf)
        {
            if (kv.Value < pickAt && MayGo(kv.Key))
            {
                pick = kv.Key;
                pickAt = kv.Value;
                found = true;
            }
        }
        if (!found)
        {
            return false;
        }
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (i >= All.Count) continue;
            if (All[i] == null || All[i].Owner == pick)
            {
                Gone(i);
            }
        }
        return true;
    }

    // The fur copies of bodies made loose pieces, let go once the pieces they were drawn on have had their
    // time (a piece lives GillaGoreBudget.PieceLife at most, but not while it's held: then later).
    internal static void FreeFurs()
    {
        if (fursLeft.Count == 0 || Time.time < fursFreeAt)
        {
            return;
        }
        for (int i = 0; i < TornPiece.All.Count; i++)
        {
            TornPiece t = TornPiece.All[i];
            if (t != null && t.HeldNow)
            {
                fursFreeAt = Time.time + 5f;
                return;
            }
        }
        for (int i = 0; i < fursLeft.Count; i++)
        {
            if (fursLeft[i] != null) Destroy(fursLeft[i]);
        }
        fursLeft.Clear();
        fursFreeAt = float.MaxValue;
    }

    // Nobody's holding it (or a part of it), cutting it, or feeding it to a recycler.
    private static bool MayGo(int owner)
    {
        for (int i = 0; i < All.Count; i++)
        {
            GillaCorpse c = All[i];
            if (c == null || c.Owner != owner) continue;
            if (c.ripping || c.GetComponent<GillaDoorCut>() != null) return false;
            for (int p = 0; p < 4; p++)
            {
                if (c.InHand(p) || c.Recycling(p)) return false;
            }
        }
        return true;
    }
}
