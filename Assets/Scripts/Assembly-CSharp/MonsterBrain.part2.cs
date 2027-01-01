// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Fusion;

public partial class MonsterBrain : MonoBehaviour
{
    private void Update()
    {
        HoldStill(Frozen && !Puppet && !Dead);
        // In the spawn and shop area (GillaSafeArea): gone, and its kind comes back on its own spot.
        if (!Frozen && !Dead && state != State.Kill && Trespassing)
        {
            DieInSafeArea();
            return;
        }
        if (livesBelow && Asleep())
        {
            speed = 0f;
            AnimSpeed = 0f;
            return;
        }
        if (Puppet)
        {
            if (leaping)
            {
                leaping = false;
                cc.enabled = true;
            }
            return;
        }
        if (Frozen)
        {
            speed = 0f;
            AnimSpeed = 0f;
            return;
        }
        float dt = Time.deltaTime;
        if (Dead)
        {
            return;
        }
        if (GillaPitKill.Fallen(transform.position))
        {
            // Down the pit: back where it lives.
            cc.enabled = false;
            transform.position = home;
            cc.enabled = true;
            vy = 0f;
            speed = 0f;
            PickWander();
            return;
        }
        if (leaping)
        {
            Leap(dt);
            return;
        }
        if (OutOfWater(dt))
        {
            return;
        }
        if (snareT > 0f)
        {
            Snare(dt);
            return;
        }
        if (staggerT > 0f)
        {
            Stagger(dt);
            return;
        }
        if (Hurt != null && Hurt.Wreck > StumblesPast && speed > walkSpeed * 0.5f && Time.time >= stumbleAt
            && state != State.Kill && state != State.Pry && state != State.Break && climb == null && !lurking)
        {
            // Badly hurt and moving: it stumbles now and then.
            stumbleAt = Time.time + UnityEngine.Random.Range(3.5f, 7f);
            staggerT = Mathf.Clamp01(Hurt.Wreck) * 0.35f + 0.25f;
            shove = transform.right * (Hurt.Side * 1.5f) + transform.forward * (speed * 0.25f);
            Stagger(dt);
            return;
        }

        bool gathered = false;
        if (weeping && state != State.Kill)
        {
            GatherTargets();
            if (Watched())
            {
                Hold(dt);
                return;
            }
            gathered = true;
        }
        if (ignoreT > 0f)
        {
            ignoreT -= dt;
        }
        stateT += dt;
        if (StoodTooLong(dt))
        {
            return;
        }
        if (climb != null)
        {
            Climb(dt);
            return;
        }
        if (lurking)
        {
            Lurk(dt);
            return;
        }
        if (!gathered)
        {
            GatherTargets();
        }
        bool found = hasPrey && Find(prey, out prey);

        Vector3 goal = transform.position;
        float want = 0f;
        lookWeightWant = 0f;

        if (weeping && state != State.Kill && state != State.Recover)
        {
            goal = Weep(dt, found, ref want);
        }
        else
        {
            switch (state)
            {
                case State.Wander:
                {
                    Target spotted;
                    Target heard;
                    if (Spot(out spotted))
                    {
                        Begin(State.Notice, 0f);
                        prey = spotted;
                        hasPrey = true;
                    }
                    else if (Hear(out heard))
                    {
                        Investigate(heard);
                    }
                    else if (wait > 0f)
                    {
                        wait -= dt;
                        Glance(dt, 0.7f);
                    }
                    else
                    {
                        if (wallCrawler && Time.time >= nextLurk && StartLurk())
                        {
                            return;
                        }
                        goal = wanderTarget;
                        want = walkSpeed * gait;
                        if (FlatTo(goal) < 0.6f || Stuck(dt))
                        {
                            PickWander();
                            wait = UnityEngine.Random.value < 0.2f ? UnityEngine.Random.Range(4f, 7f) : UnityEngine.Random.Range(1.2f, 3.5f);
                        }
                    }
                    break;
                }
                case State.Notice:
                {
                    if (!found)
                    {
                        Begin(State.Wander, 0f);
                        break;
                    }
                    goal = prey.head.position;
                    lastSeen = prey.head.position;
                    lookWant = prey.head.position;
                    lookWeightWant = 1f;
                    if (stateT > noticeFor)
                    {
                        Begin(State.Chase, 0f);
                        unreachT = 0f;
                    }
                    break;
                }
                case State.Chase:
                {
                    bool keep = found;
                    if (Time.time >= easiestAt)
                    {
                        easiestAt = Time.time + EasiestEvery;
                        keep = GoForEasiest(found) || found;
                    }
                    float dist = keep ? FlatTo(prey.head.position) : 0f;
                    if (keep && dist <= loseRange)
                    {
                        bool seen = CanSee(prey.head);
                        if (seen)
                        {
                            lastSeen = prey.head.position;
                        }
                        goal = Hunt(prey.head, seen);
                        want = runSpeed;
                        // (slowsInto) closing in, it slows to a fast walk: it doesn't overrun whoever it's on.
                        if (slowsInto > 0f && seen)
                        {
                            float t = Mathf.InverseLerp(grabRange, slowsInto, dist);
                            float slow = walkSpeed * 1.4f;
                            want = slow + (runSpeed - slow) * t;
                        }
                        lookWant = prey.head.position;
                        lookWeightWant = seen ? 1f : 0.5f;
                        float wayLength;
                        unreachT = Way(prey.head, out wayLength) ? 0f : unreachT + dt;
                        if (unreachT > giveUpSeconds)
                        {
                            WalkAway(prey.head.position);
                        }
                        else if (seen && InReach(prey.head) && Grabbable(prey.head))
                        {
                            // One on another headset is left a moment to claim it themselves (Claimed).
                            reachedFor += dt;
                            if (!WaitsForClaim(prey) || reachedFor > 1.5f)
                            {
                                StartKill(prey);
                            }
                        }
                        else
                        {
                            reachedFor = 0f;
                        }
                    }
                    else
                    {
                        Begin(State.Search, 0f);
                        trail.Clear();
                    }
                    break;
                }
                case State.Search:
                {
                    goal = lastSeen;
                    bool moving;
                    if (FlatTo(goal) <= 1f)
                    {
                        want = 0f;
                        Glance(dt, 1f);
                        moving = false;
                    }
                    else
                    {
                        want = walkSpeed * 1.6f;
                        if (want <= 0f)
                        {
                            Glance(dt, 1f);
                            moving = false;
                        }
                        else
                        {
                            lookWant = lastSeen;
                            lookWeightWant = 0.6f;
                            moving = true;
                        }
                    }
                    Target spotted;
                    if (Spot(out spotted))
                    {
                        Begin(State.Notice, 0.25f);
                        prey = spotted;
                        hasPrey = true;
                        break;
                    }
                    Target heard;
                    if (Hear(out heard))
                    {
                        Investigate(heard);
                        if (state != State.Search)
                        {
                            break;
                        }
                    }
                    if (listening)
                    {
                        if (Time.time - listeningSince > ListenMost || (!moving && stateT > 4f) || Stuck(dt))
                        {
                            WalkAway(lastSeen);
                            hearAt = Time.time + ListenAgain;
                        }
                    }
                    else if (stateT > searchFor || (stateT > 4f && !moving))
                    {
                        Begin(State.Wander, 0f);
                        PickWander();
                    }
                    break;
                }
                case State.Kill:
                {
                    bool over;
                    if (killLocal)
                    {
                        KillCam cam = KillCam.Local;
                        over = cam == null || !cam.Busy || cam.Killer != this;
                    }
                    else
                    {
                        over = stateT > killSeconds;
                    }
                    if (over)
                    {
                        if (despawnAfterKill)
                        {
                            UnityEngine.Object.Destroy(gameObject);
                            return;
                        }
                        if (testing)
                        {
                            testCalm = true;
                        }
                        Begin(State.Recover, 0f);
                    }
                    break;
                }
                case State.Recover:
                {
                    if (stateT > recoverSeconds)
                    {
                        Begin(State.Wander, 0f);
                        PickWander();
                    }
                    break;
                }
                case State.Pry:
                case State.Break:
                {
                    Target spotted;
                    if (Spot(out spotted) && InReach(spotted.head) && FlatTo(spotted.head.position) < grabRange * 1.6f)
                    {
                        EndPry();
                        Begin(State.Chase, 0f);
                        prey = spotted;
                        hasPrey = true;
                    }
                    else if (state == State.Pry)
                    {
                        goal = PryStep(dt, ref want);
                    }
                    else
                    {
                        goal = BreakStep(dt, ref want);
                    }
                    break;
                }
            }
        }

        if (Hurt != null)
        {
            want *= Hurt.Pace;
        }
        Vector3 steer = state != State.Kill && want > 0f ? Steer(goal) : goal;
        if (want > 0f)
        {
            if (pathOk && corner < path.corners.Length && path.corners[corner].y - transform.position.y > 1.2f)
            {
                MonsterClimb up = MonsterClimb.Up(transform.position, path.corners[corner], 0.9f);
                if (up != null)
                {
                    StartClimb(up);
                    return;
                }
            }
            if (state <= State.Search && state != State.Notice && Time.time >= doorCheckAt)
            {
                doorCheckAt = Time.time + 0.1f;
                float reach = pries ? 3.5f : (breaksDoors ? 2.5f : 1.6f);
                GillaDoor door = DoorInWay(goal, reach);
                if (door != null)
                {
                    want = 0f;
                    if (pries)
                    {
                        BeginPry(door);
                    }
                    else if (breaksDoors)
                    {
                        BeginBreak(door);
                    }
                    else if (state == State.Search)
                    {
                        Begin(State.Wander, 0f);
                        PickWander();
                    }
                    else if (state == State.Wander)
                    {
                        PickWander();
                        wait = UnityEngine.Random.Range(0.8f, 2f);
                    }
                }
            }
        }

        Vector3 here = transform.position;
        float tx = steer.x - here.x;
        float tz = steer.z - here.z;
        if (tx * tx + tz * tz < 0.09f)
        {
            want = 0f;
            tx = goal.x - here.x;
            tz = goal.z - here.z;
        }

        // Wedged, penned or in a lift (MonsterFooting): it hops out (GetOut, then Leap).
        if (state <= State.Search && state != State.Notice)
        {
            Vector3 to;
            float overBy;
            if (footing.NeedsOut(transform, cc, home, keptBack ? 0f : want, state == State.Chase ? false : !testing, dt, out to, out overBy))
            {
                GetOut(to, overBy);
                return;
            }
        }

        float sqr = tx * tx + tz * tz;
        float angle = sqr > 0.0001f ? Vector3.Angle(transform.forward, new Vector3(tx, 0f, tz)) : 0f;
        float turnSlow = Mathf.Clamp01((angle - 30f) / 80f);
        float accel = weeping ? 60f : (want > speed ? 6f : 10f);
        want *= turnSlow * -0.7f + 1f;
        speed = Mathf.MoveTowards(speed, want, dt * accel);
        if (sqr > 0.0001f && state != State.Kill)
        {
            float targetYaw = Quaternion.LookRotation(new Vector3(tx, 0f, tz)).eulerAngles.y;
            float smooth;
            float most;
            if (weeping && state == State.Chase)
            {
                smooth = 0.05f;
                most = turnSpeed * 3f;
            }
            else
            {
                smooth = state == State.Chase ? 0.12f : 0.25f;
                most = turnSpeed;
            }
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref yawVel, smooth, most, dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
        vy = cc.isGrounded ? -1f : vy - dt * gravity;

        Vector3 move = transform.forward * (state == State.Kill ? 0f : speed);
        Vector3 ahead = transform.position + move * dt + transform.forward * cc.radius;
        float before = speed;
        if (speed > 0f && LiftAhead(ahead))
        {
            move = Vector3.zero;
            speed = 0f;
        }
        else if ((speed > 0f && CrossesBarrier(ahead))
                 || (speed > 0f && GillaPitKill.InRoom(ahead) && !GillaPitKill.InRoom(transform.position)))
        {
            // Not over a barrier it isn't let past (MonsterNavMesh), and not into the pit's room.
            move = Vector3.zero;
            speed = 0f;
        }
        keptBack = before > 0f && speed <= 0f;
        if (speed > 0f && WetAhead(ahead))
        {
            move = Vector3.zero;
            speed = 0f;
        }
        cc.Move((move + Vector3.up * vy) * dt);

        float animSpeed;
        float pace;
        if (speed <= walkSpeed)
        {
            animSpeed = speed / Mathf.Max(walkSpeed, 0.01f);
            pace = walkSpeed / clipWalkSpeed;
        }
        else
        {
            float t = walkSpeed == runSpeed ? 0f : Mathf.Clamp01((speed - walkSpeed) / (runSpeed - walkSpeed));
            float walkPace = walkSpeed / clipWalkSpeed;
            animSpeed = t + 1f;
            pace = walkPace + (runSpeed / clipRunSpeed - walkPace) * t;
        }
        float minPace = 0.5f;
        if (Hurt != null && Hurt.Pace < 1f && speed > 0.02f && speed < walkSpeed)
        {
            // Limping slowly: its walk slowed to its feet.
            minPace = 0.25f;
            pace = speed / Mathf.Max(clipWalkSpeed, 0.01f);
            animSpeed = Mathf.Min(speed / (walkSpeed * 0.25f), 1f);
        }
        AnimSpeed = animSpeed;
        AnimPace = Mathf.Max(minPace, pace);
        if (animator != null)
        {
            animator.SetFloat(SpeedId, animSpeed, 0.1f, dt);
            animator.SetFloat(PaceId, AnimPace);
            if (hasPry)
            {
                animator.SetBool(PryId, Prying);
            }
        }

        LookWeight = Mathf.MoveTowards(LookWeight, lookWeightWant, dt * 3f);
        if (lookWeightWant > 0f)
        {
            Vector3 from = LookPoint.sqrMagnitude < 9.999999E-11f ? lookWant : LookPoint;
            float k = Mathf.Clamp01(1f - Mathf.Exp(dt * -8f));
            LookPoint = from + (lookWant - from) * k;
        }
    }

    // How far off something is on the level (m).
    // RECOVERY: unsure — the build works this out in place each time; a helper here for short.
    private float FlatTo(Vector3 p)
    {
        Vector3 me = transform.position;
        float dx = p.x - me.x;
        float dz = p.z - me.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // Held still by the freeze: its animator stopped where it is, and let go again after.
    private void HoldStill(bool still)
    {
        if (animator == null)
        {
            return;
        }
        if (still)
        {
            if (heldSpeed >= 0f)
            {
                return;
            }
            heldSpeed = animator.speed;
            animator.speed = 0f;
            return;
        }
        if (heldSpeed < 0f)
        {
            return;
        }
        if (!Dead)
        {
            animator.speed = heldSpeed;
        }
        heldSpeed = -1f;
    }

    // In the spawn and shop area, where no monster's let (GillaSafeArea), and not a test's.
    private bool Trespassing
    {
        get { return !Puppet && !testing && GillaSafeArea.NoMonsters(transform.position); }
    }

    private void DieInSafeArea()
    {
        if (state == State.Pry || state == State.Break)
        {
            EndPry();
        }
        climb = null;
        leaping = false;
        lurking = false;
        ClimbPitch = 0f;
        AnimSpeed = 0f;
        speed = 0f;
        shove = Vector3.zero;
        Debug.Log(string.Format("[MonsterBrain] {0} got into the spawn and shop area at {1:F1}: killed, its kind comes back on its own spot",
            name.Replace("(Clone)", "").Trim(), transform.position));
        Die();
    }

    // A step to `ahead` takes it over a barrier it isn't let past (MonsterNavMesh.Barred): one that
    // lives behind a barrier stays behind it, one that doesn't stays out.
    private bool CrossesBarrier(Vector3 ahead)
    {
        if (residentKnown < 0)
        {
            residentKnown = !livesBelow && MonsterNavMesh.Barred(home) ? 1 : 0;
        }
        bool there = MonsterNavMesh.Barred(ahead);
        bool here = MonsterNavMesh.Barred(transform.position);
        return residentKnown == 1 ? here && !there : there && !here;
    }

    // A step to `ahead` takes it into a lift car it isn't in already (MonsterFooting.InLift).
    private bool LiftAhead(Vector3 ahead)
    {
        return MonsterFooting.InLift(ahead) && !MonsterFooting.InLift(transform.position);
    }

    // Out of where it's wedged (MonsterFooting.NeedsOut): a hop to `to`, over `over` (m) on the way;
    // straight there if it's far or nothing's in the way.
    private void GetOut(Vector3 to, float over)
    {
        leapFrom = transform.position;
        leapTo = to;
        leapT = 0f;
        float dist = (to - leapFrom).magnitude;
        bool snap = over <= 0f || dist > 14f;
        leapFor = snap ? 0f : dist * 0.07f + 0.3f;
        leapRise = over > 1f ? over - 0.4f : (dist < 1.8f ? 0.08f : 0.4f);
        leaping = true;
        cc.enabled = false;
        vy = 0f;
        speed = 0f;
        if (snap)
        {
            transform.position = to;
            Land();
        }
    }

    private void Leap(float dt)
    {
        leapT += dt;
        float t = Mathf.Clamp01(leapT / Mathf.Max(leapFor, 0.01f));
        float dx = leapTo.x - leapFrom.x;
        float dz = leapTo.z - leapFrom.z;
        float sqr = dx * dx + dz * dz;
        if (sqr > 0.0001f)
        {
            float yaw = transform.eulerAngles.y;
            float targetYaw = Quaternion.LookRotation(new Vector3(dx, 0f, dz), Vector3.up).eulerAngles.y;
            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVel, 0.08f, turnSpeed * 2f, dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
        transform.position = Vector3.Lerp(leapFrom, leapTo, t) + Vector3.up * ((1f - t) * (t * (leapRise * 4f)));
        AnimPace = 1f;
        AnimSpeed = Mathf.Sqrt(sqr) < 1.8f ? 1f : 2f;
        if (animator != null)
        {
            animator.SetFloat(SpeedId, AnimSpeed, 0.1f, dt);
            animator.SetFloat(PaceId, AnimPace);
        }
        if (t >= 1f)
        {
            Land();
        }
    }

    private void Land()
    {
        leaping = false;
        cc.enabled = true;
        vy = 0f;
        speed = 0f;
        repathAt = 0f;
        trail.Clear();
        ways.Clear();
        if (state == State.Wander || state == State.Search)
        {
            if (state == State.Search)
            {
                Begin(State.Wander, 0f);
            }
            PickWander();
            wait = 0f;
        }
    }

    // Its kill carried by the clip's root (killMovesIt): it goes the way the root goes, and when the
    // clip lets go it's turned to where the root ended up facing.
    private void CarryKill()
    {
        if (!carrying || rootBone == null || model == null || animator == null)
        {
            return;
        }
        int now = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        int next = animator.GetNextAnimatorStateInfo(0).shortNameHash;
        bool blending = animator.IsInTransition(0);
        bool inKill = now == KillId;
        if (now != KillId && blending)
        {
            inKill = next == KillId;
        }
        bool leaving = now == KillId && blending && next != KillId;
        if (!inKill && !leaving)
        {
            carrying = false;
            return;
        }
        Vector3 local = model.InverseTransformPoint(rootBone.position);
        Vector3 drift = model.TransformVector(new Vector3(local.x - killRest.x, 0f, local.z - killRest.z));
        if (!Puppet && !leaving && cc != null && cc.enabled)
        {
            Vector3 step = killFrom + new Vector3(drift.x, 0f, drift.z) - transform.position;
            Vector3 here = transform.position;
            Vector3 dir = step.normalized;
            float r = cc.radius;
            if (step.sqrMagnitude > 1e-06f)
            {
                Vector3 ahead = here + step + dir * r;
                if (!WetAhead(ahead) && !LiftAhead(ahead))
                {
                    cc.Move(step);
                }
            }
        }
        Vector3 rp = rootBone.position;
        rootBone.position = new Vector3(rp.x - drift.x, rp.y, rp.z - drift.z);
        if (!leaving)
        {
            return;
        }
        float h = Heading(rootBone);
        if (!turned)
        {
            turned = true;
            killTurn = Mathf.DeltaAngle(killRestYaw, h);
            if (!Puppet)
            {
                bool off = cc != null && cc.enabled;
                if (off) cc.enabled = false;
                transform.RotateAround(rootBone.position, Vector3.up, killTurn);
                if (off) cc.enabled = true;
            }
        }
        float left = Mathf.DeltaAngle(killYaw + killRestYaw + killTurn, h + transform.eulerAngles.y);
        if (Mathf.Abs(left) > 0.01f)
        {
            rootBone.RotateAround(rootBone.position, Vector3.up, -left);
        }
    }
}
