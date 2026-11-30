using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;

// Wire the CC0 engine sound (BMW M6 from Freesound, CC0) to the CarController.
var sb = new StringBuilder();
try
{
    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Engine_Idle.wav");
    if (clip == null) return "FAIL: audio clip not found at Assets/Audio/Engine_Idle.wav";
    sb.AppendLine("loaded clip: " + clip.name + " length=" + clip.length.ToString("F1") + "s");

    var pc = GameObject.Find("PlayerCar");
    if (pc == null) return "FAIL: no PlayerCar";
    var cc = pc.GetComponent<CarController>();
    cc.engineClipAsset = clip;
    EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    sb.AppendLine("wired to CarController.engineClipAsset");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
