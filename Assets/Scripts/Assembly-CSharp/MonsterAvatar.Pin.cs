// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAvatar.c.txt / raw ARM64), not the original source.
using UnityEngine;

// A hand held where it's told and turned as it's told for a frame, not as the controller is (the
// Pickaxe's pick stuck in a wall: PinRight; the Auger and the Skewer's blades: PinHand). Called after
// this body's LateUpdate has drawn the arm.
public partial class MonsterAvatar
{
    // Your own right hand at `at`, turned `turn` (only a monster with a pick).
    internal void PinRight(Vector3 at, Quaternion turn)
    {
        if (!MonsterPick.For(entry))
        {
            return;
        }
        if (upR == null || loR == null || endR == null)
        {
            return;
        }
        if (float.IsNaN(at.x + at.y + at.z) || float.IsInfinity(at.x + at.y + at.z))
        {
            return;
        }
        Vector3 right = transform.right;
        Vector3 back = -transform.forward;
        bool first = true;
        while (true)
        {
            if (entry.hangs || hinge)
            {
                Stretch(upR, loR, endR, at, restUpR, restLoR, axisUpR, axisLoR, 1f, hinge ? straightR : 1f, hinge ? (entry.legs ? 2.2f : 1.33f) : 1.33f);
            }
            if (hinge)
            {
                bool handTurns = Turns(i1R, p1R, entry.palmR) && !entry.forearmRoll;
                HingeReach(upR, loR, endR, at, alongUpR, hingeUpR, alongLoR, restRelR, poleR, 1f, turn, handAtRestR, handTurns, pinSwing, 0f);
            }
            else
            {
                Reach(upR, loR, endR, at, right, back, 1f);
            }
            endR.rotation = turn;
            // once more when the hand isn't there yet (the stretch moved the elbow)
            if (!first || (endR.position - at).sqrMagnitude < 1e-06f)
            {
                break;
            }
            first = false;
        }
        TwistForearm(true, 1f);
    }

    // Either hand at `at`, turned `turn`.
    internal void PinHand(bool right, Vector3 at, Quaternion turn)
    {
        Transform up = right ? upR : upL;
        Transform lo = right ? loR : loL;
        Transform end = right ? endR : endL;
        if (up == null || lo == null || end == null)
        {
            return;
        }
        if (float.IsNaN(at.x + at.y + at.z) || float.IsInfinity(at.x + at.y + at.z))
        {
            return;
        }
        if (float.IsNaN(turn.x + turn.y + turn.z + turn.w) || float.IsInfinity(turn.x + turn.y + turn.z + turn.w))
        {
            return;
        }
        Vector3 side = right ? transform.right : -transform.right;
        Vector3 back = -transform.forward;
        bool handTurns = Turns(right ? i1R : i1L, right ? p1R : p1L, right ? entry.palmR : entry.palmL) && !entry.forearmRoll;
        bool first = true;
        while (true)
        {
            if (entry.hangs || hinge)
            {
                float straight = hinge ? (right ? straightR : straightL) : 1f;
                float most = hinge ? (entry.legs ? 2.2f : 1.33f) : 1.33f;
                if (right)
                {
                    Stretch(up, lo, end, at, restUpR, restLoR, axisUpR, axisLoR, 1f, straight, most);
                }
                else
                {
                    Stretch(up, lo, end, at, restUpL, restLoL, axisUpL, axisLoL, 1f, straight, most);
                }
            }
            if (hinge)
            {
                if (right)
                {
                    HingeReach(up, lo, end, at, alongUpR, hingeUpR, alongLoR, restRelR, poleR, 1f, turn, handAtRestR, handTurns, chopSwingR, 0f);
                }
                else
                {
                    HingeReach(up, lo, end, at, alongUpL, hingeUpL, alongLoL, restRelL, poleL, 1f, turn, handAtRestL, handTurns, chopSwingL, 0f);
                }
            }
            else
            {
                Reach(up, lo, end, at, side, back, 1f);
            }
            end.rotation = turn;
            if (!first || (end.position - at).sqrMagnitude < 1e-06f)
            {
                break;
            }
            first = false;
        }
        TwistForearm(right, 1f);
    }
}
