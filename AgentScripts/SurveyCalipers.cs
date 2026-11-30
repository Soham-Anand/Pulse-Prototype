using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;

// Measure where the caliper meshes REALLY are in a fresh FBX import
var sb = new StringBuilder();
var tmp = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/GT3_P992.fbx")) as GameObject;
if (tmp == null) { return "FBX load failed"; }

foreach (var side in new[] { "FL", "FR", "RL", "RR" })
{
    var pivot = tmp.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Wheel_" + side + "_SteerPivot");
    var spin = tmp.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Wheel_" + side + "_Spin");
    if (pivot == null) { sb.AppendLine(side + ": no pivot"); continue; }
    sb.AppendLine("SIDE " + side + " pivotWorld=" + pivot.position.ToString("F3") + " rot=" + pivot.rotation.eulerAngles + " lossy=" + pivot.lossyScale);
    if (spin != null)
        sb.AppendLine("      spinWorld=" + spin.position.ToString("F3") + " rot=" + spin.rotation.eulerAngles + " lossy=" + spin.lossyScale + " localPos=" + spin.localPosition.ToString("F3"));
    foreach (Transform c in pivot)
    {
        bool isSpin = (c == spin);
        var r = c.GetComponent<Renderer>();
        string extra = r != null ? (" boundsC=" + r.bounds.center.ToString("F3") + " size=" + r.bounds.size.ToString("F3")) : "";
        sb.AppendLine("   child '" + c.gameObject.name + "'" + (isSpin ? " [SPIN]" : "")
            + " localPos=" + c.localPosition.ToString("F3") + " localRot=" + c.localRotation.eulerAngles.ToString("F1")
            + " localScale=" + c.localScale + " worldPos=" + c.position.ToString("F3") + " lossy=" + c.lossyScale + extra);
        // children of spin
        if (isSpin && spin != null)
        {
            foreach (Transform cc in spin)
            {
                var rr = cc.GetComponent<Renderer>();
                string ex2 = rr != null ? (" boundsC=" + rr.bounds.center.ToString("F3") + " size=" + rr.bounds.size.ToString("F3")) : "";
                sb.AppendLine("      '" + cc.gameObject.name + "' localPos=" + cc.localPosition.ToString("F3")
                    + " localRot=" + cc.localRotation.eulerAngles.ToString("F1") + " localScale=" + cc.localScale
                    + " worldPos=" + cc.position.ToString("F3") + " lossy=" + cc.lossyScale + ex2);
            }
        }
    }
}
Object.DestroyImmediate(tmp);
return sb.ToString();
