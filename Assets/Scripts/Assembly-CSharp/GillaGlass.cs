// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using Random = UnityEngine.Random;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(BoxCollider), typeof(MeshRenderer))]
public partial class GillaGlass : MonoBehaviour
{
    private class Shard
    {
        public Transform t;
        public Mesh mesh;
        public MeshRenderer r;
        public Rigidbody body;
        public BoxCollider box;
        // One printed decal (frost / snowflake) per Print, as children of the shard.
        public Mesh[] pm;
        public MeshRenderer[] pr;

        public Shard()
        {
        }
    }

    // A flat dressing (GillaGlassDressing part) lying on the pane, mapped into the pane's own frame so it
    // can be cut along with the glass: uv = o + a * x + b * y, x/y along the pane's right/up.
    private class Print
    {
        public Renderer src;
        public Material mat;
        public Color color;
        public bool front;
        public bool flip;
        public Vector2 o;
        public Vector2 a;
        public Vector2 b;

        public Print()
        {
        }
    }

    private struct Track
    {
        public Vector3 at;
        public Vector3 v;
        public float clear;
    }

    [Tooltip("How fast (m/s) you yourself, your body and not just a hand, have to be going into the glass to break it: a run, not a tap (whichever of you meets it first, head, body or a hand).")]
    public float runSpeed;
    [Tooltip("Seconds until a broken pane is back.")]
    public float regrow;
    [Tooltip("How many shards burst from where it was hit (two for each spoke of the crack, so an even number).")]
    public int shardCount;
    [Tooltip("How far out from the hit the shards reach, as a share of the way to the pane's edge.")]
    [Range(0.1f, 1f)]
    public float shardReach;
    [Tooltip("How see-through the shards are next to the pane: 0.35 is about a third as solid as the glass they came from.")]
    [Range(0f, 2f)]
    public float shardOpacity;
    [Tooltip("How much of your speed you keep, crashing through it.")]
    [Range(0.3f, 1f)]
    public float slowTo;
    [Tooltip("Played where it breaks (one of them, at a random pitch).")]
    public AudioClip[] breakSounds;
    private const float ShardLife = 3.5f;
    private const float ShardFade = 0.5f;
    private const float BreakFade = 0.3f;
    private const float FadeSeconds = 0.4f;
    private static readonly int FadeId;
    private const int ShardLayer = 2;
    private const float Teleport = 25f;
    private const float Lift = 0.003f;
    private static readonly Dictionary<int, GillaGlass> panes;
    private static readonly Dictionary<ValueTuple<Material, float>, Material> shardMats;
    private static int notShards;
    private BoxCollider solid;
    private MeshRenderer glass;
    private MaterialPropertyBlock block;
    private int id;
    private bool broken;
    private bool tracking;
    private float brokenAt;
    private float fade;
    private Track head;
    private Track body;
    private Track handL;
    private Track handR;
    private Shard[] shards;
    private readonly List<GillaGlassDressing> dressings;
    private List<Print> prints;
    private Print[] built;
    private static readonly int ColorId;
    private const float Smooth = 0.05f;
    private const float ClearGap = 0.06f;
    private const float ClearFor = 0.3f;

    public string LastBreak { get; private set; }

    public bool IsBroken
    {
        get { return broken; }
    }

    public int ShardsOut
    {
        get
        {
            int count = 0;
            if (shards != null)
            {
                for (int i = 0; i < shards.Length; i++)
                {
                    if (shards[i].t.gameObject.activeSelf) count++;
                }
            }
            return count;
        }
    }

    private void Awake()
    {

        solid = GetComponent<BoxCollider>();
        glass = GetComponent<MeshRenderer>();
        if (notShards >= 0) return;
        notShards = LayerMask.GetMask(new string[] { "PlayerRig", "FirstPerson", "MirrorOnly", "Buttons", "Apes" }) | 4;
    }

    private void OnEnable()
    {

        id = StableId();
        panes[id] = this;
    }

    private void OnDisable()
    {
        GillaGlass found;
        if (panes.TryGetValue(id, out found))
        {
            if (found == this)
            {
                panes.Remove(id);
            }
        }
    }

    private void OnDestroy()
    {
        DropShards();
    }

    private void DropShards()
    {
        if (shards == null) return;
        for (int i = 0; i < shards.Length; i++)
        {
            Shard s = shards[i];
            if (s.mesh != null) Destroy(s.mesh);
            if (s.pm != null)
            {
                for (int j = 0; j < s.pm.Length; j++)
                {
                    if (s.pm[j] != null) Destroy(s.pm[j]);
                }
            }
            if (s.t != null) Destroy(s.t.gameObject);
        }
        shards = null;
    }

