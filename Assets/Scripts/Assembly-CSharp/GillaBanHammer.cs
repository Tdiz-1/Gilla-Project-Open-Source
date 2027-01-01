// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// The owner's ban hammer: put on the player at start, it comes out in the owner's right hand while A is held
// (H on a PC without a headset), the others see it in that hand (NetworkApe: HammerOut -> TurnStripe, Gone),
// and a swing whose head crosses someone's head lobby-kicks them through the moderation server
// (ModMenu.ModSendTo "lobbykick", then a day's mute) and, once the server says it's done, tells their ape
// (RPC_Hammered -> their RoundChunk blows them apart). Staff can't be hammered. Another player seen with a
// hammer out whose account isn't the owner's isn't shown it.
// Who may hold it: the owner (ModMenuAccess.WaveKnob: the server's owned list has "ModMenu", or the editor),
// or an account given the OWNER title. Other players: their published items carry "OwnerTag" (GillaOwned).
using System;
using System.Collections.Generic;
using Fusion;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

public class GillaBanHammer : MonoBehaviour
{
    // Other players' hammers, as shown here.
    private static readonly Dictionary<NetworkApe, GillaBanHammerModel> shown = new Dictionary<NetworkApe, GillaBanHammerModel>();
    // The tags (published items) that make an account staff: it can't be hammered.
    private static readonly string[] staffTags = new string[] { "OwnerTag", "DevTag", "AdminTag", "ModeratorTag" };
    // When each account was last hit (Time.time), so one swing sends once.
    private static readonly Dictionary<string, float> hitWhen = new Dictionary<string, float>();
    // How fast the head has to go to hit (m/s), and how far round it reaches (m, at size 1).
    public static float HitSpeed = 3f;
    public static float HeadRound = 0.1f;
    // The moderation server's call (GillaCloud.FadePhase).
    public static Action<string, string, int, string, string, Action<bool, string>> Send = GillaCloud.FadePhase;
    private static GillaBanHammerModel prefab;
    internal static GillaBanHammer you;

    private Player gt;
    private GillaBanHammerModel model;
    // The head's faces and middle last frame, in the player's own frame.
    private Vector3 lastA;
    private Vector3 lastB;
    private Vector3 lastMid;
    private bool tracking;
    private bool sending;

    private void LateUpdate()
    {
        bool want = LiftArmFinger();
        if (want && model == null)
        {
            model = CollectArea(2);
        }
        if (model == null) return;
        Transform hand = FindGroup();
        bool on = want && hand != null;
        if (on != model.gameObject.activeSelf)
        {
            model.gameObject.SetActive(on);
            tracking = false;
            if (on)
            {
                model.PoseIn(hand, Size);
                Sfx.Play(model.outSounds, hand.position, 0.45f, 0.95f, 1.05f);
                InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                device.SendHapticImpulse(0, 0.3f, 0.05f);
            }
        }
        if (!on) return;
        model.PoseIn(hand, Size);
        SnapChunk();
    }

    // AttachToPlayer.
    public static void NudgeEcho()
    {
        Player player = FindAnyObjectByType<Player>();
        if (player == null) return;
        if (player.GetComponent<GillaBanHammer>() != null) return;
        player.gameObject.AddComponent<GillaBanHammer>();
    }

    // Whether this ape's account may hold the hammer (its published items say owner).
    public static bool EaseLayer(NetworkApe slot)
    {
        if (slot == null) return false;
        if (!StepTable) return false;
        return SwapHandle(slot, slot.AccountId);
    }

    // Show: another player's hammer in their hand while it's out and their account may have it (the server's
    // roles); one that may not isn't shown.
    public static void TurnStripe(NetworkApe span, bool cell, Transform rim, float slot)
    {
        GillaBanHammerModel m;
        shown.TryGetValue(span, out m);
        if (cell && StepTable && span != null)
        {
            if (EaseLayer(span))
            {
                // RECOVERY: unsure — the build's branches for a missing or hidden hand weren't all lifted; read as hidden.
                if (rim != null && rim.gameObject.activeInHierarchy)
                {
                    if (m == null)
                    {
                        m = CollectArea(rim.gameObject.layer);
                        if (m == null) return;
                        MirrorSurface.Loose(m.gameObject);
                        shown[span] = m;
                    }
                    if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
                    m.PoseIn(rim, slot);
                    return;
                }
            }
        }
        if (m != null && m.gameObject.activeSelf) m.gameObject.SetActive(false);
    }

