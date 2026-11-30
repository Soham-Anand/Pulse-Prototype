using UnityEngine;
using UnityEditor;
using System.Reflection;

// Force full throttle via reflection for 8 seconds (bypasses unreliable input injection).
var ccType = typeof(CarController);
var accelField = ccType.GetField("accelInput", BindingFlags.NonPublic | BindingFlags.Instance);
var pc = GameObject.Find("PlayerCar");
var cc = pc.GetComponent<CarController>();
var until = Time.realtimeSinceStartupAsDouble + 8.0;
bool started = false;
EditorApplication.CallbackFunction pump = null;
pump = () =>
{
    if (cc == null) return;
    if (Time.realtimeSinceStartupAsDouble < until)
    {
        accelField.SetValue(cc, 1f);
        // also clear brake
        var brakeField = ccType.GetField("brakeInput", BindingFlags.NonPublic | BindingFlags.Instance);
        brakeField.SetValue(cc, 0f);
    }
    else
    {
        accelField.SetValue(cc, 0f);
        EditorApplication.update -= pump;
        Debug.Log("[forceThrottle] released");
    }
    started = true;
};
EditorApplication.update += pump;
return "force throttle armed for 8s";
