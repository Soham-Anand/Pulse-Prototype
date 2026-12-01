using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Handles both:
//  1. Startup Title Screen overlay ("PULSE" + pulsing "PRESS ENTER TO START") over live attract-mode driving
//  2. Dedicated Studio Showroom Garage UI (Body Paint, Wheel Rims, Brake Calipers, Race Mode, Start Race)
public class MainMenuUI : MonoBehaviour
{
    public Action OnTitleContinueClicked;
    public Action<bool> OnStartRaceClicked; // bool = spawnAI (true = Grand Prix, false = Solo)
    public Action OnSwitchTrackClicked;

    private GameObject titleRoot;
    private Text pressEnterText;
    private GameObject menuRoot;
    private RectTransform garagePanelRect;
    private CanvasGroup garageCanvasGroup;
    private RectTransform startBtnRect;
    private float menuSlideTimer = 0f;
    private CarColorCustomizer customizer;
    private Font uiFont;
    private Font displayFont;
    private Sprite pillSprite;
    private Sprite circleSprite;

    private Text paintNameText;
    private Text rimNameText;
    private Text caliperNameText;
    private Text underglowNameText;
    private Text trackBtnText;
    private Text modeBtnText;
    private bool grandPrixMode = true;
    private string currentTrackName = "GRAND PRIX CIRCUIT";

    private readonly List<Image> paintRings = new List<Image>();
    private readonly List<Image> rimRings = new List<Image>();
    private readonly List<Image> caliperRings = new List<Image>();
    private readonly List<Image> underglowRings = new List<Image>();

    static readonly Color PanelBg = new Color(0.04f, 0.05f, 0.08f, 0.72f);
    static readonly Color PulseRed = new Color(0.88f, 0.10f, 0.10f, 1f);
    static readonly Color PulseRedHover = new Color(0.98f, 0.16f, 0.16f, 1f);
    static readonly Color SurfaceBtn = new Color(0.11f, 0.13f, 0.18f, 0.92f);
    static readonly Color TextBright = new Color(0.97f, 0.98f, 1.00f, 1f);
    static readonly Color TextDim = new Color(0.62f, 0.67f, 0.75f, 0.92f);

    public bool IsVisible => menuRoot != null && menuRoot.activeSelf;
    public bool IsTitleVisible => titleRoot != null && titleRoot.activeSelf;

    public void Initialize(CarColorCustomizer carCustomizer, Font font, Sprite roundedPill, Sprite circle, string trackName = "GRAND PRIX CIRCUIT")
    {
        customizer = carCustomizer;
        currentTrackName = string.IsNullOrEmpty(trackName) ? "GRAND PRIX CIRCUIT" : trackName;
        uiFont = font != null ? font : PulseFonts.GetUiFont();
        displayFont = PulseFonts.GetDisplayFont();
        if (displayFont == null) displayFont = uiFont;
        pillSprite = roundedPill;
        circleSprite = circle;

        EnsureEventSystem();
        BuildTitleScreen();
        BuildMenu();
        RefreshSelectionRings();
    }

    public void SetTrackButtonMessage(string msg)
    {
        if (trackBtnText != null) trackBtnText.text = msg;
    }

