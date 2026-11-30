using NUnit.Framework;
using UnityEngine;

public class VehicleMathTests
{
    // Scene gearing: wheel radius 0.33 m, final drive 3.8.
    static readonly float[] Ratios = { 3.4f, 2.5f, 1.9f, 1.5f, 1.2f, 1.0f };
    const float FinalDrive = 3.8f;
    const float Radius = 0.33f;

    static readonly VehicleMath.ShiftSettings Shift = new VehicleMath.ShiftSettings
    {
        upRpm = 8000f,
        downRpm = 3200f,
        brakeDownshiftRpm = 6500f,
        kickdownRpm = 6000f,
        maxDownshiftRpm = 8000f,
        upshiftSpeedFraction = 0.85f
    };

    static float SpeedForRpm(float rpm, int gear) =>
        rpm / (Ratios[gear - 1] * FinalDrive) / 60f * 2f * Mathf.PI * Radius;

    static int Change(int gear, float rpm, float speedMs, float accel, float brake) =>
        VehicleMath.GearChange(gear, Ratios, FinalDrive, Radius, rpm, speedMs, accel, brake, Shift);

    // ---------------- Gearbox ----------------

    [Test]
    public void Upshifts_AtShiftRpm_WithThrottle()
    {
        float v = SpeedForRpm(8100f, 3);
        Assert.AreEqual(1, Change(3, 8100f, v, 1f, 0f));
    }

    [Test]
    public void NoUpshift_InTopGear()
    {
        float v = SpeedForRpm(8500f, 6);
        Assert.AreEqual(0, Change(6, 8500f, v, 1f, 0f));
    }

    [Test]
    public void NoUpshift_WhenRpmComesFromWheelspin()
    {
        // Engine at 8100 rpm but road speed only accounts for 6000 rpm.
        // (Part throttle, so kickdown doesn't apply.)
        float v = SpeedForRpm(6000f, 2);
        Assert.AreEqual(0, Change(2, 8100f, v, 0.8f, 0f));
    }

    [Test]
    public void NoUpshift_WithoutThrottle()
    {
        float v = SpeedForRpm(8100f, 3);
        Assert.AreEqual(0, Change(3, 8100f, v, 0f, 0f));
    }

    [Test]
    public void Downshifts_WhenCoastingBelowDownRpm()
    {
        // 6th gear at 60 km/h is about 2000 rpm. No brake, no throttle.
        float v = 60f / 3.6f;
        Assert.AreEqual(-1, Change(6, 2000f, v, 0f, 0f));
    }

    [Test]
    public void Downshifts_UnderBraking_WhenLowerGearFits()
    {
        // 4th at 5000 rpm; 3rd would be 5000 * 1.9/1.5 = 6333 rpm (<= 6500).
        float v = SpeedForRpm(5000f, 4);
        Assert.AreEqual(-1, Change(4, 5000f, v, 0f, 1f));
    }

    [Test]
    public void NoBrakingDownshift_WhenLowerGearWouldRevTooHigh()
    {
        // 4th at 6000 rpm; 3rd would be 7600 rpm (> 6500).
        float v = SpeedForRpm(6000f, 4);
        Assert.AreEqual(0, Change(4, 6000f, v, 0f, 1f));
    }

    [Test]
    public void Kickdown_AtFullThrottle()
    {
        // 6th at 4000 rpm; 5th would be 4800 rpm (<= 6000).
        float v = SpeedForRpm(4000f, 6);
        Assert.AreEqual(-1, Change(6, 4000f, v, 1f, 0f));
    }

    [Test]
    public void NoKickdown_AtPartThrottle()
    {
        float v = SpeedForRpm(4000f, 6);
        Assert.AreEqual(0, Change(6, 4000f, v, 0.6f, 0f));
    }

    [Test]
    public void NeverDownshifts_IntoOverRev()
    {
        // 2nd at 6000 rpm; 1st would be 8160 rpm (>= upRpm).
        float v = SpeedForRpm(6000f, 2);
        Assert.AreEqual(0, Change(2, 6000f, v, 1f, 1f));
    }

