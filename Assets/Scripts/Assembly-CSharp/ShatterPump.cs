// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's ShatterPump: the one hidden object that runs GillaShatter each frame (the shatters
// that are cut made into shards). Made the first time something shatters; it lasts the session.
using UnityEngine;

public class ShatterPump : MonoBehaviour
{
    private static ShatterPump made;

    internal static void Ensure()
    {
        if (made != null)
        {
            return;
        }
        GameObject go = new GameObject("ShatterPump");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        made = go.AddComponent<ShatterPump>();
    }

    private void Update()
    {
        GillaShatter.Pump();
    }
}
