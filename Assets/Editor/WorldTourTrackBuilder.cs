using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pulse > Build World Tour Track (All Biomes)
//
// Builds Assets/Scenes/WorldTourScene.unity ("WORLD TOUR") — a seamless ~3.85 km continuous
// mega-circuit where you drive straight through ALL THREE BIOMES in one lap:
//   - Sector 1 (0-33%):  Pulse Grand Prix Circuit (asphalt, kerbs, green turf, grandstand & trees)
//   - Sector 2 (33-67%): Pulse Ridge Cliffs (52 m coastal viaduct, cliff walls, pines, ocean & 3 Stunt Ramps)
//   - Sector 3 (67-100%): Pulse City Neon Downtown (glowing skyscrapers, billboards, streetlamps & neon arches)
// TrackLifeDirector smoothly crossfades lighting, fog, and biome entry banners as you drive!
public static class WorldTourTrackBuilder
{
    const string BaseScenePath = "Assets/Scenes/SampleScene.unity";
    const string WorldScenePath = "Assets/Scenes/WorldTourScene.unity";
    const string GeneratedFolder = "Assets/Track/WorldTourGenerated";
    const string MaterialsFolder = "Assets/Track/WorldTourMaterials";
    const string TexturesFolder = "Assets/Track/Textures";
    const string RootName = "Track";

    const int BarrierChunk = 32;
    const float OceanY = -12f;

    static readonly Vector3 StartLineNear = new Vector3(0f, 0f, -15f);
    static readonly Vector3 SpawnNear = new Vector3(0f, 0f, -50f);

    [MenuItem("Pulse/Build World Tour Track (All Biomes)", priority = 5)]
    public static void BuildWorldTourScene()
    {
        if (!System.IO.File.Exists(BaseScenePath))
        {
            Debug.LogError($"Pulse: Base scene not found at {BaseScenePath}.");
            return;
        }

        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        var baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(baseScene, WorldScenePath);
        var scene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);

        RebuildInActiveScene(scene);
        EditorSceneManager.SaveScene(scene, WorldScenePath);
        RegisterSceneInBuildSettings(WorldScenePath);