    [Test]
    public void WorksWithAnyGearCount()
    {
        var seven = new[] { 3.4f, 2.5f, 1.9f, 1.5f, 1.2f, 1.0f, 0.85f };
        float v = 8100f / (1.0f * FinalDrive) / 60f * 2f * Mathf.PI * Radius;
        Assert.AreEqual(1, VehicleMath.GearChange(6, seven, FinalDrive, Radius, 8100f, v, 1f, 0f, Shift));
        Assert.AreEqual(0, VehicleMath.GearChange(7, seven, FinalDrive, Radius, 8100f, v, 1f, 0f, Shift));
        Assert.AreEqual(0, VehicleMath.GearChange(1, new[] { 3f }, FinalDrive, Radius, 8100f, 30f, 1f, 0f, Shift));
        Assert.AreEqual(0, VehicleMath.GearChange(1, new float[0], FinalDrive, Radius, 8100f, 30f, 1f, 0f, Shift));
    }

    // ---------------- Engine ----------------

    [Test]
    public void RevLimiter_FadesTorqueToZeroAtRedline()
    {
        Assert.AreEqual(1f, VehicleMath.RevLimiterFactor(8000f, 9000f, 250f));
        Assert.AreEqual(0.5f, VehicleMath.RevLimiterFactor(8875f, 9000f, 250f), 1e-4f);
        Assert.AreEqual(0f, VehicleMath.RevLimiterFactor(9000f, 9000f, 250f));
        Assert.AreEqual(0f, VehicleMath.RevLimiterFactor(20000f, 9000f, 250f));
    }

    [Test]
    public void TorsoTorque_MatchesPeakAndPower()
    {
        Assert.AreEqual(470f, VehicleMath.TorsoTorqueNm(6100f), 0.01f, "470 Nm at 6100 rpm");
        Assert.AreEqual(375f, VehicleMath.PowerKw(VehicleMath.TorsoTorqueNm(8400f), 8400f), 2f, "510 PS (375 kW) at 8400 rpm");
        for (float rpm = 900f; rpm <= 9000f; rpm += 100f)
            Assert.LessOrEqual(VehicleMath.TorsoTorqueNm(rpm), 470f + 1e-3f, $"no more than peak at {rpm}");
    }

    [Test]
    public void TorsoTorqueCurve_IsNormalisedToPeak()
    {
        var curve = VehicleMath.TorsoTorqueCurve();
        Assert.AreEqual(1f, curve.Evaluate(6100f), 1e-3f);
        Assert.AreEqual(426f / 470f, curve.Evaluate(8400f), 1e-3f);
    }

    [Test]
    public void ClutchSlip_HoldsLaunchRpmUntilWheelsCatchUp()
    {
        Assert.AreEqual(4500f, VehicleMath.ClutchSlipRpm(0f, 1f, 900f, 4500f));
        Assert.AreEqual(2700f, VehicleMath.ClutchSlipRpm(0f, 0.5f, 900f, 4500f), 1e-3f);
        Assert.AreEqual(900f, VehicleMath.ClutchSlipRpm(0f, 0f, 900f, 4500f));
        Assert.AreEqual(6000f, VehicleMath.ClutchSlipRpm(6000f, 1f, 900f, 4500f));
    }

    [Test]
    public void EngineDrag_RisesWithRpm()
    {
        float low = VehicleMath.EngineDragTorque(900f, 900f, 9000f, 70f);
        float high = VehicleMath.EngineDragTorque(9000f, 900f, 9000f, 70f);
        Assert.AreEqual(17.5f, low, 1e-3f);
        Assert.AreEqual(70f, high, 1e-3f);
    }

    [Test]
    public void EngineBrake_FadesOutNearIdle()
    {
        Assert.AreEqual(0f, VehicleMath.EngineBrakeFade(900f, 900f));
        Assert.AreEqual(0f, VehicleMath.EngineBrakeFade(0f, 900f));
        Assert.AreEqual(1f, VehicleMath.EngineBrakeFade(1350f, 900f), 1e-4f);
        Assert.AreEqual(1f, VehicleMath.EngineBrakeFade(5000f, 900f));
    }

    [Test]
    public void UpshiftRpm_BlendsWithThrottle()
    {
        Assert.AreEqual(4500f, VehicleMath.UpshiftRpm(0f, 4500f, 8700f));
        Assert.AreEqual(8700f, VehicleMath.UpshiftRpm(1f, 4500f, 8700f));
        Assert.AreEqual(6600f, VehicleMath.UpshiftRpm(0.5f, 4500f, 8700f), 1e-3f);
    }

