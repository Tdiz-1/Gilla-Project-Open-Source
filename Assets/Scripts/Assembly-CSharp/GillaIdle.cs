// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Away from the headset: when your head and hands haven't moved for a long while in a room, you're
// warned (Left: the seconds to go, in a toast), then you leave the room (NetworkBootstrap.LeaveIdle) so
// its place is free for someone else. Moving again brings you back to the same room
// (NetworkBootstrap.BackFromIdle).
//
// Only on a headset (XR running): in the editor or on a desktop the head doesn't move by itself, so
// nothing here happens there.
using UnityEngine;
using UnityEngine.XR;

public static class GillaIdle
{
    private const float LeaveAfter = 600f;      // s without moving
    private const float WarnFor = 30f;          // the last seconds of it are counted down
    private const float LookEvery = 0.5f;
    private const float HeadMoves = 0.04f;      // m
    private const float HandMoves = 0.06f;      // m
    private const float TurnMoves = 4f;         // degrees

    public static bool Away { get; private set; }
    public static int Left { get; private set; }

    // Whether the head (where, which way) or a hand moved since the last look.
    public static bool Moved(Vector3 head, Quaternion turn, Vector3 left, Vector3 right, Vector3 head0, Quaternion turn0, Vector3 left0, Vector3 right0)
    {
        if ((head - head0).sqrMagnitude > HeadMoves * HeadMoves) return true;
        if (Quaternion.Angle(turn, turn0) > TurnMoves) return true;
        if ((left - head - (left0 - head0)).sqrMagnitude > HandMoves * HandMoves) return true;
        return (right - head - (right0 - head0)).sqrMagnitude > HandMoves * HandMoves;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Away = false;
        Left = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Object.FindAnyObjectByType<Watcher>() != null) return;
        GameObject go = new GameObject("GillaIdle");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }

    private static void Leave(float still)
    {
        if (Away) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Runner == null || !boot.Runner.IsRunning || boot.Joining) return;
        Away = true;
        Left = 0;
        Debug.Log(string.Format("[GillaIdle] still for {0:0} s: leaving the room till you're back", still));
        boot.LeaveIdle();
    }

    private static void Back()
    {
        Left = 0;
        if (!Away) return;
        Away = false;
        Debug.Log("[GillaIdle] back");
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null) boot.BackFromIdle();
    }

    private class Watcher : MonoBehaviour
    {
        private Vector3 head0;
        private Vector3 left0;
        private Vector3 right0;
        private Quaternion turn0 = Quaternion.identity;
        private float stillSince = -1f;
        private float next;
        private int warned = -1;

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now < next) return;
            next = now + LookEvery;
            GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (!XRSettings.isDeviceActive || gt == null || gt.headCollider == null || boot == null)
            {
                stillSince = -1f;
                if (Away) Back();
                return;
            }
            Transform h = gt.headCollider.transform;
            Vector3 head = h.position;
            Quaternion turn = h.rotation;
            Vector3 left = gt.leftHandFollower != null ? gt.leftHandFollower.position : head;
            Vector3 right = gt.rightHandFollower != null ? gt.rightHandFollower.position : head;
            bool moved = stillSince < 0f || Moved(head, turn, left, right, head0, turn0, left0, right0);
            head0 = head;
            turn0 = turn;
            left0 = left;
            right0 = right;
            if (moved)
            {
                stillSince = now;
                warned = -1;
                Back();
                return;
            }
            if (Away) return;
            bool inRoom = boot.Runner != null && boot.Runner.IsRunning && !boot.Joining;
            if (!inRoom)
            {
                stillSince = now;   // nothing to leave
                Left = 0;
                return;
            }
            float still = now - stillSince;
            float left2 = LeaveAfter - still;
            if (left2 <= 0f)
            {
                Leave(still);
                return;
            }
            Left = left2 <= WarnFor ? Mathf.CeilToInt(left2) : 0;
            if (Left > 0 && (warned < 0 || Left <= warned - 10))
            {
                warned = Left;
                GillaToast.Show(GillaToast.NearerHand(head + h.forward), "ARE YOU THERE?", "MOVE OR YOU LEAVE THE ROOM IN " + Left + " S", false);
            }
        }
    }
}
