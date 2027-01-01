// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// The map's places (the scene's Places object): each a world box and the objects that are its. Only the
// place your eyes are in (and the one that's out with it) is switched on; the rest are switched off.
// It also sends you home when you walk into a mode's map that you didn't come to by its play button,
// and knows where the school (ModeSchool) is, so toys can be kept out of it (InSchool).
using System;
using UnityEngine;

public class GillaPlaces : MonoBehaviour
{
    [Serializable]
    public class Place
    {
        public string name;
        [Tooltip("Where you are when you're in it (world).")]
        public Bounds area;
        [Tooltip("What's switched on and off with it.")]
        public GameObject[] roots = new GameObject[0];
        [Tooltip("The place that's out with it (BE THE MONSTER's lobby and its map), or -1.")]
        public int with = -1;
    }

    [Tooltip("Smaller first: a point in two areas is in the first one's place.")]
    public Place[] places = new Place[0];
    private static GillaPlaces instance;
    private int current = -1;
    // The school's box (its rooms' colliders, 2 m wider and 3 m taller each side), what it was measured
    // from, and when it was last looked for.
    private static Bounds? school;
    private static Transform schoolMeasured;
    private static float schoolLookedAt = -10f;

    public static int Current
    {
        get
        {
            if (instance != null)
            {
                return instance.current;
            }
            return -1;
        }
    }

    public static string CurrentName
    {
        get
        {
            if (!(instance != null))
            {
                return null;
            }
            int c = instance.current;
            if (c < 0)
            {
                return null;
            }
            if (instance.places.Length <= c)
            {
                return null;
            }
            return instance.places[c].name;
        }
    }

    public static bool AreaNamed(string name, out Bounds area)
    {
        area = default(Bounds);
        if (!(instance == null))
        {
            Place[] arr = instance.places;
            for (int i = 0; i < arr.Length; i++)
            {
                Place place = arr[i];
                if (place.name == name)
                {
                    area = place.area;
                    return true;
                }
            }
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetSchool()
    {
        school = null;
        schoolMeasured = null;
        schoolLookedAt = -10f;
    }

    // In the school (no toy guns there). Looked for again every 2 s until it's found.
    public static bool InSchool(Vector3 at)
    {
        if (schoolMeasured == null && Time.unscaledTime - schoolLookedAt > 2f)
        {
            MeasureSchool();
        }
        if (schoolMeasured == null || !school.HasValue)
        {
            return false;
        }
        return school.Value.Contains(at);
    }

    private static void MeasureSchool()
    {
        schoolLookedAt = Time.unscaledTime;
        school = null;
        GameObject baseObj = GameObject.Find("Gilla_NewBase");
        if (baseObj == null)
        {
            return;
        }
        Transform schoolRoot = baseObj.transform.Find("ModeSchool");
        if (schoolRoot == null)
        {
            return;
        }
        Transform rooms = schoolRoot.Find("ModeSchoolRooms");
        Bounds box;
        if (!Measure(rooms, out box) && !Measure(schoolRoot, out box))
        {
            return;
        }
        Vector3 grow = new Vector3(2f, 3f, 2f);
        box.SetMinMax(box.min - grow, box.max + grow);
        school = new Bounds?(box);
        schoolMeasured = schoolRoot;
    }

    // The world box round the solid box and mesh colliders under root (their 8 corners each).
    private static bool Measure(Transform root, out Bounds box)
    {
        box = default(Bounds);
        if (root == null)
        {
            return false;
        }
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        bool any = false;
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider c = colliders[i];
            if (c.isTrigger)
            {
                continue;
            }
            Vector3 center;
            Vector3 extents;
            BoxCollider boxCol = c as BoxCollider;
            if (boxCol != null)
            {
                center = boxCol.center;
                extents = boxCol.size * 0.5f;
            }
            else
            {
                MeshCollider meshCol = c as MeshCollider;
                if (meshCol == null || meshCol.sharedMesh == null)
                {
                    continue;
                }
                Bounds mb = meshCol.sharedMesh.bounds;
                center = mb.center;
                extents = mb.extents;
            }
            Matrix4x4 toWorld = c.transform.localToWorldMatrix;
            for (int k = 0; k < 8; k++)
            {
                Vector3 corner = center + new Vector3((k & 1) != 0 ? extents.x : -extents.x, (k & 2) != 0 ? extents.y : -extents.y, (k & 4) != 0 ? extents.z : -extents.z);
                Vector3 world = toWorld.MultiplyPoint3x4(corner);
                if (!any)
                {
                    box = new Bounds(world, Vector3.zero);
                    any = true;
                }
                else
                {
                    box.Encapsulate(world);
                }
            }
        }
        return any;
    }

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Start()
    {
        int p = Find(Eyes());
        if (p > -1)
        {
            Apply(p);
        }
    }

    private void LateUpdate()
    {
        int p = Find(Eyes());
        if (p > -1 && p != current)
        {
            Apply(p);
        }
        KeepOut();
    }

    // Walked into a mode's map without its play button (not while being carried, dying, or flying the
    // freecam; not in a tagged test room): sent home, and told to use the play button.
    private void KeepOut()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        KillCam cam = KillCam.Local;
        if (boot == null || cam == null || cam.head == null || cam.Busy)
        {
            return;
        }
        if (GillaFreecam.On)
        {
            return;
        }
        // RECOVERY: the build reads NetworkBootstrap.FlarePulse (not in the project); RoomTag is the same.
        if (NetworkBootstrap.RoomTag.Length > 0)
        {
            return;
        }
        NetworkBootstrap.Lobby mode;
        if (!InMode(cam.head.position, out mode))
        {
            return;
        }
        // RECOVERY: the build reads boot.FrameStage (not in the project); Going is the same.
        if (mode == boot.Going)
        {
            return;
        }
        cam.SendHome();
        GillaToast.Show(GillaToast.NearerHand(cam.head.position), "PLAY BUTTON ONLY", "PRESS PLAY TO GO TO THAT MAP", true);
    }

