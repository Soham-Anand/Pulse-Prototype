using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Runtime URP Broadcast Lighting, Glossy Car ReflectionProbe, Post-Processing & Sense-of-Speed Director:
//  - Upgrades directional sun intensity, crisp shadow depth, rich sky/ground Trilight ambient & clean haze
//  - Attaches a lightweight real-time ReflectionProbe tracking the player car for glossy sky/track reflections
//  - Applies custom Pulse/Sky atmospheric cloud skybox + ACES Filmic Tonemapping + Shadows/Midtones/Highlights
//  - Speed & Nitrous-reactive Motion Blur, Wide-Angle Lens Distortion, Chromatic Aberration, and Vignette
public class PostProcessDirector : MonoBehaviour
{
    public CarController car;
    public CinematicCamera cinematicCam;

    [Header("Subtle Micro-Pixelated Look")]
    public bool enableSubtlePixelLook = true;
    [Range(0.35f, 1.0f)] public float pixelRenderScale = 0.68f;

    [Header("Live Car Reflections")]
    public bool enableLiveCarReflections = true;

    private Volume volume;
    private MotionBlur motionBlur;
    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private LensDistortion lensDistortion;

    private ReflectionProbe carProbe;
    private int probeFrameCounter = 0;

    private UniversalRenderPipelineAsset activeUrpAsset;
    private float savedRenderScale = 1f;
    private UpscalingFilterSelection savedUpscalingFilter = UpscalingFilterSelection.Auto;
    private bool modifiedUrpAsset = false;

    void Start()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        if (cinematicCam == null) cinematicCam = Object.FindAnyObjectByType<CinematicCamera>();

        ApplySubtlePixelLook();
        ApplyPulseSkyboxAndLighting();
        SetupLiveCarReflectionProbe();

        var mainCam = Camera.main;
        if (mainCam != null)
        {
            var camData = mainCam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
        }

