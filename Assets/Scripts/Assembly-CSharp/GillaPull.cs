// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (GillaPull, ISIL + ARM64), not the original source.
// A part being pulled off (an arm, a head) or a body pulled apart at its middle: the limb stretches
// towards the pulling hand until it tears (Tearing), then springs back. Your own pulls come from
// MonsterPlayer (Mine / MineMiddle); other players' are seen from their hands closing (Watch / Closed).
using System;
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using UnityEngine;

[DefaultExecutionOrder(110)]
public partial class GillaPull : MonoBehaviour
{
    private class Limb
    {
        public Transform drawn;
        public GillaCorpse body;
        public int part;
        public Transform shoulder;
        public Transform up;
        public Transform lo;
        public Transform end;
        public Transform head;
        public Vector3 shoulderAt;
        public Vector3 loAt;
        public Vector3 endAt;
        public Vector3 upRest;
        public Vector3 loRest;
        public Vector3 endRest;
        public Vector3 headAt;
        public Vector3 upHad;
        public Vector3 loHad;
        public Vector3 offset;
        public Quaternion upTurn;
        public Quaternion loTurn;
        public Quaternion endTurn;
        public Quaternion headTurn;
        public float keepOffset;
        public float lengthUp;
        public float lengthLo;
        public float reach;
        public bool off;
        // your own head pulled at (your copies have no head renderer): your body, drawn back as the
        // grip moves, and the head bone it's measured from
        public Transform away;
        public Transform eyes;
        public Vector3 awayAt;
        public Transform spine;
        public Vector3 spineAt;
        public int across;
        public float width;
        public readonly List<(Transform, Vector3)> onSpine = new List<(Transform, Vector3)>();
    }

    private class Pull
    {
        public NetworkApe by;
        public bool right;
        public NetworkApe who;
        public GillaDummy dummy;
        public GillaCorpse body;
        public Dismemberment ape;
        public bool yours;
        public ApePart part;
        public bool middle;
        public Transform grip;
        public Transform pulling;
        public Transform holding;
        public float start;
        public float tears;
        public Vector3 from;
        public Vector3 way = Vector3.up;
        public float strain;
        public float blend;
        public float x;
        public float v;
        public bool live = true;
        public bool snapped;
        public int said;
        public readonly List<GillaPull.Limb> limbs = new List<GillaPull.Limb>();
    }

    private static readonly List<GillaPull.Pull> pulls = new List<GillaPull.Pull>();
    private static GillaPull.Pull mine;
    private readonly Dictionary<int, int> grips = new Dictionary<int, int>();
    // how far each pulled head was moved this frame (GillaPullFace keeps the face's bits in place)
    private static readonly Dictionary<Transform, Vector3> headsMoved = new Dictionary<Transform, Vector3>();

    public static float MineStrain
    {
        get
        {
            if (mine != null && mine.live && !mine.snapped)
            {
                return mine.strain;
            }
            return 0f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        pulls.Clear();
        mine = null;
        GameObject go = new GameObject("GillaPull");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<GillaPull>();
    }

    public static void Mine(Dismemberment ape, GillaCorpse body, ApePart part, Transform grip, Transform a, Transform b, float tears)
    {
        Mine(ape, body, part, false, grip, a, b, tears);
    }

    public static void MineMiddle(Dismemberment ape, Transform grip, Transform a, Transform b, float tears)
    {
        Mine(ape, null, ApePart.Head, true, grip, a, b, tears);
    }

    private static void Mine(Dismemberment ape, GillaCorpse body, ApePart part, bool middle, Transform grip, Transform a, Transform b, float tears)
    {
        // a new pull unless it's the one going on (same thing, still held, not torn)
        if (mine == null || !mine.live || mine.snapped || mine.ape != ape || mine.body != body || mine.part != part || mine.middle != middle)
        {
            if (mine != null)
            {
                mine.live = false;
            }
            mine = Pulling(ape, body, false, part, middle, grip, a, b, tears);
            if (mine == null)
            {
                return;
            }
        }
        mine.said = Time.frameCount;
    }

    // It's torn: its pull (if any) springs back. True when there was one.
    public static bool Tearing(Dismemberment ape, ApePart part)
    {
        foreach (Pull p in pulls)
        {
            if (p != null && !p.middle && p.part == part && Owns(p, ape))
            {
                Snap(p);
                return true;
            }
        }
        return false;
    }

    public static bool Tearing(GillaCorpse body, ApePart part)
    {
        foreach (Pull p in pulls)
        {
            if (p != null && !p.middle && p.body == body && p.part == part)
            {
                Snap(p);
                return true;
            }
        }
        return false;
    }

    public static void Done(Dismemberment ape)
    {
        for (int index = pulls.Count - 1; index >= 0; index--)
        {
            Pull p = pulls[index];
            if (!Owns(p, ape))
            {
                continue;
            }
            foreach (Limb l in p.limbs)
            {
                Back(l);
                if (l.body == null && l.up != null && l.lo != null)
                {
                    l.up.localScale = l.upRest;
                    l.lo.localScale = l.loRest;
                }
            }
            pulls.RemoveAt(index);
            if (p == mine)
            {
                mine = null;
            }
        }
    }

    private static bool Owns(GillaPull.Pull p, Dismemberment ape)
    {
        if (p.ape == ape)
        {
            return true;
        }
        if (!p.yours)
        {
            return false;
        }
        // you being pulled: your own copies (the bootstrap's tearing group) are the ape
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.tearing == null)
        {
            return false;
        }
        return Array.IndexOf(boot.tearing.copies, ape) >= 0;
    }

