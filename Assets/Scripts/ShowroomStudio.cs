using UnityEngine;
using UnityEngine.Rendering;

// Ultra-Modern Underground Architectural Collector's Garage Showroom:
//  - Low matte-charcoal tufted/dimpled acoustic ceiling (procedural albedo + dimple normal map)
//    bisected by a razor-thin crisp-white linear LED strip
//  - High-gloss satin-polished poured concrete floor (procedural trowel mottle + subtle wave normal map)
//    with recessed brushed-steel linear floor drain trench
//  - Raw architectural concrete walls & piers framing matte-black tufted wall bays, vertical LED slits,
//    and continuous horizontal wall-cove linear LED strips
//  - Center brushed-aluminum hydraulic car-lift hero platform with recessed dark pit, scissor cross-braces,
//    guide posts, and a bright backlit elevator/skylight shaft behind the Torche Torso
//  - Physically grounded neutral-white (5400K) architectural lighting + 512px Box-Projected ReflectionProbe
//    so the polished concrete floor and car clearcoat reflect the linear LED strips in true 3D perspective
public class ShowroomStudio : MonoBehaviour
{
    public static readonly Vector3 StudioOrigin = new Vector3(-1200f, 50f, -1200f);

    private const float PlatformTopY = 0.26f;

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

    // Car sits cleanly on top of the center brushed-aluminum hydraulic lift platform
    public Vector3 CarSpawnPosition => StudioOrigin + new Vector3(0f, PlatformTopY + 0.44f, 0.4f);
    public Quaternion CarSpawnRotation => Quaternion.Euler(0f, 180f, 0f);

    public void EnsureBuilt()
    {
        if (studioRoot != null) return;

        studioRoot = new GameObject("Pulse_ShowroomStudio");
        studioRoot.transform.position = StudioOrigin;

        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // --- Procedural Realistic Architectural Materials (Albedo + Normal Maps!) ---
        CreatePolishedConcreteTextures(out var floorAlb, out var floorNorm);
        var floorMat = MakeMat(litShader, "GaragePolishedConcrete", Color.white, metallic: 0.14f, smoothness: 0.89f,
            mainTex: floorAlb, normalMap: floorNorm, bumpScale: 0.22f, tiling: new Vector2(4.5f, 7.0f));

        CreateTuftedAcousticTextures(out var tuftAlb, out var tuftNorm);
        var ceilingTuftMat = MakeMat(litShader, "GarageTuftedCeiling", Color.white, metallic: 0.08f, smoothness: 0.34f,
            mainTex: tuftAlb, normalMap: tuftNorm, bumpScale: 1.35f, tiling: new Vector2(5.5f, 9.5f));
        var wallTuftMat = MakeMat(litShader, "GarageTuftedWall", Color.white, metallic: 0.06f, smoothness: 0.30f,
            mainTex: tuftAlb, normalMap: tuftNorm, bumpScale: 1.25f, tiling: new Vector2(7.0f, 2.2f));

        CreateRawConcreteWallTexture(out var wallConcreteAlb);
        var rawConcreteMat = MakeMat(litShader, "GarageRawConcrete", Color.white, metallic: 0.02f, smoothness: 0.26f,
            mainTex: wallConcreteAlb, tiling: new Vector2(3f, 1.5f));

        var darkCharcoalMat = MakeMat(litShader, "GarageDarkCharcoal", new Color(0.085f, 0.088f, 0.095f), metallic: 0.18f, smoothness: 0.38f);
        var brushedAlumMat  = MakeMat(litShader, "GarageBrushedAlum",  new Color(0.72f, 0.74f, 0.76f), metallic: 0.82f, smoothness: 0.68f);
        var darkSteelMat    = MakeMat(litShader, "GarageDarkSteel",    new Color(0.14f, 0.15f, 0.17f), metallic: 0.78f, smoothness: 0.56f);
        var pitVoidMat      = MakeMat(litShader, "GaragePitDark",      new Color(0.025f, 0.027f, 0.032f), metallic: 0.05f, smoothness: 0.15f);

        // Crisp neutral-daylight architectural linear LED strips (5500K white) + bright back lift shaft glow
        var linearLedMat = MakeMat(litShader, "GarageLinearLED", new Color(0.98f, 0.99f, 1.00f), metallic: 0f, smoothness: 0.2f,
            emission: new Color(3.4f, 3.45f, 3.55f));
        var warmCoveLedMat = MakeMat(litShader, "GarageCoveLED", new Color(1.00f, 0.97f, 0.92f), metallic: 0f, smoothness: 0.2f,
            emission: new Color(2.6f, 2.50f, 2.35f));
        var shaftGlowMat = MakeMat(litShader, "GarageShaftGlow", new Color(0.94f, 0.96f, 1.00f), metallic: 0f, smoothness: 0.2f,
            emission: new Color(2.0f, 2.15f, 2.35f));

        // =========================================================================
        // 1. ARCHITECTURAL SHELL (16.4m wide x 26m deep x 4.65m sleek ceiling height)
        // =========================================================================
        const float ceilY = 4.65f;

        // Mirror-satin polished architectural concrete floor
        MakePrim(PrimitiveType.Quad, "PolishedConcreteFloor", new Vector3(0f, 0.004f, 0f), new Vector3(18f, 28f, 1f),
            floorMat, keepCollider: false, Quaternion.Euler(90f, 0f, 0f));
        MakePrim(PrimitiveType.Cube, "FloorColliderBase", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 32f),
            darkCharcoalMat, keepCollider: true);

