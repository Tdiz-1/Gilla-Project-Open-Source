// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The owner's ban hammer: put on the player at start (as GillaToys), it comes out in the owner's right
// hand while they hold B with the thumbstick pressed in, the others see it in their hand (NetworkApe:
// HammerOut -> Show, Gone), and a swing that lands on someone's head sends them to the moderation
// server (Send) and, once it answers, blows them apart (NetworkApe.RPC_Hammered -> FromOwner ->
// BlowYouApart). Staff can't be hammered.
//
// Restored project ("nothing should kick or ban a normal player"): only an account the server granted
// the owner's menu (ModMenuAccess.Granted) ever gets it out, nobody's known to be the owner from the
// network (OwnerAccounts is empty: no server data), Send is unset (nothing is ever sent anywhere), and
// its model came with content this project doesn't have (Spawn finds none). So none of it happens
// here: no hammer is shown, nothing is hit, nobody is banned.
using System;
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

[DefaultExecutionOrder(170)]
public class GillaBanHammer : MonoBehaviour
{
    // How fast its head has to be going to hit (m/s), and its head's reach round its middle (m, at size 1).
    private const float HitSpeed = 3.5f;
    private const float HeadRound = 0.12f;
    // An ape's head round its eyes (m, at size 1).
    private const float SkullRound = 0.13f;
    private const float HitAgain = 1.5f;

    // The moderation server's ban call: (account, why, answer(done, what it said)). Unset in this
    // project: nothing is ever sent.
    public static Action<string, string, Action<bool, string>> Send;
    // The owner's accounts, as the server tells them (none in this project).
    public static readonly HashSet<string> OwnerAccounts = new HashSet<string>();
    // Name tags staff wear: they can't be hammered.
    private static readonly string[] StaffTags = new string[] { "[MOD]", "[ADMIN]", "[STAFF]", "[OWNER]", "[DEV]" };

    private static GillaBanHammer you;
    private static GillaBanHammerModel prefab;
    private static bool lookedForPrefab;
    private static readonly Dictionary<NetworkApe, float> hitAt = new Dictionary<NetworkApe, float>();
    private static readonly Dictionary<NetworkApe, GillaBanHammerModel> shown = new Dictionary<NetworkApe, GillaBanHammerModel>();
    private static readonly HashSet<string> reported = new HashSet<string>();
    private static MethodInfo hammered;
    private static bool lookedForHammered;

    private Player gt;
    private GillaBanHammerModel model;
    private Vector3 lastA;
    private Vector3 lastB;
    private Vector3 lastMid;
    private bool tracking;
    private bool sending;

