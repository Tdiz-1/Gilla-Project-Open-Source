// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build. The runner's scene manager. Gilla never changes scenes over
// the network: the lobby (Main) is loaded on its own before any room is joined. So asking this runner to
// load or unload a scene is ignored (answered as done, nothing loads), and a room's scene list is not
// followed. Everything else is Fusion's default.
using Fusion;
using UnityEngine;

public class GillaNetworkScenes : NetworkSceneManagerDefault, INetworkSceneManager
{
    public static int Refused { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Refused = 0;
    }

    public override NetworkSceneAsyncOp LoadScene(SceneRef sceneRef, NetworkLoadSceneParameters parameters)
    {
        Ignored("FUSION LoadScene(" + sceneRef.ToString() + ")");
        return NetworkSceneAsyncOp.FromCompleted(sceneRef);
    }

    public override NetworkSceneAsyncOp UnloadScene(SceneRef sceneRef)
    {
        Ignored("FUSION UnloadScene(" + sceneRef.ToString() + ")");
        return NetworkSceneAsyncOp.FromCompleted(sceneRef);
    }

    // Always true: handled here, so Fusion never loads what the room's scene list says.
    // The build overrides it; this project's Fusion doesn't make it virtual, so the interface is
    // implemented again here to the same effect.
    public new bool OnSceneInfoChanged(NetworkSceneInfo sceneInfo, NetworkSceneInfoChangeSource changeSource)
    {
        int count = sceneInfo.SceneCount;
        if (changeSource == NetworkSceneInfoChangeSource.None || count < 1) return true;
        bool onJoining = changeSource == NetworkSceneInfoChangeSource.Initial;
        Ignored("FUSION: THE ROOM'S SCENES SET TO " + count.ToString() + (onJoining ? " (FOUND ON JOINING)" : ""));
        return true;
    }

    private static void Ignored(string what)
    {
        Refused++;
        int n = Refused;
        if (n < 6 || n % 100 == 0)
        {
            Debug.LogWarning("[GillaNetworkScenes] ignored " + what);
        }
    }
}
