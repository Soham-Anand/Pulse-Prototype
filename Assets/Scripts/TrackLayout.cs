using UnityEngine;

// Builds the circuit's centre line, banking, curb placement and barrier offsets
// from key points. Pure data: the editor track builder turns it into meshes, and
// edit-mode tests check it.
public static class TrackLayout
{
    // Pulse Grand Prix circuit (~2.78 km):
    // 530 m main pit straight -> T1 heavy-braking right-hander -> T2-T3 flowing Esses ->
    // T4-T5 Parabolica -> 500 m back straight -> T6-T7 Bus-Stop chicane ->
    // T8-T9 technical southern sweeper & Spoon hairpin -> T10-T11 stadium bend.
    public static readonly Vector3[] DefaultCircuit =
    {
        // Main Pit Straight (heading +Z, flat y=0)
        new Vector3(   0.0f, 0.0f, -240.0f),
        new Vector3(   0.0f, 0.0f, -100.0f),
        new Vector3(   0.0f, 0.0f,   40.0f),
        new Vector3(   0.0f, 0.0f,  180.0f),
        new Vector3(   0.0f, 0.0f,  290.0f),
        // T1: Heavy-braking right-hander
        new Vector3(  35.0f, 0.5f,  355.0f),
        new Vector3( 105.0f, 1.2f,  365.0f),
        // T2-T3: Flowing climbing Esses
        new Vector3( 185.0f, 2.2f,  330.0f),
        new Vector3( 265.0f, 3.4f,  345.0f),
        new Vector3( 350.0f, 4.6f,  385.0f),
        new Vector3( 445.0f, 5.5f,  375.0f),
        // T4-T5: Fast sweeping Parabolica
        new Vector3( 525.0f, 5.8f,  320.0f),
        new Vector3( 565.0f, 5.5f,  230.0f),
        // Back Straight (heading -Z, gentle downhill)
        new Vector3( 565.0f, 4.5f,   80.0f),
        new Vector3( 565.0f, 3.2f,  -80.0f),
        new Vector3( 565.0f, 2.2f, -230.0f),
        // T6-T7: Bus-Stop Chicane (right-left)
        new Vector3( 535.0f, 1.8f, -315.0f),
        new Vector3( 465.0f, 1.6f, -345.0f),
        new Vector3( 410.0f, 1.8f, -295.0f),
        new Vector3( 355.0f, 2.2f, -255.0f),
        // T8: Technical infield sweeper
        new Vector3( 285.0f, 2.6f, -290.0f),
        new Vector3( 245.0f, 3.0f, -370.0f),
        new Vector3( 185.0f, 2.8f, -445.0f),
        // T9: Southern Spoon Hairpin
        new Vector3(  90.0f, 2.2f, -475.0f),
        new Vector3(  -5.0f, 1.5f, -455.0f),
        new Vector3( -75.0f, 0.8f, -400.0f),
        // T10-T11: Stadium bend back onto main straight
        new Vector3( -95.0f, 0.3f, -330.0f),
        new Vector3( -55.0f, 0.0f, -285.0f)
    };

    public struct Settings
    {
        public float spacing;              // m between stations
        public float halfWidth;            // asphalt half width (GP width: 15 m total)
        public float curbWidth;
        public float curbMaxRadius;        // curbs where the corner radius is below this
        public int curbExtendStations;     // curbs run this many stations past the corner
        public float bankPerCurvature;     // degrees of bank per 1/m of curvature
        public float maxBankDegrees;
        public float barrierOffset;        // centre to barrier on straights
        public float barrierOutsideExtra;  // extra runoff on the outside of corners
        public float outsideExtraRadius;   // corners tighter than this get the full extra
        public float insideRadiusFraction; // inside barrier never past this fraction of the corner radius
        public float sectionMargin;        // keep barriers this far from the midline to another part of the track

        public static Settings Default => new Settings
        {
            spacing = 2f,
            halfWidth = 7.5f,
            curbWidth = 1.4f,
            curbMaxRadius = 110f,
            curbExtendStations = 8,
            bankPerCurvature = 100f,
            maxBankDegrees = 3f,
            barrierOffset = 18f,
            barrierOutsideExtra = 14f,
            outsideExtraRadius = 65f,
            insideRadiusFraction = 0.7f,
            sectionMargin = 1f
        };

