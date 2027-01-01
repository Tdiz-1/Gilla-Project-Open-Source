// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3), the room mark part: a room's "held" property, which the
// master puts on its room while it's kept out of the public list for a party coming in (Mark / Marked).
// The project's own mark below (MarkLine, RoomVersion) is kept as it was; its bytes are renamed markBytes
// so the build's Mark method can have its name.
//
// The project's mark: the line drawn under the version on the loading screen and the computer, and part of every
// room's name. While the line is as it was made, the rooms' names are the same as ever.
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class NetworkBootstrap
{
    private static readonly byte[] markBytes = new byte[]
    {
        0xF7, 0x84, 0x86, 0x1A, 0xDE, 0x59, 0xE9, 0xF4, 0x42, 0xDF,
        0xF5, 0x1D, 0x83, 0xC0, 0xBC, 0x7C, 0x23, 0xE2, 0x50, 0xFA,
    };
    private const uint MarkSum = 0x9944E117u;
    private static string markLine;
    private static string roomVersion;
    private int markSent = -1;
    private string markRoom;
    private float markAt;

    public static string MarkLine
    {
        get
        {
            if (markLine == null)
            {
                char[] c = new char[markBytes.Length];
                int k = 0xA7;
                for (int i = 0; i < markBytes.Length; i++)
                {
                    c[i] = (char)(markBytes[i] ^ k);
                    k = (k * 29 + 11) & 0xFF;
                }
                markLine = new string(c);
            }
            return markLine;
        }
    }

    // The version as the rooms' names carry it.
    private static string RoomVersion
    {
        get
        {
            if (roomVersion == null)
            {
                uint h = 2166136261u;
                string s = MarkLine;
                for (int i = 0; i < s.Length; i++)
                {
                    h = unchecked((h ^ s[i]) * 16777619u);
                }
                roomVersion = h == MarkSum ? NetVersion.ToString() : NetVersion.ToString() + "m" + (h & 0xFFFFu).ToString("x");
            }
            return roomVersion;
        }
    }

    // The room's "held" mark is 1: its places are held for a party on its way in.
    public static bool Marked(SessionInfo s)
    {
        if (s == null || s.Properties == null) return false;
        SessionProperty value;
        return s.Properties.TryGetValue("held", out value) && value != null && value.IsInt && (int)value == 1;
    }

    // Puts value as the room's "held" mark (not again within a second). True when it's on the room.
    private bool Mark(string room, int value)
    {
        if (markSent == value && markRoom == room && Time.unscaledTime - markAt < 1f) return true;
        if (runner == null || !runner.IsRunning) return false;
        bool ok = GillaOnline.PutOnRoom(runner, "held", value);
        if (ok)
        {
            markSent = value;
            markRoom = room;
            markAt = Time.unscaledTime;
        }
        return ok;
    }
}