        // Recessed brushed-steel linear floor drain grate running along the right side (signature photo detail!)
        MakePrim(PrimitiveType.Cube, "FloorDrainTrench", new Vector3(4.35f, 0.006f, 0f), new Vector3(0.24f, 0.01f, 24f), darkSteelMat, false);
        MakePrim(PrimitiveType.Cube, "FloorDrainGrate",  new Vector3(4.35f, 0.012f, 0f), new Vector3(0.16f, 0.01f, 24f), brushedAlumMat, false);

        // Signature matte-charcoal tufted/dimpled acoustic ceiling
        MakePrim(PrimitiveType.Quad, "TuftedAcousticCeiling", new Vector3(0f, ceilY, 0f), new Vector3(18f, 28f, 1f),
            ceilingTuftMat, keepCollider: false, Quaternion.Euler(-90f, 0f, 0f));
        MakePrim(PrimitiveType.Cube, "CeilingBacking", new Vector3(0f, ceilY + 0.25f, 0f), new Vector3(19f, 0.4f, 29f),
            darkCharcoalMat, false);

        // Subtle architectural ceiling panel reveal seams flanking the center LED channel
        foreach (float cx in new[] { -3.2f, 3.2f })
            MakePrim(PrimitiveType.Cube, $"CeilSeam_{cx}", new Vector3(cx, ceilY - 0.02f, 0f), new Vector3(0.06f, 0.04f, 26f), darkSteelMat, false);

        // Razor-thin continuous center ceiling linear LED strip (reflects straight down the polished concrete & car roof!)
        MakePrim(PrimitiveType.Cube, "CenterLedRecess", new Vector3(0f, ceilY - 0.01f, -0.5f), new Vector3(0.14f, 0.03f, 25f), darkSteelMat, false);
        MakePrim(PrimitiveType.Cube, "CenterLedStrip",  new Vector3(0f, ceilY - 0.03f, -0.5f), new Vector3(0.075f, 0.025f, 25f), linearLedMat, false);

        // Enclosing back & front walls
        MakePrim(PrimitiveType.Cube, "BackWall",  new Vector3(0f, ceilY * 0.5f, 11.4f), new Vector3(18f, ceilY + 0.4f, 0.5f), darkCharcoalMat, false);
        MakePrim(PrimitiveType.Cube, "FrontWall", new Vector3(0f, ceilY * 0.5f,-12.6f), new Vector3(18f, ceilY + 0.4f, 0.5f), rawConcreteMat, false);

