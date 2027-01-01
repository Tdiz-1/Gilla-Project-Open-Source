// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// The base cave and its deep mines in named zones (the scene's Places object, next to GillaPlaces,
// GillaCaveSwitch and GillaBackroomsSwitch): each zone some world boxes and the renderers that are its.
// Five times a second the camera's zone is looked up; only that zone and its neighbours in the list
// (near either side) are drawn. Outside every zone everything is drawn. It hides with
// Renderer.forceRenderingOff, never enabled or SetActive. Hidden hides every zone (the lift's tunnel);
// Prepare shows the zone of a point you're about to be at (the lift's arrival, a teleport) at once.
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

    // The "zone" you're in while Hidden: far from every real one, so none is drawn.
    private const int HiddenZone = 0x100000;
    private const float LookEvery = 0.2f;

    // The zone last shown (int.MinValue before the first look).
    private int shown = int.MinValue;
    private float next;

    public static GillaMineZones Instance { get; private set; }

    // The zone you're in (-1: none of their boxes).
    public int Here { get; private set; } = -1;

    public string HereName
    {
        get
        {
            if (Here >= 0 && Here < zones.Length)
            {
                return zones[Here].name;
            }
            return "";
        }
    }

    private void OnEnable()
    {
        Instance = this;
        shown = int.MinValue;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Hidden = false;
    }

    private void OnDisable()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        // Off: everything drawn again.
        Show(-1);
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < next)
        {
            return;
        }
        next = Time.unscaledTime + LookEvery;
        Camera cam = Camera.main;
        int here;
        if (Hidden)
        {
            here = HiddenZone;
        }
        else if (cam != null)
        {
            here = ZoneAt(cam.transform.position);
        }
        else
        {
            here = -1;
        }
        Here = here;
        if (here != shown)
        {
            Show(here);
        }
    }

    // Which zone holds this point (the first whose boxes do), or -1.
    public int ZoneAt(Vector3 world)
    {
        for (int i = 0; i < zones.Length; i++)
        {
            Bounds[] boxes = zones[i].boxes;
            for (int b = 0; b < boxes.Length; b++)
            {
                if (boxes[b].Contains(world))
                {
                    return i;
                }
            }
        }
        return -1;
    }

    // Whether zone i is drawn while you're in zone `here`: it and its neighbours within near; everything
    // when you're in none.
    public bool Drawn(int i, int here)
    {
        if (here < 0)
        {
            return true;
        }
        return Math.Abs(i - here) <= near;
    }

    // Something's about to be seen from this point (the lift arriving, a teleport): its zone now.
    public static void Prepare(Vector3 at)
    {
        GillaMineZones m = Instance;
        if (m == null)
        {
            return;
        }
        int z = m.ZoneAt(at);
        if (z == m.shown)
        {
            return;
        }
        m.Here = z;
        m.Show(z);
    }

    private void Show(int here)
    {
        shown = here;
        for (int i = 0; i < zones.Length; i++)
        {
            bool drawn = Drawn(i, here);
            Renderer[] rends = zones[i].drawn;
            for (int r = 0; r < rends.Length; r++)
            {
                Renderer rend = rends[r];
                if (rend != null && rend.forceRenderingOff == drawn)
                {
                    rend.forceRenderingOff = !drawn;
                }
            }
        }
    }
}
