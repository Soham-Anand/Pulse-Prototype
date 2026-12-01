using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

// Automatically runs on Editor load AND before every macOS / Windows build:
//  1. Creates serialized Reference Materials in Assets/Resources/ referencing Pulse/Particle & Pulse/Sky
//     so Unity NEVER strips particle or skybox shaders in standalone builds.
//  2. Registers runtime-used shaders in GraphicsSettings.m_AlwaysIncludedShaders.
[InitializeOnLoad]
public class PulseShaderBuildGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => -100;

    static readonly string[] AlwaysIncludeShaderNames =
    {
        "Pulse/Particle",
        "Pulse/Sky",
        "Universal Render Pipeline/Particles/Unlit",
        "Universal Render Pipeline/Unlit",
        "Universal Render Pipeline/Lit",
        "Sprites/Default",
        "UI/Default"
    };

    static PulseShaderBuildGuard()
    {
        EditorApplication.delayCall += EnsureRuntimeShadersBundled;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        EnsureRuntimeShadersBundled();
    }

    [MenuItem("Pulse/Build/Refresh Build Shaders", priority = 53)]
    public static void EnsureRuntimeShadersBundled()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        bool changed = false;
        const string resDir = "Assets/Resources";
        if (!Directory.Exists(resDir))
        {
            Directory.CreateDirectory(resDir);
            changed = true;
        }

        Shader particleShader = Shader.Find("Pulse/Particle");
        if (particleShader != null)
        {
            changed |= EnsureMaterialAsset($"{resDir}/PulseParticleAlpha.mat", particleShader, additive: false);
            changed |= EnsureMaterialAsset($"{resDir}/PulseParticleAdditive.mat", particleShader, additive: true);
        }

        Shader skyShader = Shader.Find("Pulse/Sky");
        if (skyShader != null)
            changed |= EnsureSimpleMaterialAsset($"{resDir}/PulseSkyRef.mat", skyShader);

        changed |= EnsureAlwaysIncludedShaders();

        if (changed)
            AssetDatabase.SaveAssets();
    }

    static bool EnsureMaterialAsset(string assetPath, Shader shader, bool additive)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        bool created = false;
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
            created = true;
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            created = true;
        }

        float src = (float)BlendMode.SrcAlpha;
        float dst = (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SrcBlend") && !Mathf.Approximately(mat.GetFloat("_SrcBlend"), src))
        {
            mat.SetFloat("_SrcBlend", src);
            EditorUtility.SetDirty(mat);
            created = true;
        }
        if (mat.HasProperty("_DstBlend") && !Mathf.Approximately(mat.GetFloat("_DstBlend"), dst))
        {
            mat.SetFloat("_DstBlend", dst);
            EditorUtility.SetDirty(mat);
            created = true;
        }
        mat.renderQueue = (int)RenderQueue.Transparent;
        return created;
    }

    static bool EnsureSimpleMaterialAsset(string assetPath, Shader shader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
            return true;
        }
        if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return true;
        }
        return false;
    }

    static bool EnsureAlwaysIncludedShaders()
    {
        var graphicsSettingsObj = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
        if (graphicsSettingsObj == null) return false;

        var so = new SerializedObject(graphicsSettingsObj);
        var prop = so.FindProperty("m_AlwaysIncludedShaders");
        if (prop == null || !prop.isArray) return false;

        bool modified = false;
        foreach (string shaderName in AlwaysIncludeShaderNames)
        {
            Shader s = Shader.Find(shaderName);
            if (s == null) continue;

            bool exists = false;
            for (int i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == s)
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                int idx = prop.arraySize;
                prop.InsertArrayElementAtIndex(idx);
                prop.GetArrayElementAtIndex(idx).objectReferenceValue = s;
                modified = true;
            }
        }

        if (modified)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(graphicsSettingsObj);
        }
        return modified;
    }
}
