// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Discord "Playing" status while this project is open in the editor: the title is your Discord application's name
// (make one called "Gilla V93" at discord.com/developers/applications), then the details line ("working on gilla v93
// project") and a timer from when the editor opened. It doesn't change for Play mode, and it has no party or join
// secrets, so Discord shows no "Ask to Join" button. The picture is an Art Asset uploaded to that application
// (Rich Presence > Art Assets) under the key set here ("gilla"): DiscordPresence/gilla_icon.png in the project
// folder is the Orange Gorilla texture squared to 1024 for that upload.
// Settings: Gilla > Discord Presence > Settings (Application ID, picture key, text; kept in EditorPrefs, per machine).
// It talks to the Discord desktop app over its local pipe (\\.\pipe\discord-ipc-N): nothing goes over the network
// from here, nothing is installed, and if Discord isn't running it just tries again every 15 s. Windows only.
#if UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class GillaDiscordPresence
{
    private const string Tag = "[GillaDiscord] ";
    private const string OnKey = "GillaDiscord.On";
    private const string AppIdKey = "GillaDiscord.AppId";
    private const string ImageKey = "GillaDiscord.Image";
    private const string DetailsKey = "GillaDiscord.Details";
    private const string HoverKey = "GillaDiscord.Hover";

    public static bool On { get { return EditorPrefs.GetBool(OnKey, true); } set { EditorPrefs.SetBool(OnKey, value); Restart(); } }
    public static string AppId { get { return EditorPrefs.GetString(AppIdKey, ""); } set { EditorPrefs.SetString(AppIdKey, (value ?? "").Trim()); } }
    public static string Image { get { return EditorPrefs.GetString(ImageKey, "gilla"); } set { EditorPrefs.SetString(ImageKey, (value ?? "").Trim()); } }
    public static string Details { get { return EditorPrefs.GetString(DetailsKey, "working on gilla v93 project"); } set { EditorPrefs.SetString(DetailsKey, value ?? ""); } }
    public static string Hover { get { return EditorPrefs.GetString(HoverKey, "Gilla V93"); } set { EditorPrefs.SetString(HoverKey, value ?? ""); } }

    public static string Status { get; private set; } = "off";

    private const int OpHandshake = 0, OpFrame = 1, OpClose = 2, OpPing = 3, OpPong = 4;

    private static SafeFileHandle pipe;
    private static bool ready;
    private static double nextTry;
    private static double nextPump;
    private static bool toldNoId;
    private static readonly long started = EditorStarted();

    static GillaDiscordPresence()
    {
        EditorApplication.update += Tick;
        AssemblyReloadEvents.beforeAssemblyReload += Close;
        EditorApplication.quitting += Close;
    }

    [MenuItem("Gilla/Discord Presence/Settings", false, 400)]
    private static void OpenSettings()
    {
        GillaDiscordPresenceWindow.Open();
    }

    [MenuItem("Gilla/Discord Presence/On", false, 401)]
    private static void Toggle()
    {
        On = !On;
    }

    [MenuItem("Gilla/Discord Presence/On", true)]
    private static bool ToggleCheck()
    {
        Menu.SetChecked("Gilla/Discord Presence/On", On);
        return true;
    }

    // Drops the connection and connects again at once (new settings, or switched on/off).
    public static void Restart()
    {
        Close();
        nextTry = 0;
        toldNoId = false;
    }

    // when the editor started (the timer counts from it, Play mode or not), Unix seconds
    private static long EditorStarted()
    {
        try
        {
            return new DateTimeOffset(Process.GetCurrentProcess().StartTime.ToUniversalTime()).ToUnixTimeSeconds();
        }
        catch
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }

    private static void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (!On)
        {
            if (pipe != null) Close();
            Status = "off";
            return;
        }
        if (string.IsNullOrEmpty(AppId))
        {
            Status = "no Application ID yet (Gilla > Discord Presence > Settings)";
            if (!toldNoId)
            {
                toldNoId = true;
                Debug.Log(Tag + "set your Discord Application ID in Gilla > Discord Presence > Settings to show \"Playing\" on Discord.");
            }
            return;
        }
        if (pipe == null)
        {
            if (now >= nextTry)
            {
                nextTry = now + 15.0;
                Connect();
            }
            return;
        }
        if (now >= nextPump)
        {
            nextPump = now + 0.5;
            Pump();
        }
    }

    private static void Connect()
    {
        for (int i = 0; i < 10; i++)
        {
            SafeFileHandle h = CreateFile(@"\\.\pipe\discord-ipc-" + i, GenericRead | GenericWrite, 0, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (h != null && !h.IsInvalid)
            {
                pipe = h;
                ready = false;
                Status = "connecting to Discord";
                if (!Send(OpHandshake, "{\"v\":1,\"client_id\":\"" + Escape(AppId) + "\"}"))
                {
                    Close();
                }
                return;
            }
            if (h != null) h.Dispose();
        }
        Status = "waiting for the Discord app (not running?)";
    }

    // reads whatever Discord sent (never blocks: only what's already there)
    private static void Pump()
    {
        for (int guard = 0; guard < 16 && pipe != null; guard++)
        {
            uint available;
            if (!PeekNamedPipe(pipe, IntPtr.Zero, 0, IntPtr.Zero, out available, IntPtr.Zero))
            {
                Close();   // Discord closed (quit, restarted): try again later
                Status = "Discord went away; trying again";
                return;
            }
            if (available < 8) return;
            byte[] head = ReadExactly(8);
            if (head == null) return;
            int op = BitConverter.ToInt32(head, 0);
            int length = BitConverter.ToInt32(head, 4);
            if (length < 0 || length > 1 << 20)
            {
                Close();
                return;
            }
            byte[] body = length > 0 ? ReadExactly(length) : new byte[0];
            if (body == null) return;
            string json = Encoding.UTF8.GetString(body);
            Handle(op, json);
        }
    }

    private static void Handle(int op, string json)
    {
        if (op == OpPing)
        {
            Send(OpPong, json);
            return;
        }
        if (op == OpClose)
        {
            string why = Field(json, "message");
            Debug.LogWarning(Tag + "Discord closed the connection: " + why + " (check the Application ID in Gilla > Discord Presence > Settings)");
            Status = "Discord said no: " + why;
            Close();
            nextTry = EditorApplication.timeSinceStartup + 120.0;   // a wrong ID won't fix itself: don't hammer
            return;
        }
        if (op != OpFrame) return;
        if (!ready && json.Contains("\"evt\":\"READY\""))
        {
            ready = true;
            SetActivity();
            return;
        }
        if (json.Contains("\"evt\":\"ERROR\""))
        {
            string why = Field(json, "message");
            Debug.LogWarning(Tag + "Discord: " + why);
            Status = "error: " + why;
            return;
        }
        if (json.Contains("\"cmd\":\"SET_ACTIVITY\""))
        {
            Status = "showing on Discord";
        }
    }

    private static void SetActivity()
    {
        var a = new StringBuilder();
        a.Append("{\"type\":0");
        if (!string.IsNullOrEmpty(Details)) a.Append(",\"details\":\"").Append(Escape(Details)).Append('"');
        a.Append(",\"timestamps\":{\"start\":").Append(started).Append('}');
        if (!string.IsNullOrEmpty(Image))
        {
            a.Append(",\"assets\":{\"large_image\":\"").Append(Escape(Image)).Append('"');
            if (!string.IsNullOrEmpty(Hover)) a.Append(",\"large_text\":\"").Append(Escape(Hover)).Append('"');
            a.Append('}');
        }
        a.Append(",\"instance\":false}");
        string payload = "{\"cmd\":\"SET_ACTIVITY\",\"args\":{\"pid\":" + Process.GetCurrentProcess().Id + ",\"activity\":" + a
            + "},\"nonce\":\"" + Guid.NewGuid().ToString("N") + "\"}";
        if (!Send(OpFrame, payload))
        {
            Close();
        }
    }

    private static void Close()
    {
        if (pipe != null)
        {
            try { pipe.Dispose(); } catch { }
        }
        pipe = null;
        ready = false;
    }

    private static bool Send(int op, string json)
    {
        if (pipe == null) return false;
        byte[] body = Encoding.UTF8.GetBytes(json);
        byte[] frame = new byte[8 + body.Length];
        BitConverter.GetBytes(op).CopyTo(frame, 0);
        BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
        body.CopyTo(frame, 8);
        uint written;
        return WriteFile(pipe, frame, (uint)frame.Length, out written, IntPtr.Zero) && written == frame.Length;
    }

    private static byte[] ReadExactly(int n)
    {
        byte[] buffer = new byte[n];
        int got = 0;
        while (got < n)
        {
            byte[] part = new byte[n - got];
            uint read;
            if (!ReadFile(pipe, part, (uint)part.Length, out read, IntPtr.Zero) || read == 0)
            {
                Close();
                return null;
            }
            Array.Copy(part, 0, buffer, got, (int)read);
            got += (int)read;
        }
        return buffer;
    }

    private static string Field(string json, string name)
    {
        Match m = Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        return m.Success ? Regex.Unescape(m.Groups[1].Value) : json;
    }

    private static string Escape(string s)
    {
        var b = new StringBuilder(s.Length + 8);
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': b.Append("\\\""); break;
                case '\\': b.Append("\\\\"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': b.Append("\\r"); break;
                case '\t': b.Append("\\t"); break;
                default:
                    if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                    else b.Append(c);
                    break;
            }
        }
        return b.ToString();
    }

    private const uint GenericRead = 0x80000000, GenericWrite = 0x40000000, OpenExisting = 3;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool PeekNamedPipe(SafeFileHandle pipe, IntPtr buffer, uint size, IntPtr read, out uint available, IntPtr left);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(SafeFileHandle file, byte[] buffer, uint toRead, out uint read, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(SafeFileHandle file, byte[] buffer, uint toWrite, out uint written, IntPtr overlapped);
}

