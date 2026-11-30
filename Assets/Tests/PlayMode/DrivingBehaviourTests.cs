using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Whole-car checks for each driving fix, driven through overrideInputs on a flat pad.
public class DrivingBehaviourTests
{
    static CarController Car => DrivingHarness.Car;

    [UnitySetUp] public IEnumerator SetUp() { yield return DrivingHarness.Setup(); }
    [TearDown] public void TearDown() { DrivingHarness.Teardown(); }

    IEnumerator AccelerateTo(float kmh, float timeout = 20f)
    {
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= kmh, timeout);
        Assert.GreaterOrEqual(DrivingHarness.Kmh, kmh, $"car never reached {kmh} km/h");
    }

    static float RearSlip(WheelCollider w) => w.GetGroundHit(out WheelHit h) ? h.forwardSlip : 0f;

    [UnityTest]
    public IEnumerator ForwardSlipSign_PositiveUnderWheelspin_NegativeWhenLocked()
    {
        yield return DrivingHarness.Respawn();
        Car.enableTCS = false;
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        float maxSpin = 0f;
        for (int i = 0; i < 25; i++) { yield return null; maxSpin = Mathf.Max(maxSpin, RearSlip(Car.rearLeft)); }
        Assert.Greater(maxSpin, 0.15f, "launch wheelspin should read as positive forwardSlip");

        yield return AccelerateTo(80f);
        Car.enableABS = false;
        DrivingHarness.Inputs(0f, 1f, 0f, false); // full brake without ABS locks the (undriven) fronts
        float minSlip = 0f;
        for (int i = 0; i < 25; i++) { yield return null; minSlip = Mathf.Min(minSlip, RearSlip(Car.frontLeft)); }
        Assert.Less(minSlip, -0.3f, "locked wheel should read as negative forwardSlip");
    }

    [UnityTest]
    public IEnumerator Handbrake_AppliesFullTorque_WhenCoasting()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(60f);
        DrivingHarness.Inputs(0f, 0f, 0f, true);
        yield return null;
        yield return null;
        Assert.AreEqual(Car.handbrakeTorque, Car.rearLeft.brakeTorque, 1f);
        Assert.AreEqual(Car.handbrakeTorque, Car.rearRight.brakeTorque, 1f);
        Assert.AreEqual(0f, Car.frontLeft.brakeTorque, 1f);
    }

    [UnityTest]
    public IEnumerator Handbrake_StaysOn_WithFootBrake()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(60f);
        DrivingHarness.Inputs(0f, 1f, 0f, true);
        yield return null;
        yield return null;
        Assert.GreaterOrEqual(Car.rearLeft.brakeTorque, Car.handbrakeTorque - 1f);
    }

    [UnityTest]
    public IEnumerator Reverse_StartsWithoutReleasingBrake_AfterStopping()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(60f);
        DrivingHarness.Inputs(0f, 1f, 0f, false);  // brake to a stop and keep holding
        yield return DrivingHarness.Seconds(8f);
        Assert.IsTrue(Car.IsReversing, "car should be in reverse");
        Assert.Less(DrivingHarness.ForwardKmh, -10f, "car should be reversing by now");
        Assert.AreEqual(0f, Car.rearLeft.brakeTorque, 1f, "rear brakes must be released in reverse");
        Assert.GreaterOrEqual(DrivingHarness.ForwardKmh, -Car.reverseTopKmh - 3f, "reverse speed limit");
    }

    [UnityTest]
    public IEnumerator Handbrake_RotatesTheCar_BecauseLockedTyresLoseSideGrip()
    {
        // Same gentle steer with and without the handbrake: locked rears should let the tail swing.
        float yawPlain = 0f, yawHandbrake = 0f;
        foreach (bool hb in new[] { false, true })
        {
            yield return DrivingHarness.Respawn();
            yield return AccelerateTo(80f);
            DrivingHarness.Inputs(0f, 0f, 0.3f, hb);
            float yaw = 0f;
            for (int i = 0; i < 40; i++) { yield return null; yaw = Mathf.Max(yaw, Mathf.Abs(DrivingHarness.Body.angularVelocity.y)); }
            if (hb) yawHandbrake = yaw; else yawPlain = yaw;
        }
        Assert.Greater(yawHandbrake, yawPlain * 1.2f, $"yaw rate {yawHandbrake:F2} rad/s with handbrake vs {yawPlain:F2} without");
    }

    [UnityTest]
    public IEnumerator EngineBraking_SlowsCarWhenOffThrottle()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(100f);
        DrivingHarness.Inputs(0f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(0.3f);
        Assert.Less(Car.rearLeft.motorTorque, 0f, "closed throttle should drag the driven wheels");
        float v0 = DrivingHarness.Body.linearVelocity.magnitude;
        yield return DrivingHarness.Seconds(2f);
        float decel = (v0 - DrivingHarness.Body.linearVelocity.magnitude) / 2f;
        Assert.That(decel, Is.InRange(0.5f, 4f), $"coasting deceleration {decel:F2} m/s² at about 100 km/h");
    }

    [UnityTest]
    public IEnumerator Grass_HasLessGripThanAsphalt()
    {
        float asphaltG = 0f, grassG = 0f;
        foreach (bool grass in new[] { false, true })
        {
            // Set the surface before respawning: the car caches each collider's surface.
            var pad = GameObject.Find("TestPad");
            var surface = pad.GetComponent<TrackSurface>();
            if (grass && surface == null) surface = pad.AddComponent<TrackSurface>();
            if (surface != null) { surface.grip = grass ? 0.55f : 1f; surface.rollingResistance = grass ? 0.08f : 0.012f; }
            yield return DrivingHarness.Respawn();
            yield return AccelerateTo(60f);
            float sum = 0f;
            int n = 0;
            for (int i = 0; i < 250; i++)
            {
                DrivingHarness.Inputs(Mathf.Clamp01((60f - DrivingHarness.Kmh) * 0.15f), 0f, 1f, false);
                yield return null;
                if (i >= 150) { sum += DrivingMeasurements.CentripetalG(); n++; }
            }
            if (grass) grassG = sum / n; else asphaltG = sum / n;
        }
        Assert.Less(grassG, asphaltG * 0.75f, $"grass {grassG:F2} g vs asphalt {asphaltG:F2} g");
    }

    [UnityTest]
    public IEnumerator Gearbox_DownshiftsWhileCoasting()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(230f, 30f);
        int highGear = Car.CurrentGear;
        Assert.GreaterOrEqual(highGear, 5);
        DrivingHarness.Inputs(0f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh < 60f, 90f);
        Assert.Less(DrivingHarness.Kmh, 60f, "car should coast down to 60 km/h");
        Assert.LessOrEqual(Car.CurrentGear, 4, $"still in gear {Car.CurrentGear} at {DrivingHarness.Kmh:F0} km/h");
    }

    [UnityTest]
    public IEnumerator Gearbox_KicksDown_AtFullThrottle()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(140f, 30f);
        // Cruise at light throttle so the gearbox short-shifts, then floor it.
        DrivingHarness.Inputs(0.3f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(3f);
        int before = Car.CurrentGear;
        int lowest = before;
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        for (int i = 0; i < 10; i++) { yield return null; lowest = Mathf.Min(lowest, Car.CurrentGear); }
        Assert.Less(lowest, before, $"kickdown should drop at least one gear from {before} at {DrivingHarness.Kmh:F0} km/h");
    }

    [UnityTest]
    public IEnumerator Gearbox_WorksWithFiveGearBox()
    {
        yield return DrivingHarness.Respawn();
        Car.gearRatios = new[] { 3.2f, 2.1f, 1.5f, 1.15f, 0.9f };
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        int highest = 0;
        for (int i = 0; i < 2000; i++) { yield return null; highest = Mathf.Max(highest, Car.CurrentGear); }
        Assert.AreEqual(5, highest);
    }

    [UnityTest]
    public IEnumerator RevLimiter_CapsTopSpeedNearRedlineInTopGear()
    {
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(60f);
        float r = Car.rearLeft.radius;
        float top = Car.redlineRpm / (Car.gearRatios[^1] * Car.finalDrive) / 60f * 2f * Mathf.PI * r * 3.6f;
        Assert.LessOrEqual(DrivingHarness.Kmh, top * 1.03f, $"redline-limited top speed is {top:F0} km/h");
    }

    [UnityTest]
    public IEnumerator TractionControl_LimitsLaunchWheelspin()
    {
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(0.5f); // let TCS react
        float sum = 0f;
        int n = 0;
        for (int i = 0; i < 50; i++)
        {
            yield return null;
            sum += Mathf.Max(RearSlip(Car.rearLeft), RearSlip(Car.rearRight));
            n++;
        }
        Assert.Less(sum / n, 0.45f, "average rear wheelspin with TCS on");
    }

    [UnityTest]
    public IEnumerator Abs_KeepsFrontWheelsTurning_UnderFullBrake()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(120f);
        DrivingHarness.Inputs(0f, 1f, 0f, false);
        int locked = 0, n = 0;
        for (int i = 0; i < 75; i++)
        {
            yield return null;
            if (DrivingHarness.Kmh < 20f) break;
            if (Mathf.Abs(Car.frontLeft.rpm) < 1f) locked++;
            n++;
        }
        Assert.Less(locked, n / 4, $"front-left was locked {locked}/{n} steps");
    }

    [UnityTest]
    public IEnumerator Steering_NoAssistWhenStraight()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(100f);
        DrivingHarness.Inputs(0.5f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(1f);
        Assert.AreEqual(0f, Car.frontLeft.steerAngle, 0.5f);
        Assert.AreEqual(0f, Car.frontRight.steerAngle, 0.5f);
    }

    [UnityTest]
    public IEnumerator Respawn_ClearsDrivetrainState()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(120f);
        DrivingHarness.Inputs(0f, 1f, 1f, true);
        yield return null;
        Car.Respawn();
        Assert.AreEqual(1, Car.CurrentGear);
        Assert.AreEqual(Car.idleRpm, Car.Rpm);
        foreach (var w in new[] { Car.frontLeft, Car.frontRight, Car.rearLeft, Car.rearRight })
        {
            Assert.AreEqual(0f, w.motorTorque, w.name);
            Assert.AreEqual(0f, w.brakeTorque, w.name);
            Assert.AreEqual(0f, w.steerAngle, w.name);
            Assert.AreEqual(0f, w.rotationSpeed, 1e-3f, w.name);
        }
    }

    [UnityTest]
    public IEnumerator FlipRecovery_WaitsBeforeResetting()
    {
        yield return DrivingHarness.Respawn();
        var body = DrivingHarness.Body;
        body.isKinematic = true;
        Quaternion onSide = Quaternion.Euler(0f, 0f, 90f);
        Vector3 pos = body.position + Vector3.up * 1.2f;
        body.position = pos;
        body.rotation = onSide;
        Car.transform.SetPositionAndRotation(pos, onSide);
        yield return null;
        body.isKinematic = false;

        yield return DrivingHarness.Seconds(Car.flipRecoverDelay * 0.5f);
        Assert.Less(Car.transform.up.y, 0.5f, "flipped back too early");
        yield return DrivingHarness.Seconds(Car.flipRecoverDelay + 1.5f);
        Assert.Greater(Car.transform.up.y, 0.9f, "car should be upright after the delay");
    }
}
