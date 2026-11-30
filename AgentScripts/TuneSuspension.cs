using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Text;

var sb = new StringBuilder();
var pc = GameObject.Find("PlayerCar");
if (pc == null) return "FAIL no pc";

var rb = pc.GetComponent<Rigidbody>();
rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

var wcs = pc.GetComponentsInChildren<WheelCollider>();
foreach (var wc in wcs)
{
    bool isFront = wc.name.Contains("FL") || wc.name.Contains("FR");
    var susp = wc.suspensionSpring;

    if (isFront)
    {
        susp.spring = 42000f;
        susp.damper = 4500f;
        susp.targetPosition = 0.45f;
    }
    else
    {
        susp.spring = 62000f;
        susp.damper = 6800f;
        susp.targetPosition = 0.45f;
    }

    wc.suspensionSpring = susp;
    wc.suspensionDistance = 0.14f;
    wc.forceAppPointDistance = 0.18f;
    wc.wheelDampingRate = 0.35f;

    sb.AppendLine($"Tuned {wc.name}: spring={susp.spring}, damper={susp.damper}, suspDist={wc.suspensionDistance}, forceApp={wc.forceAppPointDistance}");
}

var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
EditorSceneManager.MarkSceneDirty(scene);
EditorSceneManager.SaveScene(scene);
sb.AppendLine("Saved tuned suspension to scene.");
return sb.ToString();
