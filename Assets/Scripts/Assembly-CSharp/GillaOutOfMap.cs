// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaOutOfMap: puts you back when you've got out of the map (through a wall, under a floor, into
// a solid). Every so often it looks out from your eyes along a spread of ways: inside the map the
// rays land on the faces of the walls round you; out of it they land on the backs of them (the map's
// faces all face in) or find nothing at all, or your eyes are in something solid. While you're
// in, the places you've stood are kept; out for a moment, you're put back on the last one that's
// still in (FallRespawn is for falling off the bottom of the world; this is for getting out of it).
// It's added to your player by itself, on every scene.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GillaOutOfMap : MonoBehaviour
{
    public struct Reading
    {
        public int backs;
        public int fronts;
        public int open;
        public bool solid;

        // In something solid; or more of the walls seen from behind than from in front; or seeing
        // nothing round you in nearly every way with nothing under you.
        public bool Out
        {
            get
            {
                if (solid)
                {
                    return true;
                }
                if (backs >= 3 && backs > fronts)
                {
                    return true;
                }
                int all = backs + fronts + open;
                return all > 0 && fronts == 0 && backs == 0 && open >= all;
            }
        }

        public override string ToString()
        {
            return "backs " + backs + ", fronts " + fronts + ", open " + open + (solid ? ", in something solid" : "") + (Out ? " (OUT)" : "");
        }
    }

    private struct Spot
    {
        public float time;
        public Vector3 feet;
        public float tall;
        public Vector3 facing;
    }

    private static Vector3[] Ways;
    // What's round the eyes (OverlapSphere made a new array each look).
    private static readonly Collider[] nearby = new Collider[32];
    // Your own looks are spread over frames: this many ways a frame (26 ways: 4 frames).
    private const int WaysAFrame = 7;
    // Tests run with no map round them: they only look when asked to.
    public static bool CheckInTests;
    private const float LookEvery = 0.25f;
    private const float KeepEvery = 1f;
    private const float OutFor = 0.75f;
    private const float Far = 80f;
    private const int Kept = 24;
    private const int NotFloors = 7940;   // the layers the map isn't on (as FallRespawn)
    private GorillaLocomotion.Player gt;
    private Transform head;
    private float nextLook;
    private float nextKeep;
    private float outSince = -1f;
    private readonly Spot[] kept = new Spot[Kept];
    private int keptNext;
    private int keptCount;

    public static int PutBacks { get; private set; }
    public static Reading Last { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        PutBacks = 0;
        Last = default(Reading);
        CheckInTests = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Attach();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Attach();
    }

    private static void Attach()
    {
        GorillaLocomotion.Player p = GorillaLocomotion.Player.Instance != null
            ? GorillaLocomotion.Player.Instance
            : FindAnyObjectByType<GorillaLocomotion.Player>();
        if (p == null || p.GetComponent<GillaOutOfMap>() != null)
        {
            return;
        }
        p.gameObject.AddComponent<GillaOutOfMap>();
    }

    private static Vector3[] MakeWays()
    {
        // The 26 ways out of a cube's middle (its faces, edges and corners), the down one first.
        List<Vector3> ways = new List<Vector3> { Vector3.down };
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (x == 0 && y == 0 && z == 0)
                    {
                        continue;
                    }
                    if (x == 0 && y == -1 && z == 0)
                    {
                        continue;
                    }
                    ways.Add(new Vector3(x, y, z).normalized);
                }
            }
        }
        return ways.ToArray();
    }

    // What the map is made of, to this player: what their hands climb on.
    public static int Mask(GorillaLocomotion.Player player)
    {
        int mask = ~NotFloors;
        if (player != null && player.locomotionEnabledLayers.value != 0)
        {
            mask = player.locomotionEnabledLayers.value;
        }
        return mask;
    }

    // A whole reading at once (putting you back checks the kept spots this way; your own looks are spread
    // over a few frames, see Update).
    public static Reading Read(Vector3 eyes, int mask)
    {
        Reading r = default(Reading);
        Begin(eyes, mask, ref r);
        LookAlong(eyes, mask, 0, WayCount, ref r);
        return r;
    }

    private static int WayCount
    {
        get
        {
            if (Ways == null)
            {
                Ways = MakeWays();
            }
            return Ways.Length;
        }
    }

    // A reading's start: whether the eyes are in something solid.
    private static void Begin(Vector3 eyes, int mask, ref Reading r)
    {
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            r.solid = InsideSomething(eyes, mask);
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
        }
    }

    // Some of the ways (from, up to but not including to), counted into the reading. Each ray takes the
    // nearest wall it meets (a ray with room for one hit reported any one of them, not the nearest, so a
    // far wall's back could count over the face right in front of you).
    private static void LookAlong(Vector3 eyes, int mask, int from, int to, ref Reading r)
    {
        if (Ways == null)
        {
            Ways = MakeWays();
        }
        to = Mathf.Min(to, Ways.Length);
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            for (int i = from; i < to; i++)
            {
                Vector3 way = Ways[i];
                RaycastHit hit;
                if (!Physics.Raycast(eyes, way, out hit, Far, mask, QueryTriggerInteraction.Ignore))
                {
                    r.open++;
                    continue;
                }
                if (Vector3.Dot(hit.normal, way) > 0.05f)
                {
                    r.backs++;
                }
                else
                {
                    r.fronts++;
                }
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
        }
    }

    // Eyes in a box, sphere or capsule (a solid one, not a mesh's surface): its middle is reached
    // from the eyes without crossing its skin.
    private static bool InsideSomething(Vector3 eyes, int mask)
    {
        int count = Physics.OverlapSphereNonAlloc(eyes, 0.02f, nearby, mask, QueryTriggerInteraction.Ignore);
        GorillaLocomotion.Player you = GorillaLocomotion.Player.Instance;
        for (int n = 0; n < count; n++)
        {
            Collider c = nearby[n];
            if (c == null || c is MeshCollider mc && !mc.convex)
            {
                continue;
            }
            if (you != null && c.transform.IsChildOf(you.transform))
            {
                continue;
            }
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
            {
                continue;
            }
            Vector3 closest = c.ClosestPoint(eyes);
            if ((closest - eyes).sqrMagnitude < 1e-8f)
            {
                return true;
            }
        }
        return false;
    }

    private void Start()
    {
        gt = GetComponent<GorillaLocomotion.Player>();
        if (gt != null && gt.headCollider != null)
        {
            head = gt.headCollider.transform;
        }
        nextLook = Time.time + 2f;
        nextKeep = Time.time + 1f;
    }

    private bool Watching()
    {
        if (head == null || gt == null || !gt.isActiveAndEnabled)
        {
            return false;
        }
        if (Application.isBatchMode && !CheckInTests)
        {
            return false;
        }
        if (Time.timeSinceLevelLoad < 3f)
        {
            return false;
        }
        if (GillaFreecam.On)
        {
            return false;
        }
        KillCam cam = KillCam.Local;
        if (cam != null && cam.Busy)
        {
            return false;
        }
        return true;
    }

    private void Update()
    {
        float now = Time.time;
        if (looking)
        {
            // A look under way: a few more of its ways this frame, all from where the eyes were when it began.
            Step();
            return;
        }
        if (now < nextLook)
        {
            return;
        }
        nextLook = now + LookEvery;
        if (!Watching() || GorillaSim.FlyingOrNoclip)   // desktop fly / noclip goes through walls on purpose
        {
            outSince = -1f;
            return;
        }
        lookMask = Mask(gt);
        lookEyes = head.position;
        lookSoFar = default(Reading);
        Begin(lookEyes, lookMask, ref lookSoFar);
        lookNext = 0;
        looking = true;
        Step();
    }

    // The 26 rays of a look were all cast in one frame, four times a second: now a few a frame.
    private bool looking;
    private int lookNext;
    private int lookMask;
    private Vector3 lookEyes;
    private Reading lookSoFar;

    private void Step()
    {
        LookAlong(lookEyes, lookMask, lookNext, lookNext + WaysAFrame, ref lookSoFar);
        lookNext += WaysAFrame;
        if (lookNext < WayCount)
        {
            return;
        }
        looking = false;
        if (!Watching() || GorillaSim.FlyingOrNoclip)
        {
            outSince = -1f;
            return;
        }
        Seen(Time.time, lookEyes, lookMask, lookSoFar);
    }

    // What a whole look found.
    private void Seen(float now, Vector3 eyes, int mask, Reading r)
    {
        Last = r;
        if (!r.Out)
        {
            outSince = -1f;
            if (nextKeep <= now)
            {
                nextKeep = now + KeepEvery;
                Keep(eyes, mask);
            }
            return;
        }
        if (outSince < 0f)
        {
            outSince = now;
            return;
        }
        if (now - outSince >= OutFor)
        {
            PutBack(eyes, r, mask);
        }
    }

    // Where you are, if you're standing somewhere: your feet on the floor under you.
    private void Keep(Vector3 eyes, int mask)
    {
        if (!Physics.Raycast(eyes, Vector3.down, out RaycastHit hit, 3f, mask, QueryTriggerInteraction.Ignore))
        {
            return;
        }
        if (hit.normal.y < 0.6f)
        {
            return;
        }
        Vector3 facing = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (facing.sqrMagnitude < 1e-4f)
        {
            facing = Vector3.forward;
        }
        kept[keptNext] = new Spot { time = Time.time, feet = hit.point, tall = eyes.y - hit.point.y, facing = facing.normalized };
        keptNext = (keptNext + 1) % Kept;
        keptCount = Mathf.Min(keptCount + 1, Kept);
    }

    private void PutBack(Vector3 eyes, Reading why, int mask)
    {
        // The last few spots may have been on the way out: drop those kept just before.
        DropAfter(outSince - 1.5f);
        for (int n = 0; n < keptCount; n++)
        {
            int i = (keptNext - 1 - n + Kept * 2) % Kept;
            Spot s = kept[i];
            Vector3 at = s.feet + Vector3.up * Mathf.Clamp(s.tall, 0.4f, 2f);
            if (Read(at, mask).Out)
            {
                continue;
            }
            Debug.Log("[GillaOutOfMap] out of the map at " + eyes + " (" + why + "): put back where you stood " + (Time.time - s.time).ToString("0") + " s ago");
            Put(s.feet, s.facing);
            return;
        }
        // Nowhere kept that's in: where the scene starts you.
        Debug.Log("[GillaOutOfMap] out of the map at " + eyes + " (" + why + "): put back at the start");
        Transform spawn = transform;
        Put(GillaTeleport.FloorUnder(spawn.position + Vector3.up, 4f), Vector3.ProjectOnPlane(spawn.forward, Vector3.up));
    }

    private void DropAfter(float after)
    {
        while (keptCount > 0)
        {
            int i = (keptNext - 1 + Kept) % Kept;
            if (kept[i].time < after)
            {
                break;
            }
            keptNext = i;
            keptCount--;
        }
    }

    private void Show()
    {
        GillaToast.Show(1, "PUT BACK", "YOU GOT OUT OF THE MAP", false);
    }

    private void Put(Vector3 feet, Vector3 facing)
    {
        outSince = -1f;
        if (!GillaTeleport.To(feet, facing))
        {
            return;
        }
        PutBacks++;
        nextLook = Time.time + 1f;
        Show();
    }
}
