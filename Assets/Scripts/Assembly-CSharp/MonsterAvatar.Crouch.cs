// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAvatar.c.txt / raw ARM64), not the original source.
// A monster on its legs standing, crouching and hunching: the legs fold the body down onto the feet as far
// as they can (Fold, Reach), what's left is a hunch of the spine (Hunch), and a head held higher than its
// eyes stand raises the body (Stance).
using UnityEngine;

public partial class MonsterAvatar
{
    // The body's stance on its feet for this frame. gap: how far your head is off where its eyes stand
    // (m; under 0 lower, a crouch), eyes: its eye height (m, at its size).
    private void Stance(float gap, float eyes, float dt)
    {
        // the floor under the lower foot (no lower than where the body stands)
        float floor = transform.position.y;
        float lower = 0f;
        if (footL != null && footR != null)
        {
            float feet = Mathf.Min(footL.position.y, footR.position.y);
            lower = Mathf.Max(feet - transform.position.y, 0f);
        }
        floor += lower;
        // how far down the legs can take it, plus what a hunch adds: the most it crouches
        float left = Fold(thighL, shinL, footL, floor);
        float right = Fold(thighR, shinR, footR, floor);
        float legs = Mathf.Min(left, right);
        float most = Hunch(45f, true) + legs;
        if (crouchKnown)
        {
            // lower at once, higher only slowly
            most = Mathf.Min(most, Mathf.MoveTowards(CrouchMost, most, eyes * 0.5f * dt));
        }
        CrouchMost = most;
        crouchKnown = true;
        float crouch = Mathf.Clamp(-gap - (firstPerson ? 0.01f : 0.015f) * eyes, 0f, CrouchMost);

        // standing still (its moves not walking): what its eyes stand at, learnt slowly
        if (anim != null)
        {
            float moving = anim.GetFloat(SpeedId);
            if (eyes > 0.001f && moving < 0.05f)
            {
                standsAt = Mathf.MoveTowards(standsAt, EyeHeightNow / eyes, dt);
            }
        }

        // another's head higher than its eyes stand: the body raised with it
        float over = firstPerson ? 0f : EyeHeightNow + gap - standsAt * eyes;
        if (over > 0f)
        {
            float raise = over * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(eyes * 0.03f, eyes * 0.08f, over));
            Hunched = 0f;
            Crouched = crouch;
            Raised = raise;
            if (raise > 0f)
            {
                transform.position = transform.position + Vector3.up * raise;
            }
        }
        else
        {
            Crouched = crouch;
            Raised = 0f;
            Hunched = 0f;
        }

        if (crouch <= 0.001f)
        {
            return;
        }
        if (thighL == null || shinL == null || footL == null || thighR == null || shinR == null || footR == null)
        {
            return;
        }
        Vector3 atL = footL.position;
        Vector3 atR = footR.position;
        Quaternion turnL = footL.rotation;
        Quaternion turnR = footR.rotation;
        // hunched over for its share, the body kept under its eyes and lowered for the rest
        Vector3 eyesWas = EyesNow();
        Hunch(Mathf.Clamp01(crouch / Mathf.Max(CrouchMost, 0.0001f)) * 45f, false);
        Vector3 moved = EyesNow() - eyesWas;
        Vector3 across = Vector3.ProjectOnPlane(moved, Vector3.up);
        Vector3 at = transform.position;
        float down = Mathf.Clamp(crouch + moved.y, 0f, legs);
        transform.position = at - (across + Vector3.up * down);
        // the feet back where they stood, as they were turned
        Reach(thighL, shinL, footL, atL - across, transform.forward);
        Reach(thighR, shinR, footR, atR - across, transform.forward);
        footL.rotation = turnL;
        footR.rotation = turnR;
    }

    // Its spine bent forward by angle (degrees, about the body's right). How far that brings its eyes down
    // (m). only: just measured, nothing turned.
    private float Hunch(float angle, bool only)
    {
        if (spine == null || angle <= 0f)
        {
            return 0f;
        }
        Quaternion bend = Quaternion.AngleAxis(angle, transform.right);
        Vector3 eyes = (!firstPerson && skull != null) ? skull.position : EyesNow();
        Vector3 pivot = spine.position;
        Vector3 bent = bend * (eyes - pivot);
        float down = eyes.y - (pivot.y + bent.y);
        if (down < 0f)
        {
            down = 0f;
        }
        if (only)
        {
            return down;
        }
        spineWas = spine.localRotation;
        spine.rotation = bend * spine.rotation;
        spineBent = spine.localRotation;
        spineSet = true;
        Hunched = angle;
        if (!firstPerson)
        {
            Look(0f);
        }
        return down;
    }

    // Where its eyes are now (between them; else its skull; else your head).
    private Vector3 EyesNow()
    {
        if (eyeL != null && eyeR != null)
        {
            return (eyeL.position + eyeR.position) * 0.5f;
        }
        if (skull != null)
        {
            return skull.position;
        }
        return head.position;
    }

    // How far the hip can come down toward floor (world height) before the leg is folded as far as it
    // goes (m, 0 at the least). Nothing is turned.
    private static float Fold(Transform thigh, Transform shin, Transform foot, float floor)
    {
        if (thigh == null || shin == null || foot == null)
        {
            return 0f;
        }
        float a = Vector3.Distance(thigh.position, shin.position);
        float b = Vector3.Distance(shin.position, foot.position);
        float shortest = Mathf.Max(Mathf.Abs(a - b) + 0.01f, (a + b) * 0.3f);
        float down = thigh.position.y - floor - shortest;
        if (down < 0f)
        {
            down = 0f;
        }
        return down;
    }

    // A leg reaching its foot to target, the knee bent the way it bends (else toward forward).
    private static void Reach(Transform thigh, Transform shin, Transform foot, Vector3 target, Vector3 forward)
    {
        Vector3 hip = thigh.position;
        Vector3 knee = shin.position;
        Vector3 ankle = foot.position;
        float a = Vector3.Distance(hip, knee);
        if (a < 0.0001f)
        {
            return;
        }
        float b = Vector3.Distance(knee, ankle);
        if (b < 0.0001f)
        {
            return;
        }
        Vector3 to = target - hip;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.0001f, a + b - 0.0001f);
        Vector3 dir = to.sqrMagnitude > 1e-08f ? to.normalized : Vector3.down;
        Vector3 bend = Vector3.ProjectOnPlane(knee - hip, dir);
        if (bend.sqrMagnitude < 1e-06f || Vector3.Dot(forward, bend) < 0f)
        {
            bend = Vector3.ProjectOnPlane(forward, dir);
        }
        if (bend.sqrMagnitude < 1e-08f)
        {
            return;
        }
        bend = bend.normalized;
        float cos = Mathf.Clamp((a * a + d * d - b * b) / ((a + a) * d), -1f, 1f);
        float sin = Mathf.Sqrt(1f - cos * cos);
        Vector3 kneeTo = hip + (dir * cos + bend * sin) * a;
        thigh.rotation = Quaternion.FromToRotation(knee - hip, kneeTo - hip) * thigh.rotation;
        Vector3 kneeNow = shin.position;
        Vector3 ankleNow = foot.position;
        shin.rotation = Quaternion.FromToRotation(ankleNow - kneeNow, hip + dir * d - kneeNow) * shin.rotation;
    }
}
