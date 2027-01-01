// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// GillaFrameStats: a diagnostics log of how frames go. It boots itself after the first scene loads
// (a hidden, kept GameObject with a Watcher that calls Step every frame). Each minute it counts the
// frames, the late ones (over 20 ms) and the long ones (over 50 ms) and the longest, reads Unity's
// render and memory profiler counters (draw calls, set-pass calls, triangles, skinned meshes, memory),
// and four times a second asks the headset's display for its own CPU/GPU timings and load. Once a
// minute it logs one "[GillaFrame]" line with where you are and what the room holds (SayNow).
// It only reads and logs: nothing is sent anywhere.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Fusion;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

public static class GillaFrameStats
{
	public struct Minute
	{
		public int frames;

		public int late;

		public int longs;

		public double seconds;

		public float longest;

		public int drawsRead;

		public int setPassRead;

		public int trianglesRead;

		public int skinnedRead;

		public double draws;

		public double setPass;

		public double triangles;

		public double skinned;

		public int ownCpuLooks;

		public int ownGpuLooks;

		public int gpuBusyLooks;

		public int cpuBusyLooks;

		public int coreBusyLooks;

		public double ownCpu;

		public double ownGpu;

		public double gpuBusy;

		public double cpuBusy;

		public double coreBusy;
	}

	private class Watcher : MonoBehaviour
	{
		private void OnEnable()
		{
			Begin();
		}

		private void OnDestroy()
		{
			End();
		}

		private void Update()
		{
			try
			{
				Step(Time.unscaledDeltaTime, Time.unscaledTime);
			}
			catch (Exception e)
			{
				// One warning, then the stats stop for good.
				if (!saidStopped)
				{
					Debug.LogWarning("[GillaFrame] stopped: " + e.GetType().Name + ": " + e.Message);
				}
				saidStopped = true;
				End();
				enabled = false;
			}
		}
	}

	// 0..7 the draw-call kinds (summed), 8 set-pass, 9 triangles, 10 skinned meshes (Render);
	// 11 system memory, 12 the scripts' (GC) memory (Memory).
	private static readonly string[] CounterNames = new string[13]
	{
		"Standard Draw Calls Count",
		"Standard Instanced Draw Calls Count",
		"Standard Indirect Draw Calls Count",
		"SRP Batcher Draw Calls Count",
		"BRG Draw Calls Count",
		"BRG Indirect Draw Calls Count",
		"Null Geometry Draw Calls Count",
		"Null Geometry Indirect Draw Calls Count",
		"SetPass Calls Count",
		"Triangles Count",
		"Visible Skinned Meshes Count",
		"System Used Memory",
		"GC Used Memory"
	};

	// The headset display's own stats (XRStats tags).
	private static readonly string[] OwnNames = new string[5]
	{
		"perfmetrics.appcputime",
		"perfmetrics.appgputime",
		"perfmetrics.gpuutil",
		"perfmetrics.cpuutilavg",
		"perfmetrics.cpuutilworst"
	};

	private static Minute minute;

	private static float nextLook;

	private static float nextRenew;

	private static float displayAt = -1E+09f;

	private static int renews;

	private static bool recording;

	private static bool saidStopped;

	private static readonly ProfilerRecorder[] counters = new ProfilerRecorder[CounterNames.Length];

	private static readonly bool[] reads = new bool[CounterNames.Length];

	private static XRDisplaySubsystem display;

	private static readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();

	public static string LastSaid { get; private set; } = "";

	public static int Said { get; private set; }

	public static Minute Now => minute;

	// How many of the profiler counters are being read.
	public static int ReadingCount
	{
		get
		{
			int count = 0;
			for (int i = 0; i < reads.Length; i++)
			{
				count += reads[i] ? 1 : 0;
			}
			return count;
		}
	}

