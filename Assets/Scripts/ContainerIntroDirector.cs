using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Extremely Gritty, High-Tension Container-to-Drift Intro Cinematic (Assets/Scenes/IntroScene.unity):
//  Act 1 (0.0s - 4.0s):   Pitch-dark gritty underground dockyard; crane winch whine & gear rattle as a heavy
//                         corrugated shipping container lowers on 4 cables and slams onto the wet concrete floor
//                         with a massive sub-bass thud, camera shock, and concrete dust wave.
//  Act 2 (4.0s - 7.2s):   Heavy locking bars clank and container doors creak wide open; tense dark beat before
//                         blazing LED headlights, volumetric cones, NFSU2 underglow, and a cold-start bark ignite.
//  Act 3 (7.2s - 20.5s):  ~13.3s of high-speed acceleration (~145 km/h) down a 240m gritty pillared warehouse
//                         with huge arcade-style powerslides (48° left drift -> 46° right transition drift ->
//                         dramatic handbrake drift-to-stop under a single overhead spotlight!), real spinning wheels,
//                         locked counter-steering front wheels & calipers, dense tire smoke, and screaming tires.
//  Act 4 (20.5s+):        Smoke rises through the spotlight & headlights as the camera orbits extremely gradually;
//                         pressing Enter / Space / Click fades smoothly into ShowroomScene.
public class ContainerIntroDirector : MonoBehaviour
{
    private const float T_TOUCHDOWN   = 3.70f;
    private const float T_DOORS_START = 4.35f;
    private const float T_DOORS_END   = 6.05f;
    private const float T_HEADLIGHTS  = 6.40f;
    private const float T_LAUNCH      = 7.25f;
    private const float T_PARKED      = 20.50f;

    private CarController car;
    private Transform carRoot;
    private CarColorCustomizer customizer;
    private CarUnderglow underglow;
    private Camera mainCam;

    // Direct wheel & caliper references from CarController (guaranteed real spin & counter-steer!)
    private Transform wheelFL, wheelFR, wheelRL, wheelRR;
    private Transform calFL, calFR;
    private Quaternion wheelFLBaseRot, wheelFRBaseRot, wheelRLBaseRot, wheelRRBaseRot;
    private Quaternion calFLBaseRot, calFRBaseRot;
    private float frontSpinDeg = 0f;
    private float rearSpinDeg = 0f;
    private float currentSteerVis = 0f;

    // Container, crane & hazard beacon
    private Transform containerRoot;
    private Transform leftDoorPivot;
    private Transform rightDoorPivot;
    private readonly List<Transform> hoistCables = new List<Transform>();
    private Light craneBeaconLight;
    private Light heroParkSpot;

    // Car headlights, volumetric cones & VFX
    private Light headSpotL, headSpotR;
    private Material coneMat;
    private ParticleSystem dropDustPS;
    private ParticleSystem driftSmokeL, driftSmokeR;

    // Procedural gritty industrial & racing SFX + real MYSTUFF music cues via PulseMusicManager
    private AudioSource sfxSource;
    private AudioSource craneWinchSource;
    private AudioSource engineSource;
    private AudioClip thudClip;
    private AudioClip doorOpenClip;
    private AudioClip ignitionClip;
    private AudioClip driftScrubClip;
    private bool playedThud = false;
    private bool playedDoors = false;
    private bool playedDrift1 = false;
    private bool playedDrift2 = false;
    private bool playedDrift3 = false;
    private bool headlightsTriggered = false;
    private bool startedAccelMusic = false;
    private bool startedShowroomMusic = false;

    // Minimal overlay UI (letterbox, skip hint, title lockup, fade curtain)
    private Image fadeCurtain;
    private CanvasGroup titleGroup;
    private Text pressEnterTxt;
    private Text skipHintTxt;
    private float fadeAlpha = 1f;
    private bool transitioning = false;

    private float elapsed = 0f;
    private float orbitAngleDeg = -32f;
    private float shakeTimer = 0f;
    private Vector3 prevCarPos;

    // Massive 240m gritty underground concrete warehouse runway for genuine high-speed arcade drifts!
    private static readonly Vector3 ContainerFloorPos = new Vector3(0f, 0f, 240.0f);
    private static readonly Vector3 CarStartPos       = new Vector3(0f, 0.44f, 240.1f);
    private static readonly Vector3 CarParkPos        = new Vector3(0f, 0.44f, 0.0f);

    void Start()
    {
        mainCam = Camera.main;
        car = Object.FindAnyObjectByType<CarController>();

        var oldHud = Object.FindAnyObjectByType<HUD>();
        if (oldHud != null) oldHud.gameObject.SetActive(false);

        if (mainCam != null)
        {
            var fc = mainCam.GetComponent<FollowCamera>();
            if (fc != null) fc.enabled = false;
            var cc = mainCam.GetComponent<CinematicCamera>();
            if (cc != null) cc.enabled = false;
            var camData = mainCam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            mainCam.fieldOfView = 42f;
        }

        if (car != null)
        {
            carRoot = car.transform;
            car.overrideInputs = true;
            car.launchHold = true;
            car.enabled = false;

            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            foreach (var va in car.GetComponentsInChildren<VehicleAudio>(true)) va.enabled = false;
            foreach (var src in car.GetComponentsInChildren<AudioSource>(true)) src.Stop();
            foreach (var vfx in car.GetComponentsInChildren<VehicleVFX>(true)) vfx.enabled = false;

            wheelFL = car.visualFL;
            wheelFR = car.visualFR;
            wheelRL = car.visualRL;
            wheelRR = car.visualRR;
            calFL   = car.caliperFL;
            calFR   = car.caliperFR;
            CacheWheelBaseTransforms();

            customizer = car.GetComponent<CarColorCustomizer>() ?? car.gameObject.AddComponent<CarColorCustomizer>();
            customizer.LoadSavedAndApply();
            underglow = car.GetComponent<CarUnderglow>();
            if (underglow != null) underglow.SetUnderglow(underglow.GlowColor, false);

            Vector3 startP = CarStartPos + Vector3.up * 6.4f;
            carRoot.SetPositionAndRotation(startP, Quaternion.Euler(0f, 180f, 0f));
            prevCarPos = startP;
        }

        DisableOutdoorLights();
        ConfigureGrittyDarkAtmosphere();
        BuildGrittyUndergroundWarehouse();
        BuildShippingContainer();
        SetupIntroHeadlightsAndVFX();
        SetupGrittyIntroAudio();
        SetupGrittyPostProcessing();
        BuildIntroUI();
    }

    void CacheWheelBaseTransforms()
    {
        if (wheelFL != null) wheelFLBaseRot = wheelFL.localRotation;
        if (wheelFR != null) wheelFRBaseRot = wheelFR.localRotation;
        if (wheelRL != null) wheelRLBaseRot = wheelRL.localRotation;
        if (wheelRR != null) wheelRRBaseRot = wheelRR.localRotation;
        if (calFL   != null) calFLBaseRot   = calFL.localRotation;
        if (calFR   != null) calFRBaseRot   = calFR.localRotation;
    }

