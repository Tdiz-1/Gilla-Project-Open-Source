// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the shipped build's decompiled code (Cpp2IL ISIL).
// The dig site's fuse box, by its door (as GillaKeycardReader is by the locked room's). Each player has
// their own two fuses to find (in a regular lobby, or before you're in a room): made here for you alone
// (Gilla_Item_Fuse, no NetworkObject), fuse i at spots[i], set down on the ground there. Bring each, in
// your hand, to an empty holder and it goes in (GillaCaveFuses keeps which are in, for good); with both
// in, the button's yours: pressed, it opens the door, which shuts again after stayOpen once no one's in
// the doorway.
using System.Collections.Generic;
using Fusion;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class GillaFuseBox : MonoBehaviour
{
    private enum Hunt_
    {
        Make,
        Hold,
        None,
    }

    public GillaDoor door;
    [Tooltip("Where a fuse sits in each holder.")]
    public Transform[] seats = new Transform[2];
    [Tooltip("A fuse in each holder, shown once yours is in (off till then).")]
    public GameObject[] seated = new GameObject[2];
    [Tooltip("Each holder's lamp: red empty, green with your fuse in.")]
    public Renderer[] lamps = new Renderer[2];
    [Tooltip("Green with both of yours in: the button's yours.")]
    public Renderer powerLamp;
    [Tooltip("The button's cap: green while it'll open the door for you, red otherwise.")]
    public Renderer buttonCap;
    [Tooltip("The button's face, where a hand presses it.")]
    public Transform press;
    [Tooltip("The fuse you carry (Gilla_Item_Fuse: a GillaItem with GillaFuse, no NetworkObject).")]
    public GameObject fusePrefab;
    [Tooltip("What `spots` are in (the base).")]
    public Transform spotsSpace;
    [Tooltip("Where your fuses lie, in spotsSpace: the fuse for holder i at spots[i].")]
    public Vector3[] spots = new Vector3[0];
    [Tooltip("How near a holder (m) your fuse has to come, in your hand.")]
    public float reach = 0.2f;
    [Tooltip("How near the button (m) a hand has to come.")]
    public float handReach = 0.13f;
    [Tooltip("How long the door stays open (s).")]
    public float stayOpen = 15f;
    public AudioClip seatSound;
    public AudioClip powerSound;
    public AudioClip acceptSound;
    public AudioClip denySound;
    public Color offColour = new Color(0.9f, 0.08f, 0.06f, 1f);
    public Color onColour = new Color(0.1f, 0.85f, 0.2f, 1f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<GillaFuse> yours = new List<GillaFuse>();
    // Which spot each of your fuses was made at.
    private readonly Dictionary<GillaFuse, int> spotOf = new Dictionary<GillaFuse, int>();
    private MaterialPropertyBlock block;
    // What each lamp shows now (1 on, 0 off).
    private readonly Dictionary<Renderer, int> shownColour = new Dictionary<Renderer, int>();
    private bool touching;
    private float nextTry;
    private float openSince = -1f;
    private float nextMake;

    public static GillaFuseBox Instance { get; private set; }

    public IReadOnlyList<GillaFuse> Yours
    {
        get { return yours; }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        GillaCaveFuses.Changed += Refresh;
    }

    private void OnDisable()
    {
        GillaCaveFuses.Changed -= Refresh;
        ThrowAway();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        Refresh();
    }

    private void Update()
    {
        GillaCaveFuses.Tick();
        Hunt_ hunting = Hunting();
        if (hunting == Hunt_.None)
        {
            ThrowAway();
        }
        else if (hunting == Hunt_.Make)
        {
            Hunt();
        }
        Player gt = Player.Instance;
        TakeFuses();
        if (door != null)
        {
            bool hand = false;
            if (gt != null)
            {
                Vector3 at = press != null ? press.position : transform.position;
                hand = HandAt(gt, at, handReach);
            }
            if (hand && !touching && Time.time >= nextTry)
            {
                nextTry = Time.time + 0.6f;
                if (GillaCaveFuses.AllIn && !door.IsOpen && !door.Busy)
                {
                    door.Press();
                    GillaQuests.Report(GillaQuests.Stat.Doors, 1);
                    Beep(acceptSound, 0.5f);
                }
                else if (!GillaCaveFuses.AllIn)
                {
                    // both in but the door's open or busy: no answer
                    Beep(denySound, 0.3f);
                }
            }
            touching = hand;
            ShutInTime();
        }
        Show(buttonCap, GillaCaveFuses.AllIn && door != null && !door.IsOpen && !door.Busy);
    }

    // Fuses only where the dig site's yours to open: in a regular lobby, or before you're in a room.
    private static Hunt_ Hunting()
    {
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb == null || nb.Joining) return Hunt_.Make;
        NetworkRunner runner = nb.Runner;
        if (runner == null || !runner.IsRunning) return Hunt_.Make;
        if (nb.Kind == NetworkBootstrap.Lobby.Regular) return Hunt_.Make;
        return Hunt_.None;
    }

    // Your fuses: lost ones gone, one made (now and then) for each holder that's still empty.
    private void Hunt()
    {
        yours.RemoveAll(f => f == null || f.Item == null || f.Item.Gone);
        for (int i = yours.Count - 1; i >= 0; i--)
        {
            if (yours[i].Item.Lost)
            {
                Destroy(yours[i].gameObject);
                yours.RemoveAt(i);
            }
        }
        if (spotOf.Count > yours.Count)
        {
            foreach (GillaFuse f in new List<GillaFuse>(spotOf.Keys))
            {
                if (f == null || !yours.Contains(f)) spotOf.Remove(f);
            }
        }
        int need = 2 - GillaCaveFuses.Done;
        while (yours.Count > need)
        {
            GillaFuse extra = yours[yours.Count - 1];
            if (extra.Item.Hand >= 0) GillaHands.Drop(extra.Item);
            Destroy(extra.gameObject);
            yours.RemoveAt(yours.Count - 1);
        }
        if (yours.Count >= need) return;
        if (fusePrefab == null || spots == null || spots.Length == 0) return;
        if (Time.time < nextMake) return;
        nextMake = Time.time + 1f;
        GillaFuse made = MakeFuse();
        if (made != null) yours.Add(made);
    }

    private GillaFuse MakeFuse()
    {
        int count = spots.Length;
        int most = count < 2 ? count : 2;
        int spot = -1;
        if (count >= 1)
        {
            // the spot of a holder that's still empty and has no fuse of yours out
            for (int i = 0; i < most && spot < 0; i++)
            {
                if (!GillaCaveFuses.In(i) && !spotOf.ContainsValue(i)) spot = i;
            }
            if (spot < 0)
            {
                for (int i = 0; i < most && spot < 0; i++)
                {
                    if (!spotOf.ContainsValue(i)) spot = i;
                }
            }
        }
        spot = Mathf.Max(spot, 0);
        Vector3 at = spotsSpace != null ? spotsSpace.TransformPoint(spots[spot]) : spots[spot];
        // set down on whatever's under the spot
        int skip = LayerMask.GetMask("PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes");
        RaycastHit hit;
        if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out hit, 1.5f, Physics.DefaultRaycastLayers & ~skip, QueryTriggerInteraction.Ignore))
        {
            at = hit.point;
        }
        at += Vector3.up * 0.04f;
        GameObject go = Instantiate(fusePrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        go.name = "Gilla_Item_Fuse (yours)";
        Rigidbody body;
        if (go.TryGetComponent<Rigidbody>(out body)) body.isKinematic = true;
        GillaFuse fuse = go.GetComponent<GillaFuse>();
        if (fuse == null)
        {
            Destroy(go);
            return null;
        }
        spotOf[fuse] = spot;
        return fuse;
    }

    private void ThrowAway()
    {
        foreach (GillaFuse f in yours)
        {
            if (f == null) continue;
            if (f.Item != null && f.Item.Hand >= 0) GillaHands.Drop(f.Item);
            Destroy(f.gameObject);
        }
        yours.Clear();
        spotOf.Clear();
    }

    // A fuse of yours, in your hand, brought near an empty holder goes in.
    private void TakeFuses()
    {
        for (int i = 0; i <= 1 && i < seats.Length; i++)
        {
            if (seats[i] == null || GillaCaveFuses.In(i)) continue;
            foreach (GillaFuse f in yours)
            {
                if (f == null || f.Item == null || f.Item.Hand < 0) continue;
                if ((f.transform.position - seats[i].position).sqrMagnitude > reach * reach) continue;
                GillaHands.Drop(f.Item);
                yours.Remove(f);
                Destroy(f.gameObject);
                int doneBefore = GillaCaveFuses.Done;
                GillaCaveFuses.Put(i);
                Beep(seatSound, 0.6f);
                if (doneBefore == 1 && powerSound != null)
                {
                    Sfx.Play(new AudioClip[] { powerSound }, transform.position, 0.8f, 1f, 1f);
                }
                break;
            }
        }
    }

    // Open long enough and no one's in the doorway: it shuts (from each player a moment apart, as the
    // keycard reader does).
    private void ShutInTime()
    {
        if (!door.IsOpen || door.IsMoving)
        {
            openSince = -1f;
            return;
        }
        if (openSince < 0f) openSince = Time.time;
        float extra = 0f;
        if (NetworkApe.Local != null) extra = (NetworkApe.Local.owner % 4) * 0.4f;
        if (Time.time - openSince <= extra + stayOpen) return;
        if (door.Busy || SomeoneInDoorway()) return;
        door.Press();
    }

    private bool SomeoneInDoorway()
    {
        Vector3 foot = door.Foot;
        Vector3 side = Vector3.Cross(Vector3.up, door.Through);
        if (KillCam.Local != null && KillCam.Local.head != null && In(KillCam.Local.head.position, foot, side)) return true;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape.head != null && In(ape.head.position, foot, side)) return true;
        }
        return false;
    }

    // In the build a local function of SomeoneInDoorway (foot and side its captured locals).
    private bool In(Vector3 p, Vector3 foot, Vector3 side)
    {
        Vector3 d = p - foot;
        return Mathf.Abs(Vector3.Dot(d, door.Through)) < door.Thickness * 0.5f + 0.7f
            && Mathf.Abs(Vector3.Dot(d, side)) < door.Width * 0.5f + 0.3f
            && Mathf.Abs(d.y) < 3f;
    }

    private static bool HandAt(Player gt, Vector3 p, float within)
    {
        if (gt.leftHandFollower != null && (gt.leftHandFollower.position - p).sqrMagnitude < within * within) return true;
        return gt.rightHandFollower != null && (gt.rightHandFollower.position - p).sqrMagnitude < within * within;
    }

    private void Beep(AudioClip clip, float buzz)
    {
        if (clip != null) Sfx.Play(new AudioClip[] { clip }, transform.position, 0.8f, 1f, 1f);
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        right.SendHapticImpulse(0, buzz, 0.06f);
        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        left.SendHapticImpulse(0, buzz, 0.06f);
    }

    private void Refresh()
    {
        for (int i = 0; i < 2; i++)
        {
            bool on = GillaCaveFuses.In(i);
            if (i < seated.Length && seated[i] != null && seated[i].activeSelf != on) seated[i].SetActive(on);
            if (i < lamps.Length) Show(lamps[i], on);
        }
        Show(powerLamp, GillaCaveFuses.AllIn);
    }

    private void Show(Renderer r, bool on)
    {
        if (r == null) return;
        int shown = on ? 1 : 0;
        int was;
        if (shownColour.TryGetValue(r, out was) && was == shown) return;
        shownColour[r] = shown;
        if (block == null) block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetColor(BaseColorId, on ? onColour : offColour);
        r.SetPropertyBlock(block);
    }
}
