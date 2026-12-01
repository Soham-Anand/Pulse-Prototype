using UnityEngine;
using UnityEngine.Rendering;

// Build-safe URP material & texture factory for all runtime particles, sparks, skidmarks & flames.
// Loads pre-bundled Materials from Assets/Resources/ so Unity's shader stripper NEVER removes
// particle shaders in macOS (Metal) or Windows (DirectX) standalone builds.
public static class PulseVFXShaders
{
    private static Texture2D cachedSoftDotTex;

    public static Texture2D SoftDotTexture
    {
        get
        {
            if (cachedSoftDotTex != null) return cachedSoftDotTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = (sz - 1) * 0.5f;
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.15f, 0.95f, r));
                a *= a;
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            cachedSoftDotTex = tex;
            return cachedSoftDotTex;
        }
    }

    public static Material CreateParticleMaterial(Texture2D texture, Color baseColor, bool additive = false)
    {
        string resName = additive ? "PulseParticleAdditive" : "PulseParticleAlpha";
        Material template = Resources.Load<Material>(resName);
        Material mat;

        if (template != null)
        {
            mat = new Material(template);
        }
        else
        {
            Shader shader = Shader.Find("Pulse/Particle")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            mat = new Material(shader);
        }

        Texture2D tex = texture != null ? texture : Texture2D.whiteTexture;
        mat.mainTexture = tex;
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);

        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    public static Material CreateUnlitMaterial(Color baseColor)
    {
        Material template = Resources.Load<Material>("PulseParticleAlpha");
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
            ?? (template != null ? template.shader : null)
            ?? Shader.Find("Pulse/Particle")
            ?? Shader.Find("Unlit/Color");

        var mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
        return mat;
    }
}