    public void Dress(GillaGlassDressing d)
    {
        if (d != null && !dressings.Contains(d))
        {
            dressings.Add(d);
            prints = null;
        }
    }

    public void Undress(GillaGlassDressing d)
    {
        if (dressings.Remove(d))
        {
            prints = null;
        }
    }

    // Is this dressing part one of the ones printed onto the shards (so it goes the moment the pane breaks)?
    public bool Printed(Renderer r)
    {
        foreach (Print p in Prints())
        {
            if (p.src == r) return true;
        }
        return false;
    }

    private List<Print> Prints()
    {
        if (prints != null) return prints;
        prints = new List<Print>();
        if (solid == null) return prints;
        Vector3 c, u, w, n;
        float hw, hh, ht;
        Frame(out c, out u, out w, out n, out hw, out hh, out ht);
        if (dressings == null) return prints;
        foreach (GillaGlassDressing d in dressings)
        {
            if (d == null) continue;
            Renderer[] parts = d.Parts;
            if (parts == null) continue;
            for (int i = 0; i < parts.Length; i++)
            {
                Print p = Printable(parts[i], c, u, w, n);
                if (p != null) prints.Add(p);
            }
        }
        return prints;
    }

    // A dressing part can be printed when it is a flat, readable mesh lying on the pane whose uvs are a plain
    // linear map of the pane's x/y (so the same map works for any piece cut out of it).
    private static Print Printable(Renderer r, Vector3 c, Vector3 u, Vector3 w, Vector3 n)
    {
        if (r == null) return null;
        MeshFilter mf = r.GetComponent<MeshFilter>();
        if (mf == null) return null;
        Mesh mesh = mf.sharedMesh;
        if (mesh == null || !mesh.isReadable) return null;
        Material mat = r.sharedMaterial;
        if (mat == null) return null;
        Vector3[] verts = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] tris = mesh.triangles;
        if (verts.Length < 3 || uv.Length != verts.Length || tris.Length < 3) return null;
        int count = verts.Length;
        Vector3[] world = new Vector3[count];
        Transform tr = r.transform;
        float meanX = 0f, meanY = 0f, meanZ = 0f;
        Vector2 meanUV = Vector2.zero;
        for (int i = 0; i < count; i++)
        {
            world[i] = tr.TransformPoint(verts[i]);
            Vector3 d = world[i] - c;
            meanX += Vector3.Dot(u, d);
            meanY += Vector3.Dot(w, d);
            meanZ += Vector3.Dot(n, d);
            meanUV += uv[i];
        }
        meanX /= count;
        meanY /= count;
        meanZ /= count;
        meanUV /= count;
        if (Mathf.Abs(meanZ) > 0.1f) return null;
        float sxx = 0f, sxy = 0f, syy = 0f;
        Vector2 sxu = Vector2.zero, syu = Vector2.zero;
        for (int i = 0; i < count; i++)
        {
            Vector3 d = world[i] - c;
            if (Mathf.Abs(Vector3.Dot(n, d) - meanZ) > 0.02f) return null;
            float dx = Vector3.Dot(u, d) - meanX;
            float dy = Vector3.Dot(w, d) - meanY;
            Vector2 du = uv[i] - meanUV;
            sxx += dx * dx;
            sxy += dx * dy;
            syy += dy * dy;
            sxu += du * dx;
            syu += du * dy;
        }
        float det = sxx * syy - sxy * sxy;
        if (Mathf.Abs(det) < 1e-8f) return null;
        Vector2 a = (sxu * syy - syu * sxy) / det;
        Vector2 b = (syu * sxx - sxu * sxy) / det;
        Vector2 o = meanUV - a * meanX - b * meanY;
        for (int i = 0; i < count; i++)
        {
            Vector3 d = world[i] - c;
            Vector2 fit = o + a * Vector3.Dot(u, d) + b * Vector3.Dot(w, d);
            if ((fit - uv[i]).magnitude > 0.01f) return null;
        }
        Vector3 cr = Vector3.Cross(world[tris[1]] - world[tris[0]], world[tris[2]] - world[tris[0]]);
        Print p = new Print();
        p.src = r;
        p.mat = r.sharedMaterial;
        p.front = meanZ >= 0f;
        p.flip = Vector3.Dot(n, cr) < 0f;
        p.o = o;
        p.a = a;
        p.b = b;
        p.color = p.mat.HasProperty(ColorId) ? p.mat.GetColor(ColorId) : Color.white;
        return p;
    }

    private int StableId()
    {
        StringBuilder sb = new StringBuilder();
        Transform tr = transform;
        while (tr != null)
        {
            sb.Insert(0, "/" + tr.name);
            tr = tr.parent;
        }
        Vector3 p = transform.position;
        sb.Append('@').Append(Mathf.RoundToInt(p.x * 100f)).Append(',').Append(Mathf.RoundToInt(p.y * 100f)).Append(',').Append(Mathf.RoundToInt(p.z * 100f));
        string s = sb.ToString();
        uint h = 0x811c9dc5;
        for (int i = 0; i < s.Length; i++)
        {
            h = unchecked((h ^ s[i]) * 0x1000193);
        }
        return unchecked((int)h);
    }

    private void Update()
    {
        if (broken)
        {
            WhileBroken();
            return;
        }
        if (fade >= 0f)
        {
            FadeIn();
        }
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null || player.headCollider == null || player.bodyCollider == null)
        {
            tracking = false;
            return;
        }
        float dt = Time.deltaTime;
        CapsuleCollider bodyCol = player.bodyCollider;
        Vector3 headPos = player.headCollider.transform.position;
        Vector3 bodyPos = bodyCol.transform.TransformPoint(bodyCol.center);
        Vector3 left = Hand(player.leftHandTransform, player.leftHandOffset);
        Vector3 right = Hand(player.rightHandTransform, player.rightHandOffset);
        float now = Time.time;
        if (!tracking || dt <= 0f)
        {
            head.v = Vector3.zero;
            head.at = headPos;
            head.clear = now;
            body.v = Vector3.zero;
            body.at = bodyPos;
            body.clear = now;
            handL.at = left;
            handL.v = Vector3.zero;
            handL.clear = now;
            handR.at = right;
            handR.v = Vector3.zero;
            handR.clear = now;
            tracking = true;
            return;
        }
        float k = 1f - Mathf.Exp(dt / -0.05f);
        Follow(ref head, headPos, dt, k);
        Follow(ref body, bodyPos, dt, k);
        Follow(ref handL, left, dt, k);
        Follow(ref handR, right, dt, k);
        float ahead = dt + dt + Time.fixedDeltaTime;
        float handR0 = player.minimumRaycastDistance;
        float headR = player.headCollider.radius * Biggest(player.headCollider.transform);
        Vector3 atHead, atBody, atL, atR;
        bool hitHead = Meets(ref head, headR, ahead, now, out atHead);
        float bodyR = bodyCol.radius * Biggest(bodyCol.transform);
        bool hitBody = Meets(ref body, bodyR, ahead, now, out atBody);
        bool hitL = Meets(ref handL, handR0, ahead, now, out atL) && !player.HandOff(false);
        bool hitR = Meets(ref handR, handR0, ahead, now, out atR) && !player.HandOff(true);
        float speed = Into(body);
        if (speed < runSpeed) return;
        if (hitHead)
        {
            BreakByYou(atHead, body.v, true, true, string.Format("your head, you going {0:F1} m/s into it", speed));
        }
        else if (hitBody)
        {
            BreakByYou(atBody, body.v, true, true, string.Format("your body, going {0:F1} m/s into it", speed));
        }
        else if (hitL)
        {
            BreakByYou(atL, body.v, true, false, string.Format("your left hand, you going {0:F1} m/s into it", speed));
        }
        else if (hitR)
        {
            BreakByYou(atR, body.v, false, true, string.Format("your right hand, you going {0:F1} m/s into it", speed));
        }
    }

    private static void Follow(ref Track t, Vector3 now, float dt, float k)
    {
        Vector3 prev = t.at;
        t.at = now;
        Vector3 vel = (now - prev) / dt;
        if (vel.sqrMagnitude <= 625f)
        {
            t.v = Vector3.Lerp(t.v, vel, k);
        }
        else
        {
            t.v = Vector3.zero;
        }
    }

    private static Vector3 Hand(Transform controller, Vector3 offset)
    {
        if (controller != null)
        {
            return controller.position + controller.rotation * offset;
        }
        return Vector3.one * 1e6f;
    }

    private static float Biggest(Transform t)
    {
        Vector3 s = t.lossyScale;
        return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));   // no array each call
    }

    private void Frame(out Vector3 c, out Vector3 u, out Vector3 w, out Vector3 n, out float hw, out float hh, out float ht)
    {
        Transform tr = transform;
        Vector3 scale = tr.lossyScale;
        c = tr.TransformPoint(solid.center);
        u = tr.right;
        w = tr.up;
        n = tr.forward;
        hw = Mathf.Abs(scale.x * solid.size.x) * 0.5f;
        hh = Mathf.Abs(scale.y * solid.size.y) * 0.5f;
        ht = Mathf.Abs(scale.z * solid.size.z) * 0.5f;
    }

    private bool Meets(ref Track t, float r, float ahead, float now, out Vector3 at)
    {
        at = Vector3.zero;
        Vector3 c, u, w, n;
        float hw, hh, ht;
        Frame(out c, out u, out w, out n, out hw, out hh, out ht);
        Vector3 d = t.at - c;
        float x = Vector3.Dot(d, u);
        if (Mathf.Abs(x) <= r * 0.5f + hw)
        {
            float y = Vector3.Dot(d, w);
            if (Mathf.Abs(y) <= r * 0.5f + hh)
            {
                float z = Vector3.Dot(d, n);
                float gap = Mathf.Abs(z) - ht - r;
                float clear;
                if (gap <= 0.06f)
                {
                    clear = t.clear;
                }
                else
                {
                    t.clear = now;
                    clear = now;
                }
                if (now - clear <= 0.3f)
                {
                    float side = z >= 0f ? 1f : -1f;
                    float closing = Mathf.Max(-(side * Vector3.Dot(n, t.v)), 0f);
                    if (gap <= closing * ahead + 0.01f)
                    {
                        float cx = Mathf.Clamp(x, -hw, hw);
                        float cy = Mathf.Clamp(y, -hh, hh);
                        at = c + u * cx + w * cy;
                        return true;
                    }
                }
                return false;
            }
        }
        t.clear = now;
        return false;
    }

    private float Into(Track t)
    {
        Vector3 fwd = transform.forward;
        Vector3 c = transform.TransformPoint(solid.center);
        float side = Vector3.Dot(fwd, t.at - c) >= 0f ? 1f : -1f;
        return -(side * Vector3.Dot(fwd, t.v));
    }

    public void Click(Vector3 at, Vector3 push)
    {
        if (!broken)
        {
            LastBreak = "a click";
            Break(at, push);
            NetworkApe local = NetworkApe.Local;
            if (local != null)
            {
                if (local.Object != null)
                {
                    if (local.Object.Runner)
                    {
                        if (local.Object.Runner.Exists(local.Object) /* ? */)
                        {
                            local.RPC_BreakGlass(id, at, push);
                        }
                    }
                }
            }
        }
    }

    public void Struck(Vector3 at, Vector3 push)
    {
        if (broken) return;
        LastBreak = "a hit";
        Break(at, push);
        GillaQuests.Report(GillaQuests.Stat.Glass, 1);
        NetworkApe local = NetworkApe.Local;
        if (local == null) return;
        if (local.Object == null) return;
        if (!local.Object.Runner) return;
        if (!local.Object.Runner.Exists(local.Object) /* ? */) return;
        local.RPC_BreakGlass(id, at, push);
    }

    private void BreakByYou(Vector3 at, Vector3 push, bool left, bool right, string how)
    {
        LastBreak = how;
        Break(at, push);
        GillaQuests.Report(GillaQuests.Stat.Glass, 1);
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player != null)
        {
            player.Slow(slowTo);
        }
        if (left) Buzz(XRNode.LeftHand);
        if (right) Buzz(XRNode.RightHand);
        NetworkApe local = NetworkApe.Local;
        if (local == null) return;
        if (local.Object == null) return;
        if (!local.Object.Runner) return;
        if (!local.Object.Runner.Exists(local.Object) /* ? */) return;
        local.RPC_BreakGlass(id, at, push);
    }

    private static void Buzz(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
        {
            device.SendHapticImpulse(0, 0.9f, 0.15f);
        }
    }

    public static void BrokenByOther(int pane, Vector3 at, Vector3 push)
    {
        GillaGlass g;
        if (panes.TryGetValue(pane, out g))
        {
            g.Break(at, push);
        }
    }

    public void Break(Vector3 at, Vector3 push)
    {
        if (broken) return;
        broken = true;
        brokenAt = Time.time;
        solid.enabled = false;
        glass.enabled = true;
        fade = -1f;
        SetFade(glass, 1f);
        Shatter(at, push);
        Sfx.Play(breakSounds, at, 1f, 0.9f, 1.1f);
    }

    private void WhileBroken()
    {
        float since = Time.time - brokenAt;
        if (glass.enabled)
        {
            float f = since / -0.3f + 1f;
            if (f <= 0f)
            {
                glass.enabled = false;
                glass.SetPropertyBlock(null);
            }
            else
            {
                SetFade(glass, f);
            }
        }
        if (shards != null)
        {
            float shardF = 1f - ((since - 3.5f) + (since - 3.5f));
            for (int i = 0; i < shards.Length; i++)
            {
                Shard s = shards[i];
                if (!s.t.gameObject.activeSelf) continue;
                if (shardF > 0f)
                {
                    if (s.t.position.y >= transform.position.y - 40f)
                    {
                        if (shardF < 1f)
                        {
                            SetFade(s.r, shardF);
                            if (s.pr != null)
                            {
                                for (int j = 0; j < s.pr.Length; j++)
                                {
                                    if (built != null && j < built.Length && built[j] != null)
                                    {
                                        Tint(s.pr[j], built[j].color, shardF);
                                    }
                                }
                            }
                        }
                        continue;
                    }
                }
                s.t.gameObject.SetActive(false);
            }
        }
        if (since < regrow || YouAreInIt()) return;
        broken = false;
        solid.enabled = true;
        glass.enabled = true;
        fade = 0f;
        SetFade(glass, 0f);
        if (shards == null) return;
        for (int i = 0; i < shards.Length; i++)
        {
            shards[i].t.gameObject.SetActive(false);
        }
    }

    private void SetFade(Renderer r, float f)
    {
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        block.Clear();
        block.SetFloat(FadeId, f);
        r.SetPropertyBlock(block);
    }

    private void Tint(Renderer r, Color c, float k)
    {
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        block.Clear();
        c.a *= k;
        block.SetColor(ColorId, c);
        r.SetPropertyBlock(block);
    }

    private bool YouAreInIt()
    {
        GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
        if (player == null) return false;
        if (player.headCollider == null) return false;
        if (player.bodyCollider == null) return false;
        CapsuleCollider col = player.bodyCollider;
        float seg = Mathf.Max(col.height * 0.5f - col.radius, 0f);
        float segScale = Biggest(col.transform);
        float radius = col.radius * Biggest(col.transform);
        Vector3 center = col.transform.TransformPoint(col.center);
        Vector3 up = col.transform.up;
        Vector3 headPos = player.headCollider.transform.position;
        float headR = player.headCollider.radius * Biggest(player.headCollider.transform);
        if (Inside(headPos, headR)) return true;
        if (Inside(center, radius)) return true;
        Vector3 offset = up * (seg * segScale);
        if (Inside(center + offset, radius)) return true;
        return Inside(center - offset, radius) /* ? */;
    }

    private bool Inside(Vector3 p, float r)
    {
        Vector3 c, u, w, n;
        float hw, hh, ht;
        Frame(out c, out u, out w, out n, out hw, out hh, out ht);
        Vector3 d = p - c;
        bool result = false;
        if (Mathf.Abs(Vector3.Dot(d, n)) < ht + r)
        {
            if (hw + r <= Mathf.Abs(Vector3.Dot(d, u)))
            {
                result = false;
            }
            else
            {
                result = Mathf.Abs(Vector3.Dot(d, w)) < hh + r;
            }
        }
        return result;
    }

    private void FadeIn()
    {
        float f = fade + Time.deltaTime / 0.4f;
        fade = f;
        if (f >= 1f)
        {
            fade = -1f;
            glass.SetPropertyBlock(null);
            return;
        }
        SetFade(glass, f);
    }

    private void Shatter(Vector3 at, Vector3 push)
    {
        Vector3 c, u, w, n;
        float hw, hh, ht;
        Frame(out c, out u, out w, out n, out hw, out hh, out ht);
        Vector3 scale = transform.lossyScale;
        Vector3 d = at - c;
        float px = Mathf.Clamp(Vector3.Dot(d, u), hw * -0.8f, hw * 0.8f);
        float py = Mathf.Clamp(Vector3.Dot(d, w), hh * -0.8f, hh * 0.8f);
        Vector2 hit = new Vector2(px, py);
        int spokes = shardCount / 2 > 3 ? shardCount / 2 : 3;
        int printCount = Prints().Count;
        float depth = Mathf.Abs(scale.z) * 0.5f;
        float turn = Random.value * Mathf.PI * 2f;
        // Each spoke of the crack: inner ring, middle ring (the reach), a third ring part way out to the edge,
        // and where it meets the edge. With prints on the pane all of it comes out (out to the frame), so the
        // frost goes with the glass; without, only the two rings round the hit, as before.
        Vector2[] inner = new Vector2[spokes];
        Vector2[] mid = new Vector2[spokes];
        Vector2[] third = new Vector2[spokes];
        Vector2[] edge = new Vector2[spokes];
        float[] ang = new float[spokes];
        for (int i = 0; i < spokes; i++)
        {
            ang[i] = turn + (Random.Range(-0.3f, 0.3f) + i) * Mathf.PI * 2f / spokes;
            Vector2 dir = new Vector2(Mathf.Cos(ang[i]), Mathf.Sin(ang[i]));
            float toEdge = ToEdge(hit, dir, hw, hh);
            Vector2 ray = dir * (toEdge * shardReach);
            inner[i] = hit + ray * Random.Range(0.35f, 0.55f);
            mid[i] = hit + ray * Random.Range(0.85f, 1.15f);
            float m = (mid[i] - hit).magnitude;
            float k = Mathf.Clamp01(Random.Range(0.4f, 0.6f));
            third[i] = hit + dir * (m + (toEdge - m) * k);
            edge[i] = hit + dir * toEdge;
        }
        int per = printCount > 0 ? 4 : 2;
        EnsureShards(spokes << (printCount > 0 ? 2 : 1));
        Vector3 dirPush = push;
        if (push.magnitude <= 0.01f)
        {
            dirPush = -n;
        }
        Vector3 side = Vector3.Dot(dirPush, n) >= 0f ? n : -n;
        for (int i = 0; i < spokes; i++)
        {
            int next = (i == spokes - 1) ? 0 : i + 1;
            int at0 = i * per;
            Piece(shards[at0], new Vector2[] { hit, inner[i], inner[next] }, c, u, w, depth, hit, push, side);
            Piece(shards[at0 + 1], new Vector2[] { inner[i], mid[i], mid[next], inner[next] }, c, u, w, depth, hit, push, side);
            if (printCount > 0)
            {
                Piece(shards[at0 + 2], new Vector2[] { mid[i], third[i], third[next], mid[next] }, c, u, w, depth, hit, push, side);
                Piece(shards[at0 + 3], Rim(hit, third[i], edge[i], ang[i], third[next], edge[next], ang[next], hw, hh), c, u, w, depth, hit, push, side);
            }
        }
    }

    // The outer piece of a spoke: from its third-ring points out to the edge, round any pane corners that
    // fall between the two spoke angles, and back in.
    private static Vector2[] Rim(Vector2 hit, Vector2 inI, Vector2 edgeI, float angI, Vector2 inJ, Vector2 edgeJ, float angJ, float hw, float hh)
    {
        float span = Mathf.Repeat(angJ - angI, Mathf.PI * 2f);
        List<(float, Vector2)> corners = new List<(float, Vector2)>(4);
        Vector2[] all = new Vector2[] { new Vector2(hw, hh), new Vector2(-hw, hh), new Vector2(-hw, -hh), new Vector2(hw, -hh) };
        for (int i = 0; i < all.Length; i++)
        {
            Vector2 k = all[i];
            float rel = Mathf.Repeat(Mathf.Atan2(k.y - hit.y, k.x - hit.x) - angI, Mathf.PI * 2f);
            if (rel > 0.0001f && rel < span - 0.0001f)
            {
                corners.Add((rel, k));
            }
        }
        corners.Sort((x, y) => x.Item1.CompareTo(y.Item1));
        List<Vector2> pts = new List<Vector2>(corners.Count + 4);
        pts.Add(inI);
        pts.Add(edgeI);
        for (int i = 0; i < corners.Count; i++)
        {
            pts.Add(corners[i].Item2);
        }
        pts.Add(edgeJ);
        pts.Add(inJ);
        return pts.ToArray();
    }

    private static float ToEdge(Vector2 p, Vector2 d, float hw, float hh)
    {
        float best;
        if (Mathf.Abs(d.x) <= 1e-05f)
        {
            best = float.MaxValue;
        }
        else
        {
            if (d.x <= 0f) hw = -hw;
            best = Mathf.Min((hw - p.x) / d.x, float.MaxValue);
        }
        if (Mathf.Abs(d.y) > 1e-05f)
        {
            if (d.y <= 0f) hh = -hh;
            best = Mathf.Min((hh - p.y) / d.y, best);
        }
        return Mathf.Max(best, 0f);
    }
}
