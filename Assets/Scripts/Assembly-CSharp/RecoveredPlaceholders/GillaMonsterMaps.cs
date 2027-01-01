// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System;
using UnityEngine;

// BE THE MONSTER's maps: only the map the camera is in is drawn; the others' renderers are forced off.
// Outside every map (or when this is off) all of them are drawn.
[DefaultExecutionOrder(200)]
public class GillaMonsterMaps : MonoBehaviour
{
	[Serializable]
	public class Map
	{
		public string name;

		public Bounds box;

		public Renderer[] drawn;
	}

	public Map[] maps = new Map[0];

	private int here = -1;

	public int Find(Vector3 at)
	{
		for (int i = 0; i < maps.Length; i++)
		{
			if (maps[i].box.Contains(at)) return i;
		}
		return -1;
	}

	private void LateUpdate()
	{
		Camera cam = Camera.main;
		if (cam == null) return;
		int map = Find(cam.transform.position);
		if (map != here) Show(map);
	}

	private void OnDisable()
	{
		Show(-1);
	}

	private void Show(int map)
	{
		here = map;
		for (int i = 0; i < maps.Length; i++)
		{
			bool off = map >= 0 && i != map;
			Renderer[] drawn = maps[i].drawn;
			if (drawn == null) continue;
			for (int j = 0; j < drawn.Length; j++)
			{
				Renderer r = drawn[j];
				if (r != null && r.forceRenderingOff != off) r.forceRenderingOff = off;
			}
		}
	}
}
