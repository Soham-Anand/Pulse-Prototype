using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pulse > Rebuild Grand Prix Circuit & Setup Car  /  Pulse > Rebuild Track
//
// Builds a polished European Pulse Grand Prix Grand Prix circuit from scratch with
// high-res PBR procedural textures (albedo, normal, metallic/smoothness),
// apex-hugging rubbered racing line, tapered kerbs + green astroturf verges,
// Pulse abrasive runoff aprons + raked gravel traps, profiled concrete barriers
// with corner tyre walls + angled wire catch fencing, open-truss start/finish
// gantry with glowing starting lights, architectural pit complex + race control
// tower, grandstands with stair aisles & canopies, numbered braking boards
// (150/100/50), sculpted hillside terrain, tree lines, and golden-hour lighting.
public static class TrackBuilder
{
    const string GeneratedFolder = "Assets/Track/Generated";
    const string MaterialsFolder = "Assets/Track/Materials";
    const string TexturesFolder = "Assets/Track/Textures";
    const string RootName = "Track";

    const int BarrierChunk = 32;
    const float CurbHeight = 0.055f;
    const float CurbRampWidth = 0.35f;
    const float AstroturfWidth = 1.15f;
    const float BarrierHeight = 1.05f;
    const float BarrierThickness = 0.65f;
    const float RunoffFall = 0.02f;
    const float GravelMinWidth = 10.5f;
    const float ApronWidth = 3.5f;

    static readonly string[] LegacyRoots =
    {
        RootName, "WallLowX", "WallHighX", "WallLowZ", "WallHighZ",
        "Ground", "InfieldGround", "StartFinishMark"
    };

    static readonly Vector3 StartLineNear = new Vector3(0f, 0f, -20f);
    static readonly Vector3 SpawnNear = new Vector3(0f, 0f, -45f);

    [MenuItem("Pulse/Rebuild Grand Prix Circuit & Setup Car", priority = 0)]
    public static void RebuildAll()
    {
        PulseCarSetup.Apply();
        Rebuild();
    }

    [MenuItem("Pulse/Rebuild Track", priority = 1)]
    public static void Rebuild()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var s = TrackLayout.Settings.Default;
        var d = TrackLayout.Build(TrackLayout.DefaultCircuit, s);
        float groundY = TrackLayout.LowestSurface(d) - 0.35f;

        Undo.SetCurrentGroupName("Rebuild Grand Prix Circuit");
        int undoGroup = Undo.GetCurrentGroup();
        var report = new StringBuilder("Pulse > Rebuild Track (Pulse Grand Prix Circuit)\n");

        foreach (var root in scene.GetRootGameObjects())
        {
            if (!LegacyRoots.Contains(root.name)) continue;
            report.AppendLine($"Removed old object: {root.name}");
            Undo.DestroyObjectImmediate(root);
        }

        // --- 1. Generate PBR procedural textures & materials ---
        PulseAssets.AsphaltTextures(TexturesFolder, out var asphaltTex, out var asphaltN, out var asphaltMS);
        PulseAssets.CurbTextures(TexturesFolder, out var curbTex, out var curbN);
        PulseAssets.GravelTextures(TexturesFolder, out var gravelTex, out var gravelN);
        PulseAssets.GrassTextures(TexturesFolder, out var grassTex, out var grassN);
        PulseAssets.BarrierTextures(TexturesFolder, out var barrierTex, out var barrierN);
        PulseAssets.ConcreteTextures(TexturesFolder, out var concreteTex, out var concreteN);
        PulseAssets.TyreWallTextures(TexturesFolder, out var tyreTex, out var tyreN);

        var astroTex = PulseAssets.AstroturfTexture($"{TexturesFolder}/PulseAstroturf.png");
        var abrasiveTex = PulseAssets.AbrasiveRunoffTexture($"{TexturesFolder}/PulseAbrasiveRunoff.png");
        var fenceTex = PulseAssets.CatchFenceTexture($"{TexturesFolder}/PulseCatchFence.png");
        var bannerTex = PulseAssets.SponsorBannerTexture($"{TexturesFolder}/PulseSponsorBanner.png");
        var checkTex = PulseAssets.CheckeredTexture($"{TexturesFolder}/PulseCheckered.png");
        var lineRubberTex = PulseAssets.RacingLineTexture($"{TexturesFolder}/PulseRacingLine.png");
        var board150Tex = PulseAssets.BrakingBoardTexture($"{TexturesFolder}/PulseBoard150.png", "150");
        var board100Tex = PulseAssets.BrakingBoardTexture($"{TexturesFolder}/PulseBoard100.png", "100");
        var board50Tex = PulseAssets.BrakingBoardTexture($"{TexturesFolder}/PulseBoard50.png", "50");

        var roadMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseRoad.mat", Color.white, 1.0f, asphaltTex, 0f, asphaltN, 0.85f, asphaltMS);
        var pitAsphaltMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulsePitAsphalt.mat", new Color(0.88f, 0.88f, 0.90f), 0.24f, asphaltTex, 0f, asphaltN, 0.7f);
        var rubberLineMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseRacingLine.mat", Color.white, 0.42f, lineRubberTex, transparent: true);
        var curbMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCurb.mat", Color.white, 0.34f, curbTex, 0f, curbN, 1.25f);
        var astroMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseAstroturf.mat", Color.white, 0.10f, astroTex);
        var apronMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseApron.mat", Color.white, 0.22f, abrasiveTex, 0f, asphaltN, 0.8f);
        var gravelMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseGravel.mat", Color.white, 0.06f, gravelTex, 0f, gravelN, 1.65f);
        var grassMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseGrass.mat", Color.white, 0.08f, grassTex, 0f, grassN, 0.95f);
        var barrierMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseBarrier.mat", Color.white, 0.22f, barrierTex, 0f, barrierN, 1.3f);
        var tyreWallMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseTyreWall.mat", Color.white, 0.16f, tyreTex, 0f, tyreN, 1.6f);
        var fenceMeshMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCatchFence.mat", Color.white, 0.40f, fenceTex, 0.55f, alphaClip: true, cutoff: 0.35f, doubleSided: true);
        var bannerMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseSponsorBanner.mat", Color.white, 0.36f, bannerTex);
        var lineMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseLines.mat", new Color(0.92f, 0.92f, 0.90f), 0.24f);
        var yellowLineMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseYellowLines.mat", new Color(0.92f, 0.76f, 0.14f), 0.26f);
        var checkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCheckered.mat", Color.white, 0.28f, checkTex);
        var concreteMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseConcrete.mat", Color.white, 0.18f, concreteTex, 0f, concreteN, 1.0f);
        var steelMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseSteel.mat", new Color(0.20f, 0.22f, 0.25f), 0.58f, null, 0.80f);
        var darkCarbonMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseDarkCarbon.mat", new Color(0.08f, 0.09f, 0.10f), 0.45f, null, 0.25f);
        var glassMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseGlass.mat", new Color(0.09f, 0.15f, 0.22f), 0.92f, null, 0.35f);
        var garageDarkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseGarageInterior.mat", new Color(0.06f, 0.065f, 0.08f), 0.15f);
        var redAccentMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseRedAccent.mat", new Color(0.78f, 0.10f, 0.10f), 0.45f);
        var seatNavyMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseSeats.mat", new Color(0.13f, 0.22f, 0.38f), 0.28f);
        var seatRedMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseSeatsRed.mat", new Color(0.68f, 0.14f, 0.13f), 0.28f);
        var board150Mat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseBoard150.mat", Color.white, 0.30f, board150Tex);
        var board100Mat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseBoard100.mat", Color.white, 0.30f, board100Tex);
        var board50Mat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseBoard50.mat", Color.white, 0.30f, board50Tex);
        var emissiveRedMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseLightRed.mat", new Color(0.9f, 0.1f, 0.1f), 0.6f, emission: new Color(2.4f, 0.16f, 0.12f));
        var emissiveGreenMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseLightGreen.mat", new Color(0.1f, 0.85f, 0.25f), 0.5f, emission: new Color(0.25f, 1.9f, 0.45f));
        var emissiveWarmMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseLightWarm.mat", new Color(1f, 0.96f, 0.85f), 0.5f, emission: new Color(1.8f, 1.65f, 1.35f));
        var trunkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseTreeTrunk.mat", new Color(0.28f, 0.21f, 0.15f), 0.08f);
        var foliageMatA = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseFoliagePine.mat", new Color(0.14f, 0.25f, 0.12f), 0.08f);
        var foliageMatB = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseFoliageOak.mat", new Color(0.21f, 0.31f, 0.13f), 0.10f);

        var barrierPhys = PulseAssets.PhysicsMaterial("Assets/Physics", VehiclePhysicsMaterials.CreateBarrier());

        var track = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(track, "Rebuild Grand Prix Circuit");
        var generated = new HashSet<string>();

