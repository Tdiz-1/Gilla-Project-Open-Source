// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the camp ape by the window bay warming its hands — every `cycle` seconds it brings
// its hands together (inStart, inTime), rubs them (rubsPerSecond), then opens them out again (outStart,
// outTime) with a little overshoot, breathing and swaying as it goes. Wrist targets are in the body's
// frame (x right, y up, z ahead), built on the spine from leftLocal / upLocal / facingLocal.
using UnityEngine;

public class GillaMonkeyWarm : MonoBehaviour
{
    public Transform spine;
    public Transform neck;
    public Transform head;
    public Transform[] upper = new Transform[2];
    public Transform[] lower = new Transform[2];
    public Transform[] hand = new Transform[2];
    public Transform[] knuckleA = new Transform[0];
    public Transform[] knuckleB = new Transform[0];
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
    public float rubReach = 0.006f;
    public float cycle = 6f;
    public float inStart = 2f;
    public float inTime = 0.85f;
    public float outStart = 4.75f;
    public float outTime = 0.75f;
    public float settleTime = 0.45f;
    [Range(0f, 0.2f)] public float overshoot = 0.06f;
    [Range(0f, 1f)] public float rubIn = 0.72f;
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
    [Range(0.5f, 0.99f)] public float softReach = 0.8f;
    public float timeOffset;

    public float RubMiddle => (inStart + inTime + outStart) * 0.5f;

    private void LateUpdate()
    {
        if (spine == null) return;
        Pose(Time.time + timeOffset);
    }

