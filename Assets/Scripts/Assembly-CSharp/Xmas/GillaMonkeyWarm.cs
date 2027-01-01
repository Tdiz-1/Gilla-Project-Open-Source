// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the camp ape by the window bay warming its hands. Every `cycle` seconds it brings its
// hands together (inStart, inTime), rubs them, then opens them out again (outStart, outTime) with a small
// overshoot that settles over settleTime. Directions come from this transform (facingLocal / upLocal /
// leftLocal); wrist targets are outWrist / inCentre in this transform's space.
using UnityEngine;

public class GillaMonkeyWarm : MonoBehaviour
{
    public Transform spine;
    public Transform neck;
    public Transform head;
    public Transform[] upper = new Transform[2];
    public Transform[] lower = new Transform[2];
    public Transform[] hand = new Transform[2];
    public Transform[] knuckleA = new Transform[2];
    public Transform[] knuckleB = new Transform[2];
    public Transform[] thumb = new Transform[2];
    public Transform[] thumbTip = new Transform[2];
    public Quaternion spineRest = Quaternion.identity;
    public Quaternion neckRest = Quaternion.identity;
    public Quaternion headRest = Quaternion.identity;
    public Quaternion[] upperRest = new Quaternion[2];
    public Quaternion[] lowerRest = new Quaternion[2];
    public Quaternion[] handRest = new Quaternion[2];
    public Quaternion[] thumbRest = new Quaternion[2];
    public Vector3[] palmLocal = new Vector3[2];
    public Vector3 facingLocal = Vector3.forward;
    public Vector3 upLocal = Vector3.up;
    public Vector3 leftLocal = Vector3.left;
    public Vector3[] outWrist = new Vector3[2];
    public Vector3 inCentre;
    public float[] palmOffset = new float[2];
    public float[] thumbTuck = new float[2];
    public float rubReach = 0.012f;
    public float cycle = 6f;
    public float inStart = 2f;
    public float inTime = 0.85f;
    public float outStart = 4.75f;
    public float outTime = 0.75f;
    public float settleTime = 0.45f;
    public float overshoot = 0.06f;
    public float rubIn = 0.72f;
    public float rubOut = 0.12f;
    public float rubFade = 0.3f;
    public float turnSpread = 0.12f;
    public float rubsPerSecond = 4.5f;
    public float lift = 0.018f;
    public float warmSway = 0.004f;
    public float warmTurn = 7f;
    public float lookDown = 8f;
    public float breath = 0.8f;
    public float breathsPerSecond = 0.25f;
    public float softReach = 0.8f;
    public float timeOffset;

    public float RubMiddle => (inStart + inTime + outStart) * 0.5f;

    private void LateUpdate()
    {
        Pose(Time.time + timeOffset);
    }

