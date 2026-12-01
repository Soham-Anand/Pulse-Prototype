using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Runtime Photo Mode & Instant Screenshot Capture (auto-active in every scene):
//  - [P] / [F9] / [F12]   Capture a crisp full-res PNG to <Project>/Screenshots/
//  - [H] / [F11]          Toggle ALL UI canvases (HUD, Showroom Menu, Intro text) for clean promo shots
//  - [F10] / [Backspace]  Freeze-frame toggle (pause/resume mid-drift, mid-air, or mid-intro)
public class PulsePhotoMode : MonoBehaviour
{
    public static PulsePhotoMode Instance { get; private set; }

    public HUD hud;
    private bool uiHiddenForPhoto = false;
    private bool frozenForPhoto = false;
    private float savedTimeScale = 1f;
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("PulsePhotoMode_Global");
        DontDestroyOnLoad(go);
        go.AddComponent<PulsePhotoMode>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreTimeScale();
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        hud = FindAnyObjectByType<HUD>();
        hiddenCanvases.Clear();
        uiHiddenForPhoto = false;
        RestoreTimeScale();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.hKey.wasPressedThisFrame || kb.f11Key.wasPressedThisFrame)
            ToggleAllUI();

        if (kb.f10Key.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
            ToggleFreezeFrame();

        if (kb.pKey.wasPressedThisFrame || kb.f9Key.wasPressedThisFrame || kb.f12Key.wasPressedThisFrame)
            CaptureNow();
    }

    public void ToggleAllUI()
    {
        uiHiddenForPhoto = !uiHiddenForPhoto;

        if (uiHiddenForPhoto)
        {
            hiddenCanvases.Clear();
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].enabled)
                {
                    canvases[i].enabled = false;
                    hiddenCanvases.Add(canvases[i]);
                }
            }
        }
        else
        {
            for (int i = 0; i < hiddenCanvases.Count; i++)
            {
                if (hiddenCanvases[i] != null)
                    hiddenCanvases[i].enabled = true;
            }
            hiddenCanvases.Clear();
        }
    }

    public void ToggleFreezeFrame()
    {
        frozenForPhoto = !frozenForPhoto;
        if (frozenForPhoto)
        {
            savedTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            Debug.Log("Pulse Photo Mode: FREEZE FRAME ON (press [F10] or [Backspace] to resume)");
        }
        else
        {
            RestoreTimeScale();
            Debug.Log("Pulse Photo Mode: FREEZE FRAME OFF");
        }
    }

    void RestoreTimeScale()
    {
        if (frozenForPhoto)
        {
            Time.timeScale = savedTimeScale > 0.01f ? savedTimeScale : 1f;
            frozenForPhoto = false;
        }
    }

    public void CaptureNow()
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
        Directory.CreateDirectory(dir);
        string sceneName = SceneManager.GetActiveScene().name;
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string file = Path.Combine(dir, $"Pulse_{sceneName}_{stamp}.png");

        int superSize = Screen.width < 1600 ? 2 : 1;
        ScreenCapture.CaptureScreenshot(file, superSize);
        Debug.Log($"Pulse: Saved screenshot -> {file}");

        if (!uiHiddenForPhoto)
            StartCoroutine(ShowToastAfterCapture());
    }

    IEnumerator ShowToastAfterCapture()
    {
        // Wait 2 frames so the toast never photobombs the captured PNG
        yield return null;
        yield return null;
        if (hud == null) hud = FindAnyObjectByType<HUD>();
        if (hud != null && !uiHiddenForPhoto)
            hud.ShowActionToast("SCREENSHOT SAVED", new Color(0.24f, 0.92f, 1.0f, 1f));
    }
}
