using UnityEngine;

// Attached to stunt jump ramps on Pulse Ridge (or any stunt track).
// When the player's car launches off this ramp at speed, StuntSystem applies
// a crisp Pulse launch boost (and optional Barrel Roll spin).
public class StuntRamp : MonoBehaviour
{
    public enum RampType
    {
        FlatJump,
        BarrelRollLeft,
        BarrelRollRight
    }

    public RampType rampType = RampType.FlatJump;
    public string rampLabel = "PULSE LAUNCH!";
    public float minSpeedKmh = 75f;
    public float forwardPulseImpulse = 4200f;
    public float upwardLiftImpulse = 4800f;
    public float barrelRollTorque = 9800f;
}
