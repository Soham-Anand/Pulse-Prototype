using System.Collections;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Diagnostic only: logs a time series of the car's state. Run with
// -testFilter DrivingTrace to inspect behaviour; it asserts nothing.
public class DrivingTrace
{
    [UnitySetUp] public IEnumerator SetUp() { yield return DrivingHarness.Setup(); }
    [TearDown] public void TearDown() { DrivingHarness.Teardown(); }

    static string Row(float t)
    {
        var c = DrivingHarness.Car;
        var sb = new StringBuilder();
        var b = DrivingHarness.Body;
        sb.Append($"t={t,5:F2} v={DrivingHarness.Kmh,6:F1} y={b.position.y,7:F2} vy={b.linearVelocity.y,6:F2} up={c.transform.up.y,5:F2} g={c.CurrentGear} rpm={c.Rpm,5:F0}");
        foreach (var w in new[] { c.frontLeft, c.rearLeft })
        {
            w.GetGroundHit(out WheelHit h);
            sb.Append($" | {w.name[^2..]} fs={h.forwardSlip,6:F2} ss={h.sidewaysSlip,6:F2} mt={w.motorTorque,6:F0} bt={w.brakeTorque,5:F0} N={h.force,5:F0}");
        }
        return sb.ToString();
    }

    static string Wheels()
    {
        var c = DrivingHarness.Car;
        var sb = new StringBuilder($"v={DrivingHarness.Kmh,6:F1} fwd={DrivingHarness.ForwardKmh,6:F1} g={c.CurrentGear} rpm={c.Rpm,5:F0} yaw={DrivingHarness.Body.angularVelocity.y,5:F2} steer={c.frontLeft.steerAngle,5:F1}");
        foreach (var w in new[] { c.frontLeft, c.frontRight, c.rearLeft, c.rearRight })
        {
            w.GetGroundHit(out WheelHit h);
            sb.Append($" | {w.name[^2..]} fs={h.forwardSlip,5:F2} ss={h.sidewaysSlip,5:F2} bt={w.brakeTorque,5:F0} rpm={w.rpm,6:F0}");
        }
        return sb.ToString();
    }

    [UnityTest, Explicit("Diagnostic")]
    public IEnumerator TraceLaunchAndKickdown()
    {
        var c = DrivingHarness.Car;
        var sb = new StringBuilder("[Trace3]\n--- launch\n");
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        for (int i = 0; i < 150; i++)
        {
            yield return null;
            if (i % 3 == 0)
            {
                c.rearLeft.GetGroundHit(out WheelHit h);
                sb.AppendLine($"t={i * 0.02f,4:F2} v={DrivingHarness.Kmh,6:F1} g={c.CurrentGear} sh={(c.IsShifting ? 1 : 0)} rpm={c.Rpm,5:F0} wrpm={c.rearLeft.rpm,6:F0} fs={h.forwardSlip,5:F2} mt={c.rearLeft.motorTorque,6:F0} N={h.force,5:F0}");
            }
        }
        sb.AppendLine("--- kickdown");
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= 230f, 30f);
        DrivingHarness.Inputs(0f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh < 140f, 60f);
        for (int i = 0; i < 60; i++)
        {
            DrivingHarness.Inputs(i < 25 ? 0.5f : 1f, 0f, 0f, false);
            yield return null;
            sb.AppendLine($"i={i} v={DrivingHarness.Kmh,6:F1} g={c.CurrentGear} sh={(c.IsShifting ? 1 : 0)} rpm={c.Rpm,5:F0} wrpm={c.rearLeft.rpm,6:F0} fwd={DrivingHarness.ForwardKmh,6:F1}");
        }
        Debug.Log(sb.ToString());
    }

    [UnityTest, Explicit("Diagnostic")]
    public IEnumerator TraceBrakeAndCorner()
    {
        var sb = new StringBuilder("[Trace2]\n");
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= 100f, 20f);
        sb.AppendLine("--- brake from 100");
        DrivingHarness.Inputs(0f, 1f, 0f, false);
        for (int i = 0; i < 300; i++)
        {
            if (i < 40 || i % 10 == 0) sb.AppendLine(Wheels());
            yield return null;
        }
        sb.AppendLine("--- right turn at 80");
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= 80f, 20f);
        for (int i = 0; i < 200; i++)
        {
            DrivingHarness.Inputs(Mathf.Clamp01((80f - DrivingHarness.Kmh) * 0.15f), 0f, 1f, false);
            if (i % 10 == 0) sb.AppendLine(Wheels());
            yield return null;
        }
        Debug.Log(sb.ToString());
    }

    [UnityTest, Explicit("Diagnostic")]
    public IEnumerator TraceLaunchAndBrake()
    {
        var sb = new StringBuilder("[Trace]\n");
        sb.AppendLine("--- scene start " + Row(0f));
        yield return DrivingHarness.Respawn(settleSeconds: 0f);
        float t0 = Time.time;
        sb.AppendLine("--- settle");
        for (int i = 0; i < 75; i++)
        {
            yield return null;
            if (i % 5 == 0) sb.AppendLine(Row(Time.time - t0));
        }
        t0 = Time.time;
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        for (int i = 0; i < 1500; i++)
        {
            yield return null;
            if (i % 25 == 0) sb.AppendLine(Row(Time.time - t0));
        }
        sb.AppendLine("--- brake");
        DrivingHarness.Inputs(0f, 1f, 0f, false);
        for (int i = 0; i < 400; i++)
        {
            yield return null;
            if (i % 10 == 0) sb.AppendLine(Row(Time.time - t0));
        }
        Debug.Log(sb.ToString());
    }
}
