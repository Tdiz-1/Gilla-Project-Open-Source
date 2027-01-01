// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: part of GillaLivCamera (split across partial files).
// This part: what LIV says back (recording started / stopped / saved, photos, low storage), what the
// others are told (ForOthers), the lens's own picture (Pin / EyesOnly, before and after the lens films),
// the touch keys (who may press them: Trace / Meant / AllowPress), and the keys' actions (Press,
// Orient, Apply, NextQuality, Photo, Record).
using System;
using System.Collections.Generic;
using Liv.Lck;
using Liv.Lck.Recorder;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class GillaLivCamera
{
    // What the others are told about it: (state, where, turned), as GillaLivCameraRemote reads it.
    // State: 1 / 2 in the left / right hand (where and turned are then the hand's), 3 left in the air,
    // plus 4 while it films (REC or live); 0 when it isn't shown.
    public ValueTuple<byte, Vector3, Quaternion> ForOthers()
    {
        if (!GillaLivCameraRemote.ShowOthers || !Application.isPlaying || docked || hidden || item == null || !isActiveAndEnabled)
        {
            return new ValueTuple<byte, Vector3, Quaternion>(0, Vector3.zero, Quaternion.identity);
        }
        int filming = (recNow || streamNow) ? 4 : 0;
        if ((uint)item.Hand <= 1u)
        {
            return new ValueTuple<byte, Vector3, Quaternion>((byte)((item.Hand + 1) | filming), item.InHandAt, item.InHandTurn);
        }
        return new ValueTuple<byte, Vector3, Quaternion>((byte)(filming | 3), transform.position, transform.rotation);
    }

    // LIV may call from its own threads: what it says is acted on in the next Update.
    private void Later(Action a)
    {
        lock (later)
        {
            if (later != null) later.Enqueue(a);
        }
    }

    private void Started(LckResult r)
    {
        Later(() => WasStarted(r.Success, r.Success ? null : Short(r, "CAN'T RECORD")));
    }

    private void Stopped(LckResult r)
    {
        Later(() => WasStopped(r.Success, r.Success ? null : Short(r, "RECORDING STOPPED")));
    }

    private void Saved(LckResult<RecordingData> r)
    {
        Later(() => WasSaved(r.Success, r.Success ? r.Result.RecordingFilePath : "failed: " + r.Message));
    }

    private void WasStarted(bool ok, string why)
    {
        startingSince = -1f;
        if (ok)
        {
            recordingSince = Time.unscaledTime;
            AsLivHasIt();
            Sound(startSound);
            return;
        }
        Say(why, Orange, 3f);
    }

    // LIV films the way it was set up last: if its picture is turned the other way than the screen says,
    // the screen goes along with it.
    private void AsLivHasIt()
    {
        if (seen == null) return;
        if (seen.width == seen.height) return;
        if (portrait == (seen.height > seen.width)) return;
        lensPlaced = false;
        dirty = true;
        portrait = !portrait;
    }

    private void WasStopped(bool ok, string why)
    {
        if (ok)
        {
            if (savingSince < 0f) SavingNow();
            Say(awayWords ?? "SAVING...", Orange, 8f);
            return;
        }
        awayWords = null;
        savingSince = -1f;
        Say(why, Orange, 3f);
    }

    private void WasSaved(bool ok, string where)
    {
        awayWords = null;
        savingSince = -1f;
        LastSaved = where;
        if (ok)
        {
            VideosSaved++;
            Sound(saveSound);
            Say("VIDEO SAVED", Lime, 2.5f);
            return;
        }
        Say("VIDEO NOT SAVED", Orange, 3f);
    }

    // The video is being saved: allowed half a minute, plus a quarter of how long it ran.
    private static void SavingNow()
    {
        float lasts = recordingSince < 0f ? 30f : (Time.unscaledTime - recordingSince) * 0.25f + 30f;
        savingSince = Time.unscaledTime;
        savingFor = lasts;
        recordingSince = -1f;
    }

    public void StartedForTest(bool ok)
    {
        WasStarted(ok, ok ? null : "CAN'T RECORD");
    }

    public void StoppedForTest(bool ok)
    {
        WasStopped(ok, ok ? null : "RECORDING STOPPED");
    }

    public void SavedForTest(bool ok)
    {
        WasSaved(ok, ok ? "test.mp4" : "failed: the test said so");
    }

    private void PhotoSaved(LckResult r)
    {
        Later(() =>
        {
            LastSaved = r.Success ? "photo" : "photo failed: " + r.Message;
            if (r.Success)
            {
                PhotosSaved++;
                Say("PHOTO SAVED", Lime, 2f);
            }
            else
            {
                Say("PHOTO NOT SAVED", Orange, 3f);
            }
        });
    }

    private void LowStorage(LckResult r)
    {
        Later(() => Say("HEADSET STORAGE LOW", Orange, 4f));
    }

    private static string Short(LckResult r, string doing)
    {
        switch (r.Error.GetValueOrDefault())
        {
            case LckError.MicrophonePermissionDenied: return "NO MIC PERMISSION";
            case LckError.NotEnoughStorageSpace: return "NOT ENOUGH STORAGE";
        }
        if (!string.IsNullOrEmpty(r.Message) && r.Message.IndexOf("tracking", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "NO LIV TRACKING ID";
        }
        return doing;
    }

    private static bool Ok(LckResult<bool> r)
    {
        return r != null && r.Success && r.Result;
    }

    // LIV's own sounds go through LIV (kept out of the video); without LIV they play here.
    private void Sound(AudioClip clip)
    {
        if (clip == null) return;
        if (service != null)
        {
            LckResult r = service.PlayDiscreetAudioClip(clip);
            if (r != null && r.Success) return;
        }
        Sfx.Play(new AudioClip[] { clip }, transform.position, 0.6f, 1f, 1f);
    }

    // ILckMonitor: LIV hands the screen what the lens films.
    public void SetRenderTexture(RenderTexture renderTexture)
    {
        seen = renderTexture;
        shown = null;
        dirty = true;
    }

    // ---------------------------------------------------------------- the lens's picture

    // Pinned to the lens: drawn in the LIV picture as it sits before your eyes (LensHud), on layer 30
    // (which the lens doesn't film itself).
    public static void Pin(Renderer r)
    {
        if (r == null) return;
        r.gameObject.layer = 30;
        if (!pinned.Contains(r)) pinned.Add(r);
    }

    public static void Unpin(Renderer r)
    {
        pinned.Remove(r);
    }

    // For your eyes only: on layer 30, which the lens doesn't film.
    public static void EyesOnly(Renderer r)
    {
        if (r != null) r.gameObject.layer = 30;
    }

    // Before the lens films a frame: name tags face it, what's pinned to it is drawn by LensHud, and the
    // camera's own looks are left out.
    private void BeforeCamera(ScriptableRenderContext context, Camera c)
    {
        if (lens == null || c == null || c != lens.Cam) return;
        NameTag.FaceViewer(c.transform.position);
        if (lensHud == null) lensHud = new LensHud();
        if (lens.Data != null)
        {
            ScriptableRenderer renderer = lens.Data.scriptableRenderer;
            if (renderer != null && lensHud.Gather(c.transform, pinned)) renderer.EnqueuePass(lensHud);
        }
        if (ownLooks == null) return;
        for (int i = 0; i < ownLooks.Length; i++)
        {
            if (ownLooks[i] != null) ownLooks[i].forceRenderingOff = true;
        }
    }

    // After it: name tags face your eyes again, and the camera's looks are back.
    private void AfterCamera(ScriptableRenderContext context, Camera c)
    {
        if (lens == null || c == null || c != lens.Cam) return;
        Camera main = Camera.main;
        if (main != null && main != c) NameTag.FaceViewer(main.transform.position);
        if (ownLooks == null) return;
        for (int i = 0; i < ownLooks.Length; i++)
        {
            if (ownLooks[i] != null) ownLooks[i].forceRenderingOff = false;
        }
    }

    // ---------------------------------------------------------------- the keys

    private void OnKey(PressKey key)
    {
        if (!awake || key == null) return;
        Press(key.id);
    }

    // PressKey.Allow: not with the hand holding it, not while that finger is still on another key, and
    // only as Meant says (a finger coming in from in front, not swept or run through).
    private bool AllowPress(PressKey key, int hand)
    {
        if (!awake) return false;
        if (hand < 0) return true;
        if (item != null && item.Hand == hand) return Refuse("the hand holding it");
        PressKey other = hand < poked.Length ? poked[hand] : null;
        if (other != null && other != key && other.IsDown) return Refuse("still on " + other.id);
        if (!Meant(hand, key)) return false;
        if (hand < poked.Length) poked[hand] = key;
        return true;
    }

    private bool Refuse(string why)
    {
        LastRefusal = why;
        PressesRefused++;
        return false;
    }

    // The fingertips' last 10 places (in the camera's space) and when, for Meant.
    private void Trace()
    {
        if (tips == null && keys != null && keys.Length > 0 && keys[0] != null) tips = keys[0].fingertips;
        if (tips == null || tips.Length < 2 || !awake)
        {
            trailCount = 0;
            return;
        }
        trailHead = (trailHead + 1) % 10;
        trailTime[trailHead] = Time.unscaledTime;
        for (int h = 0; h < 2; h++)
        {
            tipTrail[h, trailHead] = tips[h] != null ? transform.InverseTransformPoint(tips[h].position) : Vector3.zero;
        }
        trailCount = Mathf.Min(trailCount + 1, 10);
    }

    // A press is meant when the finger, a tenth of a second ago, was not too fast, was in front of the
    // key, and you aren't running.
    private bool Meant(int h, PressKey key)
    {
        if (tips == null || tips.Length <= h) return true;
        if (tips[h] == null) return true;
        if (trailCount < 3) return true;
        float now = Time.unscaledTime;
        float scale = Mathf.Max(transform.lossyScale.x, 0.0001f);
        int best = -1;
        float bestOff = float.MaxValue;
        int at = trailHead + 10;
        for (int n = trailCount; n > 0; n--, at--)
        {
            int k = at % 10;
            float ago = now - trailTime[k];
            if (ago <= 0.001f) continue;
            float off = Mathf.Abs(ago - 0.1f);
            if (off < bestOff)
            {
                bestOff = off;
                best = k;
            }
        }
        if (best < 0) return true;
        Vector3 here = transform.InverseTransformPoint(tips[h].position);
        Vector3 then = tipTrail[h, best];
        float speed = scale * (here - then).magnitude / Mathf.Max(now - trailTime[best], 0.001f);
        if (speed > 1.2f)
        {
            return Refuse("too fast (" + speed.ToString("F1") + " m/s)");
        }
        Vector3 keyAt = transform.InverseTransformPoint(key.transform.position);
        float front = scale * Vector3.Dot(deviceFront, then - keyAt);
        if (front < 0.004f)
        {
            float cm = front * 100f;
            return Refuse("not from in front (" + cm.ToString("F1") + " cm)");
        }
        if (you == null && GorillaLocomotion.Player.Instance != null)
        {
            you = GorillaLocomotion.Player.Instance.GetComponent<Rigidbody>();
        }
        if (you != null && you.linearVelocity.magnitude > 2.2f)
        {
            float run = you.linearVelocity.magnitude;
            return Refuse("running (" + run.ToString("F1") + " m/s)");
        }
        return true;
    }

    public void FingertipsForTest(Transform[] t)
    {
        testTips = t != null && t != apeTips;
        onMonster = false;
        UseTips(t);
    }

    private void UseTips(Transform[] t)
    {
        tips = t;
        trailCount = 0;
        if (keys == null) return;
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i] != null) keys[i].fingertips = t;
        }
    }

    // As a monster the keys follow the monster's fingertips (two empties of the camera's, put where
    // MonsterPlayer says the tips are, or far above when it has none); back as an ape, the ape's.
    private void FollowMonsterTips()
    {
        if (!MonsterPlayer.IsMonster || testTips || keys == null || keys.Length == 0)
        {
            if (!onMonster) return;
            onMonster = false;
            UseTips(apeTips);
            return;
        }
        if (monsterTips == null)
        {
            monsterTips = new Transform[2];
            for (int h = 0; h < 2; h++)
            {
                monsterTips[h] = new GameObject(h == 0 ? "MonsterTipL" : "MonsterTipR").transform;
                monsterTips[h].SetParent(transform, false);
            }
        }
        for (int h = 0; h < 2; h++)
        {
            Transform tip = monsterTips[h];
            Vector3 at;
            if (!MonsterPlayer.Fingertip(h == 1, out at)) at = transform.position + Vector3.up * 1000f;
            tip.position = at;
        }
        if (onMonster) return;
        onMonster = true;
        if (apeTips == null && keys[0] != null) apeTips = keys[0].fingertips;
        UseTips(monsterTips);
    }

    public void Press(string id)
    {
        pressedId = id;
        pressedUntil = Time.unscaledTime + 0.15f;
        dirty = true;
        int m = (int)mode;
        switch (id)
        {
            case "SELFIE":
                if (mode == Mode.Selfie) return;
                mode = Mode.Selfie;
                lensPlaced = false;
                return;
            case "FIRST":
                if (mode == Mode.FirstPerson) return;
                mode = Mode.FirstPerson;
                lensPlaced = false;
                return;
            case "THIRD":
                if (mode == Mode.ThirdPerson) return;
                mode = Mode.ThirdPerson;
                lensPlaced = false;
                return;
            case "STREAM":
                StreamPressed();
                return;
            case "REC":
                Record();
                return;
            case "PHOTO":
                Photo();
                return;
            case "QUALITY":
                NextQuality();
                return;
            case "PORTRAIT":
                Orient(!portrait);
                return;
            case "MIC":
                mic = !mic;
                if (service != null) service.SetMicrophoneCaptureActive(mic);
                Say(mic ? "MIC ON" : "MIC OFF", mic ? Lime : Orange, 1.2f);
                return;
            case "FLIP":
                if (mode == Mode.ThirdPerson) thirdFront = !thirdFront;
                else if (mode == Mode.Selfie) selfieBack = !selfieBack;
                lensPlaced = false;
                return;
            case "FOV-":
                fov[m] = Mathf.Max(fov[m] - 10, 30);
                return;
            case "FOV+":
                fov[m] = Mathf.Min(fov[m] + 10, 100);
                return;
            case "ROW-":
                if (mode == Mode.ThirdPerson)
                {
                    distance = Mathf.Max(distance - 0.5f, 1f);
                    lensPlaced = false;
                }
                else
                {
                    smooth[m] = Mathf.Max(smooth[m] - 1, 0);
                }
                return;
            case "ROW+":
                if (mode == Mode.ThirdPerson)
                {
                    distance = Mathf.Min(distance + 0.5f, 5f);
                    lensPlaced = false;
                }
                else
                {
                    smooth[m] = Mathf.Min(smooth[m] + 1, 5);
                }
                return;
        }
    }

    // PORTRAIT: the video turned tall or wide (both the recording and the streaming size of the quality).
    private void Orient(bool tall)
    {
        if (service == null)
        {
            Say(trouble ?? "LIV ISN'T RUNNING", Orange, 2.5f);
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
        if (streamNow || Streaming)
        {
            Say("END LIVE FIRST", Orange, 2f);
            return;
        }
        bool done;
        if (options != null && options.Count > 0) done = Apply(qualityAt, tall);
        else done = service.SetCameraOrientation(tall ? LckCameraOrientation.Portrait : LckCameraOrientation.Landscape).Success;
        if (!done)
        {
            Debug.LogWarning("[GillaLivCamera] LIV wouldn't turn the video");
            Say("CAN'T CHANGE IT NOW", Orange, 2f);
            return;
        }
        portrait = tall;
        lensPlaced = false;
        Say(tall ? "PORTRAIT 9:16" : "LANDSCAPE 16:9", Lime, 1.2f);
    }

    private static CameraTrackDescriptor Oriented(CameraTrackDescriptor d, bool tall)
    {
        d.CameraResolutionDescriptor = d.CameraResolutionDescriptor.GetResolutionInOrientation(tall ? LckCameraOrientation.Portrait : LckCameraOrientation.Landscape);
        return d;
    }

    // Gives LIV quality option `at` (its recording size, and its streaming size if it has one), turned
    // tall or wide. False when LIV won't take the recording size.
    private bool Apply(int at, bool tall)
    {
        if (service == null) return false;
        if (at < 0 || options == null || options.Count <= at) return false;
        QualityOption o = options[at];
        if (!Usable(o.RecordingCameraTrackDescriptor))
        {
            Debug.LogWarning("[GillaLivCamera] " + o.Name + " has no recording size (GillaLckQuality)");
            return false;
        }
        LckResult r = service.SetTrackDescriptor(LckCaptureType.Recording, Oriented(o.RecordingCameraTrackDescriptor, tall));
        if (!r.Success)
        {
            Debug.LogWarning("[GillaLivCamera] LIV wouldn't take " + o.Name + " for recording: " + r.Message);
            return false;
        }
        if (!Usable(o.StreamingCameraTrackDescriptor)) return true;
        r = service.SetTrackDescriptor(LckCaptureType.Streaming, Oriented(o.StreamingCameraTrackDescriptor, tall));
        if (!r.Success)
        {
            Debug.LogWarning("[GillaLivCamera] LIV wouldn't take " + o.Name + " for streaming: " + r.Message);
        }
        return true;
    }

    private static bool Usable(CameraTrackDescriptor d)
    {
        return d.CameraResolutionDescriptor.IsValid() && d.Bitrate != 0 && d.Framerate != 0;
    }

    private static bool Same(CameraTrackDescriptor a, CameraTrackDescriptor b)
    {
        return a.CameraResolutionDescriptor.Width == b.CameraResolutionDescriptor.Width
            && a.CameraResolutionDescriptor.Height == b.CameraResolutionDescriptor.Height
            && a.Framerate == b.Framerate
            && a.Bitrate == b.Bitrate
            && a.AudioBitrate == b.AudioBitrate;
    }

    // The option called `name`, else the last default one, else the first.
    public static int Picked(List<QualityOption> list, string name)
    {
        if (list == null || list.Count == 0) return 0;
        if (!string.IsNullOrEmpty(name))
        {
            int i = list.FindIndex(o => o.Name == name);
            if (i >= 0) return i;
        }
        return Mathf.Max(list.FindLastIndex(o => o.IsDefault), 0);
    }

    // Before REC: LIV records, at the quality the screen shows (given again if LIV has another).
    private void RecordAsShown()
    {
        if (service == null || options == null || options.Count == 0) return;
        service.SetActiveCaptureType(LckCaptureType.Recording);
        LckResult<LckDescriptor> d = service.GetDescriptor();
        if (d.Success && Same(d.Result.cameraTrackDescriptor, Oriented(options[qualityAt].RecordingCameraTrackDescriptor, portrait))) return;
        Debug.Log("[GillaLivCamera] REC: LIV had another quality than " + options[qualityAt].Name + "; given it again");
        Apply(qualityAt, portrait);
    }

    private void Switch(Mode to)
    {
        if (mode == to) return;
        mode = to;
        lensPlaced = false;
    }

    private void NextQuality()
    {
        if (options == null || options.Count < 2 || service == null) return;
        if (Recording)
        {
            Say("STOP RECORDING FIRST", Orange, 2f);
            return;
        }
        if (Starting)
        {
            Say("STARTING...", Orange, 1.5f);
            return;
        }
        if (Streaming)
        {
            Say("END LIVE FIRST", Orange, 2f);
            return;
        }
        int next = (qualityAt + 1) % options.Count;
        if (!Apply(next, portrait))
        {
            Say("CAN'T CHANGE IT NOW", Orange, 2f);
            return;
        }
        qualityAt = next;
        PlayerPrefs.SetString("GillaLivQuality", options[next].Name);
        PlayerPrefs.Save();
    }

    private void Photo()
    {
        if (service == null)
        {
            Say(trouble ?? "LIV ISN'T RUNNING", Orange, 2.5f);
            return;
        }
        LckResult r = service.CapturePhoto();
        if (r.Success)
        {
            flashUntil = Time.unscaledTime + 0.18f;
            Sound(shutterSound);
            return;
        }
        Say(Short(r, "NO PHOTO"), Orange, 3f);
    }

    private void Record()
    {
        if (service == null && StartForTest == null)
        {
            Say(trouble ?? "LIV ISN'T RUNNING", Orange, 2.5f);
            return;
        }
        if (!Recording && Streaming)
        {
            Say("END LIVE FIRST", Orange, 2f);
            return;
        }
        if (!Recording && Saving)
        {
            Say("SAVING THE LAST VIDEO...", Orange, 2f);
            return;
        }
        if (!Recording && Starting)
        {
            Say("STARTING...", Orange, 1.5f);
            return;
        }
        if (!CanRecordHere && !Recording && StartForTest == null)
        {
            Say("CAN'T RECORD ON " + SystemInfo.graphicsDeviceType.ToString().ToUpperInvariant(), Orange, 3f);
            return;
        }
        if (Recording)
        {
            string why = "CAN'T STOP";
            if (StopForTest != null)
            {
                if (StopForTest())
                {
                    SavingNow();
                    return;
                }
            }
            else
            {
                LckResult r = service.StopRecording();
                if (r.Success)
                {
                    SavingNow();
                    return;
                }
                why = Short(r, why);
            }
            Say(why, Orange, 2.5f);
            return;
        }
        string no = "CAN'T RECORD";
        RecordAsShown();
        if (StartForTest != null)
        {
            if (StartForTest())
            {
                startingSince = Time.unscaledTime;
                return;
            }
        }
        else
        {
            LckResult r = service.StartRecording();
            if (r.Success)
            {
                startingSince = Time.unscaledTime;
                return;
            }
            no = Short(r, no);
        }
        Say(no, Orange, 3f);
    }

    private void Say(string words, Color32[] colours, float seconds)
    {
        notice = words;
        noticeColours = colours;
        noticeUntil = Time.unscaledTime + seconds;
        dirty = true;
    }
}
