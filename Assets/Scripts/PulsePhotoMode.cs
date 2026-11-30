using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// Runtime Photo Mode & Instant Screenshot Capture:
//  - [F12] Captures a full-resolution PNG to <Project>/Screenshots/ with HUD confirmation toast
//  - [F11] Toggles HUD visibility for clean HUD-less promo screenshots
public class PulsePhotoMode : MonoBehaviour
{
    public HUD hud;
    private bool hudHiddenForPhoto = false;

    void Start()
    {
        if (hud == null) hud = FindAnyObjectByType<HUD>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f11Key.wasPressedThisFrame)
        {
            if (hud == null) hud = FindAnyObjectByType<HUD>();
            if (hud != null)
            {
                hudHiddenForPhoto = !hudHiddenForPhoto;
                hud.SetHudVisible(!hudHiddenForPhoto);
            }
        }

        if (kb.f12Key.wasPressedThisFrame)
            CaptureNow();
    }

    public void CaptureNow()
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
        Directory.CreateDirectory(dir);
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string file = Path.Combine(dir, $"Pulse_{sceneName}_{stamp}.png");

        ScreenCapture.CaptureScreenshot(file, 1);
        Debug.Log($"Pulse: Saved screenshot -> {file}");

        if (hud == null) hud = FindAnyObjectByType<HUD>();
        if (hud != null && !hudHiddenForPhoto)
            hud.ShowActionToast("SCREENSHOT SAVED", new Color(0.24f, 0.92f, 1.0f, 1f));
    }
}
