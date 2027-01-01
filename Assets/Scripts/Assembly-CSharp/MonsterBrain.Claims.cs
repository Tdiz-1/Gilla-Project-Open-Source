// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Catching someone on another headset: the one it's after sees their own head where it really is, so
// their headset says when it has them (HasYouHere -> MonsterNet.RPC_Caught -> Claimed here, on the
// headset running it). One in its hands that doesn't say so is caught anyway after a moment (Update,
// WaitsForClaim). Also: the listener it's heard by (its chase loop is muted where they're shut out).
using System;
using UnityEngine;
using Fusion;

public partial class MonsterBrain
{
    // How long one on another headset has been in its hands without their claim (s).
    private float reachedFor;
    // The scene's listener (whoever's hearing it), looked for now and then.
    private static AudioListener ears;
    private static float earsLookedAt = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void FreshEars()
    {
        ears = null;
        earsLookedAt = -10f;
    }

    // Whether `at` is shut out from the one listening (MonsterDread.ShutOut: the past it's in, the
    // spawn room): its chase loop isn't heard there.
    private static bool InSpawnFromPast(Vector3 at)
    {
        if (ears == null && Time.unscaledTime - earsLookedAt > 1f)
        {
            earsLookedAt = Time.unscaledTime;
            ears = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
        }
        return ears != null && MonsterDread.ShutOut(ears.transform.position, at);
    }

    // Close enough to its hands to be taken: at its grab, or right at it.
    private bool Grabbable(Transform head)
    {
        if (grabSocket != null && (head.position - grabSocket.position).magnitude < grabRange)
        {
            return true;
        }
        Vector3 h = head.position;
        Vector3 p = transform.position;
        float dx = h.x - p.x;
        float dz = h.z - p.z;
        return Mathf.Sqrt(dx * dx + dz * dz) < Mathf.Max(grabRange * 0.6f, OnTopOf);
    }

    // One on another headset is left a moment to claim it themselves (it's where their headset says,
    // not where it's seen here, that counts): Update waits on them a while before taking them anyway.
    private bool WaitsForClaim(Target t)
    {
        return !t.local && t.dummy == null && net != null && net.Live;
    }

    // Who it's chasing (none for a dummy, or chasing no one).
    public PlayerRef PreyPlayer
    {
        get
        {
            if (state == State.Chase && hasPrey && prey.dummy == null)
            {
                return prey.player;
            }
            return PlayerRef.None;
        }
    }

    // It has you, here on your own headset: your head's in its hands where it can see it.
    public bool HasYouHere()
    {
        KillCam cam = KillCam.Local;
        if (IgnoreLocal || cam == null || cam.Busy || cam.head == null)
        {
            return false;
        }
        if (MonsterPlayer.IsMonster || GillaSafeArea.NoMonsters(transform.position))
        {
            return false;
        }
        Transform head = cam.head;
        if (!GillaBackroomsSwitch.SameSide(head.position, transform.position))
        {
            return false;
        }
        return InReach(head) && Grabbable(head) && CanSee(head);
    }

    // The one it's after says it has them (MonsterNet.RPC_Caught, on the headset running it): caught,
    // if it's chasing them and they're near.
    public void Claimed(PlayerRef who)
    {
        if (Puppet || state != State.Chase || !hasPrey || prey.dummy != null || prey.local || prey.player != who)
        {
            return;
        }
        if (prey.head == null)
        {
            return;
        }
        Vector3 h = prey.head.position;
        Vector3 p = transform.position;
        if (new Vector3(h.x - p.x, 0f, h.z - p.z).magnitude > 4f)
        {
            return;
        }
        ValueTuple<int, int> key = Key(prey);
        StartKill(prey);
        if (state == State.Kill)
        {
            marked.Remove(key);
        }
    }
}
