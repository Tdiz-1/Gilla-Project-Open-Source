// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (checked method by method against the build ISIL).
using UnityEngine;

[RequireComponent(typeof(MonsterBrain))]
public class MonsterClimbDebris : MonoBehaviour
{
    [Tooltip("Chips knocked off per metre it climbs.")]
    public float chipsPerMetre = 34f;
    [Tooltip("Dust puffed off per metre it climbs.")]
    public float dustPerMetre = 14f;
    private MonsterBrain brain;
    private Debris debris;
    private float lastY;
    private float chipDue;
    private float dustDue;
    private float reach = 1f;
    private bool onWall;

    private void Start()
    {
        brain = GetComponent<MonsterBrain>();
        lastY = transform.position.y;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r is ParticleSystemRenderer) continue;
            bounds.Encapsulate(r.bounds);
        }
        float size = Mathf.Max(bounds.size.x, bounds.size.z) * 0.85f;
        reach = Mathf.Clamp(size, 0.6f, 3f);
    }

    private void LateUpdate()
    {
        Vector3 pos = transform.position;
        float prevY = lastY;
        lastY = pos.y;
        float pitch = brain.ClimbPitch;
        float climbPitch = brain.climbPitch;
        float dy = pos.y - prevY;
        Vector3 fwd = transform.forward;
        if (pitch >= climbPitch * 0.9f)
        {
            // On the wall: knock chips and dust off for every metre climbed.
            onWall = true;
            if (dy <= 0f || dy > 1f)
            {
                return;
            }
            if (debris == null)
            {
                debris = Debris.On(this);
            }
            float chips = chipDue + chipsPerMetre * dy;
            float dust = dustDue + dustPerMetre * dy;
            int chipCount = (int)chips;
            int dustCount = (int)dust;
            chipDue = chips - chipCount;
            dustDue = dust - dustCount;
            Vector3 basePos = transform.position + fwd * 0.06f;
            Vector3 back = -fwd;
            for (int i = chipCount; i > 0; i--)
            {
                float t = Random.value < 0.75f ? Random.Range(0.7f, 1f) : Random.Range(0f, 0.25f);
                float h = t * reach;
                Debris d = debris;
                Vector3 at = basePos + Vector3.up * h + transform.right * Random.Range(-0.3f, 0.3f);
                d.Chips(at, back, 1, 1.1f, 0.03f);
            }
            if (dustCount < 1)
            {
                return;
            }
            Debris dd = debris;
            float up = Random.Range(0.6f, 1f) * reach;
            dd.Puff(basePos + Vector3.up * up, back, transform.right, 0.5f, dustCount, 0.6f);
            return;
        }
        if (!onWall || pitch >= climbPitch * 0.9f)
        {
            return;
        }
        // Just came over the top: one last burst of dust and chips.
        onWall = false;
        if (pitch <= climbPitch * 0.2f || dy < 0f)
        {
            return;
        }
        if (debris == null)
        {
            debris = Debris.On(this);
        }
        Vector3 p = transform.position;
        Vector3 burst = p + fwd * 0.1f + Random.insideUnitSphere * 0.35f;
        Debris d1 = debris;
        Vector3 outward = Random.insideUnitSphere * 0.3f - fwd;
        d1.Puff(burst, outward, transform.right, 0.8f, 14, 0.8f);
        debris.Chips(burst, -fwd, 10, 1.3f, 0.2f);
    }
}
