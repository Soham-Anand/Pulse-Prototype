using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;
using System.Collections.Generic;

// Build ONE proper track: single continuous mesh, smooth surface, elevation, banking, curbs, barriers.
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded) return "FAIL scene";

    // Remove old track
    var oldTrack = GameObject.Find("Track");
    if (oldTrack != null) Object.DestroyImmediate(oldTrack);
    var track = new GameObject("Track");

    // === TRACK CENTERLINE (control points) ===
    // Each point: (x, y, z, bankDeg, width)
    // Designed as a ~3km circuit with varied corners and elevation
    var ctrl = new List<(Vector3 pos, float bank, float width)>();

    // 1. Start/finish straight (going +Z), slight uphill
    ctrl.Add((new Vector3(0f, 0f, -80f), 0f, 15f));
    ctrl.Add((new Vector3(0f, 0.5f, -20f), 0f, 15f));
    ctrl.Add((new Vector3(0f, 1f, 40f), 0f, 15f));
    ctrl.Add((new Vector3(0f, 1.5f, 100f), 0f, 15f));

    // 2. Fast right sweeper (R=70, 80 deg), banking 8 deg
    ctrl.Add((new Vector3(35f, 1.5f, 130f), 4f, 14f));
    ctrl.Add((new Vector3(70f, 1.5f, 100f), 8f, 14f));
    ctrl.Add((new Vector3(75f, 1.5f, 60f), 6f, 14f));

    // 3. Short straight downhill
    ctrl.Add((new Vector3(75f, 1.5f, 20f), 2f, 14f));
    ctrl.Add((new Vector3(75f, 0f, -20f), 0f, 14f));

    // 4. Tight hairpin left (R=25, 180 deg), banking 3 deg
    ctrl.Add((new Vector3(60f, 0f, -45f), 0f, 13f));
    ctrl.Add((new Vector3(50f, 0f, -70f), -3f, 13f));
    ctrl.Add((new Vector3(40f, 0f, -45f), 0f, 13f));
    ctrl.Add((new Vector3(55f, 0f, -20f), 2f, 13f));

    // 5. Medium right (R=45, 90 deg)
    ctrl.Add((new Vector3(80f, 0f, -20f), 4f, 14f));
    ctrl.Add((new Vector3(80f, 0f, 20f), 6f, 14f));
    ctrl.Add((new Vector3(45f, 0f, 40f), 3f, 14f));

    // 6. Uphill straight (climbing)
    ctrl.Add((new Vector3(10f, 0f, 40f), 0f, 15f));
    ctrl.Add((new Vector3(-20f, 3f, 40f), 0f, 15f));
    ctrl.Add((new Vector3(-50f, 6f, 40f), 0f, 15f));

    // 7. Fast left sweeper (R=60, 70 deg)
    ctrl.Add((new Vector3(-70f, 6f, 15f), -4f, 14f));
    ctrl.Add((new Vector3(-75f, 5f, -20f), -6f, 14f));
    ctrl.Add((new Vector3(-55f, 4f, -45f), -4f, 14f));

    // 8. Chicane (left-right)
    ctrl.Add((new Vector3(-30f, 3f, -50f), 0f, 13f));
    ctrl.Add((new Vector3(-15f, 2f, -40f), 0f, 13f));
    ctrl.Add((new Vector3(-25f, 2f, -25f), 0f, 13f));
    ctrl.Add((new Vector3(-10f, 1.5f, -15f), 0f, 13f));

    // 9. Back straight (downhill)
    ctrl.Add((new Vector3(10f, 1.5f, -15f), 0f, 15f));
    ctrl.Add((new Vector3(25f, 1f, -30f), 0f, 15f));
    ctrl.Add((new Vector3(40f, 0.5f, -50f), 0f, 15f));

    // 10. Final corner complex (right, R=35, 100 deg)
    ctrl.Add((new Vector3(55f, 0f, -70f), 3f, 14f));
    ctrl.Add((new Vector3(50f, 0f, -95f), 5f, 14f));
    ctrl.Add((new Vector3(25f, 0f, -100f), 3f, 14f));
    ctrl.Add((new Vector3(0f, 0f, -80f), 0f, 15f)); // back to start

    // === GENERATE SMOOTH SPLINE (Catmull-Rom) ===
    int subdivisions = 8; // subdivisions per control point
    var splinePoints = new List<(Vector3 pos, float bank, float width)>();

    for (int i = 0; i < ctrl.Count - 1; i++)
    {
        var p0 = ctrl[Mathf.Max(0, i - 1)];
        var p1 = ctrl[i];
        var p2 = ctrl[i + 1];
        var p3 = ctrl[Mathf.Min(ctrl.Count - 1, i + 2)];

        for (int j = 0; j < subdivisions; j++)
        {
            float t = (float)j / subdivisions;
            float t2 = t * t;
            float t3 = t2 * t;

            // Catmull-Rom
            Vector3 pos = 0.5f * (
                (2f * p1.pos) +
                (-p0.pos + p2.pos) * t +
                (2f * p0.pos - 5f * p1.pos + 4f * p2.pos - p3.pos) * t2 +
                (-p0.pos + 3f * p1.pos - 3f * p2.pos + p3.pos) * t3
            );

            float bank = Mathf.Lerp(p1.bank, p2.bank, t);
            float width = Mathf.Lerp(p1.width, p2.width, t);

            splinePoints.Add((pos, bank, width));
        }
    }
    // add last point
    splinePoints.Add(ctrl[ctrl.Count - 1]);

    // === GENERATE ROAD MESH ===
    var roadMesh = new Mesh();
    roadMesh.name = "TrackRoad";

    int n = splinePoints.Count;
    var vertices = new List<Vector3>();
    var uvs = new List<Vector2>();
    var triangles = new List<int>();

    for (int i = 0; i < n; i++)
    {
        var (pos, bank, width) = splinePoints[i];

        // tangent
        Vector3 tangent;
        if (i < n - 1)
            tangent = (splinePoints[i + 1].pos - pos).normalized;
        else
            tangent = (pos - splinePoints[i - 1].pos).normalized;

        // normal (up, adjusted for bank)
        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, tangent).normalized;
        // apply banking
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = right * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);
        Vector3 bankedUp = -right * Mathf.Sin(bankRad) + up * Mathf.Cos(bankRad);

        // road surface vertices (left and right edges)
        float halfW = width * 0.5f;
        vertices.Add(pos - bankedRight * halfW); // left edge
        vertices.Add(pos + bankedRight * halfW); // right edge

        // UVs (length along track for tiling)
        float u = i * 5f; // tiling
        uvs.Add(new Vector2(0f, u));
        uvs.Add(new Vector2(1f, u));
    }

    // triangles
    for (int i = 0; i < n - 1; i++)
    {
        int bl = i * 2;
        int br = i * 2 + 1;
        int tl = (i + 1) * 2;
        int tr = (i + 1) * 2 + 1;

        // two triangles per quad
        triangles.Add(bl); triangles.Add(tl); triangles.Add(br);
        triangles.Add(br); triangles.Add(tl); triangles.Add(tr);
    }

    roadMesh.vertices = vertices.ToArray();
    roadMesh.uv = uvs.ToArray();
    roadMesh.triangles = triangles.ToArray();
    roadMesh.RecalculateNormals();
    roadMesh.RecalculateBounds();

    // Create road GameObject
    var roadGO = new GameObject("Road");
    roadGO.transform.SetParent(track.transform, false);
    var roadMF = roadGO.AddComponent<MeshFilter>();
    var roadMR = roadGO.AddComponent<MeshRenderer>();
    roadMF.mesh = roadMesh;
    var roadMatInst = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackRoad.mat");
    roadMR.material = roadMatInst;
    roadMR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

    // Mesh collider for the road
    var roadMC = roadGO.AddComponent<MeshCollider>();
    roadMC.sharedMesh = roadMesh;

    // === BARRIERS ===
    // Create barrier walls along both sides of the track
    var barrierMatInst = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackBarrier.mat");

    for (int i = 0; i < n - 1; i++)
    {
        var (pos, bank, width) = splinePoints[i];
        Vector3 tangent;
        if (i < n - 1)
            tangent = (splinePoints[i + 1].pos - pos).normalized;
        else
            tangent = (pos - splinePoints[i - 1].pos).normalized;

        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, tangent).normalized;
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = right * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);

        float halfW = width * 0.5f + 1.2f; // barrier offset from center
        float segLen = Vector3.Distance(splinePoints[i].pos, splinePoints[i + 1].pos);

        for (int side = -1; side <= 1; side += 2)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Barrier_" + i + "_" + (side > 0 ? "R" : "L");
            wall.transform.SetParent(track.transform, false);
            Vector3 wallPos = pos + bankedRight * (side * halfW) + Vector3.up * 0.6f;
            wall.transform.position = wallPos;
            wall.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            wall.transform.localScale = new Vector3(0.35f, 1.2f, segLen + 0.2f);
            var wallRend = wall.GetComponent<Renderer>();
            wallRend.material = barrierMatInst;
            // keep collider
        }
    }

    // === CURBS ===
    var curbMatInst = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackCurb.mat");

    for (int i = 0; i < n - 1; i++)
    {
        var (pos, bank, width) = splinePoints[i];
        Vector3 tangent;
        if (i < n - 1)
            tangent = (splinePoints[i + 1].pos - pos).normalized;
        else
            tangent = (pos - splinePoints[i - 1].pos).normalized;

        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, tangent).normalized;
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = right * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);

        float halfW = width * 0.5f;
        float segLen = Vector3.Distance(splinePoints[i].pos, splinePoints[i + 1].pos);

        for (int side = -1; side <= 1; side += 2)
        {
            var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curb.name = "Curb_" + i + "_" + (side > 0 ? "R" : "L");
            curb.transform.SetParent(track.transform, false);
            Vector3 curbPos = pos + bankedRight * (side * (halfW + 0.6f)) + Vector3.up * 0.075f;
            curb.transform.position = curbPos;
            curb.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            curb.transform.localScale = new Vector3(1.2f, 0.15f, segLen + 0.2f);
            var curbRend = curb.GetComponent<Renderer>();
            curbRend.material = curbMatInst;
            curbRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(curb.GetComponent<Collider>());
        }
    }

    // === PLACEMENT ===
    // Place PlayerCar at start (first spline point)
    var pc = GameObject.Find("PlayerCar");
    if (pc != null)
    {
        Vector3 startPos = splinePoints[0].pos;
        Vector3 nextPos = splinePoints[1].pos;
        Vector3 dir = (nextPos - startPos).normalized;
        var rb = pc.GetComponent<Rigidbody>();
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        rb.position = startPos + Vector3.up * 0.5f;
        rb.rotation = Quaternion.LookRotation(dir, Vector3.up);
        pc.transform.position = rb.position;
        pc.transform.rotation = rb.rotation;
        Physics.SyncTransforms();
        var cc = pc.GetComponent<CarController>();
        cc.Respawn();
        // override respawn position
        rb.position = startPos + Vector3.up * 0.5f;
        rb.rotation = Quaternion.LookRotation(dir, Vector3.up);
        Physics.SyncTransforms();
        sb.AppendLine("PlayerCar at start: " + startPos);
    }

    // Move StartFinish trigger to start line
    var sf = GameObject.Find("StartFinish");
    if (sf != null)
    {
        Vector3 startPos = splinePoints[0].pos;
        Vector3 nextPos = splinePoints[1].pos;
        Vector3 dir = (nextPos - startPos).normalized;
        sf.transform.position = startPos + Vector3.up * 0.05f;
        sf.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        var bc = sf.GetComponent<BoxCollider>();
        if (bc != null) { bc.isTrigger = true; bc.size = new Vector3(20f, 4.5f, 6f); bc.center = Vector3.zero; }
        var fl = sf.GetComponent<FinishLine>();
        if (fl == null) fl = sf.AddComponent<FinishLine>();
        var rm = GameObject.Find("RaceManager").GetComponent<RaceManager>();
        fl.raceManager = rm;
        var sfRend = sf.GetComponent<MeshRenderer>();
        if (sfRend != null) sfRend.enabled = false;
        sb.AppendLine("StartFinish at start line");
    }

    // Remove old ground (optional - keep for safety, it's below the track)
    // The ground is at y=0, track road is at y=0.01+, so they don't conflict

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("Track built: " + splinePoints.Count + " spline points, " + (n-1) + " road quads");
    sb.AppendLine("Track length: ~" + (splinePoints.Count * 5f) + "m");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