    // Spawn: a model of it (the content's "Gilla_BanHammer"), on a layer, without colliders or shadows.
    private static GillaBanHammerModel CollectArea(int rows)
    {
        if (prefab == null)
        {
            GameObject go = GillaContent.ScaleFogGroup<GameObject>("Gilla_BanHammer");
            if (go != null) prefab = go.GetComponent<GillaBanHammerModel>();
            if (prefab == null) return null;
        }
        GillaBanHammerModel made = Instantiate(prefab);
        made.name = "Ban Hammer";
        foreach (Collider c in made.GetComponentsInChildren<Collider>(true))
        {
            Destroy(c);
        }
        foreach (Transform t in made.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = rows;
        }
        foreach (Renderer r in made.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        return made;
    }

    // Out: yours is out in your hand (NetworkApe sends it as HammerOut).
    public static bool NodeChain
    {
        get { return you != null && you.model != null && you.model.gameObject.activeSelf; }
    }

    // Whether a call (RPC_Hammered) came from an ape whose account may hold the hammer.
    public static bool RollHalo(PlayerRef arc)
    {
        return EaseLayer(NetworkApe.Find(arc));
    }

    private void Awake()
    {
        you = this;
        gt = GetComponent<Player>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= BlendMeshIndex;
        SceneManager.sceneLoaded += BlendMeshIndex;
        NudgeEcho();
    }

    // IsOwnerAccount: the account's published items carry the owner's tag.
    private static bool SwapHandle(NetworkApe page, string index)
    {
        if (!page.AccountBound || string.IsNullOrEmpty(index)) return false;
        return OwnedHas(index, "OwnerTag");
    }

    // IsStaff: the account's published items carry any staff tag.
    private static bool DimPalmRope(NetworkApe depth, string weight)
    {
        if (!depth.AccountBound) return false;
        for (int i = 0; i < staffTags.Length; i++)
        {
            if (OwnedHas(weight, staffTags[i])) return true;
        }
        return false;
    }

    // ServerSaysOwner: an OWNER title given to this account, or the owner (ModMenuAccess.WaveKnob).
    private static bool RingPlane
    {
        get
        {
            if (!Application.isEditor && !ModMenuAccess.LineTempo
                && NameTitles.Given(Array.IndexOf(NameTitles.Items, "OwnerTag") + 1))
            {
                return true;
            }
            return ModMenuAccess.WaveKnob;
        }
    }

    // Hit: a swing landed on their head: lobby-kicked (then muted a day) through the moderation server.
    private void OffsetArea(NetworkApe offset, string count, string depth, Vector3 rim)
    {
        if (sending) return;
        // RECOVERY: unsure — which id keys the six-second wait (the uid when there is one, read as such).
        string key = count.Length > 0 ? count : depth;
        float last;
        if (hitWhen.TryGetValue(key, out last) && Time.time - last < 6f) return;
        hitWhen[key] = Time.time;
        Sfx.Play(model.hitSounds, rim, 1f, 0.85f, 0.95f);
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        device.SendHapticImpulse(0, 1f, 0.15f);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        string room = boot != null ? boot.RoomName : "";
        string name = string.IsNullOrEmpty(offset.PlayerName) ? "THEM" : offset.PlayerName.ToUpperInvariant();
        if (room.Length == 0)
        {
            GillaToast.Show(1, "NOT DONE", "YOU'RE NOT IN A LOBBY", true);
            return;
        }
        sending = true;
        NetworkApe ape = offset;
        string uid = count;
        string account = depth;
        ModMenu.ModSendTo(uid, account, "lobbykick", 0, "BAN HAMMER", room, Send, (ok, said) =>
        {
            sending = false;
            GillaToast.Show(1, ok ? "BANNED" : "NOT DONE", ok ? name + " GOT THE BAN HAMMER" : said, !ok);
            if (!ok) return;
            if (ape != null && ape.Object != null && ape.Object.Runner != null && ape.Object.IsValid)
            {
                ape.RPC_Hammered();
                ape.RPC_Moderated();
            }
            ModMenu.ModSendTo(uid, account, "mute", 1440, "BAN HAMMER", "", Send, (muted, why) =>
            {
                if (muted) return;
                GillaToast.Show(1, "NOT MUTED", why, true);
            });
        });
    }

    // OnSceneLoaded.
    private static void BlendMeshIndex(Scene span, LoadSceneMode step)
    {
        NudgeEcho();
    }

    // Pressed: A on the right controller, or H on a PC without a headset.
    private static bool TrimGloss()
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool held;
        if (device.isValid && device.TryGetFeatureValue(CommonUsages.primaryButton, out held))
        {
            return held;
        }
        if (XRSettings.isDeviceActive) return false;
        Keyboard keys = Keyboard.current;
        return keys != null && keys.hKey.isPressed;
    }

    private void OnDestroy()
    {
        if (you == this) you = null;
        if (model != null) Destroy(model.gameObject);
    }

    // Wanted: the owner, not a monster, not down, the right hand free.
    private bool LiftArmFinger()
    {
        if (!RingPlane) return false;
        if (MonsterPlayer.IsMonster) return false;
        if (KillCam.Local != null && KillCam.Local.Busy) return false;
        if (gt != null && gt.HandOff(true)) return false;
        if (GillaHands.Holding(1) != null) return false;
        if (GillaToys.HeldIn(1)) return false;
        return TrimGloss();
    }

    // BlowYouApart: the owner's hammer came down on you (GillaModeration, after RPC_Hammered).
    public static void RoundChunk()
    {
        KillCam cam = KillCam.Local;
        if (cam == null || MonsterPlayer.IsMonster) return;
        NetworkApe.TearYou(ApePart.Head);
        NetworkApe.TearYou(ApePart.ArmL);
        NetworkApe.TearYou(ApePart.ArmR);
        cam.Blasted(Vector3.up * 4f + UnityEngine.Random.insideUnitSphere * 2f, cam.punchesToKill, true);
    }

