// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The shipped game signed in through its own sign-in servers (an Azure function first, then a list of
// fallback workers), which handed back a PlayFab session. These are the pure pieces of that: the
// order the servers are tried in, whether a failure means "try the next one", the challenge text for
// a proof, and putting a session the server handed back into PlayFab's context.
//
// Restored project ("like the original project, no auth"): there is no sign-in server and no Meta
// proof. GillaCloud logs in to PlayFab directly with LoginWithCustomID (device or Meta-ID style custom
// ID), so none of this is on the sign-in path. With no server addresses Order gives an empty list,
// which is what keeps any server/Meta route inert.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using PlayFab;

public static class GillaSignInWay
{
    // The servers to try, in order: the main one (azure) first, then the fallbacks starting with the
    // one that worked last time. Blank addresses are left out, so no addresses = no ways.
    public static List<string> Order(string azure, List<string> worker, int lastWorker)
    {
        List<string> ways = new List<string>();
        if (!string.IsNullOrEmpty(azure)) ways.Add(azure);
        if (worker != null && worker.Count > 0)
        {
            int n = worker.Count;
            int first = lastWorker >= 0 && lastWorker < n ? lastWorker : 0;
            for (int k = 0; k < n; k++)
            {
                string w = worker[(first + k) % n];
                if (!string.IsNullOrEmpty(w) && !ways.Contains(w)) ways.Add(w);
            }
        }
        return ways;
    }

    // After a way failed, whether another way could do better. A server that answered and turned you
    // down (refused) meant it: asking the next one would only get the same answer.
    public static bool TryNext(bool isAzure, bool reached, long status, bool replied, string refused)
    {
        if (!string.IsNullOrEmpty(refused)) return false;
        if (!reached) return true;
        if (status <= 0 || status >= 500 || status == 408 || status == 429) return true;
        if (isAzure && status == 404) return true;   // the function isn't there (moved or not deployed)
        return !replied;
    }

    // The text a proof is made for: who is asking and the server's one-time value, hashed so it has
    // a fixed length and no separators to confuse. Base64url, no padding.
    public static string Challenge(string metaId, string proof)
    {
        string said = (metaId ?? "") + ":" + (proof ?? "");
        byte[] hash;
        using (SHA256 sha = SHA256.Create())
        {
            hash = sha.ComputeHash(Encoding.UTF8.GetBytes(said));
        }
        return Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    // Puts a session a sign-in server handed back into PlayFab's context, as a PlayFab login would.
    // False (and nothing changed) when the session is incomplete.
    public static bool Apply(PlayFabAuthenticationContext player, string ticket, string playFabId, string entityToken, string entityId, string entityType)
    {
        if (player == null) return false;
        if (string.IsNullOrEmpty(ticket) || string.IsNullOrEmpty(playFabId)) return false;
        player.ClientSessionTicket = ticket;
        player.PlayFabId = playFabId;
        if (!string.IsNullOrEmpty(entityToken) && !string.IsNullOrEmpty(entityId))
        {
            player.EntityToken = entityToken;
            player.EntityId = entityId;
            player.EntityType = string.IsNullOrEmpty(entityType) ? "title_player_account" : entityType;
        }
        return true;
    }
}
