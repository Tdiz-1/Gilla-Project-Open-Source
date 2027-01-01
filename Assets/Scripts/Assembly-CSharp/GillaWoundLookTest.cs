// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only test (never in a build): what the wounds look like. A sandbox dummy is put somewhere open, then
// given a punch wound on its chest, one on its head, a stab in its belly, its left arm torn off and its right arm
// sawn off, through its own calls (as a monster's would), and photographed from in front and from the side, and
// close to the torn shoulder, to TestRecordings/WOUND_stills (outside Assets). Logged "[WoundLook] ...". Started
// by GillaWoundLook.Run (Assets/Editor/Xmas): offline, audio muted.
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public class GillaWoundLookTest : MonoBehaviour
{
    public const string RunKey = "GillaWoundLook.run";
    public const string DoneKey = "GillaWoundLook.done";
    private const int W = 1280;
    private const int H = 960;

    private Camera cam;
    private RenderTexture rt;
    private string dir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        NetworkBootstrap.TestStayOffline = true;
        AudioListener.volume = 0f;
        EditorUtility.audioMasterMute = true;
        var go = new GameObject("GillaWoundLookTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaWoundLookTest>();
    }

    private static void Log(string s) { Debug.Log("[WoundLook] " + s); }

    private IEnumerator Start()
    {
        dir = Path.GetFullPath("TestRecordings/WOUND_stills");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        float until = Time.realtimeSinceStartup + 60f;
        while ((KillCam.Local == null || KillCam.Local.head == null) && Time.realtimeSinceStartup < until) yield return null;
        if (KillCam.Local == null) { Log("FAIL no local player"); Finish(); yield break; }
        yield return new WaitForSeconds(3f);
        Transform head = KillCam.Local.head;

        // the clearest way from here, and a dummy 2.2 m along it
        Vector3 fwd = Vector3.forward;
        float best = -1f;
        RaycastHit hit;
        for (int a = 0; a < 16; a++)
        {
            Vector3 d0 = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
            float clear = Physics.Raycast(head.position, d0, out hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 10f;
            if (clear > best) { best = clear; fwd = d0; }
        }
        Vector3 at = head.position + fwd * 2.2f;
        if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
        var before = new HashSet<GillaDummy>(GillaDummy.All);
        var pad = new GameObject("WoundLook pad");
        pad.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-fwd));   // facing back toward you
        GillaSandbox.SpawnDummy(pad.transform, 0.2f);
        Destroy(pad);
        GillaDummy d = null;
        float give = Time.time + 5f;
        while (d == null && Time.time < give) { d = GillaDummy.All.FirstOrDefault(x => x != null && !before.Contains(x)); yield return null; }
        if (d == null) { Log("FAIL no dummy came"); Finish(); yield break; }
        yield return new WaitForSeconds(2f);

        var go = new GameObject("WoundLook camera");
        cam = go.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 100f;
        cam.enabled = false;
        rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);

        Vector3 face = d.head.forward; face.y = 0f; face = face.sqrMagnitude > 1e-4f ? face.normalized : -fwd;
        Vector3 sideW = Vector3.Cross(Vector3.up, face);
        Vector3 mid = d.Middle;
        Shot("0_clean_front", mid + face * 1.3f + Vector3.up * 0.15f, mid);

        Vector3 up = Vector3.up;
        // on its skin, as a monster's punch finds it: GillaWounds.Hit from a fist just in front, swung at it
        GillaWounds wounds = GillaWounds.On(d.tearing);
        GoreSection part;
        Vector3 chest, brow, belly;
        bool a1 = wounds.Hit(mid + up * 0.06f + face * 0.3f, 0.35f, -face * 3f, out part, out chest);
        bool a2 = wounds.Hit(d.head.position + up * 0.03f + face * 0.3f, 0.35f, -face * 3f, out GoreSection hp, out brow);
        bool a3 = wounds.Hit(mid - up * 0.1f + sideW * 0.05f + face * 0.3f, 0.35f, -face * 3f, out GoreSection bp, out belly);
        Log("hits: chest " + a1 + " " + part + " " + (chest - mid).ToString("0.00") + ", brow " + a2 + " " + hp + " " + (brow - d.head.position).ToString("0.00") + ", belly " + a3 + " " + bp + " " + (belly - mid).ToString("0.00"));
        if (a1) d.Punch(part, chest);
        yield return null;
        if (a2) d.Wound(hp, brow);
        yield return null;
        if (a3) d.Stab(bp, belly, 0.03f, 0);
        yield return null;
        d.Tear(ApePart.ArmL);
        yield return new WaitForSeconds(0.3f);
        d.SawThrough(GoreSection.ArmR, GillaRip.Along.Middle);
        yield return new WaitForSeconds(2.5f);
        Log("dummy alive " + d.Alive + ", left arm off " + d.IsTorn(ApePart.ArmL) + ", right arm off " + d.IsTorn(ApePart.ArmR));

        mid = d.Middle;
        Shot("1_wounds_front", mid + face * 1.1f + Vector3.up * 0.15f, mid);
        Shot("2_wounds_close", mid + face * 0.6f + Vector3.up * 0.1f, mid + up * 0.02f);
        Shot("3_left_side", mid - sideW * 1.0f + face * 0.3f + Vector3.up * 0.2f, mid + up * 0.1f);
        Shot("4_right_side", mid + sideW * 1.0f + face * 0.3f + Vector3.up * 0.2f, mid + up * 0.1f);
        // the pieces on the floor
        Vector3 floor = mid; floor.y = at.y;
        Shot("5_floor", floor + face * 1.2f + Vector3.up * 1.1f, floor + face * 0.2f);
        Log("DONE stills in " + dir);
        Finish();
    }

    // Where a line from in front (along -face) toward 'at' first meets the dummy's own colliders, else 'at'.
    private static Vector3 OnIt(GillaDummy d, Vector3 at, Vector3 face)
    {
        Vector3 from = at + face * 1f;
        float best = float.MaxValue;
        Vector3 found = at;
        foreach (RaycastHit h in Physics.RaycastAll(from, -face, 1.2f, ~0, QueryTriggerInteraction.Collide))
        {
            if (h.collider == null || h.collider.GetComponentInParent<GillaDummy>() != d) continue;
            if (h.distance < best) { best = h.distance; found = h.point; }
        }
        return found;
    }

    private void Shot(string name, Vector3 from, Vector3 look)
    {
        cam.transform.position = from;
        cam.transform.LookAt(look);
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
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = was;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    private void Finish()
    {
        if (cam != null) Destroy(cam.gameObject);
        SessionState.SetBool(RunKey, false);
        SessionState.SetBool(DoneKey, true);
    }
}
#endif