    public static void WetSnap(Vector3 at)
    {
        GillaGoreAssets assets = GillaContent.Load<GillaGoreAssets>("GillaGore");
        if (assets != null)
        {
            Sfx.Play(assets.punchSounds, at, 0.75f, 1.15f, 1.35f);
        }
    }

    private static void Snap(GillaPull.Pull p)
    {
        if (p.snapped)
        {
            return;
        }
        p.snapped = true;
        p.v = 0f;
        p.x = Mathf.SmoothStep(0f, 1f, p.strain);
        foreach (Limb l in p.limbs)
        {
            l.off = true;
            if (l.head != null)
            {
                l.head.localPosition = l.headAt;
            }
            if (l.lo != null)
            {
                l.lo.localPosition = l.loAt;
            }
            if (l.end != null)
            {
                l.end.localPosition = l.endAt;
            }
        }
    }

    private static GillaPull.Pull Pulling(Dismemberment ape, GillaCorpse body, bool yours, ApePart part, bool middle, Transform grip, Transform a, Transform b, float tears)
    {
        if (grip == null || a == null || b == null)
        {
            return null;
        }

        // the same pull again replaces the old one
        for (int index = pulls.Count - 1; index >= 0; index--)
        {
            Pull old = pulls[index];
            if (old.part == part && old.middle == middle && old.body == body && old.ape == ape && old.yours == yours)
            {
                Finish(pulls[index]);
                pulls.RemoveAt(index);
            }
        }

        Pull p = new Pull();
        p.ape = ape;
        p.body = body;
        p.part = part;
        p.yours = yours;
        p.middle = middle;
        p.grip = grip;
        p.pulling = a;
        p.holding = b;
        p.tears = Mathf.Max(tears, 0.01f);
        p.from = a.position - b.position;
        p.start = p.from.magnitude;

        if (middle)
        {
            if (ape != null)
            {
                Add(p, OfMiddle(ape, true));
            }
            else if (body != null)
            {
                Add(p, OfBodyMiddle(body));
            }
            else if (yours)
            {
                foreach (Dismemberment copy in YourCopies())
                {
                    if (copy != null)
                    {
                        Add(p, OfMiddle(copy, false));
                    }
                }
            }
        }
        else
        {
            if (ape != null)
            {
                Add(p, OfApe(ape, part, grip, true));
            }
            else if (body != null)
            {
                Add(p, OfBody(body, part, grip));
            }
            else if (yours)
            {
                foreach (Dismemberment copy in YourCopies())
                {
                    if (copy != null)
                    {
                        Add(p, OfApe(copy, part, grip, false));
                    }
                }
            }
        }

        if (p.limbs.Count == 0)
        {
            return null;
        }
        pulls.Add(p);
        return p;
    }

