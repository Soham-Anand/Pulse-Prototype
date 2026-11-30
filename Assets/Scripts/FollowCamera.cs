using UnityEngine;

// Visceral Pulse Chase Camera with true Sense of Speed (SOS):
//  - Progressive low-slung speed drop (drops closer to rushing tarmac at 150-300 km/h)
//  - Wide dynamic speed FOV (60 -> 79 deg, +8.5 deg Nitrous warp)
//  - Longitudinal G-force pull (surges back on WOT/DCT shifts, leans forward under braking)
//  - Lateral cornering G-force sway & subtle dynamic apex lean
//  - Layered road-grain micro-vibration (48 Hz), aero buffet (14 Hz), kerb rumble & Nitrous shake
public class FollowCamera : MonoBehaviour
{
    public Transform target;

    [Header("Chase Framing")]
    public bool useCloseHeroFraming = true;
    public Vector3 offset = new Vector3(0f, 1.44f, -3.65f);
    public float positionSmooth = 14f;
    public float rotationSmooth = 9.5f;
    public float lookAtHeight = 0.86f;

    [Header("Horizon & Bump Absorption")]
    [Range(0f, 1f)]
    public float rollStabilization = 0.88f;
    public float verticalSmoothing = 15f;

    [Header("Sense of Speed (SOS) & Dynamic FOV")]
    public float baseFov = 54f;
    public float maxFov = 67f;
    public float topSpeedForFov = 290f;
    public float speedHeightDrop = 0.13f;       // subtle speed crouch while keeping car hero-sized
    public float fovSmoothing = 4.5f;

    [Header("G-Force, Corner Sway & Shift Kick")]
    public float accelLagPull = 0.24f;
    public float brakeLeanPush = 0.22f;
    public float lateralCornerSway = 0.32f;     // shifts subtly outward in high-G corners
    public float lateralCornerRollDeg = 1.8f;   // subtle dynamic lean into corners
    public float shiftKickImpulse = 0.12f;
    public float kerbRumbleMagnitude = 0.045f;

    [Header("High-Speed Vibration & Aero Buffet")]
    public float roadGrainStartKmh = 115f;
    public float shakeStartKmh = 165f;
    public float maxShakeMagnitude = 0.045f;

    private Camera cam;
    private CarController carController;
    private Rigidbody carRb;
    private float currentYaw = 0f;
    private float smoothedTargetY = 0f;
    private float prevSpeedMs = 0f;
    private float smoothLongOffset = 0f;
    private float smoothLatSway = 0f;
    private float shiftKick = 0f;
    private float impactShake = 0f;
    private int lastGear = 1;

