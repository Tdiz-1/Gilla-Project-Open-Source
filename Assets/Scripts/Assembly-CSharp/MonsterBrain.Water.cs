// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Keeping out of the cave's water (GillaCaveWater): it won't step from dry ground into it (WetAhead),
// and one that's been in it a second (knocked in, dropped off a wall) is put on the nearest dry
// NavMesh round it on its own side of any barrier, or back home (OutOfWater).
using UnityEngine;
using UnityEngine.AI;

public partial class MonsterBrain
{
    // How long it's been in the water this time (s).
    private float wetT;

    // Times one has been taken out of the water (tests).
    public static int OutOfWaterCount { get; private set; }

    // Whether a step to `to` (feet height) takes it from dry ground into the water.
    private bool WetAhead(Vector3 to)
    {
        // Most of the world is nowhere near water: the box test is cheap, the rest only runs near it.
        if (!GillaCaveWater.Over(to, 2f)) return false;
        // Already in: it's let walk on (out).
        if (GillaCaveWater.Wet(transform.position, 0.5f)) return false;
        if (GillaCaveWater.Wet(to, 0.5f)) return true;
        RaycastHit hit;
        if (!Physics.Raycast(to + Vector3.up * 0.5f, Vector3.down, out hit, 40f, Solid, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        return GillaCaveWater.Wet(hit.point, 0.5f);
    }

    // In the water a second: out onto the nearest dry ground (true when it's moved it).
    private bool OutOfWater(float dt)
    {
        float top;
        if (!GillaCaveWater.Wet(transform.position, 0.5f, out top))
        {
            wetT = 0f;
            return false;
        }
        wetT += dt;
        if (wetT < 1f || state == State.Kill)
        {
            return false;
        }
        Vector3 to = home;
        wetT = 0f;
        Vector3 me = transform.position;
        if (MonsterNavMesh.Ready)
        {
            // Rings of 16 round it, 1.5 m further out each, out to 30 m, till one's dry.
            bool barred = MonsterNavMesh.Barred(home);
            float best;
            float far = 1.5f;
            do
            {
                best = float.MaxValue;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 0.3926991f;
                    Vector3 probe = new Vector3(me.x + Mathf.Cos(a) * far, top + 0.5f, me.z + Mathf.Sin(a) * far);
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(probe, out hit, 2.5f, -1)) continue;
                    if (GillaCaveWater.Wet(hit.position, 0.5f)) continue;
                    if (MonsterNavMesh.Barred(hit.position) != barred) continue;
                    float sqr = (hit.position - me).sqrMagnitude;
                    if (sqr < best)
                    {
                        best = sqr;
                        to = hit.position;
                    }
                }
                far += 1.5f;
            }
            while (far <= 30f && best == float.MaxValue);
        }
        cc.enabled = false;
        transform.position = to;
        cc.enabled = true;
        vy = 0f;
        speed = 0f;
        PickWander();
        OutOfWaterCount++;
        return true;
    }
}
