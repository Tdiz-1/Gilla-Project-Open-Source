// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the shipped build's decompiled code (Cpp2IL ISIL).
// The base's cave under the dig site (as GillaBackroomsSwitch is the backrooms'): what's down there (its
// shell, props, lamps, ore) is only drawn while you're down there, in the dig site, or in front of its
// door while it's open, and goes off (a few parts a frame) a little after you've gone. A part with solid
// colliders (and no ore, light or sound in it) isn't switched off, only its renderers are, so the cave
// stays solid everywhere (Solid is always true; Unsolid and TakesOver always false).
// It also keeps the cave's ore on the network: the room's master client makes it (GillaOreField.Keep),
// wherever they are.
using Fusion;
using UnityEngine;

public class GillaCaveSwitch : MonoBehaviour
{
    [Tooltip("What's switched, nearest the way in first.")]
    public GameObject[] parts = new GameObject[0];
    [Tooltip("The main part of it, world: you're down there.")]
    public Bounds below;
    [Tooltip("Its other parts (the loft's corner, the way in), world.")]
    public Bounds[] belowToo = new Bounds[0];
    [Tooltip("The dig site and its doorway, world.")]
    public Bounds room;
    [Tooltip("In front of the door, world: it's on from here while the door's open.")]
    public Bounds front;
    public GillaDoor door;
    [Tooltip("How many parts a frame.")]
    public int perFrame = 20;
    [Tooltip("Seconds after you've gone before it goes off.")]
    public float offAfter = 3f;
    [Tooltip("The cave's ore on the network (Assets/Gilla/Network/Gilla_OreField.prefab): the room's master client makes it, here, wherever they are (GillaOreField.Keep).")]
    public NetworkObject oreField;

    // Something keeps it on (the freecam, a test).
    public static bool Held;
    private int on;
    private float wantedAt = float.NegativeInfinity;
    // Fully on and just past offAfter: it starts going off next frame.
    private bool leaving;
    // Per part: solid (only its renderers are switched), its renderers and which of them were drawn.
    private bool[] solid = new bool[0];
    private Renderer[][] drawn = new Renderer[0][];
    private bool[][] drawnOn = new bool[0][];

    public static GillaCaveSwitch Instance { get; private set; }

    public bool AllOn
    {
        get { return on >= parts.Length; }
    }

    public bool AllOff
    {
        get { return on < 1; }
    }

    // Solid parts are never switched off (only their renderers), so it's always solid here.
    public bool Solid
    {
        get { return true; }
    }

    public bool IsSolid(int i)
    {
        return i >= 0 && i < solid.Length && solid[i];
    }

    private void Awake()
    {
        Instance = this;
        on = parts.Length;
        Sort();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (Wanted(Eyes()))
        {
            wantedAt = Time.time;
            return;
        }
        All(false);
    }

    // Sorts the parts into solid ones (colliders that aren't triggers, and no ore, light or sound in them:
    // only their renderers go off, remembering which were drawn) and the rest (switched off whole).
    public void Sort()
    {
        solid = new bool[parts.Length];
        drawn = new Renderer[parts.Length][];
        drawnOn = new bool[parts.Length][];
        for (int i = 0; i < parts.Length; i++)
        {
            GameObject part = parts[i];
            if (part == null) continue;
            if (part.GetComponentInChildren<GillaOre>(true) != null) continue;
            if (part.GetComponentInChildren<Light>(true) != null) continue;
            if (part.GetComponentInChildren<AudioSource>(true) != null) continue;
            Collider[] colliders = part.GetComponentsInChildren<Collider>(true);
            bool hard = false;
            for (int c = 0; c < colliders.Length; c++)
            {
                if (!colliders[c].isTrigger)
                {
                    hard = true;
                    break;
                }
            }
            if (!hard) continue;
            solid[i] = true;
            drawn[i] = part.GetComponentsInChildren<Renderer>(true);
            drawnOn[i] = new bool[drawn[i].Length];
            for (int r = 0; r < drawn[i].Length; r++)
            {
                drawnOn[i][r] = drawn[i][r] != null && drawn[i][r].enabled;
            }
        }
    }

    public bool Wanted(Vector3 at)
    {
        if (below.Contains(at) || room.Contains(at)) return true;
        if (door != null && door.IsOpen && front.Contains(at)) return true;
        for (int i = 0; i < belowToo.Length; i++)
        {
            if (belowToo[i].Contains(at)) return true;
        }
        return false;
    }

    // Down there: its main part, or one of its others.
    public bool Inside(Vector3 p)
    {
        if (below.Contains(p)) return true;
        for (int i = 0; i < belowToo.Length; i++)
        {
            if (belowToo[i].Contains(p)) return true;
        }
        return false;
    }

    // Down there, where it's off here (nothing to lie on): never, as it stays solid.
    public static bool Unsolid(Vector3 p)
    {
        GillaCaveSwitch s = Instance;
        return s != null && !s.Solid;
    }

    // Whether this copy should take over something down there from a player who can't see it: the build
    // never does (the cave stays solid for everyone).
    public static bool TakesOver(Vector3 p, PlayerRef mover)
    {
        return false;
    }

    // Something's about to be seen at this point (a teleport, a respawn): switch it all on now.
    public static void Prepare(Vector3 at)
    {
        if (Instance == null || !Instance.Wanted(at)) return;
        Instance.wantedAt = Time.time;
        Instance.All(true);
    }

    private void LateUpdate()
    {
        GillaOreField.Keep(oreField);
        if (Held || Wanted(Eyes())) wantedAt = Time.time;
        if (Time.time - wantedAt < offAfter)
        {
            leaving = false;
            if (on >= parts.Length || perFrame < 1) return;
            for (int n = 0; n < perFrame && on < parts.Length; n++)
            {
                Switch(on, true);
                on++;
            }
            return;
        }
        if (on < 1) return;
        if (on >= parts.Length && !leaving)
        {
            leaving = true;
            return;
        }
        if (perFrame < 1) return;
        for (int n = 0; n < perFrame && on > 0; n++)
        {
            on--;
            Switch(on, false);
        }
    }

    private void All(bool state)
    {
        for (int i = 0; i < parts.Length; i++) Switch(i, state);
        leaving = false;
        on = state ? parts.Length : 0;
    }

    private void Switch(int i, bool state)
    {
        GameObject part = parts[i];
        if (part == null) return;
        if (solid.Length != parts.Length) Sort();
        if (!solid[i])
        {
            if (part.activeSelf != state) part.SetActive(state);
            return;
        }
        // solid: stays on (its colliders with it), only what it draws goes
        if (!part.activeSelf) part.SetActive(true);
        Renderer[] rs = drawn[i];
        for (int r = 0; r < rs.Length; r++)
        {
            if (rs[r] != null) rs[r].enabled = state && drawnOn[i][r];
        }
    }

    private static Vector3 Eyes()
    {
        Camera cam = Camera.main;
        if (cam != null) return cam.transform.position;
        return Vector3.positiveInfinity;
    }
}
