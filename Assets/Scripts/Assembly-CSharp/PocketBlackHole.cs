// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// PocketBlackHole (rebuilt from the decompiled build): the pocket black hole toy. Held, its orb bobs
// and its ring spins; let go fast enough and it's thrown (shown to others by RPC), flies as a
// BlackHoleFlight, and where it stops a BlackHoleField opens. Open is also what the RPC calls.
using System.Collections.Generic;
using UnityEngine;

public class PocketBlackHole : MonoBehaviour, IToyMove
{
    public Transform orb;
    public Transform ring;
    public GameObject field;
    public float throwSpeed = 1.3f;
    public AudioClip[] throws;
    public AudioClip[] opens;
    public AudioClip[] bursts;
    public AudioClip hum;
    private bool live;
    private Vector3 orbRest;
    private float phase;
    private static PocketBlackHole prefab;
    private static readonly List<BlackHoleFlight> flying = new List<BlackHoleFlight>();

    public void Live()
    {
        live = true;
    }

    public void Taken(int h)
    {
    }

    // Let go: fast enough and it's thrown (and shown to the others).
    public bool LetGo(Vector3 velocity)
    {
        if (!live || velocity.magnitude < throwSpeed)
        {
            return false;
        }
        Vector3 from = (orb != null ? orb : transform).position;
        float size = transform.lossyScale.x;
        Launch(this, from, velocity, null, size);
        NetworkApe local = NetworkApe.Local;
        if (local != null && local.Object != null && local.Object.Runner && local.Object.Runner.Exists(local.Object))
        {
            local.RPC_BlackHoleThrow(from, velocity, size);
        }
        return true;
    }

    private void Awake()
    {
        if (orb != null)
        {
            orbRest = orb.localPosition;
        }
        phase = Random.value * 10f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        phase += dt;
        if (ring != null)
        {
            ring.Rotate(0f, dt * 260f, 0f, Space.Self);
        }
        if (orb != null)
        {
            orb.localPosition = orbRest + Vector3.up * (Mathf.Sin(phase * 2.2f) * 0.006f);
        }
    }

    // The black hole's own prefab, found once in the cosmetics.
    private static PocketBlackHole Prefab()
    {
        if (prefab != null)
        {
            return prefab;
        }
        for (int i = 1; i <= CosmeticCatalog.Count; i++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(i);
            if (e.prefab != null && e.prefab.TryGetComponent(out PocketBlackHole p))
            {
                prefab = p;
                return p;
            }
        }
        return null;
    }

    // Someone else threw one: show it flying.
    public static void ShowThrow(NetworkApe by, Vector3 from, Vector3 velocity, float size)
    {
        PocketBlackHole look = Prefab();
        if (look != null)
        {
            Launch(look, from, velocity, by, size);
        }
    }

    // Open the field at a spot (by = null: it's yours). Their flying one stops showing.
    public static void Open(NetworkApe by, Vector3 at)
    {
        int owner = by != null ? by.owner : -1;
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            BlackHoleFlight f = flying[i];
            if (f == null)
            {
                flying.RemoveAt(i);
            }
            else if (f.Owner == owner)
            {
                flying.RemoveAt(i);
                Destroy(f.gameObject);
            }
        }
        PocketBlackHole look = Prefab();
        if (look == null || look.field == null)
        {
            if (by == null || by == NetworkApe.Local)
            {
                GillaToys.Back();
            }
            return;
        }
        // Someone else's: not past five open at once.
        if (by != null && by != NetworkApe.Local && BlackHoleField.OpenNow > 5)
        {
            return;
        }
        GameObject go = Instantiate(look.field, at, Quaternion.identity);
        go.name = "BlackHole";
        BlackHoleField bh = go.GetComponent<BlackHoleField>();
        if (bh == null)
        {
            bh = go.AddComponent<BlackHoleField>();
        }
        bh.Begin(look, by == null || by == NetworkApe.Local);
    }

    private static void Launch(PocketBlackHole look, Vector3 from, Vector3 velocity, NetworkApe by, float size)
    {
        CosmeticCatalog.Entry e = Entry(look);
        GameObject display = e != null ? CosmeticCatalog.Display(e) : null;
        GameObject go = new GameObject("BlackHole_Flying");
        go.transform.position = from;
        go.transform.localScale = Vector3.one * Mathf.Clamp(size, 0.01f, 100f);
        BlackHoleFlight flight = go.AddComponent<BlackHoleFlight>();
        flight.Begin(look, display, velocity, by);
        flying.Add(flight);
        if (look.throws != null)
        {
            Sfx.Play(look.throws, from, 0.6f, 0.95f, 1.1f);
        }
    }

    // The catalog entry of the black hole (look itself isn't checked in the build).
    private static CosmeticCatalog.Entry Entry(PocketBlackHole look)
    {
        for (int i = 1; i <= CosmeticCatalog.Count; i++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(i);
            if (e.prefab != null && e.prefab.TryGetComponent(out PocketBlackHole p))
            {
                return e;
            }
        }
        return null;
    }
}
