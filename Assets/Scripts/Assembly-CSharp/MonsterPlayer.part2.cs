// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of the shipped Gilla build), not the original source.
// MonsterPlayer, part: core: Local/Current/ApeSize, rooms, Awake..LateUpdate, becoming and sizing (#286-#344). Methods are in the build's order (#n = the method's place in the build's list).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Fusion;

public partial class MonsterPlayer
{
    // #290
    public static bool IsMonster => Current != 0;

    // #291
    public static bool Fingertip(bool right, out Vector3 tip)
    {
        tip = Vector3.zero;
        MonsterAvatar w = Local != null && Current != 0 ? Local.worn : null;
        return w != null && w.Fingertip(right, out tip);
    }

    // #298
    private static bool MenuShoves => !IsMonster && !OwnerPunches;

    // #299
    public static bool ApePunchesOffHere => NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.Kind != NetworkBootstrap.Lobby.Regular;

    // #300
    public static bool InSpawnRoom(Vector3 at) => GillaDynamite.InSpawn(at);

    // #301
    public static bool FistsOffInSpawn => Local != null && Local.SpawnRoomHolds;

    // #302
    private bool SpawnRoomHolds => head != null && InSpawnRoom(head.position) && !ModMenuLowerPalm;

    // #303
    public static bool InShop(Vector3 at) => GillaBoombox.InShopArea(at);

    // #304
    public static bool NoPunchingAt(Vector3 at) => InSpawnRoom(at) || InShop(at);

    // #305
    public static bool FistsOffInShop => Local != null && Local.ShopHolds;

    // #306
    private bool ShopHolds => head != null && InShop(head.position) && !ModMenuLowerPalm;

    // The build's ModMenuAccess.LowerPalm (the owner menu's on).
    private static bool ModMenuLowerPalm => ModMenuAccess.LowerPalm;

    // #307
    public float JumpOfEyes => entry != null && MonsterPick.For(entry) ? 0.75f : 0.45f;

    // #308
    public bool CrouchClicked => crouchOn;

    // #309
    public float CrouchedNow => crouchK;

    // #310
    public float CrouchDropNow => crouchDrop;

    // #311
    public MonsterAvatar WornBody => worn;

    // #312
    private float FeetDown => lift - crouchDrop;

    // #313
    public static void BodyRekeyed(int from, int to)
    {
        if (Local == null) return;
        for (int k = 0; k < Local.bodyOf.Length; k++)
        {
            if (Local.bodyOf[k] == from)
                Local.bodyOf[k] = to;
        }
        if (Local.ripBody == from)
            Local.ripBody = to;
    }

    // #314
    private void Awake()
    {
        Local = this;
        TestEachFrame = null;
        ApeSize = 1f;
        TestRightStick = null;
    }

    // #315
    private void Start()
    {
        PrepareRips();
    }

    // #316
    private void OnDestroy()
    {
        if (hookLeft != null)
            Destroy(hookLeft.gameObject);
        if (Local == this)
        {
            Local = null;
            Current = 0;
        }
    }

    // #317
    public void Become(int monster)
    {
        if (Current == monster) return;
        if (KillCam.Local != null && KillCam.Local.Busy) return;
        RigChanging?.Invoke();
        Turn(monster);
        RigChanged?.Invoke();
    }

