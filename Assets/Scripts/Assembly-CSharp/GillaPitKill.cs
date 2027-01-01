// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// A pit room: your eyes going into the pit box kill you (KillCam.DieInPit); a monster walking into the room
// is put back on the floor it last stood on outside. Monsters' brains ask InRoom / Fallen to keep out.
using System.Collections.Generic;
using UnityEngine;

public class GillaPitKill : MonoBehaviour
{
    [Tooltip("Where your eyes mean you've gone in: in this object's parent's space. Its width and depth are the whole room's.")]
    public Bounds pits;
    private const float RoomOver = 12f;
    private const float LookEvery = 0.25f;
    private static readonly List<GillaPitKill> live = new List<GillaPitKill>();
    private Vector3 outside;
    private bool wasOutside;
    private float lookAt;

    private void OnEnable()
    {
        live.Add(this);
    }

    private void OnDisable()
    {
        live.Remove(this);
    }

    public bool Covers(Vector3 at)
    {
        if (!(transform.parent == null))
        {
            Vector3 local = transform.parent.InverseTransformPoint(at);
            float c = pits.center.x;
            float e = pits.extents.x;
            if (c - e <= local.x)
            {
                if (c + e < local.x)
                {
                    return false;
                }
                c = pits.center.z;
                e = pits.extents.z;
                if (local.z < c - e)
                {
                    return false;
                }
                if (c + e < local.z)
                {
                    return false;
                }
                c = pits.center.y;
                e = pits.extents.y;
                if (local.y < c - e)
                {
                    return false;
                }
                return local.y <= c + e + RoomOver;
            }
        }
        return false;
    }

    private bool Under(Vector3 at)
    {
        if (transform.parent != null)
        {
            Vector3 local = transform.parent.InverseTransformPoint(at);
            return pits.Contains(local);
        }
        return false;
    }

    public static bool InRoom(Vector3 at)
    {
        foreach (GillaPitKill pit in live)
        {
            if (pit.Covers(at))
            {
                return true;
            }
        }
        return false;
    }

    public static bool Fallen(Vector3 at)
    {
        foreach (GillaPitKill pit in live)
        {
            if (pit.Under(at))
            {
                return true;
            }
        }
        return false;
    }

    private void Update()
    {
        KillCam cam = KillCam.Local;
        if (cam == null || cam.head == null || transform.parent == null)
        {
            return;
        }
        Vector3 eyes = cam.head.position;
        if (!Covers(eyes))
        {
            // Outside the room: now and then remember the floor under you, to put a monster back on.
            if (Time.time >= lookAt)
            {
                lookAt = Time.time + LookEvery;
                outside = GillaTeleport.FloorUnder(eyes, 4f);
                wasOutside = true;
            }
            return;
        }
        if (MonsterPlayer.IsMonster)
        {
            // Monsters don't go in: they're put back where they last were outside.
            if (wasOutside)
            {
                GillaTeleport.To(outside, cam.head.forward);
            }
            return;
        }
        if (cam.Busy)
        {
            return;
        }
        if (Under(eyes))
        {
            cam.DieInPit();
        }
    }
}
