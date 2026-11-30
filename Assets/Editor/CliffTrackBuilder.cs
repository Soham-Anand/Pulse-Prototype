using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pulse > Build Cliff Stunt Track (Pulse Ridge)
//
// Clones SampleScene.unity into Assets/Scenes/CliffStuntScene.unity (preserving the
// Torche Torso, HUD, RaceManager, Camera, and Audio), replaces the circuit with
// "PULSE RIDGE" — a ~3.15 km high-altitude coastal cliffside stunt highway featuring:
//   - Dramatic elevation swings (16 m coastal causeway up to 64 m sky-ridge cliffs)
//   - Stratified coastal cliff walls, canyon rock spires, viaduct piers & shimmering ocean
//   - Open steel-cable ocean guardrails for sweeping views over sheer drops
//   - 6 Pulse Stunt Ramps (4 Flat Launch Ramps + 2 Twisted Barrel-Roll Ramps)
//   - Glowing neon PULSE Arch Gates & dramatic coastal sunset lighting
//   - Automatically adds both SampleScene & CliffStuntScene to EditorBuildSettings
public static class CliffTrackBuilder
{
    const string BaseScenePath = "Assets/Scenes/SampleScene.unity";
    const string CliffScenePath = "Assets/Scenes/CliffStuntScene.unity";
    const string GeneratedFolder = "Assets/Track/CliffGenerated";
    const string MaterialsFolder = "Assets/Track/CliffMaterials";
    const string TexturesFolder = "Assets/Track/Textures";
    const string RootName = "Track";

    const int BarrierChunk = 32;
    const float CurbHeight = 0.055f;
    const float BarrierHeight = 1.05f;
    const float BarrierThickness = 0.60f;
    const float OceanY = -14.0f;

    static readonly Vector3 StartLineNear = new Vector3(0f, 28f, -20f);
    static readonly Vector3 SpawnNear = new Vector3(0f, 28f, -52f);

    [MenuItem("Pulse/Build Cliff Stunt Track (Pulse Ridge)", priority = 3)]
    public static void BuildCliffStuntScene()
    {
        if (!System.IO.File.Exists(BaseScenePath))
        {
            Debug.LogError($"Pulse: Base scene not found at {BaseScenePath}.");
            return;
        }

        // Save current scene changes if needed, then clone SampleScene -> CliffStuntScene
        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        var baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(baseScene, CliffScenePath);
        var scene = EditorSceneManager.OpenScene(CliffScenePath, OpenSceneMode.Single);

        RebuildInActiveScene(scene);
        EditorSceneManager.SaveScene(scene, CliffScenePath);
        RegisterScenesInBuildSettings();

        Debug.Log($"Pulse: Built & saved '{CliffScenePath}' (PULSE RIDGE) and registered both tracks in Build Settings! Hit Play or select PULSE RIDGE from the Garage.");
    }