    void ApplyWheelSpinAndSteer(float frontDeltaDeg, float rearDeltaDeg, float steerDeg)
    {
        frontSpinDeg = (frontSpinDeg + frontDeltaDeg) % 360f;
        rearSpinDeg  = (rearSpinDeg  + rearDeltaDeg)  % 360f;
        currentSteerVis = Mathf.Lerp(currentSteerVis, steerDeg, 1f - Mathf.Exp(-12f * Time.deltaTime));

        Quaternion steerQ = Quaternion.Euler(0f, currentSteerVis, 0f);
        Quaternion fSpinQ = Quaternion.Euler(frontSpinDeg, 0f, 0f);
        Quaternion rSpinQ = Quaternion.Euler(rearSpinDeg, 0f, 0f);

        if (wheelFL != null) wheelFL.localRotation = steerQ * wheelFLBaseRot * fSpinQ;
        if (wheelFR != null) wheelFR.localRotation = steerQ * wheelFRBaseRot * fSpinQ;
        if (wheelRL != null) wheelRL.localRotation = wheelRLBaseRot * rSpinQ;
        if (wheelRR != null) wheelRR.localRotation = wheelRRBaseRot * rSpinQ;
        if (calFL   != null) calFL.localRotation   = steerQ * calFLBaseRot;
        if (calFR   != null) calFR.localRotation   = steerQ * calFRBaseRot;
    }

    void DisableOutdoorLights()
    {
        foreach (var l in Object.FindObjectsByType<Light>())
            l.enabled = false;
    }

