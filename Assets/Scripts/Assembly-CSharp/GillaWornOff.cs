// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's GillaWornOff: something a body wore (a hat, glasses) knocked off it
// (GillaCorpse.KnockOff: a crush, a saw, a blow). It falls and lies about as a thing of its own (its
// skinned parts baked where they were: baked), never bumping the body it came off, and goes with that
// body, or once it's fallen out of the world (well below where it came off: bornY).
using System.Collections.Generic;
using UnityEngine;

public class GillaWornOff : MonoBehaviour
{
    private const float FallsOut = 40f;
    [System.NonSerialized] public GillaCorpse body;
    [System.NonSerialized] public List<Mesh> baked = new List<Mesh>();
    [System.NonSerialized] public float bornY;
    private bool hadBody;

    private void Start()
    {
        bornY = transform.position.y;
        hadBody = body != null;
        if (body == null)
        {
            return;
        }
        Collider[] mine = GetComponentsInChildren<Collider>(true);
        Collider[] its = body.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < mine.Length; i++)
        {
            for (int k = 0; k < its.Length; k++)
            {
                if (mine[i] != null && its[k] != null)
                {
                    Physics.IgnoreCollision(mine[i], its[k]);
                }
            }
            body.IgnoreYou(mine[i]);
        }
    }

    private void Update()
    {
        if ((hadBody && body == null) || transform.position.y < bornY - FallsOut)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < baked.Count; i++)
        {
            if (baked[i] != null)
            {
                Destroy(baked[i]);
            }
        }
        baked.Clear();
    }
}
