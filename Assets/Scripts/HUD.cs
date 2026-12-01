using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Broadcast-grade Pulse Motorsport HUD, Live Leaderboard, Minimap, Cinematics Letterbox & 5-Light Start Gantry.
public class HUD : MonoBehaviour
{
    public CarController car;
    public Text speedText;
    public Text lapTimeText;
    public Text bestLapText;

    [Header("Legacy / Optional References")]
    public Text gearText;
    public Image rpmBar;
    public Image rpmBarBg;
    public Image rpmRedlineMarker;

    private float lapStart = 0f;
    private float bestLap = float.MaxValue;
    private bool lapRunning = false;
    private int currentLap = 1;
    private int totalLaps = 3;

    // --- Pulse HUD Elements ---
    private GameObject hudRootObj;
    private Font uiFont;
    private Font displayFont;
    private Sprite pillSprite;
    private Sprite circleSprite;

    public Font UiFont => uiFont;
    public Font DisplayFont => displayFont != null ? displayFont : uiFont;
    public Sprite PillSprite => pillSprite;
    public Sprite CircleSprite => circleSprite;

    public bool IsHudVisible => hudRootObj != null && hudRootObj.activeSelf;

    public void SetHudVisible(bool visible)
    {
        if (hudRootObj != null) hudRootObj.SetActive(visible);
    }

    // Cinematic letterbox bars
    private RectTransform letterboxTop;
    private RectTransform letterboxBottom;
    private float letterboxTarget = 0f;
    private float letterboxCurrent = 0f;

    // Torche Torso Twin-Dial Motorsport Instrument Cluster (bottom-center)
    private Text hudSpeedText;
    private Text hudRpmText;
    private Text hudGearText;
    private Image hudGearBg;
    private Image tachArcFill;
    private RectTransform tachNeedlePivot;
    private RectTransform speedNeedlePivot;
    private Text hudOdometerText;
    private float odometerKm = 0f;
    private Image[] shiftLeds;
    private Image throttleFill;
    private Image brakeFill;
    private Image absPill, tcsPill, escPill;
    private Text absTxt, tcsTxt, escTxt;
    private float smoothDisplayRpm = 900f;
    private float smoothDisplayKmh = 0f;

    // Timing & position header (top-left + top-center)
    private Text hudPosBadgeText;
    private Text hudPosTotalText;
    private Text hudLapBadgeText;
    private Text hudCurrentLapText;
    private Text hudBestLapText;
    private Text hudLastLapToast;
    private float toastTimer = 0f;

    // Live best-lap ghost delta (128-bin track split tracker)
    private const int SplitBins = 128;
    private readonly float[] currLapSplits = new float[SplitBins];
    private readonly float[] bestLapSplits = new float[SplitBins];
    private bool hasBestSplits = false;
    private Image deltaPillBg;
    private Text deltaPillTxt;
    private int deltaLastStation = -1;

    // 3D screen-projected AI driver tags
    private RectTransform aiTagLayer;
    private readonly List<(RectTransform root, Image stripe, Text label)> aiTags = new List<(RectTransform, Image, Text)>();

    // Live Pulse Leaderboard (left side beneath Timing Tower)
    private GameObject leaderboardCard;
    private readonly List<(Image bg, Image stripe, Text posTxt, Text codeTxt)> lbRows = new List<(Image, Image, Text, Text)>();

    // Camera mode toast + subtle controls hint (bottom-left)
    private Text cameraToastText;
    private float cameraToastTimer = 0f;

    // Nitrous HUD bar, screen-edge glow, kinetic action callouts & gear-pop animations
    private Image nitroFill;
    private Image nitroEdgeL, nitroEdgeR;
    private Image speedLinesImg;
    private RectTransform actionToastCard;
    private Image actionToastAccent;
    private Text actionToastText;
    private CanvasGroup actionToastGroup;
    private float actionToastTimer = 0f;
    private float actionToastElapsed = 0f;
    private int lastHudGear = 1;
    private float gearPopScale = 1f;

    // Pulse 5-lights countdown (top-center)
    private GameObject countdownRoot;
    private Image[] startLights;
    private Image[] startLightGlows;
    private Text countdownLabel;
    private float lightsOutHideTimer = -1f;

    // Live track minimap (top-right)
    private TrackPath trackPath;
    private RectTransform minimapCard;
    private RectTransform minimapCarDot;
    private readonly List<Image> minimapAiDots = new List<Image>();
    private Vector2 mapMin, mapMax;
    private float mapSize = 154f;
    private float mapPad = 14f;

    // Pulse post-race celebration (flash + slam banner + sliding results card)
    private Image finishFlashImg;
    private GameObject finishBannerRoot;
    private RectTransform finishBannerRect;
    private Text finishBannerPosText;
    private Text finishBannerSubText;
    private Image finishBannerBar;
    private GameObject finishRoot;
    private RectTransform finishCardRect;
    private Image finishCardTopBar;
    private Text finishPosText;
    private Text finishSummaryText;
    private Text finishTelemetryText;
    private readonly List<(Image bg, Image stripe, Text posTxt, Text codeTxt, Text gapTxt)> finishRows = new List<(Image, Image, Text, Text, Text)>();
    private bool finishAnimActive = false;
    private float finishAnimTimer = 0f;
    private float raceTopSpeedKmh = 0f;
    private float raceSpeedAccum = 0f;
    private float raceSpeedTime = 0f;
    private float finishTopSpeed = 0f;
    private float finishAvgSpeed = 0f;

    // Smooth full-screen cinematic fade transition curtain
    private Image screenFadeImg;
    private float screenFadeAlpha = 1f;
    private float screenFadePhase = 0f;
    private System.Action pendingFadeCallback;

    // Motorsport palette
    static readonly Color BgDark = new Color(0.05f, 0.06f, 0.09f, 0.58f);
    static readonly Color BgCard = new Color(0.08f, 0.10f, 0.14f, 0.72f);
    static readonly Color PulseRed = new Color(0.90f, 0.10f, 0.10f, 1f);
    static readonly Color PulsePurple = new Color(0.76f, 0.30f, 0.96f, 1f);
    static readonly Color PulseGreen = new Color(0.16f, 0.88f, 0.42f, 1f);
    static readonly Color PulseAmber = new Color(1.00f, 0.78f, 0.18f, 1f);
    static readonly Color PulseCyan = new Color(0.20f, 0.78f, 1.00f, 1f);
    static readonly Color TextDim = new Color(0.64f, 0.68f, 0.76f, 0.92f);
    static readonly Color TextBright = new Color(0.97f, 0.98f, 1.00f, 1f);
    static readonly Color LedOff = new Color(0.16f, 0.18f, 0.23f, 0.85f);

