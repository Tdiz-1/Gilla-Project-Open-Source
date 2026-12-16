// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Dust in your lamp's beam: while your head is in one of Where's boxes (the deep mines, in the space of
// this object's parent: the cave's own) and your headlamp (GillaHeadlamp) is on, this particle system
// rides along your lamp and breathes motes into its cone; they drift where they were made. Gilla/LampDust
// lights each mote by the lamp (the globals set here: where it is, which way it points, its cone and its
// colour), so they show in the beam and fade out of it; with the lamp off or you out of the mines those
// are zeroed (Dark) and only the cave's own faint light shows them.
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class GillaLampDust : MonoBehaviour
{
    [Tooltip("Where there's dust (the parent's space: the cave's own).")]
    public Bounds[] where = new Bounds[0];

    // Gilla/LampDust's globals: the lamp's position (w: its range), its way (w: 1), its cone (cosines of
    // the outer and inner half angles, 1 / range), and its colour times its brightness (0: no lamp).
    private static readonly int Pos = Shader.PropertyToID("_GillaLampPos");
    private static readonly int Dir = Shader.PropertyToID("_GillaLampDir");
    private static readonly int Cone = Shader.PropertyToID("_GillaLampCone");
    private static readonly int Colour = Shader.PropertyToID("_GillaLampColour");

    private const float DustReach = 5f;   // how far down the beam motes are made (m)

    private ParticleSystem dust;
    private Transform frame;
    private Transform head;
    private Light lamp;
    private float lookAgain;
    private bool emitting;
    private bool emitKnown;

    private void Awake()
    {
        dust = GetComponent<ParticleSystem>();
        // This object follows the lamp, so the boxes are in its parent's space (where it was laid out).
        frame = transform.parent;
        Emit(false);
        Dark();
    }

    private void OnDisable()
    {
        Emit(false);
        Dark();
    }

    private void LateUpdate()
    {
        float now = Time.time;
        if ((head == null || lamp == null) && now >= lookAgain)
        {
            lookAgain = now + 1f;
            Find();
        }
        bool inside = head != null && Inside(head.position);
        bool lit = inside && lamp != null && lamp.isActiveAndEnabled && lamp.intensity > 0f;
        if (!lit)
        {
            Emit(false);
            Dark();
            return;
        }
        Transform l = lamp.transform;
        transform.SetPositionAndRotation(l.position, l.rotation);
        if (dust != null)
        {
            ParticleSystem.ShapeModule shape = dust.shape;
            shape.angle = Mathf.Clamp(lamp.spotAngle * 0.5f, 1f, 89f);
            shape.radius = 0.05f;
            shape.length = Mathf.Min(DustReach, Mathf.Max(lamp.range, 0.5f));
        }
        Emit(true);
        float half = Mathf.Clamp(lamp.spotAngle * 0.5f, 1f, 89f) * Mathf.Deg2Rad;
        float inner = Mathf.Clamp(lamp.innerSpotAngle * 0.5f, 0f, 89f) * Mathf.Deg2Rad;
        if (inner >= half - 0.01f) inner = half * 0.6f;
        float range = Mathf.Max(lamp.range, 0.1f);
        Shader.SetGlobalVector(Pos, new Vector4(l.position.x, l.position.y, l.position.z, range));
        Vector3 f = l.forward;
        Shader.SetGlobalVector(Dir, new Vector4(f.x, f.y, f.z, 1f));
        Shader.SetGlobalVector(Cone, new Vector4(Mathf.Cos(half), Mathf.Cos(inner), 1f / range, 0f));
        Color c = lamp.color.linear * lamp.intensity;
        Shader.SetGlobalVector(Colour, new Vector4(c.r, c.g, c.b, 1f));
    }

    private bool Inside(Vector3 world)
    {
        if (where == null || where.Length == 0) return true;
        Vector3 p = frame != null ? frame.InverseTransformPoint(world) : world;
        for (int i = 0; i < where.Length; i++)
        {
            if (where[i].Contains(p)) return true;
        }
        return false;
    }

    // Your head, and your headlamp on it (GillaHeadlamp.MakeLamp's "Headlamp", a spot light on the head).
    private void Find()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        head = cam.transform;
        lamp = null;
        Light[] lights = head.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            Light li = lights[i];
            if (li == null || li.type != LightType.Spot) continue;
            if (lamp == null || li.name == "Headlamp") lamp = li;
        }
    }

    private void Emit(bool on)
    {
        if (dust == null || (emitKnown && emitting == on)) return;
        emitKnown = true;
        emitting = on;
        ParticleSystem.EmissionModule e = dust.emission;
        e.enabled = on;
        if (on && !dust.isPlaying) dust.Play(false);
    }

    private static void Dark()
    {
        Shader.SetGlobalVector(Colour, Vector4.zero);
        Shader.SetGlobalVector(Cone, new Vector4(2f, 2f, 1f, 0f));
    }
}
