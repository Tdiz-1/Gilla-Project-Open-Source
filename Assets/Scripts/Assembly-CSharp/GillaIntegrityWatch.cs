// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// In the shipped game this hidden object kept looking (GillaIntegrity.LiveFinding: frida, a debugger, a
// tracer, root...; ForeignFinding: code mapped in from outside the game) on a thread while the game ran,
// and told GillaIntegrity to refuse rooms the moment it found something.
//
// Restored project (no integrity enforcement): Begin makes nothing, so nothing watches. The loop is kept
// as it was shaped (a thread looks, the main thread tells) but it would only ever find nothing, and Tell
// only writes a log line: nobody is refused, kicked or blocked.
using System.Threading;
using UnityEngine;

public class GillaIntegrityWatch : MonoBehaviour
{
    // Off in this build (see the top).
    private const bool WatchInThisBuild = false;
    private const float LookEvery = 5f;

    private static GillaIntegrityWatch instance;
    private volatile string found;
    private volatile bool stop;
    private bool told;
    private volatile string foreign;
    private bool foreignTold;
    private float nextLook;
    private Thread thread;

    public static void Begin()
    {
        if (!WatchInThisBuild) return;
#pragma warning disable 0162
        if (instance != null) return;
        GameObject go = new GameObject("GillaIntegrityWatch");
        go.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaIntegrityWatch>();
#pragma warning restore 0162
    }

    // The looking, off the main thread.
    private void Loop()
    {
        while (!stop)
        {
            if (found == null) found = GillaIntegrity.LiveFinding();
            if (foreign == null) foreign = GillaIntegrity.ForeignFinding();
            for (int i = 0; i < 50 && !stop; i++) Thread.Sleep(100);
        }
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextLook && thread == null)
        {
            nextLook = Time.unscaledTime + LookEvery;
            thread = new Thread(Loop) { IsBackground = true, Name = "GillaIntegrityWatch" };
            thread.Start();
        }
        if (found != null && !told)
        {
            told = true;
            Tell(found);
        }
        if (foreign != null && !foreignTold)
        {
            foreignTold = true;
            Tell(foreign);
        }
    }

    private static void Tell(string finding)
    {
        GillaIntegrity.RefuseLive('W', finding);
    }

    private void OnDestroy()
    {
        stop = true;
        thread = null;
        if (instance == this) instance = null;
    }
}
