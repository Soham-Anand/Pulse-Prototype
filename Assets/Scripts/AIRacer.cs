using System.Collections.Generic;
using UnityEngine;

// Autonomous Pulse AI racer driving a CarController via overrideInputs along TrackPath.
// Computes curvature-limited corner speeds, apex-hugging racing lines, slipstream drafting
// on straights, dynamic overtaking lane shifts, and automatic stuck recovery.
public class AIRacer : MonoBehaviour
{
    public string driverCode = "AI1";
    public Color teamColor = Color.red;
    public CarController car;
    public TrackPath path;

    [Header("Driver Personality")]
    [Range(0.70f, 1.05f)] public float skill = 0.90f;
    public float lateralGripG = 0.92f;
    public float brakingG = 0.88f;
    public float maxKmh = 278f;
    public float preferredLane = 0f;

    public int CurrentStation { get; private set; }
    public int CompletedLaps { get; private set; }
    public float RaceProgress { get; private set; }

    private Rigidbody body;
    private RaceManager raceManager;
    private float currentLaneOffset = 0f;
    private float targetLaneOffset = 0f;
    private float stuckTimer = 0f;
    private int prevAhead = -1;
    private static readonly List<AIRacer> allRacers = new List<AIRacer>();

    public static IReadOnlyList<AIRacer> All => allRacers;

    void OnEnable()
    {
        if (!allRacers.Contains(this)) allRacers.Add(this);
    }

    void OnDisable()
    {
        allRacers.Remove(this);
    }

