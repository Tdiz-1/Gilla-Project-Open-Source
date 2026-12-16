// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Catching someone on another headset: the one it's after sees their own head where it really is, so
// their headset says when it has them (HasYouHere -> MonsterNet.RPC_Caught -> Claimed here, on the
// headset running it, which checks it against its own view, give or take the lag). One in its hands
// that doesn't say so is caught anyway after a moment (WaitsForClaim), so nobody gets away by not
// claiming. Also: the listener it's heard by (its chase loop is only played near it), and the
// world's origin, where a player who's only just joined stands till their first pose arrives.
using UnityEngine;
using Fusion;

public partial class MonsterBrain
{
    // How long one on another headset has been in its hands without their claim (s).
    private float reachedFor;
    // The scene's listener (whoever's hearing it), looked for now and then.
    private static AudioListener ears;
    private static float earsLookedAt = float.NegativeInfinity;
    // How long one on another headset in its hands is waited on to claim the catch (s).
    private const float ClaimWait = 0.6f;
    // How far past its hands a claim still counts, for the lag (m, at its size).
    private const float ClaimSlack = 0.9f;
    // A remote player's ape stands within this of the world's origin until their first pose arrives (m).
    private const float SpawnRound = 0.35f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshEars()
    {
        ears = null;
        earsLookedAt = float.NegativeInfinity;
    }

    private static AudioListener Ears
    {
        get
        {
            if ((ears == null || !ears.isActiveAndEnabled) && Time.unscaledTime - earsLookedAt > 2f)
            {
                earsLookedAt = Time.unscaledTime;
                ears = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
            }
            return ears;
        }
    }

    // A player's ape just spawned on the network stands where NetworkBootstrap made it (the world's
    // origin) till its first pose comes: what's there is from before they were anywhere, not them.
    private static bool InSpawnFromPast(Vector3 at)
    {
        return at.sqrMagnitude < SpawnRound * SpawnRound;
    }

    // Close enough to its hands to be taken: in reach (not above or below it), at its grab or right at it.
    private bool Grabbable(Transform head)
    {
        if (head == null)
        {
            return false;
        }
        if (!InReach(head))
        {
            return false;
        }
        if (grabSocket != null && (head.position - grabSocket.position).magnitude < grabRange)
        {
            return true;
        }
        Vector3 h = head.position;
        Vector3 p = transform.position;
        float flat = new Vector2(h.x - p.x, h.z - p.z).magnitude;
        return flat < Mathf.Max(grabRange * 0.6f, 0.45f);
    }

    // One on another headset is left a moment to claim it themselves (it's where their headset says,
    // not where it's seen here, that counts); after ClaimWait in its hands they're caught anyway.
    private bool WaitsForClaim(Target t)
    {
        if (t.local || t.dummy != null)
        {
            return false;
        }
        if (net == null || !net.Live)
        {
            return false;
        }
        reachedFor += Time.deltaTime;
        return reachedFor < ClaimWait;
    }

    // Who it's after (none for a dummy, or after no one).
    public PlayerRef PreyPlayer
    {
        get
        {
            if (!hasPrey || prey.dummy != null)
            {
                return PlayerRef.None;
            }
            return prey.player;
        }
    }

    // It has you, here on your own headset: it's after you (MonsterNet checks that it's you), chasing,
    // and your head's in its hands where it can see it.
    public bool HasYouHere()
    {
        if (Dead || !isActiveAndEnabled || Frozen || IgnoreLocal)
        {
            return false;
        }
        if (state == State.Kill || state == State.Recover)
        {
            return false;
        }
        if (MonsterPlayer.IsMonster)
        {
            return false;
        }
        KillCam cam = KillCam.Local;
        if (cam == null || cam.Busy || cam.head == null)
        {
            return false;
        }
        if (!Chasing)
        {
            return false;
        }
        Transform head = cam.head;
        if (!GillaBackroomsSwitch.SameSide(head.position, transform.position))
        {
            return false;
        }
        return Grabbable(head) && CanSee(head);
    }

    // The one it's after says it has them (MonsterNet.RPC_Caught, on the headset running it): caught,
    // if it agrees, give or take the lag.
    public void Claimed(PlayerRef who)
    {
        if (Puppet || Dead || Frozen || who.IsNone)
        {
            return;
        }
        if (state == State.Kill || state == State.Recover)
        {
            return;
        }
        if (targets.Count == 0)
        {
            GatherTargets();
        }
        Target t = default(Target);
        bool found = false;
        foreach (Target x in targets)
        {
            if (x.dummy == null && !x.local && x.player == who)
            {
                t = x;
                found = true;
                break;
            }
        }
        if (!found || t.head == null)
        {
            return;
        }
        float k;
        if (killedAt.TryGetValue(who, out k) && Time.time - k < recoverSeconds + 6f)
        {
            return;
        }
        if (!InReach(t.head))
        {
            return;
        }
        float slack = ClaimSlack * Mathf.Max(transform.lossyScale.y, 0.5f);
        Vector3 h = t.head.position;
        Vector3 at = grabSocket != null ? grabSocket.position : transform.position + Vector3.up;
        Vector3 p = transform.position;
        float flat = new Vector2(h.x - p.x, h.z - p.z).magnitude;
        bool near = (h - at).magnitude < grabRange + slack || flat < Mathf.Max(grabRange * 0.6f, 0.45f) + slack;
        if (!near)
        {
            return;
        }
        Vector3 eye = face != null ? face.position : transform.position + Vector3.up;
        if (!Clear(eye, h) && (h - eye).magnitude > grabRange)
        {
            return;
        }
        if (state == State.Pry || state == State.Break)
        {
            EndPry();
        }
        prey = t;
        hasPrey = true;
        StartKill(t);
    }
}
