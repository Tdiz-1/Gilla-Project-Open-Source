// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Your toy cosmetic (the Toy slot), on your own first-person body: it rides on your back (or your
// forearm while your back's taken: GillaToys.Hands.cs), a hand takes it, letting go sends it home (or
// throws it, when its IToyMove says so), and the monkey lives in your hand. What the others see of it
// is NetState (NetworkApe.ToyHeld -> CosmeticWearer.HoldToy).
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using GorillaLocomotion;

[DefaultExecutionOrder(160)]
public partial class GillaToys : MonoBehaviour
{
    private static GillaToys you;
    private Player gt;
    private byte shown;
    private CosmeticToy toy;
    private GillaHotDog dog;
    private Transform spine;
    private Transform forearm;
    private Quaternion rest;
    private Vector3 restPos;   // where it rests at home (CosmeticToy.RestPose on the spine; zero on the forearm)
    private int hand = -1;
    private int layer;
    private bool away;
    private bool covered;
    private float home = 1f;
    private float pop = 1f;
    private float hop = 1f;
    private Vector3 fromPos;
    private Vector3 hopFrom;
    private Quaternion fromRot;
    private SkinnedMeshRenderer body;
    private float awayAt;
    // An eaten hot dog's back on you this long after it went (s).
    private const float FreshDogAfter = 1.5f;
    private const float LostAfter = 30f;

    public static int Held
    {
        get
        {
            if (you != null)
            {
                return you.hand;
            }
            return -1;
        }
    }

    // Where it is (bits 0-1: 0 on you, 1 in your left hand, 2 in your right, 3 away), bit 2: twirling on
    // your finger, bits 3-5: the hot dog's bites. With neither a twirler nor a hot dog it's 0-3 as ever.
    public static byte NetState
    {
        get
        {
            if (you == null) return 0;
            if (you.toy == null) return 0;
            int state;
            if (you.away) state = 3;
            else if (you.hand == 0) state = 1;
            else state = you.hand == 1 ? 2 : 0;
            if (state != 3 && you.hand >= 0 && you.toy.Twirling) state |= 4;
            if (you.dog != null) state |= Mathf.Clamp(you.dog.Bites, 0, 7) << 3;
            return (byte)state;
        }
    }

    public static CosmeticToy Toy
    {
        get
        {
            CosmeticToy result = null;
            if (you != null)
            {
                result = you.toy;
            }
            return result;
        }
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
        Player player = UnityEngine.Object.FindAnyObjectByType<Player>();
        if (!(player != null)) return;
        if (!(player.GetComponent<GillaToys>() == null)) return;
        player.gameObject.AddComponent<GillaToys>();
    }

    private void Awake()
    {
        you = this;
        gt = GetComponent<Player>();
    }

    private void OnDestroy()
    {
        if (you == this)
        {
            Hands(-1, -1);
            you = null;
        }
    }

    private void LateUpdate()
    {
        byte id;
        if (MonsterPlayer.IsMonster)
        {
            id = 0;
        }
        else
        {
            id = Cosmetics.In(CosmeticSlot.Toy);
        }
        if (shown != id)
        {
            Make(id);
        }
        if (toy == null)
        {
            Hands(-1, -1);
            return;
        }

        if (MonsterPlayer.IsMonster || (KillCam.Local != null && KillCam.Local.Busy))
        {
            if (hand >= 0 && !toy.LivesInHand)
            {
                Release(hand, Vector3.zero);
            }
        }

        if (away)
        {
            // An eaten hot dog: a fresh one's back on you a moment later.
            if (dog != null && dog.Eaten && awayAt + FreshDogAfter <= Time.time)
            {
                dog.Refill();
                Back();
            }
            // A thrown toy that never came back (its flight lost): it's back on you anyway.
            else if (awayAt + LostAfter <= Time.time)
            {
                Back();
            }
            Hands(-1, -1);
            return;
        }
        if (toy.LivesInHand && !KeepMonkey())
        {
            Hands(-1, -1);
            return;
        }
        if (!toy.LivesInHand && hand < 0)
        {
            KeepOnArm();
        }

        int twirl = Pose();
        int fist = -1;
        if (hand >= 0 && !toy.LivesInHand && twirl < 0)
        {
            fist = hand;
        }
        Hands(fist, twirl);
    }

