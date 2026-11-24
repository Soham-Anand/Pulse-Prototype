using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class CarController : MonoBehaviour
{
    [Header("Wheel Colliders")]
    public WheelCollider frontLeft;
    public WheelCollider frontRight;
    public WheelCollider rearLeft;
    public WheelCollider rearRight;

    [Header("Visual Wheels (moved by GetWorldPose each frame)")]
    public Transform visualFL;
    public Transform visualFR;
    public Transform visualRL;
    public Transform visualRR;

    [Header("Caliper Holders (steer only — no wheel spin)")]
    public Transform caliperFL;
    public Transform caliperFR;
    public Transform caliperRL;
    public Transform caliperRR;

    [Header("Spawn & Reset")]
    public Transform spawnPoint;

    [Header("Engine & Power (4.0L GT3 Flat-6, 510 HP, 470 Nm)")]
    public float engineTorque = 520f;
    public float idleRpm = 900f;
    public float redlineRpm = 9000f;
    public float shiftUpRpm = 7800f;
    public float shiftDownRpm = 3800f;

    [Header("Gearbox (6-Speed Dual-Clutch PDK)")]
    public float finalDrive = 3.44f;
    public float[] gearRatios = { 3.75f, 2.38f, 1.72f, 1.34f, 1.11f, 0.92f };
    public float reverseRatio = 3.20f;
    public float shiftTime = 0.06f;

    [Header("Braking & Racing ABS (64% Front Bias)")]
    public float brakeFront = 3800f;
    public float brakeRear = 2200f;
    public float handbrakeTorque = 3000f;
    public float reverseTopKmh = 50f;
    public bool enableABS = true;

    [Header("Steering Dynamics & Ackermann")]
    public float maxSteer = 34f;
    public float highSpeedSteer = 13f;
    public float steerRate = 280f;
    public float steerReturnRate = 450f;
    public float wheelbase = 2.45f;
    public float trackWidth = 1.62f;

    [Header("Suspension Anti-Roll Bars (Sway Bars)")]
    public float antiRollFront = 6500f;
    public float antiRollRear = 4200f;

    [Header("Aerodynamics (Downforce & Drag)")]
    public float downforceCoeff = 3.8f;
    public float downforceCap = 7500f;
    public float aeroDragCoeff = 0.42f;

    [Header("Chassis Weight Transfer (Body Roll & Pitch)")]
    public float bodyRollCoeff = 2.8f;
    public float bodyPitchCoeff = 1.4f;
    public float chassisDamping = 8f;
    public float engineBrakeTorque = 120f;

    [Header("Driving Assists")]
    public bool enableTCS = true;
    public float tcsSlipThreshold = 0.20f;
    public float counterSteerAssist = 0.35f;

    [Header("Input Overrides (for testing / AI)")]
    public bool overrideInputs = false;
    public float inputSteer = 0f;
    public float inputAccel = 0f;
    public float inputBrake = 0f;
    public bool inputHandbrake = false;

    [Header("Audio")]
    public AudioClip engineClipAsset;
    public float engineVolume = 0.65f;

    // --- Runtime state ---
    private Rigidbody rb;
    private Transform chassisModel;
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    // Inputs
    private float steerInput;
    private float accelInput;
    private float brakeInput;
    private bool handbrake;

    // Gearbox
    private int currentGear = 1;
    private float currentRpm = 900f;
    private bool isShifting = false;
    private float shiftTimer = 0f;
    private float shiftCooldown = 0f;
    private const float MIN_SHIFT_INTERVAL = 0.30f;

    // Steering
    private float currentSteer = 0f;

    // Visual Chassis Dynamics
    private float currentRoll = 0f;
    private float currentPitch = 0f;

    // Audio
    private AudioSource engineAudio;
    private AudioClip engineClip;

    // Friction Curves
    private WheelFrictionCurve gripForward;
    private WheelFrictionCurve gripSideways;
    private WheelFrictionCurve slideCurve;

    // Public Properties for HUD and other scripts
    public float SpeedKmh => rb != null ? Mathf.Abs(rb.linearVelocity.magnitude * 3.6f) : 0f;
    public float Rpm => currentRpm;
    public int CurrentGear => currentGear;
    public bool IsShifting => isShifting;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.mass = 1250f;
            rb.centerOfMass = new Vector3(0f, 0.28f, 0.08f);
            rb.linearDamping = 0.04f;
            rb.angularDamping = 0.6f;
        }

        // Cache initial spawn transform
        initialPosition = transform.position;
        initialRotation = transform.rotation;

        var model = transform.Find("GT3_P992");
        if (model != null) chassisModel = model;
    }

    void Start()
    {
        // High-performance GT3 tire friction curves
        gripForward = new WheelFrictionCurve
        {
            extremumSlip = 0.16f,
            extremumValue = 2.20f,
            asymptoteSlip = 0.45f,
            asymptoteValue = 1.80f,
            stiffness = 1.80f
        };

        gripSideways = new WheelFrictionCurve
        {
            extremumSlip = 0.18f,
            extremumValue = 2.30f,
            asymptoteSlip = 0.50f,
            asymptoteValue = 1.90f,
            stiffness = 1.85f
        };

        slideCurve = new WheelFrictionCurve
        {
            extremumSlip = 0.25f,
            extremumValue = 0.90f,
            asymptoteSlip = 0.55f,
            asymptoteValue = 0.70f,
            stiffness = 0.90f
        };

        // Initialize wheel friction
        ApplyFrictionCurves(false);

        // Setup audio
        if (engineClipAsset != null)
        {
            engineClip = engineClipAsset;
        }
        else
        {
            engineClip = CreateProceduralFlat6Clip();
        }

        engineAudio = gameObject.AddComponent<AudioSource>();
        engineAudio.clip = engineClip;
        engineAudio.loop = true;
        engineAudio.volume = engineVolume;
        engineAudio.spatialBlend = 0f;
        engineAudio.Play();
    }

    private void ApplyFrictionCurves(bool isDrifting)
    {
        WheelFrictionCurve forward = isDrifting ? slideCurve : gripForward;
        WheelFrictionCurve sideways = isDrifting ? slideCurve : gripSideways;

        if (frontLeft != null) { frontLeft.forwardFriction = gripForward; frontLeft.sidewaysFriction = gripSideways; }
        if (frontRight != null) { frontRight.forwardFriction = gripForward; frontRight.sidewaysFriction = gripSideways; }
        if (rearLeft != null) { rearLeft.forwardFriction = forward; rearLeft.sidewaysFriction = sideways; }
        if (rearRight != null) { rearRight.forwardFriction = forward; rearRight.sidewaysFriction = sideways; }
    }

    static AudioClip CreateProceduralFlat6Clip()
    {
        int sampleRate = 22050;
        int samples = sampleRate * 2;
        var clip = AudioClip.Create("EngineFlat6", samples, 1, sampleRate, false);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float phase = t * 150f * 2f * Mathf.PI;
            // Rich flat-6 harmonics (firing order 1-6-2-4-3-5)
            float s = Mathf.Sin(phase) * 0.32f
                    + Mathf.Sin(phase * 2.0f) * 0.22f
                    + Mathf.Sin(phase * 3.0f) * 0.18f
                    + Mathf.Sin(phase * 4.0f) * 0.10f
                    + Mathf.Sin(phase * 6.0f) * 0.08f
                    + Mathf.Sin(phase * 0.5f) * 0.15f; // low rumble

            // Cylinder firing pulse modulation
            s *= 0.80f + 0.20f * Mathf.Sin(t * 18f * Mathf.PI);
            data[i] = s * 0.45f;
        }
        clip.SetData(data, 0);
        return clip;
    }

    void Update()
    {
        if (overrideInputs)
        {
            steerInput = Mathf.Clamp(inputSteer, -1f, 1f);
            accelInput = Mathf.Clamp01(inputAccel);
            brakeInput = Mathf.Clamp01(inputBrake);
            handbrake = inputHandbrake;
        }
        else
        {
            // Read input
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            steerInput = 0f;
            accelInput = 0f;
            brakeInput = 0f;
            handbrake = false;

            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerInput -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerInput += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) accelInput = 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brakeInput = 1f;
                if (kb.spaceKey.isPressed) handbrake = true;
            }
            if (gp != null)
            {
                steerInput += gp.leftStick.ReadValue().x;
                accelInput += gp.rightTrigger.ReadValue();
                brakeInput += gp.leftTrigger.ReadValue();
                if (gp.buttonSouth.isPressed) handbrake = true;
            }
            steerInput = Mathf.Clamp(steerInput, -1f, 1f);
        }

        // Engine audio pitch and blip
        if (engineAudio != null && engineAudio.clip != null)
        {
            float basePitch = Mathf.Lerp(0.75f, 1.85f, Mathf.Clamp01((currentRpm - idleRpm) / (redlineRpm - idleRpm)));
            if (isShifting) basePitch *= 1.12f;
            engineAudio.pitch = basePitch;
            engineAudio.volume = Mathf.Lerp(engineVolume * 0.75f, engineVolume, 0.4f + 0.6f * accelInput);
        }
    }

    static float CalculateEngineTorqueCurve(float rpm, float idle, float redline)
    {
        // Realistic naturally aspirated GT3 torque curve:
        // Strong mid-range plateau, peak torque at 6200 RPM, pulls strong to 8500 RPM
        float norm = Mathf.Clamp01((rpm - idle) / (redline - idle));
        if (norm < 0.25f) return Mathf.Lerp(0.65f, 0.88f, norm / 0.25f);
        if (norm < 0.65f) return Mathf.Lerp(0.88f, 1.0f, (norm - 0.25f) / 0.40f);
        if (norm < 0.85f) return Mathf.Lerp(1.0f, 0.94f, (norm - 0.65f) / 0.20f);
        return Mathf.Lerp(0.94f, 0.60f, (norm - 0.85f) / 0.15f);
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        float speedMs = rb.linearVelocity.magnitude;
        float speedKmh = speedMs * 3.6f;
        float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);
        Vector3 localVel = transform.InverseTransformDirection(rb.linearVelocity);

        // --- 1. SUSPENSION ANTI-ROLL BARS ---
        ApplyAntiRollBar(frontLeft, frontRight, antiRollFront);
        ApplyAntiRollBar(rearLeft, rearRight, antiRollRear);

        // --- 2. WHEEL RPM & TRANSMISSION ---
        float rearRpmL = rearLeft != null ? Mathf.Abs(rearLeft.rpm) : 0f;
        float rearRpmR = rearRight != null ? Mathf.Abs(rearRight.rpm) : 0f;
        float avgRearWheelRpm = (rearRpmL + rearRpmR) * 0.5f;

        // Gearbox auto-shift logic
        shiftCooldown -= Time.fixedDeltaTime;
        if (!isShifting && shiftCooldown <= 0f)
        {
            float[] minKmhForUpshift = { 55f, 95f, 135f, 175f, 220f };
            float[] maxKmhForDownshift = { 45f, 80f, 120f, 160f, 205f };

            bool canUpshift = currentGear < gearRatios.Length
                && currentRpm > shiftUpRpm
                && accelInput > 0.15f
                && speedKmh > minKmhForUpshift[currentGear - 1];

            bool canDownshift = currentGear > 1
                && (currentRpm < shiftDownRpm || speedKmh < maxKmhForDownshift[currentGear - 2])
                && (brakeInput > 0.08f || speedKmh < 25f);

            if (canUpshift)
            {
                currentGear++;
                isShifting = true;
                shiftTimer = shiftTime;
                shiftCooldown = MIN_SHIFT_INTERVAL;
            }
            else if (canDownshift)
            {
                currentGear--;
                isShifting = true;
                shiftTimer = shiftTime * 0.7f;
                shiftCooldown = MIN_SHIFT_INTERVAL * 0.7f;

                // Rev-match blip: surge RPM to match the higher lower-gear ratio
                float ratioMultiplier = gearRatios[currentGear - 1] / gearRatios[currentGear];
                currentRpm = Mathf.Clamp(currentRpm * ratioMultiplier, idleRpm, redlineRpm * 0.94f);
            }
        }
        else if (isShifting)
        {
            shiftTimer -= Time.fixedDeltaTime;
            if (shiftTimer <= 0f) isShifting = false;
        }

        float currentGearRatio = gearRatios[currentGear - 1];
        float totalDriveRatio = currentGearRatio * finalDrive;

        // Match RPM to driveshaft with smooth response
        float targetRpm = avgRearWheelRpm * totalDriveRatio;
        targetRpm = Mathf.Clamp(targetRpm, idleRpm, redlineRpm);
        if (accelInput < 0.05f && !handbrake && !isShifting)
        {
            targetRpm = Mathf.Max(idleRpm, targetRpm * 0.96f + idleRpm * 0.04f);
        }
        float rpmBlendSpeed = isShifting ? 24f : 15f;
        currentRpm = Mathf.Lerp(currentRpm, targetRpm, rpmBlendSpeed * Time.fixedDeltaTime);
        currentRpm = Mathf.Clamp(currentRpm, idleRpm, redlineRpm);

        // --- 3. ACKERMANN STEERING & COUNTER-STEER ASSIST ---
        float speedRatio = Mathf.Clamp01(speedKmh / 220f);
        float currentMaxSteer = Mathf.Lerp(maxSteer, highSpeedSteer, speedRatio);
        float dynamicRate = Mathf.Lerp(steerRate, 160f, speedRatio);

        // Counter-steer assist when rear steps out (slip angle detection)
        float rearSlipAngle = 0f;
        if (speedMs > 5f && rearLeft != null && rearLeft.GetGroundHit(out WheelHit rHit))
        {
            rearSlipAngle = rHit.sidewaysSlip;
        }
        float assistAngle = Mathf.Clamp(-rearSlipAngle * counterSteerAssist * 25f, -8f, 8f);

        float targetSteer = (steerInput * currentMaxSteer) + assistAngle;
        if (steerInput != 0f)
            currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, dynamicRate * Time.fixedDeltaTime);
        else
            currentSteer = Mathf.MoveTowards(currentSteer, assistAngle, steerReturnRate * Time.fixedDeltaTime);

        ApplyAckermannSteering(currentSteer);

        // --- 4. MOTOR TORQUE & LIMITED SLIP DIFFERENTIAL (LSD) ---
        bool reverseMode = brakeInput > 0.1f && forwardSpeed < 0.8f;

        if (reverseMode)
        {
            float revTorque = forwardSpeed > -reverseTopKmh / 3.6f ? engineTorque * 0.6f : 0f;
            if (rearLeft != null) rearLeft.motorTorque = -revTorque;
            if (rearRight != null) rearRight.motorTorque = -revTorque;
            if (frontLeft != null) frontLeft.brakeTorque = 0f;
            if (frontRight != null) frontRight.brakeTorque = 0f;
        }
        else
        {
            float shiftMultiplier = isShifting ? 0.20f : 1.0f;
            float torqueFactor = CalculateEngineTorqueCurve(currentRpm, idleRpm, redlineRpm);
            float axleTorque = engineTorque * torqueFactor * totalDriveRatio * accelInput * shiftMultiplier;

            // Progressive launch power scaling to prevent violent low-speed tire spin
            float launchFactor = Mathf.Clamp(0.50f + 0.50f * (speedKmh / 30f), 0.50f, 1.0f);
            axleTorque *= launchFactor;

            // Proportional Racing Traction Control (TCS) — smooth modulation with 0.65 floor
            if (enableTCS)
            {
                float slipL = 0f, slipR = 0f;
                if (rearLeft != null && rearLeft.GetGroundHit(out WheelHit hL)) slipL = Mathf.Max(0f, hL.forwardSlip);
                if (rearRight != null && rearRight.GetGroundHit(out WheelHit hR)) slipR = Mathf.Max(0f, hR.forwardSlip);
                float maxSlip = Mathf.Max(slipL, slipR);

                if (maxSlip > tcsSlipThreshold)
                {
                    float excess = maxSlip - tcsSlipThreshold;
                    float cut = Mathf.Clamp(1.0f - excess * 0.85f, 0.65f, 1.0f);
                    axleTorque *= cut;
                }
            }

            // 1.5-Way Limited Slip Differential (LSD) torque bias
            float diffBiasL = 0.5f;
            float diffBiasR = 0.5f;
            float rpmDiff = rearRpmL - rearRpmR;
            if (Mathf.Abs(rpmDiff) > 5f)
            {
                // Transfer torque away from the faster spinning wheel to the wheel with grip
                float biasFactor = Mathf.Clamp(rpmDiff / 60f, -0.22f, 0.22f);
                diffBiasL = 0.5f - biasFactor;
                diffBiasR = 0.5f + biasFactor;
            }

            if (rearLeft != null) rearLeft.motorTorque = axleTorque * diffBiasL * 2f;
            if (rearRight != null) rearRight.motorTorque = axleTorque * diffBiasR * 2f;

            // --- 5. BRAKING & RACING ABS ---
            ApplyBraking(forwardSpeed);

            // Handbrake friction override
            ApplyFrictionCurves(handbrake);
        }

        // --- 6. AERODYNAMIC DOWNFORCE & DRAG ---
        float downforce = Mathf.Min(downforceCap, downforceCoeff * speedMs * speedMs);
        if (downforce > 0f)
        {
            // Front / rear downforce distribution (42% front, 58% rear)
            Vector3 frontPoint = transform.position + transform.forward * 1.1f;
            Vector3 rearPoint = transform.position - transform.forward * 1.1f;
            rb.AddForceAtPosition(-transform.up * (downforce * 0.42f), frontPoint, ForceMode.Force);
            rb.AddForceAtPosition(-transform.up * (downforce * 0.58f), rearPoint, ForceMode.Force);
        }

        // Aerodynamic Drag
        float aeroDrag = 0.5f * 1.225f * aeroDragCoeff * (speedMs * speedMs);
        rb.AddForce(-transform.forward * (aeroDrag * Mathf.Sign(forwardSpeed)), ForceMode.Force);

        // --- 7. DYNAMIC CHASSIS PITCH & ROLL ---
        if (chassisModel != null)
        {
            // Lateral G acceleration roll
            float latAccel = (speedMs * rb.angularVelocity.y) / 9.81f;
            float targetRoll = Mathf.Clamp(-latAccel * bodyRollCoeff, -5.5f, 5.5f);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, chassisDamping * Time.fixedDeltaTime);

            // Longitudinal pitch (brake dive / acceleration squat)
            float accelG = (forwardSpeed > 0f ? (accelInput * 0.8f - brakeInput * 1.2f) : 0f);
            float targetPitch = Mathf.Clamp(-accelG * bodyPitchCoeff, -2.5f, 2.0f);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, chassisDamping * Time.fixedDeltaTime);

            chassisModel.localRotation = Quaternion.Euler(currentPitch, 0f, currentRoll);
        }

        // --- 8. AUTO FLIP RECOVERY ---
        if (transform.up.y < 0.25f && speedMs < 2f)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            Quaternion flat = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Vector3 spot = transform.position + Vector3.up * 1.0f;
            rb.position = spot;
            rb.rotation = flat;
            transform.SetPositionAndRotation(spot, flat);
            Physics.SyncTransforms();
        }
    }

    private void ApplyAntiRollBar(WheelCollider left, WheelCollider right, float stiffness)
    {
        if (left == null || right == null) return;

        float travelL = 1.0f;
        float travelR = 1.0f;

        bool groundedL = left.GetGroundHit(out WheelHit hitL);
        bool groundedR = right.GetGroundHit(out WheelHit hitR);

        if (groundedL)
            travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance;
        if (groundedR)
            travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance;

        float antiRollForce = (travelL - travelR) * stiffness;

        if (groundedL)
            rb.AddForceAtPosition(left.transform.up * -antiRollForce, left.transform.position);
        if (groundedR)
            rb.AddForceAtPosition(right.transform.up * antiRollForce, right.transform.position);
    }

    private void ApplyAckermannSteering(float steerAngle)
    {
        if (frontLeft == null || frontRight == null) return;

        if (Mathf.Abs(steerAngle) < 0.01f)
        {
            frontLeft.steerAngle = 0f;
            frontRight.steerAngle = 0f;
            return;
        }

        // Ackermann geometry: inner wheel turns sharper than outer wheel
        float rad = steerAngle * Mathf.Deg2Rad;
        float turnRadius = wheelbase / Mathf.Tan(Mathf.Abs(rad));

        if (steerAngle > 0f) // Turn Right
        {
            float rightInner = Mathf.Atan(wheelbase / (turnRadius - trackWidth * 0.5f)) * Mathf.Rad2Deg;
            float leftOuter = Mathf.Atan(wheelbase / (turnRadius + trackWidth * 0.5f)) * Mathf.Rad2Deg;
            frontRight.steerAngle = Mathf.Clamp(rightInner, -maxSteer, maxSteer);
            frontLeft.steerAngle = Mathf.Clamp(leftOuter, -maxSteer, maxSteer);
        }
        else // Turn Left
        {
            float leftInner = -Mathf.Atan(wheelbase / (turnRadius - trackWidth * 0.5f)) * Mathf.Rad2Deg;
            float rightOuter = -Mathf.Atan(wheelbase / (turnRadius + trackWidth * 0.5f)) * Mathf.Rad2Deg;
            frontLeft.steerAngle = Mathf.Clamp(leftInner, -maxSteer, maxSteer);
            frontRight.steerAngle = Mathf.Clamp(rightOuter, -maxSteer, maxSteer);
        }
    }

    private void ApplyBraking(float forwardSpeed)
    {
        if (brakeInput > 0.08f && forwardSpeed >= 0.8f)
        {
            float fFront = brakeInput * brakeFront;
            float fRear = brakeInput * brakeRear;

            // Racing ABS modulation
            if (enableABS)
            {
                fFront *= GetABSFactor(frontLeft);
                fFront *= GetABSFactor(frontRight);
                fRear *= GetABSFactor(rearLeft);
                fRear *= GetABSFactor(rearRight);
            }

            if (frontLeft != null) frontLeft.brakeTorque = fFront;
            if (frontRight != null) frontRight.brakeTorque = fFront;
            if (rearLeft != null) rearLeft.brakeTorque = fRear;
            if (rearRight != null) rearRight.brakeTorque = fRear;
        }
        else if (accelInput < 0.05f && forwardSpeed > 1.0f)
        {
            // Engine overrun braking
            if (frontLeft != null) frontLeft.brakeTorque = 0f;
            if (frontRight != null) frontRight.brakeTorque = 0f;
            if (rearLeft != null) rearLeft.brakeTorque = engineBrakeTorque;
            if (rearRight != null) rearRight.brakeTorque = engineBrakeTorque;
        }
        else if (handbrake)
        {
            if (frontLeft != null) frontLeft.brakeTorque = 0f;
            if (frontRight != null) frontRight.brakeTorque = 0f;
            if (rearLeft != null) rearLeft.brakeTorque = handbrakeTorque;
            if (rearRight != null) rearRight.brakeTorque = handbrakeTorque;
        }
        else
        {
            if (frontLeft != null) frontLeft.brakeTorque = 0f;
            if (frontRight != null) frontRight.brakeTorque = 0f;
            if (rearLeft != null) rearLeft.brakeTorque = 0f;
            if (rearRight != null) rearRight.brakeTorque = 0f;
        }
    }

    private float GetABSFactor(WheelCollider wc)
    {
        if (wc == null) return 1.0f;
        if (wc.GetGroundHit(out WheelHit hit))
        {
            float absSlip = Mathf.Abs(hit.forwardSlip);
            if (absSlip > 0.16f)
            {
                return Mathf.Clamp01(1.0f - (absSlip - 0.16f) * 2.5f);
            }
        }
        return 1.0f;
    }

    void LateUpdate()
    {
        SyncWheelVisual(frontLeft, visualFL, caliperFL);
        SyncWheelVisual(frontRight, visualFR, caliperFR);
        SyncWheelVisual(rearLeft, visualRL, caliperRL);
        SyncWheelVisual(rearRight, visualRR, caliperRR);
    }

    static void SyncWheelVisual(WheelCollider wc, Transform spinVisual, Transform caliperVisual)
    {
        if (wc == null || (spinVisual == null && caliperVisual == null)) return;
        wc.GetWorldPose(out Vector3 pos, out Quaternion rot);
        if (spinVisual != null) spinVisual.SetPositionAndRotation(pos, rot);
        if (caliperVisual != null)
        {
            Quaternion steerOnly = Quaternion.AngleAxis(wc.steerAngle, wc.transform.up) * wc.transform.rotation;
            caliperVisual.SetPositionAndRotation(pos, steerOnly);
        }
    }

    public void Respawn()
    {
        Vector3 targetPos = spawnPoint != null ? spawnPoint.position : initialPosition;
        Quaternion targetRot = spawnPoint != null ? spawnPoint.rotation : initialRotation;

        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = targetPos;
            rb.rotation = targetRot;
        }

        transform.position = targetPos;
        transform.rotation = targetRot;
        Physics.SyncTransforms();

        currentGear = 1;
        currentRpm = idleRpm;
        currentRoll = 0f;
        currentPitch = 0f;
        currentSteer = 0f;
        isShifting = false;
        shiftTimer = 0f;
    }
}
