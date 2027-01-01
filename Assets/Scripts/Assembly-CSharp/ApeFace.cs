// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP), not the original source.
// An ape's face: the mouth follows the voice (talk, then a shaking scream that swells the eyes), what's
// worn with it (Follow) moves its mouth too, the eyes look at the nearest other head, and a squeezed live
// ape (GillaSqueeze sets Squeezed) has its eyes and mouth drawn from the squeeze. Mimic eyes: ApeFace.Veins.cs.
using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(200)]
public partial class ApeFace : MonoBehaviour
{
    // What a squeeze does to a live ape's face (GillaSqueeze): how much it's on, the eyes' bulge, how far the
    // mouth is forced open (0..1, a scream past halfway), each eye's size and how far each is turned (degrees).
    public struct Squeeze
    {
        public float on;
        public float bulge;
        public float mouth;
        public float sizeL;
        public float sizeR;
        public Vector2 turnL;
        public Vector2 turnR;
    }

    [Header("Model")]
    public SkinnedMeshRenderer face;
    public Transform head;
    public Transform eyeL;
    public Transform eyeR;

    [Header("Voice")]
    [Tooltip("The local player's mic. Leave empty on remote players / NPCs and set ExternalLevel instead.")]
    public MicLevel mic;
    [Range(0, 1)]
    public float externalLevel;
    [Tooltip("Voice level (0..1) where the scream starts to take over.")]
    [Range(0, 1)]
    public float screamFrom = 0.7f;
    [Tooltip("How much the mouth flaps on its own while talking (the funny part).")]
    [Range(0, 1)]
    public float wobble = 0.3f;
    public float openSpeed = 14f;
    public float closeSpeed = 9f;

    [Header("Scream (user 11-04: \"make the eyes scale more... the white part of the eye scales, not the pupil... have the mouth shake a little like Animal Company does\")")]
    [Tooltip("How much bigger again the eyeballs swell at a full scream (on top of the Scream shape's own, about 1.45 times); their pupils stay the size they were. Not behind glasses (EyesCovered): there they keep their size.")]
    public float screamEyes = 0.25f;
    [Tooltip("How far the mouth shakes on a scream (a share of its opening), and how fast.")]
    public float shake = 0.16f;
    [Tooltip("How far the mouth shakes on a scream (a share of its opening), and how fast.")]
    public float shakeSpeed = 34f;
    [Tooltip("The pupil's size on the eye texture: how far down it the black reaches from the top (BludApe_Eye: 0.234).")]
    public float pupilReach = 0.234f;

    [Header("Eyes")]
    [Tooltip("Avatars with the same id are the same player (your first-person body and your mirror copy) - they never stare at each other.")]
    public int playerId;
    public float lookRange = 8f;
    public float maxEyeAngle = 40f;
    public float eyeSpeed = 12f;

    private static readonly List<ApeFace> all = new List<ApeFace>();
    private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

    private readonly List<(SkinnedMeshRenderer skin, int mouth, int scream)> alongWith = new List<(SkinnedMeshRenderer skin, int mouth, int scream)>();
    private int mouthIdx = -1;
    private int screamIdx = -1;
    private int bulgeIdx = -1;
    private int eyeSlot = -1;
    private float mouth;
    private float scream;
    private float swellShown = 1f;
    private float shapeGrowth;
    private float bulgeShown;
    private float mouthShown;
    private float screamShown;
    private ApeAvatarDriver restsWith;
    private bool restLooked;
    private Quaternion restL;
    private Quaternion restR;
    private Vector3 gazeL;
    private Vector3 gazeR;
    private Vector3 sideL;
    private Vector3 sideR;
    private Vector3 upL;
    private Vector3 upR;
    private Vector3 baseL;
    private Vector3 baseR;
    private Vector3 setL;
    private Vector3 setR;
    private Vector3 placeL;
    private Vector3 placeR;
    private Vector3 growL;
    private Vector3 growR;
    private bool held;
    private MaterialPropertyBlock eyeBlock;
    private bool ready;
    private Transform nearestHead;
    private float nearestAt = -1f;

