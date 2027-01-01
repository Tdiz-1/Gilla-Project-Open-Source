// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's GillaShard: one shard of a part blown to bits (GillaShatter). It owns its mesh;
// gone, it lets its set know (the set's materials go with the last of them).
using UnityEngine;

public class GillaShard : MonoBehaviour
{
    public Mesh mesh;
    public GillaShardSet set;
    // How it was thrown, and the frame it was made in.
    public Vector3 thrown;
    public int madeFrame;

    private void OnDestroy()
    {
        if (mesh != null)
        {
            Destroy(mesh);
        }
        GillaShatter.Forget(gameObject);
        if (set != null)
        {
            set.Gone();
        }
    }
}
