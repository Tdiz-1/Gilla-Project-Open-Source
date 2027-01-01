// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: mugs of cocoa (and cookies) on the break room counter. Grip near one to take a copy
// (GillaHands asks TryTake); hold a mug to your mouth to sip, a cookie to bite it down. Let go and it floats
// back to the nearest mug / cookie spot, then goes. Others see it through NetworkApe.CocoaHeld:
// bit 0 / 1 = a mug in the left / right hand, bits 2-3 / 4-5 = a cookie there (1 + bites, up to 3).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;

public class GillaCocoa : MonoBehaviour
{
    public Transform[] mugs;
    public GameObject mugModel;
    public Mesh mugMesh;
    public AudioClip[] sips;
    public AudioClip[] takes;
    public float reach = 0.12f;
    public float sipEvery = 0.9f;
    public Transform[] cookies;
    public Mesh cookieMesh;
    public Mesh[] cookieBites;
    public AudioClip[] crunches;
    public float biteEvery = 0.6f;

    private static GillaCocoa kit;
    private readonly Transform[] held = new Transform[2];
    private readonly float[] sippedAt = new float[2];
    private readonly bool[] cookie = new bool[2];
    private readonly int[] bitten = new int[2];
    private readonly List<(Transform, Vector3, Quaternion, Vector3, Quaternion, float)> going = new List<(Transform, Vector3, Quaternion, Vector3, Quaternion, float)>();
    private readonly Dictionary<NetworkApe, Transform[]> shown = new Dictionary<NetworkApe, Transform[]>();
    private HandPoser[] posers = new HandPoser[0];

    public static byte NetState
    {
        get
        {
            if (kit == null) return 0;
            byte state = 0;
            for (int h = 0; h < 2; h++)
            {
                if (kit.held[h] == null) continue;
                if (kit.cookie[h]) state |= (byte)((Math.Min(kit.bitten[h], 2) + 1) << (h * 2 + 2));
                else state |= (byte)(1 << h);
            }
            return state;
        }
    }

    public static bool HeldIn(int h)
    {
        return kit != null && h >= 0 && h <= 1 && kit.held[h] != null;
    }

    public static bool TryTake(int h, Vector3 at)
    {
        if (kit == null || !kit.isActiveAndEnabled || MonsterPlayer.IsMonster || GillaPvpVote.InPvpRoom) return false;
        if (kit.held[h] != null) return false;

        Transform[] all = kit.mugs;
        if (all != null)
        {
            bool near = false;
            for (int i = 0; i < all.Length; i++)
            {
                Transform m = all[i];
                if (m == null || !m.gameObject.activeInHierarchy) continue;
                if (Vector3.Distance(m.position + m.up * 0.05f, at) < kit.reach) near = true;
            }
            if (near)
            {
                Transform mug = kit.Model("Cocoa_Held");
                if (mug == null) return false;
                kit.held[h] = mug;
                kit.cookie[h] = false;
                kit.sippedAt[h] = Time.time;
                kit.Cup(h, 0.45f);
                Sfx.Play(kit.takes, at, 0.4f, 0.95f, 1.08f);
                Buzz(h, 0.25f, 0.04f);
                return true;
            }
        }

        if (kit.NearestCookie(at, kit.reach) == null) return false;
        Transform bit = kit.Cookie("Cookie_Held", 0);
        if (bit == null) return false;
        kit.held[h] = bit;
        kit.cookie[h] = true;
        kit.bitten[h] = 0;
        kit.sippedAt[h] = Time.time;
        kit.Cup(h, 0.7f);
        Buzz(h, 0.2f, 0.03f);
        return true;
    }

    public static void Release(int h)
    {
        if (kit == null) return;
        Transform t = kit.held[h];
        if (t == null) return;
        kit.held[h] = null;
        kit.Cup(h, 0f);

        Transform back = kit.cookie[h] ? kit.NearestCookie(t.position, float.MaxValue) : null;
        if (!kit.cookie[h])
        {
            float best = float.MaxValue;
            Transform[] all = kit.mugs;
            for (int i = 0; i < all.Length; i++)
            {
                Transform m = all[i];
                if (m == null) continue;
                if ((m.position - t.position).sqrMagnitude < best)
                {
                    best = (m.position - t.position).sqrMagnitude;
                    back = m;
                }
            }
        }
        kit.cookie[h] = false;

        if (back == null)
        {
            Destroy(t.gameObject);
            return;
        }
        kit.going.Add((t, t.position, t.rotation, back.position, back.rotation, 0f));
    }

