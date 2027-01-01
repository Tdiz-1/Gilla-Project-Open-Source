// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using System;
using UnityEngine;

namespace GorillaLocomotion
{
    // The spheres of what a hand holds (in the hand's space), cast with the hand as it moves.
    public class HeldShape
    {
        public readonly Vector3[] at;
        public readonly float[] radius;
        public readonly float reach;
        // Its spheres pass through Player.GoesInto (soft things), noting them (HeldInto).
        public bool goesIn;
        // It only stops the drawn hand (Player's stop), never moves you.
        public bool stopsOnly;
        // Set while it's held short of the hand (Player.Bears / Stopped).
        internal bool stopping;

        public HeldShape(Vector3[] at, float[] radius)
        {
            this.at = at;
            this.radius = radius;
            for (int i = 0; i < at.Length; i++)
            {
                reach = Math.Max(reach, at[i].magnitude + radius[i]);
            }
        }
    }
}
