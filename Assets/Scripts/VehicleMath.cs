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

    // ---------------- Engine ----------------

    // Normalised torque (0..1) for a naturally aspirated flat-6.
    public static float TorqueCurve(float rpm, float idle, float redline)
    {
        float norm = Mathf.Clamp01((rpm - idle) / (redline - idle));
        if (norm < 0.25f) return Mathf.Lerp(0.65f, 0.88f, norm / 0.25f);
        if (norm < 0.65f) return Mathf.Lerp(0.88f, 1.0f, (norm - 0.25f) / 0.40f);
        if (norm < 0.85f) return Mathf.Lerp(1.0f, 0.94f, (norm - 0.65f) / 0.20f);
        return Mathf.Lerp(0.94f, 0.60f, (norm - 0.85f) / 0.15f);
    }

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

    // ---------------- Gearbox ----------------

    [Serializable]
    public struct ShiftSettings
    {
        public float upRpm;                // upshift when the engine reaches this
        public float downRpm;              // downshift when road speed drops the engine below this
        public float brakeDownshiftRpm;    // under braking, drop a gear once the lower gear would sit at or below this
        public float kickdownRpm;          // at full throttle, drop a gear once the lower gear would sit at or below this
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
            if (lowerRpm >= s.upRpm) return 0;                                 // would over-rev
            if (roadRpm < s.downRpm) return -1;                                // coasting or lugging
            if (brake > 0.08f && lowerRpm <= s.brakeDownshiftRpm) return -1;   // braking
            if (accel >= 0.95f && lowerRpm <= s.kickdownRpm) return -1;        // kickdown
        }
        return 0;
    }

    // ---------------- Traction control & differential ----------------

    // spinSlip: largest positive forwardSlip on the driven axle.
    public static float TractionFactor(float spinSlip, float threshold, float gain = 0.85f, float floor = 0.65f)
    {
        if (spinSlip <= threshold) return 1f;
        return Mathf.Clamp(1f - (spinSlip - threshold) * gain, floor, 1f);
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

    // ---------------- Brakes ----------------

    public struct BrakeCommand
    {
        public float front;      // foot brake torque per front wheel, before ABS
        public float rear;       // foot brake torque per rear wheel, before ABS
        public float rearFixed;  // handbrake or engine-overrun torque per rear wheel, not ABS-modulated
    }

    public static BrakeCommand Brakes(float brake, bool handbrake, float accel, float forwardSpeed,
        float brakeFront, float brakeRear, float handbrakeTorque, float engineBrakeTorque)
    {
        var c = new BrakeCommand();
        bool footBraking = brake > 0.08f && forwardSpeed >= 0.8f;
        if (footBraking)
        {
            c.front = brake * brakeFront;
            c.rear = brake * brakeRear;
        }

        if (handbrake) c.rearFixed = handbrakeTorque;
        else if (!footBraking && accel < 0.05f && forwardSpeed > 1f) c.rearFixed = engineBrakeTorque;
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

    public WheelFrictionCurve ToUnity() => new WheelFrictionCurve
    {
        extremumSlip = extremumSlip,
        extremumValue = extremumValue,
        asymptoteSlip = asymptoteSlip,
        asymptoteValue = asymptoteValue,
        stiffness = stiffness
    };
}
