// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the newer build's metadata (its GillaAudioVolume: Kind Sfx / Music /
// Ambience, Get / Set / Group / Route / ApplyAll, a Router; no method bodies survived): how loud the game's
// sounds, music and ambience are, set on the computer's AUDIO page (the voices' loudness is
// GillaVoiceVolume's). Each kind is a group of the Resources mixer GillaAudio (Sfx, Music, Ambience, under
// Master), its volume an exposed parameter (SfxVolume, MusicVolume, AmbienceVolume), kept on the device
// (0-100%). The Router (one, made at start, kept between scenes) puts every AudioSource that isn't in a
// group yet into its kind's group, a few times a second, so sounds made later are covered too; players'
// voices (Photon Voice speakers) are left out.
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

    public const int Least = 0;
    public const int Most = 100;

    // Routes new AudioSources into their groups now and then. The sources handed to Watch (Sfx's, which make
    // most of the game's one-shot sounds) are looked at twice a second, as before; finding every AudioSource
    // in the scene (it searches all of the scene's objects) is done once a second, and at once after a scene
    // loads, instead of twice a second.
    private class Router : MonoBehaviour
    {
        private const float WatchEvery = 0.5f;
        private const float SearchEvery = 1f;
        private float next;
        private float nextSearch;
        private int applied = -1;

        private void OnEnable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded; }
        private void OnDisable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded; }
        private void Loaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { next = 0f; nextSearch = 0f; }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now < next) return;
            next = now + WatchEvery;
            if (Mixer() == null) return;
            int seen = 0;
            for (int i = watched.Count - 1; i >= 0; i--)
            {
                AudioSource s = watched[i];
                if (s == null)
                {
                    watched.RemoveAt(i);
                    continue;
                }
                if (s.outputAudioMixerGroup == null)
                {
                    Route(s);
                    seen++;
                }
            }
            if (now >= nextSearch)
            {
                nextSearch = now + SearchEvery;
                AudioSource[] all = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < all.Length; i++)
                {
                    AudioSource s = all[i];
                    if (s != null && s.outputAudioMixerGroup == null)
                    {
                        Route(s);
                        seen++;
                    }
                }
            }
            if (applied < 0 || seen > 0)
            {
                applied = 1;
                ApplyAll();
            }
        }
    }

    // Sources kept and used again for one sound after another (Sfx's): their group is worked out on the next
    // look, every half second, whenever it has been cleared for a new clip.
    private static readonly List<AudioSource> watched = new List<AudioSource>();

    public static void Watch(AudioSource s)
    {
        if (s == null || watched.Contains(s)) return;
        watched.Add(s);
    }

    private static readonly string[] Keys = { "Gilla.Volume.Sfx", "Gilla.Volume.Music", "Gilla.Volume.Ambience" };
    private static readonly string[] Params = { "SfxVolume", "MusicVolume", "AmbienceVolume" };
    private static readonly string[] GroupNames = { "Sfx", "Music", "Ambience" };
    private static readonly int[] percent = { 100, 100, 100 };
    private static bool loaded;
    private static AudioMixer mixer;
    private static readonly AudioMixerGroup[] groups = new AudioMixerGroup[3];
    private static float nextMixerTry;

    // Clips that are music, and ones that are a place's background (by name, lower case, any part of it).
    private static readonly HashSet<string> MusicClips = new HashSet<string> { "music", "theme", "song", "menu_loop", "elevator" };
    private static readonly HashSet<string> AmbienceClips = new HashSet<string>
    {
        "ambience", "ambient", "amb_", "hum", "hiss", "buzz", "drip", "wind", "rain", "water", "steam", "room", "tone",
        "fan", "vent", "machine", "generator", "cave", "creak", "loop"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        loaded = false;
        mixer = null;
        nextMixerTry = 0f;
        watched.Clear();
        for (int i = 0; i < groups.Length; i++) groups[i] = null;
    }

    public static int Get(Kind kind)
    {
        Ready();
        return percent[(int)kind];
    }

    public static void Set(Kind kind, int value)
    {
        Ready();
        int k = (int)kind;
        percent[k] = Mathf.Clamp(value, Least, Most);
        PlayerPrefs.SetInt(Keys[k], percent[k]);
        PlayerPrefs.Save();
        Apply(kind);
    }

    private static void Ready()
    {
        if (loaded) return;
        loaded = true;
        for (int i = 0; i < percent.Length; i++)
        {
            percent[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], 100), Least, Most);
        }
    }

    public static AudioMixerGroup Group(Kind kind)
    {
        if (Mixer() == null) return null;
        return groups[(int)kind];
    }

    private static AudioMixer Mixer()
    {
        if (mixer != null) return mixer;
        if (Time.unscaledTime < nextMixerTry) return null;
        nextMixerTry = Time.unscaledTime + 5f;
        mixer = Resources.Load<AudioMixer>("GillaAudio");
        if (mixer == null) return null;
        for (int i = 0; i < GroupNames.Length; i++)
        {
            AudioMixerGroup[] found = mixer.FindMatchingGroups(GroupNames[i]);
            groups[i] = found != null && found.Length > 0 ? found[0] : null;
        }
        return mixer;
    }

    public static void ApplyAll()
    {
        Apply(Kind.Sfx);
        Apply(Kind.Music);
        Apply(Kind.Ambience);
    }

    private static void Apply(Kind kind)
    {
        Ready();
        AudioMixer m = Mixer();
        if (m == null) return;
        int p = percent[(int)kind];
        float db = p <= 0 ? -80f : 20f * Mathf.Log10(p / 100f);
        m.SetFloat(Params[(int)kind], db);
    }

    public static Kind KindOf(AudioSource s)
    {
        string name = s.clip != null ? s.clip.name.ToLowerInvariant() : "";
        foreach (string m in MusicClips)
        {
            if (name.Contains(m)) return Kind.Music;
        }
        for (Transform t = s.transform; t != null; t = t.parent)
        {
            if (t.name == "Ambience" || t.name == "AirFX") return Kind.Ambience;
        }
        if (s.loop || s.playOnAwake)
        {
            foreach (string a in AmbienceClips)
            {
                if (name.Contains(a)) return Kind.Ambience;
            }
        }
        return Kind.Sfx;
    }

    public static void Route(AudioSource s)
    {
        if (s == null) return;
        if (s.GetComponent<Photon.Voice.Unity.Speaker>() != null) return;   // voices: GillaVoiceVolume
        Route(s, KindOf(s));
    }

    public static void Route(AudioSource s, Kind kind)
    {
        if (s == null) return;
        AudioMixerGroup g = Group(kind);
        if (g != null && s.outputAudioMixerGroup != g) s.outputAudioMixerGroup = g;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Ready();
        GameObject go = new GameObject("GillaAudioVolume");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Router>();
        ApplyAll();
    }
}
