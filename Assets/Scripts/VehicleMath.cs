using System;
using UnityEngine;

// Pure vehicle math used by CarController. No scene state, so it can be unit tested.
//
// Slip sign convention (Unity 6000.6, verified by the ForwardSlipSign play-mode test;
// the 6000.6 docs state the opposite):
//   WheelHit.forwardSlip  > 0  wheel spins faster than the ground (wheelspin)
//   WheelHit.forwardSlip  < 0  wheel turns slower than the ground (braking / lock-up)
//   WheelHit.sidewaysSlip < 0  in a right-hand turn, > 0 in a left-hand turn
public static class VehicleMath
{
    public const float AirDensity = 1.225f;
    public const float Gravity = 9.81f;

    // ---------------- Engine ----------------

    // Torche Torso 4.0L flat-six full-load torque (Nm) by rpm. Peak 470 Nm at 6100 rpm and
    // 510 PS (375 kW) at 8400 rpm; the rest of the
    // shape is an estimate for a high-revving naturally aspirated engine.
    static readonly float[] CurveRpm = { 900f, 2000f, 3000f, 4000f, 5000f, 6100f, 7000f, 8000f, 8400f, 9000f };
    static readonly float[] CurveNm = { 235f, 330f, 370f, 410f, 440f, 470f, 466f, 448f, 426f, 395f };

    public const float TorsoPeakTorque = 470f;

    public static float TorsoTorqueNm(float rpm)
    {
        if (rpm <= CurveRpm[0]) return CurveNm[0];
        for (int i = 1; i < CurveRpm.Length; i++)
        {
            if (rpm <= CurveRpm[i])
            {
                float t = (rpm - CurveRpm[i - 1]) / (CurveRpm[i] - CurveRpm[i - 1]);
                return Mathf.Lerp(CurveNm[i - 1], CurveNm[i], t);
            }
        }
        return CurveNm[CurveNm.Length - 1];
    }

    // The Torche Torso torque curve normalised to its peak, as an AnimationCurve keyed by rpm.
    public static AnimationCurve TorsoTorqueCurve()
    {
        var keys = new Keyframe[CurveRpm.Length];
        for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(CurveRpm[i], CurveNm[i] / TorsoPeakTorque);
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
        return curve;
    }

    public static float PowerKw(float torqueNm, float rpm) => torqueNm * rpm * 2f * Mathf.PI / 60f / 1000f;

    // Torque multiplier that fades to 0 over the last softRange rpm before redline.
    // rawRpm is the unclamped rpm implied by driven-wheel speed.
    public static float RevLimiterFactor(float rawRpm, float redline, float softRange)
    {
        if (softRange <= 0f) return rawRpm < redline ? 1f : 0f;
        return Mathf.Clamp01((redline - rawRpm) / softRange);
    }

    public static float EngineRpmFromSpeed(float speedMs, float wheelRadius, float totalRatio)
    {
        if (wheelRadius <= 0f) return 0f;
        float wheelRpm = Mathf.Abs(speedMs) / (2f * Mathf.PI * wheelRadius) * 60f;
        return wheelRpm * totalRatio;
    }

    // Engine speed while the launch clutch slips: the engine holds at least the
    // throttle-dependent launch rpm until the wheels catch up.
    public static float ClutchSlipRpm(float wheelRpm, float throttle, float idle, float launchRpm)
    {
        float held = Mathf.Lerp(idle, launchRpm, Mathf.Clamp01(throttle));
        return Mathf.Max(wheelRpm, held);
    }

    // Closed-throttle engine friction at the crank (Nm, positive). Grows with rpm.
    public static float EngineDragTorque(float rpm, float idle, float redline, float dragAtRedline)
    {
        float norm = Mathf.Clamp01((rpm - idle) / (redline - idle));
        return dragAtRedline * (0.25f + 0.75f * norm);
    }

    // Engine braking fades out as the driveline approaches idle, so a closed throttle
    // never pushes a nearly stopped car backwards.
    public static float EngineBrakeFade(float wheelRpm, float idle)
    {
        return Mathf.Clamp01((wheelRpm - idle) / (idle * 0.5f));
    }

