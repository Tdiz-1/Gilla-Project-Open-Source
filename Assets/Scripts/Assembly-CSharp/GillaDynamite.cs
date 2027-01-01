// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// A stick of dynamite (or a grenade: pin and lever, no wick): lit with the held hand's B/Y button, its fuse
// burns down for fuseSeconds and it goes off (GillaBlast) where its spark is, on every headset. Not in the
// spawn room (unless the owner is the one there), and another bang near it sets it going too (ChainFrom).
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public partial class GillaDynamite : NetworkBehaviour
{
    public GillaItem item;
    [Tooltip("Seconds from lighting to the bang.")]
    public float fuseSeconds = 5f;
    [Tooltip("The wick, its pivot at its root on the stick: it sinks into the stick as it burns, root to tip.")]
    public Transform fuse;
    [Tooltip("The burning end: at the wick's tip when it's lit, sinking with it to the stick when it goes off.")]
    public Transform spark;
    [Tooltip("What's on while it burns (on Spark): the bud of fire and its thread of smoke.")]
    public ParticleSystem[] burning = new ParticleSystem[0];
    [Tooltip("Small bursts of the explosion's own cubes, on Spark: the fire, while it burns.")]
    public MeshRenderer[] buds = new MeshRenderer[0];
    [Tooltip("The fuse's hiss, looped while it burns (on Spark).")]
    public AudioSource hiss;
    [Tooltip("The fuse catching.")]
    public AudioClip lightSound;
    [Tooltip("The explosion: made where it goes off, on every headset.")]
    public GillaBlast blast;
    [Tooltip("Another stick going off this near sets this one off too, lit or not (m): nothing solid between them.")]
    public float chainRadius = 3.6f;
    [Tooltip("A grenade's pin: flung off when it's pulled (lit).")]
    public Transform pin;
    [Tooltip("A grenade's lever: flung off when it's pulled (lit).")]
    public Transform lever;
    [Tooltip("Played instead of lightSound when it's lit (a grenade's click).")]
    public AudioClip[] popSounds = new AudioClip[0];

    public static readonly List<GillaDynamite> All = new List<GillaDynamite>();
    private static readonly int BudAge = Shader.PropertyToID("_Age");
    private static readonly int BudTurn = Shader.PropertyToID("_Turn");
    private const float BudEvery = 0.85f;
    private MaterialPropertyBlock budBlock;
    private float[] budWas;
    private bool litHere;
    private bool blownHere;
    private bool wentOff;
    private bool shownLit;
    private bool shownBlown;
    private float burnHere;
    private float lightWaits = -1f;
    private float buzzAt;
    private float litSince = -1f;
    private readonly bool[] was = new bool[3];
    private Vector3 fuseAt;
    private Vector3 tipAt;
    private Vector3 rootAt;
    private float hissVolume;
    public static readonly Bounds NoBlast = new Bounds(new Vector3(4.5f, 2.5f, 59.75f), new Vector3(35f, 7f, 17.5f));

    [Networked]
    private NetworkBool Lit { get; set; }
    [Networked]
    private float Burn { get; set; }
    [Networked]
    private NetworkBool Blown { get; set; }

    private bool Live
    {
        get
        {
            if (Object == null) return false;
            if (!Object.Runner) return false;
            return Object.Runner.Exists(Object);
        }
    }

    // Put away (in a backpack): it doesn't burn there.
    private bool Packed
    {
        get { return item != null && item.Gone; }
    }

    public static bool InSpawn(Vector3 at)
    {
        return NoBlast.Contains(at);
    }

    private static bool OwnerHere
    {
        get { return RowRing; }
    }

    // Not here: in the spawn room, unless it's the owner (or staff) doing it.
    private static bool KeptOut(Vector3 at)
    {
        return InSpawn(at) && !OwnerHere;
    }

    // The same for another player's bang: what that player is, by the owner's word.
    private static bool KeptOut(Vector3 at, PlayerRef by)
    {
        return InSpawn(at) && !NetworkApe.OwnerSays(by).GetValueOrDefault();
    }

    private Vector3 Where
    {
        get { return (spark != null ? spark : transform).position; }
    }

    private void SayNotHere(string line)
    {
        if (item == null) return;
        int hand = item.Hand;
        if (hand < 0) return;
        if (hand >= 2) hand = 2;
        string name = string.IsNullOrEmpty(item.label) ? "DYNAMITE" : item.label;
        GillaToast.Show(hand, "NO " + name + " HERE", line, true);
    }

    public bool IsLit
    {
        get
        {
            if (Live)
            {
                if (!Lit) return false;
            }
            else if (!litHere)
            {
                return false;
            }
            return !IsBlown;
        }
    }

    public float Burnt
    {
        get
        {
            if (Live) return Burn;
            return burnHere;
        }
    }

    public bool IsBlown
    {
        get
        {
            if (wentOff) return true;
            if (Live) return Blown;
            return blownHere;
        }
    }

    public static bool InHand(int hand)
    {
        GillaItem held = GillaHands.Holding(hand);
        if (held == null) return false;
        if (!held.TryGetComponent<GillaDynamite>(out GillaDynamite dynamite)) return false;
        return !dynamite.IsBlown;
    }

    private void Awake()
    {
        if (item == null)
        {
            item = GetComponent<GillaItem>();
        }
        if (fuse != null)
        {
            rootAt = fuse.localPosition;
            fuseAt = rootAt;
        }
        if (spark != null)
        {
            tipAt = spark.localPosition;
        }
        if (fuse == null)
        {
            rootAt = tipAt;   // no wick (a grenade): nothing sinks
        }
        if (hiss != null)
        {
            hissVolume = hiss.volume;
        }
        Show();
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    // A bang at `at`: every stick near it hears it, and the ones in reach with nothing solid between catch,
    // going off a moment later (a chain).
    public static void ChainFrom(Vector3 at)
    {
        foreach (GillaDynamite d in All)
        {
            if (d == null) continue;
            Vector3 end = d.transform.position;
            float dist = (end - at).magnitude;
            if (d.IsBlown || d.IsLit) continue;
            if (d.Live && (d.Object == null || !d.Object.HasStateAuthority)) continue;
            if (dist < 0.001f || dist > d.chainRadius) continue;
            if (Physics.Linecast(at, end, unchecked((int)0xFFFFE8FB), QueryTriggerInteraction.Ignore)) continue;
            d.Prime(Random.Range(0.5f, 1.5f));
        }
    }

    // Lit with `left` seconds to go.
    private void Prime(float left)
    {
        if (KeptOut(Where)) return;
        float burnt = Mathf.Clamp01(1f - left / Mathf.Max(fuseSeconds, 0.01f));
        if (Live)
        {
            if (Object == null || !Object.HasStateAuthority) return;
            if (Blown || Lit) return;
            Lit = true;
            Burn = burnt;
            return;
        }
        if (litHere || blownHere) return;
        burnHere = burnt;
        litHere = true;
    }

    private void Update()
    {
        bool lit = Live ? (bool)Lit : litHere;
        if (!lit)
        {
            litSince = -1f;
        }
        else if (litSince < 0f)
        {
            litSince = Time.time;
        }

        if (IsLit)
        {
            GillaRip.MakeOneMore();
        }

        for (int i = 0; i < was.Length; i++)
        {
            bool pressed = Button(i);
            if (pressed && !was[i] && item != null && i == item.Hand && !IsLit && !IsBlown)
            {
                Light();
            }
            was[i] = pressed;
        }

        if (lightWaits >= 0f)
        {
            if (Live && Object != null && Object.HasStateAuthority)
            {
                lightWaits = -1f;
                Light();
            }
            else if (Time.time > lightWaits)
            {
                lightWaits = -1f;
            }
        }

        if (!Live && litHere && !blownHere && KeptOut(Where))
        {
            litHere = false;
            burnHere = 0f;
            SayNotHere("IT WENT OUT IN THE SPAWN ROOM");
        }

        if (!Live && litHere && !blownHere && !Packed)
        {
            float burn = Mathf.Min(burnHere + Time.deltaTime / fuseSeconds, 1f);
            burnHere = burn;
            if (burn >= 1f)
            {
                blownHere = true;
                GoOff(Where);
            }
        }

        if (IsLit && item != null && (uint)item.Hand < 2 && Time.time >= buzzAt)
        {
            buzzAt = Time.time + 0.09f;
            XRNode node = item.Hand == 0 ? XRNode.LeftHand : XRNode.RightHand;
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            device.SendHapticImpulse(0, Burnt * 0.25f + 0.08f, 0.06f);
        }

        Show();
    }

    private void Light()
    {
        if (KeptOut(Where))
        {
            lightWaits = -1f;
            SayNotHere("NOT IN THE SPAWN ROOM");
            return;
        }
        if (Live && (Object == null || !Object.HasStateAuthority))
        {
            // not ours yet (a grab in flight): lit once it is, if that's soon
            lightWaits = Time.time + 1.5f;
            return;
        }
        if (Live)
        {
            Lit = true;
            Burn = 0f;
        }
        else
        {
            burnHere = 0f;
            litHere = true;
        }
        if (item != null && (uint)item.Hand < 2)
        {
            XRNode node = item.Hand == 0 ? XRNode.LeftHand : XRNode.RightHand;
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            device.SendHapticImpulse(0, 0.6f, 0.12f);
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.HasStateAuthority) return;
        if (!Lit || Blown) return;
        if (Packed) return;
        if (KeptOut(Where))
        {
            Lit = false;
            Burn = 0f;
            SayNotHere("IT WENT OUT IN THE SPAWN ROOM");
            return;
        }
        Burn = Mathf.Min(Burn + Runner.DeltaTime / fuseSeconds, 1f);
        if (Burn < 1f) return;
        Blown = true;
        RPC_GoOff(Where);
    }

    private void GoOff(Vector3 at)
    {
        if (wentOff) return;
        wentOff = true;
        Show();
        Vector3 here = Where;
        if (blast != null)
        {
            // seen from where the stick is here, unless that's far from where it went off
            Vector3 seen = (here - at).sqrMagnitude < 4f ? here : at;
            GillaBlast.Go(blast, at, seen, false);
        }
        if (item == null) return;
        if (Live && (Object == null || !Object.HasStateAuthority)) return;
        if (item.Hand >= 0)
        {
            GillaHands.Drop(item);
        }
        Collider[] colliders = item.Colliders;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = false;
            }
        }
        item.Recycle();
    }

    private void Show()
    {
        bool lit = IsLit && !Packed;
        bool blown;
        if (wentOff)
        {
            blown = true;
        }
        else if (Live)
        {
            blown = Object != null && Object.HasStateAuthority && Blown;
        }
        else
        {
            blown = blownHere;
        }
        float burnt = Burnt;

        if (lit)
        {
            if (!shownLit)
            {
                if (spark != null)
                {
                    if (popSounds != null && popSounds.Length != 0)
                    {
                        Sfx.Play(popSounds, spark.position, 0.9f, 0.96f, 1.04f);
                    }
                    else if (lightSound != null)
                    {
                        Sfx.Play(new AudioClip[] { lightSound }, spark.position, 0.7f, 0.95f, 1.05f);
                    }
                }
                Pop(lit);
            }
        }
        else if (shownLit != lit && !IsBlown)
        {
            Pop(lit);
        }
        shownLit = lit;

        Vector3 sink = (tipAt - rootAt) * burnt;
        if (fuse != null)
        {
            fuse.localPosition = fuseAt - sink;
        }
        if (spark != null)
        {
            spark.localPosition = tipAt - sink;
        }
        for (int i = 0; i < burning.Length; i++)
        {
            ParticleSystem ps = burning[i];
            if (ps == null) continue;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = lit;
            if (lit && !ps.isPlaying)
            {
                ps.Play();
            }
        }
        ShowBuds(!blown && lit);
        if (hiss != null)
        {
            if (lit)
            {
                if (!hiss.isPlaying)
                {
                    AudioSource src = hiss;
                    float length = hiss.clip != null ? hiss.clip.length : 0f;
                    src.time = Random.Range(0f, length);
                    hiss.Play();
                }
            }
            else if (hiss.isPlaying)
            {
                hiss.Stop();
            }
            hiss.volume = hissVolume;
            hiss.pitch = Mathf.Clamp01(burnt) * 0.3f + 0.95f;
        }
        if (shownBlown == blown) return;
        shownBlown = blown;
        if (!blown) return;
        for (int i = 0; i < burning.Length; i++)
        {
            if (burning[i] != null)
            {
                burning[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = false;
        }
    }

    // A grenade's pin and lever: flung off when it's lit (a loose copy flies), hidden while lit, back when not.
    private void Pop(bool lit)
    {
        if (lit)
        {
            Fling(lever, 2.2f, 1.6f);
            Fling(pin, 0.9f, 0.7f);
        }
        Transform[] parts = new Transform[] { lever, pin };
        for (int p = 0; p < parts.Length; p++)
        {
            if (parts[p] == null) continue;
            Renderer[] renderers = parts[p].GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = !lit;
            }
        }
    }

    // A loose copy of a part (its mesh and materials, a capsule round it): thrown up and away from the
    // stick, gone after 6 s.
    private void Fling(Transform part, float up, float away)
    {
        if (part == null) return;
        MeshFilter filter = part.GetComponent<MeshFilter>();
        MeshRenderer shown = part.GetComponent<MeshRenderer>();
        if (filter == null || shown == null) return;
        if (filter.sharedMesh == null) return;
        if (!shown.enabled || !shown.gameObject.activeInHierarchy) return;

        GameObject flung = new GameObject(part.name + "Flung");
        flung.layer = part.gameObject.layer;
        flung.transform.SetPositionAndRotation(part.position, part.rotation);
        flung.transform.localScale = part.lossyScale;
        flung.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        flung.AddComponent<MeshRenderer>().sharedMaterials = shown.sharedMaterials;

        Bounds bounds = filter.sharedMesh.bounds;
        Vector3 ext = bounds.extents;
        bool xLongest = ext.x >= ext.y && ext.x >= ext.z;
        int dir;
        int toA;
        if (xLongest)
        {
            dir = 0;
            toA = 1;
        }
        else if (ext.y >= ext.z)
        {
            dir = 1;
            toA = 1;
        }
        else
        {
            dir = 2;
            toA = -2;
        }
        CapsuleCollider capsule = flung.AddComponent<CapsuleCollider>();
        capsule.direction = dir;
        capsule.center = bounds.center;
        // the two short sides: the radius is the smaller
        float a = ext[dir + toA];
        float b = ext[dir + (xLongest ? 2 : -1)];
        capsule.radius = Mathf.Max(Mathf.Min(a, b), 0.003f);
        Vector3 size = ext * 2f;
        capsule.height = Mathf.Max(size[dir], capsule.radius * 2f);
        if (item != null)
        {
            Collider[] colliders = item.Colliders;
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    Physics.IgnoreCollision(capsule, colliders[i]);
                }
            }
        }

        Rigidbody body = flung.AddComponent<Rigidbody>();
        body.mass = 0.02f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Vector3 carried = Vector3.zero;
        if (TryGetComponent<Rigidbody>(out Rigidbody own) && !own.isKinematic)
        {
            carried = own.linearVelocity;
        }
        Vector3 outward = part.TransformPoint(bounds.center) - transform.position;
        // RECOVERY: unsure — the build's helper here takes (outward, Vector3.up); read as ProjectOnPlane.
        Vector3 side = Vector3.ProjectOnPlane(outward, Vector3.up);
        if (side.sqrMagnitude < 1e-06f)
        {
            side = transform.right;
        }
        body.linearVelocity = carried + side.normalized * away + Vector3.up * up;
        body.angularVelocity = Random.onUnitSphere * 22f;
        UnityEngine.Object.Destroy(flung, 6f);
    }

    private void ShowBuds(bool on)
    {
        if (buds == null) return;
        if (budBlock == null)
        {
            budBlock = new MaterialPropertyBlock();
        }
        if (budWas == null)
        {
            budWas = new float[buds.Length];
        }
        for (int i = 0; i < buds.Length; i++)
        {
            MeshRenderer bud = buds[i];
            if (bud == null) continue;
            if (bud.enabled != on)
            {
                bud.enabled = on;
            }
            if (!on) continue;
            float t = Time.time + (i * BudEvery) / buds.Length;
            t -= Mathf.Floor(t / BudEvery) * BudEvery;
            float age = Mathf.Clamp(t, 0f, BudEvery);
            if (age < budWas[i])
            {
                // a new burst: turned some other way
                bud.transform.localEulerAngles = Vector3.up * Random.Range(0f, 360f);
            }
            budWas[i] = age;
            Vector3 euler = bud.transform.localEulerAngles;
            budBlock.SetFloat(BudAge, age);
            float rad = euler.y * 0.01745329f;
            budBlock.SetVector(BudTurn, new Vector4(Mathf.Cos(rad), Mathf.Sin(rad), 0f, 0f));
            bud.SetPropertyBlock(budBlock);
        }
    }

    public void LightForTest()
    {
        Light();
    }

    // Lit again with this much of its fuse burnt (taken back out of a backpack lit).
    public void Relight(float burnt)
    {
        burnt = Mathf.Clamp01(burnt);
        if (Live)
        {
            Lit = true;
            Burn = burnt;
            return;
        }
        burnHere = burnt;
        litHere = true;
    }

    private static bool Button(int hand)
    {
        if (hand == 2)
        {
            Keyboard keyboard = Keyboard.current;
            if (!Application.isEditor || keyboard == null) return false;
            return keyboard.bKey.isPressed;
        }
        // OWNER TOOL (not in the build): with GorillaSim's desktop controls on, R lights the held stick.
        if (GorillaSim.DesktopOn)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.rKey.isPressed;
        }
        XRNode node = hand == 0 ? XRNode.LeftHand : XRNode.RightHand;
        return GillaSticks.Button(node, UnityEngine.XR.CommonUsages.secondaryButton, "secondaryButton");
    }

    // The build reads ModMenuAccess.RowRing here.
    private static bool RowRing
    {
        get { return ModMenuAccess.RowRing; }   // the real owner check (only the owner's PlayFab account)
    }
}