    private static float Smoother(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    // Opening out: eases to 1 + overshoot over outTime, then settles back to 1 over settleTime.
    private float Out(float s)
    {
        if (s <= 0f) return 0f;
        if (s < outTime) return (1f + overshoot) * Smoother(s / outTime);
        return (1f + overshoot) - overshoot * Smoother((s - outTime) / settleTime);
    }

    // 0 = hands out at the sides, 1 = together over the warmth.
    public float Together(float t)
    {
        float c = Mathf.Repeat(t, cycle);
        if (c < inStart) return 1f - Out(cycle + c - outStart);
        if (c < inStart + inTime) return Smoother((c - inStart) / inTime);
        if (c < outStart) return 1f;
        return 1f - Out(c - outStart);
    }

    // How far the hands have turned palms-in (a little wider than the coming-together window).
    public float Turned(float t)
    {
        float c = Mathf.Repeat(t, cycle);
        float from = inStart - turnSpread;
        if (c < from) return 0f;
        float to = inStart + inTime + turnSpread;
        if (c < to) return Smoother((c - from) / (to - from));
        float back = outStart + turnSpread * -0.5f;
        if (c < back) return 1f;
        return 1f - Smoother((c - back) / (outStart + outTime + turnSpread - back));
    }

    // How hard the hands rub: fades in after they meet and out before they part.
    public float Rubbing(float t)
    {
        float c = Mathf.Repeat(t, cycle);
        float from = inStart + inTime * rubIn;
        float to = outStart + rubOut;
        if (!(c > from) || c >= to) return 0f;
        return Smoother((c - from) / rubFade) * Smoother((to - c) / rubFade);
    }

    public Vector3 WristAt(int s, float t)
    {
        Vector3 facing = transform.TransformDirection(facingLocal).normalized;
        Vector3 up = transform.TransformDirection(upLocal).normalized;
        Vector3 left = transform.TransformDirection(leftLocal).normalized;
        float together = Together(t);
        float k = Mathf.Clamp01(together);
        float rubbing = Rubbing(t);
        float sway = warmSway;
        Vector3 outer = transform.TransformPoint(outWrist[s]);
        Vector3 centre = transform.TransformPoint(inCentre);
        float offset = palmOffset[s];
        float rub = rubbing * rubReach * Mathf.Sin(rubsPerSecond * 6.2831855f * t);
        float a = Mathf.Sin(t * 2.1991148f + s * 2.1f);
        float b = Mathf.Sin(t * 1.4451327f + s);
        Vector3 side = s == 0 ? left : -left;
        Vector3 from = outer + (facing * a + up * 0.5f * b) * ((1f - k) * sway);
        Vector3 to = centre + side * offset + up * (s == 0 ? rub : -rub);
        Vector3 at = from + (to - from) * together;
        return at + up * (Mathf.Sin(k * Mathf.PI) * lift);
    }

    public void Pose(float t)
    {
        if (spine == null || neck == null || head == null) return;
        for (int s = 0; s < 2; s++)
            if (upper[s] == null || lower[s] == null || hand[s] == null || knuckleA[s] == null || knuckleB[s] == null)
                return;

        Vector3 facing = transform.TransformDirection(facingLocal).normalized;
        Vector3 up = transform.TransformDirection(upLocal).normalized;
        Vector3 left = transform.TransformDirection(leftLocal).normalized;
        float turned = Turned(t);

        spine.localRotation = spineRest;
        neck.localRotation = neckRest;
        head.localRotation = headRest;
        for (int s = 0; s < 2; s++)
        {
            upper[s].localRotation = upperRest[s];
            lower[s].localRotation = lowerRest[s];
            hand[s].localRotation = handRest[s];
            if (thumb[s] != null) thumb[s].localRotation = thumbRest[s];
        }

        spine.rotation = Quaternion.AngleAxis(breath * Mathf.Sin(breathsPerSecond * 6.2831855f * t), -left) * spine.rotation;
        head.rotation = Quaternion.AngleAxis(turned * lookDown, -left) * head.rotation;

        Vector3 cupped = facing * 0.6f + up * 0.8f;
        Vector3 flat = facing * 0.8f + up * -0.6f;
        Vector3 raised = facing * 0.17f + up * 0.98f;
        for (int s = 0; s < 2; s++)
        {
            Vector3 side = s == 0 ? left : -left;
            Vector3 wrist = WristAt(s, t);
            Reach(s, wrist, Vector3.Lerp(up * -0.8f + side * 0.6f, up * -0.8f + side * 0.75f, turned));
            Vector3 fingers = Vector3.Slerp((cupped + side * 0.15f).normalized, raised.normalized, turned);
            Vector3 palm = Vector3.Slerp(flat.normalized, -side, turned);
            Aim(s, fingers, palm);
            hand[s].rotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.8849556f + s * 1.7f) * ((1f - turned) * warmTurn), fingers) * hand[s].rotation;

            if (thumb[s] != null && thumbTip[s] != null && thumbTuck[s] != 0f && turned > 0f)
            {
                Vector3 palmWay = hand[s].TransformDirection(palmLocal[s]);
                Vector3 axis = Vector3.Cross(palmWay, thumbTip[s].position - thumb[s].position);
                if (axis.sqrMagnitude > 1e-12f)
                    thumb[s].rotation = Quaternion.AngleAxis(turned * thumbTuck[s], axis.normalized) * thumb[s].rotation;
            }
        }
    }

    private static void Point(Transform bone, Vector3 end, Vector3 way)
    {
        bone.rotation = Quaternion.FromToRotation(end - bone.position, way) * bone.rotation;
    }

    // Two-bone reach with a soft limit near full stretch; the elbow bends toward `pole`.
    private void Reach(int s, Vector3 target, Vector3 pole)
    {
        Vector3 a = upper[s].position;
        Vector3 b = lower[s].position;
        float la = Vector3.Distance(a, b);
        Vector3 c = hand[s].position;
        float lb = Vector3.Distance(b, c);
        float full = la + lb;
        float soft = full * softReach;
        Vector3 d = target - a;
        float want = Mathf.Max(d.magnitude, Mathf.Abs(la - lb) + 0.0001f);
        if (want > soft && full * 0.995f > soft)
        {
            float span = full * 0.995f - soft;
            want = soft + span * (1f - Mathf.Exp(-(want - soft) / span));
        }
        Vector3 dir = d.normalized;
        float along = (la * la - lb * lb + want * want) / (want + want);
        float h2 = la * la - along * along;
        if (h2 < 0f) h2 = 0f;
        Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
        if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
        Vector3 elbow = a + dir * along + bend.normalized * Mathf.Sqrt(h2);
        Point(upper[s], lower[s].position, elbow - a);
        Point(lower[s], hand[s].position, a + dir * want - lower[s].position);
    }

    // Turn the hand so its knuckles point along `fingers` with its palm (palmLocal) toward `palm`.
    private void Aim(int s, Vector3 fingers, Vector3 palm)
    {
        Vector3 now = (knuckleA[s].position + knuckleB[s].position) * 0.5f - hand[s].position;
        Vector3 palmNow = hand[s].TransformDirection(palmLocal[s]);
        if (now.sqrMagnitude < 1e-10f) return;
        Quaternion want = Quaternion.LookRotation(fingers, palm);
        Quaternion was = Quaternion.LookRotation(now.normalized, palmNow);
        hand[s].rotation = want * Quaternion.Inverse(was) * hand[s].rotation;
    }
}
