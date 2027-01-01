// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
// Christmas update: a warm grade over the spawn rooms (the Volume this sits on): full inside the base's
// no-blast box (GillaDynamite.NoBlast), easing out to nothing `fade` metres beyond it.
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(Volume))]
public class GillaSpawnWarmth : MonoBehaviour
{
    [Tooltip("Metres beyond the spawn rooms over which the warmth fades out")]
    public float fade = 3f;

    private Volume volume;

    private void OnEnable()
    {
        volume = GetComponent<Volume>();
    }

    private void LateUpdate()
    {
        if (volume == null || !Application.isPlaying) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        volume.weight = WeightAt(cam.transform.position);
    }

    public float WeightAt(Vector3 at)
    {
        float d = Mathf.Sqrt(GillaDynamite.NoBlast.SqrDistance(at));
        return 1f - Mathf.SmoothStep(0f, 1f, d / Mathf.Max(fade, 0.01f));
    }
}
