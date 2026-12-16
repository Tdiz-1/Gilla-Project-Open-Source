// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: mugs of cocoa on the break room counter. Grip one to take it (GillaHands asks TryTake),
// lift it to your mouth to sip (every sipEvery seconds while it's there), let go and it goes back to its
// place on the counter. Others see the mug in your hand through NetworkApe.CocoaHeld (bit 0 left, bit 1 right).
using System.Collections.Generic;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.XR;

public class GillaCocoa : MonoBehaviour
{
    public Transform[] mugs = new Transform[0];
    public GameObject mugModel;
    public AudioClip[] sips = new AudioClip[0];
    public AudioClip[] takes = new AudioClip[0];
    public float reach = 0.12f;
    public float sipEvery = 0.9f;

    private const float SipReach = 0.17f;
    private const float BackSeconds = 0.35f;

    private static GillaCocoa kit;
    private readonly Transform[] held = new Transform[2];
    private readonly int[] heldIndex = { -1, -1 };
    private readonly float[] sippedAt = new float[2];
    private readonly Transform[] inHand = new Transform[2];
    private readonly List<(Transform mug, Vector3 from, Quaternion turn, Vector3 to, Quaternion end, float t)> going = new List<(Transform, Vector3, Quaternion, Vector3, Quaternion, float)>();
    private readonly Dictionary<NetworkApe, Transform[]> shown = new Dictionary<NetworkApe, Transform[]>();
    private readonly List<NetworkApe> stale = new List<NetworkApe>();
    private Vector3[] homeAt;
    private Quaternion[] homeTurn;

    public static byte NetState => kit == null ? (byte)0 : (byte)((kit.held[0] != null ? 1 : 0) | (kit.held[1] != null ? 2 : 0));

    public static bool HeldIn(int h) => kit != null && h >= 0 && h < 2 && kit.held[h] != null;

    public static bool TryTake(int h, Vector3 at)
    {
        if (kit == null || h < 0 || h > 1 || kit.held[h] != null || kit.mugs == null) return false;
        if (GillaSnowballs.HeldIn(h)) return false;
        int best = -1;
        float bestD = kit.reach * kit.reach;
        for (int i = 0; i < kit.mugs.Length; i++)
        {
            Transform m = kit.mugs[i];
            if (m == null || !m.gameObject.activeInHierarchy || kit.IsHeld(i) || kit.IsGoing(m)) continue;
            float d = (m.position - at).sqrMagnitude;
            Renderer r = m.GetComponentInChildren<Renderer>();
            if (r != null) d = Mathf.Min(d, (r.bounds.ClosestPoint(at) - at).sqrMagnitude);
            if (d <= bestD) { bestD = d; best = i; }
        }
        if (best < 0) return false;
        kit.held[h] = kit.mugs[best];
        kit.heldIndex[h] = best;
        kit.sippedAt[h] = Time.time;
        kit.mugs[best].gameObject.SetActive(false);
        kit.Play(kit.takes, at, 0.6f);
        Buzz(h, 0.3f, 0.05f);
        return true;
    }

    public static void Release(int h)
    {
        if (kit == null || h < 0 || h > 1 || kit.held[h] == null) return;
        Transform mug = kit.held[h];
        int i = kit.heldIndex[h];
        kit.held[h] = null;
        kit.heldIndex[h] = -1;
        Transform model = kit.inHand[h];
        Vector3 from = model != null ? model.position : mug.position;
        Quaternion turn = model != null ? model.rotation : mug.rotation;
        if (model != null) model.gameObject.SetActive(false);
        // back to its place on the counter
        mug.gameObject.SetActive(true);
        kit.going.Add((mug, from, turn, kit.homeAt[i], kit.homeTurn[i], 0f));
        mug.SetPositionAndRotation(from, turn);
    }

    public static void Show(NetworkApe ape, byte state, Transform left, Transform right)
    {
        if (kit == null || ape == null) return;
        if (state == 0 && !kit.shown.ContainsKey(ape)) return;
        if (!kit.shown.TryGetValue(ape, out Transform[] cups))
        {
            cups = new Transform[2];
            kit.shown[ape] = cups;
        }
        for (int h = 0; h < 2; h++)
        {
            bool on = (state & (1 << h)) != 0;
            Transform hand = h == 0 ? left : right;
            if (!on || hand == null)
            {
                if (cups[h] != null) cups[h].gameObject.SetActive(false);
                continue;
            }
            if (cups[h] == null) cups[h] = kit.Model("Cocoa (held by " + ape.name + ")");
            if (cups[h] == null) continue;
            cups[h].gameObject.SetActive(true);
            Pose(cups[h], hand, h == 0);
        }
    }

    public static void Gone(NetworkApe ape)
    {
        if (kit == null || ape == null) return;
        if (kit.shown.TryGetValue(ape, out Transform[] cups))
        {
            for (int i = 0; i < cups.Length; i++) if (cups[i] != null) Destroy(cups[i].gameObject);
            kit.shown.Remove(ape);
        }
    }

