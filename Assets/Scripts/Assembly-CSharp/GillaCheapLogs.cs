// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// Logging that costs less on the headset: ordinary logs and warnings carry no stack trace (working one
// out for every line is slow on Quest; errors and exceptions keep theirs), and Photon Voice's
// "[PV] Frame event for ..." warnings (one per late or lost frame on a poor connection) are dropped
// before they're written. Everything else gets through.
using System;
using UnityEngine;

internal static class GillaCheapLogs
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NoStackTraces()
    {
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

    // Photon Voice's per-frame warning.
    internal static bool IsVoicePacketNoise(string format)
    {
        return format != null && format.IndexOf("[PV] Frame event for ", StringComparison.Ordinal) >= 0;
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
            if (logType == LogType.Warning && IsVoicePacketNoise(format)) return;
            inner.LogFormat(logType, context, format, args);
        }

        public void LogException(Exception exception, UnityEngine.Object context)
        {
            inner.LogException(exception, context);
        }
    }
}