    // #318
    private void Turn(int monster)
    {
        LetGoWall(false);
        LetGoHand(false);
        StopSqueezes();
        ForgetReach();
        if (KillCam.Local != null)
            KillCam.Local.Heal();
        if (Current != 0)
        {
            BackToApe();
        }
        else if (monster != 0)
        {
            ApeLetGo(false);
            Resize(1f, false);
        }

        MonsterCatalog.Entry e = MonsterCatalog.Of(monster);
        if (e == null) return;
        entry = e;
        Current = monster;

        if (apeBodies != null)
        {
            for (int i = 0; i < apeBodies.Length; i++)
            {
                if (apeBodies[i] != null)
                    apeBodies[i].SetActive(false);
            }
        }

        worn = MonsterAvatar.Create(e, null, head, leftFollower, rightFollower, true);
        GillaMonsterSkins.Apply(worn.gameObject, GillaMonsterSkins.WornIndex(monster));
        wornSkins = GillaMonsterSkins.Version;
        worn.leftAim = leftTarget;
        worn.rightAim = rightTarget;
        if (e.legs)
        {
            worn.standsOn = FeetMark();
            Walk(e);
        }
        else
        {
            Crawl(e);
        }

        lastL = leftFollower.position;
        lastR = rightFollower.position;
        lastRealL = RealHand(false);
        lastRealR = RealHand(true);
        armWas[0] = transform.InverseTransformPoint(lastRealL);
        armWas[1] = transform.InverseTransformPoint(lastRealR);
        drawnWas[0] = transform.InverseTransformPoint(lastL);
        drawnWas[1] = transform.InverseTransformPoint(lastR);
        turnWas = transform.rotation;
        ForgetHard();
        Buzz(XRNode.LeftHand, 0.6f, 0.2f);
        Buzz(XRNode.RightHand, 0.6f, 0.2f);
        Debug.Log("[MonsterPlayer] you're " + e.name);
    }

    // #319
    private static void PrepareRips()
    {
        NetworkBootstrap nb = NetworkBootstrap.Instance;
        if (nb == null || nb.tearing == null) return;
        Dismemberment[] copies = nb.tearing.copies;
        if (copies == null) return;
        for (int i = 0; i < copies.Length; i++)
        {
            Dismemberment b = copies[i];
            if (b != null && b.spawnPieces)
                GillaRip.Prepare(b);
        }
    }

    // #320
    private void Walk(MonsterCatalog.Entry e)
    {
        standHeadY = head.localPosition.y;
        eyeLevel = EyeLevelTracking(standHeadY);
        standHeight = eyeLevel ? 1.6f : Mathf.Max(standHeadY, 1.45f);
        lift = 0f;
        tallerFor = 0f;
        jumpArmed = true;
        crouchOn = false;
        crouchK = 0f;
        crouchDrop = 0f;
        groundedAt = -10f;
        jumpAskedAt = -10f;
        walkingAt = 0f;
        roomVel = Vector3.zero;
        roomWas = head.localPosition;

        Vector3 floor = FloorUnder(head.position);
        locomotionWasOn = locomotion == null || locomotion.enabled;
        if (locomotion != null)
            locomotion.enabled = false;
        Freeze(true);
        transform.position = new Vector3(transform.position.x, floor.y, transform.position.z);
        if (body != null)
            body.position = transform.position;
        Physics.SyncTransforms();

        CharacterController old = GetComponent<CharacterController>();
        if (old != null)
            DestroyImmediate(old);
        walker = gameObject.AddComponent<CharacterController>();
        walker.slopeLimit = 45f;
        walker.excludeLayers = 4;

        standEyes = e.eyeHeight;
        Size(standEyes);
        Lift(standEyes);
        // RECOVERY: unsure — which of the two words goes with eyeLevel is read from the order the build loads them, not its branch.
        Debug.Log(string.Format("[MonsterPlayer] on its legs: your head {0:0.00} m up in the headset's space ({1}), the floor at ", standHeadY, eyeLevel ? "from where it started" : "from the floor")
            + string.Format("{0:0.00}, the rig at {1:0.00} (x{2:0.00}, lifted {3:0.00}), your eyes at {4:0.00}", floor.y, transform.position.y, transform.localScale.x, lift, head.position.y));
        fitted = false;
        wornFor = 0f;
        vy = 0f;
        planar = Vector3.zero;
    }

    // #321
    private void Size(float eyeHeight)
    {
        float k = Mathf.Clamp(eyeHeight / standHeight, 0.5f, 2f) * ApeSize;
        ScaleAboutHead(k);
        standCapsule = (eyeHeight + 0.15f) * ApeSize / k;
        walker.radius = Mathf.Min(eyeHeight * 0.2f, 0.3f) * ApeSize / k;
        walker.skinWidth = walker.radius * 0.1f;
        walker.stepOffset = ApeSize * 0.3f / k;
        CrouchCapsule();
    }

    // #322
    private void Lift(float eyeHeight)
    {
        float rise = Mathf.Max(ApeSize * eyeHeight - standHeadY * transform.localScale.y, 0f);
        transform.position += Vector3.up * (rise - lift);
        if (body != null)
            body.position = transform.position;
        lift = rise;
        PlaceFeet();
        Physics.SyncTransforms();
    }