    [Test]
    public void EngineRpmFromSpeed_MatchesGearing()
    {
        // 100 km/h, 0.33 m wheel, 3.8 total ratio: wheel 803.8 rpm -> 3054 rpm.
        Assert.AreEqual(3054f, VehicleMath.EngineRpmFromSpeed(100f / 3.6f, Radius, 3.8f), 2f);
    }

    // ---------------- Traction control & differential ----------------

    [Test]
    public void Tcs_CutsTorqueWhenSpinExceedsTarget()
    {
        float f = VehicleMath.TractionControlStep(1f, 0.30f, 0.10f, 40f, 0.02f, 0.1f);
        Assert.AreEqual(0.84f, f, 1e-4f);
    }

    [Test]
    public void Tcs_RestoresTorqueWhenBelowTarget_UpToFull()
    {
        Assert.AreEqual(0.58f, VehicleMath.TractionControlStep(0.5f, 0.0f, 0.10f, 40f, 0.02f, 0.1f), 1e-4f);
        Assert.AreEqual(1f, VehicleMath.TractionControlStep(0.99f, 0.0f, 0.10f, 40f, 0.02f, 0.1f));
    }

    [Test]
    public void Tcs_RespectsFloor()
    {
        Assert.AreEqual(0.1f, VehicleMath.TractionControlStep(0.12f, 1.0f, 0.10f, 40f, 0.02f, 0.1f), 1e-4f);
    }

    [Test]
    public void ForwardSlip_MatchesWheelColliderDefinition()
    {
        Assert.AreEqual(0f, VehicleMath.ForwardSlip(20f, 20f));
        Assert.AreEqual(0.5f, VehicleMath.ForwardSlip(20f, 10f), 1e-5f, "wheelspin: (20-10)/20");
        Assert.AreEqual(-1f, VehicleMath.ForwardSlip(0f, 10f), 1e-5f, "locked wheel");
        Assert.AreEqual(0.5f, VehicleMath.ForwardSlip(0.5f, 0f), 1e-5f, "1 m/s floor near standstill");
    }

    [Test]
    public void DrivenWheelMass_AddsEngineInertiaThroughGearing()
    {
        // 25 kg, 0.34 m wheel: I = 1.445. Engine 0.15 kg·m² through 14.74:1 shared by 2 wheels: +16.29.
        float m = VehicleMath.DrivenWheelMass(25f, 0.34f, 0.15f, 14.7375f);
        float expectedI = 0.5f * 25f * 0.34f * 0.34f + 0.15f * 14.7375f * 14.7375f / 2f;
        Assert.AreEqual(2f * expectedI / (0.34f * 0.34f), m, 0.01f);
        Assert.AreEqual(25f, VehicleMath.DrivenWheelMass(25f, 0.34f, 0.15f, 0f), 1e-4f, "clutch open: wheel only");
        Assert.Greater(VehicleMath.DrivenWheelMass(25f, 0.34f, 0.15f, 14.7f), VehicleMath.DrivenWheelMass(25f, 0.34f, 0.15f, 3.3f), "low gears feel heavier");
    }

    // ---------------- Stability control ----------------

    [Test]
    public void Sideslip_SignAndMagnitude()
    {
        Assert.AreEqual(0f, VehicleMath.SideslipDegrees(new Vector3(0f, 0f, 30f)));
        Assert.AreEqual(45f, VehicleMath.SideslipDegrees(new Vector3(10f, 0f, 10f)), 1e-3f, "moving toward its right");
        Assert.AreEqual(-10f, VehicleMath.SideslipDegrees(new Vector3(-30f * Mathf.Tan(10f * Mathf.Deg2Rad), 0f, 30f)), 1e-3f);
        Assert.AreEqual(0f, VehicleMath.SideslipDegrees(new Vector3(2f, 0f, 1f)), "ignored below 3 m/s forward");
    }

    [Test]
    public void Stability_InterventionRampsBetweenThresholds()
    {
        Assert.AreEqual(0f, VehicleMath.StabilityIntervention(4f, 5f, 12f));
        Assert.AreEqual(0.5f, VehicleMath.StabilityIntervention(-8.5f, 5f, 12f), 1e-4f);
        Assert.AreEqual(1f, VehicleMath.StabilityIntervention(20f, 5f, 12f));
    }

    [Test]
    public void Stability_BrakesOutsideFrontWheel()
    {
        // Sliding toward the right (positive sideslip) = rear stepping out in a left turn: brake the right front.
        Assert.AreEqual(1, VehicleMath.StabilityBrakeSide(8f));
        Assert.AreEqual(-1, VehicleMath.StabilityBrakeSide(-8f));
    }

