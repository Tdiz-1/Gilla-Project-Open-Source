// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Someone else's ape, drawn smoothly: their head's and hands' NetworkTransforms put them where Fusion's
// render time says, and that time jumps about a little whenever their packets come in unevenly (worse
// on Quest's Wi-Fi), so they twitch. This takes the same poses off the NetworkTransforms' snapshots into
// a GillaPoseBuffer and draws them at its steady playhead instead, every frame after Fusion's Render
// and before what follows the head and hands (MonsterAvatar 80, GillaHeldApe 85, which moves a held or
// falling ape on from where this leaves them, NameTag 90, ApeAvatarDriver 100). Added to
// each remote NetworkApe (NetworkApe.Spawned: For). On = false leaves Fusion's own interpolation.
using Fusion;
using UnityEngine;

[DefaultExecutionOrder(75)]
public class GillaPoseSmoothing : MonoBehaviour
{
    // Whether remote apes are smoothed here at all.
    public static bool On = true;
    // No new pose from them for this long, they've stopped (paused, lagging out): left as Fusion has them.
    private const float StopAfter = 0.5f;
    private const float SayEvery = 60f;

    private NetworkApe ape;
    private GillaHeldApe drawnHeld;
    private readonly Transform[] parts = new Transform[3];
    private readonly NetworkTransform[] nets = new NetworkTransform[3];
    private readonly Vector3[] wrote = new Vector3[3];
    private readonly Quaternion[] wroteTurn = new Quaternion[3];
    private readonly GillaPoseBuffer poses = new GillaPoseBuffer();
    // How far the playhead runs behind Fusion's render time (ticks, eased).
    private float offset;
    private bool offsetKnown;
    private bool stopped;
    private bool written;
    private int misses;
    private float mostLate;
    private float mostTrail;
    private float nextSay;
    private int newestSeen = -1;
    private float newestAt;

    // How far behind their newest pose they're drawn (ticks).
    public float Trail { get { return poses.Trail; } }

    // No poses have come from them for a while.
    public bool Stopped { get { return stopped; } }

    public static GillaPoseSmoothing For(NetworkApe ape)
    {
        if (ape == null) return null;
        GillaPoseSmoothing s = ape.GetComponent<GillaPoseSmoothing>();
        if (s == null) s = ape.gameObject.AddComponent<GillaPoseSmoothing>();
        s.ape = ape;
        return s;
    }

    private void LateUpdate()
    {
        if (!On || ape == null)
        {
            written = false;
            return;
        }
        NetworkObject o = ape.Object;
        if (o == null || !o.IsValid || o.HasStateAuthority)
        {
            written = false;
            return;
        }
        NetworkRunner runner = o.Runner;
        if (runner == null || !runner.IsRunning)
        {
            written = false;
            return;
        }
        Smooth(runner, Time.deltaTime);
    }

    private void Smooth(NetworkRunner runner, float dt)
    {
        if (parts[0] == null)
        {
            parts[0] = ape.head;
            parts[1] = ape.leftHand;
            parts[2] = ape.rightHand;
            for (int i = 0; i < parts.Length; i++)
            {
                nets[i] = parts[i] != null ? parts[i].GetComponent<NetworkTransform>() : null;
            }
            if (drawnHeld == null) drawnHeld = ape.GetComponent<GillaHeldApe>();
        }
        float render = 0f;
        int rendered = 0;
        Vector3[] fusion = fusionAt;
        for (int i = 0; i < parts.Length; i++)
        {
            NetworkTransform net = nets[i];
            hadFusion[i] = false;
            if (net == null || parts[i] == null || !net.Object || !net.Object.IsValid) continue;
            NetworkBehaviourBuffer from;
            NetworkBehaviourBuffer to;
            float alpha;
            if (!net.TryGetSnapshotsBuffers(out from, out to, out alpha)) continue;
            if (!from.Valid || !to.Valid) continue;
            Take(i, from);
            Take(i, to);
            alpha = Mathf.Clamp01(alpha);
            int a = from.Tick.Raw;
            int b = to.Tick.Raw;
            render += a + (b - a) * alpha;
            rendered++;
            NetworkTRSPData fd = from.ReinterpretState<NetworkTRSPData>();
            NetworkTRSPData td = to.ReinterpretState<NetworkTRSPData>();
            fusion[i] = Vector3.Lerp(fd.Position, td.Position, alpha);
            hadFusion[i] = true;
        }
        if (rendered == 0)
        {
            written = false;
            return;
        }
        render /= rendered;

        int top = Mathf.Max(poses.Newest(0), Mathf.Max(poses.Newest(1), poses.Newest(2)));
        float now = Time.unscaledTime;
        if (top != newestSeen)
        {
            newestSeen = top;
            newestAt = now;
            stopped = false;
        }
        else if (now - newestAt > StopAfter)
        {
            stopped = true;
        }
        if (stopped)
        {
            written = false;
            return;
        }

        float ticks = dt / Mathf.Max(runner.DeltaTime, 1e-4f);
        poses.Step(render, ticks);
        float gap = render - poses.Moment;
        offset = offsetKnown ? Mathf.Lerp(offset, gap, 0.05f) : gap;
        offsetKnown = true;
        if (poses.Late > 0f)
        {
            misses++;
            mostLate = Mathf.Max(mostLate, poses.Late);
        }
        mostTrail = Mathf.Max(mostTrail, poses.Trail);

        bool any = false;
        for (int i = 0; i < parts.Length; i++)
        {
            Transform t = parts[i];
            if (t == null || !hadFusion[i]) continue;
            Vector3 pos;
            Quaternion rot;
            if (!poses.Pose(i, out pos, out rot)) continue;
            // The NetworkTransform's data is in the space it wrote the transform in: whichever of the
            // transform's local and world positions it's at now.
            Vector3 f = fusion[i];
            bool local = (t.localPosition - f).sqrMagnitude <= (t.position - f).sqrMagnitude;
            if (local) t.SetLocalPositionAndRotation(pos, rot);
            else t.SetPositionAndRotation(pos, rot);
            wrote[i] = pos;
            wroteTurn[i] = rot;
            any = true;
        }
        written = any;

        if (now >= nextSay)
        {
            if (nextSay > 0f && misses > 0)
            {
                Debug.Log(string.Format("[GillaPoseSmoothing] {0}: {1} frames waited for a late pose (at most {2:0.0} ticks), drawn up to {3:0.0} ticks behind, {4:0.0} behind Fusion",
                    ape.name, misses, mostLate, mostTrail, offset));
            }
            nextSay = now + SayEvery;
            misses = 0;
            mostLate = 0f;
            mostTrail = 0f;
        }
    }

    private readonly Vector3[] fusionAt = new Vector3[3];
    private readonly bool[] hadFusion = new bool[3];

    // A snapshot's pose of the part into the buffer.
    private void Take(int part, NetworkBehaviourBuffer b)
    {
        if (!b.Valid) return;
        NetworkTRSPData d = b.ReinterpretState<NetworkTRSPData>();
        poses.Add(part, b.Tick.Raw, d.Position, d.Rotation, d.TeleportKey);
    }

    private void OnDisable()
    {
        poses.Clear();
        written = false;
        offsetKnown = false;
        newestSeen = -1;
    }
}
