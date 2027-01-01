// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Finds out why things fall slowly. In Play mode: Gilla/Tests/Drop Test drops a plain sphere and a basketball
// (or what's picked in the Hierarchy) 4 m up in front of the camera, and logs for 1.5 s how far each fell
// against how far gravity alone would take it, plus the time and physics settings. Look for [DropTest] lines.
using System.Collections;
using UnityEditor;
using UnityEngine;

public static class GillaDropTest
{
    [MenuItem("Gilla/Tests/Drop Test (Play mode)")]
    private static void Run()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[DropTest] press Play first");
            return;
        }
        GameObject host = new GameObject("GillaDropTest");
        host.AddComponent<Runner>().Go(Selection.activeGameObject);
    }

    [MenuItem("Gilla/Tests/Drop Test (Play mode)", true)]
    private static bool CanRun() => Application.isPlaying;

    private class Runner : MonoBehaviour
    {
        public void Go(GameObject picked) => StartCoroutine(Test(picked));

        private IEnumerator Test(GameObject picked)
        {
            Camera cam = Camera.main;
            Vector3 at = cam != null ? cam.transform.position + cam.transform.forward * 1.5f + Vector3.up * 4f : Vector3.up * 50f;
            Debug.Log(string.Format("[DropTest] timeScale {0}, fixedDeltaTime {1}, maximumDeltaTime {2}, gravity {3}, simulation {4}, captureFramerate {5}, targetFrameRate {6}",
                Time.timeScale, Time.fixedDeltaTime, Time.maximumDeltaTime, Physics.gravity, Physics.simulationMode, Time.captureFramerate, Application.targetFrameRate));

            GameObject plain = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            plain.name = "DropTest plain sphere";
            plain.transform.localScale = Vector3.one * 0.24f;
            plain.transform.position = at;
            Rigidbody pb = plain.AddComponent<Rigidbody>();
            pb.mass = 0.62f;

            GameObject other = null;
            if (picked != null && picked.GetComponentInParent<Rigidbody>() != null)
            {
                other = picked.GetComponentInParent<Rigidbody>().gameObject;
            }
            else
            {
                // the nearest real item in the room (networked, yours, not held): what you'd throw
                float best = float.MaxValue;
                foreach (GillaItem it in GillaItem.All)
                {
                    if (it == null || it.Hand >= 0 || it.Net == null || !it.Net.Live) continue;
                    float d = cam != null ? (it.transform.position - cam.transform.position).sqrMagnitude : 0f;
                    if (d < best) { best = d; other = it.gameObject; }
                }
                if (other == null) Debug.LogWarning("[DropTest] no networked item in the room near you: join a room first, or pick one in the Hierarchy");
            }
            if (other != null)
            {
                Vector3 to = at + (cam != null ? cam.transform.right * 0.6f : Vector3.right * 0.6f);
                Rigidbody ob = other.GetComponent<Rigidbody>();
                GillaItem gi = other.GetComponent<GillaItem>();
                if (gi != null) gi.Laid = false;
                other.transform.position = to;
                if (ob != null)
                {
                    ob.position = to;
                    if (!ob.isKinematic) ob.linearVelocity = Vector3.zero;
                }
                Fusion.NetworkTransform nt = other.GetComponent<Fusion.NetworkTransform>();
                if (nt != null) nt.Teleport(to, other.transform.rotation);
                Physics.SyncTransforms();
            }
            float y0 = plain.transform.position.y;
            float o0 = other != null ? other.transform.position.y : 0f;
            Rigidbody obody = other != null ? other.GetComponent<Rigidbody>() : null;
            float b0 = obody != null ? obody.position.y : 0f;
            float t0 = Time.time;
            int frames = 0;
            float next = 0.25f;
            while (Time.time - t0 < 1.5f)
            {
                yield return null;
                frames++;
                float t = Time.time - t0;
                if (t < next) continue;
                next += 0.25f;
                float ideal = 0.5f * -Physics.gravity.y * t * t;
                string line = string.Format("[DropTest] t {0:0.00} s ({1} frames, {2:0} fps): plain fell {3:0.00} m (gravity alone {4:0.00})", t, frames, frames / Mathf.Max(t, 0.001f), y0 - plain.transform.position.y, ideal);
                if (other != null)
                {
                    Rigidbody ob = other.GetComponent<Rigidbody>();
                    GillaItem item = other.GetComponent<GillaItem>();
                    line += string.Format(" | {0} fell {1:0.00} m (body {8:0.00}), kinematic {2}, gravity {3}, damping {4}, velocity {5}, interpolation {6}{7}",
                        other.name, o0 - other.transform.position.y,
                        ob != null && ob.isKinematic, ob != null && ob.useGravity, ob != null ? ob.linearDamping : 0f,
                        ob != null ? ob.linearVelocity.ToString("0.00") : "-", ob != null ? ob.interpolation.ToString() : "-",
                        item != null ? string.Format(", item mine {0}, hand {1}, live net {2}, laid {3}, parked {4}, floats {5}, pinned {6}, stuck {7}, authority {8}", item.Mine, item.Hand, item.Net != null && item.Net.Live, item.Laid, item.Parked, item.Floats, item.Pinned, item.Stuck, item.Net != null && item.Net.Object != null && item.Net.Object.HasStateAuthority) : "",
                        ob != null ? b0 - ob.position.y : 0f);
                }
                Debug.Log(line);
            }
            Destroy(plain);
            Destroy(gameObject);
        }
    }
}