    static void RegisterScenesInBuildSettings()
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        EnsureSceneInList(list, BaseScenePath);
        EnsureSceneInList(list, CliffScenePath);
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void EnsureSceneInList(List<EditorBuildSettingsScene> list, string path)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].path == path)
            {
                list[i].enabled = true;
                return;
            }
        }
        list.Add(new EditorBuildSettingsScene(path, true));
    }

    static void RebuildInActiveScene(Scene scene)
    {
        var s = TrackLayout.Settings.CliffStunt;
        var d = TrackLayout.Build(TrackLayout.CliffStuntCircuit, s);

        var report = new StringBuilder("Pulse > Build Cliff Stunt Track (PULSE RIDGE)\n");

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == RootName || root.name == "Ground" || root.name == "InfieldGround")
                Object.DestroyImmediate(root);
        }

        // --- 1. Materials & PBR Textures ---
        PulseAssets.AsphaltTextures(TexturesFolder, out var asphaltTex, out var asphaltN, out var asphaltMS);
        PulseAssets.CurbTextures(TexturesFolder, out var curbTex, out var curbN);
        PulseAssets.ConcreteTextures(TexturesFolder, out var concreteTex, out var concreteN);
        PulseAssets.CliffRockTextures(TexturesFolder, out var cliffTex, out var cliffN);
        var rampTex = PulseAssets.StuntRampTexture($"{TexturesFolder}/PulseStuntRamp.png");
        var checkTex = PulseAssets.CheckeredTexture($"{TexturesFolder}/PulseCheckered.png");

        var roadMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffRoad.mat", new Color(0.92f, 0.92f, 0.96f), 1.0f, asphaltTex, 0f, asphaltN, 0.9f, asphaltMS);
        var curbMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffCurb.mat", Color.white, 0.34f, curbTex, 0f, curbN, 1.25f);
        var concreteMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffConcrete.mat", new Color(0.76f, 0.74f, 0.72f), 0.18f, concreteTex, 0f, concreteN, 1.1f);
        var cliffMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffRock.mat", Color.white, 0.10f, cliffTex, 0f, cliffN, 1.8f);
        var steelMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffSteel.mat", new Color(0.18f, 0.21f, 0.26f), 0.62f, null, 0.82f);
        var carbonMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffCarbon.mat", new Color(0.07f, 0.08f, 0.10f), 0.48f, null, 0.30f);
        var lineMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffLines.mat", new Color(0.95f, 0.95f, 0.92f), 0.25f);
        var checkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffCheckered.mat", Color.white, 0.28f, checkTex);
        var rampMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseRampDeck.mat", Color.white, 0.45f, rampTex, 0.18f, emission: new Color(0.08f, 0.55f, 0.72f));
        var cyanGlowMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCyanGlow.mat", new Color(0.14f, 0.90f, 1.0f), 0.7f, emission: new Color(0.30f, 2.8f, 3.8f));
        var crimsonGlowMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCrimsonGlow.mat", new Color(1.0f, 0.18f, 0.14f), 0.7f, emission: new Color(3.2f, 0.35f, 0.20f));
        var oceanMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffOcean.mat", new Color(0.03f, 0.14f, 0.26f), 0.92f, null, 0.20f);

        var barrierPhys = PulseAssets.PhysicsMaterial("Assets/Physics", VehiclePhysicsMaterials.CreateBarrier());

        var track = new GameObject(RootName);
        var generated = new HashSet<string>();

        // --- 2. Main Cliffside Highway Road & Solid Viaduct Deck Underside ---
        var road = new MeshBuilder("Cliff_Road");
        var viaductDeck = new MeshBuilder("Cliff_ViaductDeck");
        for (int i = 0; i < d.Count; i++)
        {
            int j = (i + 1) % d.Count;
            float v0 = i * d.spacing / 14f, v1 = (i + 1) * d.spacing / 14f;
            Vector3 l0 = P(d, i, -s.halfWidth), l1 = P(d, j, -s.halfWidth);
            Vector3 r0 = P(d, i, s.halfWidth), r1 = P(d, j, s.halfWidth);
            road.Quad(l0, l1, r0, r1, d.up[i], 0,
                new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));

            // Concrete road shoulder & thick concrete viaduct slab underneath (3.2m deep)
            Vector3 shL0 = P(d, i, -d.barrierLeft[i]), shL1 = P(d, j, -d.barrierLeft[j]);
            Vector3 shR0 = P(d, i, d.barrierRight[i]), shR1 = P(d, j, d.barrierRight[j]);
            viaductDeck.Quad(shL0, shL1, l0, l1, d.up[i], 0,
                new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.5f, v0), new Vector2(0.5f, v1));
            viaductDeck.Quad(r0, r1, shR0, shR1, d.up[i], 0,
                new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.5f, v0), new Vector2(0.5f, v1));

            Vector3 drop = Vector3.down * 3.0f;
            viaductDeck.Quad(shR0 + drop, shR1 + drop, shR0, shR1, FlatRight(d, i), 0,
                new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.5f, v0), new Vector2(0.5f, v1));
            viaductDeck.Quad(shL0, shL1, shL0 + drop, shL1 + drop, -FlatRight(d, i), 0,
                new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.5f, v0), new Vector2(0.5f, v1));
            viaductDeck.Quad(shL0 + drop, shR0 + drop, shL1 + drop, shR1 + drop, Vector3.down, 0);
        }
        var roadGo = Make(track, "Road", road, roadMat, generated, collider: true);
        AddSurface(roadGo, "Asphalt", 1.0f, 0.012f);
        var deckGo = Make(track, "ViaductDeck", viaductDeck, concreteMat, generated, collider: true);
        AddSurface(deckGo, "Asphalt", 0.92f, 0.015f);

        // --- 3. Tapered Concrete Viaduct Support Piers ---
        var piers = new MeshBuilder("Cliff_ViaductPiers");
        for (int i = 0; i < d.Count; i += 18)
        {
            Vector3 c = d.center[i];
            Vector3 f = d.tangent[i];
            Vector3 r = FlatRight(d, i);
            float topY = c.y - 2.8f;
            float botY = OceanY - 6f;
            float h = topY - botY;
            if (h < 2f) continue;

            // Twin massive concrete bridge columns under the highway
            foreach (float lat in new[] { -5.2f, 5.2f })
            {
                Vector3 pTop = c + r * lat;
                pTop.y = topY;
                Vector3 pCenter = new Vector3(pTop.x, botY + h * 0.5f, pTop.z);
                AddBox(piers, pCenter, f, r, Vector3.up, 2.2f, h, 3.4f);
            }
            // Horizontal crosshead beam connecting the twin columns
            Vector3 capPos = new Vector3(c.x, topY - 1.2f, c.z);
            AddBox(piers, capPos, f, r, Vector3.up, 16.0f, 2.2f, 3.6f);
        }
        var piersGo = Make(track, "ViaductPiers", piers, concreteMat, generated, collider: true);
        piersGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;

        // --- 4. Edge Lines, Starting Grid & Checkered Start/Finish ---
        int startIndex = TrackGeometry.Closest(d.center, StartLineNear);
        var lines = new MeshBuilder("Cliff_Lines");
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < d.Count; i++)
            {
                int j = (i + 1) % d.Count;
                float a = side * (s.halfWidth - 0.34f), b = side * (s.halfWidth - 0.14f);
                lines.Quad(P(d, i, Mathf.Min(a, b), 0.008f), P(d, j, Mathf.Min(a, b), 0.008f),
                           P(d, i, Mathf.Max(a, b), 0.008f), P(d, j, Mathf.Max(a, b), 0.008f), d.up[i], 0);
            }
        }
        for (int slot = 0; slot < 10; slot++)
        {
            int idx = TrackGeometry.Wrap(startIndex - (8 + slot * 4), d.Count);
            Vector3 f = d.tangent[idx], r = d.right[idx], u = d.up[idx];
            float lat = (slot % 2 == 0) ? -2.7f : 2.7f;
            Vector3 c = d.center[idx] + r * lat + u * 0.009f;
            lines.Quad(c - r * 1.35f, c - r * 1.35f + f * 0.14f, c + r * 1.35f, c + r * 1.35f + f * 0.14f, u, 0);
        }
        Make(track, "RoadMarkings", lines, lineMat, generated, collider: false, castShadows: false);

        var check = new MeshBuilder("Cliff_StartFinishBand");
        {
            Vector3 f = d.tangent[startIndex] * 1.15f;
            check.Quad(P(d, startIndex, -s.halfWidth + 0.34f, 0.01f) - f, P(d, startIndex, -s.halfWidth + 0.34f, 0.01f) + f,
                       P(d, startIndex, s.halfWidth - 0.34f, 0.01f) - f, P(d, startIndex, s.halfWidth - 0.34f, 0.01f) + f,
                       d.up[startIndex], 0, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(3f, 0f), new Vector2(3f, 1f));
        }
        Make(track, "StartFinishBand", check, checkMat, generated, collider: false, castShadows: false);

        // --- 5. Corner Kerbs ---
        var curbs = new MeshBuilder("Cliff_Curbs");
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < d.Count; i++)
            {
                if (!d.curb[i]) continue;
                int j = (i + 1) % d.Count;
                float a = side * s.halfWidth;
                float b = side * (s.halfWidth + s.curbWidth);
                float v0 = i * d.spacing / 2.2f, v1 = (i + 1) * d.spacing / 2.2f;
                if (a > b) (a, b) = (b, a);
                curbs.Quad(P(d, i, a, CurbHeight), P(d, j, a, CurbHeight), P(d, i, b, CurbHeight * 0.6f), P(d, j, b, CurbHeight * 0.6f),
                    d.up[i], 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));
            }
        }
        if (curbs.QuadCount > 0)
        {
            var curbGo = Make(track, "Curbs", curbs, curbMat, generated, collider: true);
            AddSurface(curbGo, "Curb", 0.92f, 0.016f);
        }

        // --- 6. Cliffside Concrete Retaining Wall (Left) & Open Steel-Cable Cliff Guardrail (Right) ---
        var barriers = new GameObject("Barriers");
        barriers.transform.SetParent(track.transform, false);
        var guardrailSteel = new MeshBuilder("Cliff_GuardrailSteel");
        var edgeGlow = new MeshBuilder("Cliff_EdgeGlow");

        foreach (float side in new[] { -1f, 1f })
        {
            string sideName = side < 0f ? "L" : "R";
            for (int c = 0, chunk = 0; c < d.Count; c += BarrierChunk, chunk++)
            {
                var mb = new MeshBuilder($"Cliff_Barrier_{sideName}_{chunk:00}");
                var colMb = new MeshBuilder($"Cliff_BarrierCol_{sideName}_{chunk:00}");
                int end = Mathf.Min(c + BarrierChunk, d.Count);
                for (int i = c; i < end; i++)
                {
                    int j = (i + 1) % d.Count;
                    Vector3 bI = P(d, i, side * (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]));
                    Vector3 bJ = P(d, j, side * (side < 0f ? d.barrierLeft[j] : d.barrierRight[j]));
                    Vector3 outI = FlatRight(d, i) * side;
                    Vector3 outJ = FlatRight(d, j) * side;

                    // Concrete parapet visual (lower 0.55m on ocean side for open views, 1.15m on cliff side)
                    float wallH = side < 0f ? 1.15f : 0.55f;
                    float colH = 2.4f; // solid full-height physics wall so fast cars never tunnel or clip through
                    Vector3 inBotI = bI + Vector3.down * 0.4f, inBotJ = bJ + Vector3.down * 0.4f;
                    Vector3 inTopI = bI + Vector3.up * wallH, inTopJ = bJ + Vector3.up * wallH;
                    Vector3 outTopI = inTopI + outI * BarrierThickness, outTopJ = inTopJ + outJ * BarrierThickness;
                    Vector3 outBotI = bI + outI * BarrierThickness + Vector3.down * 3.0f;
                    Vector3 outBotJ = bJ + outJ * BarrierThickness + Vector3.down * 3.0f;

                    float v0 = i * d.spacing / 4f, v1 = (i + 1) * d.spacing / 4f;
                    mb.Quad(inBotI, inBotJ, inTopI, inTopJ, -outI, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.5f, v0), new Vector2(0.5f, v1));
                    mb.Quad(inTopI, inTopJ, outTopI, outTopJ, Vector3.up, 0, new Vector2(0.5f, v0), new Vector2(0.5f, v1), new Vector2(0.65f, v0), new Vector2(0.65f, v1));
                    mb.Quad(outTopI, outTopJ, outBotI, outBotJ, outI, 0, new Vector2(0.65f, v0), new Vector2(0.65f, v1), new Vector2(1f, v0), new Vector2(1f, v1));

                    // Thick solid physics barrier volume (2.4m tall x 1.0m thick) on both sides
                    Vector3 cInBotI = bI + Vector3.down * 0.5f, cInBotJ = bJ + Vector3.down * 0.5f;
                    Vector3 cInTopI = bI + Vector3.up * colH, cInTopJ = bJ + Vector3.up * colH;
                    Vector3 cOutTopI = cInTopI + outI * 1.0f, cOutTopJ = cInTopJ + outJ * 1.0f;
                    Vector3 cOutBotI = cInBotI + outI * 1.0f, cOutBotJ = cInBotJ + outJ * 1.0f;
                    colMb.Quad(cInBotI, cInBotJ, cInTopI, cInTopJ, -outI, 0);
                    colMb.Quad(cInTopI, cInTopJ, cOutTopI, cOutTopJ, Vector3.up, 0);
                    colMb.Quad(cOutTopI, cOutTopJ, cOutBotI, cOutBotJ, outI, 0);

                    // Open steel guardrail posts & double rail on ocean side
                    if (side > 0f)
                    {
                        if (i % 2 == 0)
                            AddBox(guardrailSteel, bI + outI * 0.25f + Vector3.up * 0.65f, d.tangent[i], FlatRight(d, i), Vector3.up, 0.12f, 1.15f, 0.12f);
                        Vector3 railI = bI + outI * 0.18f + Vector3.up * 0.92f;
                        Vector3 railJ = bJ + outJ * 0.18f + Vector3.up * 0.92f;
                        guardrailSteel.Quad(railI, railJ, railI + Vector3.up * 0.16f, railJ + Vector3.up * 0.16f, -outI, 0);
                        guardrailSteel.Quad(railI + Vector3.up * 0.16f, railJ + Vector3.up * 0.16f, railI + outI * 0.14f + Vector3.up * 0.16f, railJ + outJ * 0.14f + Vector3.up * 0.16f, Vector3.up, 0);
                    }

                    // Glowing cyan cliff-edge beacons every 8 stations on tight corners
                    if (i % 8 == 0 && Mathf.Abs(d.curvature[i]) > 0.004f)
                    {
                        AddBox(edgeGlow, bI - outI * 0.04f + Vector3.up * (wallH + 0.12f), d.tangent[i], FlatRight(d, i), Vector3.up, 0.12f, 0.14f, 1.4f);
                    }
                }
                Make(barriers, mb.Name, mb, concreteMat, generated, collider: false);
                var colMesh = PulseAssets.SaveMesh(colMb.Build(), GeneratedFolder);
                generated.Add(colMesh.name);
                var colGo = new GameObject(colMb.Name);
                colGo.transform.SetParent(barriers.transform, false);
                colGo.isStatic = true;
                var mc = colGo.AddComponent<MeshCollider>();
                mc.sharedMesh = colMesh;
                mc.sharedMaterial = barrierPhys;
            }
        }
        Make(barriers, "GuardrailSteel", guardrailSteel, steelMat, generated, collider: false);
        if (edgeGlow.QuadCount > 0)
            Make(barriers, "CliffEdgeGlow", edgeGlow, cyanGlowMat, generated, collider: false, castShadows: false);

        // --- 7. Towering Coastal Cliffs, Plunging Sea Cliffs & Canyon Spires ---
        BuildCliffsAndOcean(track, d, generated, cliffMat, oceanMat, barrierPhys);

        // --- 8. 6 Pulse Stunt Ramps (4 Flat Launch + 2 Twisted Barrel Roll) ---
        BuildStuntRamps(track, d, s, startIndex, generated, rampMat, steelMat, cyanGlowMat, crimsonGlowMat);

        // --- 9. Glowing Neon PULSE Arch Gates ---
        BuildPulseArches(track, d, s, startIndex, generated, carbonMat, steelMat, cyanGlowMat, crimsonGlowMat, barrierPhys);

        // --- 10. Dramatic Coastal Sunset Atmosphere ---
        ConfigureCliffSunsetAtmosphere();

        // --- 11. TrackPath Metadata ---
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
        path.trackName = "PULSE RIDGE";
        path.isStuntTrack = true;

        // --- 12. Start/Finish Gate & Spawn Point ---
        PlaceStartFinish(scene, d, s, startIndex, report);
        PlaceSpawn(scene, d, TrackGeometry.Closest(d.center, SpawnNear), report);

        RemoveStaleMeshes(generated);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(report.ToString());
    }

    // -------------------------------------------------------------------------
    // Dramatic Sculpted Coastal Cliffs, Canyon Spires & Deep-Blue Ocean
    // -------------------------------------------------------------------------
    static void BuildCliffsAndOcean(GameObject track, TrackLayout.Data d, HashSet<string> generated, Material cliffMat, Material oceanMat, PhysicsMaterial barrierPhys)
    {
        var env = new GameObject("CliffEnvironment");
        env.transform.SetParent(track.transform, false);

        var cliffs = new MeshBuilder("Cliff_MountainWalls");
        var spires = new MeshBuilder("Cliff_CanyonSpires");
        var cliffTrees = new MeshBuilder("Cliff_CoastalPines");
        var cliffTrunks = new MeshBuilder("Cliff_TreeTrunks");

        // Continuous jagged inland cliff wall (left side) & plunging coastal cliff face (right side)
        const int step = 3;
        for (int i = 0; i < d.Count; i += step)
        {
            int j = (i + step) % d.Count;
            Vector3 cI = d.center[i], cJ = d.center[j];
            Vector3 rI = FlatRight(d, i), rJ = FlatRight(d, j);

            // --- INLAND TOWERING CLIFF WALL (Left side, rising 38m - 92m above track) ---
            float offLI = d.barrierLeft[i] + 1.8f;
            float offLJ = d.barrierLeft[j] + 1.8f;
            Vector3 footLI = cI - rI * offLI + Vector3.down * 4f;
            Vector3 footLJ = cJ - rJ * offLJ + Vector3.down * 4f;

            float nI = Mathf.PerlinNoise(cI.x * 0.008f + 11f, cI.z * 0.008f + 23f);
            float nJ = Mathf.PerlinNoise(cJ.x * 0.008f + 11f, cJ.z * 0.008f + 23f);
            float hI = 36f + nI * 58f;
            float hJ = 36f + nJ * 58f;

            Vector3 midLI = cI - rI * (offLI + 18f + nI * 12f) + Vector3.up * (hI * 0.55f);
            Vector3 midLJ = cJ - rJ * (offLJ + 18f + nJ * 12f) + Vector3.up * (hJ * 0.55f);
            Vector3 peakLI = cI - rI * (offLI + 46f + nI * 22f) + Vector3.up * hI;
            Vector3 peakLJ = cJ - rJ * (offLJ + 46f + nJ * 22f) + Vector3.up * hJ;
            Vector3 backLI = cI - rI * (offLI + 115f) + Vector3.down * 18f;
            Vector3 backLJ = cJ - rJ * (offLJ + 115f) + Vector3.down * 18f;

            float v0 = i * d.spacing / 24f, v1 = (i + step) * d.spacing / 24f;
            cliffs.Quad(footLI, footLJ, midLI, midLJ, rI, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1.2f, v0), new Vector2(1.2f, v1));
            cliffs.Quad(midLI, midLJ, peakLI, peakLJ, rI, 0, new Vector2(1.2f, v0), new Vector2(1.2f, v1), new Vector2(2.4f, v0), new Vector2(2.4f, v1));
            cliffs.Quad(peakLI, peakLJ, backLI, backLJ, Vector3.up, 0, new Vector2(2.4f, v0), new Vector2(2.4f, v1), new Vector2(4.0f, v0), new Vector2(4.0f, v1));

            // --- PLUNGING COASTAL CLIFF FACE (Right side, dropping sheer down into the Ocean) ---
            float offRI = d.barrierRight[i] + 0.8f;
            float offRJ = d.barrierRight[j] + 0.8f;
            Vector3 lipRI = cI + rI * offRI + Vector3.down * 3.0f;
            Vector3 lipRJ = cJ + rJ * offRJ + Vector3.down * 3.0f;
            Vector3 seaRI = new Vector3(lipRI.x + rI.x * (16f + nI * 14f), OceanY - 4f, lipRI.z + rI.z * (16f + nI * 14f));
            Vector3 seaRJ = new Vector3(lipRJ.x + rJ.x * (16f + nJ * 14f), OceanY - 4f, lipRJ.z + rJ.z * (16f + nJ * 14f));
            cliffs.Quad(lipRI, lipRJ, seaRI, seaRJ, rI, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1.5f, v0), new Vector2(1.5f, v1));
        }

        // Dramatic Sea Stacks & Canyon Rock Spires framing the ocean and canyon plunge
        var rng = new System.Random(777);
        for (int k = 0; k < 34; k++)
        {
            int st = (k * (d.Count / 34)) % d.Count;
            Vector3 r = FlatRight(d, st);
            Vector3 f = d.tangent[st];
            float distOut = 48f + (float)rng.NextDouble() * 140f;
            Vector3 basePos = d.center[st] + r * distOut;
            basePos.y = OceanY - 6f;

            float radiusBot = 14f + (float)rng.NextDouble() * 22f;
            float radiusTop = radiusBot * (0.18f + (float)rng.NextDouble() * 0.35f);
            float height = 42f + (float)rng.NextDouble() * 78f;
            AddRockSpire(spires, basePos, f, r, radiusBot, radiusTop, height, 7, rng);
        }

        // Populate ~140 coastal pine trees perched along cliff ledges so Pulse Ridge feels lush & alive
        var treeMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffPine.mat", new Color(0.11f, 0.24f, 0.14f), 0.10f);
        var trunkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffTrunk.mat", new Color(0.28f, 0.20f, 0.14f), 0.08f);
        for (int t = 0; t < 140; t++)
        {
            int st = (t * (d.Count / 140)) % d.Count;
            Vector3 r = FlatRight(d, st), f = d.tangent[st];
            float ledgeOut = d.barrierLeft[st] + 6f + (float)rng.NextDouble() * 24f;
            float sc = 0.9f + (float)rng.NextDouble() * 1.1f;
            Vector3 tp = d.center[st] - r * ledgeOut + Vector3.up * (4f + (float)rng.NextDouble() * 18f);
            AddBox(cliffTrunks, tp + Vector3.up * (1.8f * sc), f, r, Vector3.up, 0.45f * sc, 3.6f * sc, 0.45f * sc);
            AddBox(cliffTrees, tp + Vector3.up * (4.6f * sc), f, r, Vector3.up, 3.4f * sc, 3.2f * sc, 3.4f * sc);
            AddBox(cliffTrees, tp + Vector3.up * (7.2f * sc), f, r, Vector3.up, 2.1f * sc, 2.8f * sc, 2.1f * sc);
        }

        var cliffsGo = Make(env, "CoastalCliffs", cliffs, cliffMat, generated, collider: true);
        cliffsGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        var spiresGo = Make(env, "CanyonSpires", spires, cliffMat, generated, collider: true);
        spiresGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (cliffTrunks.QuadCount > 0) Make(env, "CliffTreeTrunks", cliffTrunks, trunkMat, generated, collider: false);
        if (cliffTrees.QuadCount > 0) Make(env, "CliffPines", cliffTrees, treeMat, generated, collider: false);

        // Vast Shimmering Coastal Ocean Plane at y = OceanY
        var ocean = new MeshBuilder("Cliff_Ocean");
        Bounds b = new Bounds(d.center[0], Vector3.zero);
        foreach (var p in d.center) b.Encapsulate(p);
        float ext = Mathf.Max(b.extents.x, b.extents.z) + 1800f;
        Vector3 oc = new Vector3(b.center.x, OceanY, b.center.z);
        ocean.Quad(
            oc + new Vector3(-ext, 0f, -ext), oc + new Vector3(-ext, 0f, ext),
            oc + new Vector3(ext, 0f, -ext), oc + new Vector3(ext, 0f, ext),
            Vector3.up, 0, new Vector2(0f, 0f), new Vector2(0f, 40f), new Vector2(40f, 0f), new Vector2(40f, 40f));
        Make(env, "Ocean", ocean, oceanMat, generated, collider: false, castShadows: false);
    }

    // -------------------------------------------------------------------------
    // 6 Pulse Stunt Ramps (4 Flat Launch + 2 Twisted Barrel-Roll)
    // -------------------------------------------------------------------------
    static void BuildStuntRamps(
        GameObject track, TrackLayout.Data d, TrackLayout.Settings s, int startIndex, HashSet<string> generated,
        Material rampMat, Material steelMat, Material cyanGlowMat, Material crimsonGlowMat)
    {
        var rampsRoot = new GameObject("StuntRamps");
        rampsRoot.transform.SetParent(track.transform, false);

        // (track fraction, lateral offset, length, width, peakHeight, rampType, label)
        var specs = new (float frac, float lat, float len, float width, float height, StuntRamp.RampType type, string label)[]
        {
            (0.09f,  2.6f, 15f, 5.2f, 2.35f, StuntRamp.RampType.FlatJump,       "CLIFFSIDE LAUNCH!"),
            (0.28f, -2.6f, 16f, 5.4f, 2.55f, StuntRamp.RampType.BarrelRollRight,"SKY-RIDGE BARREL ROLL!"),
            (0.41f,  2.2f, 18f, 5.8f, 3.05f, StuntRamp.RampType.FlatJump,       "MEGA SKY JUMP!"),
            (0.58f, -2.5f, 15f, 5.2f, 2.35f, StuntRamp.RampType.FlatJump,       "CANYON PLUNGE JUMP!"),
            (0.75f,  2.6f, 16f, 5.4f, 2.55f, StuntRamp.RampType.BarrelRollLeft, "COASTAL BARREL ROLL!"),
            (0.86f, -2.2f, 17f, 5.6f, 2.85f, StuntRamp.RampType.FlatJump,       "PULSE OVERDRIVE JUMP!")
        };

        for (int idx = 0; idx < specs.Length; idx++)
        {
            var sp = specs[idx];
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(sp.frac * d.Count), d.Count);
            Vector3 fwd = d.tangent[st];
            Vector3 right = d.right[st];
            Vector3 up = d.up[st];
            Vector3 origin = d.center[st] + right * sp.lat;

            var rampMb = new MeshBuilder($"PulseRamp_{idx:00}");
            var frameMb = new MeshBuilder($"PulseRampFrame_{idx:00}");
            const int segs = 10;
            float hw = sp.width * 0.5f;

            for (int k = 0; k < segs; k++)
            {
                float t0 = k / (float)segs;
                float t1 = (k + 1) / (float)segs;
                float z0 = t0 * sp.len;
                float z1 = t1 * sp.len;

                // Smooth concave launch curve (zero harsh nose bump at entry!)
                float h0 = sp.height * Mathf.Pow(t0, 1.55f);
                float h1 = sp.height * Mathf.Pow(t1, 1.55f);

                // Barrel-roll ramps twist one lip dramatically higher like Pulse!
                float twistL0 = 0f, twistR0 = 0f, twistL1 = 0f, twistR1 = 0f;
                if (sp.type == StuntRamp.RampType.BarrelRollRight)
                {
                    twistL0 = sp.height * 0.52f * Mathf.Pow(t0, 1.7f);
                    twistL1 = sp.height * 0.52f * Mathf.Pow(t1, 1.7f);
                }
                else if (sp.type == StuntRamp.RampType.BarrelRollLeft)
                {
                    twistR0 = sp.height * 0.52f * Mathf.Pow(t0, 1.7f);
                    twistR1 = sp.height * 0.52f * Mathf.Pow(t1, 1.7f);
                }

                Vector3 l0 = origin + fwd * z0 - right * hw + up * (h0 + twistL0);
                Vector3 l1 = origin + fwd * z1 - right * hw + up * (h1 + twistL1);
                Vector3 r0 = origin + fwd * z0 + right * hw + up * (h0 + twistR0);
                Vector3 r1 = origin + fwd * z1 + right * hw + up * (h1 + twistR1);

                rampMb.Quad(l0, l1, r0, r1, up, 0,
                    new Vector2(0f, t0 * 2f), new Vector2(0f, t1 * 2f), new Vector2(1f, t0 * 2f), new Vector2(1f, t1 * 2f));

                // Side structural steel skirts down to the road surface
                Vector3 bl0 = origin + fwd * z0 - right * hw - up * 0.05f;
                Vector3 bl1 = origin + fwd * z1 - right * hw - up * 0.05f;
                Vector3 br0 = origin + fwd * z0 + right * hw - up * 0.05f;
                Vector3 br1 = origin + fwd * z1 + right * hw - up * 0.05f;
                frameMb.Quad(bl0, l0, bl1, l1, -right, 0);
                frameMb.Quad(br1, r1, br0, r0, right, 0);
            }

            // Back vertical end plate of the ramp
            Vector3 backLTop = origin + fwd * sp.len - right * hw + up * (sp.height + (sp.type == StuntRamp.RampType.BarrelRollRight ? sp.height * 0.52f : 0f));
            Vector3 backRTop = origin + fwd * sp.len + right * hw + up * (sp.height + (sp.type == StuntRamp.RampType.BarrelRollLeft ? sp.height * 0.52f : 0f));
            Vector3 backLBot = origin + fwd * sp.len - right * hw - up * 0.05f;
            Vector3 backRBot = origin + fwd * sp.len + right * hw - up * 0.05f;
            frameMb.Quad(backLBot, backLTop, backRBot, backRTop, fwd, 0);

            var rampGo = Make(rampsRoot, $"StuntRamp_{idx:00}", rampMb, rampMat, generated, collider: true);
            AddSurface(rampGo, "Asphalt", 1.0f, 0.01f);
            Make(rampGo, "Frame", frameMb, steelMat, generated, collider: true);

            // Launch Lip Trigger Box + StuntRamp component
            var trigGo = new GameObject("LaunchTrigger");
            trigGo.transform.SetParent(rampGo.transform, false);
            trigGo.transform.SetPositionAndRotation(
                origin + fwd * (sp.len * 0.88f) + up * (sp.height + 1.1f),
                Quaternion.LookRotation(fwd, up));
            var box = trigGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(sp.width + 0.6f, 2.8f, 3.8f);

            var sr = trigGo.AddComponent<StuntRamp>();
            sr.rampType = sp.type;
            sr.rampLabel = sp.label;
            sr.forwardPulseImpulse = sp.type == StuntRamp.RampType.FlatJump ? 4600f : 3800f;
            sr.upwardLiftImpulse = sp.type == StuntRamp.RampType.FlatJump ? 5200f : 6200f;
            sr.barrelRollTorque = 10500f;

            // Glowing neon beacon strips on the launch lip edges
            var glowGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(glowGo.GetComponent<Collider>());
            glowGo.name = "LipGlow";
            glowGo.transform.SetParent(rampGo.transform, false);
            glowGo.transform.SetPositionAndRotation(
                (backLTop + backRTop) * 0.5f + up * 0.05f,
                Quaternion.LookRotation(fwd, up));
            glowGo.transform.localScale = new Vector3(sp.width, 0.10f, 0.25f);
            glowGo.GetComponent<MeshRenderer>().sharedMaterial =
                sp.type == StuntRamp.RampType.FlatJump ? cyanGlowMat : crimsonGlowMat;
        }
    }

    // -------------------------------------------------------------------------
    // Glowing Neon PULSE Arch Gates (Start/Finish & Major Stunt Zones)
    // -------------------------------------------------------------------------
    static void BuildPulseArches(
        GameObject track, TrackLayout.Data d, TrackLayout.Settings s, int startIndex, HashSet<string> generated,
        Material carbonMat, Material steelMat, Material cyanGlowMat, Material crimsonGlowMat, PhysicsMaterial barrierPhys)
    {
        var arches = new GameObject("PulseArches");
        arches.transform.SetParent(track.transform, false);

        var carbon = new MeshBuilder("Cliff_ArchCarbon");
        var steel = new MeshBuilder("Cliff_ArchSteel");
        var cyan = new MeshBuilder("Cliff_ArchCyan");
        var crimson = new MeshBuilder("Cliff_ArchCrimson");

        float[] fracs = { 0.0f, 0.27f, 0.40f, 0.74f };
        for (int a = 0; a < fracs.Length; a++)
        {
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(fracs[a] * d.Count), d.Count);
            Vector3 c = d.center[st];
            Vector3 f = d.tangent[st];
            Vector3 r = FlatRight(d, st);
            float spanL = d.barrierLeft[st] + 0.8f;
            float spanR = d.barrierRight[st] + 0.8f;
            float archH = 9.5f;
            float totalW = spanL + spanR + 1.6f;
            Vector3 mid = c + r * ((spanR - spanL) * 0.5f);

            // Angled futuristic twin pylons
            AddBox(carbon, c - r * spanL + Vector3.up * (archH * 0.5f), f, r, Vector3.up, 1.3f, archH, 1.6f);
            AddBox(carbon, c + r * spanR + Vector3.up * (archH * 0.5f), f, r, Vector3.up, 1.3f, archH, 1.6f);
            // Overhead sleek beam
            AddBox(carbon, mid + Vector3.up * archH, f, r, Vector3.up, totalW, 1.35f, 1.8f);
            AddBox(steel, mid + Vector3.up * (archH + 0.75f), f, r, Vector3.up, totalW + 0.6f, 0.25f, 2.0f);

            // Blazing neon PULSE light strips (crimson at Start/Finish, electric cyan at Stunt Gates)
            var glowTarget = (a == 0) ? crimson : cyan;
            AddBox(glowTarget, mid + Vector3.up * (archH - 0.72f) - f * 0.85f, f, r, Vector3.up, totalW - 2.4f, 0.24f, 0.14f);
            AddBox(glowTarget, c - r * (spanL - 0.68f) + Vector3.up * (archH * 0.5f) - f * 0.82f, f, r, Vector3.up, 0.18f, archH - 1.2f, 0.14f);
            AddBox(glowTarget, c + r * (spanR - 0.68f) + Vector3.up * (archH * 0.5f) - f * 0.82f, f, r, Vector3.up, 0.18f, archH - 1.2f, 0.14f);
        }

        var archGo = Make(arches, "ArchCarbon", carbon, carbonMat, generated, collider: true);
        archGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        Make(arches, "ArchSteel", steel, steelMat, generated, collider: false);
        if (cyan.QuadCount > 0) Make(arches, "ArchCyanGlow", cyan, cyanGlowMat, generated, collider: false, castShadows: false);
        if (crimson.QuadCount > 0) Make(arches, "ArchCrimsonGlow", crimson, crimsonGlowMat, generated, collider: false, castShadows: false);
    }

    static void ConfigureCliffSunsetAtmosphere()
    {
        foreach (var light in Object.FindObjectsByType<Light>())
        {
            if (light.type != LightType.Directional) continue;
            light.transform.rotation = Quaternion.Euler(19f, 118f, 0f);
            light.color = new Color(1.0f, 0.84f, 0.66f);
            light.intensity = 1.65f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            break;
        }

        var skyShader = Shader.Find("Pulse/Sky");
        if (skyShader != null)
        {
            string skyPath = $"{MaterialsFolder}/CliffSunsetSky.mat";
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (skyMat == null)
            {
                PulseAssets.EnsureFolder(MaterialsFolder);
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, skyPath);
            }
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;
            DynamicGI.UpdateEnvironment();
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.58f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.68f, 0.52f, 0.44f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.22f, 0.28f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.76f, 0.68f, 0.66f);
        RenderSettings.fogDensity = 0.00055f;
    }

    // -------------------------------------------------------------------------
    // Geometry & Scene Wiring Helpers
    // -------------------------------------------------------------------------
    static void AddRockSpire(MeshBuilder mb, Vector3 baseCenter, Vector3 forward, Vector3 right, float rBot, float rTop, float height, int sides, System.Random rng)
    {
        Vector3 midCenter = baseCenter + Vector3.up * (height * 0.55f);
        Vector3 topCenter = baseCenter + Vector3.up * height;
        var jitBot = new float[sides];
        var jitMid = new float[sides];
        for (int i = 0; i < sides; i++)
        {
            jitBot[i] = 0.75f + (float)rng.NextDouble() * 0.5f;
            jitMid[i] = 0.70f + (float)rng.NextDouble() * 0.55f;
        }

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            float a0 = (i / (float)sides) * Mathf.PI * 2f;
            float a1 = (next / (float)sides) * Mathf.PI * 2f;
            Vector3 d0 = right * Mathf.Cos(a0) + forward * Mathf.Sin(a0);
            Vector3 d1 = right * Mathf.Cos(a1) + forward * Mathf.Sin(a1);

            Vector3 b0 = baseCenter + d0 * (rBot * jitBot[i]);
            Vector3 b1 = baseCenter + d1 * (rBot * jitBot[next]);
            Vector3 m0 = midCenter + d0 * (Mathf.Lerp(rBot, rTop, 0.55f) * jitMid[i]);
            Vector3 m1 = midCenter + d1 * (Mathf.Lerp(rBot, rTop, 0.55f) * jitMid[next]);
            Vector3 t0 = topCenter + d0 * rTop;
            Vector3 t1 = topCenter + d1 * rTop;
            Vector3 outDir = (d0 + d1).normalized;

            mb.Quad(b0, m0, b1, m1, outDir, 0, new Vector2(0f, 0f), new Vector2(0f, 1.5f), new Vector2(1f, 0f), new Vector2(1f, 1.5f));
            mb.Quad(m0, t0, m1, t1, outDir, 0, new Vector2(0f, 1.5f), new Vector2(0f, 3f), new Vector2(1f, 1.5f), new Vector2(1f, 3f));
        }
    }

    static void AddBox(MeshBuilder mb, Vector3 center, Vector3 forward, Vector3 right, Vector3 up, float sx, float sy, float sz)
    {
        Vector3 hx = right * (sx * 0.5f), hy = up * (sy * 0.5f), hz = forward * (sz * 0.5f);
        Vector3 p000 = center - hx - hy - hz, p100 = center + hx - hy - hz;
        Vector3 p010 = center - hx + hy - hz, p110 = center + hx + hy - hz;
        Vector3 p001 = center - hx - hy + hz, p101 = center + hx - hy + hz;
        Vector3 p011 = center - hx + hy + hz, p111 = center + hx + hy + hz;

        mb.Quad(p010, p011, p110, p111, up, 0);
        mb.Quad(p000, p100, p001, p101, -up, 0);
        mb.Quad(p000, p010, p100, p110, -forward, 0);
        mb.Quad(p101, p111, p001, p011, forward, 0);
        mb.Quad(p001, p011, p000, p010, -right, 0);
        mb.Quad(p100, p110, p101, p111, right, 0);
    }

    static Vector3 P(TrackLayout.Data d, int i, float lateral, float lift = 0f)
        => d.center[i] + d.right[i] * lateral + d.up[i] * lift;

    static Vector3 FlatRight(TrackLayout.Data d, int i)
    {
        Vector3 r = d.right[i];
        r.y = 0f;
        return r.normalized;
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

    static void PlaceStartFinish(Scene scene, TrackLayout.Data d, TrackLayout.Settings s, int i, StringBuilder report)
    {
        var finish = Object.FindAnyObjectByType<FinishLine>();
        GameObject go = finish != null ? finish.gameObject : scene.GetRootGameObjects().FirstOrDefault(g => g.name == "StartFinish");
        if (go == null) go = new GameObject("StartFinish");
        go.transform.SetPositionAndRotation(d.center[i], Quaternion.LookRotation(d.tangent[i], Vector3.up));
        go.transform.localScale = Vector3.one;

        var box = go.GetComponent<BoxCollider>() ?? go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(2f * (s.halfWidth + s.curbWidth) + 2f, 6f, 2f);
        box.center = new Vector3(0f, 3f, 0f);

        var fl = go.GetComponent<FinishLine>() ?? go.AddComponent<FinishLine>();
        var rm = Object.FindAnyObjectByType<RaceManager>();
        if (fl.raceManager == null && rm != null) fl.raceManager = rm;
        report.AppendLine($"Start/Finish gate placed at station {i} {d.center[i]}.");
    }

    static void PlaceSpawn(Scene scene, TrackLayout.Data d, int i, StringBuilder report)
    {
        var spawn = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "SpawnPoint");
        if (spawn == null) spawn = new GameObject("SpawnPoint");
        Vector3 pos = d.center[i] + Vector3.up * 0.45f;
        Quaternion rot = Quaternion.LookRotation(d.tangent[i], Vector3.up);
        spawn.transform.SetPositionAndRotation(pos, rot);

        var car = Object.FindAnyObjectByType<CarController>();
        if (car != null)
        {
            car.spawnPoint = spawn.transform;
            car.transform.SetPositionAndRotation(pos, rot);
        }
        report.AppendLine($"Spawn point placed at station {i} {pos}.");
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