        // =========================================================================
        // 2. LEFT WALL: RAW BOARD-FORMED CONCRETE + TUFTED BLACK BAYS + LINEAR COVE LED
        // =========================================================================
        const float leftX = -7.6f;
        MakePrim(PrimitiveType.Cube, "LeftConcreteWallBase", new Vector3(leftX - 0.25f, ceilY * 0.5f, 0f), new Vector3(0.4f, ceilY + 0.2f, 26f), rawConcreteMat, false);
        // Recessed matte-black tufted acoustic wall section with crisp vertical white LED slits
        MakePrim(PrimitiveType.Quad, "LeftTuftedBay", new Vector3(leftX + 0.02f, 2.0f, 1.2f), new Vector3(14.0f, 3.85f, 1f),
            wallTuftMat, false, Quaternion.Euler(0f, -90f, 0f));
        // Concrete structural piers framing the tufted bay
        MakePrim(PrimitiveType.Cube, "LeftConcretePierFront", new Vector3(leftX + 0.16f, ceilY * 0.5f, -8.5f), new Vector3(0.45f, ceilY, 5.6f), rawConcreteMat, false);
        MakePrim(PrimitiveType.Cube, "LeftConcretePierBack",  new Vector3(leftX + 0.16f, ceilY * 0.5f,  9.8f), new Vector3(0.45f, ceilY, 3.4f), rawConcreteMat, false);
        // Vertical white LED light slits cutting cleanly through the dark tufted wall
        foreach (float vz in new[] { -5.75f, 1.2f, 8.15f })
            MakePrim(PrimitiveType.Cube, $"LeftVertSlit_{vz}", new Vector3(leftX + 0.05f, 2.0f, vz), new Vector3(0.03f, 3.85f, 0.055f), linearLedMat, false);
        // Continuous horizontal linear cove LED strip running along the top of the left wall!
        MakePrim(PrimitiveType.Cube, "LeftCoveRecess", new Vector3(leftX + 0.10f, ceilY - 0.22f, -0.5f), new Vector3(0.18f, 0.08f, 23f), darkSteelMat, false);
        MakePrim(PrimitiveType.Cube, "LeftCoveLED",    new Vector3(leftX + 0.14f, ceilY - 0.24f, -0.5f), new Vector3(0.06f, 0.055f, 23f), warmCoveLedMat, false);

        // =========================================================================
        // 3. RIGHT WALL: ARCHITECTURAL CONCRETE COLUMNS + DARK COLLECTOR ALCOVE + COVE LED
        // =========================================================================
        const float rightX = 7.6f;
        MakePrim(PrimitiveType.Cube, "RightWallBack", new Vector3(rightX + 0.25f, ceilY * 0.5f, 0f), new Vector3(0.4f, ceilY + 0.2f, 26f), darkCharcoalMat, false);
        // Heavy raw architectural concrete columns along the right side
        foreach (float rz in new[] { -8.0f, -1.0f, 6.2f })
            MakePrim(PrimitiveType.Cube, $"RightConcreteCol_{rz}", new Vector3(rightX - 0.35f, ceilY * 0.5f, rz), new Vector3(0.85f, ceilY, 0.95f), rawConcreteMat, false);
        // Sleek dark architectural collector garage workbench/cabinetry along the rear-right bay
        MakePrim(PrimitiveType.Cube, "RightCabinetLower", new Vector3(rightX - 0.45f, 0.48f, 8.8f), new Vector3(0.75f, 0.96f, 4.2f), darkSteelMat, false);
        MakePrim(PrimitiveType.Cube, "RightCabinetTop",   new Vector3(rightX - 0.45f, 0.98f, 8.8f), new Vector3(0.80f, 0.06f, 4.25f), brushedAlumMat, false);
        // Horizontal architectural linear LED strip along the right ceiling cove
        MakePrim(PrimitiveType.Cube, "RightCoveLED", new Vector3(rightX - 1.35f, ceilY - 0.05f, 0.5f), new Vector3(0.065f, 0.03f, 21f), warmCoveLedMat, false);

        // =========================================================================
        // 4. CENTER BRUSHED-ALUMINUM HYDRAULIC CAR LIFT PLATFORM + BACKLIT SHAFT
        // =========================================================================
        Vector3 platCenter = new Vector3(0f, 0f, 0.4f);
        const float platW = 3.15f, platL = 5.75f;

        // Recessed dark hydraulic pit border beneath the platform
        MakePrim(PrimitiveType.Cube, "LiftPitFrame", platCenter + new Vector3(0f, 0.015f, 0f), new Vector3(platW + 0.45f, 0.03f, platL + 0.45f), darkSteelMat, false);
        MakePrim(PrimitiveType.Cube, "LiftPitVoid",  platCenter + new Vector3(0f, 0.025f, 0f), new Vector3(platW + 0.15f, 0.03f, platL + 0.15f), pitVoidMat, false);

