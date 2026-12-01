#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Automatically drives Play Mode through every Pulse scene with FULL URP post-processing,
// ShowroomStudio, CarUnderglow, rain, seagulls/sailboats, and ContainerIntroDirector active,
// capturing genuine in-game post-processed PNGs directly to <Project>/Screenshots/.
public class PulseShowcaseCaptureRunner : MonoBehaviour
{
    public const string PrefKey = "Pulse_RunPlayModeShowcase";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CheckAutoStart()
    {
        if (!EditorPrefs.GetBool(PrefKey, false)) return;
        EditorPrefs.DeleteKey(PrefKey);
        StartCaptureSession();
    }

    public static void StartCaptureSession()
    {
        if (FindAnyObjectByType<PulseShowcaseCaptureRunner>() != null) return;
        var go = new GameObject("PulseShowcaseCaptureRunner");
        DontDestroyOnLoad(go);
        go.AddComponent<PulseShowcaseCaptureRunner>();
    }

    IEnumerator Start()
    {
        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
        Directory.CreateDirectory(outDir);
        var saved = new List<string>();

        // Mute audio during automated capture so music/SFX don't blast while cycling scenes
        float prevVol = AudioListener.volume;
        AudioListener.volume = 0f;

        // 1. Collector's Garage Showroom
        if (Application.CanStreamedLevelBeLoaded("ShowroomScene"))
        {
            yield return LoadAndWait("ShowroomScene", 1.1f);
            HideAllUI();
            var cam = LockCamera();
            var car = FindAnyObjectByType<CarController>();
            if (cam != null && car != null)
            {
                Vector3 p = car.transform.position;
                Vector3 f = car.transform.forward;
                Vector3 r = car.transform.right;

                // Front 3/4 hero showing car on hydraulic lift, acoustic ceiling LED & glossy floor
                cam.transform.position = p + f * 5.4f + r * 2.6f + Vector3.up * 1.12f;
                cam.transform.LookAt(p + Vector3.up * 0.72f);
                cam.fieldOfView = 38f;
                yield return CaptureFrame(Path.Combine(outDir, "Pulse_Showroom_01_GarageHero.png"), saved);

                // Low rear 3/4 showing taillights, underglow & garage depth
                cam.transform.position = p - f * 5.0f - r * 2.5f + Vector3.up * 0.96f;
                cam.transform.LookAt(p + Vector3.up * 0.70f);
                cam.fieldOfView = 40f;
                yield return CaptureFrame(Path.Combine(outDir, "Pulse_Showroom_02_LowRear.png"), saved);
            }
        }

        // 2. Pulse City (Gritty Midnight Downpour + Neon Underglow + Post-Processing)
        if (Application.CanStreamedLevelBeLoaded("PulseCityScene"))
        {
            yield return CaptureTrackScene("PulseCityScene", "PulseCity", outDir, saved, warmupSeconds: 1.6f);
        }

        // 3. Pulse Ridge (Welded Mountain, Grounded Pines, Coastal Landmarks & Seagulls)
        if (Application.CanStreamedLevelBeLoaded("CliffStuntScene"))
        {
            yield return CaptureTrackScene("CliffStuntScene", "PulseRidge", outDir, saved, warmupSeconds: 1.3f);
        }

        // 4. Grand Prix Circuit
        if (Application.CanStreamedLevelBeLoaded("SampleScene"))
        {
            yield return CaptureTrackScene("SampleScene", "GrandPrix", outDir, saved, warmupSeconds: 1.1f);
        }

        // 5. World Tour
        if (Application.CanStreamedLevelBeLoaded("WorldTourScene"))
        {
            yield return CaptureTrackScene("WorldTourScene", "WorldTour", outDir, saved, warmupSeconds: 1.1f);
        }

        // 6. Shipping Container Intro (Live cinematic camera — container reveal + warehouse drift)
        if (Application.CanStreamedLevelBeLoaded("IntroScene"))
        {
            yield return LoadAndWait("IntroScene", 4.6f);
            HideAllUI();
            yield return CaptureFrame(Path.Combine(outDir, "Pulse_Intro_01_ContainerReveal.png"), saved);

            yield return new WaitForSecondsRealtime(3.6f);
            HideAllUI();
            yield return CaptureFrame(Path.Combine(outDir, "Pulse_Intro_02_WarehouseDrift.png"), saved);
        }

        AudioListener.volume = prevVol;
        Debug.Log($"Pulse: Captured {saved.Count} post-processed in-game screenshots in {outDir}");

        string firstFile = saved.Count > 0 ? saved[0] : outDir;
        EditorApplication.delayCall += () =>
        {
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorUtility.RevealInFinder(firstFile);
        };
    }

