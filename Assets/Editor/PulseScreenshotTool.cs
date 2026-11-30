using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pulse > Capture Showcase Screenshots (All Scenes)
// Pulse > Capture Current Scene Shot (1920x1080)
//
// Automatically renders crisp 1920x1080 PNG screenshots of every built Pulse scene
// directly to <Project>/Screenshots/ without needing to manually position cameras.
public static class PulseScreenshotTool
{
    const int Width = 1920;
    const int Height = 1080;

    static readonly (string path, string tag, bool isShowroom)[] ShowcaseScenes =
    {
        ("Assets/Scenes/PulseCityScene.unity",  "PulseCity",  false),
        ("Assets/Scenes/CliffStuntScene.unity", "PulseRidge", false),
        ("Assets/Scenes/SampleScene.unity",     "GrandPrix",  false),
        ("Assets/Scenes/WorldTourScene.unity",  "WorldTour",  false),
        ("Assets/Scenes/ShowroomScene.unity",   "Showroom",   true),
    };

    [MenuItem("Pulse/Capture Showcase Screenshots (All Scenes)", priority = 20)]
    public static void CaptureAllScenes()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Pulse: Stop Play Mode first to run batch scene capture (or press [F12] in Play Mode to snap live shots).");
            return;
        }

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        string originalScene = EditorSceneManager.GetActiveScene().path;
        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
        Directory.CreateDirectory(outDir);

        var saved = new List<string>();
        foreach (var entry in ShowcaseScenes)
        {
            if (!File.Exists(entry.path)) continue;
            EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);

            var cam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
            if (cam == null) continue;

            Vector3 origPos = cam.transform.position;
            Quaternion origRot = cam.transform.rotation;
            float origFov = cam.fieldOfView;

            if (entry.isShowroom)
            {
                // Spawn temporary showroom backdrop if not yet built in Edit Mode
                Vector3 studio = ShowroomStudio.StudioOrigin;
                var car = Object.FindAnyObjectByType<CarController>();
                if (car != null)
                {
                    Vector3 carPos = car.transform.position;
                    Vector3 fwd = car.transform.forward;
                    Vector3 right = car.transform.right;
                    cam.transform.position = carPos + fwd * 5.2f + right * 2.2f + Vector3.up * 1.18f;
                    cam.transform.LookAt(carPos + Vector3.up * 0.78f);
                    cam.fieldOfView = 38f;
                    string f = Path.Combine(outDir, $"Pulse_{entry.tag}_Hero.png");
                    RenderCameraToPng(cam, f);
                    saved.Add(f);
                }
            }
            else
            {
                var car = Object.FindAnyObjectByType<CarController>();
                var path = Object.FindAnyObjectByType<TrackPath>();
                if (car != null)
                {
                    Vector3 pos = car.transform.position;
                    Vector3 fwd = car.transform.forward;
                    Vector3 right = car.transform.right;

                    // 1. Close Racing Hero Chase Shot
                    cam.transform.position = pos - fwd * 3.65f + Vector3.up * 1.44f;
                    cam.transform.LookAt(pos + Vector3.up * 0.86f + fwd * 4.0f);
                    cam.fieldOfView = 54f;
                    string f1 = Path.Combine(outDir, $"Pulse_{entry.tag}_01_Chase.png");
                    RenderCameraToPng(cam, f1);
                    saved.Add(f1);

                    // 2. Low Front-3/4 Dramatic Track Shot
                    cam.transform.position = pos + fwd * 4.8f + right * 2.3f + Vector3.up * 0.95f;
                    cam.transform.LookAt(pos + Vector3.up * 0.72f);
                    cam.fieldOfView = 38f;
                    string f2 = Path.Combine(outDir, $"Pulse_{entry.tag}_02_Front34.png");
                    RenderCameraToPng(cam, f2);
                    saved.Add(f2);

                    // 3. Elevated Scenic Track Overview
                    int midSt = path != null && path.Count > 20 ? path.Wrap(path.startIndex + path.Count / 5) : 0;
                    Vector3 scenicAnchor = path != null && path.Count > 20 ? path.center[midSt] : pos;
                    Vector3 scenicFwd = path != null && path.Count > 20 ? path.Tangent(midSt) : fwd;
                    Vector3 scenicRight = Vector3.Cross(Vector3.up, scenicFwd).normalized;
                    cam.transform.position = scenicAnchor - scenicFwd * 18f + scenicRight * 12f + Vector3.up * 11f;
                    cam.transform.LookAt(scenicAnchor + scenicFwd * 24f + Vector3.up * 2.5f);
                    cam.fieldOfView = 48f;
                    string f3 = Path.Combine(outDir, $"Pulse_{entry.tag}_03_Scenic.png");
                    RenderCameraToPng(cam, f3);
                    saved.Add(f3);
                }
            }

            cam.transform.SetPositionAndRotation(origPos, origRot);
            cam.fieldOfView = origFov;
        }

        if (!string.IsNullOrEmpty(originalScene) && File.Exists(originalScene))
            EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);

        Debug.Log($"Pulse: Captured {saved.Count} showcase screenshots in {outDir}");
        if (saved.Count > 0) EditorUtility.RevealInFinder(saved[0]);
    }

    [MenuItem("Pulse/Capture Current Scene Shot (1920x1080)", priority = 21)]
    public static void CaptureCurrentCamera()
    {
        var cam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            Debug.LogError("Pulse: No active Camera found in the current scene.");
            return;
        }
        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
        Directory.CreateDirectory(outDir);
        string sceneName = EditorSceneManager.GetActiveScene().name;
        string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string file = Path.Combine(outDir, $"Pulse_{sceneName}_{stamp}.png");
        RenderCameraToPng(cam, file);
        Debug.Log($"Pulse: Saved 1920x1080 shot -> {file}");
        EditorUtility.RevealInFinder(file);
    }

    static void RenderCameraToPng(Camera cam, string filePath)
    {
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;

        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        tex.Apply();

        File.WriteAllBytes(filePath, tex.EncodeToPNG());

        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }
}