	// Whether any draw-call counter plus the set-pass and triangle counters are being read.
	public static bool ReadingDraws
	{
		get
		{
			bool any = false;
			for (int i = 0; i < 8; i++)
			{
				any |= reads[i];
			}
			if (!any)
			{
				return false;
			}
			return reads[8] && reads[9];
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		// Domain-reload-off safety: start clean every play.
		End();
		minute = default(Minute);
		display = null;
		nextLook = 0f;
		nextRenew = 0f;
		displayAt = -1E+09f;
		renews = 0;
		saidStopped = false;
		LastSaid = "";
		Said = 0;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (UnityEngine.Object.FindAnyObjectByType<Watcher>() != null)
		{
			return;
		}
		GameObject go = new GameObject("GillaFrameStats");
		go.hideFlags = HideFlags.HideInHierarchy;
		UnityEngine.Object.DontDestroyOnLoad(go);
		go.AddComponent<Watcher>();
	}

	// (Re)starts every counter that isn't being read yet.
	private static void Begin()
	{
		recording = true;
		for (int i = 0; i < counters.Length; i++)
		{
			if (reads[i] && counters[i].Valid)
			{
				continue;
			}
			counters[i].Dispose();
			ProfilerCategory category = i < 11 ? ProfilerCategory.Render : ProfilerCategory.Memory;
			counters[i] = ProfilerRecorder.StartNew(category, CounterNames[i], 1, (ProfilerRecorderOptions)24);
			reads[i] = counters[i].Valid;
		}
	}

	private static void End()
	{
		if (!recording)
		{
			return;
		}
		recording = false;
		for (int i = 0; i < counters.Length; i++)
		{
			counters[i].Dispose();
			counters[i] = default(ProfilerRecorder);
			reads[i] = false;
		}
	}

	// Adds one frame of dt seconds to m; frames over 5 s (or not positive) don't count.
	public static bool Count(ref Minute m, float dt)
	{
		bool counts = dt > 0f && !(dt > 5f);
		if (counts)
		{
			m.frames++;
			m.seconds += dt;
			if (dt > 0.02f)
			{
				m.late++;
			}
			if (dt > 0.05f)
			{
				m.longs++;
			}
			if (m.longest < dt)
			{
				m.longest = dt;
			}
		}
		return counts;
	}

	private static void Step(float dt, float now)
	{
		if (!Count(ref minute, dt))
		{
			return;
		}
		if (recording)
		{
			long drawCalls = 0L;
			bool anyDraws = false;
			for (int i = 0; i < 8; i++)
			{
				if (!reads[i])
				{
					continue;
				}
				drawCalls += counters[i].LastValue;
				anyDraws = true;
			}
			if (anyDraws)
			{
				minute.draws += drawCalls;
				minute.drawsRead++;
			}
			if (reads[8])
			{
				minute.setPass += counters[8].LastValue;
				minute.setPassRead++;
			}
			if (reads[9])
			{
				minute.triangles += counters[9].LastValue;
				minute.trianglesRead++;
			}
			if (reads[10])
			{
				minute.skinned += counters[10].LastValue;
				minute.skinnedRead++;
			}
		}

		// Four looks a second (and again if the clock jumped back).
		if (nextLook <= now || nextLook - 0.5f > now)
		{
			nextLook = now + 0.25f;
			Look(now);
			// Counters that failed to start get up to ten more tries, three seconds apart.
			if (recording && renews <= 9 && ReadingCount < counters.Length && (nextRenew <= now || nextRenew - 6f > now))
			{
				renews++;
				nextRenew = now + 3f;
				Begin();
			}
		}

		if (minute.seconds >= 60.0)
		{
			SayNow();
		}
	}

	// Reads the headset display's own timings and load into this minute.
	private static void Look(float now)
	{
		try
		{
			if (display == null || !display.running)
			{
				display = null;
				// Look for a running display at most every five seconds.
				if (now - displayAt < 5f && displayAt <= now)
				{
					return;
				}
				displayAt = now;
				displays.Clear();
				SubsystemManager.GetSubsystems(displays);
				foreach (XRDisplaySubsystem candidate in displays)
				{
					if (candidate != null && candidate.running)
					{
						display = candidate;
						break;
					}
				}
				displays.Clear();
				if (display == null)
				{
					return;
				}
			}

			for (int i = 0; i < OwnNames.Length; i++)
			{
				if (!UnityEngine.XR.Provider.XRStats.TryGetStat(display, OwnNames[i], out float value) || !(value > 0f) || float.IsInfinity(value))
				{
					continue;
				}
				switch (i)
				{
				case 0:
					minute.ownCpu += value;
					minute.ownCpuLooks++;
					break;
				case 1:
					minute.ownGpu += value;
					minute.ownGpuLooks++;
					break;
				case 2:
					minute.gpuBusy += value;
					minute.gpuBusyLooks++;
					break;
				case 3:
					minute.cpuBusy += value;
					minute.cpuBusyLooks++;
					break;
				default:
					minute.coreBusy += value;
					minute.coreBusyLooks++;
					break;
				}
			}
		}
		catch (Exception)
		{
			display = null;
			displayAt = now;
		}
	}

	// Logs this minute's line (where you are, what the room holds) and starts a new minute.
	public static string SayNow()
	{
		string where = "nowhere";
		string room = "no room";
		try
		{
			Scene scene = SceneManager.GetActiveScene();
			Camera cam = Camera.main;
			Vector3 at = cam != null ? cam.transform.position : Vector3.zero;
			string place = GillaPlaces.CurrentName;
			where = string.Concat(new string[11]
			{
				"in ",
				scene.name,
				", ",
				place != null ? place : "no place",
				" at (",
				F(at.x, "0"),
				", ",
				F(at.y, "0"),
				", ",
				F(at.z, "0"),
				")"
			});

			int things = 0;
			foreach (GillaItem item in GillaItem.All)
			{
				if (item != null && item.Net != null && item.Net.Live)
				{
					things++;
				}
			}
			int monsters = 0;
			foreach (MonsterBrain brain in MonsterBrain.All)
			{
				if (brain != null)
				{
					monsters++;
				}
			}

			NetworkBootstrap boot = NetworkBootstrap.Instance;
			NetworkRunner runner = boot != null ? boot.Runner : null;
			if (runner != null && runner.IsRunning)
			{
				int players = 0;
				foreach (PlayerRef player in runner.ActivePlayers)
				{
					players++;
				}
				int drawn = 0;
				foreach (NetworkApe ape in NetworkApe.All)
				{
					if (ape != null && !ape.IsLocal)
					{
						drawn++;
					}
				}
				room = string.Concat(new string[9]
				{
					"a room of ",
					players.ToString(),
					" (",
					drawn.ToString(),
					" others drawn, ",
					things.ToString(),
					" things, ",
					monsters.ToString(),
					" monsters)"
				});
			}
			else
			{
				// The build counts every item here, not only the live ones.
				room = string.Concat(new string[5]
				{
					"no room (",
					GillaItem.All.Count.ToString(),
					" things, ",
					monsters.ToString(),
					" monsters)"
				});
			}
		}
		catch (Exception)
		{
			// Whatever was found before the failure is used.
		}

		long memory = recording && reads[11] ? counters[11].LastValue : 0L;
		long scripts = recording && reads[12] ? counters[12].LastValue : 0L;
		LastSaid = Line(in minute, where, room, memory, scripts);
		Said++;
		minute = default(Minute);
		Debug.Log(LastSaid);
		return LastSaid;
	}

	// One "[GillaFrame]" line for a minute's numbers.
	public static string Line(in Minute m, string where, string room, long memory, long scripts)
	{
		StringBuilder sb = new StringBuilder(420);
		double seconds = m.seconds > 0.0 ? m.seconds : 1e-9;
		int frames = m.frames > 1 ? m.frames : 1;
		sb.Append("[GillaFrame] ").Append(F(m.seconds, "0")).Append(" s ").Append(where).Append(", ")
			.Append(room)
			.Append(": ")
			.Append(F(m.frames / seconds, "0.0"))
			.Append(" frames a second, ")
			.Append(F(m.late * 100.0 / frames, "0.0"))
			.Append("% of them over ")
			// RECOVERY: unsure — the build prints 16 here though Count's "late" mark is 20 ms (0.02f).
			.Append(F(16.0, "0"))
			.Append(" ms and ")
			.Append(F(m.longs * 100.0 / frames, "0.00"))
			.Append("% over ")
			.Append(F(50.0, "0"))
			.Append(" ms, the longest ")
			.Append(F(m.longest * 1000f, "0"))
			.Append(" ms");

		if (m.ownCpuLooks + m.ownGpuLooks + m.gpuBusyLooks + m.cpuBusyLooks + m.coreBusyLooks >= 1)
		{
			sb.Append("; the headset's own count:");
			string sep = " ";
			if (m.ownCpuLooks >= 1)
			{
				sb.Append(sep).Append("processor ").Append(F(m.ownCpu / m.ownCpuLooks, "0.0")).Append(" ms a frame");
				sep = ", ";
			}
			if (m.ownGpuLooks >= 1)
			{
				sb.Append(sep).Append("GPU ").Append(F(m.ownGpu / m.ownGpuLooks, "0.0")).Append(" ms a frame");
				sep = ", ";
			}
			if (m.gpuBusyLooks >= 1)
			{
				sb.Append(sep).Append("GPU ").Append(F(Percent(m.gpuBusy / m.gpuBusyLooks), "0")).Append("% busy");
				sep = ", ";
			}
			if (m.cpuBusyLooks >= 1)
			{
				sb.Append(sep).Append("processor ").Append(F(Percent(m.cpuBusy / m.cpuBusyLooks), "0")).Append("% busy");
				sep = ", ";
			}
			if (m.coreBusyLooks >= 1)
			{
				sb.Append(sep).Append("its busiest core ").Append(F(Percent(m.coreBusy / m.coreBusyLooks), "0")).Append("%");
			}
		}

		if (m.drawsRead + m.setPassRead + m.trianglesRead + m.skinnedRead >= 1)
		{
			string sep = "; ";
			if (m.drawsRead >= 1)
			{
				sb.Append(sep).Append(F(m.draws / m.drawsRead, "0")).Append(" draw calls");
				sep = ", ";
			}
			if (m.setPassRead >= 1)
			{
				sb.Append(sep).Append(F(m.setPass / m.setPassRead, "0")).Append(" set-pass calls");
				sep = ", ";
			}
			if (m.trianglesRead >= 1)
			{
				sb.Append(sep).Append(F(m.triangles / m.trianglesRead / 1000.0, "0")).Append("k triangles");
				sep = ", ";
			}
			if (m.skinnedRead >= 1)
			{
				sb.Append(sep).Append(F(m.skinned / m.skinnedRead, "0.0")).Append(" skinned meshes");
			}
			sb.Append(" a frame");
		}

		if (memory >= 1)
		{
			sb.Append("; memory ").Append(F(memory * (1.0 / 1073741824.0), "0.00")).Append(" GB");
		}
		if (scripts >= 1)
		{
			sb.Append(", the scripts' ").Append(F(scripts * (1.0 / 1048576.0), "0")).Append(" MB");
		}
		return sb.ToString();
	}

	// A share as a percent: 0..1 is scaled up, anything over 1 is taken as a percent already.
	public static double Percent(double share)
	{
		return share > 1.0 ? share : share * 100.0;
	}

	private static string F(double v, string format)
	{
		return v.ToString(format, CultureInfo.InvariantCulture);
	}
}
