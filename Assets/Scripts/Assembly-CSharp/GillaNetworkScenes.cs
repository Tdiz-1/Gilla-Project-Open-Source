// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The runner's scene manager. Gilla never changes scenes over the network: the lobby (Main) is
// loaded on its own by the loading screen before any room is joined. So a room whose scene list
// asks for scenes (another client's doing, or a mistake) is not followed, and asking this runner to
// load or unload a scene is refused, so nobody can pull a room out of the lobby. Everything else
// (scene objects, DontDestroyOnLoad, physics scenes) is Fusion's default.
using System;
using System.Diagnostics;
using Fusion;
using Debug = UnityEngine.Debug;

public class GillaNetworkScenes : NetworkSceneManagerDefault, INetworkSceneManager
{
    public static int Refused { get; private set; }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Refused = 0;
    }

    public override NetworkSceneAsyncOp LoadScene(SceneRef sceneRef, NetworkLoadSceneParameters parameters)
    {
        Refuse("loading scene " + sceneRef, "this runner", Caller());
        return NetworkSceneAsyncOp.FromError(sceneRef, new InvalidOperationException("Gilla doesn't load scenes over the network"));
    }

    public override NetworkSceneAsyncOp UnloadScene(SceneRef sceneRef)
    {
        Refuse("unloading scene " + sceneRef, "this runner", Caller());
        return NetworkSceneAsyncOp.FromError(sceneRef, new InvalidOperationException("Gilla doesn't unload scenes over the network"));
    }

    // True = handled here, so Fusion doesn't load what the room's scene list says. An empty list (all
    // Gilla rooms) is left to Fusion as before: there's nothing to load.
    public new bool OnSceneInfoChanged(NetworkSceneInfo sceneInfo, NetworkSceneInfoChangeSource changeSource)
    {
        if (sceneInfo.SceneCount == 0) return false;
        string by = changeSource == NetworkSceneInfoChangeSource.Remote ? "the room" : changeSource.ToString().ToLowerInvariant();
        Refuse("a room scene list of " + sceneInfo.SceneCount + " (v" + sceneInfo.Version + ")", by, "");
        return true;
    }

    private static void Refuse(string what, string by, string caller)
    {
        Refused++;
        GillaBotReport.Tell("network scene", what, "refused", caller, by);
        if (Refused <= 3 || Refused % 50 == 0)
        {
            Debug.LogWarning("[GillaNetworkScenes] not " + what + ", asked by " + by + (string.IsNullOrEmpty(caller) ? "" : " (" + caller + ")") + (Refused > 1 ? ", " + Refused + " so far" : ""));
        }
    }

    private static string Caller()
    {
        try
        {
            StackTrace trace = new StackTrace(2, false);
            for (int i = 0; i < trace.FrameCount; i++)
            {
                var m = trace.GetFrame(i).GetMethod();
                if (m == null || m.DeclaringType == null) continue;
                string type = m.DeclaringType.FullName ?? "";
                if (type.StartsWith("Fusion.NetworkSceneManager")) continue;
                return type + "." + m.Name;
            }
        }
        catch (Exception)
        {
        }
        return "";
    }
}