    private static float Smoother(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    // Out-and-back with a small overshoot that settles over settleTime.
    private float Out(float s)
    {
        if (s <= 0f) return 0f;
        float eased = Smoother(s);
        float past = Mathf.Max(0f, s - 1f) * Mathf.Max(0.01f, Mathf.Max(inTime, outTime)) / Mathf.Max(0.01f, settleTime);
        if (s >= 1f) return 1f + overshoot * Mathf.Sin(Mathf.Min(past, 1f) * Mathf.PI) * (1f - Mathf.Clamp01(past));
        return eased;
    }

    // 0 = hands apart at the sides, 1 = together over the warmth.
    public float Together(float t)
    {
        float c = Mathf.Repeat(t, Mathf.Max(0.1f, cycle));
        if (c < inStart) return 0f;
        if (c < outStart) return Out((c - inStart) / Mathf.Max(0.01f, inTime));
        return Mathf.Max(0f, 1f - Out((c - outStart) / Mathf.Max(0.01f, outTime)));
    }

    public float Turned(float t)
    {
        return Mathf.Sin(t * 0.37f) * turnSpread;
    }

    // How hard the hands rub (fades in after they meet, out before they part).
    public float Rubbing(float t)
    {
        float c = Mathf.Repeat(t, Mathf.Max(0.1f, cycle));
        float from = inStart + inTime;
        if (c < from || c > outStart) return 0f;
        float k = Mathf.Min((c - from) / Mathf.Max(0.01f, rubFade), (outStart - c) / Mathf.Max(0.01f, rubFade));
        return Mathf.Lerp(rubOut, rubIn, Smoother(k)) * Smoother(Mathf.Clamp01(k * 2f));
    }

    private Vector3 Body(Vector3 v)
    {
        Vector3 right = -leftLocal.normalized;
        return spine.TransformPoint(right * v.x + upLocal.normalized * v.y + facingLocal.normalized * v.z);
    }

    public Vector3 WristAt(int s, float t)
    {
        float k = Together(t);
        float side = s == 0 ? -1f : 1f;
        Vector3 inside = inCentre + new Vector3(side * (palmOffset.Length > s ? palmOffset[s] : 0.018f), 0f, 0f);
        Vector3 at = Vector3.LerpUnclamped(outWrist[s], inside, k);
        at.y += lift * k;
        float rub = Rubbing(t) * rubReach;
        float phase = t * rubsPerSecond * Mathf.PI * 2f;
        at.z += Mathf.Sin(phase + (s == 0 ? 0f : Mathf.PI)) * rub;
        at.y += Mathf.Cos(phase) * rub * 0.4f;
        at.x += Mathf.Sin(t * 0.8f) * warmSway;
        return Body(at);
    }

    public void Pose(float t)
    {
        float b = Mathf.Sin(t * breathsPerSecond * Mathf.PI * 2f) * breath;
        spine.localRotation = spineRest * Quaternion.AngleAxis(b, Vector3.right);
        if (neck != null) neck.localRotation = neckRest * Quaternion.AngleAxis(lookDown * 0.5f * Together(t) - b * 0.5f, Vector3.right);
        if (head != null) head.localRotation = headRest * Quaternion.AngleAxis(lookDown * 0.5f + Mathf.Sin(t * 0.21f) * warmTurn, Vector3.up);
        Vector3 pole = Body(new Vector3(0f, -0.2f, -0.05f));
        for (int s = 0; s < 2; s++)
        {
            if (upper.Length <= s || upper[s] == null || lower[s] == null || hand[s] == null) continue;
            upper[s].localRotation = upperRest[s];
            lower[s].localRotation = lowerRest[s];
            hand[s].localRotation = handRest[s];
            Vector3 side = Body(new Vector3(s == 0 ? -0.25f : 0.25f, -0.15f, 0f));
            Reach(s, WristAt(s, t), Vector3.Lerp(pole, side, 0.5f));
            Vector3 other = WristAt(1 - s, t);
            Vector3 palmWay = (other - hand[s].position);
            Aim(s, Body(Vector3.zero) - spine.position + (facingLocal.sqrMagnitude > 0f ? spine.TransformDirection(facingLocal) : spine.forward), palmWay);
            if (thumb.Length > s && thumb[s] != null && thumbRest.Length > s)
            {
                float tuck = (thumbTuck.Length > s ? thumbTuck[s] : 0f) * Together(t);
                thumb[s].localRotation = thumbRest[s] * Quaternion.AngleAxis(s == 0 ? tuck : -tuck, Vector3.forward);
            }
        }
    }

    private static void Point(Transform bone, Vector3 end, Vector3 way)
    {
        Vector3 from = end - bone.position;
        if (from.sqrMagnitude < 1e-10f || way.sqrMagnitude < 1e-10f) return;
        bone.rotation = Quaternion.FromToRotation(from, way) * bone.rotation;
    }

    // Two-bone reach: bend the elbow for the distance, aim the arm, swing the elbow toward the pole.
    private void Reach(int s, Vector3 target, Vector3 pole)
    {
        Transform a = upper[s], b = lower[s], c = hand[s];
        float la = Vector3.Distance(a.position, b.position);
        float lb = Vector3.Distance(b.position, c.position);
        Vector3 toT = target - a.position;
        float want = Mathf.Min(toT.magnitude, (la + lb) * softReach + (la + lb) * (1f - softReach) * Mathf.Clamp01(toT.magnitude / (la + lb)));
        // elbow angle from the law of cosines
        float cosNow = Vector3.Dot((a.position - b.position).normalized, (c.position - b.position).normalized);
        float cosWant = Mathf.Clamp((la * la + lb * lb - want * want) / (2f * la * lb), -1f, 1f);
        float delta = Mathf.Acos(Mathf.Clamp(cosNow, -1f, 1f)) - Mathf.Acos(cosWant);
        Vector3 axis = Vector3.Cross(a.position - b.position, c.position - b.position);
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(toT, pole - a.position);
        if (axis.sqrMagnitude > 1e-8f) b.rotation = Quaternion.AngleAxis(delta * Mathf.Rad2Deg, axis.normalized) * b.rotation;
        Point(a, c.position, toT);
        // swing about the shoulder-target line so the elbow leans toward the pole
        Vector3 line = toT.normalized;
        Vector3 e = Vector3.ProjectOnPlane(b.position - a.position, line);
        Vector3 p = Vector3.ProjectOnPlane(pole - a.position, line);
        if (e.sqrMagnitude > 1e-8f && p.sqrMagnitude > 1e-8f)
        {
            float ang = Vector3.SignedAngle(e, p, line);
            a.rotation = Quaternion.AngleAxis(ang, line) * a.rotation;
        }
    }

    // Turn the hand so its palm (palmLocal) faces `palm`, fingers roughly along `fingers`.
    private void Aim(int s, Vector3 fingers, Vector3 palm)
    {
        if (palm.sqrMagnitude < 1e-8f || palmLocal.Length <= s) return;
        Transform h = hand[s];
        Vector3 now = h.TransformDirection(palmLocal[s]);
        Quaternion turn = Quaternion.FromToRotation(now, palm.normalized);
        // only part of the way: wrists don't snap
        h.rotation = Quaternion.Slerp(Quaternion.identity, turn, 0.75f) * h.rotation;
    }
}
