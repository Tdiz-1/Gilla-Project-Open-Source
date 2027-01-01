// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and ARM64 of the shipped build).
// Your toy cosmetic (the Toy slot), on your own first-person body: it rides on your back (or your left
// forearm, for a toy kept on the arm), a hand takes it, letting go sends it home (or throws it, when its
// IToyMove says so), and a toy that lives in your hand (the monkey, the revolver, the apple, the candy
// cane) stays there. Posing it a frame at a time and your fingers round it are in GillaToys.Hands.cs.
// What the others see of it is NetState (NetworkApe -> CosmeticWearer.HoldToy).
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

    public static int Held
    {
        get { return you != null ? you.hand : -1; }
    }

    // Where it is (bits 0-1: 0 on you, 1 in your left hand, 2 in your right, 3 away or hidden), and above
    // that (<< 2) the hot dog's bites, or bit 2 for the revolver twirling on your finger.
    public static byte NetState
    {
        get
        {
            if (you == null || you.toy == null) return 0;
            int where;
            if (you.away || you.covered) where = 3;
            else if (you.hand == 0) where = 1;
            else where = you.hand == 1 ? 2 : 0;
            int more;
            if (you.dog != null)
            {
                more = you.dog.Bites << 2;
            }
            else if (you.toy.kind == ToyKind.Revolver)
            {
                more = you.toy.Twirling ? 4 : 0;
            }
            else
            {
                more = 0;
            }
            return (byte)(where | more);
        }
    }

    public static CosmeticToy Toy
    {
        get { return you != null ? you.toy : null; }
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
        if (player == null) return;
        if (player.GetComponent<GillaToys>() != null) return;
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
            you = null;
            Hands(-1, -1);
        }
    }

    private void LateUpdate()
    {
        twirlHand = -1;
        int fist = Pose();
        Hands(fist, twirlHand);
    }

    public static bool TryTake(int h, Vector3 at)
    {
        if (you != null && you.toy != null && you.toy.LivesInHand)
        {
            // one that lives in your hand only hops to the other hand
            you.HopTo(h, at);
            return false;
        }
        if (you == null || you.toy == null) return false;
        if (you.away || you.hand >= 0 || you.home < 0.5f) return false;
        if (you.toy.onArm && h == 0) return false;   // the hand whose arm it's on can't take it
        if (!you.toy.gameObject.activeSelf) return false;
        if (MonsterPlayer.IsMonster) return false;
        if (KillCam.Local != null && KillCam.Local.Busy) return false;
        if ((you.toy.GrabPoint - at).magnitude > you.toy.reach) return false;
        you.hand = h;
        you.toy.transform.SetParent(you.transform, true);
        InputDevice device = InputDevices.GetDeviceAtXRNode(NodeOf(h));
        device.SendHapticImpulse(0, 0.5f, 0.06f);
        IToyMove[] moves = you.toy.GetComponents<IToyMove>();
        for (int i = 0; i < moves.Length; i++)
        {
            if (moves[i] != null)
            {
                moves[i].Taken(h);
            }
        }
        return true;
    }

    private void HopTo(int h, Vector3 at)
    {
        if (hand == h) return;
        if ((toy.GrabPoint - at).magnitude > toy.reach) return;
        hand = h;
        hop = 0f;
        hopFrom = toy.transform.position;
        if (dog != null)
        {
            dog.Taken(h);
        }
        InputDevice device = InputDevices.GetDeviceAtXRNode(NodeOf(h));
        device.SendHapticImpulse(0, 0.5f, 0.06f);
    }

    public static bool HeldIn(int h)
    {
        if (you == null || you.toy == null) return false;
        if (you.hand != h) return false;
        return !you.toy.LivesInHand;
    }

    public static void Release(int h, Vector3 velocity)
    {
        if (you == null || you.toy == null) return;
        if (you.hand != h) return;
        you.hand = -1;
        bool eaten = you.dog != null && you.dog.Eaten;
        IToyMove[] moves = you.toy.GetComponents<IToyMove>();
        bool thrown = false;
        for (int i = 0; i < moves.Length; i++)
        {
            if (moves[i] != null)
            {
                thrown |= moves[i].LetGo(velocity);
            }
        }
        if (thrown)
        {
            you.away = true;
            you.toy.gameObject.SetActive(false);
            return;
        }
        // an eaten one pops back in whole; anything else eases home
        you.GoHome(eaten);
    }

    public static void Back()
    {
        if (you == null || you.toy == null) return;
        if (!you.away) return;
        you.away = false;
        you.toy.gameObject.SetActive(true);
        you.GoHome(true);
    }

    private void GoHome(bool popIn)
    {
        Transform t = toy.transform;
        Transform to = Home;
        if (to == null)
        {
            t.SetParent(transform, true);
            return;
        }
        t.SetParent(to, true);
        if (popIn)
        {
            t.localPosition = Vector3.zero;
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
        toy = null;
        dog = null;
        away = false;
        hand = -1;
        CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
        if (entry == null || entry.prefab == null || entry.slot != CosmeticSlot.Toy) return;
        FindBody();
        if (body == null || spine == null) return;

        GameObject go = Instantiate<GameObject>(entry.prefab);
        go.name = entry.prefab.name + " (yours)";
        toy = go.GetComponent<CosmeticToy>();
        if (toy == null)
        {
            Destroy(go);
            return;
        }
        Transform to = Home;
        if (to == null)
        {
            Destroy(go);
            toy = null;
            return;
        }
        dog = go.GetComponent<GillaHotDog>();
        go.transform.SetParent(to, false);
        go.transform.localPosition = Vector3.zero;
        rest = CosmeticWearer.OnBone(body, to);
        go.transform.localRotation = rest;
        go.transform.localScale = Vector3.one;
        Transform[] all = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null)
            {
                all[i].gameObject.layer = layer;
            }
        }
        IToyMove[] moves = go.GetComponents<IToyMove>();
        for (int i = 0; i < moves.Length; i++)
        {
            if (moves[i] != null)
            {
                moves[i].Live();
            }
        }
        hop = 1f;
        home = 1f;
        pop = 1f;
        if (!toy.LivesInHand) return;
        // one that lives in your hand starts in your left
        hand = 0;
        go.transform.SetParent(transform, true);
        if (dog != null)
        {
            dog.Taken(0);
        }
    }

    // Your first-person body (the copy with no head shown) and its spine and left forearm bones.
    private void FindBody()
    {
        if (body != null) return;
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb == null || nb.tearing == null) return;
        Dismemberment[] copies = nb.tearing.copies;
        if (copies == null) return;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment d = copies[i];
            if (d == null || d.parts == null) continue;
            if (Array.Exists(d.parts, p => p.id == ApePart.Head && p.renderer != null)) continue;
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

    private Transform HandPose(int h)
    {
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb != null)
        {
            return h == 0 ? nb.leftHand : nb.rightHand;
        }
        if (gt == null)
        {
            return null;
        }
        return h == 0 ? gt.leftHandFollower : gt.rightHandFollower;
    }
}
