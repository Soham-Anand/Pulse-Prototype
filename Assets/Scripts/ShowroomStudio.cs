using UnityEngine;
using UnityEngine.Rendering;

// Minimalist Cool-Blue Architectural Design Studio Showroom:
//  - Symmetrical gallery hall framed by floor-to-ceiling frosted ice-blue-tinted lightbox walls
//    with razor-thin matte charcoal aluminum mullions
//  - Smooth cool slate-blue architectural concrete back wall & ceiling
//  - 5 razor-thin recessed horizontal linear LED light bars across the ceiling (creates clean
//    parallel light streaks across the Torche Torso hood, windshield & roof)
//  - Satin-polished cool steel-blue micro-cement floor reflecting the side lightboxes & car
//  - Real-time 256px ReflectionProbe + balanced cool-blue architectural studio lighting
public class ShowroomStudio : MonoBehaviour
{
    public static readonly Vector3 StudioOrigin = new Vector3(-1200f, 50f, -1200f);

    private GameObject studioRoot;
    private ReflectionProbe studioProbe;
    private bool isActive = false;

    // Saved outdoor environment state to restore when returning to the circuit
    private bool savedFog;
    private FogMode savedFogMode;
    private Color savedFogColor;
    private float savedFogDensity;
    private float savedFogStart;
    private float savedFogEnd;
    private Material savedSkybox;
    private AmbientMode savedAmbientMode;
    private Color savedSkyColor, savedEquatorColor, savedGroundColor;
    private Light outdoorSun;
    private float savedSunIntensity;
    private bool savedSunEnabled;

    // Car sits centered in the architectural gallery facing straight toward the static camera!
    public Vector3 CarSpawnPosition => StudioOrigin + new Vector3(0f, 0.44f, 0.4f);
    public Quaternion CarSpawnRotation => Quaternion.Euler(0f, 180f, 0f);

    public void EnsureBuilt()
    {
        if (studioRoot != null) return;

        studioRoot = new GameObject("Pulse_ShowroomStudio");
        studioRoot.transform.position = StudioOrigin;

        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // --- Cool-Blue Architectural Studio Materials ---
        var floorTex = CreateCoolConcreteFloorTexture();
        var floorMat = MakeMat(litShader, "StudioBlueFloor", Color.white, metallic: 0.14f, smoothness: 0.84f);
        if (floorMat.HasProperty("_BaseMap")) floorMat.SetTexture("_BaseMap", floorTex);
        floorMat.mainTexture = floorTex;

        var slateConcreteMat = MakeMat(litShader, "StudioBlueConcrete", new Color(0.28f, 0.33f, 0.41f), metallic: 0.04f, smoothness: 0.24f);
        var backWallMat = MakeMat(litShader, "StudioBackWall", new Color(0.22f, 0.27f, 0.35f), metallic: 0.04f, smoothness: 0.22f);
        var mullionMat = MakeMat(litShader, "StudioMullion", new Color(0.06f, 0.07f, 0.09f), metallic: 0.72f, smoothness: 0.55f);

        // Cool ice-blue frosted side light-walls & crisp ceiling linear LED strips
        var frostedBlueWallMat = MakeMat(litShader, "StudioFrostedBlueWall",
            new Color(0.86f, 0.94f, 1.00f), metallic: 0f, smoothness: 0.35f,
            emission: new Color(1.95f, 2.30f, 2.85f));
        var ceilingStripMat = MakeMat(litShader, "StudioCeilingLED",
            new Color(0.90f, 0.96f, 1.00f), metallic: 0f, smoothness: 0.2f,
            emission: new Color(2.60f, 3.00f, 3.60f));

        // =========================================================================
        // 1. SYMMETRICAL ARCHITECTURAL HALL ENVELOPE (14.4 m wide x 26 m deep x 5.2 m high)
        // =========================================================================
        // Satin-polished cool blue-grey micro-cement floor
        MakePrim(PrimitiveType.Quad, "StudioFloorVisual", new Vector3(0f, 0.004f, 0f), new Vector3(18f, 30f, 1f), floorMat, keepCollider: false, Quaternion.Euler(90f, 0f, 0f));
        MakePrim(PrimitiveType.Cube, "FloorColliderBase", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 34f), slateConcreteMat, keepCollider: true);

        // Smooth architectural cool-slate ceiling & back/front enclosing walls
        MakePrim(PrimitiveType.Cube, "StudioCeiling",   new Vector3(0f, 5.25f,  0.0f), new Vector3(16.5f, 0.4f, 28f), slateConcreteMat, false);
        MakePrim(PrimitiveType.Cube, "StudioBackWall",  new Vector3(0f, 2.65f, 11.2f), new Vector3(16.5f, 5.5f, 0.5f), backWallMat, false);
        MakePrim(PrimitiveType.Cube, "StudioFrontWall", new Vector3(0f, 2.65f,-12.5f), new Vector3(16.5f, 5.5f, 0.5f), backWallMat, false);