    public static void Show(NetworkApe ape, byte state, Transform left, Transform right)
    {
        if (kit == null) return;
        kit.shown.TryGetValue(ape, out Transform[] got);
        if (state != 0)
        {
            if (got == null)
            {
                got = new Transform[4];
                kit.shown[ape] = got;
            }
        }
        else if (got == null) return;

        for (int h = 0; h < 2; h++)
        {
            Transform hand = h == 0 ? left : right;
            bool mug = false;
            int stage = 0;
            if (hand != null && hand.gameObject.activeInHierarchy)
            {
                mug = ((state >> h) & 1) != 0;
                stage = (state >> (h * 2 + 2)) & 3;
            }
            HandPoser fingers = h == 0 ? ape.fingersL : ape.fingersR;
            if (mug)
            {
                Cup(fingers, 0.45f);
                if (got[h] == null) got[h] = kit.Model("Cocoa_Theirs");
                if (got[h] != null)
                {
                    if (!got[h].gameObject.activeSelf) got[h].gameObject.SetActive(true);
                    Pose(got[h], hand, h == 0);
                }
            }
            else
            {
                Cup(fingers, stage == 0 ? 0f : 0.7f);
                if (got[h] != null && got[h].gameObject.activeSelf) got[h].gameObject.SetActive(false);
            }

            Transform bit = got[h + 2];
            if (stage != 0)
            {
                if (bit == null)
                {
                    bit = kit.Cookie("Cookie_Theirs", stage - 1);
                    got[h + 2] = bit;
                }
                if (bit != null)
                {
                    if (!bit.gameObject.activeSelf) bit.gameObject.SetActive(true);
                    kit.Bite(bit, stage - 1);
                    PoseCookie(bit, hand, h == 0);
                }
            }
            else if (bit != null && bit.gameObject.activeSelf) bit.gameObject.SetActive(false);
        }
    }

    public static void Gone(NetworkApe ape)
    {
        if (kit == null) return;
        if (!kit.shown.TryGetValue(ape, out Transform[] got)) return;
        for (int i = 0; i < got.Length; i++)
            if (got[i] != null) Destroy(got[i].gameObject);
        Cup(ape.fingersL, 0f);
        Cup(ape.fingersR, 0f);
        kit.shown.Remove(ape);
    }

    private void OnEnable()
    {
        kit = this;
    }

    private void OnDisable()
    {
        if (kit == this) kit = null;
        for (int h = 0; h < 2; h++)
        {
            if (held[h] == null) continue;
            Destroy(held[h].gameObject);
            held[h] = null;
            cookie[h] = false;
            Cup(h, 0f);
        }
    }

    private void OnDestroy()
    {
        foreach (var g in going)
            if (g.Item1 != null) Destroy(g.Item1.gameObject);
        foreach (Transform[] got in shown.Values)
            for (int i = 0; i < got.Length; i++)
                if (got[i] != null) Destroy(got[i].gameObject);
    }

    private void LateUpdate()
    {
        bool cant = MonsterPlayer.IsMonster || GillaPvpVote.InPvpRoom || (KillCam.Local != null && KillCam.Local.Busy);
        Transform head = YourHead();
        for (int h = 0; h < 2; h++)
        {
            if (held[h] == null) continue;
            if (cant)
            {
                Release(h);
                continue;
            }
            Transform hand = Hand(h);
            if (hand == null) continue;
            if (cookie[h]) PoseCookie(held[h], hand, h == 0);
            else Pose(held[h], hand, h == 0);
            if (head == null) continue;
            if (Time.time - sippedAt[h] < (cookie[h] ? biteEvery : sipEvery)) continue;

            Vector3 mouth = head.position - head.up * 0.08f + head.forward * 0.07f;
            if (cookie[h])
            {
                if (Vector3.Distance(Middle(held[h]), mouth) < 0.1f) Eat(h, mouth);
                continue;
            }
            if (Vector3.Distance(held[h].position + held[h].up * 0.09f, mouth) < 0.11f)
            {
                sippedAt[h] = Time.time;
                Sfx.Play(sips, mouth, 0.45f, 0.94f, 1.06f);
                Buzz(h, 0.15f, 0.12f);
            }
        }

        for (int i = going.Count - 1; i >= 0; i--)
        {
            var g = going[i];
            float t = g.Item6 + Time.deltaTime / 0.3f;
            if (g.Item1 == null || t >= 1f)
            {
                if (g.Item1 != null) Destroy(g.Item1.gameObject);
                going.RemoveAt(i);
                continue;
            }
            float k = Mathf.SmoothStep(0f, 1f, t);
            g.Item1.position = Vector3.Lerp(g.Item2, g.Item4, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f);
            g.Item1.rotation = Quaternion.Slerp(g.Item3, g.Item5, k);
            going[i] = (g.Item1, g.Item2, g.Item3, g.Item4, g.Item5, t);
        }
    }

    private void Eat(int h, Vector3 mouth)
    {
        sippedAt[h] = Time.time;
        bitten[h]++;
        Sfx.Play(crunches, mouth, 0.5f, 0.94f, 1.08f);
        Buzz(h, 0.3f, 0.06f);
        int bites = cookieBites != null ? cookieBites.Length : 0;
        if (bitten[h] > bites)
        {
            Destroy(held[h].gameObject);
            held[h] = null;
            cookie[h] = false;
            Cup(h, 0f);
            return;
        }
        Bite(held[h], bitten[h]);
    }

