// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAvatar.c.txt / raw ARM64), not the original source.
// A played monster's feet and floor: your own's walk (Steps: its Speed and Pace from how fast you go, its
// feet planted standing still), a monster on its arms stomping its hands (Stomps), one that hangs propped
// on its arms (Propped), the body up in the air with the head (Airborne), never under the floor
// (FloorStop), and the floor eased over steps (FloorEased).
using UnityEngine;

public partial class MonsterAvatar
{
    // Standing still with its feet planted.
    public bool StandsInIdle
    {
        get { return standing >= 1f; }
    }

    // Where in its Walk clip (0..0.5 of a stride) its first Footstep falls: what your own's walk lines its
    // stride up to. 0 without one.
    private static float PlantOf(Animator anim)
    {
        RuntimeAnimatorController ctrl = anim != null ? anim.runtimeAnimatorController : null;
        if (ctrl == null)
        {
            return 0f;
        }
        AnimationClip[] clips = ctrl.animationClips;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip == null || clip.name != "Walk" || clip.length <= 0f)
            {
                continue;
            }
            AnimationEvent[] evs = clip.events;
            for (int j = 0; j < evs.Length; j++)
            {
                if (evs[j].functionName == "Footstep")
                {
                    float t = evs[j].time / clip.length;
                    t += Mathf.Floor(t + t) * -0.5f;
                    return Mathf.Clamp(t, 0f, 0.5f);
                }
            }
        }
        return 0f;
    }

    // Your own walk on its legs: into Run as you go faster than it walks (Speed 1..2), its stride rate
    // (Pace) from your speed, and standing still its feet planted (Speed 0) between strides.
    private void Steps(float walk, float run, float dt)
    {
        float top = Mathf.Max(walk * 2.5f, Mathf.Min(walk * 4f, run));
        running = Mathf.MoveTowards(running, Mathf.InverseLerp(walk * 1.6f, top, speed), dt * 3f);
        float r = speed / walk;
        float stride;
        bool moving;
        if (!(r < 0f) && r > 2.5f)
        {
            stride = 2.5f;
            moving = true;
        }
        else if (!(r < 0f) && r >= 0.3f)
        {
            stride = r;
            moving = true;
        }
        else
        {
            // (almost) still: finish the stride it's in, to where its feet are both down
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
            float t = info.normalizedTime - plantAt;
            t += Mathf.Floor(t + t) * -0.5f;
            t = Mathf.Clamp(t, 0f, 0.5f);
            moving = standing <= 0f && t > 0.03f && t < 0.47f;
            stride = moving ? 0.6f : 0f;
        }
        float runPace = Mathf.Clamp(speed / run, 0.6f, 1.3f);
        pace = Mathf.MoveTowards(pace, Mathf.Lerp(stride, runPace, running), dt * 4f);
        if (pace > 0f)
        {
            moving = true;
        }
        standing = Mathf.MoveTowards(standing, moving ? 0f : 1f, dt / 0.3f);
        anim.SetFloat(SpeedId, (1f - standing) * (running + 1f));
        anim.SetFloat(PaceId, pace);
    }

    // A monster on its arms: each hand coming down hard on the floor stomps (MonsterAnimEvents.Stomp).
    private void Stomps(float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            Transform hand = i == 0 ? leftHand : rightHand;
            if (hand == null)
            {
                continue;
            }
            Vector3 pos = hand.position;
            float v = handsKnown ? Vector3.Distance(pos, handWas[i]) / dt : 0f;
            float peak = v > handSpeed[i] ? v : handSpeed[i];
            handWas[i] = pos;
            handSpeed[i] = v;
            stompIn[i] = stompIn[i] - dt;
            if (v > 30f)
            {
                // that fast it was put there, not brought down
                onFloor[i] = false;
                continue;
            }
            bool hit = Physics.Raycast(pos, Vector3.down, 0.18f, -5893, QueryTriggerInteraction.Ignore);
            if (hit)
            {
                if (!onFloor[i] && !(stompIn[i] > 0f) && peak >= 0.6f && offFloor[i] >= 0.1f)
                {
                    events.Stomp(pos, peak / 5f, i == 1);
                    stompIn[i] = 0.12f;
                    if (Stomped != null)
                    {
                        Stomped();
                    }
                }
                offFloor[i] = 0f;
            }
            else
            {
                offFloor[i] = offFloor[i] + dt;
            }
            onFloor[i] = hit;
        }
        handsKnown = true;
    }

    // One that hangs, propped on its arms: how far its body goes down (under 0) or up (wanted, m) from
    // where its eyes are, its stump on the floor, its arms reaching the higher hand. Eased (risen).
    private float Propped(float wanted, float floorY, float dt)
    {
        float stump;
        if (root != null)
        {
            stump = Mathf.Max(root.position.y + 0.04f - floorY, 0f);
        }
        else
        {
            stump = entry.eyeHeight * sizeBy * 0.5f;
        }
        bool loose = offFloor[0] < 0.6f || offFloor[1] < 0.6f || flying > 0f;
        float v = -stump;
        if (loose && -stump <= wanted)
        {
            v = Mathf.Min(wanted, entry.playedSize * 0.1f * sizeBy);
        }
        sitsNow = stump;
        if (upL != null && loL != null && endL != null)
        {
            float arm = (Vector3.Distance(loL.position, upL.position) + Vector3.Distance(endL.position, loL.position)) * 1.25f;
            float hl = leftHand != null ? leftHand.position.y : floorY;
            float hr = rightHand != null ? rightHand.position.y : floorY;
            float need = Mathf.Max(hl, hr) - (arm + upL.position.y);
            if (!(v > need))
            {
                v = need;
            }
        }
        riseWant = v;
        if (placed)
        {
            v = Mathf.SmoothDamp(risen, v, ref risenSpeed, 0.12f, 15f, dt);
        }
        risen = v;
        return v;
    }

    // The body's lift (or drop) wanted, never under lowest: pushed up at once, let down gently.
    private float FloorStop(float wanted, float lowest, bool teleported, float dt)
    {
        float push = lowest - wanted;
        if (push < 0f)
        {
            push = 0f;
        }
        if (placed && !teleported)
        {
            float easing = stopPush + Mathf.Max(sizeBy, 1f) * -3f * dt;
            if (!(push > easing))
            {
                push = easing;
            }
        }
        stopPush = push;
        return wanted + push;
    }

    // Off its feet with your head (a jump, a climb, a fall): the body goes up with your head and comes
    // down as you land. h: your head; eyesY: its eyes now; lowest: the floor it can't go under; floorY:
    // the floor it stands on; caughtUp: its eyes are where your head is.
    private void Airborne(Vector3 h, float eyesY, float lowest, float floorY, bool caughtUp, bool teleported, float dt)
    {
        float dy = h.y - lastHead.y;
        bool reset = !placed || teleported;
        // how fast your head goes up or down, eased
        if (reset)
        {
            headRise = 0f;
        }
        else
        {
            headRise = headRise + (dy / dt - headRise) * Mathf.Clamp01(1f - Mathf.Exp(dt / -0.035f));
        }
        float hands = Mathf.Min(offFloor[0], offFloor[1]);
        float tall = sizeBy * (entry.eyeHeight + entry.playedSize * 0.7f);
        float size = Mathf.Max(sizeBy, 1f);
        float want;
        bool grounded;
        if (h.y - floorY > tall || (headRise > size + size && hands < 0.4f) || headRise < size * -2f)
        {
            want = 1f;
            grounded = false;
            downFor = 0f;
        }
        else
        {
            grounded = true;
            downFor += dt;
            want = 0f;
            if (!caughtUp && !(downFor > 0.6f))
            {
                want = flying;
            }
        }
        if (reset)
        {
            flying = grounded ? 0f : 1f;
        }
        else
        {
            flying = Mathf.MoveTowards(flying, want, dt / (grounded ? 0.25f : 0.06f));
        }
        float top = h.y > lowest ? h.y : lowest;
        float y = Mathf.Lerp(eyesY, top, Eased01(flying));
        if (!reset && (flying > 0f || !(Mathf.Abs(onHead) < 0.0001f)))
        {
            // no faster than your head went (and a little)
            float step = Mathf.Abs(dy) + size * 3f * dt;
            y = Mathf.Clamp(y, eyesWere - step, eyesWere + step);
        }
        eyesWere = y;
        onHead = y - eyesY;
        transform.position = transform.position + Vector3.up * onHead;
    }

    private static float Eased01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - (x + x));
    }

    // The floor it stands on, eased over steps up and down: how far the eased floor is off floorY (m; add
    // it). A jump of the floor is taken up at once and let go over a moment.
    private float FloorEased(float floorY, bool hit, bool teleported, float dt)
    {
        if (!floorKnown || teleported)
        {
            floorShift = 0f;
            floorShiftSpeed = 0f;
        }
        else if (Mathf.Abs(floorY - floorWas) > 0.05f && (hit || floorWasHit))
        {
            floorShift -= floorY - floorWas;
        }
        floorWasHit = hit;
        floorKnown = true;
        floorWas = floorY;
        floorShift = Mathf.Clamp(Mathf.SmoothDamp(floorShift, 0f, ref floorShiftSpeed, 0.15f, Mathf.Infinity, dt), -8f, 8f);
        return floorShift;
    }
}
