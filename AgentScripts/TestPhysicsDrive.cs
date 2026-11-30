using UnityEngine;
using System.Text;

var sb = new StringBuilder();
var pc = GameObject.Find("PlayerCar");
if (pc == null) return "FAIL no pc";
var cc = pc.GetComponent<CarController>();
var rb = pc.GetComponent<Rigidbody>();

cc.overrideInputs = true;
cc.inputAccel = 1.0f;
cc.inputSteer = 0.0f;
cc.inputBrake = 0.0f;

// Step physics forward 150 frames (3 seconds at 50Hz)
float dt = Time.fixedDeltaTime;
for (int i = 0; i < 150; i++)
{
    // Call FixedUpdate via reflection or step Physics
    Physics.Simulate(dt);
}

int grounded = 0;
foreach (var w in pc.GetComponentsInChildren<WheelCollider>()) if (w.isGrounded) grounded++;

sb.AppendLine($"Physics Drive Test (3s full throttle):");
sb.AppendLine($"Speed: {cc.SpeedKmh:F1} km/h ({rb.linearVelocity.magnitude:F1} m/s)");
sb.AppendLine($"Gear: {cc.CurrentGear}");
sb.AppendLine($"RPM: {cc.Rpm:F0}");
sb.AppendLine($"Position: {pc.transform.position}");
sb.AppendLine($"Grounded: {grounded}/4");
sb.AppendLine($"Chassis Up.y: {pc.transform.up.y:F3}");

// Release throttle
cc.inputAccel = 0f;
cc.overrideInputs = false;

return sb.ToString();
