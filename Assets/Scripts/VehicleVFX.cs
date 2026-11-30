using System.Collections.Generic;
using UnityEngine;

// Pulse vehicle visual effects for the Torche Torso:
//  - Dynamic HDR rear taillight bar & brake-light flare + rear brake light glow
//  - Twin center-exit titanium exhaust backfire flames & continuous electric-cyan Nitrous jet flames
//  - True world-space persistent Skidmark Mesh ring buffer (2,048 quads, zero stretching, per-wheel slip intensity & tread texture)
//  - Per-wheel contact-patch tyre smoke on slides/lockups + tan gravel dust spray in gravel traps
public class VehicleVFX : MonoBehaviour
{
    public CarController car;
    public bool enableParticles = true;

    private readonly List<Material> rearLightMats = new List<Material>();
    private Light brakeGlowLight;
    private Light headlightL, headlightR;

    // Exhaust flames
    private Transform flameL, flameR;
    private Material flameMat;
    private Light exhaustFlashLight;
    private float flameTimer = 0f;
    private float flameStrength = 0f;
    private int lastGear = 1;
    private float prevThrottle = 0f;
    private float overrunTimer = 0f;
    private float popCooldown = 0f;

    // World-space persistent Skidmark Ring Buffer (zero stretching between corners!)
    const int MaxSkidQuads = 2048;
    private GameObject skidMeshObj;
    private Mesh skidMesh;
    private Vector3[] skidVerts;
    private Vector3[] skidNormals;
    private Vector2[] skidUvs;
    private Color32[] skidColors;
    private int[] skidTris;
    private int skidHead = 0;
    private bool skidDirty = false;

    private readonly WheelCollider[] wheels = new WheelCollider[4];
    private readonly bool[] wheelWasSkidding = new bool[4];
    private readonly Vector3[] wheelLastL = new Vector3[4];
    private readonly Vector3[] wheelLastR = new Vector3[4];
    private readonly Vector3[] wheelLastPos = new Vector3[4];
    private readonly Vector3[] wheelLastNorm = new Vector3[4];
    private readonly byte[] wheelLastAlpha = new byte[4];
    private readonly float[] wheelUvDist = new float[4];

    private ParticleSystem smokePS;
    private ParticleSystem gravelPS;
    private Material skidMat;
    private Material particleMat;
    private float smoothBrake = 0f;

    void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (car == null) return;

        lastGear = car.CurrentGear;
        wheels[0] = car.frontLeft;
        wheels[1] = car.frontRight;
        wheels[2] = car.rearLeft;
        wheels[3] = car.rearRight;

