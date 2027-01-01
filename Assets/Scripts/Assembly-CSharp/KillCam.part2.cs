// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), method by method: not the original source.
using System;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

public partial class KillCam : MonoBehaviour
{
    // On a blade (or two): you go where it holds you and turn as it turns, your view kept upright.
    private void OnBlade(float dt)
    {
        Quaternion turned = HeldBy.rotation * Quaternion.Inverse(bladeTook);
        bool two = heldBy2 != null;
        Vector3 eyes = Vector3.zero;
        if (two)
        {
            SkewerBlades.Two(HeldBy, bladeTook, heldEyes, heldBy2, bladeTook2, heldEyes2, out turned, out eyes);
        }
        // turn the rig round your eyes by as much as the (smoothed) turn moved this frame
        Quaternion was = Turned;
        Quaternion now = Quaternion.Slerp(was, turned, 1f - Mathf.Exp(dt * -14f));
        Quaternion step = now * Quaternion.Inverse(was);
        Vector3 pivot = head.position;
        Transform tr = transform;
        tr.SetPositionAndRotation(pivot + step * (tr.position - pivot), step * tr.rotation);
        Turned = now;
        if (!two)
        {
            // RECOVERY: unsure — which turn is applied to heldEyes here is inlined; the blade's own (as SkewerBlades.Two does).
            eyes = HeldBy.position + turned * heldEyes;
        }
        float e = Mathf.Max(1f - Mathf.Exp(-(follow * dt)), Mathf.Clamp01(t / heldEase));
        tr.position = tr.position + (eyes - head.position) * e;
        Pin(true);
    }

