using UnityEngine;
using UnityEngine.InputSystem;

public class CarController : MonoBehaviour
{
    public WheelCollider frontLeft;
    public WheelCollider frontRight;
    public WheelCollider rearLeft;
    public WheelCollider rearRight;

    public float acceleration = 180f;
    public float braking = 320f;
    public float maxSteer = 38f;
    public float handbrakeForce = 600f;
    public float topSpeed = 270f; // km/h
    public float downForce = 28f;
    public float engineForce = 6000f;

    private float currentSteer = 0f;
    private Rigidbody rb;

    // Input
    private float steerInput;
    private float accelInput;
    private float brakeInput;
    private bool handbrake;

    public float SpeedKmh => rb != null ? Mathf.Abs(rb.linearVelocity.magnitude * 3.6f) : 0f;

    // Friction curves for grip/drift
    private WheelFrictionCurve normalFriction;
    private WheelFrictionCurve driftFriction;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = new Vector3(0f, -0.3f, 0.05f);
        rb.mass = 1200f;
    }

    void Start()
    {
        // Cache friction curves. NOTE: WheelFrictionCurve uses extremumValue/asymptoteValue
        // (NOT extremumForce/asymptoteForce — that's a common bug from old tutorials).
        normalFriction = new WheelFrictionCurve
        {
            extremumSlip = 0.15f,
            extremumValue = 1.2f,
            asymptoteSlip = 0.35f,
            asymptoteValue = 0.85f,
            stiffness = 1.0f
        };
        driftFriction = new WheelFrictionCurve
        {
            extremumSlip = 0.15f,
            extremumValue = 0.4f,
            asymptoteSlip = 0.35f,
            asymptoteValue = 0.3f,
            stiffness = 0.3f
        };
    }

    void Update()
    {
        // Gather input (Update, not FixedUpdate)
        var kb = Keyboard.current;
        var gp = Gamepad.current;
        steerInput = 0f;
        accelInput = 0f;
        brakeInput = 0f;
        handbrake = false;

        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerInput -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerInput += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) accelInput = 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brakeInput = 1f;
            if (kb.spaceKey.isPressed) handbrake = true;
        }
        if (gp != null)
        {
            steerInput += gp.leftStick.ReadValue().x;
            accelInput += gp.rightTrigger.ReadValue();
            brakeInput += gp.leftTrigger.ReadValue();
            if (gp.buttonSouth.isPressed) handbrake = true;
        }
        steerInput = Mathf.Clamp(steerInput, -1f, 1f);

        // Wheel visuals
        UpdateWheelVisual(frontLeft, -0.8f, 1.4f);
    }

    void FixedUpdate()
    {
        float speedMs = rb.linearVelocity.magnitude;
        float speedRatio = speedMs / (topSpeed / 3.6f);

        // Steering with speed falloff
        float steerRange = maxSteer / (1f + speedMs * 0.045f);
        float steerSpeed = 180f; // deg/sec toward target
        float targetSteer = steerInput * steerRange;
        currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, steerSpeed * Time.fixedDeltaTime);

        frontLeft.steerAngle = currentSteer;
        frontRight.steerAngle = currentSteer;

        // Engine
        float force = engineForce;
        if (speedMs > topSpeed / 3.6f) force = 0f;
        else force = engineForce * Mathf.Clamp(1.4f - speedRatio * 1.0f, 0.25f, 1f);
        rearLeft.motorTorque = accelInput * force;
        rearRight.motorTorque = accelInput * force;

        // Braking / reverse
        if (brakeInput > 0.1f)
        {
            if (speedMs > 1f) // braking
            {
                frontLeft.brakeTorque = brakeInput * braking;
                frontRight.brakeTorque = brakeInput * braking;
                rearLeft.brakeTorque = brakeInput * braking * 0.6f;
                rearRight.brakeTorque = brakeInput * braking * 0.6f;
            }
            else // reverse
            {
                rearLeft.motorTorque = -brakeInput * engineForce * 0.5f;
                rearRight.motorTorque = -brakeInput * engineForce * 0.5f;
            }
        }
        else
        {
            frontLeft.brakeTorque = 0f;
            frontRight.brakeTorque = 0f;
            if (!handbrake)
            {
                rearLeft.brakeTorque = 0f;
                rearRight.brakeTorque = 0f;
            }
        }

        // Handbrake / drift
        if (handbrake)
        {
            rearLeft.brakeTorque = handbrakeForce;
            rearRight.brakeTorque = handbrakeForce;
            rearLeft.sidewaysFriction = driftFriction;
            rearRight.sidewaysFriction = driftFriction;
            rearLeft.forwardFriction = driftFriction;
            rearRight.forwardFriction = driftFriction;
        }
        else
        {
            rearLeft.sidewaysFriction = normalFriction;
            rearRight.sidewaysFriction = normalFriction;
            rearLeft.forwardFriction = normalFriction;
            rearRight.forwardFriction = normalFriction;
        }

        // Downforce (pins car at speed)
        float down = Mathf.Min(9000f, downForce * speedMs * speedMs);
        rb.AddForce(-transform.up * down, ForceMode.Force);

        // Flip recovery
        if (transform.up.y < 0.2f && speedMs < 3f)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            transform.position += Vector3.up * 1.2f;
        }

        // Respawn with R
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            Respawn();
        }
    }

    void UpdateWheelVisual(WheelCollider wc, float x, float z)
    {
        // Wheel mesh visual sync handled by GetWorldPose if children exist
    }

    public void Respawn()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.position = new Vector3(0f, 1.5f, 0f);
        transform.rotation = Quaternion.identity;
    }
}
