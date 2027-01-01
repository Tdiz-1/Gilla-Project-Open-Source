// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaBoombox; the lamp colours read from the raw ARM64).
// The shop's boombox: its song is heard only while your head is in the shop (fading in from the edges), and is
// kept in step with the clock (InStep: the same point of the song for everyone, with nothing sent over the
// network). The MUTE key mutes it on this headset (kept in PlayerPrefs); the key face, the screen and the lamp
// show whether it's muted. It stands where it is: the build doesn't carry it or send its place.
using System;
using UnityEngine;

public partial class GillaBoombox : MonoBehaviour
{
    public AudioSource source;
    public PressKey muteKey;
    [Tooltip("The MUTE key's face.")]
    public PixelLabel keyFace;
    [Tooltip("The little screen in the tuner's window.")]
    public PixelLabel screen;
    [Tooltip("The lamp by the key: green while it plays, red while it's muted.")]
    public Renderer lamp;
    [Tooltip("The shop's spaces, in world space: you hear it while your head's in one.")]
    public Bounds[] shop = new Bounds[0];
    [Tooltip("How loud it plays at its loudest.")]
    [Range(0, 1)]
    public float volume = 0.4f;
    [Tooltip("Metres in from the shop's edges over which it fades in.")]
    public float fade = 0.8f;
    // RECOVERY: kept for project callers (not in build as a constant; the build uses the same string).
    public const string MutedKey = "Gilla.Boombox.Muted";
    private const float Ease = 0.6f;
    private const float OutOfStep = 0.4f;
    public static readonly Color32 Amber = new Color32(255, 176, 40, 255);
    public static readonly Color32 Red = new Color32(235, 46, 30, 255);
    public static readonly Color32 Dark = new Color32(8, 8, 10, 255);
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private bool muted;
    private float level;
    private float nextCheck;
    private MaterialPropertyBlock block;

    public bool Muted { get { return muted; } }

    public float Level { get { return level; } }

    public float InShop { get { return Inside(Ears()); } }

    private void OnEnable()
    {
        if (Application.isPlaying && shop != null && shop.Length != 0)
        {
            shopBoxes = shop;
        }
        muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
        if (muteKey != null)
        {
            muteKey.Pressed += OnKey;
        }
        level = 0f;
        if (source != null)
        {
            source.volume = 0f;
        }
        Show();
    }

    private void OnDisable()
    {
        if (muteKey != null)
        {
            muteKey.Pressed -= OnKey;
        }
        if (source != null)
        {
            source.Pause();
        }
    }

    private void OnKey(PressKey _)
    {
        SetMuted(!muted);
    }

    public void SetMuted(bool on)
    {
        muted = on;
        PlayerPrefs.SetInt(MutedKey, on ? 1 : 0);
        PlayerPrefs.Save();
        Show();
    }

    private void Update()
    {
        if (source == null || source.clip == null)
        {
            return;
        }
        float target = muted ? 0f : Inside(Ears());
        level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / Ease);
        if (level <= 0.001f)
        {
            if (source.isPlaying)
            {
                source.Pause();
            }
        }
        else if (source.isPlaying)
        {
            // Every 5 s: back in step if it has drifted more than 0.4 s from the clock.
            if (nextCheck <= Time.unscaledTime)
            {
                nextCheck = Time.unscaledTime + 5f;
                float length = source.clip.length;
                float time = source.time;
                float delta = Mathf.DeltaAngle(time / length * 360f, InStep(length) / length * 360f);
                if (length * (Mathf.Abs(delta) / 360f) > OutOfStep)
                {
                    source.time = InStep(length);
                }
            }
        }
        else
        {
            source.time = InStep(source.clip.length);
            source.Play();
            nextCheck = Time.unscaledTime + 2f;
        }
        source.volume = level * volume;
    }

    // Where in a song of this length everyone is now (the UTC clock, in seconds, round and round).
    public static float InStep(float length)
    {
        if (length <= 0f)
        {
            return 0f;
        }
        double seconds = DateTime.UtcNow.Ticks / 10000000.0;
        return (float)(seconds % length);
    }

    private Vector3 Ears()
    {
        AudioListener ears = GillaEars.Listening;
        if (ears != null)
        {
            return ears.transform.position;
        }
        Camera cam = Camera.main;
        if (cam != null)
        {
            return cam.transform.position;
        }
        // RECOVERY: unsure — the build's value with no ears and no camera wasn't readable; far away (silent).
        return new Vector3(0f, -1000000f, 0f);
    }

    // How far in it is at p: 0 outside the shop, up to 1 once fade metres in from the nearest side wall.
    public float Inside(Vector3 p)
    {
        float best = 0f;
        for (int i = 0; i < shop.Length; i++)
        {
            Bounds b = shop[i];
            Vector3 c = b.center;
            Vector3 e = b.extents;
            if (c.y - e.y <= p.y && p.y <= c.y + e.y)
            {
                float dx = Mathf.Min(p.x - (c.x - e.x), (c.x + e.x) - p.x);
                float dz = Mathf.Min(p.z - (c.z - e.z), (c.z + e.z) - p.z);
                float d = Mathf.Min(dx, dz);
                if (d > 0f)
                {
                    float t = 1f;
                    if (fade > 0f)
                    {
                        t = Mathf.Clamp01(d / fade);
                    }
                    best = Mathf.Max(best, t);
                }
            }
        }
        return best;
    }

    private void Show()
    {
        if (keyFace != null)
        {
            keyFace.text = muted ? "MUTED" : "MUTE";
            keyFace.colour = muted ? new Color32(255, 235, 230, 255) : Dark;
            keyFace.background = muted ? Red : Amber;
            keyFace.Redraw();
        }
        if (screen != null)
        {
            screen.text = muted ? "MUTED" : "NOW PLAYING";
            screen.colour = muted ? Red : Amber;
            screen.Redraw();
        }
        if (lamp == null)
        {
            return;
        }
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        lamp.GetPropertyBlock(block);
        Color c = muted ? new Color(2.2f, 0.12f, 0.08f, 1f) : new Color(0.15f, 2f, 0.3f, 1f);
        block.SetColor(BaseColorId, c);
        lamp.SetPropertyBlock(block);
    }
}
