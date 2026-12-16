// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaProximityDoor: a hinged door leaf that swings open by itself while someone is near its
// doorway and shuts again once they've gone (the moderators' staff room door).
//
// It is local on every headset, on purpose: whether it's open follows only from where the players
// are, and every headset sees every player, so each one works it out for itself (nothing is sent).
//
// Moderators only: from the front, only Gilla's moderators open it (you: YouModerate; another
// player: TheyModerate); from inside the room (past openSide) anyone opens it, so no one is shut in.
// A player who isn't a moderator is kept from walking in behind one by a wall across the doorway
// (StaffOnlyWall) that only their own headset has, and one found inside the staff room any other
// way (a fling, a glitch) is put back out in front of the door (KeepOut).
using System;
using System.Reflection;
using UnityEngine;

public class GillaProximityDoor : MonoBehaviour
{
    [Tooltip("Degrees it swings open about its up, from shut (positive: into the room the user's door faces).")]
    public float openAngle = 95f;
    [Tooltip("The doorway's middle, in the space of what the leaf hangs from (so it holds wherever the map's put): whoever's this near it opens it.")]
    public Vector3 middle;
    [Tooltip("Metres from the doorway's middle that open it.")]
    public float reach = 1.8f;
    [Tooltip("Roughly how many seconds it takes to swing open (it goes a touch past and settles); shutting takes about twice that.")]
    public float openTime = 0.3f;
    [Tooltip("Only Gilla's moderators open it from the front (ModMenuAccess.IsModerator; another player by the Moderator item in their public list).")]
    public bool moderatorsOnly;
    [Tooltip("The side it opens into, in its parent's space: whoever's on the other side opens it, moderator or not.")]
    public Vector3 openSide = Vector3.forward;

    // Whether you're a moderator here (ModMenuAccess.IsModerator: the server's Moderator item, or an owner
    // it granted; nobody without that server data). The owner (and the editor, for testing) still counts.
    public static Func<bool> YouModerate = DefaultYouModerate;
    // Whether another player is: by the title they show (owner or dev), till their moderator item
    // can be read.
    public static Func<NetworkApe, bool> TheyModerate = DefaultTheyModerate;

    private const float LookEvery = 0.1f;
    private const float Settle = 0.55f;   // damping of the swing (under 1: it goes a touch past)
    private Quaternion shut = Quaternion.identity;
    private float open;
    private float speed;
    private float nextLook;
    private bool someoneNear;
    private float sign = 1f;
    private BoxCollider wall;
    private BoxCollider room;
    private Bounds block;
    private bool hasBlock;
    private float keptOutAt = -10f;
    private static PropertyInfo titleProp;
    private static bool titleLooked;

    public BoxCollider StaffOnlyWall
    {
        get { return wall; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        YouModerate = DefaultYouModerate;
        TheyModerate = DefaultTheyModerate;
        titleProp = null;
        titleLooked = false;
    }

    private static bool DefaultYouModerate()
    {
        return ModMenuAccess.IsModerator || ModMenuAccess.IsOwner;
    }

    // Another player's a moderator by the Moderator item in their public list (GillaOwned: false while it
    // isn't known), or by the title they show (owner or dev).
    private static bool DefaultTheyModerate(NetworkApe ape)
    {
        if (ape == null)
        {
            return false;
        }
        if (GillaOwned.HasItem(ape.AccountId, ModMenuAccess.ModeratorItem))
        {
            return true;
        }
        try
        {
            if (!titleLooked)
            {
                titleLooked = true;
                titleProp = typeof(NetworkApe).GetProperty("Title", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            }
            if (titleProp == null || ape.Object == null || !ape.Object.IsValid)
            {
                return false;
            }
            int title = Convert.ToInt32(titleProp.GetValue(ape));
            return title == NameTitles.Owner || title == NameTitles.Dev;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void Awake()
    {
        shut = transform.localRotation;
        // Which way to turn so it swings into openSide: the leaf's free edge is at the doorway's
        // middle side of the hinge.
        Vector3 hinge = transform.localPosition;
        Vector3 edge = middle - hinge;
        edge.y = 0f;
        if (edge.sqrMagnitude > 1e-6f && openSide.sqrMagnitude > 1e-6f)
        {
            Vector3 swung = Quaternion.AngleAxis(openAngle, Vector3.up) * edge;
            sign = Vector3.Dot(swung, openSide) >= 0f ? 1f : -1f;
        }
    }

    private void Start()
    {
        if (!moderatorsOnly)
        {
            return;
        }
        MakeWall();
        FindRoom();
    }

    // A box across the doorway, as big as the leaf: solid only to your own player while you're
    // not a moderator.
    private void MakeWall()
    {
        Bounds leaf = new Bounds();
        bool any = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!any)
            {
                leaf = r.bounds;
                any = true;
            }
            else
            {
                leaf.Encapsulate(r.bounds);
            }
        }
        Transform parent = transform.parent;
        GameObject go = new GameObject("StaffOnlyWall");
        go.layer = gameObject.layer;
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            go.layer = c.gameObject.layer;
            break;
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = middle;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        wall = go.AddComponent<BoxCollider>();
        Vector3 across = openSide.sqrMagnitude > 1e-6f ? openSide.normalized : Vector3.forward;
        float wide = 1f;
        float tall = 2.2f;
        float lift = 0f;
        if (any)
        {
            Vector3 local = parent != null ? parent.InverseTransformVector(leaf.size) : leaf.size;
            wide = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z));
            tall = Mathf.Abs(local.y);
            Vector3 c = parent != null ? parent.InverseTransformPoint(leaf.center) : leaf.center;
            lift = c.y - middle.y;
        }
        // Across the doorway (square to openSide), as wide and tall as the leaf.
        wall.center = new Vector3(0f, lift, 0f);
        wall.size = Mathf.Abs(across.z) >= Mathf.Abs(across.x)
            ? new Vector3(wide, tall, 0.12f)
            : new Vector3(0.12f, tall, wide);
        wall.enabled = false;
    }

