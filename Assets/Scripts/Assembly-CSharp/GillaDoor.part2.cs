// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): the door's state changes (blown, pried), its slab moving each
// frame, what it comes down on, where things pushed out of the slab go, and the blown slab flying off.
using System;
using System.Reflection;
using UnityEngine;
using Random = UnityEngine.Random;

public partial class GillaDoor : MonoBehaviour
{
    // A monster blows it off its frame (not the keycard door, a BE THE MONSTER door, nor one past the 8th):
    // it's open and blown for everyone, no longer pried. Not when it's already standing open.
    public bool Blow(Vector3 away)
    {
        if (keycardOnly || modeMap || Blown || index > 7)
        {
            return false;
        }
        if (IsOpen && open == (IsOpen ? 1f : 0f))
        {
            return false;
        }
        blowAway = away;
        Mask = (1 << index) | (1 << (index + BlownShift)) | Mask;
        Mask = Mask & ~(1 << ((index & 31) ^ PriedShift));
        Changed();
        return true;
    }

    // Blown, and off its frame here at once (not waiting for Update).
    public bool Smash(Vector3 away)
    {
        bool blew = Blow(away);
        if (blew)
        {
            BlowOff();
        }
        return blew;
    }

    // The door whose slab this collider is part of.
    public static GillaDoor SlabOf(Collider c)
    {
        if (c == null)
        {
            return null;
        }
        foreach (GillaDoor door in doors)
        {
            if (door != null && door.panel != null && c.transform.IsChildOf(door.panel))
            {
                return door;
            }
        }
        return null;
    }

    // The doors' states changed here: a newer version, by you.
    private static void Changed()
    {
        NetworkApe local = NetworkApe.Local;
        Version = Version + 1;
        By = local != null ? local.owner : 0;
    }

    // A monster at this door (prying it), or standing in its doorway.
    private bool MonsterInDoorway()
    {
        Vector3 foot = Foot;
        Vector3 through = Through;
        Vector3 side = Vector3.Cross(Vector3.up, through);
        foreach (MonsterBrain monster in MonsterBrain.All)
        {
            if (monster == null)
            {
                continue;
            }
            if (monster.PryDoor == this)
            {
                return true;
            }
            Vector3 d = monster.transform.position - foot;
            if (Mathf.Abs(Vector3.Dot(d, through)) < Thickness * 0.5f + 0.9f
                && Mathf.Abs(Vector3.Dot(d, side)) < Width * 0.5f + 0.3f
                && Mathf.Abs(d.y) < 2f)
            {
                return true;
            }
        }
        return false;
    }

    // How far up the pried door is (0..1) this long (s) into its pried way up.
    public static float PryCurve(float t)
    {
        return Spline.Eval(t, PryT, PryH);
    }

    // Straight to where its state says it is (no moving there).
    private void Snap()
    {
        if (Blown)
        {
            blownShown = true;
            blownAt = Time.time;
            ShowSlab(false);
        }
        else if (blownShown)
        {
            BackIn();
        }
        moving = false;
        prying = false;
        open = IsOpen ? 1f : 0f;
        Place();
    }

