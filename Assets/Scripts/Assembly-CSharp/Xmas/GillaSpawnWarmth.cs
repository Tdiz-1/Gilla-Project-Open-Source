// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: a warm grade over the cosy spawn rooms (the Volume this sits on), faded in by
// how far into the base's warm rooms you are, so the cold maps keep their own look.
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(Volume))]
public class GillaSpawnWarmth : MonoBehaviour
{
    [Tooltip("Seconds to fade in or out")]
    public float fade = 3f;

    // The starting rooms the warmth belongs to (where the Christmas update's "Cold Air" snow emitters
    // mark them: StartingRoom and StartingRoomEast); beyond them the grade fades away over Edge metres.
    private static readonly Bounds[] Warm =
    {
        new Bounds(new Vector3(-9.2f, 2.5f, 60.8f), new Vector3(4.7f, 8f, 8f)),
        new Bounds(new Vector3(9.7f, 2.5f, 61.2f), new Vector3(22.6f, 8f, 13.5f)),
    };
    private const float Edge = 6f;
    private Volume volume;

    private void OnEnable()
    {
        volume = GetComponent<Volume>();
        if (volume != null && !Application.isPlaying) volume.weight = 0f;
    }

    private void LateUpdate()
    {
        if (volume == null || !Application.isPlaying) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        float want = WeightAt(cam.transform.position);
        float k = fade <= 0f ? 1f : Mathf.Clamp01(Time.deltaTime / fade);
        volume.weight = Mathf.MoveTowards(volume.weight, want, k);
    }

    public float WeightAt(Vector3 at)
    {
        if (!GillaSeason.Christmas) return 0f;
        float best = float.MaxValue;
        for (int i = 0; i < Warm.Length; i++) best = Mathf.Min(best, Warm[i].SqrDistance(at));
        return 1f - Mathf.Clamp01(Mathf.Sqrt(best) / Edge);
    }
}
