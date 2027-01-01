// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: part of GillaLivCamera (split across partial files).
// This part: the lens following what it films (LateUpdate), the lens's own HUD pass (LensHud), and
// going live through LIV's own account flow (check -> login code -> pick where -> stream).
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Liv.Lck;
using Liv.Lck.Core;
using Liv.Lck.DependencyInjection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public partial class GillaLivCamera
{
    // ---------------------------------------------------------------- the lens

    // Puts the lens where the mode films from, every frame after the rig has moved: its look copied
    // from your eyes' camera (layers, clip planes, clear, post-processing).
    private void LateUpdate()
    {
        if (lens == null) return;
        if (!awake && !recNow) return;
        Camera main = Camera.main;
        if (main == null) return;
        Camera cam = lens.Cam;
        if (firstPersonLayer == -2)
        {
            firstPersonLayer = LayerMask.NameToLayer("FirstPerson");
            mirrorOnlyLayer = LayerMask.NameToLayer("MirrorOnly");
            rigLayer = LayerMask.NameToLayer("PlayerRig");
        }
        int fp = firstPersonLayer;
        int mo = mirrorOnlyLayer;
        int rig = rigLayer;
        if (main != eyesCam)
        {
            eyesCam = main;
            eyesData = null;
            main.TryGetComponent<UniversalAdditionalCameraData>(out eyesData);
        }
        bool post = eyesData != null && eyesData.renderPostProcessing;
        if (lens.Data != null && lens.Data.renderPostProcessing != post) lens.Data.renderPostProcessing = post;

        int mask = main.cullingMask & ~(1 << 30);
        if (mode != Mode.FirstPerson)
        {
            // Not your eyes: it sees what a mirror sees (you, not your first-person bits or your rig).
            mask |= mo < 0 ? 0 : 1 << mo;
            mask &= fp < 0 ? -1 : ~(1 << fp);
            mask &= rig < 0 ? -1 : ~(1 << rig);
        }
        cam.cullingMask = mask;
        cam.fieldOfView = LensFov();
        cam.nearClipPlane = mode == Mode.Selfie ? 0.02f : 0.05f;
        cam.farClipPlane = Mathf.Max(main.farClipPlane, 50f);
        cam.clearFlags = main.clearFlags;
        cam.backgroundColor = main.backgroundColor;

        Vector3 eye = main.transform.position;
        float scale = Mathf.Max(1f, main.transform.lossyScale.y);
        float dt = Time.unscaledDeltaTime;
        Vector3 pos;
        Quaternion rot;
        int smoothing;
        if (mode == Mode.FirstPerson)
        {
            Vector3 fwd = main.transform.forward;
            rot = main.transform.rotation;
            smoothing = smooth[1];
            pos = eye + fwd * 0.05f * scale;
        }
        else if (mode == Mode.Selfie)
        {
            Transform eyeAt = selfieBack ? lensEye : selfieEye;
            Transform aimAt = selfieBack ? lensAim : selfieAim;
            pos = eyeAt != null ? eyeAt.position : transform.position;
            Vector3 up = upMark != null ? upMark.position - transform.position : transform.up;
            Vector3 look = eyeAt != null && aimAt != null ? aimAt.position - eyeAt.position : transform.forward;
            rot = Quaternion.LookRotation(look, up);
            smoothing = smooth[0];
        }
        else
        {
            // Third person: behind you (or, flipped, in front looking back), a little above, kept out of
            // walls by a sphere cast.
            Vector3 flat = Vector3.ProjectOnPlane(main.transform.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.ProjectOnPlane(main.transform.up, Vector3.up);
            flat = flat.normalized;
            Vector3 back = thirdFront ? flat : -flat;
            Vector3 dir = Quaternion.AngleAxis(-25f, Vector3.Cross(Vector3.up, back)) * back;
            Vector3 off = dir * distance * scale;
            if (lensPlaced) off = Vector3.Slerp(thirdOffset, off, 1f - Mathf.Exp(dt / -0.15f));
            thirdOffset = off;
            float reach = thirdOffset.magnitude;
            if (reach > 0.0001f) dir = thirdOffset / reach;
            int solid = Solid();
            RaycastHit hit;
            bool blocked = Physics.SphereCast(eye, 0.12f, dir, out hit, reach, solid, QueryTriggerInteraction.Ignore);
            float far = blocked ? Mathf.Max(hit.distance - 0.05f, 0.3f) : reach;
            pos = eye + dir * far;
            rot = Quaternion.LookRotation(eye - pos, Vector3.up);
            Place(pos, rot);
            return;
        }
        if (lensPlaced)
        {
            float k = smoothing * 0.05f;
            if (k > 0f) rot = Quaternion.Slerp(lensRot, rot, 1f - Mathf.Exp(-dt / k));
        }
        Place(pos, rot);
    }

    // The end of LateUpdate (one tail in the build): the lens goes there.
    private void Place(Vector3 pos, Quaternion rot)
    {
        lensRot = rot;
        lensPos = pos;
        lensPlaced = true;
        lens.transform.SetPositionAndRotation(lensPos, lensRot);
    }

    // The mode's field of view; standing up (portrait) it's the same width turned on its side.
    public float LensFov()
    {
        float v = fov[(int)mode];
        if (!portrait) return v;
        float aspect = 1.777778f;
        if (seen != null && seen.width >= 1 && seen.height >= 1)
        {
            aspect = (float)Mathf.Max(seen.width, seen.height) / Mathf.Min(seen.width, seen.height);
        }
        return Camera.VerticalToHorizontalFieldOfView(v, aspect);
    }

    // What the third-person lens keeps out of: everything but you, your buttons, the apes and Ignore Raycast.
    private static int Solid()
    {
        if (solidMask != 0) return solidMask;
        string[] not = new string[] { "PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes" };
        int mask = ~4;
        for (int i = 0; i < not.Length; i++)
        {
            int layer = LayerMask.NameToLayer(not[i]);
            mask &= layer < 0 ? -1 : ~(1 << layer);
        }
        solidMask = mask;
        return mask;
    }

    // ---------------------------------------------------------------- the lens's own HUD

    // The lens's own pass: the pinned renderers (head-locked things) drawn into LIV's picture after
    // the transparents, each where it would be before the lens if the lens were your head.
    private sealed class LensHud : ScriptableRenderPass
    {
        private readonly List<Draw> draws = new List<Draw>();
        private int count;
        public static int Drawn;

        private sealed class Draw
        {
            public Mesh mesh;
            public Material material;
            public Matrix4x4 at;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        }

        private sealed class PassData
        {
            public List<Draw> draws;
            public int count;
        }

        public LensHud()
        {
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        public bool Gather(Transform lens, List<Renderer> from)
        {
            count = 0;
            for (int i = from.Count - 1; i >= 0; i--)
            {
                Renderer r = from[i];
                if (r == null)
                {
                    from.RemoveAt(i);
                    continue;
                }
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.sharedMaterial == null) continue;
                if (!r.TryGetComponent<MeshFilter>(out MeshFilter mf)) continue;
                if (mf.sharedMesh == null) continue;
                if (count == draws.Count) draws.Add(new Draw());
                Draw d = draws[count++];
                Transform t = r.transform;
                d.mesh = mf.sharedMesh;
                d.material = r.sharedMaterial;
                d.at = lens.localToWorldMatrix * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                r.GetPropertyBlock(d.block);
            }
            return count > 0;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (count == 0) return;
            UniversalResourceData res = frameData.Get<UniversalResourceData>();
            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>("GillaLivHud", out PassData data))
            {
                data.draws = draws;
                data.count = count;
                builder.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData p, RasterGraphContext ctx) =>
                {
                    for (int i = 0; i < p.count; i++)
                    {
                        Draw d = p.draws[i];
                        ctx.cmd.DrawMesh(d.mesh, d.at, d.material, 0, 0, d.block);
                    }
                    Drawn += p.count;
                });
            }
        }
    }

    // ---------------------------------------------------------------- going live (LIV's account flow)

    // LIV's account services (logging in, where to stream), from LIV's container once LIV runs.
    private ILckCore Core()
    {
        if (CoreForTest != null) return CoreForTest;
        if (core != null) return core;
        if (service == null) return core;
        try
        {
            core = LckDiContainer.Instance.GetService<ILckCore>();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaLivCamera] no LIV core for streaming: " + e.Message);
        }
        return core;
    }

    private string StreamTime()
    {
        if (!streamNow) return "";
        if (LiveForTest.HasValue)
        {
            float t = Time.unscaledTime - liveSince;
            if (t < 0f) t = 0f;
            return Seconds(TimeSpan.FromSeconds(t));
        }
        ILckService s = service;
        if (s == null) return "";
        return Seconds(s.GetStreamDuration().Result);
    }

    // STREAM: ends a stream, goes live once set up, cancels a setup under way, or starts one.
    private void StreamPressed()
    {
        if (Service() == null)
        {
            Say(trouble ?? "LIV ISN'T RUNNING", Orange, 2.5f);
            return;
        }
        if (streamNow)
        {
            if (LiveForTest.HasValue)
            {
                LiveForTest = false;
                return;
            }
            LckResult r = service.StopStreaming();
            if (r.Success) return;
            Say("CAN'T END IT NOW", Orange, 2.5f);
            return;
        }
        if (recNow || Recording)
        {
            Say("STOP RECORDING FIRST", Orange, 2f);
            return;
        }
        if (Starting)
        {
            Say("STARTING...", Orange, 1.5f);
            return;
        }
        StreamStep at = streamStep;
        if (at == StreamStep.Checking || at == StreamStep.Code || at == StreamStep.Pick)
        {
            StopSetup(true);
            Step(StreamStep.Off);
        }
        else
        {
            CancellationToken stop = Fresh(true);
            if (at == StreamStep.Ready) GoLive(stop);
            else CheckStream(stop);
        }
        dirty = true;
    }

    // A new run of the setup's polling (the last one stops); wanted: it comes back after a pause.
    private CancellationToken Fresh(bool wanted)
    {
        StopSetup(true);
        setupWanted = wanted;
        setupStop = new CancellationTokenSource();
        return setupStop.Token;
    }

    // Stops the polling; forget: and it isn't wanted back after a pause.
    private void StopSetup(bool forget = true)
    {
        if (setupStop != null)
        {
            setupStop.Cancel();
            setupStop.Dispose();
            setupStop = null;
        }
        if (forget) setupWanted = false;
    }

    // A pause, or the headset lying still: the polling stops, and is still wanted after.
    private void PauseSetup()
    {
        StopSetup(false);
    }

    private void ResumeSetup()
    {
        if (!setupWanted || setupStop != null || streamNow) return;
        CheckStream(Fresh(true));
    }

    // Waits; false if the setup was stopped meanwhile.
    private static async Task<bool> Wait(int ms, CancellationToken stop)
    {
        try
        {
            await Task.Delay(ms, stop);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        return !stop.IsCancellationRequested;
    }

    // As LIV's GetCurrentState: logged in and set up -> ready; logged in -> wait for the pick; not -> a code.
    private async Task CheckStream(CancellationToken stop)
    {
        try
        {
            Step(StreamStep.Checking);
            ILckCore c = Core();
            if (c == null)
            {
                StreamFailed(CoreError.InternalError, "no core");
                return;
            }
            Result<bool> r = await c.HasUserConfiguredStreaming();
            if (stop.IsCancellationRequested) return;
            if (r.IsOk)
            {
                if (r.Ok) SetUp();
                else await WaitForPick(stop);
            }
            else if (r.Err == CoreError.UserNotLoggedIn)
            {
                await ShowCode(stop);
            }
            else
            {
                await StreamFailedFrom(r.Err, r.Message);
            }
        }
        catch (Exception e) when (!(e is OperationCanceledException))
        {
            Debug.LogWarning("[GillaLivCamera] streaming: " + e.Message);
            StreamFailed(CoreError.InternalError, e.Message);
        }
    }

    // As LIV's ShowCodeState: a login code to enter in LIV Hub ("ABC-DEF"), asked for again every 3 s
    // while LIV's server is down.
    private async Task ShowCode(CancellationToken stop)
    {
        streamCode = "...";
        Step(StreamStep.Code);
        ILckCore c = Core();
        int refused = 0;
        while (!stop.IsCancellationRequested)
        {
            Result<string> r = await c.StartLoginAttemptAsync();
            if (stop.IsCancellationRequested) return;
            if (r.IsOk && !string.IsNullOrEmpty(r.Ok))
            {
                livDown = false;
                string code = r.Ok;
                if (code.Length > 3) code = code.Insert(3, "-");
                streamCode = code;
                dirty = true;
                await WaitForLogin(stop);
                return;
            }
            if (!r.IsOk && r.Err == CoreError.StreamingProviderError)
            {
                refused++;
                if (refused >= 3 && !livDown)
                {
                    livDown = true;
                    dirty = true;
                    Debug.LogWarning("[GillaLivCamera] LIV's server refused a code " + refused.ToString() + " times in a row (" + r.Message + "): its panel says it's on LIV's side");
                }
            }
            else
            {
                refused = 0;
            }
            if (!r.IsOk)
            {
                CoreError? e = r.Err;
                if (e != CoreError.UserNotLoggedIn && e != CoreError.StreamingProviderError)
                {
                    if (e == CoreError.LoginAttemptExpired)
                    {
                        Expired();
                        return;
                    }
                    await StreamFailedFrom(r.Err, r.Message);
                    return;
                }
            }
            if (!await Wait(3000, stop)) return;
        }
    }

    // As LIV's WaitForUserToPairTablet: till the code's been entered (15 minutes at most).
    private async Task WaitForLogin(CancellationToken stop)
    {
        ILckCore c = Core();
        float since = Time.realtimeSinceStartup;
        int inside = 0;
        while (true)
        {
            if (!await Wait(2500, stop)) return;
            if (Time.realtimeSinceStartup - since > 900f)
            {
                Expired();
                return;
            }
            Result<bool> r = await c.CheckLoginCompletedAsync();
            if (stop.IsCancellationRequested) return;
            if (r.IsOk)
            {
                inside = 0;
                if (!r.Ok) continue;
                streamCode = null;
                await WaitForPick(stop);
                return;
            }
            CoreError? e = r.Err;
            if (e == CoreError.UserNotLoggedIn || e == CoreError.StreamingProviderError)
            {
                inside = 0;
                continue;
            }
            if (e == CoreError.InternalError)
            {
                // LIV's server hiccups now and then: the third in a row ends the code.
                if (++inside < 3) continue;
                Expired();
                return;
            }
            if (e == CoreError.LoginAttemptExpired)
            {
                Expired();
                return;
            }
            await StreamFailedFrom(r.Err, r.Message);
            return;
        }
    }

    // As LIV's WaitingForConfigureState: logged in, till the user's picked where to stream in LIV Hub.
    private async Task WaitForPick(CancellationToken stop)
    {
        Step(StreamStep.Pick);
        ILckCore c = Core();
        while (!stop.IsCancellationRequested)
        {
            Result<bool> r = await c.HasUserConfiguredStreaming();
            if (stop.IsCancellationRequested) return;
            if (r.IsOk)
            {
                if (r.Ok)
                {
                    SetUp();
                    return;
                }
                if (!await Wait(2500, stop)) return;
                continue;
            }
            if (r.Err == CoreError.UserNotLoggedIn)
            {
                await ShowCode(stop);
                return;
            }
            await StreamFailedFrom(r.Err, r.Message);
            return;
        }
    }

    // Set up: STREAM goes live now.
    private void SetUp()
    {
        setupWanted = false;
        Step(StreamStep.Ready);
        Say("SET UP! PRESS GO LIVE", Lime, 3f);
    }

    // As LIV's StartStreamIfNoLivHubChanges: still set up? then LIV goes live.
    private async Task GoLive(CancellationToken stop)
    {
        try
        {
            ILckCore c = Core();
            Result<bool> r = c != null ? await c.HasUserConfiguredStreaming() : null;
            if (stop.IsCancellationRequested) return;
            if (r == null || (r.IsOk && !r.Ok) || (!r.IsOk && r.Err == CoreError.UserNotLoggedIn))
            {
                await CheckStream(stop);
                return;
            }
            if (!r.IsOk)
            {
                await StreamFailedFrom(r.Err, r.Message);
                return;
            }
            setupWanted = false;
            if (Recording || Starting)
            {
                Say("STOP RECORDING FIRST", Orange, 2f);
                return;
            }
            if (LiveForTest.HasValue)
            {
                LiveForTest = true;
                liveSince = Time.unscaledTime;
                Step(StreamStep.Live);
                Say("YOU'RE LIVE", Red, 2.5f);
                return;
            }
            if (!CanRecordHere)
            {
                Say("CAN'T STREAM ON " + SystemInfo.graphicsDeviceType.ToString().ToUpperInvariant(), Orange, 3f);
                return;
            }
            LckResult started = service.StartStreaming();
            if (started.Success) Say("GOING LIVE...", Lime, 4f);
            else StartFailed(started.Message);
        }
        catch (Exception e) when (!(e is OperationCanceledException))
        {
            Debug.LogWarning("[GillaLivCamera] streaming: " + e.Message);
            StreamFailed(CoreError.InternalError, e.Message);
        }
    }

    // From LIV (any thread): handled on the main thread.
    private void StreamStarted(LckResult r)
    {
        Later(() =>
        {
            if (r.Success)
            {
                Step(StreamStep.Live);
                Sound(startSound);
                Say("YOU'RE LIVE", Red, 2.5f);
            }
            else
            {
                StartFailed(r.Message);
            }
        });
    }

    // Going live didn't happen: why, and what to do about it, on the steps' page.
    private void StartFailed(string message)
    {
        string last = null;
        try
        {
            ILckCore c = Core();
            last = c != null ? c.GetLastStreamingError() : null;
        }
        catch (Exception)
        {
            last = null;
        }
        Debug.LogWarning("[GillaLivCamera] the stream didn't start: " + message + (string.IsNullOrEmpty(last) ? "" : " (" + last + ")"));
        (string words, string hint) said = StartTrouble(message);
        streamTrouble = said.words;
        streamHint = said.hint;
        streamDetail = LivWords(string.IsNullOrEmpty(last) ? message : last);
        setupWanted = false;
        streamStep = StreamStep.Trouble;
        streamCode = null;
        dirty = true;
    }

    // What to say when going live fails (LIV's native streamer's messages), and what to do about it.
    public static (string, string) StartTrouble(string message)
    {
        string m = (message ?? "").ToLowerInvariant();
        if (m.Contains("start native streamer")) return ("COULDN'T REACH YOUR STREAM", "CAN YOUR CHANNEL GO LIVE?");
        if (m.Contains("create native streamer") || m.Contains("callback")) return ("STREAMING WON'T START HERE", "RESTART GILLA, THEN TRY AGAIN");
        if (m.Contains("already started")) return ("IT'S STREAMING ALREADY", "PRESS STREAM TO TRY AGAIN");
        if (m.Contains("encod")) return ("THE CAMERA WAS BUSY", "WAIT A MOMENT, THEN TRY AGAIN");
        return ("STREAM DIDN'T START", "PRESS STREAM TO TRY AGAIN");
    }

    // Scrub: any word with a digit in it longer than 7 characters becomes "#"; at most 80 characters.
    private static string Scrub(string weight)
    {
        if (string.IsNullOrEmpty(weight)) return "";
        string s = Regex.Replace(weight, "[A-Za-z0-9_\\-+/=.:]*[0-9][A-Za-z0-9_\\-+/=.:]*", cue => cue.Value.Length > 7 ? "#" : cue.Value);
        return s.Length > 80 ? s.Substring(0, 80) : s;
    }

    // A message of LIV's, fit for the screen: scrubbed (Scrub), capitals, the
    // screen font's characters only, single spaces, 24 characters at most.
    public static string LivWords(string s)
    {
        if (string.IsNullOrEmpty(s)) return null; // RECOVERY: unsure — the build returns null here (not "")
        string up = Scrub(s).ToUpperInvariant();
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < up.Length; i++)
        {
            char ch = up[i];
            bool keep = (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9');
            if (!keep && " .,:'()-#?!/".IndexOf(ch) < 0) ch = ' ';
            sb.Append(ch);
        }
        string t = Regex.Replace(sb.ToString(), " +", " ").Trim();
        if (t.Length == 0) return null;
        if (t.Length < 25) return t;
        return t.Substring(0, 23).TrimEnd() + ".";
    }

    private void StreamStopped(LckResult r)
    {
        Later(() =>
        {
            if (streamStep == StreamStep.Live) Step(StreamStep.Ready);
            Say(r.Success ? "STREAM ENDED" : "STREAM STOPPED", Orange, 2.5f);
            if (!r.Success) Debug.LogWarning("[GillaLivCamera] the stream stopped: " + r.Message);
        });
    }

    // From LIV's mediator. Quitting or pausing stops a recording at once (so LIV can finish its file);
    // the rest waits for the main thread: a pause ends a stream and pauses the setup's polling, a
    // resume (or the headset worn again) picks it up, the headset lying still pauses it.
    private void Lifecycle(LckMonoBehaviourMediator.ApplicationLifecycleEventType e)
    {
        if ((e == LckMonoBehaviourMediator.ApplicationLifecycleEventType.Quit || e == LckMonoBehaviourMediator.ApplicationLifecycleEventType.Pause) && Recording)
        {
            StopForAway(e == LckMonoBehaviourMediator.ApplicationLifecycleEventType.Quit);
        }
        Later(() =>
        {
            switch (e)
            {
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.Pause:
                    PauseSetup();
                    if (Streaming && !LiveForTest.HasValue)
                    {
                        service.StopStreaming();
                        Say("STREAM ENDED: PAUSED", Orange, 3f);
                    }
                    break;
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.Resume:
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.HMDActive:
                    if (awake) ResumeSetup();
                    if (awayWords != null) Say(awayWords, Orange, 4f);
                    break;
                case LckMonoBehaviourMediator.ApplicationLifecycleEventType.HMDIdle:
                    PauseSetup();
                    break;
            }
        });
    }

    // The game's closing or pausing while it records: the recording stops so LIV can still finish the
    // file; closing, it waits (2.5 s at most) for the gallery to take the video.
    private void StopForAway(bool quitting)
    {
        const int handOffMs = 2500;
        int before = GillaGallery.HandedOff;
        if (StopForTest != null)
        {
            if (!StopForTest()) return;
        }
        else
        {
            if (service == null) return;
            LckResult r = service.StopRecording();
            if (!r.Success)
            {
                Debug.LogWarning("[GillaLivCamera] the game's " + (quitting ? "closing" : "pausing") + " and LIV wouldn't stop the recording: " + r.Message);
                return;
            }
        }
        SavingNow();
        awayWords = "PAUSED: SAVING THE VIDEO";
        Debug.Log("[GillaLivCamera] the game's " + (quitting ? "closing" : "pausing") + ": the recording stopped, so LIV finishes its file now");
        if (quitting && StopForTest == null && !GillaGallery.WaitForHandOff(before, handOffMs))
        {
            Debug.LogWarning("[GillaLivCamera] closing: the recording wasn't handed to the gallery within " + handOffMs.ToString() + " ms; the next start puts it there");
        }
    }

    // The login code ran out before it was entered.
    private void Expired()
    {
        StreamFailed(CoreError.LoginAttemptExpired, null);
    }

    // LIV's account services said no: how long LIV wants us to wait, if it's busy, then the trouble page.
    private async Task StreamFailedFrom(CoreError? e, string message)
    {
        float wait = -1f;
        if (e == CoreError.RateLimiterBackoff)
        {
            Result<float> left = await Core().GetRemainingBackoffTimeSeconds();
            if (left.IsOk) wait = left.Ok;
        }
        StreamFailed(e, message, wait);
    }

    // The steps' page says what went wrong and what to do (STREAM starts again from the top).
    private void StreamFailed(CoreError? e, string message, float wait = -1)
    {
        setupWanted = false;
        string words;
        string hint;
        if (!e.HasValue)
        {
            words = "SOMETHING WENT WRONG";
            hint = "PRESS STREAM TO TRY AGAIN";
        }
        else
        {
            switch (e.Value)
            {
                case CoreError.MissingTrackingId:
                case CoreError.InvalidTrackingId:
                    words = "STREAMING ISN'T SET UP FOR GILLA";
                    hint = "SORRY, IT CAN'T STREAM YET";
                    break;
                case CoreError.ServiceUnavailable:
                    words = "LIV'S SERVERS AREN'T ANSWERING";
                    hint = "TRY AGAIN SOON";
                    break;
                case CoreError.RateLimiterBackoff:
                    words = "TOO MANY TRIES";
                    hint = wait > 0f ? "TRY AGAIN IN " + ((int)Math.Ceiling(wait)).ToString() + " S" : "TRY AGAIN IN A MINUTE";
                    break;
                case CoreError.LoginAttemptExpired:
                    words = "THE CODE RAN OUT";
                    hint = "PRESS STREAM FOR A NEW ONE";
                    break;
                default:
                    words = "SOMETHING WENT WRONG";
                    hint = "PRESS STREAM TO TRY AGAIN";
                    break;
            }
        }
        streamTrouble = words;
        streamHint = hint;
        if (e != CoreError.LoginAttemptExpired)
        {
            Debug.LogWarning(string.Format("[GillaLivCamera] streaming: {0} {1}", e, message));
        }
        streamStep = StreamStep.Trouble;
        streamDetail = null;
        streamCode = null;
        livDown = false;
        dirty = true;
    }

    private void Step(StreamStep to)
    {
        streamStep = to;
        streamDetail = null;
        if (to != StreamStep.Trouble)
        {
            streamHint = null;
            streamTrouble = null;
        }
        if (to != StreamStep.Code)
        {
            streamCode = null;
            livDown = false;
        }
        dirty = true;
    }

    // The steps' page is over the picture while LIV's being set up (or its trouble shown).
    private bool StepsOpen()
    {
        if (streamNow) return false;
        return streamStep == StreamStep.Checking || streamStep == StreamStep.Code || streamStep == StreamStep.Pick || streamStep == StreamStep.Trouble;
    }
}
