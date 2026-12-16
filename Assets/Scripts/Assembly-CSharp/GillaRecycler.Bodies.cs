// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's recycler also eats bodies (GillaCorpse) and the parts torn off them: one dropped or
// thrown in its mouth (or on its lip) is told to the room once (SwallowBodies: by whoever threw it,
// else the room's master client; offline, here) as NetworkApe.RPC_RecycleCorpse, and every copy eats
// it (Eat): it's pulled down between the rollers, turning and shrinking, wet as it goes (Wet), and is
// gone at the bottom. Bodies are worth no bolts: the screen says it chewed them up.
// GillaCorpse's own side of it (as in the build): ThrownBy(part) says who tells, InHand(part) leaves
// held ones alone, Recycling(part) keeps a body from being taken twice, GoingIn(part) lets go of it and
// gives what's carried in, Recycled(part) puts it away at the bottom.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class GillaRecycler
{
	private class Eaten
	{
		public GillaCorpse body;
		public int part;
		public Transform thing;
		public float t;
		public float takes;
		public Vector3 from;
		public Vector3 size;
		public Vector3 spin;
		public Quaternion turn;
		// where the thing's middle is from its pivot, as it went in (in its own frame)
		public Vector3 middle;
	}

	// s between looks for bodies in its mouth.
	private const float BodyLookEvery = 0.2f;
	// s before the same body is told again.
	private const float TellAgain = 3f;
	// How far outside its mouth's box a body's middle still counts (m): bodies are big.
	private const float BodyReach = 0.15f;

	private readonly List<Eaten> eating = new List<Eaten>();
	private readonly Dictionary<int, float> toldAt = new Dictionary<int, float>();
	private float nextBodyLook;
	private GillaGoreAssets gore;
	private float wetAt = -10f;

	// Bodies and torn parts in its mouth (or on its lip), told to the room.
	private void SwallowBodies()
	{
		if (Time.time < nextBodyLook) return;
		nextBodyLook = Time.time + BodyLookEvery;
		if (GillaCorpse.All.Count == 0 || mouth == null) return;
		int me = all.IndexOf(this);
		if (me < 0 || me > 255) return;
		for (int i = GillaCorpse.All.Count - 1; i >= 0; i--)
		{
			if (i >= GillaCorpse.All.Count) continue;
			GillaCorpse c = GillaCorpse.All[i];
			if (c == null || !c.gameObject.activeInHierarchy) continue;
			for (int part = 0; part < GillaCorpse.Parts; part++)
			{
				if (part != 0 && (!c.IsOff(part) || !c.Has(part))) continue;
				Transform thing = part == 0 ? c.transform : c.PartTransform(part);
				if (thing == null || EatingNow(c, part) || c.Recycling(part) || c.InHand(part)) continue;
				Vector3 p = Middle(thing);
				if (!Near(mouth, p) && !Near(lip, p)) continue;
				int key = c.Id * 4 + part;
				float at;
				if (toldAt.TryGetValue(key, out at) && Time.time - at < TellAgain) continue;
				// who tells: whoever threw it in (a moment ago), else the master
				int thrower = c.ThrownBy(part);
				bool tell = thrower >= 0 ? IsYou(thrower) || (!InRoom(thrower) && Master()) : Master();
				if (!tell) continue;
				toldAt[key] = Time.time;
				Tell(c.Id, part, me);
			}
		}
		if (toldAt.Count > 64)
		{
			List<int> old = new List<int>();
			foreach (KeyValuePair<int, float> kv in toldAt)
			{
				if (Time.time - kv.Value > TellAgain) old.Add(kv.Key);
			}
			for (int i = 0; i < old.Count; i++) toldAt.Remove(old[i]);
		}
	}

	// To the room (everyone eats it), and here at once (Eat takes it once).
	private void Tell(int corpse, int part, int me)
	{
		NetworkApe local = NetworkApe.Local;
		NetworkRunner runner = Runner();
		if (local != null && runner != null && runner.IsRunning && local.Object != null && local.Object.IsValid && local.Object.HasStateAuthority)
		{
			try
			{
				local.RPC_RecycleCorpse(corpse, (byte)part, (byte)me);
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("GillaRecycler: couldn't tell the room of a body: " + e.Message);
			}
		}
		Eat(corpse, part);
	}

	// Whether p is in box or just outside it (BodyReach): a body's middle can be off the box.
	private static bool Near(Transform box, Vector3 p)
	{
		if (box == null) return false;
		Vector3 l = box.InverseTransformPoint(p);
		Vector3 s = box.lossyScale;
		float ex = 0.5f + BodyReach / Mathf.Max(Mathf.Abs(s.x), 0.01f);
		float ey = 0.5f + BodyReach / Mathf.Max(Mathf.Abs(s.y), 0.01f);
		float ez = 0.5f + BodyReach / Mathf.Max(Mathf.Abs(s.z), 0.01f);
		return Mathf.Abs(l.x) <= ex && Mathf.Abs(l.y) <= ey && Mathf.Abs(l.z) <= ez;
	}

	private static NetworkRunner Runner()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		return boot != null ? boot.Runner : null;
	}

	// Whether that player (a PlayerId) is you.
	private static bool IsYou(int player)
	{
		NetworkRunner runner = Runner();
		if (runner == null || !runner.IsRunning) return true;
		return runner.LocalPlayer.PlayerId == player;
	}

	// Whether that player's in the room.
	private static bool InRoom(int player)
	{
		NetworkRunner runner = Runner();
		if (runner == null || !runner.IsRunning) return false;
		foreach (PlayerRef p in runner.ActivePlayers)
		{
			if (p.PlayerId == player) return true;
		}
		return false;
	}

	// Whether you're the room's master client (or there's no room: you're all there is).
	private static bool Master()
	{
		NetworkRunner runner = Runner();
		if (runner == null || !runner.IsRunning) return true;
		return GillaNetGuard.IsMaster(runner, runner.LocalPlayer);
	}

	// A body (part 0) or a part torn off it, eaten: pulled down into it. Everyone's copy does it
	// (NetworkApe.RPC_RecycleCorpse); one already going in isn't taken twice.
	public void Eat(int corpse, int part)
	{
		if (!Application.isPlaying) return;
		if (part < 0 || part >= GillaCorpse.Parts) return;
		GillaCorpse c = GillaCorpse.Find(corpse);
		if (c == null) return;
		if (part != 0 && !c.IsOff(part)) part = 0;   // still on it: the body goes, with it
		if (EatingNow(c, part) || c.Recycling(part)) return;
		// let go of (hands, pulls), marked as going in; what's carried in
		Transform thing = c.GoingIn(part);
		if (thing == null) thing = part == 0 ? c.transform : c.PartTransform(part);
		if (thing == null) return;
		Hush(thing);
		Eaten e = new Eaten();
		e.body = c;
		e.part = part;
		e.thing = thing;
		e.takes = part == 0 ? 2.2f : 1.1f;
		e.from = thing.position;
		e.turn = thing.rotation;
		e.size = thing.localScale;
		e.middle = Quaternion.Inverse(thing.rotation) * (Middle(thing) - thing.position);
		e.spin = Random.onUnitSphere * Random.Range(80f, 180f);
		eating.Add(e);
		Wet(thing.position, 0.9f, 0.9f);
		dirty = true;
	}

	// The bodies going in: down between the rollers, turning, shrinking; wet as they go.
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
			e.t += dt / Mathf.Max(e.takes, 0.1f);
			float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e.t));
			Transform target = nip != null ? nip : mouth;
			Vector3 at = target != null ? target.position : transform.position;
			Quaternion turn = Quaternion.Euler(e.spin * e.t) * e.turn;
			float shrink = 1f - 0.9f * Mathf.Min(k * k, 1f);
			// its middle goes to the nip (its pivot can be anywhere on it)
			Vector3 goal = at - turn * (e.middle * shrink);
			e.thing.position = Vector3.Lerp(e.from, goal, k) + Random.insideUnitSphere * (k * 0.015f);
			e.thing.rotation = turn;
			e.thing.localScale = e.size * shrink;
			if (k > 0.3f) Wet(at, 0.55f + 0.3f * k, Random.Range(0.8f, 1.1f));
			if (e.t >= 1f)
			{
				eating.RemoveAt(i);
				Done(e);
				Crunch(at, 0.9f);
				waiting.Enqueue((PartLabel(e.part), 0, false));
			}
		}
	}

	// Wet at `at`: a squelch (the gore's chew sounds: its punch sounds here; else a low crunch) and now
	// and then some blood.
	private void Wet(Vector3 at, float volume, float pitch)
	{
		if (Time.time - wetAt < 0.22f) return;
		wetAt = Time.time;
		if (gore == null) gore = Resources.Load<GillaGoreAssets>("GillaGore");
		AudioClip[] chew = gore != null ? gore.chewSounds : null;
		AudioClip[] clips = chew != null && chew.Length > 0 ? chew : crunch;
		if (clips != null && clips.Length > 0)
		{
			Sfx.Play(clips, at, volume, pitch * 0.85f, pitch * 1.0f);
		}
		if (gore != null && gore.spray != null && Random.value < 0.5f)
		{
			Blood.Burst(at + Vector3.up * 0.05f, (Vector3.up + Front * 0.6f).normalized, gore.spray, 0.5f);
		}
	}

	private bool EatingNow(GillaCorpse c, int part)
	{
		for (int i = 0; i < eating.Count; i++)
		{
			if (eating[i].body == c && (eating[i].part == part || eating[i].part == 0)) return true;
		}
		return false;
	}

	// In someone's hand: left alone (the hand would fight it).
	private static bool InHand(GillaCorpse c, int part)
	{
		return c != null && c.InHand(part);
	}

	// Its middle: its first body's, else its pivot.
	private static Vector3 Middle(Transform thing)
	{
		Rigidbody rb = thing.GetComponentInChildren<Rigidbody>();
		return rb != null ? rb.worldCenterOfMass : thing.position;
	}

	// Going in: no more physics on it (it's carried down), nothing to bump.
	private static void Hush(Transform thing)
	{
		Rigidbody[] bodies = thing.GetComponentsInChildren<Rigidbody>();
		for (int i = 0; i < bodies.Length; i++)
		{
			if (!bodies[i].isKinematic)
			{
				bodies[i].linearVelocity = Vector3.zero;
				bodies[i].angularVelocity = Vector3.zero;
			}
			bodies[i].isKinematic = true;
		}
		Collider[] cols = thing.GetComponentsInChildren<Collider>();
		for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;
	}

	// At the bottom: gone (GillaCorpse.Recycled: a whole body as on its timer, a half whose other
	// half's still about put away, a torn part destroyed).
	private static void Done(Eaten e)
	{
		GillaCorpse c = e.body;
		if (c == null) return;
		c.Recycled(e.part);
	}

	private static string PartLabel(int part)
	{
		switch (part)
		{
			case 1: return "A HEAD";
			case 2:
			case 3: return "AN ARM";
		}
		return "A BODY";
	}
}
