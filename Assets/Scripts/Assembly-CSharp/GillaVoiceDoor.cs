// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, method bodies read from the ARM code).
// The door every incoming Photon Voice event goes through before Photon Voice gets it
// (GillaVoiceClient sets the funcs and feeds it):
//  - each sender has a token bucket: 100 events a second, 1500 saved up at most. A sender that
//    keeps going past it is shut out (voice_flood);
//  - a frame, a voice info or a voice remove that no honest headset sends (GillaVoiceRules)
//    shuts its sender out;
//  - a sender may describe two voices at most, each named for an ape (NamesAnApe);
//  - frames only pass for voices their sender described;
//  - someone shut out is dropped from then on, and their actor goes on Emptied so the client
//    removes their voices; Shutting reports it.
// Senders that aren't players (IsPlayer false) are strangers: at most 40 of them are kept, with
// 8 voices between them. GillaVoiceClient's IsPlayer is always true (OPEN SOURCE: no sign-in),
// so no one is a stranger.
using System;
using System.Collections.Generic;

public sealed class GillaVoiceDoor
{
	private sealed class Sender
	{
		public string user;

		public bool player;

		public bool shut;

		public float left;

		public float at;

		public int voices;

		public byte v0;

		public byte v1;

		public bool Has(byte id)
		{
			if (voices < 1)
				return false;
			if (v0 == id)
				return true;
			return voices != 1 && v1 == id;
		}

		public void Add(byte id)
		{
			if (voices == 0)
			{
				v0 = id;
				voices = 1;
			}
			else if (voices == 1 && v0 != id)
			{
				v1 = id;
				voices = 2;
			}
		}

		public void Forget(byte id)
		{
			if (voices >= 2 && v1 == id)
			{
				voices = 1;
			}
			else if (voices >= 1 && v0 == id)
			{
				v0 = v1;
				voices--;
			}
		}
	}

	private const float EventsASecond = 100f;
	private const float MostSaved = 1500f;
	private const int MostStrangers = 40;
	private const int MostStrangerVoices = 8;
	private const int MostVoices = 2;

	public Func<int, string> UserOf;

	public Func<string, bool> IsPlayer;

	public Func<object, bool> NamesAnApe;

	public Action<int, string, string, string> Shutting;

	private readonly Dictionary<int, Sender> senders;

	private readonly List<byte> ids;

	private readonly List<object> named;

	private readonly List<int> gone;

	private int lastKind;

	public readonly List<int> Emptied;

	public readonly List<KeyValuePair<int, byte>> Unmade;

	private int hostileSince;

	public int Dropped { get; private set; }

	public int Hostile { get; private set; }

	public int ShutOut { get; private set; }

	public int Known => senders.Count;

	public GillaVoiceDoor()
	{
		senders = new Dictionary<int, Sender>();
		ids = new List<byte>(4);
		named = new List<object>(4);
		gone = new List<int>(8);
		Emptied = new List<int>();
		Unmade = new List<KeyValuePair<int, byte>>();
	}

	public int TakeHostile()
	{
		int n = hostileSince;
		hostileSince = 0;
		return n;
	}

	public void Reset()
	{
		senders.Clear();
		Emptied.Clear();
		Unmade.Clear();
		hostileSince = 0;
	}

	public bool IsShut(int actor)
	{
		return senders.TryGetValue(actor, out Sender s) && s.shut;
	}

	public bool IsPlayerNow(int actor)
	{
		return senders.TryGetValue(actor, out Sender s) && s.player;
	}

	public int VoicesOf(int actor)
	{
		return senders.TryGetValue(actor, out Sender s) ? s.voices : 0;
	}

	// A voice frame (event 203). True: let Photon Voice have it.
	public bool Frame(int from, byte[] buf, int off, int len, float now)
	{
		if (!Takes(from, now, out Sender s))
			return false;
		string problem = GillaVoiceRules.FrameProblem(buf, off, len, out byte voiceId);
		if (problem != null)
		{
			Shut(from, s, "voice_bad_frame", "sent a voice frame that can't be an honest headset's (" + problem + ", " + len.ToString() + " bytes)");
			return Drop(true);
		}
		if (s.player && s.Has(voiceId))
			return true;
		return Drop(false);
	}

	// A voice info / voice remove event (202). True: let Photon Voice have it (then call Handed).
	public bool Event(int from, object content, float now)
	{
		lastKind = 0;
		if (!Takes(from, now, out Sender s))
			return false;
		string problem = GillaVoiceRules.EventProblem(content, ids, named, out int kind);
		if (problem == null && kind == 1)
		{
			int fresh = 0;
			for (int i = 0; i < ids.Count && problem == null; i++)
			{
				if (NamesAnApe != null && !NamesAnApe(named[i]))
					problem = "no ape named";
				else if (!s.Has(ids[i]))
					fresh++;
			}
			if (problem == null)
			{
				// RECOVERY: the decompiler lost the string slot here; read as "too many voices".
				if (s.voices + fresh > MostVoices)
					problem = "too many voices";
				else if (fresh >= 1 && !s.player && StrangerVoices() + fresh > MostStrangerVoices)
					return Drop(false);
			}
		}
		if (problem != null)
		{
			Shut(from, s, "voice_bad_description", "sent a voice event that can't be an honest headset's (" + problem + ")");
			return Drop(true);
		}
		lastKind = kind;
		return true;
	}

