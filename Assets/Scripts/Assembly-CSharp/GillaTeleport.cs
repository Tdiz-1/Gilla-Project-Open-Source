// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// Moves the local player so their feet are at a spot and they face a way. Before moving, the
// place there (GillaPlaces, the backrooms, the mine zones) is got ready so it's drawn on arrival.
using UnityEngine;

public static class GillaTeleport
{
    private const int Floors = -7941;

    public static bool To(Vector3 feet, Vector3 facing)
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null)
        {
            return false;
        }
        if (player.headCollider == null)
        {
            return false;
        }
        // A teleport isn't a fall from a lift car.
        GillaLiftCar.Fallen = false;
        GillaPlaces.Prepare(feet);
        GillaBackroomsSwitch.Prepare(feet);
        GillaMineZones.Prepare(feet);
        Transform root = player.transform;
        Transform head = player.headCollider.transform;
        // Keep the head as high over the floor as it is now (1.5 m if there's no floor under it).
        float height = 1.5f;
        RaycastHit hit;
        if (Physics.Raycast(head.position, Vector3.down, out hit, 3f, Floors, QueryTriggerInteraction.Ignore))
        {
            height = head.position.y - hit.point.y;
        }
        Vector3 from = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        Vector3 to = Vector3.ProjectOnPlane(facing, Vector3.up);
        if (from.sqrMagnitude > 0.0001f && to.sqrMagnitude > 0.0001f)
        {
            // RECOVERY: unsure — the angle is a helper call (3117830) on (from, to); read as SignedAngle about up.
            player.Turn(Vector3.SignedAngle(from, to, Vector3.up));
        }
        root.position = root.position + ((feet + height * Vector3.up) - head.position);
        Rigidbody body;
        if (root.TryGetComponent<Rigidbody>(out body))
        {
            body.position = root.position;
            body.linearVelocity = Vector3.zero;
        }
        player.InitializeValues();
        return true;
    }

    public static Vector3 FloorUnder(Vector3 p, float down = 100)
    {
        RaycastHit hit;
        if (!Physics.Raycast(p, Vector3.down, out hit, down, Floors, QueryTriggerInteraction.Ignore))
        {
            return p;
        }
        return hit.point;
    }
}
