using UnityEngine;
using System.Text;
using System.Linq;

// Verification pass 1: settle + straight-line launch behaviour.
var sb = new StringBuilder();
var pc = GameObject.Find("PlayerCar");
if (pc == null) return "FAIL no pc";
var rb = pc.GetComponent<Rigidbody>();
var cc = pc.GetComponent<CarController>();
Physics.SyncTransforms();
int g = 0; foreach (var w in pc.GetComponentsInChildren<WheelCollider>()) if (w.isGrounded) g++;
sb.Append("settle: pos=" + pc.transform.position.ToString("F2") + " grounded=" + g + "/4 up.y=" + pc.transform.up.y.ToString("F3"));
sb.Append(" | cam offset=" + pc.transform.GetComponent<CarController>() + "");
// camera check
var cam = Camera.main;
sb.Append(" camPos=" + cam.transform.position.ToString("F2") + " fov=" + cam.fieldOfView.ToString("F0"));
return sb.ToString();
