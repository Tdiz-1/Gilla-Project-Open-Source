// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Pass revocations: the auth server's heartbeat could say "hide this player's passes issued before T"
// (ShiftAuth.HeartbeatReply.hide -> Revoke), and asked about the players this one had met lately
// (Met -> TakeToAsk -> HeartbeatBody.newPeers). GillaPeerCheck then counted such a pass as Revoked.
//
// Restored project: there is no server, so nothing revokes anything and nobody is asked about; the
// book-keeping is real and harmless (GillaPeerCheck doesn't enforce passes in this build either).
using System;
using System.Collections.Generic;

public static class GillaPassRevocations
{
    // Don't ask about the same player more often than this, seconds.
    private const float AskAgainAfter = 300f;
    private const int MostToAsk = 32;

    private static readonly Dictionary<string, long> revoked = new Dictionary<string, long>();
    private static readonly Dictionary<string, float> asked = new Dictionary<string, float>();
    private static readonly List<string> toAsk = new List<string>();
    private static readonly object gate = new object();

    // Goes up whenever a revocation changes (so passes already checked get checked again).
    public static int Version { get; private set; }

    static GillaPassRevocations()
    {
        Version = 0;
    }

    // A PlayFab ID: 16 hex digits (e.g. EE9E15219A49B507).
    public static bool LooksLikeId(string playFabId)
    {
        if (string.IsNullOrEmpty(playFabId) || playFabId.Length < 8 || playFabId.Length > 20) return false;
        for (int i = 0; i < playFabId.Length; i++)
        {
            char c = playFabId[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
            if (!hex) return false;
        }
        return true;
    }

    // Passes of this player issued before "before" (seconds since 1970) no longer count.
    public static void Revoke(string playFabId, long before)
    {
        if (!LooksLikeId(playFabId) || before <= 0) return;
        string id = playFabId.ToUpperInvariant();
        lock (gate)
        {
            long had;
            if (revoked.TryGetValue(id, out had) && had >= before) return;
            revoked[id] = before;
            Version++;
        }
    }

    public static bool Revoked(string playFabId, uint issued)
    {
        if (!LooksLikeId(playFabId)) return false;
        lock (gate)
        {
            long before;
            return revoked.TryGetValue(playFabId.ToUpperInvariant(), out before) && issued < before;
        }
    }

    // This player was seen in a room (now: Time.realtimeSinceStartup): ask the server about them soon.
    public static void Met(string playFabId, float now)
    {
        if (!LooksLikeId(playFabId)) return;
        string id = playFabId.ToUpperInvariant();
        lock (gate)
        {
            float at;
            if (asked.TryGetValue(id, out at) && now - at < AskAgainAfter) return;
            asked[id] = now;
            if (!toAsk.Contains(id) && toAsk.Count < MostToAsk) toAsk.Add(id);
        }
    }

    // The players to ask about in the next heartbeat (taken: asked once).
    public static string[] TakeToAsk()
    {
        lock (gate)
        {
            string[] ids = toAsk.ToArray();
            toAsk.Clear();
            return ids;
        }
    }

    public static void Clear()
    {
        lock (gate)
        {
            revoked.Clear();
            asked.Clear();
            toAsk.Clear();
            Version++;
        }
    }
}
