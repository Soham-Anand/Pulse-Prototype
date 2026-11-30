using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;
using System.IO;

// Rebuild the race HUD with actual visual design:
// rounded translucent panels, huge speed readout, lap chip, aligned timers.
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded) return "FAIL: scene not loaded";
    var pc = GameObject.Find("PlayerCar");
    var canvasGO = GameObject.Find("RaceCanvas");
    if (pc == null || canvasGO == null) return "FAIL: pc=" + (pc != null) + " canvas=" + (canvasGO != null);
    var cc = pc.GetComponent<CarController>();

    // wipe old HUD scripts + panel children
    var oldHud = canvasGO.GetComponent<HUD>();
    if (oldHud != null) Object.DestroyImmediate(oldHud);
    for (int i = canvasGO.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(canvasGO.transform.GetChild(i).gameObject);

    Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    // ---- 1. rounded panel sprite (procedural, saved as an asset) ----
    string spritePath = "Assets/Art/HUD_Panel.png";
    var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
    if (panelSprite == null)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        float radius = 38f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = Mathf.Min(x, sz - 1 - x);
                float dy = Mathf.Min(y, sz - 1 - y);
                float half = sz * 0.5f;
                float cr = half - radius;
                float a;
                if (dx <= cr || dy <= cr) a = 1f;   // straight edges
                else
                {
                    float d = Mathf.Sqrt((dx - cr) * (dx - cr) + (dy - cr) * (dy - cr));
                    a = Mathf.Clamp01((radius - d) / 2f + 0.5f); // 2px feather on rounded corner
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        File.WriteAllBytes(spritePath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(spritePath);
        var imp = (TextureImporter)AssetImporter.GetAtPath(spritePath);
        imp.textureType = TextureImporterType.Sprite;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
        panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        sb.AppendLine("panel sprite created");
    }

    GameObject MakePanel(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchorPos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(canvasGO.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchorPos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = panelSprite; img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    Text MakeText(string name, Transform parent, string text, int size, TextAnchor align, Color color, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var t = go.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.fontStyle = style; t.alignment = align; t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }

    // ---- 2. speed cluster: big number + unit, bottom-center ----
    var speedPanel = MakePanel("SpeedPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(330f, 110f), new Color(0.05f, 0.07f, 0.10f, 0.62f));
    var speedT = MakeText("SpeedText", speedPanel.transform, "0", 56, TextAnchor.MiddleCenter, new Color(1f, 0.98f, 0.92f, 1f), FontStyle.Bold);
    var unitT = MakeText("SpeedUnit", speedPanel.transform, "km/h", 20, TextAnchor.LowerRight, new Color(0.85f, 0.88f, 0.95f, 0.9f), FontStyle.Bold);
    var unitRT = unitT.GetComponent<RectTransform>();
    unitRT.anchorMin = new Vector2(0f, 0f); unitRT.anchorMax = new Vector2(1f, 0f);
    unitRT.pivot = new Vector2(0.5f, 0f);
    unitRT.anchoredPosition = new Vector2(86f, 6f);
    unitRT.sizeDelta = new Vector2(0f, 26f);

    // ---- 3. lap chip: top-centre ----
    var lapPanel = MakePanel("LapPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(240f, 62f), new Color(0.05f, 0.07f, 0.10f, 0.62f));
    var lapT = MakeText("LapCountText", lapPanel.transform, "LAP 1/3", 30, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.25f, 1f), FontStyle.BoldAndItalic);

    // ---- 4. times chip: top-centre below lap ----
    var timePanel = MakePanel("TimePanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(330f, 92f), new Color(0.05f, 0.07f, 0.10f, 0.5f));
    var lapTimeT = MakeText("LapTimeText", timePanel.transform, "LAP  0:00.000", 26, TextAnchor.UpperCenter, Color.white, FontStyle.Bold);
    var bestT = MakeText("BestLapText", timePanel.transform, "BEST  --", 22, TextAnchor.LowerCenter, new Color(0.55f, 0.95f, 0.75f, 1f), FontStyle.Bold);

    // ---- 5. controls hint, bottom-right, subtle ----
    var hintT = MakeText("ControlsHint", canvasGO.transform,
        "WASD / Arrows drive   |   SPACE handbrake   |   R reset", 18, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.55f), FontStyle.Normal);
    var hintRT = hintT.GetComponent<RectTransform>();
    hintRT.anchorMin = new Vector2(1f, 0f); hintRT.anchorMax = new Vector2(1f, 0f); hintRT.pivot = new Vector2(1f, 0f);
    hintRT.anchoredPosition = new Vector2(-36f, 30f); hintRT.sizeDelta = new Vector2(760f, 40f);

    // ---- 6. wire the HUD component back up ----
    var hud = canvasGO.AddComponent<HUD>();
    hud.car = cc; hud.speedText = speedT; hud.lapTimeText = lapTimeT; hud.bestLapText = bestT;
    var lapTextComp = lapT;

    // RaceManager lap label
    var rmGO = GameObject.Find("RaceManager");
    if (rmGO != null) rmGO.GetComponent<RaceManager>().lapCountText = lapTextComp;

    // ---- 7. camera framing: tighter, lower ----
    var cam = Camera.main;
    if (cam != null)
    {
        var fc = cam.GetComponent<FollowCamera>();
        fc.offset = new Vector3(0f, 1.9f, -5.4f);
        fc.lookAtHeight = 0.85f;
        fc.followSmooth = 9f;
        fc.baseFov = 58f;
    }

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("HUD rebuilt + camera retuned");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}

float filled_area_coef(int y, int x, float radius, int sz)
{
    float dx = Mathf.Min(x, sz - 1 - x);
    float dy = Mathf.Min(y, sz - 1 - y);
    float half = sz * 0.5f;
    float cr = half - radius;
    // inside the straight part
    if (dx <= cr || dy <= cr) return 1f;
    float d = Mathf.Sqrt((dx - cr) * (dx - cr) + (dy - cr) * (dy - cr));
    float edge = radius;
    // 2px feather
    return Mathf.Clamp01((edge - d) / 2f + 0.5f);
}