    public void AddImpactShake(float amount) => impactShake = Mathf.Max(impactShake, amount);

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        if (useCloseHeroFraming)
        {
            offset = new Vector3(0f, 1.44f, -3.65f);
            lookAtHeight = 0.86f;
            baseFov = 54f;
            maxFov = 67f;
            accelLagPull = 0.24f;
            brakeLeanPush = 0.22f;
            speedHeightDrop = 0.13f;
            positionSmooth = 14f;
            rotationSmooth = 9.5f;
        }
    }

    void Start()
    {
        if (target != null)
        {
            currentYaw = target.eulerAngles.y;
            smoothedTargetY = target.position.y;
            BindCar(target.GetComponentInParent<CarController>());
            SnapToTarget();
        }
    }

    void OnDestroy()
    {
        if (carController != null) carController.OnRespawned -= SnapToTarget;
    }

    void BindCar(CarController cc)
    {
        if (carController == cc) return;
        if (carController != null) carController.OnRespawned -= SnapToTarget;
        carController = cc;
        carRb = cc != null ? cc.GetComponent<Rigidbody>() : null;
        if (carController != null)
        {
            carController.OnRespawned += SnapToTarget;
            lastGear = carController.CurrentGear;
        }
    }

    public void SnapToTarget()
    {
        if (target == null) return;
        currentYaw = target.eulerAngles.y;
        smoothedTargetY = target.position.y;
        smoothLongOffset = 0f;
        smoothLatSway = 0f;
        shiftKick = 0f;
        prevSpeedMs = carController != null ? carController.SpeedKmh / 3.6f : 0f;
        Quaternion rot = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 pos = target.position + rot * offset;
        transform.position = pos;
        transform.LookAt(target.position + Vector3.up * lookAtHeight);
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (carController == null) BindCar(target.GetComponentInParent<CarController>());

        float dt = Time.deltaTime;
        if (dt <= 1e-5f) return;

        float speedKmh = carController != null ? carController.SpeedKmh : 0f;
        float speedMs = speedKmh / 3.6f;
        float speedNorm = Mathf.Clamp01(speedKmh / topSpeedForFov);
        bool nitro = carController != null && carController.IsNitroActive;

        // 1. Longitudinal G-force pull & DCT shift kick
        float accelG = Mathf.Clamp((speedMs - prevSpeedMs) / (dt * 9.81f), -1.6f, 1.4f);
        prevSpeedMs = speedMs;
        float targetLong = accelG >= 0f ? -accelG * accelLagPull : -accelG * brakeLeanPush;
        smoothLongOffset = Mathf.Lerp(smoothLongOffset, targetLong, 1f - Mathf.Exp(-7f * dt));

        if (carController != null)
        {
            int g = carController.CurrentGear;
            if (g > lastGear && !carController.IsReversing && carController.Rpm > 4500f)
                shiftKick = shiftKickImpulse;
            lastGear = g;
        }
        shiftKick *= Mathf.Exp(-11f * dt);

        // 2. Lateral cornering G-force sway (feels weight transfer through Esses & Parabolica!)
        float yawRate = carRb != null ? carRb.angularVelocity.y : 0f;
        float latG = Mathf.Clamp(speedMs * yawRate / 9.81f, -1.5f, 1.5f);
        smoothLatSway = Mathf.Lerp(smoothLatSway, -latG, 1f - Mathf.Exp(-6f * dt));

        // 3. Smooth Yaw (with dynamic drift-slip anticipation) & Vertical Road Absorption
        float targetYaw = target.eulerAngles.y;
        if (carController != null && carController.IsDrifting && speedMs > 8f)
        {
            float slipLead = Mathf.Clamp(carController.SideslipDegrees * 0.42f, -14f, 14f);
            targetYaw += slipLead;
        }
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, 1f - Mathf.Exp(-rotationSmooth * dt));
        smoothedTargetY = Mathf.Lerp(smoothedTargetY, target.position.y, 1f - Mathf.Exp(-verticalSmoothing * dt));
        Vector3 groundFilteredTargetPos = new Vector3(target.position.x, smoothedTargetY, target.position.z);

        // 4. Horizon Stabilization + Subtle Dynamic Cornering Lean
        float carRoll = target.eulerAngles.z;
        if (carRoll > 180f) carRoll -= 360f;
        float cameraRoll = carRoll * (1.0f - rollStabilization) + smoothLatSway * lateralCornerRollDeg;

        Quaternion cameraYawRot = Quaternion.Euler(0f, currentYaw, 0f);

        // Tight hero framing: gentle speed drop + subtle lag/Nitrous pullback so the car stays prominent
        Vector3 dynamicOffset = offset;
        dynamicOffset.x += smoothLatSway * lateralCornerSway;
        dynamicOffset.y -= speedHeightDrop * (speedNorm * speedNorm) + (nitro ? 0.05f : 0f);
        dynamicOffset.z -= Mathf.Clamp(speedKmh / 240f, 0f, 0.36f);
        dynamicOffset.z += smoothLongOffset - shiftKick - (nitro ? 0.30f : 0f);

        Vector3 desiredPosition = groundFilteredTargetPos + cameraYawRot * dynamicOffset;

        // 5. Layered SOS Vibration: crisp 48 Hz asphalt grain + 14 Hz aero buffet + kerb rumble + Nitro shake
        Vector3 vibOffset = Vector3.zero;
        if (speedKmh > roadGrainStartKmh)
        {
            float grainAmt = Mathf.Clamp01((speedKmh - roadGrainStartKmh) / 160f) * 0.014f;
            vibOffset.y += Mathf.Sin(Time.time * 48f * 6.283f) * grainAmt;
        }
        impactShake *= Mathf.Exp(-7.5f * Time.unscaledDeltaTime);
        float buffetMag = (nitro ? 0.036f : 0f) + impactShake;
        if (speedKmh > shakeStartKmh)
            buffetMag += Mathf.Clamp01((speedKmh - shakeStartKmh) / 110f) * maxShakeMagnitude;
        if (carController != null && carController.CurbContact > 0.01f && speedKmh > 25f)
            buffetMag += carController.CurbContact * Mathf.Clamp01(speedKmh / 120f) * kerbRumbleMagnitude;

        if (buffetMag > 0.0005f)
        {
            float t = Time.time * 28f;
            vibOffset.x += (Mathf.PerlinNoise(t, 0f) - 0.5f) * buffetMag;
            vibOffset.y += (Mathf.PerlinNoise(0f, t) - 0.5f) * buffetMag * 0.85f;
        }
        desiredPosition += vibOffset;

        transform.position = Vector3.Lerp(transform.position, desiredPosition, 1f - Mathf.Exp(-positionSmooth * dt));

        // 6. Look-At Target with horizon-stabilized + corner-lean roll
        Vector3 lookTarget = groundFilteredTargetPos + Vector3.up * (lookAtHeight - speedHeightDrop * 0.35f * speedNorm);
        Vector3 upDir = Quaternion.AngleAxis(cameraRoll, (lookTarget - transform.position).normalized) * Vector3.up;
        transform.LookAt(lookTarget, upDir);

        // 7. Progressive Speed + Acceleration + Nitrous FOV Warp
        if (cam != null)
        {
            float speedFov = Mathf.Lerp(baseFov, maxFov, Mathf.Pow(speedNorm, 1.15f));
            float wantedFov = speedFov + Mathf.Clamp(-smoothLongOffset * 3.0f, -1.4f, 2.2f) + (nitro ? 6.0f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantedFov, 1f - Mathf.Exp(-fovSmoothing * dt));
        }
    }
}
