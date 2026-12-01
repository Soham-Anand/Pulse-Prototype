using UnityEngine;
using UnityEngine.Rendering;

// Authentic NFSU2 / NFS Heat multi-layer car underglow:
//  - Physically modeled 4-tube optical light spill texture (Left/Right sills, Front lip, Rear diffuser)
//    with recessed chassis shadow core, 4 wheel-well cutouts, wet-asphalt micro-grain, and pure Gaussian edge falloff (zero rectangular edges!)
//  - Dual-layer ground projection: tight white-cored hot neon spill + wide soft atmospheric asphalt wash
//  - 4 recessed cylindrical neon tubes tucked beneath the sills, front splitter, and rear diffuser
//  - Real-time URP under-chassis PointLights illuminating tires, calipers, wet asphalt, and curbs
public class CarUnderglow : MonoBehaviour
{
    public bool isAiCar = false;

    private CarController car;
    private TrackPath trackPath;
    private CinematicCamera cinematicCam;

    private GameObject rootObj;
    private Light lightFront;
    private Light lightRear;

    private Transform hotPoolTransform;
    private Transform widePoolTransform;
    private Material hotPoolMat;
    private Material widePoolMat;
    private Material tubeMat;

    private Color baseColor = new Color(0.04f, 0.90f, 1.00f, 1f);
    private bool glowEnabled = true;
    private bool built = false;

    private static Texture2D cachedHotSpillTex;
    private static Texture2D cachedWideWashTex;

    public bool IsEnabled => glowEnabled;
    public Color GlowColor => baseColor;

    void Awake()
    {
        car = GetComponent<CarController>();
        EnsureBuilt();
    }

