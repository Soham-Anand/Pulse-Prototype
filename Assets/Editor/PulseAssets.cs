using System.IO;
using UnityEditor;
using UnityEngine;

// Asset helpers & high-res PBR procedural texture/material generators for the Pulse circuit.
public static class PulseAssets
{
    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static readonly string[] PhysicsMaterialExtensions = { ".physicMaterial", ".physicsMaterial", ".asset" };

    public static PhysicsMaterial PhysicsMaterial(string folder, PhysicsMaterial template)
    {
        EnsureFolder(folder);
        foreach (var ext in PhysicsMaterialExtensions)
        {
            var existing = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>($"{folder}/{template.name}{ext}");
            if (existing == null) continue;
            EditorUtility.CopySerialized(template, existing);
            existing.name = template.name;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        foreach (var ext in PhysicsMaterialExtensions)
        {
            string path = $"{folder}/{template.name}{ext}";
            var copy = Object.Instantiate(template);
            copy.name = template.name;
            try { AssetDatabase.CreateAsset(copy, path); }
            catch (System.Exception) { continue; }
            var loaded = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (loaded != null) return loaded;
            AssetDatabase.DeleteAsset(path);
        }
        Debug.LogWarning($"Pulse: could not save physics material {template.name}; using an unsaved copy.");
        return template;
    }

    public static Material LitMaterial(
        string path,
        Color color,
        float smoothness,
        Texture2D mainTex = null,
        float metallic = 0f,
        Texture2D normalMap = null,
        float bumpScale = 1f,
        Texture2D metallicGlossMap = null,
        bool alphaClip = false,
        float cutoff = 0.45f,
        Color? emission = null,
        bool transparent = false,
        bool doubleSided = false,
        Texture2D emissionMap = null)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        mat.color = color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
        mat.mainTexture = mainTex;

        if (normalMap != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normalMap);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }

