// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// GillaNetStats: a diagnostics log of what the room sends. It boots itself after the first scene
// loads (a hidden, kept GameObject with a Watcher that calls Step every frame). While the runner is a
// running Shared-mode room it adds up Fusion's own counters (bytes, packets and object updates in and
// out) and once a minute logs the rates; every five minutes it samples for four seconds which kinds of
// networked objects (players, things, monsters, the rest) the incoming state belongs to; and four
// times a second it notes whether your mic is sending and how loud, and how many others' voices are
// playing, logging that once a minute. It only reads and logs: nothing is sent anywhere.
using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Statistics;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

public static class GillaNetStats
{
	private enum Kind
	{
		Players = 0,
		Things = 1,
		Monsters = 2,
		Rest = 3,
		Count = 4
	}

	private class Watcher : MonoBehaviour
	{
		private void Update()
		{
			try
			{
				Step();
			}
			catch (Exception e)
			{
				// One warning, then the stats stop for good.
				if (!saidNone)
				{
					Debug.LogWarning("[GillaNetStats] stopped: " + e.GetType().Name + ": " + e.Message);
				}
				saidNone = true;
				enabled = false;
			}
		}
	}

	private static NetworkRunner on;

	private static float since;

	private static float nextSay;

	private static float nextSample;

	private static float sampleUntil = -1f;

	private static double bytesIn;

	private static double bytesOut;

	private static double packetsIn;

	private static double packetsOut;

	private static double updatesIn;

	private static bool anyCounted;

	private static bool saidNone;

	private static readonly List<NetworkObject> objects = new List<NetworkObject>();

	private static readonly Dictionary<NetworkId, Kind> sampled = new Dictionary<NetworkId, Kind>();

	private static readonly double[] kindIn = new double[4];

	private static readonly int[] kindCount = new int[4];

	// The mic's loudness steps (peak amplitude). RECOVERY: unsure — the build fills this from a
	// static data blob; these are the only four rising 0..1 floats among the build's 16-byte blobs.
	private static readonly float[] MicSteps = new float[4] { 0.01f, 0.02f, 0.05f, 0.1f };

	private static float nextVoice;

	private static float nextVoiceSay = -1f;

	private static double voiceSeconds;

	private static double micOut;

	private static double voicesIn;

	private static double voicesOf;

	// Seconds the mic spent under each step, plus one slot for "over the last step".
	private static readonly double[] micAt = new double[5];

	public static float InRate { get; private set; }

	public static float OutRate { get; private set; }

	public static string LastSaid { get; private set; } = "";

	public static string LastShares { get; private set; } = "";