        // --- 2. Main GP Road Asphalt ---
        var road = new MeshBuilder("Pulse_Road");
        for (int i = 0; i < d.Count; i++)
        {
            int j = (i + 1) % d.Count;
            float v0 = i * d.spacing / 14f, v1 = (i + 1) * d.spacing / 14f;
            road.Quad(P(d, i, -s.halfWidth), P(d, j, -s.halfWidth), P(d, i, s.halfWidth), P(d, j, s.halfWidth),
                d.up[i], 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));
        }
        var roadGo = Make(track, "Road", road, roadMat, generated, collider: true);
        AddSurface(roadGo, "Asphalt", 1f, 0.012f);

        // --- 3. Dynamic Apex-Hugging Rubbered Racing Line Overlay (visual only) ---
        var rubber = new MeshBuilder("Pulse_RacingLine");
        var lineOffset = new float[d.Count];
        for (int i = 0; i < d.Count; i++)
        {
            // Pulls toward inside apex proportional to smoothed curvature (right turn = +k => +right)
            lineOffset[i] = Mathf.Clamp(d.curvature[i] * 210f, -s.halfWidth + 2.6f, s.halfWidth - 2.6f);
        }
        lineOffset = TrackGeometry.SmoothClosed(lineOffset, 12, 2);
        const float grooveHalfW = 2.15f;
        for (int i = 0; i < d.Count; i++)
        {
            int j = (i + 1) % d.Count;
            float v0 = i * d.spacing / 10f, v1 = (i + 1) * d.spacing / 10f;
            float li0 = Mathf.Clamp(lineOffset[i] - grooveHalfW, -s.halfWidth + 0.45f, s.halfWidth - 0.45f);
            float ri0 = Mathf.Clamp(lineOffset[i] + grooveHalfW, -s.halfWidth + 0.45f, s.halfWidth - 0.45f);
            float li1 = Mathf.Clamp(lineOffset[j] - grooveHalfW, -s.halfWidth + 0.45f, s.halfWidth - 0.45f);
            float ri1 = Mathf.Clamp(lineOffset[j] + grooveHalfW, -s.halfWidth + 0.45f, s.halfWidth - 0.45f);
            rubber.Quad(P(d, i, li0, 0.004f), P(d, j, li1, 0.004f), P(d, i, ri0, 0.004f), P(d, j, ri1, 0.004f),
                d.up[i], 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));
        }
        Make(track, "RacingLineRubber", rubber, rubberLineMat, generated, collider: false, castShadows: false);

        // --- 4. Track Limits, Starting Grid, Pit Exit Line & Checkered Band ---
        int startIndex = TrackGeometry.Closest(d.center, StartLineNear);
        var lines = new MeshBuilder("Pulse_RoadMarkings");
        var yellowLines = new MeshBuilder("Pulse_YellowMarkings");

        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < d.Count; i++)
            {
                int j = (i + 1) % d.Count;
                float a = side * (s.halfWidth - 0.34f), b = side * (s.halfWidth - 0.14f);
                lines.Quad(P(d, i, Mathf.Min(a, b), 0.007f), P(d, j, Mathf.Min(a, b), 0.007f),
                           P(d, i, Mathf.Max(a, b), 0.007f), P(d, j, Mathf.Max(a, b), 0.007f), d.up[i], 0);
            }
        }
        // Crisp white Pulse timing line 1.6 m ahead of the checkered band
        {
            int ti = TrackGeometry.Wrap(startIndex + 1, d.Count);
            Vector3 f = d.tangent[ti] * 0.16f;
            lines.Quad(P(d, ti, -s.halfWidth + 0.35f, 0.008f) - f, P(d, ti, -s.halfWidth + 0.35f, 0.008f) + f,
                       P(d, ti, s.halfWidth - 0.35f, 0.008f) - f, P(d, ti, s.halfWidth - 0.35f, 0.008f) + f, d.up[ti], 0);
        }
        // 10 staggered Pulse starting grid boxes with yellow front-wheel alignment lines
        for (int slot = 0; slot < 10; slot++)
        {
            int backStations = 8 + slot * 4;
            int idx = TrackGeometry.Wrap(startIndex - backStations, d.Count);
            Vector3 f = d.tangent[idx];
            Vector3 r = d.right[idx];
            Vector3 u = d.up[idx];
            float lat = (slot % 2 == 0) ? -2.7f : 2.7f;
            Vector3 c = d.center[idx] + r * lat + u * 0.008f;
            float bw = 1.35f, thick = 0.14f, sideLen = 1.9f;
            lines.Quad(c - r * bw, c - r * bw + f * thick, c + r * bw, c + r * bw + f * thick, u, 0);
            lines.Quad(c - r * bw - f * sideLen, c - r * bw, c - r * (bw - thick) - f * sideLen, c - r * (bw - thick), u, 0);
            lines.Quad(c + r * (bw - thick) - f * sideLen, c + r * (bw - thick), c + r * bw - f * sideLen, c + r * bw, u, 0);
            // Yellow side wheel-alignment tick (just like Pulse grid boxes)
            float tickSide = (slot % 2 == 0) ? -1f : 1f;
            Vector3 tc = c + r * (tickSide * (bw + 0.35f)) - f * 0.35f;
            yellowLines.Quad(tc - r * 0.25f, tc - r * 0.25f + f * 0.12f, tc + r * 0.25f, tc + r * 0.25f + f * 0.12f, u, 0);
        }
        // Pit-exit white blend line on right edge after the start/finish line
        for (int k = 15; k < 65; k++)
        {
            int i = TrackGeometry.Wrap(startIndex + k, d.Count);
            int j = TrackGeometry.Wrap(i + 1, d.Count);
            float t0 = (k - 15) / 50f;
            float t1 = (k - 14) / 50f;
            float lat0 = Mathf.Lerp(s.halfWidth - 0.6f, s.halfWidth - 2.2f, Mathf.Sin(t0 * Mathf.PI * 0.5f));
            float lat1 = Mathf.Lerp(s.halfWidth - 0.6f, s.halfWidth - 2.2f, Mathf.Sin(t1 * Mathf.PI * 0.5f));
            lines.Quad(P(d, i, lat0 - 0.08f, 0.007f), P(d, j, lat1 - 0.08f, 0.007f),
                       P(d, i, lat0 + 0.08f, 0.007f), P(d, j, lat1 + 0.08f, 0.007f), d.up[i], 0);
        }
        Make(track, "RoadMarkings", lines, lineMat, generated, collider: false, castShadows: false);
        Make(track, "YellowMarkings", yellowLines, yellowLineMat, generated, collider: false, castShadows: false);

        // Checkered Start/Finish Band
        var check = new MeshBuilder("Pulse_StartFinishBand");
        {
            int i = startIndex;
            Vector3 f = d.tangent[i] * 1.15f;
            check.Quad(P(d, i, -s.halfWidth + 0.34f, 0.009f) - f, P(d, i, -s.halfWidth + 0.34f, 0.009f) + f,
                       P(d, i, s.halfWidth - 0.34f, 0.009f) - f, P(d, i, s.halfWidth - 0.34f, 0.009f) + f,
                       d.up[i], 0, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(3f, 0f), new Vector2(3f, 1f));
        }
        Make(track, "StartFinishBand", check, checkMat, generated, collider: false, castShadows: false);

        // --- 5. Tapered Pulse Red/White Kerbs + Green Astroturf Verge ---
        var curbs = new MeshBuilder("Pulse_Curbs");
        var astroturf = new MeshBuilder("Pulse_AstroturfVerge");
        int curbStations = 0;
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < d.Count; i++)
            {
                if (!d.curb[i]) continue;
                int prev = (i - 1 + d.Count) % d.Count;
                int j = (i + 1) % d.Count;
                int next2 = (i + 2) % d.Count;
                if (side > 0f) curbStations++;

                float h0 = d.curb[prev] ? CurbHeight : 0.005f;
                float h1 = d.curb[next2] ? CurbHeight : 0.005f;

                float inner = side * s.halfWidth;
                float ramp = side * (s.halfWidth + CurbRampWidth);
                float outer = side * (s.halfWidth + s.curbWidth);
                float v0 = i * d.spacing / 2.2f, v1 = (i + 1) * d.spacing / 2.2f;

                // Inner sloped lip
                QuadAcrossVarH(curbs, d, i, j, inner, 0f, 0f, ramp, h0, h1, v0, v1, 0f, 0.3f);
                // Top slightly crowned surface
                QuadAcrossVarH(curbs, d, i, j, ramp, h0, h1, outer, h0 * 0.88f, h1 * 0.88f, v0, v1, 0.3f, 0.92f);
                // Outer bevel down to runoff
                Vector3 n = d.right[i] * side;
                curbs.Quad(P(d, i, outer, h0 * 0.88f), P(d, j, outer, h1 * 0.88f), P(d, i, outer, 0f), P(d, j, outer, 0f), n, 0,
                    new Vector2(0.92f, v0), new Vector2(0.92f, v1), new Vector2(1f, v0), new Vector2(1f, v1));

                // Green Pulse Astroturf verge right outside the kerb (follows exact runoff plane to prevent Z-fighting)
                Vector3 rStartI = RunoffStart(d, s, i, side, true), rStartJ = RunoffStart(d, s, j, side, true);
                Vector3 rEndI = RunoffEnd(d, s, i, side), rEndJ = RunoffEnd(d, s, j, side);
                float rwi = Vector3.Distance(rStartI, rEndI), rwj = Vector3.Distance(rStartJ, rEndJ);
                Vector3 aOutI = Vector3.Lerp(rStartI, rEndI, Mathf.Clamp01(AstroturfWidth / Mathf.Max(0.1f, rwi)));
                Vector3 aOutJ = Vector3.Lerp(rStartJ, rEndJ, Mathf.Clamp01(AstroturfWidth / Mathf.Max(0.1f, rwj)));
                Vector3 liftA = Vector3.up * 0.012f;
                astroturf.Quad(rStartI + liftA, rStartJ + liftA, aOutI + liftA, aOutJ + liftA, Vector3.up, 0,
                    new Vector2(0f, v0 * 0.5f), new Vector2(0f, v1 * 0.5f), new Vector2(1f, v0 * 0.5f), new Vector2(1f, v1 * 0.5f));
            }
        }
        if (curbs.QuadCount > 0)
        {
            var curbGo = Make(track, "Curbs", curbs, curbMat, generated, collider: true);
            AddSurface(curbGo, "Curb", 0.92f, 0.016f);
        }
        if (astroturf.QuadCount > 0)
            Make(track, "AstroturfVerge", astroturf, astroMat, generated, collider: false, castShadows: false);

        // --- 6. Runoff: Pulse Blue/Red Abrasive Apron + Concrete Edging + Raked Gravel + Turf ---
        var grassRunoff = new MeshBuilder("Pulse_RunoffGrass");
        var apronRunoff = new MeshBuilder("Pulse_RunoffApron");
        var gravelRunoff = new MeshBuilder("Pulse_RunoffGravel");
        var gravelEdging = new MeshBuilder("Pulse_GravelEdging");

        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < d.Count; i++)
            {
                int j = (i + 1) % d.Count;
                Vector3 ai = RunoffStart(d, s, i, side, d.curb[i]), aj = RunoffStart(d, s, j, side, d.curb[i]);
                Vector3 bi = RunoffEnd(d, s, i, side), bj = RunoffEnd(d, s, j, side);
                float wi = Vector3.Distance(ai, bi), wj = Vector3.Distance(aj, bj);
                float v0 = i * d.spacing / 6f, v1 = (i + 1) * d.spacing / 6f;

                bool isOutsideCorner = (side * d.curvature[i] < -0.004f) && wi > GravelMinWidth && wj > GravelMinWidth;
                if (isOutsideCorner)
                {
                    float ti = Mathf.Clamp01(ApronWidth / wi), tj = Mathf.Clamp01(ApronWidth / wj);
                    Vector3 mi = Vector3.Lerp(ai, bi, ti), mj = Vector3.Lerp(aj, bj, tj);
                    apronRunoff.Quad(ai, aj, mi, mj, Vector3.up, 0,
                        new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));

                    // Thin concrete border strip between paved apron and gravel trap
                    Vector3 outDirI = (bi - ai).normalized;
                    Vector3 outDirJ = (bj - aj).normalized;
                    gravelEdging.Quad(mi + Vector3.up * 0.015f, mj + Vector3.up * 0.015f,
                        mi + outDirI * 0.25f + Vector3.up * 0.015f, mj + outDirJ * 0.25f + Vector3.up * 0.015f, Vector3.up, 0);

                    float gi = Vector3.Distance(mi, bi) / 3.8f, gj = Vector3.Distance(mj, bj) / 3.8f;
                    gravelRunoff.Quad(mi, mj, bi, bj, Vector3.up, 0,
                        new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(gi, v0), new Vector2(gj, v1));
                }
                else
                {
                    grassRunoff.Quad(ai, aj, bi, bj, Vector3.up, 0,
                        new Vector2(0f, v0 * 0.65f), new Vector2(0f, v1 * 0.65f), new Vector2(wi / 9f, v0 * 0.65f), new Vector2(wj / 9f, v1 * 0.65f));
                }
            }
        }
        if (grassRunoff.QuadCount > 0)
        {
            var gGo = Make(track, "RunoffGrass", grassRunoff, grassMat, generated, collider: true);
            AddSurface(gGo, "Grass", 0.55f, 0.08f);
        }
        if (apronRunoff.QuadCount > 0)
        {
            var aGo = Make(track, "RunoffApron", apronRunoff, apronMat, generated, collider: true);
            AddSurface(aGo, "Asphalt", 0.92f, 0.015f);
        }
        if (gravelRunoff.QuadCount > 0)
        {
            var grGo = Make(track, "RunoffGravel", gravelRunoff, gravelMat, generated, collider: true);
            AddSurface(grGo, "Gravel", 0.42f, 0.18f);
        }
        if (gravelEdging.QuadCount > 0)
            Make(track, "GravelEdging", gravelEdging, concreteMat, generated, collider: false, castShadows: false);

        // --- 7. Profiled Pulse Barriers + Corner Tyre Walls + Angled Debris Catch Fence + Banners ---
        var barriers = new GameObject("Barriers");
        barriers.transform.SetParent(track.transform, false);
        var fencePosts = new MeshBuilder("Pulse_CatchFencePosts");
        var fenceMesh = new MeshBuilder("Pulse_CatchFenceMesh");
        var tyreWalls = new MeshBuilder("Pulse_TyreWalls");
        var banners = new MeshBuilder("Pulse_SponsorBanners");

        foreach (float side in new[] { -1f, 1f })
        {
            string sideName = side < 0f ? "L" : "R";
            for (int c = 0, chunk = 0; c < d.Count; c += BarrierChunk, chunk++)
            {
                var mb = new MeshBuilder($"Pulse_Barrier_{sideName}_{chunk:00}");
                int end = Mathf.Min(c + BarrierChunk, d.Count);
                for (int i = c; i < end; i++)
                {
                    int j = (i + 1) % d.Count;
                    BarrierSegment(mb, d, s, i, j, side, groundY);

                    Vector3 rI = FlatRight(d, i);
                    Vector3 rJ = FlatRight(d, j);
                    Vector3 outI = rI * side;
                    Vector3 outJ = rJ * side;
                    Vector3 baseI = RunoffEnd(d, s, i, side);
                    Vector3 baseJ = RunoffEnd(d, s, j, side);

                    // Catch-fence posts every 3 stations (6 m) with 45-degree inward cantilever top arm
                    if (i % 3 == 0)
                    {
                        Vector3 postBase = baseI + outI * (BarrierThickness * 0.5f) + Vector3.up * BarrierHeight;
                        AddBox(fencePosts, postBase + Vector3.up * 1.35f, d.tangent[i], rI, Vector3.up, 0.08f, 2.7f, 0.08f);
                        // Angled inward top cantilever overhang
                        Vector3 topStart = postBase + Vector3.up * 2.65f;
                        Vector3 overhangDir = (-outI + Vector3.up * 0.75f).normalized;
                        Vector3 overhangRight = Vector3.Cross(d.tangent[i], overhangDir).normalized;
                        AddBox(fencePosts, topStart + overhangDir * 0.42f, d.tangent[i], overhangRight, overhangDir, 0.07f, 0.85f, 0.07f);
                    }

                    // Continuous transparent wire diamond-mesh catch fence panel
                    float fv0 = i * d.spacing / 3.5f, fv1 = (i + 1) * d.spacing / 3.5f;
                    Vector3 fmBotI = baseI + outI * (BarrierThickness * 0.46f) + Vector3.up * (BarrierHeight + 0.05f);
                    Vector3 fmBotJ = baseJ + outJ * (BarrierThickness * 0.46f) + Vector3.up * (BarrierHeight + 0.05f);
                    Vector3 fmTopI = fmBotI + Vector3.up * 2.55f;
                    Vector3 fmTopJ = fmBotJ + Vector3.up * 2.55f;
                    fenceMesh.Quad(fmBotI, fmTopI, fmBotJ, fmTopJ, -outI, 0,
                        new Vector2(fv0, 0f), new Vector2(fv0, 1f), new Vector2(fv1, 0f), new Vector2(fv1, 1f));

                    // Stacked black tyre impact barrier flush against outer corner barriers
                    bool tightOutside = (side * d.curvature[i] < -0.007f);
                    if (tightOutside)
                    {
                        float tv0 = i * d.spacing / 2.4f, tv1 = (i + 1) * d.spacing / 2.4f;
                        Vector3 tFrontI = baseI - outI * 0.65f;
                        Vector3 tFrontJ = baseJ - outJ * 0.65f;
                        Vector3 tBackI = baseI - outI * 0.02f;
                        Vector3 tBackJ = baseJ - outJ * 0.02f;
                        float th = 0.96f;
                        // Front face facing track
                        tyreWalls.Quad(tFrontI, tFrontI + Vector3.up * th, tFrontJ, tFrontJ + Vector3.up * th, -outI, 0,
                            new Vector2(tv0, 0f), new Vector2(tv0, 1f), new Vector2(tv1, 0f), new Vector2(tv1, 1f));
                        // Top face
                        tyreWalls.Quad(tFrontI + Vector3.up * th, tBackI + Vector3.up * th, tFrontJ + Vector3.up * th, tBackJ + Vector3.up * th, Vector3.up, 0,
                            new Vector2(tv0, 0f), new Vector2(tv0, 0.4f), new Vector2(tv1, 0f), new Vector2(tv1, 0.4f));
                    }
                    else if (Mathf.Abs(d.curvature[i]) < 0.004f && ((i / 18) % 2 == 0))
                    {
                        // Motorsport perimeter advertising banners along straights
                        float bu0 = (i % 18) / 6f;
                        float bu1 = ((i % 18) + 1) / 6f;
                        Vector3 bBotI = baseI - outI * 0.04f + Vector3.up * 0.14f;
                        Vector3 bBotJ = baseJ - outJ * 0.04f + Vector3.up * 0.14f;
                        Vector3 bTopI = bBotI + Vector3.up * 0.86f;
                        Vector3 bTopJ = bBotJ + Vector3.up * 0.86f;
                        if (side < 0f)
                        {
                            banners.Quad(bBotI, bTopI, bBotJ, bTopJ, -outI, 0,
                                new Vector2(bu0, 0f), new Vector2(bu0, 1f), new Vector2(bu1, 0f), new Vector2(bu1, 1f));
                        }
                        else
                        {
                            banners.Quad(bBotJ, bTopJ, bBotI, bTopI, -outI, 0,
                                new Vector2(bu0, 0f), new Vector2(bu0, 1f), new Vector2(bu1, 0f), new Vector2(bu1, 1f));
                        }
                    }
                }
                var go = Make(barriers, mb.Name, mb, barrierMat, generated, collider: true);
                go.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
            }
        }
        Make(barriers, "CatchFencePosts", fencePosts, steelMat, generated, collider: false);
        Make(barriers, "CatchFenceMesh", fenceMesh, fenceMeshMat, generated, collider: false, castShadows: false);
        if (tyreWalls.QuadCount > 0)
            Make(barriers, "CornerTyreWalls", tyreWalls, tyreWallMat, generated, collider: false);
        if (banners.QuadCount > 0)
            Make(barriers, "SponsorBanners", banners, bannerMat, generated, collider: false, castShadows: false);

        // --- 8. Architectural Trackside Scenery (Gantry, Pit Complex, Grandstands, Boards, Marshals) ---
        BuildScenery(track, d, s, startIndex, generated,
            steelMat, darkCarbonMat, redAccentMat, concreteMat, glassMat, garageDarkMat,
            pitAsphaltMat, seatNavyMat, seatRedMat,
            board150Mat, board100Mat, board50Mat,
            emissiveRedMat, emissiveGreenMat, emissiveWarmMat);

        // --- 9. Sculpted Surrounding Hillside Terrain & European Circuit Tree Lines ---
        BuildSculptedTerrainAndTrees(track, d, groundY, generated, grassMat, trunkMat, foliageMatA, foliageMatB);

        // --- 10. Golden-Hour Daylight & Atmospheric Horizon Fog ---
        ConfigureAtmosphere(scene);

        // --- 11. Path Data ---
        var path = track.AddComponent<TrackPath>();
        path.center = d.center;
        path.right = d.right;
        path.curvature = d.curvature;
        path.barrierLeft = d.barrierLeft;
        path.barrierRight = d.barrierRight;
        path.halfWidth = s.halfWidth;
        path.curbWidth = s.curbWidth;
        path.spacing = d.spacing;
        path.length = d.length;
        path.startIndex = startIndex;

        // --- 12. Start/Finish Gate, Spawn Point & RaceManager/HUD Wiring ---
        PlaceStartFinish(scene, d, s, startIndex, report);
        PlaceSpawn(scene, d, TrackGeometry.Closest(d.center, SpawnNear), report);

        RemoveStaleMeshes(generated);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        float minBarrier = Mathf.Min(d.barrierLeft.Min(), d.barrierRight.Min());
        report.AppendLine($"Built Pulse Grand Prix circuit: {d.length:F0} m ({d.length / 1000f:F2} km), {d.Count} stations every {d.spacing:F2} m, {s.halfWidth * 2f:F0} m wide asphalt.");
        report.AppendLine($"Banking up to {d.bank.Max(Mathf.Abs):Pulse} deg, kerbs on {curbStations * d.spacing:F0} m, barriers {minBarrier:Pulse}-{Mathf.Max(d.barrierLeft.Max(), d.barrierRight.Max()):Pulse} m from centre.");
        report.AppendLine($"Sculpted hillside terrain around y {groundY:F2} + European tree lines + PBR normal/roughness maps.");
        Debug.Log(report.ToString());

        string validation = TrackValidator.Validate();
        PulseAssets.WriteReport("PulseTrackReport.txt", report + "\n" + validation);
    }

    // -------------------------------------------------------------------------
    // Architectural Scenery: Gantry, Pit Complex, Grandstands, Braking Boards, Pulse Panels
    // -------------------------------------------------------------------------
    static void BuildScenery(
        GameObject track, TrackLayout.Data d, TrackLayout.Settings s, int startIndex, HashSet<string> generated,
        Material steelMat, Material darkCarbonMat, Material redMat, Material concreteMat, Material glassMat, Material garageDarkMat,
        Material pitAsphaltMat, Material seatNavyMat, Material seatRedMat,
        Material board150Mat, Material board100Mat, Material board50Mat,
        Material emissiveRedMat, Material emissiveGreenMat, Material emissiveWarmMat)
    {
        var scenery = new GameObject("Scenery");
        scenery.transform.SetParent(track.transform, false);

        var steel = new MeshBuilder("Pulse_ScenerySteel");
        var carbon = new MeshBuilder("Pulse_SceneryCarbon");
        var accents = new MeshBuilder("Pulse_SceneryRedAccents");
        var concrete = new MeshBuilder("Pulse_SceneryConcrete");
        var glass = new MeshBuilder("Pulse_SceneryGlass");
        var garageDark = new MeshBuilder("Pulse_GarageInteriors");
        var pitAsphalt = new MeshBuilder("Pulse_PitLaneAsphalt");
        var seatsNavy = new MeshBuilder("Pulse_ScenerySeatsNavy");
        var seatsRed = new MeshBuilder("Pulse_ScenerySeatsRed");
        var boards150 = new MeshBuilder("Pulse_BrakingBoards150");
        var boards100 = new MeshBuilder("Pulse_BrakingBoards100");
        var boards50 = new MeshBuilder("Pulse_BrakingBoards50");
        var lightsRed = new MeshBuilder("Pulse_StartLightsRed");
        var lightsGreen = new MeshBuilder("Pulse_MarshalLightsGreen");
        var lightsWarm = new MeshBuilder("Pulse_GarageLightsWarm");

        // --- A. Open-Truss Start/Finish Gantry & 5 Hooded Pulse Starting Light Pods ---
        {
            Vector3 c = d.center[startIndex];
            Vector3 f = d.tangent[startIndex];
            Vector3 r = FlatRight(d, startIndex);
            float spanL = d.barrierLeft[startIndex] + 2.6f;
            float spanR = d.barrierRight[startIndex] + 2.6f;
            float beamH = 7.2f;
            float totalW = spanL + spanR + 2.2f;
            Vector3 mid = c + r * ((spanR - spanL) * 0.5f);

            // Twin open lattice support towers (4 corner legs + horizontal rungs each)
            foreach (float towerOff in new[] { -spanL, spanR })
            {
                Vector3 tBase = c + r * towerOff;
                AddBox(concrete, tBase + Vector3.up * 0.5f, f, r, Vector3.up, 2.2f, 1.0f, 2.2f);
                foreach (float ox in new[] { -0.65f, 0.65f })
                    foreach (float oz in new[] { -0.65f, 0.65f })
                        AddBox(steel, tBase + r * ox + f * oz + Vector3.up * (beamH * 0.5f + 0.4f), f, r, Vector3.up, 0.16f, beamH + 0.8f, 0.16f);
                for (float y = 1.6f; y <= beamH; y += 1.4f)
                {
                    AddBox(steel, tBase + Vector3.up * y + f * 0.65f, f, r, Vector3.up, 1.35f, 0.10f, 0.10f);
                    AddBox(steel, tBase + Vector3.up * y - f * 0.65f, f, r, Vector3.up, 1.35f, 0.10f, 0.10f);
                    AddBox(steel, tBase + Vector3.up * y + r * 0.65f, f, r, Vector3.up, 0.10f, 0.10f, 1.35f);
                    AddBox(steel, tBase + Vector3.up * y - r * 0.65f, f, r, Vector3.up, 0.10f, 0.10f, 1.35f);
                }
            }

            // Upper & lower bridge chord beams + vertical truss ribs
            AddBox(steel, mid + Vector3.up * (beamH + 0.7f) + f * 0.7f, f, r, Vector3.up, totalW, 0.22f, 0.22f);
            AddBox(steel, mid + Vector3.up * (beamH + 0.7f) - f * 0.7f, f, r, Vector3.up, totalW, 0.22f, 0.22f);
            AddBox(steel, mid + Vector3.up * (beamH - 0.7f) + f * 0.7f, f, r, Vector3.up, totalW, 0.22f, 0.22f);
            AddBox(steel, mid + Vector3.up * (beamH - 0.7f) - f * 0.7f, f, r, Vector3.up, totalW, 0.22f, 0.22f);
            for (float x = -spanL; x <= spanR; x += 2.6f)
            {
                AddBox(steel, c + r * x + Vector3.up * beamH + f * 0.7f, f, r, Vector3.up, 0.12f, 1.4f, 0.12f);
                AddBox(steel, c + r * x + Vector3.up * beamH - f * 0.7f, f, r, Vector3.up, 0.12f, 1.4f, 0.12f);
                AddBox(steel, c + r * x + Vector3.up * (beamH + 0.7f), f, r, Vector3.up, 0.12f, 0.12f, 1.4f);
            }

            // Sleek dark carbon central fascia panel + crimson motorsport trim
            AddBox(carbon, mid + Vector3.up * beamH - f * 0.82f, f, r, Vector3.up, s.halfWidth * 2f + 4f, 1.45f, 0.16f);
            AddBox(accents, mid + Vector3.up * (beamH + 0.65f) - f * 0.90f, f, r, Vector3.up, s.halfWidth * 2f + 4f, 0.22f, 0.08f);
            AddBox(accents, mid + Vector3.up * (beamH - 0.65f) - f * 0.90f, f, r, Vector3.up, s.halfWidth * 2f + 4f, 0.14f, 0.08f);

            // 5 authentic hooded Pulse starting light pods with glowing red LED clusters
            for (int p = -2; p <= 2; p++)
            {
                Vector3 podPos = c + r * (p * 2.3f) + Vector3.up * (beamH - 1.35f) - f * 0.45f;
                AddBox(steel, podPos + Vector3.up * 0.55f, f, r, Vector3.up, 0.12f, 0.45f, 0.12f); // hanger strut
                AddBox(carbon, podPos, f, r, Vector3.up, 0.68f, 1.05f, 0.42f);                   // housing
                AddBox(carbon, podPos + Vector3.up * 0.48f - f * 0.26f, f, r, Vector3.up, 0.72f, 0.08f, 0.28f); // sun visor hood
                // 2 glowing red LED lenses per pod
                AddBox(lightsRed, podPos + Vector3.up * 0.18f - f * 0.23f, f, r, Vector3.up, 0.34f, 0.24f, 0.06f);
                AddBox(lightsRed, podPos - Vector3.up * 0.22f - f * 0.23f, f, r, Vector3.up, 0.34f, 0.24f, 0.06f);
            }
        }

        // --- B. Architectural Pit Lane, Pit Wall, 12-Bay Garage Complex & Race Control Tower ---
        {
            int pitCenterIdx = TrackGeometry.Wrap(startIndex - 8, d.Count);
            Vector3 f = d.tangent[pitCenterIdx];
            Vector3 r = FlatRight(d, pitCenterIdx);
            float barrierR = d.barrierRight[pitCenterIdx];
            Vector3 pitOrigin = d.center[pitCenterIdx] + r * (barrierR + 1.2f);
            const float pitLen = 156f;
            const float pitLaneW = 11.5f;

            // Paved pit lane & working apron
            AddBox(pitAsphalt, pitOrigin + r * (pitLaneW * 0.5f) - Vector3.up * 0.18f, f, r, Vector3.up, pitLaneW, 0.12f, pitLen + 30f);

            // 3 Team Pit-Wall Command Stands just outside the barrier
            for (int k = -1; k <= 1; k++)
            {
                Vector3 standPos = pitOrigin + f * (k * 34f) + r * 1.4f;
                AddBox(carbon, standPos + Vector3.up * 0.85f, f, r, Vector3.up, 1.5f, 1.7f, 8.5f);
                AddBox(steel, standPos + Vector3.up * 2.55f, f, r, Vector3.up, 2.2f, 0.14f, 9.0f);
                AddBox(accents, standPos - r * 1.05f + Vector3.up * 2.55f, f, r, Vector3.up, 0.12f, 0.20f, 9.0f);
                foreach (float oz in new[] { -4.0f, 4.0f })
                    AddBox(steel, standPos + f * oz + Vector3.up * 1.9f, f, r, Vector3.up, 0.12f, 1.4f, 0.12f);
            }

            // Main 2-story Pit Building (12 modular garage bays + reflective glass Paddock Club above)
            Vector3 bldgFront = pitOrigin + r * (pitLaneW + 0.5f);
            const int numBays = 12;
            const float bayW = 12.5f;
            const float totalBldgLen = numBays * bayW;
            const float bldgDepth = 15f;

            // Back core volume & second-floor concrete slab
            AddBox(concrete, bldgFront + r * (bldgDepth * 0.5f + 1.2f) + Vector3.up * 4.5f, f, r, Vector3.up, bldgDepth - 1.2f, 9.0f, totalBldgLen);
            // Ground-floor dark recessed garage interior plane
            AddBox(garageDark, bldgFront + r * 1.0f + Vector3.up * 2.1f, f, r, Vector3.up, 0.5f, 4.2f, totalBldgLen - 1.0f);

            // Individual garage bay pilasters, lintel headers & warm interior strip lights
            for (int b = 0; b <= numBays; b++)
            {
                float zOff = (b - numBays * 0.5f) * bayW;
                AddBox(concrete, bldgFront + r * 0.55f + f * zOff + Vector3.up * 2.3f, f, r, Vector3.up, 1.3f, 4.6f, 1.15f);
                if (b < numBays)
                {
                    float bayCenterZ = zOff + bayW * 0.5f;
                    AddBox(lightsWarm, bldgFront + r * 0.9f + f * bayCenterZ + Vector3.up * 3.85f, f, r, Vector3.up, 0.22f, 0.12f, bayW - 3.0f);
                }
            }
            // Horizontal mid-floor concrete spandrel band
            AddBox(concrete, bldgFront + r * 0.4f + Vector3.up * 4.75f, f, r, Vector3.up, 1.4f, 0.85f, totalBldgLen + 1.0f);

            // Second-floor reflective glass VIP hospitality facade + steel mullions
            AddBox(glass, bldgFront + r * 0.75f + Vector3.up * 6.95f, f, r, Vector3.up, 0.35f, 3.6f, totalBldgLen - 1.2f);
            for (int m = 0; m <= numBays * 3; m++)
            {
                float zOff = (m / 3f - numBays * 0.5f) * bayW;
                AddBox(steel, bldgFront + r * 0.52f + f * zOff + Vector3.up * 6.95f, f, r, Vector3.up, 0.16f, 3.7f, 0.14f);
            }

            // Cantilevered architectural roof canopy & crimson racing fascia
            AddBox(steel, bldgFront + r * (bldgDepth * 0.42f - 2.2f) + Vector3.up * 9.25f, f, r, Vector3.up, bldgDepth + 5.0f, 0.65f, totalBldgLen + 4.0f);
            AddBox(accents, bldgFront - r * 4.75f + Vector3.up * 9.25f, f, r, Vector3.up, 0.22f, 0.55f, totalBldgLen + 4.0f);
            // Rooftop safety railing
            AddBox(steel, bldgFront - r * 0.2f + Vector3.up * 10.3f, f, r, Vector3.up, 0.08f, 0.10f, totalBldgLen);

            // Architectural Race Control Tower (near start/finish line)
            Vector3 towerPos = d.center[startIndex] + r * (d.barrierRight[startIndex] + pitLaneW + 6.5f);
            AddBox(concrete, towerPos + Vector3.up * 6.2f, f, r, Vector3.up, 8.5f, 12.4f, 10.5f);
            // Cantilevered wraparound glass control deck
            AddBox(concrete, towerPos - r * 0.8f + Vector3.up * 12.7f, f, r, Vector3.up, 10.8f, 0.7f, 12.5f);
            AddBox(glass, towerPos - r * 0.8f + Vector3.up * 14.8f, f, r, Vector3.up, 10.2f, 3.6f, 11.8f);
            // Corner mullions on control tower
            foreach (float ox in new[] { -5.1f, 5.1f })
                foreach (float oz in new[] { -5.9f, 0f, 5.9f })
                    AddBox(steel, towerPos - r * 0.8f + r * ox + f * oz + Vector3.up * 14.8f, f, r, Vector3.up, 0.24f, 3.7f, 0.24f);
            // Overhanging visor roof + crimson trim + comms mast
            AddBox(steel, towerPos - r * 1.1f + Vector3.up * 16.9f, f, r, Vector3.up, 12.2f, 0.65f, 13.8f);
            AddBox(accents, towerPos - r * 7.25f + Vector3.up * 16.9f, f, r, Vector3.up, 0.20f, 0.45f, 13.8f);
            AddBox(steel, towerPos + Vector3.up * 20.8f, f, r, Vector3.up, 0.22f, 7.2f, 0.22f);
            AddBox(lightsRed, towerPos + Vector3.up * 24.5f, f, r, Vector3.up, 0.35f, 0.35f, 0.35f);
        }

        // --- C. Architectural Grandstands (Main straight left, T1 outside, Spoon Hairpin outside) ---
        AddGrandstand(concrete, seatsNavy, seatsRed, steel, accents, d, TrackGeometry.Wrap(startIndex + 4, d.Count), -1f, 118f);
        AddGrandstand(concrete, seatsNavy, seatsRed, steel, accents, d, TrackGeometry.Closest(d.center, new Vector3(35f, 0f, 355f)), -1f, 76f);
        AddGrandstand(concrete, seatsNavy, seatsRed, steel, accents, d, TrackGeometry.Closest(d.center, new Vector3(90f, 0f, -475f)), 1f, 82f);

        // --- D. Real Numbered Pulse Braking Distance Boards (150, 100, 50) ---
        PlaceBrakingBoards(boards150, boards100, boards50, steel, d, TrackGeometry.Closest(d.center, new Vector3(0f, 0f, 290f)), -1f);
        PlaceBrakingBoards(boards150, boards100, boards50, steel, d, TrackGeometry.Closest(d.center, new Vector3(525f, 5.8f, 320f)), -1f);
        PlaceBrakingBoards(boards150, boards100, boards50, steel, d, TrackGeometry.Closest(d.center, new Vector3(565f, 2.2f, -230f)), -1f);
        PlaceBrakingBoards(boards150, boards100, boards50, steel, d, TrackGeometry.Closest(d.center, new Vector3(185f, 2.8f, -445f)), 1f);

        // --- E. Pulse Trackside Digital Light Panels & Marshal Posts around the circuit ---
        for (int i = 40; i < d.Count; i += 95)
        {
            float side = d.curvature[i] >= 0f ? -1f : 1f;
            Vector3 f = d.tangent[i];
            Vector3 r = FlatRight(d, i);
            float off = (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]) + 2.2f;
            Vector3 pos = d.center[i] + r * (side * off);

            // Digital Pulse LED flag panel on steel pole
            AddBox(steel, pos + Vector3.up * 1.4f, f, r, Vector3.up, 0.14f, 2.8f, 0.14f);
            AddBox(carbon, pos + Vector3.up * 2.95f, f, r, Vector3.up, 1.15f, 0.95f, 0.18f);
            AddBox(lightsGreen, pos + Vector3.up * 2.95f - f * 0.11f, f, r, Vector3.up, 0.92f, 0.72f, 0.05f);

            // Small covered marshal booth next to every second light panel
            if ((i / 95) % 2 == 0)
            {
                Vector3 mPos = pos + r * (side * 2.6f) + f * 3.0f;
                AddBox(concrete, mPos + Vector3.up * 0.55f, f, r, Vector3.up, 2.0f, 1.1f, 2.2f);
                AddBox(steel, mPos + Vector3.up * 2.4f, f, r, Vector3.up, 2.4f, 0.14f, 2.6f);
                foreach (float ox in new[] { -0.85f, 0.85f })
                    foreach (float oz in new[] { -0.95f, 0.95f })
                        AddBox(steel, mPos + r * ox + f * oz + Vector3.up * 1.75f, f, r, Vector3.up, 0.10f, 1.3f, 0.10f);
            }
        }

        Make(scenery, "ScenerySteel", steel, steelMat, generated, collider: false);
        Make(scenery, "SceneryCarbon", carbon, darkCarbonMat, generated, collider: false);
        Make(scenery, "SceneryRedAccents", accents, redMat, generated, collider: false);
        Make(scenery, "SceneryConcrete", concrete, concreteMat, generated, collider: false);
        Make(scenery, "SceneryGlass", glass, glassMat, generated, collider: false);
        Make(scenery, "GarageInteriors", garageDark, garageDarkMat, generated, collider: false);
        Make(scenery, "PitLaneAsphalt", pitAsphalt, pitAsphaltMat, generated, collider: false);
        Make(scenery, "ScenerySeatsNavy", seatsNavy, seatNavyMat, generated, collider: false);
        Make(scenery, "ScenerySeatsRed", seatsRed, seatRedMat, generated, collider: false);
        Make(scenery, "BrakingBoards150", boards150, board150Mat, generated, collider: false);
        Make(scenery, "BrakingBoards100", boards100, board100Mat, generated, collider: false);
        Make(scenery, "BrakingBoards50", boards50, board50Mat, generated, collider: false);
        Make(scenery, "StartLightsRed", lightsRed, emissiveRedMat, generated, collider: false, castShadows: false);
        Make(scenery, "MarshalLightsGreen", lightsGreen, emissiveGreenMat, generated, collider: false, castShadows: false);
        Make(scenery, "GarageLightsWarm", lightsWarm, emissiveWarmMat, generated, collider: false, castShadows: false);
    }

    static void AddGrandstand(
        MeshBuilder concrete, MeshBuilder seatsNavy, MeshBuilder seatsRed, MeshBuilder steel, MeshBuilder accents,
        TrackLayout.Data d, int station, float side, float length)
    {
        Vector3 f = d.tangent[station];
        Vector3 r = FlatRight(d, station) * side; // points outward from track
        float barrier = side < 0f ? d.barrierLeft[station] : d.barrierRight[station];
        Vector3 origin = d.center[station] + r * (barrier + 7.5f);

        // Front safety parapet wall
        AddBox(concrete, origin - r * 1.1f + Vector3.up * 0.9f, f, r, Vector3.up, 0.45f, 1.8f, length);
        AddBox(accents, origin - r * 1.35f + Vector3.up * 1.45f, f, r, Vector3.up, 0.10f, 0.35f, length);

        // 6 stepped concrete tiers with two-tone seating blocks divided by stair aisles
        const int tiers = 6;
        int sections = Mathf.Max(3, Mathf.RoundToInt(length / 18f));
        float secLen = length / sections;
        const float aisleW = 1.6f;

        for (int tier = 0; tier < tiers; tier++)
        {
            float dOut = tier * 2.2f;
            float h = 1.5f + tier * 1.35f;
            AddBox(concrete, origin + r * dOut + Vector3.up * (h * 0.5f), f, r, Vector3.up, 2.25f, h, length);

            for (int sec = 0; sec < sections; sec++)
            {
                float zCenter = (sec - (sections - 1) * 0.5f) * secLen;
                bool isRedBand = (tier == 2 || tier == 3) && (sec % 2 == 1);
                var seatTarget = isRedBand ? seatsRed : seatsNavy;
                // Seat bench + backrest
                AddBox(seatTarget, origin + r * (dOut - 0.15f) + f * zCenter + Vector3.up * (h + 0.22f), f, r, Vector3.up, 1.35f, 0.36f, secLen - aisleW);
                AddBox(seatTarget, origin + r * (dOut + 0.55f) + f * zCenter + Vector3.up * (h + 0.58f), f, r, Vector3.up, 0.20f, 0.55f, secLen - aisleW);
            }
        }

        // Rear wind-break wall, structural A-frame steel columns & cantilevered canopy roof
        float rearOut = tiers * 2.2f + 0.5f;
        float roofH = 14.2f;
        AddBox(concrete, origin + r * rearOut + Vector3.up * (roofH * 0.48f), f, r, Vector3.up, 0.85f, roofH * 0.96f, length);

        int colCount = sections + 1;
        for (int c = 0; c < colCount; c++)
        {
            float zOff = (c - sections * 0.5f) * secLen;
            // Rear vertical structural steel column
            AddBox(steel, origin + r * (rearOut + 0.6f) + f * zOff + Vector3.up * (roofH * 0.52f), f, r, Vector3.up, 0.45f, roofH + 0.6f, 0.45f);
            // Overhead cantilevered steel roof truss beam
            AddBox(steel, origin + r * (rearOut * 0.45f) + f * zOff + Vector3.up * (roofH - 0.15f), f, r, Vector3.up, rearOut + 3.8f, 0.55f, 0.32f);
        }

        // Sleek cantilevered roof deck + crimson front lip
        AddBox(steel, origin + r * (rearOut * 0.42f) + Vector3.up * (roofH + 0.32f), f, r, Vector3.up, rearOut + 4.4f, 0.38f, length + 2.5f);
        AddBox(accents, origin - r * 2.25f + Vector3.up * (roofH + 0.25f), f, r, Vector3.up, 0.22f, 0.55f, length + 2.5f);
    }

    static void PlaceBrakingBoards(
        MeshBuilder b150, MeshBuilder b100, MeshBuilder b50, MeshBuilder steel,
        TrackLayout.Data d, int cornerEntryStation, float side)
    {
        var specs = new (int dist, MeshBuilder mb)[] { (150, b150), (100, b100), (50, b50) };
        foreach (var (distM, mb) in specs)
        {
            int idx = TrackGeometry.Wrap(cornerEntryStation - Mathf.RoundToInt(distM / d.spacing), d.Count);
            Vector3 f = d.tangent[idx];
            Vector3 r = FlatRight(d, idx);
            float offset = (side < 0f ? d.barrierLeft[idx] : d.barrierRight[idx]) + 1.8f;
            Vector3 pos = d.center[idx] + r * (side * offset);

            // Twin steel posts
            AddBox(steel, pos - r * 0.55f + Vector3.up * 0.75f, f, r, Vector3.up, 0.08f, 1.5f, 0.08f);
            AddBox(steel, pos + r * 0.55f + Vector3.up * 0.75f, f, r, Vector3.up, 0.08f, 1.5f, 0.08f);
            // Board backing plate
            AddBox(steel, pos + Vector3.up * 1.95f + f * 0.06f, f, r, Vector3.up, 1.75f, 1.10f, 0.08f);
            // Textured front face facing the approaching driver (-f)
            Vector3 bc = pos + Vector3.up * 1.95f - f * 0.01f;
            Vector3 hx = r * 0.875f;
            Vector3 hy = Vector3.up * 0.55f;
            mb.Quad(bc - hx - hy, bc - hx + hy, bc + hx - hy, bc + hx + hy, -f, 0,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f));
        }
    }

    // -------------------------------------------------------------------------
    // Sculpted Rolling Hillside Terrain & Organic European Tree Lines
    // -------------------------------------------------------------------------
    static void BuildSculptedTerrainAndTrees(
        GameObject track, TrackLayout.Data d, float groundY, HashSet<string> generated,
        Material grassMat, Material trunkMat, Material foliageMatA, Material foliageMatB)
    {
        Bounds bounds = new Bounds(d.center[0], Vector3.zero);
        foreach (var p in d.center) bounds.Encapsulate(p);
        float halfExt = Mathf.Max(bounds.extents.x, bounds.extents.z) + 520f;
        Vector3 gc = new Vector3(bounds.center.x, groundY, bounds.center.z);

        // Downsampled track footprint points + required flat radius for fast distance queries
        int step = 4;
        int sampleCount = (d.Count + step - 1) / step;
        var trackPts = new Vector2[sampleCount];
        var flatRadii = new float[sampleCount];
        for (int sIdx = 0; sIdx < sampleCount; sIdx++)
        {
            int i = (sIdx * step) % d.Count;
            trackPts[sIdx] = new Vector2(d.center[i].x, d.center[i].z);
            flatRadii[sIdx] = Mathf.Max(d.barrierLeft[i], d.barrierRight[i]) + 42f;
        }

        // Subdivided sculpted terrain grid (84x84 = ~7,056 quads)
        const int grid = 84;
        var heights = new float[(grid + 1) * (grid + 1)];
        var terrain = new MeshBuilder("Pulse_Ground");

        float TerrainHeight(float wx, float wz, out float clearDist)
        {
            clearDist = float.MaxValue;
            Vector2 p2 = new Vector2(wx, wz);
            for (int k = 0; k < sampleCount; k++)
            {
                float dist = Vector2.Distance(p2, trackPts[k]) - flatRadii[k];
                if (dist < clearDist) clearDist = dist;
            }
            if (clearDist <= 0f) return groundY;

            // Smooth S-curve rise into rolling hills outside the circuit perimeter
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clearDist / 160f));
            float n1 = Mathf.PerlinNoise(wx * 0.0022f + 13.7f, wz * 0.0022f + 29.1f);
            float n2 = Mathf.PerlinNoise(wx * 0.0055f + 71.3f, wz * 0.0055f + 43.9f);
            float ridge = Mathf.Clamp01((clearDist - 120f) / 380f) * 24f;
            float hill = (n1 * 28f + n2 * 9f + ridge) * blend;
            return groundY + hill;
        }

        for (int gz = 0; gz <= grid; gz++)
        {
            float tz = gz / (float)grid;
            float wz = gc.z + Mathf.Lerp(-halfExt, halfExt, tz);
            for (int gx = 0; gx <= grid; gx++)
            {
                float tx = gx / (float)grid;
                float wx = gc.x + Mathf.Lerp(-halfExt, halfExt, tx);
                heights[gz * (grid + 1) + gx] = TerrainHeight(wx, wz, out _);
            }
        }

        float uvScale = (halfExt * 2f) / 22f;
        for (int gz = 0; gz < grid; gz++)
        {
            float z0 = gc.z + Mathf.Lerp(-halfExt, halfExt, gz / (float)grid);
            float z1 = gc.z + Mathf.Lerp(-halfExt, halfExt, (gz + 1) / (float)grid);
            float v0 = (gz / (float)grid) * uvScale;
            float v1 = ((gz + 1) / (float)grid) * uvScale;
            for (int gx = 0; gx < grid; gx++)
            {
                float x0 = gc.x + Mathf.Lerp(-halfExt, halfExt, gx / (float)grid);
                float x1 = gc.x + Mathf.Lerp(-halfExt, halfExt, (gx + 1) / (float)grid);
                float u0 = (gx / (float)grid) * uvScale;
                float u1 = ((gx + 1) / (float)grid) * uvScale;

                Vector3 p00 = new Vector3(x0, heights[gz * (grid + 1) + gx], z0);
                Vector3 p01 = new Vector3(x0, heights[(gz + 1) * (grid + 1) + gx], z1);
                Vector3 p10 = new Vector3(x1, heights[gz * (grid + 1) + (gx + 1)], z0);
                Vector3 p11 = new Vector3(x1, heights[(gz + 1) * (grid + 1) + (gx + 1)], z1);

                terrain.Quad(p00, p01, p10, p11, Vector3.up, 0,
                    new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v0), new Vector2(u1, v1));
            }
        }
        var groundGo = Make(track, "Ground", terrain, grassMat, generated, collider: true);
        AddSurface(groundGo, "Grass", 0.55f, 0.08f);

        // --- Procedural European Circuit Tree Lines (Conifers & Broadleafs on Hillsides) ---
        var trunks = new MeshBuilder("Pulse_TreeTrunks");
        var foliageA = new MeshBuilder("Pulse_TreesPine");
        var foliageB = new MeshBuilder("Pulse_TreesOak");
        var rng = new System.Random(2026);
        int placedTrees = 0;

        for (int attempt = 0; attempt < 900 && placedTrees < 280; attempt++)
        {
            int st = rng.Next(d.Count);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float extraOut = 28f + (float)rng.NextDouble() * 145f;
            Vector3 r = FlatRight(d, st);
            float bOff = side < 0f ? d.barrierLeft[st] : d.barrierRight[st];
            Vector3 cand = d.center[st] + r * (side * (bOff + extraOut));

            // Ensure tree is well clear of ALL sections of the track, pit complex, and grandstands
            float ty = TerrainHeight(cand.x, cand.z, out float clear);
            if (clear < -14f) continue;

            // Keep immediate pit straight / grandstands area open
            if (Mathf.Abs(cand.x) < 95f && cand.z > -150f && cand.z < 120f) continue;

            float scale = 0.85f + (float)rng.NextDouble() * 0.95f;
            float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector3 tf = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3 tr = new Vector3(tf.z, 0f, -tf.x);
            Vector3 basePos = new Vector3(cand.x, ty - 0.25f, cand.z);

            bool isPine = rng.NextDouble() < 0.62;
            var crownMb = isPine ? foliageA : foliageB;
            if (isPine)
            {
                AddTaperedPrism(trunks, basePos, tf, tr, 0.34f * scale, 0.18f * scale, 3.2f * scale, 5);
                AddTaperedPrism(crownMb, basePos + Vector3.up * (2.2f * scale), tf, tr, 2.7f * scale, 0.9f * scale, 3.8f * scale, 6);
                AddTaperedPrism(crownMb, basePos + Vector3.up * (5.0f * scale), tf, tr, 2.1f * scale, 0.6f * scale, 3.4f * scale, 6);
                AddTaperedPrism(crownMb, basePos + Vector3.up * (7.6f * scale), tf, tr, 1.35f * scale, 0.08f * scale, 2.8f * scale, 6);
            }
            else
            {
                AddTaperedPrism(trunks, basePos, tf, tr, 0.42f * scale, 0.26f * scale, 3.4f * scale, 5);
                AddTaperedPrism(crownMb, basePos + Vector3.up * (2.8f * scale), tf, tr, 2.6f * scale, 3.2f * scale, 2.6f * scale, 6);
                AddTaperedPrism(crownMb, basePos + Vector3.up * (5.4f * scale), tf, tr, 3.2f * scale, 1.1f * scale, 2.8f * scale, 6);
            }
            placedTrees++;
        }

        var foliageRoot = new GameObject("Environment");
        foliageRoot.transform.SetParent(track.transform, false);
        if (trunks.QuadCount > 0) Make(foliageRoot, "TreeTrunks", trunks, trunkMat, generated, collider: false);
        if (foliageA.QuadCount > 0) Make(foliageRoot, "TreesPine", foliageA, foliageMatA, generated, collider: false);
        if (foliageB.QuadCount > 0) Make(foliageRoot, "TreesOak", foliageB, foliageMatB, generated, collider: false);
    }

    static void ConfigureAtmosphere(UnityEngine.SceneManagement.Scene scene)
    {
        // Flattering late-afternoon golden-hour European daylight angle
        foreach (var light in Object.FindObjectsByType<Light>())
        {
            if (light.type != LightType.Directional) continue;
            Undo.RecordObject(light.transform, "Rebuild Grand Prix Circuit");
            Undo.RecordObject(light, "Rebuild Grand Prix Circuit");
            light.transform.rotation = Quaternion.Euler(31f, 138f, 0f);
            light.color = new Color(1.0f, 0.96f, 0.89f);
            light.intensity = 1.45f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.82f;
            break;
        }

        var skyShader = Shader.Find("Pulse/Sky");
        if (skyShader != null)
        {
            string skyPath = $"{MaterialsFolder}/PulseSkybox.mat";
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (skyMat == null)
            {
                PulseAssets.EnsureFolder(MaterialsFolder);
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, skyPath);
            }
            else if (skyMat.shader != skyShader)
            {
                skyMat.shader = skyShader;
            }
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;
            DynamicGI.UpdateEnvironment();
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.54f, 0.67f, 0.86f);
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.49f, 0.52f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.27f, 0.21f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.74f, 0.81f, 0.89f);
        RenderSettings.fogDensity = 0.00048f;
    }

    // -------------------------------------------------------------------------
    // Geometry Primitives
    // -------------------------------------------------------------------------
    static void AddTaperedPrism(MeshBuilder mb, Vector3 baseCenter, Vector3 forward, Vector3 right, float rBot, float rTop, float height, int sides)
    {
        Vector3 topCenter = baseCenter + Vector3.up * height;
        for (int i = 0; i < sides; i++)
        {
            float a0 = (i / (float)sides) * Mathf.PI * 2f;
            float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
            Vector3 dir0 = right * Mathf.Cos(a0) + forward * Mathf.Sin(a0);
            Vector3 dir1 = right * Mathf.Cos(a1) + forward * Mathf.Sin(a1);
            Vector3 b0 = baseCenter + dir0 * rBot;
            Vector3 b1 = baseCenter + dir1 * rBot;
            Vector3 t0 = topCenter + dir0 * rTop;
            Vector3 t1 = topCenter + dir1 * rTop;
            Vector3 outward = (dir0 + dir1).normalized;
            mb.Quad(b0, t0, b1, t1, outward, 0);
        }
        // Cap top if wide enough
        if (rTop > 0.25f)
        {
            for (int i = 1; i < sides - 1; i++)
            {
                float a0 = 0f;
                float a1 = (i / (float)sides) * Mathf.PI * 2f;
                float a2 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = topCenter + (right * Mathf.Cos(a0) + forward * Mathf.Sin(a0)) * rTop;
                Vector3 p1 = topCenter + (right * Mathf.Cos(a1) + forward * Mathf.Sin(a1)) * rTop;
                Vector3 p2 = topCenter + (right * Mathf.Cos(a2) + forward * Mathf.Sin(a2)) * rTop;
                mb.Tri(p0, p1, p2, Vector3.up);
            }
        }
    }

    static void AddBox(MeshBuilder mb, Vector3 center, Vector3 forward, Vector3 right, Vector3 up, float sx, float sy, float sz)
    {
        Vector3 hx = right * (sx * 0.5f);
        Vector3 hy = up * (sy * 0.5f);
        Vector3 hz = forward * (sz * 0.5f);

        Vector3 p000 = center - hx - hy - hz;
        Vector3 p100 = center + hx - hy - hz;
        Vector3 p010 = center - hx + hy - hz;
        Vector3 p110 = center + hx + hy - hz;
        Vector3 p001 = center - hx - hy + hz;
        Vector3 p101 = center + hx - hy + hz;
        Vector3 p011 = center - hx + hy + hz;
        Vector3 p111 = center + hx + hy + hz;

        mb.Quad(p010, p011, p110, p111, up, 0);
        mb.Quad(p000, p100, p001, p101, -up, 0);
        mb.Quad(p000, p010, p100, p110, -forward, 0);
        mb.Quad(p101, p111, p001, p011, forward, 0);
        mb.Quad(p001, p011, p000, p010, -right, 0);
        mb.Quad(p100, p110, p101, p111, right, 0);
    }

    static Vector3 P(TrackLayout.Data d, int i, float lateral, float lift = 0f)
    {
        return d.center[i] + d.right[i] * lateral + d.up[i] * lift;
    }

    static Vector3 FlatRight(TrackLayout.Data d, int i)
    {
        Vector3 r = d.right[i];
        r.y = 0f;
        return r.normalized;
    }

    static Vector3 RunoffStart(TrackLayout.Data d, TrackLayout.Settings s, int i, float side, bool curbSegment)
    {
        return P(d, i, side * (curbSegment ? s.halfWidth + s.curbWidth : s.halfWidth));
    }

    static Vector3 RunoffEnd(TrackLayout.Data d, TrackLayout.Settings s, int i, float side)
    {
        float width = (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]) - s.halfWidth;
        return P(d, i, side * s.halfWidth) + FlatRight(d, i) * side * width + Vector3.down * (RunoffFall * width);
    }

    static void QuadAcrossVarH(
        MeshBuilder mb, TrackLayout.Data d, int i, int j,
        float a, float ha0, float ha1, float b, float hb0, float hb1,
        float v0, float v1, float uA, float uB)
    {
        if (a > b)
        {
            (a, b) = (b, a);
            (ha0, hb0) = (hb0, ha0);
            (ha1, hb1) = (hb1, ha1);
            (uA, uB) = (uB, uA);
        }
        mb.Quad(P(d, i, a, ha0), P(d, j, a, ha1), P(d, i, b, hb0), P(d, j, b, hb1), d.up[i], 0,
            new Vector2(uA, v0), new Vector2(uA, v1), new Vector2(uB, v0), new Vector2(uB, v1));
    }

    static void BarrierSegment(MeshBuilder mb, TrackLayout.Data d, TrackLayout.Settings s, int i, int j, float side, float groundY)
    {
        Vector3 Base(int k) => RunoffEnd(d, s, k, side);
        Vector3 Out(int k) => FlatRight(d, k) * side;

        // Tapered Pulse/Jersey concrete wall profile (slight toe flare at base)
        Vector3 innerBottom(int k) => Base(k) + Vector3.down * 0.30f;
        Vector3 innerKnee(int k) => Base(k) + Out(k) * 0.14f + Vector3.up * 0.24f;
        Vector3 innerTop(int k) => Base(k) + Out(k) * 0.18f + Vector3.up * BarrierHeight;
        Vector3 outerTop(int k) => Base(k) + Out(k) * BarrierThickness + Vector3.up * BarrierHeight;
        Vector3 outerBottom(int k) { Vector3 p = outerTop(k); p.y = groundY - 0.08f; return p; }

        Vector3 inward = -Out(i);
        float v0 = i * d.spacing / 4f, v1 = (i + 1) * d.spacing / 4f;
        mb.Quad(innerBottom(i), innerBottom(j), innerKnee(i), innerKnee(j), inward, 0,
            new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.14f, v0), new Vector2(0.14f, v1));
        mb.Quad(innerKnee(i), innerKnee(j), innerTop(i), innerTop(j), inward, 0,
            new Vector2(0.14f, v0), new Vector2(0.14f, v1), new Vector2(0.50f, v0), new Vector2(0.50f, v1));
        mb.Quad(innerTop(i), innerTop(j), outerTop(i), outerTop(j), Vector3.up, 0,
            new Vector2(0.50f, v0), new Vector2(0.50f, v1), new Vector2(0.65f, v0), new Vector2(0.65f, v1));
        mb.Quad(outerTop(i), outerTop(j), outerBottom(i), outerBottom(j), -inward, 0,
            new Vector2(0.65f, v0), new Vector2(0.65f, v1), new Vector2(1f, v0), new Vector2(1f, v1));
    }

    static GameObject Make(GameObject parent, string name, MeshBuilder mb, Material mat, HashSet<string> generated, bool collider, bool castShadows = true)
    {
        var mesh = PulseAssets.SaveMesh(mb.Build(), GeneratedFolder);
        generated.Add(mesh.name);
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.isStatic = true;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    static void AddSurface(GameObject go, string name, float grip, float rolling)
    {
        var ts = go.AddComponent<TrackSurface>();
        ts.surfaceName = name;
        ts.grip = grip;
        ts.rollingResistance = rolling;
    }

    static void PlaceStartFinish(UnityEngine.SceneManagement.Scene scene, TrackLayout.Data d, TrackLayout.Settings s, int i, StringBuilder report)
    {
        var finish = Object.FindAnyObjectByType<FinishLine>();
        GameObject go = finish != null ? finish.gameObject : scene.GetRootGameObjects().FirstOrDefault(g => g.name == "StartFinish");
        if (go == null)
        {
            go = new GameObject("StartFinish");
            Undo.RegisterCreatedObjectUndo(go, "Rebuild Grand Prix Circuit");
        }
        Undo.RecordObject(go.transform, "Rebuild Grand Prix Circuit");
        go.transform.SetPositionAndRotation(d.center[i], Quaternion.LookRotation(d.tangent[i], Vector3.up));
        go.transform.localScale = Vector3.one;

        var box = go.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(go);
        Undo.RecordObject(box, "Rebuild Grand Prix Circuit");
        box.isTrigger = true;
        box.size = new Vector3(2f * (s.halfWidth + s.curbWidth) + 2f, 4f, 1.5f);
        box.center = new Vector3(0f, 2f, 0f);

        var fl = go.GetComponent<FinishLine>();
        if (fl == null) fl = Undo.AddComponent<FinishLine>(go);
        var rm = Object.FindAnyObjectByType<RaceManager>();
        if (fl.raceManager == null && rm != null)
        {
            Undo.RecordObject(fl, "Rebuild Grand Prix Circuit");
            fl.raceManager = rm;
        }
        if (rm != null && rm.hud == null)
        {
            var hud = Object.FindAnyObjectByType<HUD>();
            if (hud != null)
            {
                Undo.RecordObject(rm, "Rebuild Grand Prix Circuit");
                rm.hud = hud;
                report.AppendLine("Wired RaceManager.hud to scene HUD.");
            }
        }
        report.AppendLine($"Start/finish gate at station {i} {d.center[i]}, facing {d.tangent[i]}.");
    }

    static void PlaceSpawn(UnityEngine.SceneManagement.Scene scene, TrackLayout.Data d, int i, StringBuilder report)
    {
        var spawn = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "SpawnPoint");
        if (spawn == null)
        {
            spawn = new GameObject("SpawnPoint");
            Undo.RegisterCreatedObjectUndo(spawn, "Rebuild Grand Prix Circuit");
        }
        Vector3 pos = d.center[i] + Vector3.up * 0.45f;
        Quaternion rot = Quaternion.LookRotation(d.tangent[i], Vector3.up);
        Undo.RecordObject(spawn.transform, "Rebuild Grand Prix Circuit");
        spawn.transform.SetPositionAndRotation(pos, rot);

        var car = Object.FindAnyObjectByType<CarController>();
        if (car != null)
        {
            Undo.RecordObject(car, "Rebuild Grand Prix Circuit");
            car.spawnPoint = spawn.transform;
            Undo.RecordObject(car.transform, "Rebuild Grand Prix Circuit");
            car.transform.SetPositionAndRotation(pos, rot);
        }
        report.AppendLine($"Spawn point at station {i} {pos}; car moved there.");
    }

    static void RemoveStaleMeshes(HashSet<string> keep)
    {
        if (!AssetDatabase.IsValidFolder(GeneratedFolder)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { GeneratedFolder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!keep.Contains(System.IO.Path.GetFileNameWithoutExtension(p))) AssetDatabase.DeleteAsset(p);
        }
    }

    class MeshBuilder
    {
        public readonly string Name;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();
        public int QuadCount { get; private set; }

        public MeshBuilder(string name) { Name = name; }

        public void Quad(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Vector3 facing, int submesh,
            Vector2? ua0 = null, Vector2? ua1 = null, Vector2? ub0 = null, Vector2? ub1 = null)
        {
            int k = verts.Count;
            verts.Add(a0); verts.Add(a1); verts.Add(b0); verts.Add(b1);
            uvs.Add(ua0 ?? new Vector2(0f, 0f)); uvs.Add(ua1 ?? new Vector2(0f, 1f));
            uvs.Add(ub0 ?? new Vector2(1f, 0f)); uvs.Add(ub1 ?? new Vector2(1f, 1f));
            Vector3 n = Vector3.Cross(a1 - a0, b0 - a0);
            if (Vector3.Dot(n, facing) >= 0f)
            {
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 3);
            }
            else
            {
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
                tris.Add(k + 2); tris.Add(k + 3); tris.Add(k + 1);
            }
            QuadCount++;
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            int k = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.right);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, facing) >= 0f)
            {
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
            }
            else
            {
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
            }
            QuadCount++;
        }

        public Mesh Build()
        {
            var m = new Mesh { name = Name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
