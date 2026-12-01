using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Runtime Track Life & Dynamic Atmosphere Director (runs on EVERY track!):
//  - Spawns animated fluttering trackside festival flags & pennants along straights/corners
//  - Flies 3 illuminated aerial camera drones / festival helicopters with blinking nav beacons
//  - Pulses sequential chasing LED corner chevrons so every bend pops visually
//  - Emits biome-tailored ambient floating particles (sunlit dust/leaves, sunset sea-spray, neon night mist)
//  - In Pulse City (and World Tour's City sector), brings the midnight metropolis alive with:
//      * Dynamic 8-light car-following real-time URP streetlamp pool rig (warm sodium & neon washes)
//      * Glowing road-surface streetlamp light pools along the entire avenue
//      * Sweeping rooftop sky searchlights above downtown
//      * Cruising distant side-street traffic headlight/taillight trails
//  - On WorldTourScene (path.isWorldTour == true), smoothly crossfades atmosphere/lighting
//    and displays sector banners as you blast from GP Circuit -> Pulse Ridge Cliffs -> Pulse City!
public class TrackLifeDirector : MonoBehaviour
{
    public CarController car;
    public TrackPath path;
    public HUD hud;

    private struct FlagProp
    {
        public Transform cloth;
        public float phase;
    }

    private struct DroneProp
    {
        public Transform root;
        public Light navLight;
        public int baseStation;
        public float orbitRadius;
        public float height;
        public float speed;
        public float phase;
    }

    private struct BeaconProp
    {
        public MeshRenderer renderer;
        public int seqIndex;
    }

    private struct SearchlightProp
    {
        public Transform pivot;
        public float baseYaw;
        public float speed;
        public float phase;
        public float tiltAmp;
    }

    private struct DistantTrafficProp
    {
        public Transform root;
        public Vector3 startPos;
        public Vector3 dir;
        public float span;
        public float speed;
        public float phase;
    }

    private struct CoastalBirdProp { public Transform root; public Transform wingL; public Transform wingR; public Vector3 center; public float radius; public float height; public float speed; public float phase; }
    private struct CoastalBoatProp { public Transform root; public Vector3 center; public float radius; public float speed; public float phase; }

    private readonly List<FlagProp> flags = new List<FlagProp>();
    private readonly List<DroneProp> drones = new List<DroneProp>();
    private readonly List<BeaconProp> beacons = new List<BeaconProp>();
    private readonly List<Light> dynamicStreetLights = new List<Light>();
    private readonly List<int> streetLampStations = new List<int>();
    private readonly List<SearchlightProp> searchlights = new List<SearchlightProp>();
    private readonly List<DistantTrafficProp> distantTraffic = new List<DistantTrafficProp>();
    private readonly List<CoastalBirdProp> coastalBirds = new List<CoastalBirdProp>();
    private readonly List<CoastalBoatProp> coastalBoats = new List<CoastalBoatProp>();

    private GameObject lifeRoot;
    private Transform blimpRoot;
    private Vector3 blimpCenter;
    private ParticleSystem ambientPS;
    private ParticleSystem cityRainPS;
    private ParticleSystem cityRainSplashPS;
    private AudioSource cityRainAudio;
    private Material beaconOnMat;
    private Material beaconOffMat;
    private int lastWorldSector = -1;
    private Light sunLight;
    private int lastCarStation = -1;

    // Realistic midnight metropolis streetlighting: warm high-pressure sodium-amber & crisp architectural LED white
    // (lets neon car underglow, taillights, and downtown billboards pop naturally by contrast!)
    static readonly Color[] CityLampPalette =
    {
        new Color(1.00f, 0.73f, 0.38f), // Warm high-pressure sodium amber
        new Color(1.00f, 0.76f, 0.44f), // Warm sodium gold
        new Color(0.84f, 0.92f, 1.00f), // Crisp modern architectural LED white
        new Color(1.00f, 0.72f, 0.36f), // Warm sodium amber
    };

    void Start()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        if (path == null) path = Object.FindAnyObjectByType<TrackPath>();
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();

        foreach (var l in Object.FindObjectsByType<Light>())
        {
            if (l.type == LightType.Directional && l.transform.root.name != "Pulse_ShowroomStudio")
            {
                sunLight = l;
                break;
            }
        }

        if (path == null || path.Count < 30) return;

        lifeRoot = new GameObject("Pulse_TrackLife");
        lifeRoot.transform.SetParent(transform, false);

        SpawnFlags();
        SpawnAerialDrones();
        SpawnFestivalBlimp();
        if (!path.isNightTrack || path.isWorldTour) SpawnChasingCornerBeacons();
        SpawnAmbientParticles();

