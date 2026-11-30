using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;
using System.Collections.Generic;

// Build a real racing circuit with elevation changes, varied corners, curbs, and barriers.
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded) return "FAIL scene";

    // Remove old track
    var oldTrack = GameObject.Find("Track");
    if (oldTrack != null) Object.DestroyImmediate(oldTrack);
    var track = new GameObject("Track");

    // Materials
    var roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    roadMat.color = new Color(0.20f, 0.20f, 0.22f);
    roadMat.SetFloat("_Smoothness", 0.4f);
    AssetDatabase.CreateAsset(roadMat, "Assets/Materials/TrackRoad.mat");

    var barrierMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    barrierMat.color = new Color(0.85f, 0.12f, 0.08f);
    barrierMat.SetFloat("_Smoothness", 0.5f);
    AssetDatabase.CreateAsset(barrierMat, "Assets/Materials/TrackBarrier.mat");

    var curbMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    curbMat.color = new Color(0.9f, 0.9f, 0.9f);
    curbMat.SetFloat("_Smoothness", 0.6f);
    AssetDatabase.CreateAsset(curbMat, "Assets/Materials/TrackCurb.mat");

    var runoffMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    runoffMat.color = new Color(0.45f, 0.40f, 0.30f);
    runoffMat.SetFloat("_Smoothness", 0.2f);
    AssetDatabase.CreateAsset(runoffMat, "Assets/Materials/TrackRunoff.mat");

    // Track definition: list of waypoints (x, y, z) forming the centerline
    // Designed as a ~2.5km circuit with elevation changes and varied corners
    var waypoints = new List<Vector3>();

    // Helper to add a straight segment
    Action<Vector3, Vector3, int> addStraight = (start, end, steps) =>
    {
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            waypoints.Add(Vector3.Lerp(start, end, t));
        }
    };

    // Helper to add a circular arc
    Action<Vector3, Vector3, float, int, bool> addArc = (center, start, angleDeg, steps, clockwise) =>
    {
        float radius = Vector3.Distance(start, center);
        Vector3 toStart = start - center;
        float startAngle = Mathf.Atan2(toStart.z, toStart.x);
        float angleRad = angleDeg * Mathf.Deg2Rad * (clockwise ? -1f : 1f);
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float a = startAngle + angleRad * t;
            Vector3 pt = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            waypoints.Add(pt);
        }
    };

    // === TRACK LAYOUT ===
    // Start/finish straight (going +Z)
    addStraight(new Vector3(0f, 0f, -60f), new Vector3(0f, 0f, 60f), 12);

    // Fast right sweeper (R=80, 90 deg clockwise) at top of straight
    addArc(new Vector3(80f, 0f, 60f), new Vector3(0f, 0f, 60f), 90f, 12, true);

    // Short straight
    addStraight(new Vector3(80f, 0f, 60f), new Vector3(80f, 0f, -20f), 8);

    // Elevation climb (going up)
    addStraight(new Vector3(80f, 0f, -20f), new Vector3(80f, 6f, -100f), 10);

    // Tight hairpin left (R=25, 180 deg counter-clockwise)
    addArc(new Vector3(55f, 6f, -100f), new Vector3(80f, 6f, -100f), 180f, 16, false);

    // Downhill section
    addStraight(new Vector3(55f, 6f, -100f), new Vector3(55f, 0f, -20f), 10);

    // Medium right (R=40, 90 deg clockwise)
    addArc(new Vector3(15f, 0f, -20f), new Vector3(55f, 0f, -20f), 90f, 10, true);

    // Chicane (left-right)
    addStraight(new Vector3(15f, 0f, -20f), new Vector3(15f, 0f, 0f), 4);
    addArc(new Vector3(5f, 0f, 0f), new Vector3(15f, 0f, 0f), 60f, 6, false);
    addArc(new Vector3(5f, 0f, 15f), new Vector3(-5f, 0f, 0f), 60f, 6, true);
    addStraight(new Vector3(-5f, 0f, 15f), new Vector3(-5f, 0f, 40f), 4);

    // Back straight
    addStraight(new Vector3(-5f, 0f, 40f), new Vector3(-5f, 0f, 80f), 8);

    // Final corner complex (medium left, R=35, 120 deg)
    addArc(new Vector3(30f, 0f, 80f), new Vector3(-5f, 0f, 80f), 120f, 12, false);

    // Return to start
    addStraight(new Vector3(30f, 0f, 45f), new Vector3(0f, 0f, -60f), 8);

    // Remove duplicate consecutive points
    var cleanWaypoints = new List<Vector3>();
    foreach (var wp in waypoints)
    {
        if (cleanWaypoints.Count == 0 || Vector3.Distance(cleanWaypoints[cleanWaypoints.Count - 1], wp) > 0.5f)
            cleanWaypoints.Add(wp);
    }
    waypoints = cleanWaypoints;

    // Now generate road segments between consecutive waypoints
    float trackWidth = 14f;
    float barrierH = 1.2f;
    float barrierT = 0.35f;
    float curbW = 1.2f;
    float curbH = 0.15f;
    int segCount = 0;

    for (int i = 0; i < waypoints.Count - 1; i++)
    {
        Vector3 p0 = waypoints[i];
        Vector3 p1 = waypoints[i + 1];
        Vector3 mid = (p0 + p1) * 0.5f;
        Vector3 dir = (p1 - p0).normalized;
        float len = Vector3.Distance(p0, p1);
        if (len < 0.5f) continue;

        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 right = rot * Vector3.right;

        // Road surface
        var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
        road.name = "Road_" + segCount;
        road.transform.SetParent(track.transform, false);
        road.transform.position = mid + Vector3.up * 0.01f;
        road.transform.rotation = rot;
        road.transform.localScale = new Vector3(trackWidth, 0.1f, len + 0.3f);
        var roadRend = road.GetComponent<Renderer>();
        roadRend.material = roadMat;
        roadRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(road.GetComponent<Collider>());

        // Runoff areas (both sides)
        for (int side = -1; side <= 1; side += 2)
        {
            var runoff = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runoff.name = "Runoff_" + segCount + "_" + (side > 0 ? "R" : "L");
            runoff.transform.SetParent(track.transform, false);
            Vector3 runoffPos = mid + right * (side * (trackWidth * 0.5f + 4f)) + Vector3.up * 0.005f;
            runoff.transform.position = runoffPos;
            runoff.transform.rotation = rot;
            runoff.transform.localScale = new Vector3(8f, 0.05f, len + 0.3f);
            var runoffRend = runoff.GetComponent<Renderer>();
            runoffRend.material = runoffMat;
            runoffRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(runoff.GetComponent<Collider>());
        }

        // Curbs (red/white striped, at track edges)
        for (int side = -1; side <= 1; side += 2)
        {
            var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curb.name = "Curb_" + segCount + "_" + (side > 0 ? "R" : "L");
            curb.transform.SetParent(track.transform, false);
            Vector3 curbPos = mid + right * (side * (trackWidth * 0.5f + curbW * 0.5f)) + Vector3.up * curbH * 0.5f;
            curb.transform.position = curbPos;
            curb.transform.rotation = rot;
            curb.transform.localScale = new Vector3(curbW, curbH, len + 0.3f);
            var curbRend = curb.GetComponent<Renderer>();
            curbRend.material = curbMat;
            curbRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(curb.GetComponent<Collider>());
        }

        // Barriers (outer walls)
        for (int side = -1; side <= 1; side += 2)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Barrier_" + segCount + "_" + (side > 0 ? "R" : "L");
            wall.transform.SetParent(track.transform, false);
            float wallOffset = trackWidth * 0.5f + curbW + 1.5f;
            Vector3 wallPos = mid + right * (side * wallOffset) + Vector3.up * barrierH * 0.5f;
            wall.transform.position = wallPos;
            wall.transform.rotation = rot;
            wall.transform.localScale = new Vector3(barrierT, barrierH, len + 0.3f);
            var wallRend = wall.GetComponent<Renderer>();
            wallRend.material = barrierMat;
            // keep collider
        }

        segCount++;
    }

    // Place PlayerCar at start of track (first waypoint)
    var pc = GameObject.Find("PlayerCar");
    if (pc != null)
    {
        Vector3 startPos = waypoints[0];
        Vector3 nextPos = waypoints[1];
        Vector3 dir = (nextPos - startPos).normalized;
        pc.transform.position = startPos + Vector3.up * 0.1f;
        pc.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        sb.AppendLine("PlayerCar placed at start: " + startPos);
    }

    // Move StartFinish trigger to start line
    var sf = GameObject.Find("StartFinish");
    if (sf != null)
    {
        Vector3 startPos = waypoints[0];
        Vector3 nextPos = waypoints[1];
        Vector3 dir = (nextPos - startPos).normalized;
        sf.transform.position = startPos + Vector3.up * 0.05f;
        sf.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        var bc = sf.GetComponent<BoxCollider>();
        if (bc != null) { bc.isTrigger = true; bc.size = new Vector3(24f, 4.5f, 6f); bc.center = Vector3.zero; }
        var fl = sf.GetComponent<FinishLine>();
        if (fl == null) fl = sf.AddComponent<FinishLine>();
        var rm = GameObject.Find("RaceManager").GetComponent<RaceManager>();
        fl.raceManager = rm;
        var sfRend = sf.GetComponent<MeshRenderer>();
        if (sfRend != null) sfRend.enabled = false;
        sb.AppendLine("StartFinish at start line");
    }

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("Track built: " + waypoints.Count + " waypoints, " + segCount + " segments");
    sb.AppendLine("Track length approx: " + (waypoints.Count * 5f) + "m");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