        // Subtle architectural vertical concrete reveal seams on the back wall
        foreach (float bx in new[] { -4.4f, 0f, 4.4f })
            MakePrim(PrimitiveType.Cube, $"BackSeam_{bx}", new Vector3(bx, 2.65f, 10.94f), new Vector3(0.03f, 5.2f, 0.02f), mullionMat, false);

        // =========================================================================
        // 2. FLOOR-TO-CEILING FROSTED BLUE LIGHTBOX SIDE WALLS WITH SLIM BLACK MULLIONS
        // =========================================================================
        const float wallX = 7.25f;
        foreach (float side in new[] { -1f, 1f })
        {
            float sx = side * wallX;
            // Solid outer backing behind the glowing frosted glass panels
            MakePrim(PrimitiveType.Cube, $"SideBacking_{side}", new Vector3(sx + side * 0.35f, 2.6f, 0f), new Vector3(0.3f, 5.4f, 25f), slateConcreteMat, false);

            // Continuous glowing frosted glass light-wall running along both sides of the gallery
            MakePrim(PrimitiveType.Cube, $"FrostedLightWall_{side}", new Vector3(sx, 2.55f, -0.5f), new Vector3(0.08f, 4.75f, 21.6f), frostedBlueWallMat, false);

            // Top & bottom matte-black steel architectural window track frames
            MakePrim(PrimitiveType.Cube, $"WindowTrackBot_{side}", new Vector3(sx - side * 0.06f, 0.12f, -0.5f), new Vector3(0.18f, 0.24f, 22.0f), mullionMat, false);
            MakePrim(PrimitiveType.Cube, $"WindowTrackTop_{side}", new Vector3(sx - side * 0.06f, 4.96f, -0.5f), new Vector3(0.18f, 0.26f, 22.0f), mullionMat, false);

            // Structural steel bay dividers + crisp vertical window mullions (matching the reference photo!)
            for (int m = 0; m <= 10; m++)
            {
                float mz = Mathf.Lerp(-11.0f, 10.0f, m / 10f);
                bool majorColumn = (m == 0 || m == 3 || m == 10);
                float thicknessZ = majorColumn ? 0.28f : 0.06f;
                float depthX = majorColumn ? 0.36f : 0.14f;
                MakePrim(PrimitiveType.Cube, $"WindowMullion_{side}_{m}",
                    new Vector3(sx - side * (depthX * 0.45f), 2.55f, mz),
                    new Vector3(depthX, 5.05f, thicknessZ), mullionMat, false);
            }
        }

        // =========================================================================
        // 3. FIVE RAZOR-THIN HORIZONTAL LINEAR CEILING LED STRIPS
        // =========================================================================
        // Creates those clean parallel horizontal reflection lines right across the car's hood & windshield!
        float[] stripZs = { -3.2f, -1.0f, 1.2f, 3.4f, 5.6f };
        for (int i = 0; i < stripZs.Length; i++)
        {
            MakePrim(PrimitiveType.Cube, $"CeilingStripRecess_{i}", new Vector3(0f, 5.05f, stripZs[i]), new Vector3(6.4f, 0.03f, 0.14f), mullionMat, false);
            MakePrim(PrimitiveType.Cube, $"CeilingStripLED_{i}",    new Vector3(0f, 5.03f, stripZs[i]), new Vector3(6.2f, 0.03f, 0.065f), ceilingStripMat, false);
        }

        // =========================================================================
        // 4. COOL-BLUE ARCHITECTURAL STUDIO LIGHTING RIG + REAL-TIME REFLECTION PROBE
        // =========================================================================
        // Soft overhead key light casting a clean grounded contact shadow under the car
        AddStudioLight("StudioKeyDir", LightType.Directional, Vector3.zero, Quaternion.Euler(58f, 165f, 0f),
            new Color(0.90f, 0.95f, 1.00f), intensity: 1.45f, range: 0f, spotAngle: 0f, shadows: true);

        // Twin cool-blue side area-feel spotlights pouring from the left & right frosted glass bays
        AddStudioLight("FrostedBayLightL", LightType.Spot, new Vector3(-6.4f, 3.2f, 0.2f), Quaternion.LookRotation(new Vector3(6.4f, -2.5f, 0.2f)),
            new Color(0.76f, 0.89f, 1.00f), intensity: 95f, range: 22f, spotAngle: 86f, shadows: false);
        AddStudioLight("FrostedBayLightR", LightType.Spot, new Vector3( 6.4f, 3.2f, 0.2f), Quaternion.LookRotation(new Vector3(-6.4f, -2.5f, 0.2f)),
            new Color(0.76f, 0.89f, 1.00f), intensity: 95f, range: 22f, spotAngle: 86f, shadows: false);

        // Front low cool-white fill to sculpt the Torche Torso grille, splitter & headlights cleanly
        AddStudioLight("FrontSculptFill", LightType.Spot, new Vector3(0f, 2.4f, -6.2f), Quaternion.LookRotation(new Vector3(0f, -1.6f, 6.2f)),
            new Color(0.88f, 0.94f, 1.00f), intensity: 58f, range: 18f, spotAngle: 64f, shadows: false);

