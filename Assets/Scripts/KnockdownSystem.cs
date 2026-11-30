using System.Collections.Generic;
using UnityEngine;

// Pulse KNOCKDOWN & WRECKED System:
//  - Slamming an AI rival hard (or ramming them while on Nitrous!) triggers a KNOCKDOWN:
//      * Brief 0.65s dramatic slow-motion crunch (0.30x timeScale) + impact camera shake
//      * Launches & spins the knocked-down AI car with a shower of HDR metal sparks
//      * Plays metallic crash crunch + sub-bass boom + triumphant knockdown chime
//      * Instantly refills +100% Nitrous and slams in a fiery "KNOCKDOWN! <CODE>" HUD banner
//      * Cleanly respawns the wrecked AI rival back on track after 3.2s
//  - Slamming directly into a solid barrier/wall at high speed triggers WRECKED!:
//      * 1.85s 0.22x slow-motion crash tumble + 75 HDR sparks + heavy camera shake + crunch SFX
//      * Fiery "WRECKED!" HUD banner, then clean rolling respawn (~75 km/h) on TrackPath
public class KnockdownSystem : MonoBehaviour
{
    public CarController car;
    public NitroSystem nitroSystem;
    public FollowCamera followCam;
    public HUD hud;
    public TrackPath path;

    public int KnockdownCount { get; private set; }
    public bool IsPlayerWrecked => playerWrecked;

    private class WreckedRival
    {
        public AIRacer ai;
        public float timer;
    }

    private readonly List<WreckedRival> wrecked = new List<WreckedRival>();
    private readonly Dictionary<AIRacer, float> immunityUntil = new Dictionary<AIRacer, float>();

    private float slowMoTimer = 0f;
    private float savedFixedDelta = 0.02f;
    private bool ownsTimeScale = false;

    private bool playerWrecked = false;
    private float playerWreckTimer = 0f;
    private float playerImmunityUntil = 0f;

    private AudioSource sfxSource;
    private AudioClip crunchClip;
    private AudioClip chimeClip;
    private ParticleSystem sparkPS;

    void Awake()
    {
        savedFixedDelta = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.spatialBlend = 0f;
        sfxSource.playOnAwake = false;
        crunchClip = MakeCrunchClip("KnockdownCrunch");
        chimeClip = MakeKnockdownChime("KnockdownChime");
        SetupSparks();
    }

