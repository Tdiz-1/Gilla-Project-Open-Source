// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A blowout (the newer build's GillaWounds.Blowout): gore thrown out of a hole all at once, as the
// Pickaxe monster's pick tears out of someone. Blood out along the way it came, a cloud of it, chunks
// and chips of flesh, a wet thud, splats round about. Seen where it's called (each headset calls it).
using UnityEngine;

public partial class GillaWounds
{
    // A blowout at `at` (world) out along `way`; much (0 to 1) for how big.
    public static void Blowout(Vector3 at, Vector3 way, float much)
    {
        much = Mathf.Clamp01(much);
        Vector3 dir = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up;
        GillaGoreAssets a = Assets;
        Material blood = a != null ? a.spray : null;
        if (blood != null)
        {
            Blood.Burst(at, (dir + Vector3.up * 0.25f).normalized, blood, 0.6f + 0.8f * much);
        }
        Blood.Cloud(at);
        if (a != null && a.chunk != null && a.chunkMaterial != null)
        {
            Chunks(at, dir, a.chunk, a.chunkMaterial, Mathf.RoundToInt(5f + 11f * much), 0.007f, 0.026f, 1.1f + 0.6f * much, 50f);
            if (a.chipMaterial != null)
            {
                Chunks(at, dir, a.chunk, a.chipMaterial, Mathf.RoundToInt(3f + 5f * much), 0.004f, 0.012f, 1.4f + 0.6f * much, 50f);
            }
        }
        if (a != null)
        {
            Sfx.Play(a.punchSounds, at, 0.6f + 0.4f * much, 0.5f, 0.65f);
        }
        GillaSplatter.Around(at, 0.5f + 0.7f * much, null);
    }
}
