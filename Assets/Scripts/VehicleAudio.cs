using UnityEngine;

// Musical, silky-smooth Hybrid Harmonic-Order + Physical-Waveguide + Acoustic-Formant DSP engine
// voiced for the Torche Torso (4.0L NA flat-six, 6 carbon ITBs, titanium X-pipe, 7-speed DCT).
//
// Voicing focus: rich, warm, and genuinely pleasant to drive for hours with zero harsh digital buzz:
//  - Pure musical flat-six harmonic progression: velvety 1.5/3.0/4.5 boxer purr down low,
//    seamlessly opening into a singing, harmonic 3/6/9/12 flat-six wail above 5,500 RPM
//  - Warm pink-filtered airflow (eliminates papery white-noise static hiss)
//  - Broad, natural acoustic body formants (low-Q musical resonance, zero piercing whistle)
//  - Lush 2-stage 6-ITB carbon airbox induction bloom + silky de-harshing top-end roll-off
//  - Round, warm overrun exhaust burbles & deep tactile DCT upshift thump-brap
[RequireComponent(typeof(AudioSource))]
public class VehicleAudio : MonoBehaviour
{
    public CarController car;

    [Header("Mix Levels")]
    [Range(0f, 1.5f)] public float masterVolume = 0.60f;
    [Range(0f, 1.5f)] public float exhaustLevel = 0.48f;
    [Range(0f, 1.5f)] public float subBassLevel = 0.52f;
    [Range(0f, 1.5f)] public float intakeItbLevel = 0.36f;
    [Range(0f, 1.5f)] public float exhaustPopLevel = 0.36f;
    [Range(0f, 1.5f)] public float tyreLevel = 0.46f;
    [Range(0f, 1.5f)] public float surfaceLevel = 0.64f;
    [Range(0f, 1.5f)] public float windLevel = 0.28f;
    [Range(0f, 1.5f)] public float gearboxWhineLevel = 0.08f;
    [Range(0f, 1.0f)] public float trackAmbience = 0.16f;

    // --- Thread-safe parameters written on main thread, read on audio thread ---
    private float targetRpm = 900f;
    private float targetLoad = 0f;
    private float targetSpeedMs = 0f;
    private float targetTireSlip = 0f;
    private float targetTirePan = 0f;
    private float targetCurb = 0f;
    private float targetGravel = 0f;
    private float targetGrass = 0f;
    private float targetNitro = 0f;
    private float idleRpm = 900f;
    private float redlineRpm = 9000f;
    private bool active = false;

    private volatile int upshiftTrigger = 0;
    private volatile int downshiftTrigger = 0;
    private volatile float upshiftRpmSnap = 7000f;
    private volatile float throttleStabTrigger = 0f;

    // Main-thread state (couples true engine mechanics + road speed with smooth shift glides)
    private int lastGear = 1;
    private float prevLoad = 0f;
    private float liftoffTimer = 0f;
    private float lastCoupledRpm = 900f;
    private float shiftFromRpm = 900f;
    private float shiftGlideTimer = 0f;
    private float shiftGlideDur = 0.10f;
    private AudioSource dspSource;

    // --- Audio-thread DSP state ---
    private float sampleRate = 48000f;
    private double crankPhase = 0.0;      // 0..1 per 720° 4-stroke cycle
    private double whinePhase = 0.0;
    private double kerbPhase = 0.0;
    private float lopePhase = 0f;
    private float limiterPhase = 0f;
    private float pinkState = 0f;
    private float brownState = 0f;

    private float smoothRpm = 900f;
    private float smoothLoad = 0f;
    private float smoothValves = 0f;
    private float smoothSpeed = 0f;
    private float smoothSlip = 0f;
    private float smoothCurb = 0f;
    private float smoothGravel = 0f;
    private float smoothGrass = 0f;

    private float shiftCutEnv = 0f;
    private float upshiftBrapEnv = 0f;
    private float upshiftStrength = 1f;
    private float downshiftBlipEnv = 0f;
    private float throttleBarkEnv = 0f;
    private float popEnv = 0f;
    private float popIsSharp = 0f;
    private float popCooldown = 0f;
    private uint rngState = 0x7E31A95Bu;

    // Firing order 1-6-2-4-3-5: Left bank (0,2,4), Right bank (1,3,5)
    private static readonly float[] CylBaseGain = { 1.01f, 0.97f, 1.03f, 0.98f, 1.01f, 0.96f };
    private static readonly float[] CylAngleOffset = { 0.000f, 0.0020f, -0.0016f, 0.0022f, -0.0018f, 0.0015f };
    private readonly float[] cylRandGain = { 1f, 1f, 1f, 1f, 1f, 1f };
    private readonly float[] cylRandJitter = { 0f, 0f, 0f, 0f, 0f, 0f };
    private int lastCylIdx = -1;
    private float harmonicDrift = 1f;

    // Physical waveguide delay lines
    private WaveguidePipe headerLeft;
    private WaveguidePipe headerRight;
    private WaveguidePipe titaniumCollector;
    private WaveguidePipe intakePlenum;
    private WaveguidePipe reflectL1, reflectR1, reflectL2, reflectR2;