    void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (followCam == null && Camera.main != null) followCam = Camera.main.GetComponent<FollowCamera>();
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();
        if (path == null) path = Object.FindAnyObjectByType<TrackPath>();
        if (nitroSystem == null) nitroSystem = Object.FindAnyObjectByType<NitroSystem>();
    }

    void OnDisable() => RestoreTimeScale();
    void OnDestroy() => RestoreTimeScale();

    public void ResetForRace()
    {
        RestoreTimeScale();
        KnockdownCount = 0;
        playerWrecked = false;
        playerWreckTimer = 0f;
        playerImmunityUntil = 0f;
        for (int i = 0; i < wrecked.Count; i++)
            if (wrecked[i].ai != null) wrecked[i].ai.enabled = true;
        wrecked.Clear();
        immunityUntil.Clear();
    }

    void RestoreTimeScale()
    {
        if (!ownsTimeScale) return;
        ownsTimeScale = false;
        slowMoTimer = 0f;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = savedFixedDelta;
    }

    void SetupSparks()
    {
        var go = new GameObject("KnockdownSparks");
        go.transform.SetParent(transform, false);
        sparkPS = go.AddComponent<ParticleSystem>();
        var main = sparkPS.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new Color(1.0f, 0.72f, 0.22f, 1f);
        main.gravityModifier = 1.6f;
        main.maxParticles = 200;
        main.playOnAwake = false;

        var em = sparkPS.emission;
        em.rateOverTime = 0f;

        var shape = sparkPS.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f;

        var col = sparkPS.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.92f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(3.2f, 1.8f, 0.4f, 1f));
        var r = sparkPS.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 3.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnCollisionEnter(Collision col)
    {
        if (car == null || car.overrideInputs || car.attractMode || car.launchHold || playerWrecked) return;

        var rival = col.collider.GetComponentInParent<AIRacer>();
        if (rival != null)
        {
            if (!rival.enabled) return;
            if (immunityUntil.TryGetValue(rival, out float until) && Time.time < until) return;

            float relSpeed = col.relativeVelocity.magnitude;
            float myKmh = car.SpeedKmh;
            bool nitroRam = car.IsNitroActive && myKmh > 65f && relSpeed > 2.8f;
            bool hardSlam = myKmh > 80f && relSpeed > 6.5f;

            if (!nitroRam && !hardSlam) return;

            Vector3 hitPoint = col.contactCount > 0 ? col.GetContact(0).point : rival.transform.position;
            TriggerKnockdown(rival, hitPoint);
            return;
        }

        // Heavy direct barrier/wall crash -> WRECKED!
        if (Time.time < playerImmunityUntil) return;
        if (col.collider.GetComponentInParent<TrackSurface>() != null) return;

        float impactSpeed = col.relativeVelocity.magnitude;
        if (impactSpeed <= 25f) return;

        Vector3 pt = col.contactCount > 0 ? col.GetContact(0).point : transform.position;
        Vector3 nrm = col.contactCount > 0 ? col.GetContact(0).normal : -transform.forward;
        if (nrm.y > 0.65f) return; // ignore ground/kerb upward hits

        float directness = Mathf.Abs(Vector3.Dot(col.relativeVelocity.normalized, nrm));
        if (directness <= 0.50f) return; // allow light wall scrapes without wrecking

        TriggerPlayerWrecked(pt, nrm);
    }

    void TriggerKnockdown(AIRacer rival, Vector3 hitPoint)
    {
        KnockdownCount++;
        rival.enabled = false;
        if (rival.car != null)
        {
            rival.car.inputAccel = 0f;
            rival.car.inputBrake = 0.25f;
            rival.car.inputSteer = 0f;
        }
        wrecked.Add(new WreckedRival { ai = rival, timer = 3.2f });
        immunityUntil[rival] = Time.time + 6.0f;

        // 1. Dramatic spin & sideways launch on the wrecked rival
        var rivalRb = rival.GetComponent<Rigidbody>();
        if (rivalRb != null)
        {
            Vector3 away = (rival.transform.position - transform.position);
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.right;
            away.Normalize();
            Vector3 launchDir = (away * 0.85f + transform.forward * 0.45f + Vector3.up * 0.32f).normalized;
            rivalRb.AddForce(launchDir * 14500f, ForceMode.Impulse);
            rivalRb.AddTorque(new Vector3(Random.Range(-1f, 1f), Random.value > 0.5f ? 1.8f : -1.8f, Random.Range(-1.2f, 1.2f)) * 9500f, ForceMode.Impulse);
        }

        // 2. Keep player car charging forward cleanly through the impact!
        var playerRb = car.GetComponent<Rigidbody>();
        if (playerRb != null)
            playerRb.AddForce(transform.forward * 3800f, ForceMode.Impulse);

        // 3. Burst of blazing HDR metal sparks right at the impact point
        if (sparkPS != null)
        {
            sparkPS.transform.position = hitPoint;
            sparkPS.Emit(55);
        }

        // 4. Brief 0.62s slow-motion crunch (unscaled timer restores cleanly!)
        if (!ownsTimeScale)
            savedFixedDelta = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
        ownsTimeScale = true;
        slowMoTimer = 0.62f;
        Time.timeScale = 0.30f;
        Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;

        // 5. Camera impact shake + SFX + Instant Full Nitrous Refill + Fiery HUD Banner
        if (followCam != null) followCam.AddImpactShake(0.28f);
        if (sfxSource != null)
        {
            if (crunchClip != null) sfxSource.PlayOneShot(crunchClip, 0.90f);
            if (chimeClip != null) sfxSource.PlayOneShot(chimeClip, 0.72f);
        }
        if (nitroSystem != null) nitroSystem.RefillFull();
        if (hud != null)
            hud.ShowActionToast($"KNOCKDOWN!  {rival.driverCode}   +100% N2O", new Color(1.0f, 0.22f, 0.14f, 1f));
    }

    void TriggerPlayerWrecked(Vector3 hitPoint, Vector3 hitNormal)
    {
        playerWrecked = true;
        playerWreckTimer = 1.85f;
        playerImmunityUntil = Time.time + 4.5f;
        car.IsNitroActive = false;

        // 1. Dramatic slow-motion crash tumble & rebound
        var rb = car.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Vector3 rebound = (hitNormal * 0.75f + Vector3.up * 0.45f).normalized;
            rb.AddForce(rebound * 9200f, ForceMode.Impulse);
            rb.AddTorque(new Vector3(Random.Range(-1.2f, 1.2f), Random.value > 0.5f ? 1.9f : -1.9f, Random.Range(-1.4f, 1.4f)) * 8800f, ForceMode.Impulse);
        }

        // 2. Shower of blazing HDR metal sparks at impact point
        if (sparkPS != null)
        {
            sparkPS.transform.position = hitPoint;
            sparkPS.Emit(75);
        }

        // 3. Dramatic 0.22x slow-motion crash sequence
        if (!ownsTimeScale)
            savedFixedDelta = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
        ownsTimeScale = true;
        slowMoTimer = 0f;
        Time.timeScale = 0.22f;
        Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;

        // 4. Heavy camera shake + crunch SFX + fiery WRECKED! banner
        if (followCam != null) followCam.AddImpactShake(0.42f);
        if (sfxSource != null && crunchClip != null) sfxSource.PlayOneShot(crunchClip, 1.0f);
        if (hud != null) hud.ShowActionToast("WRECKED!", new Color(0.98f, 0.14f, 0.12f, 1f));
    }

    void RespawnPlayerRolling()
    {
        if (car == null || path == null || path.Count <= 10) return;
        int st = path.Closest(car.transform.position);
        Vector3 tangent = path.Tangent(st);
        Vector3 pos = path.center[st] + Vector3.up * 0.55f;
        Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up);

        var rb = car.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = tangent * 21f; // ~75 km/h rolling respawn
            rb.angularVelocity = Vector3.zero;
            rb.position = pos;
            rb.rotation = rot;
        }
        car.transform.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
        if (followCam != null) followCam.SnapToTarget();
    }

    void Update()
    {
        float udt = Time.unscaledDeltaTime;

        // Handle player WRECKED! slow-motion sequence and rolling respawn
        if (playerWrecked)
        {
            playerWreckTimer -= udt;
            if (playerWreckTimer <= 0f)
            {
                playerWrecked = false;
                RestoreTimeScale();
                RespawnPlayerRolling();
            }
        }
        // Smoothly exit knockdown slow-motion crunch
        else if (ownsTimeScale)
        {
            slowMoTimer -= udt;
            if (slowMoTimer <= 0f)
            {
                RestoreTimeScale();
            }
            else if (slowMoTimer < 0.22f)
            {
                float t = 1f - (slowMoTimer / 0.22f);
                Time.timeScale = Mathf.Lerp(0.30f, 1.0f, t);
                Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;
            }
        }

        // Respawn wrecked AI rivals cleanly back onto the circuit after 3.2s
        for (int i = wrecked.Count - 1; i >= 0; i--)
        {
            var w = wrecked[i];
            w.timer -= Time.deltaTime;
            if (w.timer > 0f) continue;

            if (w.ai != null && path != null && path.Count > 10)
            {
                int st = path.Closest(w.ai.transform.position, w.ai.CurrentStation);
                Vector3 pos = path.center[st] + Vector3.up * 0.55f;
                Quaternion rot = Quaternion.LookRotation(path.Tangent(st), Vector3.up);
                var rb = w.ai.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = path.Tangent(st) * 18f;
                    rb.angularVelocity = Vector3.zero;
                    rb.position = pos;
                    rb.rotation = rot;
                }
                w.ai.transform.SetPositionAndRotation(pos, rot);
                Physics.SyncTransforms();
                w.ai.enabled = true;
            }
            wrecked.RemoveAt(i);
        }
    }

    static AudioClip MakeCrunchClip(string name)
    {
        int sr = 44100;
        float dur = 0.42f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        var rng = new System.Random(404);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (white - lp) * 0.28f;
            float subBoom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 38f, t / dur) * t) * Mathf.Exp(-7f * t);
            float crunch = lp * Mathf.Exp(-11f * t) * 1.4f;
            float metal = Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Sin(2f * Mathf.PI * 517f * t) * Mathf.Exp(-14f * t) * 0.6f;
            data[i] = Mathf.Clamp((subBoom * 0.75f + crunch * 0.65f + metal * 0.45f), -1f, 1f) * 0.75f;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeKnockdownChime(string name)
    {
        int sr = 44100;
        float dur = 0.55f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        // Punchy Pulse 2-note power fifth sting (A4 -> E5)
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float freq = t < 0.11f ? 440f : 659.25f;
            float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-4.5f * t);
            float s = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.72f + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.22f;
            data[i] = s * env * 0.45f;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