    void ConfigureGrittyDarkAtmosphere()
    {
        // Gritty dark underground industrial dockyard with just enough ambient bounce to sculpt silhouettes
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.012f, 0.015f, 0.022f);
        RenderSettings.fogDensity = 0.0115f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.034f, 0.042f, 0.064f);
        RenderSettings.ambientEquatorColor = new Color(0.028f, 0.030f, 0.042f);
        RenderSettings.ambientGroundColor = new Color(0.014f, 0.016f, 0.022f);
        RenderSettings.reflectionIntensity = 1.18f;
    }

    void BuildGrittyUndergroundWarehouse()
    {
        var setRoot = new GameObject("Pulse_GrittyWarehouse").transform;
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        var floorTex = CreateGrittyWetConcreteTexture();
        var wetFloorMat = MakeMat(lit, "GrittyWetFloor", Color.white, 0.14f, 0.78f);
        if (wetFloorMat.HasProperty("_BaseMap")) wetFloorMat.SetTexture("_BaseMap", floorTex);
        wetFloorMat.mainTexture = floorTex;
        wetFloorMat.mainTextureScale = new Vector2(10f, 70f);

        var rawConcreteMat = MakeMat(lit, "GrittyConcrete", new Color(0.045f, 0.048f, 0.056f), 0.05f, 0.18f);
        var rustedSteelMat = MakeMat(lit, "GrittySteel",    new Color(0.065f, 0.060f, 0.062f), 0.75f, 0.42f);
        var hazardStripeMat = MakeMat(lit, "HazardYellow",  new Color(0.75f, 0.52f, 0.06f), 0.10f, 0.30f);
        var cageBulbMat = MakeMat(lit, "SodiumCageBulb", new Color(1.0f, 0.72f, 0.34f), 0f, 0.2f, new Color(2.4f, 1.45f, 0.48f));
        var redBulbMat  = MakeMat(lit, "HazardRedBulb",  new Color(1.0f, 0.14f, 0.10f), 0f, 0.2f, new Color(2.6f, 0.22f, 0.14f));

        // 300m long x 36m wide wet gritty concrete warehouse floor
        MakePrim(setRoot, PrimitiveType.Cube, "WarehouseFloor", new Vector3(0f, -0.5f, 120f), new Vector3(38f, 1f, 300f), wetFloorMat, keepCollider: true);

        // Enclosing dark industrial concrete walls & cavernous ceiling
        MakePrim(setRoot, PrimitiveType.Cube, "WallBack",    new Vector3(0f, 6.5f, 260f), new Vector3(38f, 13f, 0.8f), rawConcreteMat, false);
        MakePrim(setRoot, PrimitiveType.Cube, "WallFront",   new Vector3(0f, 6.5f, -24f), new Vector3(38f, 13f, 0.8f), rawConcreteMat, false);
        MakePrim(setRoot, PrimitiveType.Cube, "WallLeft",    new Vector3(-18.5f, 6.5f, 120f), new Vector3(0.8f, 13f, 290f), rawConcreteMat, false);
        MakePrim(setRoot, PrimitiveType.Cube, "WallRight",   new Vector3( 18.5f, 6.5f, 120f), new Vector3(0.8f, 13f, 290f), rawConcreteMat, false);
        MakePrim(setRoot, PrimitiveType.Cube, "CeilingDeck", new Vector3(0f, 12.8f, 120f), new Vector3(38f, 0.8f, 290f), rawConcreteMat, false);

        // Repeating heavy steel I-beam trusses, concrete columns, hazard curbs & dim sodium cage lamps along the 240m runway
        // (Flashing past these pillars at 145 km/h gives massive visceral sense of speed!)
        var coneMat = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, new Color(1.0f, 0.68f, 0.30f, 0.045f), additive: true);
        for (float z = -12f; z <= 252f; z += 18f)
        {
            // Left & right structural concrete columns with low yellow hazard stripes
            MakePrim(setRoot, PrimitiveType.Cube, $"ColL_{z}", new Vector3(-16.2f, 6.2f, z), new Vector3(1.4f, 12.4f, 1.4f), rawConcreteMat, false);
            MakePrim(setRoot, PrimitiveType.Cube, $"ColR_{z}", new Vector3( 16.2f, 6.2f, z), new Vector3(1.4f, 12.4f, 1.4f), rawConcreteMat, false);
            MakePrim(setRoot, PrimitiveType.Cube, $"HazL_{z}", new Vector3(-15.48f, 1.1f, z), new Vector3(0.08f, 0.45f, 1.44f), hazardStripeMat, false);
            MakePrim(setRoot, PrimitiveType.Cube, $"HazR_{z}", new Vector3( 15.48f, 1.1f, z), new Vector3(0.08f, 0.45f, 1.44f), hazardStripeMat, false);

            // Overhead rusted steel roof cross-truss
            MakePrim(setRoot, PrimitiveType.Cube, $"Truss_{z}", new Vector3(0f, 11.8f, z), new Vector3(34f, 0.55f, 0.55f), rustedSteelMat, false);

            // Dim industrial overhead sodium cage fixture + faint volumetric mist cone
            MakePrim(setRoot, PrimitiveType.Cube, $"LampFixture_{z}", new Vector3(0f, 11.2f, z), new Vector3(1.6f, 0.22f, 0.45f), rustedSteelMat, false);
            MakePrim(setRoot, PrimitiveType.Cube, $"LampBulb_{z}",    new Vector3(0f, 11.05f, z), new Vector3(1.3f, 0.10f, 0.28f), cageBulbMat, false);

            // Subtle overhead light cone in the dark dusty air
            var cone = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(cone.GetComponent<Collider>());
            cone.transform.SetParent(setRoot, false);
            cone.transform.localPosition = new Vector3(0f, 6.6f, z);
            cone.transform.localScale = new Vector3(7.5f, 9.5f, 1f);
            var cmr = cone.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = coneMat;
            cmr.shadowCastingMode = ShadowCastingMode.Off;
            cmr.receiveShadows = false;
        }

        // Stacked background cargo containers along the outer edges for gritty dockyard silhouette
        for (int i = 0; i < 6; i++)
        {
            float cz = 32f + i * 36f;
            float side = (i % 2 == 0) ? -14.2f : 14.2f;
            MakePrim(setRoot, PrimitiveType.Cube, $"BgCargo_{i}", new Vector3(side, 1.55f, cz), new Vector3(3.1f, 3.1f, 9.2f), rustedSteelMat, false);
            MakePrim(setRoot, PrimitiveType.Cube, $"BgCargoRed_{i}", new Vector3(side, 3.15f, cz), new Vector3(0.18f, 0.18f, 0.18f), redBulbMat, false);
        }

        // Overhead heavy crane gantry directly above the Container Drop Pad (z = 240)
        MakePrim(setRoot, PrimitiveType.Cube, "CraneBeamMain", new Vector3(0f, 11.1f, ContainerFloorPos.z), new Vector3(32f, 0.80f, 0.90f), rustedSteelMat, false);
        MakePrim(setRoot, PrimitiveType.Cube, "CraneTrolley",  new Vector3(0f, 10.55f, ContainerFloorPos.z), new Vector3(3.8f, 0.50f, 7.2f), rustedSteelMat, false);

        // 1. Moody overhead industrial spotlight on the container landing pad
        AddLight(setRoot, "DropPadSpot", LightType.Spot, new Vector3(0f, 10.2f, ContainerFloorPos.z - 2.6f),
            Quaternion.LookRotation(new Vector3(0f, -10.2f, 2.6f)), new Color(0.86f, 0.90f, 0.98f), 148f, 34f, 56f, shadows: true);

        // 2. Pulsing red/amber crane warning hazard beacon during the drop
        craneBeaconLight = AddLight(setRoot, "CraneHazardBeacon", LightType.Point, new Vector3(2.4f, 10.0f, ContainerFloorPos.z - 2.4f),
            Quaternion.identity, new Color(1.00f, 0.22f, 0.10f), 18f, 22f, 0f, shadows: false);

        // 3. Gritty sodium overhead pools spaced along the 240m drift corridor
        float[] corridorLightZs = { 210f, 172f, 134f, 96f, 58f, 24f };
        for (int i = 0; i < corridorLightZs.Length; i++)
        {
            AddLight(setRoot, $"CorridorSodium_{i}", LightType.Spot, new Vector3(0f, 10.8f, corridorLightZs[i]),
                Quaternion.Euler(90f, 0f, 0f), new Color(1.00f, 0.74f, 0.40f), 108f, 30f, 72f, shadows: false);
        }

        // 4. Dramatic final hero spotlight beam at z = 0 where the car drifts to a halt & gets orbited!
        heroParkSpot = AddLight(setRoot, "HeroParkSpot", LightType.Spot, new Vector3(0f, 10.2f, -1.6f),
            Quaternion.LookRotation(new Vector3(0f, -10.2f, 1.6f)), new Color(0.88f, 0.93f, 1.00f), 158f, 28f, 50f, shadows: true);
        // Subtle gritty cold rim backlight behind the parked car so its silhouette pops in the dark warehouse
        AddLight(setRoot, "HeroBackRim", LightType.Spot, new Vector3(0f, 4.2f, 8.8f),
            Quaternion.LookRotation(new Vector3(0f, -3.5f, -8.8f)), new Color(0.60f, 0.76f, 1.00f), 78f, 22f, 56f, shadows: false);

        // Subtle floating industrial warehouse dust motes
        var dustMotesGo = new GameObject("WarehouseAmbientDust");
        dustMotesGo.transform.SetParent(setRoot, false);
        dustMotesGo.transform.position = new Vector3(0f, 4.0f, 0f);
        var dps = dustMotesGo.AddComponent<ParticleSystem>();
        var dm = dps.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        dm.startColor = new Color(0.76f, 0.78f, 0.84f, 0.14f);
        dm.maxParticles = 90;
        var dem = dps.emission;
        dem.rateOverTime = 16f;
        var dsh = dps.shape;
        dsh.shapeType = ParticleSystemShapeType.Box;
        dsh.scale = new Vector3(16f, 7f, 16f);
        var dpr = dps.GetComponent<ParticleSystemRenderer>();
        dpr.sharedMaterial = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, Color.white, additive: false);
        dpr.shadowCastingMode = ShadowCastingMode.Off;
    }

    void BuildShippingContainer()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var containerMat = MakeMat(lit, "ContainerSteel", new Color(0.08f, 0.10f, 0.13f), 0.65f, 0.38f);
        var ribMat       = MakeMat(lit, "ContainerRibs",  new Color(0.06f, 0.08f, 0.10f), 0.70f, 0.40f);
        var frameMat     = MakeMat(lit, "ContainerFrame", new Color(0.04f, 0.045f, 0.055f), 0.82f, 0.52f);
        var stripeMat    = MakeMat(lit, "ContainerPulseStripe", new Color(0.76f, 0.10f, 0.10f), 0.25f, 0.50f);
        var cableMat     = MakeMat(lit, "HoistCable", new Color(0.22f, 0.24f, 0.28f), 0.85f, 0.60f);
        var floorDeckMat = MakeMat(lit, "ContainerFloor", new Color(0.11f, 0.10f, 0.09f), 0.10f, 0.22f);

        containerRoot = new GameObject("Pulse_ShippingContainer").transform;
        containerRoot.position = ContainerFloorPos + Vector3.up * 6.4f;

        const float W = 3.10f, H = 3.05f, L = 6.80f;
        MakePrim(containerRoot, PrimitiveType.Cube, "Floor",     new Vector3(0f, 0.08f, 0f),          new Vector3(W, 0.16f, L), floorDeckMat, false);
        MakePrim(containerRoot, PrimitiveType.Cube, "Roof",      new Vector3(0f, H - 0.08f, 0f),      new Vector3(W, 0.16f, L), containerMat, false);
        MakePrim(containerRoot, PrimitiveType.Cube, "BackWall",  new Vector3(0f, H * 0.5f, L * 0.5f), new Vector3(W, H, 0.14f), containerMat, false);
        MakePrim(containerRoot, PrimitiveType.Cube, "LeftWall",  new Vector3(-W * 0.5f, H * 0.5f, 0f), new Vector3(0.14f, H, L), containerMat, false);
        MakePrim(containerRoot, PrimitiveType.Cube, "RightWall", new Vector3( W * 0.5f, H * 0.5f, 0f), new Vector3(0.14f, H, L), containerMat, false);

        for (int i = -6; i <= 6; i++)
        {
            float rz = i * 0.48f;
            MakePrim(containerRoot, PrimitiveType.Cube, $"RibL_{i}", new Vector3(-W * 0.5f - 0.07f, H * 0.5f, rz), new Vector3(0.08f, H - 0.36f, 0.16f), ribMat, false);
            MakePrim(containerRoot, PrimitiveType.Cube, $"RibR_{i}", new Vector3( W * 0.5f + 0.07f, H * 0.5f, rz), new Vector3(0.08f, H - 0.36f, 0.16f), ribMat, false);
        }
        MakePrim(containerRoot, PrimitiveType.Cube, "StripeL", new Vector3(-W * 0.5f - 0.115f, 1.55f, 0f), new Vector3(0.02f, 0.18f, L - 0.6f), stripeMat, false);
        MakePrim(containerRoot, PrimitiveType.Cube, "StripeR", new Vector3( W * 0.5f + 0.115f, 1.55f, 0f), new Vector3(0.02f, 0.18f, L - 0.6f), stripeMat, false);

        foreach (float sx in new[] { -1f, 1f })
        foreach (float sz in new[] { -1f, 1f })
            MakePrim(containerRoot, PrimitiveType.Cube, $"CornerPost_{sx}_{sz}",
                new Vector3(sx * (W * 0.5f), H * 0.5f, sz * (L * 0.5f)), new Vector3(0.24f, H + 0.04f, 0.24f), frameMat, false);

        leftDoorPivot = new GameObject("LeftDoorPivot").transform;
        leftDoorPivot.SetParent(containerRoot, false);
        leftDoorPivot.localPosition = new Vector3(-W * 0.5f + 0.06f, H * 0.5f, -L * 0.5f);
        MakePrim(leftDoorPivot, PrimitiveType.Cube, "LeftDoorLeaf", new Vector3(W * 0.25f - 0.03f, 0f, 0f), new Vector3(W * 0.5f - 0.08f, H - 0.16f, 0.12f), containerMat, false);
        MakePrim(leftDoorPivot, PrimitiveType.Cube, "LeftLockRod",  new Vector3(W * 0.44f, 0f, -0.09f), new Vector3(0.06f, H - 0.30f, 0.06f), frameMat, false);

        rightDoorPivot = new GameObject("RightDoorPivot").transform;
        rightDoorPivot.SetParent(containerRoot, false);
        rightDoorPivot.localPosition = new Vector3(W * 0.5f - 0.06f, H * 0.5f, -L * 0.5f);
        MakePrim(rightDoorPivot, PrimitiveType.Cube, "RightDoorLeaf", new Vector3(-W * 0.25f + 0.03f, 0f, 0f), new Vector3(W * 0.5f - 0.08f, H - 0.16f, 0.12f), containerMat, false);
        MakePrim(rightDoorPivot, PrimitiveType.Cube, "RightLockRod",  new Vector3(-W * 0.44f, 0f, -0.09f), new Vector3(0.06f, H - 0.30f, 0.06f), frameMat, false);

        AddLight(containerRoot, "ContainerDomeLight", LightType.Point,
            new Vector3(0f, H - 0.35f, 0f), Quaternion.identity, new Color(1.0f, 0.58f, 0.24f), 2.4f, 6.0f, 0f, false);

        for (int i = 0; i < 4; i++)
        {
            var cGo = MakePrim(null, PrimitiveType.Cylinder, $"HoistCable_{i}", Vector3.zero, new Vector3(0.055f, 4f, 0.055f), cableMat, false);
            hoistCables.Add(cGo.transform);
        }
        UpdateHoistCables();
    }

    void UpdateHoistCables()
    {
        if (containerRoot == null || hoistCables.Count < 4) return;
        const float W = 3.10f, H = 3.05f, L = 6.80f, ceilingY = 10.55f;
        Vector3[] localOffsets =
        {
            new Vector3(-W * 0.48f, H, -L * 0.46f),
            new Vector3( W * 0.48f, H, -L * 0.46f),
            new Vector3(-W * 0.48f, H,  L * 0.46f),
            new Vector3( W * 0.48f, H,  L * 0.46f),
        };
        for (int i = 0; i < 4; i++)
        {
            Vector3 bottom = containerRoot.position + localOffsets[i];
            float len = Mathf.Max(0.2f, ceilingY - bottom.y);
            hoistCables[i].position = new Vector3(bottom.x, bottom.y + len * 0.5f, bottom.z);
            hoistCables[i].localScale = new Vector3(0.055f, len * 0.5f, 0.055f);
        }
    }

    void SetupIntroHeadlightsAndVFX()
    {
        if (carRoot != null)
        {
            headSpotL = AddLight(carRoot, "IntroHeadlightL", LightType.Spot, new Vector3(-0.68f, 0.62f, 2.05f),
                Quaternion.Euler(6f, -3f, 0f), new Color(0.92f, 0.96f, 1.00f), 0f, 52f, 56f, false);
            headSpotR = AddLight(carRoot, "IntroHeadlightR", LightType.Spot, new Vector3( 0.68f, 0.62f, 2.05f),
                Quaternion.Euler(6f,  3f, 0f), new Color(0.92f, 0.96f, 1.00f), 0f, 52f, 56f, false);

            coneMat = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, new Color(0.84f, 0.94f, 1.00f, 0f), additive: true);
            CreateHeadlightBeam("BeamL", new Vector3(-0.68f, 0.52f, 5.8f));
            CreateHeadlightBeam("BeamR", new Vector3( 0.68f, 0.52f, 5.8f));

            // Heavy twin rear tire smoke emitters for billowing arcade drifts!
            driftSmokeL = CreateDriftSmokeEmitter("IntroDriftSmoke_L", new Vector3(-0.82f, 0.16f, -1.38f));
            driftSmokeR = CreateDriftSmokeEmitter("IntroDriftSmoke_R", new Vector3( 0.82f, 0.16f, -1.38f));
        }

        // Heavy floor dust shockwave on shipping container touchdown
        var dustGo = new GameObject("ContainerDropDust");
        dustGo.transform.position = ContainerFloorPos + Vector3.up * 0.15f;
        dropDustPS = dustGo.AddComponent<ParticleSystem>();
        var dm = dropDustPS.main;
        dm.simulationSpace = ParticleSystemSimulationSpace.World;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 6.8f);
        dm.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        dm.startColor = new Color(0.48f, 0.50f, 0.56f, 0.26f);
        dm.maxParticles = 90;
        dm.playOnAwake = false;
        var dem = dropDustPS.emission;
        dem.rateOverTime = 0f;
        var dsh = dropDustPS.shape;
        dsh.shapeType = ParticleSystemShapeType.Box;
        dsh.scale = new Vector3(3.4f, 0.15f, 7.0f);
        var dr = dropDustPS.GetComponent<ParticleSystemRenderer>();
        dr.sharedMaterial = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, Color.white, additive: false);
        dr.shadowCastingMode = ShadowCastingMode.Off;
    }

    ParticleSystem CreateDriftSmokeEmitter(string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(carRoot, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        var m = ps.main;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.85f, 2.10f);
        m.startColor = new Color(0.76f, 0.80f, 0.88f, 0.28f);
        m.maxParticles = 180;
        m.playOnAwake = false;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.26f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.70f, 0.78f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.14f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sr = ps.GetComponent<ParticleSystemRenderer>();
        sr.sharedMaterial = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, Color.white, additive: false);
        sr.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    void CreateHeadlightBeam(string name, Vector3 localPos)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(carRoot, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(2.15f, 8.2f, 1f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = coneMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void SetupGrittyIntroAudio()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.spatialBlend = 0f;
        sfxSource.playOnAwake = false;

        // 1. Crane winch motor whine + heavy chain ratchet while lowering container
        craneWinchSource = gameObject.AddComponent<AudioSource>();
        craneWinchSource.spatialBlend = 0f;
        craneWinchSource.loop = true;
        craneWinchSource.volume = 0.34f;
        craneWinchSource.playOnAwake = false;
        craneWinchSource.clip = MakeCraneWinchLoop(2.0f, 44100);
        craneWinchSource.Play();

        // 2. Minimal refined engine purr/rev for launch & high-speed drifts
        engineSource = gameObject.AddComponent<AudioSource>();
        engineSource.spatialBlend = 0f;
        engineSource.loop = true;
        engineSource.volume = 0f;
        engineSource.pitch = 0.78f;
        engineSource.playOnAwake = false;
        engineSource.clip = MakeMinimalEngineLoop(2.0f, 44100);

        // 3. Fade-in Start.mp3 ambience while the shipping container is lowered onto the dark bay floor
        PulseMusicManager.Instance.SetDuck(1f, 6f);
        PulseMusicManager.Instance.PlayTrack("Music/Intro_Start", targetVolume: 0.56f, fadeSeconds: 1.5f, loop: true, restartIfSame: true);

        thudClip       = MakeContainerImpactClip(44100);
        doorOpenClip   = MakeHeavyDoorsOpeningClip(44100);
        ignitionClip   = MakeColdStartBarkClip(44100);
        driftScrubClip = MakeWetTireScrubClip(44100);
    }

    void SetupGrittyPostProcessing()
    {
        var volGo = new GameObject("Intro_GrittyPostVolume");
        volGo.transform.SetParent(transform, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 60f;
        var p = ScriptableObject.CreateInstance<VolumeProfile>();

        var tone = p.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);

        var bloom = p.Add<Bloom>(true);
        bloom.threshold.Override(0.96f);
        bloom.intensity.Override(0.46f);
        bloom.scatter.Override(0.64f);

        var color = p.Add<ColorAdjustments>(true);
        color.postExposure.Override(-0.06f);
        color.contrast.Override(30f);
        color.saturation.Override(4f);

        var split = p.Add<SplitToning>(true);
        split.shadows.Override(new Color(0.05f, 0.08f, 0.14f));
        split.highlights.Override(new Color(0.95f, 0.88f, 0.78f));
        split.balance.Override(-14f);

        var grain = p.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Medium2);
        grain.intensity.Override(0.28f);
        grain.response.Override(0.70f);

        var vig = p.Add<Vignette>(true);
        vig.intensity.Override(0.36f);
        vig.smoothness.Override(0.52f);

        vol.profile = p;
    }

    void BuildIntroUI()
    {
        var canvasGo = new GameObject("Pulse_IntroCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        MakeUiBox("TopBar", canvasGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 72f), new Color(0.008f, 0.010f, 0.015f, 0.96f));
        MakeUiBox("BotBar", canvasGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 72f), new Color(0.008f, 0.010f, 0.015f, 0.96f));

        skipHintTxt = MakeUiText("SkipHint", canvasGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 24f), new Vector2(260f, 26f),
            "PRESS ENTER TO SKIP", 13, new Color(0.75f, 0.80f, 0.88f, 0.60f), TextAnchor.MiddleRight, isDisplay: false);

        var titleObj = new GameObject("IntroTitleLockup", typeof(RectTransform), typeof(CanvasGroup));
        titleObj.transform.SetParent(canvasGo.transform, false);
        var trt = titleObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        titleGroup = titleObj.GetComponent<CanvasGroup>();
        titleGroup.alpha = 0f;

        MakeUiText("TitlePulse", trt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 138f), new Vector2(520f, 84f),
            "PULSE", 74, new Color(0.97f, 0.98f, 1f, 1f), TextAnchor.MiddleCenter, isDisplay: true);
        MakeUiBox("TitleBar", trt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 124f), new Vector2(116f, 3.5f), new Color(0.90f, 0.12f, 0.12f, 1f));
        pressEnterTxt = MakeUiText("PressEnter", trt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 86f), new Vector2(480f, 34f),
            "PRESS  ENTER  TO  ENTER  GARAGE", 18, new Color(0.95f, 0.97f, 1f, 0.92f), TextAnchor.MiddleCenter, isDisplay: true);

        fadeCurtain = MakeUiBox("FadeCurtain", canvasGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.008f, 0.010f, 0.015f, 1f));
        fadeCurtain.rectTransform.offsetMin = Vector2.zero;
        fadeCurtain.rectTransform.offsetMax = Vector2.zero;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool wantContinue = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                         || (mouse != null && mouse.leftButton.wasPressedThisFrame && elapsed > 0.6f);
        if (wantContinue && !transitioning)
            transitioning = true;

        if (transitioning)
        {
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, dt * 2.4f);
            if (engineSource != null) engineSource.volume = Mathf.MoveTowards(engineSource.volume, 0f, dt * 0.6f);
            if (craneWinchSource != null) craneWinchSource.volume = Mathf.MoveTowards(craneWinchSource.volume, 0f, dt * 0.8f);
            if (!startedShowroomMusic)
            {
                startedShowroomMusic = true;
                PulseMusicManager.Instance.PlayTrack("Music/Showroom_Loop", targetVolume: 0.48f, fadeSeconds: 1.4f, loop: true);
            }
            if (fadeCurtain != null) fadeCurtain.color = new Color(0.008f, 0.010f, 0.015f, fadeAlpha);
            if (fadeAlpha >= 0.99f)
                SceneManager.LoadScene("ShowroomScene");
            return;
        }

        if (fadeAlpha > 0f)
        {
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, dt * 0.95f);
            if (fadeCurtain != null) fadeCurtain.color = new Color(0.008f, 0.010f, 0.015f, fadeAlpha);
        }

        UpdateIntroMusicCues();
        UpdateContainerAndDoors(dt);
        UpdateCarChoreography(dt);
        UpdateCameraChoreography(dt);
        UpdateIntroUI(dt);
    }

    void UpdateIntroMusicCues()
    {
        // Crossfade from Start.mp3 -> While_Accelerate.mp3 right as headlights ignite for the high-speed drift sequence!
        if (elapsed >= T_HEADLIGHTS && !startedAccelMusic)
        {
            startedAccelMusic = true;
            PulseMusicManager.Instance.PlayTrack("Music/Intro_Accelerate", targetVolume: 0.60f, fadeSeconds: 1.15f, loop: false, restartIfSame: true);
        }

        // Smoothly crossfade from While_Accelerate.mp3 -> Showroom_Loop once the car drifts to a stop & orbits!
        if (elapsed >= T_PARKED && !startedShowroomMusic)
        {
            startedShowroomMusic = true;
            PulseMusicManager.Instance.PlayTrack("Music/Showroom_Loop", targetVolume: 0.48f, fadeSeconds: 2.6f, loop: true);
        }
    }

    void UpdateContainerAndDoors(float dt)
    {
        if (craneBeaconLight != null)
        {
            float pulse = elapsed < T_DOORS_START ? (0.5f + 0.5f * Mathf.Sin(elapsed * 5.8f)) : 0f;
            craneBeaconLight.intensity = pulse * 20f;
        }

        // Act 1: Crane lowers the heavy shipping container with winch sound
        float dropT = Mathf.Clamp01(elapsed / T_TOUCHDOWN);
        float dropEase = dropT < 0.90f
            ? Mathf.SmoothStep(0f, 0.97f, dropT / 0.90f)
            : Mathf.Lerp(0.97f, 1.0f, (dropT - 0.90f) / 0.10f);
        float y = Mathf.Lerp(6.4f, 0f, dropEase);

        if (containerRoot != null)
        {
            containerRoot.position = ContainerFloorPos + Vector3.up * y;
            UpdateHoistCables();
        }

        if (craneWinchSource != null)
        {
            if (elapsed < T_TOUCHDOWN)
            {
                // Slight pitch drop as crane decelerates near floor
                craneWinchSource.pitch = Mathf.Lerp(1.04f, 0.84f, dropT);
            }
            else if (craneWinchSource.isPlaying)
            {
                craneWinchSource.Stop();
            }
        }

        if (elapsed >= T_TOUCHDOWN && !playedThud)
        {
            playedThud = true;
            shakeTimer = 0.62f;
            if (sfxSource != null && thudClip != null) sfxSource.PlayOneShot(thudClip, 0.82f);
            if (dropDustPS != null) dropDustPS.Emit(68);
        }

        // Act 2: Steel locking bars clank + heavy container doors groan/creak wide open!
        if (elapsed >= T_DOORS_START)
        {
            if (!playedDoors)
            {
                playedDoors = true;
                if (sfxSource != null && doorOpenClip != null) sfxSource.PlayOneShot(doorOpenClip, 0.62f);
            }
            float doorT = Mathf.Clamp01((elapsed - T_DOORS_START) / (T_DOORS_END - T_DOORS_START));
            float doorEase = 1f - Mathf.Pow(1f - doorT, 3f);
            float openAngle = Mathf.Lerp(0f, 122f, doorEase);
            if (leftDoorPivot != null) leftDoorPivot.localRotation = Quaternion.Euler(0f, openAngle, 0f);
            if (rightDoorPivot != null) rightDoorPivot.localRotation = Quaternion.Euler(0f, -openAngle, 0f);
        }
    }

    void UpdateCarChoreography(float dt)
    {
        if (carRoot == null) return;

        if (elapsed < T_LAUNCH)
        {
            float cy = containerRoot != null ? containerRoot.position.y : 0f;
            Vector3 p = CarStartPos + Vector3.up * cy;
            carRoot.SetPositionAndRotation(p, Quaternion.Euler(0f, 180f, 0f));
            prevCarPos = p;
        }

        // Sharp LED headlight ignite + NFSU2 underglow + cold-start bark!
        if (elapsed >= T_HEADLIGHTS && !headlightsTriggered)
        {
            headlightsTriggered = true;
            if (underglow != null) underglow.SetUnderglow(underglow.GlowColor, true);
            if (sfxSource != null && ignitionClip != null) sfxSource.PlayOneShot(ignitionClip, 0.36f);
            if (engineSource != null && !engineSource.isPlaying)
            {
                engineSource.volume = 0.055f;
                engineSource.pitch = 0.80f;
                engineSource.Play();
            }
        }

        if (headlightsTriggered)
        {
            float hlT = Mathf.Clamp01((elapsed - T_HEADLIGHTS) / 0.14f);
            float parkDim = elapsed > T_PARKED ? Mathf.Lerp(1f, 0.62f, Mathf.Clamp01((elapsed - T_PARKED) / 1.5f)) : 1f;
            float intensity = Mathf.Lerp(0f, 120f, hlT) * parkDim;
            if (headSpotL != null) headSpotL.intensity = intensity;
            if (headSpotR != null) headSpotR.intensity = intensity;
            if (coneMat != null)
            {
                float ca = Mathf.Lerp(0f, 0.28f, hlT) * parkDim;
                Color cc = new Color(0.84f, 0.94f, 1.00f, ca);
                if (coneMat.HasProperty("_BaseColor")) coneMat.SetColor("_BaseColor", cc);
                if (coneMat.HasProperty("_Color")) coneMat.SetColor("_Color", cc);
            }
        }

        // Act 3 (~13.25s): High-Speed Arcade Acceleration (240m runway!) + 3 Massive Arcade Powerslides -> Hero Drift-Stop!
        if (elapsed >= T_LAUNCH && elapsed <= T_PARKED)
        {
            float u = Mathf.Clamp01((elapsed - T_LAUNCH) / (T_PARKED - T_LAUNCH));

            // Aggressive acceleration curve: rockets up to ~40 m/s (~145 km/h) down the 240m corridor, then hard drift-brakes to 0!
            float s = u < 0.22f
                ? Mathf.Pow(u / 0.22f, 1.65f) * 0.20f
                : (u < 0.80f
                    ? 0.20f + ((u - 0.22f) / 0.58f) * 0.68f
                    : 0.88f + (1f - Mathf.Pow(1f - (u - 0.80f) / 0.20f, 2.5f)) * 0.12f);

            float z = Mathf.Lerp(CarStartPos.z, CarParkPos.z, s);

            // Wide arcade S-slalom across the 34m warehouse (-8.5m left -> +8.5m right -> sweep back to 0m hero pad!)
            float slalomX = Mathf.Sin(s * Mathf.PI * 2.5f) * -8.6f
                          * Mathf.SmoothStep(0.14f, 0.30f, u)
                          * (1f - Mathf.SmoothStep(0.80f, 0.97f, u));
            Vector3 nextPos = new Vector3(slalomX, CarParkPos.y, z);
            Vector3 moveDelta = nextPos - prevCarPos;
            float stepDist = moveDelta.magnitude;

            // Three big arcade drift bursts:
            //   Drift 1 (u: 0.22..0.46): Wide +48° left-sweeping powerslide
            //   Drift 2 (u: 0.48..0.72): Snap transition -46° right-sweeping counter-drift
            //   Drift 3 (u: 0.74..0.96): Final dramatic +42° handbrake drift-to-stop right under the spotlight!
            float drift1 = Mathf.Sin(Mathf.Clamp01((u - 0.22f) / 0.24f) * Mathf.PI);
            float drift2 = Mathf.Sin(Mathf.Clamp01((u - 0.48f) / 0.24f) * Mathf.PI);
            float drift3 = Mathf.Sin(Mathf.Clamp01((u - 0.74f) / 0.22f) * Mathf.PI);
            float slipDeg = drift1 * 48f - drift2 * 46f + drift3 * 42f;
            float driftMag = Mathf.Max(drift1, Mathf.Max(drift2, drift3));

            float baseYaw = 180f;
            if (stepDist > 1e-5f)
                baseYaw = Mathf.Atan2(moveDelta.x, moveDelta.z) * Mathf.Rad2Deg;

            float finalYaw = Mathf.LerpAngle(baseYaw + slipDeg, 180f, Mathf.SmoothStep(0.88f, 1.0f, u));

            // Dynamic launch squat, hard brake dive, and arcade drift body roll
            float launchSquat = Mathf.Sin(Mathf.Clamp01(u / 0.18f) * Mathf.PI) * -2.6f;
            float brakeDive   = Mathf.Sin(Mathf.Clamp01((u - 0.80f) / 0.20f) * Mathf.PI) * 1.9f;
            float bodyRoll    = -(drift1 * 3.4f - drift2 * 3.2f + drift3 * 2.8f);

            carRoot.SetPositionAndRotation(nextPos, Quaternion.Euler(launchSquat + brakeDive, finalYaw, bodyRoll));
            prevCarPos = nextPos;

            // REAL HIGH-SPEED WHEEL SPIN + BURNOUT SLIP + LOCKED COUNTER-STEERING FRONT WHEELS!
            float rollingDeg = (stepDist / 0.34f) * Mathf.Rad2Deg;
            float burnoutBonus = (u < 0.14f ? 780f * dt : 0f) + driftMag * 950f * dt;
            float counterSteerDeg = Mathf.Clamp(-slipDeg * 0.68f, -32f, 32f);
            ApplyWheelSpinAndSteer(rollingDeg, rollingDeg + burnoutBonus, counterSteerDeg);

            // Minimal, punchy multi-gear engine revving (1st -> 2nd -> 3rd pull without being obnoxious!)
            if (engineSource != null)
            {
                float gearRev = u < 0.18f ? Mathf.Lerp(0.35f, 1.00f, u / 0.18f)
                              : (u < 0.46f ? Mathf.Lerp(0.62f, 1.00f, (u - 0.18f) / 0.28f)
                              : (u < 0.80f ? Mathf.Lerp(0.70f, 1.00f, (u - 0.46f) / 0.34f)
                              : Mathf.Lerp(0.85f, 0.08f, (u - 0.80f) / 0.20f)));
                engineSource.volume = Mathf.Lerp(0.05f, 0.20f, gearRev);
                engineSource.pitch  = Mathf.Lerp(0.82f, 1.72f, gearRev);
            }

            if (drift1 > 0.35f && !playedDrift1) { playedDrift1 = true; PlayDriftScreech(0.28f); }
            if (drift2 > 0.35f && !playedDrift2) { playedDrift2 = true; PlayDriftScreech(0.28f); }
            if (drift3 > 0.35f && !playedDrift3) { playedDrift3 = true; PlayDriftScreech(0.26f); }

            float smokeRate = (u < 0.14f ? 36f : 0f) + (driftMag > 0.18f ? 72f * driftMag : 0f);
            SetSmokeRate(smokeRate);
        }
        else if (elapsed > T_PARKED)
        {
            carRoot.SetPositionAndRotation(CarParkPos, Quaternion.Euler(0f, 180f, 0f));
            ApplyWheelSpinAndSteer(0f, 0f, 0f);
            SetSmokeRate(0f);
            if (engineSource != null)
                engineSource.volume = Mathf.MoveTowards(engineSource.volume, 0f, dt * 0.18f);
        }
    }

    void PlayDriftScreech(float vol)
    {
        if (sfxSource != null && driftScrubClip != null) sfxSource.PlayOneShot(driftScrubClip, vol);
    }

    void SetSmokeRate(float rate)
    {
        if (driftSmokeL != null) { var em = driftSmokeL.emission; em.rateOverTime = rate; }
        if (driftSmokeR != null) { var em = driftSmokeR.emission; em.rateOverTime = rate; }
    }

    void UpdateCameraChoreography(float dt)
    {
        if (mainCam == null) return;

        Vector3 targetPos;
        Vector3 lookTarget;
        float targetFov = 40f;

        if (elapsed < T_DOORS_START)
        {
            // Act 1: Gritty low wide shot watching the heavy shipping container descend into the dark bay
            float t = Mathf.Clamp01(elapsed / T_DOORS_START);
            targetPos = Vector3.Lerp(new Vector3(-6.0f, 1.25f, ContainerFloorPos.z - 10.8f),
                                     new Vector3(-4.2f, 1.05f, ContainerFloorPos.z - 8.6f), t);
            lookTarget = containerRoot != null ? containerRoot.position + Vector3.up * 1.45f : ContainerFloorPos + Vector3.up * 1.5f;
            targetFov = Mathf.Lerp(44f, 40f, t);
        }
        else if (elapsed < T_LAUNCH)
        {
            // Act 2: Tight low front-quarter push-in as container doors creak open & headlights ignite
            float t = Mathf.Clamp01((elapsed - T_DOORS_START) / (T_LAUNCH - T_DOORS_START));
            targetPos = Vector3.Lerp(new Vector3(-4.2f, 1.05f, ContainerFloorPos.z - 8.6f),
                                     new Vector3(-2.6f, 0.84f, ContainerFloorPos.z - 7.4f), t);
            lookTarget = CarStartPos + Vector3.up * 0.62f;
            targetFov = Mathf.Lerp(40f, 34f, t);
        }
        else if (elapsed < T_PARKED)
        {
            // Act 3: High-speed dynamic chase & low arcade drift-cam sweeping through all 3 drifts!
            float t = Mathf.Clamp01((elapsed - T_LAUNCH) / (T_PARKED - T_LAUNCH));
            Vector3 carPos = carRoot != null ? carRoot.position : CarParkPos;

            if (t < 0.25f)
            {
                // Low aggressive launch chase pulling back as the car rockets out of the container
                float lt = t / 0.25f;
                Vector3 off = Vector3.Lerp(new Vector3(-3.2f, 0.88f, -5.6f), new Vector3(-4.2f, 1.35f, 6.2f), lt);
                targetPos = carPos + off;
                targetFov = Mathf.Lerp(36f, 54f, lt);
            }
            else if (t < 0.78f)
            {
                // Dynamic swinging arcade drift camera alternating sides across the big S-drifts!
                float dtNorm = (t - 0.25f) / 0.53f;
                float swingX = Mathf.Sin(dtNorm * Mathf.PI * 2f) * 5.8f;
                Vector3 off = new Vector3(swingX, 1.45f, 6.6f);
                targetPos = carPos + off;
                targetFov = 52f;
            }
            else
            {
                // Smooth cinematic sweep into the exact starting point of the gritty spotlight orbit
                float rt = (t - 0.78f) / 0.22f;
                float ease = rt * rt * (3f - 2f * rt);
                Vector3 driftEndCam = carPos + new Vector3(-4.8f, 1.20f, -5.4f);
                Vector3 parkOrbitStart = ComputeOrbitPosition(-32f, 5.25f, 13.0f);
                targetPos = Vector3.Lerp(driftEndCam, parkOrbitStart, ease);
                targetFov = Mathf.Lerp(50f, 38f, ease);
            }
            lookTarget = carPos + Vector3.up * 0.68f;
        }
        else
        {
            // Act 4: Extremely gradual 3.6 deg/s hero orbit around the gleaming car in the dark spotlight
            orbitAngleDeg += 3.6f * dt;
            float breath = elapsed - T_PARKED;
            float dist = 5.25f + Mathf.Sin(breath * 0.14f) * 0.28f;
            float pitch = 13.0f + Mathf.Sin(breath * 0.11f) * 2.4f;
            targetPos = ComputeOrbitPosition(orbitAngleDeg, dist, pitch);
            lookTarget = CarParkPos + Vector3.up * 0.68f;
            targetFov = 38f;
        }

        if (shakeTimer > 0f)
        {
            shakeTimer -= dt;
            float mag = Mathf.Clamp01(shakeTimer / 0.62f) * 0.24f;
            targetPos += new Vector3(Mathf.Sin(elapsed * 58f) * mag * 0.45f, Mathf.Cos(elapsed * 74f) * mag, 0f);
        }

        float smooth = elapsed < 0.05f ? 1f : (1f - Mathf.Exp(-6.8f * dt));
        mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, targetPos, smooth);
        Quaternion wantRot = Quaternion.LookRotation((lookTarget - mainCam.transform.position).normalized, Vector3.up);
        mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, wantRot, smooth);
        mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, targetFov, smooth);
    }

    Vector3 ComputeOrbitPosition(float yawDeg, float dist, float pitchDeg)
    {
        float yRad = yawDeg * Mathf.Deg2Rad;
        float pRad = pitchDeg * Mathf.Deg2Rad;
        Vector3 pivot = CarParkPos + Vector3.up * 0.72f;
        Vector3 off = new Vector3(
            Mathf.Sin(yRad) * Mathf.Cos(pRad) * dist,
            Mathf.Sin(pRad) * dist,
            -Mathf.Cos(yRad) * Mathf.Cos(pRad) * dist);
        Vector3 p = pivot + off;
        p.y = Mathf.Clamp(p.y, 0.72f, 4.6f);
        return p;
    }

    void UpdateIntroUI(float dt)
    {
        if (skipHintTxt != null)
            skipHintTxt.gameObject.SetActive(elapsed < T_PARKED);

        if (titleGroup != null && elapsed >= T_PARKED)
        {
            titleGroup.alpha = Mathf.MoveTowards(titleGroup.alpha, 1f, dt * 0.65f);
            if (pressEnterTxt != null)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 2.6f);
                Color c = pressEnterTxt.color;
                pressEnterTxt.color = new Color(c.r, c.g, c.b, pulse);
            }
        }
    }

    // ================= GRITTY PROCEDURAL AUDIO SYNTHESIS =================

    // 1. Industrial electric crane winch motor hum + rhythmic steel chain ratchet rattle
    static AudioClip MakeCraneWinchLoop(float dur, int sr)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        var rng = new System.Random(101);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            // Electric hoist motor whine (112 Hz + 224 Hz + faint 336 Hz)
            float motor = Mathf.Sin(2f * Mathf.PI * 112f * t) * 0.35f
                        + Mathf.Sin(2f * Mathf.PI * 224f * t) * 0.18f
                        + Mathf.Sin(2f * Mathf.PI * 336f * t) * 0.08f;

            // Rhythmic steel hoist chain / pulley ratchet ticks (~7.5 ticks/sec)
            float tickPhase = (t * 7.5f) % 1f;
            float tickEnv = Mathf.Exp(-38f * tickPhase);
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = 0.72f * lp + 0.28f * w;
            float ratchet = (Mathf.Sin(2f * Mathf.PI * 640f * t) * 0.35f + lp * 0.65f) * tickEnv * 0.42f;

            data[i] = Mathf.Clamp((motor + ratchet) * 0.48f, -0.9f, 0.9f);
        }
        var clip = AudioClip.Create("Intro_CraneWinch", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 2. Massive metallic shipping container impact slam + concrete sub-bass shockwave
    static AudioClip MakeContainerImpactClip(int sr)
    {
        float dur = 1.45f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        var rng = new System.Random(42);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float subEnv = Mathf.Exp(-4.2f * t);
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(78f, 24f, Mathf.Clamp01(t * 3.2f)) * t) * subEnv;
            // Hollow corrugated steel cargo box clang/resonance
            float boxClang = (Mathf.Sin(2f * Mathf.PI * 142f * t) * 0.45f
                            + Mathf.Sin(2f * Mathf.PI * 268f * t) * 0.25f
                            + Mathf.Sin(2f * Mathf.PI * 412f * t) * 0.12f) * Mathf.Exp(-7.5f * t);
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = 0.88f * lp + 0.12f * w;
            float crunch = lp * Mathf.Exp(-9.0f * t) * 0.55f;
            data[i] = Mathf.Clamp((sub * 0.95f + boxClang * 0.50f + crunch) * 0.88f, -0.98f, 0.98f);
        }
        var clip = AudioClip.Create("Intro_ContainerImpact", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 3. Heavy container steel latch clanks followed by rusty metallic hinge groan/creak as doors swing wide
    static AudioClip MakeHeavyDoorsOpeningClip(int sr)
    {
        float dur = 1.85f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        var rng = new System.Random(77);
        float bp = 0f;
        float creakPhase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            // Dual heavy steel locking-bar clanks at t=0.0s and t=0.18s
            float clank1 = Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-24f * t) * 0.65f;
            float clank2 = t > 0.18f ? Mathf.Sin(2f * Mathf.PI * 255f * (t - 0.18f)) * Mathf.Exp(-20f * (t - 0.18f)) * 0.55f : 0f;

            // Metallic hinge creak/groan from t=0.25s to t=1.65s
            float creak = 0f;
            if (t > 0.25f && t < 1.68f)
            {
                float ct = (t - 0.25f) / 1.43f;
                float env = Mathf.Sin(ct * Mathf.PI);
                float freq = 185f + 65f * Mathf.Sin(ct * 9.5f) - ct * 45f;
                creakPhase += 2f * Mathf.PI * freq / sr;
                // Saw-like gritty harmonic metal groan
                float grit = Mathf.Sin(creakPhase) * 0.55f
                           + Mathf.Sin(creakPhase * 2.02f) * 0.30f
                           + Mathf.Sin(creakPhase * 3.07f) * 0.15f;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                bp = 0.85f * bp + 0.15f * w;
                creak = (grit * 0.42f + bp * 0.22f) * env;
            }
            data[i] = Mathf.Clamp((clank1 + clank2 + creak) * 0.72f, -0.95f, 0.95f);
        }
        var clip = AudioClip.Create("Intro_DoorsOpen", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeTensionDroneLoop(float dur, int sr)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float pulse = 0.70f + 0.30f * Mathf.Sin(2f * Mathf.PI * (t / dur) * 2f);
            float sub = Mathf.Sin(2f * Mathf.PI * 36f * t) * 0.65f
                      + Mathf.Sin(2f * Mathf.PI * 54f * t) * 0.26f
                      + Mathf.Sin(2f * Mathf.PI * 108f * t) * 0.08f;
            data[i] = sub * pulse * 0.58f;
        }
        var clip = AudioClip.Create("Intro_TensionDrone", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeColdStartBarkClip(int sr)
    {
        float dur = 0.85f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-3.2f * t);
            float freq = Mathf.Lerp(125f, 64f, Mathf.Clamp01(t / 0.65f));
            float s = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * (freq * 2f) * t) * 0.30f
                    + Mathf.Sin(2f * Mathf.PI * (freq * 3f) * t) * 0.14f;
            data[i] = Mathf.Clamp(s * env * 0.68f, -0.9f, 0.9f);
        }
        var clip = AudioClip.Create("Intro_ColdStart", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeMinimalEngineLoop(float dur, int sr)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float f = 64f;
            float s = Mathf.Sin(2f * Mathf.PI * f * t) * 0.52f
                    + Mathf.Sin(2f * Mathf.PI * (f * 2f) * t) * 0.30f
                    + Mathf.Sin(2f * Mathf.PI * (f * 3f) * t) * 0.15f;
            data[i] = s * 0.45f;
        }
        var clip = AudioClip.Create("Intro_MinimalEngine", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Clean, realistic wet-asphalt rubber scrub/hiss (NO tonal sine-wave ghost wobble!)
    static AudioClip MakeWetTireScrubClip(int sr)
    {
        float dur = 1.95f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        var rng = new System.Random(99);
        float lp1 = 0f, lp2 = 0f, hpPrev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Band-pass filtered noise (rough asphalt tire hiss + wet spray)
            lp1 = 0.82f * lp1 + 0.18f * w;
            lp2 = 0.94f * lp2 + 0.06f * lp1;
            float band = lp1 - lp2;
            float hiss = w - hpPrev;
            hpPrev = 0.72f * hpPrev + 0.28f * w;
            data[i] = Mathf.Clamp((band * 1.35f + hiss * 0.22f) * env * 0.55f, -0.80f, 0.80f);
        }
        var clip = AudioClip.Create("Intro_WetTireScrub", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Procedural dark weathered oil-stained wet concrete floor texture
    static Texture2D CreateGrittyWetConcreteTexture()
    {
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float n1 = Mathf.PerlinNoise(x * 0.03f + 3.1f, y * 0.03f + 7.4f);
            float n2 = Mathf.PerlinNoise(x * 0.11f + 19.2f, y * 0.11f + 11.8f);
            float stain = Mathf.SmoothStep(0.42f, 0.72f, n1);
            float v = Mathf.Clamp01(0.065f + (n2 - 0.5f) * 0.035f - stain * 0.025f);
            px[y * sz + x] = new Color(v, v + 0.003f, v + 0.008f, 1f);
        }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // ================= HELPERS =================

    static GameObject MakePrim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Quaternion rot, Color col, float intensity, float range, float spotAngle, bool shadows)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = col;
        l.intensity = intensity;
        if (range > 0f) l.range = range;
        if (type == LightType.Spot) l.spotAngle = spotAngle;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        if (shadows) l.shadowStrength = 0.78f;
        return l;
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

    static Image MakeUiBox(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    static Text MakeUiText(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, string content, int fontSize, Color col, TextAnchor align, bool isDisplay)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = go.GetComponent<Text>();
        t.font = isDisplay ? PulseFonts.GetDisplayFont() : PulseFonts.GetUiFont();
        t.text = content;
        t.fontSize = PulseFonts.GetAdjustedSize(fontSize, isDisplay);
        t.fontStyle = FontStyle.Bold;
        t.color = col;
        t.alignment = align;
        t.alignByGeometry = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
