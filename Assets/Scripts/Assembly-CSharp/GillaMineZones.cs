// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The base cave and its deep mines in named zones (the scene's Places object, next to GillaPlaces,
// GillaCaveSwitch and GillaBackroomsSwitch): each zone some world boxes and the renderers that are its.
// Only the zone you're in and its neighbours in the list (Near either side: the list runs the way down,
// upper, warren, rift, drowned, black deep, mother lode) are drawn; the rest aren't. Between the boxes
// you're in the nearest zone. It hides with Renderer.forceRenderingOff, never enabled or SetActive, so
// it doesn't fight GillaCaveSwitch (which switches the cave's objects on and off a little after you've
// gone) or the ores (which show and hide their own views with enabled): a renderer is drawn when all of
// them say so. Hidden hides every zone (the lift's tunnel, where none of them can be seen); Prepare
// shows the zone of a point you're about to be at (the lift's arrival, a teleport) at once.
using System;
using UnityEngine;

[DefaultExecutionOrder(200)]
public class GillaMineZones : MonoBehaviour
{
    [Serializable]
    public class Zone
    {
        public string name;
        [Tooltip("Where you're in it (world boxes).")]
        public Bounds[] boxes = new Bounds[0];
        [Tooltip("What's drawn only while you're in it or near it.")]
        public Renderer[] drawn = new Renderer[0];
    }

    [Tooltip("The zones, in the order you go down through them.")]
    public Zone[] zones = new Zone[0];
    [Tooltip("How many zones either side of yours (in the list) are drawn with it.")]
    public int near = 1;

    // Nothing of the zones is drawn (you're where none of them can be seen from: the lift's tunnel).
    public static bool Hidden;

    private const int NoneShown = int.MinValue;
    private const int AllHidden = -2;
    private const float LookEvery = 0.2f;
    private const float PreparedFor = 1f;

    // The zone that's drawn (with its neighbours), AllHidden, or NoneShown before the first look.
    private int shown = NoneShown;
    private float next;

    public static GillaMineZones Instance { get; private set; }

    // The zone you're in (-1: none of their boxes).
    public int Here { get; private set; } = -1;

    public string HereName
    {
        get
        {
            int h = Here;
            if (zones == null || h < 0 || h >= zones.Length || zones[h] == null) return null;
            return zones[h].name;
        }
    }

    private void OnEnable()
    {
        Instance = this;
        shown = NoneShown;
        next = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Hidden = false;
        Instance = null;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
        // Off: everything drawn again (what's still switched off is GillaCaveSwitch's and the ores').
        if (zones == null) return;
        for (int i = 0; i < zones.Length; i++)
        {
            Zone z = zones[i];
            if (z == null || z.drawn == null) continue;
            for (int r = 0; r < z.drawn.Length; r++)
            {
                Renderer rend = z.drawn[r];
                if (rend != null && rend.forceRenderingOff) rend.forceRenderingOff = false;
            }
        }
        shown = NoneShown;
    }

    private void LateUpdate()
    {
        if (zones == null || zones.Length == 0) return;
        if (Hidden)
        {
            if (shown != AllHidden) Show(AllHidden);
            return;
        }
        float now = Time.time;
        // Just out of hiding: look now.
        if (shown == AllHidden || shown == NoneShown) next = 0f;
        if (now < next) return;
        next = now + LookEvery;
        Vector3 eyes = Eyes();
        if (float.IsInfinity(eyes.x)) return;
        Here = ZoneAt(eyes);
        int want = Here >= 0 ? Here : Nearest(eyes);
        if (want != shown) Show(want);
    }

    // Which zone holds this point (the first whose boxes do), or -1.
    public int ZoneAt(Vector3 world)
    {
        if (zones == null) return -1;
        for (int i = 0; i < zones.Length; i++)
        {
            Zone z = zones[i];
            if (z == null || z.boxes == null) continue;
            for (int b = 0; b < z.boxes.Length; b++)
            {
                if (z.boxes[b].Contains(world)) return i;
            }
        }
        return -1;
    }

    // Whether zone i is drawn while you're in zone `here`: it, and its neighbours within Near.
    public bool Drawn(int i, int here)
    {
        if (here < 0 || zones == null || i < 0 || i >= zones.Length) return false;
        return Mathf.Abs(i - here) <= Mathf.Max(0, near);
    }

    // Something's about to be seen from this point (the lift arriving, a teleport): its zone now. The
    // next look from your eyes waits a moment, so a caller who isn't there yet keeps calling it.
    public static void Prepare(Vector3 at)
    {
        GillaMineZones m = Instance;
        if (m == null || m.zones == null || m.zones.Length == 0) return;
        int z = m.ZoneAt(at);
        int want = z >= 0 ? z : m.Nearest(at);
        m.Here = z;
        m.next = Time.time + PreparedFor;
        if (Hidden) return;
        if (want != m.shown) m.Show(want);
    }

    // The zone whose boxes are nearest (between them, or outside them all).
    private int Nearest(Vector3 world)
    {
        int best = -1;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < zones.Length; i++)
        {
            Zone z = zones[i];
            if (z == null || z.boxes == null) continue;
            for (int b = 0; b < z.boxes.Length; b++)
            {
                float d = z.boxes[b].SqrDistance(world);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
        }
        return best;
    }

    // Hides the zones not drawn first, then shows the ones drawn, so a renderer two zones share is drawn
    // when either of them is.
    private void Show(int here)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            bool showing = pass == 1;
            for (int i = 0; i < zones.Length; i++)
            {
                Zone z = zones[i];
                if (z == null || z.drawn == null) continue;
                bool drawn = here != AllHidden && Drawn(i, here);
                if (drawn != showing) continue;
                for (int r = 0; r < z.drawn.Length; r++)
                {
                    Renderer rend = z.drawn[r];
                    if (rend != null && rend.forceRenderingOff == drawn) rend.forceRenderingOff = !drawn;
                }
            }
        }
        shown = here;
    }

    private static Vector3 Eyes()
    {
        Camera cam = Camera.main;
        if (cam != null) return cam.transform.position;
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player != null && player.headCollider != null) return player.headCollider.transform.position;
        return Vector3.positiveInfinity;
    }
}
