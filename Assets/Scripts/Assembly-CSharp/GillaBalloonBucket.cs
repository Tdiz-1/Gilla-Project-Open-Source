// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaBalloonBucket's members; no method bodies survived).
// SANDBOX's splash bucket (BalloonFit/SplashBucket): reach into its mouth with an empty hand and grab, and a
// water balloon is in your hand (now and then an egg instead), made on the network as yours. Each hand
// takes one so often at most, and you've only so many out at once: past that your oldest bursts where it is.
// GillaHands asks for it (GillaHands.Dispensing) when a hand closes on nothing else.
using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaBalloonBucket : MonoBehaviour
{
    [Tooltip("What's in it (Gilla_Item_WaterBalloon).")]
    public GameObject balloon;
    [Tooltip("What's in it now and then instead (Gilla_Item_Egg).")]
    public GameObject egg;
    [Tooltip("How often a grab gives the egg.")]
    [Range(0f, 1f)]
    public float eggChance = 0.02f;
    [Tooltip("Its mouth (from the bucket): a hand within mouthRadius of it, from below under it to above over it, is in it.")]
    public Vector3 mouth = new Vector3(0f, 0.385f, 0f);
    [Tooltip("Its mouth (from the bucket): a hand within mouthRadius of it, from below under it to above over it, is in it.")]
    public float mouthRadius = 0.28f;
    [Tooltip("Its mouth (from the bucket): a hand within mouthRadius of it, from below under it to above over it, is in it.")]
    public float below = 0.22f;
    [Tooltip("Its mouth (from the bucket): a hand within mouthRadius of it, from below under it to above over it, is in it.")]
    public float above = 0.2f;
    [Tooltip("Played as a balloon comes out (one at random).")]
    public AudioClip[] grabSounds;

    private const int MostOut = 6;          // balloons of yours about at once
    private const float GrabEvery = 0.4f;   // a hand takes one this often at most (s)

    private static readonly List<GillaBalloonBucket> all = new List<GillaBalloonBucket>();
    // The balloons you've taken, oldest first.
    private static readonly List<GillaWaterBalloon> yours = new List<GillaWaterBalloon>();
    // When each hand (left, right, a PC's mouse hand) last took one.
    private static readonly float[] lastAt = new float[3];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        all.Clear();
        yours.Clear();
        for (int i = 0; i < lastAt.Length; i++)
        {
            lastAt[i] = -10f;
        }
        GillaHands.Dispensing = Dispense;
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    // A hand closing on nothing at `at`: if it's in a bucket's mouth, what it takes out of it (made, in no
    // hand yet: GillaHands puts it in), else null.
    public static GillaItem Dispense(int hand, Vector3 at)
    {
        if (hand < 0 || hand >= lastAt.Length)
        {
            return null;
        }
        if (GillaHands.Holding(hand) != null || Time.time - lastAt[hand] < GrabEvery)
        {
            return null;
        }
        for (int i = 0; i < all.Count; i++)
        {
            GillaBalloonBucket bucket = all[i];
            if (bucket == null || !bucket.isActiveAndEnabled || !bucket.Reaches(at))
            {
                continue;
            }
            lastAt[hand] = Time.time;
            GillaItem made = bucket.Make(at);
            if (made != null)
            {
                Sfx.Play(bucket.grabSounds, at, 0.7f, 0.94f, 1.08f);
            }
            return made;
        }
        return null;
    }

    // Whether a point's in its mouth: within mouthRadius of it across, from below under it to above over
    // it (all in the bucket's own space, so it's as big as the bucket is).
    private bool Reaches(Vector3 at)
    {
        Vector3 local = transform.InverseTransformPoint(at) - mouth;
        if (local.y < -below || local.y > above)
        {
            return false;
        }
        return local.x * local.x + local.z * local.z <= mouthRadius * mouthRadius;
    }

    // A balloon (or now and then an egg) at `at`, on the network as yours (here only, offline), held
    // still till the hand has it.
    private GillaItem Make(Vector3 at)
    {
        GameObject prefab = balloon;
        if (egg != null && UnityEngine.Random.value < eggChance)
        {
            prefab = egg;
        }
        if (prefab == null)
        {
            return null;
        }
        Quaternion turn = UnityEngine.Random.rotationUniform;
        GameObject made = null;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                return null;
            }
            NetworkObject net;
            if (!prefab.TryGetComponent<NetworkObject>(out net))
            {
                return null;
            }
            NetworkObject o = null;
            try
            {
                o = runner.Spawn(net, at, turn, null, (r, s) =>
                {
                    Rigidbody b = s.GetComponent<Rigidbody>();
                    if (b != null) b.isKinematic = true;
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaBalloonBucket] couldn't make a balloon: " + e.Message);
            }
            made = o != null ? o.gameObject : null;
        }
        else
        {
            made = Instantiate(prefab, at, turn);
            made.name = prefab.name;
            Rigidbody body = made.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;
        }
        if (made == null)
        {
            return null;
        }
        GillaWaterBalloon water = made.GetComponent<GillaWaterBalloon>();
        if (water != null)
        {
            Count(water);
        }
        return made.GetComponent<GillaItem>();
    }

    // One more of yours out: past MostOut your oldest (not one in your hand) bursts where it is. Those
    // that have burst, or someone else has taken, aren't yours to count.
    private static void Count(GillaWaterBalloon b)
    {
        for (int i = yours.Count - 1; i >= 0; i--)
        {
            GillaWaterBalloon y = yours[i];
            if (y == null || y.Popped || y.item == null || y.item.Gone || !y.item.Mine)
            {
                yours.RemoveAt(i);
            }
        }
        while (yours.Count >= MostOut)
        {
            int oldest = 0;
            for (int i = 0; i < yours.Count; i++)
            {
                if (yours[i].item.Hand < 0)
                {
                    oldest = i;
                    break;
                }
            }
            GillaWaterBalloon gone = yours[oldest];
            yours.RemoveAt(oldest);
            gone.Smash();
        }
        yours.Add(b);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.75f, 1f, 1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Ring(mouth, mouthRadius);
        Ring(mouth + Vector3.up * above, mouthRadius);
        Ring(mouth - Vector3.up * below, mouthRadius);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f;
            Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * mouthRadius;
            Gizmos.DrawLine(mouth + side - Vector3.up * below, mouth + side + Vector3.up * above);
        }
        Gizmos.matrix = Matrix4x4.identity;
    }

    private static void Ring(Vector3 middle, float radius)
    {
        const int Steps = 24;
        Vector3 last = middle + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= Steps; i++)
        {
            float a = i * Mathf.PI * 2f / Steps;
            Vector3 next = middle + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(last, next);
            last = next;
        }
    }
}