    // Warm, musical acoustic filters (gentle Q -> zero harsh resonant ringing!)
    private Biquad subLp = new Biquad();
    private Biquad exhaustSilkLp1 = new Biquad();
    private Biquad exhaustSilkLp2 = new Biquad();
    private Biquad formantWarmth = new Biquad();     // ~185 Hz rich boxer warmth
    private Biquad formantMidBody = new Biquad();    // ~480 Hz velvety flat-six body
    private Biquad formantBrass = new Biquad();      // ~1,120 Hz musical brassy sing
    private Biquad formantTiSing = new Biquad();     // ~2,180 Hz silky 9,000 RPM titanium wail
    private Biquad decelVacuumBp = new Biquad();
    private Biquad airboxHelmholtz1 = new Biquad();
    private Biquad airboxHelmholtz2 = new Biquad();
    private Biquad intakeLp = new Biquad();
    private Biquad tyreScrubBp = new Biquad();
    private Biquad tyreSquealBp1 = new Biquad();
    private Biquad tyreSquealBp2 = new Biquad();
    private Biquad gravelBp = new Biquad();
    private Biquad kerbLp = new Biquad();
    private Biquad windLp = new Biquad();
    private Biquad nitroJetBp = new Biquad();
    private Biquad nitroPurgeBp = new Biquad();
    private float smoothNitro = 0f;
    private float prevNitroTarget = 0f;
    private float nitroIgniteEnv = 0f;
    private float nitroPurgeEnv = 0f;
    private double nitroTurbinePhase = 0.0;
    private float dcL_x, dcL_y, dcR_x, dcR_y;

    void Awake()
    {
        if (car == null) car = GetComponent<CarController>();
        sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000f;

        headerLeft = new WaveguidePipe(1024);
        headerRight = new WaveguidePipe(1024);
        titaniumCollector = new WaveguidePipe(1024);
        intakePlenum = new WaveguidePipe(512);
        reflectL1 = new WaveguidePipe(1024);
        reflectR1 = new WaveguidePipe(1024);
        reflectL2 = new WaveguidePipe(2048);
        reflectR2 = new WaveguidePipe(2048);

        dspSource = GetComponent<AudioSource>();
        if (dspSource == null) dspSource = gameObject.AddComponent<AudioSource>();
        dspSource.spatialBlend = 0f;
        dspSource.loop = true;
        dspSource.volume = 1f;
        dspSource.playOnAwake = false;

        int sr = Mathf.RoundToInt(sampleRate);
        dspSource.clip = AudioClip.Create("PulseDSP_TorcheTorso_Silk", sr, 1, sr, false);
    }