        // Main brushed-aluminum lift deck (solid collider so car & CarUnderglow sit flush on top!)
        MakePrim(PrimitiveType.Cube, "LiftDeckMain", platCenter + new Vector3(0f, PlatformTopY - 0.045f, 0f),
            new Vector3(platW, 0.09f, platL), brushedAlumMat, keepCollider: true);
        // Dark non-slip wheel runner tracks inlaid on the aluminum deck
        foreach (float tx in new[] { -0.88f, 0.88f })
            MakePrim(PrimitiveType.Cube, $"DeckTrack_{tx}", platCenter + new Vector3(tx, PlatformTopY + 0.004f, 0f),
                new Vector3(0.66f, 0.01f, platL - 0.35f), darkSteelMat, false);

        // Sleek angled metallic approach ramps at front & rear edges of the lift deck
        MakePrim(PrimitiveType.Cube, "LiftRampFront", platCenter + new Vector3(0f, PlatformTopY * 0.42f, -platL * 0.5f - 0.34f),
            new Vector3(platW - 0.10f, 0.06f, 0.76f), brushedAlumMat, false, Quaternion.Euler(-16f, 0f, 0f));
        MakePrim(PrimitiveType.Cube, "LiftRampRear",  platCenter + new Vector3(0f, PlatformTopY * 0.42f,  platL * 0.5f + 0.34f),
            new Vector3(platW - 0.10f, 0.06f, 0.76f), brushedAlumMat, false, Quaternion.Euler( 16f, 0f, 0f));

        // Subtle hydraulic scissor-lift cross-struts visible underneath the platform edge
        foreach (float sx in new[] { -1.15f, 1.15f })
        {
            MakePrim(PrimitiveType.Cube, $"ScissorBarA_{sx}", platCenter + new Vector3(sx, 0.12f, 0f),
                new Vector3(0.08f, 0.08f, 3.2f), darkSteelMat, false, Quaternion.Euler(6f, 0f, 0f));
            MakePrim(PrimitiveType.Cube, $"ScissorBarB_{sx}", platCenter + new Vector3(sx, 0.12f, 0f),
                new Vector3(0.08f, 0.08f, 3.2f), darkSteelMat, false, Quaternion.Euler(-6f, 0f, 0f));
        }

        // Backlit recessed elevator/skylight shaft frame on the rear wall directly behind the car (matches reference!)
        MakePrim(PrimitiveType.Cube, "BackShaftFrameL", new Vector3(-2.35f, ceilY * 0.5f, 10.95f), new Vector3(0.20f, ceilY, 0.30f), brushedAlumMat, false);
        MakePrim(PrimitiveType.Cube, "BackShaftFrameR", new Vector3( 2.35f, ceilY * 0.5f, 10.95f), new Vector3(0.20f, ceilY, 0.30f), brushedAlumMat, false);
        MakePrim(PrimitiveType.Cube, "BackShaftGlow",   new Vector3( 0.00f, ceilY * 0.52f, 11.12f), new Vector3(4.50f, ceilY * 0.94f, 0.08f), shaftGlowMat, false);

        // =========================================================================
        // 5. PHYSICALLY GROUNDED ARCHITECTURAL LIGHTING RIG + 512px BOX-PROJECTED PROBE
        // =========================================================================
        // Crisp overhead key light directly above the lift platform (grounded contact shadow under the Torche Torso)
        AddStudioLight("OverheadLiftKey", LightType.Spot, new Vector3(0f, ceilY - 0.25f, 0.2f),
            Quaternion.Euler(86f, 0f, 0f), new Color(0.98f, 0.98f, 1.00f), intensity: 115f, range: 16f, spotAngle: 78f, shadows: true);

        // Soft linear ceiling fill lights along the center LED strip (front & rear)
        AddStudioLight("CenterStripFront", LightType.Point, new Vector3(0f, ceilY - 0.45f, -4.8f),
            Quaternion.identity, new Color(0.97f, 0.98f, 1.00f), intensity: 28f, range: 15f, spotAngle: 0f, shadows: false);
        AddStudioLight("CenterStripRear", LightType.Point, new Vector3(0f, ceilY - 0.45f, 5.2f),
            Quaternion.identity, new Color(0.96f, 0.97f, 1.00f), intensity: 26f, range: 15f, spotAngle: 0f, shadows: false);

