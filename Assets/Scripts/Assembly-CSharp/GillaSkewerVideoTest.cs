// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#if UNITY_EDITOR
// Editor-only test (never in a build): the SKEWER against a sandbox dummy, through the game's own code, recorded
// to a silent MP4 (Unity's MediaEncoder, video only) and logged "[SkewerTest] ...". Started by
// GillaSkewerVideo.Run (Assets/Editor/Xmas), which sets the SessionState flag this looks for. The editor stays
// offline the whole time (NetworkBootstrap.TestStayOffline), its audio is muted, and time runs at a fixed 30 frames
// a second (Time.captureFramerate) so every frame is one frame of the video.
//   1. you play the SKEWER; a dummy's put in front of you;
//   2. the right blade comes out and is thrust into the dummy: it's on the blade, and still alive (a stab never kills);
//   3. the right hand lifts it on the blade;
//   4. the left blade comes out and chops at it twice;
//   5. the right blade goes in: whatever's left of it comes off.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Rendering;

// Runs before the game each frame: the dummy and the hands are where the test put them when the SKEWER looks.
[DefaultExecutionOrder(-1000)]
public class GillaSkewerVideoTest : MonoBehaviour
{
    public const string RunKey = "GillaSkewerVideo.run";
    public const string OutKey = "GillaSkewerVideo.out";
    public const string DoneKey = "GillaSkewerVideo.done";
    public const string StillsKey = "GillaSkewerVideo.stills";
    private const int W = 1280;
    private const int H = 720;
    private const int Fps = 30;

    private static readonly FieldInfo OnBlade = typeof(MonsterPlayer).GetField("onBlade", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo HeldDummy = typeof(MonsterPlayer).GetField("heldDummy", BindingFlags.NonPublic | BindingFlags.Instance);
    private readonly List<Behaviour> paused = new List<Behaviour>();
    private MediaEncoder encoder;
    private Camera cam;
    private RenderTexture rt;
    private Texture2D frame;
    private bool recording;
    private int frames;
    private Vector3 lookAt;
    private int passes;
    private int fails;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaSkewerVideoTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaSkewerVideoTest>();
    }

    private static void Log(string s) { Debug.Log("[SkewerTest] " + s); }
    private void Check(bool ok, string what) { if (ok) passes++; else fails++; Log((ok ? "PASS " : "FAIL ") + what); }

    private IEnumerator Start()
    {
        Time.captureFramerate = Fps;
        float until = Time.realtimeSinceStartup + 60f;
        while ((MonsterPlayer.Local == null || KillCam.Local == null || KillCam.Local.head == null) && Time.realtimeSinceStartup < until) yield return null;
        if (MonsterPlayer.Local == null) { Log("FAIL no local player"); Finish(); yield break; }
        yield return Wait(4f);
        foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
        {
            if (b != null && b.enabled && (b.GetType().Name == "GorillaSim" || b.GetType().Name == "DesktopTestRig")) { b.enabled = false; paused.Add(b); }
        }
        MonsterPlayer.TestGrips = 0;
        yield return Scenario();
        Finish();
    }

    private void Finish()
    {
        StopRecording();
        SkewerBlades.TestTrigger[0] = -1f;
        SkewerBlades.TestTrigger[1] = -1f;
        MonsterPlayer.TestGrips = -1;
        foreach (Behaviour b in paused) if (b != null) b.enabled = true;
        Log("DONE " + passes + " passed, " + fails + " failed, " + frames + " frames recorded");
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
        Time.captureFramerate = 0;
        EditorApplication.ExitPlaymode();
    }

