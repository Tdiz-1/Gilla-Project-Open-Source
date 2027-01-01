// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// A body's parts and bones (IsOff, Thing, ArmOf, ArmBones, Bone, HeadSkin, Burst), what's left of a sawn arm
// (ArmLeft), which link of an arm a point's on (LinkOn), the recycler's (ThrownBy, InHand, Recycling, GoingIn,
// Recycled), reach (Nearest, NearestOn, Distance, HowFar), holding (HoldIt, HoldAs, LetGo, TearOff, Place,
// Loosen), holds taken before the body was made here (KeepForLater, TakeOnHookLate, ForgetLateHooks,
// WaitsForHook), coming apart (Detach), and the hands holding it each frame (Hand, LateUpdate).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

public partial class GillaCorpse : MonoBehaviour
{
    // ---- parts and bones ----------------------------------------------------------------------------
    // Whether the part (1 head, 2 left arm, 3 right arm) is off the body.
    public bool IsOff(int part)
    {
        if ((uint)(part - 1) > 2u)
        {
            return false;
        }
        return off[part];
    }

    public Transform PartTransform(int part)
    {
        if ((uint)part > 3u)
        {
            return null;
        }
        return parts[part];
    }

    public bool Has(int part)
    {
        if ((uint)part > 3u)
        {
            return false;
        }
        return parts[part] != null;
    }

    // What's moved when the part is: the part itself when it's off, else the body.
    public Transform Thing(int part)
    {
        if (IsOff(part))
        {
            return parts[part];
        }
        return transform;
    }

    public TornArm ArmOf(int part)
    {
        if (!IsOff(part) || parts[part] == null)
        {
            return null;
        }
        TornArm arm;
        if (parts[part].TryGetComponent<TornArm>(out arm))
        {
            return arm;
        }
        return null;
    }

    public bool ArmBones(int part, out Transform up, out Transform lo, out Transform hand)
    {
        string side = part == 2 ? "_L" : "_R";
        lo = null;
        hand = null;
        if (!bones.TryGetValue("upperarm" + side, out up)) return false;
        if (!bones.TryGetValue("lowerarm" + side, out lo)) return false;
        return bones.TryGetValue("hand" + side, out hand);
    }

    public Transform HeadBone
    {
        get
        {
            Transform t;
            return bones.TryGetValue("head", out t) ? t : null;
        }
    }