        // Subtle warm-neutral cove bounce from the left & right architectural LED coves
        AddStudioLight("LeftCoveFill", LightType.Spot, new Vector3(-6.4f, 3.6f, -0.4f),
            Quaternion.LookRotation(new Vector3(6.4f, -2.8f, 0.8f)), new Color(1.00f, 0.96f, 0.91f), intensity: 46f, range: 18f, spotAngle: 88f, shadows: false);
        AddStudioLight("RightCoveFill", LightType.Spot, new Vector3( 6.4f, 3.6f, -0.4f),
            Quaternion.LookRotation(new Vector3(-6.4f, -2.8f, 0.8f)), new Color(0.94f, 0.96f, 1.00f), intensity: 42f, range: 18f, spotAngle: 88f, shadows: false);

        // Bright architectural backlight from the rear lift shaft carving a crisp rim highlight around the car
        AddStudioLight("BackShaftRim", LightType.Spot, new Vector3(0f, 3.4f, 9.8f),
            Quaternion.LookRotation(new Vector3(0f, -2.2f, -9.4f)), new Color(0.92f, 0.96f, 1.00f), intensity: 82f, range: 20f, spotAngle: 64f, shadows: false);

        // High-res 512px BOX-PROJECTED Real-Time ReflectionProbe:
        // Box projection makes the polished concrete floor and Torche Torso paint reflect the exact ceiling
        // linear LED strip, wall cove strips, and tufted ceiling in true 3D perspective!
        var probeGo = new GameObject("StudioReflectionProbe");
        probeGo.transform.SetParent(studioRoot.transform, false);
        probeGo.transform.localPosition = new Vector3(0f, 1.85f, 0.0f);
        studioProbe = probeGo.AddComponent<ReflectionProbe>();
        studioProbe.mode = ReflectionProbeMode.Realtime;
        studioProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        studioProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        studioProbe.boxProjection = true;
        studioProbe.size = new Vector3(15.6f, ceilY + 0.1f, 24.4f);
        studioProbe.resolution = 512;
        studioProbe.intensity = 1.45f;
        studioProbe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        studioProbe.backgroundColor = new Color(0.08f, 0.085f, 0.095f);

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

        // Grounded neutral-architectural low-key ambient (no synthetic blue wash!)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.24f, 0.25f, 0.27f);
        RenderSettings.ambientEquatorColor = new Color(0.20f, 0.20f, 0.21f);
        RenderSettings.ambientGroundColor = new Color(0.11f, 0.11f, 0.12f);
        RenderSettings.reflectionIntensity = 1.35f;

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

    // ================= PROCEDURAL ARCHITECTURAL PBR TEXTURES =================

