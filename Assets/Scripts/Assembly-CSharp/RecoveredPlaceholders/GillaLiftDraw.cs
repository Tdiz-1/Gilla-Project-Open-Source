// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using UnityEngine;

// The deep lift is only drawn while it matters: while you're riding it, while the cave's held on, or while
// any of the cave is on here. Otherwise its renderers are forced off.
[DefaultExecutionOrder(210)]
public class GillaLiftDraw : MonoBehaviour
{
	private Renderer[] drawn;

	private bool shown = true;

	private void Awake()
	{
		drawn = GetComponentsInChildren<Renderer>(true);
	}

	private void OnDisable()
	{
		Show(true);
	}

	private void LateUpdate()
	{
		GillaCaveSwitch cave = GillaCaveSwitch.Instance;
		bool on = true;
		if (!GillaLiftCar.Carrying && !GillaCaveSwitch.Held)
		{
			// RECOVERY: unsure — with no cave switch at all the build's branch looks to keep it drawn.
			on = cave == null || !cave.AllOff;
		}
		if (on != shown) Show(on);
	}

	private void Show(bool on)
	{
		shown = on;
		if (drawn == null) return;
		for (int i = 0; i < drawn.Length; i++)
		{
			if (drawn[i] != null) drawn[i].forceRenderingOff = !on;
		}
	}
}
