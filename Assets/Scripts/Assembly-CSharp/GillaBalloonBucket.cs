// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, Cpp2IL ISIL + ARM64).
// SANDBOX's splash bucket (BalloonFit/SplashBucket): reach into its mouth and grab, and a water balloon is
// in your hand (now and then an egg instead, unless items are off here), made on the network as yours.
// A hand takes one every 0.35 s at most; you've at most 4 balloons out at once: past that your oldest
// bursts where it is. Not as the monster. GillaHands asks for it (GillaHands.Dispensing) when a hand
// closes on nothing else.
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

    private static readonly List<GillaBalloonBucket> all = new List<GillaBalloonBucket>();
    // The balloons you've taken, oldest first.
    private static readonly List<GillaWaterBalloon> yours = new List<GillaWaterBalloon>();
    // When each hand (left, right, a PC's mouse hand) last took one.
    // RECOVERY: unsure — the build fills this from an array blob not read here; -10 (long ago) assumed.
    private static readonly float[] lastAt = new float[] { -10f, -10f, -10f };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        all.Clear();
        yours.Clear();
        GillaHands.Dispensing = Dispense;
    }

    private void OnEnable()
    {
        all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    // A hand closing on nothing at `at`: if it's in a bucket's mouth, what it takes out of it (made, in no
    // hand yet: GillaHands puts it in), else null.
    public static GillaItem Dispense(int hand, Vector3 at)
    {
        bool monster = MonsterPlayer.IsMonster;
        if (hand < 0 || hand > 2 || monster)
        {
            return null;
        }
        if (Time.time - lastAt[hand] < 0.35f)
        {
            return null;
        }
        foreach (GillaBalloonBucket bucket in all)
        {
            if (bucket == null || !bucket.isActiveAndEnabled || bucket.balloon == null || !bucket.Reaches(at))
            {
                continue;
            }
            GillaItem made = bucket.Make(at);
            if (made == null)
            {
                return null;
            }
            lastAt[hand] = Time.time;
            Sfx.Play(bucket.grabSounds, at, 0.6f, 0.94f, 1.08f);
            return made;
        }
        return null;
    }

    // Whether a point's in its mouth: within mouthRadius of it across, from below under it to above over
    // it (all in the bucket's own space, so it's as big as the bucket is).
    private bool Reaches(Vector3 at)
    {
        Vector3 local = transform.InverseTransformPoint(at);
        float x = local.x - mouth.x;
        float z = local.z - mouth.z;
        if (Mathf.Sqrt(x * x + z * z) > mouthRadius)
        {
            return false;
        }
        float y = local.y - mouth.y;
        return y >= -below && y <= above;
    }

    // A balloon (or now and then an egg) at `at`, on the network as yours (here only, offline). Past four
    // balloons of yours out, your oldest bursts first.
    private GillaItem Make(Vector3 at)
    {
        bool isEgg = egg != null && !GillaItem.NoItemsHere && UnityEngine.Random.value < eggChance;
        GameObject prefab = isEgg ? egg : balloon;
        yours.RemoveAll(w => w == null || w.Popped);
        if (!isEgg && yours.Count >= 4)
        {
            yours[0].Smash();
            yours.RemoveAt(0);
        }
        Quaternion turn = Quaternion.Euler(UnityEngine.Random.Range(-20f, 20f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-20f, 20f));
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        GameObject made = null;
        if (runner != null && runner.IsRunning)
        {
            if (boot.Joining)
            {
                return null;
            }
            if (!prefab.TryGetComponent(out NetworkObject net))
            {
                return null;
            }
            try
            {
                NetworkObject o = runner.Spawn(net, at, turn, null, GillaItemNet.Made(GillaItemNet.Maker.Game), (NetworkSpawnFlags)4);
                made = o != null ? o.gameObject : null;
            }
            catch (Exception e)
            {
                Debug.LogError("[GillaBalloonBucket] couldn't make a " + (isEgg ? "egg" : "balloon") + ": " + e.Message);
                made = null;
            }
        }
        else
        {
            made = Instantiate(prefab, at, turn);
        }
        if (made == null)
        {
            return null;
        }
        if (made.TryGetComponent(out GillaWaterBalloon water))
        {
            yours.Add(water);
        }
        return made.GetComponent<GillaItem>();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 middle = mouth + Vector3.up * (above - below) * 0.5f;
        Gizmos.DrawWireCube(middle, new Vector3(mouthRadius + mouthRadius, above + below, mouthRadius + mouthRadius));
    }
}
