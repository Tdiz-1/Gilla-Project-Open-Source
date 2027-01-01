// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// GillaOutOfMap: puts you back when you've got out of the map (through a wall, under a floor, into
// a solid). Ten times a second it looks out from your eyes along 18 ways: inside the map the rays
// land on the faces of the walls round you; out of it they land on the backs of them (the map's
// faces all face in), or your eyes are in something solid, or (in a roofed map) there's no ceiling
// or no floor, or with no wall seen there's nothing under you at all. While you're in, the places
// you've stood are kept; out for a second, you're put back on the last one that's still in (or the
// lift's top landing if you fell out of the lift, or home). Left behind by the lift car counts too.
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
        // Nothing seen round you, and nothing under you.
        public bool adrift;
        // A roofed map with no ceiling or no floor over or under you.
        public bool unroofed;

        public bool Out
        {
            get
            {
                if (solid || adrift || unroofed)
                {
                    return true;
                }
                if (backs < 3)
                {
                    return false;
                }
                return backs > fronts;
            }
        }

        public override string ToString()
        {
            if (solid)
            {
                return string.Format("inside something solid ({0} backs, {1} fronts, {2} open)", backs, fronts, open);
            }
            if (unroofed)
            {
                return string.Format("no ceiling or no floor in a roofed map ({0} backs, {1} fronts, {2} open)", backs, fronts, open);
            }
            return string.Format("{0} backs, {1} fronts, {2} open", backs, fronts, open);
        }
    }

    private struct Spot
    {
        public float time;
        public Vector3 feet;
        public float tall;
        public Vector3 facing;
    }

    private const int Kept = 32;
    private const float Far = 40f;
    private const float OutFor = 1f;
    private const float LeftFor = 0.2f;
    private const int NotFloors = 7940;   // the layers the map isn't on (as FallRespawn)
    private static readonly Vector3[] Ways = MakeWays();
    private static readonly Collider[] touching = new Collider[16];
    // Tests run with no map round them: they only look when asked to.
    public static bool CheckInTests;
    private GorillaLocomotion.Player gt;
    private Transform head;
    private float nextLook;
    private float nextKeep;
    private float outSince = -1f;
    private readonly Spot[] kept = new Spot[Kept];
    private int keptNext;
    private int keptCount;

    // The monster maps have a ceiling and a floor everywhere.
    public static bool Roofed
    {
        get { return GillaPlaces.CurrentName == "BE THE MONSTER's maps"; }
    }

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

    // The six sides, then round the middle every 90 degrees from 45: flat, down a bit and up a bit.
    private static Vector3[] MakeWays()
    {
        List<Vector3> ways = new List<Vector3>();
        ways.Add(Vector3.right);
        ways.Add(Vector3.left);
        ways.Add(Vector3.forward);
        ways.Add(Vector3.back);
        ways.Add(Vector3.up);
        ways.Add(Vector3.down);
        for (int k = 0; k < 4; k++)
        {
            float a = (k * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 flat = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            ways.Add(flat);
            ways.Add((flat + Vector3.down).normalized);
            ways.Add((flat + Vector3.up).normalized);
        }
        return ways.ToArray();
    }

    // What the map is made of, to this player: what their hands climb on, but the layers that aren't floors.
    public static int Mask(GorillaLocomotion.Player player)
    {
        if (player == null)
        {
            return 0;
        }
        return player.locomotionEnabledLayers.value & ~NotFloors;
    }

    public static Reading Read(Vector3 eyes, int mask)
    {
        Reading r = default(Reading);
        // In something solid: a box, sphere, capsule or convex mesh that's still (or kinematic).
        int count = Physics.OverlapSphereNonAlloc(eyes, 0.02f, touching, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count && !r.solid; i++)
        {
            Collider c = touching[i];
            MeshCollider mesh = c as MeshCollider;
            if (mesh != null && !mesh.convex)
            {
                continue;
            }
            Rigidbody body = c.attachedRigidbody;
            if (body != null && !body.isKinematic)
            {
                continue;
            }
            r.solid = true;
        }
        bool backfaces = Physics.queriesHitBackfaces;
        bool roofed = Roofed;
        try
        {
            for (int i = 0; i < Ways.Length; i++)
            {
                Vector3 way = Ways[i];
                Physics.queriesHitBackfaces = true;
                RaycastHit any;
                if (!Physics.Raycast(eyes, way, out any, Far, mask, QueryTriggerInteraction.Ignore))
                {
                    r.open++;
                    if (roofed && (way == Vector3.up || way == Vector3.down))
                    {
                        r.unroofed = true;
                    }
                    continue;
                }
                // The nearest thing seen is a face if a ray that can't see backs meets it as near.
                Physics.queriesHitBackfaces = false;
                RaycastHit face;
                if (Physics.Raycast(eyes, way, out face, any.distance + 0.01f, mask, QueryTriggerInteraction.Ignore)
                    && face.distance <= any.distance + 0.001f)
                {
                    r.fronts++;
                }
                else
                {
                    r.backs++;
                }
            }
            if (r.fronts == 0)
            {
                Physics.queriesHitBackfaces = true;
                r.adrift = !Physics.Raycast(eyes, Vector3.down, Mathf.Infinity, mask, QueryTriggerInteraction.Ignore);
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
        }
        return r;
    }

    private void Start()
    {
        gt = GetComponent<GorillaLocomotion.Player>();
        head = gt != null && gt.headCollider != null ? gt.headCollider.transform : null;
    }

    private bool Watching()
    {
        if (gt == null || head == null)
        {
            return false;
        }
        if (GillaPlaces.Current < 0)
        {
            return false;
        }
        KillCam cam = KillCam.Local;
        if (cam == null)
        {
            return false;
        }
        if (cam.Busy && !cam.Knocked)
        {
            return false;
        }
        if (GillaFreecam.On)
        {
            return false;
        }
        if (gt.locomotionEnabledLayers.value == 0)
        {
            return false;
        }
        if (CheckInTests)
        {
            return true;
        }
        // RECOVERY: the build reads NetworkBootstrap.FlarePulse (not in the project); RoomTag is the same.
        return NetworkBootstrap.RoomTag.Length == 0;
    }

    private void Update()
    {
        if (Time.time < nextLook)
        {
            return;
        }
        nextLook = Time.time + 0.1f;
        if (GillaLiftCar.Carrying)
        {
            keptCount = 0;
            outSince = -1f;
            return;
        }
        if (!Watching())
        {
            outSince = -1f;
            return;
        }
        int mask = Mask(gt);
        Vector3 eyes = head.position;
        Reading r = Read(eyes, mask);
        Last = r;
        bool withLift = !GillaLiftCar.Fallen && !GillaLiftCar.LeftBehind(eyes, mask);
        bool gone;
        if (KillCam.Local.Knocked)
        {
            // Knocked flat your head can be in the walls: only nothing under you counts.
            gone = r.adrift || !withLift;
        }
        else
        {
            gone = r.Out || !withLift;
        }
        if (!gone)
        {
            outSince = -1f;
            if (Time.time >= nextKeep)
            {
                Keep(eyes, mask);
            }
            return;
        }
        if (outSince < 0f)
        {
            outSince = Time.time;
        }
        if (Time.time - outSince + 0.001f < (withLift ? OutFor : LeftFor))
        {
            return;
        }
        PutBack(eyes, r, mask);
        outSince = -1f;
    }

    // Where you are, if you're standing somewhere: your feet on the floor under you.
    private void Keep(Vector3 eyes, int mask)
    {
        nextKeep = Time.time + 0.25f;
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        RaycastHit hit;
        bool found = Physics.Raycast(eyes, Vector3.down, out hit, 4f, mask, QueryTriggerInteraction.Ignore);
        Physics.queriesHitBackfaces = backfaces;
        if (!found || Vector3.Dot(hit.normal, Vector3.up) < 0.6f)
        {
            return;
        }
        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        Vector3 facing = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
        kept[keptNext] = new Spot { time = Time.time, feet = hit.point, tall = eyes.y - hit.point.y, facing = facing };
        keptNext = (keptNext + 1) % Kept;
        keptCount = Mathf.Min(keptCount + 1, Kept);
    }

    private void PutBack(Vector3 eyes, Reading why, int mask)
    {
        PutBacks++;
        bool fell = GillaLiftCar.Fallen;
        GillaLiftCar.Fallen = false;
        KillCam.Local.GetUp();
        if (GillaMapVote.ShapeshifterLeftMap())
        {
            Debug.LogWarning(string.Format("[GillaOutOfMap] the shapeshifter got out of the map at {0:F1} ({1}): out of the hunt, back in the lobby", eyes, why));
            keptCount = 0;
            Show("OUT OF THE HUNT");
            return;
        }
        for (int n = 1; n <= keptCount; n++)
        {
            Spot s = kept[((keptNext - n) % Kept + Kept) % Kept];
            // Not what was kept just before going out: that may have been on the way out.
            if (s.time > outSince - 0.6f)
            {
                continue;
            }
            Vector3 at = s.feet + Vector3.up * s.tall;
            if (Read(at, mask).Out || GillaLiftCar.LeftBehind(at, mask))
            {
                continue;
            }
            Debug.LogWarning(string.Format("[GillaOutOfMap] out of the map at {0:F1} ({1}) for {2:0.0} s: put back where you stood {3:0.0} s before, at {4:F1}",
                new object[] { eyes, why, OutFor, outSince - s.time, s.feet }));
            Put(at, s.facing);
            DropAfter(s.time);
            Show("PUT BACK WHERE YOU WERE");
            return;
        }
        keptCount = 0;
        Vector3 feet;
        Vector3 facing;
        if (fell && GillaLiftCar.Landing(out feet, out facing))
        {
            Debug.LogWarning(string.Format("[GillaOutOfMap] out of the lift at {0:F1} ({1}): put at its top landing", eyes, why));
            GillaTeleport.To(feet, facing);
        }
        else
        {
            Debug.LogWarning(string.Format("[GillaOutOfMap] out of the map at {0:F1} ({1}) for {2:0.0} s, and nowhere kept to put you back: home", eyes, why, OutFor));
            KillCam.Local.SendHome();
        }
        Show("PUT BACK WHERE YOU WERE");
    }

    // Forget the spots kept after this time.
    private void DropAfter(float after)
    {
        while (keptCount > 0)
        {
            int i = ((keptNext - 1) % Kept + Kept) % Kept;
            if (kept[i].time <= after)
            {
                break;
            }
            keptNext = i;
            keptCount--;
        }
    }

    private void Show(string then = null)
    {
        KillCam.Local.FadeIn();
        GillaToast.Show(GillaToast.NearerHand(head.position), "OUT OF THE MAP", then, true);
    }

    // Your eyes to here, turned to face this way.
    private void Put(Vector3 eyes, Vector3 facing)
    {
        GillaPlaces.Prepare(eyes);
        GillaBackroomsSwitch.Prepare(eyes);
        Vector3 from = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (from.sqrMagnitude > 0.0001f && facing.sqrMagnitude > 0.0001f)
        {
            // RECOVERY: unsure — the angle is a helper call (3117830) on (from, facing, up); read as SignedAngle about up.
            gt.Turn(Vector3.SignedAngle(from, facing, Vector3.up));
        }
        transform.position = transform.position + (eyes - head.position);
        Rigidbody body;
        if (TryGetComponent<Rigidbody>(out body))
        {
            body.position = transform.position;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
        Physics.SyncTransforms();
        gt.InitializeValues();
    }
}
