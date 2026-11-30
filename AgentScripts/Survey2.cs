using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;

var sb = new StringBuilder();
var tmp = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/GT3_P992.fbx")) as GameObject;
if (tmp == null) { return "FBX load failed"; }

// 1. renderers whose name / mesh name indicates junk (preview grid, studio ground)
var rends = tmp.GetComponentsInChildren<Renderer>(true);
foreach (var r in rends)
{
    var mf = r as MeshRenderer;
    if (mf == null) continue;
    string meshName = mf.GetComponent<MeshFilter>() != null && mf.GetComponent<MeshFilter>().sharedMesh != null ? mf.GetComponent<MeshFilter>().sharedMesh.name : "-";
    string n = r.name;
    bool junk = n.ToLower().Contains("grid") || n.ToLower().Contains("studio") || n.ToLower().Contains("ground")
        || (n.ToLower().Contains("world") && n.ToLower().Contains("material")) || meshName.ToLower().Contains("grid");
    if (junk) sb.AppendLine("JUNK? '" + n + "' mesh=" + meshName + " bounds=" + r.bounds.size + " c=" + r.bounds.center);
}

// 2. wheel-related meshes: where do they actually sit?
foreach (var r in rends.OfType<MeshRenderer>())
{
    var mf = r.GetComponent<MeshFilter>();
    string meshName = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-";
    string chain = "";
    var t = r.transform;
    while (t != null) { chain = t.name + "/" + chain; t = t.parent; }
    bool wheel = meshName.Contains("Tyre") || meshName.Contains("RIM") || meshName.Contains("Rim")
        || meshName.Contains("Disc") || meshName.Contains("CALIPER") || meshName.Contains("Caliper")
        || chain.Contains("Spin");
    if (wheel) sb.AppendLine("WHEEL '" + r.gameObject.name + "' mesh=" + meshName
        + " chain=" + chain
        + " worldPos=" + r.transform.position + " scale=" + r.transform.lossyScale
        + " boundsC=" + r.bounds.center + " size=" + r.bounds.size);
}

// 3. total renderer count excluding junk, and overall bounds of non-junk
var nonJunk = rends.OfType<MeshRenderer>().Where(r =>
{
    var mf = r.GetComponent<MeshFilter>();
    string mn = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "";
    return !mn.ToLower().Contains("grid") && !mn.Contains("Studio_Ground");
}).ToList();
var b = new Bounds();
bool any = false;
foreach (var r in nonJunk) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
sb.AppendLine("NONJUNK rendererCount=" + nonJunk.Count);
sb.AppendLine("NONJUNK BOUNDS size=" + b.size + " center=" + b.center);

// 4. children of each Spin empty
foreach (var t in tmp.GetComponentsInChildren<Transform>(true))
{
    if (t.name.EndsWith("_Spin"))
    {
        var kids = t.GetComponentsInChildren<Renderer>(true).Select(r => r.gameObject.name).ToList();
        sb.AppendLine("SPIN '" + t.name + "' pos=" + t.position + " scale=" + t.lossyScale + " kids=" + string.Join(",", kids));
    }
}
Object.DestroyImmediate(tmp);
return sb.ToString();