    void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (car != null)
        {
            lastGear = car.CurrentGear;
            idleRpm = car.idleRpm;
            redlineRpm = car.redlineRpm;

        }
        ConfigureFilters();
        active = true;
        if (dspSource != null && !dspSource.isPlaying) dspSource.Play();
    }

    void OnEnable()
    {
        active = true;
        if (dspSource != null && dspSource.clip != null && !dspSource.isPlaying) dspSource.Play();
    }

    void OnDisable()
    {
        active = false;
    }

    void ConfigureFilters()
    {
        subLp.SetLowpass(145f, 0.78f, sampleRate);
        exhaustSilkLp1.SetLowpass(3800f, 0.707f, sampleRate);
        exhaustSilkLp2.SetLowpass(4800f, 0.707f, sampleRate);
        formantWarmth.SetBandpass(185f, 0.85f, sampleRate);
        formantMidBody.SetBandpass(480f, 1.05f, sampleRate);
        formantBrass.SetBandpass(1120f, 1.25f, sampleRate);
        formantTiSing.SetBandpass(2180f, 1.45f, sampleRate);
        decelVacuumBp.SetBandpass(275f, 1.20f, sampleRate);
        airboxHelmholtz1.SetBandpass(205f, 1.15f, sampleRate);
        airboxHelmholtz2.SetBandpass(540f, 1.35f, sampleRate);
        intakeLp.SetLowpass(2600f, 0.707f, sampleRate);
        tyreScrubBp.SetBandpass(440f, 1.15f, sampleRate);
        tyreSquealBp1.SetBandpass(790f, 5.5f, sampleRate);
        tyreSquealBp2.SetBandpass(1260f, 7.0f, sampleRate);
        gravelBp.SetBandpass(980f, 0.85f, sampleRate);
        kerbLp.SetLowpass(115f, 1.05f, sampleRate);
        windLp.SetLowpass(360f, 0.707f, sampleRate);
        nitroJetBp.SetBandpass(920f, 1.15f, sampleRate);
        nitroPurgeBp.SetBandpass(3100f, 1.60f, sampleRate);
    }

    void Update()
    {
        if (car == null) return;

        float dt = Time.deltaTime;
        idleRpm = car.idleRpm;
        redlineRpm = car.redlineRpm;
        float speedMs = car.SpeedKmh / 3.6f;
        targetSpeedMs = speedMs;
        targetTireSlip = car.MaxTireSlip;
        targetTirePan = car.TireSlipPan;
        targetCurb = car.CurbContact;
        targetGravel = car.GravelContact;
        targetGrass = car.GrassContact;
        targetNitro = car.IsNitroActive ? 1f : 0f;

        // 1. Couple true engine RPM with road-speed theoretical RPM so kerbs/bumps never cause jumps,
        //    while wheelspin, drifting, launch clutch slip, and grid revving stay 100% engine-driven.
        float engineRpm = Mathf.Clamp(car.Rpm, idleRpm * 0.85f, redlineRpm * 1.04f);
        int gear = car.CurrentGear;
        float wheelRadius = car.rearLeft != null ? car.rearLeft.radius : 0.34f;
        float gearRatio = car.IsReversing
            ? car.reverseRatio
            : (car.gearRatios != null && car.gearRatios.Length > 0
                ? car.gearRatios[Mathf.Clamp(gear - 1, 0, car.gearRatios.Length - 1)]
                : 1f);
        float wheelRpmFromRoad = (speedMs / Mathf.Max(0.15f, 2f * Mathf.PI * wheelRadius)) * 60f;
        float roadCoupledRpm = Mathf.Clamp(wheelRpmFromRoad * gearRatio * car.finalDrive, idleRpm, redlineRpm * 1.02f);

        bool freeRevOrSlip = car.launchHold || car.IsDrifting || speedMs < 4.5f || car.MaxTireSlip > 0.26f;
        float roadBlend = freeRevOrSlip ? 0f : Mathf.Lerp(0.42f, 0f, Mathf.Clamp01((car.MaxTireSlip - 0.10f) / 0.16f));
        float coupledRpm = Mathf.Lerp(engineRpm, roadCoupledRpm, roadBlend);

        // 2. Smooth dual-clutch gear-shift RPM glide (prevents abrupt pitch jumps on shifts)
        if (gear != lastGear && !car.IsReversing)
        {
            shiftFromRpm = lastCoupledRpm;
            if (gear > lastGear)
            {
                upshiftRpmSnap = lastCoupledRpm;
                upshiftTrigger = 1;
                shiftGlideDur = 0.11f;
            }
            else
            {
                downshiftTrigger = 1;
                shiftGlideDur = 0.085f;
            }
            shiftGlideTimer = shiftGlideDur;
        }
        lastGear = gear;

        if (shiftGlideTimer > 0f)
        {
            shiftGlideTimer = Mathf.Max(0f, shiftGlideTimer - dt);
            float u = 1f - (shiftGlideTimer / Mathf.Max(0.01f, shiftGlideDur));
            float ease = u * u * (3f - 2f * u);
            coupledRpm = Mathf.Lerp(shiftFromRpm, coupledRpm, ease);
        }
        lastCoupledRpm = coupledRpm;
        targetRpm = Mathf.Clamp(coupledRpm, idleRpm * 0.85f, redlineRpm * 1.04f);

        // 3. Real combustion + aero load (combines pedal, torque curve, and high-speed drag load)
        float pedal = car.IsReversing ? car.BrakeInput : car.ThrottleInput;
        float torqueFrac = Mathf.Clamp01(VehicleMath.TorsoTorqueNm(targetRpm) / VehicleMath.TorsoPeakTorque);
        float speedLoad = Mathf.Clamp01((speedMs * speedMs) / (82f * 82f)) * 0.26f;
        targetLoad = Mathf.Clamp01(pedal * (0.64f + 0.36f * torqueFrac + speedLoad));

        float loadDelta = pedal - prevLoad;
        if (loadDelta > 0.22f && targetRpm > 1800f)
            throttleStabTrigger = Mathf.Max(throttleStabTrigger, Mathf.Clamp01(loadDelta * 1.4f));

        if (prevLoad > 0.22f && pedal < 0.08f && targetRpm > 3000f)
            liftoffTimer = 2.4f;
        else if (pedal > 0.14f)
            liftoffTimer = 0f;
        else if (liftoffTimer > 0f)
            liftoffTimer = Mathf.Max(0f, liftoffTimer - dt);
        prevLoad = pedal;
    }

    void OnAudioFilterRead(float[] data, int channels)
    {
        if (!active || data == null || channels <= 0 || headerLeft == null) return;

        float invSr = 1f / sampleRate;
        float nyquistSafe = sampleRate * 0.40f;
        int frames = data.Length / channels;

        if (upshiftTrigger != 0)
        {
            upshiftTrigger = 0;
            shiftCutEnv = 1f;
            upshiftBrapEnv = 1f;
            upshiftStrength = Mathf.Clamp01((upshiftRpmSnap - 3400f) / 5200f);
        }
        if (downshiftTrigger != 0)
        {
            downshiftTrigger = 0;
            downshiftBlipEnv = 1f;
        }
        if (throttleStabTrigger > 0.01f)
        {
            throttleBarkEnv = Mathf.Max(throttleBarkEnv, throttleStabTrigger);
            throttleStabTrigger = 0f;
        }

        float tgtRpm = targetRpm;
        float tgtLoad = targetLoad;
        float tgtSpeed = targetSpeedMs;
        float tgtSlip = targetTireSlip;
        float tirePan = targetTirePan;
        float tgtCurb = targetCurb;
        float tgtGravel = targetGravel;
        float tgtGrass = targetGrass;
        float rpmMin = idleRpm;
        float rpmSpan = Mathf.Max(1000f, redlineRpm - idleRpm);
        bool overrunWindow = liftoffTimer > 0f && tgtLoad < 0.08f && smoothRpm > 3100f;

        float rpmNormBuf = Mathf.Clamp01((smoothRpm - rpmMin) / rpmSpan);
        float targetValve = Mathf.Clamp01(Mathf.Clamp01((smoothRpm - 3800f) / 1800f) * 0.80f + smoothLoad * 0.38f);

        float tempScale = Mathf.Lerp(1.00f, 0.82f, rpmNormBuf * 0.65f + smoothLoad * 0.35f);
        float dHeaderL = 0.0069f * tempScale * sampleRate;
        float dHeaderR = 0.0074f * tempScale * sampleRate;
        float dCollector = 0.0045f * tempScale * sampleRate;
        float dIntake = 0.0023f * sampleRate;

        float dRefL1 = 0.0048f * sampleRate;
        float dRefR1 = 0.0072f * sampleRate;
        float dRefL2 = 0.0148f * sampleRate;
        float dRefR2 = 0.0189f * sampleRate;

        // Silky, fatigue-free top-end tracking (1.35 kHz warm idle -> 4.9 kHz musical scream)
        float silkCut = Mathf.Lerp(1350f, 4900f, Mathf.Clamp01(rpmNormBuf * 0.68f + smoothLoad * 0.24f + smoothValves * 0.20f));
        exhaustSilkLp1.SetLowpass(silkCut, 0.707f, sampleRate);
        exhaustSilkLp2.SetLowpass(Mathf.Min(5400f, silkCut * 1.20f), 0.707f, sampleRate);
        formantMidBody.SetBandpass(Mathf.Lerp(380f, 590f, rpmNormBuf), 1.05f, sampleRate);
        formantBrass.SetBandpass(Mathf.Lerp(980f, 1420f, rpmNormBuf), 1.25f, sampleRate);
        formantTiSing.SetBandpass(Mathf.Lerp(1850f, 2550f, rpmNormBuf), 1.45f, sampleRate);
        intakeLp.SetLowpass(Mathf.Lerp(820f, 3400f, smoothLoad * 0.70f + rpmNormBuf * 0.30f), 0.707f, sampleRate);
        tyreSquealBp1.SetBandpass(Mathf.Lerp(740f, 900f, smoothSlip), 5.5f, sampleRate);
        tyreSquealBp2.SetBandpass(Mathf.Lerp(1200f, 1450f, smoothSlip), 7.0f, sampleRate);
        float tgtNitro = targetNitro;
        if (tgtNitro > 0.5f && prevNitroTarget <= 0.5f) nitroIgniteEnv = 1f;
        if (tgtNitro <= 0.5f && prevNitroTarget > 0.5f) nitroPurgeEnv = 1f;
        prevNitroTarget = tgtNitro;

        windLp.SetLowpass(Mathf.Lerp(220f, 960f, Mathf.Clamp01(smoothSpeed / 80f)), 0.707f, sampleRate);
        nitroJetBp.SetBandpass(Mathf.Lerp(540f, 1650f, Mathf.Clamp01(smoothSpeed / 85f)), 1.15f, sampleRate);

        // Asymmetric flywheel-inertia smoothing: crisp rise on throttle/blips, natural decay on lift/upshifts
        float rpmAlphaUp = 1f - Mathf.Exp(-22f * invSr);
        float rpmAlphaDown = 1f - Mathf.Exp(-11f * invSr);
        float ctrlAlpha = 1f - Mathf.Exp(-20f * invSr);
        float valveAlpha = 1f - Mathf.Exp(-9f * invSr);
        float slipAlpha = 1f - Mathf.Exp(-12f * invSr);
        float cutDecay = Mathf.Exp(-invSr / 0.046f);
        float brapDecay = Mathf.Exp(-invSr / 0.110f);
        float blipDecay = Mathf.Exp(-invSr / 0.100f);
        float barkDecay = Mathf.Exp(-invSr / 0.140f);
        float popDecay = Mathf.Exp(-invSr / 0.024f);

        const float TwoPi = 6.28318530718f;

        for (int i = 0; i < frames; i++)
        {
            float rpmDiff = tgtRpm - smoothRpm;
            smoothRpm += rpmDiff * (rpmDiff >= 0f ? rpmAlphaUp : rpmAlphaDown);
            smoothLoad += (tgtLoad - smoothLoad) * ctrlAlpha;
            smoothValves += (targetValve - smoothValves) * valveAlpha;
            smoothSpeed += (tgtSpeed - smoothSpeed) * ctrlAlpha;
            smoothSlip += (tgtSlip - smoothSlip) * slipAlpha;
            smoothCurb += (tgtCurb - smoothCurb) * slipAlpha;
            smoothGravel += (tgtGravel - smoothGravel) * slipAlpha;
            smoothGrass += (tgtGrass - smoothGrass) * slipAlpha;

            float rpmNorm = Mathf.Clamp01((smoothRpm - rpmMin) / rpmSpan);
            float white = NextNoise();

            // Warm pink & brown airflow noise (replaces harsh static white noise inside engine/intake)
            pinkState += (white - pinkState) * 0.18f;
            brownState += (pinkState - brownState) * 0.06f;

            // Gentle organic Torche Torso idle cam breathing
            lopePhase += 5.4f * invSr;
            if (lopePhase > 1f) lopePhase -= 1f;
            float idleAmt = Mathf.Clamp01(1f - (smoothRpm - rpmMin) / 1350f);
            float lope = 1f + idleAmt * (0.042f * Mathf.Sin(lopePhase * TwoPi) + 0.018f * Mathf.Sin(lopePhase * TwoPi * 2.13f));

            // Crisp 21 Hz motorsport rev limiter
            float limiterGate = 1f;
            bool onLimiter = smoothRpm > redlineRpm - 140f && smoothLoad > 0.25f;
            if (onLimiter)
            {
                limiterPhase += 21f * invSr;
                if (limiterPhase >= 1f) limiterPhase -= 1f;
                limiterGate = limiterPhase < 0.50f ? 1f : 0.08f;
            }

            float blipRpmBoost = 1f + downshiftBlipEnv * 0.060f;
            double cycleHz = (smoothRpm * lope * blipRpmBoost) / 120.0;
            float crankHz = (float)(cycleHz * 2.0);
            crankPhase += cycleHz * invSr;
            if (crankPhase >= 1.0) crankPhase -= 1.0;

            int cylIdx = (int)(crankPhase * 6.0) % 6;
            if (cylIdx != lastCylIdx)
            {
                lastCylIdx = cylIdx;
                cylRandGain[cylIdx] = CylBaseGain[cylIdx] * (0.94f + 0.12f * NextUnit());
                cylRandJitter[cylIdx] = (NextUnit() - 0.5f) * 0.0038f;
                harmonicDrift = 0.96f + 0.08f * NextUnit();
            }

            // =====================================================================
            // 1. MUSICAL FLAT-SIX HARMONIC PROGRESSION
            //    Low/mid: velvety 1.5 / 3.0 / 4.5 boxer warmth.
            //    High RPM: half-orders taper gently so pure 3/6/9/12 sing like a horn!
            // =====================================================================
            float ang1 = (float)(crankPhase * 2.0 * TwoPi);
            float midCurve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((smoothRpm - 2400f) / 3000f));
            float singCurve = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((smoothRpm - 5000f) / 3600f));
            float halfOrderFade = Mathf.Lerp(1.0f, 0.38f, singCurve); // cleans up high-RPM dissonance!
            float loadDrive = 0.36f + 0.64f * smoothLoad + 0.20f * throttleBarkEnv;

            float h3  = Mathf.Sin(ang1 * 3.0f);
            float h6  = (crankHz * 6f  < nyquistSafe) ? Mathf.Sin(ang1 * 6.0f + 0.35f) : 0f;
            float h9  = (crankHz * 9f  < nyquistSafe) ? Mathf.Sin(ang1 * 9.0f + 0.75f) : 0f;
            float h12 = (crankHz * 12f < nyquistSafe) ? Mathf.Sin(ang1 * 12.0f + 1.10f) : 0f;

            float h05  = Mathf.Sin(ang1 * 0.5f);
            float h15h = Mathf.Sin(ang1 * 1.5f + 0.18f);
            float h45  = (crankHz * 4.5f < nyquistSafe) ? Mathf.Sin(ang1 * 4.5f + 0.55f) : 0f;

            float harmonicCore =
                h05  * (0.12f * idleAmt)
              + h15h * Mathf.Lerp(0.46f, 0.16f, rpmNorm) * (0.72f + 0.28f * smoothLoad)
              + h3   * Mathf.Lerp(0.84f, 1.05f, midCurve)
              + h45  * (0.28f + 0.18f * smoothLoad) * halfOrderFade
              + h6   * (0.50f + 0.44f * midCurve + 0.16f * smoothLoad)
              + h9   * (0.14f + 0.64f * singCurve) * (0.58f + 0.42f * smoothValves)
              + h12  * (0.04f + 0.34f * singCurve * singCurve) * (0.50f + 0.50f * smoothValves);

            harmonicCore *= 0.48f * harmonicDrift * loadDrive;

            // =====================================================================
            // 2. SMOOTH COMBUSTION & INTAKE PULSES -> DUAL-BANK WAVEGUIDES
            // =====================================================================
            float bankL = 0f, bankR = 0f, intakePulse = 0f;
            float pulseWidth = Mathf.Lerp(0.155f, 0.205f, smoothLoad);
            for (int c = 0; c < 6; c++)
            {
                float p = (float)(crankPhase - c / 6.0 + CylAngleOffset[c] + cylRandJitter[c]);
                if (p < 0f) p += 1f;
                if (p >= 1f) p -= 1f;

                if (p < pulseWidth)
                {
                    float x = p / pulseWidth;
                    float env = 0.5f - 0.5f * Mathf.Cos(x * TwoPi);
                    float blowdown = env * (Mathf.Exp(-1.65f * x) * 1.40f - 0.18f * Mathf.Sin(x * TwoPi)) * cylRandGain[c];
                    if ((c & 1) == 0) bankL += blowdown;
                    else bankR += blowdown;
                }

                float pi = p + 0.25f;
                if (pi >= 1f) pi -= 1f;
                if (pi < 0.185f)
                {
                    float xi = pi / 0.185f;
                    float iEnv = 0.5f - 0.5f * Mathf.Cos(xi * TwoPi);
                    intakePulse += iEnv * (1.08f - 0.30f * xi) * cylRandGain[c];
                }
            }

            // Deep, warm, musical boxer sub-bass (50-145 Hz)
            float subRaw = h3 * 0.68f + h15h * 0.44f;
            float subChest = subLp.Process(subRaw * (0.48f + 0.52f * smoothLoad))
                           * Mathf.Lerp(0.84f, 0.38f, rpmNorm) * subBassLevel;

            float fireGate = limiterGate * (1f - 0.84f * shiftCutEnv);
            // Warm pink/brown exhaust airflow instead of harsh white hiss
            float exhaustAir = (pinkState * 0.72f + brownState * 0.55f) * (0.045f + 0.12f * smoothLoad + 0.09f * rpmNorm);

            float fbHeader = Mathf.Lerp(0.30f, 0.46f, rpmNorm * 0.65f + smoothValves * 0.35f);
            float dampHeader = Mathf.Lerp(0.46f, 0.24f, smoothLoad * 0.45f + rpmNorm * 0.55f);
            float pipeL = headerLeft.Process((bankL * 0.58f + harmonicCore * 0.96f) * fireGate + exhaustAir * 0.35f, dHeaderL, fbHeader, dampHeader);
            float pipeR = headerRight.Process((bankR * 0.58f + harmonicCore * 0.96f) * fireGate + exhaustAir * 0.35f, dHeaderR, fbHeader, dampHeader);

            // =====================================================================
            // 3. WARM DCT UPSHIFT THUMP-BRAP & ROUND OVERRUN BURBLES
            // =====================================================================
            float pipeExcite = 0f;
            float shiftSubPunch = 0f;
            if (upshiftBrapEnv > 0.001f)
            {
                float s = 0.45f + 0.55f * upshiftStrength;
                pipeExcite += (pinkState * 0.85f + 0.55f * Mathf.Sin(upshiftBrapEnv * 19f)) * upshiftBrapEnv * 1.45f * s;
                shiftSubPunch = Mathf.Sin(upshiftBrapEnv * 12f) * upshiftBrapEnv * 0.70f * s * subBassLevel;
                upshiftBrapEnv *= brapDecay;
            }
            if (onLimiter && limiterGate < 0.2f && NextUnit() < 0.0015f)
            {
                popIsSharp = 1f;
                popEnv = 0.72f;
            }
            if (overrunWindow)
            {
                popCooldown -= invSr;
                if (popCooldown <= 0f && NextUnit() < 0.00085f)
                {
                    popIsSharp = NextUnit() > 0.62f ? 1f : 0f;
                    popEnv = (popIsSharp > 0.5f ? 0.78f : 0.58f) + 0.35f * NextUnit();
                    popCooldown = popIsSharp > 0.5f ? (0.055f + 0.13f * NextUnit()) : (0.028f + 0.068f * NextUnit());
                }
            }
            if (popEnv > 0.001f)
            {
                // Warm pink/sinusoidal exhaust burbles (no harsh white-noise crackle!)
                float burst = popIsSharp > 0.5f
                    ? (pinkState * 1.05f + 0.52f * Mathf.Sin(popEnv * 15f))
                    : (brownState * 0.70f + 0.75f * Mathf.Sin(popEnv * 8.5f));
                pipeExcite += burst * popEnv * 1.65f * exhaustPopLevel;
                popEnv *= popDecay;
            }
            if (shiftCutEnv > 0.001f) shiftCutEnv *= cutDecay;

            // Merge into Titanium X-Pipe Collector
            float merged = (pipeL + pipeR) * 0.52f + harmonicCore * 0.56f * fireGate + pipeExcite;
            float fbCollector = Mathf.Lerp(0.32f, 0.52f, rpmNorm * 0.65f + smoothValves * 0.35f);
            float dampCollector = Mathf.Lerp(0.40f, 0.18f, rpmNorm);
            float collector = titaniumCollector.Process(merged, dCollector, fbCollector, dampCollector);

            // Warm, velvety tube saturation (softer drive = rich analog warmth, zero harsh fizz)
            float exDrive = Mathf.Lerp(1.12f, 2.18f, smoothLoad * 0.55f + rpmNorm * 0.45f);
            float exSat = FastTanh((collector + 0.11f * collector * collector) * exDrive);
            float exClean = exhaustSilkLp2.Process(exhaustSilkLp1.Process(exSat));

            // Broad, musical acoustic body formants (low Q -> lush, resonant, zero ear fatigue!)
            float fWarm = formantWarmth.Process(exClean);
            float fMid = formantMidBody.Process(exClean);
            float fBrass = formantBrass.Process(exClean);
            float fSing = formantTiSing.Process(exClean);

            float singAmt = (0.12f + 0.88f * singCurve) * (0.40f + 0.60f * smoothValves);
            float brassAmt = (0.28f + 0.72f * midCurve) * (0.50f + 0.50f * smoothLoad + 0.20f * smoothValves);

            float offThrottleAmt = Mathf.Clamp01(1f - smoothLoad * 5f) * Mathf.Clamp01((smoothRpm - 2200f) / 3500f);
            float decelDrone = decelVacuumBp.Process(h3 * 0.65f + h15h * 0.35f + brownState * 0.30f) * offThrottleAmt * 0.38f;

            float exhaustSig = (exClean * 0.52f
                              + fWarm  * Mathf.Lerp(0.85f, 0.38f, rpmNorm)
                              + fMid   * (0.54f + 0.34f * smoothLoad)
                              + fBrass * brassAmt * 0.62f
                              + fSing  * singAmt * 0.82f
                              + decelDrone) * exhaustLevel;

            // =====================================================================
            // 4. LUSH 2-STAGE 6-ITB CARBON AIRBOX INDUCTION ROAR
            // =====================================================================
            float resFlap1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((smoothRpm - 3900f) / 950f));
            float resFlap2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((smoothRpm - 6100f) / 1150f));
            float itbOpen = Mathf.Clamp01(0.08f + 0.80f * smoothLoad + 0.80f * downshiftBlipEnv + 0.40f * throttleBarkEnv);
            if (downshiftBlipEnv > 0.001f) downshiftBlipEnv *= blipDecay;
            if (throttleBarkEnv > 0.001f) throttleBarkEnv *= barkDecay;

            float inRaw = (intakePulse - 0.16f + harmonicCore * 0.58f) * itbOpen
                        + pinkState * (0.03f + 0.14f * smoothLoad * (0.5f + 0.5f * resFlap1));
            float inPipe = intakePlenum.Process(inRaw, dIntake, 0.38f, 0.34f);
            float inSat = FastTanh(inPipe * (1.05f + 1.25f * itbOpen));
            float intakeSig = (intakeLp.Process(inSat) * 0.38f
                             + airboxHelmholtz1.Process(inSat) * (0.72f + 0.32f * resFlap1)
                             + airboxHelmholtz2.Process(inSat) * (0.42f + 0.42f * resFlap1 + 0.38f * resFlap2))
                             * itbOpen * intakeItbLevel;

            float engGain = Mathf.Lerp(0.42f, 0.98f, Mathf.Clamp01(0.26f + smoothLoad * 0.40f + rpmNorm * 0.38f));
            float bankSpread = (pipeL - pipeR) * 0.11f * exhaustLevel;
            float engL = (exhaustSig + intakeSig + bankSpread) * engGain + subChest + shiftSubPunch;
            float engR = (exhaustSig + intakeSig - bankSpread) * engGain + subChest + shiftSubPunch;

            // =====================================================================
            // 5. 4-TAP OUTDOOR TRACKSIDE STEREO REFLECTIONS
            // =====================================================================
            if (trackAmbience > 0.001f)
            {
                float rL1 = reflectL1.Process(engL, dRefL1, 0.14f, 0.52f);
                float rR1 = reflectR1.Process(engR, dRefR1, 0.14f, 0.52f);
                float rL2 = reflectL2.Process(engR * 0.6f, dRefL2, 0.18f, 0.62f);
                float rR2 = reflectR2.Process(engL * 0.6f, dRefR2, 0.18f, 0.62f);
                engL += (rL1 * 0.55f + rL2 * 0.45f) * trackAmbience;
                engR += (rR1 * 0.55f + rR2 * 0.45f) * trackAmbience;
            }

            // =====================================================================
            // 6. SUBTLE SILKY HELICAL TRANSMISSION WHINE
            // =====================================================================
            float whineOut = 0f;
            if (smoothSpeed > 6f && gearboxWhineLevel > 0.001f)
            {
                double whineHz = 360.0 + smoothSpeed * 20.0;
                whinePhase += whineHz * invSr;
                if (whinePhase >= 1.0) whinePhase -= 1.0;
                float loadOrDecel = 0.30f + 0.70f * Mathf.Max(smoothLoad, offThrottleAmt * 0.75f);
                float whineGain = Mathf.Clamp01((smoothSpeed - 6f) / 65f) * loadOrDecel * gearboxWhineLevel * 0.085f;
                whineOut = Mathf.Sin((float)(whinePhase * TwoPi)) * whineGain;
            }

            // =====================================================================
            // 7. PROGRESSIVE RACING-SLICK TYRE SCRUB -> DUAL-BAND HOWL
            // =====================================================================
            float tyreL = 0f, tyreR = 0f;
            if (smoothSlip > 0.20f && smoothSpeed > 2.5f && tyreLevel > 0.001f)
            {
                float spdFade = Mathf.Clamp01((smoothSpeed - 2.5f) / 10f);
                float scrubAmt = Mathf.Clamp01((smoothSlip - 0.20f) / 0.45f);
                float squealAmt = Mathf.Clamp01((smoothSlip - 0.34f) / 0.55f);
                float scrub = tyreScrubBp.Process(white) * scrubAmt * 0.55f;
                float squeal = (tyreSquealBp1.Process(white) * 0.62f + tyreSquealBp2.Process(white) * 0.38f) * (squealAmt * squealAmt);
                float tyreSig = FastTanh((scrub + squeal) * 2.0f) * spdFade * tyreLevel * 0.50f;
                tyreL = tyreSig * Mathf.Clamp01(1f - tirePan * 0.45f);
                tyreR = tyreSig * Mathf.Clamp01(1f + tirePan * 0.45f);
            }

            // =====================================================================
            // 8. KERB CHASSIS THUMP, GRAVEL SPRAY & GRASS HISS
            // =====================================================================
            float surfOut = 0f;
            if (smoothSpeed > 1.5f && surfaceLevel > 0.001f)
            {
                float spdNorm = Mathf.Clamp01(smoothSpeed / 45f);
                if (smoothCurb > 0.01f)
                {
                    kerbPhase += Mathf.Clamp(smoothSpeed, 4f, 80f) * invSr;
                    if (kerbPhase >= 1.0) kerbPhase -= 1.0;
                    float rawThump = Mathf.Sin((float)(kerbPhase * TwoPi)) * 0.72f + Mathf.Sin((float)(kerbPhase * TwoPi * 2.0)) * 0.28f;
                    surfOut += kerbLp.Process(rawThump * 1.45f) * smoothCurb * Mathf.Clamp01(smoothSpeed / 14f) * 0.56f;
                }
                if (smoothGravel > 0.01f || smoothGrass > 0.01f)
                {
                    float gNoise = gravelBp.Process(white);
                    surfOut += (gNoise * 1.40f + pinkState * 0.35f) * smoothGravel * (0.3f + 0.7f * spdNorm) * 0.60f;
                    surfOut += gNoise * smoothGrass * (0.25f + 0.75f * spdNorm) * 0.26f;
                }
                surfOut *= surfaceLevel;
            }

            // =====================================================================
            // 9. AERODYNAMIC WIND RUSH & PRESSURIZED NITROUS JET / TURBINE / PURGE
            // =====================================================================
            float windOut = 0f;
            if (smoothSpeed > 18f && windLevel > 0.001f)
            {
                float w = Mathf.Clamp01((smoothSpeed - 18f) / 68f);
                windOut = windLp.Process(pinkState * 1.4f) * (w * w) * windLevel * 0.55f;
            }

            smoothNitro += (tgtNitro - smoothNitro) * ctrlAlpha;
            float nitroL = 0f, nitroR = 0f;
            if (smoothNitro > 0.005f || nitroIgniteEnv > 0.002f || nitroPurgeEnv > 0.002f)
            {
                // Rising pressurized N2O jet roar + high-tech turbine spool
                float jet = nitroJetBp.Process(pinkState * 1.8f + white * 0.45f) * smoothNitro * 0.52f;
                double turbHz = 620.0 + smoothSpeed * 16.0;
                nitroTurbinePhase += turbHz * invSr;
                if (nitroTurbinePhase >= 1.0) nitroTurbinePhase -= 1.0;
                float turbine = (Mathf.Sin((float)(nitroTurbinePhase * TwoPi)) * 0.65f
                               + Mathf.Sin((float)(nitroTurbinePhase * TwoPi * 1.5)) * 0.35f) * smoothNitro * 0.14f;

                // Visceral ignition sub-bass WHOOOM! on Shift press
                float ignite = 0f;
                if (nitroIgniteEnv > 0.002f)
                {
                    ignite = (Mathf.Sin(nitroIgniteEnv * 22f) * 0.55f + brownState * 0.9f) * nitroIgniteEnv * 0.75f;
                    nitroIgniteEnv *= Mathf.Exp(-invSr / 0.16f);
                }

                // Crisp N2O purge valve PSSSSSH! blow-off hiss on Shift release
                float purge = 0f;
                if (nitroPurgeEnv > 0.002f)
                {
                    purge = nitroPurgeBp.Process(white * 1.4f) * nitroPurgeEnv * 0.42f;
                    nitroPurgeEnv *= Mathf.Exp(-invSr / 0.14f);
                }

                float nTotal = jet + turbine + ignite + purge;
                nitroL = nTotal * 1.04f;
                nitroR = nTotal * 0.96f;
            }

            float sumL = engL + whineOut + surfOut + windOut + tyreL + nitroL;
            float sumR = engR + whineOut + surfOut + windOut + tyreR + nitroR;

            float outL = sumL - dcL_x + 0.995f * dcL_y; dcL_x = sumL; dcL_y = outL;
            float outR = sumR - dcR_x + 0.995f * dcR_y; dcR_x = sumR; dcR_y = outR;

            outL = FastTanh(outL * masterVolume);
            outR = FastTanh(outR * masterVolume);

            int idx = i * channels;
            if (channels == 1)
            {
                data[idx] = (outL + outR) * 0.5f;
            }
            else
            {
                data[idx] = outL;
                data[idx + 1] = outR;
                for (int ch = 2; ch < channels; ch++) data[idx + ch] = (outL + outR) * 0.35f;
            }
        }
    }

    float NextNoise()
    {
        uint x = rngState;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        rngState = x;
        return ((x & 0x00FFFFFFu) * (1f / 8388608f)) - 1f;
    }

    float NextUnit()
    {
        uint x = rngState;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        rngState = x;
        return (x & 0x00FFFFFFu) * (1f / 16777216f);
    }

    static float FastTanh(float x)
    {
        if (x < -3f) return -1f;
        if (x > 3f) return 1f;
        float x2 = x * x;
        return x * (27f + x2) / (27f + 9f * x2);
    }

    class WaveguidePipe
    {
        readonly float[] buf;
        readonly int mask;
        int writeIdx;
        float dampState;

        public WaveguidePipe(int powerOfTwoSize)
        {
            buf = new float[powerOfTwoSize];
            mask = powerOfTwoSize - 1;
        }

        public float Process(float input, float delaySamples, float feedback, float damping)
        {
            float d = Mathf.Clamp(delaySamples, 2f, buf.Length - 2f);
            float readPos = writeIdx - d;
            int i0 = ((int)Mathf.Floor(readPos)) & mask;
            int i1 = (i0 + 1) & mask;
            float frac = readPos - Mathf.Floor(readPos);
            float delayed = buf[i0] + (buf[i1] - buf[i0]) * frac;

            dampState += (delayed - dampState) * (1f - damping);
            float outVal = input + dampState * feedback;
            buf[writeIdx] = outVal;
            writeIdx = (writeIdx + 1) & mask;
            return outVal;
        }
    }

    struct Biquad
    {
        float b0, b1, b2, a1, a2;
        float z1, z2;

        public void SetLowpass(float freq, float q, float sr)
        {
            float f = Mathf.Clamp(freq, 20f, sr * 0.45f);
            float w0 = 2f * Mathf.PI * f / sr;
            float cosW = Mathf.Cos(w0);
            float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.1f, q));
            float invA0 = 1f / (1f + alpha);
            b0 = (1f - cosW) * 0.5f * invA0;
            b1 = (1f - cosW) * invA0;
            b2 = b0;
            a1 = -2f * cosW * invA0;
            a2 = (1f - alpha) * invA0;
        }

        public void SetBandpass(float freq, float q, float sr)
        {
            float f = Mathf.Clamp(freq, 20f, sr * 0.45f);
            float w0 = 2f * Mathf.PI * f / sr;
            float cosW = Mathf.Cos(w0);
            float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.1f, q));
            float invA0 = 1f / (1f + alpha);
            b0 = alpha * invA0;
            b1 = 0f;
            b2 = -alpha * invA0;
            a1 = -2f * cosW * invA0;
            a2 = (1f - alpha) * invA0;
        }

        public float Process(float x)
        {
            float y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            return y;
        }
    }
}
