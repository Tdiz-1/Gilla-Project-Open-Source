// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaSplashDirector : MonoBehaviour
{
    // Platforms sinking (the game's SinkAt) and you asking it to sink the one you stand on.
    private void Sinking()
    {
        GillaSplashGame game = GillaSplashGame.Current;
        bool off;
        bool racing;
        if (game != null && game.Live && game.Sinking)
        {
            racing = game.Phase == 2;
            off = false;
        }
        else
        {
            racing = false;
            off = true;
        }

        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        bool holding = Holding(gt);
        bool dirty = false;
        bool moved = false;
        foreach (GillaSinkPlatform p in sinkers)
        {
            if (p == null) continue;
            float t = -1f;
            int round = 2;
            if (!off)
            {
                if (p.index < 128 && game.SinkAt[p.index] > 0f)
                {
                    t = game.Now - game.SinkAt[p.index];
                }
                round = game.Round;
            }
            moved |= p.Show(t, round);
            bool drops = p.drops;
            if (p.Went && !drops)
            {
                Sfx.Play(sinkSounds, p.transform.position, 0.9f, 0.9f, 1.1f);
            }
            if (p.Rose && !drops)
            {
                Sfx.Play(splashSounds, p.transform.position, 0.8f, 0.92f, 1.08f);
            }
            if (p.index < sunk.Length)
            {
                float v = p.UnderNow;
                if (!Mathf.Approximately(sunk[p.index], v))
                {
                    sunk[p.index] = v;
                    dirty = true;
                }
            }
        }
        if (moved)
        {
            Physics.SyncTransforms();
        }
        if (holding)
        {
            Ride(gt);
        }
        if (dirty)
        {
            Shader.SetGlobalFloatArray(SunkId, sunk);
        }
        if (!racing) return;

        if (gt == null || gt.bodyCollider == null) return;
        if (KillCam.Local != null && KillCam.Local.Busy) return;

        for (int i = 3; i != 0; i--)
        {
            Vector3 origin;
            float dist;
            if (i == 1)
            {
                CapsuleCollider body = gt.bodyCollider;
                origin = body.transform.TransformPoint(body.center);
                dist = body.height * 0.5f * body.transform.lossyScale.y + 0.35f;
            }
            else
            {
                if (!gt.IsHandTouching(i == 3)) continue;
                bool disabled = i == 3 ? gt.leftHandDisabled : gt.rightHandDisabled;
                if (disabled) continue;
                Transform follower = i == 3 ? gt.leftHandFollower : gt.rightHandFollower;
                origin = follower.position + Vector3.up * 0.05f;
                dist = 0.2f;
            }

            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, dist, ~0x1700, QueryTriggerInteraction.Ignore))
            {
                GillaSinkPlatform platform = hit.collider.GetComponentInParent<GillaSinkPlatform>();
                if (platform != null && platform.index <= 127 && game.SinkAt[platform.index] <= 0f && Time.time >= asked[platform.index])
                {
                    asked[platform.index] = Time.time + 0.5f;
                    game.RPC_Stood(platform.index);
                }
            }
        }
    }

    // Which of your hands and feet hold on to a floating platform that carries (remembered where on it).
    private bool Holding(GorillaLocomotion.Player gt)
    {
        heldBy[0] = null;
        heldBy[1] = null;
        heldBy[2] = null;
        if (gt == null || gt.bodyCollider == null || sinkers.Count == 0) return false;
        if (KillCam.Local != null && KillCam.Local.Busy) return false;
        bool any = false;
        for (int i = 0; i < 3; i++)
        {
            Vector3 at;
            float r;
            if (i < 2)
            {
                if (i == 0 ? gt.leftHandDisabled : gt.rightHandDisabled) continue;
                at = Me.HandAt(gt, i == 1);
                r = gt.minimumRaycastDistance + 0.03f;
            }
            else
            {
                CapsuleCollider body = gt.bodyCollider;
                at = body.transform.TransformPoint(body.center) + Vector3.down * (body.height * 0.5f * body.transform.lossyScale.y);
                r = 0.1f;
            }
            int n = Physics.OverlapSphereNonAlloc(at, r, nearby, gt.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
            for (int c = 0; c < n; c++)
            {
                Rigidbody body = nearby[c].attachedRigidbody;
                if (body == null) continue;
                GillaSinkPlatform p = body.GetComponent<GillaSinkPlatform>();
                if (p == null || !p.Carries) continue;
                heldBy[i] = p;
                heldAt[i] = at;
                heldIn[i] = p.transform.InverseTransformPoint(at);
                any = true;
                break;
            }
        }
        return any;
    }

    // Moves you (and each hand) with the platform you hold on to, as it moved this frame.
    private void Ride(GorillaLocomotion.Player gt)
    {
        Vector3 move = Vector3.zero;
        int n = 0;
        for (int i = 0; i < 3; i++)
        {
            if (heldBy[i] == null) continue;
            heldAt[i] = heldBy[i].transform.TransformPoint(heldIn[i]) - heldAt[i];
            move += heldAt[i];
            n++;
        }
        if (n == 0) return;
        Vector3 avg = move / n;
        if (avg.sqrMagnitude > 1E-12f)
        {
            Me.Carry(gt, avg);
        }
        for (int i = 0; i < 2; i++)
        {
            Vector3 d;
            if (heldBy[i] != null)
            {
                d = heldAt[i];
            }
            else
            {
                d = gt.IsHandTouching(i == 0) ? Vector3.zero : avg;
            }
            Vector3 diff = d - avg;
            if (diff.sqrMagnitude > 1E-12f)
            {
                Me.CarryHand(gt, i == 1, diff);
            }
        }
    }

    private void Spawning()
    {
        if (monsterPrefab == null) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != null && runner.IsRunning)
        {
            offlineFor = 0f;
            ClearLocal();
            if (boot.Joining) return;
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            if (!Boot.TrackArm(runner)) return;
            if (!Boot.StepExtent(boot)) return;
            if (boot.Kind != NetworkBootstrap.Lobby.Splash) return;
            MakeMissing(runner);
            return;
        }
        if (boot != null && boot.Joining)
        {
            offlineFor = 0f;
            return;
        }
        offlineFor += Time.deltaTime;
        if (local.Count > 0) return;
        float wait = boot != null ? 2f : 0f;
        if (offlineFor < wait) return;
        if (built == 0)
        {
            // Offline: a NORMAL layout of its own.
            Style = 0;
            built = -1;
            Put(GillaSplashLayout.Make(Halls, 0, 1, new System.Random(), null));
        }
        for (int i = 0; i < pools.Length; i++)
        {
            GillaSplashPool pool = pools[i];
            if (pool == null || pool.monsterStart == null) continue;
            GameObject go = Instantiate(monsterPrefab, pool.monsterStart.position, pool.monsterStart.rotation);
            go.GetComponent<GillaSplashMonster>().PoolIndex = pool.index;
            local.Add(go);
        }
    }

    private void ClearLocal()
    {
        foreach (GameObject go in local)
        {
            if (go != null)
            {
                Destroy(go);
            }
        }
        local.Clear();
    }

    // As the master client: a monster for each pool that hasn't one.
    private void MakeMissing(NetworkRunner runner)
    {
        HashSet<int> have = new HashSet<int>();
        foreach (GillaSplashMonster m in GillaSplashMonster.All)
        {
            if (m.Live)
            {
                have.Add(m.PoolIndex);
            }
        }
        NetworkObject prefab;
        if (!monsterPrefab.TryGetComponent<NetworkObject>(out prefab))
        {
            UnityEngine.Debug.LogError("[GillaSplashDirector] the monster prefab has no NetworkObject");
            return;
        }
        int count = 0;
        for (int i = 0; i < pools.Length; i++)
        {
            GillaSplashPool pool = pools[i];
            if (pool == null || pool.monsterStart == null || have.Contains(pool.index)) continue;
            byte index = (byte)pool.index;
            try
            {
                NetworkObject spawned = runner.Spawn(prefab, pool.monsterStart.position, pool.monsterStart.rotation, null,
                    (r, o) => o.GetComponent<GillaSplashMonster>().MadeFor(index), (NetworkSpawnFlags)2);
                if (spawned != null)
                {
                    count++;
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError(string.Format("[GillaSplashDirector] couldn't spawn the monster for pool {0} ({1}): trying again in {2:0} s", pool.index, e.Message, 2f));
            }
        }
        if (count > 0)
        {
            UnityEngine.Debug.Log(string.Format("[GillaSplashDirector] spawned {0} water monsters on the network in '{1}', as its master client", count, runner.SessionInfo.Name));
        }
    }

    // RECOVERY: kept for project callers (build has it private static; kept public).
    public static GillaSplashMonster MonsterIn(int index)
    {
        foreach (GillaSplashMonster m in GillaSplashMonster.All)
        {
            if (m != null && m.PoolIndex == index && m.Live)
            {
                return m;
            }
        }
        return null;
    }

    // You in the water: splashes heard, wakes, drag, breath, the monster's bite, and the pit variant's fall.
    private void You(float dt)
    {
        GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
        if (gt == null || gt.headCollider == null || gt.bodyCollider == null) return;
        bool busy = KillCam.Local != null && KillCam.Local.Busy;

        CapsuleCollider body = gt.bodyCollider;
        Vector3 head = gt.headCollider.transform.position;
        Vector3 center = body.transform.TransformPoint(body.center);
        Vector3 up = body.transform.up;
        float half = body.height * 0.5f * body.transform.lossyScale.y;
        Vector3[] pts = new Vector3[4]
        {
            center - up * half,
            gt.leftHandFollower.position,
            gt.rightHandFollower.position,
            head
        };

        GillaSplashModes.Mode mode = GillaSplashModes.Current;
        if (mode.pit)
        {
            // The pit: no water to be in, only the drop; falling fast you hear the wind.
            GillaSplashPool pit = GillaSplashPool.At(head);
            float vy = dt > 0f ? (lastAt[3].y - head.y) / dt : 0f;
            if (pit != null && head.y < pit.Surface + mode.drop - 0.3f)
            {
                if (busy)
                {
                    Wind(0f, dt);
                }
                else
                {
                    Wind(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((vy - 4f) / 10f)), dt);
                    if (Bottomed(pts, mode.drop, gt))
                    {
                        Fell();
                    }
                }
            }
            else
            {
                Wind(0f, dt);
                if (!busy && Bottomed(pts, mode.drop, gt))
                {
                    Fell();
                }
            }
            for (int i = 0; i < 4; i++)
            {
                lastAt[i] = pts[i];
                wasIn[i] = false;
            }
            underFor = 0f;
            Underwater(false, gt.headCollider.transform);
            return;
        }
        Wind(0f, dt);

        Vector3 noiseAt = pts[0];
        GillaSplashPool noisePool = null;
        bool bodyIn = false;
        bool headIn = false;
        bool any = false;
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = pts[i];
            Vector3 vel = dt > 0f ? (p - lastAt[i]) / dt : Vector3.zero;
            lastAt[i] = p;
            GillaSplashPool pool;
            if ((i == 2 && gt.rightHandDisabled) || (i == 1 && gt.leftHandDisabled))
            {
                pool = null;
            }
            else
            {
                pool = GillaSplashPool.At(p);
            }
            if (pool != null && pool.In(p, i == 3 ? 0f : 0.02f))
            {
                if (i != 3 && !busy && !wasIn[i])
                {
                    float s = Mathf.Clamp01(vel.y * -0.25f);
                    Heard(pool, p, i == 0 ? s * 0.45f + 0.55f : s * 0.38f + 0.22f, true);
                }
                wasIn[i] = true;
                if (!busy && i != 3)
                {
                    Wake(p, p - vel * dt, dt, ref nextWake[i]);
                }
                bodyIn |= i == 0;
                headIn |= i == 3;
                if (i == 0 || noisePool == null)
                {
                    noiseAt = p;
                    noisePool = pool;
                }
                any = true;
            }
            else
            {
                wasIn[i] = false;
            }
        }
        underFor = headIn && !busy ? underFor + dt : 0f;

        if (!busy && any)
        {
            float d = Flat(noiseAt - lastNoise).magnitude;
            if (Time.time >= nextNoise && (d > 0.25f || Time.time >= nextNoise + 0.75f))
            {
                Heard(noisePool, noiseAt, Mathf.Clamp(d / (noiseEvery * 5f), 0f, 0.45f), false);
                lastNoise = noiseAt;
                nextNoise = Time.time + noiseEvery;
            }
            if (bodyIn && !mode.Swims)
            {
                gt.Slow(Mathf.Exp(-(drag * dt)));
            }
            GillaSplashGame game = GillaSplashGame.Current;
            if (!MonsterBrain.IgnoreLocal && (game == null || !game.Live || game.InRace(game.Runner.LocalPlayer)))
            {
                for (int i = 0; i < 4; i++)
                {
                    if (!wasIn[i]) continue;
                    GillaSplashPool pool = GillaSplashPool.At(pts[i]);
                    GillaSplashMonster m = pool != null ? MonsterIn(pool.index) : null;
                    if (m == null || !m.Hunting) continue;
                    Vector3 mouth = m.Mouth;
                    if (Flat(mouth - pts[i]).magnitude < m.reach &&
                        (!mode.Swims || Mathf.Abs(pts[i].y - mouth.y) < m.reach + 1f))
                    {
                        m.Catch();
                        break;
                    }
                }
                // Head under too long: the pool's monster has you (a variant's own breath wins).
                float limit = mode.breath > 0f ? mode.breath : breath;
                if (underFor >= limit)
                {
                    GillaSplashPool pool = GillaSplashPool.At(head);
                    GillaSplashMonster m = pool != null ? MonsterIn(pool.index) : null;
                    if (m != null)
                    {
                        m.Catch();
                    }
                }
            }
        }
        Underwater(headIn && !busy && !mode.Swims, gt.headCollider.transform);
    }

    // Any part of you this far under a pool's floor: you hit the bottom of the pit.
    private static bool Bottomed(Vector3[] parts, float drop, GorillaLocomotion.Player gt)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (i == 1 && gt.leftHandDisabled) continue;
            if (i == 2 && gt.rightHandDisabled) continue;
            GillaSplashPool pool = GillaSplashPool.Near(parts[i], 1.5f);
            if (pool != null && parts[i].y < pool.Surface + drop - 15.8f)
            {
                return true;
            }
        }
        return false;
    }

    // The wind of falling, louder and brighter the faster you go.
    private void Wind(float want, float dt)
    {
        float rate = windLevel < want ? 2.5f : 1.5f;
        windLevel = Mathf.MoveTowards(windLevel, want, rate * dt);
        if (windLevel > 0.001f)
        {
            if (wind == null)
            {
                AudioClip clip = GillaContent.ScaleFogGroup<AudioClip>("Gilla_FallWind_1");
                if (clip == null) return;
                GameObject go = new GameObject("FallWind");
                go.transform.SetParent(transform, false);
                wind = go.AddComponent<AudioSource>();
                wind.clip = clip;
                wind.loop = true;
                wind.playOnAwake = false;
                wind.spatialBlend = 0f;
                wind.dopplerLevel = 0f;
                GillaAudioVolume.Route(wind, GillaAudioVolume.Kind.Sfx);
                windCut = go.AddComponent<AudioLowPassFilter>();
            }
            wind.volume = windLevel * 0.9f;
            wind.pitch = Mathf.Clamp01(windLevel) * 0.35f + 0.85f;
            windCut.cutoffFrequency = Mathf.Min(windLevel * windLevel, 1f) * 15100f + 900f;
            if (!wind.isPlaying)
            {
                wind.time = UnityEngine.Random.Range(0f, wind.clip.length * 0.9f);
                wind.Play();
            }
        }
        else if (wind != null && wind.isPlaying)
        {
            wind.Stop();
        }
    }

    // Hit the bottom of the pit: you're out of the race, and back to the lobby (or the dock).
    private void Fell()
    {
        KillCam cam = KillCam.Local;
        if (cam == null) return;
        GillaSplashGame game = GillaSplashGame.Current;
        GillaSplashLobby lobby = GillaSplashLobby.Current;
        Transform back = spawn;
        if (game != null && game.Live && lobby != null && lobby.lobby != null)
        {
            if (game.Phase == 2 && game.InRace(game.Runner.LocalPlayer))
            {
                game.RPC_Died();
            }
            back = lobby.lobby;
        }
        cam.DieInPit(back);
    }

    private void Heard(GillaSplashPool pool, Vector3 at, float strength, bool entering)
    {
        GillaSplashMonster monster = MonsterIn(pool.index);
        if (monster != null)
        {
            monster.Splash(at, strength, entering);
            return;
        }
        Show(at, strength, entering);
    }

    public static void Show(Vector3 at, float strength, bool entering)
    {
        GillaSplashPool pool = GillaSplashPool.At(at);
        if (pool != null)
        {
            at.y = pool.Surface;
        }
        if (strength > 0.05f)
        {
            GillaSplashPool.Ripple(at, strength);
        }
        if (entering)
        {
            GillaVoxelSplash.Emit(at, strength);
        }
        GillaSplashDirector d = Instance;
        if (d == null) return;
        AudioClip[] clips;
        float volume;
        float pitchMax;
        if (entering)
        {
            clips = strength >= 0.5f ? d.splashSounds : d.dipSounds;
            volume = Mathf.Clamp01(strength) * 0.55f + 0.45f;
            pitchMax = 1.12f;
        }
        else
        {
            if (strength <= 0.12f) return;
            clips = d.wadeSounds;
            volume = strength * 0.8f + 0.3f;
            pitchMax = 1.1f;
        }
        Sfx.Play(clips, at, volume, 0.9f, pitchMax);
    }

    // Head under: the murk of the pool around your eyes, and everything heard muffled.
    private void Underwater(bool under, Transform head)
    {
        if (murk == null && under)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Underwater";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(head, false);
            go.transform.localScale = Vector3.one * 0.32f;
            go.layer = head.gameObject.layer;
            Shader veil = Shader.Find("Gilla/Veil");
            murkMat = new Material(veil != null ? veil : Shader.Find("Universal Render Pipeline/Unlit"));
            murkMat.SetFloat("_Surface", 1f);
            murkMat.SetFloat("_Cull", 0f);
            murkMat.SetFloat("_ZTest", 8f);
            murkMat.SetInt("_SrcBlend", 5);
            murkMat.SetInt("_DstBlend", 10);
            murkMat.SetInt("_ZWrite", 0);
            murkMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            murkMat.renderQueue = 4990;
            murk = go.GetComponent<Renderer>();
            murk.sharedMaterial = murkMat;
            murk.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (murk != null)
        {
            murk.enabled = under;
            if (under)
            {
                GillaSplashPool pool = GillaSplashPool.At(head.position);
                if (pool != null)
                {
                    murkMat.SetColor("_BaseColor", pool.murk);
                }
            }
        }
        if (muffle == null && under)
        {
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && !listener.TryGetComponent<AudioLowPassFilter>(out muffle))
            {
                muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
            }
        }
        if (muffle != null)
        {
            muffle.cutoffFrequency = under ? 900f : 22000f;
        }
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    // RECOVERY: stand-in for Player.HandAt(bool) / Carry(Vector3) / CarryHand(bool, Vector3) (build has them,
    // the project's Player lacks them). By reflection when present; else the follower / nothing.
    private static class Me
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type T = typeof(GorillaLocomotion.Player);
        private static readonly MethodInfo handAtM = T.GetMethod("HandAt", Any, null, new[] { typeof(bool) }, null);
        private static readonly MethodInfo carryM = T.GetMethod("Carry", Any, null, new[] { typeof(Vector3) }, null);
        private static readonly MethodInfo carryHandM = T.GetMethod("CarryHand", Any, null, new[] { typeof(bool), typeof(Vector3) }, null);

        public static Vector3 HandAt(GorillaLocomotion.Player gt, bool right)
        {
            if (handAtM != null) return (Vector3)handAtM.Invoke(gt, new object[] { right });
            return (right ? gt.rightHandFollower : gt.leftHandFollower).position;
        }

        public static void Carry(GorillaLocomotion.Player gt, Vector3 by)
        {
            carryM?.Invoke(gt, new object[] { by });
        }

        public static void CarryHand(GorillaLocomotion.Player gt, bool right, Vector3 by)
        {
            carryHandM?.Invoke(gt, new object[] { right, by });
        }
    }

    // RECOVERY: stand-in for NetworkBootstrap.TrackArm(runner) / StepExtent (build has them, the project lacks
    // them). By reflection when present; else the master-client check and Settled the project used.
    private static class Boot
    {
        private static readonly MethodInfo trackArmM = typeof(NetworkBootstrap).GetMethod("TrackArm", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(NetworkRunner) }, null);
        private static readonly PropertyInfo stepExtentP = typeof(NetworkBootstrap).GetProperty("StepExtent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        public static bool TrackArm(NetworkRunner runner)
        {
            if (trackArmM != null) return (bool)trackArmM.Invoke(null, new object[] { runner });
            return runner.IsSharedModeMasterClient || runner.GameMode == GameMode.Single;
        }

        public static bool StepExtent(NetworkBootstrap boot)
        {
            if (stepExtentP != null) return (bool)stepExtentP.GetValue(boot);
            return boot.Settled;
        }
    }
}
