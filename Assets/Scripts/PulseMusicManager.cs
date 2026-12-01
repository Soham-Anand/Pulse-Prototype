using System.Collections.Generic;
using UnityEngine;

// Persistent Dual-Deck Music & Ambience Manager (DontDestroyOnLoad):
//  - Loads tracks cleanly from Assets/Resources/Music/ (works in Editor + macOS/Windows builds)
//  - Equal-power cosine/sine crossfading between Deck A and Deck B (zero mid-fade volume dip or clicks)
//  - Smooth fade-in intro, fade-out outro, and dynamic volume ducking (e.g. during 5-light start countdown)
//  - Preserves continuous playback across scene loads (e.g. IntroScene orbit -> ShowroomScene)
public class PulseMusicManager : MonoBehaviour
{
    private static PulseMusicManager instance;

    public static PulseMusicManager Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("Pulse_MusicManager");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<PulseMusicManager>();
            }
            return instance;
        }
    }

    private AudioSource deckA;
    private AudioSource deckB;
    private bool activeIsA = true;

    private string activeTrackPath = "";
    private float activeBaseVol = 0.50f;
    private float outgoingStartVol = 0f;

    private bool isFading = false;
    private bool isFadingOutOnly = false;
    private float fadeElapsed = 0f;
    private float fadeDuration = 1.5f;

    private float duckMultiplier = 1f;
    private float duckTarget = 1f;
    private float duckSpeed = 4f;

    private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        deckA = CreateDeck("MusicDeck_A");
        deckB = CreateDeck("MusicDeck_B");
    }

    AudioSource CreateDeck(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.playOnAwake = false;
        src.loop = true;
        src.volume = 0f;
        return src;
    }

    AudioClip LoadClip(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath)) return null;
        if (clipCache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;
        var clip = Resources.Load<AudioClip>(resourcePath);
        if (clip != null) clipCache[resourcePath] = clip;
        else Debug.LogWarning($"PulseMusicManager: Could not load AudioClip at Resources/{resourcePath}");
        return clip;
    }

    // Plays or equal-power crossfades to a music track in Resources/ (e.g. "Music/Intro_Start")
    public void PlayTrack(string resourcePath, float targetVolume = 0.52f, float fadeSeconds = 1.6f, bool loop = true, bool restartIfSame = false)
    {
        var clip = LoadClip(resourcePath);
        if (clip == null) return;

        AudioSource current = activeIsA ? deckA : deckB;
        AudioSource next    = activeIsA ? deckB : deckA;

        // If the requested track is already active & playing, just smoothly glide volume (seamless across scenes!)
        if (!restartIfSame && activeTrackPath == resourcePath && current.isPlaying && !isFadingOutOnly)
        {
            activeBaseVol = targetVolume;
            current.loop = loop;
            if (!isFading) current.volume = activeBaseVol * duckMultiplier;
            return;
        }

        // Swap decks and start equal-power crossfade
        outgoingStartVol = current.isPlaying ? current.volume / Mathf.Max(0.01f, duckMultiplier) : 0f;
        activeIsA = !activeIsA;
        activeTrackPath = resourcePath;
        activeBaseVol = targetVolume;

        next.clip = clip;
        next.loop = loop;
        next.time = 0f;
        next.volume = 0f;
        next.Play();

        fadeDuration = Mathf.Max(0.05f, fadeSeconds);
        fadeElapsed = 0f;
        isFading = true;
        isFadingOutOnly = false;
    }

    // Smooth fade-out outro to silence
    public void FadeOut(float fadeSeconds = 1.2f)
    {
        AudioSource current = activeIsA ? deckA : deckB;
        if (!current.isPlaying) return;

        outgoingStartVol = current.volume / Mathf.Max(0.01f, duckMultiplier);
        fadeDuration = Mathf.Max(0.05f, fadeSeconds);
        fadeElapsed = 0f;
        isFading = true;
        isFadingOutOnly = true;
        activeTrackPath = "";
    }

    // Smoothly duck or restore music volume (e.g. 0.55 during countdown beeps, 1.0 on Lights Out!)
    public void SetDuck(float multiplier, float speed = 4f)
    {
        duckTarget = Mathf.Clamp(multiplier, 0.05f, 1.25f);
        duckSpeed = Mathf.Max(0.5f, speed);
    }

    void Update()
    {
        float udt = Time.unscaledDeltaTime;
        duckMultiplier = Mathf.Lerp(duckMultiplier, duckTarget, 1f - Mathf.Exp(-duckSpeed * udt));

        AudioSource active   = activeIsA ? deckA : deckB;
        AudioSource outgoing = activeIsA ? deckB : deckA;

        if (isFading)
        {
            fadeElapsed += udt;
            float t = Mathf.Clamp01(fadeElapsed / fadeDuration);

            // Equal-power trigonometric fade curves (silky smooth with zero dip!)
            float inGain  = Mathf.Sin(t * Mathf.PI * 0.5f);
            float outGain = Mathf.Cos(t * Mathf.PI * 0.5f);

            if (isFadingOutOnly)
            {
                active.volume = outgoingStartVol * outGain * duckMultiplier;
                if (outgoing.isPlaying) outgoing.volume = Mathf.MoveTowards(outgoing.volume, 0f, udt * 2f);
                if (t >= 1f)
                {
                    active.Stop();
                    if (outgoing.isPlaying) outgoing.Stop();
                    isFading = false;
                    isFadingOutOnly = false;
                }
            }
            else
            {
                active.volume = activeBaseVol * inGain * duckMultiplier;
                if (outgoing.isPlaying)
                    outgoing.volume = outgoingStartVol * outGain * duckMultiplier;

                if (t >= 1f)
                {
                    active.volume = activeBaseVol * duckMultiplier;
                    if (outgoing.isPlaying) { outgoing.volume = 0f; outgoing.Stop(); }
                    isFading = false;
                }
            }
        }
        else if (active != null && active.isPlaying)
        {
            active.volume = Mathf.Lerp(active.volume, activeBaseVol * duckMultiplier, 1f - Mathf.Exp(-6f * udt));
        }
    }
}
