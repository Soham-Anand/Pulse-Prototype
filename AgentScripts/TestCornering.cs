using UnityEngine;
using System.Text;

var sb = new StringBuilder();
var pc = GameObject.Find("PlayerCar");
if (pc == null) return "FAIL no pc";
var cc = pc.GetComponent<CarController>();
var rb = pc.GetComponent<Rigidbody>();

// Turn steering right 50%
cc.overrideInputs = true;
cc.inputAccel = 0.6f;
cc.inputSteer = 0.5f;

// Check steering angles
float fl = cc.frontLeft.steerAngle;
float fr = cc.frontRight.steerAngle;

sb.AppendLine($"Steering Test (Steer=0.5):");
sb.AppendLine($"FrontLeft Steer: {fl:F2} deg");
sb.AppendLine($"FrontRight Steer: {fr:F2} deg");
sb.AppendLine($"Ackermann Delta: {Mathf.Abs(fl - fr):F2} deg");

// Clean up
cc.overrideInputs = false;
return sb.ToString();
