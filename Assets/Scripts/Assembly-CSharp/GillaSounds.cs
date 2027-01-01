// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaSounds): the sound sets for footsteps/hits by surface,
// and the key-press sounds, loaded by name through GillaContent.
using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Sounds")]
public class GillaSounds : ScriptableObject
{
	[Serializable]
	public class SurfaceSet
	{
		public SurfaceKind kind;
		public AudioClip[] clips = new AudioClip[0];
		[Range(0, 2)]
		public float volume = 1f;
	}

	public SurfaceSet[] surfaces = new SurfaceSet[0];
	[Tooltip("A key going down (PressKey), a different one each time if there's more than one (Assets/Audio/Keys/Gilla_Key_1-8).")]
	public AudioClip[] keyPresses = new AudioClip[0];
	[Range(0, 1)]
	public float keyPressVolume = 0.6f;
	private static GillaSounds loaded;

	public static GillaSounds Get()
	{
		if (loaded == null)
		{
			loaded = GillaContent.ScaleFogGroup<GillaSounds>("GillaSounds");
		}
		return loaded;
	}

	public SurfaceSet For(SurfaceKind kind)
	{
		SurfaceSet fallback = null;
		foreach (SurfaceSet set in surfaces)
		{
			if (set != null && set.clips != null && set.clips.Length != 0)
			{
				if (set.kind == kind)
				{
					return set;
				}
				if (set.kind == SurfaceKind.Concrete)
				{
					fallback = set;
				}
			}
		}
		return fallback;
	}
}
