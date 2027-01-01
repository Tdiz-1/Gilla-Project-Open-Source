// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// The recycler eats bodies (GillaCorpse) and the parts torn off them too. One dropped or thrown in its
// mouth (or on its lip) is told to the room (SwallowBodies: by whoever threw it if they're still in the
// room, else the room's master) as NetworkApe.RPC_RecycleCorpse, and every copy eats it (Eat): it's pulled
// down between the rollers, turning and shrinking, spraying blood as it goes, and is gone at the bottom
// (Chew), with a splat of blood round the machine. Bodies are worth no bolts and aren't shown on its screen.
using UnityEngine;

public partial class GillaRecycler
{
    // Bodies and torn parts in its mouth (or on its lip), told to the room; looked for ten times a second.
    private void SwallowBodies()
    {
        if (Time.time < nextBodyLook)
        {
            return;
        }
        if (GillaCorpse.All.Count == 0)
        {
            return;
        }
        nextBodyLook = Time.time + 0.1f;
        foreach (GillaCorpse c in GillaCorpse.All)
        {
            if (c == null)
            {
                continue;
            }
            for (int part = 0; part < 4; part++)
            {
                if (part != 0)
                {
                    if (!c.IsOff(part) || !c.Has(part))
                    {
                        continue;
                    }
                }
                else if (c.Ripped || !c.Has(0))
                {
                    continue;
                }
                if (c.Recycling(part) || c.InHand(part))
                {
                    continue;
                }
                Transform thing = c.Thing(part);
                Rigidbody rb;
                Vector3 p = thing.TryGetComponent(out rb) ? rb.worldCenterOfMass : thing.position;
                if (!Near(mouth, p) && !Near(lip, p))
                {
                    continue;
                }
                (int, int) key = (c.Id, part);
                float at;
                if (toldAt.TryGetValue(key, out at) && Time.time - at < 1f)
                {
                    continue;
                }
                // who tells: whoever threw it in, if they're in the room; else the master
                int thrower = c.ThrownBy(part);
                bool tell;
                // RECOVERY: the build's "no thrower" is int.MinValue; this project's ThrownBy gives -1
                if (thrower >= 0 && InRoom(thrower))
                {
                    tell = IsYou(thrower);
                }
                else
                {
                    tell = Master();
                }
                if (!tell)
                {
                    continue;
                }
                toldAt[key] = Time.time;
                NetworkApe local = NetworkApe.Local;
                if (local != null && local.Object != null && local.Object.Runner && local.Object.HasStateAuthority)
                {
                    // RECOVERY: unsure — the build's last check before the RPC is a NetworkObject helper,
                    // read as HasStateAuthority (the RPC's source is the state authority)
                    local.RPC_RecycleCorpse(c.Id, (byte)part, (byte)all.IndexOf(this));
                }
                else
                {
                    Eat(c.Id, part);
                }
            }
        }
    }

    // Whether p is in box, or a little out of it (a body's middle can be off the box).
    private static bool Near(Transform box, Vector3 p)
    {
        if (box == null)
        {
            return false;
        }
        Vector3 l = box.InverseTransformPoint(p);
        return Mathf.Abs(l.x) <= 0.7f && Mathf.Abs(l.y) <= 0.7f && Mathf.Abs(l.z) <= 0.7f;
    }

    // Whether that player (a PlayerId) is you.
    private static bool IsYou(int player)
    {
        NetworkApe local = NetworkApe.Local;
        int you = local != null ? local.PlayerId : Fusion.PlayerRef.None.PlayerId;
        return you == player;
    }