    [Test]
    public void WheelSensorSpeed_AveragesFrontWheels()
    {
        // 600 and 400 rpm on a 0.33 m wheel: mean 500 rpm = 17.28 m/s.
        Assert.AreEqual(17.279f, VehicleMath.WheelSensorSpeed(600f, -400f, 0.33f), 1e-2f);
    }

    [Test]
    public void Lsd_SplitAlwaysSumsToOne()
    {
        foreach (var (l, r) in new[] { (100f, 100f), (500f, 100f), (100f, 500f), (103f, 100f) })
        {
            VehicleMath.LsdSplit(l, r, out float bl, out float br);
            Assert.AreEqual(1f, bl + br, 1e-5f, $"rpm {l}/{r}");
        }
    }

    [Test]
    public void Lsd_SendsTorqueToSlowerWheel()
    {
        VehicleMath.LsdSplit(500f, 100f, out float bl, out float br);
        Assert.AreEqual(0.28f, bl, 1e-4f);
        Assert.AreEqual(0.72f, br, 1e-4f);
    }

    [Test]
    public void Lsd_EvenSplit_WhenWheelsMatch()
    {
        VehicleMath.LsdSplit(300f, 302f, out float bl, out float br);
        Assert.AreEqual(0.5f, bl);
        Assert.AreEqual(0.5f, br);
    }

    // ---------------- Brakes ----------------

    [Test]
    public void Handbrake_AppliesWhenCoasting()
    {
        var c = VehicleMath.Brakes(0f, true, 20f, 2600f, 1800f, 2000f);
        Assert.AreEqual(2000f, c.rearFixed);
        Assert.AreEqual(0f, c.front);
    }

    [Test]
    public void Handbrake_AppliesTogetherWithFootBrake()
    {
        var c = VehicleMath.Brakes(1f, true, 20f, 2600f, 1800f, 2000f);
        Assert.AreEqual(2600f, c.front);
        Assert.AreEqual(1800f, c.rear);
        Assert.AreEqual(2000f, c.rearFixed);
        Assert.AreEqual(2000f, VehicleMath.WheelBrakeTorque(c.rear, 0.3f, c.rearFixed));
    }

    [Test]
    public void NoBrakeTorque_WhenOffBothPedals()
    {
        var c = VehicleMath.Brakes(0f, false, 20f, 2600f, 1800f, 2000f);
        Assert.AreEqual(0f, c.front);
        Assert.AreEqual(0f, c.rear);
        Assert.AreEqual(0f, c.rearFixed);
    }

    [Test]
    public void BrakesReleased_InReverseRange()
    {
        // Brake pedal held while nearly stopped means "reverse": no brake torque.
        var c = VehicleMath.Brakes(1f, false, 0.3f, 2600f, 1800f, 2000f);
        Assert.AreEqual(0f, c.front);
        Assert.AreEqual(0f, c.rear);
        Assert.AreEqual(0f, c.rearFixed);
    }

    // ---------------- Tyres ----------------

    [Test]
    public void CombinedSlip_FullGripWithNoSlipInOtherDirection()
    {
        Assert.AreEqual(1f, VehicleMath.CombinedSlipScale(0f, 0.1f));
    }

    [Test]
    public void CombinedSlip_SharesGripUpToPeak()
    {
        Assert.AreEqual(Mathf.Sqrt(1f - 0.125f), VehicleMath.CombinedSlipScale(0.05f, 0.1f), 1e-4f);
        Assert.AreEqual(Mathf.Sqrt(0.5f), VehicleMath.CombinedSlipScale(-0.1f, 0.1f), 1e-4f, "sign doesn't matter");
    }

    [Test]
    public void CombinedSlip_LockedOrSpinningWheelLosesMostGrip()
    {
        Assert.AreEqual(0.35f, VehicleMath.CombinedSlipScale(1.0f, 0.1f, 0.35f), 1e-4f);
        float prev = 1f;
        for (float slip = 0f; slip <= 1f; slip += 0.02f)
        {
            float v = VehicleMath.CombinedSlipScale(slip, 0.1f, 0.35f);
            Assert.LessOrEqual(v, prev + 1e-5f, $"never increases with slip ({slip})");
            prev = v;
        }
    }

