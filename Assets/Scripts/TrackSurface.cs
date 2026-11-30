using UnityEngine;

// Marks a collider as a driving surface. CarController scales tyre grip and adds
// rolling resistance per wheel based on the surface the wheel is touching.
// Colliders without this component are treated as asphalt.
public class TrackSurface : MonoBehaviour
{
    public string surfaceName = "Asphalt";
    [Tooltip("Multiplier on tyre grip. Asphalt = 1.")]
    [Range(0f, 1.5f)] public float grip = 1f;
    [Tooltip("Rolling resistance coefficient (force = coefficient × wheel load). Asphalt ≈ 0.012, grass ≈ 0.1.")]
    [Range(0f, 0.5f)] public float rollingResistance = 0.012f;
}