    // #323
    private void Crouch(bool held, float dt)
    {
        float target = held ? 1f : 0f;
        if (!held && crouchK > 0f && !Headroom())
            target = crouchK;
        crouchK = Mathf.MoveTowards(crouchK, target, dt * 4f);
        float depth = standEyes * ApeSize * 0.48f;
        if (worn != null && worn.CrouchMost > 0.01f)
            depth = Mathf.Min(depth, worn.CrouchMost);
        float drop = depth * crouchK;
        if (Mathf.Abs(drop - crouchDrop) < 1e-5f) return;
        transform.position -= Vector3.up * (drop - crouchDrop);
        if (body != null)
            body.position = transform.position;
        crouchDrop = drop;
        CrouchCapsule();
        PlaceFeet();
        Physics.SyncTransforms();
    }

    // #324
    private void CrouchCapsule()
    {
        if (walker == null) return;
        float s = Mathf.Max(transform.localScale.y, 0.0001f);
        walker.height = Mathf.Max(standCapsule - crouchDrop / s, 2f * walker.radius + walker.skinWidth);
    }

    // #325
    private bool Headroom()
    {
        if (walker == null) return true;
        float s = Mathf.Max(transform.localScale.y, 0.0001f);
        float r = s * walker.radius;
        Vector3 c = transform.TransformPoint(walker.center);
        Vector3 bottom = c - Vector3.up * (s * (walker.height * 0.5f) - r) + Vector3.up * (s * walker.skinWidth + 0.02f);
        float rise = Mathf.Max(s * standCapsule - (r + r) - s * walker.skinWidth + -0.02f, 0f);
        Vector3 top = bottom + Vector3.up * rise;
        return !Physics.CheckCapsule(bottom, top, r * 0.95f, -7941, QueryTriggerInteraction.Ignore);
    }

    // #326
    private void FollowHead()
    {
        if (walker == null || head == null) return;
        float s = transform.localScale.y;
        Vector3 from = transform.TransformPoint(walker.center);
        Vector3 to = transform.TransformPoint(new Vector3(head.localPosition.x, walker.center.y, head.localPosition.z));
        Vector3 d = Vector3.ProjectOnPlane(to - from, Vector3.up);
        float dist = d.magnitude;
        if (dist < 0.0001f) return;
        s = Mathf.Max(s, 0.0001f);
        float r = s * walker.radius;
        float half = Mathf.Max(s * (walker.height * 0.5f) - r, 0f);
        Vector3 top = from + Vector3.up * half;
        Vector3 bottom = from - Vector3.up * half;
        bottom.y = Mathf.Min(bottom.y + s * walker.stepOffset, top.y);
        Vector3 dir = d / dist;
        if (Physics.CapsuleCast(top, bottom, r * 0.95f, dir, out RaycastHit hit, dist, -7941, QueryTriggerInteraction.Ignore))
        {
            float free = Mathf.Max(hit.distance - s * walker.skinWidth, 0f);
            transform.position = transform.position - dir * (dist - free);
            if (body != null)
                body.position = transform.position;
            Physics.SyncTransforms();
        }
    }

    // #327
    private void PlaceFeet()
    {
        float s = Mathf.Max(transform.localScale.y, 0.0001f);
        if (feetMark != null)
            feetMark.localPosition = Vector3.down * ((lift - crouchDrop) / s);
        if (walker != null)
        {
            float x = head.localPosition.x;
            float h = walker.height;
            float skin = walker.skinWidth;
            walker.center = new Vector3(x, h * 0.5f + skin - (lift - crouchDrop) / s, head.localPosition.z);
        }
    }

    // #328
    private Transform FeetMark()
    {
        if (feetMark == null)
        {
            feetMark = new GameObject("MonsterFeet").transform;
            feetMark.SetParent(transform, false);
        }
        feetMark.localPosition = Vector3.zero;
        feetMark.localRotation = Quaternion.identity;
        return feetMark;
    }

