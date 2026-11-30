using UnityEngine;

// Pulse Stunt & Boost System (works on Pulse Ridge and any track):
//  - Launching off a StuntRamp triggers a PULSE LAUNCH boost (extra power if Nitrous is active!)
//    and imparts controlled Barrel Roll spin on twisted ramps
//  - Tracks live Airtime, Barrel Rolls (360° roll), and Flat Spins (360° yaw) while airborne
//  - Gentle mid-air self-leveling on descent so big cliff jumps land cleanly
//  - Sticking the landing triggers a PULSE SURGE: instant Nitrous refill (+40% to +100%),
//    forward speed burst, shimmering synth chime, and electric-cyan HUD callout
//  - Cliff-drop safety net: automatically respawns rolling on TrackPath if ever flung over the sea
public class StuntSystem : MonoBehaviour
{
    public CarController car;
    public NitroSystem nitroSystem;
    public FollowCamera followCam;
    public HUD hud;
    public TrackPath path;

    public int StuntCount { get; private set; }
    public bool IsAirborne => isAirborne;

    private Rigidbody rb;
    private bool isAirborne = false;
    private float airTime = 0f;
    private float accumRollDeg = 0f;
    private float accumYawDeg = 0f;
    private bool launchedFromRamp = false;
    private bool isBarrelRolling = false;
    private float rampCooldown = 0f;
    private float fallRespawnCooldown = 0f;

    private AudioSource sfxSource;
    private AudioClip launchClip;
    private AudioClip surgeClip;
    private ParticleSystem pulseSparks;