    // ---------------- Gearbox ----------------

    [Serializable]
    public struct ShiftSettings
    {
        public float upRpm;                // upshift when the engine reaches this
        public float downRpm;              // downshift when road speed drops the engine below this
        public float brakeDownshiftRpm;    // under braking, drop a gear once the lower gear would sit at or below this
        public float kickdownRpm;          // at full throttle, drop a gear once the lower gear would sit at or below this
        public float maxDownshiftRpm;      // never downshift if the lower gear would exceed this
        public float upshiftSpeedFraction; // road-speed rpm must reach upRpm * this before upshifting (blocks upshifts during wheelspin)
    }

    // Returns +1 (upshift), -1 (downshift) or 0. gear is 1-based.
    // engineRpm is the wheel-based engine rpm; road-speed rpm is derived from speedMs.
    public static int GearChange(int gear, float[] ratios, float finalDrive, float wheelRadius,
        float engineRpm, float speedMs, float accel, float brake, in ShiftSettings s)
    {
        if (ratios == null || ratios.Length == 0) return 0;
        int n = ratios.Length;
        gear = Mathf.Clamp(gear, 1, n);

        float roadRpm = EngineRpmFromSpeed(speedMs, wheelRadius, ratios[gear - 1] * finalDrive);

        if (gear < n && accel > 0.15f && engineRpm >= s.upRpm && roadRpm >= s.upRpm * s.upshiftSpeedFraction)
            return 1;

        if (gear > 1)
        {
            float lowerRpm = EngineRpmFromSpeed(speedMs, wheelRadius, ratios[gear - 2] * finalDrive);
            if (lowerRpm >= s.maxDownshiftRpm) return 0;                       // would over-rev
            if (roadRpm < s.downRpm) return -1;                                // coasting or lugging
            if (brake > 0.08f && lowerRpm <= s.brakeDownshiftRpm) return -1;   // braking
            if (accel >= 0.95f && lowerRpm <= s.kickdownRpm) return -1;        // kickdown
        }
        return 0;
    }

    // Upshift point for the current throttle: short shifts when cruising, redline at full throttle.
    public static float UpshiftRpm(float accel, float partThrottleRpm, float fullThrottleRpm)
    {
        return Mathf.Lerp(partThrottleRpm, fullThrottleRpm, Mathf.Clamp01(accel));
    }

    // ---------------- Traction control & differential ----------------

    // Longitudinal slip as WheelCollider defines it (and as its friction curve uses it):
    // (wheel surface speed - ground speed) / max(|wheel|, |ground|, floor), in -1..1.
    // Positive = wheelspin, negative = locking.
    public static float ForwardSlip(float wheelSurfaceSpeed, float groundSpeed, float floor = 1f)
    {
        float reference = Mathf.Max(Mathf.Abs(wheelSurfaceSpeed), Mathf.Abs(groundSpeed), floor);
        return Mathf.Clamp((wheelSurfaceSpeed - groundSpeed) / reference, -1f, 1f);
    }

    // WheelCollider mass that gives a driven wheel the rotational inertia of the wheel itself
    // plus its share of the engine's inertia seen through the gearing (I × ratio²).
    // WheelCollider uses I = 0.5 · m · r², so m = 2I / r².
    public static float DrivenWheelMass(float wheelMass, float wheelRadius, float engineInertia, float totalRatio, int drivenWheels = 2)
    {
        if (wheelRadius <= 0f) return wheelMass;
        float wheelI = 0.5f * wheelMass * wheelRadius * wheelRadius;
        float engineShare = engineInertia * totalRatio * totalRatio / Mathf.Max(1, drivenWheels);
        return 2f * (wheelI + engineShare) / (wheelRadius * wheelRadius);
    }