        // Wide, high-banking coastal cliffside stunt track settings ("Pulse Ridge")
        public static Settings CliffStunt => new Settings
        {
            spacing = 2f,
            halfWidth = 8.4f,
            curbWidth = 1.2f,
            curbMaxRadius = 135f,
            curbExtendStations = 10,
            bankPerCurvature = 240f,
            maxBankDegrees = 7.5f,
            barrierOffset = 11.4f,
            barrierOutsideExtra = 3.5f,
            outsideExtraRadius = 75f,
            insideRadiusFraction = 0.75f,
            sectionMargin = 1.5f
        };

        // Tight, flat urban street-circuit settings for "PULSE CITY" (Midnight Neon Pure Street)
        public static Settings PulseCity => new Settings
        {
            spacing = 2f,
            halfWidth = 7.4f,
            curbWidth = 0.8f,
            curbMaxRadius = 95f,
            curbExtendStations = 6,
            bankPerCurvature = 0f,
            maxBankDegrees = 0f,
            barrierOffset = 9.4f,
            barrierOutsideExtra = 1.8f,
            outsideExtraRadius = 55f,
            insideRadiusFraction = 0.80f,
            sectionMargin = 1.5f
        };

        public float MinBarrierOffset => halfWidth + curbWidth + 2f;
    }

    // "PULSE RIDGE" — Coastal Cliffside Stunt Circuit (~3.15 km):
    // Dramatic elevation swings (16 m coastal causeway up to 64 m sky-ridge cliffs),
    // sweeping banked viaducts, canyon plunges, and fast straights built for MEGA JUMPS & BARREL ROLLS.
    public static readonly Vector3[] CliffStuntCircuit =
    {
        // Cliffside Launch Boulevard (heading +Z, y = 28 m above ocean)
        new Vector3(   0.0f, 28.0f, -240.0f),
        new Vector3(   0.0f, 28.0f,  -80.0f),
        new Vector3(   0.0f, 29.0f,   80.0f),
        new Vector3(   0.0f, 32.0f,  230.0f),
        // T1-T2: Sweeping Coastal Viaduct Climb (y = 32 -> 50 m)
        new Vector3(  55.0f, 38.0f,  355.0f),
        new Vector3( 155.0f, 46.0f,  420.0f),
        new Vector3( 285.0f, 54.0f,  430.0f),
        // High-Altitude Sky Ridge Straight (Mega Jump & Barrel Roll zone, y = 58 -> 64 m)
        new Vector3( 430.0f, 60.0f,  405.0f),
        new Vector3( 565.0f, 64.0f,  345.0f),
        new Vector3( 660.0f, 62.0f,  240.0f),
        // T4-T5: Cliff Overlook Sweeper & Canyon Plunge (y = 62 -> 34 m)
        new Vector3( 700.0f, 54.0f,  100.0f),
        new Vector3( 685.0f, 42.0f,  -60.0f),
        new Vector3( 635.0f, 30.0f, -210.0f),
        // T6: Canyon Arch Hairpin & Drop to Coastal Causeway (y = 30 -> 16 m)
        new Vector3( 555.0f, 22.0f, -340.0f),
        new Vector3( 435.0f, 17.0f, -415.0f),
        new Vector3( 295.0f, 16.0f, -430.0f),
        // Coastal Causeway Stunt Straight (y = 16 m, ocean waves right beside the road)
        new Vector3( 145.0f, 16.0f, -425.0f),
        new Vector3(  10.0f, 18.0f, -410.0f),
        // T8-T9: Final Cliffside Climb back onto Launch Boulevard (y = 18 -> 28 m)
        new Vector3( -95.0f, 22.0f, -365.0f),
        new Vector3(-110.0f, 25.5f, -295.0f),
        new Vector3( -55.0f, 27.5f, -260.0f)
    };


