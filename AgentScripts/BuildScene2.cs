using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;

var sb = new StringBuilder();
try
{
    var fbxRootAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/GT3_P992.fbx");
    if (fbxRootAsset == null) return "FAIL: GT3_P992.fbx asset not found";
    var scene = SceneManager.GetActiveScene();

    // ---- 0. ground info ----
    var groundT = GameObject.Find("Ground");
    if (groundT != null)
    {
        var gr = groundT.GetComponent<Renderer>();
        if (gr != null) sb.AppendLine("GROUND bounds size=" + gr.bounds.size + " center=" + gr.bounds.center);
        sb.AppendLine("GROUND pos=" + groundT.transform.position + " scale=" + groundT.transform.localScale);
    }

    // ---- 0.5 abort if already built ----
    var existing = GameObject.Find("PlayerCar");
    if (existing != null && existing.GetComponent<MeshFilter>() == null)
        return sb + "\nABORT: a rebuilt (non-cube) PlayerCar already exists — delete it first to rebuild.";

    // ---- 1. delete old junk ----
    foreach (var n in new[] { "CameraRig", "UI", "RaceManager", "Canvas" })
    {
        var g = GameObject.Find(n);
        if (g != null && g.GetComponent<MeshFilter>() != null)
        {
            Object.DestroyImmediate(g);
            sb.AppendLine("deleted old cube object '" + n + "'");
        }
    }
    var oldPc = GameObject.Find("PlayerCar");
    if (oldPc != null && oldPc.GetComponent<MeshFilter>() != null)
    {
        Object.DestroyImmediate(oldPc);
        sb.AppendLine("deleted old cube PlayerCar");
    }

    // ---- 2. new PlayerCar root ----
    float groundY = 0f;
    var pcRoot = new GameObject("PlayerCar");
    pcRoot.transform.position = new Vector3(0f, groundY, 0f);
    var rb = pcRoot.AddComponent<Rigidbody>();
    rb.mass = 1200f;
    rb.interpolation = RigidbodyInterpolation.Interpolate;
    var box = pcRoot.AddComponent<BoxCollider>();
    box.size = new Vector3(1.9f, 1.05f, 4.5f);
    box.center = new Vector3(0f, 0.62f, 0f);
    var cc = pcRoot.AddComponent<CarController>();
    sb.AppendLine("created PlayerCar root at " + pcRoot.transform.position);

    // ---- 3. model ----
    var model = Object.Instantiate(fbxRootAsset, pcRoot.transform, false);
    model.name = "GT3_P992";
    var junkList = new List<GameObject>();
    foreach (var t in model.GetComponentsInChildren<Transform>(true))
        if (t.name == "Studio_Ground") junkList.Add(t.gameObject);
    foreach (var g in junkList) { Object.DestroyImmediate(g); sb.AppendLine("deleted Studio_Ground"); }

    // ---- 4. rebuild wheel visuals on real hubs ----
    string[] sides = { "FL", "FR", "RL", "RR" };
    float[] radii = { 0.3284f, 0.3284f, 0.3398f, 0.3398f };
    var visualBySide = new Dictionary<string, Transform>();
    var hubLocalBySide = new Dictionary<string, Vector3>();
    foreach (var side in sides)
    {
        var allT = model.GetComponentsInChildren<Transform>(true);
        var pivot = allT.FirstOrDefault(t => t.name == "Wheel_" + side + "_SteerPivot");
        var spin = allT.FirstOrDefault(t => t.name == "Wheel_" + side + "_Spin");
        if (pivot == null) { sb.AppendLine("MISSING SteerPivot " + side); continue; }
        Vector3 hubWorld = pivot.position;
        hubLocalBySide[side] = pcRoot.transform.InverseTransformPoint(hubWorld);

        var wheelV = new GameObject("Wheel_" + side + "_Vis");
        wheelV.transform.SetParent(model.transform, false);
        wheelV.transform.position = hubWorld;
        visualBySide[side] = wheelV.transform;

        var toMove = new List<Transform>();
        if (spin != null)
            foreach (Transform c in spin) if (c.GetComponent<Renderer>() != null) toMove.Add(c);
        foreach (Transform c in pivot) if (c.GetComponent<Renderer>() != null) toMove.Add(c);

        foreach (var meshT in toMove)
        {
            Vector3 wp = meshT.position;
            Quaternion wr = meshT.rotation;
            meshT.SetParent(wheelV.transform, false);
            float lossy = meshT.lossyScale.x;
            if (Mathf.Abs(lossy) > 0.0001f && Mathf.Abs(lossy - 1f) > 0.02f)
                meshT.localScale = meshT.localScale * (1f / lossy);
            meshT.position = wp;
            meshT.rotation = wr;
        }

        float maxSize = 0f;
        foreach (var c in wheelV.transform.GetComponentsInChildren<Renderer>())
            maxSize = Mathf.Max(maxSize, c.bounds.size.x, c.bounds.size.z);
        sb.AppendLine("WHEEL " + side + " vis kids=" + toMove.Count + " maxWorldSize=" + maxSize.ToString("F3"));

        if (spin != null) Object.DestroyImmediate(spin.gameObject);
        Object.DestroyImmediate(pivot.gameObject);
    }

    // ---- 5. wheel colliders ----
    var wcs = new List<WheelCollider>();
    for (int i = 0; i < 4; i++)
    {
        var go = new GameObject("WheelCollider_" + sides[i]);
        go.transform.SetParent(pcRoot.transform, false);
        go.transform.localPosition = hubLocalBySide[sides[i]];
        var wc = go.AddComponent<WheelCollider>();
        wc.radius = radii[i];
        var susp = wc.suspensionSpring;
        susp.spring = 35500f; susp.damper = 4600f; susp.targetPosition = 0.5f;
        wc.suspensionSpring = susp;
        wc.suspensionDistance = 0.2f;
        wc.mass = 20f;
        wc.forceAppPointDistance = 0f;
        wcs.Add(wc);
        sb.AppendLine("WHEELCOLLIDER " + sides[i] + " localPos=" + go.transform.localPosition + " radius=" + wc.radius);
    }

    // ---- 6. wiring ----
    cc.frontLeft = wcs[0]; cc.frontRight = wcs[1];
    cc.rearLeft = wcs[2]; cc.rearRight = wcs[3];
    cc.visualFL = visualBySide.ContainsKey("FL") ? visualBySide["FL"] : null;
    cc.visualFR = visualBySide.ContainsKey("FR") ? visualBySide["FR"] : null;
    cc.visualRL = visualBySide.ContainsKey("RL") ? visualBySide["RL"] : null;
    cc.visualRR = visualBySide.ContainsKey("RR") ? visualBySide["RR"] : null;

    var cam = Camera.main;
    if (cam != null)
    {
        var fc = cam.GetComponent<FollowCamera>();
        if (fc != null) { fc.target = pcRoot.transform; sb.AppendLine("FollowCamera.target = PlayerCar"); }
    }

    // ---- 7. HUD canvas (real uGUI) ----
    var canvasGO = new GameObject("RaceCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
    var canvas = canvasGO.GetComponent<Canvas>();
    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    var scaler = canvasGO.GetComponent<CanvasScaler>();
    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new Vector2(1920f, 1080f);
    scaler.matchWidthOrHeight = 0.5f;

    Font font = null;
    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { }
    try { if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { }
    if (font == null) font = Font.CreateDynamicFontFromOSFont("Helvetica", 30);
    sb.AppendLine("HUD font=" + (font != null ? font.name : "NONE"));

    Func<string, Vector2, Vector2, Vector2, int, TextAnchor, Color, Text> makeText =
        (name, anchor, pivot, anchoredPos, fontSize, align, color) =>
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(canvasGO.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = new Vector2(500f, 70f);
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = name;
            return t;
        };
    var speedT = makeText("SpeedText", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), 48, TextAnchor.MiddleCenter, Color.white);
    var lapT = makeText("LapTimeText", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), 34, TextAnchor.MiddleCenter, Color.white);
    var bestT = makeText("BestLapText", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), 26, TextAnchor.MiddleCenter, new Color(0.85f, 0.85f, 0.85f, 1f));

    var hud = canvasGO.AddComponent<HUD>();
    hud.car = cc; hud.speedText = speedT; hud.lapTimeText = lapT; hud.bestLapText = bestT;
    sb.AppendLine("created RaceCanvas + HUD wired");

    // ---- 8. RaceManager ----
    var rmGO = new GameObject("RaceManager");
    var rm = rmGO.AddComponent<RaceManager>();
    rm.playerCar = cc; rm.hud = hud;
    sb.AppendLine("created RaceManager wired");

    // ---- 9. info: StartFinish ----
    var sf = GameObject.Find("StartFinish");
    if (sf != null)
    {
        var bc = sf.GetComponent<BoxCollider>();
        if (bc != null)
            sb.AppendLine("StartFinish pos=" + sf.transform.position + " trigger=" + bc.isTrigger + " size=" + bc.size);
    }

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("SCENE DIRTY — ready to save");
    return sb.ToString();
}
catch (Exception e)
{
    return sb + "\nEXCEPTION: " + e;
}