    private void OnEnable()
    {
        kit = this;
        if (homeAt == null)
        {
            homeAt = new Vector3[mugs.Length];
            homeTurn = new Quaternion[mugs.Length];
            for (int i = 0; i < mugs.Length; i++)
            {
                if (mugs[i] == null) continue;
                homeAt[i] = mugs[i].position;
                homeTurn[i] = mugs[i].rotation;
            }
        }
    }

    private void OnDisable()
    {
        for (int h = 0; h < 2; h++) Release(h);
        for (int i = 0; i < going.Count; i++)
        {
            if (going[i].mug != null) going[i].mug.SetPositionAndRotation(going[i].to, going[i].end);
        }
        going.Clear();
        if (kit == this) kit = null;
    }

    private void OnDestroy()
    {
        for (int h = 0; h < 2; h++) if (inHand[h] != null) Destroy(inHand[h].gameObject);
        foreach (var kv in shown) foreach (Transform t in kv.Value) if (t != null) Destroy(t.gameObject);
        shown.Clear();
    }

    private bool IsHeld(int i) => heldIndex[0] == i || heldIndex[1] == i;

    private bool IsGoing(Transform mug)
    {
        for (int i = 0; i < going.Count; i++) if (going[i].mug == mug) return true;
        return false;
    }

    private void LateUpdate()
    {
        Transform head = YourHead();
        for (int h = 0; h < 2; h++)
        {
            if (held[h] == null)
            {
                if (inHand[h] != null && inHand[h].gameObject.activeSelf) inHand[h].gameObject.SetActive(false);
                continue;
            }
            Transform hand = Hand(h);
            if (hand == null) continue;
            if (inHand[h] == null) inHand[h] = Model(h == 0 ? "Cocoa (left hand)" : "Cocoa (right hand)");
            if (inHand[h] == null) continue;
            inHand[h].gameObject.SetActive(true);
            Pose(inHand[h], hand, h == 0);
            // a sip while it's at your mouth
            if (head != null)
            {
                Vector3 mouth = head.position + head.forward * 0.08f - head.up * 0.07f;
                if ((inHand[h].position - mouth).sqrMagnitude < SipReach * SipReach && Time.time - sippedAt[h] >= sipEvery)
                {
                    sippedAt[h] = Time.time;
                    Play(sips, mouth, 0.5f);
                    Buzz(h, 0.12f, 0.04f);
                }
            }
        }
        for (int i = going.Count - 1; i >= 0; i--)
        {
            var g = going[i];
            if (g.mug == null) { going.RemoveAt(i); continue; }
            g.t += Time.deltaTime / BackSeconds;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(g.t));
            Vector3 at = Vector3.Lerp(g.from, g.to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.05f);
            g.mug.SetPositionAndRotation(at, Quaternion.Slerp(g.turn, g.end, k));
            if (g.t >= 1f) going.RemoveAt(i);
            else going[i] = g;
        }
        if (shown.Count > 0)
        {
            stale.Clear();
            foreach (var kv in shown) if (kv.Key == null) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                Transform[] cups = shown[stale[i]];
                for (int j = 0; j < cups.Length; j++) if (cups[j] != null) Destroy(cups[j].gameObject);
                shown.Remove(stale[i]);
            }
        }
    }

    // The mug in a hand: handle in the palm, upright when the hand's level.
    private static void Pose(Transform mug, Transform hand, bool left)
    {
        Vector3 side = left ? hand.right : -hand.right;
        mug.SetPositionAndRotation(hand.position + hand.forward * 0.05f + side * 0.035f - hand.up * 0.02f,
            Quaternion.LookRotation(Vector3.ProjectOnPlane(hand.forward, hand.up).sqrMagnitude > 1e-4f ? hand.forward : Vector3.forward, hand.up));
    }

    private Transform Model(string name)
    {
        if (mugModel == null) return null;
        GameObject go = Instantiate(mugModel, transform);
        go.name = name;
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    private static Transform Hand(int h)
    {
        Player p = Player.Instance;
        if (p == null) return null;
        return h == 0 ? p.leftHandFollower : p.rightHandFollower;
    }

    private static Transform YourHead()
    {
        Player p = Player.Instance;
        return p != null && p.headCollider != null ? p.headCollider.transform : null;
    }

    private static void Buzz(int h, float amplitude, float seconds)
    {
        InputDevice d = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
        if (d.isValid) d.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
    }

    private void Play(AudioClip[] clips, Vector3 at, float volume)
    {
        if (clips == null || clips.Length == 0) return;
        AudioClip c = clips[Random.Range(0, clips.Length)];
        if (c != null) AudioSource.PlayClipAtPoint(c, at, volume);
    }
}