    // "PULSE CITY" — Compact Midnight Neon Multi-Road Downtown Street Circuit (~1.15 km):
    // Dense 80 m city-block grid (flat y = 0 on solid city ground) with intersecting avenues,
    // tight 90-deg downtown corners, and fast back-to-back chicane blocks.
    public static readonly Vector3[] PulseCityCircuit =
    {
        // Main Boulevard (X = 0, heading +Z, 280 m straight)
        new Vector3(   0.0f, 0.0f, -130.0f),
        new Vector3(   0.0f, 0.0f,  -50.0f),
        new Vector3(   0.0f, 0.0f,   40.0f),
        new Vector3(   0.0f, 0.0f,  132.0f),
        // T1: Right onto North Crosstown Ave (Z = +160)
        new Vector3(  28.0f, 0.0f,  160.0f),
        new Vector3( 120.0f, 0.0f,  160.0f),
        new Vector3( 212.0f, 0.0f,  160.0f),
        // T2: Right onto East Metro Ave (X = +240)
        new Vector3( 240.0f, 0.0f,  132.0f),
        new Vector3( 240.0f, 0.0f,   75.0f),
        new Vector3( 240.0f, 0.0f,   28.0f),
        // T3-T4: Downtown Plaza S-Jog (Z = 0 -> X = +160)
        new Vector3( 214.0f, 0.0f,    0.0f),
        new Vector3( 186.0f, 0.0f,    0.0f),
        new Vector3( 160.0f, 0.0f,  -28.0f),
        new Vector3( 160.0f, 0.0f,  -85.0f),
        new Vector3( 160.0f, 0.0f, -132.0f),
        // T5: Right onto South Neon Ave (Z = -160) back to Main Boulevard
        new Vector3( 132.0f, 0.0f, -160.0f),
        new Vector3(  80.0f, 0.0f, -160.0f),
        new Vector3(  28.0f, 0.0f, -160.0f)
    };

    // "PULSE WORLD TOUR" — Continuous 3-Biome Mega-Circuit (~3.85 km):
    // Sector 1 (0-33%): Pulse Grand Prix Straight & Esses (y = 0)
    // Sector 2 (33-67%): Pulse Ridge Coastal Cliffs & Stunt Viaduct (y = 24 -> 52 m)
    // Sector 3 (67-100%): Pulse City Midnight Neon Downtown & Chicane (y = 0)
    public static readonly Vector3[] WorldTourCircuit =
    {
        // SECTOR 1: Grand Prix Start/Finish Straight (heading +Z, y = 0)
        new Vector3(   0.0f,  0.0f, -220.0f),
        new Vector3(   0.0f,  0.0f,  -60.0f),
        new Vector3(   0.0f,  0.0f,  100.0f),
        new Vector3(   0.0f,  0.0f,  260.0f),
        // GP Flowing Esses climbing smoothly toward the coastal cliffs
        new Vector3(  60.0f,  4.0f,  360.0f),
        new Vector3( 175.0f, 12.0f,  390.0f),
        new Vector3( 310.0f, 24.0f,  365.0f),
        // SECTOR 2: Pulse Ridge High-Altitude Coastal Cliffs (y = 36 -> 52 m)
        new Vector3( 455.0f, 38.0f,  395.0f),
        new Vector3( 605.0f, 48.0f,  365.0f),
        new Vector3( 725.0f, 52.0f,  260.0f),
        new Vector3( 775.0f, 48.0f,  110.0f),
        new Vector3( 760.0f, 38.0f,  -60.0f),
        new Vector3( 690.0f, 24.0f, -210.0f),
        // SECTOR 3: Plunge into Pulse City Neon Downtown (y = 10 -> 0 m)
        new Vector3( 580.0f,  8.0f, -330.0f),
        new Vector3( 445.0f,  0.0f, -390.0f),
        new Vector3( 300.0f,  0.0f, -390.0f),
        new Vector3( 210.0f,  0.0f, -315.0f),
        new Vector3( 125.0f,  0.0f, -370.0f),
        new Vector3(  20.0f,  0.0f, -395.0f),
        new Vector3( -70.0f,  0.0f, -340.0f),
        new Vector3( -55.0f,  0.0f, -265.0f)
    };

    public class Data
    {
        public Vector3[] center;
        public Vector3[] tangent;     // flat, unit
        public Vector3[] right;       // banked, unit
        public Vector3[] up;          // road surface normal
        public float[] curvature;     // smoothed, 1/m, + = right-hand turn
        public float[] bank;          // degrees, negative = right edge lower
        public bool[] curb;           // curbs on both sides at this station
        public float[] barrierLeft;   // centre to barrier inner face
        public float[] barrierRight;
        public float spacing;
        public float length;
        public int Count => center.Length;
    }