        if (metallicGlossMap != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", metallicGlossMap);
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            if (mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (transparent)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = alphaClip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
        }

        if (alphaClip)
        {
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
            mat.EnableKeyword("_ALPHATEST_ON");
        }
        else
        {
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
        }

        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);

        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.SetColor("_EmissionColor", emission.Value);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emissionMap);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", null);
            mat.DisableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static Mesh SaveMesh(Mesh mesh, string folder)
    {
        EnsureFolder(folder);
        string path = $"{folder}/{mesh.name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Texture2D SaveTexture(string path, Texture2D tex, FilterMode filter, bool mipmaps, bool isNormal = false, bool linear = false, TextureWrapMode wrap = TextureWrapMode.Repeat)
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !isNormal && !linear;
        importer.filterMode = filter;
        importer.wrapMode = wrap;
        importer.mipmapEnabled = mipmaps;
        importer.anisoLevel = mipmaps ? 8 : 1;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // --- Tileable procedural noise primitives (zero seams on Repeat wrap) ---
    static float Hash2(int x, int y, int seed)
    {
        int h = x * 374761393 + y * 668265263 + seed * 1442695041;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
    }

    static float TileNoise(float u, float v, int periodX, int periodY, int seed)
    {
        float fx = u * periodX;
        float fy = v * periodY;
        int x0 = Mathf.FloorToInt(fx);
        int y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0;
        float ty = fy - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);

        int ix0 = ((x0 % periodX) + periodX) % periodX;
        int iy0 = ((y0 % periodY) + periodY) % periodY;
        int ix1 = (ix0 + 1) % periodX;
        int iy1 = (iy0 + 1) % periodY;

        float a = Hash2(ix0, iy0, seed);
        float b = Hash2(ix1, iy0, seed);
        float c = Hash2(ix0, iy1, seed);
        float d = Hash2(ix1, iy1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    static float TileFbm(float u, float v, int basePeriod, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int p = basePeriod;
        for (int o = 0; o < octaves; o++)
        {
            sum += TileNoise(u, v, p, p, seed + o * 31) * amp;
            norm += amp;
            amp *= 0.5f;
            p *= 2;
        }
        return sum / norm;
    }

    static Texture2D NormalFromHeight(string path, float[] height, int w, int h, float strength)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            int ym = (y - 1 + h) % h;
            int yp = (y + 1) % h;
            for (int x = 0; x < w; x++)
            {
                int xm = (x - 1 + w) % w;
                int xp = (x + 1) % w;
                float dx = (height[y * w + xp] - height[y * w + xm]) * strength;
                float dy = (height[yp * w + x] - height[ym * w + x]) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                px[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return SaveTexture(path, tex, FilterMode.Trilinear, true, isNormal: true);
    }

    // -------------------------------------------------------------------------
    // 1. High-detail Pulse Asphalt (Albedo + Normal + Metallic/Smoothness)
    // -------------------------------------------------------------------------
    public static void AsphaltTextures(string folder, out Texture2D albedo, out Texture2D normal, out Texture2D msMap)
    {
        const int sz = 512;
        var col = new Color[sz * sz];
        var ms = new Color[sz * sz];
        var h = new float[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;

                // Multi-scale mineral aggregate & weathered surface mottling
                float macro = TileFbm(u, v, 4, 4, 11);
                float med = TileFbm(u, v, 24, 3, 29);
                float fine = TileNoise(u, v, 128, 128, 47);
                float speckle = Hash2(x, y, 73);

                // Subtle longitudinal paving machine seam down center & slight edge dust
                float seam = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.0045f, 2f)) * 0.045f;
                float edgeDust = (Mathf.Exp(-u * 14f) + Mathf.Exp(-(1f - u) * 14f)) * 0.035f;

                // Subtle organic rubbered-in dual wheel tracks (modulated by noise so it's not artificial)
                float wobble = (macro - 0.5f) * 0.04f;
                float grooveL = Mathf.Exp(-Mathf.Pow((u - 0.30f + wobble) / 0.13f, 2f));
                float grooveR = Mathf.Exp(-Mathf.Pow((u - 0.70f - wobble) / 0.13f, 2f));
                float rubber = Mathf.Clamp01(Mathf.Max(grooveL, grooveR) * (0.7f + 0.6f * macro));

                // Mineral aggregate flecks (subtle light quartz & dark basalt grains)
                float fleck = speckle > 0.92f ? 0.045f : (speckle < 0.08f ? -0.035f : 0f);

                float baseTone = 0.165f
                    + (macro - 0.5f) * 0.045f
                    + (med - 0.5f) * 0.035f
                    + (fine - 0.5f) * 0.028f
                    + fleck
                    - rubber * 0.026f
                    - seam
                    + edgeDust;

                float r = Mathf.Clamp01(baseTone);
                float g = Mathf.Clamp01(baseTone + 0.002f);
                float b = Mathf.Clamp01(baseTone + 0.008f);

                int idx = y * sz + x;
                col[idx] = new Color(r, g, b, 1f);

                // Height for normal map: crisp aggregate micro-relief + slight paving seam groove
                h[idx] = fine * 0.55f + med * 0.30f + speckle * 0.15f - seam * 4f;

                // Smoothness in Alpha: raw aggregate is matte (~0.18), rubbered tracks are slightly sleeker (~0.36)
                float smooth = Mathf.Clamp01(0.17f + rubber * 0.18f + (macro - 0.5f) * 0.06f - Mathf.Abs(fleck) * 0.8f);
                ms[idx] = new Color(0f, 0f, 0f, smooth);
            }
        }

        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseAsphalt.png", tAlb, FilterMode.Trilinear, true);

        normal = NormalFromHeight($"{folder}/PulseAsphalt_N.png", h, sz, sz, 2.2f);

        var tMs = new Texture2D(sz, sz, TextureFormat.RGBA32, false, true);
        tMs.SetPixels(ms);
        tMs.Apply();
        msMap = SaveTexture($"{folder}/PulseAsphalt_MS.png", tMs, FilterMode.Trilinear, true, linear: true);
    }

    // -------------------------------------------------------------------------
    // 2. Weathered Pulse Red/White Kerb (Albedo + Normal)
    // -------------------------------------------------------------------------
    public static void CurbTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int w = 256, h = 256;
        var col = new Color[w * h];
        var ht = new float[w * h];

        Color paintRed = new Color(0.76f, 0.11f, 0.10f);
        Color paintWhite = new Color(0.88f, 0.87f, 0.84f);
        Color rawConcrete = new Color(0.50f, 0.50f, 0.48f);
        Color rubberScuff = new Color(0.14f, 0.14f, 0.15f);

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h;
            bool isRed = v < 0.5f;
            float distJoint = Mathf.Min(Mathf.Abs(v - 0.5f), Mathf.Min(v, 1f - v));
            float joint = Mathf.Clamp01(1f - distJoint / 0.014f);

            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float n = TileFbm(u, v, 8, 4, 91);
                float fine = TileNoise(u, v, 64, 64, 107);

                // Subtle fluted ridges running along the kerb (u direction)
                float flute = Mathf.Sin(v * Mathf.PI * 16f) * 0.5f + 0.5f;

                Color c = isRed ? paintRed : paintWhite;
                // Concrete wear along inner edge & top ridges
                float wear = Mathf.Clamp01((n - 0.52f) * 2.2f) * (u < 0.35f ? 0.55f : 0.25f);
                c = Color.Lerp(c, rawConcrete, wear);

                // Dark tyre scrub marks near the inner lip (u ~ 0.12 - 0.55)
                float scrubBand = Mathf.Exp(-Mathf.Pow((u - 0.30f) / 0.18f, 2f));
                float scrub = Mathf.Clamp01(scrubBand * Mathf.Clamp01((n - 0.40f) * 2.5f) * 0.65f);
                c = Color.Lerp(c, rubberScuff, scrub);

                // Darken concrete expansion joint between red & white blocks
                c = Color.Lerp(c, new Color(0.18f, 0.18f, 0.18f), joint * 0.85f);
                c *= 0.94f + (fine - 0.5f) * 0.12f;
                c.a = 1f;

                int idx = y * w + x;
                col[idx] = c;
                ht[idx] = fine * 0.35f + flute * 0.22f - joint * 0.7f;
            }
        }

        var tAlb = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseCurbStripes.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/PulseCurb_N.png", ht, w, h, 3.0f);
    }

    // -------------------------------------------------------------------------
    // 3. Raked Pulse Gravel Trap (Albedo + Normal)
    // -------------------------------------------------------------------------
    public static void GravelTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 512;
        var col = new Color[sz * sz];
        var ht = new float[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;

                // Parallel raked furrows running along the track direction (v), spaced across u
                float macro = TileFbm(u, v, 4, 3, 201);
                float furrowPhase = u * 14f * Mathf.PI * 2f + (macro - 0.5f) * 1.4f;
                float furrow = Mathf.Sin(furrowPhase) * 0.5f + 0.5f;

                float pebbleA = TileNoise(u, v, 96, 96, 211);
                float pebbleB = TileNoise(u, v, 192, 192, 223);
                float pebble = pebbleA * 0.6f + pebbleB * 0.4f;

                // Natural river-gravel palette: warm grey-beige stones with darker troughs
                float shade = 0.72f + furrow * 0.28f;
                float tone = (0.48f + (pebble - 0.5f) * 0.28f + (macro - 0.5f) * 0.10f) * shade;
                float r = Mathf.Clamp01(tone * 1.08f);
                float g = Mathf.Clamp01(tone * 1.00f);
                float b = Mathf.Clamp01(tone * 0.86f);

                int idx = y * sz + x;
                col[idx] = new Color(r, g, b, 1f);
                ht[idx] = furrow * 0.65f + pebble * 0.35f;
            }
        }

        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseGravel.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/PulseGravel_N.png", ht, sz, sz, 4.5f);
    }

    // -------------------------------------------------------------------------
    // 4. Natural Organic Circuit Turf / Grass (Albedo + Normal)
    // -------------------------------------------------------------------------
    public static void GrassTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 512;
        var col = new Color[sz * sz];
        var ht = new float[sz * sz];

        Color lushGrass = new Color(0.20f, 0.31f, 0.13f);
        Color dryGrass = new Color(0.32f, 0.34f, 0.17f);
        Color deepClover = new Color(0.14f, 0.24f, 0.10f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float macro = TileFbm(u, v, 4, 4, 307);
                float med = TileFbm(u, v, 16, 3, 313);
                float blade = TileNoise(u, v, 128, 128, 331);
                float micro = Hash2(x, y, 347);

                Color c = Color.Lerp(deepClover, lushGrass, Mathf.Clamp01(macro * 1.3f - 0.15f));
                c = Color.Lerp(c, dryGrass, Mathf.Clamp01((med - 0.55f) * 2.1f));
                float bVar = (blade - 0.5f) * 0.12f + (micro - 0.5f) * 0.06f;
                c.r = Mathf.Clamp01(c.r + bVar * 0.7f);
                c.g = Mathf.Clamp01(c.g + bVar);
                c.b = Mathf.Clamp01(c.b + bVar * 0.5f);
                c.a = 1f;

                int idx = y * sz + x;
                col[idx] = c;
                ht[idx] = blade * 0.6f + med * 0.25f + micro * 0.15f;
            }
        }

        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseGrass.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/PulseGrass_N.png", ht, sz, sz, 2.2f);
    }

    // -------------------------------------------------------------------------
    // 5. Pulse Green Astroturf Verge (behind kerbs)
    // -------------------------------------------------------------------------
    public static Texture2D AstroturfTexture(string path)
    {
        const int sz = 256;
        var col = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float n = TileFbm(u, v, 16, 3, 401);
                float fine = Hash2(x, y, 409);
                float dirt = Mathf.Exp(-u * 6f) * 0.25f * n;
                Color baseCol = new Color(0.11f, 0.34f, 0.15f);
                Color worn = new Color(0.24f, 0.27f, 0.17f);
                Color c = Color.Lerp(baseCol, worn, dirt);
                float d = (n - 0.5f) * 0.06f + (fine - 0.5f) * 0.05f;
                col[y * sz + x] = new Color(Mathf.Clamp01(c.r + d * 0.6f), Mathf.Clamp01(c.g + d), Mathf.Clamp01(c.b + d * 0.6f), 1f);
            }
        }
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        t.SetPixels(col);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true);
    }

    // -------------------------------------------------------------------------
    // 6. Pulse Abrasive High-Grip Runoff Stripes (blue/red/asphalt)
    // -------------------------------------------------------------------------
    public static Texture2D AbrasiveRunoffTexture(string path)
    {
        const int sz = 256;
        var col = new Color[sz * sz];
        Color asphalt = new Color(0.20f, 0.21f, 0.23f);
        Color pulseBlue = new Color(0.12f, 0.29f, 0.54f);
        Color pulseRed = new Color(0.68f, 0.13f, 0.13f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float grain = TileFbm(u, v, 24, 3, 457) - 0.5f;
                // Diagonal high-grip stripes running outward
                float diag = Mathf.Repeat((u * 2.5f + v * 1.0f), 1f);
                Color c;
                if (u < 0.18f)
                    c = asphalt;
                else if (diag < 0.45f)
                    c = pulseBlue;
                else if (diag < 0.55f)
                    c = asphalt;
                else if (u > 0.72f && diag < 0.90f)
                    c = pulseRed;
                else
                    c = pulseBlue * 0.85f;

                c.r = Mathf.Clamp01(c.r + grain * 0.08f);
                c.g = Mathf.Clamp01(c.g + grain * 0.08f);
                c.b = Mathf.Clamp01(c.b + grain * 0.08f);
                c.a = 1f;
                col[y * sz + x] = c;
            }
        }
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        t.SetPixels(col);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true);
    }

    // -------------------------------------------------------------------------
    // 7. Cast-Concrete Pulse Retaining Barrier with Armco Rail + Weathering
    //    UV: u=0 inner bottom -> u=0.50 inner top -> u=0.65 outer top -> u=1 outer bottom
    // -------------------------------------------------------------------------
    public static void BarrierTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int w = 512, h = 256;
        var col = new Color[w * h];
        var ht = new float[w * h];

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h;
            // Concrete panel joint every 0.25 along V (every ~2 m)
            float pv = Mathf.Repeat(v * 2f, 1f);
            float panelJoint = (pv < 0.015f || pv > 0.985f) ? 1f : 0f;

            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float n = TileFbm(u, v, 8, 4, 503);
                float fine = TileNoise(u, v, 64, 64, 521);

                // Base weathered precast concrete
                float cTone = 0.62f + (n - 0.5f) * 0.14f + (fine - 0.5f) * 0.05f;
                Color c = new Color(cTone, cTone * 0.995f, cTone * 0.975f);
                float heightVal = fine * 0.25f + n * 0.15f - panelJoint * 0.65f;

                // Inner face (u: 0 -> 0.50): realistic Pulse concrete wall with subtle red/white top trim & tyre scuffs
                if (u < 0.50f)
                {
                    float f = u / 0.50f; // 0 = bottom, 1 = top of inner face
                    // Dirt / rain splash near base
                    float grime = Mathf.Clamp01(1f - f / 0.28f) * (0.45f + 0.35f * n);
                    c = Color.Lerp(c, new Color(0.28f, 0.27f, 0.25f), grime * 0.65f);

                    // Subtle tyre-rub marks mid-height
                    float rub = Mathf.Exp(-Mathf.Pow((f - 0.42f) / 0.14f, 2f)) * Mathf.Clamp01((n - 0.54f) * 3.0f);
                    c = Color.Lerp(c, new Color(0.16f, 0.16f, 0.17f), rub * 0.55f);

                    // Crisp Pulse top safety band (red/white alternating blocks along top 16% of wall)
                    if (f > 0.82f && f < 0.97f)
                    {
                        bool red = v < 0.5f;
                        Color stripe = red ? new Color(0.76f, 0.11f, 0.10f) : new Color(0.90f, 0.90f, 0.88f);
                        c = Color.Lerp(stripe, c, 0.12f + (fine - 0.5f) * 0.08f);
                    }
                    // Subtle dark shadow groove below top band
                    if (Mathf.Abs(f - 0.82f) < 0.015f)
                    {
                        c *= 0.72f;
                        heightVal -= 0.35f;
                    }
                }
                else
                {
                    // Top & outer concrete face slightly weathered darker
                    c *= 0.88f;
                }

                // Vertical panel seams
                c = Color.Lerp(c, new Color(0.24f, 0.24f, 0.24f), panelJoint * 0.65f);
                c.a = 1f;

                int idx = y * w + x;
                col[idx] = c;
                ht[idx] = heightVal;
            }
        }

        var tAlb = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseBarrierStripes.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/PulseBarrier_N.png", ht, w, h, 3.2f);
    }

    // -------------------------------------------------------------------------
    // 8. Architectural Weathered Concrete (for Pit Building & Grandstands)
    // -------------------------------------------------------------------------
    public static void ConcreteTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 256;
        var col = new Color[sz * sz];
        var ht = new float[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            float seamY = (Mathf.Repeat(v * 4f, 1f) < 0.02f) ? 1f : 0f;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float seamX = (Mathf.Repeat(u * 2f, 1f) < 0.015f) ? 1f : 0f;
                float seam = Mathf.Max(seamX, seamY);
                float n = TileFbm(u, v, 8, 4, 601);
                float fine = TileNoise(u, v, 64, 64, 617);
                float tone = 0.68f + (n - 0.5f) * 0.14f + (fine - 0.5f) * 0.05f - seam * 0.18f;
                int idx = y * sz + x;
                col[idx] = new Color(tone, tone * 0.995f, tone * 0.985f, 1f);
                ht[idx] = fine * 0.3f + n * 0.2f - seam * 0.6f;
            }
        }
        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseConcrete.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/PulseConcrete_N.png", ht, sz, sz, 2.5f);
    }

    // -------------------------------------------------------------------------
    // 9. Stacked Rubber Tyre Barrier (Albedo + Normal)
    // -------------------------------------------------------------------------
    public static void TyreWallTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 256;
        var col = new Color[sz * sz];
        var ht = new float[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            // 3 stacked horizontal tyres across height (v)
            float stack = Mathf.Sin(v * Mathf.PI * 6f);
            float groove = Mathf.Pow(Mathf.Abs(stack), 0.55f);
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float column = Mathf.Sin(u * Mathf.PI * 4f) * 0.5f + 0.5f;
                float n = TileNoise(u, v, 64, 64, 701);
                float shade = 0.075f + groove * column * 0.065f + (n - 0.5f) * 0.02f;
                int idx = y * sz + x;
                col[idx] = new Color(shade, shade, shade + 0.005f, 1f);
                ht[idx] = groove * 0.6f + column * 0.3f + n * 0.1f;
            }
        }
        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/PulseTyreWall.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/PulseTyreWall_N.png", ht, sz, sz, 4.0f);
    }

    // -------------------------------------------------------------------------
    // 10. Wire Diamond-Mesh Debris Catch Fence (Alpha-Clipped)
    // -------------------------------------------------------------------------
    public static Texture2D CatchFenceTexture(string path)
    {
        const int sz = 256;
        var col = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            // 3 strong horizontal steel tension cables
            bool cable = Mathf.Abs(v - 0.25f) < 0.018f || Mathf.Abs(v - 0.55f) < 0.018f || Mathf.Abs(v - 0.85f) < 0.018f;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float d1 = Mathf.Abs(Mathf.Repeat((u + v) * 14f, 1f) - 0.5f);
                float d2 = Mathf.Abs(Mathf.Repeat((u - v + 2f) * 14f, 1f) - 0.5f);
                bool wire = d1 < 0.07f || d2 < 0.07f;

                if (cable)
                    col[y * sz + x] = new Color(0.28f, 0.30f, 0.33f, 1f);
                else if (wire)
                    col[y * sz + x] = new Color(0.22f, 0.24f, 0.26f, 0.92f);
                else
                    col[y * sz + x] = new Color(0f, 0f, 0f, 0f);
            }
        }
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        t.SetPixels(col);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Bilinear, true);
    }

    // -------------------------------------------------------------------------
    // 11. Trackside Motorsport Perimeter Banner Texture
    // -------------------------------------------------------------------------
    public static Texture2D SponsorBannerTexture(string path)
    {
        const int w = 512, h = 128;
        var col = new Color[w * h];
        Color navy = new Color(0.08f, 0.11f, 0.18f);
        Color crimson = new Color(0.78f, 0.10f, 0.11f);
        Color white = new Color(0.93f, 0.93f, 0.92f);
        Color gold = new Color(0.90f, 0.72f, 0.12f);

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h;
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                Color c;
                if (u < 0.5f)
                {
                    // Panel 1: Dark motorsport navy with crimson diagonal slash & white stripe
                    c = navy;
                    if (v < 0.12f || v > 0.88f) c = crimson;
                    float slash = (u * 2f) - v * 0.28f;
                    if (slash > 0.72f && slash < 0.82f) c = crimson;
                    if (slash > 0.84f && slash < 0.89f) c = white;
                }
                else
                {
                    // Panel 2: Crisp white panel with dark racing stripe & gold accent
                    c = white;
                    if (v < 0.12f) c = navy;
                    if (v > 0.86f) c = gold;
                    float slash = ((u - 0.5f) * 2f) - v * 0.25f;
                    if (slash > 0.76f && slash < 0.86f) c = navy;
                }
                // Subtle panel border
                if (x < 3 || x > w - 4 || Mathf.Abs(x - w / 2) < 2) c *= 0.35f;
                c.a = 1f;
                col[y * w + x] = c;
            }
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(col);
        DrawString(t, "PULSE GP", 32, 34, 6, white);
        DrawString(t, "APEX GT", 290, 34, 6, navy);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true);
    }

    // -------------------------------------------------------------------------
    // 12. Real Numbered Pulse Braking Distance Boards (150, 100, 50)
    // -------------------------------------------------------------------------
    public static Texture2D BrakingBoardTexture(string path, string label)
    {
        const int w = 256, h = 160;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color bg = new Color(0.94f, 0.94f, 0.92f);
        Color border = new Color(0.08f, 0.08f, 0.09f);
        Color red = new Color(0.80f, 0.10f, 0.10f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool frame = x < 8 || x >= w - 8 || y < 8 || y >= h - 8;
                bool topBar = y >= h - 22 && y < h - 8 && x >= 8 && x < w - 8;
                t.SetPixel(x, y, frame ? border : (topBar ? red : bg));
            }
        }

        int scale = label.Length >= 3 ? 10 : 12;
        int charW = 5 * scale;
        int gap = scale;
        int totalW = label.Length * charW + (label.Length - 1) * gap;
        int startX = (w - totalW) / 2;
        int startY = (h - 22 - 7 * scale) / 2 + 4;
        DrawString(t, label, startX, startY, scale, border);

        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true, wrap: TextureWrapMode.Clamp);
    }

    // -------------------------------------------------------------------------
    // 13. Pulse Checkered Start/Finish Pattern (weathered, crisp)
    // -------------------------------------------------------------------------
    public static Texture2D CheckeredTexture(string path)
    {
        const int w = 256, h = 64;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            int cy = y / (h / 2);
            for (int x = 0; x < w; x++)
            {
                int cx = x / (w / 8);
                float n = TileNoise(x / (float)w, y / (float)h, 32, 8, 809);
                bool white = ((cx + cy) & 1) == 0;
                float v = white ? (0.90f - n * 0.08f) : (0.10f + n * 0.05f);
                t.SetPixel(x, y, new Color(v, v, v, 1f));
            }
        }
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true);
    }

    // -------------------------------------------------------------------------
    // 14. Rubbered-In Racing Line & Braking Skid Overlay (Transparent)
    // -------------------------------------------------------------------------
    public static Texture2D RacingLineTexture(string path)
    {
        const int w = 128, h = 128;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)h;
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                float n = TileFbm(u, v, 8, 3, 919);
                // Dual tyre tracks with soft feathered outer edges
                float left = Mathf.Exp(-Mathf.Pow((u - 0.32f) / 0.17f, 2f));
                float right = Mathf.Exp(-Mathf.Pow((u - 0.68f) / 0.17f, 2f));
                float alpha = Mathf.Clamp01((left + right) * (0.32f + 0.18f * n));
                t.SetPixel(x, y, new Color(0.05f, 0.05f, 0.06f, alpha));
            }
        }
        t.Apply();
        return SaveTexture(path, t, FilterMode.Bilinear, true, wrap: TextureWrapMode.Repeat);
    }

    // Minimal 5×7 pixel bitmap font for crisp signage (braking boards & banners)
    static void DrawString(Texture2D tex, string text, int x0, int y0, int scale, Color c)
    {
        int cx = x0;
        foreach (char ch in text)
        {
            string[] g = Glyph(ch);
            for (int row = 0; row < 7; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    if (g[row][col] != '#') continue;
                    int pyBase = y0 + (6 - row) * scale;
                    int pxBase = cx + col * scale;
                    for (int dy = 0; dy < scale; dy++)
                        for (int dx = 0; dx < scale; dx++)
                        {
                            int px = pxBase + dx, py = pyBase + dy;
                            if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                                tex.SetPixel(px, py, c);
                        }
                }
            }
            cx += 6 * scale;
        }
    }

    static string[] Glyph(char ch) => ch switch
    {
        '0' => new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." },
        '1' => new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
        '5' => new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
        'A' => new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
        'E' => new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
        'G' => new[] { ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".###." },
        'L' => new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
        'P' => new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
        'S' => new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
        'T' => new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
        'U' => new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        'X' => new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
        _   => new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." },
    };

    // -------------------------------------------------------------------------
    // 15. Stratified Coastal Cliff Rock (Albedo + Normal) for Pulse Ridge
    // -------------------------------------------------------------------------
    public static void CliffRockTextures(string folder, out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 512;
        var col = new Color[sz * sz];
        var ht = new float[sz * sz];

        Color slate = new Color(0.24f, 0.23f, 0.25f);
        Color warmRock = new Color(0.46f, 0.34f, 0.26f);
        Color crevice = new Color(0.11f, 0.10f, 0.11f);
        Color lichen = new Color(0.24f, 0.30f, 0.18f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float macro = TileFbm(u, v, 4, 4, 941);
                float med = TileFbm(u, v, 14, 3, 953);
                float fine = TileNoise(u, v, 96, 96, 967);

                // Horizontal sedimentary cliff strata warped by noise
                float strata = Mathf.Sin((v * 11f + macro * 1.4f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                float crack = Mathf.Pow(Mathf.Abs(Mathf.Sin((u * 6f + med * 1.8f) * Mathf.PI)), 10f);

                Color c = Color.Lerp(slate, warmRock, Mathf.Clamp01(strata * 0.78f + (macro - 0.45f) * 0.6f));
                c = Color.Lerp(c, crevice, Mathf.Clamp01((1f - strata) * 0.42f + (1f - crack) * 0.35f));
                c = Color.Lerp(c, lichen, Mathf.Clamp01((med - 0.68f) * 2.4f) * 0.45f);
                c *= 0.90f + (fine - 0.5f) * 0.22f;
                c.a = 1f;

                int idx = y * sz + x;
                col[idx] = c;
                ht[idx] = strata * 0.55f + med * 0.28f + fine * 0.17f - (1f - crack) * 0.40f;
            }
        }

        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/CliffRock.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/CliffRock_N.png", ht, sz, sz, 4.8f);
    }

    // -------------------------------------------------------------------------
    // 16. Stunt Ramp Deck with Blazing Cyan PULSE Launch Chevrons
    // -------------------------------------------------------------------------
    public static Texture2D StuntRampTexture(string path)
    {
        const int sz = 256;
        var col = new Color[sz * sz];
        Color deck = new Color(0.11f, 0.13f, 0.17f);
        Color cyan = new Color(0.16f, 0.90f, 1.00f);
        Color edge = new Color(0.95f, 0.24f, 0.16f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float fine = TileNoise(u, v, 64, 64, 991);
                Color c = deck * (0.92f + (fine - 0.5f) * 0.12f);

                // Side warning rails
                if (u < 0.08f || u > 0.92f)
                    c = Mathf.Repeat(v * 6f, 1f) < 0.5f ? edge : new Color(0.92f, 0.92f, 0.90f);
                else
                {
                    // Forward-pointing cyan PULSE chevrons (pointy tip toward higher v = launch lip)
                    float distCenter = Mathf.Abs(u - 0.5f);
                    float chev = Mathf.Repeat(v * 4f + distCenter * 1.6f, 1f);
                    if (chev > 0.62f && chev < 0.86f)
                        c = cyan;
                }
                c.a = 1f;
                col[y * sz + x] = c;
            }
        }
        var t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        t.SetPixels(col);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true);
    }

    // -------------------------------------------------------------------------
    // 17. Wet Reflective Midnight City Asphalt (Albedo + Normal + Metallic/Smoothness)
    // -------------------------------------------------------------------------
    public static void CityAsphaltTextures(string folder, out Texture2D albedo, out Texture2D normal, out Texture2D msMap)
    {
        const int sz = 512;
        var col = new Color[sz * sz];
        var ms = new Color[sz * sz];
        var h = new float[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)sz;
            for (int x = 0; x < sz; x++)
            {
                float u = x / (float)sz;
                float macro = TileFbm(u, v, 4, 4, 1103);
                float puddle = Mathf.SmoothStep(0.46f, 0.72f, TileFbm(u, v, 3, 3, 1117));
                float fine = TileNoise(u, v, 128, 128, 1129);
                float speck = Hash2(x, y, 1151);

                float baseTone = 0.085f + (macro - 0.5f) * 0.025f + (fine - 0.5f) * 0.018f - puddle * 0.032f;
                int idx = y * sz + x;
                col[idx] = new Color(Mathf.Clamp01(baseTone), Mathf.Clamp01(baseTone + 0.004f), Mathf.Clamp01(baseTone + 0.012f), 1f);
                h[idx] = (fine * 0.65f + speck * 0.35f) * (1f - puddle * 0.75f);

                float smooth = Mathf.Clamp01(0.48f + puddle * 0.38f + (macro - 0.5f) * 0.08f);
                ms[idx] = new Color(0.05f, 0.05f, 0.05f, smooth);
            }
        }

        var tAlb = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tAlb.SetPixels(col);
        tAlb.Apply();
        albedo = SaveTexture($"{folder}/CityWetAsphalt.png", tAlb, FilterMode.Trilinear, true);
        normal = NormalFromHeight($"{folder}/CityWetAsphalt_N.png", h, sz, sz, 1.5f);

        var tMs = new Texture2D(sz, sz, TextureFormat.RGBA32, false, true);
        tMs.SetPixels(ms);
        tMs.Apply();
        msMap = SaveTexture($"{folder}/CityWetAsphalt_MS.png", tMs, FilterMode.Trilinear, true, linear: true);
    }

    // -------------------------------------------------------------------------
    // 18. Illuminated Midnight Skyscraper Glass Curtain-Wall Texture
    // -------------------------------------------------------------------------
    public static Texture2D SkyscraperFacadeTexture(string path, int seed, Color accentTint)
    {
        const int w = 256, h = 512;
        var col = new Color[w * h];
        Color frame = new Color(0.035f, 0.042f, 0.065f);
        Color darkGlass = new Color(0.05f, 0.065f, 0.11f);
        Color warmLight = new Color(1.00f, 0.84f, 0.56f);
        Color coolLight = new Color(0.74f, 0.90f, 1.00f);

        const int cols = 8;
        const int rows = 16;
        int cellW = w / cols;
        int cellH = h / rows;

        for (int y = 0; y < h; y++)
        {
            int r = y / cellH;
            int ly = y % cellH;
            bool spandrel = ly < 4 || ly >= cellH - 5;
            for (int x = 0; x < w; x++)
            {
                int c = x / cellW;
                int lx = x % cellW;
                bool mullion = lx < 3 || lx >= cellW - 3;

                if (spandrel || mullion)
                {
                    col[y * w + x] = frame;
                    continue;
                }

                float rnd = Hash2(c, r, seed);
                float floorLit = Hash2(r, 7, seed + 19);
                bool lit = rnd < (floorLit > 0.45f ? 0.52f : 0.22f);
                if (!lit)
                {
                    col[y * w + x] = darkGlass;
                }
                else
                {
                    float grad = Mathf.Lerp(0.75f, 1.0f, ly / (float)cellH);
                    Color winCol = rnd < 0.22f ? warmLight : (rnd < 0.40f ? coolLight : Color.Lerp(coolLight, accentTint, 0.58f));
                    col[y * w + x] = winCol * grad;
                }
            }
        }

        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(col);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true);
    }

    // -------------------------------------------------------------------------
    // 19. Glowing Neon City Billboard Texture
    // -------------------------------------------------------------------------
    public static Texture2D NeonBillboardTexture(string path, string label, Color bgCol, Color glowCol)
    {
        const int w = 256, h = 128;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool border = x < 6 || x >= w - 6 || y < 6 || y >= h - 6;
                bool scan = (y % 4 == 0);
                Color c = border ? glowCol : (scan ? bgCol * 0.85f : bgCol);
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
        }
        int scale = label.Length <= 4 ? 8 : 6;
        int totalW = label.Length * 6 * scale - scale;
        int sx = Mathf.Max(12, (w - totalW) / 2);
        int sy = (h - 7 * scale) / 2;
        DrawString(t, label, sx, sy, scale, glowCol);
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true, wrap: TextureWrapMode.Clamp);
    }

    // -------------------------------------------------------------------------
    // 20. Pulse Street Translucent Hollow Neon-Outlined Chevron Barrier Texture
    // -------------------------------------------------------------------------
    static float DistToSegment2D(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-6f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return Vector2.Distance(p, a + ab * t);
    }

    public static Texture2D PulseHoloArrowTexture(string path, Color glowCol)
    {
        const int w = 256, h = 256;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);

        // Closed hollow '>' chevron vertices in (u, yv) half-space (yv = |v - 0.5| * 2)
        Vector2 leadTip = new Vector2(0.84f, 0.00f);
        Vector2 leadEnd = new Vector2(0.42f, 0.78f);
        Vector2 trailTip = new Vector2(0.56f, 0.00f);
        Vector2 trailEnd = new Vector2(0.14f, 0.78f);

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            float yv = Mathf.Abs(v - 0.5f) * 2f;
            float scanline = (y % 4 == 0) ? 0.90f : 1.0f;

            // Thin glowing top & bottom horizontal barrier edge lines
            float hBorder = Mathf.Clamp01(1f - Mathf.Min(v, 1f - v) / 0.018f) * 0.72f;

            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w;
                Vector2 p = new Vector2(u, yv);

                // Exact distance to the hollow '>' neon outline (outer edge, inner edge, top/bottom caps)
                float dLead = DistToSegment2D(p, leadTip, leadEnd);
                float dTrail = DistToSegment2D(p, trailTip, trailEnd);
                float dCap = DistToSegment2D(p, trailEnd, leadEnd);
                float dEdge = Mathf.Min(dLead, Mathf.Min(dTrail, dCap));

                // White-hot neon tube core + rich glowing outer/inner bloom halo (interior stays hollow!)
                float core = 1f - Mathf.SmoothStep(0.012f, 0.032f, dEdge);
                float halo = Mathf.Exp(-dEdge * 18f) * 0.78f;

                // Subtle vertical holographic panel seam between each chevron
                float vBorder = Mathf.Clamp01(1f - Mathf.Min(u, 1f - u) / 0.012f) * 0.52f;

                // Subtle translucent tinted screen field so buildings & road remain visible behind it
                float field = 0.085f * (1f - 0.35f * yv);

                float alpha = Mathf.Clamp01((core * 0.98f + halo * 0.72f + hBorder + vBorder + field) * scanline);
                Color c = Color.Lerp(glowCol, Color.white, Mathf.Clamp01(core * 0.78f));
                c.a = alpha;
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return SaveTexture(path, t, FilterMode.Trilinear, true, wrap: TextureWrapMode.Repeat);
    }

    public static void WriteReport(string fileName, string text)
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, fileName), text);
    }
}
