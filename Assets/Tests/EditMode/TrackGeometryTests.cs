using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class TrackGeometryTests
{
    static Vector3[] Circle(float radius, int n, bool clockwise)
    {
        var pts = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = 2f * Mathf.PI * i / n * (clockwise ? 1f : -1f);
            // Clockwise seen from above (x right, z forward) = always turning right.
            pts[i] = new Vector3(radius * Mathf.Sin(a), 0f, radius * Mathf.Cos(a));
        }
        return pts;
    }

    [Test]
    public void Resample_GivesEvenSpacing_AndKeepsLength()
    {
        var dense = TrackGeometry.SampleClosedSpline(TrackLayout.DefaultCircuit, 200);
        float length = TrackGeometry.ClosedLength(dense);
        var pts = TrackGeometry.ResampleClosed(dense, 2f, out float spacing);
        Assert.AreEqual(2f, spacing, 0.05f);
        Assert.AreEqual(length, spacing * pts.Length, 0.01f);
        for (int i = 0; i < pts.Length; i++)
        {
            float d = Vector3.Distance(pts[i], pts[(i + 1) % pts.Length]);
            Assert.AreEqual(spacing, d, 0.05f, $"gap after station {i}");
        }
    }

    [Test]
    public void Curvature_PositiveForRightTurn_MatchesRadius()
    {
        var right = TrackGeometry.SignedCurvature(Circle(50f, 200, clockwise: true), 5);
        var left = TrackGeometry.SignedCurvature(Circle(50f, 200, clockwise: false), 5);
        Assert.AreEqual(1f / 50f, right.Average(), 1e-4f);
        Assert.AreEqual(-1f / 50f, left.Average(), 1e-4f);
    }

    [Test]
    public void Bank_TiltsTowardInsideOfCorner()
    {
        float bank = TrackGeometry.BankDegrees(1f / 50f, 100f, 3f);
        Assert.AreEqual(-2f, bank, 1e-4f);
        Vector3 r = TrackGeometry.BankedRight(Vector3.forward, bank);
        Assert.Less(r.y, 0f, "right-hand corner: right (inside) edge is lower");
        Assert.AreEqual(3f, TrackGeometry.BankDegrees(-1f, 100f, 3f), 1e-4f, "clamped");
    }

    [Test]
    public void MinFilterThenSmooth_NeverExceedsLimit()
    {
        var rng = new System.Random(1);
        var limit = Enumerable.Range(0, 300).Select(_ => 9f + (float)rng.NextDouble() * 10f).ToArray();
        var result = TrackGeometry.SmoothClosed(TrackGeometry.MinFilterClosed(limit, 10), 5, 2);
        for (int i = 0; i < limit.Length; i++) Assert.LessOrEqual(result[i], limit[i] + 1e-4f, $"station {i}");
    }

    [Test]
    public void SideClearance_FindsParallelSection()
    {
        // Two parallel straights 40 m apart, joined at the ends.
        var pts = new System.Collections.Generic.List<Vector3>();
        for (int z = 0; z < 200; z += 2) pts.Add(new Vector3(0f, 0f, z));
        for (int z = 200; z > 0; z -= 2) pts.Add(new Vector3(40f, 0f, z));
        var arr = pts.ToArray();
        var rights = TrackGeometry.Tangents(arr).Select(t => TrackGeometry.BankedRight(t, 0f)).ToArray();
        Assert.AreEqual(40f, TrackGeometry.SideClearance(arr, rights, 50, 1f, 2f, 60f), 0.1f, "right of first straight");
        Assert.AreEqual(float.MaxValue, TrackGeometry.SideClearance(arr, rights, 50, -1f, 2f, 60f), "nothing to the left");
    }

    // ---------------- The real circuit ----------------

    static TrackLayout.Data Circuit => TrackLayout.Build(TrackLayout.DefaultCircuit, TrackLayout.Settings.Default);

    [Test]
    public void Circuit_HasExpectedF1Length()
    {
        Assert.AreEqual(2777f, Circuit.length, 15f);
    }

    [Test]
    public void Circuit_BarriersLeaveRoomForCurbsAndRunoff()
    {
        var s = TrackLayout.Settings.Default;
        var d = Circuit;
        Assert.GreaterOrEqual(d.barrierLeft.Min(), s.MinBarrierOffset - 1e-3f);
        Assert.GreaterOrEqual(d.barrierRight.Min(), s.MinBarrierOffset - 1e-3f);
    }

    [Test]
    public void Circuit_BarriersNeverReachAnotherPartOfTheTrack()
    {
        var d = Circuit;
        for (int i = 0; i < d.Count; i++)
        {
            float l = TrackGeometry.SideClearance(d.center, d.right, i, -1f, d.spacing, 60f);
            float r = TrackGeometry.SideClearance(d.center, d.right, i, 1f, d.spacing, 60f);
            if (l < float.MaxValue) Assert.Less(d.barrierLeft[i], l * 0.5f, $"left barrier at station {i}");
            if (r < float.MaxValue) Assert.Less(d.barrierRight[i], r * 0.5f, $"right barrier at station {i}");
        }
    }

    [Test]
    public void Circuit_InsideBarrierStaysInsideCornerRadius()
    {
        var d = Circuit;
        for (int i = 0; i < d.Count; i++)
        {
            float k = d.curvature[i];
            if (Mathf.Abs(k) < 1e-3f) continue;
            float inside = k > 0f ? d.barrierRight[i] : d.barrierLeft[i];
            Assert.Less(inside, 0.75f / Mathf.Abs(k), $"station {i}, radius {1f / Mathf.Abs(k):F0} m");
        }
    }

    [Test]
    public void Circuit_BankingIsGentleAndGradual()
    {
        var d = Circuit;
        for (int i = 0; i < d.Count; i++)
        {
            Assert.LessOrEqual(Mathf.Abs(d.bank[i]), 3f + 1e-3f);
            float change = Mathf.Abs(d.bank[(i + 1) % d.Count] - d.bank[i]);
            Assert.Less(change, 0.25f, $"bank change per station at {i}");
        }
    }

    [Test]
    public void Circuit_HasCurbsInCornersOnly()
    {
        var d = Circuit;
        int curbs = d.curb.Count(c => c);
        Assert.Greater(curbs, d.Count / 10, "corners have curbs");
        Assert.Less(curbs, d.Count, "straights don't");
        int start = TrackGeometry.Closest(d.center, new Vector3(0f, 0f, -20f));
        Assert.IsFalse(d.curb[start], "no curb on the start/finish straight");
    }

    [Test]
    public void Circuit_ElevationChangesSmoothly()
    {
        var d = Circuit;
        for (int i = 0; i < d.Count; i++)
        {
            float grade = Mathf.Abs(d.center[(i + 1) % d.Count].y - d.center[i].y) / d.spacing;
            Assert.Less(grade, 0.02f, $"grade at station {i}");
        }
    }
}