    // game time (fixed at 1/30 s a frame while this runs)
    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }

    private static int IndexOf(string name)
    {
        MonsterCatalog c = MonsterCatalog.Get();
        for (int i = 1; c != null && i <= c.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = MonsterCatalog.Of(i);
            if (e != null && e.name == name) return i;
        }
        return -1;
    }

    private bool Blade(int i)
    {
        bool[] on = OnBlade != null ? OnBlade.GetValue(MonsterPlayer.Local) as bool[] : null;
        return on != null && on[i];
    }

    private IEnumerator Scenario()
    {
        MonsterPlayer mp = MonsterPlayer.Local;
        int skewer = IndexOf("Skewer");
        Check(skewer > 0, "the SKEWER is in the monster catalog (number " + skewer + ")");
        if (skewer <= 0) yield break;
        mp.Become(skewer);
        yield return Wait(2.5f);
        SkewerBlades b = SkewerBlades.Mine;
        Check(MonsterPlayer.Current == skewer && b != null && b.Ready, "you play the SKEWER and its blades are found");
        if (b == null) yield break;

        // a dummy in front
        Transform head = KillCam.Local.head;
        Vector3 f = head.forward; f.y = 0f; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        var before = new HashSet<GillaDummy>(GillaDummy.All);
        var pad = new GameObject("SkewerTest pad");
        Vector3 at = head.position + f * 1.4f;
        RaycastHit hit;
        if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
        pad.transform.position = at;
        pad.transform.rotation = Quaternion.LookRotation(f);
        GillaSandbox.SpawnDummy(pad.transform, 0.2f);
        Destroy(pad);
        GillaDummy d = null;
        float give = Time.time + 4f;
        while (d == null && Time.time < give) { d = GillaDummy.All.FirstOrDefault(x => x != null && !before.Contains(x)); yield return null; }
        Check(d != null, "a dummy's spawned in front of you");
        if (d == null) yield break;
        yield return Wait(1f);

        StartRecording(mp.transform.position, d.Middle);
        yield return Wait(0.8f);

        // 2. the right blade out, then thrust into the dummy. The hand targets and the dummy are held where the test
        //    puts them every frame (Update and LateUpdate), as the other kill tests do: the rig rewrites them.
        SkewerBlades.TestTrigger[1] = 1f;
        Transform rh = mp.rightTarget;
        Transform lh = mp.leftTarget;
        HoldHand(rh, rh.position, rh.rotation);
        yield return Wait(0.7f);
        Check(b.Out(true), "the right blade comes out on the trigger (drawn " + b.Drawn(true).ToString("0.00") + ")");
        // the arm up and the blade aimed level at the dummy, out in front of you (well clear of your own body)
        Vector3 ahead = d.Middle - head.position; ahead.y = 0f;
        ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : f;
        float size = Mathf.Max(mp.transform.localScale.x, 0.4f);
        Vector3 raiseFrom = rh.position;
        Quaternion turnFrom = rh.rotation;
        Quaternion aimed = Quaternion.FromToRotation(b.Way(true), ahead) * rh.rotation;
        // close in to the body, so the thrust has room before the arm's at full reach
        System.Func<Vector3> Raised = () => head.position + ahead * (0.22f * size) - Vector3.up * (0.25f * size) + Vector3.Cross(Vector3.up, ahead) * (0.15f * size);
        Vector3 raised = Raised();
        float t0 = Time.time;
        while (Time.time - t0 < 0.8f)
        {
            float k = Mathf.SmoothStep(0f, 1f, (Time.time - t0) / 0.8f);
            HoldHand(rh, Vector3.Lerp(raiseFrom, raised, k), Quaternion.Slerp(turnFrom, aimed, k));
            yield return null;
        }
        yield return Wait(0.5f);
        Vector3 way = b.Way(true);
        Log("arm up: the blade points " + way.ToString("F2") + " (wanted " + ahead.ToString("F2") + "), tip " + b.Tip(true).ToString("F2") + ", hand " + rightFollowerAt(mp).ToString("F2"));
        Vector3 tipFromHand = b.Tip(true) - rightFollowerAt(mp);
        Log("hand " + Vector3.Distance(head.position, rightFollowerAt(mp)).ToString("0.00") + " m from the head");
        Vector3 bodyAt = mp.transform.position;
        HoldDummy(d, b.Tip(true) + way * 0.15f);
        yield return Wait(0.6f);
        Still("1_before_stab");
        Log("before the thrust: size " + size.ToString("0.00") + ", thrust needs " + (mp.skewerThrust * size).ToString("0.00") + " m/s along the blade; tip " + b.Tip(true).ToString("F2") + ", dummy middle " + d.Middle.ToString("F2"));
        Vector3 from = handAt[1];
        t0 = Time.time;
        // a real stab goes on through: the hand keeps going (4 m/s), so the blade's still quick when it goes in
        while (Time.time - t0 < 0.2f && !Blade(1))
        {
            handAt[1] = from + way * (Mathf.Clamp01((Time.time - t0) / 0.15f) * 0.5f);
            yield return null;
            if (InDummy(d, b.Tip(true))) Probe(mp, b);
            Log("  thrust frame: tip speed along the blade " + Vector3.Dot(b.TipVelocity(true), b.Way(true)).ToString("0.00") + ", tip to the dummy " + (d != null ? Vector3.Distance(b.Tip(true), d.Middle).ToString("0.00") : "-") + ", tip in the dummy " + InDummy(d, b.Tip(true)) + ", body moved " + Vector3.Distance(bodyAt, mp.transform.position).ToString("0.00") + ", on the blade " + Blade(1));
        }
        bool thrustTook = Blade(1);
        string how = "thrust";
        if (!thrustTook)
        {
            // the other way in: the blade shot out into them (the first moments out count as a thrust)
            SkewerBlades.TestTrigger[1] = 0f;
            heldDummy = null;
            HoldHand(rh, Raised(), aimed);
            yield return Wait(1.0f);
            HoldDummy(d, rightFollowerAt(mp) + tipFromHand + b.Way(true) * 0.05f);
            yield return Wait(0.4f);
            SkewerBlades.TestTrigger[1] = 1f;
            t0 = Time.time;
            while (Time.time - t0 < 0.6f && !Blade(1)) yield return null;
            how = "shot out";
        }
        heldDummy = null;
        Check(thrustTook, "a thrust of the blade puts the dummy on it");
        Check(Blade(1), "the dummy is on the right blade (" + how + ")");
        Log("the body moved " + Vector3.Distance(bodyAt, mp.transform.position).ToString("0.00") + " m in the stab");
        yield return Wait(0.4f);
        Still("2_on_blade");
        Check(d != null && d.Alive, "the dummy is still alive after the stab (a stab never kills)");
        object heldD = HeldDummy != null ? HeldDummy.GetValue(mp) : null;
        Log("held dummy: " + ((heldD as GillaDummy) == d) + ", along the blade " + b.Along(true).ToString("0.00"));

        // 3. lift it on the blade, then roll the hand right over: it stays where the blade went in and turns
        //    with it (upside down), as in the shipped game
        Transform hold = mp.HoldPoint(true);
        float alongIn = b.Along(true);
        Vector3 inPos = hold != null && d != null ? Quaternion.Inverse(hold.rotation) * (d.head.position - hold.position) : Vector3.zero;
        Quaternion inTurn = hold != null && d != null ? Quaternion.Inverse(hold.rotation) * d.head.rotation : Quaternion.identity;
        Quaternion inBody = hold != null && d != null ? Quaternion.Inverse(hold.rotation) * DummyBody(d) : Quaternion.identity;
        from = handAt[1];
        Quaternion fromTurn = handRot[1];
        Vector3 bladeAxis = b.Way(true);
        t0 = Time.time;
        while (Time.time - t0 < 1.2f)
        {
            float k = Mathf.SmoothStep(0f, 1f, (Time.time - t0) / 1.2f);
            handAt[1] = from + Vector3.up * (k * 0.45f);
            handRot[1] = Quaternion.AngleAxis(170f * k, bladeAxis) * fromTurn;   // rolled over along the blade
            yield return null;
        }
        yield return Wait(0.6f);
        Still("3_lifted");
        Check(Blade(1) && d != null && d.Alive && Vector3.Distance(d.Middle, b.At(true, Mathf.Max(b.Along(true), 0.3f))) < 0.8f, "the dummy rides up on the blade, still alive");
        hold = mp.HoldPoint(true);
        if (hold != null && d != null)
        {
            Vector3 nowPos = Quaternion.Inverse(hold.rotation) * (d.head.position - hold.position);
            float turned = Quaternion.Angle(inTurn, Quaternion.Inverse(hold.rotation) * d.head.rotation);
            Log("on the blade: along " + alongIn.ToString("0.00") + " -> " + b.Along(true).ToString("0.00") + ", head moved "
                + Vector3.Distance(inPos, nowPos).ToString("0.000") + " m and turned " + turned.ToString("0.0") + " deg against the blade; its up is "
                + d.head.up.ToString("0.00"));
            Check(Vector3.Distance(inPos, nowPos) < 0.03f, "it stays fixed to the blade where it went in (its eyes against the blade's point)");
            Quaternion bodyAgainst = Quaternion.Inverse(hold.rotation) * DummyBody(d);
            Log("its body turned " + Quaternion.Angle(inBody, bodyAgainst).ToString("0.0") + " deg against the blade (its head flops: " + turned.ToString("0.0") + " deg)");
            Check(Quaternion.Angle(inBody, bodyAgainst) < 3f, "its body turns with the blade, as it went in");
            Check((DummyBody(d) * Vector3.up).y < 0f, "with the blade rolled over its body's upside down");
        }

        // 4. the left blade out, two quick chops across it
        HoldHand(lh, lh.position);
        SkewerBlades.TestTrigger[0] = 1f;
        yield return Wait(0.8f);
        Vector3 side = Vector3.Cross(Vector3.up, way).normalized;
        Vector3 lRest = handAt[0];
        Log("before the chops: dummy " + (d == null ? "gone" : (d.Alive ? "alive" : "dead")));
        for (int chop = 0; chop < 2 && d != null; chop++)
        {
            Vector3 target = d.Middle + Vector3.up * 0.15f;
            Vector3 lw = b.Way(false);
            Vector3 start = target - side * 0.7f - lw * 0.5f;
            Vector3 end = target + side * 0.7f - lw * 0.5f;
            t0 = Time.time;
            while (Time.time - t0 < 0.4f) { handAt[0] = Vector3.Lerp(handAt[0], start, 0.35f); yield return null; }
            t0 = Time.time;
            while (Time.time - t0 < 0.15f) { handAt[0] = Vector3.Lerp(start, end, (Time.time - t0) / 0.15f); yield return null; }
            yield return Wait(0.45f);
            Still("4_chop" + (chop + 1));
            Log("chop " + (chop + 1) + ": dummy " + (d == null ? "gone" : (d.Alive ? "alive" : "dead")) + ", on the blade " + Blade(1));
        }
        t0 = Time.time;
        while (Time.time - t0 < 0.5f) { handAt[0] = Vector3.Lerp(handAt[0], lRest, 0.2f); yield return null; }
        SkewerBlades.TestTrigger[0] = 0f;

        // 5. the right blade in: off it comes
        yield return Wait(0.8f);
        SkewerBlades.TestTrigger[1] = 0f;
        yield return Wait(1.2f);
        Still("5_blade_in");
        Check(!Blade(1), "with the blade in, nothing's left on it");
        yield return Wait(1.5f);
        hands[0] = hands[1] = null;
    }

    // ---- holding things where the test puts them -----------------------------------------------------

    private readonly Transform[] hands = new Transform[2];
    private readonly Vector3[] handAt = new Vector3[2];
    private readonly Quaternion[] handRot = new Quaternion[2];

    private static Vector3 rightFollowerAt(MonsterPlayer mp)
    {
        FieldInfo fi = typeof(MonsterPlayer).GetField("rightFollower", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Transform tr = fi != null ? fi.GetValue(mp) as Transform : null;
        return tr != null ? tr.position : Vector3.zero;
    }

    // Why a blade that's in the dummy doesn't take it: the SKEWER's own checks, one by one.
    private static void Probe(MonsterPlayer mp, SkewerBlades b)
    {
        const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        MethodInfo into = typeof(MonsterPlayer).GetMethod("Into", NP);
        object[] args = { b, true, null };
        bool found = into != null && (bool)into.Invoke(mp, args);
        string what = "nothing";
        if (args[2] != null)
        {
            object h = args[2];
            System.Type ht = h.GetType();
            object hd = ht.GetField("dummy", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(h);
            object hw = ht.GetField("world", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(h);
            what = "dummy " + (hd != null && !hd.Equals(null)) + " at " + (hw is Vector3 v ? v.ToString("F2") : "-");
        }
        Transform head = typeof(MonsterPlayer).GetField("head", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(mp) as Transform;
        string wall = "no head";
        if (head != null)
        {
            RaycastHit hit;
            wall = Physics.Linecast(head.position, b.Tip(true), out hit, -5893, QueryTriggerInteraction.Ignore)
                ? "walled by " + hit.collider.name + " (layer " + LayerMask.LayerToName(hit.collider.gameObject.layer) + ", " + hit.collider.GetType().Name + ", on " + hit.collider.transform.root.name + ")"
                : "clear";
        }
        object holding = typeof(GillaHands).GetMethod("Holding", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, new object[] { 1 });
        float[] free = typeof(MonsterPlayer).GetField("bladeFreeAt", NP)?.GetValue(mp) as float[];
        bool[] bin = typeof(MonsterPlayer).GetField("bladeIn", NP)?.GetValue(mp) as bool[];
        object worn = typeof(MonsterPlayer).GetField("worn", NP)?.GetValue(mp);
        object wornBlades = worn != null ? worn.GetType().GetProperty("Blades")?.GetValue(worn) : null;
        Log("  probe: kill cam busy " + (KillCam.Local != null && KillCam.Local.Busy) + ", worn " + (worn != null) + ", worn blades same as Mine " + ReferenceEquals(wornBlades, b) +
            ", Current " + MonsterPlayer.Current + ", entry " + (typeof(MonsterPlayer).GetField("entry", NP)?.GetValue(mp) != null) + ", Skewers " + mp.Skewers);
        Log("  probe: Into " + found + " (" + what + "), head to tip " + wall + ", hand holding " + (holding != null) +
            ", blade free at " + (free != null ? free[1].ToString("0.00") : "-") + " (now " + Time.time.ToString("0.00") + "), blade in " + (bin != null && bin[1]) +
            ", out for " + b.OutFor(true).ToString("0.00"));
    }

    private static Quaternion DummyBody(GillaDummy d)
    {
        ApeAvatarDriver drv = d != null ? d.GetComponentInChildren<ApeAvatarDriver>(true) : null;
        return drv != null ? drv.transform.rotation : Quaternion.identity;
    }

    private static bool InDummy(GillaDummy d, Vector3 p)
    {
        if (d == null || d.tearing == null) return false;
        GillaWounds w = GillaWounds.On(d.tearing);
        GoreSection sec; Vector3 world, body, normal; float inside;
        return w != null && w.Surface(p, 0.02f, out sec, out world, out body, out normal, out inside);
    }
    private GillaDummy heldDummy;
    private Vector3 heldDummyAt;

    private void HoldHand(Transform t, Vector3 at)
    {
        HoldHand(t, at, t.rotation);
    }

    private void HoldHand(Transform t, Vector3 at, Quaternion rot)
    {
        int i = t == MonsterPlayer.Local.rightTarget ? 1 : 0;
        hands[i] = t;
        handAt[i] = at;
        handRot[i] = rot;
    }

    private void HoldDummy(GillaDummy d, Vector3 middleAt)
    {
        heldDummy = d;
        heldDummyAt = middleAt;
        Hold();
    }

    private void Hold()
    {
        for (int i = 0; i < 2; i++) if (hands[i] != null) hands[i].SetPositionAndRotation(handAt[i], handRot[i]);
        if (heldDummy != null)
        {
            heldDummy.transform.position += heldDummyAt - heldDummy.Middle;
            foreach (Rigidbody r in heldDummy.GetComponentsInChildren<Rigidbody>())
            {
                if (!r.isKinematic) { r.linearVelocity = Vector3.zero; r.angularVelocity = Vector3.zero; }
            }
        }
    }

    private void Update() { Hold(); }

    private void Still(string name)
    {
        string dir = SessionState.GetString(StillsKey, "");
        if (string.IsNullOrEmpty(dir) || frame == null || !recording) return;
        System.IO.Directory.CreateDirectory(dir);
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), frame.EncodeToPNG());
    }

    private void StartRecording(Vector3 monster, Vector3 dummy)
    {
        string path = SessionState.GetString(OutKey, "");
        if (string.IsNullOrEmpty(path)) { Log("no output path: not recording"); return; }
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        lookAt = (monster + dummy) * 0.5f;
        lookAt.y = dummy.y;
        Vector3 dir = dummy - monster; dir.y = 0f;
        dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        var go = new GameObject("SkewerTest camera");
        DontDestroyOnLoad(go);
        cam = go.AddComponent<Camera>();
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        // a side with a clear view (a wall 2.8 m off in the lobby hid it all): the farthest of these with nothing
        // solid between it and the two of them
        Vector3 camAt = lookAt + side * 1.2f + Vector3.up * 0.5f - dir * 0.4f;
        bool found = false;
        foreach (float far in new[] { 2.8f, 2.2f, 1.7f, 1.3f })
        {
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 c = lookAt + side * (far * sign) + Vector3.up * 0.5f - dir * 0.4f;
                Vector3 from = lookAt + Vector3.up * 0.1f + side * (0.6f * sign);
                if (!Physics.Linecast(from, c, ~0, QueryTriggerInteraction.Ignore) && !Physics.CheckSphere(c, 0.15f, ~0, QueryTriggerInteraction.Ignore))
                {
                    camAt = c;
                    found = true;
                    break;
                }
            }
            if (found) break;
        }
        go.transform.position = camAt;
        go.transform.LookAt(lookAt + Vector3.up * 0.1f);
        rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.enabled = false;   // rendered by hand, once a frame (LateUpdate): batch mode has no end-of-frame
        cam.depth = 50f;
        frame = new Texture2D(W, H, TextureFormat.RGBA32, false);
        var video = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = W,
            height = H,
            includeAlpha = false,
            bitRateMode = VideoBitrateMode.High,
        };
        encoder = new MediaEncoder(path, video);   // video only: no audio track at all
        recording = true;
        Log("recording to " + path);
    }

    private void LateUpdate()
    {
        Hold();
        if (!recording || cam == null || encoder == null) return;
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request))
        {
            RenderPipeline.SubmitRenderRequest(cam, request);
        }
        else
        {
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
        }
        RenderTexture was = RenderTexture.active;
        RenderTexture.active = rt;
        frame.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
        frame.Apply(false);
        RenderTexture.active = was;
        encoder.AddFrame(frame);
        frames++;
    }

    private void StopRecording()
    {
        recording = false;
        if (encoder != null) { encoder.Dispose(); encoder = null; }
        if (cam != null) { cam.targetTexture = null; Destroy(cam.gameObject); }
        if (rt != null) { rt.Release(); Destroy(rt); }
        if (frame != null) Destroy(frame);
    }
}
#endif