    // Whether that player's in the room (you, or one of the apes about).
    private static bool InRoom(int player)
    {
        NetworkApe local = NetworkApe.Local;
        int you = local != null ? local.PlayerId : Fusion.PlayerRef.None.PlayerId;
        if (you == player)
        {
            return true;
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && ape.PlayerId == player)
            {
                return true;
            }
        }
        return false;
    }

    // Whether you're the room's master client (or there's no room: you're all there is).
    private static bool Master()
    {
        NetworkApe local = NetworkApe.Local;
        if (local == null)
        {
            return true;
        }
        if (local.Runner == null)
        {
            return true;
        }
        return local.Runner.IsSharedModeMasterClient;
    }

    // A body (part 0) or a part torn off it, eaten: pulled down into it. Everyone's copy does it
    // (NetworkApe.RPC_RecycleCorpse); one already going in isn't taken twice, nor one far from it.
    public void Eat(int corpse, int part)
    {
        if (!Application.isPlaying)
        {
            return;
        }
        GillaCorpse c = GillaCorpse.Find(corpse);
        if (part > 3 || c == null)
        {
            return;
        }
        if (!c.Has(part) || c.Recycling(part))
        {
            return;
        }
        if (part != 0)
        {
            if (!c.IsOff(part))
            {
                return;
            }
        }
        else if (c.Ripped)
        {
            return;
        }
        if ((c.Thing(part).position - mouth.position).sqrMagnitude > 64f)
        {
            return;
        }
        Transform thing = c.GoingIn(part);
        Eaten e = new Eaten();
        e.body = c;
        e.thing = thing;
        e.part = part;
        e.takes = part == 0 ? 1.1f : 0.8f;
        e.from = thing.position;
        e.turn = thing.rotation;
        e.size = thing.localScale;
        e.spin = Random.onUnitSphere * (part == 0 ? Random.Range(90f, 160f) : Random.Range(200f, 380f));
        eating.Add(e);
        Transform target = nip != null ? nip : mouth;
        Vector3 at = target.position;
        Wet(at, 0.9f, 0.6f);
        // blood spraying up out of its mouth while it chews
        GameObject spray = new GameObject("RecyclerBlood");
        spray.transform.SetParent(transform, false);
        spray.transform.position = at + Vector3.up * 0.08f;
        Vector3 dir = (Vector3.up * 1.6f + Front).normalized;
        Blood.Spray(spray.transform, dir, null, e.takes + 0.8f, part == 0 ? 70 : 40, part == 0 ? 5 : 3, part == 0 ? 1f : 0.8f);
        Object.Destroy(spray, e.takes + 3f);
        dirty = true;
    }

    // The bodies going in: down between the rollers, turning, shrinking; gone at the bottom.
    private void Chew(float dt)
    {
        for (int i = eating.Count - 1; i >= 0; i--)
        {
            Eaten e = eating[i];
            if (e.thing == null || e.body == null)
            {
                eating.RemoveAt(i);
                continue;
            }
            e.t += dt / e.takes;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e.t));
            Transform target = nip != null ? nip : mouth;
            Vector3 at = target.position;
            e.thing.position = Vector3.Lerp(e.from, at, k) + Random.insideUnitSphere * (k * 0.025f);
            e.thing.rotation = Quaternion.Euler(e.spin * e.t) * e.turn;
            e.thing.localScale = e.size * (1f - 0.94f * Mathf.Min(k * k, 1f));
            if (e.t < 1f)
            {
                continue;
            }
            eating.RemoveAt(i);
            e.body.Recycled(e.part);
            int part = e.part;
            Vector3 dir = Vector3.up + Front * 0.8f;
            dir = dir.magnitude > 1e-05f ? dir / dir.magnitude : Vector3.zero;
            Blood.Burst(at + dir * 0.1f, dir, null, part == 0 ? 1f : 0.6f);
            Vector3 f = Front;
            GillaSplatter.Around(at + new Vector3(f.x * 0.35f, 0.2f, f.z * 0.35f), part == 0 ? 1.3f : 0.8f, null);
            if (crunch != null && crunch.Length != 0 && Time.time - crunchedAt >= 0.6f)
            {
                crunchedAt = Time.time;
                Sfx.Play(crunch, at, 0.4f, 0.75f, 0.9f);
            }
            Wet(at, 1f, 0.75f);
        }
    }

    // Wet at `at`: the gore's punch sounds, not too often.
    private void Wet(Vector3 at, float volume, float pitch)
    {
        if (gore == null)
        {
            gore = Resources.Load<GillaGoreAssets>("GillaGore");
        }
        if (Time.time - wetAt < 0.6f)
        {
            return;
        }
        wetAt = Time.time;
        if (gore != null && gore.punchSounds != null && gore.punchSounds.Length != 0)
        {
            Sfx.Play(gore.punchSounds, at, volume * 0.65f, pitch, pitch + 0.12f);
        }
    }
}