    // Yours is out in your hand (NetworkApe sends it as HammerOut).
    public static bool Out
    {
        get { return you != null && you.model != null && you.model.gameObject.activeSelf; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToPlayer();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToPlayer();
    }

    public static void AttachToPlayer()
    {
        Player player = FindAnyObjectByType<Player>();
        if (player == null) return;
        if (player.GetComponent<GillaBanHammer>() != null) return;
        player.gameObject.AddComponent<GillaBanHammer>();
    }

    private void Awake()
    {
        you = this;
        gt = GetComponent<Player>();
    }

    private void OnDestroy()
    {
        if (model != null) Destroy(model.gameObject);
        if (you == this) you = null;
    }

    private void LateUpdate()
    {
        bool want = Wanted();
        if (want && model == null)
        {
            model = Spawn(BodyLayer());
            if (model == null) return;
            model.gameObject.SetActive(false);
        }
        if (model == null) return;
        if (want != model.gameObject.activeSelf)
        {
            model.gameObject.SetActive(want);
            tracking = false;
            if (want)
            {
                Sfx.Play(model.outSounds, model.transform.position, 0.8f, 0.95f, 1.05f);
                Buzz(0.4f, 0.08f);
            }
        }
        if (!want) return;
        Transform hand = Hand();
        if (hand == null) return;
        model.PoseIn(hand, Size);
        Swing();
    }

    private static float Size
    {
        get { return Mathf.Max(MonsterPlayer.ApeSize, 0.01f); }
    }

    private bool Wanted()
    {
        if (!ServerSaysOwner) return false;
        if (MonsterPlayer.IsMonster) return false;
        if (KillCam.Local != null && KillCam.Local.Busy) return false;
        return Pressed();
    }

    // B held with the right thumbstick pressed in.
    private static bool Pressed()
    {
        if (!XRSettings.isDeviceActive) return false;
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!device.isValid) return false;
        bool b, stick;
        if (!device.TryGetFeatureValue(CommonUsages.secondaryButton, out b) || !b) return false;
        return device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out stick) && stick;
    }

    private Transform Hand()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.rightHand != null) return boot.rightHand;
        return gt != null ? gt.rightHandFollower : null;
    }

    // Your first-person body's layer (what you see of yourself).
    private static int BodyLayer()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.tearing != null && boot.tearing.copies != null)
        {
            foreach (Dismemberment d in boot.tearing.copies)
            {
                if (d == null || d.parts == null) continue;
                if (Array.Exists(d.parts, p => p.id == 0 && p.renderer != null)) continue;
                return d.gameObject.layer;
            }
        }
        return 0;
    }

    // A model of it (the content's prefab; none in this project).
    private static GillaBanHammerModel Spawn(int layer)
    {
        if (!lookedForPrefab)
        {
            lookedForPrefab = true;
            prefab = Resources.Load<GillaBanHammerModel>("GillaBanHammer");
        }
        if (prefab == null) return null;
        GillaBanHammerModel made = Instantiate(prefab);
        made.name = prefab.name;
        foreach (Transform t in made.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }
        foreach (Collider c in made.GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
        }
        return made;
    }

    private void Swing()
    {
        if (model.strikeA == null || model.strikeB == null) return;
        Vector3 a = model.strikeA.position;
        Vector3 b = model.strikeB.position;
        Vector3 mid = model.headMid != null ? model.headMid.position : (a + b) * 0.5f;
        if (!tracking)
        {
            tracking = true;
            lastA = a;
            lastB = b;
            lastMid = mid;
            return;
        }
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float speed = (mid - lastMid).magnitude / dt;
        Vector3 fromMid = lastMid;
        lastA = a;
        lastB = b;
        lastMid = mid;
        if (speed < HitSpeed) return;
        float size = Size;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape == NetworkApe.Local || ape.head == null) continue;
            float last;
            if (hitAt.TryGetValue(ape, out last) && Time.time - last < HitAgain) continue;
            Vector3 skull = ape.head.position;
            Vector3 at;
            float apart = Apart(fromMid, mid, skull, skull, out at);
            if (apart > (HeadRound + SkullRound) * size) continue;
            Hit(ape, ape.AccountId, at);
        }
    }

    // Whether the server granted this account the owner's menu (ModMenuAccess.Granted).
    private static bool ServerSaysOwner
    {
        get { return ModMenuAccess.Granted; }
    }

    // Whether we know who the owner is (the server told us their accounts).
    private static bool CanTell
    {
        get { return OwnerAccounts.Count > 0; }
    }

    // Whether this ape may have the hammer out (its owner's the game's owner).
    public static bool MayHold(NetworkApe ape)
    {
        if (ape == null) return false;
        return IsOwnerAccount(ape, ape.AccountId);
    }

    // Whether a call (RPC_Hammered) came from the owner's ape, hammer in hand.
    public static bool FromOwner(PlayerRef source)
    {
        NetworkApe ape = NetworkApe.Find(source);
        if (ape == null || !MayHold(ape)) return false;
        GillaBanHammerModel m;
        return shown.TryGetValue(ape, out m) && m != null && m.gameObject.activeSelf;
    }

    private static bool IsOwnerAccount(NetworkApe ape, string id)
    {
        if (ape == null) return false;
        if (ape == NetworkApe.Local) return ServerSaysOwner;
        return CanTell && !string.IsNullOrEmpty(id) && OwnerAccounts.Contains(id);
    }

    // What a hit looks like on your own screen only (nothing is sent): a crack and their blood.
    private static void Fake(NetworkApe ape)
    {
        if (ape == null || ape.head == null) return;
        Vector3 at = ape.head.position;
        Material blood = ape.tearing != null ? ape.tearing.bloodMaterial : null;
        if (blood != null)
        {
            Blood.Burst(at, Vector3.up, blood, 1.2f);
        }
    }

    private static bool IsStaff(NetworkApe ape, string id)
    {
        if (IsOwnerAccount(ape, id)) return true;
        string name = ape != null ? ape.PlayerName : null;
        if (string.IsNullOrEmpty(name)) return false;
        for (int i = 0; i < StaffTags.Length; i++)
        {
            if (name.IndexOf(StaffTags[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    // The least distance between segments p1-q1 and p2-q2; at: its point on the first.
    private static float Apart(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 at)
    {
        Vector3 d1 = q1 - p1;
        Vector3 d2 = q2 - p2;
        Vector3 r = p1 - p2;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-8f && e <= 1e-8f)
        {
            at = p1;
            return (p1 - p2).magnitude;
        }
        if (a <= 1e-8f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-8f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }
        at = p1 + d1 * s;
        Vector3 other = p2 + d2 * t;
        return (at - other).magnitude;
    }

    private void Hit(NetworkApe ape, string id, Vector3 at)
    {
        hitAt[ape] = Time.time;
        if (IsStaff(ape, id))
        {
            Buzz(0.15f, 0.04f);
            return;
        }
        if (model != null)
        {
            Sfx.Play(model.hitSounds, at, 1f, 0.95f, 1.05f);
        }
        Buzz(0.9f, 0.12f);
        if (Send == null || string.IsNullOrEmpty(id))
        {
            // No moderation server: it only shows, here.
            Fake(ape);
            return;
        }
        if (sending || reported.Contains(id)) return;
        sending = true;
        string who = ape.PlayerName;
        Send(id, "BAN HAMMER", (done, said) =>
        {
            sending = false;
            if (!done)
            {
                Debug.Log("[GillaBanHammer] the server didn't ban " + who + ": " + said);
                return;
            }
            reported.Add(id);
            Debug.Log("[GillaBanHammer] " + who + " is banned");
            if (ape != null) Hammer(ape);
        });
    }

    // NetworkApe.RPC_Hammered on them (the shipped build's), looked up by name: that class is another part's.
    private static void Hammer(NetworkApe ape)
    {
        if (!lookedForHammered)
        {
            lookedForHammered = true;
            hammered = typeof(NetworkApe).GetMethod("RPC_Hammered", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }
        if (hammered == null || ape.Object == null || !ape.Object.IsValid) return;
        ParameterInfo[] ps = hammered.GetParameters();
        object[] args = new object[ps.Length];
        for (int i = 0; i < ps.Length; i++)
        {
            args[i] = ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
        }
        hammered.Invoke(ape, args);
    }

    private static void Buzz(float amp, float secs)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        device.SendHapticImpulse(0, amp, secs);
    }

    // Another player's hammer, in their hand while it's out (and they may have it out).
    public static void Show(NetworkApe ape, bool on, Transform hand, float size)
    {
        if (ape == null) return;
        on = on && hand != null && MayHold(ape);
        GillaBanHammerModel m;
        shown.TryGetValue(ape, out m);
        if (!on)
        {
            if (m != null && m.gameObject.activeSelf) m.gameObject.SetActive(false);
            return;
        }
        if (m == null)
        {
            m = Spawn(ape.gameObject.layer);
            if (m == null) return;
            shown[ape] = m;
        }
        if (!m.gameObject.activeSelf)
        {
            m.gameObject.SetActive(true);
            Sfx.Play(m.outSounds, hand.position, 0.8f, 0.95f, 1.05f);
        }
        m.PoseIn(hand, size);
    }

    public static void Gone(NetworkApe ape)
    {
        if (ape == null) return;
        GillaBanHammerModel m;
        if (shown.TryGetValue(ape, out m))
        {
            shown.Remove(ape);
            if (m != null) Destroy(m.gameObject);
        }
        hitAt.Remove(ape);
    }

    // The owner's hammer came down on you (NetworkApe.RPC_Hammered, once FromOwner says so).
    public static void BlowYouApart()
    {
        KillCam cam = KillCam.Local;
        if (cam == null || cam.head == null) return;
        Vector3 from = cam.head.position + UnityEngine.Random.insideUnitSphere * 0.2f;
        GillaBlast.CrushYou(from, Vector3.up * 6f + UnityEngine.Random.insideUnitSphere * 2f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        you = null;
        prefab = null;
        lookedForPrefab = false;
        hitAt.Clear();
        shown.Clear();
        reported.Clear();
        OwnerAccounts.Clear();
        Send = null;
    }
}
