// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only test (never in a build): desktop walking (GorillaSim, no headset) started from the Loading scene and
// from Main, each at about 45 and about 120 frames a second. Offline, muted. A virtual keyboard holds W for a few
// seconds and the log says how far the ape got ("[MoveTest] ..."). Changes nothing in the project.
// Menu: Gilla/Tests/Desktop Walk: Loading vs Main. Batch (no -quit, no -nographics): -executeMethod GillaMoveTest.Run
// (optionally -gillaMoveRuns "Loading:120,Main:45").
using System;
using System.Reflection;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class GillaMoveTest
{
    private const string QueueKey = "GillaMoveTest.queue";
    private const string CurKey = "GillaMoveTest.current";
    private const string QuitKey = "GillaMoveTest.quit";
    private const float Settle = 3f;
    private const float Walk = 6f;
    private const float Timeout = 240f;

    // the run in Play (reset by the domain reload that starts each Play)
    private static int phase;
    private static float playAt;
    private static float phaseAt;
    private static float lastTick;
    private static float fps = 60f;
    private static Keyboard kb;
    private static GorillaSim sim;
    private static Vector3 startPos;
    private static int frames0;
    private static int touchFrames;
    private static int sampleFrames;
    private static int lastFrame;
    private static float nextSample;
    private static StringBuilder trace;
    private static bool holdW;
    private static Key heldKey = Key.W;
    private static int leg;
    private static int legFrames;
    private static int legTouch;
    private static Vector3 legStart;
    private static float legAt;
    private static readonly Key[] Legs = { Key.W, Key.S, Key.A, Key.D };
    private static int playerUpdates;
    private static int playerW;
    private static int moving;
    private static FieldInfo isMovingField;

    static GillaMoveTest()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += Changed;
        if (!string.IsNullOrEmpty(SessionState.GetString(CurKey, "")))
        {
            NetworkBootstrap.TestStayOffline = true;
        }
    }

    [MenuItem("Gilla/Tests/Desktop Walk: Loading vs Main (muted, offline)")]
    public static void Menu() { Begin(false); }

    public static void Run() { Begin(true); }

    private static void Begin(bool quit)
    {
        EditorUtility.audioMasterMute = true;
        string q = "Main:45,Main:120,Loading:45,Loading:120";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-gillaMoveRuns") q = args[i + 1];
        }
        SessionState.SetString(QueueKey, q);
        SessionState.SetBool(QuitKey, quit);
        Next();
    }

    private static void Next()
    {
        string q = SessionState.GetString(QueueKey, "");
        if (q.Length == 0)
        {
            SessionState.EraseString(CurKey);
            Debug.Log("[MoveTest] DONE");
            if (SessionState.GetBool(QuitKey, false))
            {
                SessionState.SetBool(QuitKey, false);
                EditorApplication.Exit(0);
            }
            return;
        }
        int c = q.IndexOf(',');
        string cur = c < 0 ? q : q.Substring(0, c);
        SessionState.SetString(QueueKey, c < 0 ? "" : q.Substring(c + 1));
        SessionState.SetString(CurKey, cur);
        string scene = cur.Split(':')[0];
        EditorUtility.audioMasterMute = true;
        EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static void Changed(PlayModeStateChange change)
    {
        string cur = SessionState.GetString(CurKey, "");
        if (cur.Length == 0) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            EditorUtility.audioMasterMute = true;
            string[] parts = cur.Split(':');
            fps = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 60f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.RoundToInt(fps);
            // a copy of the input settings (the project's asset is left alone): keys reach the game without a Game view
            InputSettings s = UnityEngine.Object.Instantiate(InputSystem.settings);
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = s;
            kb = InputSystem.AddDevice<Keyboard>("GillaMoveTestKeyboard");
            Mouse m = InputSystem.AddDevice<Mouse>("GillaMoveTestMouse");
            kb.MakeCurrent();
            m.MakeCurrent();
            holdW = false;
            InputSystem.onAfterUpdate -= AfterUpdate;
            InputSystem.onAfterUpdate += AfterUpdate;
            isMovingField = typeof(GorillaSim).GetField("isMoving", BindingFlags.Instance | BindingFlags.NonPublic);
            StringBuilder devs = new StringBuilder();
            foreach (InputDevice dv in InputSystem.devices) devs.Append(dv.name + (dv.enabled ? "" : "(off)") + " ");
            Debug.Log("[MoveTest] devices: " + devs + "| keyboard.current=" + (Keyboard.current != null ? Keyboard.current.name : "none"));
            phase = 0;
            playAt = Time.realtimeSinceStartup;
            lastTick = playAt;
            trace = new StringBuilder();
            Debug.Log("[MoveTest] run " + cur + ": Play started");
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            InputSystem.onAfterUpdate -= AfterUpdate;
            holdW = false;
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += Next;
        }
    }

    // In the game's own input update (not the editor's): W held straight in the game's input state, and counted.
    private static void AfterUpdate()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic || kb == null) return;
        if (Keyboard.current != kb) kb.MakeCurrent();
        if (holdW && !kb[heldKey].isPressed) InputState.Change(kb, new KeyboardState(heldKey));
        if (!holdW && kb.anyKey.isPressed) InputState.Change(kb, new KeyboardState());
        if (!holdW) return;
        playerUpdates++;
        if (kb[heldKey].isPressed) playerW++;
        if (sim != null && isMovingField != null && (bool)isMovingField.GetValue(sim)) moving++;
    }

    // What's around the player: the floor under it, anything in front (each way it'll walk), what the head touches.
    private static void Look(GorillaLocomotion.Player p, string cur)
    {
        Vector3 head = p.headCollider.transform.position;
        StringBuilder b = new StringBuilder("[MoveTest] run " + cur + ": around head " + head.ToString("F2"));
        RaycastHit hit;
        if (Physics.Raycast(head, Vector3.down, out hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            b.Append(" | floor " + Path(hit.collider.transform) + " at " + hit.distance.ToString("0.00") + " m, layer " + LayerMask.LayerToName(hit.collider.gameObject.layer));
        Vector3[] dirs = { sim.cameraTransform.forward, -sim.cameraTransform.forward, -sim.cameraTransform.right, sim.cameraTransform.right };
        string[] names = { "W", "S", "A", "D" };
        for (int i = 0; i < 4; i++)
        {
            Vector3 d = dirs[i]; d.y = 0f; d.Normalize();
            foreach (float h in new[] { -1.0f, -0.5f, 0f })
            {
                if (Physics.Raycast(head + Vector3.up * h, d, out hit, 2f, ~0, QueryTriggerInteraction.Ignore))
                    b.Append(" | " + names[i] + "@" + h.ToString("0.0") + " " + Path(hit.collider.transform) + " " + hit.distance.ToString("0.00") + "m L" + hit.collider.gameObject.layer);
            }
        }
        Collider[] inside = Physics.OverlapSphere(head, p.headCollider.radius * 1.2f, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in inside)
            if (!c.transform.IsChildOf(p.transform)) b.Append(" | head touches " + Path(c.transform) + " L" + c.gameObject.layer);
        Debug.Log(b.ToString());
    }

    // What the ape's own colliders are resting on or pressed against (not its own parts).
    private static void Under(GorillaLocomotion.Player p, string cur)
    {
        StringBuilder b = new StringBuilder("[MoveTest] run " + cur + ": under/against");
        Rigidbody rb = p.GetComponent<Rigidbody>();
        b.Append(" sleeping=" + (rb != null && rb.IsSleeping()));
        foreach (Collider own in p.GetComponentsInChildren<Collider>())
        {
            if (!own.enabled || own.isTrigger) continue;
            Bounds bo = own.bounds;
            Collider[] near = Physics.OverlapBox(bo.center, bo.extents + Vector3.one * 0.03f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider c in near)
            {
                if (c.transform.IsChildOf(p.transform) || c.attachedRigidbody == rb) continue;
                b.Append(" | " + own.name + " ~ " + Path(c.transform) + " L" + c.gameObject.layer + " top " + c.bounds.max.y.ToString("0.00"));
            }
        }
        RaycastHit[] downs = Physics.RaycastAll(p.headCollider.transform.position, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(downs, (x, y) => x.distance.CompareTo(y.distance));
        foreach (RaycastHit h in downs)
        {
            if (h.collider.transform.IsChildOf(p.transform)) continue;
            b.Append(" | below head: " + Path(h.collider.transform) + " at " + h.distance.ToString("0.00") + " m (y " + h.point.y.ToString("0.00") + ")");
            break;
        }
        b.Append(" | body y " + p.transform.position.y.ToString("0.00") + ", head y " + p.headCollider.transform.position.y.ToString("0.00"));
        Debug.Log(b.ToString());
    }

    private static string Path(Transform t)
    {
        string s = t.name;
        for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || SessionState.GetString(CurKey, "").Length == 0 || trace == null) return;
        float now = Time.realtimeSinceStartup;
        // frame limiter (the editor has no Game view in batch, so targetFrameRate alone may not hold)
        float wait = 1f / fps - (now - lastTick);
        if (wait > 0.0005f) Thread.Sleep(Mathf.RoundToInt(wait * 1000f));
        now = Time.realtimeSinceStartup;
        lastTick = now;
        string cur = SessionState.GetString(CurKey, "");
        if (now - playAt > Timeout)
        {
            Debug.LogError("[MoveTest] run " + cur + ": FAIL the desktop controls never came on (scene " + SceneManager.GetActiveScene().name + ")");
            phase = 9;
            trace = null;
            EditorApplication.ExitPlaymode();
            return;
        }
        if (phase == 0)
        {
            if (SceneManager.GetActiveScene().name != "Main" || !GorillaSim.DesktopOn) return;
            sim = UnityEngine.Object.FindAnyObjectByType<GorillaSim>();
            if (sim == null || sim.GorillaPlayer == null) return;
            phase = 1;
            phaseAt = now;
            Debug.Log("[MoveTest] run " + cur + ": desktop controls on after " + (now - playAt).ToString("0.0") + " s");
            return;
        }
        GorillaLocomotion.Player p = sim != null ? sim.GorillaPlayer : null;
        if (p == null)
        {
            Debug.LogError("[MoveTest] run " + cur + ": FAIL the player went away");
            trace = null;
            EditorApplication.ExitPlaymode();
            return;
        }
        if (phase == 1)
        {
            if (now - phaseAt < Settle) return;
            phase = 2;
            phaseAt = now;
            startPos = p.transform.position;
            frames0 = Time.frameCount;
            touchFrames = 0;
            sampleFrames = 0;
            lastFrame = Time.frameCount;
            nextSample = now + 0.5f;
            Rigidbody rb = p.GetComponent<Rigidbody>();
            DesktopTestRig old = p.GetComponent<DesktopTestRig>();
            Debug.Log("[MoveTest] run " + cur + ": state player.enabled=" + p.enabled + " disableMovement=" + p.disableMovement
                + " rb kinematic=" + (rb != null && rb.isKinematic) + " interp=" + (rb != null ? rb.interpolation.ToString() : "-")
                + " constraints=" + (rb != null ? rb.constraints.ToString() : "-") + " gravity=" + (rb != null && rb.useGravity)
                + " detect=" + (rb != null && rb.detectCollisions) + " vel=" + (rb != null ? rb.linearVelocity.ToString("F2") : "-")
                + " scale=" + p.transform.lossyScale.ToString("F2") + " timeScale=" + Time.timeScale + " fixedDt=" + Time.fixedDeltaTime
                + " freecam=" + GillaFreecam.On + " killcamBusy=" + (KillCam.Local != null && KillCam.Local.Busy)
                + " oldRig=" + (old != null ? old.enabled.ToString() : "none") + " sim.enabled=" + sim.enabled
                + " stepSpeed=" + sim.stepSpeed + " handMoveSpeed=" + sim.handMoveSpeed
                + " layers=" + p.locomotionEnabledLayers.value + " pos=" + startPos.ToString("F2")
                + " camFwd=" + sim.cameraTransform.forward.ToString("F2"));
            playerUpdates = 0;
            playerW = 0;
            moving = 0;
            leg = 0;
            legFrames = 0;
            legTouch = 0;
            heldKey = Legs[0];
            legStart = startPos;
            legAt = now;
            holdW = true;
            Look(p, cur);
            return;
        }
        if (phase == 2)
        {
            if (Time.frameCount != lastFrame)
            {
                lastFrame = Time.frameCount;
                sampleFrames++;
                if (p.wasLeftHandTouching || p.wasRightHandTouching) touchFrames++;
            }
            if (now >= nextSample)
            {
                nextSample += 0.5f;
                Vector3 d = p.transform.position - startPos;
                trace.Append(" | t" + (now - phaseAt).ToString("0.0") + " flat " + new Vector2(d.x, d.z).magnitude.ToString("0.00")
                    + " y " + d.y.ToString("+0.00;-0.00") + " W " + playerW + "/" + playerUpdates + " moving " + moving
                    + " L=" + Vector3.Distance(p.leftHandTransform.position, p.transform.position).ToString("0.00"));
            }
            if (now - legAt >= Walk / 2f)
            {
                Vector3 dl = p.transform.position - legStart;
                Debug.Log("[MoveTest] run " + cur + ": leg " + heldKey + " moved (" + dl.x.ToString("0.00") + ", " + dl.y.ToString("0.00") + ", " + dl.z.ToString("0.00") + ") in " + (now - legAt).ToString("0.0") + " s, touching " + (sampleFrames - legFrames > 0 ? 100 * (touchFrames - legTouch) / (sampleFrames - legFrames) : 0) + "%, now at " + p.transform.position.ToString("F2") + " hands L " + p.leftHandTransform.position.ToString("F2") + " R " + p.rightHandTransform.position.ToString("F2") + " vel " + p.GetComponent<Rigidbody>().linearVelocity.ToString("F2"));
                legFrames = sampleFrames;
                legTouch = touchFrames;
                Under(p, cur);
                leg++;
                if (leg < Legs.Length)
                {
                    heldKey = Legs[leg];
                    legStart = p.transform.position;
                    legAt = now;
                    return;
                }
            }
            else return;
            holdW = false;
            Vector3 moved = p.transform.position - startPos;
            float secs = now - phaseAt;
            int n = Time.frameCount - frames0;
            Debug.Log("[MoveTest] run " + cur + ": RESULT walked " + new Vector2(moved.x, moved.z).magnitude.ToString("0.00") + " m flat in "
                + secs.ToString("0.0") + " s (" + (new Vector2(moved.x, moved.z).magnitude / secs).ToString("0.00") + " m/s), height "
                + moved.y.ToString("+0.00;-0.00") + " m, " + (n / secs).ToString("0") + " fps, a hand touching "
                + (sampleFrames > 0 ? (100 * touchFrames / sampleFrames) : 0) + "% of frames");
            Debug.Log("[MoveTest] run " + cur + ": trace" + trace);
            phase = 3;
            trace = null;
            EditorApplication.ExitPlaymode();
        }
    }
}
