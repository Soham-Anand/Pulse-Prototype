using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Text;
using System.Collections.Generic;

// Rebuild caliper holders: steer-only containers at the hub, meshes content-centered.
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    var pc = GameObject.Find("PlayerCar");
    if (pc == null) return "FAIL: no PlayerCar (play mode?)";
    var model = pc.transform.Find("GT3_P992");
    if (model == null) return "FAIL: no GT3_P992 model child";
    var cc = pc.GetComponent<CarController>();

    var rimNamesBySide = new Dictionary<string, string[]> {
        { "FL", new[] { "Object_17", "Object_20", "Object_164" } },
        { "FR", new[] { "Object_62", "Object_65", "Object_172" } },
        { "RL", new[] { "Object_32", "Object_35", "Object_168" } },
        { "RR", new[] { "Object_47", "Object_50", "Object_176" } },
    };

    string[] sides = { "FL", "FR", "RL", "RR" };
    var wire = new Dictionary<string, Transform>();
    foreach (var side in sides)
    {
        var vis = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Wheel_" + side + "_Vis");
        if (vis == null) { sb.AppendLine("MISSING vis " + side); continue; }
        Vector3 hubLocal = vis.localPosition;

        var cal = vis.parent.Find("Wheel_" + side + "_Cal");
        if (cal == null)
        {
            var calGO = new GameObject("Wheel_" + side + "_Cal");
            calGO.transform.SetParent(vis.parent, false);
            cal = calGO.transform;
        }
        cal.localPosition = hubLocal;
        cal.localRotation = Quaternion.identity;
        cal.localScale = Vector3.one;

        var rimSet = new HashSet<string>(rimNamesBySide[side]);
        var toMove = new List<Transform>();
        foreach (Transform c in vis) if (!rimSet.Contains(c.name)) toMove.Add(c);
        foreach (var c in toMove)
        {
            c.SetParent(cal, false);
            c.localPosition = Vector3.zero;
            c.localRotation = Quaternion.Euler(90f, 0f, 0f);
            c.localScale = Vector3.one;
        }
        wire[side] = cal;
        sb.AppendLine(side + ": cal holder at " + hubLocal.ToString("F2") + " moved " + toMove.Count + " meshes: " + string.Join(",", toMove.Select(t => t.name)));
    }

    cc.caliperFL = wire.ContainsKey("FL") ? wire["FL"] : null;
    cc.caliperFR = wire.ContainsKey("FR") ? wire["FR"] : null;
    cc.caliperRL = wire.ContainsKey("RL") ? wire["RL"] : null;
    cc.caliperRR = wire.ContainsKey("RR") ? wire["RR"] : null;
    sb.AppendLine("calipers wired to CarController");

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("SCENE DIRTY");
    return sb.ToString();
}
catch (Exception e)
{
    return sb + "\nEXCEPTION: " + e;
}
