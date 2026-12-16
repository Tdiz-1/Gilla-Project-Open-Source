// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The dig site's fuse box, by its door (as GillaKeycardReader is by the locked room's). Each player has
// their own two fuses to find: made here for you alone (Gilla_Item_Fuse, no NetworkObject) at two of
// the spots about the base, picked at random. Bring each, in your hand, to a holder and it goes in
// (GillaCaveFuses keeps which are in, for good); with both in, the button's yours: pressed, it opens
// the door, which shuts again after stayOpen once no one's in the doorway.
using System.Collections.Generic;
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
    public Transform[] seats = new Transform[0];
    [Tooltip("A fuse in each holder, shown once yours is in (off till then).")]
    public GameObject[] seated = new GameObject[0];
    [Tooltip("Each holder's lamp: red empty, green with your fuse in.")]
    public Renderer[] lamps = new Renderer[0];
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
    [Tooltip("Where your fuses may lie, in spotsSpace: each of yours at one of these, picked at random.")]
    public Vector3[] spots = new Vector3[0];
    [Tooltip("How near a holder (m) your fuse has to come, in your hand; and a hand to the button.")]
    public float reach = 0.2f;
    [Tooltip("How near a holder (m) your fuse has to come, in your hand; and a hand to the button.")]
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
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private const float Again = 0.6f;
    private const float MakeEvery = 1f;

    private readonly List<GillaFuse> yours = new List<GillaFuse>();
    private readonly Dictionary<GillaFuse, int> spotOf = new Dictionary<GillaFuse, int>();
    private MaterialPropertyBlock block;
    private readonly Dictionary<Renderer, Color> shownColour = new Dictionary<Renderer, Color>();
    private bool touching;
    private float nextTry;
    private float openSince = -1f;
    private float nextMake;
    private bool wasAllIn;

    public static GillaFuseBox Instance { get; private set; }

    public IReadOnlyList<GillaFuse> Yours
    {
        get { return yours; }
    }

    private void Awake()
    {
        Instance = this;
        block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        GillaCaveFuses.Changed += Refresh;
    }

    private void OnDisable()
    {
        GillaCaveFuses.Changed -= Refresh;
    }

    private void OnDestroy()
    {
        ThrowAway();
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        wasAllIn = GillaCaveFuses.AllIn;
        Refresh();
    }

    private void Update()
    {
        GillaCaveFuses.Tick();
        Hunt();
        TakeFuses();
        Player gt = Player.Instance;
        bool hand = gt != null && press != null && HandAt(gt, press.position, handReach);
        if (hand && !touching && nextTry <= Time.time && door != null)
        {
            nextTry = Time.time + Again;
            if (GillaCaveFuses.AllIn && !door.IsOpen && !door.Busy)
            {
                door.Press();
                GillaQuests.Report(GillaQuests.Stat.Doors, 1);
                Beep(acceptSound, 0.5f);
            }
            else
            {
                Beep(denySound, 0.3f);
            }
        }
        touching = hand;
        ShutInTime();
        bool allIn = GillaCaveFuses.AllIn;
        if (allIn != wasAllIn)
        {
            wasAllIn = allIn;
            if (allIn && powerSound != null) Beep(powerSound, 0.4f);
        }
        Refresh();
    }

    private static Hunt_ Hunting()
    {
        if (GillaCaveFuses.AllIn) return Hunt_.None;
        GillaFuseBox box = Instance;
        if (box == null) return Hunt_.None;
        int missing = GillaCaveFuses.Sockets - GillaCaveFuses.Done;
        if (box.yours.Count >= missing) return Hunt_.Hold;
        return Hunt_.Make;
    }

    // Your fuses: made while some holder's still empty (each at a spot of its own), gone once they're in.
    private void Hunt()
    {
        yours.RemoveAll(f => f == null || f.Item == null || f.Item.Gone);
        List<GillaFuse> dead = null;
        foreach (KeyValuePair<GillaFuse, int> kv in spotOf)
        {
            if (kv.Key == null)
            {
                if (dead == null) dead = new List<GillaFuse>();
                dead.Add(kv.Key);
            }
        }
        if (dead != null)
        {
            foreach (GillaFuse f in dead) spotOf.Remove(f);
        }
        switch (Hunting())
        {
            case Hunt_.None:
                if (yours.Count > 0) ThrowAway();
                break;
            case Hunt_.Make:
                if (nextMake <= Time.time)
                {
                    nextMake = Time.time + MakeEvery;
                    MakeFuse();
                }
                break;
        }
    }

    private GillaFuse MakeFuse()
    {
        if (fusePrefab == null || spots == null || spots.Length == 0) return null;
        List<int> free = new List<int>();
        for (int i = 0; i < spots.Length; i++)
        {
            if (!spotOf.ContainsValue(i)) free.Add(i);
        }
        if (free.Count == 0)
        {
            for (int i = 0; i < spots.Length; i++) free.Add(i);
        }
        int s = free[Random.Range(0, free.Count)];
        Vector3 at = spotsSpace != null ? spotsSpace.TransformPoint(spots[s]) : spots[s];
        Quaternion turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject go = Instantiate(fusePrefab, at, turn);
        go.name = fusePrefab.name;
        GillaFuse fuse = go.GetComponent<GillaFuse>();
        if (fuse == null) fuse = go.AddComponent<GillaFuse>();
        yours.Add(fuse);
        spotOf[fuse] = s;
        return fuse;
    }

    private void ThrowAway()
    {
        for (int i = 0; i < yours.Count; i++)
        {
            GillaFuse f = yours[i];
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
        if (seats == null) return;
        for (int i = yours.Count - 1; i >= 0; i--)
        {
            GillaFuse f = yours[i];
            if (f == null || f.Item == null || f.Item.Hand < 0) continue;
            Vector3 p = f.transform.position;
            int best = -1;
            float bestSq = reach * reach;
            for (int s = 0; s < seats.Length && s < GillaCaveFuses.Sockets; s++)
            {
                if (seats[s] == null || GillaCaveFuses.In(s)) continue;
                float d = (seats[s].position - p).sqrMagnitude;
                if (d <= bestSq)
                {
                    bestSq = d;
                    best = s;
                }
            }
            if (best < 0) continue;
            GillaHands.Drop(f.Item);
            yours.RemoveAt(i);
            spotOf.Remove(f);
            Destroy(f.gameObject);
            GillaCaveFuses.Put(best);
            if (seatSound != null) Sfx.Play(new AudioClip[] { seatSound }, seats[best].position, 0.8f, 0.97f, 1.03f);
            Buzz(0.5f, 0.06f);
        }
    }

    // Open long enough and no one's in the doorway: it shuts (from each player a moment apart, as the
    // keycard reader does).
    private void ShutInTime()
    {
        if (door == null) return;
        if (door.IsOpen && !door.IsMoving)
        {
            if (openSince < 0f) openSince = Time.time;
            float extra = 0f;
            NetworkApe local = NetworkApe.Local;
            if (local != null && local.Object != null)
            {
                extra = (local.Object.InputAuthority.PlayerId % 4) * 0.4f;
            }
            if (extra + stayOpen < Time.time - openSince && !door.Busy && !SomeoneInDoorway())
            {
                door.Press();
                openSince = Time.time;
            }
        }
        else
        {
            openSince = -1f;
        }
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
        Camera cam = Camera.main;
        return cam != null && In(cam.transform.position, foot, side);
    }

    private bool In(Vector3 p, Vector3 foot, Vector3 side)
    {
        Vector3 d = p - foot;
        return Mathf.Abs(Vector3.Dot(d, door.Through)) < door.Thickness * 0.5f + 0.7f
            && Mathf.Abs(Vector3.Dot(d, side)) < door.Width * 0.5f + 0.3f
            && Mathf.Abs(d.y) < 3f;
    }

    private static bool HandAt(Player gt, Vector3 p, float within)
    {
        float w2 = within * within;
        if (gt.leftHandFollower != null && (gt.leftHandFollower.position - p).sqrMagnitude < w2) return true;
        return gt.rightHandFollower != null && (gt.rightHandFollower.position - p).sqrMagnitude < w2;
    }

    private void Beep(AudioClip clip, float buzz)
    {
        if (clip != null)
        {
            Vector3 at = press != null ? press.position : transform.position;
            Sfx.Play(new AudioClip[] { clip }, at, 0.8f, 1f, 1f);
        }
        Buzz(buzz, 0.06f);
    }

    private static void Buzz(float strength, float seconds)
    {
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (right.isValid) right.SendHapticImpulse(0, strength, seconds);
        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (left.isValid) left.SendHapticImpulse(0, strength, seconds);
    }

    private void Refresh()
    {
        bool allIn = GillaCaveFuses.AllIn;
        if (seated != null)
        {
            for (int i = 0; i < seated.Length; i++)
            {
                if (seated[i] != null && seated[i].activeSelf != GillaCaveFuses.In(i)) seated[i].SetActive(GillaCaveFuses.In(i));
            }
        }
        if (lamps != null)
        {
            for (int i = 0; i < lamps.Length; i++) Show(lamps[i], GillaCaveFuses.In(i));
        }
        Show(powerLamp, allIn);
        Show(buttonCap, allIn && door != null && !door.IsOpen && !door.Busy);
    }

    private void Show(Renderer r, bool on)
    {
        if (r == null) return;
        Color c = on ? onColour : offColour;
        Color was;
        if (shownColour.TryGetValue(r, out was) && was == c) return;
        shownColour[r] = c;
        if (block == null) block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(ColorId, c);
        r.SetPropertyBlock(block);
    }
}
