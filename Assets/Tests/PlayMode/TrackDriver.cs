using UnityEngine;

// Simple autonomous driver for tests: pure-pursuit steering along the TrackPath
// centre line and a speed plan from upcoming curvature and braking distance.
public class TrackDriver
{
    readonly TrackPath path;
    readonly CarController car;
    readonly Rigidbody body;
    int station = -1;

    public float lateralGripG = 0.85f;   // planned cornering grip, below the car's limit
    public float brakingG = 0.8f;
    public float maxKmh = 240f;

    public int Station => station;
    public float TargetKmh { get; private set; }

    public TrackDriver(TrackPath path, CarController car)
    {
        this.path = path;
        this.car = car;
        body = car.GetComponent<Rigidbody>();
    }

    public void Step()
    {
        Vector3 pos = body.position;
        station = path.Closest(pos, station);
        float v = body.linearVelocity.magnitude;

        // Speed plan: the slowest of (corner speed ahead, reachable by braking from here).
        float target = maxKmh / 3.6f;
        int horizon = Mathf.CeilToInt(220f / path.spacing);
        for (int k = 0; k <= horizon; k++)
        {
            float kappa = Mathf.Abs(path.curvature[path.Wrap(station + k)]);
            if (kappa < 1e-4f) continue;
            float corner = Mathf.Sqrt(lateralGripG * 9.81f / kappa);
            float allowed = Mathf.Sqrt(corner * corner + 2f * brakingG * 9.81f * k * path.spacing);
            target = Mathf.Min(target, allowed);
        }
        TargetKmh = target * 3.6f;

        // Pure pursuit on the centre line.
        float look = Mathf.Clamp(6f + 0.55f * v, 8f, 40f);
        Vector3 aim = path.center[path.Wrap(station + Mathf.RoundToInt(look / path.spacing))];
        Vector3 local = car.transform.InverseTransformPoint(aim);
        float alpha = Mathf.Atan2(local.x, local.z);
        float steerDeg = Mathf.Atan(2f * car.wheelbase * Mathf.Sin(alpha) / look) * Mathf.Rad2Deg;
        float steer = Mathf.Clamp(steerDeg / Mathf.Max(1f, car.MaxSteerAt(v * 3.6f)), -1f, 1f);

        float err = target - v;
        float accel = err > 0f ? Mathf.Clamp01(err * 0.3f) : 0f;
        float brake = err < -0.5f ? Mathf.Clamp01(-err * 0.25f) : 0f;

        car.inputSteer = steer;
        car.inputAccel = accel;
        car.inputBrake = brake;
        car.inputHandbrake = false;
    }
}