    private void Update()
    {
        if (modeMap)
        {
            FollowRound();
        }
        if (blownShown != Blown)
        {
            if (Blown)
            {
                BlowOff();
            }
            else
            {
                BackIn();
            }
        }
        if (Blown)
        {
            if (modeMap)
            {
                return;
            }
            // Back in its frame blownResetSeconds after it went (each player a little apart, so they don't all
            // send it at once), unless a monster's in the doorway.
            float stagger = 0f;
            NetworkApe local = NetworkApe.Local;
            if (local != null)
            {
                stagger = (local.owner % 4) * 0.4f;
            }
            if (Time.time - blownAt <= stagger + blownResetSeconds)
            {
                return;
            }
            if (MonsterInDoorway())
            {
                return;
            }
            Mask = Mask & ~((1 << (index + BlownShift)) | (1 << index));
            Changed();
            return;
        }
        float target = IsOpen ? 1f : 0f;
        float current = open;
        if (current == target)
        {
            if (shakeFrom < 0f)
            {
                return;
            }
            Shudder();
            return;
        }
        if (!moving)
        {
            moving = true;
            if (target > current && current == 0f && (prying = Pried))
            {
                PlayPry();
            }
            else
            {
                prying = false;
                Sfx.Play(moveSounds, panel.position, 1f, 0.95f, 1.05f);
            }
        }
        float heightBefore = Height();
        float from = open;
        float dt = Time.deltaTime;
        float duration = Mathf.Max(prying ? PrySeconds : seconds, 0.05f);
        float step = dt / duration;
        float next = from + (target - from >= 0f ? step : -step);
        if (Mathf.Abs(target - from) <= step)
        {
            next = target;
        }
        open = next;
        Place();
        if (target == 0f)
        {
            CrushUnder();
        }
        float r = rise;
        float heightAfter = Height();
        if (prying)
        {
            PrySparks(r * (heightAfter - heightBefore), Time.deltaTime, open == target);
        }
        if (open == target)
        {
            if (!prying)
            {
                Sfx.Play(stopSounds, panel.position, 1f, 0.95f, 1.05f);
            }
            moving = false;
            prying = false;
        }
    }