    // Whether any of its skins has been crushed open.
    public bool Burst
    {
        get
        {
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] != null && GillaWounds.IsCrushed(skins[i].sharedMesh))
                {
                    return true;
                }
            }
            return false;
        }
    }

    // The head's skin while it's still on the body.
    public SkinnedMeshRenderer HeadSkin
    {
        get
        {
            if (!Has(1) || IsOff(1))
            {
                return null;
            }
            SkinnedMeshRenderer skin;
            return parts[1].TryGetComponent<SkinnedMeshRenderer>(out skin) ? skin : null;
        }
    }

    public Transform SpineBone
    {
        get
        {
            Transform t;
            return bones.TryGetValue("spine", out t) ? t : null;
        }
    }

    public Transform Bone(string name)
    {
        Transform t;
        return bones.TryGetValue(name, out t) ? t : null;
    }

    // ---- the recycler's -----------------------------------------------------------------------------
    // Who last let go of the part (0 the body): a PlayerId.
    public int ThrownBy(int part)
    {
        if ((uint)part > 3u)
        {
            return int.MinValue;
        }
        return thrownBy[part];
    }

    // Whether someone's holding the part (0 the body), or what it's on.
    public bool InHand(int part)
    {
        if (!Has(part))
        {
            return false;
        }
        Transform thing = Thing(part);
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && Thing(kv.Value.part) == thing)
            {
                return true;
            }
        }
        return false;
    }

    public bool Recycling(int part)
    {
        if ((uint)part > 3u)
        {
            return false;
        }
        return recycling[part];
    }

    // The part (0 the body) goes into a recycler: let go of, its physics off; what's carried in.
    public Transform GoingIn(int part)
    {
        Transform thing = Thing(part);
        recycling[part] = true;
        told[part] = true;
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && Thing(kv.Value.part) == thing)
            {
                drop.Add(kv.Key);
            }
        }
        foreach ((int, bool) key in drop)
        {
            holds.Remove(key);
        }
        TornArm arm;
        if (thing.TryGetComponent<TornArm>(out arm))
        {
            // its links go in with it
            for (int i = 1; i < 3; i++)
            {
                arm.Link(i).SetParent(thing, true);
            }
        }
        Rigidbody[] rbs = thing.GetComponentsInChildren<Rigidbody>();
        for (int i = 0; i < rbs.Length; i++)
        {
            rbs[i].isKinematic = true;
            rbs[i].detectCollisions = false;
        }
        return thing;
    }

    // The part (0 the body) is all the way in: gone.
    public void Recycled(int part)
    {
        if (part == 0)
        {
            if (Owner != Id && !live)
            {
                int i = All.IndexOf(this);
                if (i >= 0)
                {
                    Gone(i);
                }
                else
                {
                    Destroy(gameObject);
                }
                return;
            }
            // RECOVERY: unsure — the build tail-calls Hollow with this body only (no halves passed).
            Hollow(null, null);
            return;
        }
        Transform t = (uint)part <= 3u ? parts[part] : null;
        if (t == null)
        {
            return;
        }
        parts[part] = null;
        List<MeshFilter> meshes = new List<MeshFilter>(t.GetComponentsInChildren<MeshFilter>());
        TornArm arm;
        if (t.TryGetComponent<TornArm>(out arm))
        {
            arm.AddMeshes(meshes);
        }
        foreach (MeshFilter mf in meshes)
        {
            if (mf != null && mf.sharedMesh != null && (mf.sharedMesh.name.StartsWith("Corpse_") || mf.sharedMesh.name.StartsWith("Torn_")))
            {
                Destroy(mf.sharedMesh);
            }
        }
        Destroy(t.gameObject);
    }

    // ---- a sawn arm ---------------------------------------------------------------------------------
    // How much of each of an arm's three links (upper, lower, hand) is left on its skin after a saw (0 none,
    // 1 all), worked out once per mesh from where its vertices lie along the bones. Null when the arm isn't
    // sawn (a whole body's, or a live one's), it's the head, or its mesh can't be read.
    private float[] ArmLeft(int part)
    {
        string side = part == 2 ? "_L" : "_R";
        bool sawn = (uint)(part - 1) <= 2u && IsSawn(part);
        if (!sawn && (Owner == Id || live))
        {
            return null;
        }
        if (part == 1)
        {
            return null;
        }
        Transform t = parts[part];
        if (t == null)
        {
            return null;
        }
        SkinnedMeshRenderer smr;
        if (!t.TryGetComponent<SkinnedMeshRenderer>(out smr))
        {
            return null;
        }
        Mesh mesh = smr.sharedMesh;
        if (mesh == null || !mesh.isReadable)
        {
            return null;
        }
        Matrix4x4 upBind, loBind, handBind;
        if (!binds.TryGetValue("upperarm" + side, out upBind)) return null;
        if (!binds.TryGetValue("lowerarm" + side, out loBind)) return null;
        if (!binds.TryGetValue("hand" + side, out handBind)) return null;
        if (armLeftOf[part] == mesh)
        {
            return armLeft[part];
        }
        if (!sawn && StumpFlesh(part).Count == 0)
        {
            armLeftOf[part] = mesh;
            armLeft[part] = null;
            return null;
        }
        // the joints in the mesh's space, and a point past the hand (its fingers)
        Vector3 pUp = upBind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 pLo = loBind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 pHand = handBind.inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3[] line = new Vector3[4];
        line[0] = pUp;
        line[1] = pLo;
        line[2] = pHand;
        line[3] = pHand + (pHand - pLo) * 0.45f;
        float[] left = new float[3];
        Vector3[] verts = mesh.vertices;
        for (int v = 0; v < verts.Length; v++)
        {
            Vector3 at = verts[v];
            float best = float.MaxValue;
            float bestT = 0f;
            int bestK = 0;
            for (int k = 0; k < left.Length; k++)
            {
                Vector3 a = line[k];
                Vector3 ab = line[k + 1] - a;
                float f = Vector3.Dot(at - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-10f);
                float tk = 0f;
                if (f >= 0f)
                {
                    tk = f > 1f ? 1f : f;
                }
                float d = (a + ab * tk - at).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestT = tk;
                    bestK = k;
                }
            }
            for (int k = 0; k < bestK; k++)
            {
                left[k] = 1f;
            }
            if (left[bestK] > bestT)
            {
                bestT = left[bestK];
            }
            left[bestK] = bestT;
        }
        if (left[1] < 0.1f)
        {
            left[1] = 0f;
            left[2] = 0f;
        }
        if (left[2] < 0.15f)
        {
            left[2] = 0f;
        }
        for (int k = 0; k < left.Length; k++)
        {
            if (left[k] > 0.9f)
            {
                left[k] = 1f;
            }
        }
        armLeftOf[part] = mesh;
        armLeft[part] = left;
        return left;
    }

    // Which link of an arm (0 upper, 1 lower, 2 hand) a point's nearest, and its bone. A sawn arm's links
    // that are gone aren't chosen.
    public int LinkOn(int part, Vector3 at, out Transform on)
    {
        Transform up, lo, hand;
        on = parts[part];
        if (part == 1 || !ArmBones(part, out up, out lo, out hand))
        {
            return 0;
        }
        float dUp = ToLine(at, up.position, lo.position);
        float dLo = ToLine(at, lo.position, hand.position);
        Vector3 tip = hand.position + hand.up * 0.1f * hand.lossyScale.x;
        float dHand = ToLine(at, hand.position, tip);
        float[] left = ArmLeft(part);
        if (left != null)
        {
            if (!(left[1] > 0f)) dLo = float.MaxValue;
            if (!(left[2] > 0f)) dHand = float.MaxValue;
        }
        if (dUp <= dLo && dUp <= dHand)
        {
            on = up;
            return 0;
        }
        if (dLo <= dHand)
        {
            on = lo;
            return 1;
        }
        on = hand;
        return 2;
    }

    private static float ToLine(Vector3 at, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float len = ab.sqrMagnitude;
        float t = 0f;
        if (len > 1e-08f)
        {
            float f = Vector3.Dot(at - a, ab) / len;
            if (f >= 0f)
            {
                t = f > 1f ? 1f : f;
            }
        }
        Vector3 d = a + ab * t - at;
        return (float)Math.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
    }

    public void LimbStill(int part, bool still)
    {
        if (limbs[part] == null) return;
        foreach (Collider col in limbs[part])
        {
            Rigidbody rb = col != null ? col.attachedRigidbody : null;
            if (rb == null) continue;
            if (rb.isKinematic != still)
            {
                rb.isKinematic = still;
                if (!still)
                {
                    rb.WakeUp();
                }
            }
        }
    }

    // ---- reach --------------------------------------------------------------------------------------
    // The body a player holds by its middle in that hand, or null.
    public static GillaCorpse BodyIn(int by, bool right)
    {
        Hold h;
        if (!holds.TryGetValue((by, right), out h) || h.corpse == null || h.part != 0)
        {
            return null;
        }
        return h.corpse;
    }

    public bool InAHand
    {
        get
        {
            foreach (KeyValuePair<(int, bool), Hold> kv in holds)
            {
                if (kv.Value.corpse == this && kv.Value.part == 0)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // The body and part (0 its middle) nearest a point, within reach. Bodies being ripped apart are left out.
    public static bool Nearest(Vector3 at, float reach, out GillaCorpse corpse, out int part)
    {
        corpse = null;
        part = -1;
        foreach (GillaCorpse c in All)
        {
            if (c == null || c.ripping) continue;
            for (int p = 0; p < 4; p++)
            {
                if (c.parts[p] == null) continue;
                float d;
                if (p == 0)
                {
                    d = Distance(c.box, at) + 0.1f;
                }
                else if (c.off[p])
                {
                    d = Distance(c.parts[p], at);
                }
                else
                {
                    d = c.LimbDistance(p, at);
                }
                if (d < reach)
                {
                    corpse = c;
                    part = p;
                    reach = d;
                }
            }
        }
        return corpse != null;
    }

    // Which of its parts still on it (1-3) a point's nearest, within reach; 0 (the middle) when none.
    public int NearestOn(Vector3 at, float reach)
    {
        int best = 0;
        for (int p = 1; p < 4; p++)
        {
            if (parts[p] == null || off[p]) continue;
            float d = LimbDistance(p, at);
            if (d < reach)
            {
                reach = d;
                best = p;
            }
        }
        return best;
    }

    private static float Distance(Collider col, Vector3 at)
    {
        if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
        {
            return float.MaxValue;
        }
        Vector3 d = col.ClosestPoint(at) - at;
        return (float)Math.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
    }

    // How far a point (world) is from the part (0 the body).
    internal float HowFar(int part, Vector3 at)
    {
        Transform t = Thing(part);
        if (t != null)
        {
            return Distance(t, at);
        }
        return float.MaxValue;
    }

    private static float Distance(Transform t, Vector3 at)
    {
        if (!t.gameObject.activeInHierarchy)
        {
            return float.MaxValue;
        }
        TornArm arm;
        if (t.TryGetComponent<TornArm>(out arm))
        {
            float away;
            arm.Nearest(at, out away);
            return away;
        }
        Collider col;
        if (t.TryGetComponent<Collider>(out col))
        {
            return Distance(col, at);
        }
        Renderer rend;
        if (t.TryGetComponent<Renderer>(out rend))
        {
            return Mathf.Sqrt(rend.bounds.SqrDistance(at));
        }
        return (t.position - at).magnitude;
    }

    // ---- holding ------------------------------------------------------------------------------------
    // A player takes hold of a part (its link in part >> LinkShift). A body not made here yet, taken by its
    // middle in the right hand while the player's grapple hook is out, is held as soon as it's made.
    public static void HoldIt(PlayerRef by, bool right, int id, int part, Vector3 pos, Quaternion rot)
    {
        GillaCorpse c = HoldAs(by, right, id, part, pos, rot, false, default(SkewerBlades.Ride));
        if (c != null)
        {
            if (right)
            {
                lateHooks.Remove(id);
            }
            return;
        }
        if ((part & PartOnly) == 0 && right && Find(id) == null && HookOf(by.PlayerId) != null)
        {
            KeepForLater(by, id, part, pos, rot);
        }
    }

    // A hold kept for a body that isn't made yet (3 s at most); stale ones go.
    private static void KeepForLater(PlayerRef by, int id, int part, Vector3 pos, Quaternion rot)
    {
        float now = Time.time;
        lateGone.Clear();
        foreach (KeyValuePair<int, LateHook> kv in lateHooks)
        {
            if (kv.Value.until < now)
            {
                lateGone.Add(kv.Key);
            }
        }
        foreach (int key in lateGone)
        {
            lateHooks.Remove(key);
        }
        lateHooks[id] = new LateHook { by = by, part = part, pos = pos, rot = rot, until = now + 3f };
    }

    // The body's just been made here: a hold kept for it is taken now (on its hook), if it's still fresh.
    private static void TakeOnHookLate(int id)
    {
        if (lateHooks.Count == 0)
        {
            return;
        }
        LateHook h;
        if (!lateHooks.TryGetValue(id, out h))
        {
            return;
        }
        lateHooks.Remove(id);
        if (Time.time > h.until)
        {
            return;
        }
        if (HookOf(h.by.PlayerId) == null)
        {
            return;
        }
        HoldAs(h.by, true, id, h.part, h.pos, h.rot, false, default(SkewerBlades.Ride));
    }

    // The player let go: the holds kept for them go.
    private static void ForgetLateHooks(PlayerRef by)
    {
        if (lateHooks.Count == 0)
        {
            return;
        }
        lateGone.Clear();
        foreach (KeyValuePair<int, LateHook> kv in lateHooks)
        {
            if (kv.Value.by == by)
            {
                lateGone.Add(kv.Key);
            }
        }
        foreach (int key in lateGone)
        {
            lateHooks.Remove(key);
        }
    }

    // Whether any part of the body (by id) hangs on someone's hook.
    public static bool OnAHook(int id)
    {
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse != null && kv.Value.corpse.Id == id && OnTheHook(kv.Key, kv.Value))
            {
                return true;
            }
        }
        return false;
    }

    // Whether a hold's waiting for the body (by id) to be made.
    public static bool WaitsForHook(int id)
    {
        return lateHooks.ContainsKey(id);
    }

    // The hold itself: whoever else held the same thing lets go; the thing's physics stop. Null when there's
    // no such body or part, or it's going into a recycler.
    private static GillaCorpse HoldAs(PlayerRef by, bool right, int id, int part, Vector3 pos, Quaternion rot, bool blade, SkewerBlades.Ride ride)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return null;
        }
        int p = part & PartOnly;
        if (!c.Has(p))
        {
            return null;
        }
        Transform thing = c.Thing(p);
        int held = c.IsOff(p) ? p : 0;
        if (c.recycling[held])
        {
            return null;
        }
        List<(int, bool)> drop = new List<(int, bool)>();
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == c && c.Thing(kv.Value.part) == thing)
            {
                drop.Add(kv.Key);
            }
        }
        foreach ((int, bool) key in drop)
        {
            holds.Remove(key);
        }
        holds[(by.PlayerId, right)] = new Hold { corpse = c, part = held, pos = pos, rot = rot, blade = blade, ride = ride };
        TornArm arm;
        if (thing.TryGetComponent<TornArm>(out arm))
        {
            arm.Hold(part >> LinkShift, by.PlayerId, right, pos, rot);
        }
        else
        {
            Rigidbody rb;
            if (thing.TryGetComponent<Rigidbody>(out rb))
            {
                rb.isKinematic = true;
            }
        }
        return c;
    }

    // A player lets go: it's thrown (by them) as it was going. Off a hook, the hook lets go of it; slid all the
    // way off a blade, the blade sounds it.
    public static void LetGo(PlayerRef by, bool right, Vector3 at, Quaternion rot, Vector3 velocity, Vector3 spin)
    {
        if (right)
        {
            ForgetLateHooks(by);
        }
        Hold h;
        if (!holds.TryGetValue((by.PlayerId, right), out h)) return;
        holds.Remove((by.PlayerId, right));
        if (right && h.corpse != null)
        {
            GrappleHook hook = HookOf(by.PlayerId);
            if (hook != null)
            {
                hook.Release(h.corpse);
            }
        }
        if (h.corpse == null) return;
        if (!h.corpse.Has(h.part)) return;
        Transform thing = h.corpse.Thing(h.part);
        if (h.blade && h.ride.driven && h.ride.along >= 0.95f)
        {
            SkewerBlades blades = BladesOf(by.PlayerId);
            if (blades != null && blades.Has(right))
            {
                blades.OffSound(blades.Tip(right), blades.Way(right));
            }
        }
        h.corpse.told[h.part] = false;
        h.corpse.thrownBy[h.part] = by.PlayerId;
        TornPiece tp;
        if (thing.TryGetComponent<TornPiece>(out tp))
        {
            tp.Again();
        }
        TornArm arm;
        if (thing.TryGetComponent<TornArm>(out arm))
        {
            arm.LetGo(at, rot, velocity, spin);
            return;
        }
        thing.SetPositionAndRotation(at, rot);
        Rigidbody rb;
        if (!thing.TryGetComponent<Rigidbody>(out rb)) return;
        rb.position = at;
        rb.rotation = rot;
        rb.isKinematic = false;
        rb.linearVelocity = velocity;
        rb.angularVelocity = spin;
        rb.WakeUp();
    }

    // Whether the part (0 the body), loose and let go of, has just come to rest (still 1.5 s): where it lies.
    // Told once (it's sent to the room then).
    public bool NewlyAtRest(int i, out Vector3 at, out Quaternion rot)
    {
        Rigidbody rb = null;
        at = Vector3.zero;
        rot = default(Quaternion);
        if (i != 0 && !IsOff(i))
        {
            return false;
        }
        Transform t = parts[i];
        TornArm arm = ArmOf(i);
        if (t != null && !told[i] && t.TryGetComponent<Rigidbody>(out rb) && !rb.isKinematic && !(arm != null && arm.InHand))
        {
            Vector3 end = arm != null ? arm.FarLink.position : t.position;
            bool moved;
            if (stillSince[i] <= 0f)
            {
                moved = true;
            }
            else if ((t.position - stillAt[i]).sqrMagnitude > 0.0004f)
            {
                moved = true;
            }
            else if ((end - stillEnd[i]).sqrMagnitude > 0.0004f)
            {
                moved = true;
            }
            else
            {
                moved = Quaternion.Angle(t.rotation, stillTurned[i]) > 3f;
            }
            if (moved)
            {
                stillSince[i] = Time.time;
                stillAt[i] = t.position;
                stillEnd[i] = end;
                stillTurned[i] = t.rotation;
            }
            if (Time.time - stillSince[i] < 1.5f)
            {
                return false;
            }
            told[i] = true;
            at = t.position;
            rot = t.rotation;
            return true;
        }
        stillSince[i] = 0f;
        return false;
    }


    // Let go of where it's held by nothing: unless someone holds it by its middle, its physics go on again.
    public void Loosen()
    {
        bool held = false;
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == this && kv.Value.part == 0)
            {
                held = true;
                break;
            }
        }
        if (!held)
        {
            Rigidbody rb;
            if (TryGetComponent<Rigidbody>(out rb))
            {
                rb.isKinematic = false;
            }
            told[0] = false;
        }
    }

    // Where the room says a loose part (0 the body) lies: put there (unless someone's holding it).
    public static void Place(int id, int part, Vector3 at, Quaternion rot)
    {
        GillaCorpse c = Find(id);
        if (c == null)
        {
            return;
        }
        int p = part & PartOnly;
        if (!c.Has(p))
        {
            return;
        }
        if (p != 0 && !c.IsOff(p))
        {
            return;
        }
        if (c.recycling[p])
        {
            return;
        }
        Transform t = c.parts[p];
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            if (kv.Value.corpse == c && kv.Value.part == p)
            {
                return;
            }
        }
        c.told[p] = true;
        TornArm arm;
        if (t.TryGetComponent<TornArm>(out arm))
        {
            arm.Place(part >> LinkShift, at, rot);
            return;
        }
        t.SetPositionAndRotation(at, rot);
        Rigidbody rb;
        if (!t.TryGetComponent<Rigidbody>(out rb))
        {
            return;
        }
        rb.position = at;
        rb.rotation = rot;
        if (rb.isKinematic)
        {
            return;
        }
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        if (p == 0)
        {
            rb.isKinematic = true;
        }
        else
        {
            rb.Sleep();
        }
    }

    // A player tears a part (1-3) off the body in their hand: it comes off and they hold it by its middle.
    public static void TearOff(PlayerRef by, bool right, int id, int part, Quaternion rot)
    {
        int p = part & PartOnly;
        GillaCorpse c = Find(id);
        if (p < 1 || p > 3 || c == null)
        {
            return;
        }
        if (c.parts[p] == null)
        {
            return;
        }
        c.Detach(p);
        Transform t = c.parts[p];
        Vector3 mid;
        TornArm arm;
        Renderer renderer;
        if (t.TryGetComponent<TornArm>(out arm))
        {
            mid = rot * arm.MiddleOf(part >> LinkShift);
        }
        else
        {
            Vector3 local = Vector3.zero;
            if (t.TryGetComponent<Renderer>(out renderer))
            {
                local = Quaternion.Inverse(t.rotation) * (renderer.bounds.center - t.position);
            }
            mid = rot * local;
            part = p;
        }
        HoldIt(by, right, id, part, -mid, rot);
    }

    // The part (1-3) comes off the body: a piece of its own (an arm's links: TornArm; else a loose hull and
    // a TornPiece), bleeding from its stump, with strands of flesh between.
    private void Detach(int part)
    {
        Transform t = parts[part];
        if (t == null)
        {
            return;
        }
        if (off[part])
        {
            return;
        }
        off[part] = true;
        GillaSquish.Pause(null, this);
        CapsNow();
        bool tearing = GillaPull.Tearing(this, (ApePart)(part - 1));
        if (part == 1)
        {
            GillaSqueeze.Done(this, true);
        }
        SkinnedMeshRenderer skinned;
        if (t.TryGetComponent<SkinnedMeshRenderer>(out skinned))
        {
            t = Cut(part, skinned);
            parts[part] = t;
        }
        t.SetParent(null, true);
        TornPiece piece;
        TornArm arm;
        if (t.TryGetComponent<TornArm>(out arm))
        {
            for (int k = 0; k < 3; k++)
            {
                IgnoreYou(arm.Shape(k));
            }
            Collider[] cols = GetComponentsInChildren<Collider>();
            for (int k = 0; k < cols.Length; k++)
            {
                arm.Ignore(cols[k]);
            }
            piece = arm.Piece;
        }
        else
        {
            List<Collider> hull = GillaLooseHull.Add(t);
            Rigidbody rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = part == 1 ? 3f : 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.angularDamping = 0.5f;
            Collider[] mine = GetComponentsInChildren<Collider>();
            foreach (Collider col in hull)
            {
                IgnoreYou(col);
                for (int k = 0; k < mine.Length; k++)
                {
                    Physics.IgnoreCollision(col, mine[k]);
                }
            }
            piece = t.gameObject.AddComponent<TornPiece>();
        }
        piece.dropSounds = dropSounds;
        if (hurtHere != null)
        {
            hurtHere.PartOff((ApePart)(part - 1), t);
        }
        if (stumps[part] != null)
        {
            stumps[part].SetActive(true);
        }
        Transform wound = wounds[part];
        if (wound == null)
        {
            return;
        }
        TornPiece bleeds;
        if (t.TryGetComponent<TornPiece>(out bleeds))
        {
            bleeds.BleedsFrom(wound.position);
        }
        Sfx.Play(tearSounds, wound.position, 1f, 0.9f, 1.08f);
        if (tearing)
        {
            GillaPull.WetSnap(wound.position);
        }
        if (blood != null)
        {
            Vector3 centre = box != null ? box.center : Vector3.zero;
            Vector3 middle = transform.TransformPoint(centre);
            Vector3 dir = ((wound.position - middle).normalized + Vector3.up).normalized;
            Blood.Burst(wound.position, dir, blood, 0.6f);
            Blood.Spray(wound, dir, blood, 3f, 70, 4, 1f);
        }
        GillaSplatter.Around(wound.position, part == 1 ? 1.2f : 0.9f, null);
        Vector3 scale = transform.lossyScale;
        float width = part == 1 ? 0.065f : 0.05f;
        GillaStrands.Between(wound, t, wound.position, wound.position - transform.position, Vector3.zero, width * scale.y, 0f, part == 1 ? 18 : 15, scale.y);
    }

    // A player's hand that holds things (theirs: the follower; another's: their ape's hand); on a blade, the
    // blade's proxy.
    public static Transform Hand(int by, bool right)
    {
        Hold h;
        if (holds.TryGetValue((by, right), out h) && h.blade)
        {
            SkewerBlades blades = BladesOf(by);
            if (blades != null && blades.Has(right))
            {
                return blades.Proxy(right);
            }
        }
        NetworkApe local = NetworkApe.Local;
        int me = local == null ? PlayerRef.None.PlayerId : local.owner;
        if (me == by && MonsterPlayer.Local != null)
        {
            return right ? MonsterPlayer.Local.rightFollower : MonsterPlayer.Local.leftFollower;
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape.owner == by)
            {
                return right ? ape.rightHand : ape.leftHand;
            }
        }
        return null;
    }

    private void LateUpdate()
    {
        if (Time.time >= goneAt)
        {
            Clear(Owner);
            return;
        }
        DrillHoldRuns();
        holdSeam *= Mathf.Exp(Time.deltaTime * -16f);
        if (headOn && !OnABlade() && !OnAHook())
        {
            HeadOn(false);
        }
        for (int i = coming.Count - 1; i >= 0; i--)
        {
            (Task<object> made, Transform on, Matrix4x4 bind, string name, Material material) item = coming[i];
            if (!item.made.IsCompleted)
            {
                continue;
            }
            coming.RemoveAt(i);
            if (item.made.IsFaulted)
            {
                Exception e = item.made.Exception;
                Debug.LogError("[GillaCorpse] a bone wouldn't break: " + (e == null ? null : e.ToString()));
            }
            else if (item.on != null)
            {
                AddBone(item.made.Result, item.on, item.bind, item.name, item.material);
            }
        }
        foreach (KeyValuePair<(int, bool), Hold> kv in holds)
        {
            Hold hold = kv.Value;
            if (hold.corpse != this)
            {
                continue;
            }
            // on a blade, the blade moves it
            if (hold.blade && BladesOf(kv.Key.Item1) != null)
            {
                continue;
            }
            // on a hook, the hook does
            if (OnTheHook(kv.Key, hold))
            {
                continue;
            }
            Transform hand = Hand(kv.Key.Item1, kv.Key.Item2);
            Transform thing = Thing(hold.part);
            if (hand == null || thing == null)
            {
                continue;
            }
            TornArm arm;
            if (thing.TryGetComponent<TornArm>(out arm))
            {
                continue;
            }
            Vector3 seam = hold.part == 0 ? holdSeam : Vector3.zero;
            thing.SetPositionAndRotation(hand.position + hand.rotation * hold.pos + seam, hand.rotation * hold.rot);
        }
    }
}