    // 1. High-gloss poured polished architectural concrete (trowel mottle + gentle surface waves for wavy LED reflections!)
    static void CreatePolishedConcreteTextures(out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 512;
        albedo = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        albedo.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];
        var ht = new float[sz * sz];

        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)sz;
            float v = y / (float)sz;
            float n1 = Mathf.PerlinNoise(u * 4.0f + 2.1f, v * 4.0f + 8.3f);
            float n2 = Mathf.PerlinNoise(u * 12.0f + 17.4f, v * 12.0f + 5.9f);
            float n3 = Mathf.PerlinNoise(u * 38.0f + 41.2f, v * 38.0f + 23.7f);

            // Subtle poured-concrete slab joint line
            bool joint = (x < 2 || y < 2);
            float tone = 0.28f + (n1 - 0.5f) * 0.11f + (n2 - 0.5f) * 0.055f + (n3 - 0.5f) * 0.025f;
            if (joint) tone *= 0.65f;

            // Warm-neutral raw architectural grey concrete
            px[y * sz + x] = new Color(Mathf.Clamp01(tone * 1.01f), Mathf.Clamp01(tone * 1.00f), Mathf.Clamp01(tone * 0.97f), 1f);
            // Gentle long-wavelength trowel waves create realistic rippled reflections of the ceiling LED strips!
            ht[y * sz + x] = n1 * 0.65f + n2 * 0.25f + n3 * 0.10f - (joint ? 0.4f : 0f);
        }
        albedo.SetPixels(px);
        albedo.Apply(true);
        albedo.anisoLevel = 8;

        normal = BuildNormalTexture(ht, sz, 1.35f);
    }

    // 2. Signature matte-charcoal tufted/dimpled acoustic panels (matches ceiling & left wall in reference photo!)
    static void CreateTuftedAcousticTextures(out Texture2D albedo, out Texture2D normal)
    {
        const int sz = 512;
        albedo = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        albedo.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];
        var ht = new float[sz * sz];

        const int cells = 4; // 4x4 dimple tufts per tile
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = (x / (float)sz) * cells;
            float v = (y / (float)sz) * cells;
            float fx = (u - Mathf.Floor(u)) * 2f - 1f; // -1..1 within cell
            float fy = (v - Mathf.Floor(v)) * 2f - 1f;
            float r = Mathf.Sqrt(fx * fx + fy * fy);

            // Smooth recessed circular acoustic dimple in center of each cell + subtle soft pillowing around it
            float dimple = Mathf.Exp(-r * r * 11.5f);
            float centerHole = 1f - Mathf.SmoothStep(0.10f, 0.22f, r);
            float grain = (Mathf.PerlinNoise(u * 14f + 5f, v * 14f + 9f) - 0.5f) * 0.025f;

            // Deep matte charcoal surface with darker recessed dimple wells
            float tone = 0.135f - dimple * 0.065f - centerHole * 0.045f + grain;
            tone = Mathf.Clamp01(tone);
            px[y * sz + x] = new Color(tone, tone * 1.01f, tone * 1.03f, 1f);

            // Height drops cleanly into the circular tuft dimple so overhead/cove light sculpts every dimple!
            ht[y * sz + x] = 0.75f - dimple * 0.65f - centerHole * 0.25f + grain * 0.4f;
        }
        albedo.SetPixels(px);
        albedo.Apply(true);
        albedo.anisoLevel = 8;

        normal = BuildNormalTexture(ht, sz, 3.8f);
    }

    // 3. Raw board-formed architectural concrete wall texture
    static void CreateRawConcreteWallTexture(out Texture2D albedo)
    {
        const int sz = 256;
        albedo = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        albedo.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)sz;
            float v = y / (float)sz;
            float n1 = Mathf.PerlinNoise(u * 5f + 1.3f, v * 5f + 4.7f);
            float n2 = Mathf.PerlinNoise(u * 22f + 11.1f, v * 22f + 19.3f);
            bool vSeam = (x % 128) < 2;
            float tone = 0.48f + (n1 - 0.5f) * 0.10f + (n2 - 0.5f) * 0.045f - (vSeam ? 0.09f : 0f);
            tone = Mathf.Clamp01(tone);
            px[y * sz + x] = new Color(tone * 1.00f, tone * 0.995f, tone * 0.975f, 1f);
        }
        albedo.SetPixels(px);
        albedo.Apply(true);
        albedo.anisoLevel = 8;
    }

    static Texture2D BuildNormalTexture(float[] height, int sz, float strength)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            int ym = (y - 1 + sz) % sz;
            int yp = (y + 1) % sz;
            for (int x = 0; x < sz; x++)
            {
                int xm = (x - 1 + sz) % sz;
                int xp = (x + 1) % sz;
                float dx = (height[y * sz + xp] - height[y * sz + xm]) * strength;
                float dy = (height[yp * sz + x] - height[ym * sz + x]) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                px[y * sz + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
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
        if (shadows) l.shadowStrength = 0.72f;
    }

    static Material MakeMat(Shader shader, string name, Color col, float metallic, float smoothness,
        Color? emission = null, Texture2D mainTex = null, Texture2D normalMap = null, float bumpScale = 1f, Vector2? tiling = null)
    {
        var m = new Material(shader) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (mainTex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
            m.mainTexture = mainTex;
        }
        if (normalMap != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normalMap);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
            m.EnableKeyword("_NORMALMAP");
        }
        if (tiling.HasValue)
        {
            m.mainTextureScale = tiling.Value;
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling.Value);
            if (normalMap != null && m.HasProperty("_BumpMap")) m.SetTextureScale("_BumpMap", tiling.Value);
        }
        if (emission.HasValue && m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", emission.Value);
            m.EnableKeyword("_EMISSION");
        }
        return m;
    }
}
