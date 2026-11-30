using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Hold W for 10 real seconds, then release. Re-runnable.
var kb = Keyboard.current;
var until = Time.realtimeSinceStartupAsDouble + 10.0;
bool started = false;
EditorApplication.CallbackFunction pump = null;
pump = () =>
{
    var k = Keyboard.current;
    if (k == null) return;
    bool hold = Time.realtimeSinceStartupAsDouble < until;
    InputSystem.QueueStateEvent(k, hold ? new KeyboardState(Key.W) : new KeyboardState());
    if (!hold && started)
    {
        EditorApplication.update -= pump;
        Debug.Log("[pump] W released");
    }
    started = true;
};
EditorApplication.update += pump;
return "pump armed: W held for 10s, until realtime=" + until.ToString("F1");
