using UnityEngine;

public class FollowCamera : MonoBehaviour
{
    public Transform target;

    [Header("Chase Framing")]
    public Vector3 offset = new Vector3(0f, 2.1f, -5.8f);
    public float positionSmooth = 12f;
    public float rotationSmooth = 8f;
    public float lookAtHeight = 0.80f;

    [Header("Horizon & Bump Absorption")]
    [Range(0f, 1f)]
    public float rollStabilization = 0.85f;     // 1.0 = camera stays level with horizon, 0.0 = camera rolls with car
    public float verticalSmoothing = 14f;

    [Header("Dynamic FOV & Speed Feel")]
    public float baseFov = 60f;
    public float maxFov = 72f;
    public float topSpeedForFov = 230f;          // km/h
    public float fovSmoothing = 4f;

    [Header("High-Speed Shake")]
    public float shakeStartKmh = 160f;
    public float maxShakeMagnitude = 0.035f;

    private Camera cam;
    private CarController carController;
    private float currentYaw = 0f;
    private float smoothedTargetY = 0f;
    private Vector3 currentVelocity;

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    void Start()
    {
        if (target != null)
        {
            currentYaw = target.eulerAngles.y;
            smoothedTargetY = target.position.y;
            carController = target.GetComponentInParent<CarController>();
            SnapToTarget();
        }
    }

    public void SnapToTarget()
    {
        if (target == null) return;
        currentYaw = target.eulerAngles.y;
        smoothedTargetY = target.position.y;
        Quaternion rot = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 pos = target.position + rot * offset;
        transform.position = pos;
        transform.LookAt(target.position + Vector3.up * lookAtHeight);
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (carController == null) carController = target.GetComponentInParent<CarController>();

        float speedKmh = carController != null ? carController.SpeedKmh : 0f;
        float dt = Time.deltaTime;

        // 1. Smooth Yaw Tracking (follows the car's heading with natural fluid lag)
        float targetYaw = target.eulerAngles.y;
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, Mathf.Clamp01(rotationSmooth * dt));

        // 2. Vertical Road Absorption (smooths out curb bumps and dips)
        smoothedTargetY = Mathf.Lerp(smoothedTargetY, target.position.y, Mathf.Clamp01(verticalSmoothing * dt));
        Vector3 groundFilteredTargetPos = new Vector3(target.position.x, smoothedTargetY, target.position.z);

        // 3. Horizon Stabilization: camera stays upright with ground, lets the car body lean
        float carRoll = target.eulerAngles.z;
        if (carRoll > 180f) carRoll -= 360f;
        float cameraRoll = carRoll * (1.0f - rollStabilization);

        Quaternion cameraYawRot = Quaternion.Euler(0f, currentYaw, cameraRoll);

        // Dynamic forward/rear offset based on acceleration/speed
        Vector3 dynamicOffset = offset;
        // Subtle camera pull-back with speed
        dynamicOffset.z -= Mathf.Clamp(speedKmh / 200f, 0f, 0.8f);

        Vector3 desiredPosition = groundFilteredTargetPos + cameraYawRot * dynamicOffset;

        // High-speed aerodynamic buffet shake
        if (speedKmh > shakeStartKmh)
        {
            float shakeFactor = Mathf.Clamp01((speedKmh - shakeStartKmh) / 100f);
            float shakeMagnitude = shakeFactor * maxShakeMagnitude;
            float timeMult = Time.time * 28f;
            desiredPosition += new Vector3(
                (Mathf.PerlinNoise(timeMult, 0f) - 0.5f) * shakeMagnitude,
                (Mathf.PerlinNoise(0f, timeMult) - 0.5f) * shakeMagnitude * 0.6f,
                0f
            );
        }

        transform.position = Vector3.Lerp(transform.position, desiredPosition, Mathf.Clamp01(positionSmooth * dt));

        // 4. Look-At Target with height offset
        Vector3 lookTarget = groundFilteredTargetPos + Vector3.up * lookAtHeight;
        transform.LookAt(lookTarget, Vector3.up);

        // 5. Dynamic Speed FOV
        if (cam != null)
        {
            float wantedFov = Mathf.Lerp(baseFov, maxFov, Mathf.Clamp01(speedKmh / topSpeedForFov));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantedFov, Mathf.Clamp01(fovSmoothing * dt));
        }
    }
}
