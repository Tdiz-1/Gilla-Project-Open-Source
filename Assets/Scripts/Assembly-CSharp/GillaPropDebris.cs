// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, GillaPropDebris).
// A broken prop's pieces: Burst (GillaSandboxProp's shatter) throws 13 cubes cut to its size, 7 planks
// then 6 chips, out of the middle of the prop along `way`; they tumble, then after 4.5 s shrink away
// over 0.8 s. Loose turns an existing object into such a piece. `now` counts the pieces alive; no
// more are made once 90 are.
using UnityEngine;
using UnityEngine.Rendering;

public class GillaPropDebris : MonoBehaviour
{
    private const int MostAtOnce = 90;
    private const int Pieces = 13;         // 7 planks, then 6 chips
    private const int Planks = 7;
    private const float Lasts = 4.5f;      // seconds before it shrinks away
    private const float Shrinks = 0.8f;    // seconds it takes to
    private static int now;
    private float bornAt;
    private Vector3 scale;

    public static void Burst(Transform prop, Vector3 middle, Vector3 size, Material look, Vector3 way)
    {
        Vector3 centre = prop.TransformPoint(middle);
        float big = size.x > size.z ? size.x : size.z;   // the prop's widest across (not its height)
        way = Vector3.ClampMagnitude(way, 8f);
        Vector3 spread = size * 0.4f;
        for (int i = 0; i < Pieces; i++)
        {
            if (now >= MostAtOnce)
            {
                return;
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = i < Planks ? "Plank" : "Chip";
            go.layer = 2;
            Vector3 piece;
            if (i < Planks)
            {
                float w = Random.Range(0.12f, 0.18f);
                float h = Random.Range(0.035f, 0.06f);
                float l = Random.Range(0.55f, 0.95f);
                piece = new Vector3(w, h, l) * big;
            }
            else
            {
                piece = Vector3.one * big * Random.Range(0.05f, 0.1f);
            }
            go.transform.localScale = piece;
            Transform t = go.transform;
            Vector3 r = Random.insideUnitSphere;
            Vector3 off = prop.rotation * new Vector3(spread.x * r.x, spread.y * r.y, spread.z * r.z);
            Quaternion turn = prop.rotation * Quaternion.Euler(Random.Range(0, 4) * 90f, Random.Range(0f, 360f), Random.Range(-20f, 20f));
            t.SetPositionAndRotation(centre + off, turn);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (look != null)
            {
                mr.sharedMaterial = look;
            }
            mr.shadowCastingMode = ShadowCastingMode.Off;
            Rigidbody body = go.AddComponent<Rigidbody>();
            body.mass = i < Planks ? 0.6f : 0.1f;
            body.linearVelocity = way * 0.35f + Random.insideUnitSphere * 2.2f + Vector3.up * Random.Range(1f, 2.5f);
            body.angularVelocity = Random.insideUnitSphere * 10f;
            GillaPropDebris d = go.AddComponent<GillaPropDebris>();
            d.bornAt = Time.time;
            d.scale = piece;
            now++;
        }
    }

    public static void Loose(GameObject go, Vector3 velocity)
    {
        if (now >= MostAtOnce)
        {
            Object.Destroy(go);
            return;
        }
        go.layer = 2;
        Rigidbody body = go.AddComponent<Rigidbody>();
        body.mass = 0.2f;
        body.linearVelocity = velocity;
        body.angularVelocity = Random.insideUnitSphere * 10f;
        GillaPropDebris d = go.AddComponent<GillaPropDebris>();
        d.bornAt = Time.time;
        d.scale = go.transform.localScale;
        now++;
    }

    private void Update()
    {
        float age = Time.time - bornAt;
        if (age < Lasts)
        {
            return;
        }
        float k = 1f - (age - Lasts) / Shrinks;
        if (k <= 0f)
        {
            Object.Destroy(gameObject);
            return;
        }
        transform.localScale = scale * k;
    }

    private void OnDestroy()
    {
        now = Mathf.Max(now - 1, 0);
    }
}
