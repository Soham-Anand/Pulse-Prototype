using UnityEngine;

// Centre-line data for the circuit, written by the editor track builder.
// Stations are evenly spaced in the direction of travel.
public class TrackPath : MonoBehaviour
{
    public Vector3[] center = new Vector3[0];
    public Vector3[] right = new Vector3[0];     // banked, unit length
    public float[] curvature = new float[0];     // 1/m, positive = right-hand turn (smoothed)
    public float[] barrierLeft = new float[0];   // distance from centre to the inner face of the left barrier
    public float[] barrierRight = new float[0];
    public float halfWidth = 7f;                 // asphalt half width
    public float curbWidth = 1.2f;
    public float spacing = 2f;
    public float length;
    public int startIndex;                       // station on the start/finish line
    public string trackName = "GRAND PRIX CIRCUIT";
    public bool isStuntTrack = false;
    public bool isNightTrack = false;
    public bool isWorldTour = false;

    public int Count => center.Length;
    public int Wrap(int i) => TrackGeometry.Wrap(i, Count);
    public int Closest(Vector3 p, int hint = -1) => TrackGeometry.Closest(center, p, hint);

    public Vector3 Tangent(int i)
    {
        Vector3 d = center[Wrap(i + 1)] - center[Wrap(i - 1)];
        return d.normalized;
    }

    public Vector3 Up(int i) => Vector3.Cross(Tangent(i), right[Wrap(i)]).normalized;

    // Signed lateral offset of p from the centre line at station i (+ = right).
    public float Lateral(int i, Vector3 p)
    {
        i = Wrap(i);
        Vector3 flatRight = new Vector3(right[i].x, 0f, right[i].z).normalized;
        Vector3 d = p - center[i];
        d.y = 0f;
        return Vector3.Dot(d, flatRight);
    }
}
