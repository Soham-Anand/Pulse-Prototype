using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Command-line entry points, e.g.
//   Unity -batchmode -projectPath . -executeMethod PulseBatch.SetupAndRebuild -quit
public static class PulseBatch
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";

    public static void SetupAndRebuild()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        PulseCarSetup.Apply();
        TrackBuilder.Rebuild();
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("PulseBatch: failed to save " + ScenePath);
            EditorApplication.Exit(1);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("PulseBatch: setup applied, track rebuilt, scene saved.");
    }
}
