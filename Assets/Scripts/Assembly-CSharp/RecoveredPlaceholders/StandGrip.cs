// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using UnityEngine;

// A shop stand's ape opens its hand: each finger bone is set back to its open pose.
public class StandGrip : MonoBehaviour
{
	public Transform[] bones;

	public Quaternion[] open;

	public void Open()
	{
		if (bones == null || open == null) return;
		for (int i = 0; i < bones.Length && i < open.Length; i++)
		{
			if (bones[i] != null) bones[i].localRotation = open[i];
		}
	}
}
