// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// One landing of a deep mines' lift (GillaLiftCar): the bottom one, where you walk into the car, and the top one,
// where it lets you out. Its mesh gate lifts Gate Rise metres as the car opens (the car says how shut, Gate); its
// lamps light as the car comes (Lamps, from the car). Its doorway is a box in its own space (Doorway Centre / Size,
// reaching Doorway Past further back): SomeoneAt says whether you or another player stand in it, and YouBehind
// whether you're in it on the shaft's side of the gate. Everything here is driven by the car.
using GorillaLocomotion;
using UnityEngine;

public class GillaElevator : MonoBehaviour
{
    public enum End
    {
        Bottom = 0,
        Top = 1
    }

    [Tooltip("Which end of the lift this is.")]
    public End end;
    [Tooltip("The bottom one's: the top landing.")]
    public GillaElevator top;
    public GillaLiftCar car;
    [Tooltip("The mesh gate, which lifts to open.")]
    public Transform gate;
    [Tooltip("How far it lifts (m).")]
    public float gateRise = 2f;
    [Tooltip("The doorway, in this one's space.")]
    public Vector3 doorwayCentre = new Vector3(0f, 1.36f, 0.225f);
    public Vector3 doorwaySize = new Vector3(1.6f, 2.68f, 0.95f);
    [Tooltip("How much further the doorway reaches back (m, along -z of its space).")]
    public float doorwayPast = 0.2f;
    [Tooltip("Its lamps, lit one by one as the car comes.")]
    public Renderer[] lamps = new Renderer[0];
    public Material lampOn;
    public Material lampOff;
    public AudioSource doorSound;

    // How shut the gate is (1: shut), as the car says; and as it's drawn.
    private float shut = 1f;
    private float shown;
    private Vector3 gateShutAt;
    private bool gateKnown;
    private int litShown = -1;

    public float DoorsOpen
    {
        get { return 1f - shut; }
    }

    public bool IsShut
    {
        get { return shut >= 0.999f; }
    }

    private void Awake()
    {
        if (car == null)
        {
            // The car whose bottom or top landing this is.
            GillaLiftCar[] cars = Object.FindObjectsByType<GillaLiftCar>(FindObjectsSortMode.None);
            if (cars != null)
            {
                for (int i = 0; i < cars.Length; i++)
                {
                    GillaLiftCar c = cars[i];
                    if (c == null)
                    {
                        continue;
                    }
                    if (c.bottom == this || c.top == this)
                    {
                        car = c;
                        break;
                    }
                }
            }
        }
        if (end == End.Bottom && top == null && car != null)
        {
            top = car.top;
        }
        Show();
        Lamps(0);
    }

    // How shut the gate is to be (0 open, 1 shut): it moves with the car's door.
    public void Gate(float s)
    {
        shut = Mathf.Clamp01(s);
        Show();
    }

    // You, or another player, standing in the doorway.
    public bool SomeoneAt()
    {
        Player gt = Player.Instance;
        if (gt != null && gt.headCollider != null)
        {
            if (In(transform.InverseTransformPoint(gt.headCollider.transform.position)))
            {
                return true;
            }
        }
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a.IsLocal || a.head == null)
            {
                continue;
            }
            if (In(transform.InverseTransformPoint(a.head.position)))
            {
                return true;
            }
        }
        return false;
    }

    // You in the doorway, on the shaft's side of the gate (behind it).
    public bool YouBehind()
    {
        Player gt = Player.Instance;
        if (gt == null || gt.headCollider == null)
        {
            return false;
        }
        Vector3 local = transform.InverseTransformPoint(gt.headCollider.transform.position);
        if (local.z >= -0.065f)
        {
            return false;
        }
        return In(local);
    }

    // Lights the first `lit` of its lamps, the rest dark.
    public void Lamps(int lit)
    {
        if (lamps == null)
        {
            return;
        }
        lit = Mathf.Clamp(lit, 0, lamps.Length);
        if (lit == litShown)
        {
            return;
        }
        litShown = lit;
        for (int i = 0; i < lamps.Length; i++)
        {
            if (lamps[i] != null)
            {
                lamps[i].sharedMaterial = i < lit ? lampOn : lampOff;
            }
        }
    }

    // Whether t is part of this landing's gate.
    public bool Moves(Transform t)
    {
        if (t == null || gate == null)
        {
            return false;
        }
        return t.IsChildOf(gate);
    }

    // A point in this one's space in its doorway (which reaches Doorway Past further back).
    private bool In(Vector3 p)
    {
        Vector3 half = doorwaySize * 0.5f;
        if (Mathf.Abs(p.x - doorwayCentre.x) > half.x)
        {
            return false;
        }
        if (Mathf.Abs(p.y - doorwayCentre.y) > half.y)
        {
            return false;
        }
        float z = p.z - doorwayCentre.z;
        if (z > half.z)
        {
            return false;
        }
        return z >= -half.z - doorwayPast;
    }

    private void Show()
    {
        if (gate == null)
        {
            return;
        }
        if (!gateKnown)
        {
            // Laid out shut.
            gateShutAt = gate.localPosition;
            gateKnown = true;
        }
        if (Mathf.Approximately(shown, shut))
        {
            return;
        }
        shown = shut;
        gate.localPosition = gateShutAt + Vector3.up * (gateRise * Mathf.Clamp01(1f - shut));
    }
}
