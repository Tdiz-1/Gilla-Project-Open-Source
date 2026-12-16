// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// PC (desktop controls, no headset): the mouse wheel turns the shop's drum (ScrollDrum) while you're at the
// shop's screen (it's awake). Each notch is one step of the drum: down through a tab's rows of cosmetics and on
// into the next tab (the GILLA LAB tabs too), up back again, just as the drum does turned by hand.
// Not while a mouse side button is held (the wheel moves a hand then: GorillaSim).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class CosmeticTerminal
{
    private const float DeskScrollEvery = 0.06f;   // at most one step this often (s), however fast the wheel spins
    private float deskScrolledAt = -10f;

    private void DeskScroll()
    {
        if (!Application.isPlaying || !GorillaSim.DesktopOn)
        {
            return;
        }
        Mouse mouse = Mouse.current;
        if (mouse == null || mouse.forwardButton.isPressed || mouse.backButton.isPressed)
        {
            return;
        }
        float y = mouse.scroll.y.ReadValue();
        if (Mathf.Abs(y) < 0.01f || Time.unscaledTime - deskScrolledAt < DeskScrollEvery)
        {
            return;
        }
        List<(int, int)> places = WheelPlaces();
        if (places.Count == 0)
        {
            return;
        }
        int now = Mathf.Max(places.IndexOf((category, scroll)), 0);
        int to = Mathf.Clamp(now + (y > 0f ? -1 : 1), 0, places.Count - 1);
        deskScrolledAt = Time.unscaledTime;
        if (to == now)
        {
            return;
        }
        drumAt = now;
        Rolled(to);
        if (drum != null)
        {
            drum.max = Mathf.Max(places.Count - 1, 0);
            drum.Set(to);   // the drum turns with it (and doesn't roll it back)
            if (drum.tick != null)
            {
                Play(drum.tick, 0.5f);
            }
        }
        dirty = true;
    }
}
