using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;

// Build a simple oval circuit around the existing 300x300 ground.
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded) return "FAIL scene";

    // remove old track if re-running
    var oldTrack = GameObject.Find("Track");
    if (oldTrack != null) Object.DestroyImmediate(oldTrack);
    var track = new GameObject("Track");

    float majorR = 70f;   // Z axis radius
    float minorR = 45f;   // X axis radius
    float trackW = 14f;   // track width
    float segLen = 12f;   // segment length along tangent
    int segments = 48;
    float barrierH = 1.2f;
    float barrierT = 0.35f;

    // material for road + barriers
    var roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    roadMat.color = new Color(0.18f, 0.18f, 0.20f);
    roadMat.SetFloat("_Smoothness", 0.35f);
    AssetDatabase.CreateAsset(roadMat, "Assets/Materials/TrackRoad.mat");
    var barrierMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    barrierMat.color = new Color(0.85f, 0.15f, 0.10f); // red/white barriers
    barrierMat.SetFloat("_Smoothness", 0.5f);
    AssetDatabase.CreateAsset(barrierMat, "Assets/Materials/TrackBarrier.mat");

    for (int i = 0; i < segments; i++)
    {
        float a0 = (float)i / segments * Mathf.PI * 2f;
        float a1 = (float)(i + 1) / segments * Mathf.PI * 2f;
        float am = (a0 + a1) * 0.5f;

        // center of this segment on the oval
        Vector3 center = new Vector3(minorR * Mathf.Cos(am), 0f, majorR * Mathf.Sin(am));
        // tangent direction
        Vector3 tangent = new Vector3(-minorR * Mathf.Sin(am), 0f, majorR * Mathf.Cos(am)).normalized;
        // outward normal (pointing away from center of oval)
        Vector3 outward = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am)).normalized;

        // road surface
        var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
        road.name = "Road_" + i;
        road.transform.SetParent(track.transform, false);
        road.transform.position = center + Vector3.up * 0.01f;
        road.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
        road.transform.localScale = new Vector3(trackW, 0.1f, segLen + 0.5f);
        var roadRend = road.GetComponent<Renderer>();
        roadRend.material = roadMat;
        roadRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // remove collider from road (ground already exists)
        Object.DestroyImmediate(road.GetComponent<Collider>());

        // barriers: inner + outer
        for (int side = -1; side <= 1; side += 2)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Barrier_" + i + "_" + (side > 0 ? "out" : "in");
            wall.transform.SetParent(track.transform, false);
            float halfW = trackW * 0.5f + barrierT * 0.5f;
            Vector3 wallPos = center + outward * (side * halfW) + Vector3.up * barrierH * 0.5f;
            wall.transform.position = wallPos;
            wall.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            wall.transform.localScale = new Vector3(barrierT, barrierH, segLen + 0.5f);
            var wallRend = wall.GetComponent<Renderer>();
            wallRend.material = barrierMat;
            // keep collider (physics wall)
        }
    }

    // Start/finish line: place at the first segment (am=0, which is at (minorR, 0, 0))
    // Move it to a straight section: am = -PI/2 (bottom of oval, going +Z)
    var sf = GameObject.Find("StartFinish");
    if (sf != null)
    {
        float sfAngle = -Mathf.PI * 0.5f;
        Vector3 sfPos = new Vector3(minorR * Mathf.Cos(sfAngle), 0.05f, majorR * Mathf.Sin(sfAngle));
        Vector3 sfTangent = new Vector3(-minorR * Mathf.Sin(sfAngle), 0f, majorR * Mathf.Cos(sfAngle)).normalized;
        sf.transform.position = sfPos + Vector3.up * 0.01f;
        sf.transform.rotation = Quaternion.LookRotation(sfTangent, Vector3.up);
        var bc = sf.GetComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = Vector3.zero;
        bc.size = new Vector3(24f, 4.5f, 6f);
        var fl = sf.GetComponent<FinishLine>();
        if (fl == null) fl = sf.AddComponent<FinishLine>();
        var rm = GameObject.Find("RaceManager").GetComponent<RaceManager>();
        fl.raceManager = rm;
        var sfRend = sf.GetComponent<MeshRenderer>();
        if (sfRend != null) sfRend.enabled = false;
        sb.AppendLine("StartFinish moved to track at " + sfPos);
    }

    // Place PlayerCar at start line
    var pc = GameObject.Find("PlayerCar");
    if (pc != null)
    {
        float sfAngle = -Mathf.PI * 0.5f;
        Vector3 sfPos = new Vector3(minorR * Mathf.Cos(sfAngle), 0f, majorR * Mathf.Sin(sfAngle));
        Vector3 sfTangent = new Vector3(-minorR * Mathf.Sin(sfAngle), 0f, majorR * Mathf.Cos(sfAngle)).normalized;
        pc.transform.position = sfPos + Vector3.up * 0.1f;
        pc.transform.rotation = Quaternion.LookRotation(sfTangent, Vector3.up);
        sb.AppendLine("PlayerCar placed at start line, facing " + sfTangent);
    }

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("Track built: " + segments + " segments, oval " + (minorR*2) + "x" + (majorR*2) + "m");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
