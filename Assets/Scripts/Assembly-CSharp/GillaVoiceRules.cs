// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, method bodies read from the ARM code).
// The plain checks GillaVoiceDoor runs on what another headset sends over Photon Voice:
//  - InfoProblem: a voice description must be Opus (codec 11) at a rate, channel count and frame
//    length an honest recorder makes;
//  - FrameProblem: a voice frame's header must be one Photon Voice writes, no larger than an
//    Opus packet can be;
//  - EventProblem: a voice info / voice remove event must have Photon Voice's own shape;
//  - Spend: a token bucket (how many events a sender may still send);
//  - Mismatch / Same: compare a voice's user id with a player's (no id on either side never
//    counts as a mismatch, so a missing sign-in never mutes anyone).
// Each problem is a short word for the log; null means fine.
using System;
using System.Collections.Generic;

public static class GillaVoiceRules
{
	// Photon Voice's event parameter keys (VoiceInfo in a voice info event).
	private const byte VoiceIdKey = 1;
	private const byte RateKey = 2;
	private const byte ChannelsKey = 3;
	private const byte FrameKey = 4;
	private const byte BitrateKey = 5;
	private const byte UserDataKey = 10;
	private const byte CodecKey = 12;
	private const byte QueueKey = 13;

	private const int Opus = 11;
	private const int MostOpusBytes = 1275;

	public static string InfoProblem(int codec, int rate, int channels, int frameUs)
	{
		if (codec != Opus)
			return "codec";
		if (rate != 8000 && rate != 12000 && rate != 16000 && rate != 24000 && rate != 48000)
			return "rate";
		if (channels < 1 || channels > 2)
			return "channels";
		if (frameUs != 2500 && frameUs != 5000 && frameUs != 10000 && frameUs != 20000 && frameUs != 40000 && frameUs != 60000)
			return "frame length";
		return null;
	}

	public static string FrameProblem(byte[] buf, int off, int len, out byte voiceId)
	{
		voiceId = 0;
		if (buf == null)
			return "no bytes";
		if (off < 0 || len < 4 || buf.Length - len < off)
			return "length";
		int header = buf[off];
		if (header < 4 || header > 6 || len < header)
			return "header";
		voiceId = buf[off + 1];
		// RECOVERY: the build reads the flags and event number at buf[3] / buf[5], not off + 3 /
		// off + 5 (Photon Voice hands frames over at offset 0, so they are the same there).
		if ((buf[3] & ~8) != 0)
			return "flags";
		if (header >= 6 && buf[5] != 0)
			return "event number";
		return len - header > MostOpusBytes ? "size" : null;
	}

	public static string EventProblem(object content, List<byte> ids, List<object> named, out int kind)
	{
		kind = 0;
		ids.Clear();
		named.Clear();
		object[] arr = content as object[];
		if (arr == null || arr.Length <= 2)
			return "shape";
		if (!(arr[0] is byte zero) || zero != 0)
			return "a frame the old way";
		if (!(arr[1] is byte code))
			return "shape";
		if (code == 2)
		{
			// Voice remove: the ids going away.
			byte[] gone = arr[2] as byte[];
			if (gone == null || gone.Length < 1 || gone.Length > 8)
				return "shape";
			ids.AddRange(gone);
			kind = 2;
			return null;
		}
		if (code != 1)
			return "kind";
		// Voice info: one or two voices described.
		object[] infos = arr[2] as object[];
		if (infos == null || infos.Length < 1 || infos.Length > 2)
			return "count";
		for (int i = 0; i < infos.Length; i++)
		{
			Dictionary<byte, object> h = infos[i] as Dictionary<byte, object>;
			if (h == null)
				return "shape";
			if (!h.TryGetValue(VoiceIdKey, out object v) || !(v is byte id) || ids.Contains(id))
				return "voice";
			if (!Int(h, CodecKey, out int codec) || !Int(h, RateKey, out int rate) || !Int(h, ChannelsKey, out int channels)
				|| !Int(h, FrameKey, out int frameUs) || !Int(h, BitrateKey, out _))
				return "shape";
			string problem = InfoProblem(codec, rate, channels, frameUs);
			if (problem != null)
				return problem;
			for (byte k = 6; k <= 9; k++)
			{
				if (h.TryGetValue(k, out object extra) && !(extra is int))
					return "shape";
			}
			if (!h.TryGetValue(UserDataKey, out object user))
				return "no one named";
			if (h.TryGetValue(QueueKey, out object queue) && queue != null)
			{
				if (!(queue is int q) || (q != 0 && q != 256))
					return "queue";
			}
			ids.Add(id);
			named.Add(user);
		}
		kind = 1;
		return null;
	}

	private static bool Int(Dictionary<byte, object> h, byte key, out int value)
	{
		value = 0;
		if (!h.TryGetValue(key, out object o) || o == null)
			return false;
		if (o is int i)
		{
			value = i;
			return true;
		}
		// RECOVERY: the build calls a virtual on o.GetType() here; read as Type.IsEnum.
		Type t = o.GetType();
		if (!t.IsEnum || Enum.GetUnderlyingType(t) != typeof(int))
			return false;
		value = Convert.ToInt32(o);
		return true;
	}

	public static bool Spend(ref float left, ref float at, float now, float aSecond, float most)
	{
		float since = now - at;
		if (since > 0f)
			left = Math.Min(most, left + since * aSecond);
		at = now;
		if (left < 1f)
			return false;
		left -= 1f;
		return true;
	}

	public static bool Mismatch(string voiceUser, string user)
	{
		if (string.IsNullOrEmpty(voiceUser) || string.IsNullOrEmpty(user))
			return false;
		return !string.Equals(voiceUser, user, StringComparison.OrdinalIgnoreCase);
	}

	public static bool Same(string voiceUser, string user)
	{
		if (string.IsNullOrEmpty(voiceUser) || string.IsNullOrEmpty(user))
			return false;
		return string.Equals(voiceUser, user, StringComparison.OrdinalIgnoreCase);
	}
}