    // While it's shutting: your own body (not while joining, the kill cam busy or you a monster) and the dummies
    // you own, within 4 m of its foot, are met by its edge where their shapes are under it (GillaDoor.Cut.cs).
    private void CrushUnder()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.Joining)
        {
            return;
        }
        KillCam kc = KillCam.Local;
        if (kc != null && kc.head != null && !kc.Busy && !MonsterPlayer.IsMonster
            && (kc.head.position - Foot).sqrMagnitude < 16f)
        {
            Dismemberment you = YourBody();
            if (you != null)
            {
                GillaWounds w = GillaWounds.On(you);
                if (w != null && Meets(w))
                {
                    MeetYou(w, you, kc);
                }
            }
        }
        GillaDummy[] dummies = GillaDummy.All.ToArray();
        for (int i = 0; i < dummies.Length; i++)
        {
            GillaDummy d = dummies[i];
            if (d == null || !d.Alive || !d.Standing || !d.Mine || d.tearing == null || d.head == null)
            {
                continue;
            }
            if ((d.head.position - Foot).sqrMagnitude > 16f)
            {
                continue;
            }
            GillaWounds w = GillaWounds.On(d.tearing);
            if (w != null && Meets(w))
            {
                MeetDummy(w, d);
            }
        }
    }

    public static bool OutOfSlabs(Transform thing, Bounds bounds, Rigidbody rb = null)
    {
        Vector3 away;
        return OutOfSlabs(thing, bounds, rb, out away);
    }

    public static bool OutOfSlabs(Transform thing, Bounds bounds, Rigidbody rb, out Vector3 away)
    {
        away = Vector3.zero;
        foreach (GillaDoor door in doors)
        {
            if (door == null || door.Blown)
            {
                continue;
            }
            Vector3 center = bounds.center;
            Vector3 foot = door.Foot;
            Vector3 up = Vector3.up;
            Vector3 through = door.Through;
            float lift = 0f;
            if (door.IsOpen)
            {
                lift = door.rise * door.Height();
            }
            float bottom = door.Foot.y + lift;
            if (bounds.center.y + bounds.extents.y < bottom || bottom + door.tall < bounds.center.y - bounds.extents.y)
            {
                continue;
            }
            Vector3 d = center - foot;
            Vector3 ext = bounds.extents;
            float along = Vector3.Dot(d, through);
            float reach = door.Thickness * 0.5f + Mathf.Abs(ext.x * through.x) + Mathf.Abs(ext.z * through.z);
            if (reach <= Mathf.Abs(along))
            {
                continue;
            }
            Vector3 side = Vector3.Cross(up, through);
            if (Mathf.Abs(ext.x * side.x) + Mathf.Abs(side.z * ext.z) + door.Width * 0.5f <= Mathf.Abs(Vector3.Dot(d, side)))
            {
                continue;
            }
            away = through * (along >= 0f ? 1f : -1f);
            thing.position = thing.position + (away * (reach + 0.02f) - through * along);
            if (rb != null)
            {
                rb.position = thing.position;
            }
            return true;
        }
        return false;
    }

    // A head this size there is under the slab's edge as it comes down: in the doorway, and no lower than
    // the edge is; which way out of the doorway it's pushed (away).
    public bool Under(Vector3 head, float size, out Vector3 away)
    {
        Vector3 d = head - Foot;
        Vector3 through = Through;
        float along = Vector3.Dot(d, through);
        away = along >= 0f ? through : -through;
        if (Mathf.Abs(along) < Thickness * 0.5f + 0.08f)
        {
            if (Width * 0.5f <= Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, through))))
            {
                return false;
            }
            if (d.y <= -0.3f)
            {
                return false;
            }
            if (rise * Height() <= size * 0.15f + d.y)
            {
                return d.y < rise * Height() + 0.6f;
            }
        }
        return false;
    }

    // How far up the slab is (0..1): eased, or along the pried way up.
    private float Height()
    {
        float t = open;
        if (prying)
        {
            return PryCurve(t * PrySeconds);
        }
        return Mathf.SmoothStep(0f, 1f, t);
    }

    // The slab where it is now: raised by rise, and knocked (punched, BE THE MONSTER's map).
    private void Place()
    {
        panel.localPosition = Knock() + shut + Vector3.up * (rise * Height());
        panel.localRotation = KnockTurn() * shutTurn;
    }

    private void Seam(float c, float up, float kick, float lift, ref ParticleSystem.EmitParams ep)
    {
        Vector3 side = Vector3.Cross(Vector3.up, Through);
        float sign = Random.value < 0.5f ? 1f : -1f;
        Vector3 foot = Foot;
        float along = (seam - 0.01f) * c;
        ep.position = foot + side * along + Vector3.up * up + Through * (sign * (Thickness * 0.5f + 0.03f));
        Vector3 through = Through;
        float outSpeed = Random.Range(0.8f, 2.2f);
        float sideSpeed = Random.Range(0.2f, 1.2f);
        float upSpeed = lift <= 0f ? Random.Range(-1.2f, 0.3f) : Random.Range(-0.3f, 1.5f);
        ep.velocity = (through * (sign * outSpeed) + side * (-(c * sideSpeed)) + Vector3.up * upSpeed) * kick;
    }

    private void PrySparks(float moved, float dt, bool atTop)
    {
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        if (prySparks == null)
        {
            prySparks = MakeSparks("PrySparks", 450, new Color(1f, 0.85f, 0.12f, 1f), new Color(1f, 0.68f, 0.03f, 1f), new Color(0.6f, 0.26f, 0.01f, 1f));
        }
        if (prySparks == null)
        {
            return;
        }
        float due = pryDue + (prySparksPerSecond + (Mathf.Abs(moved) / dt) * prySparksPerSpeed) * dt;
        int count = (int)due;
        int left = count > 39 ? 40 : count;
        pryDue = due - count;
        float kick = Mathf.Clamp((Mathf.Abs(moved) / dt) * 1.2f + 1f, 1f, 4.5f);
        ep = new ParticleSystem.EmitParams();
        if (0 < count)
        {
            do
            {
                float h = rise * Height();
                float t2 = top;
                if (t2 <= h)
                {
                    h = t2;
                }
                float t = Mathf.Clamp01(Random.value * Random.value);
                float c = Random.value < 0.5f ? 1f : -1f;
                Seam(c, h + (t2 - h) * t, kick, 1f, ref ep);
                ep.startLifetime = Random.Range(0.4f, 1.1f);
                ep.startSize = Random.Range(0.018f, 0.036f);
                prySparks.Emit(ep, 1);
                left--;
            } while (left != 0);
        }
        if (atTop)
        {
            for (int i = 40; i != 0; i--)
            {
                float v = Random.value;
                float t2 = top;
                float drop = Random.Range(0f, 0.2f);
                float k = Random.Range(1f, 2.2f);
                Seam(v < 0.5f ? 1f : -1f, t2 - drop, k, -1f, ref ep);
                ep.startLifetime = Random.Range(0.5f, 1.2f);
                ep.startSize = Random.Range(0.02f, 0.04f);
                prySparks.Emit(ep, 1);
            }
        }
    }

    // Off its frame: flung away from what blew it (when it wasn't standing open), with its bang and sparks.
    private void BlowOff()
    {
        blownShown = true;
        blownAt = Time.time;
        if (open < 1f)
        {
            Vector3 away = blowAway;
            if (away.sqrMagnitude <= 0.01f)
            {
                away = AwayFromMonster();
            }
            Fling(away);
            PlayBlow();
            BlastSparks(away);
        }
        toldAtRest = false;
        stillSince = 0f;
        blowAway = Vector3.zero;
        ShowSlab(false);
        moving = false;
        prying = false;
        open = 1f;
        Place();
    }

    // Back in its frame: the flown slab gone, unpunched.
    private void BackIn()
    {
        blownShown = false;
        heldBy = -1;
        punches = 0;
        shakeFrom = -1f;
        knockWay = Vector3.zero;
        if (flying != null)
        {
            Destroy(flying);
        }
        ShowSlab(true);
    }

    // The slab's renderers and colliders (those on to begin with) on or off.
    private void ShowSlab(bool on)
    {
        if (slabRenderers == null)
        {
            slabRenderers = Array.FindAll(panel.GetComponentsInChildren<Renderer>(true), r => r.enabled);
            slabColliders = Array.FindAll(panel.GetComponentsInChildren<Collider>(true), c => c.enabled);
        }
        for (int i = 0; i < slabRenderers.Length; i++)
        {
            if (slabRenderers[i] != null)
            {
                slabRenderers[i].enabled = on;
            }
        }
        for (int i = 0; i < slabColliders.Length; i++)
        {
            if (slabColliders[i] != null)
            {
                slabColliders[i].enabled = on;
            }
        }
    }

    // Which way it flies when nothing said: along a forklift ramming it, else away from the monster
    // (the map's within 4 m, else a monster player's head within 6 m), else through it.
    private Vector3 AwayFromMonster()
    {
        Vector3 foot = Foot;
        if (GillaForklift.Ramming(foot, 6f, out Vector3 way))
        {
            return Vector3.Dot(way, Through) >= 0f ? Through : -Through;
        }
        foreach (MonsterBrain monster in MonsterBrain.All)
        {
            if (monster == null)
            {
                continue;
            }
            Vector3 d = monster.transform.position - foot;
            if (d.sqrMagnitude < 16f)
            {
                return Vector3.Dot(d, Through) < 0f ? Through : -Through;
            }
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape == null || !ape.IsMonster || ape.head == null)
            {
                continue;
            }
            Vector3 d = ape.head.position - foot;
            if (d.sqrMagnitude < 36f)
            {
                return Vector3.Dot(d, Through) < 0f ? Through : -Through;
            }
        }
        return Through;
    }

    private void Fling(Vector3 away)
    {
        Rigidbody rb = MakeLoose();
        Vector3 flat = new Vector3(away.x, 0f, away.z);
        Vector3 dir;
        if (flat.sqrMagnitude <= 0.0001f)
        {
            dir = Through;
        }
        else
        {
            dir = flat.normalized;
        }
        float speed = 5.5f;
        if (!modeMap)
        {
            speed = Random.Range(8f, 11f);
        }
        float upSpeed = 2.5f;
        if (!modeMap)
        {
            upSpeed = Random.Range(3f, 4.5f);
        }
        rb.linearVelocity = dir * speed + Vector3.up * upSpeed;
        rb.angularVelocity = modeMap ? Vector3.zero : Random.insideUnitSphere * Random.Range(4f, 7f);
    }
}
