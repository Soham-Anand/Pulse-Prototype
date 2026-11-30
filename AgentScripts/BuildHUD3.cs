using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;

// Add RPM bar + gear chip to the existing HUD (SpeedPanel area).
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded) return "FAIL scene";
    var canvas = GameObject.Find("RaceCanvas");
    if (canvas == null) return "FAIL canvas";
    var speedPanel = canvas.transform.Find("SpeedPanel");
    if (speedPanel == null) return "FAIL SpeedPanel";
    Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    // remove old rpm/gear if re-running
    var oldRpmBg = speedPanel.Find("RpmBarBg"); if (oldRpmBg != null) Object.DestroyImmediate(oldRpmBg.gameObject);
    var oldGear = canvas.transform.Find("GearChip"); if (oldGear != null) Object.DestroyImmediate(oldGear.gameObject);

    // RPM bar background (bottom of speed panel)
    var rpmBgGO = new GameObject("RpmBarBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    rpmBgGO.transform.SetParent(speedPanel, false);
    var rbg = rpmBgGO.GetComponent<RectTransform>();
    rbg.anchorMin = new Vector2(0f, 0f); rbg.anchorMax = new Vector2(1f, 0f);
    rbg.pivot = new Vector2(0.5f, 0f);
    rbg.anchoredPosition = new Vector2(0f, 6f);
    rbg.sizeDelta = new Vector2(-24f, 9f);
    var rbgImg = rpmBgGO.GetComponent<Image>();
    rbgImg.color = new Color(0.12f, 0.14f, 0.18f, 0.9f);
    rbgImg.raycastTarget = false;

    // RPM bar fill
    var rpmFillGO = new GameObject("RpmBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    rpmFillGO.transform.SetParent(rpmBgGO.transform, false);
    var rfill = rpmFillGO.GetComponent<RectTransform>();
    rfill.anchorMin = Vector2.zero; rfill.anchorMax = Vector2.one;
    rfill.offsetMin = Vector2.zero; rfill.offsetMax = Vector2.zero;
    var rfillImg = rpmFillGO.GetComponent<Image>();
    rfillImg.type = Image.Type.Filled;
    rfillImg.fillMethod = Image.FillMethod.Horizontal;
    rfillImg.fillAmount = 0f;
    rfillImg.color = new Color(0.85f, 0.9f, 1f, 1f);
    rfillImg.raycastTarget = false;

    // Gear chip (left of speed panel)
    var gearPanel = new GameObject("GearChip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    gearPanel.transform.SetParent(canvas.transform, false);
    var grt = gearPanel.GetComponent<RectTransform>();
    grt.anchorMin = new Vector2(0.5f, 0f); grt.anchorMax = new Vector2(0.5f, 0f);
    grt.pivot = new Vector2(1f, 0.5f);
    grt.anchoredPosition = new Vector2(-186f, 66f);
    grt.sizeDelta = new Vector2(74f, 74f);
    var gimg = gearPanel.GetComponent<Image>();
    gimg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/HUD_Panel.png");
    gimg.type = Image.Type.Sliced;
    gimg.color = new Color(0.05f, 0.07f, 0.10f, 0.62f);
    gimg.raycastTarget = false;

    var gearTextGO = new GameObject("GearText", typeof(RectTransform), typeof(CanvasRenderer));
    gearTextGO.transform.SetParent(gearPanel.transform, false);
    var gtrt = gearTextGO.GetComponent<RectTransform>();
    gtrt.anchorMin = Vector2.zero; gtrt.anchorMax = Vector2.one;
    gtrt.offsetMin = Vector2.zero; gtrt.offsetMax = Vector2.zero;
    var gearText = gearTextGO.AddComponent<Text>();
    gearText.font = font; gearText.fontSize = 46; gearText.fontStyle = FontStyle.Bold;
    gearText.alignment = TextAnchor.MiddleCenter; gearText.color = new Color(1f, 0.85f, 0.25f, 1f);
    gearText.horizontalOverflow = HorizontalWrapMode.Overflow; gearText.verticalOverflow = VerticalWrapMode.Overflow;
    gearText.raycastTarget = false;
    gearText.text = "1";

    // wire HUD
    var hud = canvas.GetComponent<HUD>();
    hud.gearText = gearText;
    hud.rpmBar = rfillImg;
    hud.rpmBarBg = rbgImg;

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("RPM bar + gear chip added and wired");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
