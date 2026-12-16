// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR;

public partial class MonsterPlayer : MonoBehaviour
{
    public float TouchFrom(Component body, bool right)
    {
        HandPoints(right, touching);
        if (touching == null || body == null || touching.Count == 0)
        {
            return float.PositiveInfinity;
        }
        return GillaSkin.Nearest(body, touching);
    }

    public bool WouldTakeHold(Dismemberment body, Transform left, Transform right, bool rightHand)
    {
        HandPoints(rightHand, touching);
        if (Local != null)
        {
            if (Walled(Local.head.position, touching[0]))
            {
                return false;
            }
        }
        List<Vector3> points = touching;
        float near = skinTouch * Mathf.Max(transform.localScale.x, 0.4f);
        foreach (Vector3 p in points)
        {
            if (left != null && Vector3.Distance(left.position, p) < near)
            {
                return true;
            }
            if (right != null && Vector3.Distance(right.position, p) < near)
            {
                return true;
            }
        }
        if (body == null)
        {
            return false;
        }
        float d = GillaSkin.Nearest(body, points);
        if (d != float.PositiveInfinity)
        {
            return d < near;
        }
        GillaWounds wounds = GillaWounds.On(body);
        if (wounds == null)
        {
            return false;
        }
        foreach (Vector3 p in points)
        {
            if (wounds.Hit(p, near, Vector3.zero, out _, out _))
            {
                return true;
            }
        }
        return false;
    }

    // NetworkApe.limp / NetworkApe.monsterBody are not accessible from here; read them by name.
    private static T NonPublic<T>(object o, string name)
    {
        if (o == null)
        {
            return default(T);
        }
        Type type = o.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        while (type != null)
        {
            FieldInfo f = type.GetField(name, flags);
            if (f != null)
            {
                object v = f.GetValue(o);
                return v is T t ? t : default(T);
            }
            PropertyInfo pi = type.GetProperty(name, flags);
            if (pi != null)
            {
                object v = pi.GetValue(o);
                return v is T t ? t : default(T);
            }
            type = type.BaseType;
        }
        return default(T);
    }

