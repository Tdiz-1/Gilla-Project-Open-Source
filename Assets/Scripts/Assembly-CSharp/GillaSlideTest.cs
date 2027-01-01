// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only test (never in a build): does the ape slide like on ice? The desktop controls are paused and the
// two hands are moved as a headset's would be (the locomotion steps itself every frame, as on the Quest): a
// gorilla run along the floor, then both hands planted and held still (you should stop at once), then another
// run and the hands lifted off (the body lands and should stop on the floor). The body's speed is logged as it
// goes ("[SlideTest] ..."). Started by GillaSlide.Run (Assets/Editor/Xmas): offline, audio muted.
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class GillaSlideTest : MonoBehaviour
{
    public const string RunKey = "GillaSlide.run";
    public const string DoneKey = "GillaSlide.done";

    private GorillaLocomotion.Player player;
    private Transform head;
    private Vector3 fwd;
    private Vector3 side;
    private float floorY;
    private float t;
    private int mode;   // 0 hands where they are, 1 running, 2 planted, 3 lifted
    private readonly List<Behaviour> paused = new List<Behaviour>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaSlideTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaSlideTest>();
    }

    private static void Log(string s) { Debug.Log("[SlideTest] " + s); }

    private IEnumerator Start()
    {
        float until = Time.realtimeSinceStartup + 60f;
        while ((GorillaLocomotion.Player.Instance == null || KillCam.Local == null || KillCam.Local.head == null) && Time.realtimeSinceStartup < until) yield return null;
        player = GorillaLocomotion.Player.Instance;
        if (player == null)
        {
            Log("FAIL no player");
            Finish();
            yield break;
        }
        yield return new WaitForSeconds(3f);
        foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
        {
            if (b != null && b.enabled && (b.GetType().Name == "GorillaSim" || b.GetType().Name == "DesktopTestRig")) { b.enabled = false; paused.Add(b); }
        }
        player.steppedByDesktop = false;
        head = player.headCollider.transform;
        Rigidbody rb = player.GetComponent<Rigidbody>();
        Log("rig: rigidbody drag " + rb.linearDamping + ", interpolation " + rb.interpolation + ", body collider material "
            + (player.bodyCollider.sharedMaterial != null ? player.bodyCollider.sharedMaterial.name + " (dyn " + player.bodyCollider.sharedMaterial.dynamicFriction + ")" : "none")
            + ", head collider material " + (player.headCollider.sharedMaterial != null ? player.headCollider.sharedMaterial.name : "none")
            + ", jump x" + player.jumpMultiplier + " max " + player.maxJumpSpeed + " limit " + player.velocityLimit + ", layers " + player.locomotionEnabledLayers.value
            + ", physics step " + Time.fixedDeltaTime + ", simulation " + Physics.simulationMode);

        // somewhere open: the longest clear flat way from here
        RaycastHit hit;
        floorY = Physics.Raycast(head.position, Vector3.down, out hit, 4f, player.locomotionEnabledLayers.value, QueryTriggerInteraction.Ignore) ? hit.point.y : head.position.y - 1f;
        Log("floor " + (hit.collider != null ? hit.collider.name : "-") + " at " + floorY.ToString("0.00") + ", head " + (head.position.y - floorY).ToString("0.00") + " m above it");
        float best = -1f;
        for (int a = 0; a < 16; a++)
        {
            Vector3 d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
            float clear = Physics.Raycast(head.position + Vector3.down * 0.3f, d, out hit, 12f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 12f;
            if (clear > best) { best = clear; fwd = d; }
        }
        side = Vector3.Cross(Vector3.up, fwd);
        Log("running toward " + fwd.ToString("0.00") + " (" + best.ToString("0.0") + " m clear)");

        // 1. run, then plant both hands and hold still
        yield return Run(1.2f);
        mode = 2;
        yield return Speeds("hands planted on the floor, held still", 2f);

        // 2. run, then both hands lifted off
        yield return Run(1.2f);
        mode = 3;
        yield return Speeds("hands lifted off (by your sides, off the floor)", 3f);

        Log("DONE");
        Finish();
    }

    private IEnumerator Run(float seconds)
    {
        mode = 1;
        t = 0f;
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
        Log("ran " + seconds + " s: going " + Flat(player.GetComponent<Rigidbody>().linearVelocity).ToString("0.00") + " m/s (rigidbody), head " + head.position.ToString("0.00"));
    }

    private IEnumerator Speeds(string what, float seconds)
    {
        Vector3 was = head.position;
        Vector3 start = was;
        var sb = new StringBuilder();
        float end = Time.time + seconds;
        float next = Time.time + 0.1f;
        float lastT = Time.time;
        while (Time.time < end)
        {
            yield return null;
            if (Time.time >= next)
            {
                float dt = Time.time - lastT;
                sb.Append(Flat((head.position - was) / Mathf.Max(dt, 1e-4f)).ToString("0.00")).Append(' ');
                was = head.position;
                lastT = Time.time;
                next += 0.1f;
            }
        }
        Vector3 moved = head.position - start; moved.y = 0f;
        Log(what + ": head speed every 0.1 s (m/s): " + sb + "| moved " + moved.magnitude.ToString("0.00") + " m in " + seconds + " s; touching L " + player.IsHandTouching(true) + " R " + player.IsHandTouching(false));
    }

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    // a hand's place: s -1 left / 1 right, z ahead of the head, y above the floor
    private Vector3 Hand(float s, float z, float y)
    {
        Vector3 h = head.position; h.y = floorY;
        return h + side * (0.28f * s) + fwd * z + Vector3.up * y;
    }

    private void Update() { Drive(); }
    private void LateUpdate() { Drive(); }

    private void Drive()
    {
        if (player == null || head == null || mode == 0) return;
        Vector3 l, r;
        if (mode == 1)
        {
            t += Time.deltaTime;
            l = Stride(-1f, t);
            r = Stride(1f, t + 0.25f);
        }
        else if (mode == 2)
        {
            // held still against the body (as a headset's controllers are: they go where the body goes), pressed
            // on the floor
            l = Hand(-1f, 0.25f, -0.03f);
            r = Hand(1f, 0.25f, -0.03f);
        }
        else
        {
            l = Hand(-1f, 0.1f, 0.7f);
            r = Hand(1f, 0.1f, 0.7f);
        }
        player.leftHandTransform.position = l;
        player.rightHandTransform.position = r;
    }

    // one hand of a gorilla run, 0.5 s a stride: on the floor sweeping back for half, then up and forward
    private Vector3 Stride(float s, float time)
    {
        float k = Mathf.Repeat(time / 0.5f, 1f);
        if (k < 0.5f)
        {
            float z = Mathf.Lerp(0.4f, -0.15f, k / 0.5f);
            return Hand(s, z, -0.03f);
        }
        float u = (k - 0.5f) / 0.5f;
        return Hand(s, Mathf.Lerp(-0.15f, 0.4f, u), Mathf.Sin(u * Mathf.PI) * 0.3f + 0.02f);
    }

    private void Finish()
    {
        mode = 0;
        foreach (Behaviour b in paused) if (b != null) b.enabled = true;
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
    }
}
#endif