    // Whether this point is in a mode's place (SPLASH, MONSTER, SANDBOX or PVP), and which mode. A point in
    // any other place isn't (whatever came before it in the list).
    public bool InMode(Vector3 at, out NetworkBootstrap.Lobby mode)
    {
        mode = NetworkBootstrap.Lobby.Regular;
        for (int i = 0; i < places.Length; i++)
        {
            Place place = places[i];
            if (!place.area.Contains(at))
            {
                continue;
            }
            bool splash = place.name.Contains("SPLASH");
            bool monster = place.name.Contains("MONSTER");
            bool sandbox = place.name == "SANDBOX";
            bool pvp = place.name == "PVP";
            if (!splash && !monster && !sandbox && !pvp)
            {
                mode = NetworkBootstrap.Lobby.Regular;
                return false;
            }
            mode = splash ? NetworkBootstrap.Lobby.Splash
                : sandbox ? NetworkBootstrap.Lobby.Sandbox
                : pvp ? NetworkBootstrap.Lobby.Pvp
                : NetworkBootstrap.Lobby.Monster;
        }
        return mode != NetworkBootstrap.Lobby.Regular;
    }

    public static void Prepare(Vector3 at)
    {
        if (!(instance == null))
        {
            int p = instance.Find(at);
            if (p > -1 && p != instance.current)
            {
                instance.Apply(p);
            }
        }
    }

    private static Vector3 Eyes()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            return cam.transform.position;
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance; /* ? */
        if (player != null && player.headCollider != null)
        {
            return player.headCollider.transform.position;
        }
        return Vector3.positiveInfinity;
    }

    private int Find(Vector3 at)
    {
        for (int i = 0; i < places.Length; i++)
        {
            if (places[i].area.Contains(at))
            {
                return i;
            }
        }
        return -1;
    }

    private void Apply(int p)
    {
        current = p;
        int with = places[p].with;
        for (int pass = 0; pass != 2; pass++)
        {
            for (int i = 0; i < places.Length; i++)
            {
                bool value = i == p || i == with;
                if ((pass != 1) != value)
                {
                    GameObject[] roots = places[i].roots;
                    for (int j = 0; j < roots.Length; j++)
                    {
                        GameObject go = roots[j];
                        if (go != null)
                        {
                            if (value != go.activeSelf)
                            {
                                go.SetActive(value);
                            }
                        }
                    }
                }
            }
        }
        string str1 = places[p].name;
        string str2 = "";
        if (with > -1)
        {
            str2 = " and " + places[with].name;
        }
        Debug.Log("[GillaPlaces] in " + str1 + str2 + ": the rest switched off");
    }
}