        SetupBrakeLights();
        SetupNightHeadlights();
        SetupExhaustFlames();
        if (enableParticles)
        {
            SetupSkidmarkMesh();
            SetupParticles();
        }
    }

    void OnDestroy()
    {
        if (skidMeshObj != null) Destroy(skidMeshObj);
    }

    void SetupBrakeLights()
    {
        var cloneMap = new Dictionary<Material, Material>();
        foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                string n = m.name.ToLowerInvariant();
                if (!n.Contains("emissive_light_rear") && !n.Contains("glass_emissive_rear")) continue;

                if (!cloneMap.TryGetValue(m, out var inst))
                {
                    inst = new Material(m) { name = m.name + "_VFX" };
                    inst.EnableKeyword("_EMISSION");
                    cloneMap[m] = inst;
                    rearLightMats.Add(inst);
                }
                mats[i] = inst;
                changed = true;
            }
            if (changed) mr.sharedMaterials = mats;
        }

        var lGo = new GameObject("BrakeGlowLight");
        lGo.transform.SetParent(transform, false);
        lGo.transform.localPosition = new Vector3(0f, 0.72f, -2.35f);
        brakeGlowLight = lGo.AddComponent<Light>();
        brakeGlowLight.type = LightType.Point;
        brakeGlowLight.color = new Color(1f, 0.08f, 0.05f);
        brakeGlowLight.range = 4.2f;
        brakeGlowLight.intensity = 0f;
        brakeGlowLight.shadows = LightShadows.None;
    }

    void SetupNightHeadlights()
    {
        var path = Object.FindAnyObjectByType<TrackPath>();
        if (path == null || !path.isNightTrack) return;

        headlightL = CreateHeadlight("HeadlightL", new Vector3(-0.68f, 0.62f, 2.05f));
        headlightR = CreateHeadlight("HeadlightR", new Vector3( 0.68f, 0.62f, 2.05f));
    }

    Light CreateHeadlight(string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(5.5f, 0f, 0f);
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = new Color(0.86f, 0.94f, 1.0f);
        l.intensity = 38f;
        l.range = 92f;
        l.spotAngle = 58f;
        l.innerSpotAngle = 24f;
        l.shadows = LightShadows.None;
        return l;
    }

    void SetupExhaustFlames()
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        flameMat = new Material(shader);
        flameMat.SetColor("_BaseColor", new Color(1.0f, 0.55f, 0.15f, 1f));
        if (flameMat.HasProperty("_Color")) flameMat.color = new Color(1.0f, 0.55f, 0.15f, 1f);

        flameL = CreateFlameCone("ExhaustFlameL", new Vector3(-0.11f, 0.34f, -2.26f));
        flameR = CreateFlameCone("ExhaustFlameR", new Vector3( 0.11f, 0.34f, -2.26f));

        var flashGo = new GameObject("ExhaustFlashLight");
        flashGo.transform.SetParent(transform, false);
        flashGo.transform.localPosition = new Vector3(0f, 0.38f, -2.45f);
        exhaustFlashLight = flashGo.AddComponent<Light>();
        exhaustFlashLight.type = LightType.Point;
        exhaustFlashLight.color = new Color(1f, 0.52f, 0.16f);
        exhaustFlashLight.range = 4.5f;
        exhaustFlashLight.intensity = 0f;
        exhaustFlashLight.shadows = LightShadows.None;
    }

    Transform CreateFlameCone(string name, Vector3 localPos)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.zero;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = flameMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    void SetupSkidmarkMesh()
    {
        // Sprites/Default natively blends vertex color alpha + tread texture cleanly in URP
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        skidMat = new Material(shader);
        var treadTex = CreateSkidTreadTexture();
        skidMat.mainTexture = treadTex;
        if (skidMat.HasProperty("_BaseMap")) skidMat.SetTexture("_BaseMap", treadTex);

        skidMeshObj = new GameObject("Pulse_WorldSkidmarks");
        skidMeshObj.transform.position = Vector3.zero;
        skidMeshObj.transform.rotation = Quaternion.identity;

        var mf = skidMeshObj.AddComponent<MeshFilter>();
        var mr = skidMeshObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = skidMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        int vCount = MaxSkidQuads * 4;
        skidVerts = new Vector3[vCount];
        skidNormals = new Vector3[vCount];
        skidUvs = new Vector2[vCount];
        skidColors = new Color32[vCount];
        skidTris = new int[MaxSkidQuads * 6];

        for (int i = 0; i < MaxSkidQuads; i++)
        {
            int v = i * 4;
            int t = i * 6;
            skidTris[t]     = v;
            skidTris[t + 1] = v + 2;
            skidTris[t + 2] = v + 1;
            skidTris[t + 3] = v + 1;
            skidTris[t + 4] = v + 2;
            skidTris[t + 5] = v + 3;
            skidNormals[v] = skidNormals[v + 1] = skidNormals[v + 2] = skidNormals[v + 3] = Vector3.up;
        }

        skidMesh = new Mesh { name = "SkidmarksMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        skidMesh.MarkDynamic();
        skidMesh.vertices = skidVerts;
        skidMesh.normals = skidNormals;
        skidMesh.uv = skidUvs;
        skidMesh.colors32 = skidColors;
        skidMesh.triangles = skidTris;
        skidMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
        mf.sharedMesh = skidMesh;
    }

    void SetupParticles()
    {
        // Sprites/Default guarantees clean SrcAlpha OneMinusSrcAlpha transparency + ParticleSystem vertex color alpha in URP (never renders opaque squares!)
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        particleMat = new Material(shader);
        var cloudTex = CreateCloudSmokeTex();
        particleMat.mainTexture = cloudTex;
        if (particleMat.HasProperty("_BaseMap")) particleMat.SetTexture("_BaseMap", cloudTex);
        if (particleMat.HasProperty("_Surface")) particleMat.SetFloat("_Surface", 1f);
        if (particleMat.HasProperty("_SrcBlend")) particleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (particleMat.HasProperty("_DstBlend")) particleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (particleMat.HasProperty("_ZWrite")) particleMat.SetFloat("_ZWrite", 0f);
        particleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        particleMat.SetOverrideTag("RenderType", "Transparent");
        particleMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        // Thick, billowing, turbulent hot-rubber tyre smoke + heavy kicking gravel dust
        smokePS = CreateParticleSystem("TyreSmoke", new Color(0.92f, 0.93f, 0.95f, 0.42f), 0.55f, 3.40f, 2.25f, 2.4f, buoyancy: -0.06f, dragLimit: 2.6f, maxCount: 600);
        gravelPS = CreateParticleSystem("GravelDust", new Color(0.68f, 0.60f, 0.46f, 0.50f), 0.48f, 2.40f, 1.35f, 4.2f, buoyancy: 0.22f, dragLimit: 3.4f, maxCount: 300);
    }

    ParticleSystem CreateParticleSystem(string name, Color color, float startSize, float endSize, float lifetime, float speed, float buoyancy, float dragLimit, int maxCount)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.22f, -1.35f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.78f, lifetime * 1.18f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.65f, speed * 1.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.8f, startSize * 1.25f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = color;
        main.gravityModifier = buoyancy;
        main.maxParticles = maxCount;
        main.playOnAwake = true;

        var em = ps.emission;
        em.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.22f;

        // Organic billowing expansion curve (fast initial puff, then slow lingering expansion)
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        var expand = new AnimationCurve(
            new Keyframe(0.0f, 0.50f),
            new Keyframe(0.25f, 1.45f),
            new Keyframe(0.65f, 2.65f),
            new Keyframe(1.0f, endSize / startSize));
        sol.size = new ParticleSystem.MinMaxCurve(1f, expand);

        // Smooth soft fade-in (no popping!) -> dense mid-cloud -> wispy dissipation
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color * 0.96f, 0.5f), new GradientColorKey(color * 0.88f, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.12f), new GradientAlphaKey(color.a * 0.65f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        // Slow turbulent angular swirl
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.85f, 0.85f);

        // Aerodynamic drag so smoke bursts out behind tyres then hangs & curls in the wake
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.limit = dragLimit;
        lim.dampen = 0.10f;

        // 3D curl-noise wake turbulence
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.90f;
        noise.frequency = 0.60f;
        noise.scrollSpeed = 0.45f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = particleMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    void Update()
    {
        if (car == null) return;
        float dt = Time.deltaTime;

        UpdateBrakeLights(dt);
        UpdateExhaustFlames(dt);
        if (enableParticles) UpdateSkidsAndParticles(dt);
    }

    void UpdateBrakeLights(float dt)
    {
        float target = (car.BrakeInput > 0.05f && !car.IsReversing) ? 1f : 0f;
        smoothBrake = Mathf.Lerp(smoothBrake, target, 1f - Mathf.Exp(-24f * dt));

        float emissiveMult = Mathf.Lerp(0.75f, 5.8f, smoothBrake);
        Color em = new Color(1.0f * emissiveMult, 0.04f * emissiveMult, 0.02f * emissiveMult, 1f);
        for (int i = 0; i < rearLightMats.Count; i++)
        {
            var m = rearLightMats[i];
            if (m != null && m.HasProperty("_EmissionColor"))
                m.SetColor("_EmissionColor", em);
        }
        if (brakeGlowLight != null)
            brakeGlowLight.intensity = smoothBrake * 2.4f;
    }

    void UpdateExhaustFlames(float dt)
    {
        int gear = car.CurrentGear;
        if (gear > lastGear && !car.IsReversing && car.Rpm > 4800f)
            TriggerFlame(0.11f, Mathf.Clamp01((car.Rpm - 4200f) / 4500f));
        else if (gear < lastGear && !car.IsReversing && car.Rpm > 4400f)
            TriggerFlame(0.085f, 0.75f);
        lastGear = gear;

        if (prevThrottle > 0.30f && car.ThrottleInput < 0.08f && car.Rpm > 4200f)
            overrunTimer = 1.6f;
        else if (car.ThrottleInput > 0.15f)
            overrunTimer = 0f;
        prevThrottle = car.ThrottleInput;

        if (overrunTimer > 0f && car.Rpm > 3600f)
        {
            overrunTimer -= dt;
            popCooldown -= dt;
            if (popCooldown <= 0f)
            {
                if (Random.value < 0.45f) TriggerFlame(0.065f, Random.Range(0.45f, 0.9f));
                popCooldown = Random.Range(0.09f, 0.24f);
            }
        }

        if (car.IsNitroActive)
        {
            float flicker = 0.85f + Random.value * 0.35f;
            Vector3 sc = new Vector3(0.095f, 0.72f * flicker, 0.095f);
            if (flameL != null) flameL.localScale = sc;
            if (flameR != null) flameR.localScale = sc * (0.92f + Random.value * 0.16f);
            if (flameMat != null)
            {
                Color c = new Color(0.55f, 2.8f, 6.2f);
                if (flameMat.HasProperty("_BaseColor")) flameMat.SetColor("_BaseColor", c);
            }
            if (exhaustFlashLight != null)
            {
                exhaustFlashLight.color = new Color(0.20f, 0.75f, 1.0f);
                exhaustFlashLight.intensity = 4.6f * flicker;
            }
        }
        else if (flameTimer > 0f)
        {
            flameTimer = Mathf.Max(0f, flameTimer - dt);
            float f = Mathf.Clamp01(flameTimer / 0.08f) * flameStrength;
            float flicker = 0.78f + Random.value * 0.44f;
            float len = 0.18f + f * 0.42f * flicker;
            float rad = 0.055f + f * 0.045f;
            Vector3 sc = new Vector3(rad, len, rad);
            if (flameL != null) flameL.localScale = sc;
            if (flameR != null) flameR.localScale = sc * (0.9f + Random.value * 0.2f);
            if (flameMat != null)
            {
                Color c = Color.Lerp(new Color(4.5f, 1.4f, 0.25f), new Color(1.6f, 2.8f, 5.5f), f * 0.75f);
                if (flameMat.HasProperty("_BaseColor")) flameMat.SetColor("_BaseColor", c);
            }
            if (exhaustFlashLight != null)
            {
                exhaustFlashLight.color = new Color(1f, 0.52f, 0.16f);
                exhaustFlashLight.intensity = f * 3.8f * flicker;
            }
        }
        else
        {
            if (flameL != null) flameL.localScale = Vector3.zero;
            if (flameR != null) flameR.localScale = Vector3.zero;
            if (exhaustFlashLight != null) exhaustFlashLight.intensity = 0f;
        }
    }

    void TriggerFlame(float duration, float strength)
    {
        flameTimer = Mathf.Max(flameTimer, duration);
        flameStrength = Mathf.Max(flameStrength, strength);
    }

    void UpdateSkidsAndParticles(float dt)
    {
        float kmh = car.SpeedKmh;
        var rb = car.GetComponent<Rigidbody>();
        Vector3 carVel = rb != null ? rb.linearVelocity : transform.forward * (kmh / 3.6f);

        for (int i = 0; i < 4; i++)
        {
            var wc = wheels[i];
            if (wc == null || !wc.GetGroundHit(out WheelHit hit))
            {
                wheelWasSkidding[i] = false;
                continue;
            }

            var surf = car.SurfaceUnder(i);
            bool isAsphalt = surf == null || surf.surfaceName == "Asphalt" || surf.surfaceName == "Curb";

            // Per-wheel combined longitudinal + lateral slip intensity
            float fwd = Mathf.Abs(hit.forwardSlip) / Mathf.Max(0.05f, car.tireForward.extremumSlip);
            float side = Mathf.Abs(hit.sidewaysSlip) / Mathf.Max(0.05f, car.tireSideways.extremumSlip);
            float slip = Mathf.Sqrt(fwd * fwd + side * side) * 0.36f;

            // Thick billowing volumetric-style tyre smoke directly off slipping/spinning contact patches
            float wheelSpinSpeed = Mathf.Abs(wc.rpm) * (2f * Mathf.PI / 60f) * wc.radius;
            bool wheelSmoking = isAsphalt && slip > 0.22f && (kmh > 6f || wheelSpinSpeed > 5f);
            if (wheelSmoking && smokePS != null)
            {
                float intensity = Mathf.Clamp01((slip - 0.22f) / 0.55f);
                int burstCount = intensity > 0.55f ? 3 : (Random.value < (0.45f + intensity) ? 2 : 1);
                Vector3 ejectDir = (-transform.forward * 2.4f + hit.normal * 0.85f + transform.right * ((i & 1) == 0 ? -0.65f : 0.65f));
                for (int b = 0; b < burstCount; b++)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = hit.point + hit.normal * Random.Range(0.06f, 0.18f) + Random.insideUnitSphere * 0.16f,
                        velocity = carVel * 0.28f + ejectDir * Random.Range(0.6f, 1.35f) + Random.insideUnitSphere * 0.75f,
                        startSize = Random.Range(0.45f, 0.82f) * (0.75f + 0.55f * intensity),
                        startColor = new Color(0.92f, 0.93f, 0.95f, Mathf.Lerp(0.24f, 0.52f, intensity))
                    };
                    smokePS.Emit(ep, 1);
                }
            }

            if (!isAsphalt || slip < 0.20f || kmh < 8f)
            {
                wheelWasSkidding[i] = false;
                continue;
            }

            // World-space persistent treaded skid quad (front 255mm, rear 315mm track tyres)
            float halfW = i < 2 ? 0.135f : 0.168f;
            Vector3 pos = hit.point + hit.normal * 0.018f;
            Vector3 moveDir = wheelWasSkidding[i] ? (pos - wheelLastPos[i]) : carVel;
            float segLen = moveDir.magnitude;

            if (wheelWasSkidding[i] && segLen < 0.24f) continue;
            if (wheelWasSkidding[i] && segLen > 4.5f) { wheelWasSkidding[i] = false; continue; }

            Vector3 dirNorm = segLen > 0.01f ? moveDir.normalized : transform.forward;
            Vector3 sideVec = Vector3.Cross(hit.normal, dirNorm).normalized;
            if (sideVec.sqrMagnitude < 0.01f) sideVec = transform.right;

            Vector3 curL = pos - sideVec * halfW;
            Vector3 curR = pos + sideVec * halfW;
            byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01((slip - 0.20f) / 0.58f) * 205f), 22, 205);

            if (wheelWasSkidding[i])
            {
                float v0 = wheelUvDist[i];
                float v1 = v0 + segLen * 1.2f;
                AddSkidQuad(wheelLastL[i], wheelLastR[i], curL, curR, wheelLastNorm[i], hit.normal, wheelLastAlpha[i], alpha, v0, v1);
                wheelUvDist[i] = v1;
            }
            else
            {
                wheelUvDist[i] = 0f;
            }

            wheelLastL[i] = curL;
            wheelLastR[i] = curR;
            wheelLastPos[i] = pos;
            wheelLastNorm[i] = hit.normal;
            wheelLastAlpha[i] = alpha;
            wheelWasSkidding[i] = true;
        }

        if (skidDirty && skidMesh != null)
        {
            skidDirty = false;
            skidMesh.vertices = skidVerts;
            skidMesh.normals = skidNormals;
            skidMesh.uv = skidUvs;
            skidMesh.colors32 = skidColors;
        }

        if (gravelPS != null)
        {
            var em = gravelPS.emission;
            float gravelRate = (car.GravelContact > 0.05f && kmh > 10f)
                ? Mathf.Clamp01(kmh / 70f) * car.GravelContact * 70f : 0f;
            em.rateOverTime = gravelRate;
        }
    }

    void AddSkidQuad(Vector3 p0L, Vector3 p0R, Vector3 p1L, Vector3 p1R, Vector3 n0, Vector3 n1, byte a0, byte a1, float v0, float v1)
    {
        int v = skidHead * 4;
        skidVerts[v]     = p0L;
        skidVerts[v + 1] = p0R;
        skidVerts[v + 2] = p1L;
        skidVerts[v + 3] = p1R;

        skidNormals[v] = skidNormals[v + 1] = n0;
        skidNormals[v + 2] = skidNormals[v + 3] = n1;

        skidUvs[v]     = new Vector2(0f, v0);
        skidUvs[v + 1] = new Vector2(1f, v0);
        skidUvs[v + 2] = new Vector2(0f, v1);
        skidUvs[v + 3] = new Vector2(1f, v1);

        var c0 = new Color32(14, 14, 16, a0);
        var c1 = new Color32(14, 14, 16, a1);
        skidColors[v] = skidColors[v + 1] = c0;
        skidColors[v + 2] = skidColors[v + 3] = c1;

        skidHead = (skidHead + 1) % MaxSkidQuads;
        skidDirty = true;
    }

    // Procedural semi-slick tyre-tread rubber streak texture (feathered edges + 3 longitudinal grooves)
    static Texture2D CreateSkidTreadTexture()
    {
        const int sz = 64;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)(sz - 1);
            float v = y / (float)(sz - 1);
            // Soft feathered outer shoulder
            float edge = Mathf.SmoothStep(0f, 0.16f, u) * Mathf.SmoothStep(0f, 0.16f, 1f - u);
            // 3 subtle semi-slick longitudinal drainage grooves
            float g1 = 1f - 0.55f * Mathf.Exp(-Mathf.Pow((u - 0.28f) / 0.032f, 2f));
            float g2 = 1f - 0.55f * Mathf.Exp(-Mathf.Pow((u - 0.50f) / 0.032f, 2f));
            float g3 = 1f - 0.55f * Mathf.Exp(-Mathf.Pow((u - 0.72f) / 0.032f, 2f));
            float grain = 0.82f + 0.18f * Mathf.PerlinNoise(u * 14f, v * 10f);
            float a = Mathf.Clamp01(edge * g1 * g2 * g3 * grain);
            px[y * sz + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // Procedural 128x128 multi-octave FBM billowing cloud puff sprite with subtle top-sunlit / cool-underside 3D shading
    static Texture2D CreateCloudSmokeTex()
    {
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        float c = (sz - 1) * 0.5f;
        var px = new Color[sz * sz];

        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float nx = (x - c) / c;
            float ny = (y - c) / c;
            float r = Mathf.Sqrt(dx2(nx) + dx2(ny));

            float u = x / (float)sz;
            float v = y / (float)sz;
            float fbm = Mathf.PerlinNoise(u * 4.2f + 1.3f, v * 4.2f + 2.7f) * 0.55f
                      + Mathf.PerlinNoise(u * 8.6f + 7.1f, v * 8.6f + 4.9f) * 0.30f
                      + Mathf.PerlinNoise(u * 17.5f + 13.2f, v * 17.5f + 9.4f) * 0.15f;

            // Strictly zero alpha near quad border (r >= 0.88) so quad edges can never show!
            float hardBorderFade = 1f - Mathf.SmoothStep(0.62f, 0.88f, r);
            float warpedR = r + (fbm - 0.5f) * 0.36f;
            float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.14f, 0.86f, warpedR));
            alpha = Mathf.Pow(alpha, 1.45f) * (0.65f + 0.35f * fbm) * hardBorderFade;

            float shade = Mathf.Clamp01(0.78f + ny * 0.16f + (fbm - 0.5f) * 0.16f);
            px[y * sz + x] = new Color(shade, shade * 1.005f, shade * 1.02f, alpha);
        }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    static float dx2(float v) => v * v;
}