    // #329
    private static bool EyeLevelTracking(float headY)
    {
        if (EyeLevelForTest) return true;
        List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (XRInputSubsystem s in subsystems)
        {
            if (s == null || !s.running) continue;
            TrackingOriginModeFlags mode = s.GetTrackingOriginMode();
            if ((mode & TrackingOriginModeFlags.Floor) != 0) return false;
            if ((mode & TrackingOriginModeFlags.Device) != 0) return true;
        }
        return XRSettings.isDeviceActive && headY < 0.75f;
    }

    // #330
    private void Crawl(MonsterCatalog.Entry e)
    {
        float k = e.hangs && e.reach > 0f ? e.reach / apeReach : e.eyeHeight / apeEyeHeight;
        k = Mathf.Clamp(k, 0.2f, 3.5f);

        maxArm = locomotion.maxArmLength;
        unstick = locomotion.unStickDistance;
        minCast = locomotion.minimumRaycastDistance;
        velLimit = locomotion.velocityLimit;
        maxJump = locomotion.maxJumpSpeed;
        jumpBy = locomotion.jumpMultiplier;
        offL = locomotion.leftHandOffset;
        offR = locomotion.rightHandOffset;

        locomotion.maxArmLength *= k;
        locomotion.unStickDistance *= k;
        locomotion.velocityLimit *= k;
        locomotion.maxJumpSpeed *= faster;
        locomotion.jumpMultiplier *= faster;
        locomotion.minimumRaycastDistance *= k;
        locomotion.leftHandOffset *= k;
        locomotion.rightHandOffset *= k;
        crawlSize = k;

        Vector3 floor = FloorUnder(head.position);
        ScaleAboutHead(k);
        float eyes = e.hangs ? k * apeEyeHeight : e.eyeHeight;
        Settle(floor.y + eyes + 0.05f);
        crawling = true;
    }

    // #331
    private void BackToApe()
    {
        LetGoWall(false);
        LetGoHand(false);
        ForgetReach();
        DropBoth(Vector3.zero);
        DropStacked(0, Vector3.zero);
        DropStacked(1, Vector3.zero);
        LetGoSlab(Vector3.zero);
        for (int i = 0; i < 2; i++)
        {
            if (bodyOf[i] >= 0)
                LetGoBody(i == 1, Vector3.zero);
        }
        for (int i = 0; i < 2; i++)
        {
            if (pieceIn[i] != null)
                LetGoPiece(i == 1, Vector3.zero);
        }
        ripBody = -1;
        deadBody[0] = -1;
        deadBody[1] = -1;
        MonsterPick.Disarm();

        if (worn != null)
            Destroy(worn.gameObject);
        worn = null;

        Vector3 floor = FloorUnder(head.position);
        if (walker != null)
        {
            walker.enabled = false;
            Destroy(walker);
            walker = null;
        }
        if (feetMark != null)
        {
            Destroy(feetMark.gameObject);
            feetMark = null;
        }
        transform.position = transform.position - Vector3.up * (lift - crouchDrop);
        crouchOn = false;
        eyeLevel = false;
        lift = 0f;
        walkingAt = -1f;
        crouchK = 0f;
        crouchDrop = 0f;

        if (crawling)
        {
            locomotion.minimumRaycastDistance = minCast;
            locomotion.maxArmLength = maxArm;
            locomotion.unStickDistance = unstick;
            locomotion.velocityLimit = velLimit;
            locomotion.maxJumpSpeed = maxJump;
            locomotion.jumpMultiplier = jumpBy;
            locomotion.leftHandOffset = offL;
            locomotion.rightHandOffset = offR;
            crawling = false;
        }

        crawlSize = 1f;
        ApeSize = 1f;
        ScaleAboutHead(1f);
        Freeze(false);
        Settle(floor.y + apeEyeHeight + 0.1f);
        if (locomotion != null)
            locomotion.enabled = locomotionWasOn;
        locomotionWasOn = true;

        if (apeBodies != null)
        {
            for (int i = 0; i < apeBodies.Length; i++)
            {
                if (apeBodies[i] != null)
                    apeBodies[i].SetActive(true);
            }
        }
        entry = null;
        Current = 0;
    }

