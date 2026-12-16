// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The base's cave under the dig site (as GillaBackroomsSwitch is the backrooms'): what's down there (its
// shell, props, lamps, ore) is only on while you're down there, in the dig site, or in front of its
// door while it's open, and goes off (a few parts a frame) a little after you've gone. Where it's off
// it isn't solid here: Unsolid says so for things lying there, and TakesOver whether this copy should
// take over something down there from a player who can't see it.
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
    // A monster living down there that this copy runs has someone down there to go after: kept on here
    // for it (as GillaBackroomsSwitch.ForMonster), else it would stand on nothing.
    public static bool ForMonster;
    private int on;
    private float wantedAt = float.NegativeInfinity;
    private bool leaving;
    private bool[] solid;

    public static GillaCaveSwitch Instance { get; private set; }

    public bool AllOn
    {
        get { return parts.Length <= on; }
    }

    public bool AllOff
    {
        get { return on < 1; }
    }

    // Everything solid down there is on here.
    public bool Solid
    {
        get
        {
            if (solid == null) return AllOn;
            for (int i = on; i < parts.Length; i++)
            {
                if (solid[i]) return false;
            }
            return true;
        }
    }

    public bool IsSolid(int i)
    {
        return solid != null && i >= 0 && i < solid.Length && solid[i];
    }

    private void Awake()
    {
        Instance = this;
        if (parts == null) parts = new GameObject[0];
        on = parts.Length;
        Learn();
    }

    private void Learn()
    {
        solid = new bool[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            GameObject p = parts[i];
            if (p == null) continue;
            Collider[] cs = p.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cs.Length; c++)
            {
                if (cs[c] != null && !cs[c].isTrigger)
                {
                    solid[i] = true;
                    break;
                }
            }
        }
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

    // Puts the parts nearest the way in (the door) first, so it switches on from there out.
    public void Sort()
    {
        if (parts == null || parts.Length < 2) return;
        Vector3 from = door != null ? door.transform.position : room.center;
        System.Array.Sort(parts, (a, b) =>
        {
            float da = a != null ? (a.transform.position - from).sqrMagnitude : float.MaxValue;
            float db = b != null ? (b.transform.position - from).sqrMagnitude : float.MaxValue;
            return da.CompareTo(db);
        });
        Learn();
    }

    public bool Wanted(Vector3 at)
    {
        if (Inside(at) || room.Contains(at)) return true;
        if (door != null && door.IsOpen) return front.Contains(at);
        return false;
    }

    // Down there: its main part, or one of its others.
    public bool Inside(Vector3 p)
    {
        if (below.Contains(p)) return true;
        if (belowToo != null)
        {
            for (int i = 0; i < belowToo.Length; i++)
            {
                if (belowToo[i].Contains(p)) return true;
            }
        }
        return false;
    }

    // Down there, where it's off here (nothing to lie on).
    public static bool Unsolid(Vector3 p)
    {
        GillaCaveSwitch s = Instance;
        if (s == null) return false;
        return s.Inside(p) && !s.Solid;
    }

    // Whether this copy should take over something down there that the mover has: it's solid here and the
    // mover isn't anywhere it'd be on for them.
    public static bool TakesOver(Vector3 p, PlayerRef mover)
    {
        GillaCaveSwitch s = Instance;
        if (s == null || !s.Inside(p) || !s.Solid) return false;
        if (mover.IsNone) return true;
        NetworkApe ape = NetworkApe.Find(mover);
        if (ape == null || ape.head == null) return false;
        return !s.Wanted(ape.head.position);
    }

    // Something's about to be seen at this point (a teleport, a respawn): switch it all on now.
    public static void Prepare(Vector3 at)
    {
        GillaCaveSwitch s = Instance;
        if (s == null || !s.Wanted(at)) return;
        s.wantedAt = Time.time;
        s.All(true);
    }

    private void LateUpdate()
    {
        GillaOreField.Keep(oreField);
        if (Held || ForMonster || Wanted(Eyes()))
        {
            wantedAt = Time.time;
            leaving = false;
        }
        else
        {
            leaving = true;
        }
        if (perFrame < 1) return;
        if (leaving && offAfter <= Time.time - wantedAt)
        {
            for (int i = 0; i < perFrame && on > 0; i++)
            {
                on--;
                Switch(on, false);
            }
        }
        else if (!leaving || Time.time - wantedAt < offAfter)
        {
            for (int i = 0; i < perFrame && on < parts.Length; i++)
            {
                Switch(on, true);
                on++;
            }
        }
    }

    private void All(bool state)
    {
        for (int i = 0; i < parts.Length; i++) Switch(i, state);
        on = state ? parts.Length : 0;
    }

    private void Switch(int i, bool state)
    {
        if (i < 0 || i >= parts.Length) return;
        GameObject part = parts[i];
        if (part != null && part.activeSelf != state) part.SetActive(state);
    }

    private static Vector3 Eyes()
    {
        Camera cam = Camera.main;
        if (cam != null) return cam.transform.position;
        return Vector3.positiveInfinity;
    }
}
