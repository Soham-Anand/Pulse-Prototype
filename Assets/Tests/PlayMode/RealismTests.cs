using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Compares the car with Torche Torso (DCT) performance targets, on a flat test pad.
//   0-100 km/h 3.4 s, top speed 318 km/h, 1435 kg:            Torche Torso target spec
//   0-200 km/h 10.2 s target spec
//   300-ft skidpad 1.11-1.19 g target spec
//   100-0 km/h braking: target spec based on high-downforce track car braking
//   range for the Torche Torso.
public class RealismTests
{
    [UnitySetUp] public IEnumerator SetUp() { yield return DrivingHarness.Setup(); }
    [TearDown] public void TearDown() { DrivingHarness.Teardown(); }

    [UnityTest]
    public IEnumerator PerformanceMatchesTorcheTorso()
    {
        var body = DrivingHarness.Body;
        if (Mathf.Abs(body.mass - 1435f) > 1f)
            Assert.Inconclusive($"Car mass is {body.mass} kg. Run Pulse > Apply Car Setup and save the scene first.");

        var m = new DrivingMetrics();
        yield return DrivingMeasurements.Measure(m, 100f);

        Debug.Log("[Realism] " + m);
        Debug.Log($"[Realism] targets: 0-100 3.4 s | 0-200 10.2 s | top 318 km/h | brake 100-0 28-36 m | grip at 80 km/h 1.11-1.19 g");

        Checks.All(
            () => InRange("0-100 km/h (s)", m.zeroTo100, 3.0f, 3.9f),
            () => InRange("0-200 km/h (s)", m.zeroTo200, 9.3f, 11.8f),
            () => InRange("top speed (km/h)", m.topSpeed, 300f, 330f),
            () => InRange("braking 100-0 (m)", m.brake100To0, 28f, 36f),
            () => InRange("cornering grip at 80 km/h (g)", m.skidpadLatG, 1.00f, 1.30f),
            () => InRange("cornering grip at 160 km/h (g)", m.highSpeedLatG, 1.05f, 1.55f),
            () => Assert.GreaterOrEqual(m.highSpeedLatG, m.skidpadLatG * 0.97f, "downforce should keep high-speed grip at least level with low-speed grip"));
    }

    static void InRange(string name, float value, float min, float max)
    {
        Assert.That(value, Is.InRange(min, max), $"{name}: {value:F2}, expected {min}–{max}");
    }
}
