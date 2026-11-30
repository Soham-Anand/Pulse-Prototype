using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Text;
using System.Collections.Generic;

// Clone the broken embedded glass/light materials into proper standalone materials:
// - windows/glass -> URP transparent (Blender blend=BLEND, texture alpha is real)
// - light lenses  -> opaque + subtle emission (tasteful racing-light touch)
// then remap the renderers in the scene instance.
var sb = new StringBuilder();
try
{
    var pc = GameObject.Find("PlayerCar");
    if (pc == null) return "FAIL: no PlayerCar";
    var model = pc.transform.Find("GT3_P992");
    if (model == null) return "FAIL: no model";
    if (!AssetDatabase.IsValidFolder("Assets/Materials"))
        AssetDatabase.CreateFolder("Assets", "Materials");

    float SMOOTH_FROM_ROUGH(float r) => 1f - r;

    // name -> (transparent?, smoothnessOverride, emissionColor, emissionIntensity)
    var fixes = new Dictionary<string, (bool transparent, float smooth, Color emis, float emisInt)> {
        { "INT_Glass",             (true,  0.65f, Color.clear, 0f) },
        { "INT_Windows",           (true,  0.50f, Color.clear, 0f) },
        { "EXT_Windows",           (true,  0.90f, Color.clear, 0f) },
        { "EXT_Windows_0",         (true,  0.90f, Color.clear, 0f) },
        { "EXT_Glass_Emissive_Front", (true, 0.85f, new Color(0.55f, 0.65f, 0.80f), 0.8f) },
        { "EXT_Glass_Emissive_Rear",  (true, 0.80f, new Color(0.50f, 0.60f, 0.75f), 0.8f) },
        { "EXT_Emissive_Light_Front", (false, 0.80f, new Color(0.60f, 0.70f, 0.90f), 1.2f) },
        { "EXT_Emissive_Light_Front_0",(false, 0.80f, new Color(0.60f, 0.70f, 0.90f), 1.2f) },
        { "EXT_Emissive_Light_Rear",  (false, 0.80f, new Color(1.00f, 0.05f, 0.03f), 1.6f) },
        { "EXT_Emissive_Light_Rear_0", (false, 0.80f, new Color(1.00f, 0.05f, 0.03f), 1.6f) },
    };

    void MakeTransparent(Material m)
    {
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);          // alpha blend
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 1f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.DisableKeyword("_ALPHA_TEST");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    // cache embedded materials by name
    var embedded = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/GT3_P992.fbx")
        .OfType<Material>().Where(m => fixes.ContainsKey(m.name)).ToList();
    var cloneBySrc = new Dictionary<Material, Material>();

    foreach (var src in embedded)
    {
        var f = fixes[src.name];
        var clone = new Material(src);                       // copies shader, textures, floats
        clone.name = src.name;
        if (f.transparent)
        {
            MakeTransparent(clone);
            clone.SetFloat("_Smoothness", f.smooth);
        }
        if (f.emisInt > 0f)
        {
            clone.EnableKeyword("_EMISSION");
            clone.SetColor("_EmissionColor", f.emis * f.emisInt);
            clone.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }
        // glass panes should not cast hard dark shadows; that's a renderer setting, applied later
        // (see renderer pass below)
        string assetPath = "Assets/Materials/" + src.name + ".mat";
        AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(clone, assetPath);
        cloneBySrc[src] = clone;
        sb.AppendLine("created " + assetPath + " transparent=" + f.transparent + " emis=" + (f.emisInt > 0f));
    }

    // remap every renderer that used one of them + kill hard shadows from glass panes
    int remapped = 0;
    foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
    {
        var mats = r.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < mats.Length; i++)
        {
            var src = mats[i];
            if (src == null || !cloneBySrc.TryGetValue(src, out var clone)) continue;
            mats[i] = clone;
            changed = true;
            remapped++;
            var f = fixes[src.name];
            if (f.transparent)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (changed) { r.sharedMaterials = mats; }
    }
    sb.AppendLine("material slots remapped: " + remapped);
    sb.AppendLine("renderers total: " + model.GetComponentsInChildren<MeshRenderer>(true).Length);

    var scene = SceneManager.GetActiveScene();
    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("SCENE DIRTY");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
