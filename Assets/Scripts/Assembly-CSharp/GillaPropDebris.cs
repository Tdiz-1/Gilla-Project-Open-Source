// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's broken props: a prop that breaks (GillaSandboxProp's shatter) bursts into
// chunks of itself, boxes cut from its own box (middle: prop space, size: world) in its look, thrown
// along `way`, that tumble, settle, then shrink away. Each chunk is one of these; `now` counts them, so
// a pile of breaking props never makes more than MostAtOnce (the oldest go first).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaPropDebris : MonoBehaviour
{
    private const int MostAtOnce = 72;
    private const float Lasts = 4.5f;      // seconds before it shrinks away
    private const float Shrinks = 0.6f;    // seconds it takes to
    private static int now;
    private static readonly Queue<GillaPropDebris> made = new Queue<GillaPropDebris>();
    private static Mesh cube;
    private float bornAt;
    private Vector3 scale;

    public static void Burst(Transform prop, Vector3 middle, Vector3 size, Material look, Vector3 way)
    {
        if (!Application.isPlaying || float.IsNaN(middle.x) || float.IsNaN(size.x))
        {
            return;
        }
        Vector3 centre = prop != null ? prop.TransformPoint(middle) : middle;
        Quaternion turn = prop != null ? prop.rotation : Quaternion.identity;
        Vector3 box = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        if (box.sqrMagnitude < 1e-6f)
        {
            box = Vector3.one * 0.2f;
        }
        box = Vector3.Min(box, Vector3.one * 3f);
        if (way.sqrMagnitude > 1e-6f) way.Normalize();
        int layer = prop != null ? prop.gameObject.layer : 0;
        float biggest = Mathf.Max(box.x, box.y, box.z);
        // pieces about a third of the box across, 2x2x2 of them for a small prop, up to 3x3x3
        int across = biggest > 0.6f ? 3 : 2;
        Vector3 cell = box / across;
        float fling = Mathf.Lerp(1.6f, 3f, Mathf.Clamp01(biggest));
        for (int x = 0; x < across; x++)
        {
            for (int y = 0; y < across; y++)
            {
                for (int z = 0; z < across; z++)
                {
                    if (Random.value < 0.25f)
                    {
                        continue;   // not every cell's a piece: some of it's dust
                    }
                    Vector3 local = new Vector3((x + 0.5f) * cell.x - box.x * 0.5f, (y + 0.5f) * cell.y - box.y * 0.5f, (z + 0.5f) * cell.z - box.z * 0.5f);
                    Vector3 at = centre + turn * local;
                    Vector3 piece = Vector3.Scale(cell, new Vector3(Random.Range(0.55f, 0.95f), Random.Range(0.55f, 0.95f), Random.Range(0.55f, 0.95f)));
                    Vector3 out_ = (turn * local).normalized;
                    Vector3 v = way * fling + out_ * Random.Range(0.6f, 2.2f) + Vector3.up * Random.Range(0.8f, 2f) + Random.insideUnitSphere * 0.6f;
                    Make(at, Random.rotation, piece, look, layer, v);
                }
            }
        }
    }

    private static void Make(Vector3 at, Quaternion rot, Vector3 size, Material look, int layer, Vector3 velocity)
    {
        while (made.Count > 0 && made.Peek() == null)
        {
            made.Dequeue();
        }
        while (now >= MostAtOnce && made.Count > 0)
        {
            GillaPropDebris old = made.Dequeue();
            if (old != null)
            {
                old.bornAt = -100f;     // goes this frame
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
                now--;
            }
        }
        GameObject go = new GameObject("Gilla Prop Piece");
        go.layer = layer;
        Transform t = go.transform;
        t.SetPositionAndRotation(at, rot);
        t.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = Cube();
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = look;
        r.shadowCastingMode = ShadowCastingMode.On;
        r.lightProbeUsage = LightProbeUsage.BlendProbes;
        if (look == null)
        {
            r.enabled = false;
        }
        go.AddComponent<BoxCollider>();
        Rigidbody body = go.AddComponent<Rigidbody>();
        body.mass = Mathf.Clamp(size.x * size.y * size.z * 600f, 0.05f, 4f);
        body.linearVelocity = velocity;
        body.angularVelocity = Random.insideUnitSphere * 10f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        GillaPropDebris d = go.AddComponent<GillaPropDebris>();
        d.bornAt = Time.time + Random.Range(-0.4f, 0.4f);
        d.scale = size;
        made.Enqueue(d);
        now++;
    }

    private void Update()
    {
        float age = Time.time - bornAt;
        if (age < Lasts)
        {
            return;
        }
        float k = (age - Lasts) / Shrinks;
        if (k >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        transform.localScale = scale * (1f - k);
    }

    private void OnDestroy()
    {
        if (bornAt > -100f)
        {
            now = Mathf.Max(now - 1, 0);   // (one pushed out by a newer piece was counted off already)
        }
    }

    private static Mesh Cube()
    {
        if (cube != null)
        {
            return cube;
        }
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube = g.GetComponent<MeshFilter>().sharedMesh;
        g.SetActive(false);
        Destroy(g);
        return cube;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        now = 0;
        made.Clear();
    }
}