        Debug.Log($"Pulse: Built & saved '{WorldScenePath}' (WORLD TOUR — All Biomes) and registered in Build Settings!");
    }

    static void RegisterSceneInBuildSettings(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool hasBase = false, hasTarget = false;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].path == BaseScenePath) { list[i].enabled = true; hasBase = true; }
            if (list[i].path == path) { list[i].enabled = true; hasTarget = true; }
        }
        if (!hasBase) list.Add(new EditorBuildSettingsScene(BaseScenePath, true));
        if (!hasTarget) list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void RebuildInActiveScene(Scene scene)
    {
        var s = TrackLayout.Settings.CliffStunt;
        s.halfWidth = 8.0f;
        s.barrierOffset = 11.2f;
        var d = TrackLayout.Build(TrackLayout.WorldTourCircuit, s);
        int startIndex = TrackGeometry.Closest(d.center, StartLineNear);
        var report = new StringBuilder("Pulse > Build World Tour Track (All 3 Biomes)\n");

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == RootName || root.name == "Ground" || root.name == "InfieldGround")
                Object.DestroyImmediate(root);
        }

        // --- Materials across all 3 biomes ---
        PulseAssets.AsphaltTextures(TexturesFolder, out var asphaltTex, out var asphaltN, out var asphaltMS);
        PulseAssets.GrassTextures(TexturesFolder, out var grassTex, out var grassN);
        PulseAssets.ConcreteTextures(TexturesFolder, out var concreteTex, out var concreteN);
        PulseAssets.CliffRockTextures(TexturesFolder, out var cliffTex, out var cliffN);
        var rampTex = PulseAssets.StuntRampTexture($"{TexturesFolder}/PulseStuntRamp.png");
        var checkTex = PulseAssets.CheckeredTexture($"{TexturesFolder}/PulseCheckered.png");
        var skyTexA = PulseAssets.SkyscraperFacadeTexture($"{TexturesFolder}/CitySkyscraperA.png", 101, new Color(0.18f, 0.88f, 1.0f));
        var skyTexB = PulseAssets.SkyscraperFacadeTexture($"{TexturesFolder}/CitySkyscraperB.png", 202, new Color(1.0f, 0.25f, 0.65f));

        var roadMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Road.mat", Color.white, 1.0f, asphaltTex, 0f, asphaltN, 0.85f, asphaltMS);
        var grassMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Grass.mat", Color.white, 0.10f, grassTex, 0f, grassN, 0.9f);
        var concreteMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Concrete.mat", new Color(0.68f, 0.68f, 0.70f), 0.22f, concreteTex, 0f, concreteN, 1.0f);
        var cliffMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_CliffRock.mat", Color.white, 0.10f, cliffTex, 0f, cliffN, 1.8f);
        var steelMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Steel.mat", new Color(0.15f, 0.17f, 0.22f), 0.62f, null, 0.82f);
        var checkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Check.mat", Color.white, 0.28f, checkTex);
        var rampMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Ramp.mat", Color.white, 0.45f, rampTex, 0.18f, emission: new Color(0.08f, 0.55f, 0.72f));
        var skyMatA = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_SkyA.mat", Color.white, 0.75f, skyTexA, 0.25f, emission: new Color(1.1f, 1.15f, 1.25f), emissionMap: skyTexA);
        var skyMatB = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_SkyB.mat", Color.white, 0.75f, skyTexB, 0.25f, emission: new Color(1.15f, 1.0f, 1.2f), emissionMap: skyTexB);
        var pineMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Pine.mat", new Color(0.13f, 0.26f, 0.13f), 0.10f);
        var trunkMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Trunk.mat", new Color(0.28f, 0.20f, 0.14f), 0.08f);
        var cyanGlow = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Cyan.mat", new Color(0.14f, 0.92f, 1.0f), 0.6f, emission: new Color(0.3f, 2.8f, 3.8f));
        var magentaGlow = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Magenta.mat", new Color(1.0f, 0.18f, 0.58f), 0.6f, emission: new Color(3.2f, 0.3f, 1.8f));
        var redGlow = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Red.mat", new Color(1.0f, 0.16f, 0.12f), 0.6f, emission: new Color(3.2f, 0.25f, 0.18f));
        var oceanMat = PulseAssets.LitMaterial($"{MaterialsFolder}/WT_Ocean.mat", new Color(0.03f, 0.15f, 0.28f), 0.92f, null, 0.22f);

        var barrierPhys = PulseAssets.PhysicsMaterial("Assets/Physics", VehiclePhysicsMaterials.CreateBarrier());

        var track = new GameObject(RootName);
        var generated = new HashSet<string>();

        int SectorOf(int i)
        {
            float frac = TrackGeometry.Wrap(i - startIndex, d.Count) / (float)d.Count;
            return frac < 0.33f ? 0 : (frac < 0.67f ? 1 : 2);
        }

        // --- 1. Continuous Road & Viaduct Deck ---
        var road = new MeshBuilder("WT_Road");
        var deck = new MeshBuilder("WT_Deck");
        var piers = new MeshBuilder("WT_Piers");
        for (int i = 0; i < d.Count; i++)
        {
            int j = (i + 1) % d.Count;
            float v0 = i * d.spacing / 14f, v1 = (i + 1) * d.spacing / 14f;
            Vector3 l0 = P(d, i, -s.halfWidth), l1 = P(d, j, -s.halfWidth);
            Vector3 r0 = P(d, i, s.halfWidth), r1 = P(d, j, s.halfWidth);
            road.Quad(l0, l1, r0, r1, d.up[i], 0, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(1f, v0), new Vector2(1f, v1));

            Vector3 shL0 = P(d, i, -d.barrierLeft[i]), shL1 = P(d, j, -d.barrierLeft[j]);
            Vector3 shR0 = P(d, i, d.barrierRight[i]), shR1 = P(d, j, d.barrierRight[j]);
            deck.Quad(shL0, shL1, l0, l1, d.up[i], 0);
            deck.Quad(r0, r1, shR0, shR1, d.up[i], 0);

            if (d.center[i].y > 2.0f)
            {
                Vector3 drop = Vector3.down * 2.8f;
                deck.Quad(shR0 + drop, shR1 + drop, shR0, shR1, FlatRight(d, i), 0);
                deck.Quad(shL0, shL1, shL0 + drop, shL1 + drop, -FlatRight(d, i), 0);
                if (i % 18 == 0)
                {
                    float topY = d.center[i].y - 2.6f, h = topY - (OceanY - 4f);
                    Vector3 f = d.tangent[i], r = FlatRight(d, i);
                    foreach (float lat in new[] { -5.0f, 5.0f })
                    {
                        Vector3 pc = d.center[i] + r * lat;
                        pc.y = (OceanY - 4f) + h * 0.5f;
                        AddBox(piers, pc, f, r, Vector3.up, 2.0f, h, 3.0f);
                    }
                }
            }
        }
        AddSurface(Make(track, "Road", road, roadMat, generated, collider: true), "Asphalt", 1.0f, 0.012f);
        AddSurface(Make(track, "Deck", deck, concreteMat, generated, collider: true), "Asphalt", 0.92f, 0.015f);
        if (piers.QuadCount > 0) Make(track, "ViaductPiers", piers, concreteMat, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;

        // Checkered Start/Finish
        var check = new MeshBuilder("WT_StartFinish");
        {
            Vector3 f = d.tangent[startIndex] * 1.15f;
            check.Quad(P(d, startIndex, -s.halfWidth + 0.3f, 0.01f) - f, P(d, startIndex, -s.halfWidth + 0.3f, 0.01f) + f,
                       P(d, startIndex, s.halfWidth - 0.3f, 0.01f) - f, P(d, startIndex, s.halfWidth - 0.3f, 0.01f) + f,
                       d.up[startIndex], 0, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(3f, 0f), new Vector2(3f, 1f));
        }
        Make(track, "StartFinishBand", check, checkMat, generated, collider: false, castShadows: false);

        // --- 2. Full-Height Solid Colliding Barriers around Entire Mega-Circuit ---
        var barriers = new GameObject("Barriers");
        barriers.transform.SetParent(track.transform, false);
        var neonCyan = new MeshBuilder("WT_NeonCyan");
        var neonMag = new MeshBuilder("WT_NeonMag");
        var neonRed = new MeshBuilder("WT_NeonRed");

        foreach (float side in new[] { -1f, 1f })
        {
            string sName = side < 0f ? "L" : "R";
            for (int c = 0, chunk = 0; c < d.Count; c += BarrierChunk, chunk++)
            {
                var vis = new MeshBuilder($"WT_Bar_{sName}_{chunk:00}");
                var col = new MeshBuilder($"WT_BarCol_{sName}_{chunk:00}");
                int end = Mathf.Min(c + BarrierChunk, d.Count);
                for (int i = c; i < end; i++)
                {
                    int j = (i + 1) % d.Count;
                    Vector3 bI = P(d, i, side * (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]));
                    Vector3 bJ = P(d, j, side * (side < 0f ? d.barrierLeft[j] : d.barrierRight[j]));
                    Vector3 outI = FlatRight(d, i) * side, outJ = FlatRight(d, j) * side;

                    float wh = 1.05f;
                    Vector3 ibI = bI + Vector3.down * 0.4f, ibJ = bJ + Vector3.down * 0.4f;
                    Vector3 itI = bI + Vector3.up * wh, itJ = bJ + Vector3.up * wh;
                    Vector3 otI = itI + outI * 0.6f, otJ = itJ + outJ * 0.6f;
                    Vector3 obI = ibI + outI * 0.6f, obJ = ibJ + outJ * 0.6f;
                    vis.Quad(ibI, ibJ, itI, itJ, -outI, 0);
                    vis.Quad(itI, itJ, otI, otJ, Vector3.up, 0);
                    vis.Quad(otI, otJ, obI, obJ, outI, 0);

                    Vector3 citI = bI + Vector3.up * 2.3f, citJ = bJ + Vector3.up * 2.3f;
                    Vector3 cotI = citI + outI * 0.95f, cotJ = citJ + outJ * 0.95f;
                    col.Quad(ibI, ibJ, citI, citJ, -outI, 0);
                    col.Quad(citI, citJ, cotI, cotJ, Vector3.up, 0);
                    col.Quad(cotI, cotJ, obI + outI * 0.35f, obJ + outJ * 0.35f, outI, 0);

                    int sec = SectorOf(i);
                    if (sec == 2 && i % 2 == 0)
                    {
                        var gT = (side < 0f) ? neonCyan : neonMag;
                        gT.Quad(bI - outI * 0.04f + Vector3.up * 0.92f, bJ - outJ * 0.04f + Vector3.up * 0.92f,
                                bI - outI * 0.04f + Vector3.up * 1.04f, bJ - outJ * 0.04f + Vector3.up * 1.04f, -outI, 0);
                    }
                }
                Make(barriers, vis.Name, vis, concreteMat, generated, collider: false);
                var cm = PulseAssets.SaveMesh(col.Build(), GeneratedFolder);
                generated.Add(cm.name);
                var cgo = new GameObject(col.Name);
                cgo.transform.SetParent(barriers.transform, false);
                cgo.isStatic = true;
                var mc = cgo.AddComponent<MeshCollider>();
                mc.sharedMesh = cm;
                mc.sharedMaterial = barrierPhys;
            }
        }

        // --- 3. Biome-Specific Scenery per Sector! ---
        var cliffs = new MeshBuilder("WT_Cliffs");
        var trees = new MeshBuilder("WT_Trees");
        var trunks = new MeshBuilder("WT_Trunks");
        var skyA = new MeshBuilder("WT_SkyscrapersA");
        var skyB = new MeshBuilder("WT_SkyscrapersB");
        var arches = new MeshBuilder("WT_Arches");
        var rng = new System.Random(2026);

        // Sector 1 (GP) & Sector 3 (City) flat ground plane at y = -0.15m; Sector 2 ocean at y = -12m
        var gpGround = new MeshBuilder("WT_Ground");
        gpGround.Quad(new Vector3(-450f, -0.18f, -550f), new Vector3(-450f, -0.18f, 550f),
                      new Vector3( 460f, -0.18f, -550f), new Vector3( 460f, -0.18f, 550f),
                      Vector3.up, 0, new Vector2(0f, 0f), new Vector2(0f, 45f), new Vector2(45f, 0f), new Vector2(45f, 45f));
        AddSurface(Make(track, "Ground", gpGround, grassMat, generated, collider: true, castShadows: false), "Grass", 0.55f, 0.08f);

        var ocean = new MeshBuilder("WT_Ocean");
        ocean.Quad(new Vector3(380f, OceanY, -750f), new Vector3(380f, OceanY, 950f),
                   new Vector3(1650f, OceanY, -750f), new Vector3(1650f, OceanY, 950f), Vector3.up, 0);
        Make(track, "Ocean", ocean, oceanMat, generated, collider: false, castShadows: false);

        for (int i = 0; i < d.Count; i += 3)
        {
            int j = (i + 3) % d.Count;
            int sec = SectorOf(i);
            Vector3 cI = d.center[i], cJ = d.center[j];
            Vector3 rI = FlatRight(d, i), rJ = FlatRight(d, j), fI = d.tangent[i];

            if (sec == 0 && i % 6 == 0)
            {
                // GP Sector: European pines & trees lining both sides
                foreach (float side in new[] { -1f, 1f })
                {
                    float off = (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]) + 14f + (float)rng.NextDouble() * 32f;
                    Vector3 tp = cI + rI * (side * off);
                    tp.y = -0.18f;
                    float sc = 0.9f + (float)rng.NextDouble() * 0.9f;
                    AddBox(trunks, tp + Vector3.up * (1.8f * sc), fI, rI, Vector3.up, 0.45f * sc, 3.6f * sc, 0.45f * sc);
                    AddBox(trees, tp + Vector3.up * (4.8f * sc), fI, rI, Vector3.up, 3.4f * sc, 3.4f * sc, 3.4f * sc);
                }
            }
            else if (sec == 1)
            {
                // Cliff Sector: Towering inland cliff wall + sheer ocean drop + cliff pines
                float offL = d.barrierLeft[i] + 2f, offLJ = d.barrierLeft[j] + 2f;
                float nI = Mathf.PerlinNoise(cI.x * 0.009f, cI.z * 0.009f);
                float nJ = Mathf.PerlinNoise(cJ.x * 0.009f, cJ.z * 0.009f);
                Vector3 fLI = cI - rI * offL + Vector3.down * 4f, fLJ = cJ - rJ * offLJ + Vector3.down * 4f;
                Vector3 pLI = cI - rI * (offL + 36f) + Vector3.up * (42f + nI * 48f);
                Vector3 pLJ = cJ - rJ * (offLJ + 36f) + Vector3.up * (42f + nJ * 48f);
                cliffs.Quad(fLI, fLJ, pLI, pLJ, rI, 0);

                Vector3 lipI = cI + rI * (d.barrierRight[i] + 1f) + Vector3.down * 3f;
                Vector3 lipJ = cJ + rJ * (d.barrierRight[j] + 1f) + Vector3.down * 3f;
                Vector3 seaI = new Vector3(lipI.x + rI.x * 20f, OceanY - 4f, lipI.z + rI.z * 20f);
                Vector3 seaJ = new Vector3(lipJ.x + rJ.x * 20f, OceanY - 4f, lipJ.z + rJ.z * 20f);
                cliffs.Quad(lipI, lipJ, seaI, seaJ, rI, 0);
            }
            else if (sec == 2 && i % 12 == 0)
            {
                // City Sector: Glowing midnight skyscrapers flanking both sides of the street!
                foreach (float side in new[] { -1f, 1f })
                {
                    float w = 18f + (float)rng.NextDouble() * 14f;
                    float h = 42f + (float)rng.NextDouble() * 88f;
                    float off = (side < 0f ? d.barrierLeft[i] : d.barrierRight[i]) + w * 0.65f + 6f;
                    Vector3 bp = cI + rI * (side * off);
                    bp.y = -0.2f;
                    var target = ((i + (side > 0 ? 1 : 0)) % 2 == 0) ? skyA : skyB;
                    AddBuilding(target, bp, fI, rI, w, h, w);
                }
            }
        }

        // 3 Biome Sector Gate Arches (0%, 33%, 67%)
        float[] gateFracs = { 0f, 0.33f, 0.67f };
        for (int g = 0; g < gateFracs.Length; g++)
        {
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(gateFracs[g] * d.Count), d.Count);
            Vector3 c = d.center[st], f = d.tangent[st], r = FlatRight(d, st);
            float sp = Mathf.Max(d.barrierLeft[st], d.barrierRight[st]) + 1.0f;
            AddBox(arches, c - r * sp + Vector3.up * 4.6f, f, r, Vector3.up, 1.2f, 9.2f, 1.5f);
            AddBox(arches, c + r * sp + Vector3.up * 4.6f, f, r, Vector3.up, 1.2f, 9.2f, 1.5f);
            AddBox(arches, c + Vector3.up * 9.2f, f, r, Vector3.up, sp * 2f + 1.6f, 1.3f, 1.7f);
            var gm = g == 0 ? neonRed : (g == 1 ? neonCyan : neonMag);
            AddBox(gm, c + Vector3.up * 8.5f - f * 0.85f, f, r, Vector3.up, sp * 2f, 0.28f, 0.16f);
        }

        // 3 Stunt Ramps in Sector 2 (Pulse Ridge Cliff section!)
        BuildWorldTourRamps(track, d, startIndex, generated, rampMat, steelMat, cyanGlow, magentaGlow);

        if (cliffs.QuadCount > 0) Make(track, "CliffWalls", cliffs, cliffMat, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (trunks.QuadCount > 0) Make(track, "GPTrunks", trunks, trunkMat, generated, collider: false);
        if (trees.QuadCount > 0) Make(track, "GPTrees", trees, pineMat, generated, collider: false);
        if (skyA.QuadCount > 0) Make(track, "CitySkyscrapersA", skyA, skyMatA, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (skyB.QuadCount > 0) Make(track, "CitySkyscrapersB", skyB, skyMatB, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (arches.QuadCount > 0) Make(track, "SectorArches", arches, steelMat, generated, collider: true).GetComponent<MeshCollider>().sharedMaterial = barrierPhys;
        if (neonCyan.QuadCount > 0) Make(track, "NeonCyan", neonCyan, cyanGlow, generated, collider: false, castShadows: false);
        if (neonMag.QuadCount > 0) Make(track, "NeonMag", neonMag, magentaGlow, generated, collider: false, castShadows: false);
        if (neonRed.QuadCount > 0) Make(track, "NeonRed", neonRed, redGlow, generated, collider: false, castShadows: false);

        // --- 4. TrackPath Metadata ---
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
        path.trackName = "WORLD TOUR";
        path.isStuntTrack = true;
        path.isNightTrack = false;
        path.isWorldTour = true;

        PlaceStartFinish(scene, d, s, startIndex, report);
        PlaceSpawn(scene, d, TrackGeometry.Closest(d.center, SpawnNear), report);

        RemoveStaleMeshes(generated);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(report.ToString());
    }

    static void BuildWorldTourRamps(GameObject track, TrackLayout.Data d, int startIndex, HashSet<string> generated,
        Material rampMat, Material steelMat, Material cyanGlow, Material magentaGlow)
    {
        var root = new GameObject("WorldTourStuntRamps");
        root.transform.SetParent(track.transform, false);
        var specs = new (float frac, float lat, StuntRamp.RampType type, string label)[]
        {
            (0.42f,  2.4f, StuntRamp.RampType.FlatJump,       "CLIFF SKY LAUNCH!"),
            (0.52f, -2.5f, StuntRamp.RampType.BarrelRollRight,"WORLD TOUR BARREL ROLL!"),
            (0.61f,  2.2f, StuntRamp.RampType.FlatJump,       "INTO PULSE CITY!")
        };
        for (int idx = 0; idx < specs.Length; idx++)
        {
            var sp = specs[idx];
            int st = TrackGeometry.Wrap(startIndex + Mathf.RoundToInt(sp.frac * d.Count), d.Count);
            Vector3 fwd = d.tangent[st], right = d.right[st], up = d.up[st];
            Vector3 origin = d.center[st] + right * sp.lat;
            float len = 16f, hw = 2.7f, peak = 2.6f;

            var mb = new MeshBuilder($"WT_Ramp_{idx}");
            for (int k = 0; k < 8; k++)
            {
                float t0 = k / 8f, t1 = (k + 1) / 8f;
                float h0 = peak * Mathf.Pow(t0, 1.55f), h1 = peak * Mathf.Pow(t1, 1.55f);
                float tw0 = sp.type == StuntRamp.RampType.BarrelRollRight ? peak * 0.5f * Mathf.Pow(t0, 1.7f) : 0f;
                float tw1 = sp.type == StuntRamp.RampType.BarrelRollRight ? peak * 0.5f * Mathf.Pow(t1, 1.7f) : 0f;
                mb.Quad(origin + fwd * (t0 * len) - right * hw + up * (h0 + tw0),
                        origin + fwd * (t1 * len) - right * hw + up * (h1 + tw1),
                        origin + fwd * (t0 * len) + right * hw + up * h0,
                        origin + fwd * (t1 * len) + right * hw + up * h1,
                        up, 0, new Vector2(0f, t0 * 2f), new Vector2(0f, t1 * 2f), new Vector2(1f, t0 * 2f), new Vector2(1f, t1 * 2f));
            }
            var go = Make(root, $"WT_Ramp_{idx}", mb, rampMat, generated, collider: true);
            AddSurface(go, "Asphalt", 1.0f, 0.01f);

            var trig = new GameObject("LaunchTrigger");
            trig.transform.SetParent(go.transform, false);
            trig.transform.SetPositionAndRotation(origin + fwd * (len * 0.88f) + up * (peak + 1.1f), Quaternion.LookRotation(fwd, up));
            var box = trig.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(hw * 2f + 0.6f, 2.8f, 3.8f);
            var sr = trig.AddComponent<StuntRamp>();
            sr.rampType = sp.type;
            sr.rampLabel = sp.label;
        }
    }

    static void AddBuilding(MeshBuilder walls, Vector3 baseCenter, Vector3 f, Vector3 r, float sx, float sy, float sz)
    {
        Vector3 hx = r * (sx * 0.5f), hz = f * (sz * 0.5f), hy = Vector3.up * sy;
        Vector3 b00 = baseCenter - hx - hz, b10 = baseCenter + hx - hz;
        Vector3 b01 = baseCenter - hx + hz, b11 = baseCenter + hx + hz;
        Vector3 t00 = b00 + hy, t10 = b10 + hy, t01 = b01 + hy, t11 = b11 + hy;
        float uX = Mathf.Max(1f, Mathf.Round(sx / 10f)), vH = Mathf.Max(1f, Mathf.Round(sy / 22f));
        walls.Quad(b00, t00, b10, t10, -f, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uX, 0f), new Vector2(uX, vH));
        walls.Quad(b11, t11, b01, t01,  f, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uX, 0f), new Vector2(uX, vH));
        walls.Quad(b01, t01, b00, t00, -r, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uX, 0f), new Vector2(uX, vH));
        walls.Quad(b10, t10, b11, t11,  r, 0, new Vector2(0f, 0f), new Vector2(0f, vH), new Vector2(uX, 0f), new Vector2(uX, vH));
    }

    static void AddBox(MeshBuilder mb, Vector3 c, Vector3 f, Vector3 r, Vector3 u, float sx, float sy, float sz)
    {
        Vector3 hx = r * (sx * 0.5f), hy = u * (sy * 0.5f), hz = f * (sz * 0.5f);
        Vector3 p000 = c - hx - hy - hz, p100 = c + hx - hy - hz, p010 = c - hx + hy - hz, p110 = c + hx + hy - hz;
        Vector3 p001 = c - hx - hy + hz, p101 = c + hx - hy + hz, p011 = c - hx + hy + hz, p111 = c + hx + hy + hz;
        mb.Quad(p010, p011, p110, p111, u, 0);
        mb.Quad(p000, p100, p001, p101, -u, 0);
        mb.Quad(p000, p010, p100, p110, -f, 0);
        mb.Quad(p101, p111, p001, p011, f, 0);
        mb.Quad(p001, p011, p000, p010, -r, 0);
        mb.Quad(p100, p110, p101, p111, r, 0);
    }

    static Vector3 P(TrackLayout.Data d, int i, float lateral, float lift = 0f) => d.center[i] + d.right[i] * lateral + d.up[i] * lift;
    static Vector3 FlatRight(TrackLayout.Data d, int i) { Vector3 r = d.right[i]; r.y = 0f; return r.normalized; }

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
        ts.surfaceName = name; ts.grip = grip; ts.rollingResistance = rolling;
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
        report.AppendLine($"Start/Finish gate placed at station {i}.");
    }

    static void PlaceSpawn(Scene scene, TrackLayout.Data d, int i, StringBuilder report)
    {
        var spawn = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "SpawnPoint");
        if (spawn == null) spawn = new GameObject("SpawnPoint");
        Vector3 pos = d.center[i] + Vector3.up * 0.45f;
        Quaternion rot = Quaternion.LookRotation(d.tangent[i], Vector3.up);
        spawn.transform.SetPositionAndRotation(pos, rot);
        var car = Object.FindAnyObjectByType<CarController>();
        if (car != null) { car.spawnPoint = spawn.transform; car.transform.SetPositionAndRotation(pos, rot); }
        report.AppendLine($"Spawn point placed at station {i}.");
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
            if (Vector3.Dot(n, facing) >= 0f) { tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 3); }
            else { tris.Add(k); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3); tris.Add(k + 1); }
            QuadCount++;
        }

        public Mesh Build()
        {
            var m = new Mesh { name = Name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
