// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Logging that costs less on the headset: in a build, ordinary logs and warnings carry no stack trace
// (working one out for every line is slow on Quest; errors and exceptions keep theirs), and Photon
// Voice's chatter about single packets (lost, late, out of order, buffer under/overruns) is dropped
// before it's written: it comes many times a second on a poor connection and says nothing useful.
// Errors and exceptions always get through.
using System;
using UnityEngine;

internal static class GillaCheapLogs
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NoStackTraces()
    {
        if (Application.isEditor) return;
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void QuietVoice()
    {
        ILogHandler handler = Debug.unityLogger.logHandler;
        if (handler == null || handler is VoiceFilter) return;
        Debug.unityLogger.logHandler = new VoiceFilter(handler);
    }

    // A Photon Voice line about one packet or frame.
    internal static bool IsVoicePacketNoise(string format)
    {
        if (string.IsNullOrEmpty(format)) return false;
        bool voice = format.IndexOf("[PV]", StringComparison.Ordinal) >= 0
            || format.IndexOf("PhotonVoice", StringComparison.Ordinal) >= 0
            || format.IndexOf("Voice #", StringComparison.Ordinal) >= 0
            || format.IndexOf("voice #", StringComparison.Ordinal) >= 0;
        if (!voice) return false;
        return format.IndexOf(" ev#", StringComparison.Ordinal) >= 0
            || format.IndexOf(" fr#", StringComparison.Ordinal) >= 0
            || format.IndexOf("overrun", StringComparison.Ordinal) >= 0
            || format.IndexOf("underrun", StringComparison.Ordinal) >= 0
            || format.IndexOf(" late", StringComparison.Ordinal) >= 0
            || format.IndexOf("discontinuity", StringComparison.Ordinal) >= 0
            || format.IndexOf("Frame event", StringComparison.Ordinal) >= 0
            || format.IndexOf("lost", StringComparison.OrdinalIgnoreCase) >= 0
            || format.IndexOf("packet", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private sealed class VoiceFilter : ILogHandler
    {
        private readonly ILogHandler inner;

        public VoiceFilter(ILogHandler inner)
        {
            this.inner = inner;
        }

        public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
        {
            if (logType == LogType.Log || logType == LogType.Warning)
            {
                string text = format;
                if (format == "{0}" && args != null && args.Length == 1 && args[0] != null) text = args[0].ToString();
                if (IsVoicePacketNoise(text)) return;
            }
            inner.LogFormat(logType, context, format, args);
        }

        public void LogException(Exception exception, UnityEngine.Object context)
        {
            inner.LogException(exception, context);
        }
    }
}
