using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pulse > Build Container Intro Scene
//
// Creates a dedicated, clean Assets/Scenes/IntroScene.unity (cloned from ShowroomScene
// with track/race clutter stripped) hosting ContainerIntroDirector, and registers it as
// Build Index 0 (the starting intro before ShowroomScene).
public static class IntroSceneBuilder
{
    const string SourceScenePath = "Assets/Scenes/ShowroomScene.unity";
    const string FallbackScenePath = "Assets/Scenes/SampleScene.unity";
    const string IntroScenePath = "Assets/Scenes/IntroScene.unity";

    [MenuItem("Pulse/Build Container Intro Scene", priority = 5)]
    public static void BuildIntroScene()
    {
        string basePath = System.IO.File.Exists(SourceScenePath) ? SourceScenePath : FallbackScenePath;
        if (!System.IO.File.Exists(basePath))
        {
            Debug.LogError($"Pulse: Base scene not found at {basePath}.");
            return;
        }

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        var baseScene = EditorSceneManager.OpenScene(basePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(baseScene, IntroScenePath);
        var scene = EditorSceneManager.OpenScene(IntroScenePath, OpenSceneMode.Single);

        // Strip outdoor track, race manager, start/finish gates & clutter so IntroScene stays ultra-clean
        foreach (var root in scene.GetRootGameObjects())
        {
            string n = root.name;
            if (n == "Track" || n == "Ground" || n == "InfieldGround" || n == "StartFinish"
                || n == "SpawnPoint" || n == "RaceManager" || n == "Canvas" || n == "Pulse_IntroDirector")
            {
                Object.DestroyImmediate(root);
            }
        }

        // Remove any stray RaceManager/HUD components on remaining objects
        foreach (var rm in Object.FindObjectsByType<RaceManager>(FindObjectsSortMode.None))
            Object.DestroyImmediate(rm);

        var directorGo = new GameObject("Pulse_IntroDirector");
        directorGo.AddComponent<ContainerIntroDirector>();

        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(-5.2f, 1.35f, 12.2f);
            cam.transform.LookAt(new Vector3(0f, 5.8f, 21.5f));
            EditorUtility.SetDirty(cam.transform);
        }

        EditorSceneManager.SaveScene(scene, IntroScenePath);
        RegisterIntroSceneFirst();

        Debug.Log($"Pulse: Built & saved '{IntroScenePath}' and set it as Build Index 0! Hit Play to watch the Container Intro.");
    }

    static void RegisterIntroSceneFirst()
    {
        var list = new List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(IntroScenePath, true));
        foreach (var existing in EditorBuildSettings.scenes)
        {
            if (existing.path == IntroScenePath) continue;
            list.Add(existing);
        }
        EditorBuildSettings.scenes = list.ToArray();
    }
}
