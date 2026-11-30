using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Runtime URP Post-Processing, Subtle Track Fog & Sense-of-Speed (SOS) Optical Director:
//  - Applies custom Pulse/Sky atmospheric cloud skybox + subtle track horizon fog
//  - ACES Filmic Tonemapping + crisp daylight Color Grading + selective HDR Bloom
//  - Speed & Nitrous-reactive Motion Blur, Wide-Angle Lens Distortion, Chromatic Aberration, and Vignette
public class PostProcessDirector : MonoBehaviour
{
    public CarController car;
    public CinematicCamera cinematicCam;

    [Header("Subtle Micro-Pixelated Look")]
    public bool enableSubtlePixelLook = true;
    [Range(0.35f, 1.0f)] public float pixelRenderScale = 0.68f;

    private Volume volume;
    private MotionBlur motionBlur;
    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private LensDistortion lensDistortion;

    private UniversalRenderPipelineAsset activeUrpAsset;
    private float savedRenderScale = 1f;
    private UpscalingFilterSelection savedUpscalingFilter = UpscalingFilterSelection.Auto;
    private bool modifiedUrpAsset = false;

    void Start()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        if (cinematicCam == null) cinematicCam = Object.FindAnyObjectByType<CinematicCamera>();

        ApplySubtlePixelLook();
        ApplyPulseSkyboxAndFog();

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

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(isNight ? 0.88f : 1.05f);
        bloom.intensity.Override(isNight ? 0.72f : 0.42f);
        bloom.scatter.Override(isNight ? 0.76f : 0.68f);
        bloom.highQualityFiltering.Override(true);

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.06f);
        color.contrast.Override(11f);
        color.saturation.Override(10f);

        vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.18f);
        vignette.smoothness.Override(0.42f);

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

    void ApplyPulseSkyboxAndFog()
    {
        var path = Object.FindAnyObjectByType<TrackPath>();
        bool isNight = path != null && path.isNightTrack;

        var skyShader = Shader.Find("Pulse/Sky");
        if (skyShader != null && (RenderSettings.skybox == null || RenderSettings.skybox.shader != skyShader))
        {
            var skyMat = new Material(skyShader) { name = "Pulse_Sky_Runtime" };
            RenderSettings.skybox = skyMat;
            DynamicGI.UpdateEnvironment();
        }

        if (cinematicCam == null || !cinematicCam.IsShowroomActive)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (isNight)
            {
                RenderSettings.fogColor = new Color(0.05f, 0.04f, 0.11f);
                RenderSettings.fogDensity = 0.00145f;
            }
            else
            {
                RenderSettings.fogColor = new Color(0.76f, 0.82f, 0.89f);
                RenderSettings.fogDensity = 0.00085f;
            }
        }
    }

    void Update()
    {
        if (car == null) return;
        bool inMenuOrVictory = cinematicCam != null && (cinematicCam.IsShowroomActive || cinematicCam.IsCinematicActive);
        float kmh = inMenuOrVictory ? 0f : car.SpeedKmh;
        bool nitro = !inMenuOrVictory && car.IsNitroActive;
        float udt = Time.unscaledDeltaTime;

        if (motionBlur != null)
        {
            float targetBlur = Mathf.Lerp(0f, 0.48f, Mathf.Clamp01((kmh - 95f) / 185f)) + (nitro ? 0.24f : 0f);
            motionBlur.intensity.Override(Mathf.Lerp(motionBlur.intensity.value, Mathf.Min(0.70f, targetBlur), 1f - Mathf.Exp(-7f * udt)));
        }

        if (chromaticAberration != null)
        {
            float targetCA = nitro ? 0.38f : Mathf.Lerp(0f, 0.14f, Mathf.Clamp01((kmh - 175f) / 120f));
            chromaticAberration.intensity.Override(Mathf.Lerp(chromaticAberration.intensity.value, targetCA, 1f - Mathf.Exp(-8f * udt)));
        }

        if (lensDistortion != null)
        {
            // Subtle wide-angle optical speed warp above 170 km/h and during Nitrous!
            float targetLD = -Mathf.Lerp(0f, 0.15f, Mathf.Clamp01((kmh - 170f) / 130f)) - (nitro ? 0.10f : 0f);
            lensDistortion.intensity.Override(Mathf.Lerp(lensDistortion.intensity.value, targetLD, 1f - Mathf.Exp(-6f * udt)));
        }

        if (vignette != null)
        {
            float targetVig = inMenuOrVictory ? 0.22f : Mathf.Lerp(0.16f, 0.30f, Mathf.Clamp01((kmh - 110f) / 180f)) + (nitro ? 0.08f : 0f);
            vignette.intensity.Override(Mathf.Lerp(vignette.intensity.value, targetVig, 1f - Mathf.Exp(-6f * udt)));
        }
    }
}
