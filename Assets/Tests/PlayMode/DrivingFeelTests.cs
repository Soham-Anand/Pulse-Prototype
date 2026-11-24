using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Compares the car's straight-line, braking and cornering numbers with the
// baseline recorded from the pre-fix car (DrivingBaseline.json), so physics
// fixes keep the existing driving character.
public class DrivingFeelTests
{
    static string BaselinePath =>
        Path.Combine(Application.dataPath, "Tests/PlayMode/DrivingBaseline.json");

    [UnitySetUp] public IEnumerator SetUp() { yield return DrivingHarness.Setup(); }
    [TearDown] public void TearDown() { DrivingHarness.Teardown(); }

    // Run explicitly to (re)record the baseline:  -testFilter DrivingFeelTests.RecordBaseline
    [UnityTest, Explicit("Overwrites DrivingBaseline.json")]
    public IEnumerator RecordBaseline()
    {
        var m = new DrivingMetrics();
        yield return DrivingMeasurements.Measure(m);
        File.WriteAllText(BaselinePath, JsonUtility.ToJson(m, true));
        Debug.Log("[Baseline] " + m);
    }

    [UnityTest]
    public IEnumerator FeelMatchesBaseline()
    {
        Assume.That(File.Exists(BaselinePath), "No baseline recorded");
        var baseline = JsonUtility.FromJson<DrivingMetrics>(File.ReadAllText(BaselinePath));

        var m = new DrivingMetrics();
        yield return DrivingMeasurements.Measure(m);
        Debug.Log("[Baseline] " + baseline + "\n[Current]  " + m);

        // Top speed and 0-250 are reported but not compared: the pre-fix car had no
        // rev limiter and reached ~1100 km/h, which was a bug, not feel.
        Within("0-100", baseline.zeroTo100, m.zeroTo100, 0.10f);
        Within("0-200", baseline.zeroTo200, m.zeroTo200, 0.10f);
        Within("brake 100-0", baseline.brake100To0, m.brake100To0, 0.10f);
        Within("coast 150-100", baseline.coast150To100, m.coast150To100, 0.15f);
        Within("skidpad g", baseline.skidpadLatG, m.skidpadLatG, 0.10f);
        Within("160 km/h lock g", baseline.highSpeedLatG, m.highSpeedLatG, 0.15f);
    }

    static void Within(string name, float expected, float actual, float tolerance)
    {
        float diff = Mathf.Abs(actual - expected) / Mathf.Max(Mathf.Abs(expected), 1e-3f);
        Assert.LessOrEqual(diff, tolerance,
            $"{name}: expected {expected:F2} ±{tolerance:P0}, got {actual:F2} ({diff:P1} off)");
    }
}
