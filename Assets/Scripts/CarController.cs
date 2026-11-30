using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Torche Torso (7-speed dual-clutch) on Unity WheelColliders.
//
// Defaults are tuned track-car values; estimates are marked in tooltips.
// Mass, centre of mass and inertia live on the Rigidbody (set by Pulse > Apply Car Setup).
// Tyre grip is set here every physics
// step and overrides the WheelCollider friction fields.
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

    [Header("Engine (4.0 flat-six, 510 PS @ 8400, 470 Nm @ 6100)")]
    [Tooltip("Peak crank torque in Nm.")]
    public float engineTorque = VehicleMath.TorsoPeakTorque;
    [Tooltip("Full-load torque as a fraction of peak, keyed by rpm.")]
    public AnimationCurve torqueCurve = VehicleMath.TorsoTorqueCurve();
    [Range(0.5f, 1f), Tooltip("Fraction of crank torque that reaches the wheels (estimate).")]
    public float drivetrainEfficiency = 0.90f;
    public float idleRpm = 900f;
    public float redlineRpm = 9000f;
    [Tooltip("Drive torque fades to zero over this many rpm below redline.")]
    public float revLimiterRange = 200f;
    [Tooltip("Engine speed the launch clutch holds at full throttle until the wheels catch up.")]
    public float launchRpm = 4500f;
    [Tooltip("Closed-throttle engine friction at redline, Nm at the crank (estimate). Gives engine braking.")]
    public float engineDragTorque = 70f;
    [Tooltip("Rotating inertia of crank, flywheel and clutch, kg·m² (estimate). Felt at the rear wheels × gear ratio², " +
             "so the wheels can't spin up instantly in low gears.")]
    public float engineInertia = 0.15f;

    [Header("Gearbox (7-speed Dual-Clutch)")]
    [Tooltip("Final drive scaled to this model's 0.34 m rear wheels so road speed per rpm matches.")]
    public float finalDrive = 3.93f;
    public float[] gearRatios = { 3.75f, 2.38f, 1.72f, 1.34f, 1.11f, 0.96f, 0.84f };
    public float reverseRatio = 3.20f;
    public float shiftTime = 0.06f;
    [Range(0f, 1f), Tooltip("Fraction of drive torque kept during a shift.")]
    public float shiftTorqueCut = 0.3f;
    [Tooltip("Upshift rpm at full throttle.")]
    public float shiftUpRpm = 8700f;
    [Tooltip("Upshift rpm at light throttle. Blends toward shiftUpRpm with pedal.")]
    public float partThrottleUpshiftRpm = 4500f;
    [Tooltip("Downshift when road speed drops the engine below this rpm.")]
    public float shiftDownRpm = 2500f;
    [Tooltip("Under braking, drop a gear once the lower gear would sit at or below this rpm.")]
    public float brakeDownshiftRpm = 7000f;
    [Tooltip("At full throttle, drop a gear once the lower gear would sit at or below this rpm.")]
    public float kickdownRpm = 6500f;
    [Tooltip("Never downshift if the lower gear would put the engine above this rpm.")]
    public float maxDownshiftRpm = 8500f;
    [Range(0.5f, 1f), Tooltip("Road-speed rpm must reach this fraction of the upshift rpm before upshifting, so wheelspin can't trigger upshifts.")]
    public float upshiftSpeedFraction = 0.85f;

    [Header("Brakes & ABS")]
    [Tooltip("Max brake torque per front wheel, Nm. More than the tyres can use; ABS limits it.")]
    public float brakeFront = 2400f;
    [Tooltip("Max brake torque per rear wheel, Nm.")]
    public float brakeRear = 1400f;
    public float handbrakeTorque = 2000f;
    public float reverseTopKmh = 30f;
    public bool enableABS = true;
    [Tooltip("ABS starts releasing a wheel once its lock-up slip passes this. Keep near the tyre's forward extremum slip.")]
    public float absSlipTarget = 0.12f;

    [Header("Steering Dynamics & Ackermann")]
    public float maxSteer = 30f;
    [Tooltip("Steering lock available at 220 km/h and above (keyboard aid).")]
    public float highSpeedSteer = 8f;
    public float steerRate = 280f;
    public float steerReturnRate = 450f;
    public float wheelbase = 2.45f;
    public float trackWidth = 1.62f;

    [Header("Suspension Anti-Roll Bars (Sway Bars)")]
    public float antiRollFront = 6500f;
    public float antiRollRear = 4200f;

    [Header("Tyres (override WheelCollider friction)")]
    [Tooltip("Longitudinal curve. Extremum value = peak friction coefficient.")]
    public TireCurve tireForward = new TireCurve(0.10f, 1.25f, 0.60f, 0.95f, 1f);
    [Tooltip("Lateral curve. Extremum value = peak friction coefficient.")]
    public TireCurve tireSideways = new TireCurve(0.12f, 1.10f, 0.50f, 0.88f, 1f);
    [Tooltip("Share grip between braking/traction and cornering (friction circle).")]
    public bool combinedSlip = true;
    [Range(0f, 1f), Tooltip("Lowest grip fraction left in one direction when the tyre is sliding in the other.")]
    public float combinedSlipMin = 0.35f;
    [Tooltip("Rolling resistance on surfaces without a TrackSurface component.")]
    public float asphaltRollingResistance = 0.012f;

    [Header("Aerodynamics")]
    [Tooltip("Downforce N per (m/s)². 1.22 gives 385 kg at 200 km/h (wing in its steepest setting).")]
    public float downforceCoeff = 1.22f;
    public float downforceCap = 12000f;
    [Range(0f, 1f)] public float frontDownforceShare = 0.42f;
    [Tooltip("Drag coefficient (Cd). Estimate, chosen so top speed lands near the published 318 km/h.")]
    public float aeroDragCoeff = 0.37f;
    [Tooltip("Frontal area in m².")]
    public float frontalArea = 2.0f;

    [Header("Visual Body Lean (extra, on top of real suspension movement)")]
    public float bodyRollCoeff = 0f;
    public float bodyPitchCoeff = 0f;
    public float chassisDamping = 8f;

    [Header("Driving Assists")]
    public bool enableTCS = true;
    [Range(0.3f, 1.2f), Tooltip("Traction control holds rear wheelspin at this fraction of the tyre's forward extremum slip, where traction is highest.")]
    public float tcsTargetFraction = 1.0f;
    [Tooltip("How fast traction control adjusts torque, per unit of slip error per second.")]
    public float tcsGain = 40f;
    [Range(0f, 1f), Tooltip("Lowest fraction of torque traction control will leave.")]
    public float tcsMinTorque = 0.10f;
    [Tooltip("Electronic Stability Control (ESC): cuts power and brakes the outside front wheel when the car slides.")]
    public bool enableStability = true;
    [Tooltip("Body sideslip angle where stability control starts to act.")]
    public float stabilityStartDeg = 5f;
    [Tooltip("Sideslip angle where stability control acts fully.")]
    public float stabilityFullDeg = 12f;
    [Range(0f, 1f), Tooltip("Fraction of drive torque left at full intervention.")]
    public float stabilityMinTorque = 0.2f;
    [Tooltip("Brake torque on the outside front wheel at full intervention, Nm.")]
    public float stabilityBrakeTorque = 1200f;
    [Tooltip("Strength of an oversteer-catching steering aid. 0 = off, like the real car.")]
    public float counterSteerAssist = 0f;
    [Tooltip("Rear slip must exceed front slip by this much before the assist acts.")]
    public float counterSteerDeadband = 0.05f;

    [Header("Physics Solver")]
    public float substepSpeedThreshold = 5f;
    public int substepsBelowThreshold = 12;
    public int substepsAboveThreshold = 15;
    [Tooltip("Rigidbody solver iterations. Higher keeps wall and multi-contact impacts stable.")]
    public int solverIterations = 12;
    public int solverVelocityIterations = 4;
    [Tooltip("Caps how fast PhysX pushes the car out of a wall it has sunk into, so contacts don't launch it.")]
    public float maxDepenetrationVelocity = 2f;

    [Header("Race Start")]
    [Tooltip("Holds the car on the starting grid during Pulse countdown while allowing free revving.")]
    public bool launchHold = false;

    [Header("Input Overrides (for testing / AI)")]
    public bool overrideInputs = false;
    public float inputSteer = 0f;
    public float inputAccel = 0f;
    public float inputBrake = 0f;
    public bool inputHandbrake = false;

    // Startup attract-mode autopilot (kept separate from overrideInputs so PlayMode tests stay clean)
    [HideInInspector] public bool attractMode = false;
    [HideInInspector] public float attractSteer = 0f;
    [HideInInspector] public float attractAccel = 0f;
    [HideInInspector] public float attractBrake = 0f;

    [Header("Audio")]
    public float engineVolume = 0.56f;

    const float MIN_SHIFT_INTERVAL = 0.30f;
    const float MAX_ASSIST_ANGLE = 8f;
    const float GRIP_SMOOTH_TIME = 0.04f;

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
    private float spinFiltered = 0f;
    private float flipTimer = 0f;
    private float sideslipDeg = 0f;
    private float stability = 0f;       // 0..1 current stability-control intervention
    private float driftBlend = 0f;      // 0..1 smooth human drift state

    private float currentRoll = 0f;
    private float currentPitch = 0f;

    private float baseRearWheelMass = 0f;

    // Per-wheel state, index order FL, FR, RL, RR.
    private readonly WheelCollider[] wheels = new WheelCollider[4];
    private readonly bool[] grounded = new bool[4];
    private readonly WheelHit[] hits = new WheelHit[4];
    private readonly TrackSurface[] surfaces = new TrackSurface[4];
    private readonly float[] fwdGripScale = { 1f, 1f, 1f, 1f };
    private readonly float[] sideGripScale = { 1f, 1f, 1f, 1f };
    private readonly Dictionary<Collider, TrackSurface> surfaceCache = new Dictionary<Collider, TrackSurface>();

    public event System.Action OnRespawned;

    public float SpeedKmh => rb != null ? rb.linearVelocity.magnitude * 3.6f : 0f;
    public float Rpm => currentRpm;
    public int CurrentGear => currentGear;
    public bool IsShifting => isShifting;
    public bool IsReversing => isReversing;
    public float ThrottleInput => accelInput;
    public float BrakeInput => brakeInput;
    public float SideslipDegrees => sideslipDeg;
    public float StabilityIntervention => stability;
    public float MaxTireSlip { get; private set; }
    public float TireSlipPan { get; private set; }
    public float CurbContact { get; private set; }
    public float GravelContact { get; private set; }
    public float GrassContact { get; private set; }
    public bool IsNitroActive { get; set; }
    public float NitroCharge { get; set; } = 0.5f;
    public bool IsDrifting => driftBlend > 0.22f;
    public float DriftIntensity => driftBlend;

    // Surface under a wheel (0..3 = FL, FR, RL, RR), or null for plain asphalt.
    public TrackSurface SurfaceUnder(int wheel) => grounded[wheel] ? surfaces[wheel] : null;

    // Steering lock available at a given speed, in degrees (sharper high-speed authority for human driving).
    public float MaxSteerAt(float speedKmh)
    {
        float hi = (!overrideInputs && !attractMode) ? Mathf.Max(highSpeedSteer, 12.5f) : highSpeedSteer;
        return Mathf.Lerp(maxSteer, hi, Mathf.Clamp01(speedKmh / 220f));
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        chassisModel = transform.Find("GT3_P992");
        CacheWheels();

        if (rb != null)
        {
            rb.solverIterations = solverIterations;
            rb.solverVelocityIterations = solverVelocityIterations;
            rb.maxDepenetrationVelocity = maxDepenetrationVelocity;
        }
    }

    void CacheWheels()
    {
        wheels[0] = frontLeft;
        wheels[1] = frontRight;
        wheels[2] = rearLeft;
        wheels[3] = rearRight;
    }

    void Start()
    {
        ApplyTyreGrip(1f);
        if (frontLeft != null)
            frontLeft.ConfigureVehicleSubsteps(substepSpeedThreshold, substepsBelowThreshold, substepsAboveThreshold);

        // Use real-time DSP VehicleAudio for the player car (skip on AI clones to keep audio clean).
        bool isAI = GetComponent<AIRacer>() != null;
        if (!isAI)
        {
            var dsp = GetComponent<VehicleAudio>();
            if (dsp == null) dsp = gameObject.AddComponent<VehicleAudio>();
            dsp.car = this;
            dsp.masterVolume = Mathf.Clamp(engineVolume * 1.15f, 0.2f, 1.2f);
        }

        // Attach Pulse VehicleVFX (brake lights + exhaust flames on all cars; skids & smoke on player car)
        var vfx = GetComponent<VehicleVFX>();
        if (vfx == null) vfx = gameObject.AddComponent<VehicleVFX>();
        vfx.car = this;
        vfx.enableParticles = !isAI;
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
        else if (attractMode)
        {
            steerInput = Mathf.Clamp(attractSteer, -1f, 1f);
            accelInput = Mathf.Clamp01(attractAccel);
            brakeInput = Mathf.Clamp01(attractBrake);
            handbrake = false;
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

        // Audio is driven continuously by VehicleAudio.
    }

    void FixedUpdate()
    {
        if (rb == null || gearRatios == null || gearRatios.Length == 0) return;
        if (wheels[0] != frontLeft) CacheWheels();

        float dt = Time.fixedDeltaTime;
        Vector3 velocity = rb.linearVelocity;
        float speedMs = velocity.magnitude;
        float speedKmh = speedMs * 3.6f;
        float forwardSpeed = Vector3.Dot(velocity, transform.forward);
        float wheelRadius = rearLeft != null ? rearLeft.radius : 0.33f;

        ReadWheels();
        sideslipDeg = VehicleMath.SideslipDegrees(transform.InverseTransformDirection(velocity));
        bool humanDrive = !overrideInputs && !attractMode;
        if (humanDrive && !isReversing && speedKmh > 38f && (grounded[2] || grounded[3]))
        {
            bool initiate = (handbrake && Mathf.Abs(steerInput) > 0.12f)
                         || (Mathf.Abs(sideslipDeg) > 10.5f && (Mathf.Abs(steerInput) > 0.15f || accelInput > 0.25f))
                         || (brakeInput > 0.35f && Mathf.Abs(steerInput) > 0.65f && speedKmh > 68f);
            bool sustain = driftBlend > 0.2f && Mathf.Abs(sideslipDeg) > 6.5f && speedKmh > 32f;
            float targetDrift = (initiate || sustain) ? 1f : 0f;
            float rate = targetDrift > driftBlend ? 7.5f : 4.2f;
            driftBlend = Mathf.MoveTowards(driftBlend, targetDrift, rate * dt);
        }
        else
        {
            driftBlend = Mathf.MoveTowards(driftBlend, 0f, 6.5f * dt);
        }

        float stabStart = humanDrive ? Mathf.Max(stabilityStartDeg, 16f) : stabilityStartDeg;
        float stabFull = humanDrive ? Mathf.Max(stabilityFullDeg, 36f) : stabilityFullDeg;
        float rawStab = enableStability && !isReversing
            ? VehicleMath.StabilityIntervention(sideslipDeg, stabStart, stabFull) : 0f;
        stability = humanDrive ? rawStab * Mathf.Lerp(1f, 0.25f, driftBlend) : rawStab;

        // --- 1. Anti-roll bars ---
        ApplyAntiRollBar(0, 1, antiRollFront);
        ApplyAntiRollBar(2, 3, antiRollRear);

        // --- 2. Gearbox & engine rpm ---
        if (launchHold)
        {
            isReversing = false;
            currentGear = 1;
            float freeRevTarget = Mathf.Lerp(idleRpm, redlineRpm * 0.88f, accelInput);
            currentRpm = Mathf.Clamp(Mathf.Lerp(currentRpm, freeRevTarget, 10f * dt), idleRpm, redlineRpm);
            UpdateSteering(speedMs, speedKmh, dt);
            for (int i = 0; i < 4; i++)
            {
                if (wheels[i] == null) continue;
                wheels[i].motorTorque = 0f;
                wheels[i].brakeTorque = 3500f;
            }
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            ApplyTyreGrip(1f - Mathf.Exp(-dt / GRIP_SMOOTH_TIME));
            return;
        }

        isReversing = brakeInput > 0.1f && accelInput < 0.1f && forwardSpeed < 0.8f;
        UpdateGearbox(dt, forwardSpeed, wheelRadius);

        float rearRpmL = rearLeft != null ? Mathf.Abs(rearLeft.rpm) : 0f;
        float rearRpmR = rearRight != null ? Mathf.Abs(rearRight.rpm) : 0f;
        float driveRatio = (isReversing ? reverseRatio : gearRatios[currentGear - 1]) * finalDrive;
        float rawRpm = (rearRpmL + rearRpmR) * 0.5f * driveRatio;
        ApplyDrivetrainInertia(driveRatio);
        UpdateEngineRpm(rawRpm, dt);

        // --- 3. Steering ---
        UpdateSteering(speedMs, speedKmh, dt);

        // --- 4. Drive torque, engine braking, traction control, limited-slip diff ---
        ApplyDriveTorque(rawRpm, driveRatio, forwardSpeed, rearRpmL, rearRpmR, dt);

        // --- 5. Brakes, tyres, rolling resistance ---
        ApplyBraking(forwardSpeed);
        ApplyTyreGrip(1f - Mathf.Exp(-dt / GRIP_SMOOTH_TIME));
        float downforce = Mathf.Min(downforceCap, downforceCoeff * speedMs * speedMs);
        ApplyRollingResistance(downforce);

        // --- 6. Aerodynamics & Responsive Player Turn-In / Controlled Drift Physics ---
        ApplyAero(velocity, downforce);
        if (humanDrive && speedMs > 8f && !isReversing && (grounded[0] || grounded[1]))
        {
            float steerAuthority = Mathf.Clamp01(speedKmh / 130f);
            float absSlip = Mathf.Abs(sideslipDeg);

            // Crisp turn-in & sweet-spot drift yaw authority (holds clean 20-34 deg powerslides without spinning out)
            float driftTorqueBoost = Mathf.Lerp(2400f, 5400f, Mathf.Max(driftBlend, handbrake ? 1f : 0f));
            float spinGuard = absSlip > 30f ? Mathf.Clamp01(1f - (absSlip - 30f) / 16f) : 1f;
            float turnTorque = steerInput * driftTorqueBoost * steerAuthority * spinGuard;
            rb.AddTorque(transform.up * turnTorque, ForceMode.Force);

            if (driftBlend > 0.1f)
            {
                // Anti-spin angular velocity damper so slides feel locked-in and controllable
                float excessSlip = Mathf.Max(0f, absSlip - 24f);
                float yawDamp = (1800f + excessSlip * 260f) * driftBlend;
                rb.AddTorque(-transform.up * (rb.angularVelocity.y * yawDamp), ForceMode.Force);

                // Drift momentum preservation + subtle Nitrous recharge while holding a clean powerslide
                if (accelInput > 0.2f && speedKmh < 245f)
                {
                    Vector3 slidePush = Vector3.Slerp(transform.forward, velocity.normalized, 0.35f);
                    rb.AddForce(slidePush * (2400f * driftBlend * accelInput), ForceMode.Force);
                    NitroCharge = Mathf.Min(1f, NitroCharge + 0.075f * driftBlend * dt);
                }
            }
            else if (Mathf.Abs(steerInput) < 0.08f && !handbrake)
            {
                rb.AddTorque(-transform.up * (rb.angularVelocity.y * 1950f), ForceMode.Force);
            }
        }

        // --- 7. Flip recovery ---
        UpdateFlipRecovery(speedMs, dt);
    }

    private void ReadWheels()
    {
        float maxSlip = 0f, leftSlip = 0f, rightSlip = 0f;
        int curbCount = 0, gravelCount = 0, grassCount = 0;
        for (int i = 0; i < 4; i++)
        {
            var wc = wheels[i];
            grounded[i] = wc != null && wc.GetGroundHit(out hits[i]);
            surfaces[i] = grounded[i] ? LookupSurface(hits[i].collider) : null;
            if (!grounded[i]) continue;

            string sName = surfaces[i] != null ? surfaces[i].surfaceName : "Asphalt";
            if (sName == "Curb") curbCount++;
            else if (sName == "Gravel") gravelCount++;
            else if (sName == "Grass") grassCount++;
            else
            {
                // Asphalt tyre slip for squeal audio (combined lateral + longitudinal)
                float fwd = Mathf.Abs(hits[i].forwardSlip) / Mathf.Max(0.05f, tireForward.extremumSlip);
                float side = Mathf.Abs(hits[i].sidewaysSlip) / Mathf.Max(0.05f, tireSideways.extremumSlip);
                float combined = Mathf.Sqrt(fwd * fwd + side * side) * 0.35f;
                if (combined > maxSlip) maxSlip = combined;
                if ((i & 1) == 0) leftSlip = Mathf.Max(leftSlip, combined);
                else rightSlip = Mathf.Max(rightSlip, combined);
            }
        }
        MaxTireSlip = Mathf.Clamp01(maxSlip);
        TireSlipPan = Mathf.Clamp(rightSlip - leftSlip, -1f, 1f);
        CurbContact = curbCount * 0.25f;
        GravelContact = gravelCount * 0.25f;
        GrassContact = grassCount * 0.25f;
    }

    private TrackSurface LookupSurface(Collider c)
    {
        if (c == null) return null;
        if (!surfaceCache.TryGetValue(c, out var s))
        {
            s = c.GetComponentInParent<TrackSurface>();
            surfaceCache[c] = s;
        }
        return s;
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
            upRpm = VehicleMath.UpshiftRpm(accelInput, partThrottleUpshiftRpm, shiftUpRpm),
            downRpm = shiftDownRpm,
            brakeDownshiftRpm = brakeDownshiftRpm,
            kickdownRpm = kickdownRpm,
            maxDownshiftRpm = maxDownshiftRpm,
            upshiftSpeedFraction = upshiftSpeedFraction
        };
        // Road speed from the front (undriven) wheel sensors, like the real gearbox: unaffected by
        // rear wheelspin, and still correct when the car is sliding sideways.
        float roadSpeed = frontLeft != null && frontRight != null
            ? VehicleMath.WheelSensorSpeed(frontLeft.rpm, frontRight.rpm, frontLeft.radius)
            : Mathf.Max(0f, forwardSpeed);
        int change = VehicleMath.GearChange(currentGear, gearRatios, finalDrive, wheelRadius,
            currentRpm, roadSpeed, accelInput, brakeInput, settings);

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

    private void ApplyDrivetrainInertia(float driveRatio)
    {
        if (rearLeft == null || rearRight == null) return;
        if (baseRearWheelMass <= 0f) baseRearWheelMass = rearLeft.mass;
        // During a shift the clutches are open, so the engine's inertia isn't coupled.
        float ratio = isShifting ? 0f : driveRatio;
        float m = VehicleMath.DrivenWheelMass(baseRearWheelMass, rearLeft.radius, engineInertia, ratio);
        if (Mathf.Abs(rearLeft.mass - m) > 0.01f) { rearLeft.mass = m; rearRight.mass = m; }
    }

    private void UpdateEngineRpm(float rawRpm, float dt)
    {
        float targetRpm = rawRpm;
        if (!isReversing && currentGear == 1)
            targetRpm = VehicleMath.ClutchSlipRpm(rawRpm, accelInput, idleRpm, launchRpm);
        targetRpm = Mathf.Clamp(targetRpm, idleRpm, redlineRpm);
        float blend = isShifting ? 24f : 15f;
        currentRpm = Mathf.Clamp(Mathf.Lerp(currentRpm, targetRpm, blend * dt), idleRpm, redlineRpm);
    }

    private void UpdateSteering(float speedMs, float speedKmh, float dt)
    {
        bool humanDrive = !overrideInputs && !attractMode;
        float speedRatio = Mathf.Clamp01(speedKmh / 220f);
        float currentMaxSteer = MaxSteerAt(speedKmh);
        float baseRate = humanDrive ? Mathf.Max(steerRate, 360f) : steerRate;
        float retRate = humanDrive ? Mathf.Max(steerReturnRate, 540f) : steerReturnRate;
        float dynamicRate = Mathf.Lerp(baseRate, humanDrive ? 225f : 160f, speedRatio);

        float csStrength = humanDrive ? Mathf.Max(counterSteerAssist, 0.42f) : counterSteerAssist;
        float assist = 0f;
        if (speedMs > 5f && csStrength > 0f && !isReversing)
        {
            float frontSlip = (SideSlip(0) + SideSlip(1)) * 0.5f;
            float rearSlip = (SideSlip(2) + SideSlip(3)) * 0.5f;
            assist = VehicleMath.CounterSteerAngle(frontSlip, rearSlip, steerInput,
                csStrength, counterSteerDeadband, MAX_ASSIST_ANGLE);
        }

        float target = steerInput * currentMaxSteer + assist;
        float rate = steerInput != 0f ? dynamicRate : retRate;
        currentSteer = Mathf.MoveTowards(currentSteer, target, rate * dt);

        if (frontLeft == null || frontRight == null) return;
        Vector2 angles = VehicleMath.Ackermann(currentSteer, wheelbase, trackWidth, maxSteer);
        frontLeft.steerAngle = angles.x;
        frontRight.steerAngle = angles.y;
    }

    private void ApplyDriveTorque(float rawRpm, float driveRatio, float forwardSpeed,
        float rearRpmL, float rearRpmR, float dt)
    {
        float pedal = isReversing ? brakeInput : accelInput;
        float crank = engineTorque * torqueCurve.Evaluate(currentRpm) * pedal;
        float drive = crank * driveRatio * drivetrainEfficiency;

        if (isShifting) drive *= shiftTorqueCut;
        drive *= VehicleMath.RevLimiterFactor(rawRpm, redlineRpm, revLimiterRange);
        if (isReversing)
            drive *= Mathf.Clamp01((reverseTopKmh + forwardSpeed * 3.6f) / 5f);

        if (enableTCS && drive > 0f)
        {
            // Slip-targeting traction control: integrates the error between rear wheelspin
            // (in the tyre model's own slip units) and the target just below peak traction.
            float target = tireForward.extremumSlip * tcsTargetFraction;
            float spin = Mathf.Max(SpinSlip(2), SpinSlip(3));
            spinFiltered = Mathf.Lerp(spinFiltered, spin, 1f - Mathf.Exp(-dt / 0.03f));
            tcsFactor = VehicleMath.TractionControlStep(tcsFactor, spinFiltered, target, tcsGain, dt, tcsMinTorque);
        }
        else
        {
            tcsFactor = 1f;
            spinFiltered = 0f;
        }
        drive *= tcsFactor;
        drive *= Mathf.Lerp(1f, stabilityMinTorque, stability);

        float biasL = 0.5f, biasR = 0.5f;
        if (drive > 0f) VehicleMath.LsdSplit(rearRpmL, rearRpmR, out biasL, out biasR);

        // Engine braking: closed-throttle friction through the gearbox, split evenly.
        float engineBrake = 0f;
        if (!isReversing && !isShifting && accelInput < 0.05f && forwardSpeed > 0f)
        {
            engineBrake = VehicleMath.EngineDragTorque(currentRpm, idleRpm, redlineRpm, engineDragTorque)
                          * driveRatio * VehicleMath.EngineBrakeFade(rawRpm, idleRpm);
        }

        float sign = isReversing ? -1f : 1f;
        if (rearLeft != null) rearLeft.motorTorque = sign * drive * biasL - engineBrake * 0.5f;
        if (rearRight != null) rearRight.motorTorque = sign * drive * biasR - engineBrake * 0.5f;
    }

    // Wheelspin in the current drive direction, computed from wheel and ground speed with the
    // same formula WheelCollider's friction curve uses. Smoother than WheelHit.forwardSlip,
    // which is reported per substep.
    private float SpinSlip(int i)
    {
        if (!grounded[i]) return 0f;
        var wc = wheels[i];
        float wheelSpeed = wc.rpm * (2f * Mathf.PI / 60f) * wc.radius;
        float groundSpeed = Vector3.Dot(rb.GetPointVelocity(hits[i].point), hits[i].forwardDir);
        float slip = VehicleMath.ForwardSlip(wheelSpeed, groundSpeed);
        return isReversing ? Mathf.Max(0f, -slip) : Mathf.Max(0f, slip);
    }

    private float SideSlip(int i) => grounded[i] ? hits[i].sidewaysSlip : 0f;

    private void ApplyBraking(float forwardSpeed)
    {
        var cmd = VehicleMath.Brakes(brakeInput, handbrake, forwardSpeed, brakeFront, brakeRear, handbrakeTorque);
        float escLeft = 0f, escRight = 0f;
        if (stability > 0f)
        {
            float t = stability * stabilityBrakeTorque;
            if (VehicleMath.StabilityBrakeSide(sideslipDeg) < 0) escLeft = t; else escRight = t;
        }
        // Stability braking goes through ABS like a pedal application.
        SetBrake(0, Mathf.Max(cmd.front, escLeft), 0f);
        SetBrake(1, Mathf.Max(cmd.front, escRight), 0f);
        SetBrake(2, cmd.rear, cmd.rearFixed);
        SetBrake(3, cmd.rear, cmd.rearFixed);
    }

    private void SetBrake(int i, float footTorque, float fixedTorque)
    {
        var wc = wheels[i];
        if (wc == null) return;
        float abs = 1f;
        if (enableABS && footTorque > 0f && grounded[i])
            abs = VehicleMath.AbsFactor(hits[i].forwardSlip, absSlipTarget);
        wc.brakeTorque = VehicleMath.WheelBrakeTorque(footTorque, abs, fixedTorque);
    }

    // blend: 0..1 fraction to move the combined-slip scales toward their targets this step.
    private void ApplyTyreGrip(float blend)
    {
        bool humanDrive = !overrideInputs && !attractMode;
        for (int i = 0; i < 4; i++)
        {
            var wc = wheels[i];
            if (wc == null) continue;

            float surfaceGrip = 1f, fwdTarget = 1f, sideTarget = 1f;
            if (grounded[i])
            {
                if (surfaces[i] != null) surfaceGrip = surfaces[i].grip;
                if (combinedSlip)
                {
                    sideTarget = VehicleMath.CombinedSlipScale(hits[i].forwardSlip, tireForward.extremumSlip, combinedSlipMin);
                    fwdTarget = VehicleMath.CombinedSlipScale(hits[i].sidewaysSlip, tireSideways.extremumSlip, combinedSlipMin);
                }
            }
            fwdGripScale[i] = Mathf.Lerp(fwdGripScale[i], fwdTarget, blend);
            sideGripScale[i] = Mathf.Lerp(sideGripScale[i], sideTarget, blend);

            float rearDriftGrip = Mathf.Lerp(1.18f, 0.66f, Mathf.Max(driftBlend, handbrake ? 1f : 0f));
            float sideMult = humanDrive ? (i >= 2 ? rearDriftGrip : Mathf.Lerp(1.18f, 1.26f, driftBlend)) : 1.0f;
            float fwdMult = humanDrive ? 1.08f : 1.0f;
            wc.forwardFriction = tireForward.ToUnity(surfaceGrip * fwdGripScale[i] * fwdMult);
            wc.sidewaysFriction = tireSideways.ToUnity(surfaceGrip * sideGripScale[i] * sideMult);
        }
    }

    // Wheel load for rolling resistance: static share plus downforce share. WheelHit.force is
    // not usable here; with vehicle substeps it reports only part of the load.
    private void ApplyRollingResistance(float downforce)
    {
        for (int i = 0; i < 4; i++)
        {
            if (!grounded[i]) continue;
            WheelHit h = hits[i];
            float share = i < 2 ? frontDownforceShare * 0.5f : (1f - frontDownforceShare) * 0.5f;
            float load = wheels[i].sprungMass * VehicleMath.Gravity + downforce * share;
            float crr = surfaces[i] != null ? surfaces[i].rollingResistance : asphaltRollingResistance;
            float rollSpeed = Vector3.Dot(rb.GetPointVelocity(h.point), h.forwardDir);
            float f = VehicleMath.RollingResistance(crr, load, rollSpeed);
            if (f > 0f) rb.AddForceAtPosition(-Mathf.Sign(rollSpeed) * f * h.forwardDir, h.point);
        }
    }

    private void ApplyAero(Vector3 velocity, float downforce)
    {
        if (downforce > 0f && frontLeft != null && frontRight != null && rearLeft != null && rearRight != null)
        {
            Vector3 frontAxle = (frontLeft.transform.position + frontRight.transform.position) * 0.5f;
            Vector3 rearAxle = (rearLeft.transform.position + rearRight.transform.position) * 0.5f;
            rb.AddForceAtPosition(-transform.up * (downforce * frontDownforceShare), frontAxle, ForceMode.Force);
            rb.AddForceAtPosition(-transform.up * (downforce * (1f - frontDownforceShare)), rearAxle, ForceMode.Force);
        }
        rb.AddForce(VehicleMath.AeroDrag(velocity, aeroDragCoeff * frontalArea), ForceMode.Force);
    }

    private void ApplyAntiRollBar(int left, int right, float stiffness)
    {
        WheelCollider l = wheels[left], r = wheels[right];
        if (l == null || r == null) return;

        float travelL = 1.0f;
        float travelR = 1.0f;
        if (grounded[left])
            travelL = (-l.transform.InverseTransformPoint(hits[left].point).y - l.radius) / l.suspensionDistance;
        if (grounded[right])
            travelR = (-r.transform.InverseTransformPoint(hits[right].point).y - r.radius) / r.suspensionDistance;

        float antiRollForce = (travelL - travelR) * stiffness;
        if (grounded[left])
            rb.AddForceAtPosition(l.transform.up * -antiRollForce, l.transform.position);
        if (grounded[right])
            rb.AddForceAtPosition(r.transform.up * antiRollForce, r.transform.position);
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
        if (bodyRollCoeff == 0f && bodyPitchCoeff == 0f && currentRoll == 0f && currentPitch == 0f) return;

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

        CacheWheels();
        surfaceCache.Clear();
        for (int i = 0; i < 4; i++)
        {
            fwdGripScale[i] = 1f;
            sideGripScale[i] = 1f;
            grounded[i] = false;
            var wc = wheels[i];
            if (wc == null) continue;
            wc.motorTorque = 0f;
            wc.brakeTorque = 0f;
            wc.steerAngle = 0f;
            wc.rotationSpeed = 0f;
        }
        ApplyTyreGrip(1f);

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
        spinFiltered = 0f;
        flipTimer = 0f;
        sideslipDeg = 0f;
        stability = 0f;
        OnRespawned?.Invoke();
    }
}