        if (path.isNightTrack || path.isWorldTour)
            SpawnCityNightlife();
        if (path.isStuntTrack && !path.isNightTrack)
            SpawnCoastalWildlife();
    }

    // Brings Pulse Ridge alive with soaring coastal seagulls and distant sunlit sailboats gliding across the ocean!
    void SpawnCoastalWildlife()
    {
        var coastRoot = new GameObject("Coastal_Wildlife").transform;
        coastRoot.SetParent(lifeRoot.transform, false);
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var birdMat = MakeMat(lit, "SeagullWhite", new Color(0.95f, 0.96f, 0.98f), 0f, 0.25f);
        var hullMat = MakeMat(lit, "YachtHull",    new Color(0.94f, 0.94f, 0.92f), 0.15f, 0.65f);
        var sailMat = MakeMat(lit, "YachtSail",    new Color(0.98f, 0.92f, 0.84f), 0f, 0.20f);

        // 14 soaring seagulls circling over the ocean cliffs & sea stacks
        for (int i = 0; i < 14; i++)
        {
            int st = (i * (path.Count / 14)) % path.Count;
            Vector3 r = path.right[st]; r.y = 0f; r.Normalize();
            Vector3 anchor = path.center[st] + r * (28f + (i % 3) * 18f);
            var bRoot = new GameObject($"Seagull_{i}").transform;
            bRoot.SetParent(coastRoot, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(bRoot, false);
            body.transform.localScale = new Vector3(0.24f, 0.16f, 0.72f);
            body.GetComponent<MeshRenderer>().sharedMaterial = birdMat;

            var wL = new GameObject("WingL").transform; wL.SetParent(bRoot, false);
            var wLm = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(wLm.GetComponent<Collider>());
            wLm.transform.SetParent(wL, false); wLm.transform.localPosition = new Vector3(-0.62f, 0f, 0f); wLm.transform.localScale = new Vector3(1.15f, 0.05f, 0.34f);
            wLm.GetComponent<MeshRenderer>().sharedMaterial = birdMat;

            var wR = new GameObject("WingR").transform; wR.SetParent(bRoot, false);
            var wRm = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(wRm.GetComponent<Collider>());
            wRm.transform.SetParent(wR, false); wRm.transform.localPosition = new Vector3(0.62f, 0f, 0f); wRm.transform.localScale = new Vector3(1.15f, 0.05f, 0.34f);
            wRm.GetComponent<MeshRenderer>().sharedMaterial = birdMat;

            coastalBirds.Add(new CoastalBirdProp
            {
                root = bRoot, wingL = wL, wingR = wR, center = anchor,
                radius = 18f + (i % 4) * 9f, height = 10f + (i % 5) * 6f,
                speed = 0.38f + (i % 3) * 0.10f, phase = i * 1.15f
            });
        }

        // 5 distant cruising sailboats gliding across the sunset ocean below
        for (int b = 0; b < 5; b++)
        {
            int st = (b * (path.Count / 5) + 12) % path.Count;
            Vector3 r = path.right[st]; r.y = 0f; r.Normalize();
            Vector3 anchor = path.center[st] + r * (135f + b * 24f);
            anchor.y = -13.6f;
            var boat = new GameObject($"CoastalYacht_{b}").transform;
            boat.SetParent(coastRoot, false);
            var hull = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(hull.GetComponent<Collider>());
            hull.transform.SetParent(boat, false); hull.transform.localScale = new Vector3(3.4f, 1.5f, 11.5f);
            hull.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
            var sail = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(sail.GetComponent<Collider>());
            sail.transform.SetParent(boat, false); sail.transform.localPosition = new Vector3(0f, 6.2f, 0.5f); sail.transform.localScale = new Vector3(0.22f, 10.5f, 5.8f);
            sail.GetComponent<MeshRenderer>().sharedMaterial = sailMat;

            coastalBoats.Add(new CoastalBoatProp
            {
                root = boat, center = anchor, radius = 45f + b * 14f, speed = 0.045f + b * 0.008f, phase = b * 1.3f
            });
        }
    }

    // ================= LIVELY PULSE CITY STREET LIGHTING & NIGHTLIFE =================
    void SpawnCityNightlife()
    {
        // Determine which track stations belong to the midnight city
        int startSt = path.isWorldTour ? Mathf.RoundToInt(path.Count * 0.67f) : 0;
        int endSt = path.Count;

        // 1. Collect streetlamp stations every 10 stations (matching CityTrackBuilder lamp poles!)
        streetLampStations.Clear();
        for (int i = startSt; i < endSt; i += 10)
            streetLampStations.Add(path.Wrap(path.startIndex + i));

        // 2. Pooled 8 real-time car-following URP streetlamp PointLights
        //    Moves smoothly to the 8 nearest lamps around/ahead of the player so EVERY lamp illuminates the road & car!
        var rigRoot = new GameObject("City_DynamicStreetLights");
        rigRoot.transform.SetParent(lifeRoot.transform, false);
        for (int i = 0; i < 8; i++)
        {
            var lGo = new GameObject($"DynStreetLight_{i}");
            lGo.transform.SetParent(rigRoot.transform, false);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = CityLampPalette[i % CityLampPalette.Length];
            l.intensity = 10.5f;
            l.range = 21f;
            l.shadows = LightShadows.None;
            dynamicStreetLights.Add(l);
        }

        // 3. Moody wet-asphalt streetlamp reflection pools + subtle downward volumetric mist cones
        var poolsRoot = new GameObject("City_StreetlightPools");
        poolsRoot.transform.SetParent(lifeRoot.transform, false);
        var poolMats = new Material[CityLampPalette.Length];
        var coneMats = new Material[CityLampPalette.Length];
        var haloMats = new Material[CityLampPalette.Length];
        for (int c = 0; c < CityLampPalette.Length; c++)
        {
            Color col = CityLampPalette[c];
            poolMats[c] = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, new Color(col.r, col.g, col.b, 0.065f), additive: true);
            coneMats[c] = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, new Color(col.r, col.g, col.b, 0.032f), additive: true);
            haloMats[c] = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, new Color(col.r, col.g, col.b, 0.14f), additive: true);
        }

        for (int idx = 0; idx < streetLampStations.Count; idx++)
        {
            int st = streetLampStations[idx];
            int pal = idx % CityLampPalette.Length;
            Vector3 cPos = path.center[st];
            Vector3 fwd = path.Tangent(st);
            Vector3 r = path.right[st]; r.y = 0f; r.Normalize();

            // Elongated wet-asphalt reflection sheen stretching along the avenue beneath each streetlamp pair
            var pool = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(pool.GetComponent<Collider>());
            pool.name = $"LampRoadPool_{idx}";
            pool.transform.SetParent(poolsRoot.transform, false);
            pool.transform.position = cPos + Vector3.up * 0.085f;
            pool.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            pool.transform.localScale = new Vector3(path.halfWidth * 1.65f, 19.5f, 1f);
            var pmr = pool.GetComponent<MeshRenderer>();
            pmr.sharedMaterial = poolMats[pal];
            pmr.shadowCastingMode = ShadowCastingMode.Off;
            pmr.receiveShadows = false;

            // Soft volumetric light-cone haze + bulb halo under streetlamp fixtures
            if (idx % 2 == 0)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    float off = (side < 0f ? path.barrierLeft[st] : path.barrierRight[st]) - 1.9f;
                    Vector3 bulbPos = cPos + r * (side * off) + Vector3.up * 8.1f;
                    var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(halo.GetComponent<Collider>());
                    halo.name = $"LampHalo_{idx}_{(side < 0 ? "L" : "R")}";
                    halo.transform.SetParent(poolsRoot.transform, false);
                    halo.transform.position = bulbPos;
                    halo.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                    halo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
                    var hmr = halo.GetComponent<MeshRenderer>();
                    hmr.sharedMaterial = haloMats[pal];
                    hmr.shadowCastingMode = ShadowCastingMode.Off;
                    hmr.receiveShadows = false;

                    // Subtle downward atmospheric light cone in the mist
                    var cone = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(cone.GetComponent<Collider>());
                    cone.name = $"LampCone_{idx}_{(side < 0 ? "L" : "R")}";
                    cone.transform.SetParent(poolsRoot.transform, false);
                    cone.transform.position = bulbPos - Vector3.up * 3.1f;
                    cone.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                    cone.transform.localScale = new Vector3(4.2f, 6.8f, 1f);
                    var cmr = cone.GetComponent<MeshRenderer>();
                    cmr.sharedMaterial = coneMats[pal];
                    cmr.shadowCastingMode = ShadowCastingMode.Off;
                    cmr.receiveShadows = false;
                }
            }
        }

        if (path.isNightTrack)
        {
            EnhanceCityRoadWetness();
            SpawnCityDrizzle();
            SpawnUrbanSteamVents();
        }

        // 4. Sweeping Midnight Rooftop Searchlights across the downtown skyline
        if (path.isNightTrack)
        {
            var beamsRoot = new GameObject("City_SkySearchlights");
            beamsRoot.transform.SetParent(lifeRoot.transform, false);
            Color[] beamCols =
            {
                new Color(0.20f, 0.88f, 1.00f, 0.055f),
                new Color(1.00f, 0.24f, 0.66f, 0.050f),
                new Color(0.28f, 0.78f, 1.00f, 0.055f),
                new Color(1.00f, 0.78f, 0.28f, 0.045f),
            };
            Vector3[] beamAnchors =
            {
                blimpCenter + new Vector3(-55f, 24f, -45f),
                blimpCenter + new Vector3( 65f, 28f,  35f),
                blimpCenter + new Vector3(-35f, 30f,  90f),
                blimpCenter + new Vector3( 80f, 24f, -75f),
            };

            for (int b = 0; b < beamAnchors.Length; b++)
            {
                var pivot = new GameObject($"SearchlightPivot_{b}").transform;
                pivot.SetParent(beamsRoot.transform, false);
                pivot.position = beamAnchors[b];

                var mat = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, beamCols[b], additive: true);
                // Crossed additive quads form a crisp volumetric sky-beam from every camera angle
                for (int q = 0; q < 2; q++)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(quad.GetComponent<Collider>());
                    quad.transform.SetParent(pivot, false);
                    quad.transform.localPosition = new Vector3(0f, 68f, 0f);
                    quad.transform.localRotation = Quaternion.Euler(0f, q * 90f, 0f);
                    quad.transform.localScale = new Vector3(11f, 138f, 1f);
                    var mr = quad.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }

                searchlights.Add(new SearchlightProp
                {
                    pivot = pivot,
                    baseYaw = b * 90f,
                    speed = 0.35f + b * 0.08f,
                    phase = b * 1.65f,
                    tiltAmp = 24f + (b % 2) * 8f
                });
            }

            // 5. Lively Cruising Distant City Traffic Trails along outer intersecting downtown avenues
            SpawnDistantCityTraffic();
        }
    }

    void SpawnDistantCityTraffic()
    {
        var trafficRoot = new GameObject("City_DistantTraffic");
        trafficRoot.transform.SetParent(lifeRoot.transform, false);

        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var headMat = MakeMat(lit, "TrafficHeadlight", new Color(1.0f, 0.96f, 0.86f), 0f, 0.5f, new Color(3.2f, 3.0f, 2.5f));
        var tailMat = MakeMat(lit, "TrafficTaillight", new Color(1.0f, 0.14f, 0.10f), 0f, 0.5f, new Color(3.4f, 0.25f, 0.15f));
        var bodyMat = MakeMat(lit, "TrafficShell", new Color(0.08f, 0.09f, 0.13f), 0.5f, 0.75f);

        // Outer avenues well outside the race circuit barriers so traffic never interferes with racing
        (Vector3 start, Vector3 dir, float span)[] lanes =
        {
            (new Vector3(-160f, 0.55f, -310f), Vector3.forward, 620f),
            (new Vector3(-156f, 0.55f,  310f), Vector3.back,    620f),
            (new Vector3( 400f, 0.55f, -310f), Vector3.forward, 620f),
            (new Vector3( 396f, 0.55f,  310f), Vector3.back,    620f),
            (new Vector3(-180f, 0.55f, -320f), Vector3.right,   580f),
            (new Vector3( 400f, 0.55f, -316f), Vector3.left,    580f),
            (new Vector3(-180f, 0.55f,  320f), Vector3.right,   580f),
            (new Vector3( 400f, 0.55f,  316f), Vector3.left,    580f),
        };

        for (int i = 0; i < 12; i++)
        {
            var lane = lanes[i % lanes.Length];
            var carGo = new GameObject($"DistantTraffic_{i}");
            carGo.transform.SetParent(trafficRoot.transform, false);
            carGo.transform.rotation = Quaternion.LookRotation(lane.dir, Vector3.up);

            var shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(carGo.transform, false);
            shell.transform.localScale = new Vector3(1.85f, 1.15f, 4.2f);
            shell.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            foreach (float sx in new[] { -0.62f, 0.62f })
            {
                var hl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(hl.GetComponent<Collider>());
                hl.transform.SetParent(carGo.transform, false);
                hl.transform.localPosition = new Vector3(sx, -0.05f, 2.12f);
                hl.transform.localScale = new Vector3(0.36f, 0.18f, 0.08f);
                var hmr = hl.GetComponent<MeshRenderer>();
                hmr.sharedMaterial = headMat;
                hmr.shadowCastingMode = ShadowCastingMode.Off;

                var tl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tl.GetComponent<Collider>());
                tl.transform.SetParent(carGo.transform, false);
                tl.transform.localPosition = new Vector3(sx, 0.04f, -2.12f);
                tl.transform.localScale = new Vector3(0.42f, 0.16f, 0.08f);
                var tmr = tl.GetComponent<MeshRenderer>();
                tmr.sharedMaterial = tailMat;
                tmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            distantTraffic.Add(new DistantTrafficProp
            {
                root = carGo.transform,
                startPos = lane.start,
                dir = lane.dir,
                span = lane.span,
                speed = 18f + (i % 4) * 4.5f,
                phase = (i * 0.27f) % 1f
            });
        }
    }

    void UpdateCityNightlife(float t)
    {
        // 1. Keep the 8 real-time streetlamp PointLights snapped to the nearest lamps ahead of & around the car
        if (dynamicStreetLights.Count > 0 && streetLampStations.Count > 0 && car != null)
        {
            lastCarStation = path.Closest(car.transform.position, lastCarStation);

            // Find closest lamp station index
            int bestLampIdx = 0;
            int bestDist = int.MaxValue;
            for (int i = 0; i < streetLampStations.Count; i++)
            {
                int diff = Mathf.Abs(streetLampStations[i] - lastCarStation);
                diff = Mathf.Min(diff, path.Count - diff);
                if (diff < bestDist) { bestDist = diff; bestLampIdx = i; }
            }

            // Place 1 lamp behind the car + 7 lamps stretching forward along the road
            for (int k = 0; k < dynamicStreetLights.Count; k++)
            {
                int lampIdx = (bestLampIdx - 1 + k + streetLampStations.Count) % streetLampStations.Count;
                int st = streetLampStations[lampIdx];
                var l = dynamicStreetLights[k];
                l.transform.position = path.center[st] + Vector3.up * 7.6f;
                l.color = CityLampPalette[lampIdx % CityLampPalette.Length];
                float flicker = 0.96f + 0.04f * Mathf.Sin(t * 6.5f + lampIdx * 1.9f);
                l.intensity = (path.isWorldTour && lastWorldSector != 2 ? 0f : 10.5f) * flicker;
            }
        }

        // 2. Sweep rooftop searchlights smoothly across the midnight skyline
        for (int i = 0; i < searchlights.Count; i++)
        {
            var s = searchlights[i];
            if (s.pivot == null) continue;
            float pitch = Mathf.Sin(t * s.speed + s.phase) * s.tiltAmp;
            float yaw = s.baseYaw + Mathf.Cos(t * s.speed * 0.7f + s.phase) * 42f;
            s.pivot.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // 3. Glide distant city traffic cars along the outer downtown avenues
        for (int i = 0; i < distantTraffic.Count; i++)
        {
            var tr = distantTraffic[i];
            if (tr.root == null) continue;
            float dist = (tr.phase * tr.span + t * tr.speed) % tr.span;
            tr.root.position = tr.startPos + tr.dir * dist;
        }

        // 4. Keep aggressive midnight rain sheet, road splashes & rain ambience synced to player car
        if (car != null)
        {
            if (cityRainPS != null)
                cityRainPS.transform.position = car.transform.position + car.transform.forward * 16f + Vector3.up * 12f;
            if (cityRainSplashPS != null)
                cityRainSplashPS.transform.position = car.transform.position + car.transform.forward * 14f + Vector3.up * 0.12f;
            if (cityRainAudio != null)
            {
                float spdNorm = Mathf.Clamp01(car.SpeedKmh / 240f);
                cityRainAudio.volume = Mathf.Lerp(0.32f, 0.48f, spdNorm);
                cityRainAudio.pitch = Mathf.Lerp(0.96f, 1.12f, spdNorm);
            }
        }
    }

    // Gives Pulse City gritty dark damp-asphalt contrast & dims glaring orange light bars/emissives so neon pops cleanly
    void EnhanceCityRoadWetness()
    {
        var trackObj = GameObject.Find("Track");
        if (trackObj == null) return;

        // Dial down baked static StreetPool lights so they don't stack blindingly with our dynamic lamp rig
        foreach (var l in trackObj.GetComponentsInChildren<Light>())
        {
            if (l.type == LightType.Point && l.name.StartsWith("StreetPool"))
                l.intensity *= 0.28f;
        }

        var cloned = new Dictionary<Material, Material>();
        foreach (var mr in trackObj.GetComponentsInChildren<MeshRenderer>())
        {
            var mat = mr.sharedMaterial;
            if (mat == null) continue;
            string n = mat.name;
            bool isRoad = n.Contains("CityWetRoad");
            bool isHolo = n.Contains("PulseHolo");
            bool isAmber = n.Contains("CityNeonAmber");
            bool isNeon = isHolo || isAmber || n.Contains("CityNeon") || n.Contains("CityBill") || n.Contains("CitySkyscraper");
            if (!isRoad && !isNeon) continue;

            if (!cloned.TryGetValue(mat, out var inst))
            {
                inst = new Material(mat);
                if (isRoad)
                {
                    // Dark gritty damp asphalt: crisp specular reflections without mirror-glare blowout
                    if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", new Color(0.58f, 0.60f, 0.65f, 1f));
                    if (inst.HasProperty("_Smoothness")) inst.SetFloat("_Smoothness", 0.72f);
                }
                else
                {
                    if (isHolo && inst.HasProperty("_BaseColor"))
                    {
                        Color bc = inst.GetColor("_BaseColor");
                        bc.a *= 0.45f;
                        inst.SetColor("_BaseColor", bc);
                    }
                    if (inst.HasProperty("_EmissionColor"))
                    {
                        Color em = inst.GetColor("_EmissionColor");
                        float scale = isHolo ? 0.22f
                                    : (isAmber ? 0.28f
                                    : (n.Contains("CityNeonWhite") ? 0.42f
                                    : (n.Contains("CitySkyscraper") ? 0.56f : 0.65f)));
                        inst.SetColor("_EmissionColor", em * scale);
                    }
                }
                cloned[mat] = inst;
            }
            mr.sharedMaterial = inst;
        }
    }

    // Aggressive wind-driven midnight downpour + ground rain splashes + procedural rain soundscape
    void SpawnCityDrizzle()
    {
        var go = new GameObject("City_MidnightRain");
        go.transform.SetParent(lifeRoot.transform, false);
        cityRainPS = go.AddComponent<ParticleSystem>();
        var main = cityRainPS.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.62f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(26f, 36f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.075f);
        main.startColor = new Color(0.76f, 0.86f, 0.98f, 0.24f);
        main.maxParticles = 760;
        main.playOnAwake = true;

        var em = cityRainPS.emission;
        em.rateOverTime = 720f;

        var shape = cityRainPS.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(30f, 2.0f, 38f);

        var vel = cityRainPS.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-4.6f, -2.4f);
        vel.y = new ParticleSystem.MinMaxCurve(-36f, -28f);
        vel.z = new ParticleSystem.MinMaxCurve(-3.0f, -1.4f);

        var r = cityRainPS.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.046f;
        r.lengthScale = 5.2f;
        r.sharedMaterial = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, Color.white, additive: true);
        r.shadowCastingMode = ShadowCastingMode.Off;

        // Road-surface raindrop splash bursts kicking up mist on the wet asphalt
        var splashGo = new GameObject("City_RainSplashes");
        splashGo.transform.SetParent(lifeRoot.transform, false);
        cityRainSplashPS = splashGo.AddComponent<ParticleSystem>();
        var sm = cityRainSplashPS.main;
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        sm.startColor = new Color(0.78f, 0.86f, 0.96f, 0.20f);
        sm.maxParticles = 240;
        sm.playOnAwake = true;

        var sem = cityRainSplashPS.emission;
        sem.rateOverTime = 260f;

        var ssh = cityRainSplashPS.shape;
        ssh.shapeType = ParticleSystemShapeType.Box;
        ssh.scale = new Vector3(24f, 0.1f, 32f);

        var svel = cityRainSplashPS.velocityOverLifetime;
        svel.enabled = true;
        svel.y = new ParticleSystem.MinMaxCurve(0.9f, 2.0f);

        var sr = cityRainSplashPS.GetComponent<ParticleSystemRenderer>();
        sr.sharedMaterial = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, Color.white, additive: true);
        sr.shadowCastingMode = ShadowCastingMode.Off;

        // Procedural looping heavy-rain soundscape (zero external audio files needed)
        SpawnCityRainAudio();
    }

    void SpawnCityRainAudio()
    {
        var aGo = new GameObject("City_RainAmbienceAudio");
        aGo.transform.SetParent(lifeRoot.transform, false);
        cityRainAudio = aGo.AddComponent<AudioSource>();
        cityRainAudio.spatialBlend = 0f;
        cityRainAudio.loop = true;
        cityRainAudio.volume = 0.36f;
        cityRainAudio.playOnAwake = false;
        cityRainAudio.clip = GenerateProceduralRainClip(4.0f, 44100);
        cityRainAudio.Play();
    }

    static AudioClip GenerateProceduralRainClip(float durationSec, int sampleRate)
    {
        int n = Mathf.RoundToInt(durationSec * sampleRate);
        var raw = new float[n];
        var rng = new System.Random(202612);

        // Voss-style pink/brown noise state for warm steady rainfall sheet + deep storm bed
        float b0 = 0f, b1 = 0f, b2 = 0f, b3 = 0f, rumble = 0f;
        float dropEnv = 0f, dropFreq = 1800f, dropPhase = 0f;

        for (int i = 0; i < n; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Pinkish downpour hiss
            b0 = 0.9970f * b0 + white * 0.029f;
            b1 = 0.9850f * b1 + white * 0.032f;
            b2 = 0.9500f * b2 + white * 0.048f;
            b3 = 0.8500f * b3 + white * 0.070f;
            float rainSheet = (b0 + b1 + b2 + b3 + white * 0.09f) * 0.55f;

            // Deep low-passed distant urban storm wash
            rumble = 0.9965f * rumble + white * 0.018f;

            // Crisp stochastic raindrop patter hits on windshield/roof/asphalt
            if (rng.NextDouble() < 0.0022)
            {
                dropEnv = 0.16f + (float)rng.NextDouble() * 0.22f;
                dropFreq = 950f + (float)rng.NextDouble() * 2600f;
            }
            dropPhase += 2f * Mathf.PI * dropFreq / sampleRate;
            float patter = Mathf.Sin(dropPhase) * dropEnv;
            dropEnv *= 0.988f;

            raw[i] = Mathf.Clamp(rainSheet + rumble * 1.4f + patter, -0.95f, 0.95f);
        }

        // Seamless crossfade over the last 0.25s so the loop never clicks
        int fade = Mathf.Min(n / 8, sampleRate / 4);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = raw[i];
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            data[n - fade + i] = raw[n - fade + i] * (1f - w) + raw[i] * w;
        }

        var clip = AudioClip.Create("PulseCity_RainLoop", n, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Rising urban manhole/grate steam plumes along Pulse City sidewalks (classic gritty midnight street vibe)
    void SpawnUrbanSteamVents()
    {
        var steamRoot = new GameObject("City_SteamVents");
        steamRoot.transform.SetParent(lifeRoot.transform, false);
        var steamMat = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, new Color(0.84f, 0.88f, 0.95f, 0.16f), additive: false);

        int ventCount = 12;
        for (int k = 0; k < ventCount; k++)
        {
            int st = path.Wrap(path.startIndex + k * (path.Count / ventCount) + 5);
            float side = (k % 2 == 0) ? -1f : 1f;
            Vector3 r = path.right[st]; r.y = 0f; r.Normalize();
            float bOff = (side < 0f ? path.barrierLeft[st] : path.barrierRight[st]) + 1.85f;
            Vector3 pos = path.center[st] + r * (side * bOff) + Vector3.up * 0.15f;

            var vGo = new GameObject($"SteamVent_{k}");
            vGo.transform.SetParent(steamRoot.transform, false);
            vGo.transform.position = pos;

            var ps = vGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startColor = new Color(0.86f, 0.90f, 0.96f, 0.18f);
            main.maxParticles = 24;
            main.playOnAwake = true;

            var em = ps.emission;
            em.rateOverTime = 5.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.25f;
            vGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.85f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.88f, 0.92f, 0.98f), 0f), new GradientColorKey(new Color(0.75f, 0.82f, 0.94f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.18f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = steamMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void SpawnFlags()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var poleMat = MakeMat(lit, "FlagPole", new Color(0.22f, 0.24f, 0.28f), 0.7f, 0.6f);
        var flagCols = path.isNightTrack
            ? new[] { new Color(0.14f, 0.90f, 1.0f), new Color(1.0f, 0.18f, 0.62f), new Color(1.0f, 0.76f, 0.16f) }
            : (path.isStuntTrack
                ? new[] { new Color(0.14f, 0.90f, 1.0f), new Color(1.0f, 0.34f, 0.14f), new Color(0.96f, 0.80f, 0.18f) }
                : new[] { new Color(0.88f, 0.12f, 0.12f), new Color(0.96f, 0.96f, 0.95f), new Color(0.14f, 0.42f, 0.88f) });

        var flagMats = new Material[flagCols.Length];
        for (int i = 0; i < flagCols.Length; i++)
            flagMats[i] = MakeMat(lit, $"FlagCloth_{i}", flagCols[i], 0.05f, 0.25f,
                path.isNightTrack ? flagCols[i] * 1.4f : (Color?)null);

        int count = Mathf.Clamp(path.Count / 22, 18, 46);
        for (int k = 0; k < count; k++)
        {
            int st = path.Wrap(path.startIndex + k * (path.Count / count));
            float side = (k % 2 == 0) ? -1f : 1f;
            Vector3 r = path.right[st]; r.y = 0f; r.Normalize();
            float bOff = (side < 0f ? path.barrierLeft[st] : path.barrierRight[st]) + 1.35f;
            Vector3 pos = path.center[st] + r * (side * bOff);

            var flagGo = new GameObject($"FestivalFlag_{k}");
            flagGo.transform.SetParent(lifeRoot.transform, false);
            flagGo.transform.position = pos;
            flagGo.transform.rotation = Quaternion.LookRotation(path.Tangent(st), Vector3.up);

            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(plinth.GetComponent<Collider>());
            plinth.transform.SetParent(flagGo.transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            plinth.transform.localScale = new Vector3(0.36f, 0.16f, 0.36f);
            plinth.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(pole.GetComponent<Collider>());
            pole.transform.SetParent(flagGo.transform, false);
            pole.transform.localPosition = new Vector3(0f, 3.3f, 0f);
            pole.transform.localScale = new Vector3(0.08f, 3.3f, 0.08f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

            var pivot = new GameObject("ClothPivot");
            pivot.transform.SetParent(flagGo.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 5.65f, 0f);

            var mat = flagMats[k % flagMats.Length];
            var clothMain = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(clothMain.GetComponent<Collider>());
            clothMain.transform.SetParent(pivot.transform, false);
            clothMain.transform.localPosition = new Vector3(0f, 0f, 0.72f);
            clothMain.transform.localScale = new Vector3(0.045f, 1.08f, 1.38f);
            clothMain.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var clothTail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(clothTail.GetComponent<Collider>());
            clothTail.transform.SetParent(pivot.transform, false);
            clothTail.transform.localPosition = new Vector3(0f, 0.08f, 1.72f);
            clothTail.transform.localScale = new Vector3(0.04f, 0.76f, 0.72f);
            clothTail.GetComponent<MeshRenderer>().sharedMaterial = mat;

            flags.Add(new FlagProp { cloth = pivot.transform, phase = k * 0.73f });
        }
    }

    void SpawnAerialDrones()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var bodyMat = MakeMat(lit, "DroneBody", new Color(0.12f, 0.14f, 0.18f), 0.6f, 0.6f);
        var glowMat = MakeMat(lit, "DroneGlow", new Color(0.2f, 0.92f, 1.0f), 0f, 0.5f, new Color(0.4f, 2.6f, 3.5f));

        for (int i = 0; i < 3; i++)
        {
            int st = path.Wrap(path.startIndex + i * (path.Count / 3));
            var dGo = new GameObject($"BroadcastDrone_{i}");
            dGo.transform.SetParent(lifeRoot.transform, false);

            var hull = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(hull.GetComponent<Collider>());
            hull.transform.SetParent(dGo.transform, false);
            hull.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hull.transform.localScale = new Vector3(1.1f, 2.4f, 0.9f);
            hull.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(dGo.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            ring.transform.localScale = new Vector3(4.8f, 0.05f, 4.8f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

            var lGo = new GameObject("NavStrobe");
            lGo.transform.SetParent(dGo.transform, false);
            lGo.transform.localPosition = new Vector3(0f, -0.6f, 0f);
            var nl = lGo.AddComponent<Light>();
            nl.type = LightType.Point;
            nl.color = i % 2 == 0 ? new Color(0.2f, 0.9f, 1.0f) : new Color(1.0f, 0.25f, 0.2f);
            nl.intensity = 12f;
            nl.range = 18f;
            nl.shadows = LightShadows.None;

            drones.Add(new DroneProp
            {
                root = dGo.transform,
                navLight = nl,
                baseStation = st,
                orbitRadius = 38f + i * 16f,
                height = 24f + i * 7f,
                speed = 0.28f + i * 0.07f,
                phase = i * 2.1f
            });
        }
    }

    void SpawnFestivalBlimp()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var hullMat = MakeMat(lit, "BlimpHull", new Color(0.14f, 0.16f, 0.22f), 0.35f, 0.72f);
        var finMat = MakeMat(lit, "BlimpFin", new Color(0.88f, 0.14f, 0.14f), 0.25f, 0.65f);
        Color neonCol = path.isNightTrack ? new Color(0.18f, 0.92f, 1.0f) : new Color(0.96f, 0.78f, 0.20f);
        var panelMat = MakeMat(lit, "BlimpLightBand", neonCol, 0f, 0.6f, neonCol * 2.8f);

        Vector3 avg = Vector3.zero;
        for (int i = 0; i < path.Count; i++) avg += path.center[i];
        blimpCenter = avg / Mathf.Max(1, path.Count);

        var go = new GameObject("Pulse_FestivalBlimp");
        go.transform.SetParent(lifeRoot.transform, false);
        blimpRoot = go.transform;

        var hull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(hull.GetComponent<Collider>());
        hull.transform.SetParent(blimpRoot, false);
        hull.transform.localScale = new Vector3(11f, 9.5f, 32f);
        hull.GetComponent<MeshRenderer>().sharedMaterial = hullMat;

        var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(band.GetComponent<Collider>());
        band.transform.SetParent(blimpRoot, false);
        band.transform.localPosition = Vector3.zero;
        band.transform.localScale = new Vector3(11.3f, 2.2f, 16f);
        band.GetComponent<MeshRenderer>().sharedMaterial = panelMat;

        var gondola = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(gondola.GetComponent<Collider>());
        gondola.transform.SetParent(blimpRoot, false);
        gondola.transform.localPosition = new Vector3(0f, -5.4f, 1.5f);
        gondola.transform.localScale = new Vector3(2.8f, 2.0f, 7.5f);
        gondola.GetComponent<MeshRenderer>().sharedMaterial = hullMat;

        var vFin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(vFin.GetComponent<Collider>());
        vFin.transform.SetParent(blimpRoot, false);
        vFin.transform.localPosition = new Vector3(0f, 0f, -13.5f);
        vFin.transform.localScale = new Vector3(0.45f, 10.5f, 6.2f);
        vFin.GetComponent<MeshRenderer>().sharedMaterial = finMat;

        var hFin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(hFin.GetComponent<Collider>());
        hFin.transform.SetParent(blimpRoot, false);
        hFin.transform.localPosition = new Vector3(0f, 0f, -13.5f);
        hFin.transform.localScale = new Vector3(11.5f, 0.45f, 5.8f);
        hFin.GetComponent<MeshRenderer>().sharedMaterial = finMat;
    }

    void SpawnChasingCornerBeacons()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Color onCol = path.isNightTrack ? new Color(1.0f, 0.18f, 0.62f) : new Color(0.18f, 0.90f, 1.0f);
        beaconOnMat = MakeMat(lit, "BeaconOn", onCol, 0f, 0.5f, onCol * 3.2f);
        beaconOffMat = MakeMat(lit, "BeaconOff", new Color(0.10f, 0.12f, 0.16f), 0.3f, 0.4f);

        int seq = 0;
        for (int i = 0; i < path.Count; i += 6)
        {
            float k = path.curvature[i];
            if (Mathf.Abs(k) < 0.006f) continue;
            float side = k > 0f ? -1f : 1f; // outside of the corner
            Vector3 r = path.right[i]; r.y = 0f; r.Normalize();
            float bOff = (side < 0f ? path.barrierLeft[i] : path.barrierRight[i]) + 0.15f;
            Vector3 pos = path.center[i] + r * (side * bOff) + Vector3.up * 1.38f;

            var bGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bGo.GetComponent<Collider>());
            bGo.name = $"CornerBeacon_{seq}";
            bGo.transform.SetParent(lifeRoot.transform, false);
            bGo.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(path.Tangent(i), Vector3.up));
            bGo.transform.localScale = new Vector3(0.14f, 0.36f, 0.95f);
            var mr = bGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = beaconOffMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            beacons.Add(new BeaconProp { renderer = mr, seqIndex = seq++ });
        }
    }

    void SpawnAmbientParticles()
    {
        var go = new GameObject("AmbientAtmospherePS");
        go.transform.SetParent(lifeRoot.transform, false);
        ambientPS = go.AddComponent<ParticleSystem>();
        var main = ambientPS.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.maxParticles = 140;
        main.playOnAwake = true;

        Color pCol = path.isNightTrack
            ? new Color(0.42f, 0.85f, 1.0f, 0.46f)
            : (path.isStuntTrack ? new Color(1.0f, 0.82f, 0.56f, 0.38f) : new Color(1.0f, 0.96f, 0.84f, 0.30f));
        main.startColor = pCol;

        var em = ambientPS.emission;
        em.rateOverTime = path.isNightTrack ? 34f : 26f;

        var shape = ambientPS.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(36f, 12f, 44f);

        var col = ambientPS.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(pCol, 0f), new GradientColorKey(pCol, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(pCol.a, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var mat = PulseVFXShaders.CreateParticleMaterial(PulseVFXShaders.SoftDotTexture, Color.white, additive: path.isNightTrack);
        var r = ambientPS.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    void Update()
    {
        float t = Time.time;

        // 1. Flutter festival flags gently in the breeze
        for (int i = 0; i < flags.Count; i++)
        {
            if (flags[i].cloth == null) continue;
            float wave = Mathf.Sin(t * 4.8f + flags[i].phase) * 18f + Mathf.Sin(t * 9.1f + flags[i].phase * 1.7f) * 6f;
            flags[i].cloth.localRotation = Quaternion.Euler(0f, wave, 0f);
        }

        // 2. Orbit aerial camera drones smoothly above the track
        for (int i = 0; i < drones.Count; i++)
        {
            var d = drones[i];
            if (d.root == null || path == null || path.Count == 0) continue;
            float ang = t * d.speed + d.phase;
            Vector3 anchor = path.center[d.baseStation];
            Vector3 offset = new Vector3(Mathf.Cos(ang) * d.orbitRadius, d.height + Mathf.Sin(ang * 2f) * 2.5f, Mathf.Sin(ang) * d.orbitRadius);
            Vector3 nextPos = anchor + offset;
            Vector3 dir = nextPos - d.root.position;
            d.root.position = nextPos;
            if (dir.sqrMagnitude > 0.0001f)
                d.root.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            if (d.navLight != null)
                d.navLight.intensity = (Mathf.Sin(t * 7f + d.phase) > 0.35f) ? 16f : 1.5f;
        }

        // 2b. Slow-cruising Pulse Festival Blimp high above the circuit
        if (blimpRoot != null)
        {
            float bAng = t * 0.055f;
            float rx = 135f, rz = 110f;
            Vector3 bPos = blimpCenter + new Vector3(Mathf.Cos(bAng) * rx, 68f + Mathf.Sin(t * 0.35f) * 2.5f, Mathf.Sin(bAng) * rz);
            Vector3 bNext = blimpCenter + new Vector3(Mathf.Cos(bAng + 0.02f) * rx, 68f + Mathf.Sin((t + 0.36f) * 0.35f) * 2.5f, Mathf.Sin(bAng + 0.02f) * rz);
            blimpRoot.position = bPos;
            blimpRoot.rotation = Quaternion.LookRotation((bNext - bPos).normalized, Vector3.up);
        }

        // 3. Chase corner beacons sequentially (creates an alive motorsport light wave!)
        int activeStep = Mathf.FloorToInt(t * 7.5f) % 4;
        for (int i = 0; i < beacons.Count; i++)
        {
            if (beacons[i].renderer == null) continue;
            bool lit = (beacons[i].seqIndex % 4) == activeStep;
            beacons[i].renderer.sharedMaterial = lit ? beaconOnMat : beaconOffMat;
        }

        // 4. Keep ambient particles centered ahead of the player car
        if (ambientPS != null && car != null)
            ambientPS.transform.position = car.transform.position + car.transform.forward * 18f + Vector3.up * 4.5f;

        // 5. Lively Pulse City streetlamp pool rig, rooftop searchlights & cruising distant traffic
        if (dynamicStreetLights.Count > 0 || searchlights.Count > 0 || distantTraffic.Count > 0)
            UpdateCityNightlife(t);

        // 5b. Pulse Ridge soaring coastal seagulls & sunlit sailboats
        for (int i = 0; i < coastalBirds.Count; i++)
        {
            var b = coastalBirds[i];
            if (b.root == null) continue;
            float ang = t * b.speed + b.phase;
            Vector3 next = b.center + new Vector3(Mathf.Cos(ang) * b.radius, b.height + Mathf.Sin(ang * 2f) * 2.2f, Mathf.Sin(ang) * b.radius);
            Vector3 dir = next - b.root.position;
            b.root.position = next;
            if (dir.sqrMagnitude > 0.0001f) b.root.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float flap = Mathf.Sin(t * 7.5f + b.phase) * 28f;
            if (b.wingL != null) b.wingL.localRotation = Quaternion.Euler(0f, 0f, -flap);
            if (b.wingR != null) b.wingR.localRotation = Quaternion.Euler(0f, 0f,  flap);
        }
        for (int i = 0; i < coastalBoats.Count; i++)
        {
            var bt = coastalBoats[i];
            if (bt.root == null) continue;
            float ang = t * bt.speed + bt.phase;
            Vector3 pos = bt.center + new Vector3(Mathf.Cos(ang) * bt.radius, Mathf.Sin(t * 1.1f + bt.phase) * 0.25f, Mathf.Sin(ang) * bt.radius);
            Vector3 nxt = bt.center + new Vector3(Mathf.Cos(ang + 0.02f) * bt.radius, pos.y, Mathf.Sin(ang + 0.02f) * bt.radius);
            bt.root.position = pos;
            bt.root.rotation = Quaternion.LookRotation((nxt - pos).normalized, Vector3.up);
        }

        // 6. World Tour live biome sector atmosphere crossfade!
        if (path != null && path.isWorldTour && car != null && !car.overrideInputs && !car.attractMode)
            UpdateWorldTourBiome(Time.deltaTime);
    }

    void UpdateWorldTourBiome(float dt)
    {
        int st = path.Closest(car.transform.position);
        float frac = path.Wrap(st - path.startIndex) / (float)path.Count;
        int sector = frac < 0.33f ? 0 : (frac < 0.67f ? 1 : 2);

        if (sector != lastWorldSector)
        {
            bool announce = lastWorldSector != -1;
            lastWorldSector = sector;
            if (announce && hud != null)
            {
                if (sector == 0) hud.ShowActionToast("SECTOR 1  •  GRAND PRIX CIRCUIT", new Color(0.95f, 0.20f, 0.16f, 1f));
                else if (sector == 1) hud.ShowActionToast("SECTOR 2  •  PULSE RIDGE CLIFFS", new Color(1.0f, 0.62f, 0.16f, 1f));
                else hud.ShowActionToast("SECTOR 3  •  PULSE CITY NEON", new Color(0.18f, 0.92f, 1.0f, 1f));
            }
        }

        // Smoothly morph fog & sun color per biome (Daylight GP -> Golden Sunset Cliffs -> Midnight Neon City)
        Color targetFog = sector == 0 ? new Color(0.74f, 0.81f, 0.89f)
                        : (sector == 1 ? new Color(0.78f, 0.66f, 0.60f) : new Color(0.055f, 0.048f, 0.125f));
        Color targetSun = sector == 0 ? new Color(1.0f, 0.96f, 0.89f)
                        : (sector == 1 ? new Color(1.0f, 0.80f, 0.56f) : new Color(0.48f, 0.68f, 1.00f));
        float targetSunInt = sector == 0 ? 2.15f : (sector == 1 ? 2.30f : 0.86f);

        float blend = 1f - Mathf.Exp(-1.6f * dt);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFog, blend);
        if (sunLight != null)
        {
            sunLight.color = Color.Lerp(sunLight.color, targetSun, blend);
            sunLight.intensity = Mathf.Lerp(sunLight.intensity, targetSunInt, blend);
        }
    }

    static Material MakeMat(Shader shader, string name, Color col, float metallic, float smoothness, Color? emission = null)
    {
        var m = new Material(shader) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue && m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", emission.Value);
            m.EnableKeyword("_EMISSION");
        }
        return m;
    }
}