    void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        trackPath = Object.FindAnyObjectByType<TrackPath>();
        cinematicCam = Object.FindAnyObjectByType<CinematicCamera>();
        EnsureBuilt();
        ApplyVisualState(0f);
    }

    public void SetUnderglow(Color color, bool enabled)
    {
        baseColor = new Color(color.r, color.g, color.b, 1f);
        glowEnabled = enabled;
        EnsureBuilt();
        if (rootObj != null) rootObj.SetActive(glowEnabled);
        ApplyVisualState(0f);
    }

    void EnsureBuilt()
    {
        if (built) return;
        built = true;

        var old = transform.Find("Pulse_Underglow");
        if (old != null) Destroy(old.gameObject);

        rootObj = new GameObject("Pulse_Underglow");
        rootObj.transform.SetParent(transform, false);
        rootObj.transform.localPosition = Vector3.zero;
        rootObj.transform.localRotation = Quaternion.identity;

        // 1. Real-time URP PointLights tucked low beneath the chassis (illuminates wet asphalt, tires & calipers)
        if (isAiCar)
        {
            lightFront = CreateUnderLight("UnderglowLight_Center", new Vector3(0f, 0.24f, 0f), 4.8f);
        }
        else
        {
            lightFront = CreateUnderLight("UnderglowLight_Front", new Vector3(0f, 0.24f,  1.10f), 6.2f);
            lightRear  = CreateUnderLight("UnderglowLight_Rear",  new Vector3(0f, 0.24f, -1.10f), 6.2f);
        }

        // 2. Dual-layer ground-projected optical neon spill (tight 4-tube hot spill + wide soft Gaussian wash)
        widePoolMat = PulseVFXShaders.CreateParticleMaterial(GetWideWashTexture(), baseColor, additive: true);
        widePoolTransform = CreatePoolQuad("UnderglowWideWash", new Vector3(5.20f, 7.60f, 1f), widePoolMat);

        hotPoolMat = PulseVFXShaders.CreateParticleMaterial(GetHotSpillTexture(), baseColor, additive: true);
        hotPoolTransform = CreatePoolQuad("UnderglowHotSpill", new Vector3(3.15f, 5.45f, 1f), hotPoolMat);

        // 3. Four recessed cylindrical neon tubes (left sill, right sill, front splitter, rear diffuser)
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        tubeMat = new Material(lit) { name = "UnderglowTube_Inst" };
        if (tubeMat.HasProperty("_Metallic")) tubeMat.SetFloat("_Metallic", 0.05f);
        if (tubeMat.HasProperty("_Smoothness")) tubeMat.SetFloat("_Smoothness", 0.95f);

        CreateNeonTube("NeonTube_Left",  new Vector3(-0.84f, 0.17f,  0.00f), new Vector3(0.036f, 1.12f, 0.036f), Quaternion.Euler(90f, 0f, 0f));
        CreateNeonTube("NeonTube_Right", new Vector3( 0.84f, 0.17f,  0.00f), new Vector3(0.036f, 1.12f, 0.036f), Quaternion.Euler(90f, 0f, 0f));
        CreateNeonTube("NeonTube_Front", new Vector3( 0.00f, 0.17f,  1.88f), new Vector3(0.034f, 0.62f, 0.034f), Quaternion.Euler(0f, 0f, 90f));
        CreateNeonTube("NeonTube_Rear",  new Vector3( 0.00f, 0.18f, -1.86f), new Vector3(0.034f, 0.62f, 0.034f), Quaternion.Euler(0f, 0f, 90f));

        rootObj.SetActive(glowEnabled);
    }

    Transform CreatePoolQuad(string name, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(rootObj.transform, false);
        go.transform.localPosition = new Vector3(0f, 0.045f, 0f);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    Light CreateUnderLight(string name, Vector3 localPos, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(rootObj.transform, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = baseColor;
        l.range = range;
        l.intensity = 5.0f;
        l.shadows = LightShadows.None;
        return l;
    }

    void CreateNeonTube(string name, Vector3 localPos, Vector3 scale, Quaternion rot)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(rootObj.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = tubeMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void LateUpdate()
    {
        if (!glowEnabled || rootObj == null) return;
        ApplyVisualState(Time.unscaledTime);
    }

    void ApplyVisualState(float t)
    {
        if (!glowEnabled || rootObj == null) return;

        bool isNight = trackPath != null && trackPath.isNightTrack;
        bool inShowroom = cinematicCam != null && cinematicCam.IsShowroomActive;
        bool isNitro = car != null && car.IsNitroActive;
        float speedNorm = car != null ? Mathf.Clamp01(car.SpeedKmh / 240f) : 0f;

        // Ground-hug both spill layers to road slope and smoothly fade when airborne off stunt ramps
        float airFade = 1f;
        Vector3 origin = transform.position + transform.up * 0.45f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.2f, ~0, QueryTriggerInteraction.Ignore))
        {
            float clearance = Mathf.Max(0f, hit.distance - 0.45f);
            airFade = Mathf.Clamp01(1f - clearance / 2.2f);
            Vector3 projFwd = Vector3.ProjectOnPlane(transform.forward, hit.normal);
            Quaternion groundRot = projFwd.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(projFwd.normalized, hit.normal) * Quaternion.Euler(90f, 0f, 0f)
                : transform.rotation * Quaternion.Euler(90f, 0f, 0f);

            if (widePoolTransform != null)
            {
                widePoolTransform.position = hit.point + hit.normal * 0.032f;
                widePoolTransform.rotation = groundRot;
            }
            if (hotPoolTransform != null)
            {
                hotPoolTransform.position = hit.point + hit.normal * 0.044f;
                hotPoolTransform.rotation = groundRot;
            }
        }
        else
        {
            airFade = 0.06f;
            if (widePoolTransform != null)
            {
                widePoolTransform.localPosition = new Vector3(0f, 0.032f, 0f);
                widePoolTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            if (hotPoolTransform != null)
            {
                hotPoolTransform.localPosition = new Vector3(0f, 0.044f, 0f);
                hotPoolTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        // Organic showroom breathe + crisp Nitrous surge
        float breathe = inShowroom ? (0.92f + 0.08f * Mathf.Sin(t * 2.2f))
                      : (isNitro ? (1.38f + 0.16f * Mathf.Sin(t * 22f)) : (0.96f + 0.04f * Mathf.Sin(t * 4.2f) + 0.12f * speedNorm));

        float envLight = isNight ? 1.05f : (inShowroom ? 0.90f : 0.62f);
        float envHot   = isNight ? 0.88f : (inShowroom ? 0.78f : 0.46f);
        float envWide  = isNight ? 0.44f : (inShowroom ? 0.36f : 0.20f);
        if (isAiCar)
        {
            envLight *= isNight ? 0.72f : 0.38f;
            envHot   *= isNight ? 0.80f : 0.42f;
            envWide  *= isNight ? 0.65f : 0.30f;
        }

        Color activeCol = isNitro ? Color.Lerp(baseColor, new Color(0.35f, 0.95f, 1.0f), 0.30f) : baseColor;
        Color hotCoreCol = Color.Lerp(activeCol, Color.white, 0.24f);
        float lightIntensity = 6.2f * envLight * breathe * airFade;

        if (lightFront != null) { lightFront.color = activeCol; lightFront.intensity = lightIntensity; }
        if (lightRear  != null) { lightRear.color  = activeCol; lightRear.intensity  = lightIntensity; }

        if (hotPoolMat != null)
        {
            float a = Mathf.Clamp01(envHot * breathe * airFade);
            Color c = new Color(hotCoreCol.r, hotCoreCol.g, hotCoreCol.b, a);
            if (hotPoolMat.HasProperty("_BaseColor")) hotPoolMat.SetColor("_BaseColor", c);
            if (hotPoolMat.HasProperty("_Color")) hotPoolMat.SetColor("_Color", c);
        }

        if (widePoolMat != null)
        {
            float a = Mathf.Clamp01(envWide * breathe * airFade);
            Color c = new Color(activeCol.r, activeCol.g, activeCol.b, a);
            if (widePoolMat.HasProperty("_BaseColor")) widePoolMat.SetColor("_BaseColor", c);
            if (widePoolMat.HasProperty("_Color")) widePoolMat.SetColor("_Color", c);
        }

        if (tubeMat != null)
        {
            Color tubeTint = Color.Lerp(activeCol, Color.white, 0.58f);
            if (tubeMat.HasProperty("_BaseColor")) tubeMat.SetColor("_BaseColor", tubeTint);
            tubeMat.color = tubeTint;
            if (tubeMat.HasProperty("_EmissionColor"))
            {
                tubeMat.SetColor("_EmissionColor", activeCol * (isNight ? 3.8f : 2.6f) * breathe);
                tubeMat.EnableKeyword("_EMISSION");
            }
        }
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-6f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return Vector2.Distance(p, a + ab * t);
    }

    static float MicroGrain(int x, int y)
    {
        int h = x * 374761393 + y * 668265263;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
    }

    // 256x256 physically-modeled 4-tube optical neon spill (hugs sills/front/rear, dark chassis core, wheel cutouts, zero rectangular edges!)
    static Texture2D GetHotSpillTexture()
    {
        if (cachedHotSpillTex != null) return cachedHotSpillTex;
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color[sz * sz];
        // Four tube segments in [-1, 1] UV space matching Torche Torso sills, front splitter & rear diffuser
        Vector2 lA = new Vector2(-0.48f, -0.44f), lB = new Vector2(-0.48f,  0.44f);
        Vector2 rA = new Vector2( 0.48f, -0.44f), rB = new Vector2( 0.48f,  0.44f);
        Vector2 fA = new Vector2(-0.34f,  0.66f), fB = new Vector2( 0.34f,  0.66f);
        Vector2 bA = new Vector2(-0.34f, -0.66f), bB = new Vector2( 0.34f, -0.66f);

        // Four tire contact patches for realistic wheel shadow cutouts
        Vector2[] wheels =
        {
            new Vector2(-0.52f,  0.48f), new Vector2( 0.52f,  0.48f),
            new Vector2(-0.52f, -0.48f), new Vector2( 0.52f, -0.48f),
        };

        for (int y = 0; y < sz; y++)
        {
            float ny = (y / (float)(sz - 1)) * 2f - 1f;
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                Vector2 p = new Vector2(nx, ny);

                // Inverse-square Gaussian energy summed from all 4 recessed neon tubes
                float dL = DistToSegment(p, lA, lB);
                float dR = DistToSegment(p, rA, rB);
                float dF = DistToSegment(p, fA, fB);
                float dB = DistToSegment(p, bA, bB);

                float eL = Mathf.Exp(-dL * dL * 24f) + 0.38f * Mathf.Exp(-dL * 5.2f);
                float eR = Mathf.Exp(-dR * dR * 24f) + 0.38f * Mathf.Exp(-dR * 5.2f);
                float eF = 0.85f * Mathf.Exp(-dF * dF * 28f) + 0.30f * Mathf.Exp(-dF * 5.6f);
                float eB = 0.85f * Mathf.Exp(-dB * dB * 28f) + 0.30f * Mathf.Exp(-dB * 5.6f);
                float energy = eL + eR + eF + eB;

                // Subtle recessed shadow directly under center floorpan so light reads as spilling OUT from the edges
                float coreDist = Mathf.Sqrt((nx / 0.36f) * (nx / 0.36f) + (ny / 0.52f) * (ny / 0.52f));
                float chassisOcclusion = Mathf.Lerp(0.32f, 1.0f, Mathf.SmoothStep(0.35f, 1.05f, coreDist));

                // Subtle tire contact cutouts so glow wraps naturally around the wheels
                float wheelMask = 1f;
                for (int w = 0; w < 4; w++)
                {
                    float dw = Vector2.Distance(p, wheels[w]);
                    wheelMask *= Mathf.Lerp(0.42f, 1.0f, Mathf.SmoothStep(0.06f, 0.18f, dw));
                }

                // Guaranteed smooth zero-alpha border well before quad edge (eliminates any rectangle outline!)
                float radEdge = Mathf.Sqrt(nx * nx + ny * ny);
                float borderFade = 1f - Mathf.SmoothStep(0.62f, 0.98f, Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny)));
                float cornerFade = 1f - Mathf.SmoothStep(0.82f, 1.18f, radEdge);

                // Subtle wet-asphalt micro-grain sparkle
                float grain = 0.90f + 0.20f * MicroGrain(x, y);

                float alpha = Mathf.Clamp01(energy * chassisOcclusion * wheelMask * borderFade * cornerFade * grain * 0.72f);
                // White-hot intensity boost right along the tube rim
                float whiten = Mathf.Clamp01((energy - 0.85f) * 0.65f);
                float rgb = Mathf.Lerp(0.88f, 1.0f, whiten);
                px[y * sz + x] = new Color(rgb, rgb, rgb, alpha);
            }
        }
        tex.SetPixels(px);
        tex.Apply(true);
        cachedHotSpillTex = tex;
        return cachedHotSpillTex;
    }

    // 128x128 ultra-soft pure Gaussian atmospheric asphalt bounce (zero visible edge)
    static Texture2D GetWideWashTexture()
    {
        if (cachedWideWashTex != null) return cachedWideWashTex;
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float ny = (y / (float)(sz - 1)) * 2f - 1f;
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                float r2 = nx * nx + ny * ny;
                float gauss = Mathf.Exp(-r2 * 4.4f);
                float edge = 1f - Mathf.SmoothStep(0.68f, 1.0f, Mathf.Sqrt(r2));
                float a = Mathf.Clamp01(gauss * edge);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply(true);
        cachedWideWashTex = tex;
        return cachedWideWashTex;
    }
}