    // The MouthOpen / Scream weights (0..100) the face shows now.
    public float MouthShown { get { return mouthShown; } }
    public float ScreamShown { get { return screamShown; } }

    public float Scream
    {
        get
        {
            if (MouthShut) return 0f;
            return scream;
        }
    }

    public float Talk
    {
        get
        {
            if (MouthShut) return 0f;
            return mouth;
        }
    }

    public bool MouthShut { get; set; }
    public bool EyesCovered { get; set; }
    public bool Mimic { get; set; }
    public float EyesOut { get; set; }
    public Squeeze Squeezed { get; set; }

    // How far a mouth is forced open (0..1) as the MouthOpen and Scream shapes (0..1): it opens over the
    // first half and screams over the second.
    public static void Mouth(float far, out float open, out float scream)
    {
        scream = Mathf.Clamp01(far + far - 1f);
        open = far < 0.5f ? Mathf.Clamp01(far + far) : 1f - scream;
    }

    public static bool Held(Transform bone, out Vector3 place, out Vector3 scale)
    {
        scale = Vector3.zero;
        place = Vector3.zero;
        ApeFace f = bone != null ? bone.GetComponentInParent<ApeFace>(true) : null;
        if (f == null || !f.held) return false;
        if (bone != f.eyeL && bone != f.eyeR) return false;
        place = bone == f.eyeL ? f.placeL : f.placeR;
        scale = bone == f.eyeL ? f.baseL : f.baseR;
        return true;
    }

    private void OnEnable()
    {
        all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (veins != null) veins.enabled = false;
    }

    private void OnDestroy()
    {
        DropVeins();
    }

