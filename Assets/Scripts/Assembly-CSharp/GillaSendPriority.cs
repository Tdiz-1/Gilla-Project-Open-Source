// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL and ARM64) -- not the original source.
// How often the room's server sends you each other player and monster (Fusion Shared mode's per-object
// priority for the local player): every tick when they're within 12 m of your camera, every 2nd within 30 m,
// every 4th within 60 m, every 8th past that (5x further for monsters). Moving to a slower rate waits until
// they're a little past the edge (10 / 28 / 58 m) so it doesn't flicker. A screen showing a camera (the
// monster cam, the splash spectate screens, the PvP cam) calls SeenFrom with where it looks from: for 1.5 s
// that place counts as being near you too. Twice a second (Watcher) the rates are worked out again; Asked
// counts how many were changed.
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using UnityEngine;

public static class GillaSendPriority
{
	private class Watcher : MonoBehaviour
	{
		private float next;

		private void Update()
		{
			if (Time.unscaledTime < next)
			{
				return;
			}
			next = Time.unscaledTime + 0.5f;
			Look();
		}
	}

	// The rate each object was given (send every Nth tick).
	private static readonly Dictionary<NetworkId, int> given = new Dictionary<NetworkId, int>();
	private static NetworkRunner givenOn;
	// Places screens look from, and when they last said so.
	private static readonly Dictionary<Object, (Vector3 at, float when)> screenEyes = new Dictionary<Object, (Vector3 at, float when)>();
	private static readonly List<Object> staleEyes = new List<Object>();

	// How many rates have been changed.
	public static int Asked { get; private set; }

	// The rate (send every Nth tick: 1, 2, 4 or 8) for something this far away that had `was` before.
	public static int For(float metres, int was)
	{
		int rate;
		if (metres < 12f)
		{
			rate = 1;
		}
		else if (metres < 30f)
		{
			rate = 2;
		}
		else if (metres < 60f)
		{
			rate = 4;
		}
		else
		{
			rate = 8;
		}
		if (rate < was)
		{
			// Nearer again: only once well inside the band it was in.
			float edge = was > 7 ? 58f : (was > 3 ? 28f : 10f);
			if (edge < metres)
			{
				return was;
			}
		}
		return rate;
	}

	// A screen shows what is seen from here (for the next 1.5 s).
	public static void SeenFrom(Object screen, Vector3 at)
	{
		if (screen != null)
		{
			screenEyes[screen] = (at, Time.unscaledTime);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		given.Clear();
		givenOn = null;
		Asked = 0;
		screenEyes.Clear();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (Object.FindAnyObjectByType<Watcher>() != null)
		{
			return;
		}
		GameObject go = new GameObject("GillaSendPriority");
		go.hideFlags = HideFlags.HideInHierarchy;
		Object.DontDestroyOnLoad(go);
		go.AddComponent<Watcher>();
	}

	private static void Look()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		NetworkRunner runner = boot != null ? boot.Runner : null;
		if (runner == null || !runner.IsRunning || runner.GameMode != GameMode.Shared)
		{
			if (given.Count > 0)
			{
				given.Clear();
			}
			givenOn = null;
			return;
		}
		if (runner != givenOn)
		{
			given.Clear();
			givenOn = runner;
		}
		Camera cam = Camera.main;
		if (cam == null)
		{
			return;
		}
		Vector3 yours = cam.transform.position;
		ForgetOldScreens();
		PlayerRef me = runner.LocalPlayer;
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape == null)
			{
				continue;
			}
			NetworkObject o = ape.Object;
			if (o == null || !o.Runner || !o.Runner.Exists(o) || o.HasStateAuthority)
			{
				continue;
			}
			NetworkId id = o.Id;
			Vector3 at = ape.head != null ? ape.head.position : ape.transform.position;
			int was;
			if (!given.TryGetValue(id, out was))
			{
				was = 1;
			}
			int rate = RateFor(at, yours, was, 1f);
			if (rate != was && SetPriority(o, me, rate))
			{
				given[id] = rate;
				Asked++;
			}
		}
		foreach (MonsterBrain brain in MonsterBrain.All)
		{
			if (brain == null || !brain.TryGetComponent<NetworkObject>(out NetworkObject o))
			{
				continue;
			}
			if (!o.Runner || !o.Runner.Exists(o) || o.HasStateAuthority)
			{
				continue;
			}
			NetworkId id = o.Id;
			int was;
			if (!given.TryGetValue(id, out was))
			{
				was = 1;
			}
			// Monsters are big and loud: they count as 5x nearer.
			int rate = RateFor(brain.transform.position, yours, was, 5f);
			if (rate != was && SetPriority(o, me, rate))
			{
				given[id] = rate;
				Asked++;
			}
		}
	}

	// The rate for something at `at`, by its distance from you or from whatever a screen shows (the nearest),
	// that distance divided by stretch (at least 1).
	public static int RateFor(Vector3 at, Vector3 yours, int was, float stretch = 1f)
	{
		float now = Time.unscaledTime;
		float d = Vector3.Distance(yours, at);
		foreach (KeyValuePair<Object, (Vector3 at, float when)> eye in screenEyes)
		{
			if (eye.Key != null && now - eye.Value.when <= 1.5f)
			{
				float e = Vector3.Distance(eye.Value.at, at);
				d = d < e ? d : e;
			}
		}
		float s = stretch < 1f ? 1f : stretch;
		return For(d / s, was);
	}

	// Screens that are gone, or haven't said for 1.5 s, are forgotten.
	private static void ForgetOldScreens()
	{
		if (screenEyes.Count == 0)
		{
			return;
		}
		float now = Time.unscaledTime;
		staleEyes.Clear();
		foreach (KeyValuePair<Object, (Vector3 at, float when)> eye in screenEyes)
		{
			if (eye.Key == null || now - eye.Value.when > 1.5f)
			{
				staleEyes.Add(eye.Key);
			}
		}
		foreach (Object k in staleEyes)
		{
			screenEyes.Remove(k);
		}
	}

	// RECOVERY: the build calls NetworkObject.SetPriority(PlayerRef, int) (Fusion 2's Shared-mode send priority);
	// the project's Fusion is older and lacks it. It is called by reflection when the Fusion in the project has it,
	// else nothing changes (and nothing is recorded, so it is asked again).
	private static MethodInfo setPriority;
	private static bool setPriorityLooked;

	private static bool SetPriority(NetworkObject o, PlayerRef player, int rate)
	{
		if (!setPriorityLooked)
		{
			setPriorityLooked = true;
			setPriority = typeof(NetworkObject).GetMethod("SetPriority", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(PlayerRef), typeof(int) }, null);
		}
		if (setPriority == null)
		{
			return false;
		}
		object r = setPriority.Invoke(o, new object[] { player, rate });
		return r is bool b && b;
	}
}
