using System.Collections.Generic;
using UnityEngine;

// Runtime Track Life & Dynamic Atmosphere Director (runs on EVERY track!):
//  - Spawns animated fluttering trackside festival flags & pennants along straights/corners
//  - Flies 3 illuminated aerial camera drones / festival helicopters with blinking nav beacons
//  - Pulses sequential chasing LED corner chevrons so every bend pops visually
//  - Emits biome-tailored ambient floating particles (sunlit dust/leaves, sunset sea-spray, neon night mist)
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

    private readonly List<FlagProp> flags = new List<FlagProp>();
    private readonly List<DroneProp> drones = new List<DroneProp>();
    private readonly List<BeaconProp> beacons = new List<BeaconProp>();

    private GameObject lifeRoot;
    private Transform blimpRoot;
    private Vector3 blimpCenter;
    private ParticleSystem ambientPS;
    private Material beaconOnMat;
    private Material beaconOffMat;
    private int lastWorldSector = -1;
    private Light sunLight;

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
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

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
            ? new Color(0.42f, 0.85f, 1.0f, 0.42f)
            : (path.isStuntTrack ? new Color(1.0f, 0.82f, 0.56f, 0.38f) : new Color(1.0f, 0.96f, 0.84f, 0.30f));
        main.startColor = pCol;

        var em = ambientPS.emission;
        em.rateOverTime = 26f;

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

        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(shader);
        var r = ambientPS.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

        // 5. World Tour live biome sector atmosphere crossfade!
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
                        : (sector == 1 ? new Color(0.78f, 0.66f, 0.60f) : new Color(0.06f, 0.05f, 0.14f));
        Color targetSun = sector == 0 ? new Color(1.0f, 0.96f, 0.89f)
                        : (sector == 1 ? new Color(1.0f, 0.80f, 0.56f) : new Color(0.48f, 0.60f, 0.95f));
        float targetSunInt = sector == 0 ? 1.45f : (sector == 1 ? 1.60f : 0.72f);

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
