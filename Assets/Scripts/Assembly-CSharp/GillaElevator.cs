// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// One landing of the deep mines' lift (GillaLiftCar): the bottom one in the mother lode's wall, where you
// walk into the car, and the top one in the dig site's east wall, where it lets you out (there's no way
// down from the top). Its rusty mesh gate lifts Gate Rise metres as the car's door opens (the car says
// how shut, Gate), with the door sound; its five lamps light as the car comes to it (Lamps). Its
// doorway is a box in its own space (Doorway Centre / Size): SomeoneAt says whether you or anyone else
// stands in it, so the car won't shut on them. Everything here is driven by the car.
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
    [Tooltip("Its lamps, lit one by one as the car comes.")]
    public Renderer[] lamps = new Renderer[0];
    public Material lampOn;
    public Material lampOff;
    public AudioSource doorSound;

    // How shut the gate is (1: shut), as the car says; and as it's drawn.
    private float shut = 1f;
    private float shown = 1f;
    private Vector3 gateShutAt;
    private bool gateKnown;
    private int litShown = -1;
    private float movedAt = -10f;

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
        if (car == null) car = GetComponentInParent<GillaLiftCar>();
        if (car == null && transform.parent != null) car = transform.parent.GetComponentInChildren<GillaLiftCar>(true);
        if (gate != null && !gateKnown)
        {
            // Laid out shut.
            gateShutAt = gate.localPosition;
            gateKnown = true;
        }
    }

    // How shut the gate is to be (0 open, 1 shut): it moves with the car's door.
    public void Gate(float s)
    {
        shut = Mathf.Clamp01(s);
        if (Mathf.Abs(shut - shown) > 1e-4f) Show();
    }

    // You, or anyone else, standing in the doorway.
    public bool SomeoneAt()
    {
        Player gt = Player.Instance;
        if (gt != null && gt.headCollider != null && In(gt.headCollider.transform.position)) return true;
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe a = NetworkApe.All[i];
            if (a == null || a.head == null || a.IsLocal) continue;
            if (In(a.head.position)) return true;
        }
        return false;
    }

    // Lights the first `lit` of its lamps, the rest dark.
    public void Lamps(int lit)
    {
        if (lamps == null) return;
        lit = Mathf.Clamp(lit, 0, lamps.Length);
        if (lit == litShown) return;
        litShown = lit;
        for (int i = 0; i < lamps.Length; i++)
        {
            Renderer r = lamps[i];
            if (r == null) continue;
            Material m = i < lit ? lampOn : lampOff;
            if (m != null && r.sharedMaterial != m) r.sharedMaterial = m;
        }
    }

    // Whether t is something of this landing's that's moving now: its gate as it lifts or drops, or its
    // car on its way (a hand on them goes with them).
    public bool Moves(Transform t)
    {
        if (t == null) return false;
        if (gate != null && t.IsChildOf(gate) && Time.time - movedAt < 0.1f) return true;
        if (car != null && t.IsChildOf(car.transform) && !car.AtBottom && !car.AtTop) return true;
        return false;
    }

    private bool In(Vector3 p)
    {
        Vector3 local = transform.InverseTransformPoint(p) - doorwayCentre;
        Vector3 half = doorwaySize * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void Show()
    {
        if (gate != null)
        {
            if (!gateKnown)
            {
                gateShutAt = gate.localPosition;
                gateKnown = true;
            }
            // From rest: the gate's rattle.
            bool wasStill = shown <= 0.0001f || shown >= 0.9999f || Time.time - movedAt > 0.25f;
            if (wasStill && doorSound != null && doorSound.isActiveAndEnabled)
            {
                AudioClip clip = doorSound.clip != null ? doorSound.clip : GillaLiftCar.Made(GillaLiftCar.Sound.Gate);
                if (clip != null) doorSound.PlayOneShot(clip, 1f);
            }
            Vector3 up = gate.parent != null ? gate.parent.InverseTransformDirection(transform.up) : transform.up;
            gate.localPosition = gateShutAt + up * (gateRise * (1f - shut));
            movedAt = Time.time;
        }
        shown = shut;
    }
}
