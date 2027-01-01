// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// Away from the headset: when your head and hands haven't moved for 10 minutes while you're in a room,
// you leave it (NetworkBootstrap.LeaveIdle) so its place is free for someone else. Moving again brings
// you back to the room you were in (NetworkBootstrap.BackFromIdle), with a WELCOME BACK toast.
// Left counts how many times you've been sent out for it.
using UnityEngine;

public static class GillaIdle
{
    public static bool Away { get; private set; }
    public static int Left { get; private set; }

    // Whether the head (where, which way) or a hand moved enough since the last look.
    public static bool Moved(Vector3 head, Quaternion turn, Vector3 left, Vector3 right, Vector3 head0, Quaternion turn0, Vector3 left0, Vector3 right0)
    {
        if ((head - head0).sqrMagnitude > 0.0025f) return true;        // 5 cm
        if (Quaternion.Angle(turn, turn0) > 10f) return true;         // 10 degrees
        if ((left - left0).sqrMagnitude > 0.0064f) return true;        // 8 cm
        return (right - right0).sqrMagnitude > 0.0064f;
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
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }

    private static void Leave(float still)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        // RECOVERY: the build's names are obfuscated here: PadPalm (= Joining, by its slot), WristDrift
        // (a string, read as the room's name), NoteTheme / PruneTilesGrain (= LeaveIdle / BackFromIdle).
        if (boot == null || boot.Joining) return;
        string room = boot.RoomName;
        if (room.Length == 0) return;
        Away = true;
        Left++;
        Debug.Log(string.Format("[GillaIdle] still for {0:0.0} min: out of '{1}' till you move", still / 60f, room));
        boot.LeaveIdle();
    }

    private static void Back()
    {
        Away = false;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;
        Debug.Log("[GillaIdle] moving again: back into the room you were in");
        boot.BackFromIdle();
        KillCam cam = KillCam.Local;
        if (cam == null || cam.head == null) return;
        GillaToast.Show(GillaToast.NearerHand(cam.head.position), "WELCOME BACK", "YOU WERE AWAY. REJOINING", false);
    }

    private class Watcher : MonoBehaviour
    {
        private Vector3 head0;
        private Vector3 left0;
        private Vector3 right0;
        private Quaternion turn0 = Quaternion.identity;
        private float stillSince = -1f;
        private float next;

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now < next) return;
            next = now + 1f;
            GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
            if (gt == null || gt.headCollider == null || gt.leftHandTransform == null || gt.rightHandTransform == null) return;
            Transform h = gt.headCollider.transform;
            Vector3 head = h.position;
            Vector3 left = gt.leftHandTransform.position;
            Vector3 right = gt.rightHandTransform.position;
            Quaternion turn = h.rotation;
            if (stillSince < 0f || Moved(head, turn, left, right, head0, turn0, left0, right0))
            {
                head0 = head;
                left0 = left;
                right0 = right;
                turn0 = turn;
                stillSince = now;
                if (Away) Back();
                return;
            }
            if (Away) return;
            float still = now - stillSince;
            if (still >= 600f) Leave(still);
        }
    }
}