    IEnumerator CaptureTrackScene(string sceneName, string tag, string outDir, List<string> saved, float warmupSeconds)
    {
        yield return LoadAndWait(sceneName, warmupSeconds);
        HideAllUI();

        var cam = LockCamera();
        var car = FindAnyObjectByType<CarController>();
        var path = FindAnyObjectByType<TrackPath>();
        if (cam == null || car == null) yield break;

        // Freeze car motion briefly while snapping the 3 angles so framing stays razor-sharp
        float prevScale = Time.timeScale;
        Time.timeScale = 0f;

        Vector3 pos = car.transform.position;
        Vector3 fwd = car.transform.forward;
        Vector3 right = car.transform.right;

        // 1. Low Racing Hero Chase Shot
        cam.transform.position = pos - fwd * 3.75f + Vector3.up * 1.42f;
        cam.transform.LookAt(pos + Vector3.up * 0.85f + fwd * 4.5f);
        cam.fieldOfView = 54f;
        yield return CaptureFrame(Path.Combine(outDir, $"Pulse_{tag}_01_Chase.png"), saved);

        // 2. Low Front-3/4 Dramatic Track Shot
        cam.transform.position = pos + fwd * 4.9f + right * 2.35f + Vector3.up * 0.94f;
        cam.transform.LookAt(pos + Vector3.up * 0.72f);
        cam.fieldOfView = 38f;
        yield return CaptureFrame(Path.Combine(outDir, $"Pulse_{tag}_02_Front34.png"), saved);

        // 3. Elevated Scenic Track Overview
        int midSt = path != null && path.Count > 20 ? path.Wrap(path.startIndex + path.Count / 5) : 0;
        Vector3 scenicAnchor = path != null && path.Count > 20 ? path.center[midSt] : pos;
        Vector3 scenicFwd = path != null && path.Count > 20 ? path.Tangent(midSt) : fwd;
        Vector3 scenicRight = Vector3.Cross(Vector3.up, scenicFwd).normalized;
        cam.transform.position = scenicAnchor - scenicFwd * 18f + scenicRight * 12f + Vector3.up * 11f;
        cam.transform.LookAt(scenicAnchor + scenicFwd * 26f + Vector3.up * 2.2f);
        cam.fieldOfView = 48f;
        yield return CaptureFrame(Path.Combine(outDir, $"Pulse_{tag}_03_Scenic.png"), saved);

        Time.timeScale = prevScale > 0.01f ? prevScale : 1f;
    }

    IEnumerator LoadAndWait(string sceneName, float waitSeconds)
    {
        Time.timeScale = 1f;
        var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        while (op != null && !op.isDone) yield return null;
        // Let Start(), PostProcessDirector, ShowroomStudio, CarUnderglow & TrackLifeDirector run
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(waitSeconds);
    }

    static Camera LockCamera()
    {
        var cam = Camera.main ?? FindAnyObjectByType<Camera>();
        if (cam == null) return null;
        var cin = cam.GetComponent<CinematicCamera>();
        if (cin != null) cin.enabled = false;
        var fol = cam.GetComponent<FollowCamera>();
        if (fol != null) fol.enabled = false;
        return cam;
    }

    static void HideAllUI()
    {
        var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
            if (canvases[i] != null) canvases[i].enabled = false;
    }

    static IEnumerator CaptureFrame(string filePath, List<string> saved)
    {
        // Let URP render 3 clean frames at the new camera pose (reflections, post-FX, TAA/exposure settle)
        for (int i = 0; i < 3; i++) yield return null;
        yield return new WaitForEndOfFrame();

        // Upscale 2x automatically if the Editor Game View window is smaller than 1600px wide
        int superSize = Screen.width < 1600 ? 2 : 1;
        ScreenCapture.CaptureScreenshot(filePath, superSize);
        saved.Add(filePath);

        // Give Unity 2 frames to flush the PNG to disk before moving camera or switching scenes
        yield return null;
        yield return null;
    }
}
#endif
