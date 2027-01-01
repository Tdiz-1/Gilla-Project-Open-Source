// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): the mod menu's spawns (items, dummies) and freezing the monsters.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

public partial class ModMenu : MonoBehaviour
{
    private void SpawnItem(GameObject thing, string says)
    {
        if (thing == null)
        {
            toast = "NOT IN THIS BUILD";
            toastUntil = Time.unscaledTime + 2.2f;
            return;
        }
        if (GillaItem.All.Count >= ItemsAtMost)
        {
            toast = "THAT'S PLENTY";
            toastUntil = Time.unscaledTime + 2.2f;
            return;
        }

        Transform head = Head();
        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f)
        {
            flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        Vector3 fwd = flat.normalized;
        Vector3 jitter = Vector3.ProjectOnPlane(UnityEngine.Random.insideUnitSphere, Vector3.up);
        Vector3 pos = head.position + fwd * 0.45f + jitter * 0.22f + Vector3.down * 0.3f;
        Vector3 toPos = pos - head.position;
        float dist = toPos.magnitude;
        RaycastHit hit;
        if (Physics.SphereCast(head.position, 0.06f, toPos.normalized, out hit, dist, SpawnMask, QueryTriggerInteraction.Ignore))
        {
            pos = hit.point + hit.normal * 0.08f;
        }
        Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(fwd, Vector3.up), Vector3.up);

        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                toast = "STILL JOINING - TRY AGAIN";
                toastUntil = Time.unscaledTime + 2.2f;
                return;
            }
            NetworkObject netObj;
            if (!thing.TryGetComponent<NetworkObject>(out netObj))
            {
                Debug.LogError("[ModMenu] " + thing.name + " has no NetworkObject");
                return;
            }
            try
            {
                NetworkObject spawned = runner.Spawn(netObj, new Vector3?(pos), new Quaternion?(rotation), null, ItemNetHook("MadeOre", -2), (NetworkSpawnFlags)4);
                if (spawned == null)
                {
                    Debug.LogError("[ModMenu] the network didn't take " + thing.name);
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[ModMenu] couldn't spawn " + thing.name + " on the network: " + e.Message);
                toast = "THAT DIDN'T WORK";
                toastUntil = Time.unscaledTime + 2.2f;
                return;
            }
        }
        else
        {
            GameObject made = Instantiate<GameObject>(thing, pos, rotation);
            made.name = thing.name;
        }
        toast = says;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    private void SpawnDummy()
    {
        Transform head = Head();
        GillaDummy dummy = PutDummy(head, transform.forward, Toast);
        if (dummy != null)
        {
            toast = "DUMMY SPAWNED";
            toastUntil = Time.unscaledTime + 2.2f;
        }
    }

    public static GillaDummy PutDummy(Transform head, Vector3 otherwise, Action<string> say)
    {
        GillaSpawnables spawnables = GillaSpawnables.Get();
        GameObject prefab = spawnables != null ? spawnables.dummy : null;
        if (prefab == null)
        {
            if (say != null) say("NO DUMMY IN THIS BUILD");
            return null;
        }

        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f)
        {
            flat = Vector3.ProjectOnPlane(otherwise, Vector3.up);
        }
        Vector3 fwd = flat.normalized;
        RaycastHit wallHit;
        bool blocked = Physics.SphereCast(head.position, 0.25f, fwd, out wallHit, 2.2f, SpawnMask, QueryTriggerInteraction.Ignore);
        float along = Mathf.Max(0.6f, wallHit.distance - 0.4f);
        if (!blocked) along = 1.8f;

        RaycastHit floor;
        if (!Physics.Raycast(head.position + fwd * along, Vector3.down, out floor, 6f, SpawnMask, QueryTriggerInteraction.Ignore))
        {
            if (say != null) say("NO FLOOR THERE");
            return null;
        }
        Quaternion rotation = Quaternion.LookRotation(-fwd, Vector3.up);

        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                if (say != null) say("STILL JOINING - TRY AGAIN");
                return null;
            }
            NetworkObject netObj;
            if (!prefab.TryGetComponent<NetworkObject>(out netObj))
            {
                Debug.LogError("[ModMenu] " + prefab.name + " has no NetworkObject");
                return null;
            }
            NetworkObject spawned = runner.Spawn(netObj, new Vector3?(floor.point), new Quaternion?(rotation), null, ItemNetHook("Made", 1), (NetworkSpawnFlags)4);
            if (spawned != null)
            {
                return spawned.GetComponent<GillaDummy>();
            }
            Debug.LogError("[ModMenu] the network didn't take " + prefab.name);
            return null;
        }
        GameObject made = Instantiate<GameObject>(prefab, floor.point, rotation);
        made.name = prefab.name;
        return made.GetComponent<GillaDummy>();
    }

    private void ClearDummies()
    {
        GillaDummy[] all = GillaDummy.All.ToArray();
        int cleared = 0;
        for (int i = 0; i < all.Length; i++)
        {
            GillaDummy dummy = all[i];
            if (dummy == null) continue;
            if (!dummy.Mine) continue;
            if (dummy.Object != null && dummy.Object.Runner && dummy.Object.Runner.Exists(dummy.Object) /* ? */)
            {
                dummy.Runner.Despawn(dummy.Object);
            }
            else
            {
                Destroy(dummy.gameObject);
            }
            cleared++;
        }
        string msg = "NO DUMMIES OF YOURS";
        if (cleared > 0)
        {
            msg = "CLEARED " + cleared.ToString();
        }
        toast = msg;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    // The owner menu's FREEZE THEM: said on your own ape for everyone (NetworkApe.FreezeMonsters).
    private void SetFreeze(bool on)
    {
        NetworkApe.FreezeMonsters(on);
    }

    // RECOVERY: stand-in. The build passes GillaItemNet.MadeOre(-2) (items) / GillaItemNet.Made(Maker 1) (dummies) as
    // the spawn's OnBeforeSpawned, which marks who made the object. GillaItemNet has neither yet, so they're looked up
    // by name; while missing, the spawn goes ahead unmarked.
    private static NetworkRunner.OnBeforeSpawned ItemNetHook(string method, int from)
    {
        foreach (System.Reflection.MethodInfo m in typeof(GillaItemNet).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
        {
            System.Reflection.ParameterInfo[] ps = m.GetParameters();
            if (m.Name != method || ps.Length != 2 || m.ReturnType != typeof(NetworkRunner.OnBeforeSpawned))
            {
                continue;
            }
            object first = ps[0].ParameterType.IsEnum ? Enum.ToObject(ps[0].ParameterType, from) : (object)from;
            return m.Invoke(null, new object[] { first, null }) as NetworkRunner.OnBeforeSpawned;
        }
        return null;
    }
}
