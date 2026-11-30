using UnityEngine;
using UnityEditor;
using System;
using System.Linq;
using System.Text;

var sb = new StringBuilder();
string fbxPath = "Assets/Models/GT3_P992.fbx";

var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
sb.AppendLine("materialImportMode=" + imp.materialImportMode);
sb.AppendLine("globalScale=" + imp.globalScale + " useFileUnits=" + imp.useFileUnits + " useFileScale=" + imp.useFileScale);
sb.AppendLine("sortHierarchyByName=" + imp.sortHierarchyByName);
sb.AppendLine("importblendShapes=" + imp.importBlendShapes);

var all = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
var mats = all.OfType<Material>().ToList();
sb.AppendLine("embeddedMaterialCount=" + mats.Count);
var byShader = mats.GroupBy(m => m.shader == null ? "NULL" : m.shader.name).ToDictionary(g => g.Key, g => g.Count());
sb.AppendLine("shaders: " + string.Join(" | ", byShader.Select(kv => kv.Key + " x" + kv.Value)));

int i = 0;
foreach (var m in mats)
{
    var main = m.GetTexture("_MainTex");
    var nrm = m.GetTexture("_BumpMap");
    string mainPath = main == null ? "-" : AssetDatabase.GetAssetPath(main);
    string nrmPath = nrm == null ? "-" : AssetDatabase.GetAssetPath(nrm);
    string kw = string.Join(",", m.shaderKeywords);
    sb.AppendLine(i + " '" + m.name + "' shader=" + (m.shader == null ? "NULL" : m.shader.name)
        + " queue=" + m.renderQueue + " main=" + mainPath + " nrm=" + nrmPath + " kw=" + kw);
    i++;
}

// texture folders count
sb.AppendLine("texs Textures_P992=" + AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/Textures_P992" }).Length);
sb.AppendLine("texs GT3_P992.fbm=" + AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/GT3_P992.fbm" }).Length);

// instantiated structure
var tmp = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath)) as GameObject;
if (tmp != null)
{
    var root = tmp.transform;
    sb.AppendLine("ROOT name=" + root.name + " pos=" + root.position + " rot=" + root.rotation.eulerAngles + " lossyScale=" + root.lossyScale);
    var rends = root.GetComponentsInChildren<Renderer>(true);
    var b = new Bounds(root.position, Vector3.zero); bool any = false;
    foreach (var r in rends) { any = true; b.Encapsulate(r.bounds); }
    sb.AppendLine("BOUNDS size=" + b.size + " center=" + b.center + " rendererCount=" + rends.Length);
    var meshNames = root.GetComponentsInChildren<MeshFilter>(true).Where(mf => mf.sharedMesh != null).Select(mf => mf.sharedMesh.name).Distinct().Count();
    sb.AppendLine("uniqueMeshes=" + meshNames);
    foreach (var t in root.GetComponentsInChildren<Transform>(true))
    {
        if (t.name.Contains("SteerPivot") || t.name.Contains("_Spin") || t.parent == null)
            sb.AppendLine("T '" + t.name + "' par=" + (t.parent == null ? "-" : t.parent.name)
                + " localPos=" + t.localPosition + " worldPos=" + t.position + " scale=" + t.lossyScale);
    }
    Object.DestroyImmediate(tmp);
}
else sb.AppendLine("FBX load FAILED");

// old scene player
var pc = GameObject.Find("PlayerCar");
if (pc != null)
{
    sb.AppendLine("OLD pc pos=" + pc.transform.position + " rot=" + pc.transform.rotation.eulerAngles + " scale=" + pc.transform.lossyScale);
    var bc = pc.GetComponent<BoxCollider>();
    if (bc != null) sb.AppendLine("OLD box size=" + bc.size + " center=" + bc.center);
    foreach (Transform c in pc.transform)
    {
        var wc = c.GetComponent<WheelCollider>();
        if (wc != null)
        {
            sb.AppendLine("OLD wheel '" + c.name + "' localPos=" + c.localPosition + " radius=" + wc.radius.ToString("F3")
                + " suspensionDistance=" + wc.suspensionDistance + " mass=" + wc.mass);
        }
    }
    var cc = pc.GetComponent<CarController>();
    if (cc != null)
    {
        var so = new SerializedObject(cc);
        foreach (var p in new[] { "frontLeft", "frontRight", "rearLeft", "rearRight" })
        {
            var r = so.FindProperty(p);
            sb.AppendLine("CarController." + p + " -> " + (r.objectReferenceValue == null ? "NULL" : r.objectReferenceValue.name));
        }
    }
}
return sb.ToString();
