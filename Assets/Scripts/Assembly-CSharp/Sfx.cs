// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of Sfx).
//
// One-shot sounds at a place: each sound gets its own GameObject "Sfx_<clip>" with a 3D AudioSource, put in the
// Sfx group, and destroyed when the sound is done. At most 24 at once, and the same sound at most twice within
// 2 m in 0.08 s; sounds on the other side of the backrooms switch aren't played.
using System.Collections.Generic;
using UnityEngine;

public static class Sfx
{
    // When each playing sound ends (Time.time).
    private static readonly List<float> ending = new List<float>();
    private static readonly List<(AudioClip[] clips, Vector3 at, float t)> lately = new List<(AudioClip[] clips, Vector3 at, float t)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        ending.Clear();
        lately.Clear();
    }

    private static bool Room(AudioClip[] clips, Vector3 at, float now)
    {
        ending.RemoveAll(e => now >= e);
        if (ending.Count > 23)
        {
            return false;
        }
        lately.RemoveAll(l => now - l.t > 0.08f);
        int count = 0;
        foreach (var l in lately)
        {
            if (l.clips == clips && (l.at - at).sqrMagnitude < 4f)
            {
                count++;
            }
        }
        return count < 2;
    }

    public static void Play(AudioClip[] clips, Vector3 at, float volume, float pitchMin, float pitchMax)
    {
        if (clips == null || !GillaBackroomsSwitch.OnYourSide(at) || clips.Length == 0)
        {
            return;
        }
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null)
        {
            return;
        }
        float now = Time.time;
        if (!Room(clips, at, now))
        {
            return;
        }
        lately.Add((clips, at, now));
        GameObject go = new GameObject("Sfx_" + clip.name);
        go.transform.position = at;
        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        GillaAudioVolume.Route(source, GillaAudioVolume.Kind.Sfx);
        source.volume = volume;
        source.pitch = Random.Range(pitchMin, pitchMax);
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = 25f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.Play();
        float life = clip.length / source.pitch + 0.1f;
        ending.Add(now + life);
        Object.Destroy(go, life);
    }
}