    [Test]
    public void RollingResistance_ScalesWithLoad_AndFadesAtRest()
    {
        Assert.AreEqual(0.012f * 3500f, VehicleMath.RollingResistance(0.012f, 3500f, 20f), 1e-3f);
        Assert.AreEqual(0f, VehicleMath.RollingResistance(0.012f, 3500f, 0f));
        Assert.AreEqual(0f, VehicleMath.RollingResistance(0.012f, -10f, 20f));
    }

    [Test]
    public void Abs_IgnoresWheelspin()
    {
        Assert.AreEqual(1f, VehicleMath.AbsFactor(0.8f));
    }

    [Test]
    public void Abs_ReleasesLockingWheel()
    {
        Assert.AreEqual(1f, VehicleMath.AbsFactor(-0.10f));
        Assert.AreEqual(0.5f, VehicleMath.AbsFactor(-0.36f), 1e-4f);
        Assert.AreEqual(0f, VehicleMath.AbsFactor(-1.0f));
    }

    [Test]
    public void Abs_IsPerWheel_NotShared()
    {
        // One wheel locked, one gripping: only the locked wheel loses pressure.
        float locked = VehicleMath.WheelBrakeTorque(2600f, VehicleMath.AbsFactor(-0.5f), 0f);
        float gripping = VehicleMath.WheelBrakeTorque(2600f, VehicleMath.AbsFactor(-0.05f), 0f);
        Assert.AreEqual(2600f, gripping);
        Assert.Less(locked, 2600f);
    }

    // ---------------- Steering ----------------

    [Test]
    public void CounterSteer_ZeroInNormalCornering()
    {
        // Front slips more than rear (understeer/neutral): no assist.
        Assert.AreEqual(0f, VehicleMath.CounterSteerAngle(-0.40f, -0.06f, 1f, 0.35f, 0.05f, 8f));
    }

    [Test]
    public void CounterSteer_SteersIntoTheSlide()
    {
        // Rear stepping out in a right-hand turn (negative slip): steer left.
        float a = VehicleMath.CounterSteerAngle(-0.05f, -0.40f, 1f, 0.35f, 0.05f, 8f);
        Assert.Less(a, 0f);
        float b = VehicleMath.CounterSteerAngle(0.05f, 0.40f, -1f, 0.35f, 0.05f, 8f);
        Assert.Greater(b, 0f);
    }

    [Test]
    public void CounterSteer_FadesWithoutSteerInput_AndIsClamped()
    {
        Assert.AreEqual(0f, VehicleMath.CounterSteerAngle(0f, -0.8f, 0f, 0.35f, 0.05f, 8f));
        Assert.AreEqual(-8f, VehicleMath.CounterSteerAngle(0f, -5f, 1f, 1f, 0.05f, 8f));
        Assert.AreEqual(0f, VehicleMath.CounterSteerAngle(0f, -0.8f, 1f, 0f, 0.05f, 8f));
    }

    [Test]
    public void Ackermann_InnerWheelSteersMore()
    {
        Vector2 right = VehicleMath.Ackermann(20f, 2.45f, 1.62f, 38f);
        Assert.Greater(right.y, right.x, "right turn: right wheel is inner");
        Vector2 left = VehicleMath.Ackermann(-20f, 2.45f, 1.62f, 38f);
        Assert.Less(left.x, left.y, "left turn: left wheel is inner (more negative)");
        Assert.AreEqual(right.x, -left.y, 1e-4f);
        Assert.AreEqual(Vector2.zero, VehicleMath.Ackermann(0f, 2.45f, 1.62f, 38f));
    }

    // ---------------- Aero & input ----------------

    [Test]
    public void Drag_OpposesVelocity_IncludingSideways()
    {
        Vector3 v = new Vector3(30f, 0f, 40f); // 50 m/s, mostly sideways-ish
        Vector3 f = VehicleMath.AeroDrag(v, 0.84f);
        Assert.AreEqual(-1f, Vector3.Dot(f.normalized, v.normalized), 1e-4f);
        Assert.AreEqual(0.5f * 1.225f * 0.84f * 2500f, f.magnitude, 0.1f);
    }

    [Test]
    public void CombinedPedals_NeverExceedFull()
    {
        Assert.AreEqual(1f, VehicleMath.CombinePedal(1f, 1f));
        Assert.AreEqual(0.7f, VehicleMath.CombinePedal(0.2f, 0.5f), 1e-5f);
        Assert.AreEqual(0f, VehicleMath.CombinePedal(0f, 0f));
    }
}