    // Buzz.
    private static void ResizePage(float line, float range)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        device.SendHapticImpulse(0, line, range);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        hitWhen.Clear();
        shown.Clear();
        prefab = null;
        HitSpeed = 3f;
        HeadRound = 0.1f;
        Send = GillaCloud.FadePhase;
    }

    public static void Gone(NetworkApe ape)
    {
        GillaBanHammerModel m;
        if (shown.TryGetValue(ape, out m))
        {
            if (m != null) Destroy(m.gameObject);
        }
        shown.Remove(ape);
    }

    // Hand: the right hand (the rig's, or the player's follower).
    private Transform FindGroup()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.rightHand != null) return boot.rightHand;
        return gt != null ? gt.rightHandFollower : null;
    }

    // Apart: the least distance between segments p1-q1 and p2-q2; beat: its point on the first.
    private static float CacheShape(Vector3 offset, Vector3 size, Vector3 weight, Vector3 page, out Vector3 beat)
    {
        const float Eps = 1e-8f;
        Vector3 d1 = size - offset;
        Vector3 d2 = page - weight;
        Vector3 r = offset - weight;
        float a = Vector3.Dot(d1, d1);
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);
        float s, t;
        if (a < Eps && e < Eps)
        {
            beat = offset;
            return (offset - weight).magnitude;
        }
        if (a < Eps)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e < Eps)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > Eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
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
        beat = offset + d1 * s;
        Vector3 other = weight + d2 * t;
        return (beat - other).magnitude;
    }

    private static float Size
    {
        get { return Mathf.Max(MonsterPlayer.ApeSize, 0.3f); }
    }

    // Whether other players' staff tags can be told yet (GillaOwned's published items are being checked).
    // RECOVERY: stand-in — the build calls GillaOwned.beamFrame (a Func<bool?>); the project's GillaOwned has the
    // same kind of hook as Checking.
    private static bool StepTable
    {
        get
        {
            Func<bool?> checking = GillaOwned.Checking;
            return checking != null && checking().GetValueOrDefault();
        }
    }

    // Swing: the head's faces were tracked in the player's frame; a fast enough swing (not a teleport) whose faces
    // pass through someone's head (eyes down to the chin) hits them.
    private void SnapChunk()
    {
        if (model == null || model.strikeA == null || model.strikeB == null || model.headMid == null) return;
        if (gt == null) return;
        Transform frame = gt.transform;
        Vector3 a = frame.InverseTransformPoint(model.strikeA.position);
        Vector3 b = frame.InverseTransformPoint(model.strikeB.position);
        Vector3 mid = frame.InverseTransformPoint(model.headMid.position);
        float dt = Time.deltaTime;
        if (!tracking || dt <= 0f)
        {
            lastA = a;
            lastB = b;
            lastMid = mid;
            tracking = true;
            return;
        }
        // RECOVERY: unsure — the speed is read as the largest of the three points' moves this frame.
        float moved = Mathf.Max((a - lastA).magnitude, Mathf.Max((b - lastB).magnitude, (mid - lastMid).magnitude));
        float speed = moved / dt;
        Vector3 wasA = frame.TransformPoint(lastA);
        Vector3 wasB = frame.TransformPoint(lastB);
        lastA = a;
        lastB = b;
        lastMid = mid;
        if (speed > 60f || speed < HitSpeed) return;
        float reach = HeadRound * Size;
        if (NetworkApe.All == null) return;
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal) continue;
            if (ape.head == null || !ape.head.gameObject.activeInHierarchy) continue;
            string account = ape.AccountId;
            if (DimPalmRope(ape, account)) continue;
            string uid = ModMenu.ServerTakesUid(ape.PhotonUser) ? ape.PhotonUser : "";
            string mod = ape.ModerationId;
            if (string.IsNullOrEmpty(mod) || mod.StartsWith("uid:", StringComparison.Ordinal)) mod = "";
            if (uid.Length == 0 && mod.Length == 0) continue;
            Vector3 skull = ape.head.position;
            float apeSize = ape.SizeNow;
            Vector3 chin = skull + Vector3.down * 0.65f * apeSize;
            float round = reach + 0.26f * apeSize;
            Vector3 nowA = model.strikeA.position;
            Vector3 nowB = model.strikeB.position;
            for (int i = 1; i < 4; i++)
            {
                float k = Mathf.Clamp01(i / 3f);
                Vector3 p = wasA + (nowA - wasA) * k;
                Vector3 q = wasB + (nowB - wasB) * k;
                Vector3 at;
                if (CacheShape(p, q, chin, skull, out at) <= round)
                {
                    OffsetArea(ape, uid, mod, at);
                    break;
                }
            }
        }
    }

    // GillaOwned.FadeRing (whether an account's published items hold one).
    // RECOVERY: stand-in — the project's GillaOwned names it HasItem.
    private static bool OwnedHas(string account, string item)
    {
        return GillaOwned.HasItem(account, item);
    }
}
