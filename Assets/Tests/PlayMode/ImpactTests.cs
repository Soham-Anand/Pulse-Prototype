using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Wall impacts on the flat test pad, against a barrier with the same physics
// material as the track barriers.
public class ImpactTests
{
    static CarController Car => DrivingHarness.Car;
    static Rigidbody Body => DrivingHarness.Body;

    GameObject wall;

    [UnitySetUp] public IEnumerator SetUp() { yield return DrivingHarness.Setup(); }

    [TearDown]
    public void TearDown()
    {
        if (wall != null) Object.Destroy(wall);
        DrivingHarness.Teardown();
    }

    static void RequireCompoundBody()
    {
        int solids = Car.GetComponentsInChildren<Collider>().Count(c => !(c is WheelCollider) && !c.isTrigger);
        if (solids < 3) Assert.Inconclusive("Car still has a single box collider. Run Pulse > Apply Car Setup and save the scene first.");
    }

    // A 300 m long, 1 m high, 0.6 m thick barrier. Its inner face is at x = faceX (car side is -x).
    GameObject MakeWall(Vector3 faceCenter, Quaternion rotation)
    {
        var go = new GameObject("Barrier_Test");
        go.transform.SetPositionAndRotation(faceCenter, rotation);
        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(0.6f, 1.0f, 300f);
        box.center = new Vector3(0.3f, 0.5f, 0f);
        box.sharedMaterial = VehiclePhysicsMaterials.CreateBarrier();
        return go;
    }

    // Places the car rolling at speedKmh with the given heading, wheels spinning at road speed.
    IEnumerator Launch(Vector3 position, float headingDeg, float speedKmh)
    {
        yield return DrivingHarness.Respawn(position.z);
        Quaternion rot = Quaternion.Euler(0f, headingDeg, 0f);
        Vector3 pos = new Vector3(position.x, Body.position.y, position.z);
        Body.isKinematic = true;
        Body.position = pos;
        Body.rotation = rot;
        Car.transform.SetPositionAndRotation(pos, rot);
        yield return null;
        Body.isKinematic = false;
        float v = speedKmh / 3.6f;
        Body.linearVelocity = rot * Vector3.forward * v;
        Body.angularVelocity = Vector3.zero;
        foreach (var w in new[] { Car.frontLeft, Car.frontRight, Car.rearLeft, Car.rearRight })
            w.rotationSpeed = v / w.radius * Mathf.Rad2Deg;
        DrivingHarness.Inputs(0f, 0f, 0f, false);
    }

    // Deepest overlap between any car body collider and the wall, in metres.
    float Penetration()
    {
        var wallCol = wall.GetComponent<Collider>();
        float deepest = 0f;
        foreach (var c in Car.GetComponentsInChildren<Collider>())
        {
            if (c is WheelCollider || c.isTrigger) continue;
            if (Physics.ComputePenetration(c, c.transform.position, c.transform.rotation,
                    wallCol, wallCol.transform.position, wallCol.transform.rotation, out _, out float d))
                deepest = Mathf.Max(deepest, d);
        }
        return deepest;
    }

    [UnityTest]
    public IEnumerator GlancingHit_ScrapesAlongWall_KeepsMostSpeed()
    {
        RequireCompoundBody();
        float padTop = DrivingHarness.PadY;
        // Car heads 15° right toward a wall 6 m to its right.
        yield return Launch(new Vector3(0f, 0f, -9000f), 15f, 100f);
        wall = MakeWall(new Vector3(6f, padTop, -8900f), Quaternion.identity);
        var recorder = Car.gameObject.AddComponent<CollisionRecorder>();

        float vBefore = -1f, firstHit = -1f, maxY = 0f, maxSpin = 0f, maxPen = 0f, minUp = 1f;
        for (int i = 0; i < 250; i++)
        {
            float v = DrivingHarness.Kmh;
            yield return null;
            if (firstHit < 0f && recorder.contacts.Count > 0) { firstHit = Time.time; vBefore = v; }
            maxY = Mathf.Max(maxY, Body.position.y - padTop);
            maxSpin = Mathf.Max(maxSpin, Body.angularVelocity.magnitude);
            maxPen = Mathf.Max(maxPen, Penetration());
            minUp = Mathf.Min(minUp, Car.transform.up.y);
            if (firstHit > 0f && Time.time - firstHit > 1.5f) break;
        }
        float vAfter = DrivingHarness.Kmh;
        float heading = Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(Body.linearVelocity, Vector3.up), Vector3.up);
        Debug.Log($"[Impact] glancing 15° at {vBefore:F0} km/h: {vAfter:F0} km/h 1.5 s later ({vAfter / Mathf.Max(vBefore, 1f):P0}), " +
                  $"heading after {heading:F0}°, peak impulse {recorder.maxImpulse:F0} N·s, max rise {maxY:F2} m, max spin {maxSpin:F2} rad/s, max penetration {maxPen:F3} m");

        Assert.Greater(firstHit, 0f, "car never reached the wall");
        Checks.All(
            () => Assert.That(vAfter / vBefore, Is.InRange(0.45f, 0.97f), "a glancing scrape should cost some speed, not stop the car"),
            () => Assert.Less(heading, 10f, "car should be deflected along or away from the wall"),
            () => Assert.Less(maxPen, 0.15f, "car pushed into the wall"),
            () => Assert.Less(maxY, 0.6f, "car was launched off the ground"),
            () => Assert.Greater(minUp, 0.7f, "car rolled over"));
    }

    [UnityTest]
    public IEnumerator HeadOnHit_StopsCar_WithoutBouncingBack()
    {
        RequireCompoundBody();
        float padTop = DrivingHarness.PadY;
        yield return Launch(new Vector3(0f, 0f, -9000f), 90f, 50f);   // heading +x
        wall = MakeWall(new Vector3(12f, padTop, -9000f), Quaternion.identity);
        var recorder = Car.gameObject.AddComponent<CollisionRecorder>();

        float firstHit = -1f, maxRebound = 0f, maxPen = 0f, maxY = 0f, minUp = 1f;
        for (int i = 0; i < 200; i++)
        {
            yield return null;
            if (firstHit < 0f && recorder.contacts.Count > 0) firstHit = Time.time;
            if (firstHit > 0f) maxRebound = Mathf.Max(maxRebound, -Body.linearVelocity.x);
            maxPen = Mathf.Max(maxPen, Penetration());
            maxY = Mathf.Max(maxY, Body.position.y - padTop);
            minUp = Mathf.Min(minUp, Car.transform.up.y);
            if (firstHit > 0f && Time.time - firstHit > 1.5f) break;
        }
        Debug.Log($"[Impact] head-on at 50 km/h: rebound {maxRebound:F2} m/s, final {DrivingHarness.Kmh:F1} km/h, " +
                  $"peak impulse {recorder.maxImpulse:F0} N·s, max penetration {maxPen:F3} m, max rise {maxY:F2} m");

        Assert.Greater(firstHit, 0f, "car never reached the wall");
        Checks.All(
            () => Assert.Less(maxRebound, 2.0f, "car bounced back off the wall"),
            () => Assert.Less(DrivingHarness.Kmh, 8f, "car should be nearly stopped after a head-on hit"),
            () => Assert.Less(maxPen, 0.15f, "car pushed into the wall"),
            () => Assert.Less(maxY, 0.6f, "car was launched off the ground"),
            () => Assert.Greater(minUp, 0.7f, "car rolled over"));
    }
}