    void EnsureEventSystem()
    {
        var es = FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(go);
        }
        else if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            var legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);
            es.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    void Update()
    {
        if (IsVisible && garagePanelRect != null)
        {
            if (menuSlideTimer < 0.55f)
            {
                menuSlideTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(menuSlideTimer / 0.42f);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                garagePanelRect.anchoredPosition = new Vector2(Mathf.Lerp(420f, -42f, ease), 0f);
                if (garageCanvasGroup != null) garageCanvasGroup.alpha = ease;
            }
            if (startBtnRect != null)
            {
                float s = 1f + 0.018f * Mathf.Sin(Time.unscaledTime * 3.0f);
                startBtnRect.localScale = new Vector3(s, s, 1f);
            }
        }

        if (!IsTitleVisible) return;

        // Smooth breathing pulse on "PRESS ENTER TO START"
        if (pressEnterText != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
            pressEnterText.color = new Color(TextBright.r, TextBright.g, TextBright.b, 0.42f + 0.58f * pulse);
            pressEnterText.rectTransform.localScale = Vector3.one * (1f + 0.035f * pulse);
        }

        var kb = Keyboard.current;
        bool enterPressed = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
        if (enterPressed)
            OnTitleContinueClicked?.Invoke();
    }

    // ================= 1. STARTUP ATTRACT-MODE TITLE SCREEN =================
    void BuildTitleScreen()
    {
        var old = transform.Find("Pulse_TitleScreen_Root");
        if (old != null) Destroy(old.gameObject);

        var rootGo = new GameObject("Pulse_TitleScreen_Root", typeof(RectTransform));
        rootGo.transform.SetParent(transform, false);
        var root = rootGo.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
        titleRoot = rootGo;

        // Fullscreen click-anywhere trigger
        var clickBg = MakeImage("TitleClickCatcher", root, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f), null, raycast: true);
        clickBg.rectTransform.offsetMin = Vector2.zero;
        clickBg.rectTransform.offsetMax = Vector2.zero;
        var clickBtn = clickBg.gameObject.AddComponent<Button>();
        clickBtn.transition = Selectable.Transition.None;
        clickBtn.onClick.AddListener(() => OnTitleContinueClicked?.Invoke());

        // Subtle dark bottom gradient strip so typography stays super crisp over the live track
        MakeImage("TitleBottomScrim", root, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(0f, 150f), new Color(0.03f, 0.04f, 0.06f, 0.62f), null, raycast: false);

        // Bold Hero Title Lockup (center-bottom above letterbox)
        MakeText("TitleLogo", root, new Vector2(0f, 154f), new Vector2(560f, 92f),
            "PULSE", 84, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f));

        MakeImage("TitleAccentBar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 134f), new Vector2(130f, 4f), PulseRed, null, raycast: false);

        MakeText("TitleSub", root, new Vector2(0f, 108f), new Vector2(560f, 26f),
            $"TORCHE TORSO   •   {currentTrackName}", 14, FontStyle.Bold, TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f));

        pressEnterText = MakeText("PressEnterPrompt", root, new Vector2(0f, 30f), new Vector2(460f, 36f),
            "PRESS  ENTER  TO  START", 20, FontStyle.Bold, TextBright, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f));

        titleRoot.SetActive(false);
    }

    // ================= 2. DEDICATED SHOWROOM GARAGE MENU =================
    void BuildMenu()
    {
        var old = transform.Find("Pulse_MainMenu_Root");
        if (old != null) Destroy(old.gameObject);

        var rootGo = new GameObject("Pulse_MainMenu_Root", typeof(RectTransform));
        rootGo.transform.SetParent(transform, false);
        var root = rootGo.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
        menuRoot = rootGo;

        // --- TOP-LEFT HERO TITLE LOCKUP (crisp white over the moody backlit hangar) ---
        var titleBox = MakeRect("TitleLockup", root, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(46f, -38f), new Vector2(460f, 110f));

        MakeText("Logo", titleBox, new Vector2(0f, 0f), new Vector2(360f, 64f),
            "PULSE", 58, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        MakeImage("LogoBar", titleBox, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(2f, -66f), new Vector2(88f, 4f), PulseRed, null, raycast: false);

        MakeText("Subtitle", titleBox, new Vector2(2f, -76f), new Vector2(440f, 26f),
            "TORCHE TORSO   •   PAINT STUDIO", 13, FontStyle.Bold, TextDim, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        // --- RIGHT-SIDE MINIMAL GLASS CUSTOMIZER & PLAY CARD ---
        var panel = MakeCard("GaragePanel", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(-36f, 0f), new Vector2(340f, 616f), PanelBg);
        garagePanelRect = panel;
        garageCanvasGroup = panel.gameObject.AddComponent<CanvasGroup>();

        MakeImage("PanelTrim", panel, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-28f, 3f), PulseRed, null, raycast: false);

        MakeText("GarageHeader", panel, new Vector2(24f, -20f), new Vector2(292f, 26f),
            "GARAGE", 16, FontStyle.Bold, TextBright, TextAnchor.MiddleLeft, new Vector2(0f, 1f));

        // 1. BODY PAINT SWATCHES
        MakeText("PaintHdr", panel, new Vector2(24f, -64f), new Vector2(120f, 20f),
            "BODY PAINT", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleLeft, new Vector2(0f, 1f));
        paintNameText = MakeText("PaintVal", panel, new Vector2(140f, -64f), new Vector2(176f, 20f),
            "", 11, FontStyle.Bold, TextBright, TextAnchor.MiddleRight, new Vector2(0f, 1f));

        paintRings.Clear();
        BuildSwatchGrid(panel, CarColorCustomizer.BodySwatches, 5, -90f, paintRings, idx =>
        {
            customizer?.SetBodyColor(idx);
            RefreshSelectionRings();
        });

        // 2. WHEEL RIMS SWATCHES
        MakeText("RimHdr", panel, new Vector2(24f, -196f), new Vector2(120f, 20f),
            "WHEEL RIMS", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleLeft, new Vector2(0f, 1f));
        rimNameText = MakeText("RimVal", panel, new Vector2(140f, -196f), new Vector2(176f, 20f),
            "", 11, FontStyle.Bold, TextBright, TextAnchor.MiddleRight, new Vector2(0f, 1f));

        rimRings.Clear();
        BuildSwatchGrid(panel, CarColorCustomizer.RimSwatches, 6, -222f, rimRings, idx =>
        {
            customizer?.SetRimColor(idx);
            RefreshSelectionRings();
        });

        // 3. BRAKE CALIPERS SWATCHES
        MakeText("CalHdr", panel, new Vector2(24f, -280f), new Vector2(120f, 20f),
            "BRAKE CALIPERS", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleLeft, new Vector2(0f, 1f));
        caliperNameText = MakeText("CalVal", panel, new Vector2(140f, -280f), new Vector2(176f, 20f),
            "", 11, FontStyle.Bold, TextBright, TextAnchor.MiddleRight, new Vector2(0f, 1f));

        caliperRings.Clear();
        BuildSwatchGrid(panel, CarColorCustomizer.CaliperSwatches, 5, -306f, caliperRings, idx =>
        {
            customizer?.SetCaliperColor(idx);
            RefreshSelectionRings();
        });

        // 4. NFSU2 NEON UNDERGLOW SWATCHES
        MakeText("GlowHdr", panel, new Vector2(24f, -364f), new Vector2(120f, 20f),
            "UNDERGLOW", 11, FontStyle.Bold, TextDim, TextAnchor.MiddleLeft, new Vector2(0f, 1f));
        underglowNameText = MakeText("GlowVal", panel, new Vector2(140f, -364f), new Vector2(176f, 20f),
            "", 11, FontStyle.Bold, TextBright, TextAnchor.MiddleRight, new Vector2(0f, 1f));

        underglowRings.Clear();
        BuildSwatchGrid(panel, CarColorCustomizer.UnderglowSwatches, 8, -390f, underglowRings, idx =>
        {
            customizer?.SetUnderglowColor(idx);
            RefreshSelectionRings();
        });

        // 4. MAP SELECTOR BUTTON (selects which map launches on PLAY without leaving the Showroom)
        var trackBtn = MakeButton("TrackButton", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(308f, 40f), SurfaceBtn,
            $"MAP:  {currentTrackName}  ▸", 13, new Color(0.28f, 0.92f, 1.0f, 1f), out trackBtnText);
        trackBtn.onClick.AddListener(() => OnSwitchTrackClicked?.Invoke());

        // 5. RACE MODE TOGGLE BUTTON
        var modeBtn = MakeButton("ModeButton", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(308f, 40f), SurfaceBtn,
            "MODE:  GRAND PRIX (6 CARS)", 13, TextBright, out modeBtnText);
        modeBtn.onClick.AddListener(() =>
        {
            grandPrixMode = !grandPrixMode;
            modeBtnText.text = grandPrixMode ? "MODE:  GRAND PRIX (6 CARS)" : "MODE:  SOLO TIME TRIAL";
        });

        // 6. PRIMARY CTA: PLAY
        var startBtn = MakeButton("StartRaceButton", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(308f, 54f), PulseRed,
            "PLAY", 22, TextBright, out _);
        startBtnRect = startBtn.GetComponent<RectTransform>();
        var colors = startBtn.colors;
        colors.normalColor = PulseRed;
        colors.highlightedColor = PulseRedHover;
        colors.pressedColor = new Color(0.72f, 0.08f, 0.08f, 1f);
        startBtn.colors = colors;
        startBtn.onClick.AddListener(() => OnStartRaceClicked?.Invoke(grandPrixMode));

        menuRoot.SetActive(false);
    }

    void BuildSwatchGrid(RectTransform parent, CarColorCustomizer.Swatch[] swatches, int cols, float topY,
        List<Image> ringList, Action<int> onPick)
    {
        float startX = 24f;
        float usableW = 292f;
        float stepX = usableW / cols;
        float stepY = 48f;
        float ringSz = cols > 6 ? 33f : 40f;
        float swatchSz = cols > 6 ? 25f : 32f;

        for (int i = 0; i < swatches.Length; i++)
        {
            int idx = i;
            int col = i % cols;
            int row = i / cols;
            float cx = startX + col * stepX + stepX * 0.5f;
            float cy = topY - row * stepY - 18f;

            var ring = MakeImage($"Ring_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(cx, cy), new Vector2(ringSz, ringSz), Color.white, circleSprite, raycast: false);
            ringList.Add(ring);

            var swImg = MakeImage($"Swatch_{i}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(cx, cy), new Vector2(swatchSz, swatchSz), swatches[i].color, circleSprite, raycast: true);
            var btn = swImg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onPick(idx));
        }
    }

    void RefreshSelectionRings()
    {
        if (customizer == null) return;
        for (int i = 0; i < paintRings.Count; i++)
            paintRings[i].color = i == customizer.PaintIndex ? Color.white : new Color(1f, 1f, 1f, 0.14f);
        for (int i = 0; i < rimRings.Count; i++)
            rimRings[i].color = i == customizer.RimIndex ? Color.white : new Color(1f, 1f, 1f, 0.14f);
        for (int i = 0; i < caliperRings.Count; i++)
            caliperRings[i].color = i == customizer.CaliperIndex ? Color.white : new Color(1f, 1f, 1f, 0.14f);
        for (int i = 0; i < underglowRings.Count; i++)
            underglowRings[i].color = i == customizer.UnderglowIndex ? Color.white : new Color(1f, 1f, 1f, 0.14f);

        if (paintNameText != null) paintNameText.text = CarColorCustomizer.BodySwatches[customizer.PaintIndex].name;
        if (rimNameText != null) rimNameText.text = CarColorCustomizer.RimSwatches[customizer.RimIndex].name;
        if (caliperNameText != null) caliperNameText.text = CarColorCustomizer.CaliperSwatches[customizer.CaliperIndex].name;
        if (underglowNameText != null) underglowNameText.text = CarColorCustomizer.UnderglowSwatches[customizer.UnderglowIndex].name;
    }

    public void ShowTitleScreen()
    {
        if (menuRoot != null) menuRoot.SetActive(false);
        if (titleRoot != null) titleRoot.SetActive(true);
    }

    public void HideTitleScreen()
    {
        if (titleRoot != null) titleRoot.SetActive(false);
    }

    public void Show()
    {
        if (titleRoot != null) titleRoot.SetActive(false);
        if (menuRoot != null) menuRoot.SetActive(true);
        menuSlideTimer = 0f;
        if (garagePanelRect != null) garagePanelRect.anchoredPosition = new Vector2(420f, 0f);
        RefreshSelectionRings();
    }

    public void Hide()
    {
        if (titleRoot != null) titleRoot.SetActive(false);
        if (menuRoot != null) menuRoot.SetActive(false);
    }

    // ================= UI HELPERS =================

    RectTransform MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    RectTransform MakeCard(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
    {
        var img = MakeImage(name, parent, aMin, aMax, pivot, pos, size, col, pillSprite, raycast: true);
        img.type = Image.Type.Sliced;
        return img.rectTransform;
    }

    Image MakeImage(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
        Color col, Sprite sprite, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = col;
        img.raycastTarget = raycast;
        return img;
    }

    Button MakeButton(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
        Color col, string label, int fontSize, Color textColor, out Text labelText)
    {
        var img = MakeImage(name, parent, aMin, aMax, pivot, pos, size, col, pillSprite, raycast: true);
        img.type = Image.Type.Sliced;
        var btn = img.gameObject.AddComponent<Button>();
        labelText = MakeText(name + "_Label", img.rectTransform, Vector2.zero, size, label, fontSize, FontStyle.Bold,
            textColor, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
        return btn;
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
        bool useDisplay = fontSize >= 18 && displayFont != null;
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
            sh.effectColor = new Color(0f, 0f, 0f, 0.60f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }
        return t;
    }
}
