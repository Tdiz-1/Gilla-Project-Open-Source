// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// Draw distance for the base's still meshes: a few each frame are looked at, and switched off past
// `far` (on again within `near`). Made by GillaPerformance for the base (not its mode maps or caves),
// HaloFit, ShopFit and the winter decorations. While ShutIn gives a room (the staff room with its door
// shut), only what touches that room is drawn.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering.Universal;

public class GillaAreas : MonoBehaviour
{
    private const int Looked = 120;
    private const int LookedAfterJump = 2000;
    public float near = 55f;
    public float far = 65f;
    // The room you're shut in at a point (GillaPerformance: the staff room while its door is shut), or null.
    public static Func<Vector3, Bounds?> ShutIn;
    private Bounds? room;
    private Renderer[] renderers;
    private Bounds[] boxes;
    private bool[] on;
    private int next;
    private int jumpLeft;
    private Vector3 last;

    public int Count
    {
        get
        {
            if (renderers != null)
            {
                return renderers.Length;
            }
            return 0;
        }
    }

    public IReadOnlyList<Renderer> Renderers
    {
        get { return renderers; }
    }

    public static GillaAreas Make(Transform baseRoot)
    {
        GameObject go = new GameObject("GillaAreas");
        GillaAreas areas = go.AddComponent<GillaAreas>();
        SceneManager.MoveGameObjectToScene(areas.gameObject, baseRoot.gameObject.scene);
        areas.Gather(baseRoot);
        return areas;
    }

    private void OnDestroy()
    {
        ShowAll();
    }

    // The base's children but the mode maps and caves (still meshes only), HaloFit, ShopFit (active,
    // still) and the winter decorations (not on a rigidbody).
    private void Gather(Transform baseRoot)
    {
        List<Renderer> list = new List<Renderer>();
        foreach (Transform child in baseRoot)
        {
            string n = child.name;
            if (n == "ModeLobby" || n == "ModeMap" || n == "ModeBackrooms" || n == "ModeCave" || n == "ModeSchool"
                || n == "ModeBrickworks" || n == "SplashMap" || n == "SandboxMap" || n == "PvpMap" || n == "BaseCave")
            {
                continue;
            }
            MeshRenderer[] found = child.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                MeshRenderer r = found[i];
                if (r.enabled && !Moves(r.transform))
                {
                    list.Add(r);
                }
            }
        }
        GameObject halo = GameObject.Find("HaloFit");
        if (halo != null)
        {
            MeshRenderer[] found = halo.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                MeshRenderer r = found[i];
                if (r.enabled)
                {
                    list.Add(r);
                }
            }
        }
        GameObject shop = GameObject.Find("ShopFit");
        if (shop != null)
        {
            MeshRenderer[] found = shop.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < found.Length; i++)
            {
                MeshRenderer r = found[i];
                if (r.enabled && !Moves(r.transform))
                {
                    list.Add(r);
                }
            }
        }
        string[] winter = new string[] { "WinterCozy", "WinterFacility", "WinterEnvy", "WinterTrees", "WinterShelfCarpets" };
        for (int w = 0; w < winter.Length; w++)
        {
            GameObject root = GameObject.Find(winter[w]);
            if (root == null)
            {
                continue;
            }
            MeshRenderer[] found = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                MeshRenderer r = found[i];
                if (r.enabled && r.GetComponentInParent<Rigidbody>() == null)
                {
                    list.Add(r);
                }
            }
        }
        renderers = list.ToArray();
        boxes = new Bounds[renderers.Length];
        on = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            boxes[i] = renderers[i].bounds;
            on[i] = true;
        }
        Settle();
    }

    public static bool Moves(Transform part)
    {
        Transform t = part;
        while (t != null)
        {
            if (t != part)
            {
                if (t.parent == null)
                {
                    return false;
                }
            }
            Rigidbody body;
            if (t.TryGetComponent<Rigidbody>(out body))
            {
                return true;
            }
            MonoBehaviour[] behaviours = t.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour b = behaviours[i];
                if ((object)b == null)
                {
                    return true;
                }
                if (b is ProBuilderMesh)
                {
                    continue;
                }
                if (!(b is UniversalAdditionalLightData))
                {
                    return true;
                }
            }
            t = t.parent;
        }
        return false;
    }

    private static Vector3 Eyes()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            return cam.transform.position;
        }
        return Vector3.zero;
    }

    private void Update()
    {
        Step();
    }

    public void Step()
    {
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }
        Vector3 eyes = Eyes();
        // A jump (teleport, respawn) or going in or out of a shut room: look at everything soon.
        if ((eyes - last).sqrMagnitude > 256f)
        {
            jumpLeft = renderers.Length;
        }
        Bounds? shut = ShutIn != null ? ShutIn(eyes) : null;
        if (shut.HasValue != room.HasValue)
        {
            jumpLeft = renderers.Length;
        }
        room = shut;
        last = eyes;
        int count = jumpLeft > 0 ? LookedAfterJump : Looked;
        jumpLeft = Mathf.Max(jumpLeft - count, 0);
        Look(eyes, Mathf.Min(count, renderers.Length));
    }

    private void Look(Vector3 eyes, int count)
    {
        for (; count > 0; count--)
        {
            int i = next;
            next = (next + 1) % renderers.Length;
            bool want;
            if (room.HasValue)
            {
                // Shut in: only what touches the room.
                want = room.Value.Intersects(boxes[i]);
            }
            else
            {
                float d = boxes[i].SqrDistance(eyes);
                float reach = on[i] ? far : near;
                want = d < reach * reach;
            }
            if (want != on[i])
            {
                on[i] = want;
                if (renderers[i] != null)
                {
                    renderers[i].enabled = want;
                }
            }
        }
    }

    public void Settle()
    {
        last = Eyes();
        room = ShutIn != null ? ShutIn(last) : null;
        jumpLeft = 0;
        if (renderers != null && renderers.Length > 0)
        {
            Look(last, renderers.Length);
        }
    }

    public void ShowAll()
    {
        if (renderers == null)
        {
            return;
        }
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && !on[i])
            {
                renderers[i].enabled = true;
                on[i] = true;
            }
        }
    }
}