    public static Data Build(Vector3[] keys, Settings s)
    {
        var dense = TrackGeometry.SampleClosedSpline(keys, 200);
        var pts = TrackGeometry.ResampleClosed(dense, s.spacing, out float spacing);
        int n = pts.Length;

        // Smooth elevation so grade changes are gradual.
        var ys = new float[n];
        for (int i = 0; i < n; i++) ys[i] = pts[i].y;
        ys = TrackGeometry.SmoothClosed(ys, 10, 2);
        for (int i = 0; i < n; i++) pts[i].y = ys[i];

        var tan = TrackGeometry.Tangents(pts);
        var curv = TrackGeometry.SmoothClosed(TrackGeometry.SignedCurvature(pts, 5), 5, 2);

        var bank = new float[n];
        for (int i = 0; i < n; i++) bank[i] = TrackGeometry.BankDegrees(curv[i], s.bankPerCurvature, s.maxBankDegrees);
        bank = TrackGeometry.SmoothClosed(bank, 10, 2);

        var right = new Vector3[n];
        var up = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            right[i] = TrackGeometry.BankedRight(tan[i], bank[i]);
            Vector3 t3 = (pts[(i + 1) % n] - pts[(i - 1 + n) % n]).normalized;
            up[i] = Vector3.Cross(t3, right[i]).normalized;
        }

        // Curbs through corners, extended a little before and after.
        var curb = new bool[n];
        float curbK = 1f / s.curbMaxRadius;
        for (int i = 0; i < n; i++)
        {
            if (Mathf.Abs(curv[i]) < curbK) continue;
            for (int j = -s.curbExtendStations; j <= s.curbExtendStations; j++) curb[TrackGeometry.Wrap(i + j, n)] = true;
        }

        return new Data
        {
            center = pts,
            tangent = tan,
            right = right,
            up = up,
            curvature = curv,
            bank = bank,
            curb = curb,
            barrierLeft = BarrierOffsets(pts, right, curv, -1f, spacing, s),
            barrierRight = BarrierOffsets(pts, right, curv, 1f, spacing, s),
            spacing = spacing,
            length = spacing * n
        };
    }

    // Centre-to-barrier distance per station for one side (-1 left, +1 right).
    // Starts from the desired runoff, then limits it by the corner radius (inside) and by
    // half the distance to any other part of the track, and smooths without exceeding a limit.
    public static float[] BarrierOffsets(Vector3[] pts, Vector3[] right, float[] curv, float side, float spacing, Settings s)
    {
        int n = pts.Length;
        var limit = new float[n];
        for (int i = 0; i < n; i++)
        {
            float k = curv[i];
            float outside = Mathf.Clamp01(-side * k * s.outsideExtraRadius);
            float desired = s.barrierOffset + s.barrierOutsideExtra * outside;

            float lim = desired;
            if (side * k > 1e-4f) lim = Mathf.Min(lim, s.insideRadiusFraction / Mathf.Abs(k));

            float clearance = TrackGeometry.SideClearance(pts, right, i, side, spacing, 60f);
            if (clearance < float.MaxValue) lim = Mathf.Min(lim, clearance * 0.5f - s.sectionMargin);

            limit[i] = Mathf.Max(lim, s.MinBarrierOffset);
        }
        // A moving average of a running minimum never exceeds the original limit,
        // as long as the averaging window fits inside the minimum window.
        var minned = TrackGeometry.MinFilterClosed(limit, 10);
        return TrackGeometry.SmoothClosed(minned, 5, 2);
    }

    // Lowest point of the track surface across the full width, for placing the ground.
    public static float LowestSurface(Data d)
    {
        float low = float.MaxValue;
        for (int i = 0; i < d.Count; i++)
        {
            float edge = Mathf.Max(d.barrierLeft[i], d.barrierRight[i]);
            low = Mathf.Min(low, d.center[i].y - Mathf.Abs(d.right[i].y) * edge - 0.02f * edge);
        }
        return low;
    }
}