    // The staff room: the box beside the door that keeps monsters out of it (MonsterBarrier), or
    // failing that, a room-sized box behind the doorway.
    private void FindRoom()
    {
        Transform up = transform.parent;
        for (int depth = 0; up != null && depth < 3 && room == null; depth++, up = up.parent)
        {
            foreach (BoxCollider b in up.GetComponentsInChildren<BoxCollider>(true))
            {
                if (b == wall)
                {
                    continue;
                }
                if (b.gameObject.name.IndexOf("Barrier", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    room = b;
                    break;
                }
            }
        }
        if (room != null)
        {
            block = room.bounds;
            hasBlock = true;
            return;
        }
        Transform parent = transform.parent;
        Vector3 inward = -(openSide.sqrMagnitude > 1e-6f ? openSide.normalized : Vector3.forward);
        Vector3 at = middle + inward * 3f;
        Vector3 world = parent != null ? parent.TransformPoint(at) : at;
        block = new Bounds(world, new Vector3(6f, 3.5f, 6f));
        hasBlock = true;
    }

    private void Update()
    {
        float now = Time.time;
        if (nextLook <= now)
        {
            nextLook = now + LookEvery;
            someoneNear = Near();
            if (moderatorsOnly)
            {
                KeepOut();
            }
        }
        float want = someoneNear ? 1f : 0f;
        // A spring a touch under critical damping: it swings a little past, then settles; opening
        // takes about openTime, shutting about twice that.
        float t = Mathf.Max(openTime, 0.05f) * (someoneNear ? 1f : 2f);
        float w = 4.2f / t;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        speed += (w * w * (want - open) - 2f * Settle * w * speed) * dt;
        open += speed * dt;
        if (!someoneNear && open < 0f)
        {
            open = 0f;
            speed = 0f;
        }
        transform.localRotation = Quaternion.AngleAxis(sign * openAngle * open, Vector3.up) * shut;
    }

    private bool Near()
    {
        Transform parent = transform.parent;
        Vector3 mid = parent != null ? parent.TransformPoint(middle) : middle;
        float scale = parent != null ? parent.lossyScale.x : 1f;
        float r = reach * Mathf.Abs(scale);
        float r2 = r * r;
        Transform you = YourHead();
        if (you != null && (you.position - mid).sqrMagnitude <= r2)
        {
            if (!moderatorsOnly || Beyond(you.position) || Ask(YouModerate))
            {
                return true;
            }
        }
        NetworkApe local = NetworkApe.Local;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape == local || ape.head == null)
            {
                continue;
            }
            Vector3 p = ape.head.position;
            if ((p - mid).sqrMagnitude > r2)
            {
                continue;
            }
            if (!moderatorsOnly || Beyond(p) || Ask(TheyModerate, ape))
            {
                return true;
            }
        }
        return false;
    }

    // On the far side of the doorway from openSide: inside the room.
    private bool Beyond(Vector3 at)
    {
        Transform parent = transform.parent;
        Vector3 local = parent != null ? parent.InverseTransformPoint(at) : at;
        return Vector3.Dot(local - middle, openSide) < 0f;
    }

    // Your own headset only: the wall's up for you while you're out front and not a moderator, and
    // if you're in the staff room without being one, you're put back out in front of the door.
    private void KeepOut()
    {
        Transform you = YourHead();
        bool mod = Ask(YouModerate);
        if (wall != null)
        {
            wall.enabled = you != null && !mod && !Beyond(you.position);
        }
        if (you == null || mod || !hasBlock)
        {
            return;
        }
        if (!InStaffRoom(you.position) || Time.time - keptOutAt < 2f)
        {
            return;
        }
        keptOutAt = Time.time;
        Transform parent = transform.parent;
        Vector3 side = openSide.sqrMagnitude > 1e-6f ? openSide.normalized : Vector3.forward;
        Vector3 outside = middle + side * (reach * 0.5f + 0.6f);
        Vector3 world = parent != null ? parent.TransformPoint(outside) : outside;
        Vector3 facing = parent != null ? parent.TransformDirection(side) : side;
        GillaTeleport.To(GillaTeleport.FloorUnder(world + Vector3.up, 4f), facing);
    }

    public bool InStaffRoom(Vector3 at)
    {
        if (!hasBlock)
        {
            return false;
        }
        Bounds b = block;
        b.Expand(-0.1f);
        return b.Contains(at) && Beyond(at);
    }

    private static Transform YourHead()
    {
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        if (gt != null && gt.headCollider != null)
        {
            return gt.headCollider.transform;
        }
        Camera cam = Camera.main;
        return cam != null ? cam.transform : null;
    }

    private static bool Ask(Func<bool> f)
    {
        try
        {
            return f != null && f();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool Ask(Func<NetworkApe, bool> f, NetworkApe ape)
    {
        try
        {
            return f != null && f(ape);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void OnDestroy()
    {
        if (wall != null)
        {
            Destroy(wall.gameObject);
        }
    }
}