public class GillaDiscordPresenceWindow : EditorWindow
{
    private string appId, image, details, hover;

    public static void Open()
    {
        var w = GetWindow<GillaDiscordPresenceWindow>(true, "Discord Presence");
        w.minSize = new Vector2(420, 230);
        w.Load();
        w.Show();
    }

    private void Load()
    {
        appId = GillaDiscordPresence.AppId;
        image = GillaDiscordPresence.Image;
        details = GillaDiscordPresence.Details;
        hover = GillaDiscordPresence.Hover;
    }

    private void OnGUI()
    {
        if (appId == null) Load();
        EditorGUILayout.HelpBox("The title Discord shows (\"Gilla V93\") is your Discord application's name. Make one at "
            + "discord.com/developers/applications, copy its Application ID here, and upload DiscordPresence/gilla_icon.png "
            + "(in the project folder) under Rich Presence > Art Assets with the key below.", MessageType.Info);
        bool on = EditorGUILayout.Toggle("Show on Discord", GillaDiscordPresence.On);
        if (on != GillaDiscordPresence.On) GillaDiscordPresence.On = on;
        appId = EditorGUILayout.TextField("Application ID", appId);
        image = EditorGUILayout.TextField("Picture key", image);
        details = EditorGUILayout.TextField("Details", details);
        hover = EditorGUILayout.TextField("Picture hover text", hover);
        EditorGUILayout.Space();
        if (GUILayout.Button("Save and reconnect"))
        {
            GillaDiscordPresence.AppId = appId;
            GillaDiscordPresence.Image = image;
            GillaDiscordPresence.Details = details;
            GillaDiscordPresence.Hover = hover;
            GillaDiscordPresence.Restart();
        }
        EditorGUILayout.LabelField("Status", GillaDiscordPresence.Status);
    }

    private void OnInspectorUpdate()
    {
        Repaint();
    }
}
#endif