    // #332
    private void Freeze(bool on)
    {
        if (locomotion != null)
        {
            if (locomotion.headCollider != null)
                locomotion.headCollider.enabled = !on;
            if (locomotion.bodyCollider != null)
                locomotion.bodyCollider.enabled = !on;
        }
        if (body == null) return;
        if (on)
        {
            interp = body.interpolation;
            body.interpolation = RigidbodyInterpolation.None;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        else
        {
            body.isKinematic = false;
            body.interpolation = interp;
        }
    }

    // #333
    public bool SetApeSize(float s, bool needsRoom = false)
    {
        s = Mathf.Clamp(s, 0.05f, 3f);
        if (locomotion == null) return true;
        if (KillCam.Local != null && KillCam.Local.Busy) return true;
        if (Mathf.Approximately(s, ApeSize)) return true;
        RigChanging?.Invoke();
        bool ok = Resize(s, needsRoom);
        RigChanged?.Invoke();
        return ok;
    }

    // #334
    private bool Resize(float s, bool needsRoom)
    {
        s = Mathf.Clamp(s, 0.05f, 3f);
        if (Mathf.Approximately(s, ApeSize)) return true;
        float was = ApeSize;

        if (walker != null)
        {
            if (needsRoom && Physics.Raycast(head.position, Vector3.up, out RaycastHit up, 60f, -5893, QueryTriggerInteraction.Ignore))
            {
                float feet = transform.position.y - (lift - crouchDrop);
                if (feet + s * (standEyes + 0.15f) > up.point.y)
                    return false;
            }
            ApeSize = s;
            Size(standEyes);
            Lift(standEyes);
            if (worn != null)
                worn.sizeBy = s;
            return true;
        }

        float k = s / was;
        if (!HeadAtSize(k, out Vector3 at) && needsRoom)
            return false;

        locomotion.maxArmLength *= k;
        locomotion.unStickDistance *= k;
        locomotion.velocityLimit *= k;
        locomotion.maxJumpSpeed *= k;
        locomotion.minimumRaycastDistance *= k;
        locomotion.leftHandOffset *= k;
        locomotion.rightHandOffset *= k;

        ApeSize = s;
        if (worn != null)
            worn.sizeBy = s;
        transform.localScale = Vector3.one * (s * crawlSize);
        transform.position = transform.position + (at - head.position);
        if (body != null)
        {
            body.position = transform.position;
            body.linearVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();
        locomotion.InitializeValues();
        return true;
    }

    // #335
    private bool HeadAtSize(float k, out Vector3 at)
    {
        at = head.position;
        int mask = locomotion.locomotionEnabledLayers;
        float r;
        if (locomotion.headCollider != null)
            r = locomotion.headCollider.radius * locomotion.headCollider.transform.lossyScale.x * k;
        else
            r = k * 0.1f;

        float y;
        float lowest;
        if (Physics.Raycast(at, Vector3.down, out RaycastHit down, 60f, mask, QueryTriggerInteraction.Ignore))
        {
            float floor = down.point.y;
            lowest = r + floor + 0.01f;
            float want = floor + (at.y - floor) * k;
            y = want > lowest ? want : lowest;
        }
        else
        {
            lowest = float.NegativeInfinity;
            y = at.y;
        }

        bool roof = Physics.Raycast(at, Vector3.up, out RaycastHit upHit, 60f, mask, QueryTriggerInteraction.Ignore);
        float highest = roof ? upHit.point.y - r + -0.01f : float.PositiveInfinity;
        float placed = y < highest ? y : highest;
        placed = lowest > placed ? lowest : placed;
        at.y = placed;
        return highest >= lowest;
    }

    // #336
    private void ScaleAboutHead(float s)
    {
        Vector3 was = head.position;
        transform.localScale = Vector3.one * s;
        Vector3 now = head.position;
        transform.position = transform.position + new Vector3(was.x - now.x, 0f, was.z - now.z);
        if (body != null)
            body.position = transform.position;
        Physics.SyncTransforms();
    }

    // #337
    private void Settle(float eyeY)
    {
        transform.position = transform.position + Vector3.up * (eyeY - head.position.y);
        if (body != null)
        {
            body.position = transform.position;
            body.linearVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();
        if (locomotion != null)
            locomotion.InitializeValues();
    }

    // #338
    private void Update()
    {
        TestEachFrame?.Invoke();

        if (worn != null && wornSkins != GillaMonsterSkins.Version)
        {
            wornSkins = GillaMonsterSkins.Version;
            GillaMonsterSkins.Apply(worn.gameObject, GillaMonsterSkins.WornIndex(Current));
        }

        // A small ape falls slower: part of its weight taken off.
        if (ApeSize < 1f && (Current == 0 || crawling) && body != null && !body.isKinematic && body.useGravity)
            body.AddForce(Physics.gravity * (ApeSize + -1f), ForceMode.Acceleration);

        if (Current == 0)
        {
            if (slabDoor != null)
                LetGoSlab(Vector3.zero);
            bool spawn = SpawnRoomHolds;
            bool shop = ShopHolds;
            bool off = ApePunchesOffHere || spawn || shop;
            bool tell;
            if (ApePunchesOffHere) tell = false;
            else if (OwnerPunches) tell = true;
            else tell = MenuPunches;
            bool fists = !off;
            SaySpawnRoom(spawn && tell);
            SayShop(shop && tell);
            if (OwnerPunches && fists)
            {
                ApePunches();
                return;
            }
            bool carries = Carries;
            ApeLetGo(carries);
            ApeHands(MenuPunches && fists, carries);
            return;
        }

        if (entry == null) return;
        float dt = Time.deltaTime;
        if ((wallIn || handIn) && KillCam.Local != null && KillCam.Local.Busy)
        {
            LetGoWall(false);
            LetGoHand(false);
        }
        if (KillCam.Local != null && KillCam.Local.Busy)
        {
            StandStill();
            return;
        }
        dt = Mathf.Max(dt, 0.0001f);
        backT = WantsBack ? backT + dt : 0f;
        if (backT > backHold)
        {
            backT = 0f;
            Become(0);
            return;
        }
        if (walker != null)
            WalkOn(dt);
        if (entry.grabs)
            GillaRip.MakeOneMore();
        if (MonsterPick.For(entry) && worn != null)
            MonsterPick.Keep(worn.RightHandBone);
        Hands(dt);
    }

    // #339
    public void Snared(float seconds)
    {
        LetGoWall(false);
        LetGoHand(false);
        snaredTill = Time.time + seconds;
        snaredAt = transform.position;
        snaredHead = head != null ? head.position : transform.position;
    }

    // #340
    private void LateUpdate()
    {
        if (Current == 0 || Time.time >= snaredTill)
        {
            if (wasSnared && locomotion != null && locomotion.enabled)
                locomotion.InitializeValues();
            wasSnared = false;
            return;
        }

        wasSnared = true;
        Vector3 at = snaredAt;
        if (head != null)
        {
            Vector3 h = head.position;
            Vector3 p = transform.position;
            at.x = snaredHead.x - (h.x - p.x);
            at.z = snaredHead.z - (h.z - p.z);
        }
        transform.position = at;
        if (body != null)
        {
            body.position = at;
            if (!body.isKinematic)
                body.linearVelocity = Vector3.zero;
        }
        if (locomotion != null && locomotion.enabled)
            locomotion.InitializeValues();

        if (Time.time >= struggleBuzz)
        {
            struggleBuzz = Time.time + UnityEngine.Random.Range(0.25f, 0.6f);
            foreach (XRNode n in new XRNode[] { XRNode.LeftHand, XRNode.RightHand })
                InputDevices.GetDeviceAtXRNode(n).SendHapticImpulse(0u, 0.35f, 0.08f);
        }
    }

    // #341
    private bool WantsBack
    {
        get
        {
            if (!Button(XRNode.LeftHand, CommonUsages.primaryButton)) return false;
            if (Grip(XRNode.LeftHand)) return false;
            if (held != null) return false;
            if (heldDummy != null) return false;
            if (HasSecond) return false;
            return !GillaMapVote.HuntingApes;
        }
    }

    // #342
    public bool OnLegs => walker != null;

    // #343
    public void CloseFingers(bool right, float k)
    {
        if (worn != null)
            worn.CloseFingers(right, k);
    }

    // #344
    public void Float(Vector3 velocity, bool through)
    {
        floatBy = velocity;
        floatThrough = through;
        floatFrame = Time.frameCount;
    }
}
