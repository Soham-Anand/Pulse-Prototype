using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pulse > Build City Track (Pulse City)
//
// Clones SampleScene.unity into Assets/Scenes/PulseCityScene.unity and builds
// "PULSE CITY" — a compact, super-dense, multi-roaded Midnight Neon Downtown Circuit (~1.15 km):
//   - Full solid urban CityGround plane (y = -0.06 m) with MeshCollider (zero floating!)
//   - Real intersecting multi-road city grid (6 North-South avenues x 7 East-West streets, 80 m blocks)
//     complete with wet reflective asphalt, lane markings, yellow centerlines & zebra crosswalks
//   - Solid colliding street-circuit barriers with glowing neon rails & corner chevrons
//   - Packed city blocks with raised sidewalks, glowing multi-tier skyscrapers & neon billboards
//   - Arched streetlamps, neon highway gantries, deep midnight sky & working car headlights
public static class CityTrackBuilder
{
    const string BaseScenePath = "Assets/Scenes/SampleScene.unity";
    const string CliffScenePath = "Assets/Scenes/CliffStuntScene.unity";
    const string CityScenePath = "Assets/Scenes/PulseCityScene.unity";
    const string GeneratedFolder = "Assets/Track/CityGenerated";
    const string MaterialsFolder = "Assets/Track/CityMaterials";
    const string TexturesFolder = "Assets/Track/Textures";
    const string RootName = "Track";

    const int BarrierChunk = 32;
    const float BarrierHeight = 0.92f;
    const float BarrierThickness = 0.55f;
    const float GroundY = -0.10f;
    const float RaceRoadLift = 0.06f;

    // 80 m compact downtown block grid coordinates
    static readonly float[] GridX = { -160f, -80f, 0f, 80f, 160f, 240f, 320f, 400f };
    static readonly float[] GridZ = { -320f, -240f, -160f, -80f, 0f, 80f, 160f, 240f, 320f };

    static readonly Vector3 StartLineNear = new Vector3(0f, 0f, -10f);
    static readonly Vector3 SpawnNear = new Vector3(0f, 0f, -45f);

    [MenuItem("Pulse/Build City Track (Pulse City)", priority = 4)]
    public static void BuildCityScene()
    {
        if (!System.IO.File.Exists(BaseScenePath))
        {
            Debug.LogError($"Pulse: Base scene not found at {BaseScenePath}.");
            return;
        }

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        var baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(baseScene, CityScenePath);
        var scene = EditorSceneManager.OpenScene(CityScenePath, OpenSceneMode.Single);

        RebuildInActiveScene(scene);
        EditorSceneManager.SaveScene(scene, CityScenePath);
        RegisterScenesInBuildSettings();

        Debug.Log($"Pulse: Built & saved '{CityScenePath}' (PULSE CITY — Compact Multi-Road Midnight Grid) and registered scenes in Build Settings!");
    }