    private static NetworkApe NearestBody(Vector3 at, float reach)
    {
        if (Local != null)
        {
            if (Walled(Local.head.position, at))
            {
                return null;
            }
        }
        NetworkApe best = null;
        float bestD = reach;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (!CanTouch(a))
            {
                continue;
            }
            if (a.Busy && !a.LetGoHere && !a.DownHere)
            {
                continue;
            }
            Vector3 headPos = a.head.position;
            Vector3 floor = FloorUnder(headPos);
            float y = floor.y + 0.05f;
            if (y <= at.y)
            {
                y = at.y;
                if (headPos.y < at.y)
                {
                    y = headPos.y;
                }
            }
            Vector3 point = new Vector3(headPos.x, y, headPos.z);
            float d = Mathf.Max(Vector3.Distance(at, point) - 0.12f, 0f);
            object limp = NonPublic<object>(a, "limp"); /* ? */
            if (limp is UnityEngine.Object ul ? ul != null : limp != null)
            {
                if (NonPublic<bool>(limp, "IsDown")) /* ? */
                {
                    Vector3 middle = NonPublic<Vector3>(limp, "Middle"); /* ? */
                    float dm = Mathf.Max(Vector3.Distance(middle, at) - 0.12f, 0f);
                    if (dm < d)
                    {
                        point = middle;
                        d = Mathf.Max(Vector3.Distance(point, at) - 0.12f, 0f);
                    }
                }
            }
            Transform[] hands = new Transform[] { a.leftHand, a.rightHand };
            for (int i = 0; i < hands.Length; i++)
            {
                Transform t = hands[i];
                if (t == null)
                {
                    continue;
                }
                if (Vector3.Distance(t.position, at) < d)
                {
                    Vector3 tp = t.position;
                    point = t.position;
                    d = Vector3.Distance(tp, at);
                }
            }
            if (d < bestD)
            {
                if (!Walled(at, point))
                {
                    best = a;
                    bestD = d;
                }
            }
        }
        return best;
    }

    private static bool Walled(Vector3 from, Vector3 to)
    {
        return Physics.Linecast(from, to, Floor, QueryTriggerInteraction.Ignore);
    }

    public static float RigOf(NetworkApe who)
    {
        float size = 1f;
        object monsterBody = NonPublic<object>(who, "monsterBody"); /* ? */
        if (monsterBody is UnityEngine.Object um ? um != null : monsterBody != null)
        {
            MonsterCatalog.Entry e = NonPublic<MonsterCatalog.Entry>(monsterBody, "entry"); /* ? */
            if (e != null)
            {
                if (!e.legs)
                {
                    float eyes = 0.5f;
                    if (Local != null)
                    {
                        eyes = Local.apeEyeHeight;
                    }
                    float armReach;
                    if (Local != null)
                    {
                        armReach = Local.apeReach;
                    }
                    else
                    {
                        armReach = 0.6f;
                    }
                    float r;
                    if (!e.hangs || e.reach <= 0f)
                    {
                        r = e.eyeHeight / eyes;
                    }
                    else
                    {
                        r = e.reach / armReach;
                    }
                    size = Mathf.Clamp(r, 0.2f, 3.5f);
                }
                else
                {
                    size = Mathf.Clamp(e.eyeHeight / 1.5f, 0.5f, 2f);
                }
                size *= NonPublic<float>(monsterBody, "sizeBy"); /* ? */
            }
        }
        return size;
    }

    public static bool Part(NetworkApe who, Vector3 hand, float reach, out ApePart part, out float away)
    {
        part = ApePart.Head;
        away = reach;
        (ApePart, Transform)[] parts = new (ApePart, Transform)[]
        {
            (ApePart.Head, who.head),
            (ApePart.ArmL, who.leftHand),
            (ApePart.ArmR, who.rightHand)
        };
        bool found = false;
        for (int i = 0; i < parts.Length; i++)
        {
            ApePart p = parts[i].Item1;
            Transform t = parts[i].Item2;
            if (t == null || who.IsTorn((int)p))
            {
                continue;
            }
            float d = Vector3.Distance(t.position, hand);
            if (d < away)
            {
                found = true;
                away = d;
                part = p;
            }
        }
        return found;
    }

    private static Vector3 FloorUnder(Vector3 from)
    {
        RaycastHit hit;
        if (Physics.Raycast(from + Vector3.up * 0.1f, Vector3.down, out hit, 8f, Floor, QueryTriggerInteraction.Ignore))
        {
        }
        else
        {
            hit.point = from + Vector3.down * 1.5f;
        }
        return hit.point;
    }

    private static bool Grip(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        bool result = false;
        if (device.isValid)
        {
            float value;
            if (device.TryGetFeatureValue(CommonUsages.grip, out value))
            {
                result = 0.7f < value;
            }
            else
            {
                result = false;
            }
        }
        return result;
    }

    private static bool Tracked(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        bool result = false;
        if (device.isValid)
        {
            bool tracked;
            bool got = device.TryGetFeatureValue(CommonUsages.isTracked, out tracked);
            result = tracked || !got;
        }
        return result;
    }

    private static bool Button(XRNode node, InputFeatureUsage<bool> usage)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        bool result = false;
        if (device.isValid)
        {
            bool pressed;
            result = device.TryGetFeatureValue(usage, out pressed) && pressed;
        }
        return result;
    }

    private static Vector2 Stick(XRNode node)
    {
        return GillaSticks.Read(node, GillaSticks.Deadzone);   // the computer's STICK DEADZONE (15% as it always was)
    }

    private static void Buzz(XRNode node, float amp, float seconds)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
        {
            device.SendHapticImpulse(0, amp, seconds);
        }
    }

    // ---- What your hands are doing, for others to ask ----
    public bool FistNow(bool right)
    {
        return Fist(right);
    }

    // Who you're holding in that hand (None: nobody).
    public Fusion.PlayerRef HeldIn(bool right)
    {
        if (held != null && heldRight == right && held.Object != null) return held.Object.InputAuthority;
        if (second != null && secondRight == right && second.Object != null) return second.Object.InputAuthority;
        return Fusion.PlayerRef.None;
    }

    // Whether your monster's hand (0 left, 1 right) has something in it: someone, a dummy, a body or a door.
    public static bool Carrying(int hand)
    {
        MonsterPlayer m = Local;
        if (m == null || !IsMonster) return false;
        bool right = hand == 1;
        if (m.held != null && m.heldRight == right) return true;
        if (m.heldDummy != null && m.heldRight == right) return true;
        if (m.second != null && m.secondRight == right) return true;
        if (m.secondDummy != null && m.secondRight == right) return true;
        if (hand >= 0 && hand < 2 && m.bodyOf[hand] >= 0) return true;
        return m.SlabIn(right);
    }

    // ---- Biting: a monster player that picks people up bites the head of the one in its hand off ----
    // Their head at your mouth (mouthReach) is in your teeth: held there BiteOffAfter seconds it comes off
    // (the user, 2026-11-30: "put the player head into your mouth and seconds later it should tear their
    // head off"); taken away before that, it's let go. With a trigger held you can also pull them away
    // (mouthPull) to tear it off at once. Desktop tests set TestBite (0..1) for the triggers.
    public static float TestBite = -1f;
    public const float BiteOffAfter = 2f;
    private static readonly Vector3 MouthFromEyes = new Vector3(0f, -0.11f, 0.09f);
    private bool biteHeld;
    private float biteFrom;
    private float bitFor;
    private int biteFrame = -10;
    private NetworkApe bitten;
    private GillaDummy bittenDummy;
    private float chewAt;
    private float gnawAt;
    private bool chewed;
    private bool spurted;

    // Heads you've bitten off (this session).
    public static int HeadsBitten { get; private set; }

    private bool Bites
    {
        get { return entry != null && entry.grabs && head != null; }
    }

    // Where your monster's mouth is now (at your size).
    public Vector3 MouthNow
    {
        get
        {
            if (head == null) return transform.position;
            return head.position + head.rotation * (MouthFromEyes * Mathf.Max(transform.localScale.x, 0.4f));
        }
    }

    // Biting someone this frame (their head in your teeth).
    public bool BitingNow
    {
        get { return biteHeld && biteFrame >= Time.frameCount - 1 && (bitten != null || bittenDummy != null); }
    }

    private void Biting()
    {
        if (!Bites)
        {
            biteHeld = false;
            return;
        }
        bool press = BiteTrigger() > 0.6f;
        float size = Mathf.Max(transform.localScale.x, 0.4f);
        Vector3 mouth = MouthNow;
        // no trigger: only while a held head is at your mouth (and stays near it once bitten)
        bool keep = press;
        if (!keep)
        {
            if (biteHeld && (bitten != null || bittenDummy != null))
                keep = Vector3.Distance(BittenHead(), mouth) <= mouthReach * size * 1.5f;
            else
                keep = HeadAtMouth(mouth, mouthReach * size);
        }
        if (!keep)
        {
            biteHeld = false;
            bitten = null;
            bittenDummy = null;
            return;
        }
        if (!biteHeld)
        {
            biteHeld = true;
            bitFor = 0f;
            chewed = false;
            spurted = false;
            bitten = null;
            bittenDummy = null;
            // whose head is at your mouth: the one in either hand
            float best = mouthReach * size;
            for (int k = 0; k < 2; k++)
            {
                NetworkApe a = k == 0 ? held : second;
                GillaDummy d = k == 0 ? heldDummy : secondDummy;
                Vector3 at;
                if (a != null && a.head != null) at = a.head.position;
                else if (d != null && d.head != null) at = d.head.position;
                else continue;
                float away = Vector3.Distance(at, mouth);
                if (away > best) continue;
                if (a != null && a.tearing != null && a.tearing.IsTorn(ApePart.Head)) continue;
                if (d != null && d.IsTorn(ApePart.Head)) continue;
                best = away;
                bitten = a;
                bittenDummy = a != null ? null : d;
            }
            if (bitten == null && bittenDummy == null) return;
            Transform hand = HandWithBitten();
            biteFrom = hand != null ? Vector3.Distance(hand.position, mouth) : 0f;
            chewAt = Time.time;
            gnawAt = Time.time + 0.18f;
            BiteBlood(BittenHead(), mouth, true);
            Buzz(XRNode.LeftHand, 0.7f, 0.12f);
            Buzz(XRNode.RightHand, 0.7f, 0.12f);
        }
        if (bitten == null && bittenDummy == null) return;
        if (bitten != null && bitten != held && bitten != second)
        {
            bitten = null;
            return;
        }
        if (bittenDummy != null && bittenDummy != heldDummy && bittenDummy != secondDummy)
        {
            bittenDummy = null;
            return;
        }
        biteFrame = Time.frameCount;
        bitFor += Time.deltaTime;
        if (Time.time >= gnawAt)
        {
            gnawAt = Time.time + 0.3f;
            chewed = true;
            BiteBlood(BittenHead(), mouth, false);
            Buzz(XRNode.LeftHand, 0.35f, 0.06f);
            Buzz(XRNode.RightHand, 0.35f, 0.06f);
        }
        if (bitFor >= BiteOffAfter)
        {
            BiteOff(mouth);
            return;
        }
        Transform h = HandWithBitten();
        if (h == null) return;
        float pulled = Vector3.Distance(h.position, mouth) - biteFrom;
        if (press && pulled >= mouthPull * size && bitFor >= 0.15f)
        {
            BiteOff(mouth);
        }
    }

    // A head of someone in your hands (a player's, a dummy's, still on) within most of your mouth.
    private bool HeadAtMouth(Vector3 mouth, float most)
    {
        for (int k = 0; k < 2; k++)
        {
            NetworkApe a = k == 0 ? held : second;
            GillaDummy d = k == 0 ? heldDummy : secondDummy;
            if (a != null && a.head != null)
            {
                if (a.tearing != null && a.tearing.IsTorn(ApePart.Head)) continue;
                if (Vector3.Distance(a.head.position, mouth) <= most) return true;
            }
            else if (d != null && d.head != null)
            {
                if (d.IsTorn(ApePart.Head)) continue;
                if (Vector3.Distance(d.head.position, mouth) <= most) return true;
            }
        }
        return false;
    }

    private Transform HandWithBitten()
    {
        if ((bitten != null && bitten == held) || (bittenDummy != null && bittenDummy == heldDummy))
            return Holding(heldRight);
        if ((bitten != null && bitten == second) || (bittenDummy != null && bittenDummy == secondDummy))
            return Holding(secondRight);
        return null;
    }

    private Vector3 BittenHead()
    {
        if (bitten != null && bitten.head != null) return bitten.head.position;
        if (bittenDummy != null && bittenDummy.head != null) return bittenDummy.head.position;
        return MouthNow;
    }

    private void BiteBlood(Vector3 headAt, Vector3 mouth, bool first)
    {
        Dismemberment d = bitten != null ? bitten.tearing : (bittenDummy != null ? bittenDummy.tearing : null);
        if (d == null || d.bloodMaterial == null) return;
        Vector3 way = (mouth - headAt).sqrMagnitude > 1e-6f ? (headAt - mouth).normalized : Vector3.up;
        Blood.Burst(Vector3.Lerp(headAt, mouth, 0.5f), way, d.bloodMaterial, first ? 0.5f : 0.3f);
        if (first && !spurted)
        {
            spurted = true;
            GillaSplatter.Around(headAt, 0.5f, d);
        }
        if (first)
        {
            // the teeth going in (the gore's bite sounds: its punch sounds in this project)
            if (biteGore == null) biteGore = Resources.Load<GillaGoreAssets>("GillaGore");
            if (biteGore != null) Sfx.Play(biteGore.biteSounds, Vector3.Lerp(headAt, mouth, 0.5f), 0.9f, 0.85f, 1f);
        }
    }

    private static GillaGoreAssets biteGore;

    // The bitten head comes off in your teeth: they die (the one in that hand).
    private void BiteOff(Vector3 at)
    {
        HeadsBitten = HeadsBitten + 1;
        Buzz(XRNode.LeftHand, 1f, 0.35f);
        Buzz(XRNode.RightHand, 1f, 0.35f);
        BiteBlood(BittenHead(), at, true);
        if (bitten != null)
        {
            NetworkApe a = bitten;
            bitten = null;
            biteHeld = false;
            if (a.Object != null && a.Object.Runner && a.Object.Runner.Exists(a.Object))
            {
                a.RPC_Tear((byte)ApePart.Head);
            }
            if (a == held) HeldDied();
            else if (a == second) AsSecond(HeldDied);
            return;
        }
        if (bittenDummy != null)
        {
            GillaDummy d = bittenDummy;
            bittenDummy = null;
            biteHeld = false;
            GillaMonsterKills.Struck(d);   // yours (the sandbox's board)
            d.Bitten();   // its head off in your teeth, for everyone (its own RPC; offline, here)
            if (d == heldDummy) DummyDied(d);
            else if (d == secondDummy) AsSecond(() => DummyDied(d));
        }
    }

    private static float BiteTrigger()
    {
        if (TestBite >= 0f) return TestBite;
        return Mathf.Max(TriggerOf(XRNode.LeftHand), TriggerOf(XRNode.RightHand));
    }

    private static float TriggerOf(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        float value;
        if (device.isValid && device.TryGetFeatureValue(CommonUsages.trigger, out value))
        {
            return value;
        }
        return 0f;
    }

    public MonsterPlayer()
    {
        maxDoorThrow = 8f;
        squashSpeed = 2.5f;
        squashReach = 0.25f;
        squashed = new Dictionary<int, float>();
        grabRadius = 0.45f;
        skinTouch = 0.07f;
        bodyTouch = 0.16f;
        smashSwing = 2f;
        smashMeet = 0.42f;
        apeEyeHeight = 0.5f;
        apeReach = 0.6f;
        graspFor = 0.25f;
        pullApart = 0.2f;
        heldReach = 0.2f;
        punchSwing = 1.5f;
        hardestThrow = 14f;
        slamSwing = 2.5f;
        punchEvery = 0.35f;
        freePunchSwing = 2f;
        punchSwingLasts = 0.2f;
        punchReach = 0.12f;
        punchShoveLimit = 5f;
        punchAfterThrow = 0.6f;
        punchShoveLeast = 2.5f;
        punchShoveMost = 4.5f;
        faster = 1.15f;
        locomotionWasOn = true;
        floatFrame = -10;
        interp = RigidbodyInterpolation.Interpolate;
        maxBodyThrow = 9f;
        backHold = 1f;
        heldDeadFor = 1.5f;
        neverHeldAfter = 3f;
        crawlSize = 1f;
        armWas = new Vector3[2];
        armSwung = new Vector3[2];
        armSwungAt = new float[2];
        armLostAt = new float[] { -10f, -10f };
        deadBody = new int[] { -1, -1 };
        deadSince = new float[2];
        bodyOf = new int[] { -1, -1 };
        bodyPart = new int[] { -1, -1 };
        ripBody = -1;
        awaitBody = -1;
        fistsFrame = -10;
        touching = new List<Vector3>(4);
        closedL = -10f;
        closedR = -10f;
    }

    static MonsterPlayer()
    {
        ApeSize = 1f;
        TestGrips = -1;
    }

    private Vector3 Squashing_g__Going_16_0(Vector3 p, bool inHand, Matrix4x4 back, float dt, Rigidbody rb)
    {
        if (!inHand)
        {
            if (rb != null && !rb.isKinematic)
            {
                return rb.GetPointVelocity(p);
            }
            return Vector3.zero;
        }
        return (p - back.MultiplyPoint3x4(p)) / dt;
    }

    private bool Squashing_g__Meets_16_1(Vector3 p, out Vector3 push, bool inHand, Matrix4x4 back, float dt, Rigidbody rb, Collider box)
    {
        push = Vector3.zero;
        Vector3 c = box.ClosestPoint(p);
        float d2 = (c - p).sqrMagnitude;
        if (d2 <= squashReach * squashReach)
        {
            Vector3 v = Squashing_g__Going_16_0(c, inHand, back, dt, rb);
            float speed = v.magnitude;
            if (squashSpeed <= speed && (d2 <= 1e-06f || 0f < Vector3.Dot(p - c, v)))
            {
                push = v.normalized;
                return true;
            }
        }
        return false;
    }
}
