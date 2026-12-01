using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Arcade-Sim Nitrous System, Trackside Nitrous Pick-Ups, Speed Boost Pads & Skill Refills:
//  - Hold [Left Shift] / [N] (or Gamepad West/East) to fire Nitrous Boost
//  - Collect floating glowing cyan Nitrous Pick-Ups around the circuit (+35% N2O, respawns in 12s)
//  - Hit glowing chevron Speed Boost Pads on key straights for an instant 1.2s speed surge
//  - Earn bonus Nitro from drifting & high-speed near-misses past AI rivals
public class NitroSystem : MonoBehaviour
{
    public CarController car;
    public TrackPath path;
    public HUD hud;

    [Header("Nitrous Tuning")]
    public float drainPerSecond = 0.28f;      // ~3.5s full burn
    public float boostForceNewtons = 9200f;   // visceral forward thrust
    public float boostMaxSpeedKmh = 355f;
    public float passiveTrickle = 0.015f;     // gentle trickle when driving fast

    private float nitro = 0.50f;              // start race with 50% N2O ready!
    private float padBoostTimer = 0f;
    private float nearMissCooldown = 0f;
    private float driftToastAccum = 0f;

    private Rigidbody carRb;
    private AudioSource sfxSource;
    private AudioClip pickupClip;
    private AudioClip padClip;
    private AudioClip nitroStartClip;
    private bool wasBoosting = false;

    private class PickupItem
    {
        public Transform root;
        public Transform visual;
        public Vector3 basePos;
        public float respawnTimer;
        public float phase;
    }

    private class BoostPadItem
    {
        public Vector3 pos;
        public Vector3 forward;
        public float cooldown;
    }

    private readonly List<PickupItem> pickups = new List<PickupItem>();
    private readonly List<BoostPadItem> boostPads = new List<BoostPadItem>();
    private GameObject propsRoot;

