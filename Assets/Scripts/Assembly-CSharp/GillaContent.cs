// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (ISIL), not the original source.
//
// Loads the game's content by name from Resources (Assets/Resources), the same names the rest of the game uses.
// OPEN SOURCE: the shipped game packed the map and content into two ChaCha20-encrypted AssetBundles inside the
// APK, keyed by its sign-in server. That was only there to protect the content, so it's gone: everything is
// built in and loads plainly, with no keys (GillaChaCha, GillaContentKeyCache and GillaContentDebug are removed).
// The build's obfuscated names (ScaleFogGroup = load by name, SmoothGrain = in the background, PullLamp = a
// folder) are kept because many files call them.
using UnityEngine;

public static class GillaContent
{
    // A thing by name, from Resources.
    public static T ScaleFogGroup<T>(string dot) where T : UnityEngine.Object
    {
        return Resources.Load<T>(dot);
    }

    // The same in the background.
    public static Loading SmoothGrain<T>(string span) where T : UnityEngine.Object
    {
        return new Loading(Resources.LoadAsync<T>(span));
    }

    // Everything of a type in a Resources folder ("" for all).
    public static T[] PullLamp<T>(string page) where T : UnityEngine.Object
    {
        return Resources.LoadAll<T>(page ?? "");
    }

    // The readable name for ScaleFogGroup.
    public static T Load<T>(string name) where T : UnityEngine.Object
    {
        return ScaleFogGroup<T>(name);
    }

    // A background load (yield on it; asset when done).
    public sealed class Loading : CustomYieldInstruction
    {
        private readonly AsyncOperation op;

        internal Loading(AsyncOperation op)
        {
            this.op = op;
        }

        public override bool keepWaiting { get { return op != null && !op.isDone; } }
        public bool isDone { get { return op == null || op.isDone; } }

        public UnityEngine.Object asset
        {
            get
            {
                ResourceRequest r = op as ResourceRequest;
                if (r != null) return r.asset;
                return null;
            }
        }
    }
}
