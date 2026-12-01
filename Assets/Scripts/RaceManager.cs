using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RaceManager : MonoBehaviour
{
    public struct StandingEntry
    {
        public string code;
        public Color color;
        public float progress;
        public bool isPlayer;
        public Transform transform;
    }

    public CarController playerCar;
    public HUD hud;
    public int totalLaps = 3;
    public Text lapCountText;

    [Header("Main Menu & Cinematics")]
    public bool showMainMenuOnStart = true;
    public bool startDirectlyInShowroom = false;
    public bool enableCountdown = true;
    public bool enableIntroCinematic = true;
    public float lightStepSeconds = 0.85f;
    public float minLightsOutDelay = 0.45f;
    public float maxLightsOutDelay = 0.95f;

    [Header("AI Racing Field")]
    public bool spawnAIRivals = true;
    [Range(0, 7)] public int aiCount = 5;

    private static bool openGarageOnNextLoad = false;
    private static bool autoStartRaceOnNextLoad = false;
    private static bool pendingGrandPrixMode = true;
    private static int selectedTrackIndex = 0;

    static readonly (string sceneName, string displayName)[] SelectableTracks =
    {
        ("SampleScene", "GRAND PRIX CIRCUIT"),
        ("CliffStuntScene", "PULSE RIDGE"),
        ("PulseCityScene", "PULSE CITY"),
        ("WorldTourScene", "WORLD TOUR"),
    };

    private int crossings = 0;   // start/finish gate crossings this session
    private bool raceStarted = false;
    private bool raceFinished = false;
    private bool countdownActive = false;
    private bool inTitleScreen = false;
    private bool inMainMenu = false;
    private float raceStartTime = 0f;
    private float savedAudioVolume = 0.85f;
    private Coroutine countdownRoutine;

    private TrackPath trackPath;
    private CinematicCamera cinematicCam;
    private ShowroomStudio showroomStudio;
    private CarColorCustomizer playerCustomizer;
    private MainMenuUI mainMenu;
    private int attractStation = -1;
    private readonly List<AIRacer> spawnedAI = new List<AIRacer>();
    private readonly List<StandingEntry> standings = new List<StandingEntry>();
    private int playerStation = -1;
    private int playerCompletedLaps = 0;
    private int playerPrevAhead = -1;

    private AudioSource sfxSource;
    private AudioClip beepClip;
    private AudioClip goClip;
    private AudioClip finishClip;
    private float postRaceTime = 0f;
    private float victoryStuckTimer = 0f;

    static readonly (string code, Color color, float skill, float lane)[] RivalPresets =
    {
        ("KAI", new Color(0.10f, 0.24f, 0.62f), 0.96f, -1.8f), // Pulse Cobalt
        ("REX", new Color(0.86f, 0.08f, 0.10f), 0.94f,  1.8f), // Pulse Crimson
        ("ZED", new Color(0.96f, 0.46f, 0.06f), 0.92f, -1.4f), // Ignition Orange
        ("VEX", new Color(0.76f, 0.80f, 0.84f), 0.90f,  1.4f), // Liquid Titanium
        ("LUX", new Color(0.06f, 0.44f, 0.32f), 0.88f, -0.8f), // Viper Emerald
        ("JAX", new Color(0.98f, 0.78f, 0.12f), 0.86f,  0.8f), // Solar Yellow
        ("NYX", new Color(0.14f, 0.60f, 0.92f), 0.84f,  0.0f), // Neon Cyan
    };

    void Awake()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.spatialBlend = 0f;
        sfxSource.playOnAwake = false;
        beepClip = MakeToneClip("PulseBeep", 660f, 0.14f, 0.40f);
        goClip = MakeToneClip("PulseGo", 1320f, 0.32f, 0.50f);
        finishClip = MakeFinishChordClip("PulseFinish");
    }

    void Start()
    {
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();
        if (playerCar == null) playerCar = Object.FindAnyObjectByType<CarController>();
        trackPath = Object.FindAnyObjectByType<TrackPath>();
        EnsureCinematicCamera();

        if (playerCar != null)
        {
            playerCustomizer = playerCar.GetComponent<CarColorCustomizer>();
            if (playerCustomizer == null) playerCustomizer = playerCar.gameObject.AddComponent<CarColorCustomizer>();
            playerCustomizer.LoadSavedAndApply();
        }

        bool isTestMode = playerCar != null && playerCar.overrideInputs;
        if (autoStartRaceOnNextLoad && !isTestMode)
        {
            autoStartRaceOnNextLoad = false;
            spawnAIRivals = pendingGrandPrixMode;
            BeginSession();
        }
        else if (showMainMenuOnStart && !isTestMode && hud != null)
        {
            EnsureMainMenu();
            if (openGarageOnNextLoad || startDirectlyInShowroom)
            {
                openGarageOnNextLoad = false;
                EnterMainMenu();
            }
            else
            {
                EnterTitleScreen();
            }
        }
        else
        {
            BeginSession();
        }
    }

    void EnsureCinematicCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        cinematicCam = cam.GetComponent<CinematicCamera>();
        if (cinematicCam == null) cinematicCam = cam.gameObject.AddComponent<CinematicCamera>();
        cinematicCam.followCam = cam.GetComponent<FollowCamera>();
        cinematicCam.target = playerCar != null ? playerCar.transform : null;
        cinematicCam.trackPath = trackPath;
        cinematicCam.hud = hud;

        var pp = GetComponent<PostProcessDirector>();
        if (pp == null) pp = gameObject.AddComponent<PostProcessDirector>();
        pp.car = playerCar;
        pp.cinematicCam = cinematicCam;

        var rl = GetComponent<DynamicRacingLine>();
        if (rl == null) rl = gameObject.AddComponent<DynamicRacingLine>();
        rl.car = playerCar;
        rl.path = trackPath;
        rl.hud = hud;

        var nitro = GetComponent<NitroSystem>();
        if (nitro == null) nitro = gameObject.AddComponent<NitroSystem>();
        nitro.car = playerCar;
        nitro.path = trackPath;
        nitro.hud = hud;

        if (playerCar != null)
        {
            var kd = playerCar.GetComponent<KnockdownSystem>();
            if (kd == null) kd = playerCar.gameObject.AddComponent<KnockdownSystem>();
            kd.car = playerCar;
            kd.nitroSystem = nitro;
            kd.followCam = cinematicCam != null ? cinematicCam.followCam : null;
            kd.hud = hud;
            kd.path = trackPath;

            var stunt = playerCar.GetComponent<StuntSystem>();
            if (stunt == null) stunt = playerCar.gameObject.AddComponent<StuntSystem>();
            stunt.car = playerCar;
            stunt.nitroSystem = nitro;
            stunt.followCam = cinematicCam != null ? cinematicCam.followCam : null;
            stunt.hud = hud;
            stunt.path = trackPath;
        }

        var life = GetComponent<TrackLifeDirector>();
        if (life == null) life = gameObject.AddComponent<TrackLifeDirector>();
        life.car = playerCar;
        life.path = trackPath;
        life.hud = hud;

        var photo = GetComponent<PulsePhotoMode>();
        if (photo == null) photo = gameObject.AddComponent<PulsePhotoMode>();
        photo.hud = hud;
    }

    void EnsureMainMenu()
    {
        if (showroomStudio == null)
            showroomStudio = GetComponent<ShowroomStudio>() ?? gameObject.AddComponent<ShowroomStudio>();
        if (mainMenu != null || hud == null) return;
        mainMenu = hud.GetComponent<MainMenuUI>();
        if (mainMenu == null) mainMenu = hud.gameObject.AddComponent<MainMenuUI>();
        selectedTrackIndex = Mathf.Clamp(selectedTrackIndex, 0, SelectableTracks.Length - 1);
        string selectedTrackName = SelectableTracks[selectedTrackIndex].displayName;
        mainMenu.Initialize(playerCustomizer, hud.UiFont, hud.PillSprite, hud.CircleSprite, selectedTrackName);
        mainMenu.OnTitleContinueClicked = () =>
        {
            string activeScene = SceneManager.GetActiveScene().name;
            if (activeScene != "ShowroomScene" && Application.CanStreamedLevelBeLoaded("ShowroomScene"))
            {
                openGarageOnNextLoad = true;
                if (hud != null) hud.PlayScreenFade(() => SceneManager.LoadScene("ShowroomScene"));
                else SceneManager.LoadScene("ShowroomScene");
            }
            else
            {
                if (hud != null) hud.PlayScreenFade(() => EnterMainMenu());
                else EnterMainMenu();
            }
        };
        mainMenu.OnSwitchTrackClicked = CycleSelectedTrack;
        mainMenu.OnStartRaceClicked = (grandPrix) =>
        {
            spawnAIRivals = grandPrix;
            pendingGrandPrixMode = grandPrix;
            string targetScene = SelectableTracks[selectedTrackIndex].sceneName;
            string activeScene = SceneManager.GetActiveScene().name;
            if (activeScene != targetScene && Application.CanStreamedLevelBeLoaded(targetScene))
            {
                autoStartRaceOnNextLoad = true;
                if (hud != null) hud.PlayScreenFade(() => SceneManager.LoadScene(targetScene));
                else SceneManager.LoadScene(targetScene);
            }
            else
            {
                if (hud != null) hud.PlayScreenFade(() => ExitMainMenuAndStart());
                else ExitMainMenuAndStart();
            }
        };
    }

    public void EnterTitleScreen()
    {
        if (countdownRoutine != null) { StopCoroutine(countdownRoutine); countdownRoutine = null; }
        inTitleScreen = true;
        inMainMenu = false;
        countdownActive = false;
        raceStarted = false;
        raceFinished = false;
        if (showroomStudio != null) showroomStudio.Exit();

        for (int i = 0; i < spawnedAI.Count; i++)
            if (spawnedAI[i] != null) spawnedAI[i].gameObject.SetActive(false);

        if (playerCar != null)
        {
            playerCar.launchHold = false;
            playerCar.Respawn();
            playerCar.attractMode = true;
            if (trackPath != null && trackPath.Count > 20)
            {
                // Start rolling smoothly down the main straight for instant attract-mode action
                attractStation = trackPath.Closest(playerCar.transform.position);
                var rb = playerCar.GetComponent<Rigidbody>();
                if (rb != null) rb.linearVelocity = playerCar.transform.forward * 28f;
            }
            var va = playerCar.GetComponent<VehicleAudio>();
            if (va != null)
            {
                if (va.masterVolume > 0.25f) savedAudioVolume = va.masterVolume;
                va.masterVolume = 0.36f;
            }
        }

        if (hud != null)
        {
            hud.HideCountdown();
            hud.HideFinishOverlay();
            hud.SetHudVisible(false);
        }
        EnsureMainMenu();
        if (mainMenu != null) mainMenu.ShowTitleScreen();
        if (cinematicCam != null) cinematicCam.StartTitleAttract();
        PulseMusicManager.Instance.SetDuck(1f, 4f);
        PulseMusicManager.Instance.PlayTrack("Music/Showroom_Loop", targetVolume: 0.46f, fadeSeconds: 1.8f, loop: true);
    }

    public void EnterMainMenu()
    {
        if (countdownRoutine != null) { StopCoroutine(countdownRoutine); countdownRoutine = null; }
        inTitleScreen = false;
        inMainMenu = true;
        countdownActive = false;
        raceStarted = false;
        raceFinished = false;

        for (int i = 0; i < spawnedAI.Count; i++)
            if (spawnedAI[i] != null) spawnedAI[i].gameObject.SetActive(false);

        EnsureMainMenu();
        if (playerCar != null)
        {
            playerCar.attractMode = false;
            playerCar.launchHold = true;
            playerCar.Respawn();
            if (showroomStudio != null) showroomStudio.Enter(playerCar);
            var va = playerCar.GetComponent<VehicleAudio>();
            if (va != null)
            {
                if (va.masterVolume > 0.25f) savedAudioVolume = va.masterVolume;
                va.masterVolume = 0.14f;
            }
        }

        if (hud != null)
        {
            hud.HideCountdown();
            hud.HideFinishOverlay();
            hud.SetHudVisible(false);
        }
        if (mainMenu != null) mainMenu.Show();
        if (cinematicCam != null) cinematicCam.StartShowroomOrbit();
        PulseMusicManager.Instance.SetDuck(1f, 4f);
        PulseMusicManager.Instance.PlayTrack("Music/Showroom_Loop", targetVolume: 0.48f, fadeSeconds: 1.8f, loop: true);
    }

    void CycleSelectedTrack()
    {
        for (int step = 1; step <= SelectableTracks.Length; step++)
        {
            int nextIdx = (selectedTrackIndex + step) % SelectableTracks.Length;
            string candidate = SelectableTracks[nextIdx].sceneName;
            if (Application.CanStreamedLevelBeLoaded(candidate))
            {
                selectedTrackIndex = nextIdx;
                if (mainMenu != null)
                    mainMenu.SetTrackButtonMessage($"MAP:  {SelectableTracks[selectedTrackIndex].displayName}  ▸");
                return;
            }
        }

        selectedTrackIndex = (selectedTrackIndex + 1) % SelectableTracks.Length;
        if (mainMenu != null)
            mainMenu.SetTrackButtonMessage($"MAP:  {SelectableTracks[selectedTrackIndex].displayName}  ▸");
    }

    void ExitMainMenuAndStart()
    {
        inTitleScreen = false;
        inMainMenu = false;
        if (showroomStudio != null) showroomStudio.Exit();
        if (mainMenu != null) mainMenu.Hide();
        if (hud != null) hud.SetHudVisible(true);
        if (playerCar != null)
        {
            playerCar.attractMode = false;
            var va = playerCar.GetComponent<VehicleAudio>();
            if (va != null) va.masterVolume = savedAudioVolume;
        }
        BeginSession();
    }

    public void BeginSession()
    {
        if (countdownRoutine != null) { StopCoroutine(countdownRoutine); countdownRoutine = null; }

        crossings = 0;
        raceFinished = false;
        raceStarted = false;
        countdownActive = false;
        playerCompletedLaps = 0;
        playerPrevAhead = -1;
        var nitro = GetComponent<NitroSystem>();
        if (nitro != null) nitro.ResetForRace();
        if (playerCar != null)
        {
            var kd = playerCar.GetComponent<KnockdownSystem>();
            if (kd != null) kd.ResetForRace();
            var stunt = playerCar.GetComponent<StuntSystem>();
            if (stunt != null) stunt.ResetForRace();
        }

        bool isTestMode = playerCar != null && playerCar.overrideInputs;

        victoryStuckTimer = 0f;
        if (playerCar != null)
        {
            playerCar.attractMode = false;
            playerCar.launchHold = false;
            playerCar.Respawn();
        }

        if (spawnAIRivals && !isTestMode && trackPath != null && trackPath.Count > 30 && playerCar != null)
        {
            SetupStartingGridWithAI();
        }
        else
        {
            for (int i = 0; i < spawnedAI.Count; i++)
                if (spawnedAI[i] != null) spawnedAI[i].gameObject.SetActive(false);
        }

        if (hud != null)
        {
            hud.SetHudVisible(true);
            hud.SetLapInfo(1, totalLaps);
            hud.HideFinishOverlay();
            hud.ResetLapTimer();
        }
        UpdateLapText("LAP 1/" + totalLaps);

        if (!isTestMode)
        {
            // Smoothly crossfade from Showroom music into high-energy Race music
            PulseMusicManager.Instance.PlayTrack("Music/Race_Music", targetVolume: 0.50f, fadeSeconds: 1.8f, loop: true);
            PulseMusicManager.Instance.SetDuck(enableCountdown ? 0.58f : 1.0f, 3.5f);
        }

        bool shouldCountdown = enableCountdown && playerCar != null && !isTestMode;
        if (shouldCountdown)
        {
            countdownRoutine = StartCoroutine(RunPulseCountdown());
        }
        else
        {
            raceStarted = true;
            raceStartTime = Time.time;
            if (cinematicCam != null) cinematicCam.EndCinematicToDrive();
            if (hud != null)
            {
                hud.HideCountdown();
                hud.StartLap();
            }
        }
    }

    void SetupStartingGridWithAI()
    {
        int count = Mathf.Clamp(aiCount, 0, RivalPresets.Length);
        int playerSlot = count; // Player starts P6 for an exciting Turn 1 charge

        PlaceCarOnGridSlot(playerCar, playerSlot);

        while (spawnedAI.Count < count)
        {
            int idx = spawnedAI.Count;
            var preset = RivalPresets[idx];
            var clone = Instantiate(playerCar.gameObject);
            clone.name = $"AI_{preset.code}";

            foreach (var va in clone.GetComponentsInChildren<VehicleAudio>(true)) DestroyImmediate(va);
            foreach (var src in clone.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(src);

            var aiCar = clone.GetComponent<CarController>();
            aiCar.overrideInputs = true;
            aiCar.launchHold = false;

            var ai = clone.AddComponent<AIRacer>();
            ai.driverCode = preset.code;
            ai.teamColor = preset.color;
            ai.car = aiCar;
            ai.path = trackPath;
            ai.skill = preset.skill;
            ai.preferredLane = preset.lane;

            var aiCustom = clone.GetComponent<CarColorCustomizer>();
            if (aiCustom == null) aiCustom = clone.AddComponent<CarColorCustomizer>();
            aiCustom.ApplyCustomTeamColor(preset.color, new Color(0.18f, 0.20f, 0.24f), preset.color);
            spawnedAI.Add(ai);
        }

        for (int i = 0; i < spawnedAI.Count; i++)
        {
            var ai = spawnedAI[i];
            if (ai == null || ai.car == null) continue;
            ai.gameObject.SetActive(true);
            int station = PlaceCarOnGridSlot(ai.car, i);
            ai.ResetProgress(station);
        }
    }

    int PlaceCarOnGridSlot(CarController car, int slot)
    {
        int backStations = 8 + slot * 4;
        int station = trackPath.Wrap(trackPath.startIndex - backStations);
        float lat = (slot % 2 == 0) ? -2.6f : 2.6f;

        Vector3 pos = trackPath.center[station] + trackPath.right[station] * lat + Vector3.up * 0.45f;
        Quaternion rot = Quaternion.LookRotation(trackPath.Tangent(station), Vector3.up);

        var rb = car.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = pos;
            rb.rotation = rot;
        }
        car.transform.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();

        if (car == playerCar && car.spawnPoint != null)
            car.spawnPoint.SetPositionAndRotation(pos, rot);

        return station;
    }

    void SetAllLaunchHold(bool hold)
    {
        if (playerCar != null) playerCar.launchHold = hold;
        for (int i = 0; i < spawnedAI.Count; i++)
            if (spawnedAI[i] != null && spawnedAI[i].car != null && spawnedAI[i].gameObject.activeInHierarchy)
                spawnedAI[i].car.launchHold = hold;
    }

    IEnumerator RunPulseCountdown()
    {
        countdownActive = true;
        SetAllLaunchHold(true);

        if (enableIntroCinematic && cinematicCam != null)
            cinematicCam.StartGridIntro(0.55f + 5f * lightStepSeconds);

        if (hud != null) hud.ShowCountdown(0, "FORMATION GRID");
        yield return new WaitForSeconds(0.55f);

        for (int light = 1; light <= 5; light++)
        {
            if (playerCar != null && playerCar.overrideInputs) { AbortCountdownToGo(); yield break; }
            if (hud != null) hud.ShowCountdown(light, light == 5 ? "HOLD..." : "READY");
            if (sfxSource != null && beepClip != null) sfxSource.PlayOneShot(beepClip);
            yield return new WaitForSeconds(lightStepSeconds);
        }

        float hold = Random.Range(minLightsOutDelay, maxLightsOutDelay);
        yield return new WaitForSeconds(hold);

        AbortCountdownToGo();
        PulseMusicManager.Instance.SetDuck(1.0f, 5f);
        if (hud != null) hud.FlashLightsOut();
        if (sfxSource != null && goClip != null) sfxSource.PlayOneShot(goClip);
    }

    void AbortCountdownToGo()
    {
        countdownActive = false;
        countdownRoutine = null;
        SetAllLaunchHold(false);
        raceStarted = true;
        raceStartTime = Time.time;
        if (cinematicCam != null && cinematicCam.IsCinematicActive)
            cinematicCam.EndCinematicToDrive();
        if (hud != null) hud.StartLap();
    }

    void FixedUpdate()
    {
        if (inMainMenu || playerCar == null || playerCar.overrideInputs || trackPath == null || trackPath.Count < 10) return;
        if (inTitleScreen || raceFinished)
            StepAttractAutopilot(isVictoryReplay: raceFinished);
    }

    void StepAttractAutopilot(bool isVictoryReplay)
    {
        var rb = playerCar.GetComponent<Rigidbody>();
        if (rb == null) return;
        Vector3 pos = rb.position;
        attractStation = trackPath.Closest(pos, attractStation);
        float v = rb.linearVelocity.magnitude;

        // Rubber-banded cruise speed: keeps victory replay flowing smoothly with AI pack & zero wall hits
        float baseStraightKmh = isVictoryReplay ? 205f : 235f;
        if (isVictoryReplay && spawnedAI.Count > 0)
        {
            float nearestDelta = float.MaxValue;
            float bestGap = 0f;
            for (int i = 0; i < spawnedAI.Count; i++)
            {
                var ai = spawnedAI[i];
                if (ai == null || !ai.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(pos, ai.transform.position);
                if (d < nearestDelta)
                {
                    nearestDelta = d;
                    bestGap = Vector3.Dot(ai.transform.position - pos, trackPath.Tangent(attractStation));
                }
            }
            if (nearestDelta < 180f)
                baseStraightKmh = Mathf.Clamp(baseStraightKmh + bestGap * 0.45f, 155f, 235f);
        }

        float cornerG = isVictoryReplay ? 0.80f : 0.90f;
        float brakeG = isVictoryReplay ? 0.78f : 0.85f;
        float targetSpeed = baseStraightKmh / 3.6f;
        int horizon = Mathf.CeilToInt(220f / trackPath.spacing);
        for (int k = 0; k <= horizon; k++)
        {
            float kappa = Mathf.Abs(trackPath.curvature[trackPath.Wrap(attractStation + k)]);
            if (kappa < 1e-4f) continue;
            float corner = Mathf.Sqrt(cornerG * 9.81f / kappa);
            float allowed = Mathf.Sqrt(corner * corner + 2f * brakeG * 9.81f * k * trackPath.spacing);
            if (allowed < targetSpeed) targetSpeed = allowed;
        }

        // Rubber-band lateral corridor guard so victory laps stay spotless on tight city & cliff corners
        Vector3 toCar = pos - trackPath.center[attractStation];
        float latOffset = Vector3.Dot(toCar, trackPath.right[attractStation]);
        float maxLat = Mathf.Max(1.4f, trackPath.halfWidth - (isVictoryReplay ? 2.6f : 2.2f));
        float apex = Mathf.Clamp(trackPath.curvature[attractStation] * (isVictoryReplay ? 180f : 240f), -maxLat * 0.65f, maxLat * 0.65f);
        if (isVictoryReplay && Mathf.Abs(latOffset) > maxLat * 0.75f)
            apex = -Mathf.Sign(latOffset) * (maxLat * 0.35f);

        float lookDist = Mathf.Clamp(8f + 0.50f * v, 9f, 38f);
        int aimIdx = trackPath.Wrap(attractStation + Mathf.RoundToInt(lookDist / trackPath.spacing));
        Vector3 aim = trackPath.center[aimIdx] + trackPath.right[aimIdx] * apex;
        Vector3 local = playerCar.transform.InverseTransformPoint(aim);
        float alpha = Mathf.Atan2(local.x, Mathf.Max(0.5f, local.z));
        float steerDeg = Mathf.Atan(2f * playerCar.wheelbase * Mathf.Sin(alpha) / lookDist) * Mathf.Rad2Deg;

        playerCar.attractSteer = Mathf.Clamp(steerDeg / Mathf.Max(1f, playerCar.MaxSteerAt(v * 3.6f)), -1f, 1f);
        float err = targetSpeed - v;
        playerCar.attractAccel = err > -0.3f ? Mathf.Clamp01(0.28f + err * 0.36f) : 0f;
        playerCar.attractBrake = err < -0.8f ? Mathf.Clamp01(-err * 0.28f) : 0f;

        if (isVictoryReplay)
        {
            // Gentle lateral rubber-band pull if pushed wide near a barrier
            if (Mathf.Abs(latOffset) > maxLat)
            {
                float excess = Mathf.Abs(latOffset) - maxLat;
                rb.AddForce(-trackPath.right[attractStation] * (Mathf.Sign(latOffset) * excess * 2600f), ForceMode.Force);
            }

            // Auto-recover if the car somehow got spun or stalled across the finish line
            if (v < 3.5f) victoryStuckTimer += Time.fixedDeltaTime;
            else victoryStuckTimer = 0f;
            if (victoryStuckTimer > 2.0f)
            {
                victoryStuckTimer = 0f;
                Vector3 fwd = trackPath.Tangent(attractStation);
                Vector3 spot = trackPath.center[attractStation] + Vector3.up * 0.45f;
                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
                rb.position = spot;
                rb.rotation = rot;
                rb.linearVelocity = fwd * 22f;
                rb.angularVelocity = Vector3.zero;
                playerCar.transform.SetPositionAndRotation(spot, rot);
                Physics.SyncTransforms();
            }
        }
    }

    void Update()
    {
        if (inTitleScreen || inMainMenu)
        {
            if (playerCar != null && playerCar.overrideInputs) ExitMainMenuAndStart();
            return;
        }

        if (countdownActive && playerCar != null && playerCar.overrideInputs)
        {
            if (countdownRoutine != null) StopCoroutine(countdownRoutine);
            AbortCountdownToGo();
            if (hud != null) hud.HideCountdown();
            return;
        }

        UpdateLiveStandings();

        if (raceFinished && playerCar != null && !playerCar.overrideInputs)
            postRaceTime += Time.unscaledDeltaTime;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame && !countdownActive && showMainMenuOnStart
                && playerCar != null && !playerCar.overrideInputs)
            {
                string activeScene = SceneManager.GetActiveScene().name;
                if (activeScene != "ShowroomScene" && Application.CanStreamedLevelBeLoaded("ShowroomScene"))
                {
                    openGarageOnNextLoad = true;
                    if (hud != null) hud.PlayScreenFade(() => SceneManager.LoadScene("ShowroomScene"));
                    else SceneManager.LoadScene("ShowroomScene");
                }
                else
                {
                    EnterMainMenu();
                }
                return;
            }
            if (playerCar != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                if (raceFinished)
                    BeginSession();
                else if (!countdownActive)
                    playerCar.Respawn();
            }
        }
    }

    void UpdateLiveStandings()
    {
        if (trackPath == null || trackPath.Count < 3 || playerCar == null || hud == null) return;

        playerStation = trackPath.Closest(playerCar.transform.position, playerStation);
        int ahead = trackPath.Wrap(playerStation - trackPath.startIndex);
        if (playerPrevAhead > trackPath.Count * 0.65f && ahead < trackPath.Count * 0.25f)
            playerCompletedLaps++;
        playerPrevAhead = ahead;
        float playerProg = playerCompletedLaps * trackPath.length + ahead * trackPath.spacing;

        standings.Clear();
        standings.Add(new StandingEntry
        {
            code = "YOU",
            color = playerCustomizer != null ? playerCustomizer.CurrentBodyColor : new Color(1.00f, 0.78f, 0.18f),
            progress = playerProg,
            isPlayer = true,
            transform = playerCar.transform
        });

        for (int i = 0; i < spawnedAI.Count; i++)
        {
            var ai = spawnedAI[i];
            if (ai == null || !ai.gameObject.activeInHierarchy) continue;
            standings.Add(new StandingEntry
            {
                code = ai.driverCode,
                color = ai.teamColor,
                progress = ai.RaceProgress,
                isPlayer = false,
                transform = ai.transform
            });
        }

        standings.Sort((a, b) => b.progress.CompareTo(a.progress));
        hud.UpdateStandings(standings);
    }

    void UpdateLapText(string s)
    {
        if (lapCountText != null) lapCountText.text = s;
    }

    public void OnCarCrossedLine(Collider other) => OnCarCrossedLine(other, transform.forward);

    public void OnCarCrossedLine(Collider other, Vector3 gateForward)
    {
        if (!raceStarted || raceFinished || playerCar == null) return;
        if (!other.transform.IsChildOf(playerCar.transform)) return;

        var rb = other.attachedRigidbody;
        Vector3 vel = rb != null ? rb.linearVelocity : playerCar.transform.forward;
        if (Vector3.Dot(vel, gateForward) <= 0f) return;

        OnCheckpointPassed();
    }

    public void OnCheckpointPassed()
    {
        crossings++;
        if (crossings == 1)
        {
            if (hud != null)
            {
                hud.StartLap();
                hud.SetLapInfo(1, totalLaps);
            }
            UpdateLapText("LAP 1/" + totalLaps);
            return;
        }

        int completedLap = crossings - 1;
        if (hud != null) hud.FinishLap(completedLap);
        if (completedLap >= totalLaps)
        {
            raceFinished = true;
            postRaceTime = 0f;
            victoryStuckTimer = 0f;
            float totalTime = Time.time - raceStartTime;
            int finishPos = 1;
            for (int i = 0; i < standings.Count; i++)
                if (standings[i].isPlayer) { finishPos = i + 1; break; }
            if (hud != null)
            {
                hud.StopLap();
                hud.ShowFinishOverlay(totalTime, finishPos, standings);
            }
            PulseMusicManager.Instance.SetDuck(0.68f, 2.5f);
            if (sfxSource != null && finishClip != null)
                sfxSource.PlayOneShot(finishClip);
            if (!playerCar.overrideInputs)
            {
                playerCar.attractMode = true;
                if (trackPath != null && trackPath.Count > 10)
                    attractStation = trackPath.Closest(playerCar.transform.position);
                if (cinematicCam != null) cinematicCam.StartVictoryOrbit();
            }
            UpdateLapText("FINISH!");
            Debug.Log("Race finished! " + completedLap + " laps completed.");
        }
        else
        {
            int nextLap = completedLap + 1;
            if (hud != null) hud.SetLapInfo(nextLap, totalLaps);
            UpdateLapText("LAP " + nextLap + "/" + totalLaps);
        }
    }

    public int GetCurrentLap()
    {
        if (crossings == 0) return 1;
        if (raceFinished) return totalLaps;
        return Mathf.Min(crossings, totalLaps);
    }

    static AudioClip MakeToneClip(string name, float freqHz, float duration, float amp)
    {
        int sr = 44100;
        int n = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Min(1f, t / 0.008f) * Mathf.Clamp01((duration - t) / 0.035f);
            float wave = Mathf.Sin(2f * Mathf.PI * freqHz * t) * 0.78f
                       + Mathf.Sin(2f * Mathf.PI * freqHz * 2f * t) * 0.16f;
            data[i] = wave * env * amp;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeFinishChordClip(string name)
    {
        int sr = 44100;
        float dur = 1.15f;
        int n = Mathf.RoundToInt(sr * dur);
        var data = new float[n];
        // Warm Pulse shimmering major-9th finish chord (C5, E5, G5, B5, D6)
        float[] freqs = { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-2.8f * t);
            float s = 0f;
            for (int f = 0; f < freqs.Length; f++)
                s += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * (1f / (1f + f * 0.25f));
            data[i] = s * env * 0.24f;
        }
        var clip = AudioClip.Create(name, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