    private bool KeepMonkey()
    {
        if (gt == null || hand < 0)
        {
            return true;
        }
        int h = hand;
        if (Gone(h))
        {
            if (!Gone(1 - h))
            {
                hand = 1 - h;
                hop = 1f;
            }
        }
        bool gone = Gone(hand);
        if (gone == toy.gameObject.activeSelf)
        {
            toy.gameObject.SetActive(!gone);
        }
        return !gone;
    }

    public static bool TryTake(int h, Vector3 at)
    {
        if (you != null && you.toy != null && you.toy.LivesInHand)
        {
            you.HopTo(h, at);
            return false;
        }
        if (you == null) return false;
        if (you.toy == null) return false;
        if (you.away || you.hand >= 0 || !(0.5f <= you.home)) return false;
        if (MonsterPlayer.IsMonster) return false;
        if (KillCam.Local != null && KillCam.Local.Busy) return false;
        if (!you.toy.gameObject.activeInHierarchy) return false;

        float dist = (you.toy.GrabPoint - at).magnitude;
        if (dist <= you.toy.reach)
        {
            you.hand = h;
            you.toy.transform.SetParent(you.transform, true);
            InputDevice device = InputDevices.GetDeviceAtXRNode(NodeOf(h));
            device.SendHapticImpulse(0, 0.5f, 0.06f);
            IToyMove[] moves = you.toy.GetComponents<IToyMove>();
            for (int i = 0; i < moves.Length; i++)
            {
                moves[i].Taken(h);
            }
            return true;
        }
        return false;
    }

    private void HopTo(int h, Vector3 at)
    {
        if (hand == h) return;
        Vector3 grab = toy.GrabPoint;
        if ((grab - at).magnitude <= toy.reach)
        {
            hand = h;
            hop = 0f;
            hopFrom = toy.transform.position;
            InputDevice device = InputDevices.GetDeviceAtXRNode(NodeOf(h));
            device.SendHapticImpulse(0, 0.5f, 0.06f);
        }
    }

    public static bool HeldIn(int h)
    {
        if (!(you != null)) return false;
        if (!(you.toy != null)) return false;
        if (you.hand != h) return false;
        return !you.toy.LivesInHand;
    }

    public static void Release(int h, Vector3 velocity)
    {
        if (you == null) return;
        if (you.toy == null) return;
        if (you.hand != h) return;
        you.hand = -1;
        you.toy.LetGoOfIt();
        IToyMove[] moves = you.toy.GetComponents<IToyMove>();
        bool thrown = false;
        for (int i = 0; i < moves.Length; i++)
        {
            thrown |= moves[i].LetGo(velocity);
        }
        if (!thrown)
        {
            you.GoHome(false);
            return;
        }
        you.away = true;
        you.awayAt = Time.time;
        you.toy.gameObject.SetActive(false);
    }

    public static void Back()
    {
        if (you == null) return;
        if (you.toy == null) return;
        if (!you.away) return;
        you.away = false;
        you.toy.gameObject.SetActive(true);
        you.GoHome(true);
    }

    private void GoHome(bool popIn)
    {
        Transform t = toy.transform;
        toy.LetGoOfIt();
        Transform to = Home;
        if (to == null)
        {
            t.SetParent(transform, true);
            return;
        }
        t.SetParent(to, true);
        rest = RestOn(body, to);
        restPos = Vector3.zero;
        if (to == spine)
        {
            CosmeticToy.RestPose(toy.gameObject, out restPos, out Quaternion turn);
            rest = rest * turn;
        }
        if (popIn)
        {
            t.localPosition = restPos;
            t.localRotation = rest;
            home = 1f;
            pop = 0f;
            t.localScale = Vector3.zero;
            return;
        }
        fromPos = t.localPosition;
        fromRot = t.localRotation;
        home = 0f;
    }

