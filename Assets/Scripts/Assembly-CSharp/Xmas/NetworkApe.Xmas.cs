// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: what an ape holds of the winter things, for the others to see, and its snowball throws.
// - SnowHeld: GillaSnowballs.NetState (left ball size in bits 0-3, right in bits 4-7, 0 = none).
// - CocoaHeld: GillaCocoa.NetState (bit 0 a mug in the left hand, bit 1 in the right).
// - RPC_Snowball: a throw, flown by everyone's own copy (it never hurts: snow only nudges).
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    [Networked] private byte SnowHeld { get; set; }
    [Networked] private byte CocoaHeld { get; set; }

    private float snowballAt;
    private int snowballsInSecond;

    // Yours, for the others (CopyLocalRig).
    private void CopyXmasState()
    {
        byte snow = GillaSnowballs.NetState;
        if (SnowHeld != snow) SnowHeld = snow;
        byte cocoa = GillaCocoa.NetState;
        if (CocoaHeld != cocoa) CocoaHeld = cocoa;
    }

    // Theirs, here (Render).
    private void ShowXmasState()
    {
        GillaSnowballs.Show(this, SnowHeld, leftHand, rightHand);
        GillaCocoa.Show(this, CocoaHeld, leftHand, rightHand);
    }

    private void XmasGone()
    {
        GillaSnowballs.Gone(this);
        GillaCocoa.Gone(this);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
    public void RPC_Snowball(Vector3 from, Vector3 velocity, byte size, RpcInfo info = default)
    {
        if (!FromOwner(info, from, velocity)) return;
        if (size < 1 || size > 15) return;
        // thrown from (near) their own hands
        if (head != null && (from - head.position).sqrMagnitude > 2.5f * 2.5f) return;
        // a few a second at most: two hands, quick throws
        if (Time.time - snowballAt > 1f)
        {
            snowballAt = Time.time;
            snowballsInSecond = 0;
        }
        if (++snowballsInSecond > 6) return;
        GillaSnowballs.ShowThrow(this, from, velocity, size);
    }
}
