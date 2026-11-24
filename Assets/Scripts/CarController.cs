using UnityEngine;
using UnityEngine.InputSystem;

// Mass, damping and centre of mass live on the Rigidbody. Tyre grip is set here
// and overrides the WheelCollider friction fields.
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
    [Tooltip("Seconds the car must be on its side or roof, nearly stopped, before it is flipped back upright.")]
    public float flipRecoverDelay = 2f;

    [Header("Engine & Power")]
    [Tooltip("Peak drive torque in Nm before gearing. A game-feel value, not the real engine's 470 Nm.")]
    public float engineTorque = 6400f;
    public float idleRpm = 900f;
    public float redlineRpm = 9000f;
    [Tooltip("Drive torque fades to zero over this many rpm below redline.")]
    public float revLimiterRange = 250f;

    [Header("Gearbox (6-Speed Dual-Clutch PDK)")]
    public float finalDrive = 3.44f;
    public float[] gearRatios = { 3.75f, 2.38f, 1.72f, 1.34f, 1.11f, 0.92f };
    public float reverseRatio = 3.20f;
    public float shiftTime = 0.06f;
    public float shiftUpRpm = 7800f;
    [Tooltip("Downshift when road speed drops the engine below this rpm.")]
    public float shiftDownRpm = 3800f;
    [Tooltip("Under braking, drop a gear once the lower gear would sit at or below this rpm.")]
    public float brakeDownshiftRpm = 6500f;
    [Tooltip("At full throttle, drop a gear once the lower gear would sit at or below this rpm.")]
    public float kickdownRpm = 6000f;
    [Range(0.5f, 1f), Tooltip("Road-speed rpm must reach this fraction of shiftUpRpm before upshifting, so wheelspin can't trigger upshifts.")]
    public float upshiftSpeedFraction = 0.85f;

    [Header("Braking & Racing ABS")]
    public float brakeFront = 760f;
    public float brakeRear = 525f;
    public float handbrakeTorque = 2000f;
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

    [Header("Tyres (override WheelCollider friction)")]
    public TireCurve tireForward = new TireCurve(0.16f, 2.20f, 0.45f, 1.80f, 2.80f);
    public TireCurve tireSideways = new TireCurve(0.18f, 2.30f, 0.50f, 1.90f, 1.65f);
    [Tooltip("Rear tyre curve while the handbrake is held.")]
    public TireCurve tireHandbrake = new TireCurve(0.25f, 0.90f, 0.55f, 0.70f, 0.90f);

    [Header("Aerodynamics (Downforce & Drag)")]
    public float downforceCoeff = 3.8f;
    public float downforceCap = 7500f;
    [Tooltip("Drag coefficient (Cd).")]
    public float aeroDragCoeff = 0.42f;
    [Tooltip("Frontal area in m². Drag force = 0.5 · ρ · Cd · A · v².")]
    public float frontalArea = 2.0f;

    [Header("Chassis Weight Transfer (Body Roll & Pitch)")]
    public float bodyRollCoeff = 2.8f;
    public float bodyPitchCoeff = 1.4f;
    public float chassisDamping = 8f;
    public float engineBrakeTorque = 90f;

    [Header("Driving Assists")]
    public bool enableTCS = true;
    public float tcsSlipThreshold = 0.25f;
    [Tooltip("Torque cut per unit of slip above the threshold.")]
    public float tcsGain = 2f;
    [Range(0f, 1f), Tooltip("Lowest fraction of torque traction control will leave.")]
    public float tcsMinTorque = 0.20f;
    [Tooltip("Strength of the oversteer correction. 0 disables it.")]
    public float counterSteerAssist = 0.35f;
    [Tooltip("Rear slip must exceed front slip by this much before the assist acts.")]
    public float counterSteerDeadband = 0.05f;

    [Header("Physics Substeps (WheelCollider)")]
    public float substepSpeedThreshold = 5f;
    public int substepsBelowThreshold = 12;
    public int substepsAboveThreshold = 15;

    [Header("Input Overrides (for testing / AI)")]
    public bool overrideInputs = false;
    public float inputSteer = 0f;
    public float inputAccel = 0f;
    public float inputBrake = 0f;
    public bool inputHandbrake = false;

    [Header("Audio")]
    public AudioClip engineClipAsset;
    public float engineVolume = 0.65f;

    const float MIN_SHIFT_INTERVAL = 0.30f;
    const float TCS_RECOVER_RATE = 3f;   // torque fraction per second
    const float MAX_ASSIST_ANGLE = 8f;

    // --- Runtime state ---
    private Rigidbody rb;
    private Transform chassisModel;
    private Vector3 initialPosition;
    private Quaternion initialRotation;

    private float steerInput;
    private float accelInput;
    private float brakeInput;
    private bool handbrake;

    private int currentGear = 1;
    private float currentRpm = 900f;
    private bool isShifting = false;
    private bool isReversing = false;
    private float shiftTimer = 0f;
    private float shiftCooldown = 0f;

    private float currentSteer = 0f;
    private float tcsFactor = 1f;
    private float flipTimer = 0f;

    private float currentRoll = 0f;
    private float currentPitch = 0f;

    private AudioSource engineAudio;

    public float SpeedKmh => rb != null ? rb.linearVelocity.magnitude * 3.6f : 0f;
    public float Rpm => currentRpm;
    public int CurrentGear => currentGear;
    public bool IsShifting => isShifting;
    public bool IsReversing => isReversing;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        chassisModel = transform.Find("GT3_P992");
    }

    void Start()
    {
        ApplyFrictionCurves(false);
        if (frontLeft != null)
            frontLeft.ConfigureVehicleSubsteps(substepSpeedThreshold, substepsBelowThreshold, substepsAboveThreshold);

        engineAudio = gameObject.AddComponent<AudioSource>();
        engineAudio.clip = engineClipAsset != null ? engineClipAsset : CreateProceduralFlat6Clip();
        engineAudio.loop = true;
        engineAudio.volume = engineVolume;
        engineAudio.spatialBlend = 0f;
        engineAudio.Play();
    }

    private void ApplyFrictionCurves(bool handbrakeHeld)
    {
        WheelFrictionCurve fwd = tireForward.ToUnity();
        WheelFrictionCurve side = tireSideways.ToUnity();
        WheelFrictionCurve slide = tireHandbrake.ToUnity();

        if (frontLeft != null) { frontLeft.forwardFriction = fwd; frontLeft.sidewaysFriction = side; }
        if (frontRight != null) { frontRight.forwardFriction = fwd; frontRight.sidewaysFriction = side; }
        WheelFrictionCurve rearFwd = handbrakeHeld ? slide : fwd;
        WheelFrictionCurve rearSide = handbrakeHeld ? slide : side;
        if (rearLeft != null) { rearLeft.forwardFriction = rearFwd; rearLeft.sidewaysFriction = rearSide; }
        if (rearRight != null) { rearRight.forwardFriction = rearFwd; rearRight.sidewaysFriction = rearSide; }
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
            float s = Mathf.Sin(phase) * 0.32f
                    + Mathf.Sin(phase * 2.0f) * 0.22f
                    + Mathf.Sin(phase * 3.0f) * 0.18f
                    + Mathf.Sin(phase * 4.0f) * 0.10f
                    + Mathf.Sin(phase * 6.0f) * 0.08f
                    + Mathf.Sin(phase * 0.5f) * 0.15f;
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
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            float steer = 0f, kbAccel = 0f, kbBrake = 0f, padAccel = 0f, padBrake = 0f;
            bool hb = false;

            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbAccel = 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbBrake = 1f;
                if (kb.spaceKey.isPressed) hb = true;
            }
            if (gp != null)
            {
                steer += gp.leftStick.ReadValue().x;
                padAccel = gp.rightTrigger.ReadValue();
                padBrake = gp.leftTrigger.ReadValue();
                if (gp.buttonSouth.isPressed) hb = true;
            }
            steerInput = Mathf.Clamp(steer, -1f, 1f);
            accelInput = VehicleMath.CombinePedal(kbAccel, padAccel);
            brakeInput = VehicleMath.CombinePedal(kbBrake, padBrake);
            handbrake = hb;
        }

        if (engineAudio != null && engineAudio.clip != null)
        {
            float basePitch = Mathf.Lerp(0.75f, 1.85f, Mathf.Clamp01((currentRpm - idleRpm) / (redlineRpm - idleRpm)));
            if (isShifting) basePitch *= 1.12f;
            engineAudio.pitch = basePitch;
            float pedal = isReversing ? brakeInput : accelInput;
            engineAudio.volume = Mathf.Lerp(engineVolume * 0.75f, engineVolume, 0.4f + 0.6f * pedal);
        }
    }

    void FixedUpdate()
    {
        if (rb == null || gearRatios == null || gearRatios.Length == 0) return;

        float dt = Time.fixedDeltaTime;
        Vector3 velocity = rb.linearVelocity;
        float speedMs = velocity.magnitude;
        float speedKmh = speedMs * 3.6f;
        float forwardSpeed = Vector3.Dot(velocity, transform.forward);
        float wheelRadius = rearLeft != null ? rearLeft.radius : 0.33f;

        // --- 1. Anti-roll bars ---
        ApplyAntiRollBar(frontLeft, frontRight, antiRollFront);
        ApplyAntiRollBar(rearLeft, rearRight, antiRollRear);

        // --- 2. Gearbox & engine rpm ---
        isReversing = brakeInput > 0.1f && forwardSpeed < 0.8f;
        UpdateGearbox(dt, forwardSpeed, wheelRadius);

        float rearRpmL = rearLeft != null ? Mathf.Abs(rearLeft.rpm) : 0f;
        float rearRpmR = rearRight != null ? Mathf.Abs(rearRight.rpm) : 0f;
        float driveRatio = (isReversing ? reverseRatio : gearRatios[currentGear - 1]) * finalDrive;
        float rawRpm = (rearRpmL + rearRpmR) * 0.5f * driveRatio;
        UpdateEngineRpm(rawRpm, dt);

        // --- 3. Steering ---
        UpdateSteering(speedMs, speedKmh, dt);

        // --- 4. Drive torque, traction control, limited-slip diff ---
        ApplyDriveTorque(rawRpm, driveRatio, speedKmh, forwardSpeed, rearRpmL, rearRpmR, dt);

        // --- 5. Brakes & tyres ---
        ApplyBraking(forwardSpeed);
        ApplyFrictionCurves(handbrake);

        // --- 6. Aerodynamics ---
        float downforce = Mathf.Min(downforceCap, downforceCoeff * speedMs * speedMs);
        if (downforce > 0f)
        {
            Vector3 frontPoint = transform.position + transform.forward * 1.1f;
            Vector3 rearPoint = transform.position - transform.forward * 1.1f;
            rb.AddForceAtPosition(-transform.up * (downforce * 0.42f), frontPoint, ForceMode.Force);
            rb.AddForceAtPosition(-transform.up * (downforce * 0.58f), rearPoint, ForceMode.Force);
        }
        rb.AddForce(VehicleMath.AeroDrag(velocity, aeroDragCoeff * frontalArea), ForceMode.Force);

        // --- 7. Flip recovery ---
        UpdateFlipRecovery(speedMs, dt);
    }

    private void UpdateGearbox(float dt, float forwardSpeed, float wheelRadius)
    {
        shiftCooldown -= dt;
        if (isShifting)
        {
            shiftTimer -= dt;
            if (shiftTimer <= 0f) isShifting = false;
            return;
        }
        if (isReversing)
        {
            currentGear = 1;
            return;
        }
        if (shiftCooldown > 0f) return;

        var settings = new VehicleMath.ShiftSettings
        {
            upRpm = shiftUpRpm,
            downRpm = shiftDownRpm,
            brakeDownshiftRpm = brakeDownshiftRpm,
            kickdownRpm = kickdownRpm,
            upshiftSpeedFraction = upshiftSpeedFraction
        };
        int change = VehicleMath.GearChange(currentGear, gearRatios, finalDrive, wheelRadius,
            currentRpm, Mathf.Max(0f, forwardSpeed), accelInput, brakeInput, settings);

        if (change > 0)
        {
            currentGear++;
            isShifting = true;
            shiftTimer = shiftTime;
            shiftCooldown = MIN_SHIFT_INTERVAL;
        }
        else if (change < 0)
        {
            currentGear--;
            isShifting = true;
            shiftTimer = shiftTime * 0.7f;
            shiftCooldown = MIN_SHIFT_INTERVAL * 0.7f;
            // Rev-match blip
            float ratioMultiplier = gearRatios[currentGear - 1] / gearRatios[currentGear];
            currentRpm = Mathf.Clamp(currentRpm * ratioMultiplier, idleRpm, redlineRpm * 0.94f);
        }
    }

    private void UpdateEngineRpm(float rawRpm, float dt)
    {
        float targetRpm = Mathf.Clamp(rawRpm, idleRpm, redlineRpm);
        if (accelInput < 0.05f && !isReversing && !handbrake && !isShifting)
            targetRpm = Mathf.Max(idleRpm, targetRpm * 0.96f + idleRpm * 0.04f);
        float blend = isShifting ? 24f : 15f;
        currentRpm = Mathf.Clamp(Mathf.Lerp(currentRpm, targetRpm, blend * dt), idleRpm, redlineRpm);
    }

    private void UpdateSteering(float speedMs, float speedKmh, float dt)
    {
        float speedRatio = Mathf.Clamp01(speedKmh / 220f);
        float currentMaxSteer = Mathf.Lerp(maxSteer, highSpeedSteer, speedRatio);
        float dynamicRate = Mathf.Lerp(steerRate, 160f, speedRatio);

        float assist = 0f;
        if (speedMs > 5f && counterSteerAssist > 0f && !isReversing)
        {
            float frontSlip = (SidewaysSlip(frontLeft) + SidewaysSlip(frontRight)) * 0.5f;
            float rearSlip = (SidewaysSlip(rearLeft) + SidewaysSlip(rearRight)) * 0.5f;
            assist = VehicleMath.CounterSteerAngle(frontSlip, rearSlip, steerInput,
                counterSteerAssist, counterSteerDeadband, MAX_ASSIST_ANGLE);
        }

        float target = steerInput * currentMaxSteer + assist;
        float rate = steerInput != 0f ? dynamicRate : steerReturnRate;
        currentSteer = Mathf.MoveTowards(currentSteer, target, rate * dt);

        if (frontLeft == null || frontRight == null) return;
        Vector2 angles = VehicleMath.Ackermann(currentSteer, wheelbase, trackWidth, maxSteer);
        frontLeft.steerAngle = angles.x;
        frontRight.steerAngle = angles.y;
    }

    private void ApplyDriveTorque(float rawRpm, float driveRatio, float speedKmh, float forwardSpeed,
        float rearRpmL, float rearRpmR, float dt)
    {
        float pedal = isReversing ? brakeInput : accelInput;
        float torque = engineTorque * VehicleMath.TorqueCurve(currentRpm, idleRpm, redlineRpm) * driveRatio * pedal;

        if (isShifting) torque *= 0.20f;
        torque *= Mathf.Clamp(0.50f + 0.50f * (speedKmh / 30f), 0.50f, 1.0f); // soften launches
        torque *= VehicleMath.RevLimiterFactor(rawRpm, redlineRpm, revLimiterRange);
        if (isReversing)
            torque *= Mathf.Clamp01((reverseTopKmh + forwardSpeed * 3.6f) / 5f);

        if (enableTCS)
        {
            float spin = Mathf.Max(SpinSlip(rearLeft), SpinSlip(rearRight));
            float target = VehicleMath.TractionFactor(spin, tcsSlipThreshold, tcsGain, tcsMinTorque);
            // Cut immediately, restore gradually.
            tcsFactor = target < tcsFactor ? target : Mathf.MoveTowards(tcsFactor, target, TCS_RECOVER_RATE * dt);
        }
        else
        {
            tcsFactor = 1f;
        }
        torque *= tcsFactor;

        VehicleMath.LsdSplit(rearRpmL, rearRpmR, out float biasL, out float biasR);
        float sign = isReversing ? -1f : 1f;
        if (rearLeft != null) rearLeft.motorTorque = sign * torque * biasL;
        if (rearRight != null) rearRight.motorTorque = sign * torque * biasR;
    }

    // Wheelspin amount in the current drive direction.
    private float SpinSlip(WheelCollider wc)
    {
        if (wc == null || !wc.GetGroundHit(out WheelHit hit)) return 0f;
        return isReversing ? Mathf.Abs(hit.forwardSlip) : Mathf.Max(0f, hit.forwardSlip);
    }

    static float SidewaysSlip(WheelCollider wc)
    {
        return wc != null && wc.GetGroundHit(out WheelHit hit) ? hit.sidewaysSlip : 0f;
    }

    private void ApplyBraking(float forwardSpeed)
    {
        var cmd = VehicleMath.Brakes(brakeInput, handbrake, accelInput, forwardSpeed,
            brakeFront, brakeRear, handbrakeTorque, engineBrakeTorque);
        SetBrake(frontLeft, cmd.front, 0f);
        SetBrake(frontRight, cmd.front, 0f);
        SetBrake(rearLeft, cmd.rear, cmd.rearFixed);
        SetBrake(rearRight, cmd.rear, cmd.rearFixed);
    }

    private void SetBrake(WheelCollider wc, float footTorque, float fixedTorque)
    {
        if (wc == null) return;
        float abs = 1f;
        if (enableABS && footTorque > 0f && wc.GetGroundHit(out WheelHit hit))
            abs = VehicleMath.AbsFactor(hit.forwardSlip);
        wc.brakeTorque = VehicleMath.WheelBrakeTorque(footTorque, abs, fixedTorque);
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

    private void UpdateFlipRecovery(float speedMs, float dt)
    {
        if (transform.up.y < 0.25f && speedMs < 2f) flipTimer += dt;
        else flipTimer = 0f;
        if (flipTimer < flipRecoverDelay) return;

        flipTimer = 0f;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        Quaternion flat = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 spot = transform.position + Vector3.up * 1.0f;
        rb.position = spot;
        rb.rotation = flat;
        transform.SetPositionAndRotation(spot, flat);
        Physics.SyncTransforms();
    }

    void LateUpdate()
    {
        SyncWheelVisual(frontLeft, visualFL, caliperFL);
        SyncWheelVisual(frontRight, visualFR, caliperFR);
        SyncWheelVisual(rearLeft, visualRL, caliperRL);
        SyncWheelVisual(rearRight, visualRR, caliperRR);
        UpdateBodyLean(Time.deltaTime);
    }

    // Visual only: runs per rendered frame so it stays smooth with Rigidbody interpolation.
    private void UpdateBodyLean(float dt)
    {
        if (chassisModel == null || rb == null) return;

        float speedMs = rb.linearVelocity.magnitude;
        float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);
        float t = Mathf.Clamp01(chassisDamping * dt);

        float latAccel = speedMs * rb.angularVelocity.y / 9.81f;
        float targetRoll = Mathf.Clamp(-latAccel * bodyRollCoeff, -5.5f, 5.5f);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, t);

        float accelG = forwardSpeed > 0f ? accelInput * 0.8f - brakeInput * 1.2f : 0f;
        float targetPitch = Mathf.Clamp(-accelG * bodyPitchCoeff, -2.5f, 2.0f);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, t);

        chassisModel.localRotation = Quaternion.Euler(currentPitch, 0f, currentRoll);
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
        transform.SetPositionAndRotation(targetPos, targetRot);
        Physics.SyncTransforms();

        foreach (var wc in new[] { frontLeft, frontRight, rearLeft, rearRight })
        {
            if (wc == null) continue;
            wc.motorTorque = 0f;
            wc.brakeTorque = 0f;
            wc.steerAngle = 0f;
            wc.rotationSpeed = 0f;
        }
        ApplyFrictionCurves(false);

        currentGear = 1;
        currentRpm = idleRpm;
        currentRoll = 0f;
        currentPitch = 0f;
        currentSteer = 0f;
        isShifting = false;
        isReversing = false;
        shiftTimer = 0f;
        shiftCooldown = 0f;
        tcsFactor = 1f;
        flipTimer = 0f;
    }
}
