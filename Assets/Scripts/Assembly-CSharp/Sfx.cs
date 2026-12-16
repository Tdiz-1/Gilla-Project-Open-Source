// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
//
// One-shot sounds at a place. The shipped build made a GameObject with an AudioSource for each sound and
// destroyed it when the sound was done; here the same at most 24 sources are kept and used again (a free
// one is one whose sound is over), which plays the same but makes no object and no garbage per sound.
// They live in the scene like the old ones did, so a scene change still cuts them off (and they're made
// again in the new one). Each sound's source is handed back to GillaAudioVolume to be put in its kind's
// group, as a new source was before.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class Sfx
{
    private const int MostAtOnce = 24;
    private const int SameAtOnce = 2;
    private const float Moment = 0.08f;
    private const float Near = 2f;
    private static readonly List<(AudioClip[] clips, Vector3 at, float t)> lately = new List<(AudioClip[] clips, Vector3 at, float t)>();
    private static readonly AudioSource[] sources = new AudioSource[MostAtOnce];
    private static readonly float[] busyUntil = new float[MostAtOnce];
    private static GameObject holder;

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Fresh()
    {
        lately.Clear();
        for (int i = 0; i < MostAtOnce; i++)
        {
            sources[i] = null;
            busyUntil[i] = 0f;
        }
        holder = null;
    }

    // A free source (its sound over), or -1 when all 24 are still playing.
    private static int Free(float now)
    {
        if (holder == null)
        {
            // Gone with its scene (or not made yet): the old sources went with it.
            holder = new GameObject("Sfx");
            for (int i = 0; i < MostAtOnce; i++)
            {
                sources[i] = null;
                busyUntil[i] = 0f;
            }
        }
        for (int i = 0; i < MostAtOnce; i++)
        {
            if (sources[i] == null)
            {
                sources[i] = Make(i);
                busyUntil[i] = 0f;
                return i;
            }
            if (busyUntil[i] <= now)
            {
                return i;
            }
        }
        return -1;
    }

    // Set up as the shipped build set up each sound's source (the rest left as a new AudioSource has it).
    private static AudioSource Make(int i)
    {
        GameObject obj = new GameObject("Sfx_" + i.ToString());
        obj.transform.SetParent(holder.transform, false);
        AudioSource source = obj.AddComponent<AudioSource>();
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = 25f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        return source;
    }

    // Whether there's room for this sound: fewer than 24 playing, and not this sound twice already right
    // here a moment ago. (Plain loops: the lambdas these used made garbage on every sound.)
    private static bool Room(AudioClip[] clips, Vector3 at, float now)
    {
        int playing = 0;
        for (int i = 0; i < MostAtOnce; i++)
        {
            if (sources[i] != null && busyUntil[i] > now)
            {
                playing++;
            }
        }
        if (playing > 23)
        {
            return false;
        }
        for (int i = lately.Count - 1; i >= 0; i--)
        {
            if (now - lately[i].t > Moment)
            {
                lately.RemoveAt(i);
            }
        }
        int count = 0;
        for (int i = 0; i < lately.Count; i++)
        {
            var l = lately[i];
            if (l.clips == clips)
            {
                if ((l.at - at).sqrMagnitude < 4f)
                {
                    count++;
                }
            }
        }
        return count < SameAtOnce;
    }

    public static void Play(AudioClip[] clips, Vector3 at, float volume, float pitchMin, float pitchMax)
    {
        if (clips == null || !GillaBackroomsSwitch.OnYourSide(at) || clips.Length == 0)
        {
            return;
        }
        AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
        if (clip == null)
        {
            return;
        }
        float now = Time.time;
        if (!Room(clips, at, now))
        {
            return;
        }
        int i = Free(now);
        if (i < 0)
        {
            return;
        }
        lately.Add((clips, at, now));
        AudioSource source = sources[i];
        source.transform.position = at;
        source.clip = clip;
        source.volume = volume;
        source.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
        // Its group is worked out from its clip (GillaAudioVolume.KindOf), so it's worked out again for each
        // sound, just as for the new source each sound used to have.
        source.outputAudioMixerGroup = null;
        source.Play();
        GillaAudioVolume.Watch(source);
        float life = clip.length / source.pitch + 0.1f;
        busyUntil[i] = now + life;
    }
}