    void Awake()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.spatialBlend = 0f;
        sfxSource.playOnAwake = false;
        launchClip = MakePulseLaunchClip("PulseLaunch");
        surgeClip = MakePulseSurgeClip("PulseSurge");
        SetupPulseSparks();
    }

    void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (car != null) rb = car.GetComponent<Rigidbody>();
        if (followCam == null && Camera.main != null) followCam = Camera.main.GetComponent<FollowCamera>();
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();
        if (path == null) path = Object.FindAnyObjectByType<TrackPath>();
        if (nitroSystem == null) nitroSystem = Object.FindAnyObjectByType<NitroSystem>();
    }

    public void ResetForRace()
    {
        StuntCount = 0;
        isAirborne = false;
        airTime = 0f;
        accumRollDeg = 0f;
        accumYawDeg = 0f;
        launchedFromRamp = false;
        isBarrelRolling = false;
        rampCooldown = 0f;
        fallRespawnCooldown = 0f;
    }

    void SetupPulseSparks()
    {
        var go = new GameObject("PulseStuntBurst");
        go.transform.SetParent(transform, false);
        pulseSparks = go.AddComponent<ParticleSystem>();
        var main = pulseSparks.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = new Color(0.22f, 0.94f, 1.0f, 1f);
        main.gravityModifier = 0.6f;
        main.maxParticles = 140;
        main.playOnAwake = false;

        var em = pulseSparks.emission;
        em.rateOverTime = 0f;

        var shape = pulseSparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.6f;

        var col = pulseSparks.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.55f, 0.98f, 1.0f), 0f), new GradientColorKey(new Color(0.10f, 0.45f, 1.0f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.35f, 2.6f, 3.6f, 1f));
        var r = pulseSparks.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 3.2f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnTriggerEnter(Collider other)
    {
        if (car == null || rb == null || car.overrideInputs || car.attractMode || car.launchHold) return;
        if (rampCooldown > 0f) return;

        var ramp = other.GetComponent<StuntRamp>();
        if (ramp == null) return;
        if (car.SpeedKmh < ramp.minSpeedKmh) return;

        rampCooldown = 1.6f;
        launchedFromRamp = true;
        isAirborne = true;
        airTime = 0.05f;
        accumRollDeg = 0f;
        accumYawDeg = 0f;

        // Extra explosive launch if player fires Nitrous ("PULSE") off the ramp!
        float pulseMult = car.IsNitroActive ? 1.32f : 1.0f;
        Vector3 launchForce = transform.forward * (ramp.forwardPulseImpulse * pulseMult)
                            + Vector3.up * (ramp.upwardLiftImpulse * pulseMult);
        rb.AddForce(launchForce, ForceMode.Impulse);

        if (ramp.rampType == StuntRamp.RampType.BarrelRollRight)
        {
            isBarrelRolling = true;
            rb.AddTorque(transform.forward * (-ramp.barrelRollTorque * pulseMult), ForceMode.Impulse);
        }
        else if (ramp.rampType == StuntRamp.RampType.BarrelRollLeft)
        {
            isBarrelRolling = true;
            rb.AddTorque(transform.forward * (ramp.barrelRollTorque * pulseMult), ForceMode.Impulse);
        }
        else
        {
            isBarrelRolling = false;
        }

        if (pulseSparks != null)
        {
            pulseSparks.transform.position = transform.position;
            pulseSparks.Emit(48);
        }
        if (followCam != null) followCam.AddImpactShake(0.18f);
        if (sfxSource != null && launchClip != null) sfxSource.PlayOneShot(launchClip, 0.85f);
        if (hud != null)
        {
            string label = car.IsNitroActive ? $"PULSE {ramp.rampLabel}" : ramp.rampLabel;
            Color col = ramp.rampType == StuntRamp.RampType.FlatJump
                ? new Color(0.20f, 0.92f, 1.0f, 1f)
                : new Color(1.0f, 0.34f, 0.22f, 1f);
            hud.ShowActionToast(label, col);
        }
    }

    void FixedUpdate()
    {
        if (car == null || rb == null || car.overrideInputs || car.attractMode || car.launchHold) return;

        float dt = Time.fixedDeltaTime;
        if (rampCooldown > 0f) rampCooldown -= dt;
        if (fallRespawnCooldown > 0f) fallRespawnCooldown -= dt;

        // Cliffside safety net: if flung over the cliff toward the ocean, cleanly respawn rolling on TrackPath
        if (path != null && path.isStuntTrack && fallRespawnCooldown <= 0f && transform.position.y < -6f)
        {
            fallRespawnCooldown = 3.0f;
            RespawnOnCliffHighway();
            return;
        }

        bool anyWheelGrounded =
            (car.frontLeft != null && car.frontLeft.isGrounded) ||
            (car.frontRight != null && car.frontRight.isGrounded) ||
            (car.rearLeft != null && car.rearLeft.isGrounded) ||
            (car.rearRight != null && car.rearRight.isGrounded);

        if (!anyWheelGrounded)
        {
            if (!isAirborne)
            {
                isAirborne = true;
                airTime = 0f;
                accumRollDeg = 0f;
                accumYawDeg = 0f;
            }
            airTime += dt;

            // Track local roll (Barrel Roll) and world yaw (Flat Spin) rotation rates
            Vector3 localAngVel = transform.InverseTransformDirection(rb.angularVelocity);
            accumRollDeg += Mathf.Abs(localAngVel.z) * Mathf.Rad2Deg * dt;
            accumYawDeg += Mathf.Abs(rb.angularVelocity.y) * Mathf.Rad2Deg * dt;

            // Gentle mid-air self-leveling on descent so big jumps stick clean landings
            bool finishedRoll = !isBarrelRolling || accumRollDeg > 315f;
            if (airTime > 0.35f && rb.linearVelocity.y < -1.0f && finishedRoll)
            {
                Vector3 fwdFlat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                if (fwdFlat.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(fwdFlat.normalized, Vector3.up);
                    Quaternion delta = targetRot * Quaternion.Inverse(rb.rotation);
                    delta.ToAngleAxis(out float angleDeg, out Vector3 axis);
                    if (angleDeg > 180f) angleDeg -= 360f;
                    if (Mathf.Abs(angleDeg) > 2f)
                    {
                        rb.AddTorque(axis * (angleDeg * 16f) - rb.angularVelocity * 1800f, ForceMode.Force);
                    }
                }
            }
        }
        else if (isAirborne)
        {
            // Just touched down! Evaluate stunt & award PULSE SURGE
            EvaluateStuntLanding();
            isAirborne = false;
            airTime = 0f;
            accumRollDeg = 0f;
            accumYawDeg = 0f;
            launchedFromRamp = false;
            isBarrelRolling = false;
        }
    }

    void EvaluateStuntLanding()
    {
        int barrelRolls = Mathf.FloorToInt((accumRollDeg + 75f) / 360f);
        int flatSpins = Mathf.FloorToInt((accumYawDeg + 70f) / 360f);
        bool cleanUpright = Vector3.Dot(transform.up, Vector3.up) > 0.45f;

        if (!cleanUpright) return;
        if (airTime < 0.50f && barrelRolls <= 0 && flatSpins <= 0) return;

        StuntCount++;
        float n2oReward;
        string toast;
        Color toastCol;

        if (barrelRolls >= 1)
        {
            n2oReward = 1.0f;
            toast = barrelRolls > 1
                ? $"DOUBLE BARREL ROLL!  •  PULSE +100% N2O"
                : $"BARREL ROLL!  •  PULSE SURGE +100% N2O";
            toastCol = new Color(1.0f, 0.76f, 0.16f, 1f);
        }
        else if (flatSpins >= 1)
        {
            n2oReward = 1.0f;
            toast = $"FLAT SPIN 360°!  •  PULSE SURGE +100% N2O";
            toastCol = new Color(0.98f, 0.36f, 0.88f, 1f);
        }
        else
        {
            n2oReward = Mathf.Clamp(0.32f + airTime * 0.24f, 0.35f, 0.90f);
            int pct = Mathf.RoundToInt(n2oReward * 100f);
            toast = launchedFromRamp
                ? $"MEGA AIR {airTime:F1}s!  •  PULSE +{pct}% N2O"
                : $"AIRTIME {airTime:F1}s  •  +{pct}% N2O";
            toastCol = new Color(0.20f, 0.92f, 1.0f, 1f);
        }

        if (nitroSystem != null)
        {
            nitroSystem.AddCharge(n2oReward);
            nitroSystem.TriggerPulseSurge(barrelRolls >= 1 || flatSpins >= 1 ? 1.45f : 0.95f);
        }

        // Tactile touchdown PULSE burst
        if (rb != null) rb.AddForce(transform.forward * 3400f, ForceMode.Impulse);
        if (pulseSparks != null)
        {
            pulseSparks.transform.position = transform.position;
            pulseSparks.Emit(36);
        }
        if (followCam != null) followCam.AddImpactShake(0.16f);
        if (sfxSource != null && surgeClip != null) sfxSource.PlayOneShot(surgeClip, 0.85f);
        if (hud != null) hud.ShowActionToast(toast, toastCol);
    }

    void RespawnOnCliffHighway()
    {
        if (car == null || path == null || path.Count <= 10) return;
        int st = path.Closest(car.transform.position);
        Vector3 tangent = path.Tangent(st);
        Vector3 pos = path.center[st] + Vector3.up * 0.65f;
        Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up);

        if (rb != null)
        {
            rb.linearVelocity = tangent * 22f;
            rb.angularVelocity = Vector3.zero;
            rb.position = pos;
            rb.rotation = rot;
        }
        car.transform.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
        if (followCam != null) followCam.SnapToTarget();
        if (hud != null) hud.ShowActionToast("CLIFF RECOVERY", new Color(1.0f, 0.52f, 0.16f, 1f));
    }

    static AudioClip MakePulseLaunchClip(string name)
    {
        int sr = 44100;
        float dur = 0.52f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float f = Mathf.Lerp(180f, 820f, t * t);
            phase += 2f * Mathf.PI * f / sr;
            float env = Mathf.Min(1f, t / 0.04f) * Mathf.Pow(1f - t, 1.3f);
            float s = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 1.5f) * 0.25f;
            data[i] = s * env * 0.45f;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakePulseSurgeClip(string name)
    {
        int sr = 44100;
        float dur = 0.65f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        // Bright futuristic major triad shimmer (D5, F#5, A5, D6)
        float[] freqs = { 587.33f, 739.99f, 880.0f, 1174.66f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Min(1f, t / 0.012f) * Mathf.Exp(-4.2f * t);
            float s = 0f;
            for (int f = 0; f < freqs.Length; f++)
                s += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * (1f / (1f + f * 0.35f));
            data[i] = s * env * 0.30f;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