        // Subtle cool-blue back-wall gradient glow behind the car's silhouette
        AddStudioLight("BackWallWash", LightType.Point, new Vector3(0f, 2.2f, 8.2f), Quaternion.identity,
            new Color(0.62f, 0.80f, 1.00f), intensity: 22f, range: 16f, spotAngle: 0f, shadows: false);

        // High-res Real-Time ReflectionProbe so the Torche Torso hood reflects the 5 ceiling lines & blue side walls!
        var probeGo = new GameObject("StudioReflectionProbe");
        probeGo.transform.SetParent(studioRoot.transform, false);
        probeGo.transform.localPosition = new Vector3(0f, 1.35f, 0.4f);
        studioProbe = probeGo.AddComponent<ReflectionProbe>();
        studioProbe.mode = ReflectionProbeMode.Realtime;
        studioProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        studioProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        studioProbe.size = new Vector3(18f, 7f, 28f);
        studioProbe.resolution = 256;
        studioProbe.intensity = 1.50f;
        studioProbe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        studioProbe.backgroundColor = new Color(0.18f, 0.23f, 0.30f);

        studioRoot.SetActive(false);
    }

    public void Enter(CarController car)
    {
        EnsureBuilt();
        if (!isActive)
        {
            isActive = true;
            savedFog = RenderSettings.fog;
            savedFogMode = RenderSettings.fogMode;
            savedFogColor = RenderSettings.fogColor;
            savedFogDensity = RenderSettings.fogDensity;
            savedFogStart = RenderSettings.fogStartDistance;
            savedFogEnd = RenderSettings.fogEndDistance;
            savedSkybox = RenderSettings.skybox;
            savedAmbientMode = RenderSettings.ambientMode;
            savedSkyColor = RenderSettings.ambientSkyColor;
            savedEquatorColor = RenderSettings.ambientEquatorColor;
            savedGroundColor = RenderSettings.ambientGroundColor;

            outdoorSun = FindOutdoorSun();
            if (outdoorSun != null)
            {
                savedSunIntensity = outdoorSun.intensity;
                savedSunEnabled = outdoorSun.enabled;
                outdoorSun.enabled = false;
            }
        }

        studioRoot.SetActive(true);
        RenderSettings.fog = false;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.46f, 0.55f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.44f, 0.55f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.27f, 0.35f);

        if (car != null)
        {
            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = CarSpawnPosition;
                rb.rotation = CarSpawnRotation;
            }
            car.transform.SetPositionAndRotation(CarSpawnPosition, CarSpawnRotation);
            Physics.SyncTransforms();
        }

        if (studioProbe != null) studioProbe.RenderProbe();
    }

    public void Exit()
    {
        if (!isActive) return;
        isActive = false;

        if (studioRoot != null) studioRoot.SetActive(false);
        RenderSettings.fog = savedFog;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.fogStartDistance = savedFogStart;
        RenderSettings.fogEndDistance = savedFogEnd;
        RenderSettings.skybox = savedSkybox;
        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientSkyColor = savedSkyColor;
        RenderSettings.ambientEquatorColor = savedEquatorColor;
        RenderSettings.ambientGroundColor = savedGroundColor;

        if (outdoorSun != null)
        {
            outdoorSun.enabled = savedSunEnabled;
            outdoorSun.intensity = savedSunIntensity;
        }
    }

    void OnDestroy() => Exit();

    // Procedural smooth satin cool-blue architectural micro-cement floor texture
    static Texture2D CreateCoolConcreteFloorTexture()
    {
        const int sz = 512;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];

        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float n1 = Mathf.PerlinNoise(x * 0.015f + 5.3f, y * 0.015f + 11.7f);
            float n2 = Mathf.PerlinNoise(x * 0.055f + 29.1f, y * 0.055f + 17.4f);
            float mottle = (n1 * 0.65f + n2 * 0.35f) - 0.5f;

            // Refined cool blue-slate satin concrete tone
            float r = Mathf.Clamp01(0.32f + mottle * 0.055f);
            float g = Mathf.Clamp01(0.37f + mottle * 0.060f);
            float b = Mathf.Clamp01(0.45f + mottle * 0.068f);
            px[y * sz + x] = new Color(r, g, b, 1f);
        }
        tex.SetPixels(px);
        tex.Apply(true);
        tex.anisoLevel = 8;
        return tex;
    }

    static Light FindOutdoorSun()
    {
        foreach (var l in Object.FindObjectsByType<Light>())
            if (l.type == LightType.Directional && l.transform.root.name != "Pulse_ShowroomStudio")
                return l;
        return null;
    }

    GameObject MakePrim(PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(studioRoot.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    void AddStudioLight(string name, LightType type, Vector3 localPos, Quaternion localRot, Color col, float intensity, float range, float spotAngle, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(studioRoot.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = col;
        l.intensity = intensity;
        if (range > 0f) l.range = range;
        if (type == LightType.Spot) l.spotAngle = spotAngle;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        if (shadows) l.shadowStrength = 0.68f;
    }

    static Material MakeMat(Shader shader, string name, Color col, float metallic, float smoothness, Color? emission = null)
    {
        var m = new Material(shader) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue && m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", emission.Value);
            m.EnableKeyword("_EMISSION");
        }
        return m;
    }
}
