using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Text;

var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    var pc = GameObject.Find("PlayerCar");
    if (pc == null) return "FAIL: no PlayerCar";
    var model = pc.transform.Find("GT3_P992");
    if (model == null) return "FAIL: no GT3_P992 model";
    var cc = pc.GetComponent<CarController>();
    var chassis = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CHASSIS");
    if (chassis != null)
        sb.AppendLine("CHASSIS worldRot=" + chassis.rotation.eulerAngles + " localRot=" + chassis.localRotation.eulerAngles);

    var hubLocalBySide = new System.Collections.Generic.Dictionary<string, Vector3> {
        { "FL", new Vector3(-0.8117f, 0.3478f, 1.2555f) },
        { "FR", new Vector3(0.8103f, 0.3478f, 1.2555f) },
        { "RL", new Vector3(-0.8039f, 0.3614f, -1.1725f) },
        { "RR", new Vector3(0.7896f, 0.3614f, -1.1725f) },
    };
    var rimNamesBySide = new System.Collections.Generic.Dictionary<string, string[]> {
        { "FL", new[] { "Object_17", "Object_20", "Object_164" } },
        { "FR", new[] { "Object_62", "Object_65", "Object_172" } },
        { "RL", new[] { "Object_32", "Object_35", "Object_168" } },
        { "RR", new[] { "Object_47", "Object_50", "Object_176" } },
    };
    var rot90 = Quaternion.Euler(90f, 0f, 0f);

    foreach (var side in new[] { "FL", "FR", "RL", "RR" })
    {
        var hub = hubLocalBySide[side];
        var rimSet = new System.Collections.Generic.HashSet<string>(rimNamesBySide[side]);

        // spin container (rims + tires)
        var vis = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Wheel_" + side + "_Vis");
        if (vis == null) { sb.AppendLine("MISSING vis " + side); continue; }
        vis.localPosition = hub;
        vis.localRotation = Quaternion.identity;
        vis.localScale = Vector3.one;

        foreach (Transform c in vis)
        {
            if (!rimSet.Contains(c.name)) { Object.DestroyImmediate(c.gameObject); continue; }
            var mf = c.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { sb.AppendLine(side + " rim missing mesh"); continue; }
            var center = mf.sharedMesh.bounds.center;
            c.localRotation = rot90;
            c.localScale = Vector3.one;
            c.localPosition = -(rot90 * center);
            // assert: data center lands on hub
            var worldCenter = c.localToWorldMatrix.MultiplyPoint3x4(center);
            float err = Vector3.Distance(worldCenter, hub);
            sb.AppendLine(side + " rim '" + c.name + "' dataC=" + center.ToString("F2") + " landErr=" + err.ToString("F3")
                + " sz=" + mf.sharedMesh.bounds.size.ToString("F2"));
        }

        // caliper container
        var cal = model.Find("Wheel_" + side + "_Cal");
        if (cal == null)
        {
            var calGO = new GameObject("Wheel_" + side + "_Cal");
            calGO.transform.SetParent(model, false);
            cal = calGO.transform;
        }
        cal.localPosition = hub;
        cal.localRotation = Quaternion.identity;
        cal.localScale = Vector3.one;
        int movedCal = 0;
        foreach (Transform c in vis)
        {
            if (rimSet.Contains(c.name)) continue;
            c.SetParent(cal, false);
            var mf = c.GetComponent<MeshFilter>();
            c.localRotation = rot90;
            c.localScale = Vector3.one;
            if (mf != null && mf.sharedMesh != null)
                c.localPosition = -(rot90 * mf.sharedMesh.bounds.center);
            movedCal++;
        }
        // also grab any strays still under vis
        sb.AppendLine(side + ": cal meshes=" + movedCal + " rimKids=" + vis.childCount + " calKids=" + cal.childCount);
    }

    // sanity: overall world check on a fresh instantiation is skipped; report model hierarchy counts
    sb.AppendLine("CC visual wires intact: " + (cc.visualFL != null) + " " + (cc.visualRL != null) + " " + (cc.caliperFL != null));
    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("SCENE DIRTY");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEXCEPTION: " + e;
}
