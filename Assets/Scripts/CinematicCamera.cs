using UnityEngine;
using UnityEngine.InputSystem;

// Pulse Motorsport Cinematic Camera Director.
// Handles:
//  1. Pulse Architectural Showroom gallery camera
//  2. 4-shot choreographed Pre-Race Grid Intro (telephoto grid -> caliper sweep -> rev-reactive exhaust push -> whip-lock to chase)
//  3. Live camera cycling via [C]: Chase -> Hood -> Low Bumper -> Pulse TV Broadcast Director (Kerb/Crane/Heli/Gimbal)
//  4. Post-race multi-shot Checkered Flag Victory Celebration
public class CinematicCamera : MonoBehaviour
{
    public enum DriveCamMode { Chase, Hood, Bumper, TVBroadcast }

    public Transform target;
    public FollowCamera followCam;
    public TrackPath trackPath;
    public HUD hud;

    public DriveCamMode CurrentMode { get; private set; } = DriveCamMode.Chase;
    public bool IsCinematicActive => state == State.GridIntro || state == State.VictoryOrbit || state == State.TitleAttract;
    public bool IsShowroomActive => state == State.Showroom;

    enum State { Driving, TitleAttract, Showroom, GridIntro, VictoryOrbit }
    enum TvArchetype { LowKerb, TelephotoCrane, Helicopter, ActionGimbal }

    private State state = State.Driving;
    private Camera cam;
    private CarController car;
    private float stateTimer = 0f;
    private float introDuration = 4.8f;

    // Pulse Showroom state
    private float orbitAngle = 0f;
    private float orbitVel = 0f;
    private float showroomPitch = 10f;
    private float showroomPitchTarget = 10f;
    private float showroomDist = 4.9f;
    private float showroomDistTarget = 4.9f;
    private float showroomIdleTimer = 0f;
    private int showroomShotIdx = 0;
    private float showroomShotTimer = 0f;
    private float currentRoll = 0f;

    // TV Broadcast Director state
    private Vector3 tvCamPos;
    private Vector3 tvVel;
    private Vector3 tvLookSmooth;
    private int tvAnchorStation = -1;
    private float tvCutCooldown = 0f;
    private TvArchetype tvArchetype = TvArchetype.TelephotoCrane;
    private int tvCutCounter = 0;
    private float tvHeliSide = 1f;

    // Victory multi-cut (Pulse slow-mo finish + festival reel)
    private float victoryTime = 0f;
    private int victoryShot = 0;
    private float victoryShotTimer = 0f;
    private Vector3 finishAnchorPos;
    private Vector3 finishAnchorFwd;
    private Vector3 finishAnchorRight;
    private float savedFixedDelta = 0.02f;
    private bool ownsTimeScale = false;

    // Hood/Bumper smoothing
    private float hoodSteerLook = 0f;