	// Photon Voice took the event Event let through: a voice remove forgets those voices.
	public void Handed(int from)
	{
		if (lastKind == 2 && senders.TryGetValue(from, out Sender s))
		{
			for (int i = 0; i < ids.Count; i++)
				s.Forget(ids[i]);
		}
		lastKind = 0;
	}

	// Photon Voice threw on an event this sender sent.
	public void Unreadable(int from, string how)
	{
		if (senders.TryGetValue(from, out Sender s))
			Shut(from, s, "voice_unreadable", "sent a voice event Photon Voice couldn't take (" + how + ")");
		lastKind = 0;
		Drop(true);
	}

	// Photon Voice made a remote voice. False: it mustn't play (the actor's voice goes on Unmade).
	public bool Describe(int actor, byte voiceId, int codec, int rate, int channels, int frameUs, object userData, float now)
	{
		Sender s = Find(actor, now, true);
		string problem;
		if (s == null)
			problem = "too many strangers";
		else if (s.shut)
			problem = "shut out";
		else
			problem = GillaVoiceRules.InfoProblem(codec, rate, channels, frameUs);
		if (problem == null && NamesAnApe != null && !NamesAnApe(userData))
			problem = "no ape named";
		if (problem == null)
		{
			if (s.Has(voiceId))
				return true;
			if (s.voices < MostVoices)
			{
				s.Add(voiceId);
				return true;
			}
			problem = "too many voices";
		}
		Unmade.Add(new KeyValuePair<int, byte>(actor, voiceId));
		if (s != null)
			Shut(actor, s, "voice_bad_description", "described a voice that can't be (" + problem + ": rate " + rate.ToString() + ", channels " + channels.ToString() + ", frame " + frameUs.ToString() + " us, codec " + codec.ToString() + ")");
		return false;
	}

	// The actor left the room (event 254).
	public void Left(int actor)
	{
		senders.Remove(actor);
	}

	// The client removed all the actor's voices.
	public void Emptying(int actor)
	{
		if (senders.TryGetValue(actor, out Sender s))
			s.voices = 0;
	}

	// Every so often: forget senders no longer in the room (their voices go on Emptied), look
	// again at who everyone is, and count voices from the voices Photon Voice really has.
	public void Sweep(Func<int, bool> inRoom, List<KeyValuePair<int, byte>> voices)
	{
		gone.Clear();
		foreach (KeyValuePair<int, Sender> kv in senders)
		{
			if (!inRoom(kv.Key))
			{
				gone.Add(kv.Key);
				continue;
			}
			Sender s = kv.Value;
			if (string.IsNullOrEmpty(s.user) && UserOf != null)
				s.user = UserOf(kv.Key);
			s.player = IsPlayer != null && IsPlayer(s.user);
			s.voices = 0;
		}
		foreach (int actor in gone)
		{
			senders.Remove(actor);
			if (!Emptied.Contains(actor))
				Emptied.Add(actor);
		}
		foreach (KeyValuePair<int, byte> v in voices)
		{
			if (senders.TryGetValue(v.Key, out Sender s))
				s.Add(v.Value);
			else if (!inRoom(v.Key) && !Emptied.Contains(v.Key))
				Emptied.Add(v.Key);
		}
	}

	private Sender Find(int actor, float now, bool make)
	{
		if (senders.TryGetValue(actor, out Sender s) || !make)
			return s;
		string user = UserOf != null ? UserOf(actor) : null;
		bool player = IsPlayer != null && IsPlayer(user);
		// The stranger cap only bites senders IsPlayer says aren't players; GillaVoiceClient's
		// IsPlayer is always true.
		if (!player && Strangers() >= MostStrangers)
			return null;
		s = new Sender
		{
			user = user,
			player = player,
			left = MostSaved,
			at = now
		};
		senders[actor] = s;
		return s;
	}

	private int Strangers()
	{
		int n = 0;
		foreach (KeyValuePair<int, Sender> kv in senders)
		{
			if (!kv.Value.player)
				n++;
		}
		return n;
	}

	private int StrangerVoices()
	{
		int n = 0;
		foreach (KeyValuePair<int, Sender> kv in senders)
		{
			if (!kv.Value.player && !kv.Value.shut)
				n += kv.Value.voices;
		}
		return n;
	}

	private bool Drop(bool hostile)
	{
		Dropped++;
		if (hostile)
		{
			Hostile++;
			hostileSince++;
		}
		return false;
	}

	private bool Takes(int from, float now, out Sender s)
	{
		s = Find(from, now, true);
		if (s == null)
			return Drop(false);
		if (s.shut)
			return Drop(true);
		if (GillaVoiceRules.Spend(ref s.left, ref s.at, now, EventsASecond, MostSaved))
			return true;
		Shut(from, s, "voice_flood", "sent voice events faster than " + EventsASecond.ToString("0") + " a second for a long while");
		return Drop(true);
	}

	private void Shut(int actor, Sender s, string reason, string what)
	{
		if (s.shut)
			return;
		s.shut = true;
		ShutOut++;
		Emptied.Add(actor);
		if (Shutting != null)
			Shutting(actor, s.user ?? (UserOf != null ? UserOf(actor) : null) ?? "", reason, what);
	}
}
