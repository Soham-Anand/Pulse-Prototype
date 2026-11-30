using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pulse > Build Direct Showroom Scene
//
// Creates Assets/Scenes/ShowroomScene.unity where the camera and Torche Torso
// spawn DIRECTLY inside the backlit Pulse Gallery Showroom on Play (skipping the
// outdoor title attract screen), ready to customize paint/rims/calipers or jump straight
// into any track!
public static class ShowroomSceneBuilder
{
    const string BaseScenePath = "Assets/Scenes/SampleScene.unity";
    const string ShowroomScenePath = "Assets/Scenes/ShowroomScene.unity";

    [MenuItem("Pulse/Build Direct Showroom Scene", priority = 6)]
    public static void BuildShowroomScene()
    {
        if (!System.IO.File.Exists(BaseScenePath))
        {
            Debug.LogError($"Pulse: Base scene not found at {BaseScenePath}.");
            return;
        }

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        var baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(baseScene, ShowroomScenePath);
        var scene = EditorSceneManager.OpenScene(ShowroomScenePath, OpenSceneMode.Single);

        var rm = Object.FindAnyObjectByType<RaceManager>();
        if (rm != null)
        {
            rm.showMainMenuOnStart = true;
            rm.startDirectlyInShowroom = true;
            EditorUtility.SetDirty(rm);
        }

        // Pre-position the Main Camera right inside the Showroom so even the very first rendered frame is inside the hangar!
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 focus = ShowroomStudio.StudioOrigin + new Vector3(0f, 0.85f, 0f);
            cam.transform.position = focus + new Vector3(-3.8f, 1.25f, -5.2f);
            cam.transform.LookAt(focus);
            EditorUtility.SetDirty(cam.transform);
        }

        EditorSceneManager.SaveScene(scene, ShowroomScenePath);
        RegisterSceneInBuildSettings(ShowroomScenePath);

        Debug.Log($"Pulse: Built & saved '{ShowroomScenePath}'! Hit Play to spawn directly inside the Showroom.");
    }

    static void RegisterSceneInBuildSettings(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].path == path) { list[i].enabled = true; return; }
        }
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