	public static string LastVoice { get; private set; } = "";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		// Domain-reload-off safety: start clean every play.
		on = null;
		Zero();
		ZeroVoice();
		nextVoiceSay = -1f;
		saidNone = false;
		OutRate = -1f;
		InRate = -1f;
		LastVoice = "";
		LastShares = "";
		LastSaid = "";
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (UnityEngine.Object.FindAnyObjectByType<Watcher>() != null)
		{
			return;
		}
		GameObject go = new GameObject("GillaNetStats");
		go.hideFlags = HideFlags.HideInHierarchy;
		UnityEngine.Object.DontDestroyOnLoad(go);
		go.AddComponent<Watcher>();
	}

	private static void Zero()
	{
		sampleUntil = -1f;
		bytesIn = 0.0;
		bytesOut = 0.0;
		packetsIn = 0.0;
		packetsOut = 0.0;
		updatesIn = 0.0;
		anyCounted = false;
		sampled.Clear();
	}

	private static void Step()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		NetworkRunner runner = boot != null ? boot.Runner : null;
		if (runner == null || !runner.IsRunning || runner.GameMode != GameMode.Shared)
		{
			if (on != null)
			{
				on = null;
				Zero();
			}
			return;
		}

		float now = Time.unscaledTime;
		if (runner != on)
		{
			// A new room: start counting afresh.
			on = runner;
			Zero();
			nextVoiceSay = -1f;
			since = now;
			nextSay = now + 60f;
			nextSample = now + 40f;
		}

		Voice(now);

		if (saidNone)
		{
			return;
		}
		if (!runner.TryGetFusionStatistics(out FusionStatisticsManager stats) || stats == null)
		{
			return;
		}

		if (RoomCounters(stats, out double inBytes, out double outBytes, out double inPackets, out double outPackets, out double inUpdates))
		{
			anyCounted = true;
			bytesIn += inBytes;
			bytesOut += outBytes;
			packetsIn += inPackets;
			packetsOut += outPackets;
			updatesIn += inUpdates;
		}

		Sample(runner, stats, now);

		if (now < nextSay)
		{
			return;
		}
		float seconds = now - since;
		if (seconds < 1f)
		{
			seconds = 1f;
		}
		if (!anyCounted)
		{
			saidNone = true;
			Debug.Log("[GillaNetStats] this build's Fusion keeps no counters (its Release library): nothing to say of what the room sends");
			return;
		}

		InRate = (float)(bytesIn / seconds);
		OutRate = (float)(bytesOut / seconds);

		int players = 0;
		foreach (PlayerRef player in runner.ActivePlayers)
		{
			players++;
		}

		string first = string.Format("[GillaNetStats] a room of {0}, {1:0} s: in {2:0.0} kB/s in {3:0} packets and {4:0} updates a second, ",
			new object[5]
			{
				players,
				seconds,
				InRate / 1000f,
				packetsIn / seconds,
				updatesIn / seconds
			});
		string second = string.Format("out {0:0.00} kB/s in {1:0} packets a second", OutRate / 1000f, packetsOut / seconds);
		LastSaid = first + second;
		Debug.Log(LastSaid);

		since = now;
		nextSay = now + 60f;
		bytesIn = 0.0;
		bytesOut = 0.0;
		packetsIn = 0.0;
		packetsOut = 0.0;
		updatesIn = 0.0;
	}

	private static void ZeroVoice()
	{
		voicesIn = 0.0;
		voicesOf = 0.0;
		voiceSeconds = 0.0;
		micOut = 0.0;
		for (int i = 0; i < micAt.Length; i++)
		{
			micAt[i] = 0.0;
		}
	}

	private static void Voice(float now)
	{
		if (nextVoiceSay < 0f || now - nextVoiceSay > 120f)
		{
			ZeroVoice();
			nextVoice = now;
			nextVoiceSay = now + 60f;
		}
		if (nextVoice > now)
		{
			return;
		}
		nextVoice = now + 0.25f;

		// Four looks a second, each worth a quarter second.
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		Recorder recorder = boot != null ? boot.voice : null;
		if (recorder != null)
		{
			voiceSeconds += 0.25;
			if (recorder.IsCurrentlyTransmitting)
			{
				micOut += 0.25;
				AudioUtil.ILevelMeter meter = recorder.LevelMeter;
				float peak = meter != null ? meter.CurrentPeakAmp : 0f;
				int step = 0;
				while (step < MicSteps.Length && !(peak < MicSteps[step]))
				{
					step++;
				}
				micAt[step] += 0.25;
			}

			foreach (NetworkApe ape in NetworkApe.All)
			{
				if (ape == null || ape.IsLocal)
				{
					continue;
				}
				voicesOf += 0.25;
				AudioSource source = ape.VoiceOut;
				if (source != null && source.TryGetComponent(out Speaker speaker) && speaker != null && speaker.IsPlaying)
				{
					voicesIn += 0.25;
				}
			}
		}

		if (nextVoiceSay > now)
		{
			return;
		}
		nextVoiceSay = now + 60f;
		if (voiceSeconds <= 0.0)
		{
			ZeroVoice();
			return;
		}

		double outFor = Math.Max(micOut, 1e-9);
		string first = string.Format("[GillaNetStats] voice, {0:0} s: your mic went out {1:0}% of the time (its loudest then under {2}: {3:0}%, ",
			new object[4]
			{
				voiceSeconds,
				micOut / voiceSeconds * 100.0,
				MicSteps[0],
				micAt[0] / outFor * 100.0
			});
		string second = string.Format("to {0}: {1:0}%, to {2}: {3:0}%, to {4}: {5:0}%, over: {6:0}%); ",
			new object[7]
			{
				MicSteps[1],
				micAt[1] / outFor * 100.0,
				MicSteps[2],
				micAt[2] / outFor * 100.0,
				MicSteps[3],
				micAt[3] / outFor * 100.0,
				micAt[4] / outFor * 100.0
			});
		string third = string.Format("{0:0.0} of {1:0.0} others' voices coming in", voicesIn / voiceSeconds, voicesOf / voiceSeconds);
		LastVoice = first + second + third;
		Debug.Log(LastVoice);
		ZeroVoice();
	}

	private static void Sample(NetworkRunner runner, FusionStatisticsManager stats, float now)
	{
		if (sampleUntil < 0f)
		{
			// Not sampling: every five minutes, note what kind each object we receive is, then
			// count the state that comes in for them over the next four seconds.
			if (nextSample > now)
			{
				return;
			}
			nextSample = now + 300f;
			sampleUntil = now + 4f;
			sampled.Clear();
			for (int i = 0; i < 4; i++)
			{
				kindIn[i] = 0.0;
				kindCount[i] = 0;
			}
			objects.Clear();
			runner.GetAllNetworkObjects(objects);
			foreach (NetworkObject obj in objects)
			{
				if (obj == null)
				{
					continue;
				}
				// RECOVERY: unsure — the build inlines two Fusion helpers here; read as "the object is
				// live in its runner" and "we don't hold its state ourselves" (only incoming state counts).
				if (!obj.Runner || !obj.Runner.Exists(obj) || obj.HasStateAuthority)
				{
					continue;
				}
				Kind kind;
				if (obj.TryGetComponent(out NetworkApe _))
				{
					kind = Kind.Players;
				}
				else if (obj.TryGetComponent(out GillaItemNet _))
				{
					kind = Kind.Things;
				}
				else
				{
					kind = obj.TryGetComponent(out MonsterNet _) ? Kind.Monsters : Kind.Rest;
				}
				sampled[obj.Id] = kind;
				kindCount[(int)kind]++;
				WatchObject(stats, obj.Id);
			}
			objects.Clear();
			return;
		}

		foreach (KeyValuePair<NetworkId, Kind> pair in sampled)
		{
			if (ObjectIn(stats, pair.Key, out double value))
			{
				kindIn[(int)pair.Value] += value;
			}
		}

		if (sampleUntil > now)
		{
			return;
		}
		// The build walks sampled.Keys here and does nothing with them; left out.
		sampleUntil = -1f;
		double total = 0.0;
		for (int i = 0; i < 4; i++)
		{
			total += kindIn[i];
		}
		if (total > 0.0)
		{
			string first = string.Format("[GillaNetStats] of the state that came in over {0:0} s ({1:0.0} kB/s of it, four bytes a number): ", 4f, total * 0.25 / 1000.0);
			string second = string.Format("{0} players {1:0}%, {2} things {3:0}%, ",
				new object[4]
				{
					kindCount[0],
					kindIn[0] / total * 100.0,
					kindCount[1],
					kindIn[1] / total * 100.0
				});
			string third = string.Format("{0} monsters {1:0}%, {2} others {3:0}%",
				new object[4]
				{
					kindCount[2],
					kindIn[2] / total * 100.0,
					kindCount[3],
					kindIn[3] / total * 100.0
				});
			LastShares = first + second + third;
			Debug.Log(LastShares);
		}
		sampled.Clear();
		UnwatchObjects(stats);
	}

	// --- Stand-ins: this project's Fusion has a different statistics API from the build's. ---
	// The build reads its Fusion's per-tick dictionaries (FusionStatisticsManager's previous simulation
	// snapshot .Stats keyed by FusionStatType, and its previous object snapshot keyed by NetworkId); the
	// project's Fusion gives the same numbers as properties of CompleteSnapshot, and per-object numbers
	// only for objects that are being monitored.

	// The room's in/out bandwidth, packets and incoming object updates of the last snapshot.
	// RECOVERY: unsure — the build also treats an empty dictionary (Release Fusion) as "no counters";
	// here a missing snapshot is.
	private static bool RoomCounters(FusionStatisticsManager stats, out double inBytes, out double outBytes, out double inPackets, out double outPackets, out double inUpdates)
	{
		FusionStatisticsSnapshot snapshot = stats.CompleteSnapshot;
		if (snapshot == null)
		{
			inBytes = outBytes = inPackets = outPackets = inUpdates = 0.0;
			return false;
		}
		inBytes = snapshot.InBandwidth;
		outBytes = snapshot.OutBandwidth;
		inPackets = snapshot.InPackets;
		outPackets = snapshot.OutPackets;
		inUpdates = snapshot.InObjectUpdates;
		return true;
	}

	// Starts monitoring one sampled object, so its incoming bandwidth can be read while sampling.
	private static void WatchObject(FusionStatisticsManager stats, NetworkId id)
	{
		NetworkObjectStatisticsManager manager = stats.ObjectStatisticsManager;
		if (manager != null)
		{
			manager.MonitorNetworkObjectStatistics(id, true);
		}
	}

	// The incoming bandwidth of one monitored object's last snapshot.
	private static bool ObjectIn(FusionStatisticsManager stats, NetworkId id, out double value)
	{
		value = 0.0;
		NetworkObjectStatisticsManager manager = stats.ObjectStatisticsManager;
		if (manager == null || !manager.GetNetworkObjectStatistics(id, out NetworkObjectStatisticsSnapshot snapshot) || snapshot == null)
		{
			return false;
		}
		value = snapshot.InBandwidth;
		return true;
	}

	// Stops monitoring when the sample is over.
	private static void UnwatchObjects(FusionStatisticsManager stats)
	{
		NetworkObjectStatisticsManager manager = stats.ObjectStatisticsManager;
		if (manager != null)
		{
			manager.ClearMonitoredNetworkObjects();
		}
	}
}