        var volGo = new GameObject("Pulse_PostVolume");
        volGo.transform.SetParent(transform, false);
        volume = volGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.weight = 1f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);

        var path = Object.FindAnyObjectByType<TrackPath>();
        bool isNight = path != null && path.isNightTrack;
        bool isSunset = path != null && path.isStuntTrack && !isNight;

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(isNight ? 1.08f : 0.88f);
        bloom.intensity.Override(isNight ? 0.44f : 0.44f);
        bloom.scatter.Override(isNight ? 0.60f : 0.68f);
        bloom.highQualityFiltering.Override(true);

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(isNight ? -0.36f : 0.24f);
        color.contrast.Override(isNight ? 28f : 23f);
        color.saturation.Override(isNight ? 10f : 16f);

        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(isNight ? -8f : (isSunset ? 12f : 5f));
        wb.tint.Override(isNight ? 0f : 0f);

        var split = profile.Add<SplitToning>(true);
        split.shadows.Override(isNight ? new Color(0.05f, 0.09f, 0.18f) : (isSunset ? new Color(0.20f, 0.16f, 0.32f) : new Color(0.14f, 0.20f, 0.32f)));
        split.highlights.Override(isNight ? new Color(0.86f, 0.94f, 1.00f) : (isSunset ? new Color(1.00f, 0.84f, 0.62f) : new Color(1.00f, 0.96f, 0.86f)));
        split.balance.Override(isNight ? -12f : 8f);

        var smh = profile.Add<ShadowsMidtonesHighlights>(true);
        smh.shadows.Override(isNight ? new Vector4(0.84f, 0.87f, 0.96f, 0f) : new Vector4(0.92f, 0.95f, 1.04f, 0f));
        smh.midtones.Override(isNight ? new Vector4(0.95f, 0.96f, 0.98f, 0f) : new Vector4(1.00f, 1.00f, 1.00f, 0f));
        smh.highlights.Override(isNight ? new Vector4(0.96f, 0.98f, 1.02f, 0f) : new Vector4(1.06f, 1.04f, 1.00f, 0f));

        if (isNight)
        {
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.20f);
            grain.response.Override(0.75f);
        }

        vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(isNight ? 0.28f : 0.16f);
        vignette.smoothness.Override(0.50f);

        motionBlur = profile.Add<MotionBlur>(true);
        motionBlur.mode.Override(MotionBlurMode.CameraOnly);
        motionBlur.quality.Override(MotionBlurQuality.Medium);
        motionBlur.intensity.Override(0f);

        chromaticAberration = profile.Add<ChromaticAberration>(true);
        chromaticAberration.intensity.Override(0f);

        lensDistortion = profile.Add<LensDistortion>(true);
        lensDistortion.intensity.Override(0f);
        lensDistortion.scale.Override(1.0f);

        volume.profile = profile;
    }

    void OnDisable() => RestoreUrpPixelLook();
    void OnDestroy() => RestoreUrpPixelLook();

    void ApplySubtlePixelLook()
    {
        if (!enableSubtlePixelLook) return;
        var urp = (QualitySettings.renderPipeline ?? GraphicsSettings.currentRenderPipeline) as UniversalRenderPipelineAsset;
        if (urp == null) return;
        activeUrpAsset = urp;
        savedRenderScale = urp.renderScale;
        savedUpscalingFilter = urp.upscalingFilter;
        urp.renderScale = Mathf.Clamp(pixelRenderScale, 0.35f, 1.0f);
        urp.upscalingFilter = UpscalingFilterSelection.Point;
        modifiedUrpAsset = true;
    }

    void RestoreUrpPixelLook()
    {
        if (!modifiedUrpAsset || activeUrpAsset == null) return;
        activeUrpAsset.renderScale = savedRenderScale;
        activeUrpAsset.upscalingFilter = savedUpscalingFilter;
        modifiedUrpAsset = false;
    }

    void SetupLiveCarReflectionProbe()
    {
        if (!enableLiveCarReflections || car == null) return;
        var pGo = new GameObject("Pulse_CarReflectionProbe");
        pGo.transform.SetParent(transform, false);
        carProbe = pGo.AddComponent<ReflectionProbe>();
        carProbe.mode = ReflectionProbeMode.Realtime;
        carProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        carProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        carProbe.resolution = 128;
        var path = Object.FindAnyObjectByType<TrackPath>();
        bool isNight = path != null && path.isNightTrack;
        carProbe.size = new Vector3(18f, 12f, 18f);
        carProbe.intensity = isNight ? 1.05f : 1.35f;
        carProbe.nearClipPlane = 0.8f;
        carProbe.farClipPlane = 260f;
        carProbe.boxProjection = false;
        carProbe.transform.position = car.transform.position + Vector3.up * 1.15f;
        carProbe.RenderProbe();
    }

    void ApplyPulseSkyboxAndLighting()
    {
        var path = Object.FindAnyObjectByType<TrackPath>();
        bool isNight = path != null && path.isNightTrack;
        bool isSunset = path != null && path.isStuntTrack && !isNight;

        var skyShader = Shader.Find("Pulse/Sky");
        if (skyShader != null && (RenderSettings.skybox == null || RenderSettings.skybox.shader != skyShader))
        {
            var skyMat = new Material(skyShader) { name = "Pulse_Sky_Runtime" };
            RenderSettings.skybox = skyMat;
        }

        // Upgrade directional sun light for crisp motorsport contrast & specular car highlights
        foreach (var l in Object.FindObjectsByType<Light>())
        {
            if (l.type != LightType.Directional || l.transform.root.name == "Pulse_ShowroomStudio") continue;
            if (isNight)
            {
                // Gritty low-key midnight moonlight so streetlamps & neon underglow carry the scene
                l.transform.rotation = Quaternion.Euler(24f, 148f, 0f);
                l.color = new Color(0.36f, 0.50f, 0.84f);
                l.intensity = 0.34f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.85f;
            }
            else if (isSunset)
            {
                l.color = new Color(1.00f, 0.78f, 0.50f);
                l.intensity = 2.42f;
                l.shadowStrength = 0.84f;
            }
            else
            {
                l.transform.rotation = Quaternion.Euler(30f, 142f, 0f);
                l.color = new Color(1.00f, 0.95f, 0.87f);
                l.intensity = 2.28f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.84f;
            }
            break;
        }

        if (cinematicCam == null || !cinematicCam.IsShowroomActive)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (isNight)
            {
                // Gritty dark midnight metropolis: deep inky shadows with subtle cool-urban bounce
                RenderSettings.ambientSkyColor = new Color(0.055f, 0.080f, 0.150f);
                RenderSettings.ambientEquatorColor = new Color(0.085f, 0.078f, 0.115f);
                RenderSettings.ambientGroundColor = new Color(0.025f, 0.026f, 0.036f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.026f, 0.030f, 0.056f);
                RenderSettings.fogDensity = 0.00130f;
            }
            else if (isSunset)
            {
                RenderSettings.ambientSkyColor = new Color(0.32f, 0.44f, 0.70f);
                RenderSettings.ambientEquatorColor = new Color(0.80f, 0.58f, 0.44f);
                RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.15f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.76f, 0.62f, 0.54f);
                RenderSettings.fogDensity = 0.00044f;
            }
            else
            {
                // Crisp sunlit daylight: rich sky-blue zenith fill + dark tarmac bounce (zero grey wash!)
                RenderSettings.ambientSkyColor = new Color(0.36f, 0.54f, 0.82f);
                RenderSettings.ambientEquatorColor = new Color(0.56f, 0.62f, 0.72f);
                RenderSettings.ambientGroundColor = new Color(0.14f, 0.15f, 0.18f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.68f, 0.80f, 0.94f);
                RenderSettings.fogDensity = 0.00036f;
            }
            RenderSettings.reflectionIntensity = isNight ? 1.38f : 1.28f;
            DynamicGI.UpdateEnvironment();
        }
    }

    void Update()
    {
        if (car == null) return;
        bool inShowroom = cinematicCam != null && cinematicCam.IsShowroomActive;
        bool inMenuOrVictory = cinematicCam != null && (inShowroom || cinematicCam.IsCinematicActive);

        // Keep live car reflection probe tracking the car on track (disabled inside Showroom so studio probe owns it)
        if (carProbe != null)
        {
            carProbe.enabled = !inShowroom;
            if (!inShowroom)
            {
                carProbe.transform.position = car.transform.position + Vector3.up * 1.15f;
                if (++probeFrameCounter % 6 == 0)
                    carProbe.RenderProbe();
            }
        }

        float kmh = inMenuOrVictory ? 0f : car.SpeedKmh;
        bool nitro = !inMenuOrVictory && car.IsNitroActive;
        float udt = Time.unscaledDeltaTime;

        if (motionBlur != null)
        {
            float targetBlur = Mathf.Lerp(0f, 0.44f, Mathf.Clamp01((kmh - 95f) / 185f)) + (nitro ? 0.22f : 0f);
            motionBlur.intensity.Override(Mathf.Lerp(motionBlur.intensity.value, Mathf.Min(0.65f, targetBlur), 1f - Mathf.Exp(-7f * udt)));
        }

        if (chromaticAberration != null)
        {
            float targetCA = nitro ? 0.36f : Mathf.Lerp(0f, 0.12f, Mathf.Clamp01((kmh - 175f) / 120f));
            chromaticAberration.intensity.Override(Mathf.Lerp(chromaticAberration.intensity.value, targetCA, 1f - Mathf.Exp(-8f * udt)));
        }

        if (lensDistortion != null)
        {
            float targetLD = -Mathf.Lerp(0f, 0.13f, Mathf.Clamp01((kmh - 170f) / 130f)) - (nitro ? 0.08f : 0f);
            lensDistortion.intensity.Override(Mathf.Lerp(lensDistortion.intensity.value, targetLD, 1f - Mathf.Exp(-6f * udt)));
        }

        if (vignette != null)
        {
            float targetVig = inMenuOrVictory ? 0.20f : Mathf.Lerp(0.14f, 0.26f, Mathf.Clamp01((kmh - 110f) / 180f)) + (nitro ? 0.08f : 0f);
            vignette.intensity.Override(Mathf.Lerp(vignette.intensity.value, targetVig, 1f - Mathf.Exp(-6f * udt)));
        }
    }
}