    private void Bite(Transform c, int stage)
    {
        MeshFilter filter = c.GetComponent<MeshFilter>();
        Mesh mesh = Look(cookies, cookieMesh).Item1;
        if (stage >= 1) mesh = cookieBites[Math.Min(stage, cookieBites.Length) - 1];
        if (filter != null && mesh != null && filter.sharedMesh != mesh) filter.sharedMesh = mesh;
    }

    private Transform NearestCookie(Vector3 at, float within)
    {
        if (cookies == null) return null;
        Transform best = null;
        for (int i = 0; i < cookies.Length; i++)
        {
            Transform c = cookies[i];
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            float d = Vector3.Distance(Middle(c), at);
            if (d < within)
            {
                within = d;
                best = c;
            }
        }
        return best;
    }

    private static Vector3 Middle(Transform t)
    {
        Renderer r = t.GetComponent<Renderer>();
        return r != null ? r.bounds.center : t.position;
    }

    // The first usable shape among `from`: its mesh (or `own` if given), materials and world size.
    private static (Mesh, Material[], float) Look(Transform[] from, Mesh own)
    {
        for (int i = 0; i < from.Length; i++)
        {
            Transform t = from[i];
            if (t == null) continue;
            MeshFilter filter = t.GetComponentInChildren<MeshFilter>(true);
            MeshRenderer r = filter != null ? filter.GetComponent<MeshRenderer>() : null;
            if (filter == null || r == null) continue;
            Mesh mesh = own != null ? own : (r.isPartOfStaticBatch ? null : filter.sharedMesh);
            if (mesh != null) return (mesh, r.sharedMaterials, filter.transform.lossyScale.x);
        }
        return (null, null, 1f);
    }

    private Transform Build(string name, Mesh mesh, Material[] mats, float size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * (size / Mathf.Max(transform.lossyScale.x, 0.0001f));
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.lightProbeUsage = LightProbeUsage.BlendProbes;
        return go.transform;
    }

    private Transform Cookie(string name, int stage)
    {
        var (mesh, mats, size) = Look(cookies, cookieMesh);
        if (mesh == null) return null;
        Transform c = Build(name, mesh, mats, size);
        Bite(c, stage);
        return c;
    }

    private static void Pose(Transform mug, Transform hand, bool left)
    {
        Pose(mug, hand, left, ToyHold.Mug);
    }

    public static void Pose(Transform mug, Transform hand, bool left, ToyHold hold)
    {
        Quaternion turn = hold.Tilted(hand);
        Vector3 head = turn * CosmeticToy.HeadInHand;
        Vector3 fingers = turn * CosmeticToy.FingersInHand;
        Vector3 at = hold.At(hand, left);
        mug.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(head, fingers), head));
    }

    private static void PoseCookie(Transform c, Transform hand, bool left)
    {
        PoseCookie(c, hand, left, ToyHold.Cookie);
    }

    public static void PoseCookie(Transform c, Transform hand, bool left, ToyHold hold)
    {
        Quaternion turn = hold.Tilted(hand);
        Vector3 right = hand.right;
        float side = left ? 1f : -1f;
        Vector3 head = turn * CosmeticToy.HeadInHand;
        Vector3 fingers = turn * CosmeticToy.FingersInHand;
        Vector3 at = hold.At(hand, left);
        c.SetPositionAndRotation(at, Quaternion.LookRotation((right * side + fingers).normalized, head));
    }

    // Your own fingers round what you hold (finds your posers again if any went missing).
    private void Cup(int h, float curl)
    {
        if (curl > 0f && (posers.Length == 0 || Array.Exists(posers, p => p == null)))
            posers = Array.FindAll(Object.FindObjectsByType<HandPoser>(FindObjectsSortMode.None), p => !p.remote);
        XRNode node = h != 0 ? XRNode.RightHand : XRNode.LeftHand;
        foreach (HandPoser p in posers)
            if (p != null && p.node == node) Cup(p, curl);
    }

    private static void Cup(HandPoser fingers, float curl)
    {
        if (fingers == null) return;
        fingers.cupGrip = curl;
        if (curl > 0f) fingers.heldHold = curl == 0.7f ? ToyHold.Cookie : ToyHold.Mug;
        else if (fingers.heldHold == ToyHold.Mug || fingers.heldHold == ToyHold.Cookie) fingers.heldHold = null;
    }

    private Transform Model(string name)
    {
        var (mesh, mats, size) = Look(mugs, mugMesh);
        if (mesh != null) return Build(name, mesh, mats, size);
        if (mugModel == null) return null;
        GameObject go = Instantiate(mugModel, transform);
        go.name = name;
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
        }
        go.SetActive(true);
        return go.transform;
    }

    private static Transform Hand(int h)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return null;
        return h != 0 ? boot.rightHand : boot.leftHand;
    }

    private static Transform YourHead()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.head != null) return boot.head;
        return Camera.main != null ? Camera.main.transform : null;
    }

    private static void Buzz(int h, float amplitude, float seconds)
    {
        InputDevices.GetDeviceAtXRNode(h != 0 ? XRNode.RightHand : XRNode.LeftHand).SendHapticImpulse(0, amplitude, seconds);
    }
}
