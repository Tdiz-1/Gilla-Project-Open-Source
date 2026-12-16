// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Keeping out of the cave's water (GillaCaveWater): it won't step from dry ground into water deeper
// than a wade (WetAhead, checked against each step it takes and each spot it picks to wander to), and
// one that ends up in it anyway (knocked in, dropped off a wall, a path run through it) walks out to
// the nearest dry ground on the NavMesh (OutOfWater); still in after a while, it's put back home.
using UnityEngine;
using UnityEngine.AI;

public partial class MonsterBrain
{
    // How long it's been in the water this time (s).
    private float wetT;
    // Where it's walking out to, and whether it found anywhere.
    private Vector3 dryAt;
    private bool dryKnown;

    // Deeper than this over its feet is water it won't walk in (m); shallower it wades through.
    private const float WadeMost = 0.3f;
    // How far under a water's floor its feet may be and still count as in it (a bed a little off the box).
    private const float BedSlack = 0.4f;
    // In the water longer than this, it's put back home (s).
    private const float WetMost = 8f;
    // How far round it looks for dry ground (m): rings of points this far out, each ring a step further.
    private static readonly float[] ShoreRings = { 1f, 2f, 3f, 4.5f, 6f, 8f };
    private const int ShoreSpokes = 10;

    // Times one has walked itself out of the water (tests).
    public static int OutOfWaterCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshWater()
    {
        OutOfWaterCount = 0;
    }

    // Whether a step to `to` (feet height) would take it into water past a wade: on the ground in water
    // that deep, or out over water from a bank (nothing under it before the water).
    private bool WetAhead(Vector3 to)
    {
        // Most of the world is nowhere near water: the box test is cheap, the ray only runs near it.
        if (!GillaCaveWater.Over(to, 1.5f)) return false;
        float top;
        RaycastHit hit;
        if (Physics.Raycast(to + Vector3.up * 0.6f, Vector3.down, out hit, 3f, Solid, QueryTriggerInteraction.Ignore))
        {
            if (!GillaCaveWater.Wet(hit.point, BedSlack, out top)) return false;
            return top - hit.point.y > WadeMost;
        }
        // No ground under the step: it'd drop into the water.
        return GillaCaveWater.Wet(to + Vector3.down * 1.5f, BedSlack, out top);
    }

    // Whether its own feet are in water past a wade (and the surface there).
    private bool InWaterNow()
    {
        float top;
        Vector3 feet = transform.position;
        return GillaCaveWater.Wet(feet, BedSlack, out top) && top - feet.y > WadeMost;
    }

    // Walking itself out of the water: true while it's doing that (Update leaves the rest for now).
    private bool OutOfWater(float dt)
    {
        if (climb != null || lurking || cc == null || !cc.enabled || state == State.Kill || !InWaterNow())
        {
            wetT = 0f;
            return false;
        }
        if (wetT <= 0f)
        {
            dryKnown = Shore(out dryAt);
            OutOfWaterCount++;
        }
        wetT += dt;
        if (!dryKnown || wetT > WetMost)
        {
            // Nowhere dry to walk to (or it's taking too long): back to where it lives.
            Debug.Log("[MonsterBrain] " + name + " couldn't get out of the water: sent home");
            cc.enabled = false;
            transform.position = home;
            cc.enabled = true;
            vy = 0f;
            speed = 0f;
            wetT = 0f;
            stuckAt = transform.position;
            stuckT = 0f;
            PickWander(null);
            return true;
        }

        // Out the shortest way: turn to the dry ground and wade to it, nothing else on its mind.
        Vector3 here = transform.position;
        float tx = dryAt.x - here.x;
        float tz = dryAt.z - here.z;
        if (tx * tx + tz * tz > 0.0001f)
        {
            float yaw = transform.eulerAngles.y;
            float targetYaw = Mathf.Atan2(tx, tz) * Mathf.Rad2Deg;
            float newYaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVel, 0.12f, turnSpeed, dt);
            transform.rotation = Quaternion.Euler(0f, newYaw, 0f);
        }
        speed = Mathf.MoveTowards(speed, walkSpeed, dt * 6f);
        vy = cc.isGrounded ? -1f : vy - dt * gravity;
        cc.Move((transform.forward * speed + Vector3.up * vy) * dt);

        AnimSpeed = speed / Mathf.Max(walkSpeed, 0.01f);
        AnimPace = Mathf.Max(0.5f, walkSpeed / Mathf.Max(clipWalkSpeed, 0.01f));
        if (animator != null)
        {
            animator.SetFloat(SpeedId, AnimSpeed, 0.1f, dt);
            animator.SetFloat(PaceId, AnimPace);
        }
        // Its wander spot may be in the water too: a fresh one once it's out.
        repathAt = 0f;
        if (!InWaterNow()) PickWander(null);
        return true;
    }

    // The nearest dry ground on the NavMesh round it (rings of points, nearest first).
    private bool Shore(out Vector3 at)
    {
        at = home;
        Vector3 me = transform.position;
        bool navMesh = MonsterNavMesh.Ready;
        for (int r = 0; r < ShoreRings.Length; r++)
        {
            float far = ShoreRings[r];
            float bestSqr = float.MaxValue;
            bool found = false;
            for (int s = 0; s < ShoreSpokes; s++)
            {
                float a = (s + 0.5f * r) * (Mathf.PI * 2f / ShoreSpokes);
                Vector3 probe = me + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * far;
                Vector3 p = probe;
                if (navMesh)
                {
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(probe, out hit, 2f, -1)) continue;
                    p = hit.position;
                }
                if (WetAhead(p)) continue;
                float sqr = (p - me).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    at = p;
                    found = true;
                }
            }
            if (found) return true;
        }
        // Nothing dry round it: home, unless that's in the water too.
        return !WetAhead(home);
    }
}
