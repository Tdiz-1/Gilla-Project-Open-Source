// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL of the newest build), not the original source.
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.XR;

public partial class GillaPickaxe : NetworkBehaviour
{
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Out(NetworkBool yanked, RpcInfo info = default)
    {
        Out(yanked, true);
    }

    // Out of what it was in: the sound of it coming out (and blood off it, if it did harm), anyone held on it
    // let go of, and the pick itself free again (in the hand it comes back to it; thrown it falls).
    private void Out(bool yanked, bool seen)
    {
        if (on != null)
        {
            Vector3 p = on.TransformPoint(onLocal);
            Vector3 dir = transform.rotation * Along(end);
            float volume = yanked ? 1f : Mathf.Clamp01(depth / 0.1f) * 0.4f + 0.5f;
            Sfx.Play(pullSounds, p, volume * loudness, 0.94f, 1.06f);
            if (harmed)
            {
                // RECOVERY: unsure — the blood's length, burst and beats are registers the decompile lost;
                // the old project's are kept.
                BloodAt(p, -dir, yanked ? 2.4f : 1.6f, yanked ? 34 : 16, yanked ? 3 : 2, yanked);
            }
            Buzz(yanked ? 0.9f : 0.5f, 0.1f);
            if (harmed)
            {
                Drips();
            }
        }
        if (heldOnIt != null)
        {
            LetGoOfThem(letGoGoing, killed);
        }
        into = Into.Nothing;
        letGoGoing = Vector3.zero;
        item.Stuck = false;
        on = null;
        pulls = null;
        ape = null;
        copy = null;
        dummy = null;
        monster = null;
        if (Live && Object.HasStateAuthority)
        {
            Pulling = false;
            Depth = 0f;
        }
        item.Pinned = false;
        if (item.Hand >= 0)
        {
            if (item.Mine)
            {
                comeFrom = transform.position;
                comeTurn = transform.rotation;
                comeFor = ComesBackIn;
            }
        }
        else
        {
            Collider[] colliders = item.Colliders;
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = true;
                }
            }
            if (item.Mine)
            {
                item.Body.isKinematic = false;
                item.Body.interpolation = RigidbodyInterpolation.Interpolate;
                item.Body.WakeUp();
            }
        }
        againAt = Time.time + outAgain;
        Remember();
    }

    // RECOVERY: kept for project callers (not in build) — MonsterPickThrow / MonsterPlayer.Climb ask it.
    internal bool InSomething
    {
        get { return StuckIn; }
    }

    // RECOVERY: kept for project callers (not in build) — MonsterPick puts it back in the monster's hand and
    // keeps it from landing on anything for a moment.
    internal void Rest(float seconds)
    {
        againAt = Mathf.Max(againAt, Time.time + Mathf.Max(seconds, 0f));
        Remember();
    }

    // RECOVERY: kept for project callers (not in build) — MonsterPickThrow.cs still calls it. The build's
    // pick is never thrown by the monster, so it does nothing.
    internal void Thrown(Vector3 from, Vector3 way)
    {
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Flung(int id, Vector3 velocity, RpcInfo info = default)
    {
        if (!Fine(velocity)) return;
        Flung(id, Vector3.ClampMagnitude(velocity, flingMost));
    }

    // A body it was torn out of, thrown on (if it's anywhere near).
    private void Flung(int id, Vector3 velocity)
    {
        GillaCorpse corpse = GillaCorpse.Find(id);
        if (corpse == null)
        {
            return;
        }
        // RECOVERY: unsure — the build's reach (lost float): 5 m, the old project's, is kept; and whether it
        // takes the body's own going (GoingNow, read here) off the shove is lost: the shove is as told.
        if ((corpse.MiddleNow - transform.position).sqrMagnitude > 25f)
        {
            return;
        }
        corpse.Shove(velocity);
    }

    private void Drips()
    {
        Material mat = Spray;
        if (mat == null)
        {
            return;
        }
        GameObject go = new GameObject("PickDrip");
        Transform t = go.transform;
        t.SetParent(transform, false);
        t.localPosition = end != 0 ? edgeTip : spikeTip;
        UnityEngine.Object.Destroy(t.gameObject, 4f);
        Blood.Spray(t, Vector3.down, mat, 1.4f, 3, 3, 0.3f);
    }

    private void CameFrom(float dt)
    {
        float t = Mathf.Clamp01(comeFor / -0.12f + 1f);
        Transform tr = transform;
        Vector3 pos = transform.position;
        Quaternion rot = Quaternion.Slerp(comeTurn, transform.rotation, t);
        tr.SetPositionAndRotation(Vector3.Lerp(comeFrom, pos, t), rot);
        comeFor -= dt;
    }

    private void WetsTo(int e, float deep)
    {
        if (wetTo[e] < deep + 0.012f)
        {
            wetTo[e] = deep + 0.012f;
            wetAt = Time.time;
            wetChanged = true;
        }
    }

    private void Wets()
    {
        if (wet == null || wetAt < 0f || (!wetChanged && Time.time - wetSaid < 0.5f))
        {
            return;
        }
        wetChanged = false;
        wetSaid = Time.time;
        if (props == null)
        {
            props = new MaterialPropertyBlock();
            GillaStains.LayNoise();
        }
        wet.enabled = true;
        props.SetVector(TipId, new Vector4(tipOnMesh.x, tipOnMesh.y, tipOnMesh.z, wetTo[0] * perMesh));
        props.SetVector(EdgeId, new Vector4(edgeOnMesh.x, edgeOnMesh.y, edgeOnMesh.z, wetTo[1] * perMesh));
        props.SetFloat(DryId, Mathf.Clamp01((Time.time - wetAt) / 45f));
        wet.SetPropertyBlock(props);
    }

    private void Buzz(float strength, float seconds)
    {
        XRNode node;
        int hand = item.Hand;
        if (hand == 0)
        {
            node = XRNode.LeftHand;
        }
        else
        {
            if (hand != 1)
            {
                return;
            }
            node = XRNode.RightHand;
        }
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        device.SendHapticImpulse(0, strength, seconds);
    }
}