    // One step of slip-targeting traction control: integrates the error between driven-wheel
    // spin and the target slip into the torque factor (1 = full torque).
    public static float TractionControlStep(float factor, float spinSlip, float targetSlip, float gain, float dt, float minFactor)
    {
        return Mathf.Clamp(factor + gain * (targetSlip - spinSlip) * dt, minFactor, 1f);
    }

    // Limited-slip split of axle torque. Moves torque away from the faster wheel.
    // biasL + biasR == 1.
    public static void LsdSplit(float rpmL, float rpmR, out float biasL, out float biasR)
    {
        float diff = rpmL - rpmR;
        float bias = Mathf.Abs(diff) > 5f ? Mathf.Clamp(diff / 60f, -0.22f, 0.22f) : 0f;
        biasL = 0.5f - bias;
        biasR = 0.5f + bias;
    }

    // ---------------- Tyres ----------------

    // Friction-circle approximation for WheelCollider, which otherwise gives each
    // direction its full grip independently. Returns the fraction of grip left in one
    // direction given the slip in the other: utilisation u = |slip| / peakSlip.
    // Within the peak, grip follows sqrt(1 - 0.5u²); past it the tyre is sliding and
    // the remaining grip falls toward minScale by 3× peak slip.
    public static float CombinedSlipScale(float otherSlip, float otherPeakSlip, float minScale = 0.35f)
    {
        if (otherPeakSlip <= 0f) return 1f;
        float u = Mathf.Abs(otherSlip) / otherPeakSlip;
        if (u <= 1f) return Mathf.Sqrt(1f - 0.5f * u * u);
        return Mathf.Lerp(0.70710678f, minScale, Mathf.Clamp01((u - 1f) * 0.5f));
    }

    // Rolling resistance force (N, positive) for a wheel rolling at rollSpeed m/s.
    // Fades in over the first 0.5 m/s so a stopped car isn't pushed around.
    public static float RollingResistance(float coefficient, float wheelLoad, float rollSpeed)
    {
        return coefficient * Mathf.Max(0f, wheelLoad) * Mathf.Clamp01(Mathf.Abs(rollSpeed) / 0.5f);
    }

    // ---------------- Electronic Stability Control (ESC) ----------------

    // Body sideslip angle in degrees: angle from the car's heading to its velocity,
    // positive when the car is moving toward its right. Zero when nearly stopped.
    public static float SideslipDegrees(Vector3 localVelocity, float minSpeed = 3f)
    {
        if (localVelocity.z < minSpeed) return 0f;
        return Mathf.Atan2(localVelocity.x, localVelocity.z) * Mathf.Rad2Deg;
    }

    // 0 below startDeg of sideslip, rising to 1 at fullDeg.
    public static float StabilityIntervention(float sideslipDeg, float startDeg, float fullDeg)
    {
        return Mathf.Clamp01((Mathf.Abs(sideslipDeg) - startDeg) / Mathf.Max(0.01f, fullDeg - startDeg));
    }

    // Which front wheel stability control brakes to stop a slide: the wheel on the side the
    // car is sliding toward (the outside of the turn). -1 = left front, +1 = right front.
    public static int StabilityBrakeSide(float sideslipDeg) => sideslipDeg < 0f ? -1 : 1;

    // Road speed seen by wheel speed sensors on the undriven wheels.
    public static float WheelSensorSpeed(float rpmLeft, float rpmRight, float radius)
    {
        return (Mathf.Abs(rpmLeft) + Mathf.Abs(rpmRight)) * 0.5f * 2f * Mathf.PI / 60f * radius;
    }

    // ---------------- Brakes ----------------

    public struct BrakeCommand
    {
        public float front;      // foot brake torque per front wheel, before ABS
        public float rear;       // foot brake torque per rear wheel, before ABS
        public float rearFixed;  // handbrake torque per rear wheel, not ABS-modulated
    }

    public static BrakeCommand Brakes(float brake, bool handbrake, float forwardSpeed,
        float brakeFront, float brakeRear, float handbrakeTorque)
    {
        var c = new BrakeCommand();
        if (brake > 0.08f && forwardSpeed >= 0.8f)
        {
            c.front = brake * brakeFront;
            c.rear = brake * brakeRear;
        }
        if (handbrake) c.rearFixed = handbrakeTorque;
        return c;
    }