    private void Start()
    {
        if (face != null && face.sharedMesh != null)
        {
            mouthIdx = face.sharedMesh.GetBlendShapeIndex("MouthOpen");
            screamIdx = face.sharedMesh.GetBlendShapeIndex("Scream");
            bulgeIdx = face.sharedMesh.GetBlendShapeIndex("EyesBulge");
            Material[] mats = face.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.Contains("Eye"))
                {
                    eyeSlot = i;
                }
            }
            shapeGrowth = EyeGrowth(face, screamIdx, eyeL, out growL);
            EyeGrowth(face, screamIdx, eyeR, out growR);
            if (face.transform.parent != null)
            {
                SkinnedMeshRenderer[] skins = face.transform.parent.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skins.Length; i++)
                {
                    SkinnedMeshRenderer skin = skins[i];
                    if (skin == null || skin == face) continue;
                    if (skin.name == "SonarGhost") continue;
                    if (skin.sharedMesh == null) continue;
                    if (alongWith.Exists(a => a.skin == skin)) continue;
                    int m = skin.sharedMesh.GetBlendShapeIndex("MouthOpen");
                    int s = skin.sharedMesh.GetBlendShapeIndex("Scream");
                    if (m < 0 && s < 0) continue;
                    alongWith.Add((skin, m, s));
                }
            }
        }
        if (eyeL != null && eyeR != null)
        {
            restL = eyeL.localRotation;
            restR = eyeR.localRotation;
            gazeL = eyeL.parent.InverseTransformDirection(transform.forward);
            gazeR = eyeR.parent.InverseTransformDirection(transform.forward);
            upL = eyeL.parent.InverseTransformDirection(transform.up);
            upR = eyeR.parent.InverseTransformDirection(transform.up);
            placeL = eyeL.localPosition;
            placeR = eyeR.localPosition;
            Vector3 side = (placeL - placeR).normalized;
            sideL = side;
            ready = true;
            sideR = -side;
        }
    }

    // A piece worn on the face (its skinned meshes with a MouthOpen or Scream shape) moves its mouth with the
    // face's; what was worn before and is gone is let go.
    public void Follow(GameObject piece)
    {
        if (piece == null) return;
        alongWith.RemoveAll(a => a.skin == null);
        SkinnedMeshRenderer[] skins = piece.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            SkinnedMeshRenderer skin = skins[i];
            if (skin == null || skin == face) continue;
            if (skin.sharedMesh == null) continue;
            if (alongWith.Exists(a => a.skin == skin)) continue;
            int m = skin.sharedMesh.GetBlendShapeIndex("MouthOpen");
            int s = skin.sharedMesh.GetBlendShapeIndex("Scream");
            if (m < 0 && s < 0) continue;
            alongWith.Add((skin, m, s));
        }
    }

    public bool Follows(SkinnedMeshRenderer skin)
    {
        return skin != null && alongWith.Exists(a => a.skin == skin);
    }

    private void LateUpdate()
    {
        if (!restLooked)
        {
            restsWith = GetComponent<ApeAvatarDriver>();
            restLooked = true;
        }
        float dt = Time.deltaTime;
        float level = mic != null ? mic.Level : externalLevel;

        float talk = level / Mathf.Max(screamFrom, 0.05f);
        if (talk < 0f)
        {
            talk = 0f;
        }
        else
        {
            float t = talk > 1f ? 1f : talk;
            if (talk > 1f || t > 0.05f)
            {
                float w = wobble;
                float noise = Mathf.PerlinNoise(Time.time * 11f, playerId * 3.7f);
                talk = t * ((1f - w) + w * noise * 1.6f);
            }
        }

        float screamTarget = Mathf.Clamp01((level - screamFrom) / Mathf.Max(1f - screamFrom, 0.05f));

        float speed = talk <= mouth ? closeSpeed : openSpeed;
        mouth = Mathf.MoveTowards(mouth, Mathf.Clamp01(talk), dt * speed);

        float sSpeed = screamTarget <= scream ? closeSpeed * 0.5f : openSpeed;
        scream = Mathf.MoveTowards(scream, screamTarget, dt * sSpeed);

        float jitter = 0f;
        if (scream > 0.01f)
        {
            float noise = Mathf.PerlinNoise(Time.time * shakeSpeed, playerId * 7.3f + 11f);
            jitter = scream * shake * (noise + noise - 1f);
        }

        float mouthW = 0f;
        float screamW = 0f;
        if (!MouthShut)
        {
            screamW = Mathf.Clamp01(jitter + scream) * 100f;
            mouthW = mouth * (1f - scream) * 100f;
        }

        // A squeeze forces the mouth open (never less than the voice has it) as far as it's on.
        Squeeze sq = Squeezed;
        if (!MouthShut && sq.on > 0f)
        {
            Mouth(sq.mouth, out float open, out float forced);
            mouthW = Mathf.Lerp(mouthW, Mathf.Max(mouthW, open * 100f) * (1f - forced), sq.on);
            screamW = Mathf.Lerp(screamW, Mathf.Max(screamW, forced * 100f), sq.on);
        }
        mouthShown = mouthW;
        screamShown = screamW;

        // Resting (ApeAvatarDriver.Resting): the face is left as it is.
        if (restsWith != null && restsWith.Resting) return;

        if (face != null && face.sharedMesh != null && face.sharedMesh.blendShapeCount > 0)
        {
            if (mouthIdx > -1) face.SetBlendShapeWeight(mouthIdx, mouthW);
            if (screamIdx > -1) face.SetBlendShapeWeight(screamIdx, screamW);
            float bulge = EyesCovered ? 0f : sq.on * sq.bulge * 100f;
            if (bulgeIdx > -1 && bulge != bulgeShown)
            {
                face.SetBlendShapeWeight(bulgeIdx, bulge);
                bulgeShown = bulge;
            }
        }

        foreach (var item in alongWith)
        {
            if (item.skin == null) continue;
            if (item.mouth > -1) item.skin.SetBlendShapeWeight(item.mouth, mouthW);
            if (item.scream > -1) item.skin.SetBlendShapeWeight(item.scream, screamW);
        }

        float opened = screamIdx >= 0 ? screamW / 100f : 0f;

        if (!ready) return;
        if (held)
        {
            eyeL.localPosition = placeL;
            eyeR.localPosition = placeR;
        }
        // A mimic's eyes don't follow anyone.
        Transform target = Mimic ? null : NearestHeadSoon();
        Aim(eyeL, restL, gazeL, sideL, upL, target, sq.turnL, sq.on, dt);
        Aim(eyeR, restR, gazeR, sideR, upR, target, sq.turnR, sq.on, dt);
        held = EyesCovered;
        if (held)
        {
            Hold(opened);
        }
        else
        {
            float k = screamEyes * scream + 1f;
            float g = MouthShut ? 1f : scream * shapeGrowth + 1f;
            float on = Mathf.Clamp01(sq.on);
            Swell(k, k * g, (sq.sizeL - 1f) * on + 1f, (sq.sizeR - 1f) * on + 1f);
        }
        Veins();
    }

    // How much the shape (the scream) grows the eyeball the bone carries (its vertices' bounds, before and
    // after), and the point it grows from in the bone's space; 0.45 when it can't be read.
    private static float EyeGrowth(SkinnedMeshRenderer smr, int shape, Transform eyeBone, out Vector3 from)
    {
        from = Vector3.zero;
        Mesh mesh = smr.sharedMesh;
        int bone = eyeBone != null ? Array.IndexOf(smr.bones, eyeBone) : -1;
        float growth = 0.45f;
        if ((bone | shape) < 0) return growth;
        if (!mesh.isReadable) return growth;
        Vector3[] deltas = new Vector3[mesh.vertexCount];
        mesh.GetBlendShapeFrameVertices(shape, mesh.GetBlendShapeFrameCount(shape) - 1, deltas, null, null);
        Vector3[] verts = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        Bounds before = new Bounds();
        Bounds after = new Bounds();
        bool any = false;
        for (int i = 0; i < verts.Length; i++)
        {
            if (weights[i].boneIndex0 != bone || weights[i].weight0 < 0.9f) continue;
            if (!any)
            {
                before = new Bounds(verts[i], Vector3.zero);
                after = new Bounds(verts[i] + deltas[i], Vector3.zero);
            }
            any = true;
            before.Encapsulate(verts[i]);
            after.Encapsulate(verts[i] + deltas[i]);
        }
        if (!any) return growth;
        if (before.size.magnitude <= 1e-06f) return growth;
        growth = Mathf.Max(0f, after.size.magnitude / before.size.magnitude - 1f);
        if (growth > 0.0001f)
        {
            Matrix4x4[] bindposes = mesh.bindposes;
            Vector3 pivot = (before.center * (growth + 1f) - after.center) / growth;
            from = bindposes[bone].MultiplyPoint3x4(pivot);
        }
        return growth;
    }

    // The eye's size without the swell.
    public Vector3 Unswelled(Transform eye)
    {
        if (ready)
        {
            if (eye == eyeL) return baseL;
            if (eye == eyeR) return baseR;
        }
        return eye.localScale;
    }

    private void Swell(float k, float total, float left, float right)
    {
        if ((eyeL.localScale - setL).sqrMagnitude > 1e-10f)
        {
            baseL = eyeL.localScale;
        }
        if ((eyeR.localScale - setR).sqrMagnitude > 1e-10f)
        {
            baseR = eyeR.localScale;
        }
        if (baseL.x > 0f && baseR.x > 0f && (baseL - baseR).sqrMagnitude >= 1e-10f)
        {
            Vector3 smaller = baseL.x < baseR.x ? baseL : baseR;
            baseL = smaller;
            baseR = smaller;
        }
        setL = baseL * (k * left);
        eyeL.localScale = setL;
        setR = baseR * (k * right);
        eyeR.localScale = setR;
        Pupils(total);
    }

    private void Hold(float open)
    {
        float k = shapeGrowth * open + 1f;
        HoldOne(eyeL, ref baseL, ref setL, placeL, growL, k);
        HoldOne(eyeR, ref baseR, ref setR, placeR, growR, k);
        Pupils(1f);
    }

    private static void HoldOne(Transform eye, ref Vector3 size, ref Vector3 set, Vector3 place, Vector3 from, float k)
    {
        if ((eye.localScale - set).sqrMagnitude > 1e-10f)
        {
            size = eye.localScale;
        }
        set = size / k;
        eye.localScale = set;
        Quaternion rotation = eye.localRotation;
        float f = 1f - 1f / k;
        Vector3 point = new Vector3(f * (from.x * size.x), f * (from.y * size.y), f * (from.z * size.z));
        eye.localPosition = place + rotation * point;
    }

    // Keeps the pupils their size on a swollen eye (the eye texture's ST); a mimic's look bigger.
    private void Pupils(float total)
    {
        float bulge = Mimic ? 1.25f : 1f;
        if (eyeSlot < 0) return;
        float shown = bulge * total;
        if (Mathf.Abs(shown - 1f) < 0.001f && Mathf.Abs(swellShown - 1f) < 0.001f) return;
        swellShown = shown;
        float reach = pupilReach * Mathf.PI;
        float s = Mathf.Clamp01(Mathf.Sin(Mathf.Min(reach, Mathf.PI / 2f)) / total);
        float angle = Mathf.Asin(s);
        float scale = 1f;
        if (angle > 0.001f)
        {
            scale = Mathf.Max(1f, reach / angle);
        }
        float y = scale / bulge;
        eyeST = new Vector4(1f, y, 0f, 1f - y);
        if (eyeBlock == null)
        {
            eyeBlock = new MaterialPropertyBlock();
        }
        face.GetPropertyBlock(eyeBlock, eyeSlot);
        eyeBlock.SetVector(BaseMapST, new Vector4(1f, y, 0f, 1f - y));
        face.SetPropertyBlock(eyeBlock, eyeSlot);
    }

    // The closest other head, looked for again every 0.15 to 0.25 seconds.
    private Transform NearestHeadSoon()
    {
        float now = Time.time;
        if (now < nearestAt) return nearestHead;
        nearestAt = now + 0.15f + UnityEngine.Random.value * 0.1f;
        nearestHead = ClosestOtherHead();
        return nearestHead;
    }

    private Transform ClosestOtherHead()
    {
        if (head == null) return null;
        float best = lookRange * lookRange;
        Transform result = null;
        foreach (ApeFace other in all)
        {
            if (other == this) continue;
            if (other.playerId == playerId) continue;
            if (other.head == null) continue;
            float d = (other.head.position - head.position).sqrMagnitude;
            if (d < best)
            {
                result = other.head;
                best = d;
            }
        }
        return result;
    }

    private void Aim(Transform eye, Quaternion rest, Vector3 gaze, Vector3 side, Vector3 up, Transform target, Vector2 squeezed, float squeeze, float dt)
    {
        Quaternion goal = TurnedOut(gaze, side, EyesOut) * rest;
        if (target != null)
        {
            Transform parent = eye.parent;
            Vector3 dir = (target.position + target.up * 0.08f - eye.position).normalized;
            Vector3 local = parent.InverseTransformDirection(dir);
            Vector3 look = Vector3.RotateTowards(gaze, local, maxEyeAngle * 0.017453292f, 0f);
            goal = Quaternion.FromToRotation(gaze, look) * goal;
        }
        if (squeeze > 0f)
        {
            goal = Quaternion.Slerp(goal, Turned(gaze, side, up, squeezed) * rest, squeeze);
        }
        float t = 1f - Mathf.Exp(-(eyeSpeed * (squeeze * 4f + 1f)) * dt);
        eye.localRotation = Quaternion.Slerp(eye.localRotation, goal, t);
    }

    // Turned by.y degrees about gaze x up, then by.x degrees about gaze x side.
    public static Quaternion Turned(Vector3 gaze, Vector3 side, Vector3 up, Vector2 by)
    {
        return Quaternion.AngleAxis(by.y, Vector3.Cross(gaze, up)) * Quaternion.AngleAxis(by.x, Vector3.Cross(gaze, side));
    }

    private static Quaternion TurnedOut(Vector3 gaze, Vector3 side, float degrees)
    {
        return Quaternion.AngleAxis(degrees, Vector3.Cross(gaze, side));
    }
}
