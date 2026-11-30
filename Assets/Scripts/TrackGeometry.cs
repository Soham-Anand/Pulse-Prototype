using System.Collections.Generic;
using UnityEngine;

// Pure geometry for closed-loop tracks. Used by the editor track builder, the
// validator, and test drivers. Curvature sign: positive = right-hand turn.
public static class TrackGeometry
{
    public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    // Densely samples a closed uniform Catmull-Rom spline through the key points.
    public static List<Vector3> SampleClosedSpline(IList<Vector3> keys, int samplesPerSegment)
    {
        int n = keys.Count;
        var result = new List<Vector3>(n * samplesPerSegment);
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = keys[(i - 1 + n) % n], p1 = keys[i], p2 = keys[(i + 1) % n], p3 = keys[(i + 2) % n];
            for (int j = 0; j < samplesPerSegment; j++)
                result.Add(CatmullRom(p0, p1, p2, p3, (float)j / samplesPerSegment));
        }
        return result;
    }

    public static float ClosedLength(IList<Vector3> pts)
    {
        float len = 0f;
        for (int i = 0; i < pts.Count; i++) len += Vector3.Distance(pts[i], pts[(i + 1) % pts.Count]);
        return len;
    }

    // Resamples a closed polyline to stations evenly spaced by arc length.
    // The returned spacing is the target spacing adjusted so the loop closes exactly.
    public static Vector3[] ResampleClosed(IList<Vector3> dense, float targetSpacing, out float spacing)
    {
        int m = dense.Count;
        var cum = new float[m + 1];
        for (int i = 0; i < m; i++) cum[i + 1] = cum[i] + Vector3.Distance(dense[i], dense[(i + 1) % m]);
        float length = cum[m];
        int count = Mathf.Max(3, Mathf.RoundToInt(length / targetSpacing));
        spacing = length / count;

        var result = new Vector3[count];
        int seg = 0;
        for (int i = 0; i < count; i++)
        {
            float s = i * spacing;
            while (seg < m - 1 && cum[seg + 1] < s) seg++;
            float segLen = cum[seg + 1] - cum[seg];
            float t = segLen > 1e-6f ? (s - cum[seg]) / segLen : 0f;
            result[i] = Vector3.Lerp(dense[seg], dense[(seg + 1) % m], t);
        }
        return result;
    }

    public static Vector3[] Tangents(Vector3[] pts)
    {
        int n = pts.Length;
        var t = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 d = pts[(i + 1) % n] - pts[(i - 1 + n) % n];
            d.y = 0f;
            t[i] = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
        }
        return t;
    }

    // Signed plan-view curvature (1/m) from the circle through stations i-span, i, i+span.
    public static float[] SignedCurvature(Vector3[] pts, int span)
    {
        int n = pts.Length;
        var k = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 a = Flat(pts[(i - span + n) % n]), b = Flat(pts[i]), c = Flat(pts[(i + span) % n]);
            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            float d = (b - a).magnitude * (c - b).magnitude * (c - a).magnitude;
            // In Unity's left-handed plan view (x right, z forward) a right turn has a negative 2D cross product.
            k[i] = d > 1e-6f ? -2f * cross / d : 0f;
        }
        return k;
    }

    // Moving-average smoothing on a closed array.
    public static float[] SmoothClosed(float[] v, int radius, int passes = 1)
    {
        int n = v.Length;
        var src = (float[])v.Clone();
        var dst = new float[n];
        for (int p = 0; p < passes; p++)
        {
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                for (int j = -radius; j <= radius; j++) sum += src[((i + j) % n + n) % n];
                dst[i] = sum / (2 * radius + 1);
            }
            (src, dst) = (dst, src);
        }
        return src;
    }

    // Running minimum over a closed window, used before smoothing so limits are never exceeded.
    public static float[] MinFilterClosed(float[] v, int radius)
    {
        int n = v.Length;
        var r = new float[n];
        for (int i = 0; i < n; i++)
        {
            float m = float.MaxValue;
            for (int j = -radius; j <= radius; j++) m = Mathf.Min(m, v[((i + j) % n + n) % n]);
            r[i] = m;
        }
        return r;
    }

    // Banking in degrees: the road tilts down toward the inside of the corner.
    // Negative = right edge lower (right-hand turn).
    public static float BankDegrees(float curvature, float degreesPerUnitCurvature, float maxDegrees)
    {
        return Mathf.Clamp(-curvature * degreesPerUnitCurvature, -maxDegrees, maxDegrees);
    }

    public static Vector3 BankedRight(Vector3 tangent, float bankDegrees)
    {
        Vector3 flatRight = Vector3.Cross(Vector3.up, tangent).normalized;
        float r = bankDegrees * Mathf.Deg2Rad;
        return (flatRight * Mathf.Cos(r) + Vector3.up * Mathf.Sin(r)).normalized;
    }

    // Distance from station i to the nearest point of a different part of the track
    // (more than excludeArc metres away along the track), measured in plan view
    // along the given side (+1 right, -1 left). Returns float.MaxValue if none.
    public static float SideClearance(Vector3[] pts, Vector3[] rights, int i, float side, float spacing, float excludeArc)
    {
        int n = pts.Length;
        int exclude = Mathf.CeilToInt(excludeArc / spacing);
        Vector2 o = Flat(pts[i]);
        Vector2 dir = Flat(rights[i]).normalized * side;
        float best = float.MaxValue;
        for (int j = 0; j < n; j++)
        {
            int arc = Mathf.Abs(i - j);
            arc = Mathf.Min(arc, n - arc);
            if (arc <= exclude) continue;
            Vector2 d = Flat(pts[j]) - o;
            float along = Vector2.Dot(d, dir);
            if (along <= 0f) continue;
            // Only count points roughly in the side direction (within ±45°).
            if (along < d.magnitude * 0.7071f) continue;
            best = Mathf.Min(best, d.magnitude);
        }
        return best;
    }

    public static int Wrap(int i, int n) => ((i % n) + n) % n;

    // Index of the station closest to p. If hint >= 0, searches only ±window stations around it.
    public static int Closest(Vector3[] pts, Vector3 p, int hint = -1, int window = 40)
    {
        int n = pts.Length;
        int best = 0;
        float bestD = float.MaxValue;
        if (hint < 0)
        {
            for (int i = 0; i < n; i++)
            {
                float d = (pts[i] - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
        for (int o = -window; o <= window; o++)
        {
            int i = Wrap(hint + o, n);
            float d = (pts[i] - p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
}