    void Awake()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.spatialBlend = 0f;
        sfxSource.playOnAwake = false;
        pickupClip = MakeSweepClip("NitroPickup", 520f, 1180f, 0.22f, 0.36f);
        padClip = MakeSweepClip("BoostPad", 300f, 920f, 0.32f, 0.40f);
        nitroStartClip = MakeWhooshClip("NitroWhoosh", 0.38f, 0.34f);
    }

    void Start()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        if (path == null) path = Object.FindAnyObjectByType<TrackPath>();
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();
        if (car != null) carRb = car.GetComponent<Rigidbody>();

        if (path != null && path.Count > 40)
            SpawnTrackProps();
    }

    public void ResetForRace()
    {
        nitro = 0.50f;
        padBoostTimer = 0f;
        nearMissCooldown = 0f;
        driftToastAccum = 0f;
        wasBoosting = false;
        for (int i = 0; i < pickups.Count; i++)
        {
            pickups[i].respawnTimer = 0f;
            if (pickups[i].visual != null) pickups[i].visual.gameObject.SetActive(true);
        }
        if (car != null)
        {
            car.NitroCharge = nitro;
            car.IsNitroActive = false;
        }
    }

    public void RefillFull()
    {
        nitro = 1f;
        if (car != null) car.NitroCharge = 1f;
    }

    public void AddCharge(float amount)
    {
        nitro = Mathf.Clamp01(nitro + amount);
        if (car != null) car.NitroCharge = nitro;
    }

    public void TriggerPulseSurge(float duration = 1.15f)
    {
        padBoostTimer = Mathf.Max(padBoostTimer, duration);
    }

    void SpawnTrackProps()
    {
        propsRoot = new GameObject("Pulse_NitroProps");
        propsRoot.transform.SetParent(transform, false);

        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var cyanCoreMat = MakeEmissiveMat(litShader, "NitroCore", new Color(0.10f, 0.85f, 1.0f), new Color(0.20f, 2.6f, 3.6f));
        var cyanRingMat = MakeEmissiveMat(litShader, "NitroRing", new Color(0.05f, 0.55f, 1.0f), new Color(0.15f, 1.4f, 2.8f));
        var padMat = MakeEmissiveMat(litShader, "BoostPadMat", new Color(1.0f, 0.68f, 0.10f), new Color(2.6f, 1.5f, 0.15f));
        var padFrameMat = MakeEmissiveMat(litShader, "BoostPadFrame", new Color(0.08f, 0.10f, 0.14f), Color.black);

        // 1. Place 14 floating glowing Nitrous Pick-Ups evenly around the circuit
        int count = 14;
        for (int k = 0; k < count; k++)
        {
            int st = path.Wrap(path.startIndex + Mathf.RoundToInt((k + 0.5f) * path.Count / (float)count));
            // Offset slightly toward interesting racing/risk lines
            float lat = ((k % 3) - 1) * 3.2f;
            Vector3 basePos = path.center[st] + path.right[st] * lat + path.Up(st) * 1.05f;

            var itemRoot = new GameObject($"NitroPickup_{k}");
            itemRoot.transform.SetParent(propsRoot.transform, false);
            itemRoot.transform.position = basePos;

            var vis = new GameObject("Visual");
            vis.transform.SetParent(itemRoot.transform, false);

            // Detailed N2O canister: glowing cyan bottle + metallic collar + dual angled neon rings
            var canister = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(canister.GetComponent<Collider>());
            canister.transform.SetParent(vis.transform, false);
            canister.transform.localScale = new Vector3(0.44f, 0.68f, 0.44f);
            canister.transform.localRotation = Quaternion.Euler(22f, 0f, 18f);
            canister.GetComponent<MeshRenderer>().sharedMaterial = cyanCoreMat;

            var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(collar.GetComponent<Collider>());
            collar.transform.SetParent(canister.transform, false);
            collar.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            collar.transform.localScale = new Vector3(0.75f, 0.24f, 0.75f);
            collar.GetComponent<MeshRenderer>().sharedMaterial = padFrameMat;

            var ring1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring1.GetComponent<Collider>());
            ring1.transform.SetParent(vis.transform, false);
            ring1.transform.localRotation = Quaternion.Euler(18f, 0f, -14f);
            ring1.transform.localScale = new Vector3(1.25f, 0.035f, 1.25f);
            ring1.GetComponent<MeshRenderer>().sharedMaterial = cyanRingMat;

            var ring2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring2.GetComponent<Collider>());
            ring2.transform.SetParent(vis.transform, false);
            ring2.transform.localRotation = Quaternion.Euler(-22f, 0f, 16f);
            ring2.transform.localScale = new Vector3(1.05f, 0.03f, 1.05f);
            ring2.GetComponent<MeshRenderer>().sharedMaterial = cyanCoreMat;

            pickups.Add(new PickupItem
            {
                root = itemRoot.transform,
                visual = vis.transform,
                basePos = basePos,
                respawnTimer = 0f,
                phase = k * 0.9f
            });
        }

        // 2. Place 4 Pulse glowing chevron Speed Boost Pads on key straightaways
        float[] padFractions = { 0.08f, 0.44f, 0.56f, 0.90f };
        for (int p = 0; p < padFractions.Length; p++)
        {
            int st = path.Wrap(path.startIndex + Mathf.RoundToInt(padFractions[p] * path.Count));
            Vector3 up = path.Up(st);
            Vector3 fwd = path.Tangent(st);
            Vector3 pos = path.center[st] + up * 0.025f;
            Quaternion rot = Quaternion.LookRotation(fwd, up);

            var padRoot = new GameObject($"SpeedBoostPad_{p}");
            padRoot.transform.SetParent(propsRoot.transform, false);
            padRoot.transform.SetPositionAndRotation(pos, rot);

            // Dark recessed base plate + 3 glowing angled chevron bars
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(padRoot.transform, false);
            plate.transform.localScale = new Vector3(3.4f, 0.02f, 7.2f);
            plate.GetComponent<MeshRenderer>().sharedMaterial = padFrameMat;

            for (int c = -1; c <= 1; c++)
            {
                float z = c * 2.1f;
                var chevL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(chevL.GetComponent<Collider>());
                chevL.transform.SetParent(padRoot.transform, false);
                chevL.transform.localPosition = new Vector3(-0.75f, 0.025f, z);
                chevL.transform.localRotation = Quaternion.Euler(0f, -32f, 0f);
                chevL.transform.localScale = new Vector3(1.85f, 0.025f, 0.38f);
                chevL.GetComponent<MeshRenderer>().sharedMaterial = padMat;

                var chevR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(chevR.GetComponent<Collider>());
                chevR.transform.SetParent(padRoot.transform, false);
                chevR.transform.localPosition = new Vector3(0.75f, 0.025f, z);
                chevR.transform.localRotation = Quaternion.Euler(0f, 32f, 0f);
                chevR.transform.localScale = new Vector3(1.85f, 0.025f, 0.38f);
                chevR.GetComponent<MeshRenderer>().sharedMaterial = padMat;
            }

            boostPads.Add(new BoostPadItem { pos = pos, forward = fwd, cooldown = 0f });
        }
    }

    void Update()
    {
        if (car == null) return;
        float dt = Time.deltaTime;

        // Animate floating Nitrous Pick-Ups (spin + hover bob)
        for (int i = 0; i < pickups.Count; i++)
        {
            var p = pickups[i];
            if (p.respawnTimer > 0f)
            {
                p.respawnTimer -= dt;
                if (p.respawnTimer <= 0f && p.visual != null)
                    p.visual.gameObject.SetActive(true);
            }
            else if (p.visual != null)
            {
                float bob = Mathf.Sin(Time.time * 2.8f + p.phase) * 0.16f;
                p.visual.localPosition = new Vector3(0f, bob, 0f);
                p.visual.Rotate(0f, 95f * dt, 0f, Space.World);
            }
        }

        // Disable player nitro during menus, launch hold, attract mode, or automated tests
        bool canUseNitro = !car.overrideInputs && !car.attractMode && !car.launchHold && (hud == null || hud.IsHudVisible);
        if (!canUseNitro)
        {
            car.IsNitroActive = false;
            car.NitroCharge = nitro;
            wasBoosting = false;
            return;
        }

        // Check input: Left Shift, N, or Gamepad East/West
        bool boostHeld = false;
        var kb = Keyboard.current;
        if (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed || kb.nKey.isPressed))
            boostHeld = true;
        var gp = Gamepad.current;
        if (gp != null && (gp.buttonEast.isPressed || gp.buttonWest.isPressed))
            boostHeld = true;

        if (padBoostTimer > 0f) padBoostTimer = Mathf.Max(0f, padBoostTimer - dt);

        bool manualBoost = boostHeld && nitro > 0.02f && !car.IsReversing && car.SpeedKmh > 12f;
        if (manualBoost)
            nitro = Mathf.Max(0f, nitro - drainPerSecond * dt);
        else if (car.SpeedKmh > 80f)
            nitro = Mathf.Min(1f, nitro + passiveTrickle * dt);

        bool activeBoost = manualBoost || padBoostTimer > 0f;
        if (activeBoost && !wasBoosting)
        {
            if (sfxSource != null && nitroStartClip != null) sfxSource.PlayOneShot(nitroStartClip);
            if (manualBoost && nitro > 0.72f && hud != null)
                hud.ShowActionToast("NITRO OVERDRIVE!", new Color(0.28f, 0.90f, 1.0f, 1f));
        }
        wasBoosting = activeBoost;

        car.IsNitroActive = activeBoost;
        car.NitroCharge = nitro;

        CheckPickupsAndPads(dt);
        CheckDriftAndNearMiss(dt);
    }

    void FixedUpdate()
    {
        if (car == null || carRb == null || !car.IsNitroActive || car.overrideInputs || car.launchHold) return;
        float kmh = car.SpeedKmh;
        if (kmh >= boostMaxSpeedKmh) return;

        // Smooth speed-tapered forward thrust so the car rockets forward without breaking traction
        float taper = Mathf.Clamp01(1f - (kmh - 240f) / (boostMaxSpeedKmh - 240f));
        float force = boostForceNewtons * Mathf.Lerp(0.45f, 1.0f, taper);
        carRb.AddForce(car.transform.forward * force, ForceMode.Force);
    }

    void CheckPickupsAndPads(float dt)
    {
        Vector3 carPos = car.transform.position;

        // Pickups (generous 3.1 m radius so snagging them at 240 km/h feels crisp)
        for (int i = 0; i < pickups.Count; i++)
        {
            var p = pickups[i];
            if (p.respawnTimer > 0f) continue;
            if ((carPos - p.basePos).sqrMagnitude < 3.1f * 3.1f)
            {
                p.respawnTimer = 12f;
                if (p.visual != null) p.visual.gameObject.SetActive(false);
                nitro = Mathf.Min(1f, nitro + 0.35f);
                if (sfxSource != null && pickupClip != null) sfxSource.PlayOneShot(pickupClip);
                if (hud != null) hud.ShowActionToast("NITRO PICKUP  +35%", new Color(0.20f, 0.85f, 1.0f, 1f));
            }
        }

        // Speed Boost Pads
        for (int i = 0; i < boostPads.Count; i++)
        {
            var pad = boostPads[i];
            if (pad.cooldown > 0f) { pad.cooldown -= dt; continue; }
            if ((carPos - pad.pos).sqrMagnitude < 4.2f * 4.2f)
            {
                pad.cooldown = 3.0f;
                padBoostTimer = 1.25f;
                nitro = Mathf.Min(1f, nitro + 0.15f);
                if (sfxSource != null && padClip != null) sfxSource.PlayOneShot(padClip);
                if (hud != null) hud.ShowActionToast("SPEED BOOST PAD!", new Color(1.0f, 0.78f, 0.18f, 1f));
            }
        }
    }

    void CheckDriftAndNearMiss(float dt)
    {
        // 1. Drift Nitro Refill
        float slipDeg = Mathf.Abs(car.SideslipDegrees);
        if (slipDeg > 8.5f && car.SpeedKmh > 65f && car.GravelContact < 0.25f && car.GrassContact < 0.25f)
        {
            float gain = Mathf.Clamp01((slipDeg - 8.5f) / 18f) * 0.16f * dt;
            nitro = Mathf.Min(1f, nitro + gain);
            driftToastAccum += gain;
            if (driftToastAccum > 0.12f)
            {
                driftToastAccum = 0f;
                if (hud != null) hud.ShowActionToast("DRIFT BONUS  +N2O", new Color(0.18f, 0.92f, 0.48f, 1f));
            }
        }
        else
        {
            driftToastAccum = Mathf.Max(0f, driftToastAccum - 0.05f * dt);
        }

        // 2. High-Speed Near-Miss Past AI Rivals
        if (nearMissCooldown > 0f) { nearMissCooldown -= dt; return; }
        if (car.SpeedKmh < 120f) return;

        var racers = AIRacer.All;
        Vector3 myPos = car.transform.position;
        for (int i = 0; i < racers.Count; i++)
        {
            var ai = racers[i];
            if (ai == null || !ai.gameObject.activeInHierarchy) continue;
            float d = Vector3.Distance(myPos, ai.transform.position);
            if (d > 2.2f && d < 5.0f)
            {
                nearMissCooldown = 3.5f;
                nitro = Mathf.Min(1f, nitro + 0.18f);
                if (sfxSource != null && pickupClip != null) sfxSource.PlayOneShot(pickupClip, 0.65f);
                if (hud != null) hud.ShowActionToast($"NEAR MISS  {ai.driverCode}  +18%", new Color(0.98f, 0.48f, 0.14f, 1f));
                break;
            }
        }
    }

    static Material MakeEmissiveMat(Shader shader, string name, Color col, Color emission)
    {
        var m = new Material(shader) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.7f);
        if (emission.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
        }
        return m;
    }

    static AudioClip MakeSweepClip(string name, float f0, float f1, float dur, float amp)
    {
        int sr = 44100;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float f = Mathf.Lerp(f0, f1, t * t);
            phase += 2f * Mathf.PI * f / sr;
            float env = Mathf.Sin(t * Mathf.PI);
            data[i] = (Mathf.Sin(phase) * 0.75f + Mathf.Sin(phase * 2f) * 0.25f) * env * amp;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeWhooshClip(string name, float dur, float amp)
    {
        int sr = 44100;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        var rng = new System.Random(1337);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (white - lp) * Mathf.Lerp(0.04f, 0.24f, t);
            float env = Mathf.Min(1f, t / 0.08f) * Mathf.Pow(1f - t, 1.4f);
            data[i] = lp * env * amp * 2.2f;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
