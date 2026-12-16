// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// MonsterDisplay: a monster to look at (GILLA-LAB's try-on tube, MONSTERS tab): its model alone,
// out of its catalog prefab, with no brain, network or colliders; its Animator idles. Shown off,
// it holds its right arm up in front of it so its hand is seen (the robot's turns into its saw over
// and over: RobotSaw.demo). Posed() is the bounds it takes up once posed, to fit it in a space.
using UnityEngine;

public class MonsterDisplay : MonoBehaviour
{
    public MonsterCatalog.Entry entry;
    public bool showOff;
    private Transform up;
    private Transform lo;
    private Transform end;
    private Transform i1;
    private Transform p1;
    private bool hinge;
    private Vector3 alongUp;
    private Vector3 hingeUp;
    private Vector3 alongLo;
    private Quaternion restRel = Quaternion.identity;
    private Quaternion handRest = Quaternion.identity;
    private bool rested;
    private readonly MonsterAvatar.Swing swing = new MonsterAvatar.Swing();

    public static MonsterDisplay Make(MonsterCatalog.Entry e, bool showOff)
    {
        if (e == null || e.prefab == null)
        {
            return null;
        }
        Transform src = e.prefab.transform.Find("Model");
        if (src == null)
        {
            return null;
        }
        GameObject go = new GameObject("MonsterDisplay_" + e.name);
        MonsterDisplay d = go.AddComponent<MonsterDisplay>();
        d.entry = e;
        d.showOff = showOff;
        GameObject m = Instantiate(src.gameObject, go.transform, false);
        m.name = "Model";
        foreach (Collider c in m.GetComponentsInChildren<Collider>(true))
        {
            Destroy(c);
        }
        MonsterAnimEvents ev = m.GetComponent<MonsterAnimEvents>();
        if (ev != null)
        {
            ev.brain = null;
        }
        RobotSaw saw = m.GetComponent<RobotSaw>();
        if (saw != null)
        {
            saw.demo = showOff;
        }
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform B(string n)
        {
            foreach (Transform t in m.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == n)
                {
                    return t;
                }
            }
            return null;
        }

        d.up = B("upperarm_R");
        d.lo = B("lowerarm_R");
        d.end = B("hand_R");
        d.i1 = B("index1_R");
        d.p1 = B("pinkie1_R");
        d.hinge = e.hingeArms;
        // The arm's elbow at rest, as a played monster's is read (MonsterAvatar's hinge elbows).
        d.rested = MonsterAvatar.HingeRestOf(m.transform, go.transform, d.up, d.lo, d.end, out d.alongUp, out d.hingeUp, out d.alongLo, out d.restRel, out float straight, out d.handRest);
        return d;
    }

    // Where it is once posed (world), from its renderers.
    public static Bounds Posed(GameObject go)
    {
        Bounds b = new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.zero);
        if (go == null)
        {
            return b;
        }
        MonsterDisplay d = go.GetComponent<MonsterDisplay>();
        if (d != null)
        {
            Animator anim = go.GetComponentInChildren<Animator>();
            if (anim != null && anim.isActiveAndEnabled)
            {
                anim.Update(0f);
            }
            d.HoldUp();
        }
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!any)
            {
                b = r.bounds;
                any = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }
        return b;
    }

    private void LateUpdate()
    {
        if (showOff)
        {
            HoldUp();
        }
    }

    // The right arm up and out in front, the elbow bent down and out, the hand on along the
    // forearm: a hinge elbow (the robot's, the Pickaxe's) bent only about its hinge, as when played.
    private void HoldUp()
    {
        if (!rested || up == null || lo == null || end == null)
        {
            return;
        }
        Transform body = transform;
        float reach = (lo.position - up.position).magnitude + (end.position - lo.position).magnitude;
        if (reach < 1e-4f)
        {
            return;
        }
        Vector3 target = up.position + (body.forward * 0.62f + body.up * 0.18f + body.right * 0.12f).normalized * (reach * 0.72f);
        Vector3 pole = -body.up * 0.7f + body.right * 0.45f;
        if (hinge)
        {
            MonsterAvatar.HingeReach(up, lo, end, target, alongUp, hingeUp, alongLo, restRel, pole, 1f, Quaternion.identity, handRest, false, swing);
            return;
        }
        // No hinge: the upper arm toward a bent elbow's place, then the forearm on to the target.
        float a = (lo.position - up.position).magnitude;
        float b = (end.position - lo.position).magnitude;
        Vector3 toT = target - up.position;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(a - b) + 1e-4f, (a + b) * 0.999f);
        Vector3 t = toT.normalized;
        Vector3 p = Vector3.ProjectOnPlane(pole, t).normalized;
        float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        float alpha = Mathf.Acos(cosA);
        Vector3 elbowWay = t * Mathf.Cos(alpha) + p * Mathf.Sin(alpha);
        up.rotation = Quaternion.FromToRotation(up.TransformDirection(alongUp), elbowWay) * up.rotation;
        Vector3 fore = up.position + t * d - lo.position;
        lo.rotation = Quaternion.FromToRotation(lo.TransformDirection(alongLo), fore) * lo.rotation;
        end.rotation = lo.rotation * handRest;
    }
}
