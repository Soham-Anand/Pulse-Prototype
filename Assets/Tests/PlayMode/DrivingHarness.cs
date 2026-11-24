using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Shared helpers for driving play-mode tests. Loads SampleScene, builds a flat
// 20 km test pad above the track, and drives the car through overrideInputs.
// Time.captureDeltaTime makes every frame exactly one physics step, so runs are
// deterministic and as fast as the machine allows.
public static class DrivingHarness
{
    public const float PadY = 1000f;

    public static CarController Car { get; private set; }
    public static Rigidbody Body { get; private set; }

    static Transform testSpawn;

    public static IEnumerator Setup()
    {
        Time.captureDeltaTime = Time.fixedDeltaTime;
        Application.targetFrameRate = -1;

        var op = SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        while (!op.isDone) yield return null;
        yield return null; // let Start() run (RaceManager respawns the car)

        Car = UnityEngine.Object.FindAnyObjectByType<CarController>();
        Body = Car.GetComponent<Rigidbody>();
        Car.overrideInputs = true;
        Inputs(0f, 0f, 0f, false); // the scene serialises inputAccel = 1

        var pad = new GameObject("TestPad");
        var box = pad.AddComponent<BoxCollider>();
        box.size = new Vector3(20000f, 1f, 20000f);
        pad.transform.position = new Vector3(0f, PadY - 0.5f, 0f);

        testSpawn = new GameObject("TestSpawn").transform;
        Car.overrideInputs = true;
    }

    public static void Teardown()
    {
        Time.captureDeltaTime = 0f;
    }

    public static IEnumerator Respawn(float z = -9000f, float settleSeconds = 1.5f)
    {
        testSpawn.SetPositionAndRotation(new Vector3(0f, PadY + 0.35f, z), Quaternion.identity);
        Car.spawnPoint = testSpawn;
        Inputs(0f, 0f, 0f, false);
        // Teleport while kinematic so PhysX doesn't resolve stale contacts from
        // the old position against the new one.
        Body.isKinematic = true;
        Car.Respawn();
        yield return null;
        Body.isKinematic = false;
        Body.linearVelocity = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
        yield return Seconds(settleSeconds);
    }

    public static void Inputs(float accel, float brake, float steer, bool handbrake)
    {
        Car.inputAccel = accel;
        Car.inputBrake = brake;
        Car.inputSteer = steer;
        Car.inputHandbrake = handbrake;
    }

    public static float Kmh => Body.linearVelocity.magnitude * 3.6f;
    public static float ForwardKmh => Vector3.Dot(Body.linearVelocity, Car.transform.forward) * 3.6f;

    public static IEnumerator Seconds(float s)
    {
        int frames = Mathf.RoundToInt(s / Time.fixedDeltaTime);
        for (int i = 0; i < frames; i++) yield return null;
    }

    public static IEnumerator Until(Func<bool> condition, float timeoutSeconds)
    {
        int frames = Mathf.RoundToInt(timeoutSeconds / Time.fixedDeltaTime);
        for (int i = 0; i < frames && !condition(); i++) yield return null;
    }

    public static float SimTime => Time.time;
}

[Serializable]
public class DrivingMetrics
{
    public float zeroTo100;       // s
    public float zeroTo200;       // s
    public float zeroTo250;       // s
    public float topSpeed;        // km/h after 60 s full throttle
    public float brake100To0;     // m, normalised to exactly 100 km/h, braking after a short coast
    public float coast150To100;   // s, off throttle
    public float skidpadLatG;     // average lateral g at full lock, 80 km/h target
    public float skidpadKmh;      // average speed held during the skidpad run
    public float highSpeedLatG;   // average lateral g at full lock, 160 km/h target

    public override string ToString() =>
        $"0-100 {zeroTo100:F2}s | 0-200 {zeroTo200:F2}s | 0-250 {zeroTo250:F2}s | top {topSpeed:F1} km/h | " +
        $"brake 100-0 {brake100To0:F1} m | coast 150-100 {coast150To100:F2}s | skidpad {skidpadLatG:F2} g @ {skidpadKmh:F0} km/h | " +
        $"160 km/h lock {highSpeedLatG:F2} g";
}

public static class DrivingMeasurements
{
    public static IEnumerator Measure(DrivingMetrics m, float topSpeedSeconds = 60f)
    {
        // --- Launch, 0-100, 0-200, top speed ---
        yield return DrivingHarness.Respawn();
        float t0 = DrivingHarness.SimTime;
        m.zeroTo100 = m.zeroTo200 = m.zeroTo250 = -1f;
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        int frames = Mathf.RoundToInt(topSpeedSeconds / Time.fixedDeltaTime);
        for (int i = 0; i < frames; i++)
        {
            yield return null;
            float v = DrivingHarness.Kmh;
            float t = DrivingHarness.SimTime - t0;
            if (m.zeroTo100 < 0f && v >= 100f) m.zeroTo100 = t;
            if (m.zeroTo200 < 0f && v >= 200f) m.zeroTo200 = t;
            if (m.zeroTo250 < 0f && v >= 250f) m.zeroTo250 = t;
            m.topSpeed = Mathf.Max(m.topSpeed, v);
        }

        // --- Coast-down 150 -> 100 km/h ---
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= 150f, 20f);
        DrivingHarness.Inputs(0f, 0f, 0f, false);
        float tc = DrivingHarness.SimTime;
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh <= 100f, 60f);
        m.coast150To100 = DrivingHarness.SimTime - tc;

        // --- Braking from 100 km/h ---
        // Coast for 1 s first so the driven wheels are rolling at road speed.
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= 115f, 20f);
        DrivingHarness.Inputs(0f, 0f, 0f, false);
        yield return DrivingHarness.Seconds(1f);
        float v0 = DrivingHarness.Kmh;
        Vector3 p0 = DrivingHarness.Body.position;
        DrivingHarness.Inputs(0f, 1f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.ForwardKmh < 3f, 20f);
        float d = Vector3.Distance(p0, DrivingHarness.Body.position);
        m.brake100To0 = d * (100f / v0) * (100f / v0);

        // --- Skidpads ---
        yield return Skidpad(80f, r => { m.skidpadLatG = r.x; m.skidpadKmh = r.y; });
        yield return Skidpad(160f, r => { m.highSpeedLatG = r.x; });
    }

    // Accelerate straight to the target, then hold full lock with a speed controller.
    // Reports (average lateral g, average km/h) over the last 4 s of a 10 s hold.
    static IEnumerator Skidpad(float targetKmh, Action<Vector2> report)
    {
        yield return DrivingHarness.Respawn();
        DrivingHarness.Inputs(1f, 0f, 0f, false);
        yield return DrivingHarness.Until(() => DrivingHarness.Kmh >= targetKmh, 30f);

        float sumG = 0f, sumV = 0f;
        int n = 0;
        int frames = Mathf.RoundToInt(10f / Time.fixedDeltaTime);
        int sampleFrom = Mathf.RoundToInt(6f / Time.fixedDeltaTime);
        for (int i = 0; i < frames; i++)
        {
            float v = DrivingHarness.Kmh;
            float accel = Mathf.Clamp01((targetKmh - v) * 0.15f);
            DrivingHarness.Inputs(accel, 0f, 1f, false);
            yield return null;
            if (i >= sampleFrom)
            {
                var rb = DrivingHarness.Body;
                sumG += Mathf.Abs(rb.linearVelocity.magnitude * rb.angularVelocity.y) / 9.81f;
                sumV += DrivingHarness.Kmh;
                n++;
            }
        }
        report(new Vector2(sumG / n, sumV / n));
    }
}
