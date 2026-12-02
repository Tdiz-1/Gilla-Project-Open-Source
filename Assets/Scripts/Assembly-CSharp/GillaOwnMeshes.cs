// The shipped build's GillaOwnMeshes: on an object that draws meshes made for it alone (a body's own copy
// of a dented or sawn skin, a sawn piece's baked halves), the meshes it owns; they go when it does.
using System.Collections.Generic;
using UnityEngine;

public class GillaOwnMeshes : MonoBehaviour
{
    [System.NonSerialized] public List<Mesh> meshes = new List<Mesh>();

    // go owns m from now on (it's destroyed with go).
    public static void Own(GameObject go, Mesh m)
    {
        if (go == null || m == null)
        {
            return;
        }
        GillaOwnMeshes own = go.GetComponent<GillaOwnMeshes>();
        if (own == null)
        {
            own = go.AddComponent<GillaOwnMeshes>();
        }
        if (!own.meshes.Contains(m))
        {
            own.meshes.Add(m);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < meshes.Count; i++)
        {
            if (meshes[i] != null)
            {
                Destroy(meshes[i]);
            }
        }
        meshes.Clear();
    }
}
