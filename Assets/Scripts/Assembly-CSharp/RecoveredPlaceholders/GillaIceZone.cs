// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad export + Cpp2IL ISIL/ARM64), not the original source.
// The ice sheets of one mine zone (the GillaIce children of this object): hidden with forceRenderingOff while
// the base cave isn't there (`with` switched off, or every part of the cave switched off by GillaCaveSwitch)
// or while GillaMineZones isn't drawing this zone. It runs after GillaMineZones (200) so it sees this frame's zone.
using System;
using UnityEngine;

[DefaultExecutionOrder(210)]
public class GillaIceZone : MonoBehaviour
{
	public string zone = "";

	public bool inBaseCave = true;

	public GameObject with;

	private Renderer[] drawn = new Renderer[0];

	// The zone's place in GillaMineZones.zones: -2 not looked up yet, -1 not found.
	private int index = -2;

	private bool off;

	private void OnEnable()
	{
		drawn = GetComponentsInChildren<Renderer>(true);
		index = -2;
		Set(false);
	}

	private void OnDisable()
	{
		Set(false);
	}

	private void LateUpdate()
	{
		// The cave isn't there at all: its object is off, or (in the base cave) all of it is switched off.
		bool gone;
		if (with != null && !with.activeInHierarchy)
		{
			gone = true;
		}
		else if (inBaseCave && GillaCaveSwitch.Instance != null)
		{
			gone = GillaCaveSwitch.Instance.AllOff;
		}
		else
		{
			gone = false;
		}

		bool hide;
		if (gone)
		{
			hide = true;
		}
		else
		{
			hide = false;
			GillaMineZones zones = GillaMineZones.Instance;
			if (zones != null && !string.IsNullOrEmpty(zone))
			{
				if (index == -2)
				{
					index = Array.FindIndex(zones.zones, z => z != null && z.name == zone);
				}
				if (index >= 0)
				{
					hide = !zones.Drawn(index, zones.Here);
				}
			}
		}

		if (off != hide)
		{
			Set(hide);
		}
	}

	private void Set(bool hide)
	{
		off = hide;
		Renderer[] list = drawn;
		for (int i = 0; i < list.Length; i++)
		{
			if (list[i] != null)
			{
				list[i].forceRenderingOff = hide;
			}
		}
	}
}
