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
        Assert.Greater(maxSpin, 0.3f, "launch wheelspin should read as positive forwardSlip");

        yield return AccelerateTo(80f);
        Car.enableABS = false;
        DrivingHarness.Inputs(0f, 0f, 0f, true); // handbrake locks the rears
        float minSlip = 0f;
        for (int i = 0; i < 25; i++) { yield return null; minSlip = Mathf.Min(minSlip, RearSlip(Car.rearLeft)); }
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
    public IEnumerator Reverse_HandbrakeResetsRearGrip()
    {
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(0f, 1f, 0f, true);
        yield return DrivingHarness.Seconds(0.5f);
        DrivingHarness.Inputs(0f, 1f, 0f, false);
        yield return DrivingHarness.Seconds(0.2f);
        Assert.AreEqual(Car.tireSideways.extremumValue, Car.rearLeft.sidewaysFriction.extremumValue, 1e-4f);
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
        Assert.LessOrEqual(Car.CurrentGear, 3, $"still in gear {Car.CurrentGear} at {DrivingHarness.Kmh:F0} km/h");
    }

    [UnityTest]
    public IEnumerator Gearbox_KicksDown_AtFullThrottle()
    {
        yield return DrivingHarness.Respawn();
        yield return AccelerateTo(230f, 30f);
        // Coast in top gear to 140 km/h (about 4300 rpm in 6th), then floor it.
        // Part-throttle behaviour is covered by the NoKickdown_AtPartThrottle edit-mode test.
        DrivingHarness.Inputs(0f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh < 140f, 60f);
        int before = Car.CurrentGear;
        Assert.AreEqual(Car.gearRatios.Length, before, "should still be in top gear at 140 km/h");
        int lowest = before;
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        for (int i = 0; i < 10; i++) { yield return null; lowest = Mathf.Min(lowest, Car.CurrentGear); }
        Assert.Less(lowest, before, "kickdown should drop at least one gear");
    }

    [UnityTest]
    public IEnumerator Gearbox_SupportsSevenGears()
    {
        yield return DrivingHarness.Respawn();
        Car.gearRatios = new[] { 3.4f, 2.5f, 1.9f, 1.5f, 1.2f, 1.0f, 0.85f };
        yield return AccelerateTo(250f, 40f);
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(10f);
        Assert.AreEqual(7, Car.CurrentGear);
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
