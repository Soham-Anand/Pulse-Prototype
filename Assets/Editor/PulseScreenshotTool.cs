using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pulse > Capture Showcase Screenshots (All Scenes, Post-Processed)
// Pulse > Capture Current Scene Shot (Post-Processed)
// Pulse > Open Screenshots Folder
//
// Automatically enters Play Mode so URP Post-Processing (ACES, Bloom, Film Grain, Vignette,
// Split Toning), ShowroomStudio, CarUnderglow, Pulse City rain, Pulse Ridge wildlife, and
// the Shipping Container Intro all render identically to in-game visuals.
public static class PulseScreenshotTool
{
    [MenuItem("Pulse/Capture Showcase Screenshots (All Scenes)", priority = 20)]
    public static void CaptureAllScenes()
    {
        if (Application.isPlaying)
        {
            PulseShowcaseCaptureRunner.StartCaptureSession();
            return;
        }

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        EditorPrefs.SetBool(PulseShowcaseCaptureRunner.PrefKey, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Pulse/Capture Current Scene Shot (Post-Processed)", priority = 21)]
    public static void CaptureCurrentCamera()
    {
        if (Application.isPlaying)
        {
            if (PulsePhotoMode.Instance != null)
            {
                PulsePhotoMode.Instance.CaptureNow();
            }
            else
            {
                string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
                Directory.CreateDirectory(outDir);
                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string file = Path.Combine(outDir, $"Pulse_{sceneName}_{stamp}.png");
                int superSize = Screen.width < 1600 ? 2 : 1;
                ScreenCapture.CaptureScreenshot(file, superSize);
                Debug.Log($"Pulse: Saved post-processed in-game shot -> {file}");
            }
            return;
        }

        Debug.LogWarning("Pulse: Enter Play Mode first (or run 'Pulse > Capture Showcase Screenshots (All Scenes)') so URP post-processing, underglow, rain, and lighting are active!");
    }

    [MenuItem("Pulse/Open Screenshots Folder", priority = 22)]
    public static void OpenScreenshotsFolder()
    {
        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
        Directory.CreateDirectory(outDir);
        EditorUtility.RevealInFinder(outDir);
    }
}