    void Awake()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        // Cross-platform safe motorsport typography (guaranteed embedded fallback on Windows/CrossOver)
        displayFont = PulseFonts.GetDisplayFont();
        uiFont = PulseFonts.GetUiFont();
        pillSprite = CreateRoundedRectSprite(64, 64, 14);
        circleSprite = CreateCircleSprite(64);
        BuildModernHud();
    }

    void Start()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        if (trackPath == null)
        {
            trackPath = Object.FindAnyObjectByType<TrackPath>();
            if (trackPath != null && trackPath.Count > 2) BuildMinimap();
        }
    }

    void BuildModernHud()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            var child = transform.GetChild(i);
            if (child.name == "SpeedPanel" || child.name == "TimePanel" || child.name == "GearChip"
                || child.name == "LapPanel" || child.name == "ControlsPanel")
            {
                child.gameObject.SetActive(false);
            }
        }

        var oldRoot = transform.Find("Pulse_HUD_Root");
        if (oldRoot != null) Destroy(oldRoot.gameObject);

        var root = MakeRect("Pulse_HUD_Root", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        hudRootObj = root.gameObject;

        aiTagLayer = MakeRect("AI_DriverTags", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        BuildLetterbox(root);
        BuildTimingTower(root);
        BuildLeaderboard(root);
        BuildTelemetryPod(root);
        BuildBottomLeftHints(root);
        BuildCountdownGantry(root);
        BuildFinishOverlay(root);
        BuildScreenFadeCurtain();

        trackPath = Object.FindAnyObjectByType<TrackPath>();
        if (trackPath != null && trackPath.Count > 2) BuildMinimap();
    }

    void BuildScreenFadeCurtain()
    {
        var old = transform.Find("Pulse_ScreenFade");
        if (old != null) Destroy(old.gameObject);
        screenFadeImg = MakeImage("Pulse_ScreenFade", transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.025f, 0.04f, 1f), null);
        screenFadeImg.rectTransform.offsetMin = Vector2.zero;
        screenFadeImg.rectTransform.offsetMax = Vector2.zero;
        screenFadeImg.raycastTarget = false;
        screenFadeImg.transform.SetAsLastSibling();
        screenFadeAlpha = 1f;
        screenFadePhase = 0f;
    }

    public void PlayScreenFade(System.Action onMidFade)
    {
        if (screenFadeImg == null) { onMidFade?.Invoke(); return; }
        screenFadeImg.transform.SetAsLastSibling();
        pendingFadeCallback = onMidFade;
        screenFadePhase = 1f;
    }

    void BuildLetterbox(RectTransform parent)
    {
        letterboxTop = MakeImage("LetterboxTop", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 0f), new Color(0.02f, 0.02f, 0.03f, 0.96f), null).rectTransform;
        letterboxBottom = MakeImage("LetterboxBottom", parent, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 0f), new Color(0.02f, 0.02f, 0.03f, 0.96f), null).rectTransform;
    }

    // ================= 1. TOP-LEFT POSITION/LAP & TOP-CENTER LAP TIMER =================
    void BuildTimingTower(RectTransform parent)
    {
        // Clean floating top-left header: bold boxed position + POSITION / 6 + LAP 1/3
        var posBox = MakeImage("PosBox", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(26f, -22f), new Vector2(52f, 52f), new Color(0.06f, 0.08f, 0.11f, 0.80f), pillSprite);
        posBox.type = Image.Type.Sliced;
        hudPosBadgeText = MakeText("PosBadge", posBox.rectTransform, Vector2.zero, new Vector2(52f, 52f),
            "1", 32, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        var posLbl = MakeText("PosLabel", parent, new Vector2(88f, -24f), new Vector2(90f, 16f),
            "POSITION", 11, FontStyle.Bold, new Color(0.92f, 0.94f, 0.98f, 0.88f), TextAnchor.MiddleLeft, new Vector2(0f, 1f));
        AddCrispShadow(posLbl.gameObject);
        hudPosTotalText = MakeText("PosTotal", parent, new Vector2(88f, -44f), new Vector2(80f, 28f),
            "/ 6", 22, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        var lapLbl = MakeText("LapLabel", parent, new Vector2(174f, -24f), new Vector2(70f, 16f),
            "LAP", 11, FontStyle.Bold, new Color(0.92f, 0.94f, 0.98f, 0.88f), TextAnchor.MiddleLeft, new Vector2(0f, 1f));
        AddCrispShadow(lapLbl.gameObject);
        hudLapBadgeText = MakeText("LapBadge", parent, new Vector2(174f, -44f), new Vector2(90f, 28f),
            "1/3", 22, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        // Top-center sleek translucent lap timer pill + live delta & best lap
        var timerPill = MakeImage("LapTimerPill", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(194f, 34f), new Color(0.06f, 0.08f, 0.11f, 0.68f), pillSprite);
        timerPill.type = Image.Type.Sliced;
        hudCurrentLapText = MakeText("CurrVal", timerPill.rectTransform, Vector2.zero, new Vector2(186f, 30f),
            "0:00.000", 22, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        hudBestLapText = MakeText("BestVal", parent, new Vector2(0f, -60f), new Vector2(160f, 18f),
            "--:--.---", 12, FontStyle.Bold, new Color(0.86f, 0.88f, 0.95f, 0.86f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f));
        AddCrispShadow(hudBestLapText.gameObject);

        hudLastLapToast = MakeText("LapToast", parent, new Vector2(0f, -82f), new Vector2(240f, 22f),
            "", 13, FontStyle.Bold, PulseGreen, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f));
        AddCrispShadow(hudLastLapToast.gameObject);

        deltaPillBg = MakeImage("DeltaPill", timerPill.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(78f, 26f), new Color(0.06f, 0.08f, 0.11f, 0.74f), pillSprite);
        deltaPillBg.type = Image.Type.Sliced;
        deltaPillTxt = MakeText("DeltaTxt", deltaPillBg.rectTransform, Vector2.zero, new Vector2(72f, 22f),
            "", 13, FontStyle.Bold, PulseGreen, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        deltaPillBg.gameObject.SetActive(false);
    }

    // ================= 2. LEFT LIVE PULSE LEADERBOARD =================
    void BuildLeaderboard(RectTransform parent)
    {
        var card = MakeCard("Pulse_Leaderboard", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(28f, -162f), new Vector2(156f, 186f), BgDark);
        leaderboardCard = card.gameObject;
        lbRows.Clear();

        for (int i = 0; i < 8; i++)
        {
            float y = -10f - i * 26f;
            var rowBg = MakeImage($"LB_Row_{i}", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-14f, 22f), new Color(1f, 1f, 1f, 0.03f), pillSprite);
            var stripe = MakeImage($"LB_Stripe_{i}", rowBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(4f, 14f), PulseRed, null);
            var posTxt = MakeText($"LB_Pos_{i}", rowBg.rectTransform, new Vector2(6f, 0f), new Vector2(20f, 22f),
                (i + 1).ToString(), 13, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0f, 0.5f));
            var codeTxt = MakeText($"LB_Code_{i}", rowBg.rectTransform, new Vector2(38f, 0f), new Vector2(96f, 22f),
                "", 14, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f));

            rowBg.gameObject.SetActive(false);
            lbRows.Add((rowBg, stripe, posTxt, codeTxt));
        }
        leaderboardCard.SetActive(false);
    }

    // ================= 3. MOTORSPORT TWIN-DIAL INSTRUMENT CLUSTER (BOTTOM-CENTER) =================
    void BuildTelemetryPod(RectTransform parent)
    {
        // Bottom-center twin-dial motorsport instrument cluster
        var clusterRoot = MakeRect("TelemetryCluster", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-315f, 12f), new Vector2(315f, 228f));
        clusterRoot.pivot = new Vector2(0.5f, 0f);

        var speedoBgSprite = CreateSpeedoDialSprite(320);
        var tachBgSprite = CreateTachDialSprite(320);
        var rpmArcSprite = CreateRingSprite(256, 0.80f, 0.90f);
        var miniArcSprite = CreateRingSprite(128, 0.72f, 0.94f);

        // ---- A. TOP-CENTER DIGITAL BRIDGE (32-SEGMENT CURVED SHIFT BAR + SPEED + BOXED GEAR) ----
        var bridge = MakeImage("DigitalBridge", clusterRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 168f), new Vector2(220f, 70f), new Color(0.05f, 0.06f, 0.09f, 0.74f), pillSprite);
        bridge.type = Image.Type.Sliced;

        // 32-segment curved RPM shift LED bar across the top edge of the bridge
        shiftLeds = new Image[32];
        for (int i = 0; i < 32; i++)
        {
            float t = (i / 31f) * 2f - 1f;
            float lx = t * 96f;
            float ly = 33f + (1f - t * t) * 5.5f;
            float tilt = -t * 4.5f;
            var seg = MakeImage($"ShiftLed_{i}", bridge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(lx, ly), new Vector2(4.4f, 10f), new Color(0.24f, 0.26f, 0.30f, 0.65f), null);
            seg.rectTransform.localEulerAngles = new Vector3(0f, 0f, tilt);
            shiftLeds[i] = seg;
        }

        // Digital speed on left half of bridge
        hudSpeedText = MakeText("SpeedVal", bridge.rectTransform, new Vector2(-40f, 4f), new Vector2(106f, 44f),
            "0", 40, FontStyle.Bold, TextBright, TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f));
        MakeText("SpeedUnit", bridge.rectTransform, new Vector2(-19f, -21f), new Vector2(64f, 14f),
            "km/h", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f));

        // Crisp vertical divider between speed and gear
        MakeImage("BridgeDivider", bridge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(20f, -2f), new Vector2(1.5f, 40f), new Color(1f, 1f, 1f, 0.22f), null);

        // Boxed gear indicator + AT badge on right half of bridge
        hudGearBg = MakeImage("GearBox", bridge.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(48f, -1f), new Vector2(42f, 44f), new Color(0.11f, 0.13f, 0.17f, 0.88f), pillSprite);
        hudGearBg.type = Image.Type.Sliced;
        hudGearText = MakeText("GearVal", hudGearBg.rectTransform, Vector2.zero, new Vector2(42f, 44f),
            "1", 34, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        MakeText("TransTag", bridge.rectTransform, new Vector2(82f, -14f), new Vector2(28f, 16f),
            "AT", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        // ---- B. LEFT ANALOG SPEEDOMETER DIAL (0-360 KM/H + INNER N2O ARC + ODOMETER) ----
        var speedoRoot = MakeRect("SpeedoDial", clusterRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-276f, 6f), new Vector2(-94f, 188f));
        speedoRoot.pivot = new Vector2(0.5f, 0.5f);

        var speedoBg = MakeImage("SpeedoBg", speedoRoot, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, speedoBgSprite);
        speedoBg.rectTransform.offsetMin = Vector2.zero;
        speedoBg.rectTransform.offsetMax = Vector2.zero;

        // Numeric speed labels 0..360 around the inner perimeter
        for (int i = 0; i <= 9; i++)
        {
            float deg = -135f + (i / 9f) * 270f;
            float rad = deg * Mathf.Deg2Rad;
            float labelR = 63f;
            var lbl = MakeText($"SpdLbl_{i}", speedoRoot, new Vector2(Mathf.Sin(rad) * labelR, Mathf.Cos(rad) * labelR),
                new Vector2(30f, 16f), (i * 40).ToString(), 10, FontStyle.Bold, new Color(0.92f, 0.94f, 0.98f, 0.92f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            AddCrispShadow(lbl.gameObject);
        }
        MakeText("SpdSubUnit", speedoRoot, new Vector2(0f, 36f), new Vector2(56f, 14f),
            "km/h", 10, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        // Inner Nitrous mini-gauge semi-circle arc (E - N2O - F)
        var n2oTrack = MakeImage("N2OArcBg", speedoRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(68f, 68f), new Color(0.28f, 0.32f, 0.38f, 0.55f), miniArcSprite);
        n2oTrack.type = Image.Type.Filled;
        n2oTrack.fillMethod = Image.FillMethod.Radial360;
        n2oTrack.fillOrigin = (int)Image.Origin360.Left;
        n2oTrack.fillClockwise = true;
        n2oTrack.fillAmount = 0.5f;

        nitroFill = MakeImage("N2OArcFill", speedoRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(68f, 68f), PulseCyan, miniArcSprite);
        nitroFill.type = Image.Type.Filled;
        nitroFill.fillMethod = Image.FillMethod.Radial360;
        nitroFill.fillOrigin = (int)Image.Origin360.Left;
        nitroFill.fillClockwise = true;
        nitroFill.fillAmount = 0.25f;

        MakeText("N2O_E", speedoRoot, new Vector2(-38f, -24f), new Vector2(14f, 14f),
            "E", 9, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        MakeText("N2O_F", speedoRoot, new Vector2(38f, -24f), new Vector2(14f, 14f),
            "F", 9, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        MakeText("N2O_Lbl", speedoRoot, new Vector2(0f, -24f), new Vector2(36f, 14f),
            "N2O", 9, FontStyle.Bold, PulseCyan, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        // Live digital odometer inset strip (000000.0)
        var odoBg = MakeImage("OdoBg", speedoRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(78f, 18f), new Color(0.03f, 0.04f, 0.06f, 0.88f), pillSprite);
        odoBg.type = Image.Type.Sliced;
        hudOdometerText = MakeText("OdoVal", odoBg.rectTransform, Vector2.zero, new Vector2(74f, 16f),
            "000000.0", 10, FontStyle.Bold, new Color(0.86f, 0.90f, 0.96f, 0.92f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        // Sweeping white analog speedometer needle
        var spdPivotGo = new GameObject("SpeedNeedlePivot", typeof(RectTransform));
        spdPivotGo.transform.SetParent(speedoRoot, false);
        speedNeedlePivot = spdPivotGo.GetComponent<RectTransform>();
        speedNeedlePivot.anchorMin = new Vector2(0.5f, 0.5f);
        speedNeedlePivot.anchorMax = new Vector2(0.5f, 0.5f);
        speedNeedlePivot.pivot = new Vector2(0.5f, 0.5f);
        speedNeedlePivot.anchoredPosition = Vector2.zero;
        speedNeedlePivot.sizeDelta = new Vector2(8f, 8f);
        MakeImage("SpdNeedleBlade", speedNeedlePivot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(2.6f, 70f), TextBright, null);
        MakeImage("SpdHubCap", speedoRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f), new Color(0.14f, 0.16f, 0.20f, 1f), circleSprite);

        // ---- C. RIGHT ANALOG TACHOMETER DIAL (0-9 x1000 RPM + CRIMSON REDLINE RING) ----
        var tachRoot = MakeRect("TachDial", clusterRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(94f, 6f), new Vector2(276f, 188f));
        tachRoot.pivot = new Vector2(0.5f, 0.5f);

        var tachBg = MakeImage("TachDialBg", tachRoot, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, tachBgSprite);
        tachBg.rectTransform.offsetMin = Vector2.zero;
        tachBg.rectTransform.offsetMax = Vector2.zero;

        // Subtle inner radial RPM sweep arc
        tachArcFill = MakeImage("TachRpmArc", tachRoot, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.22f), rpmArcSprite);
        tachArcFill.rectTransform.offsetMin = Vector2.zero;
        tachArcFill.rectTransform.offsetMax = Vector2.zero;
        tachArcFill.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
        tachArcFill.type = Image.Type.Filled;
        tachArcFill.fillMethod = Image.FillMethod.Radial360;
        tachArcFill.fillOrigin = (int)Image.Origin360.Bottom;
        tachArcFill.fillClockwise = true;
        tachArcFill.fillAmount = 0.08f;

        // Numeric RPM labels 0..9 around the inner perimeter
        for (int i = 0; i <= 9; i++)
        {
            float deg = -135f + (i / 9f) * 270f;
            float rad = deg * Mathf.Deg2Rad;
            float labelR = 64f;
            Color numCol = i >= 8 ? new Color(1f, 0.24f, 0.22f, 1f) : new Color(0.94f, 0.96f, 1f, 0.94f);
            var lbl = MakeText($"RpmLbl_{i}", tachRoot, new Vector2(Mathf.Sin(rad) * labelR, Mathf.Cos(rad) * labelR),
                new Vector2(20f, 18f), i.ToString(), 12, FontStyle.Bold, numCol, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            AddCrispShadow(lbl.gameObject);
        }
        MakeText("RpmSubUnit", tachRoot, new Vector2(0f, 36f), new Vector2(78f, 14f),
            "x1000 rpm", 10, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        // Sweeping crimson-red analog tachometer needle
        var needlePivotGo = new GameObject("TachNeedlePivot", typeof(RectTransform));
        needlePivotGo.transform.SetParent(tachRoot, false);
        tachNeedlePivot = needlePivotGo.GetComponent<RectTransform>();
        tachNeedlePivot.anchorMin = new Vector2(0.5f, 0.5f);
        tachNeedlePivot.anchorMax = new Vector2(0.5f, 0.5f);
        tachNeedlePivot.pivot = new Vector2(0.5f, 0.5f);
        tachNeedlePivot.anchoredPosition = Vector2.zero;
        tachNeedlePivot.sizeDelta = new Vector2(8f, 8f);
        MakeImage("NeedleBlade", tachNeedlePivot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(3.0f, 74f), new Color(0.96f, 0.14f, 0.14f, 1f), null);
        MakeImage("TachHubCap", tachRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f), new Color(0.14f, 0.16f, 0.20f, 1f), circleSprite);

        // ---- D. FLANKING VERTICAL BRAKE (LEFT) & THROTTLE (RIGHT) PEDAL BARS ----
        brakeFill = BuildVerticalPedalBar(clusterRoot, "BRK", -78f, 46f, new Color(0.95f, 0.16f, 0.16f, 0.96f));
        throttleFill = BuildVerticalPedalBar(clusterRoot, "THR", 78f, 46f, new Color(0.96f, 0.97f, 1.00f, 0.96f));

        // ---- E. COMPACT ABS / TCS / ESC ASSIST PILLS AT BOTTOM-CENTER ----
        (absPill, absTxt) = BuildClusterAssistPill(clusterRoot, "ABS", -36f, 18f);
        (tcsPill, tcsTxt) = BuildClusterAssistPill(clusterRoot, "TCS", 0f, 18f);
        (escPill, escTxt) = BuildClusterAssistPill(clusterRoot, "ESC", 36f, 18f);

        hudRpmText = null;

        // Screen-edge electric cyan Nitrous speed-glow bars + peripheral radial SOS speed lines
        speedLinesImg = MakeImage("RadialSpeedLines", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f), CreateRadialSpeedLinesSprite());
        speedLinesImg.rectTransform.offsetMin = Vector2.zero;
        speedLinesImg.rectTransform.offsetMax = Vector2.zero;
        speedLinesImg.transform.SetAsFirstSibling();

        nitroEdgeL = MakeImage("NitroEdgeL", parent, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), Vector2.zero, new Vector2(18f, 0f), new Color(0.15f, 0.82f, 1f, 0f), null);
        nitroEdgeR = MakeImage("NitroEdgeR", parent, new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(1f, 0.5f), Vector2.zero, new Vector2(18f, 0f), new Color(0.15f, 0.82f, 1f, 0f), null);

        // Kinetic arcade action callout banner (NITRO PICKUP / BOOST PAD / KNOCKDOWN / NEAR MISS)
        actionToastCard = MakeCard("ActionToastCard", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -138f), new Vector2(390f, 48f), new Color(0.05f, 0.06f, 0.09f, 0.88f));
        actionToastGroup = actionToastCard.gameObject.AddComponent<CanvasGroup>();
        actionToastAccent = MakeImage("ActionAccent", actionToastCard, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-16f, 3f), PulseCyan, null);
        actionToastText = MakeText("ActionToast", actionToastCard, Vector2.zero, new Vector2(374f, 42f),
            "", 26, FontStyle.Bold, PulseCyan, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        actionToastCard.gameObject.SetActive(false);
    }

    Image BuildVerticalPedalBar(RectTransform parent, string label, float x, float y, Color fillCol)
    {
        var frame = MakeImage($"PedalFrame_{label}", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(x, y), new Vector2(11f, 78f), new Color(0.88f, 0.90f, 0.95f, 0.48f), null);
        var bg = MakeImage($"PedalBg_{label}", frame.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.06f, 0.07f, 0.10f, 0.82f), null);
        bg.rectTransform.offsetMin = new Vector2(1.5f, 1.5f);
        bg.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);

        var fill = MakeImage($"PedalFill_{label}", bg.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero, fillCol, null);
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Vertical;
        fill.fillOrigin = 0;
        fill.fillAmount = 0f;

        var lbl = MakeText($"PedalLbl_{label}", parent, new Vector2(x, y - 14f), new Vector2(28f, 14f),
            label, 9, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f));
        AddCrispShadow(lbl.gameObject);
        return fill;
    }

    (Image, Text) BuildClusterAssistPill(RectTransform parent, string label, float x, float y)
    {
        var img = MakeImage($"Pill_{label}", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(30f, 18f), new Color(0.10f, 0.12f, 0.16f, 0.72f), pillSprite);
        img.type = Image.Type.Sliced;
        var txt = MakeText($"Txt_{label}", img.rectTransform, Vector2.zero, new Vector2(30f, 18f),
            label, 9, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        return (img, txt);
    }

    static void AddCrispShadow(GameObject go)
    {
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.70f);
        sh.effectDistance = new Vector2(1f, -1f);
    }

    void BuildBottomLeftHints(RectTransform parent)
    {
        cameraToastText = MakeText("CamToast", parent, new Vector2(24f, 26f), new Vector2(240f, 24f),
            "", 14, FontStyle.Bold, PulseCyan, TextAnchor.MiddleLeft, new Vector2(0f, 0f));
    }

    Image BuildVerticalBar(RectTransform parent, string label, float x, Color color)
    {
        var bg = MakeImage($"BarBg_{label}", parent, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(x, 34f), new Vector2(16f, 78f), LedOff, pillSprite);
        var fill = MakeImage($"BarFill_{label}", bg.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero, color, pillSprite);
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Vertical;
        fill.fillOrigin = 0;
        fill.fillAmount = 0f;

        MakeText($"Lbl_{label}", parent, new Vector2(x - 6f, 10f), new Vector2(28f, 18f),
            label, 10, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0f, 0f));
        return fill;
    }

    (Image, Text) BuildAssistPill(RectTransform parent, string label, float x, float y)
    {
        var img = MakeImage($"Pill_{label}", parent, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 0f), new Vector2(x, y), new Vector2(30f, 22f), LedOff, pillSprite);
        var txt = MakeText($"Txt_{label}", img.rectTransform, Vector2.zero, new Vector2(30f, 22f),
            label, 9, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        return (img, txt);
    }

    // ================= 4. TOP-CENTER PULSE 5-LIGHTS START GANTRY =================
    void BuildCountdownGantry(RectTransform parent)
    {
        var housing = MakeCard("Pulse_StartLights", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(390f, 114f), new Color(0.04f, 0.05f, 0.07f, 0.94f));
        countdownRoot = housing.gameObject;

        var trim = MakeImage("Trim", housing, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-20f, 3f), PulseRed, null);

        startLights = new Image[5];
        startLightGlows = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            float x = -140f + i * 70f;
            var podBg = MakeImage($"LightPod_{i}", housing, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(x, -44f), new Vector2(50f, 50f), new Color(0.11f, 0.12f, 0.15f, 1f), circleSprite);

            startLightGlows[i] = MakeImage($"LightGlow_{i}", podBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f), new Color(1f, 0.12f, 0.10f, 0f), circleSprite);

            startLights[i] = MakeImage($"LightBulb_{i}", podBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), new Color(0.22f, 0.06f, 0.06f, 1f), circleSprite);
        }

        countdownLabel = MakeText("CountdownLabel", housing, new Vector2(0f, -84f), new Vector2(360f, 24f),
            "FORMATION GRID", 15, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f));
        countdownRoot.SetActive(false);
    }

    // ================= 5. TOP-RIGHT FLOATING CIRCUIT OUTLINE MINIMAP =================
    void BuildMinimap()
    {
        var root = transform.Find("Pulse_HUD_Root");
        if (root == null || trackPath == null || trackPath.Count < 3) return;
        if (root.Find("MinimapCard") != null) return;

        // Floating transparent track outline (no dark square card backdrop)
        minimapCard = MakeRect("MinimapCard", root, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-24f - mapSize, -20f - mapSize), new Vector2(-24f, -20f));
        minimapCard.pivot = new Vector2(1f, 1f);

        mapMin = new Vector2(float.MaxValue, float.MaxValue);
        mapMax = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < trackPath.Count; i++)
        {
            Vector3 p = trackPath.center[i];
            if (p.x < mapMin.x) mapMin.x = p.x;
            if (p.z < mapMin.y) mapMin.y = p.z;
            if (p.x > mapMax.x) mapMax.x = p.x;
            if (p.z > mapMax.y) mapMax.y = p.z;
        }

        const int res = 256;
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var clear = new Color32(0, 0, 0, 0);
        var px = new Color32[res * res];
        for (int i = 0; i < px.Length; i++) px[i] = clear;

        Vector2 span = mapMax - mapMin;
        float maxSpan = Mathf.Max(1f, Mathf.Max(span.x, span.y));
        float padPx = 22f;
        float scale = (res - padPx * 2f) / maxSpan;
        Vector2 offset = new Vector2((res - span.x * scale) * 0.5f, (res - span.y * scale) * 0.5f);

        void DrawDisc(float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1));
            int x1 = Mathf.Min(res - 1, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1));
            int y1 = Mathf.Min(res - 1, Mathf.CeilToInt(cy + r + 1));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d <= r) px[y * res + x] = col;
            }
        }

        // Pass 1: crisp dark outer border so the floating white ribbon pops over bright sky
        var darkBorder = new Color32(14, 18, 24, 215);
        for (int i = 0; i < trackPath.Count; i++)
        {
            Vector3 p = trackPath.center[i];
            DrawDisc((p.x - mapMin.x) * scale + offset.x, (p.z - mapMin.y) * scale + offset.y, 5.2f, darkBorder);
        }
        // Pass 2: clean bright white track ribbon
        var trackFill = new Color32(246, 248, 252, 245);
        for (int i = 0; i < trackPath.Count; i++)
        {
            Vector3 p = trackPath.center[i];
            DrawDisc((p.x - mapMin.x) * scale + offset.x, (p.z - mapMin.y) * scale + offset.y, 2.9f, trackFill);
        }
        Vector3 sf = trackPath.center[trackPath.Wrap(trackPath.startIndex)];
        DrawDisc((sf.x - mapMin.x) * scale + offset.x, (sf.z - mapMin.y) * scale + offset.y, 4.8f, new Color32(235, 35, 35, 255));

        tex.SetPixels32(px);
        tex.Apply();

        var mapImg = MakeImage("MapTex", minimapCard, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, Color.white, Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f)));
        mapImg.rectTransform.offsetMin = Vector2.zero;
        mapImg.rectTransform.offsetMax = Vector2.zero;

        // Player dot created last so it renders above AI dots
        minimapCarDot = MakeImage("CarDot", minimapCard, Vector2.zero, Vector2.zero,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f), PulseRed, circleSprite).rectTransform;
    }

    Vector2 WorldToMinimap(Vector3 worldPos)
    {
        Vector2 span = mapMax - mapMin;
        float maxSpan = Mathf.Max(1f, Mathf.Max(span.x, span.y));
        float scale = (mapSize - mapPad * 2f) / maxSpan;
        Vector2 offset = new Vector2((mapSize - span.x * scale) * 0.5f, (mapSize - span.y * scale) * 0.5f);
        return new Vector2((worldPos.x - mapMin.x) * scale + offset.x, (worldPos.z - mapMin.y) * scale + offset.y);
    }

    // ================= 6. PULSE POST-RACE FINISH & RESULTS =================
    void BuildFinishOverlay(RectTransform parent)
    {
        finishFlashImg = MakeImage("FinishFlash", parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.98f, 0.94f, 0f), null);
        finishFlashImg.rectTransform.offsetMin = Vector2.zero;
        finishFlashImg.rectTransform.offsetMax = Vector2.zero;
        finishFlashImg.gameObject.SetActive(false);

        var banner = MakeImage("FinishBanner", parent, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(0f, 152f), new Color(0.04f, 0.05f, 0.08f, 0.86f), null);
        finishBannerRoot = banner.gameObject;
        finishBannerRect = banner.rectTransform;

        finishBannerBar = MakeImage("BannerAccent", finishBannerRect, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f), PulseAmber, null);
        MakeImage("BannerAccentBot", finishBannerRect, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 3f), new Color(1f, 1f, 1f, 0.22f), null);

        finishBannerPosText = MakeText("BannerPos", finishBannerRect, new Vector2(0f, 14f), new Vector2(720f, 76f),
            "1ST PLACE", 66, FontStyle.Bold, PulseAmber, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        finishBannerSubText = MakeText("BannerSub", finishBannerRect, new Vector2(0f, -42f), new Vector2(600f, 30f),
            "CHECKERED FLAG   •   GRAND PRIX FINISH", 16, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        finishBannerRoot.SetActive(false);

        var card = MakeCard("FinishOverlay", parent, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-38f, 0f), new Vector2(410f, 456f), new Color(0.05f, 0.06f, 0.09f, 0.92f));
        finishRoot = card.gameObject;
        finishCardRect = card;

        finishCardTopBar = MakeImage("TopBar", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-24f, 4f), PulseAmber, null);

        MakeText("FinishKicker", card, new Vector2(24f, -18f), new Vector2(360f, 20f),
            "RACE RESULTS   •   PULSE GRAND PRIX", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        finishPosText = MakeText("FinishPos", card, new Vector2(24f, -42f), new Vector2(360f, 52f),
            "1ST PLACE", 42, FontStyle.Bold, PulseAmber, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        finishRows.Clear();
        for (int i = 0; i < 6; i++)
        {
            float y = -108f - i * 32f;
            var rowBg = MakeImage($"FinRow_{i}", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-36f, 26f), new Color(1f, 1f, 1f, 0.04f), pillSprite);
            var stripe = MakeImage($"FinStripe_{i}", rowBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(4f, 16f), PulseRed, null);
            var posTxt = MakeText($"FinPos_{i}", rowBg.rectTransform, new Vector2(8f, 0f), new Vector2(24f, 26f),
                (i + 1).ToString(), 14, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0f, 0.5f));
            var codeTxt = MakeText($"FinCode_{i}", rowBg.rectTransform, new Vector2(48f, 0f), new Vector2(150f, 26f),
                "", 14, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f));
            var gapTxt = MakeText($"FinGap_{i}", rowBg.rectTransform, new Vector2(-12f, 0f), new Vector2(120f, 26f),
                "", 13, FontStyle.Bold, TextDim, TextAnchor.MiddleRight, new Vector2(1f, 0.5f));
            rowBg.gameObject.SetActive(false);
            finishRows.Add((rowBg, stripe, posTxt, codeTxt, gapTxt));
        }

        finishSummaryText = MakeText("FinishBody", card, new Vector2(24f, -314f), new Vector2(362f, 48f),
            "", 15, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        var telemetryCard = MakeCard("TelemetryBox", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(364f, 44f), new Color(0.10f, 0.13f, 0.18f, 0.92f));
        finishTelemetryText = MakeText("TelemetryVal", telemetryCard, Vector2.zero, new Vector2(348f, 36f),
            "", 14, FontStyle.Bold, PulseCyan, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

        MakeText("RestartHint", card, new Vector2(0f, 14f), new Vector2(380f, 22f),
            "[R]  RACE AGAIN    •    [ESC]  GARAGE", 12, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f));

        finishRoot.SetActive(false);
    }

    void Update()
    {
        float udt = Time.unscaledDeltaTime;
        UpdateScreenFade(udt);
        // Smooth cinematic letterbox bars (unscaled so they stay silky in slow-mo!)
        letterboxCurrent = Mathf.Lerp(letterboxCurrent, letterboxTarget, 1f - Mathf.Exp(-7f * udt));
        if (letterboxTop != null && letterboxBottom != null)
        {
            letterboxTop.sizeDelta = new Vector2(0f, letterboxCurrent);
            letterboxBottom.sizeDelta = new Vector2(0f, letterboxCurrent);
        }
        UpdateFinishCelebrationAnim(udt);

        if (car != null)
        {
            float kmh = car.SpeedKmh;
            float rpm = car.Rpm;
            float rpmSpan = Mathf.Max(1f, car.redlineRpm - car.idleRpm);
            float rpmNorm = Mathf.Clamp01((rpm - car.idleRpm) / rpmSpan);
            string gearStr = car.IsReversing ? "R" : (car.IsShifting ? "·" : car.CurrentGear.ToString());

            smoothDisplayRpm = Mathf.Lerp(smoothDisplayRpm, rpm, 1f - Mathf.Exp(-22f * udt));
            smoothDisplayKmh = Mathf.Lerp(smoothDisplayKmh, kmh, 1f - Mathf.Exp(-18f * udt));
            float dialFrac = Mathf.Clamp01(smoothDisplayRpm / 9000f);
            float speedFrac = Mathf.Clamp01(smoothDisplayKmh / 360f);

            if (Time.deltaTime > 0f && kmh > 0.5f)
                odometerKm += (kmh / 3600f) * Time.deltaTime;
            if (hudOdometerText != null)
                hudOdometerText.text = odometerKm.ToString("000000.0");

            if (speedNeedlePivot != null)
                speedNeedlePivot.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(135f, -135f, speedFrac));

            if (tachArcFill != null)
            {
                tachArcFill.fillAmount = dialFrac * 0.75f;
                Color arcCol = dialFrac > 0.82f ? new Color(0.96f, 0.14f, 0.14f, 0.34f)
                             : new Color(0.95f, 0.97f, 1f, 0.14f);
                tachArcFill.color = arcCol;
            }
            if (tachNeedlePivot != null)
                tachNeedlePivot.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(135f, -135f, dialFrac));

            if (hudSpeedText != null)
            {
                hudSpeedText.text = kmh.ToString("0");
                hudSpeedText.color = car.IsNitroActive ? Color.Lerp(TextBright, PulseCyan, 0.55f) : TextBright;
                float spdScale = car.IsNitroActive ? 1.05f + 0.015f * Mathf.Sin(Time.time * 22f) : 1f;
                hudSpeedText.rectTransform.localScale = Vector3.Lerp(hudSpeedText.rectTransform.localScale, Vector3.one * spdScale, 1f - Mathf.Exp(-14f * udt));
            }
            if (hudRpmText != null) hudRpmText.text = $"{Mathf.RoundToInt(rpm):N0} RPM";
            if (hudGearText != null)
            {
                if (car.CurrentGear != lastHudGear) { lastHudGear = car.CurrentGear; gearPopScale = 1.24f; }
                gearPopScale = Mathf.Lerp(gearPopScale, 1f, 1f - Mathf.Exp(-14f * udt));
                hudGearText.rectTransform.localScale = Vector3.one * gearPopScale;
                hudGearText.text = gearStr;
                hudGearText.color = car.IsReversing ? PulseRed : (rpmNorm > 0.93f ? new Color(1f, 0.42f, 0.78f, 1f) : TextBright);
            }
            UpdateShiftLeds(rpm, car.idleRpm, car.redlineRpm);

            if (throttleFill != null) throttleFill.fillAmount = Mathf.Clamp01(car.ThrottleInput);
            if (brakeFill != null) brakeFill.fillAmount = Mathf.Clamp01(car.BrakeInput);
            if (nitroFill != null)
            {
                nitroFill.fillAmount = Mathf.Clamp01(car.NitroCharge) * 0.5f;
                Color overdriveCol = car.NitroCharge > 0.72f ? new Color(0.45f, 0.92f, 1f, 1f) : PulseCyan;
                nitroFill.color = car.IsNitroActive ? Color.Lerp(PulseCyan, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 26f)) : overdriveCol;
            }
            if (nitroEdgeL != null && nitroEdgeR != null)
            {
                float targetEdge = car.IsNitroActive ? (0.30f + 0.14f * Mathf.Sin(Time.time * 18f)) : 0f;
                Color c = nitroEdgeL.color;
                c.a = Mathf.Lerp(c.a, targetEdge, 1f - Mathf.Exp(-10f * udt));
                nitroEdgeL.color = c;
                nitroEdgeR.color = c;
            }
            if (speedLinesImg != null)
            {
                float sos = Mathf.Clamp01((kmh - 150f) / 145f);
                float targetAlpha = sos * sos * 0.32f + (car.IsNitroActive ? 0.24f : 0f);
                Color baseC = car.IsNitroActive ? new Color(0.45f, 0.90f, 1f, 1f) : Color.white;
                float curA = Mathf.Lerp(speedLinesImg.color.a, targetAlpha, 1f - Mathf.Exp(-8f * udt));
                speedLinesImg.color = new Color(baseC.r, baseC.g, baseC.b, curA);
                if (curA > 0.01f)
                {
                    float jitter = 1.02f + 0.04f * Mathf.Sin(Time.time * 28f);
                    speedLinesImg.rectTransform.localScale = Vector3.one * jitter;
                    speedLinesImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(Time.time * 19f) * 3.5f);
                }
            }

            bool absActive = car.enableABS && car.BrakeInput > 0.15f && kmh > 15f;
            bool tcsActive = car.enableTCS && car.ThrottleInput > 0.2f && car.MaxTireSlip > 0.35f;
            bool escActive = car.enableStability && car.StabilityIntervention > 0.05f;
            SetPill(absPill, absTxt, absActive, PulseAmber);
            SetPill(tcsPill, tcsTxt, tcsActive, PulseCyan);
            SetPill(escPill, escTxt, escActive, PulseRed);

            if (minimapCarDot != null && trackPath != null)
                minimapCarDot.anchoredPosition = WorldToMinimap(car.transform.position);

            if (speedText != null) speedText.text = kmh.ToString("0");
            if (gearText != null) gearText.text = gearStr;
            if (rpmBar != null) rpmBar.fillAmount = rpmNorm;
        }

        if (lapRunning)
        {
            float elapsed = Time.time - lapStart;
            string formatted = FormatTime(elapsed);
            if (hudCurrentLapText != null) hudCurrentLapText.text = formatted;
            if (lapTimeText != null) lapTimeText.text = "LAP  " + formatted;
            UpdateLiveDelta(elapsed);
            if (car != null)
            {
                float spd = car.SpeedKmh;
                if (spd > raceTopSpeedKmh) raceTopSpeedKmh = spd;
                raceSpeedAccum += spd * Time.deltaTime;
                raceSpeedTime += Time.deltaTime;
            }
        }

        if (bestLap < float.MaxValue)
        {
            string bestStr = FormatTime(bestLap);
            if (hudBestLapText != null) hudBestLapText.text = bestStr;
            if (bestLapText != null) bestLapText.text = "BEST  " + bestStr;
        }

        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            if (toastTimer <= 0f && hudLastLapToast != null) hudLastLapToast.text = "";
        }

        if (cameraToastTimer > 0f)
        {
            cameraToastTimer -= Time.deltaTime;
            if (cameraToastTimer <= 0f && cameraToastText != null) cameraToastText.text = "";
        }

        if (actionToastTimer > 0f && actionToastCard != null)
        {
            actionToastTimer -= udt;
            actionToastElapsed += udt;
            // Elastic slam-in scale (1.52 -> 1.0) + gentle float + smooth fade-out
            float slam = 1f + 0.52f * Mathf.Exp(-14f * actionToastElapsed) * Mathf.Cos(actionToastElapsed * 16f);
            actionToastCard.localScale = Vector3.one * Mathf.Max(0.95f, slam);
            actionToastCard.anchoredPosition = new Vector2(0f, -162f + Mathf.Min(16f, actionToastElapsed * 12f));
            if (actionToastGroup != null)
                actionToastGroup.alpha = Mathf.Clamp01(actionToastTimer / 0.35f);
            if (actionToastTimer <= 0f)
                actionToastCard.gameObject.SetActive(false);
        }

        if (lightsOutHideTimer > 0f)
        {
            lightsOutHideTimer -= Time.deltaTime;
            if (lightsOutHideTimer <= 0f && countdownRoot != null) countdownRoot.SetActive(false);
        }
    }

    void UpdateScreenFade(float udt)
    {
        if (screenFadeImg == null) return;
        if (screenFadePhase > 0.5f)
        {
            screenFadeAlpha = Mathf.MoveTowards(screenFadeAlpha, 1f, udt * 4.2f);
            if (screenFadeAlpha >= 0.99f)
            {
                var cb = pendingFadeCallback;
                pendingFadeCallback = null;
                screenFadePhase = 0f;
                cb?.Invoke();
                screenFadeImg.transform.SetAsLastSibling();
            }
        }
        else if (screenFadeAlpha > 0f)
        {
            screenFadeAlpha = Mathf.MoveTowards(screenFadeAlpha, 0f, udt * 2.4f);
        }
        screenFadeImg.color = new Color(0.02f, 0.025f, 0.04f, screenFadeAlpha);
        screenFadeImg.gameObject.SetActive(screenFadeAlpha > 0.005f || screenFadePhase > 0.5f);
    }

    void UpdateShiftLeds(float rpm, float idle, float redline)
    {
        if (shiftLeds == null) return;
        float startRpm = Mathf.Lerp(idle, redline, 0.46f);
        float norm = Mathf.Clamp01((rpm - startRpm) / Mathf.Max(500f, redline - startRpm));
        int lit = Mathf.RoundToInt(norm * shiftLeds.Length);
        bool flashRedline = rpm >= redline - 320f && ((int)(Time.time * 16f) & 1) == 0;
        Color shiftPink = new Color(0.95f, 0.36f, 0.72f, 1f);
        Color segOff = new Color(0.24f, 0.26f, 0.30f, 0.58f);

        for (int i = 0; i < shiftLeds.Length; i++)
        {
            if (flashRedline) shiftLeds[i].color = PulseRed;
            else if (i < lit)
            {
                float f = i / (float)(shiftLeds.Length - 1);
                shiftLeds[i].color = f < 0.58f ? TextBright : (f < 0.86f ? shiftPink : PulseRed);
            }
            else shiftLeds[i].color = segOff;
        }
    }

    static void SetPill(Image bg, Text txt, bool active, Color activeCol)
    {
        if (bg == null || txt == null) return;
        bg.color = active ? activeCol : LedOff;
        txt.color = active ? new Color(0.05f, 0.06f, 0.08f, 1f) : TextDim;
    }

    // ================= PUBLIC RACE / STANDINGS / CINEMATICS API =================

    public void SetLetterbox(bool enabled)
    {
        letterboxTarget = enabled ? 78f : 0f;
    }

    public void ShowCameraToast(string label)
    {
        if (cameraToastText == null) return;
        cameraToastText.text = label;
        cameraToastTimer = 2.0f;
    }

    public void ShowActionToast(string label, Color col)
    {
        if (actionToastCard == null || actionToastText == null) return;
        actionToastCard.gameObject.SetActive(true);
        actionToastText.text = label;
        actionToastText.color = col;
        if (actionToastAccent != null) actionToastAccent.color = col;
        actionToastTimer = 1.85f;
        actionToastElapsed = 0f;
        if (actionToastGroup != null) actionToastGroup.alpha = 1f;
    }

    public void UpdateStandings(List<RaceManager.StandingEntry> entries)
    {
        if (entries == null || entries.Count == 0) return;

        int playerPos = 1;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].isPlayer) { playerPos = i + 1; break; }

        if (hudPosBadgeText != null)
            hudPosBadgeText.text = playerPos.ToString();
        if (hudPosTotalText != null)
            hudPosTotalText.text = $"/ {entries.Count}";

        // Keep driving view uncluttered (position badge shows P1/6; full grid shows at finish)
        bool showLb = false;
        if (leaderboardCard != null)
        {
            leaderboardCard.SetActive(showLb);
            if (showLb)
            {
                int rows = Mathf.Min(entries.Count, lbRows.Count);
                ((RectTransform)leaderboardCard.transform).sizeDelta = new Vector2(156f, 18f + rows * 26f);
                for (int i = 0; i < lbRows.Count; i++)
                {
                    bool vis = i < rows;
                    lbRows[i].bg.gameObject.SetActive(vis);
                    if (!vis) continue;
                    var e = entries[i];
                    lbRows[i].bg.color = e.isPlayer ? new Color(1f, 0.78f, 0.18f, 0.22f) : new Color(1f, 1f, 1f, 0.03f);
                    lbRows[i].stripe.color = e.color;
                    lbRows[i].posTxt.text = (i + 1).ToString();
                    lbRows[i].posTxt.color = e.isPlayer ? PulseAmber : TextDim;
                    lbRows[i].codeTxt.text = e.code;
                    lbRows[i].codeTxt.color = e.isPlayer ? PulseAmber : TextBright;
                }
            }
        }

        // Update AI dots on the circuit minimap
        if (minimapCard != null && trackPath != null)
        {
            int aiDotIdx = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].isPlayer || entries[i].transform == null) continue;
                while (minimapAiDots.Count <= aiDotIdx)
                {
                    var dot = MakeImage($"AiDot_{minimapAiDots.Count}", minimapCard, Vector2.zero, Vector2.zero,
                        new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), Color.white, circleSprite);
                    if (minimapCarDot != null) minimapCarDot.SetAsLastSibling();
                    minimapAiDots.Add(dot);
                }
                var img = minimapAiDots[aiDotIdx++];
                img.gameObject.SetActive(true);
                img.color = entries[i].color;
                img.rectTransform.anchoredPosition = WorldToMinimap(entries[i].transform.position);
            }
            for (int i = aiDotIdx; i < minimapAiDots.Count; i++)
                minimapAiDots[i].gameObject.SetActive(false);
        }
        UpdateAIDriverTags(entries);
    }

    void UpdateLiveDelta(float elapsed)
    {
        if (car == null || trackPath == null || trackPath.Count < 10) return;
        deltaLastStation = trackPath.Closest(car.transform.position, deltaLastStation);
        int ahead = trackPath.Wrap(deltaLastStation - trackPath.startIndex);
        int bin = Mathf.Clamp((ahead * SplitBins) / trackPath.Count, 0, SplitBins - 1);
        if (currLapSplits[bin] <= 0f) currLapSplits[bin] = elapsed;

        if (hasBestSplits && bestLapSplits[bin] > 0f && deltaPillBg != null && deltaPillTxt != null)
        {
            float delta = elapsed - bestLapSplits[bin];
            deltaPillBg.gameObject.SetActive(true);
            deltaPillTxt.text = (delta >= 0f ? "+" : "") + delta.ToString("F2") + "s";
            deltaPillTxt.color = delta <= 0f ? PulseGreen : PulseRed;
        }
    }

    void UpdateAIDriverTags(List<RaceManager.StandingEntry> entries)
    {
        if (aiTagLayer == null || Camera.main == null || car == null) return;
        var mainCam = Camera.main;
        bool showTags = false;
        int tagIdx = 0;

        if (showTags && entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.isPlayer || e.transform == null) continue;
                float dist = Vector3.Distance(car.transform.position, e.transform.position);
                if (dist < 7f || dist > 85f) continue;
                Vector3 screen = mainCam.WorldToScreenPoint(e.transform.position + Vector3.up * 1.95f);
                if (screen.z <= 0f) continue;

                while (aiTags.Count <= tagIdx)
                {
                    var pill = MakeCard($"AITag_{aiTags.Count}", aiTagLayer, Vector2.zero, Vector2.zero,
                        new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 22f), new Color(0.05f, 0.06f, 0.09f, 0.78f));
                    var stripe = MakeImage("Stripe", pill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(3f, 12f), PulseRed, null);
                    var lbl = MakeText("Lbl", pill, new Vector2(12f, 0f), new Vector2(68f, 20f),
                        "", 11, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f));
                    aiTags.Add((pill, stripe, lbl));
                }
                var tag = aiTags[tagIdx++];
                tag.root.gameObject.SetActive(true);
                tag.root.position = new Vector3(screen.x, screen.y, 0f);
                tag.stripe.color = e.color;
                tag.label.text = $"{e.code}  {Mathf.RoundToInt(dist)}m";
            }
        }
        for (int i = tagIdx; i < aiTags.Count; i++)
            aiTags[i].root.gameObject.SetActive(false);
    }

    public void ShowCountdown(int litCount, string status)
    {
        if (countdownRoot == null) return;
        lightsOutHideTimer = -1f;
        countdownRoot.SetActive(true);
        if (countdownLabel != null)
        {
            countdownLabel.text = status;
            countdownLabel.color = litCount >= 5 ? PulseRed : TextDim;
        }
        for (int i = 0; i < startLights.Length; i++)
        {
            bool on = i < litCount;
            startLights[i].color = on ? new Color(1f, 0.12f, 0.10f, 1f) : new Color(0.22f, 0.06f, 0.06f, 1f);
            startLightGlows[i].color = on ? new Color(1f, 0.14f, 0.10f, 0.42f) : new Color(1f, 0.14f, 0.10f, 0f);
        }
    }

    public void FlashLightsOut()
    {
        if (countdownRoot == null) return;
        countdownRoot.SetActive(true);
        for (int i = 0; i < startLights.Length; i++)
        {
            startLights[i].color = new Color(0.14f, 0.16f, 0.20f, 1f);
            startLightGlows[i].color = new Color(0.16f, 0.88f, 0.42f, 0.22f);
        }
        if (countdownLabel != null)
        {
            countdownLabel.text = "LIGHTS OUT — GO!";
            countdownLabel.color = PulseGreen;
        }
        lightsOutHideTimer = 1.15f;
    }

    public void HideCountdown()
    {
        lightsOutHideTimer = -1f;
        if (countdownRoot != null) countdownRoot.SetActive(false);
    }

    public void SetLapInfo(int lap, int total)
    {
        currentLap = lap;
        totalLaps = total;
        if (hudLapBadgeText != null) hudLapBadgeText.text = $"{currentLap}/{totalLaps}";
    }

    public void ResetLapTimer()
    {
        lapRunning = false;
        bestLap = float.MaxValue;
        hasBestSplits = false;
        raceTopSpeedKmh = 0f;
        raceSpeedAccum = 0f;
        raceSpeedTime = 0f;
        System.Array.Clear(currLapSplits, 0, SplitBins);
        System.Array.Clear(bestLapSplits, 0, SplitBins);
        if (deltaPillBg != null) deltaPillBg.gameObject.SetActive(false);
        if (hudCurrentLapText != null) hudCurrentLapText.text = "0:00.000";
        if (hudBestLapText != null) hudBestLapText.text = "--:--.---";
        if (hudLastLapToast != null) hudLastLapToast.text = "";
    }

    public void StartLap()
    {
        lapStart = Time.time;
        lapRunning = true;
        System.Array.Clear(currLapSplits, 0, SplitBins);
    }

    public void FinishLap() => FinishLap(currentLap);

    public void FinishLap(int completedLap)
    {
        if (!lapRunning) return;
        float t = Time.time - lapStart;
        bool isBest = t < bestLap;
        if (isBest)
        {
            bestLap = t;
            System.Array.Copy(currLapSplits, bestLapSplits, SplitBins);
            hasBestSplits = true;
        }
        System.Array.Clear(currLapSplits, 0, SplitBins);
        lapStart = Time.time;

        if (hudLastLapToast != null)
        {
            hudLastLapToast.text = isBest ? $"LAP {completedLap}  {FormatTime(t)}  PB" : $"LAP {completedLap}  {FormatTime(t)}";
            hudLastLapToast.color = isBest ? PulsePurple : PulseGreen;
            toastTimer = 3.5f;
        }
    }

    public void StopLap() => lapRunning = false;

    public void ShowFinishOverlay(float totalRaceTime) => ShowFinishOverlay(totalRaceTime, 1, null);

    public void ShowFinishOverlay(float totalRaceTime, int finishPosition, List<RaceManager.StandingEntry> entries)
    {
        int pos = Mathf.Max(1, finishPosition);
        string ordinal = pos == 1 ? "1ST PLACE" : pos == 2 ? "2ND PLACE" : pos == 3 ? "3RD PLACE" : $"{pos}TH PLACE";
        Color medalCol = pos == 1 ? PulseAmber : pos == 2 ? new Color(0.84f, 0.87f, 0.92f, 1f) : pos == 3 ? new Color(0.86f, 0.56f, 0.30f, 1f) : PulseRed;

        if (finishBannerPosText != null) { finishBannerPosText.text = ordinal; finishBannerPosText.color = medalCol; }
        if (finishBannerBar != null) finishBannerBar.color = medalCol;
        if (finishBannerSubText != null) finishBannerSubText.text = pos == 1 ? "PULSE VICTORY   •   CHECKERED FLAG" : "CHECKERED FLAG   •   RACE COMPLETE";
        if (finishPosText != null) { finishPosText.text = ordinal; finishPosText.color = medalCol; }
        if (finishCardTopBar != null) finishCardTopBar.color = medalCol;

        float leaderProg = (entries != null && entries.Count > 0) ? entries[0].progress : 0f;
        for (int i = 0; i < finishRows.Count; i++)
        {
            bool show = entries != null && i < entries.Count;
            finishRows[i].bg.gameObject.SetActive(show);
            if (!show) continue;
            var e = entries[i];
            finishRows[i].bg.color = e.isPlayer ? new Color(1f, 0.78f, 0.18f, 0.22f) : new Color(1f, 1f, 1f, 0.04f);
            finishRows[i].stripe.color = e.color;
            finishRows[i].posTxt.text = (i + 1).ToString();
            finishRows[i].posTxt.color = e.isPlayer ? PulseAmber : TextDim;
            finishRows[i].codeTxt.text = e.isPlayer ? "YOU  (TORCHE TORSO)" : e.code;
            finishRows[i].codeTxt.color = e.isPlayer ? PulseAmber : TextBright;
            float gapSec = Mathf.Max(0f, (leaderProg - e.progress) / 48f);
            finishRows[i].gapTxt.text = i == 0 ? "WINNER" : $"+{gapSec:F2}s";
            finishRows[i].gapTxt.color = i == 0 ? PulseGreen : TextDim;
        }

        if (finishSummaryText != null)
        {
            string bestStr = bestLap < float.MaxValue ? FormatTime(bestLap) : "--:--.---";
            finishSummaryText.text = $"TOTAL TIME     {FormatTime(totalRaceTime)}\nBEST LAP        {bestStr}";
        }

        finishTopSpeed = raceTopSpeedKmh;
        finishAvgSpeed = raceSpeedTime > 0.5f ? (raceSpeedAccum / raceSpeedTime) : 0f;
        finishAnimTimer = 0f;
        finishAnimActive = true;

        if (finishFlashImg != null)
        {
            finishFlashImg.gameObject.SetActive(true);
            finishFlashImg.color = new Color(1f, 0.98f, 0.94f, 0.65f);
        }
        if (finishBannerRoot != null)
        {
            finishBannerRoot.SetActive(true);
            finishBannerRect.localScale = new Vector3(1.18f, 1.18f, 1f);
        }
        if (finishRoot != null)
        {
            finishRoot.SetActive(false);
            finishCardRect.anchoredPosition = new Vector2(460f, 0f);
        }
    }

    void UpdateFinishCelebrationAnim(float udt)
    {
        if (!finishAnimActive) return;
        finishAnimTimer += udt;

        if (finishFlashImg != null && finishFlashImg.gameObject.activeSelf)
        {
            float a = Mathf.Clamp01(1f - finishAnimTimer / 0.45f) * 0.65f;
            finishFlashImg.color = new Color(1f, 0.98f, 0.94f, a);
            if (a <= 0.005f) finishFlashImg.gameObject.SetActive(false);
        }

        if (finishBannerRoot != null)
        {
            if (finishAnimTimer < 1.95f)
            {
                float s = Mathf.Lerp(1.18f, 1.0f, 1f - Mathf.Exp(-14f * finishAnimTimer));
                finishBannerRect.localScale = new Vector3(s, s, 1f);
            }
            else if (finishBannerRoot.activeSelf)
            {
                finishBannerRoot.SetActive(false);
            }
        }

        if (finishAnimTimer >= 1.85f && finishRoot != null)
        {
            if (!finishRoot.activeSelf) finishRoot.SetActive(true);
            float tSlide = Mathf.Clamp01((finishAnimTimer - 1.85f) / 0.48f);
            float ease = 1f - Mathf.Pow(1f - tSlide, 3f);
            finishCardRect.anchoredPosition = new Vector2(Mathf.Lerp(460f, -38f, ease), 0f);

            float tStat = Mathf.Clamp01((finishAnimTimer - 2.15f) / 0.90f);
            float sEase = 1f - Mathf.Pow(1f - tStat, 2f);
            int curTop = Mathf.RoundToInt(finishTopSpeed * sEase);
            int curAvg = Mathf.RoundToInt(finishAvgSpeed * sEase);
            if (finishTelemetryText != null)
                finishTelemetryText.text = $"TOP SPEED  {curTop} KM/H     •     AVG  {curAvg} KM/H";
        }
    }

    public void HideFinishOverlay()
    {
        finishAnimActive = false;
        if (finishFlashImg != null) finishFlashImg.gameObject.SetActive(false);
        if (finishBannerRoot != null) finishBannerRoot.SetActive(false);
        if (finishRoot != null) finishRoot.SetActive(false);
    }

    string FormatTime(float t)
    {
        int m = (int)(t / 60f);
        float s = t % 60f;
        return m.ToString("0") + ":" + s.ToString("00.000");
    }

    // ================= PROCEDURAL UI HELPERS =================

    RectTransform MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
        return rt;
    }

    RectTransform MakeCard(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
    {
        var img = MakeImage(name, parent, aMin, aMax, pivot, pos, size, col, pillSprite);
        img.type = Image.Type.Sliced;
        // Subtle 1px top glass bevel highlight for AAA polish
        var hi = MakeImage("GlassBevel", img.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-18f, 1.5f), new Color(1f, 1f, 1f, 0.14f), null);
        hi.raycastTarget = false;
        return img.rectTransform;
    }

    Image MakeImage(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    Text MakeText(string name, Transform parent, Vector2 pos, Vector2 size, string content, int fontSize,
        FontStyle style, Color col, TextAnchor align, Vector2 anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor;
        rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = go.GetComponent<Text>();
        bool useDisplay = fontSize >= 20 && displayFont != null;
        t.font = useDisplay ? displayFont : uiFont;
        t.text = content;
        t.fontSize = PulseFonts.GetAdjustedSize(fontSize, useDisplay);
        t.fontStyle = style;
        t.color = col;
        t.alignment = align;
        t.alignByGeometry = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        if (fontSize >= 18)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }
        return t;
    }

    static Sprite CreateRoundedRectSprite(int w, int h, int radius)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        float r = radius;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
            float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(r - d + 0.5f);
            px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
    }

    static Sprite CreateCircleSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        float r = c - 1f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            float a = Mathf.Clamp01(r - d + 0.5f);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    // Procedural peripheral radial speed-streak texture (completely clear in center, crisp rays along outer 28%)
    static Sprite CreateRadialSpeedLinesSprite()
    {
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[sz * sz];
        float c = (sz - 1) * 0.5f;

        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - c) / c;
            float dy = (y - c) / c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r < 0.60f)
            {
                px[y * sz + x] = new Color32(255, 255, 255, 0);
                continue;
            }
            float ang = Mathf.Atan2(dy, dx);
            float ray1 = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(ang * 38f), 8f);
            float ray2 = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(ang * 61f + 1.7f), 10f);
            float radial = Mathf.SmoothStep(0.60f, 1.02f, r);
            float a = Mathf.Clamp01((ray1 * 0.65f + ray2 * 0.55f) * radial);
            px[y * sz + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }

    // Procedural smoked-glass analog speedometer dial face (0-360 km/h, crisp white bezel + ticks)
    static Sprite CreateSpeedoDialSprite(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color[sz * sz];
        float c = (sz - 1) * 0.5f;

        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - c) / c;
            float dy = (y - c) / c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 0.985f) { px[y * sz + x] = Color.clear; continue; }

            float edgeAlpha = Mathf.Clamp01((0.985f - r) / 0.02f);
            float bgAlpha = Mathf.Lerp(0.78f, 0.56f, r) * edgeAlpha;
            Color col = new Color(0.055f, 0.062f, 0.082f, bgAlpha);

            float cwDeg = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
            if (cwDeg >= -136f && cwDeg <= 136f)
            {
                // Crisp white outer bezel rim over the active 270-degree sweep
                if (r >= 0.925f && r <= 0.975f)
                    col = new Color(0.95f, 0.96f, 0.99f, 0.94f * edgeAlpha);

                float frac = Mathf.Clamp01((cwDeg + 135f) / 270f);
                float tickPos = frac * 9f;
                float distMajor = Mathf.Abs(tickPos - Mathf.Round(tickPos));
                float distMinor = Mathf.Abs(tickPos * 2f - Mathf.Round(tickPos * 2f));
                if (distMajor < 0.042f && r > 0.81f && r < 0.93f)
                    col = new Color(0.96f, 0.98f, 1f, 0.96f);
                else if (distMinor < 0.036f && r > 0.86f && r < 0.93f)
                    col = new Color(0.76f, 0.80f, 0.86f, 0.72f);
            }
            else if (r >= 0.94f && r <= 0.97f)
            {
                col = new Color(0.42f, 0.46f, 0.54f, 0.35f * edgeAlpha);
            }
            px[y * sz + x] = col;
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }

    // Procedural smoked-glass Torche Torso tachometer dial face (0-9k ticks + crimson redline rim)
    static Sprite CreateTachDialSprite(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color[sz * sz];
        float c = (sz - 1) * 0.5f;

        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - c) / c;
            float dy = (y - c) / c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 0.985f) { px[y * sz + x] = Color.clear; continue; }

            float edgeAlpha = Mathf.Clamp01((0.985f - r) / 0.02f);
            float bgAlpha = Mathf.Lerp(0.78f, 0.56f, r) * edgeAlpha;
            Color col = new Color(0.055f, 0.062f, 0.082f, bgAlpha);

            float cwDeg = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
            if (cwDeg >= -136f && cwDeg <= 136f)
            {
                float frac = Mathf.Clamp01((cwDeg + 135f) / 270f);
                bool isRedline = frac >= (7.5f / 9f);

                // Signature motorsport crimson outer ring in redline zone, crisp red bezel overall
                if (r >= 0.92f && r <= 0.978f)
                    col = isRedline
                        ? new Color(0.96f, 0.12f, 0.12f, 0.98f * edgeAlpha)
                        : new Color(0.92f, 0.14f, 0.14f, 0.86f * edgeAlpha);

                // Subtle redline inner band
                if (isRedline && r > 0.82f && r < 0.92f)
                    col = Color.Lerp(col, new Color(0.92f, 0.10f, 0.10f, 0.34f), 0.55f);

                float tickPos = frac * 9f;
                float distMajor = Mathf.Abs(tickPos - Mathf.Round(tickPos));
                float distMinor = Mathf.Abs(tickPos * 2f - Mathf.Round(tickPos * 2f));
                if (distMajor < 0.042f && r > 0.80f && r < 0.925f)
                    col = isRedline ? new Color(1f, 0.24f, 0.20f, 0.98f) : new Color(0.96f, 0.98f, 1f, 0.96f);
                else if (distMinor < 0.036f && r > 0.86f && r < 0.925f)
                    col = isRedline ? new Color(0.96f, 0.24f, 0.20f, 0.78f) : new Color(0.76f, 0.80f, 0.86f, 0.70f);
            }
            else if (r >= 0.94f && r <= 0.97f)
            {
                col = new Color(0.42f, 0.46f, 0.54f, 0.35f * edgeAlpha);
            }
            px[y * sz + x] = col;
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }

    // Smooth anti-aliased ring sprite for Radial360 RPM sweep & curved Nitrous arcs
    static Sprite CreateRingSprite(int sz, float rInner, float rOuter)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[sz * sz];
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - c) / c;
            float dy = (y - c) / c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float aIn = Mathf.SmoothStep(rInner - 0.015f, rInner + 0.015f, r);
            float aOut = 1f - Mathf.SmoothStep(rOuter - 0.015f, rOuter + 0.015f, r);
            byte a = (byte)(Mathf.Clamp01(aIn * aOut) * 255f);
            px[y * sz + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }
}