    // Curated Pulse showroom compositions: (relYaw, pitch, dist, fov, roll, lookRightOff, lookHeight)
    static readonly (float yaw, float pitch, float dist, float fov, float roll, float rightOff, float h)[] ShowroomShots =
    {
        (  34f,  9.5f, 4.85f, 38f,  2.2f, 0.56f, 0.66f), // Iconic Front 3/4 Hero
        ( 148f,  7.5f, 4.55f, 34f, -2.4f, 0.42f, 0.72f), // Rear 3/4 Swan-Neck Wing & Diffuser
        (  88f,  8.0f, 5.20f, 35f,  1.2f, 0.48f, 0.62f), // Sculpted Side Silhouette & Calipers
        ( -42f, 18.5f, 5.75f, 43f, -1.5f, 0.50f, 0.70f), // Elevated Crane 3/4 with Circuit Backdrop
    };

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (followCam == null) followCam = GetComponent<FollowCamera>();
        savedFixedDelta = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
    }

    void OnDisable() => RestoreTimeScale();
    void OnDestroy() => RestoreTimeScale();

    void RestoreTimeScale()
    {
        if (!ownsTimeScale) return;
        ownsTimeScale = false;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = savedFixedDelta;
    }

    void Start()
    {
        if (target == null && followCam != null) target = followCam.target;
        if (target != null) car = target.GetComponentInParent<CarController>();
        if (trackPath == null) trackPath = Object.FindAnyObjectByType<TrackPath>();
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();
    }

    public void StartTitleAttract()
    {
        RestoreTimeScale();
        if (target == null) return;
        if (car == null) car = target.GetComponentInParent<CarController>();
        state = State.TitleAttract;
        tvAnchorStation = -1;
        tvCutCooldown = 0f;
        tvCutCounter = 1;
        tvLookSmooth = target.position + Vector3.up * 0.72f;
        if (followCam != null) followCam.enabled = false;
        if (hud != null) hud.SetLetterbox(true);
    }

    public void StartShowroomOrbit()
    {
        RestoreTimeScale();
        if (target == null) return;
        if (car == null) car = target.GetComponentInParent<CarController>();
        state = State.Showroom;
        currentRoll = 0f;
        orbitAngle = 152f; // Front 3/4 hero angle facing the Torche Torso inside the gallery
        orbitVel = 0f;
        showroomPitch = 11.5f;
        showroomPitchTarget = 11.5f;
        showroomDist = 5.15f;
        showroomDistTarget = 5.15f;
        showroomIdleTimer = 10f; // Start in smooth cinematic fly-around immediately
        showroomShotTimer = 0f;
        if (followCam != null) followCam.enabled = false;
        if (hud != null) hud.SetLetterbox(false);

        // Snap immediately to the opening front-3/4 cinematic hero frame inside the collector garage
        Vector3 focus = ShowroomStudio.StudioOrigin + new Vector3(0f, 1.02f, 0.4f);
        Vector3 startPos = ComputeShowroomOrbitPos(focus, orbitAngle, showroomPitch, showroomDist);
        transform.position = startPos;
        Vector3 camRight = Vector3.Cross(Vector3.up, (focus - startPos).normalized).normalized;
        ApplyLookWithRoll(focus + camRight * 0.58f, 0f);
        if (cam != null) cam.fieldOfView = 38f;
    }

    public void StartGridIntro(float durationSeconds = 4.8f)
    {
        RestoreTimeScale();
        if (target == null) return;
        if (car == null) car = target.GetComponentInParent<CarController>();
        state = State.GridIntro;
        stateTimer = 0f;
        introDuration = Mathf.Max(2.4f, durationSeconds);
        currentRoll = 0f;
        if (followCam != null) followCam.enabled = false;
        if (hud != null) hud.SetLetterbox(true);
    }

    public void EndCinematicToDrive()
    {
        RestoreTimeScale();
        state = State.Driving;
        currentRoll = 0f;
        if (hud != null) hud.SetLetterbox(false);
        ApplyDriveMode(CurrentMode);
    }

    public void StartVictoryOrbit()
    {
        if (target == null) return;
        if (car == null) car = target.GetComponentInParent<CarController>();
        state = State.VictoryOrbit;
        stateTimer = 0f;
        victoryTime = 0f;
        victoryShot = 0;
        victoryShotTimer = 0f;
        orbitAngle = target.eulerAngles.y + 38f;
        finishAnchorPos = target.position;
        finishAnchorFwd = target.forward;
        finishAnchorRight = target.right;
        savedFixedDelta = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
        ownsTimeScale = true;
        Time.timeScale = 0.22f;
        Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;
        if (followCam != null) followCam.enabled = false;
        if (hud != null) hud.SetLetterbox(true);
    }

    public void CycleCameraMode()
    {
        if (state != State.Driving) return;
        CurrentMode = (DriveCamMode)(((int)CurrentMode + 1) % 4);
        ApplyDriveMode(CurrentMode);
        if (hud != null)
        {
            string label = CurrentMode == DriveCamMode.Chase ? "CHASE CAM"
                         : CurrentMode == DriveCamMode.Hood ? "HOOD CAM"
                         : CurrentMode == DriveCamMode.Bumper ? "BUMPER CAM"
                         : "PULSE TV BROADCAST";
            hud.ShowCameraToast(label);
        }
    }

    void ApplyDriveMode(DriveCamMode mode)
    {
        if (followCam != null)
        {
            followCam.enabled = (mode == DriveCamMode.Chase);
            if (mode == DriveCamMode.Chase) followCam.SnapToTarget();
        }
        if (mode == DriveCamMode.TVBroadcast)
        {
            tvAnchorStation = -1;
            tvCutCooldown = 0f;
            tvLookSmooth = target != null ? target.position + Vector3.up * 0.75f : Vector3.zero;
        }
        if (cam != null)
        {
            if (mode == DriveCamMode.Hood) cam.fieldOfView = 66f;
            else if (mode == DriveCamMode.Bumper) cam.fieldOfView = 70f;
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (state == State.GridIntro && (kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
        {
            EndCinematicToDrive();
            return;
        }

        if (state == State.Driving && kb.cKey.wasPressedThisFrame)
            CycleCameraMode();
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (car == null) car = target.GetComponentInParent<CarController>();

        float dt = Time.deltaTime;
        if (state == State.TitleAttract) { UpdateTVBroadcast(dt); return; }
        if (state == State.Showroom) { UpdateShowroomOrbit(dt); return; }
        if (state == State.GridIntro) { UpdateGridIntro(dt); return; }
        if (state == State.VictoryOrbit) { UpdateVictoryOrbit(Time.unscaledDeltaTime); return; }

        if (CurrentMode == DriveCamMode.Hood) UpdateHoodOrBumper(dt, isBumper: false);
        else if (CurrentMode == DriveCamMode.Bumper) UpdateHoodOrBumper(dt, isBumper: true);
        else if (CurrentMode == DriveCamMode.TVBroadcast) UpdateTVBroadcast(dt);
    }

    // =========================================================================
    // 1. CINEMATIC IDLE SHOWROOM FLY-AROUND (with optional mouse orbit/zoom)
    // =========================================================================
    void UpdateShowroomOrbit(float dt)
    {
        float udt = Time.unscaledDeltaTime;
        Vector3 focus = ShowroomStudio.StudioOrigin + new Vector3(0f, 1.00f, 0.4f);
        var mouse = Mouse.current;
        bool userInteracting = false;

        // Allow manual orbit when dragging outside the right-hand Garage panel
        if (mouse != null)
        {
            Vector2 mPos = mouse.position.ReadValue();
            bool overGaragePanel = mPos.x > Screen.width * 0.72f;
            if (!overGaragePanel && mouse.leftButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.01f)
                {
                    orbitVel = delta.x * 0.22f;
                    orbitAngle += orbitVel;
                    showroomPitchTarget = Mathf.Clamp(showroomPitchTarget - delta.y * 0.14f, 4.5f, 28f);
                    showroomIdleTimer = 0f;
                    userInteracting = true;
                }
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (!overGaragePanel && Mathf.Abs(scroll) > 0.01f)
            {
                showroomDistTarget = Mathf.Clamp(showroomDistTarget - scroll * 0.0025f, 3.8f, 6.0f);
                showroomIdleTimer = 0f;
                userInteracting = true;
            }
        }

        if (!userInteracting)
        {
            showroomIdleTimer += udt;
            orbitVel = Mathf.Lerp(orbitVel, 0f, 1f - Mathf.Exp(-6f * udt));
            orbitAngle += orbitVel * udt * 12f;
        }

        // Smoothly engage the slow cinematic fly-around whenever idle (> 3.2s since manual drag)
        float idleBlend = Mathf.Clamp01((showroomIdleTimer - 3.2f) / 1.8f);
        float wantedFov = 38f;
        float wantedRoll = 0f;

        if (idleBlend > 0.001f)
        {
            showroomShotTimer += udt * idleBlend;
            // Slow, graceful 360-degree glide around the Torche Torso
            orbitAngle += (9.5f * idleBlend) * udt;

            // Organic undulating crane elevation & breathing distance (kept cleanly inside studio walls)
            float waveA = Mathf.Sin(showroomShotTimer * 0.28f);
            float waveB = Mathf.Cos(showroomShotTimer * 0.19f + 0.8f);
            float cinePitch = Mathf.Lerp(7.0f, 22.5f, 0.5f + 0.5f * waveA);
            float cineDist  = Mathf.Lerp(4.55f, 5.60f, 0.5f + 0.5f * waveB);

            showroomPitchTarget = Mathf.Lerp(showroomPitchTarget, cinePitch, 1f - Mathf.Exp(-1.8f * idleBlend * udt));
            showroomDistTarget  = Mathf.Lerp(showroomDistTarget, cineDist, 1f - Mathf.Exp(-1.8f * idleBlend * udt));
            wantedFov  = Mathf.Lerp(35.5f, 41.0f, 0.5f + 0.5f * waveB);
            wantedRoll = Mathf.Sin(showroomShotTimer * 0.24f) * 1.6f * idleBlend;
        }

        showroomPitch = Mathf.Lerp(showroomPitch, showroomPitchTarget, 1f - Mathf.Exp(-4.2f * udt));
        showroomDist  = Mathf.Lerp(showroomDist, showroomDistTarget, 1f - Mathf.Exp(-4.2f * udt));
        currentRoll   = Mathf.Lerp(currentRoll, wantedRoll, 1f - Mathf.Exp(-3.0f * udt));

        Vector3 desiredPos = ComputeShowroomOrbitPos(focus, orbitAngle, showroomPitch, showroomDist);
        // Keep camera safely inside the 15.2m wide x 23m deep x 4.65m tall underground collector garage
        Vector3 studio = ShowroomStudio.StudioOrigin;
        desiredPos.x = Mathf.Clamp(desiredPos.x, studio.x - 6.4f, studio.x + 6.4f);
        desiredPos.y = Mathf.Clamp(desiredPos.y, studio.y + 0.72f, studio.y + 3.95f);
        desiredPos.z = Mathf.Clamp(desiredPos.z, studio.z - 9.8f, studio.z + 9.4f);

        transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * udt));

        // Offset look target slightly right so the car sits cleanly left-of-center beside the Garage UI
        Vector3 toFocus = (focus - transform.position).normalized;
        Vector3 camRight = Vector3.Cross(Vector3.up, toFocus).normalized;
        Vector3 lookTarget = focus + camRight * 0.58f + Vector3.up * 0.04f;

        ApplyLookWithRoll(lookTarget, currentRoll);
        if (cam != null)
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantedFov, 1f - Mathf.Exp(-3.0f * udt));
    }

    static Vector3 ComputeShowroomOrbitPos(Vector3 focus, float yawDeg, float pitchDeg, float dist)
    {
        float yaw = yawDeg * Mathf.Deg2Rad;
        float pitch = pitchDeg * Mathf.Deg2Rad;
        float horiz = Mathf.Cos(pitch) * dist;
        return focus + new Vector3(Mathf.Sin(yaw) * horiz, Mathf.Sin(pitch) * dist, Mathf.Cos(yaw) * horiz);
    }

    // =========================================================================
    // 2. 4-SHOT PULSE MOTORSPORT PRE-RACE GRID SEQUENCE
    // =========================================================================
    void UpdateGridIntro(float dt)
    {
        stateTimer += dt;
        float t = Mathf.Clamp01(stateTimer / introDuration);

        Vector3 fwd = target.forward;
        Vector3 right = target.right;
        Vector3 pos = target.position;
        float rpmNorm = car != null ? Mathf.Clamp01((car.Rpm - car.idleRpm) / Mathf.Max(1000f, car.redlineRpm - car.idleRpm)) : 0f;

        Vector3 camPos;
        Vector3 lookAt;
        float fov;
        float roll;

        if (t < 0.27f)
        {
            // SHOT 1: Ultra-low Telephoto Grid Pack Establishing Shot (looking back down the grid)
            float u = SmoothEase(t / 0.27f);
            Vector3 p0 = pos + fwd * 25.0f + right * 2.4f + Vector3.up * 0.62f;
            Vector3 p1 = pos + fwd * 20.5f + right * 4.4f + Vector3.up * 0.78f;
            camPos = Vector3.Lerp(p0, p1, u) + HandheldDrift(Time.time, 0.025f);
            lookAt = pos + fwd * Mathf.Lerp(11.0f, 3.5f, u) + Vector3.up * 0.72f;
            fov = Mathf.Lerp(26f, 29f, u);
            roll = Mathf.Lerp(3.2f, 2.0f, u);
        }
        else if (t < 0.52f)
        {
            // SHOT 2: Hard Cut -> Low Wheel Arch, Caliper & Flank Detail Sweep
            float u = SmoothEase((t - 0.27f) / 0.25f);
            Vector3 p0 = pos + fwd * 2.55f - right * 1.95f + Vector3.up * 0.48f;
            Vector3 p1 = pos - fwd * 1.45f - right * 2.15f + Vector3.up * 0.64f;
            camPos = Vector3.Lerp(p0, p1, u) + HandheldDrift(Time.time * 1.3f, 0.014f);
            lookAt = pos + fwd * Mathf.Lerp(1.1f, -0.4f, u) + Vector3.up * 0.55f;
            fov = Mathf.Lerp(33f, 37f, u);
            roll = Mathf.Lerp(-3.6f, -1.8f, u);
        }
        else if (t < 0.75f)
        {
            // SHOT 3: Hard Cut -> Low Rear Diffuser / Exhaust Tension Push-In (vibrates when player revs!)
            float u = SmoothEase((t - 0.52f) / 0.23f);
            Vector3 p0 = pos - fwd * 4.4f + right * 1.15f + Vector3.up * 0.74f;
            Vector3 p1 = pos - fwd * 3.1f + right * 0.35f + Vector3.up * 0.82f;
            float revShake = (0.004f + rpmNorm * rpmNorm * 0.032f);
            camPos = Vector3.Lerp(p0, p1, u) + HandheldDrift(Time.time * 24f, revShake);
            lookAt = pos + Vector3.up * 0.68f + fwd * 0.4f;
            fov = Mathf.Lerp(36f, 41f, u);
            roll = Mathf.Lerp(2.4f, 0.8f, u);
        }
        else
        {
            // SHOT 4: Signature Pulse Whip-Pull & Seamless Lock-In to FollowCamera Chase Position
            float u = SmoothEase((t - 0.75f) / 0.25f);
            Vector3 chaseOff = followCam != null ? followCam.offset : new Vector3(0f, 1.44f, -3.65f);
            float chaseFov = followCam != null ? followCam.baseFov : 54f;
            float chaseLookH = followCam != null ? followCam.lookAtHeight : 0.86f;

            Vector3 pStart = pos - fwd * 3.1f + right * 0.35f + Vector3.up * 0.82f;
            Vector3 pEnd = pos + fwd * chaseOff.z + right * chaseOff.x + Vector3.up * chaseOff.y;
            // Slight crane arc during pull-back
            float arcLift = Mathf.Sin(u * Mathf.PI) * 0.35f;
            camPos = Vector3.Lerp(pStart, pEnd, u) + Vector3.up * arcLift;
            lookAt = pos + Vector3.up * Mathf.Lerp(0.68f, chaseLookH, u);
            fov = Mathf.Lerp(41f, chaseFov, u);
            roll = Mathf.Lerp(0.8f, 0f, u);
        }

        transform.position = camPos;
        ApplyLookWithRoll(lookAt, roll);
        if (cam != null) cam.fieldOfView = fov;

        if (stateTimer >= introDuration)
            EndCinematicToDrive();
    }

    // =========================================================================
    // 3. VISCERAL HOOD & LOW BUMPER CAMS
    // =========================================================================
    void UpdateHoodOrBumper(float dt, bool isBumper)
    {
        float kmh = car != null ? car.SpeedKmh : 0f;
        float rpmNorm = car != null ? Mathf.Clamp01((car.Rpm - car.idleRpm) / Mathf.Max(1000f, car.redlineRpm - car.idleRpm)) : 0f;
        float spdNorm = Mathf.Clamp01(kmh / 270f);

        Vector3 localAnchor = isBumper ? new Vector3(0f, 0.54f, 2.12f) : new Vector3(0f, 1.18f, 0.65f);
        float microShake = (0.003f * rpmNorm + 0.014f * spdNorm * spdNorm) * (isBumper ? 1.35f : 1.0f);
        Vector3 worldPos = target.TransformPoint(localAnchor) + HandheldDrift(Time.time * 32f, microShake);

        // Subtle look-into-corner anticipation based on lateral yaw rate
        var rb = target.GetComponent<Rigidbody>();
        float yawRate = rb != null ? rb.angularVelocity.y : 0f;
        hoodSteerLook = Mathf.Lerp(hoodSteerLook, Mathf.Clamp(yawRate * 4.5f, -5.5f, 5.5f), 1f - Mathf.Exp(-7f * dt));

        Quaternion lookRot = Quaternion.LookRotation(target.forward + target.up * (isBumper ? -0.015f : -0.04f), Vector3.up);
        transform.position = worldPos;
        transform.rotation = lookRot * Quaternion.Euler(0f, hoodSteerLook, 0f);

        if (cam != null)
        {
            float baseFov = isBumper ? 69f : 65f;
            float maxFov = isBumper ? 83f : 77f;
            float wanted = Mathf.Lerp(baseFov, maxFov, spdNorm);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wanted, 1f - Mathf.Exp(-4.5f * dt));
        }
    }

    // =========================================================================
    // 4. PULSE MOTORSPORT TV BROADCAST DIRECTOR (KERB / CRANE / HELI / GIMBAL)
    // =========================================================================
    void UpdateTVBroadcast(float dt)
    {
        if (trackPath == null) trackPath = Object.FindAnyObjectByType<TrackPath>();
        if (trackPath == null || trackPath.Count < 3)
        {
            UpdateVictoryOrbit(dt);
            return;
        }

        tvCutCooldown -= dt;
        int carStation = trackPath.Closest(target.position);
        float distToCam = Vector3.Distance(target.position, tvCamPos);

        bool passed = tvArchetype != TvArchetype.Helicopter && tvArchetype != TvArchetype.ActionGimbal
                      && tvAnchorStation >= 0 && Vector3.Dot(target.position - tvCamPos, target.forward) > 26f;
        bool needCut = tvAnchorStation < 0 || (tvCutCooldown <= 0f && (passed || distToCam > 110f
                      || (tvArchetype == TvArchetype.Helicopter && tvCutCooldown < -3.2f)
                      || (tvArchetype == TvArchetype.ActionGimbal && tvCutCooldown < -2.8f)));

        if (needCut)
        {
            tvCutCounter++;
            tvArchetype = (TvArchetype)(tvCutCounter % 4);
            tvHeliSide = (tvCutCounter & 1) == 0 ? 1f : -1f;

            if (tvArchetype == TvArchetype.LowKerb)
            {
                tvAnchorStation = trackPath.Wrap(carStation + 26);
                float side = trackPath.curvature[tvAnchorStation] >= 0f ? 1f : -1f; // inside apex kerb cam!
                float outDist = trackPath.halfWidth + trackPath.curbWidth + 2.2f;
                Vector3 flatR = FlatRight(tvAnchorStation);
                tvCamPos = trackPath.center[tvAnchorStation] + flatR * (side * outDist) + Vector3.up * 0.68f;
                tvCutCooldown = 2.4f;
            }
            else if (tvArchetype == TvArchetype.TelephotoCrane)
            {
                tvAnchorStation = trackPath.Wrap(carStation + 38);
                float side = ((tvCutCounter / 2) & 1) == 0 ? 1f : -1f;
                float outDist = (side < 0f ? trackPath.barrierLeft[tvAnchorStation] : trackPath.barrierRight[tvAnchorStation]) + 5.5f;
                Vector3 flatR = FlatRight(tvAnchorStation);
                tvCamPos = trackPath.center[tvAnchorStation] + flatR * (side * outDist) + Vector3.up * 6.4f;
                tvCutCooldown = 2.6f;
            }
            else if (tvArchetype == TvArchetype.Helicopter)
            {
                tvAnchorStation = carStation;
                tvCamPos = target.position + target.forward * 14f + target.right * (tvHeliSide * 18f) + Vector3.up * 12.5f;
                tvVel = Vector3.zero;
                tvCutCooldown = 2.0f;
            }
            else // ActionGimbal
            {
                tvAnchorStation = carStation;
                tvCamPos = target.position - target.forward * 5.2f + target.right * (tvHeliSide * 2.4f) + Vector3.up * 1.05f;
                tvVel = Vector3.zero;
                tvCutCooldown = 2.0f;
            }
            tvLookSmooth = target.position + Vector3.up * 0.72f;
        }

        // Update moving camera archetypes (Helicopter & Low Action Gimbal)
        float roll = 0f;
        if (tvArchetype == TvArchetype.Helicopter)
        {
            Vector3 desired = target.position + target.forward * 10f + target.right * (tvHeliSide * 19f) + Vector3.up * 12.5f;
            tvCamPos = Vector3.SmoothDamp(tvCamPos, desired, ref tvVel, 0.55f);
            roll = tvHeliSide * 2.2f;
        }
        else if (tvArchetype == TvArchetype.ActionGimbal)
        {
            Vector3 desired = target.position - target.forward * 5.4f + target.right * (tvHeliSide * 2.3f) + Vector3.up * 1.02f;
            tvCamPos = Vector3.SmoothDamp(tvCamPos, desired, ref tvVel, 0.16f);
            roll = -tvHeliSide * 3.5f;
        }

        // Realistic flyby aerodynamic buffet shake when car rockets close past a static camera!
        float d = Vector3.Distance(tvCamPos, target.position);
        float kmh = car != null ? car.SpeedKmh : 0f;
        Vector3 flybyShake = Vector3.zero;
        if ((tvArchetype == TvArchetype.LowKerb || tvArchetype == TvArchetype.TelephotoCrane) && d < 14f && kmh > 60f)
        {
            float intensity = (1f - d / 14f) * Mathf.Clamp01(kmh / 220f) * 0.085f;
            flybyShake = HandheldDrift(Time.time * 38f, intensity);
        }

        // Camera operator lead/lag tracking
        Vector3 idealLook = target.position + Vector3.up * 0.72f + target.forward * Mathf.Clamp(kmh * 0.012f, 0f, 2.2f);
        tvLookSmooth = Vector3.Lerp(tvLookSmooth, idealLook, 1f - Mathf.Exp(-9.5f * dt));

        transform.position = tvCamPos + flybyShake;
        ApplyLookWithRoll(tvLookSmooth, roll);

        if (cam != null)
        {
            float wantedFov = tvArchetype == TvArchetype.ActionGimbal ? 46f
                            : tvArchetype == TvArchetype.Helicopter ? 36f
                            : tvArchetype == TvArchetype.LowKerb ? Mathf.Clamp(Mathf.Lerp(54f, 26f, Mathf.Clamp01((d - 10f) / 55f)), 24f, 56f)
                            : Mathf.Clamp(Mathf.Lerp(48f, 19f, Mathf.Clamp01((d - 16f) / 75f)), 18f, 50f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantedFov, 1f - Mathf.Exp(-6f * dt));
        }
    }

    // =========================================================================
    // 5. PULSE POST-RACE SLOW-MO FINISH + FESTIVAL VICTORY REEL
    // =========================================================================
    void UpdateVictoryOrbit(float udt)
    {
        victoryTime += udt;

        // Phase 1 (0.0 -> 1.85s): Pulse slow-motion finish-line burst!
        const float slowMoHold = 1.85f;
        const float rampBackDur = 0.65f;
        if (victoryTime < slowMoHold)
        {
            float u = SmoothEase(victoryTime / slowMoHold);
            Time.timeScale = Mathf.Lerp(0.20f, 0.28f, u);
            Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;

            // Ultra-low dramatic front-3/4 whip tracking the car blasting across the line
            Vector3 p0 = finishAnchorPos + finishAnchorFwd * 9.5f + finishAnchorRight * 3.8f + Vector3.up * 0.62f;
            Vector3 p1 = target.position + target.forward * 5.2f + target.right * 4.4f + Vector3.up * 0.95f;
            transform.position = Vector3.Lerp(p0, p1, u) + HandheldDrift(Time.unscaledTime * 1.8f, 0.018f);
            ApplyLookWithRoll(target.position + Vector3.up * 0.72f, Mathf.Lerp(-4.5f, -2.0f, u));
            if (cam != null) cam.fieldOfView = Mathf.Lerp(32f, 42f, u);
            return;
        }
        else if (victoryTime < slowMoHold + rampBackDur)
        {
            float u = SmoothEase((victoryTime - slowMoHold) / rampBackDur);
            Time.timeScale = Mathf.Lerp(0.28f, 1.0f, u);
            Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;
        }
        else if (ownsTimeScale && Time.timeScale < 0.999f)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = savedFixedDelta;
        }

        // Phase 2: Multi-cut Pulse Festival Showcase (frames car left-of-center so right Results Card stays clear!)
        victoryShotTimer += udt;
        if (victoryShotTimer > 5.2f)
        {
            victoryShotTimer = 0f;
            victoryShot = (victoryShot + 1) % 3;
        }

        Vector3 desiredPos;
        float wantedFov;
        float wantedRoll;
        float rightFrameShift;

        if (victoryShot == 0)
        {
            // Sweeping low hero orbit
            orbitAngle += 16f * udt;
            float rad = orbitAngle * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Sin(rad) * 5.4f, 1.35f + Mathf.Sin(Time.unscaledTime * 0.8f) * 0.20f, Mathf.Cos(rad) * 5.4f);
            desiredPos = target.position + offset;
            wantedFov = 38f;
            wantedRoll = 2.2f;
            rightFrameShift = 0.85f;
        }
        else if (victoryShot == 1)
        {
            // Low rear-3/4 swan-neck wing & exhaust glory glide
            float u = SmoothEase(victoryShotTimer / 5.2f);
            Vector3 pA = target.position - target.forward * 4.4f - target.right * 2.4f + Vector3.up * 0.78f;
            Vector3 pB = target.position - target.forward * 3.8f + target.right * 1.9f + Vector3.up * 1.15f;
            desiredPos = Vector3.Lerp(pA, pB, u);
            wantedFov = 34f;
            wantedRoll = -2.4f;
            rightFrameShift = 0.75f;
        }
        else
        {
            // High sweeping Pulse Festival crane orbit
            orbitAngle -= 14f * udt;
            float rad = orbitAngle * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Sin(rad) * 7.2f, 3.6f, Mathf.Cos(rad) * 7.2f);
            desiredPos = target.position + offset;
            wantedFov = 44f;
            wantedRoll = 1.4f;
            rightFrameShift = 0.95f;
        }

        transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-4.5f * udt));
        Vector3 lookTarget = target.position + Vector3.up * 0.72f + transform.right * rightFrameShift;
        ApplyLookWithRoll(lookTarget, wantedRoll);
        if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantedFov, 1f - Mathf.Exp(-3.5f * udt));
    }

    // =========================================================================
    // CINEMA HELPERS
    // =========================================================================
    void ApplyLookWithRoll(Vector3 worldLookTarget, float rollDeg)
    {
        Vector3 dir = worldLookTarget - transform.position;
        if (dir.sqrMagnitude < 1e-6f) return;
        Quaternion baseRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = baseRot * Quaternion.Euler(0f, 0f, rollDeg);
    }

    Vector3 FlatRight(int station)
    {
        Vector3 r = trackPath.right[station];
        r.y = 0f;
        return r.sqrMagnitude > 1e-6f ? r.normalized : Vector3.right;
    }

    static float SmoothEase(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    static Vector3 HandheldDrift(float t, float amp)
    {
        return new Vector3(
            (Mathf.PerlinNoise(t, 1.7f) - 0.5f) * 2f * amp,
            (Mathf.PerlinNoise(4.3f, t) - 0.5f) * 2f * amp,
            (Mathf.PerlinNoise(t * 0.8f, 9.1f) - 0.5f) * 2f * amp);
    }
}