    private void Make(byte id)
    {
        shown = id;
        if (toy != null)
        {
            Destroy(toy.gameObject);
        }
        Hands(-1, -1);
        toy = null;
        dog = null;
        hand = -1;
        away = false;
        covered = false;
        CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
        if (entry == null) return;
        if (entry.prefab == null || entry.slot != CosmeticSlot.Toy) return;
        FindBody();
        if (body == null) return;
        if (spine == null) return;

        GameObject go = Instantiate<GameObject>(entry.prefab);
        go.name = entry.prefab.name + " (yours)";
        toy = go.GetComponent<CosmeticToy>();
        if (toy == null)
        {
            Destroy(go);
            return;
        }
        toy.onArm = false;
        dog = go.GetComponent<GillaHotDog>();
        go.transform.SetParent(spine, false);
        CosmeticToy.RestPose(go, out restPos, out Quaternion turn);
        go.transform.localPosition = restPos;
        rest = RestOn(body, spine) * turn;
        go.transform.localRotation = rest;
        go.transform.localScale = Vector3.one;
        Transform[] all = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            all[i].gameObject.layer = layer;
        }
        IToyMove[] moves = go.GetComponents<IToyMove>();
        for (int i = 0; i < moves.Length; i++)
        {
            moves[i].Live();
        }
        hop = 1f;
        home = 1f;
        pop = 1f;
        if (!toy.LivesInHand) return;
        hand = 0;
        go.transform.SetParent(transform, true);
    }

    private void FindBody()
    {
        if (body != null) return;
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb == null) return;
        if (nb.tearing == null) return;
        Dismemberment[] copies = nb.tearing.copies;
        if (copies == null) return;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment d = copies[i];
            if (d == null) continue;
            Dismemberment.Part[] parts = d.parts;
            if (parts == null) continue;
            if (Array.Exists(parts, p => p.id == 0 && p.renderer != null)) continue;
            SkinnedMeshRenderer[] skins = d.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int j = 0; j < skins.Length; j++)
            {
                SkinnedMeshRenderer skin = skins[j];
                Transform[] bones = skin.bones;
                Transform foundSpine = null;
                Transform foundForearm = null;
                for (int k = 0; k < bones.Length; k++)
                {
                    Transform bone = bones[k];
                    if (bone == null) continue;
                    if (bone.name == "spine") foundSpine = bone;
                    else if (bone.name == "lowerarm_L") foundForearm = bone;
                }
                if (foundSpine != null)
                {
                    body = skin;
                    spine = foundSpine;
                    forearm = foundForearm;
                    layer = skin.gameObject.layer;
                    return;
                }
            }
        }
    }

    // How a thing modelled in the body's frame sits on one of its bones (CosmeticWearer's OnBone).
    private static Quaternion RestOn(SkinnedMeshRenderer skin, Transform bone)
    {
        if (skin == null || bone == null) return Quaternion.identity;
        int index = Array.IndexOf(skin.bones, bone);
        if (index >= 0 && skin.sharedMesh != null && index < skin.sharedMesh.bindposes.Length)
        {
            Matrix4x4 m = skin.sharedMesh.bindposes[index].inverse;
            return Quaternion.Inverse(m.rotation) * Quaternion.Inverse(skin.transform.localRotation);
        }
        return Quaternion.identity;
    }

    private Transform HandPose(int h)
    {
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb != null)
        {
            return h == 0 ? nb.leftHand : nb.rightHand;
        }
        if (!(gt != null))
        {
            return null;
        }
        return h == 0 ? gt.leftHandFollower : gt.rightHandFollower;
    }

    private bool Gone(int h)
    {
        return h == 0 ? gt.leftHandDisabled : gt.rightHandDisabled;
    }
}