    private void LookUpAt(Vector3 face, float k)
    {
        Vector3 eyes = head.position;
        if (biteAt >= 0f)
        {
            return;
        }
        Vector3 to = face - eyes;
        if (to.sqrMagnitude < 0.16f)
        {
            return;
        }
        float fx = to.x;
        float fz = to.z;
        if (fx * fx + fz * fz < 0.0001f)
        {
            fx = head.forward.x;
            fz = head.forward.z;
        }
        Vector3 flat = new Vector3(fx, 0f, fz);
        float flatLen = flat.magnitude;
        float pitch = Mathf.Atan2(to.y, flatLen) * Mathf.Rad2Deg;
        pitch = Mathf.Max(pitch, Mathf.Clamp01(t / 0.6f) * 45f);
        Vector3 dir = flat.normalized;
        Quaternion q = Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, dir));
        Vector3 want = q * dir;
        Quaternion turn = Quaternion.FromToRotation(head.forward, want);
        float angle;
        Vector3 axis;
        turn.ToAngleAxis(out angle, out axis);
        if (angle > 180f)
        {
            angle -= 360f;
        }
        if (Mathf.Abs(angle) > 0.01f)
        {
            transform.RotateAround(head.position, axis, angle * k * 0.6f);
        }
    }

    private Vector3 Unblocked(Vector3 from, Vector3 target)
    {
        Vector3 delta = target - from;
        float dist = delta.magnitude;
        if (dist < 0.0001f)
        {
            return target;
        }
        Vector3 dir = delta / dist;
        RaycastHit[] hits = Physics.RaycastAll(from, dir, dist + 0.15f, -1797, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider.transform.IsChildOf(transform))
                continue;
            if (Killer != null && hit.collider.transform.IsChildOf(Killer.transform))
                continue;
            return from + dir * Mathf.Max(hit.distance - 0.15f, 0f);
        }
        return target;
    }

    public void Heal()
    {
        foreach (Renderer r in hiddenBody)
        {
            if (r != null)
                r.enabled = true;
        }
        hiddenBody.Clear();
        Hits = 0;
        bool handsOk = locomotion == null || (!locomotion.leftHandDisabled && !locomotion.rightHandDisabled);
        GillaWounds.FinishAll();
        if (dismember != null)
            dismember.ResetAll();
        GillaBrokenArm.HealAll();
        if (!handsOk && locomotion != null && locomotion.enabled)
            locomotion.InitializeValues();
    }

    public void HideBody()
    {
        if (dismember == null) return;
        Dismemberment[] copies = dismember.copies;
        if (copies == null) return;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment copy = copies[i];
            if (copy == null) continue;
            Renderer[] renderers = copy.GetComponentsInChildren<Renderer>();
            for (int j = 0; j < renderers.Length; j++)
            {
                Renderer r = renderers[j];
                if (r != null && r.enabled)
                {
                    r.enabled = false;
                    hiddenBody.Add(r);
                }
            }
        }
    }

    private void Respawn()
    {
        doorCut = false;
        backAt = Time.time;
        Heal();
        Release(spawnPos, spawnRot, Vector3.zero);
        Transform where = onceAt != null ? onceAt : Back();
        onceAt = null;
        Home(where);
        SetFade(0f);
        Died?.Invoke();
        FellInPit = false;
        noBody = false;
    }

    public void SendHome()
    {
        Home(Back());
    }

    private Transform Back()
    {
        if (respawnAt != null && !respawnAt.gameObject.activeInHierarchy)
            respawnAt = null;
        if (respawnAt != null)
            return respawnAt;
        return ModeLobby();
    }

    // Where the mode you're in (its place, or its room's kind when the place isn't known) brings you back to:
    // null for the main lobby's spawn.
    public static Transform ModeLobby()
    {
        string name = GillaPlaces.CurrentName ?? "";
        NetworkBootstrap.Lobby kind = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.Kind : NetworkBootstrap.Lobby.Regular;
        bool none = name.Length == 0;
        bool monster = name.StartsWith("BE THE MONSTER") || (none && kind == NetworkBootstrap.Lobby.Monster);
        bool splash = name.StartsWith("DON'T SPLASH") || (none && kind == NetworkBootstrap.Lobby.Splash);
        bool sandbox = name == "SANDBOX" || (none && kind == NetworkBootstrap.Lobby.Sandbox);
        bool pvp = name == "PVP" || (none && kind == NetworkBootstrap.Lobby.Pvp);
        if (monster && GillaMapVote.Instance != null && GillaMapVote.Instance.lobby != null)
            return GillaMapVote.Instance.lobby;
        if (splash && GillaSplashLobby.Current != null && GillaSplashLobby.Current.lobby != null)
            return GillaSplashLobby.Current.lobby;
        if (sandbox && GillaSandbox.Current != null && GillaSandbox.Current.arrive != null)
            return GillaSandbox.Current.arrive;
        if (pvp && GillaPvpVote.Instance != null && GillaPvpVote.Instance.arrive != null)
            return GillaPvpVote.Instance.arrive;
        return null;
    }

    private void Home(Transform back)
    {
        Vector3 pos;
        Vector3 fwd;
        if (back != null)
        {
            pos = back.position;
            fwd = back.forward;
        }
        else
        {
            pos = spawnPos;
            fwd = spawnRot * Vector3.forward;
        }
        GillaTeleport.To(pos, fwd);
    }

    private void Release(Vector3 pos, Quaternion rot, Vector3 velocity)
    {
        OffBlade();
        flying = 0f;
        Knocked = false;
        tipped = 0f;
        BlownApart = false;
        DeathVelocity = Vector3.zero;
        transform.SetPositionAndRotation(pos, rot);
        if (body != null)
        {
            body.isKinematic = false;
            body.position = pos;
            body.rotation = rot;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
            restoreInterp = true;
        }
        Physics.SyncTransforms();
        if (locomotion != null && !MonsterPlayer.IsMonster)
        {
            locomotion.InitializeValues();
            locomotion.enabled = true;
        }
        Busy = false;
        dying = false;
        Killer = null;
        heldFace = null;
        HeldBy = null;
        heldBegun = false;
    }

    // The black the view fades to: a small inside-out sphere on the head, drawn over everything.
    private void BuildFade()
    {
        if (head == null) return;
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "KillFade";
        UnityEngine.Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(head, false);
        go.transform.localScale = Vector3.one * 0.3f;
        go.layer = head.gameObject.layer;
        Shader shader = Shader.Find("Gilla/Veil");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            // RECOVERY: guard not in the build (it would throw here): no shader, no fade.
            UnityEngine.Object.Destroy(go);
            return;
        }
        fadeMat = new Material(shader);
        fadeMat.SetFloat("_Surface", 1f);
        fadeMat.SetFloat("_Blend", 0f);
        fadeMat.SetFloat("_Cull", 0f);
        fadeMat.SetFloat("_ZTest", 8f);
        fadeMat.SetInt("_SrcBlend", 5);
        fadeMat.SetInt("_DstBlend", 10);
        fadeMat.SetInt("_ZWrite", 0);
        fadeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fadeMat.renderQueue = 5000;
        fade = go.GetComponent<Renderer>();
        fade.sharedMaterial = fadeMat;
        fade.shadowCastingMode = ShadowCastingMode.Off;
        SetFade(0f);
    }

    private void SetFade(float a)
    {
        if (fade == null) return;
        fade.enabled = a > 0.001f;
        fadeMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, a));
    }

    private static void Buzz(float amp, float seconds)
    {
        XRNode[] nodes = new XRNode[] { XRNode.LeftHand, XRNode.RightHand };
        for (int i = 0; i < nodes.Length; i++)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(nodes[i]);
            if (device.isValid)
                device.SendHapticImpulse(0u, amp, seconds);
        }
    }
}
