using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Drives a full lap of the real circuit with an automated driver and checks that
// nothing on the track stops the car, it never touches a barrier, and the
// start/finish line counts the lap exactly once.
public class TrackLapTests
{
    CarController car;
    Rigidbody body;
    TrackPath path;
    RaceManager race;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.captureDeltaTime = Time.fixedDeltaTime;
        Application.targetFrameRate = -1;
        var op = SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        while (!op.isDone) yield return null;
        yield return null;
        car = Object.FindAnyObjectByType<CarController>();
        body = car.GetComponent<Rigidbody>();
        path = Object.FindAnyObjectByType<TrackPath>();
        race = Object.FindAnyObjectByType<RaceManager>();
    }

    [TearDown] public void TearDown() { Time.captureDeltaTime = 0f; }

    [UnityTest]
    public IEnumerator FullLap_NothingBlocksTheCar()
    {
        if (path == null || path.Count < 3)
            Assert.Inconclusive("No TrackPath in SampleScene. Run Pulse > Rebuild Track and save the scene first.");
        Assert.IsNotNull(race, "RaceManager missing");

        var recorder = car.gameObject.AddComponent<CollisionRecorder>();
        var driver = new TrackDriver(path, car);
        car.overrideInputs = true;

        float limit = path.halfWidth + path.curbWidth + 0.5f;
        float start = Time.time, slowSince = -1f, offTrack = 0f, maxLateral = 0f, maxKmh = 0f;
        float lapStart = -1f, lapTime = -1f;
        int crossings = 0, lapAtFinish = -1;
        string stuck = null;
        int frames = Mathf.RoundToInt(240f / Time.fixedDeltaTime);
        int prevAhead = -1;
        var trace = new StringBuilder();

        for (int f = 0; f < frames; f++)
        {
            driver.Step();
            yield return null;

            // Stations from the start line, in the direction of travel (0 = on the line).
            int ahead = path.Wrap(driver.Station - path.startIndex);
            if (prevAhead > path.Count / 2 && ahead < path.Count / 4)
            {
                crossings++;
                if (crossings == 1) lapStart = Time.time - start;
                else if (crossings == 2) lapTime = Time.time - start - lapStart;
            }
            prevAhead = ahead;
            // Give the gate trigger a moment after the second crossing, then stop.
            if (crossings == 2 && lapAtFinish < 0 && ahead * path.spacing > 15f) { lapAtFinish = race.GetCurrentLap(); break; }

            float t = Time.time - start;
            float kmh = body.linearVelocity.magnitude * 3.6f;
            maxKmh = Mathf.Max(maxKmh, kmh);
            float lat = Mathf.Abs(path.Lateral(driver.Station, body.position));
            maxLateral = Mathf.Max(maxLateral, lat);
            if (lat > limit) offTrack += Time.fixedDeltaTime;
            if (f % 25 == 0)
                trace.AppendLine($"[Lap] t={t,6:F1} s={driver.Station * path.spacing,6:F0} m v={kmh,5:F0} target={driver.TargetKmh,5:F0} " +
                                 $"lat={path.Lateral(driver.Station, body.position),6:F1} steer={car.inputSteer,5:F2} thr={car.inputAccel:F2} brk={car.inputBrake:F2} " +
                                 $"k={path.curvature[driver.Station] * 1000f,6:F1}/km gear={car.CurrentGear}");

            if (t > 6f && kmh < 5f)
            {
                if (slowSince < 0f) slowSince = t;
                if (t - slowSince > 3f) { stuck = $"car stopped at {body.position} ({driver.Station * path.spacing:F0} m into the lap)"; break; }
            }
            else slowSince = -1f;
        }

        var barrierHits = recorder.contacts.Where(c => c.impulse > 1f).ToList();
        Debug.Log($"[Lap] lap {(lapTime > 0 ? lapTime.ToString("F2") + " s" : "not completed")}, top {maxKmh:F0} km/h, " +
                  $"max {maxLateral:F1} m from centre, {offTrack:F2} s off the asphalt+curbs, {barrierHits.Count} solid contacts");

        bool ok = stuck == null && lapTime > 0f && barrierHits.Count == 0 && offTrack < 0.5f;
        if (!ok) Debug.Log(trace.ToString());

        Assert.IsNull(stuck, stuck);
        Assert.Greater(lapTime, 0f, "the lap was not completed in 240 s");
        Assert.AreEqual(0, barrierHits.Count,
            barrierHits.Count == 0 ? "" : $"car touched '{barrierHits[0].name}' at {barrierHits[0].point}");
        Assert.Less(offTrack, 0.5f, "automated driver left the track");
        // Two passes of the gate: the first starts lap 1, the second starts lap 2.
        Assert.AreEqual(2, lapAtFinish, "the start/finish gate should count each pass once");
    }
}
