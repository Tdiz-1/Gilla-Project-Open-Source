// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAvatar.c.txt / raw ARM64), not the original source.
using UnityEngine;

public partial class MonsterAvatar
{
    // Its neck's and skull's rest in its moves (standing, walking, running: Speed 0, 1, 2), the mean
    // of 8 samples over each move; Look turns the head from it.
    private void Bases()
    {
        baseLater = true;
        if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled)
        {
            return;
        }
        if (skull == null || neck == null || chest == null)
        {
            return;
        }
        bool fire = anim.fireEvents;
        anim.fireEvents = false;
        anim.Rebind();
        anim.Update(0f);
        neckBase = new Quaternion[3];
        skullBase = new Quaternion[3];
        for (int s = 0; s < 3; s++)
        {
            anim.SetFloat(SpeedId, s);
            anim.SetFloat(PaceId, 1f);
            anim.Play(0, 0, 0f);
            anim.Update(0f);
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
            int samples = s == 0 ? 1 : 8;
            float step = Mathf.Max(info.length, 0.01f) / samples;
            Vector4 neckSum = Vector4.zero;
            Vector4 skullSum = Vector4.zero;
            for (int i = 0; i < samples; i++)
            {
                if (i != 0)
                {
                    anim.Update(step);
                }
                Add(ref neckSum, neck.localRotation);
                Add(ref skullSum, skull.localRotation);
            }
            neckBase[s] = Mean(neckSum);
            skullBase[s] = Mean(skullSum);
        }
        anim.SetFloat(SpeedId, 0f);
        anim.SetFloat(PaceId, 1f);
        anim.Play(0, 0, 0f);
        anim.Update(0f);
        anim.fireEvents = fire;
        HeadStands = "its moves";
        baseLater = false;

        static void Add(ref Vector4 sum, Quaternion q)
        {
            if ((sum - Vector4.zero).sqrMagnitude >= 9.9999994e-11f &&
                q.w * sum.w + q.z * sum.z + q.x * sum.x + q.y * sum.y < 0f)
            {
                q.x = -q.x;
                q.y = -q.y;
                q.z = -q.z;
                q.w = -q.w;
            }
            sum.x = q.x + sum.x;
            sum.y = q.y + sum.y;
            sum.z = q.z + sum.z;
            sum.w = q.w + sum.w;
        }

        static Quaternion Mean(Vector4 sum)
        {
            float sq = sum.w * sum.w + sum.z * sum.z + sum.x * sum.x + sum.y * sum.y;
            if (sq >= 1e-12f)
            {
                float len = Mathf.Sqrt(sq);
                if (len > 1e-05f)
                {
                    return new Quaternion(sum.x / len, sum.y / len, sum.z / len, sum.w / len);
                }
                return new Quaternion(0f, 0f, 0f, 0f);
            }
            return Quaternion.identity;
        }
    }

    // Another player's fingers (their posers, from the network) onto this body's.
    private static void Copy(HandPoser from, HandPoser to)
    {
        if (from == null || to == null)
        {
            return;
        }
        to.trigger = from.trigger;
        to.grip = from.grip;
        to.thumbPress = from.thumbPress;
    }

    // Your own seen in a mirror: its head turned as yours is for the frame (LateUpdate turns it back
    // next frame where the animation hasn't moved it).
    private void Mirrored(float dt)
    {
        if (!mirrored || neck == null || skull == null)
        {
            return;
        }
        neckUnturned = neck.localRotation;
        skullUnturned = skull.localRotation;
        Look(dt);
        neckTurned = neck.localRotation;
        skullTurned = skull.localRotation;
        turnedForMirror = true;
    }
}