    void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (path == null) path = Object.FindAnyObjectByType<TrackPath>();
        raceManager = Object.FindAnyObjectByType<RaceManager>();
        body = GetComponent<Rigidbody>();
        if (car != null) car.overrideInputs = true;
        currentLaneOffset = preferredLane;
        targetLaneOffset = preferredLane;
        if (path != null && body != null)
            CurrentStation = path.Closest(body.position);
    }

    public void ResetProgress(int startStation)
    {
        CurrentStation = startStation;
        CompletedLaps = 0;
        prevAhead = -1;
        stuckTimer = 0f;
        currentLaneOffset = preferredLane;
        targetLaneOffset = preferredLane;
    }

    void FixedUpdate()
    {
        if (car == null || body == null || path == null || path.Count < 3) return;

        Vector3 pos = body.position;
        CurrentStation = path.Closest(pos, CurrentStation);

        // Track lap progress smoothly from startIndex
        int ahead = path.Wrap(CurrentStation - path.startIndex);
        if (prevAhead > path.Count * 0.65f && ahead < path.Count * 0.25f)
            CompletedLaps++;
        prevAhead = ahead;
        RaceProgress = CompletedLaps * path.length + ahead * path.spacing;

        // Hold cleanly on the starting grid during Pulse countdown while revving playfully
        if (car.launchHold)
        {
            car.inputSteer = 0f;
            car.inputAccel = 0.45f + 0.25f * Mathf.Sin(Time.time * 5f + preferredLane);
            car.inputBrake = 0f;
            car.inputHandbrake = false;
            return;
        }

        float v = body.linearVelocity.magnitude;

        // Stuck / spun recovery
        if (v < 1.5f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer > 3.5f)
            {
                RecoverOntoTrack();
                stuckTimer = 0f;
                return;
            }
        }
        else
        {
            stuckTimer = 0f;
        }

        // 1. Speed plan from upcoming curvature + braking distance
        float grip = lateralGripG * skill;
        float brakeCap = brakingG * Mathf.Lerp(0.86f, 1.02f, skill);
        float targetSpeed = (maxKmh * Mathf.Lerp(0.86f, 1.02f, skill)) / 3.6f;

        int horizon = Mathf.CeilToInt(230f / path.spacing);
        for (int k = 0; k <= horizon; k++)
        {
            float kappa = Mathf.Abs(path.curvature[path.Wrap(CurrentStation + k)]);
            if (kappa < 1e-4f) continue;
            float corner = Mathf.Sqrt(grip * 9.81f / kappa);
            float allowed = Mathf.Sqrt(corner * corner + 2f * brakeCap * 9.81f * k * path.spacing);
            if (allowed < targetSpeed) targetSpeed = allowed;
        }

        // 2. Apex-hugging racing line (clips inside of corners, tracks wide on entry/exit)
        float maxLane = Mathf.Max(1.5f, path.halfWidth - 2.0f);
        float kHere = path.curvature[CurrentStation];
        float kAhead = path.curvature[path.Wrap(CurrentStation + 14)];
        float apexLine = Mathf.Clamp(kHere * 260f - kAhead * 90f, -maxLane * 0.82f, maxLane * 0.82f);
        targetLaneOffset = Mathf.Clamp(apexLine + preferredLane * 0.38f, -maxLane, maxLane);

        // 3. Traffic awareness, slipstream drafting & overtaking lane choice
        float closestAhead = float.MaxValue;
        float blockerLateral = 0f;
        CheckTraffic(pos, transform.forward, ref closestAhead, ref blockerLateral);

        // Slipstream draft boost on straights when tucked behind a rival above 135 km/h
        if (closestAhead > 4f && closestAhead < 24f && v > 37.5f && Mathf.Abs(blockerLateral - currentLaneOffset) < 2.2f)
        {
            float draftFactor = 1f - (closestAhead - 4f) / 20f;
            targetSpeed *= 1f + 0.055f * draftFactor;
            body.AddForce(transform.forward * (650f * draftFactor), ForceMode.Force);
        }

        if (closestAhead < 22f)
        {
            float passSide = blockerLateral >= 0f ? -maxLane * 0.78f : maxLane * 0.78f;
            targetLaneOffset = Mathf.Clamp(passSide, -maxLane, maxLane);
            if (closestAhead < 9.5f && Mathf.Abs(blockerLateral - currentLaneOffset) < 2.1f)
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(8f, v * 0.80f));
        }

        currentLaneOffset = Mathf.MoveTowards(currentLaneOffset, targetLaneOffset, 3.6f * Time.fixedDeltaTime);

        // 4. Pure-pursuit steering to the target lane point ahead
        float lookDist = Mathf.Clamp(7f + 0.52f * v, 8f, 42f);
        int aimIdx = path.Wrap(CurrentStation + Mathf.RoundToInt(lookDist / path.spacing));
        Vector3 aim = path.center[aimIdx] + path.right[aimIdx] * currentLaneOffset;
        Vector3 local = transform.InverseTransformPoint(aim);
        float alpha = Mathf.Atan2(local.x, Mathf.Max(0.5f, local.z));
        float steerDeg = Mathf.Atan(2f * car.wheelbase * Mathf.Sin(alpha) / lookDist) * Mathf.Rad2Deg;
        float steer = Mathf.Clamp(steerDeg / Mathf.Max(1f, car.MaxSteerAt(v * 3.6f)), -1f, 1f);

        float err = targetSpeed - v;
        float accel = err > -0.3f ? Mathf.Clamp01(0.25f + err * 0.35f) : 0f;
        float brake = err < -0.8f ? Mathf.Clamp01(-err * 0.24f) : 0f;

        car.inputSteer = steer;
        car.inputAccel = accel;
        car.inputBrake = brake;
        car.inputHandbrake = false;
    }

    void CheckTraffic(Vector3 myPos, Vector3 myFwd, ref float closestDist, ref float blockerLat)
    {
        if (raceManager != null && raceManager.playerCar != null && raceManager.playerCar != car)
            ConsiderCar(raceManager.playerCar.transform.position, myPos, myFwd, ref closestDist, ref blockerLat);

        for (int i = 0; i < allRacers.Count; i++)
        {
            var other = allRacers[i];
            if (other == null || other == this) continue;
            ConsiderCar(other.transform.position, myPos, myFwd, ref closestDist, ref blockerLat);
        }
    }

    void ConsiderCar(Vector3 otherPos, Vector3 myPos, Vector3 myFwd, ref float closestDist, ref float blockerLat)
    {
        Vector3 delta = otherPos - myPos;
        float fwd = Vector3.Dot(delta, myFwd);
        if (fwd <= 1.5f || fwd >= closestDist || fwd > 25f) return;
        float side = Mathf.Abs(Vector3.Dot(delta, transform.right));
        if (side > 4.2f) return;
        closestDist = fwd;
        blockerLat = path.Lateral(CurrentStation, otherPos);
    }

    void RecoverOntoTrack()
    {
        Vector3 pos = path.center[CurrentStation] + Vector3.up * 0.5f;
        Quaternion rot = Quaternion.LookRotation(path.Tangent(CurrentStation), Vector3.up);
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = pos;
        body.rotation = rot;
        transform.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
    }
}
