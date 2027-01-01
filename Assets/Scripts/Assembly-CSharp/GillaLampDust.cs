// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, ISIL and raw ARM64).
// Dust in your lamp's beam: while your head is in one of Where's boxes (the deep mines, in the space of
// this object's parent) the particle system emits; it rides along your headlamp ("Headlamp" under the
// camera). Gilla/LampDust lights each mote by the lamp through four globals (where it is, which way it
// points, its cone, its colour); once you're out and the last mote is gone they're darkened (Dark).
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class GillaLampDust : MonoBehaviour
{
    public Bounds[] where = new Bounds[0];

    private static readonly int Pos = Shader.PropertyToID("_GillaLampPos");
    private static readonly int Dir = Shader.PropertyToID("_GillaLampDir");
    private static readonly int Cone = Shader.PropertyToID("_GillaLampCone");
    private static readonly int Colour = Shader.PropertyToID("_GillaLampColour");

    private ParticleSystem dust;
    private Transform frame;
    private Transform head;
    private Light lamp;
    private float lookAgain;

    private void Awake()
    {
        dust = GetComponent<ParticleSystem>();
        frame = transform.parent;
        Dark();
    }

    private void OnDisable()
    {
        Dark();
    }

    private void LateUpdate()
    {
        if (head == null || lamp == null)
        {
            // Look for your head and its lamp once a second.
            if (Time.unscaledTime < lookAgain) return;
            lookAgain = Time.unscaledTime + 1f;
            Camera cam = Camera.main;
            head = cam ? cam.transform : null;
            Transform found = head ? head.Find("Headlamp") : null;
            lamp = found ? found.GetComponent<Light>() : null;
            if (head == null || lamp == null)
            {
                Dark();
                return;
            }
        }
        Vector3 p = head.position;
        if (frame) p = frame.InverseTransformPoint(p);
        bool inside = false;
        for (int i = 0; !inside && i < where.Length; i++)
        {
            inside = where[i].Contains(p);
        }
        ParticleSystem.EmissionModule emission = dust.emission;
        if (inside != emission.enabled) emission.enabled = inside;
        if (!inside && dust.particleCount == 0)
        {
            Dark();
            return;
        }
        Transform l = lamp.transform;
        transform.SetPositionAndRotation(l.position, l.rotation);
        float on = 0f;
        if (lamp.enabled)
        {
            on = lamp.gameObject.activeInHierarchy ? 1f : 0f;
        }
        float outer = Mathf.Cos(lamp.spotAngle * 0.5f * Mathf.Deg2Rad);
        float inner = Mathf.Cos(lamp.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
        Vector3 at = lamp.transform.position;
        Shader.SetGlobalVector(Pos, new Vector4(at.x, at.y, at.z, 0f));
        Vector3 way = lamp.transform.forward;
        Shader.SetGlobalVector(Dir, new Vector4(way.x, way.y, way.z, 0f));
        float soft = Mathf.Max(inner - outer, 0.001f);
        Shader.SetGlobalVector(Cone, new Vector4(outer, 1f / soft, lamp.range, on));
        Color c = lamp.color;
        Shader.SetGlobalColor(Colour, c * (Mathf.Min(lamp.intensity, 3f) / 3f));
    }

    private static void Dark()
    {
        Shader.SetGlobalVector(Cone, new Vector4(1f, 1f, 1f, 0f));
    }
}