    // NetworkBootstrap.Instance.tearing.copies (inlined in the build's Pulling)
    private static Dismemberment[] YourCopies()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.tearing == null)
        {
            return Array.Empty<Dismemberment>();
        }
        return boot.tearing.copies;
    }

    private static void Add(GillaPull.Pull p, GillaPull.Limb l)
    {
        if (l != null)
        {
            p.limbs.Add(l);
        }
    }

    private static GillaPull.Limb OfApe(Dismemberment ape, ApePart part, Transform grip, bool drawnAlong)
    {
        Dismemberment.Part found = ape.Find(part);
        if (found == null || found.joint == null)
        {
            return null;
        }
        Limb l = new Limb();
        l.drawn = drawnAlong ? ape.transform : null;
        if (part == ApePart.Head)
        {
            if (found.renderer != null)
            {
                l.head = found.joint;
                l.headAt = l.head.localPosition;
                l.reach = Mathf.Abs(l.head.lossyScale.x) * 0.35f;
                l.offset = l.head.position - grip.position;
                return l;
            }
            if (drawnAlong)
            {
                return null;
            }
            // your own head (your copies show none): your body is drawn back against the pull
            l.away = ape.transform;
            l.awayAt = l.away.localPosition;
            l.eyes = found.joint;
            l.reach = Across(found.joint) * 0.35f;
            l.offset = found.joint.position - grip.position;
            return l;
        }
        if (found.jointOut == null)
        {
            return null;
        }
        l.up = found.joint;
        l.lo = found.jointOut;
        l.end = l.lo.Find(part == ApePart.ArmL ? "hand_L" : "hand_R");
        if (l.end == null)
        {
            return null;
        }
        Arm(l, grip);
        return l;
    }

    private static GillaPull.Limb OfBody(GillaCorpse body, ApePart part, Transform grip)
    {
        int bodyPart = GillaCorpse.Part(part);
        Limb l = new Limb();
        l.body = body;
        l.part = bodyPart;
        l.drawn = body.transform;
        if (part == ApePart.Head)
        {
            Transform head = body.HeadBone;
            if (head == null)
            {
                return null;
            }
            l.head = head;
            l.headAt = head.localPosition;
            l.headTurn = head.localRotation;
            l.reach = Mathf.Abs(head.lossyScale.x) * 0.35f;
            l.offset = head.position - grip.position;
        }
        else
        {
            if (!ArmBonesOf(body, bodyPart, out l.up, out l.lo, out l.end))
            {
                return null;
            }
            Arm(l, grip);
            l.upTurn = l.up.localRotation;
            l.loTurn = l.lo.localRotation;
            l.endTurn = l.end.localRotation;
            l.upHad = l.up.localScale;
            l.loHad = l.lo.localScale;
        }
        LimbStillOf(body, bodyPart, true);
        return l;
    }

    private static void Arm(GillaPull.Limb l, Transform grip)
    {
        l.shoulder = l.up.parent;
        l.shoulderAt = l.shoulder != null ? l.shoulder.localPosition : Vector3.zero;
        l.loAt = l.lo.localPosition;
        l.endAt = l.end.localPosition;
        Vector3 upScale = l.up.localScale;
        Vector3 loScale = l.lo.localScale;
        // the bones' rest scale, made round across (x used for y too)
        l.upRest = new Vector3(upScale.x, upScale.x, upScale.z);
        l.loRest = new Vector3(loScale.x, loScale.x, loScale.z);
        l.endRest = l.end.localScale;
        l.lengthUp = l.lo.localPosition.magnitude * Mathf.Abs(l.up.lossyScale.x);
        l.lengthLo = l.end.localPosition.magnitude * Mathf.Abs(l.up.lossyScale.x) * Mathf.Abs(l.lo.localScale.x);
        l.reach = l.lengthUp + l.lengthLo;
        l.offset = l.end.position - grip.position;
        l.keepOffset = Mathf.Clamp01((l.offset.magnitude / (l.reach / 0.6f) - 0.1f) / 0.2f);
    }

    private static float Across(Transform bone)
    {
        return Mathf.Abs(bone.lossyScale.x);
    }

    private static GillaPull.Limb OfMiddle(Dismemberment ape, bool drawnAlong)
    {
        HashSet<Transform> bones = new HashSet<Transform>();
        SkinnedMeshRenderer[] renderers = ape.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Transform spine = null;
        for (int i = 0; i < renderers.Length; i++)
        {
            Transform[] list = renderers[i].bones;
            for (int j = 0; j < list.Length; j++)
            {
                Transform bone = GillaSquish.Real(list[j]);
                if (bone != null && bones.Add(bone) && bone.name == "spine")
                {
                    spine = bone;
                }
            }
        }
        if (spine == null)
        {
            return null;
        }
        Vector3 local = spine.InverseTransformDirection(GillaWounds.On(ape).PlusX());
        int across = AcrossAxis(local);
        Limb l = new Limb();
        l.drawn = drawnAlong ? ape.transform : null;
        l.spine = spine;
        l.spineAt = spine.localScale;
        l.across = across;
        l.width = Mathf.Abs(spine.lossyScale.x) * 0.156f;
        foreach (Transform child in spine)
        {
            if (bones.Contains(child))
            {
                l.onSpine.Add((child, child.localScale));
            }
        }
        return l;
    }

    // which of the spine's own axes runs across the body (the most of the wounds' plus-x)
    private static int AcrossAxis(Vector3 local)
    {
        float x = Mathf.Abs(local.x);
        float y = Mathf.Abs(local.y);
        float z = Mathf.Abs(local.z);
        if (x < y || x < z)
        {
            return z <= y ? 1 : 2;
        }
        return 0;
    }

    // Other players' hands: a hand closing near someone held in their other hand starts a pull.
    private void Watch()
    {
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape.IsLocal || ape.fingersL == null || ape.fingersR == null)
            {
                continue;
            }
            int owner = OwnerOf(ape);
            grips.TryGetValue(owner, out int had);
            float left = ape.fingersL.grip;
            float right = ape.fingersR.grip;
            int now = (left > 0.7f ? 1 : 0) | (right > 0.7f ? 2 : 0);
            if (now == had)
            {
                continue;
            }
            grips[owner] = now;
            if (left > 0.7f && (had & 1) == 0)
            {
                Closed(ape, false);
            }
            if (right > 0.7f && (had & 2) == 0)
            {
                Closed(ape, true);
            }
        }
    }

    private static void Closed(NetworkApe by, bool right)
    {
        Transform hand = right ? by.rightHand : by.leftHand;
        Transform other = right ? by.leftHand : by.rightHand;
        if (hand == null || other == null)
        {
            return;
        }

        MonsterPlayer local = MonsterPlayer.Local;
        float rig = MonsterPlayer.RigOf(by);
        float radius = local != null ? local.grabRadius : 0.45f;
        int punches = local != null ? local.punchesBeforeRip : 0;
        float apart = local != null ? local.pullApart : 0.2f;
        Transform grip = by.HandOf(right);
        Transform otherGrip = by.HandOf(!right);
        float reach = Mathf.Max(rig, 0.4f) * radius;
        float tears = rig * apart;

        // an ape held in their other hand: the first one there is the one
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || ape == by || ape.HolderHand != otherGrip)
            {
                continue;
            }
            Vector3 handAt = hand.position;
            Vector3 middleAt = ape.head.position + ape.MiddleFromEyes;
            bool hit = MonsterPlayer.Part(ape, hand.position, reach, out ApePart part, out float away);
            float d = (handAt - middleAt).magnitude;
            bool middle = d < reach && PunchesOf(ape) >= punches;
            if (middle && hit)
            {
                middle = d < away * 1.5f;
            }
            if (hit || middle)
            {
                StartOn(by, right, ape, null, null, part, middle, grip, hand, other, tears);
            }
            return;
        }

        // a dummy held in their other hand
        foreach (GillaDummy dummy in GillaDummy.All)
        {
            if (dummy == null || !dummy.HeldBy(OwnerRefOf(by), !right) || dummy.tearing == null)
            {
                continue;
            }
            Vector3 handAt = hand.position;
            Vector3 middleAt = dummy.Middle;
            bool hit = dummy.PartNear(hand.position, reach, out ApePart part, out float away);
            float d = (handAt - middleAt).magnitude;
            bool middle = d < reach && dummy.hits >= punches;
            if (middle && hit)
            {
                middle = d < away * 1.5f;
            }
            if (hit || middle)
            {
                StartOn(by, right, null, dummy, null, part, middle, grip, hand, other, tears);
            }
            return;
        }

        // a body held in their other hand: at its rip, it's pulled apart at the middle
        GillaCorpse corpse = GillaCorpse.BodyIn(OwnerOf(by), !right);
        if (corpse == null)
        {
            return;
        }
        if (corpse.RipsHere(hand.position, reach))
        {
            StartOn(by, right, null, null, corpse, ApePart.Head, true, grip, hand, other, tears);
            return;
        }
        int nearest = corpse.NearestOn(hand.position, reach);
        if (nearest == 0)
        {
            return;
        }
        StartOn(by, right, null, null, corpse, (ApePart)(nearest - 1), false, grip, hand, other, tears);
    }

    private static void StartOn(NetworkApe by, bool right, NetworkApe who, GillaDummy dummy, GillaCorpse body, ApePart part, bool middle, Transform grip, Transform a, Transform b, float tears)
    {
        Dismemberment ape = null;
        bool yours = false;
        if (who != null && who.IsLocal)
        {
            yours = true;
        }
        else if (who != null)
        {
            ape = who.tearing;
        }
        else if (dummy != null)
        {
            ape = dummy.tearing;
        }
        Pull p = Pulling(ape, body, yours, part, middle, grip, a, b, tears);
        if (p != null)
        {
            p.by = by;
            p.right = right;
            p.who = who;
            p.dummy = dummy;
        }
    }

    // Another player's pull lasts while their hand's closed and the thing's still in their other hand.
    private static bool Still(GillaPull.Pull p)
    {
        NetworkApe by = p.by;
        if (by == null)
        {
            return false;
        }
        HandPoser fingers = p.right ? by.fingersR : by.fingersL;
        if (fingers == null || fingers.grip <= 0.7f)
        {
            return false;
        }
        Transform other = by.HandOf(!p.right);
        if (p.who != null)
        {
            if (p.who.HolderHand != other)
            {
                return false;
            }
            return p.middle || !p.who.IsTorn(p.part);
        }
        if (p.dummy != null)
        {
            if (!p.dummy.HeldBy(OwnerRefOf(by), !p.right))
            {
                return false;
            }
            return p.middle || !p.dummy.IsTorn(p.part);
        }
        if (p.body != null)
        {
            return GillaCorpse.BodyIn(OwnerOf(by), !p.right) == p.body;
        }
        return false;
    }

    // ---- stand-ins: the build reads these directly; in the project they're private ----

    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static FieldInfo ownerField, ownerRefField, punchesField;
    private static MethodInfo armBonesMethod, limbStillMethod;

    // RECOVERY: stand-in — NetworkApe.owner is private in the project (the build reads it directly)
    private static int OwnerOf(NetworkApe ape)
    {
        if (ownerField == null) ownerField = typeof(NetworkApe).GetField("owner", AnyInstance);
        return ownerField != null ? (int)ownerField.GetValue(ape) : 0;
    }

    // RECOVERY: stand-in — NetworkApe.ownerRef is private in the project
    private static PlayerRef OwnerRefOf(NetworkApe ape)
    {
        if (ownerRefField == null) ownerRefField = typeof(NetworkApe).GetField("ownerRef", AnyInstance);
        return ownerRefField != null ? (PlayerRef)ownerRefField.GetValue(ape) : default(PlayerRef);
    }

    // RECOVERY: stand-in — NetworkApe.punches is private in the project
    private static int PunchesOf(NetworkApe ape)
    {
        if (punchesField == null) punchesField = typeof(NetworkApe).GetField("punches", AnyInstance);
        return punchesField != null ? (int)punchesField.GetValue(ape) : 0;
    }

    // RECOVERY: stand-in — GillaCorpse.ArmBones is private in the project
    private static bool ArmBonesOf(GillaCorpse body, int part, out Transform up, out Transform lo, out Transform hand)
    {
        up = lo = hand = null;
        if (armBonesMethod == null) armBonesMethod = typeof(GillaCorpse).GetMethod("ArmBones", AnyInstance);
        if (armBonesMethod == null) return false;
        object[] args = { part, null, null, null };
        bool found = (bool)armBonesMethod.Invoke(body, args);
        up = (Transform)args[1];
        lo = (Transform)args[2];
        hand = (Transform)args[3];
        return found;
    }

    // RECOVERY: stand-in — GillaCorpse.LimbStill is private in the project
    private static void LimbStillOf(GillaCorpse body, int part, bool still)
    {
        if (limbStillMethod == null) limbStillMethod = typeof(GillaCorpse).GetMethod("LimbStill", AnyInstance, null, new[] { typeof(int), typeof(bool) }, null);
        limbStillMethod?.Invoke(body, new object[] { part, still });
    }
}