    static void RegisterScenesInBuildSettings()
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        EnsureSceneInList(list, BaseScenePath);
        if (System.IO.File.Exists(CliffScenePath)) EnsureSceneInList(list, CliffScenePath);
        EnsureSceneInList(list, CityScenePath);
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
        var s = TrackLayout.Settings.PulseCity;
        var d = TrackLayout.Build(TrackLayout.PulseCityCircuit, s);
        var report = new StringBuilder("Pulse > Build City Track (PULSE CITY — Compact Multi-Road Midnight Grid)\n");

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == RootName || root.name == "Ground" || root.name == "InfieldGround")
                Object.DestroyImmediate(root);
        }

        // --- 1. Midnight Wet Asphalt, Ground, Sidewalk, Skyscraper & Neon Materials ---
        PulseAssets.CityAsphaltTextures(TexturesFolder, out var asphaltTex, out var asphaltN, out var asphaltMS);
        PulseAssets.ConcreteTextures(TexturesFolder, out var concreteTex, out var concreteN);
        var checkTex = PulseAssets.CheckeredTexture($"{TexturesFolder}/PulseCheckered.png");

        var skyTexA = PulseAssets.SkyscraperFacadeTexture($"{TexturesFolder}/CitySkyscraperA.png", 101, new Color(0.18f, 0.88f, 1.0f));
        var skyTexB = PulseAssets.SkyscraperFacadeTexture($"{TexturesFolder}/CitySkyscraperB.png", 202, new Color(1.0f, 0.25f, 0.65f));
        var skyTexC = PulseAssets.SkyscraperFacadeTexture($"{TexturesFolder}/CitySkyscraperC.png", 303, new Color(1.0f, 0.72f, 0.20f));

        var billPulseTex = PulseAssets.NeonBillboardTexture($"{TexturesFolder}/CityBillPulse.png", "PULSE", new Color(0.04f, 0.06f, 0.14f), new Color(0.18f, 0.92f, 1.0f));
        var billApexTex = PulseAssets.NeonBillboardTexture($"{TexturesFolder}/CityBillApex.png", "APEX", new Color(0.14f, 0.03f, 0.08f), new Color(1.0f, 0.22f, 0.56f));
        var billGtTex = PulseAssets.NeonBillboardTexture($"{TexturesFolder}/CityBillGT.png", "GT", new Color(0.12f, 0.08f, 0.02f), new Color(1.0f, 0.78f, 0.18f));

        var roadMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityWetRoad.mat", Color.white, 1.0f, asphaltTex, 0.08f, asphaltN, 0.75f, asphaltMS);
        var groundMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityGround.mat", new Color(0.10f, 0.11f, 0.14f), 0.38f, concreteTex, 0.04f, concreteN, 0.7f);
        var concreteMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityConcrete.mat", new Color(0.22f, 0.23f, 0.27f), 0.28f, concreteTex, 0f, concreteN, 1.0f);
        var sidewalkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CitySidewalk.mat", new Color(0.19f, 0.20f, 0.24f), 0.42f, concreteTex, 0f, concreteN, 0.8f);
        var darkSteelMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CitySteel.mat", new Color(0.10f, 0.11f, 0.15f), 0.68f, null, 0.85f);
        var roofMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityRoof.mat", new Color(0.06f, 0.07f, 0.10f), 0.30f);
        var lineWhiteMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityWhiteLines.mat", new Color(0.88f, 0.90f, 0.94f), 0.45f, emission: new Color(0.14f, 0.16f, 0.20f));
        var lineYellowMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityYellowLines.mat", new Color(0.96f, 0.76f, 0.14f), 0.45f, emission: new Color(0.26f, 0.19f, 0.03f));
        var checkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityCheckered.mat", Color.white, 0.40f, checkTex);

        var skyMatA = PulseAssets.LitMaterial($"{MaterialsFolder}/CitySkyscraperA.mat", Color.white, 0.75f, skyTexA, 0.25f, emission: new Color(1.15f, 1.20f, 1.30f), emissionMap: skyTexA);
        var skyMatB = PulseAssets.LitMaterial($"{MaterialsFolder}/CitySkyscraperB.mat", Color.white, 0.75f, skyTexB, 0.25f, emission: new Color(1.20f, 1.05f, 1.25f), emissionMap: skyTexB);
        var skyMatC = PulseAssets.LitMaterial($"{MaterialsFolder}/CitySkyscraperC.mat", Color.white, 0.75f, skyTexC, 0.25f, emission: new Color(1.25f, 1.15f, 1.00f), emissionMap: skyTexC);

        var billPulseMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityBillPulse.mat", Color.white, 0.5f, billPulseTex, emission: new Color(1.6f, 1.8f, 2.0f), emissionMap: billPulseTex);
        var billApexMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityBillApex.mat", Color.white, 0.5f, billApexTex, emission: new Color(1.8f, 1.4f, 1.7f), emissionMap: billApexTex);
        var billGtMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityBillGT.mat", Color.white, 0.5f, billGtTex, emission: new Color(1.8f, 1.6f, 1.2f), emissionMap: billGtTex);

        var neonCyanMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityNeonCyan.mat", new Color(0.14f, 0.92f, 1.0f), 0.6f, emission: new Color(0.35f, 2.8f, 3.8f));
        var neonMagentaMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityNeonMagenta.mat", new Color(1.0f, 0.16f, 0.62f), 0.6f, emission: new Color(3.2f, 0.32f, 1.8f));
        var neonAmberMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityNeonAmber.mat", new Color(1.0f, 0.74f, 0.18f), 0.6f, emission: new Color(3.0f, 1.9f, 0.35f));
        var neonWhiteMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityNeonWhite.mat", new Color(0.94f, 0.97f, 1.0f), 0.6f, emission: new Color(1.75f, 1.90f, 2.15f));
        var beaconRedMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityBeaconRed.mat", new Color(1.0f, 0.12f, 0.10f), 0.6f, emission: new Color(3.5f, 0.20f, 0.15f));
        var trafficGreenMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityTrafficGreen.mat", new Color(0.12f, 0.95f, 0.38f), 0.6f, emission: new Color(0.22f, 3.0f, 0.85f));
        var hydrantRedMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityHydrantRed.mat", new Color(0.76f, 0.10f, 0.10f), 0.55f, null, 0.35f);
        var benchWoodMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityBenchWood.mat", new Color(0.38f, 0.24f, 0.14f), 0.28f);
        var planterFoliageMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityPlanterFoliage.mat", new Color(0.08f, 0.22f, 0.12f), 0.15f);
        var glassCanopyMat = PulseAssets.LitMaterial($"{MaterialsFolder}/CityGlassCanopy.mat", new Color(0.38f, 0.68f, 0.86f, 0.36f), 0.92f, null, 0.2f, transparent: true, doubleSided: true);

        // Pulse Street translucent hollow neon-outlined chevron barrier materials
        var holoAmberTex = PulseAssets.PulseHoloArrowTexture($"{TexturesFolder}/PulseHoloAmber.png", new Color(1.0f, 0.24f, 0.08f));
        var holoCyanTex = PulseAssets.PulseHoloArrowTexture($"{TexturesFolder}/PulseHoloCyan.png", new Color(1.0f, 0.36f, 0.12f));
        var pulseHoloAmberMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseHoloAmber.mat", new Color(1f, 0.42f, 0.24f, 0.95f), 0.2f, holoAmberTex,
            emission: new Color(3.6f, 0.78f, 0.24f), transparent: true, doubleSided: true, emissionMap: holoAmberTex);
        var pulseHoloCyanMat = PulseAssets.LitMaterial($"{MaterialsFolder}/PulseHoloCyan.mat", new Color(1f, 0.46f, 0.26f, 0.72f), 0.2f, holoCyanTex,
            emission: new Color(2.6f, 0.62f, 0.20f), transparent: true, doubleSided: true, emissionMap: holoCyanTex);

        var barrierPhys = PulseAssets.PhysicsMaterial("Assets/Physics", VehiclePhysicsMaterials.CreateBarrier());

        var track = new GameObject(RootName);
        var generated = new HashSet<string>();

        // --- 2. Solid Urban City Ground Plane (y = -0.06m, full collider!) ---
        {
            var ground = new MeshBuilder("City_SolidGround");
            const float ext = 900f;
            Vector3 c = new Vector3(120f, GroundY, 0f);
            ground.Quad(
                c + new Vector3(-ext, 0f, -ext), c + new Vector3(-ext, 0f, ext),
                c + new Vector3( ext, 0f, -ext), c + new Vector3( ext, 0f, ext),
                Vector3.up, 0, new Vector2(0f, 0f), new Vector2(0f, 90f), new Vector2(90f, 0f), new Vector2(90f, 90f));
            var gGo = Make(track, "CityGround", ground, groundMat, generated, collider: true, castShadows: false);
            AddSurface(gGo, "Asphalt", 0.88f, 0.016f);
        }

        // --- 3. Multi-Road Downtown Street Grid (6 N-S Avenues x 7 E-W Cross-Streets!) ---
        var whiteLines = new MeshBuilder("City_WhiteLines");
        var yellowLines = new MeshBuilder("City_YellowLines");
        BuildMultiRoadCityGrid(track, generated, roadMat, whiteLines, yellowLines);

        // --- 4. Main Race Route Wet Asphalt (y = +0.06m, cleanly above grid & ground with zero overlap!) ---
        var road = new MeshBuilder("City_Road");
        for (int i = 0; i < d.Count; i++)
        {
            int j = (i + 1) % d.Count;
            float v0 = i * d.spacing / 14f, v1 = (i + 1) * d.spacing / 14f;
            Vector3 l0 = P(d, i, -s.halfWidth, RaceRoadLift), l1 = P(d, j, -s.halfWidth, RaceRoadLift);
            Vector3 r0 = P(d, i, s.halfWidth, RaceRoadLift), r1 = P(d, j, s.halfWidth, RaceRoadLift);
            road.Quad(l0, l1, r0, r1, d.up[i], 0,
                new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));
        }
        var roadGo = Make(track, "Road", road, roadMat, generated, collider: true);
        AddSurface(roadGo, "Asphalt", 0.96f, 0.012f);

        // --- 5. Race Route Lane Markings, Double-Yellow Centerline, Crosswalks & Start/Finish ---
        int startIndex = TrackGeometry.Closest(d.center, StartLineNear);
        float markY = RaceRoadLift + 0.012f;
        for (int i = 0; i < d.Count; i++)
        {
            int j = (i + 1) % d.Count;
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * (s.halfWidth - 0.30f), b = side * (s.halfWidth - 0.14f);
                whiteLines.Quad(P(d, i, Mathf.Min(a, b), markY), P(d, j, Mathf.Min(a, b), markY),
                                P(d, i, Mathf.Max(a, b), markY), P(d, j, Mathf.Max(a, b), markY), d.up[i], 0);
            }
            foreach (float off in new[] { -0.15f, 0.15f })
            {
                yellowLines.Quad(P(d, i, off - 0.055f, markY), P(d, j, off - 0.055f, markY),
                                 P(d, i, off + 0.055f, markY), P(d, j, off + 0.055f, markY), d.up[i], 0);
            }
            if ((i % 4) < 2)
            {
                foreach (float laneX in new[] { -3.65f, 3.65f })
                {
                    whiteLines.Quad(P(d, i, laneX - 0.06f, markY), P(d, j, laneX - 0.06f, markY),
                                    P(d, i, laneX + 0.06f, markY), P(d, j, laneX + 0.06f, markY), d.up[i], 0);
                }
            }
            if (i % 40 == 12)
            {
                Vector3 f = d.tangent[i] * 1.5f;
                for (float x = -s.halfWidth + 0.8f; x <= s.halfWidth - 0.8f; x += 1.25f)
                {
                    Vector3 c0 = P(d, i, x, markY + 0.002f);
                    Vector3 r = d.right[i] * 0.36f;
                    whiteLines.Quad(c0 - r - f, c0 - r + f, c0 + r - f, c0 + r + f, d.up[i], 0);
                }
            }
        }
        Make(track, "WhiteLines", whiteLines, lineWhiteMat, generated, collider: false, castShadows: false);
        Make(track, "YellowLines", yellowLines, lineYellowMat, generated, collider: false, castShadows: false);

        var check = new MeshBuilder("City_StartFinishBand");
        {
            Vector3 f = d.tangent[startIndex] * 1.15f;
            check.Quad(P(d, startIndex, -s.halfWidth + 0.30f, markY + 0.004f) - f, P(d, startIndex, -s.halfWidth + 0.30f, markY + 0.004f) + f,
                       P(d, startIndex, s.halfWidth - 0.30f, markY + 0.004f) - f, P(d, startIndex, s.halfWidth - 0.30f, markY + 0.004f) + f,
                       d.up[startIndex], 0, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(3f, 0f), new Vector2(3f, 1f));
        }
        Make(track, "StartFinishBand", check, checkMat, generated, collider: false, castShadows: false);

        // --- 6. Pulse Street Holographic Chevron Walls + Invisible Solid Colliders ---
        var barriers = new GameObject("Barriers");
        barriers.transform.SetParent(track.transform, false);
        var neonCyan = new MeshBuilder("City_NeonCyan");
        var neonMagenta = new MeshBuilder("City_NeonMagenta");
        var neonAmber = new MeshBuilder("City_NeonAmber");
        var neonWhite = new MeshBuilder("City_NeonWhite");
        var holoAmber = new MeshBuilder("City_PulseHoloAmber");
        var holoCyan = new MeshBuilder("City_PulseHoloCyan");

        foreach (float side in new[] { -1f, 1f })
        {
            string sideName = side < 0f ? "L" : "R";
            for (int c = 0, chunk = 0; c < d.Count; c += BarrierChunk, chunk++)
            {
                var colMb = new MeshBuilder($"City_BarrierCol_{sideName}_{chunk:00}");
                int end = Mathf.Min(c + BarrierChunk, d.Count);
                for (int i = c; i < end; i++)
                {
                    int j = (i + 1) % d.Count;
                    Vector3 bI = P(d, i, side * (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]));
                    Vector3 bJ = P(d, j, side * (side < 0f ? d.barrierLeft[j] : d.barrierRight[j]));
                    Vector3 outI = FlatRight(d, i) * side;
                    Vector3 outJ = FlatRight(d, j) * side;

                    // Invisible solid 2.2m physics boundary so cars stay cleanly on the street circuit
                    Vector3 inBotI = bI + Vector3.down * 0.25f, inBotJ = bJ + Vector3.down * 0.25f;
                    Vector3 cInTopI = bI + Vector3.up * 2.2f, cInTopJ = bJ + Vector3.up * 2.2f;
                    Vector3 cOutTopI = cInTopI + outI * 0.90f, cOutTopJ = cInTopJ + outJ * 0.90f;
                    Vector3 cOutBotI = inBotI + outI * 0.90f, cOutBotJ = inBotJ + outJ * 0.90f;
                    colMb.Quad(inBotI, inBotJ, cInTopI, cInTopJ, -outI, 0);
                    colMb.Quad(cInTopI, cInTopJ, cOutTopI, cOutTopJ, Vector3.up, 0);
                    colMb.Quad(cOutTopI, cOutTopJ, cOutBotI, cOutBotJ, outI, 0);

                    // Tall floating translucent hollow-outlined neon '>' chevron panels (zero bulky concrete!)
                    bool isCornerOutside = (side * d.curvature[i] < -0.0045f);
                    float u0 = i * d.spacing / 3.4f;
                    float u1 = (i + 1) * d.spacing / 3.4f;
                    Vector3 hBotI = bI + Vector3.up * 0.08f, hBotJ = bJ + Vector3.up * 0.08f;
                    Vector3 hTopI = bI + Vector3.up * (isCornerOutside ? 2.60f : 2.15f);
                    Vector3 hTopJ = bJ + Vector3.up * (isCornerOutside ? 2.60f : 2.15f);
                    var holoTarget = isCornerOutside ? holoAmber : holoCyan;
                    holoTarget.Quad(hBotI, hBotJ, hTopI, hTopJ, -outI, 0,
                        new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f));
                }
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
        if (holoAmber.QuadCount > 0)
        {
            var amberGo = Make(barriers, "PulseHoloAmberWalls", holoAmber, pulseHoloAmberMat, generated, collider: false, castShadows: false);
            amberGo.isStatic = false;
            amberGo.AddComponent<PulseHoloScroll>().scrollSpeed = -1.35f;
        }
        if (holoCyan.QuadCount > 0)
        {
            var cyanGo = Make(barriers, "PulseHoloCyanWalls", holoCyan, pulseHoloCyanMat, generated, collider: false, castShadows: false);
            cyanGo.isStatic = false;
            cyanGo.AddComponent<PulseHoloScroll>().scrollSpeed = -0.78f;
        }

        // --- 7. Streetlamps, Overhead Gantries & Rich Urban Street Decor ---
        var steelProps = new MeshBuilder("City_SteelProps");
        BuildStreetlightsAndGantries(track, d, startIndex, steelProps, neonCyan, neonMagenta, neonAmber, neonWhite);
        BuildUrbanStreetDecor(track, d, generated, steelProps, neonCyan, neonMagenta, neonAmber, neonWhite,
            concreteMat, trafficGreenMat, beaconRedMat, hydrantRedMat, benchWoodMat, planterFoliageMat, glassCanopyMat);

        // --- 8. Dense City-Block Sidewalks, Multi-Tier Skyscrapers, Rooftop Crowns & Neon Billboards ---
        BuildDowntownBlocks(track, d, generated, sidewalkMat, skyMatA, skyMatB, skyMatC, roofMat, beaconRedMat,
            billPulseMat, billApexMat, billGtMat, neonCyan, neonMagenta, neonAmber, barrierPhys);
        BuildDowntownSkybridges(track, d, startIndex, generated, steelProps, glassCanopyMat, neonCyan, neonMagenta, neonWhite);

        Make(track, "SteelProps", steelProps, darkSteelMat, generated, collider: false);
        if (neonCyan.QuadCount > 0) Make(track, "NeonCyan", neonCyan, neonCyanMat, generated, collider: false, castShadows: false);
        if (neonMagenta.QuadCount > 0) Make(track, "NeonMagenta", neonMagenta, neonMagentaMat, generated, collider: false, castShadows: false);
        if (neonAmber.QuadCount > 0) Make(track, "NeonAmber", neonAmber, neonAmberMat, generated, collider: false, castShadows: false);
        if (neonWhite.QuadCount > 0) Make(track, "NeonWhite", neonWhite, neonWhiteMat, generated, collider: false, castShadows: false);

        // --- 9. Deep Midnight Neon Atmosphere ---
        ConfigureMidnightAtmosphere();

        // --- 10. TrackPath Metadata ---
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
        path.trackName = "PULSE CITY";
        path.isStuntTrack = false;
        path.isNightTrack = true;

        // --- 11. Start/Finish Gate & Spawn Point ---
        PlaceStartFinish(scene, d, s, startIndex, report);
        PlaceSpawn(scene, d, TrackGeometry.Closest(d.center, SpawnNear), report);

        RemoveStaleMeshes(generated);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(report.ToString());
    }

    // -------------------------------------------------------------------------
    // Intersecting Multi-Road Downtown Street Grid (80m x 80m City Blocks)
    // -------------------------------------------------------------------------
    static void BuildMultiRoadCityGrid(GameObject track, HashSet<string> generated, Material roadMat, MeshBuilder whiteLines, MeshBuilder yellowLines)
    {
        var gridRoad = new MeshBuilder("City_MultiRoadGrid");
        const float roadY = -0.03f; // sits cleanly between CityGround (-0.10) and Race Road (+0.06)
        const float halfW = 7.2f;
        float minZ = GridZ[0] - 60f, maxZ = GridZ[GridZ.Length - 1] + 60f;
        float minX = GridX[0] - 60f, maxX = GridX[GridX.Length - 1] + 60f;

        // North-South Avenues
        foreach (float gx in GridX)
        {
            float len = maxZ - minZ;
            gridRoad.Quad(
                new Vector3(gx - halfW, roadY, minZ), new Vector3(gx - halfW, roadY, maxZ),
                new Vector3(gx + halfW, roadY, minZ), new Vector3(gx + halfW, roadY, maxZ),
                Vector3.up, 0, new Vector2(0f, 0f), new Vector2(0f, len / 14f), new Vector2(1f, 0f), new Vector2(1f, len / 14f));

            // Double yellow centerline on every side avenue
            foreach (float ox in new[] { -0.15f, 0.15f })
            {
                yellowLines.Quad(
                    new Vector3(gx + ox - 0.05f, roadY + 0.006f, minZ), new Vector3(gx + ox - 0.05f, roadY + 0.006f, maxZ),
                    new Vector3(gx + ox + 0.05f, roadY + 0.006f, minZ), new Vector3(gx + ox + 0.05f, roadY + 0.006f, maxZ),
                    Vector3.up, 0);
            }
        }

        // East-West Cross-Streets
        foreach (float gz in GridZ)
        {
            float len = maxX - minX;
            gridRoad.Quad(
                new Vector3(minX, roadY + 0.003f, gz + halfW), new Vector3(maxX, roadY + 0.003f, gz + halfW),
                new Vector3(minX, roadY + 0.003f, gz - halfW), new Vector3(maxX, roadY + 0.003f, gz - halfW),
                Vector3.up, 0, new Vector2(0f, 0f), new Vector2(0f, len / 14f), new Vector2(1f, 0f), new Vector2(1f, len / 14f));

            foreach (float oz in new[] { -0.15f, 0.15f })
            {
                yellowLines.Quad(
                    new Vector3(minX, roadY + 0.009f, gz + oz + 0.05f), new Vector3(maxX, roadY + 0.009f, gz + oz + 0.05f),
                    new Vector3(minX, roadY + 0.009f, gz + oz - 0.05f), new Vector3(maxX, roadY + 0.009f, gz + oz - 0.05f),
                    Vector3.up, 0);
            }
        }

        // Crisp zebra crosswalks at every intersection of the multi-road grid
        foreach (float gx in GridX)
        foreach (float gz in GridZ)
        {
            for (float k = -5.4f; k <= 5.4f; k += 1.35f)
            {
                // North & South crosswalk bars
                foreach (float dz in new[] { -9.5f, 9.5f })
                    whiteLines.Quad(
                        new Vector3(gx + k - 0.30f, roadY + 0.011f, gz + dz - 1.2f),
                        new Vector3(gx + k - 0.30f, roadY + 0.011f, gz + dz + 1.2f),
                        new Vector3(gx + k + 0.30f, roadY + 0.011f, gz + dz - 1.2f),
                        new Vector3(gx + k + 0.30f, roadY + 0.011f, gz + dz + 1.2f),
                        Vector3.up, 0);
            }
        }

        var gridGo = Make(track, "MultiRoadGrid", gridRoad, roadMat, generated, collider: false, castShadows: false);
        AddSurface(gridGo, "Asphalt", 0.94f, 0.013f);
    }

    static void BuildStreetlightsAndGantries(
        GameObject track, TrackLayout.Data d, int startIndex,
        MeshBuilder steel, MeshBuilder neonCyan, MeshBuilder neonMagenta, MeshBuilder neonAmber, MeshBuilder neonWhite)
    {
        for (int i = 0; i < d.Count; i += 10)
        {
            Vector3 f = d.tangent[i], r = FlatRight(d, i);
            foreach (float side in new[] { -1f, 1f })
            {
                float off = (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]) + 0.50f;
                Vector3 basePos = d.center[i] + r * (side * off);
                AddBox(steel, basePos + Vector3.up * 4.2f, f, r, Vector3.up, 0.15f, 8.4f, 0.15f);
                AddBox(steel, basePos - r * (side * 1.35f) + Vector3.up * 8.3f, f, r, Vector3.up, 2.8f, 0.14f, 0.15f);
                AddBox(neonWhite, basePos - r * (side * 2.4f) + Vector3.up * 8.18f, f, r, Vector3.up, 1.1f, 0.12f, 0.32f);
            }
        }

        // Neon PointLight pools along Start/Finish & Downtown Plaza for wet-asphalt reflections
        var lightsRoot = new GameObject("StreetLights");
        lightsRoot.transform.SetParent(track.transform, false);
        Color[] poolCols = { new Color(0.22f, 0.88f, 1.0f), new Color(1.0f, 0.26f, 0.64f), new Color(1.0f, 0.78f, 0.32f) };
        for (int k = 0; k < 8; k++)
        {
            int st = TrackGeometry.Wrap(startIndex + k * (d.Count / 8), d.Count);
            var lGo = new GameObject($"StreetPool_{k}");
            lGo.transform.SetParent(lightsRoot.transform, false);
            lGo.transform.position = d.center[st] + Vector3.up * 7.8f;
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = poolCols[k % poolCols.Length];
            l.intensity = 24f;
            l.range = 36f;
            l.shadows = LightShadows.None;
        }

        // 4 Overhead Neon Street Gantries
        float[] gantryFracs = { 0.0f, 0.25f, 0.55f, 0.80f };
        for (int g = 0; g < gantryFracs.Length; g++)
        {
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(gantryFracs[g] * d.Count), d.Count);
            Vector3 c = d.center[st], f = d.tangent[st], r = FlatRight(d, st);
            float spanL = d.barrierLeft[st] + 0.7f, spanR = d.barrierRight[st] + 0.7f;
            float archH = 8.0f;
            float totalW = spanL + spanR + 1.4f;
            Vector3 mid = c + r * ((spanR - spanL) * 0.5f);

            AddBox(steel, c - r * spanL + Vector3.up * (archH * 0.5f), f, r, Vector3.up, 0.9f, archH, 1.0f);
            AddBox(steel, c + r * spanR + Vector3.up * (archH * 0.5f), f, r, Vector3.up, 0.9f, archH, 1.0f);
            AddBox(steel, mid + Vector3.up * archH, f, r, Vector3.up, totalW, 1.15f, 1.3f);

            var glowMb = (g % 2 == 0) ? neonCyan : neonMagenta;
            AddBox(glowMb, mid + Vector3.up * (archH - 0.62f) - f * 0.68f, f, r, Vector3.up, totalW - 1.8f, 0.24f, 0.14f);
            AddBox(neonAmber, mid + Vector3.up * (archH + 0.62f) - f * 0.68f, f, r, Vector3.up, totalW - 1.8f, 0.18f, 0.14f);
        }
    }

    // -------------------------------------------------------------------------
    // Rich Urban Street Decor: Traffic Lights, Bus Shelters, Bollards, Hydrants,
    // Benches, Sidewalk Planter Trees & Glowing Storefront Awnings
    // -------------------------------------------------------------------------
    static void BuildUrbanStreetDecor(
        GameObject track, TrackLayout.Data d, HashSet<string> generated,
        MeshBuilder steel, MeshBuilder neonCyan, MeshBuilder neonMagenta, MeshBuilder neonAmber, MeshBuilder neonWhite,
        Material concreteMat, Material trafficGreenMat, Material beaconRedMat, Material hydrantRedMat,
        Material benchWoodMat, Material planterFoliageMat, Material glassCanopyMat)
    {
        var decorRoot = new GameObject("UrbanStreetDecor");
        decorRoot.transform.SetParent(track.transform, false);

        var planters = new MeshBuilder("City_Planters");
        var foliage = new MeshBuilder("City_UrbanTrees");
        var benches = new MeshBuilder("City_Benches");
        var hydrants = new MeshBuilder("City_Hydrants");
        var trafficGreen = new MeshBuilder("City_TrafficGreen");
        var trafficRed = new MeshBuilder("City_TrafficRed");
        var canopies = new MeshBuilder("City_ShelterGlass");

        for (int i = 0; i < d.Count; i++)
        {
            Vector3 f = d.tangent[i], r = FlatRight(d, i);
            foreach (float side in new[] { -1f, 1f })
            {
                float edgeOff = (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]);
                Vector3 inward = -r * side;
                Vector3 outward = r * side;

                // 1. Sleek sidewalk steel bollards every 3 stations (6 m) with glowing top collar
                if (i % 3 == 0)
                {
                    Vector3 bPos = d.center[i] + outward * (edgeOff + 1.15f);
                    AddBox(steel, bPos + Vector3.up * 0.42f, f, r, Vector3.up, 0.14f, 0.84f, 0.14f);
                    AddBox(neonWhite, bPos + Vector3.up * 0.78f, f, r, Vector3.up, 0.15f, 0.08f, 0.15f);
                }

                // 2. Cantilevered Traffic Lights at major street corners / intersections (every 28 stations)
                if (i % 28 == 6 && side > 0f)
                {
                    Vector3 basePos = d.center[i] + outward * (edgeOff + 1.55f);
                    AddBox(steel, basePos + Vector3.up * 3.4f, f, r, Vector3.up, 0.22f, 6.8f, 0.22f);
                    AddBox(steel, basePos + inward * 2.4f + Vector3.up * 6.55f, f, r, Vector3.up, 5.0f, 0.18f, 0.18f);
                    foreach (float armDist in new[] { 2.2f, 4.2f })
                    {
                        Vector3 hPos = basePos + inward * armDist + Vector3.up * 6.05f;
                        AddBox(steel, hPos, f, r, Vector3.up, 0.36f, 0.98f, 0.32f);
                        Vector3 lensFace = hPos - f * 0.17f;
                        bool greenLit = ((i / 28) % 2 == 0);
                        AddBox(greenLit ? steel : trafficRed, lensFace + Vector3.up * 0.28f, f, r, Vector3.up, 0.20f, 0.20f, 0.04f);
                        AddBox(neonAmber, lensFace, f, r, Vector3.up, 0.16f, 0.16f, 0.03f);
                        AddBox(greenLit ? trafficGreen : steel, lensFace - Vector3.up * 0.28f, f, r, Vector3.up, 0.20f, 0.20f, 0.04f);
                    }
                }

                // 3. Illuminated Glass Bus Shelters / Transit Kiosks every 24 stations
                if (i % 24 == 14)
                {
                    Vector3 sPos = d.center[i] + outward * (edgeOff + 3.2f);
                    AddBox(steel, sPos + f * 2.1f + Vector3.up * 1.35f, f, r, Vector3.up, 0.14f, 2.7f, 0.14f);
                    AddBox(steel, sPos - f * 2.1f + Vector3.up * 1.35f, f, r, Vector3.up, 0.14f, 2.7f, 0.14f);
                    AddBox(steel, sPos + Vector3.up * 2.72f, f, r, Vector3.up, 1.85f, 0.12f, 4.6f);
                    AddBox(canopies, sPos + outward * 0.72f + Vector3.up * 1.35f, f, r, Vector3.up, 0.08f, 2.5f, 4.1f);
                    AddBox(canopies, sPos + Vector3.up * 2.66f, f, r, Vector3.up, 1.75f, 0.06f, 4.4f);
                    var adGlow = ((i + (side > 0 ? 1 : 0)) % 2 == 0) ? neonCyan : neonMagenta;
                    AddBox(steel, sPos + f * 2.15f + Vector3.up * 1.30f, f, r, Vector3.up, 1.40f, 2.20f, 0.18f);
                    AddBox(adGlow, sPos + f * 2.04f + Vector3.up * 1.30f, f, r, Vector3.up, 1.18f, 1.85f, 0.06f);
                    AddBox(benches, sPos + outward * 0.25f + Vector3.up * 0.50f, f, r, Vector3.up, 0.55f, 0.10f, 2.6f);
                    AddBox(steel, sPos + outward * 0.25f + f * 1.0f + Vector3.up * 0.24f, f, r, Vector3.up, 0.45f, 0.48f, 0.10f);
                    AddBox(steel, sPos + outward * 0.25f - f * 1.0f + Vector3.up * 0.24f, f, r, Vector3.up, 0.45f, 0.48f, 0.10f);
                }

                // 4. Urban Roadside Planter Trees every 14 stations (concrete box + trunk + layered canopy)
                if (i % 14 == 4)
                {
                    Vector3 pPos = d.center[i] + outward * (edgeOff + 2.5f);
                    AddBox(planters, pPos + Vector3.up * 0.34f, f, r, Vector3.up, 1.55f, 0.68f, 1.55f);
                    AddBox(benches, pPos + Vector3.up * 1.75f, f, r, Vector3.up, 0.26f, 2.4f, 0.26f);
                    AddBox(foliage, pPos + Vector3.up * 3.45f, f, r, Vector3.up, 2.15f, 1.55f, 2.15f);
                    AddBox(foliage, pPos + Vector3.up * 4.55f, f, r, Vector3.up, 1.45f, 1.05f, 1.45f);
                    AddBox(neonCyan, pPos + Vector3.up * 0.70f, f, r, Vector3.up, 1.60f, 0.06f, 1.60f);
                }

                // 5. Classic Crimson Street Fire Hydrants & Sidewalk Trash Bins
                if (i % 18 == 9)
                {
                    Vector3 hPos = d.center[i] + outward * (edgeOff + 1.55f);
                    AddBox(hydrants, hPos + Vector3.up * 0.38f, f, r, Vector3.up, 0.28f, 0.76f, 0.28f);
                    AddBox(hydrants, hPos + Vector3.up * 0.54f, f, r, Vector3.up, 0.44f, 0.16f, 0.18f);
                    AddBox(hydrants, hPos + Vector3.up * 0.80f, f, r, Vector3.up, 0.22f, 0.12f, 0.22f);
                }
                else if (i % 18 == 1)
                {
                    Vector3 binPos = d.center[i] + outward * (edgeOff + 1.85f);
                    AddBox(steel, binPos + Vector3.up * 0.52f, f, r, Vector3.up, 0.52f, 1.04f, 0.52f);
                    AddBox(neonAmber, binPos + Vector3.up * 0.96f, f, r, Vector3.up, 0.54f, 0.06f, 0.54f);
                }

                // 6. Glowing Ground-Floor Storefront Neon Awnings along sidewalks
                if (i % 16 == 8)
                {
                    Vector3 awnPos = d.center[i] + outward * (edgeOff + 4.8f) + Vector3.up * 3.4f;
                    var awnGlow = (i % 48 == 8) ? neonMagenta : ((i % 48 == 24) ? neonCyan : neonAmber);
                    AddBox(steel, awnPos, f, r, Vector3.up, 2.0f, 0.18f, 6.2f);
                    AddBox(awnGlow, awnPos + inward * 1.02f, f, r, Vector3.up, 0.10f, 0.24f, 6.1f);
                }
            }
        }

        if (planters.QuadCount > 0) Make(decorRoot, "UrbanPlanters", planters, concreteMat, generated, collider: false);
        if (foliage.QuadCount > 0) Make(decorRoot, "UrbanTrees", foliage, planterFoliageMat, generated, collider: false);
        if (benches.QuadCount > 0) Make(decorRoot, "StreetBenches", benches, benchWoodMat, generated, collider: false);
        if (hydrants.QuadCount > 0) Make(decorRoot, "FireHydrants", hydrants, hydrantRedMat, generated, collider: false);
        if (trafficGreen.QuadCount > 0) Make(decorRoot, "TrafficLightsGreen", trafficGreen, trafficGreenMat, generated, collider: false, castShadows: false);
        if (trafficRed.QuadCount > 0) Make(decorRoot, "TrafficLightsRed", trafficRed, beaconRedMat, generated, collider: false, castShadows: false);
        if (canopies.QuadCount > 0) Make(decorRoot, "BusShelterGlass", canopies, glassCanopyMat, generated, collider: false, castShadows: false);
    }

    // -------------------------------------------------------------------------
    // Dense Packed City Blocks (Sidewalk Plazas + Glowing Skyscrapers + Billboards)
    // -------------------------------------------------------------------------
    static void BuildDowntownSkybridges(
        GameObject track, TrackLayout.Data d, int startIndex, HashSet<string> generated,
        MeshBuilder steel, Material glassCanopyMat, MeshBuilder neonCyan, MeshBuilder neonMagenta, MeshBuilder neonWhite)
    {
        var bridgeGlass = new MeshBuilder("City_SkybridgeGlass");
        float[] fracs = { 0.14f, 0.44f, 0.72f };
        for (int b = 0; b < fracs.Length; b++)
        {
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(fracs[b] * d.Count), d.Count);
            Vector3 c = d.center[st], f = d.tangent[st], r = FlatRight(d, st);
            float span = d.barrierLeft[st] + d.barrierRight[st] + 10.5f;
            Vector3 mid = c + r * ((d.barrierRight[st] - d.barrierLeft[st]) * 0.5f) + Vector3.up * 13.2f;
            AddBox(steel, mid - Vector3.up * 1.45f, f, r, Vector3.up, span, 0.42f, 4.4f);
            AddBox(steel, mid + Vector3.up * 1.45f, f, r, Vector3.up, span, 0.36f, 4.6f);
            AddBox(bridgeGlass, mid, f, r, Vector3.up, span - 1.0f, 2.55f, 3.9f);
            var trim = (b % 2 == 0) ? neonCyan : neonMagenta;
            AddBox(trim, mid - Vector3.up * 1.68f - f * 2.15f, f, r, Vector3.up, span - 2.0f, 0.16f, 0.14f);
            AddBox(trim, mid - Vector3.up * 1.68f + f * 2.15f, f, r, Vector3.up, span - 2.0f, 0.16f, 0.14f);
            AddBox(neonWhite, mid + Vector3.up * 1.18f, f, r, Vector3.up, span - 2.5f, 0.10f, 0.45f);
        }
        if (bridgeGlass.QuadCount > 0) Make(track, "DowntownSkybridges", bridgeGlass, glassCanopyMat, generated, collider: false, castShadows: false);
    }

    static void BuildDowntownBlocks(
        GameObject track, TrackLayout.Data d, HashSet<string> generated,
        Material sidewalkMat, Material skyMatA, Material skyMatB, Material skyMatC, Material roofMat, Material beaconRedMat,
        Material billPulseMat, Material billApexMat, Material billGtMat,
        MeshBuilder neonCyan, MeshBuilder neonMagenta, MeshBuilder neonAmber, PhysicsMaterial barrierPhys)
    {
        var cityRoot = new GameObject("CityBlocks");
        cityRoot.transform.SetParent(track.transform, false);

        var plazas = new MeshBuilder("City_BlockSidewalks");
        var towersA = new MeshBuilder("City_SkyscrapersA");
        var towersB = new MeshBuilder("City_SkyscrapersB");
        var towersC = new MeshBuilder("City_SkyscrapersC");
        var roofs = new MeshBuilder("City_Roofs");
        var beacons = new MeshBuilder("City_Beacons");
        var billsA = new MeshBuilder("City_BillboardsPulse");
        var billsB = new MeshBuilder("City_BillboardsApex");
        var billsC = new MeshBuilder("City_BillboardsGT");

        bool IsClearOfRaceRoute(float wx, float wz, float halfExtent)
        {
            for (int i = 0; i < d.Count; i += 2)
            {
                float dx = wx - d.center[i].x;
                float dz = wz - d.center[i].z;
                float minD = Mathf.Max(d.barrierLeft[i], d.barrierRight[i]) + 2.5f + halfExtent;
                if (dx * dx + dz * dz < minD * minD) return false;
            }
            return true;
        }

        var rng = new System.Random(2077);
        int bIdx = 0;

        // Populate every 80m x 80m city block between GridX and GridZ!
        for (int ix = 0; ix < GridX.Length - 1; ix++)
        for (int iz = 0; iz < GridZ.Length - 1; iz++)
        {
            float cx = (GridX[ix] + GridX[ix + 1]) * 0.5f;
            float cz = (GridZ[iz] + GridZ[iz + 1]) * 0.5f;

            // Raised concrete sidewalk plaza (checks full diagonal + all 4 corners so it NEVER overlaps the circuit!)
            bool plazaClear = IsClearOfRaceRoute(cx, cz, 34f)
                && IsClearOfRaceRoute(cx - 28f, cz - 28f, 3f)
                && IsClearOfRaceRoute(cx + 28f, cz - 28f, 3f)
                && IsClearOfRaceRoute(cx - 28f, cz + 28f, 3f)
                && IsClearOfRaceRoute(cx + 28f, cz + 28f, 3f);
            if (plazaClear)
            {
                AddBox(plazas, new Vector3(cx, -0.02f, cz), Vector3.forward, Vector3.right, Vector3.up, 58f, 0.16f, 58f);
            }

            // Pack 2x2 sub-lots inside each city block for a dense, realistic downtown skyline!
            foreach (float ox in new[] { -14.5f, 14.5f })
            foreach (float oz in new[] { -14.5f, 14.5f })
            {
                float bx = cx + ox;
                float bz = cz + oz;
                float w = 18f + (float)rng.NextDouble() * 7.5f;
                float dep = 18f + (float)rng.NextDouble() * 7.5f;
                float halfFoot = Mathf.Max(w, dep) * 0.55f;

                if (!IsClearOfRaceRoute(bx, bz, halfFoot)) continue;

                // Taller towers near the heart of downtown, stepped down slightly at outer edges
                float distCore = Vector2.Distance(new Vector2(bx, bz), new Vector2(120f, 0f));
                float coreBoost = Mathf.Clamp01(1f - distCore / 320f) * 65f;
                float h = 28f + coreBoost + (float)rng.NextDouble() * 68f;

                var target = (bIdx % 3 == 0) ? towersA : (bIdx % 3 == 1 ? towersB : towersC);
                AddBuildingBox(target, roofs, new Vector3(bx, GroundY, bz), Vector3.forward, Vector3.right, w, h, dep);

                if (h > 48f)
                {
                    var crownMb = (bIdx % 3 == 0) ? neonCyan : (bIdx % 3 == 1 ? neonMagenta : neonAmber);
                    AddBox(crownMb, new Vector3(bx, GroundY + h + 0.25f, bz), Vector3.forward, Vector3.right, Vector3.up, w + 0.24f, 0.34f, dep + 0.24f);
                }

                if (h > 72f)
                {
                    float topW = w * 0.62f, topD = dep * 0.62f, topH = 12f + (float)rng.NextDouble() * 20f;
                    AddBuildingBox(target, roofs, new Vector3(bx, GroundY + h, bz), Vector3.forward, Vector3.right, topW, topH, topD);
                    AddBox(beacons, new Vector3(bx, GroundY + h + topH + 2.4f, bz), Vector3.forward, Vector3.right, Vector3.up, 0.8f, 0.8f, 0.8f);
                }

                // Glowing Neon Billboards on downtown-facing buildings
                if (distCore < 220f && bIdx % 3 == 0)
                {
                    var billMb = (bIdx % 9 == 0) ? billsA : (bIdx % 9 == 3 ? billsB : billsC);
                    Vector3 face = (ox < 0f) ? Vector3.left : Vector3.right;
                    Vector3 bc = new Vector3(bx, 10.5f, bz) + face * (w * 0.5f + 0.35f);
                    Vector3 bSide = Vector3.forward * 6.5f;
                    Vector3 bUp = Vector3.up * 3.4f;
                    billMb.Quad(bc - bSide - bUp, bc - bSide + bUp, bc + bSide - bUp, bc + bSide + bUp, face, 0,
                        new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f));
                }
                bIdx++;
            }
        }

        if (plazas.QuadCount > 0) Make(cityRoot, "BlockSidewalks", plazas, sidewalkMat, generated, collider: true);
        if (towersA.QuadCount > 0) Make(cityRoot, "SkyscrapersA", towersA, skyMatA, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (towersB.QuadCount > 0) Make(cityRoot, "SkyscrapersB", towersB, skyMatB, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (towersC.QuadCount > 0) Make(cityRoot, "SkyscrapersC", towersC, skyMatC, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (roofs.QuadCount > 0) Make(cityRoot, "SkyscraperRoofs", roofs, roofMat, generated, collider: false);
        if (beacons.QuadCount > 0) Make(cityRoot, "AviationBeacons", beacons, beaconRedMat, generated, collider: false, castShadows: false);
        if (billsA.QuadCount > 0) Make(cityRoot, "BillboardsPulse", billsA, billPulseMat, generated, collider: false, castShadows: false);
        if (billsB.QuadCount > 0) Make(cityRoot, "BillboardsApex", billsB, billApexMat, generated, collider: false, castShadows: false);
        if (billsC.QuadCount > 0) Make(cityRoot, "BillboardsGT", billsC, billGtMat, generated, collider: false, castShadows: false);
    }

    static void AddBuildingBox(MeshBuilder walls, MeshBuilder roofs, Vector3 baseCenter, Vector3 f, Vector3 r, float sx, float sy, float sz)
    {
        Vector3 hx = r * (sx * 0.5f), hz = f * (sz * 0.5f), hy = Vector3.up * sy;
        Vector3 b00 = baseCenter - hx - hz, b10 = baseCenter + hx - hz;
        Vector3 b01 = baseCenter - hx + hz, b11 = baseCenter + hx + hz;
        Vector3 t00 = b00 + hy, t10 = b10 + hy, t01 = b01 + hy, t11 = b11 + hy;

        float uX = Mathf.Max(1f, Mathf.Round(sx / 10f));
        float uZ = Mathf.Max(1f, Mathf.Round(sz / 10f));
        float vH = Mathf.Max(1f, Mathf.Round(sy / 22f));

        walls.Quad(b00, t00, b10, t10, -f, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uX, 0f), new Vector2(uX, vH));
        walls.Quad(b11, t11, b01, t01,  f, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uX, 0f), new Vector2(uX, vH));
        walls.Quad(b01, t01, b00, t00, -r, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uZ, 0f), new Vector2(uZ, vH));
        walls.Quad(b10, t10, b11, t11,  r, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uZ, 0f), new Vector2(uZ, vH));
        roofs.Quad(t00, t01, t10, t11, Vector3.up, 0);
    }

    static void ConfigureMidnightAtmosphere()
    {
        foreach (var light in Object.FindObjectsByType<Light>())
        {
            if (light.type != LightType.Directional) continue;
            light.transform.rotation = Quaternion.Euler(28f, 145f, 0f);
            light.color = new Color(0.46f, 0.58f, 0.92f);
            light.intensity = 0.58f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            break;
        }

        var skyShader = Shader.Find("Pulse/Sky");
        if (skyShader != null)
        {
            string skyPath = $"{MaterialsFolder}/CityMidnightSky.mat";
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (skyMat == null)
            {
                PulseAssets.EnsureFolder(MaterialsFolder);
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, skyPath);
            }
            skyMat.SetColor("_ZenithColor", new Color(0.012f, 0.018f, 0.055f, 1f));
            skyMat.SetColor("_HorizonColor", new Color(0.085f, 0.065f, 0.175f, 1f));
            skyMat.SetColor("_GroundColor", new Color(0.015f, 0.015f, 0.030f, 1f));
            skyMat.SetColor("_SunGlowColor", new Color(0.32f, 0.48f, 0.85f, 1f));
            skyMat.SetColor("_CloudLitColor", new Color(0.14f, 0.16f, 0.28f, 1f));
            skyMat.SetColor("_CloudShadowColor", new Color(0.03f, 0.03f, 0.07f, 1f));
            skyMat.SetFloat("_Exposure", 0.85f);
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;
            DynamicGI.UpdateEnvironment();
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.12f, 0.15f, 0.28f);
        RenderSettings.ambientEquatorColor = new Color(0.14f, 0.12f, 0.22f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.10f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.05f, 0.04f, 0.11f);
        RenderSettings.fogDensity = 0.00145f;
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