    // Per-wheel ABS. Releases brake pressure only when the wheel is locking (negative slip).
    public static float AbsFactor(float forwardSlip, float lockThreshold = 0.16f, float gain = 2.5f)
    {
        float lockSlip = -forwardSlip;
        if (lockSlip <= lockThreshold) return 1f;
        return Mathf.Clamp01(1f - (lockSlip - lockThreshold) * gain);
    }

    public static float WheelBrakeTorque(float footTorque, float absFactor, float fixedTorque)
    {
        return Mathf.Max(footTorque * absFactor, fixedTorque);
    }

    // ---------------- Steering ----------------

    // Extra front steer angle (degrees) that catches oversteer. Acts only when the rear
    // axle slips more than the front by more than deadband, steers toward the slide
    // (same sign as the rear slip), and fades out when the driver isn't steering.
    public static float CounterSteerAngle(float frontSlip, float rearSlip, float steerInput,
        float gain, float deadband, float maxAngle)
    {
        float excess = Mathf.Abs(rearSlip) - Mathf.Abs(frontSlip) - deadband;
        if (excess <= 0f || gain <= 0f) return 0f;
        float fade = Mathf.Clamp01(Mathf.Abs(steerInput) / 0.25f);
        float angle = Mathf.Sign(rearSlip) * excess * gain * 25f * fade;
        return Mathf.Clamp(angle, -maxAngle, maxAngle);
    }

    // Ackermann geometry: the inner wheel steers more than the outer wheel.
    // Returns (left, right) steer angles in degrees.
    public static Vector2 Ackermann(float steerAngle, float wheelbase, float trackWidth, float maxSteer)
    {
        if (Mathf.Abs(steerAngle) < 0.01f) return Vector2.zero;
        float turnRadius = wheelbase / Mathf.Tan(Mathf.Abs(steerAngle) * Mathf.Deg2Rad);
        float inner = Mathf.Atan(wheelbase / (turnRadius - trackWidth * 0.5f)) * Mathf.Rad2Deg;
        float outer = Mathf.Atan(wheelbase / (turnRadius + trackWidth * 0.5f)) * Mathf.Rad2Deg;
        inner = Mathf.Min(inner, maxSteer);
        outer = Mathf.Min(outer, maxSteer);
        return steerAngle > 0f ? new Vector2(outer, inner) : new Vector2(-inner, -outer);
    }

    // ---------------- Aero & input ----------------

    // Quadratic drag opposing the velocity. dragArea is Cd * frontal area (m^2).
    public static Vector3 AeroDrag(Vector3 velocity, float dragArea)
    {
        return -0.5f * AirDensity * dragArea * velocity.magnitude * velocity;
    }

    // Combines two pedal sources (keyboard + gamepad) without exceeding full pedal.
    public static float CombinePedal(float a, float b) => Mathf.Clamp01(a + b);
}

// Serializable stand-in for WheelFrictionCurve so tyre grip is editable on CarController.
[Serializable]
public struct TireCurve
{
    public float extremumSlip;
    public float extremumValue;
    public float asymptoteSlip;
    public float asymptoteValue;
    public float stiffness;

    public TireCurve(float extremumSlip, float extremumValue, float asymptoteSlip, float asymptoteValue, float stiffness)
    {
        this.extremumSlip = extremumSlip;
        this.extremumValue = extremumValue;
        this.asymptoteSlip = asymptoteSlip;
        this.asymptoteValue = asymptoteValue;
        this.stiffness = stiffness;
    }

    public WheelFrictionCurve ToUnity(float stiffnessScale = 1f) => new WheelFrictionCurve
    {
        extremumSlip = extremumSlip,
        extremumValue = extremumValue,
        asymptoteSlip = asymptoteSlip,
        asymptoteValue = asymptoteValue,
        stiffness = stiffness * stiffnessScale
    };
}
