// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaAudioVolume / GillaAudioVolume.Router).
//
// How loud the game's sounds, music and ambience are, set on the computer's AUDIO page (the voices' loudness is
// GillaVoiceVolume's). Each kind is a group of the mixer "GillaAudio" (Sfx, Music, Ambience), its volume an
// exposed parameter (SfxVolume, MusicVolume, AmbienceVolume), kept on the device (0-100%). The Router (one,
// made at start, kept between scenes) once a second puts every AudioSource that isn't in a group yet into its
// kind's group; players' voices (VoiceBoost on the speaker) are left alone.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public static class GillaAudioVolume
{
    public enum Kind
    {
        Sfx = 0,
        Music = 1,
        Ambience = 2
    }

    // RECOVERY: kept for project callers (not in build). The build has no Least/Most; its range is 0-100.
    public const int Least = 0;
    public const int Most = 100;

    private class Router : MonoBehaviour
    {
        private float next;
        private int applied;
        private readonly HashSet<AudioSource> leftAlone = new HashSet<AudioSource>();

        private void Update()
        {
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + 1f;
            if (Mixer() == null)
            {
                return;
            }
            // The first two looks with a mixer set the volumes again (things loaded with the scene).
            if (applied <= 1)
            {
                applied++;
                ApplyAll();
            }
            if (leftAlone.Count > 4096)
            {
                leftAlone.Clear();
            }
            AudioSource[] all = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all == null)
            {
                return;
            }
            for (int i = 0; i < all.Length; i++)
            {
                AudioSource s = all[i];
                if (s == null || s.outputAudioMixerGroup != null || leftAlone.Contains(s))
                {
                    continue;
                }
                Route(s);
                // RECOVERY: unsure — the build adds the source to leftAlone after Route when it is still in no
                // group and has a VoiceBoost (a player's voice); read as "never look at voices again".
                if (s.outputAudioMixerGroup == null && s.GetComponent<VoiceBoost>() != null)
                {
                    leftAlone.Add(s);
                }
            }
        }
    }

    private static readonly string[] Keys = { "Gilla.Volume.Sfx", "Gilla.Volume.Music", "Gilla.Volume.Ambience" };
    private static readonly string[] Params = { "SfxVolume", "MusicVolume", "AmbienceVolume" };
    private static readonly string[] GroupNames = { "Sfx", "Music", "Ambience" };
    // RECOVERY: unsure — the build fills this from an array blob that wasn't decoded; Ready() reads the saved
    // values (default 100) before anything uses it.
    private static readonly int[] percent = { 100, 100, 100 };
    private static bool loaded;
    private static AudioMixer mixer;
    private static readonly AudioMixerGroup[] groups = new AudioMixerGroup[3];
    private static float nextMixerTry;
    // Clips (by exact name) that are music, and ones that are a place's background.
    private static readonly HashSet<string> MusicClips = new HashSet<string>
    {
        "Gilla_Jingle", "Gilla_Shop", "Gilla_ShopMusic", "Gilla_Theme", "Gilla_TvSong"
    };
    private static readonly HashSet<string> AmbienceClips = new HashSet<string>
    {
        "Gilla_Drone", "Gilla_LightBuzz", "Gilla_MachineHum", "Gilla_PipeHiss", "Gilla_RoomTone", "Gilla_RainWindow",
        "Gilla_Thunder_1"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        mixer = null;
        for (int i = 0; i < groups.Length; i++)
        {
            groups[i] = null;
        }
        nextMixerTry = 0f;
    }

    public static int Get(Kind kind)
    {
        Ready();
        return percent[(int)kind];
    }

    public static void Set(Kind kind, int value)
    {
        Ready();
        int v = Mathf.Clamp(value, 0, 100);
        percent[(int)kind] = v;
        PlayerPrefs.SetInt(Keys[(int)kind], v);
        PlayerPrefs.Save();
        Apply(kind);
    }

    private static void Ready()
    {
        if (loaded)
        {
            return;
        }
        loaded = true;
        for (int i = 0; i < Keys.Length; i++)
        {
            percent[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], 100), 0, 100);
        }
    }

    public static AudioMixerGroup Group(Kind kind)
    {
        Mixer();
        return groups[(int)kind];
    }

    // The mixer, loaded by name once (tried again at most once a second while it can't be found); each kind's
    // group is the one of the same name.
    private static AudioMixer Mixer()
    {
        if (mixer != null)
        {
            return mixer;
        }
        if (Time.unscaledTime < nextMixerTry)
        {
            return null;
        }
        nextMixerTry = Time.unscaledTime + 1f;
        mixer = GillaContent.ScaleFogGroup<AudioMixer>("GillaAudio");
        if (mixer == null)
        {
            return null;
        }
        for (int i = 0; i < GroupNames.Length; i++)
        {
            AudioMixerGroup found = null;
            AudioMixerGroup[] matches = mixer.FindMatchingGroups(GroupNames[i]);
            if (matches != null)
            {
                for (int j = 0; j < matches.Length; j++)
                {
                    AudioMixerGroup g = matches[j];
                    if (g != null && g.name == GroupNames[i])
                    {
                        found = g;
                        break;
                    }
                }
            }
            groups[i] = found;
        }
        ApplyAll();
        return mixer;
    }

    public static void ApplyAll()
    {
        Ready();
        for (int i = 0; i < Params.Length; i++)
        {
            Apply((Kind)i);
        }
    }

    private static void Apply(Kind kind)
    {
        if (Mixer() == null)
        {
            return;
        }
        int p = percent[(int)kind];
        float db = p < 1 ? -80f : 20f * Mathf.Log10(p / 100f);
        mixer.SetFloat(Params[(int)kind], db);
    }

    public static Kind KindOf(AudioSource s)
    {
        AudioClip clip = s.clip;
        if (clip != null && MusicClips.Contains(clip.name))
        {
            return Kind.Music;
        }
        if (s.GetComponent<AmbientLoop>() != null)
        {
            return Kind.Ambience;
        }
        if (clip != null && AmbienceClips.Contains(clip.name))
        {
            return Kind.Ambience;
        }
        return Kind.Sfx;
    }

    public static void Route(AudioSource s)
    {
        if (s != null)
        {
            Route(s, KindOf(s));
        }
    }

    // Into the kind's group, unless it's in a group already or is a player's voice.
    public static void Route(AudioSource s, Kind kind)
    {
        if (s == null || s.outputAudioMixerGroup != null || s.GetComponent<VoiceBoost>() != null)
        {
            return;
        }
        AudioMixerGroup g = Group(kind);
        if (g != null)
        {
            s.outputAudioMixerGroup = g;
        }
    }

    // RECOVERY: kept for project callers (not in build). The build's Router finds every new source itself
    // once a second; this just routes the source at once.
    public static void Watch(AudioSource s)
    {
        Route(s);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GillaAudioVolume");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<Router>();
    }
}
