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
// "PULSE RIDGE" — a ~3.15 km high-altitude Mediterranean / Big Sur coastal cliffside stunt highway:
//   - Mountain cliffside welded directly to the left road edge (zero gap — cars can NEVER fall behind the wall!)
//   - Layered stratified cliffs, terraced alpine grass benches, roadside boulders & 2 dramatic rock-cut gallery overhangs
//   - ~220 surface-grounded multi-tiered conical coastal pines & Mediterranean cypresses (ZERO floating trees!)
//   - Cable-stayed viaduct bridge towers, coastal sunset highway lamps, cliffside spectator decks & 2 coastal lighthouses
//   - Shimmering ocean with white surf foam rings around sea stacks & cliff bases
//   - 6 Pulse Stunt Ramps (4 Flat Launch + 2 Twisted Barrel-Roll) & glowing neon PULSE Arch Gates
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

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        var baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(baseScene, CliffScenePath);
        var scene = EditorSceneManager.OpenScene(CliffScenePath, OpenSceneMode.Single);

        RebuildInActiveScene(scene);
        EditorSceneManager.SaveScene(scene, CliffScenePath);
        RegisterScenesInBuildSettings();

        Debug.Log($"Pulse: Built & saved '{CliffScenePath}' (PULSE RIDGE — Welded Mountain Cliffs, Grounded Pines & Coastal Landmarks)!");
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
            if (list[i].path == path) { list[i].enabled = true; return; }
        }
        list.Add(new EditorBuildSettingsScene(path, true));
    }

    static void RebuildInActiveScene(Scene scene)
    {
        var s = TrackLayout.Settings.CliffStunt;
        var d = TrackLayout.Build(TrackLayout.CliffStuntCircuit, s);

        var report = new StringBuilder("Pulse > Build Cliff Stunt Track (PULSE RIDGE — Master Pass)\n");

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
        PulseAssets.GrassTextures(TexturesFolder, out var grassTex, out var grassN);
        var rampTex = PulseAssets.StuntRampTexture($"{TexturesFolder}/PulseStuntRamp.png");
        var checkTex = PulseAssets.CheckeredTexture($"{TexturesFolder}/PulseCheckered.png");

        var roadMat        = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffRoad.mat", new Color(0.92f, 0.92f, 0.96f), 1.0f, asphaltTex, 0f, asphaltN, 0.9f, asphaltMS);
        var curbMat        = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffCurb.mat", Color.white, 0.34f, curbTex, 0f, curbN, 1.25f);
        var concreteMat    = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffConcrete.mat", new Color(0.76f, 0.74f, 0.72f), 0.18f, concreteTex, 0f, concreteN, 1.1f);
        var cliffMat       = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffRock.mat", Color.white, 0.10f, cliffTex, 0f, cliffN, 1.9f);
        var cliffGrassMat  = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffAlpineGrass.mat", new Color(0.78f, 0.84f, 0.68f), 0.08f, grassTex, 0f, grassN, 1.4f);
        var boulderMat     = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffBoulder.mat", new Color(0.76f, 0.72f, 0.68f), 0.14f, cliffTex, 0f, cliffN, 1.5f);
        var pineDarkMat    = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffPine.mat", new Color(0.11f, 0.25f, 0.14f), 0.08f);
        var pineSunMat     = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffPineSunlit.mat", new Color(0.19f, 0.34f, 0.16f), 0.10f);
        var trunkMat       = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffTrunk.mat", new Color(0.28f, 0.19f, 0.12f), 0.08f);
        var steelMat       = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffSteel.mat", new Color(0.18f, 0.21f, 0.26f), 0.62f, null, 0.82f);
        var carbonMat      = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffCarbon.mat", new Color(0.07f, 0.08f, 0.10f), 0.48f, null, 0.30f);
        var woodDeckMat    = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffWoodDeck.mat", new Color(0.46f, 0.30f, 0.18f), 0.24f);
        var lighthouseWMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffLighthouseWhite.mat", new Color(0.94f, 0.93f, 0.90f), 0.22f);
        var lighthouseRMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffLighthouseRed.mat", new Color(0.84f, 0.14f, 0.12f), 0.25f);
        var lineMat        = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffLines.mat", new Color(0.95f, 0.95f, 0.92f), 0.25f);
        var checkMat       = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffCheckered.mat", Color.white, 0.28f, checkTex);
        var rampMat        = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseRampDeck.mat", Color.white, 0.45f, rampTex, 0.18f, emission: new Color(0.08f, 0.55f, 0.72f));
        var cyanGlowMat    = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCyanGlow.mat", new Color(0.14f, 0.90f, 1.0f), 0.7f, emission: new Color(0.30f, 2.4f, 3.2f));
        var crimsonGlowMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseCrimsonGlow.mat", new Color(1.0f, 0.18f, 0.14f), 0.7f, emission: new Color(2.8f, 0.32f, 0.18f));
        var warmLampMat    = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffWarmLamp.mat", new Color(1.0f, 0.82f, 0.48f), 0.5f, emission: new Color(2.8f, 1.85f, 0.75f));
        var oceanMat       = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffOcean.mat", new Color(0.03f, 0.16f, 0.28f), 0.92f, null, 0.22f);
        var surfFoamMat    = PulseAssets.LitMaterial($"{MaterialsFolder}/CliffSurfFoam.mat", new Color(0.90f, 0.95f, 0.98f, 0.58f), 0.30f, transparent: true, doubleSided: true);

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

            foreach (float lat in new[] { -5.2f, 5.2f })
            {
                Vector3 pTop = c + r * lat;
                pTop.y = topY;
                Vector3 pCenter = new Vector3(pTop.x, botY + h * 0.5f, pTop.z);
                AddBox(piers, pCenter, f, r, Vector3.up, 2.2f, h, 3.4f);
            }
            Vector3 capPos = new Vector3(c.x, topY - 1.2f, c.z);
            AddBox(piers, capPos, f, r, Vector3.up, 16.0f, 2.2f, 3.6f);
        }
        var piersGo = Make(track, "ViaductPiers", piers, concreteMat, generated, collider: true);
        piersGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;

        // --- 4. Edge Lines, Dashed Highway Centerline, Starting Grid & Checkered Start/Finish ---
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
        // Coastal highway dashed centerline for strong speed reference
        for (int i = 0; i < d.Count; i++)
        {
            if ((i % 4) >= 2) continue;
            int j = (i + 1) % d.Count;
            lines.Quad(P(d, i, -0.07f, 0.008f), P(d, j, -0.07f, 0.008f),
                       P(d, i,  0.07f, 0.008f), P(d, j,  0.07f, 0.008f), d.up[i], 0);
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

                    float wallH = side < 0f ? 1.15f : 0.55f;
                    // Extra-tall invisible catch-wall on mountain side (14m) & generous ocean-side safety wall (4.2m)
                    // so high-flying stunt ramp cars deflect cleanly back onto the highway instead of falling!
                    float colH = side < 0f ? 14.0f : 4.2f;
                    Vector3 inBotI = bI + Vector3.down * 0.4f, inBotJ = bJ + Vector3.down * 0.4f;
                    Vector3 inTopI = bI + Vector3.up * wallH, inTopJ = bJ + Vector3.up * wallH;
                    Vector3 outTopI = inTopI + outI * BarrierThickness, outTopJ = inTopJ + outJ * BarrierThickness;
                    Vector3 outBotI = bI + outI * BarrierThickness + Vector3.down * 3.0f;
                    Vector3 outBotJ = bJ + outJ * BarrierThickness + Vector3.down * 3.0f;

                    float v0 = i * d.spacing / 4f, v1 = (i + 1) * d.spacing / 4f;
                    mb.Quad(inBotI, inBotJ, inTopI, inTopJ, -outI, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.5f, v0), new Vector2(0.5f, v1));
                    mb.Quad(inTopI, inTopJ, outTopI, outTopJ, Vector3.up, 0, new Vector2(0.5f, v0), new Vector2(0.5f, v1), new Vector2(0.65f, v0), new Vector2(0.65f, v1));
                    mb.Quad(outTopI, outTopJ, outBotI, outBotJ, outI, 0, new Vector2(0.65f, v0), new Vector2(0.65f, v1), new Vector2(1f, v0), new Vector2(1f, v1));

                    Vector3 cInBotI = bI + Vector3.down * 0.5f, cInBotJ = bJ + Vector3.down * 0.5f;
                    Vector3 cInTopI = bI + Vector3.up * colH, cInTopJ = bJ + Vector3.up * colH;
                    Vector3 cOutTopI = cInTopI + outI * 1.4f, cOutTopJ = cInTopJ + outJ * 1.4f;
                    Vector3 cOutBotI = cInBotI + outI * 1.4f, cOutBotJ = cInBotJ + outJ * 1.4f;
                    colMb.Quad(cInBotI, cInBotJ, cInTopI, cInTopJ, -outI, 0);
                    colMb.Quad(cInTopI, cInTopJ, cOutTopI, cOutTopJ, Vector3.up, 0);
                    colMb.Quad(cOutTopI, cOutTopJ, cOutBotI, cOutBotJ, outI, 0);

                    if (side > 0f)
                    {
                        if (i % 2 == 0)
                            AddBox(guardrailSteel, bI + outI * 0.25f + Vector3.up * 0.65f, d.tangent[i], FlatRight(d, i), Vector3.up, 0.12f, 1.15f, 0.12f);
                        Vector3 railI = bI + outI * 0.18f + Vector3.up * 0.92f;
                        Vector3 railJ = bJ + outJ * 0.18f + Vector3.up * 0.92f;
                        guardrailSteel.Quad(railI, railJ, railI + Vector3.up * 0.16f, railJ + Vector3.up * 0.16f, -outI, 0);
                        guardrailSteel.Quad(railI + Vector3.up * 0.16f, railJ + Vector3.up * 0.16f, railI + outI * 0.14f + Vector3.up * 0.16f, railJ + outJ * 0.14f + Vector3.up * 0.16f, Vector3.up, 0);
                    }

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

        // --- 7. Road-Welded Mountain Cliffs, Terraced Alpine Benches, Grounded Conical Pines, Boulders, Lighthouses & Ocean ---
        BuildWeldedCliffsAndScenery(track, d, startIndex, generated,
            cliffMat, cliffGrassMat, boulderMat, pineDarkMat, pineSunMat, trunkMat,
            concreteMat, steelMat, woodDeckMat, lighthouseWMat, lighthouseRMat, warmLampMat, oceanMat, surfFoamMat, barrierPhys);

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
    // Road-Welded Mountain Cliffs, Exact-Surface Grounded Pines, Coastal Landmarks & Ocean
    // -------------------------------------------------------------------------
    static void BuildWeldedCliffsAndScenery(
        GameObject track, TrackLayout.Data d, int startIndex, HashSet<string> generated,
        Material cliffMat, Material cliffGrassMat, Material boulderMat,
        Material pineDarkMat, Material pineSunMat, Material trunkMat,
        Material concreteMat, Material steelMat, Material woodDeckMat,
        Material lighthouseWMat, Material lighthouseRMat, Material warmLampMat,
        Material oceanMat, Material surfFoamMat, PhysicsMaterial barrierPhys)
    {
        var env = new GameObject("CliffEnvironment");
        env.transform.SetParent(track.transform, false);

        var cliffs      = new MeshBuilder("Cliff_MountainWalls");
        var grassBench  = new MeshBuilder("Cliff_AlpineTerraces");
        var boulders    = new MeshBuilder("Cliff_RoadsideBoulders");
        var spires      = new MeshBuilder("Cliff_CanyonSpires");
        var surfFoam    = new MeshBuilder("Cliff_SurfFoam");
        var pinesDark   = new MeshBuilder("Cliff_PinesDark");
        var pinesSun    = new MeshBuilder("Cliff_PinesSunlit");
        var trunks      = new MeshBuilder("Cliff_TreeTrunks");
        var propsSteel  = new MeshBuilder("Cliff_CoastalSteel");
        var propsWood   = new MeshBuilder("Cliff_CoastalWood");
        var propsConc   = new MeshBuilder("Cliff_CoastalConcrete");
        var propsWhite  = new MeshBuilder("Cliff_LighthouseWhite");
        var propsRed    = new MeshBuilder("Cliff_LighthouseRed");
        var warmLamps   = new MeshBuilder("Cliff_WarmLamps");

        // Precompute exact cliff cross-section profiles at every station so trees & boulders sit 100% GROUNDED!
        int N = d.Count;
        var pWeld  = new Vector3[N]; // Welded directly to the left road shoulder/retaining wall (ZERO gap!)
        var pShelf = new Vector3[N]; // Steep lower rock face rising right behind the wall
        var pBench = new Vector3[N]; // Lush sloped grassy alpine terrace bench (where pines naturally grow!)
        var pMid   = new Vector3[N]; // Dramatic upper stratified cliff face
        var pPeak  = new Vector3[N]; // Towering jagged mountain ridge crest
        var pBack  = new Vector3[N]; // Mountain backslope

        for (int i = 0; i < N; i++)
        {
            Vector3 c = d.center[i];
            Vector3 r = FlatRight(d, i);
            float nA = Mathf.PerlinNoise(c.x * 0.0085f + 11f, c.z * 0.0085f + 23f);
            float nB = Mathf.PerlinNoise(c.x * 0.022f + 41f,  c.z * 0.022f + 7f);
            float hTotal = 42f + nA * 64f + nB * 14f;

            // WELDED DIRECTLY TO THE LEFT BARRIER EDGE (barrierLeft - 0.15m) so cars can NEVER fall behind the wall!
            float offWeld = d.barrierLeft[i] - 0.15f;
            pWeld[i]  = c - r * offWeld + Vector3.down * 1.4f;
            pShelf[i] = c - r * (offWeld + 2.6f + nB * 2.4f) + Vector3.up * (5.2f + nB * 4.5f);
            pBench[i] = c - r * (offWeld + 14.5f + nA * 8.0f) + Vector3.up * (10.5f + nA * 7.5f);
            pMid[i]   = c - r * (offWeld + 28.0f + nA * 14.0f) + Vector3.up * (hTotal * 0.62f);
            pPeak[i]  = c - r * (offWeld + 56.0f + nA * 24.0f) + Vector3.up * hTotal;
            pBack[i]  = c - r * (offWeld + 135.0f) + Vector3.down * 20f;
        }

        const int step = 2; // Higher-resolution mesh for smooth natural mountain contours
        for (int i = 0; i < N; i += step)
        {
            int j = (i + step) % N;
            Vector3 cI = d.center[i], cJ = d.center[j];
            Vector3 rI = FlatRight(d, i), rJ = FlatRight(d, j);
            float nI = Mathf.PerlinNoise(cI.x * 0.009f + 11f, cI.z * 0.009f + 23f);
            float nJ = Mathf.PerlinNoise(cJ.x * 0.009f + 11f, cJ.z * 0.009f + 23f);
            float v0 = i * d.spacing / 22f, v1 = (i + step) * d.spacing / 22f;

            // Left Mountain: Welded Rock Face -> Lush Grassy Alpine Terrace -> Upper Cliff -> Ridge Peak -> Backslope
            cliffs.Quad(pWeld[i], pWeld[j], pShelf[i], pShelf[j], rI, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(0.55f, v0), new Vector2(0.55f, v1));
            grassBench.Quad(pShelf[i], pShelf[j], pBench[i], pBench[j], Vector3.up, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1.1f, v0), new Vector2(1.1f, v1));
            cliffs.Quad(pBench[i], pBench[j], pMid[i], pMid[j], rI, 0, new Vector2(0.8f, v0), new Vector2(0.8f, v1), new Vector2(2.2f, v0), new Vector2(2.2f, v1));
            cliffs.Quad(pMid[i], pMid[j], pPeak[i], pPeak[j], rI, 0, new Vector2(2.2f, v0), new Vector2(2.2f, v1), new Vector2(3.6f, v0), new Vector2(3.6f, v1));
            cliffs.Quad(pPeak[i], pPeak[j], pBack[i], pBack[j], Vector3.up, 0, new Vector2(3.6f, v0), new Vector2(3.6f, v1), new Vector2(5.2f, v0), new Vector2(5.2f, v1));

            // Right Side: Plunging Coastal Cliff Face dropping sheer into the Ocean + White Surf Foam strip at sea level!
            float offRI = d.barrierRight[i] + 0.55f;
            float offRJ = d.barrierRight[j] + 0.55f;
            Vector3 lipRI = cI + rI * offRI + Vector3.down * 2.8f;
            Vector3 lipRJ = cJ + rJ * offRJ + Vector3.down * 2.8f;
            Vector3 seaRI = new Vector3(lipRI.x + rI.x * (16f + nI * 14f), OceanY - 4f, lipRI.z + rI.z * (16f + nI * 14f));
            Vector3 seaRJ = new Vector3(lipRJ.x + rJ.x * (16f + nJ * 14f), OceanY - 4f, lipRJ.z + rJ.z * (16f + nJ * 14f));
            cliffs.Quad(lipRI, lipRJ, seaRI, seaRJ, rI, 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1.6f, v0), new Vector2(1.6f, v1));

            // Ocean surf foam ribbon hugging the cliff base
            Vector3 foamInI = new Vector3(seaRI.x - rI.x * 2.0f, OceanY + 0.08f, seaRI.z - rI.z * 2.0f);
            Vector3 foamInJ = new Vector3(seaRJ.x - rJ.x * 2.0f, OceanY + 0.08f, seaRJ.z - rJ.z * 2.0f);
            Vector3 foamOutI = foamInI + rI * (4.5f + nI * 3.5f);
            Vector3 foamOutJ = foamInJ + rJ * (4.5f + nJ * 3.5f);
            surfFoam.Quad(foamInI, foamInJ, foamOutI, foamOutJ, Vector3.up, 0);
        }

        var rng = new System.Random(2026);

        // --- GROUNDED MULTI-TIERED CONICAL COASTAL PINES (Zero floating trees!) ---
        // Clustered naturally in organic groves along the grassy alpine terrace bench (pShelf -> pBench) & upper ledges
        for (int i = 0; i < N; i += 4)
        {
            Vector3 c = d.center[i];
            float groveDensity = Mathf.PerlinNoise(c.x * 0.015f + 77f, c.z * 0.015f + 13f);
            if (groveDensity < 0.34f) continue; // Natural rocky clearings between lush pine groves!

            int clusterCount = groveDensity > 0.65f ? 3 : 2;
            Vector3 f = d.tangent[i], r = FlatRight(d, i);
            for (int t = 0; t < clusterCount; t++)
            {
                // Interpolate strictly ON the actual grassy terrace surface between pShelf and pBench (or upper ridge)
                float lerpBench = 0.14f + (float)rng.NextDouble() * 0.82f;
                Vector3 groundPos = Vector3.Lerp(pShelf[i], pBench[i], lerpBench);
                // Embed trunk root 0.65m into the slope so it NEVER floats on steep angles!
                groundPos += f * (((float)rng.NextDouble() - 0.5f) * 3.8f) + Vector3.down * 0.65f;

                float scale = 0.85f + (float)rng.NextDouble() * 1.15f;
                var foliageTarget = ((i + t) % 3 == 0) ? pinesSun : pinesDark;
                AddCoastalPine(trunks, foliageTarget, groundPos, f, r, scale, rng);
            }
        }

        // --- NATURAL ROADSIDE BOULDERS & SCREE TUCKED AT THE MOUNTAIN BASE ---
        for (int i = 0; i < N; i += 7)
        {
            if (rng.NextDouble() < 0.35) continue;
            Vector3 f = d.tangent[i], r = FlatRight(d, i);
            float tSurf = 0.10f + (float)rng.NextDouble() * 0.45f;
            Vector3 bPos = Vector3.Lerp(pWeld[i], pShelf[i], tSurf) + Vector3.up * 0.35f;
            float rad = 1.1f + (float)rng.NextDouble() * 1.9f;
            float bh  = 0.9f + (float)rng.NextDouble() * 1.6f;
            AddRockSpire(boulders, bPos - Vector3.up * 0.8f, f, r, rad, rad * 0.55f, bh + 0.8f, 6, rng);
        }

        // --- 2 DRAMATIC ROCK-CUT COASTAL GALLERY OVERHANGS (Highway carved into the mountain!) ---
        float[] galleryFracs = { 0.19f, 0.64f };
        foreach (float gFrac in galleryFracs)
        {
            int gStart = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(gFrac * N), N);
            const int gLen = 14;
            for (int k = 0; k < gLen; k++)
            {
                int i = TrackGeometry.Wrap(gStart + k, N);
                int j = TrackGeometry.Wrap(gStart + k + 1, N);
                Vector3 cI = d.center[i], cJ = d.center[j];
                Vector3 fI = d.tangent[i], rI = FlatRight(d, i), rJ = FlatRight(d, j);
                float hRoof = 6.8f;

                // Heavy concrete gallery roof slab jutting from the cliffside out over the highway
                Vector3 inI = cI - rI * (d.barrierLeft[i] + 1.5f) + Vector3.up * hRoof;
                Vector3 inJ = cJ - rJ * (d.barrierLeft[j] + 1.5f) + Vector3.up * hRoof;
                Vector3 outI = cI + rI * (d.barrierRight[i] + 0.6f) + Vector3.up * hRoof;
                Vector3 outJ = cJ + rJ * (d.barrierRight[j] + 0.6f) + Vector3.up * hRoof;
                propsConc.Quad(inI, inJ, outI, outJ, Vector3.down, 0);
                propsConc.Quad(inI + Vector3.up * 1.6f, inJ + Vector3.up * 1.6f, outI + Vector3.up * 1.6f, outJ + Vector3.up * 1.6f, Vector3.up, 0);
                propsConc.Quad(outI, outJ, outI + Vector3.up * 1.6f, outJ + Vector3.up * 1.6f, rI, 0);

                // Dramatic open-air ocean-side concrete gallery pillars every 2 stations
                if (k % 2 == 0)
                {
                    Vector3 colPos = cI + rI * (d.barrierRight[i] + 0.35f) + Vector3.up * (hRoof * 0.5f);
                    AddBox(propsConc, colPos, fI, rI, Vector3.up, 0.85f, hRoof, 0.95f);
                    // Warm golden gallery ceiling light fixture inside the overhang
                    AddBox(warmLamps, cI + Vector3.up * (hRoof - 0.08f), fI, rI, Vector3.up, 2.2f, 0.14f, 0.45f);
                }
            }
        }

        // --- SCENIC COASTAL HIGHWAY STREETLAMPS, CABLE-STAYED BRIDGE TOWERS & OVERLOOK DECKS ---
        for (int i = 0; i < N; i += 14)
        {
            Vector3 c = d.center[i], f = d.tangent[i], r = FlatRight(d, i);
            Vector3 poleBase = c - r * (d.barrierLeft[i] + 0.35f);
            AddBox(propsSteel, poleBase + Vector3.up * 3.8f, f, r, Vector3.up, 0.14f, 7.6f, 0.14f);
            AddBox(propsSteel, poleBase + r * 1.25f + Vector3.up * 7.5f, f, r, Vector3.up, 2.6f, 0.12f, 0.14f);
            AddBox(warmLamps,  poleBase + r * 2.25f + Vector3.up * 7.38f, f, r, Vector3.up, 0.95f, 0.12f, 0.32f);
        }

        // 3 Cantilevered Coastal Overlook Viewing Decks + Pergolas along the ocean side
        float[] deckFracs = { 0.13f, 0.48f, 0.81f };
        foreach (float dFrac in deckFracs)
        {
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(dFrac * N), N);
            Vector3 c = d.center[st], f = d.tangent[st], r = FlatRight(d, st);
            Vector3 deckPos = c + r * (d.barrierRight[st] + 4.4f) + Vector3.up * 0.15f;
            AddBox(propsWood,  deckPos, f, r, Vector3.up, 7.2f, 0.32f, 16.0f);
            AddBox(propsSteel, deckPos + r * 3.45f + Vector3.up * 0.65f, f, r, Vector3.up, 0.12f, 1.1f, 15.8f);
            // Sleek cantilevered shade roof + warm deck light strip
            AddBox(propsSteel, deckPos + r * 2.9f + Vector3.up * 2.2f + f * 6.5f, f, r, Vector3.up, 0.22f, 4.2f, 0.22f);
            AddBox(propsSteel, deckPos + r * 2.9f + Vector3.up * 2.2f - f * 6.5f, f, r, Vector3.up, 0.22f, 4.2f, 0.22f);
            AddBox(propsWood,  deckPos + r * 1.6f + Vector3.up * 4.2f, f, r, Vector3.up, 4.2f, 0.22f, 14.2f);
            AddBox(warmLamps,  deckPos + r * 1.6f + Vector3.up * 4.02f, f, r, Vector3.up, 0.25f, 0.12f, 12.0f);
        }

        // Iconic Cable-Stayed Sky-Bridge Twin Pylons at the highest coastal straight (frac 0.35)
        {
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(0.35f * N), N);
            Vector3 c = d.center[st], f = d.tangent[st], r = FlatRight(d, st);
            float pH = 42f;
            foreach (float side in new[] { -1f, 1f })
            {
                float off = (side < 0f ? d.barrierLeft[st] : d.barrierRight[st]) + 1.2f;
                Vector3 pBase = c + r * (side * off);
                AddBox(propsConc, pBase + Vector3.up * (pH * 0.5f - 4f), f, r, Vector3.up, 1.8f, pH, 2.4f);
                // Diagonal stay cables fanning out along the bridge deck
                for (int cab = 1; cab <= 4; cab++)
                {
                    Vector3 anchorTop = pBase + Vector3.up * (pH - 6f - cab * 3.2f);
                    foreach (float dir in new[] { -1f, 1f })
                    {
                        Vector3 anchorDeck = pBase + f * (dir * cab * 9.5f) + Vector3.up * 0.5f;
                        Vector3 mid = (anchorTop + anchorDeck) * 0.5f;
                        Vector3 span = anchorTop - anchorDeck;
                        Quaternion rot = Quaternion.LookRotation(span.normalized, Vector3.up);
                        AddOrientedBox(propsSteel, mid, rot, new Vector3(0.11f, 0.11f, span.magnitude));
                    }
                }
            }
            // Cross-beam linking the twin cable-stayed towers + aviation beacon strip
            AddBox(propsConc, c + Vector3.up * (pH - 7f), f, r, Vector3.up, d.barrierLeft[st] + d.barrierRight[st] + 3.6f, 1.6f, 1.8f);
            AddBox(warmLamps, c + Vector3.up * (pH - 5.2f), f, r, Vector3.up, 2.4f, 0.35f, 0.45f);
        }

        // --- DRAMATIC SEA STACKS, COASTAL PINES ON HEADLANDS & 2 ICONIC LIGHTHOUSES ---
        for (int k = 0; k < 34; k++)
        {
            int st = (k * (N / 34)) % N;
            Vector3 r = FlatRight(d, st), f = d.tangent[st];
            float distOut = 48f + (float)rng.NextDouble() * 145f;
            Vector3 basePos = d.center[st] + r * distOut;
            basePos.y = OceanY - 6f;

            float radiusBot = 14f + (float)rng.NextDouble() * 22f;
            float radiusTop = radiusBot * (0.24f + (float)rng.NextDouble() * 0.32f);
            float height = 42f + (float)rng.NextDouble() * 72f;
            AddRockSpire(spires, basePos, f, r, radiusBot, radiusTop, height, 7, rng);

            // White ocean surf foam ring around the base of every sea stack!
            AddFoamRing(surfFoam, new Vector3(basePos.x, OceanY + 0.10f, basePos.z), radiusBot * 0.92f, radiusBot * 1.28f, 10);

            // Plant 2 coastal pines cleanly on top of broader sea-stack islands!
            Vector3 summit = basePos + Vector3.up * (height - 0.5f);
            if (k == 5 || k == 21)
            {
                // Iconic White & Crimson Striped Coastal Lighthouse perched on prominent headland!
                AddLighthouse(propsWhite, propsRed, propsSteel, warmLamps, summit, f, r);
            }
            else if (radiusTop > 4.5f)
            {
                AddCoastalPine(trunks, pinesSun, summit, f, r, 1.25f, rng);
                AddCoastalPine(trunks, pinesDark, summit + r * 2.5f - Vector3.up * 0.4f, f, r, 0.95f, rng);
            }
        }

        // Build & register all meshes
        var cliffsGo = Make(env, "CoastalCliffs", cliffs, cliffMat, generated, collider: true);
        cliffsGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (grassBench.QuadCount > 0) Make(env, "AlpineTerraces", grassBench, cliffGrassMat, generated, collider: true);
        if (boulders.QuadCount > 0)   Make(env, "RoadsideBoulders", boulders, boulderMat, generated, collider: false);
        var spiresGo = Make(env, "CanyonSpires", spires, cliffMat, generated, collider: true);
        spiresGo.GetComponent<MeshCollider>().sharedMaterial = barrierPhys;

        if (trunks.QuadCount > 0)     Make(env, "CliffTreeTrunks", trunks, trunkMat, generated, collider: false);
        if (pinesDark.QuadCount > 0)  Make(env, "CliffPinesDark", pinesDark, pineDarkMat, generated, collider: false);
        if (pinesSun.QuadCount > 0)   Make(env, "CliffPinesSunlit", pinesSun, pineSunMat, generated, collider: false);
        if (propsSteel.QuadCount > 0) Make(env, "CoastalSteelProps", propsSteel, steelMat, generated, collider: false);
        if (propsWood.QuadCount > 0)  Make(env, "CoastalWoodDecks", propsWood, woodDeckMat, generated, collider: false);
        if (propsConc.QuadCount > 0)  Make(env, "CoastalGalleriesAndTowers", propsConc, concreteMat, generated, collider: true);
        if (propsWhite.QuadCount > 0) Make(env, "LighthousesWhite", propsWhite, lighthouseWMat, generated, collider: false);
        if (propsRed.QuadCount > 0)   Make(env, "LighthousesRed", propsRed, lighthouseRMat, generated, collider: false);
        if (warmLamps.QuadCount > 0)  Make(env, "CoastalWarmLamps", warmLamps, warmLampMat, generated, collider: false, castShadows: false);
        if (surfFoam.QuadCount > 0)   Make(env, "OceanSurfFoam", surfFoam, surfFoamMat, generated, collider: false, castShadows: false);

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

    // Multi-tiered natural conical coastal pine (tapered trunk + 4 hexagonal tiered bough cones!)
    static void AddCoastalPine(MeshBuilder trunks, MeshBuilder foliage, Vector3 basePos, Vector3 f, Vector3 r, float sc, System.Random rng)
    {
        float trunkH = 3.2f * sc;
        AddConeTier(trunks, basePos, f, r, 0.36f * sc, 0.14f * sc, trunkH, 5);

        float[] tierY   = { 2.0f, 4.1f, 6.1f, 7.9f };
        float[] tierR   = { 2.55f, 2.05f, 1.48f, 0.90f };
        float[] tierTop = { 0.72f, 0.52f, 0.34f, 0.04f };
        float[] tierH   = { 2.65f, 2.45f, 2.25f, 2.10f };

        float rotJitter = (float)rng.NextDouble() * Mathf.PI * 2f;
        for (int t = 0; t < tierY.Length; t++)
        {
            Vector3 p = basePos + Vector3.up * (tierY[t] * sc);
            AddConeTier(foliage, p, f, r, tierR[t] * sc, tierTop[t] * sc, tierH[t] * sc, 6, rotJitter + t * 0.45f);
        }
    }

    static void AddConeTier(MeshBuilder mb, Vector3 baseCenter, Vector3 f, Vector3 r, float rBot, float rTop, float h, int sides, float angleOff = 0f)
    {
        Vector3 topCenter = baseCenter + Vector3.up * h;
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            float a0 = angleOff + (i / (float)sides) * Mathf.PI * 2f;
            float a1 = angleOff + (next / (float)sides) * Mathf.PI * 2f;
            Vector3 d0 = r * Mathf.Cos(a0) + f * Mathf.Sin(a0);
            Vector3 d1 = r * Mathf.Cos(a1) + f * Mathf.Sin(a1);
            Vector3 b0 = baseCenter + d0 * rBot, b1 = baseCenter + d1 * rBot;
            Vector3 t0 = topCenter + d0 * rTop,  t1 = topCenter + d1 * rTop;
            Vector3 outDir = ((d0 + d1) * 0.5f + Vector3.up * 0.35f).normalized;
            mb.Quad(b0, t0, b1, t1, outDir, 0);
        }
    }

    static void AddLighthouse(MeshBuilder whiteMb, MeshBuilder redMb, MeshBuilder steelMb, MeshBuilder lampMb, Vector3 basePos, Vector3 f, Vector3 r)
    {
        // Striped white & red cylindrical lighthouse tower + steel gallery + glowing lantern dome
        AddConeTier(whiteMb, basePos,                        f, r, 3.2f, 2.7f, 6.0f, 8);
        AddConeTier(redMb,   basePos + Vector3.up * 6.0f,    f, r, 2.7f, 2.3f, 4.5f, 8);
        AddConeTier(whiteMb, basePos + Vector3.up * 10.5f,   f, r, 2.3f, 1.9f, 5.0f, 8);
        AddConeTier(redMb,   basePos + Vector3.up * 15.5f,   f, r, 1.9f, 1.6f, 3.8f, 8);
        AddBox(steelMb,      basePos + Vector3.up * 19.6f,   f, r, Vector3.up, 4.4f, 0.55f, 4.4f);
        AddConeTier(lampMb,  basePos + Vector3.up * 19.9f,   f, r, 1.45f, 1.45f, 2.4f, 8);
        AddConeTier(redMb,   basePos + Vector3.up * 22.3f,   f, r, 1.75f, 0.08f, 2.2f, 8);
    }

    static void AddFoamRing(MeshBuilder mb, Vector3 center, float rIn, float rOut, int sides)
    {
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            float a0 = (i / (float)sides) * Mathf.PI * 2f;
            float a1 = (next / (float)sides) * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            mb.Quad(center + d0 * rIn, center + d1 * rIn, center + d0 * rOut, center + d1 * rOut, Vector3.up, 0);
        }
    }

    static void AddOrientedBox(MeshBuilder mb, Vector3 center, Quaternion rot, Vector3 size)
    {
        AddBox(mb, center, rot * Vector3.forward, rot * Vector3.right, rot * Vector3.up, size.x, size.y, size.z);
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

                float h0 = sp.height * Mathf.Pow(t0, 1.55f);
                float h1 = sp.height * Mathf.Pow(t1, 1.55f);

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

                Vector3 bl0 = origin + fwd * z0 - right * hw - up * 0.05f;
                Vector3 bl1 = origin + fwd * z1 - right * hw - up * 0.05f;
                Vector3 br0 = origin + fwd * z0 + right * hw - up * 0.05f;
                Vector3 br1 = origin + fwd * z1 + right * hw - up * 0.05f;
                frameMb.Quad(bl0, l0, bl1, l1, -right, 0);
                frameMb.Quad(br1, r1, br0, r0, right, 0);
            }

            Vector3 backLTop = origin + fwd * sp.len - right * hw + up * (sp.height + (sp.type == StuntRamp.RampType.BarrelRollRight ? sp.height * 0.52f : 0f));
            Vector3 backRTop = origin + fwd * sp.len + right * hw + up * (sp.height + (sp.type == StuntRamp.RampType.BarrelRollLeft ? sp.height * 0.52f : 0f));
            Vector3 backLBot = origin + fwd * sp.len - right * hw - up * 0.05f;
            Vector3 backRBot = origin + fwd * sp.len + right * hw - up * 0.05f;
            frameMb.Quad(backLBot, backLTop, backRBot, backRTop, fwd, 0);

            var rampGo = Make(rampsRoot, $"StuntRamp_{idx:00}", rampMb, rampMat, generated, collider: true);
            AddSurface(rampGo, "Asphalt", 1.0f, 0.01f);
            Make(rampGo, "Frame", frameMb, steelMat, generated, collider: true);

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

            AddBox(carbon, c - r * spanL + Vector3.up * (archH * 0.5f), f, r, Vector3.up, 1.3f, archH, 1.6f);
            AddBox(carbon, c + r * spanR + Vector3.up * (archH * 0.5f), f, r, Vector3.up, 1.3f, archH, 1.6f);
            AddBox(carbon, mid + Vector3.up * archH, f, r, Vector3.up, totalW, 1.35f, 1.8f);
            AddBox(steel, mid + Vector3.up * (archH + 0.75f), f, r, Vector3.up, totalW + 0.6f, 0.25f, 2.0f);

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
