using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;
using System.Collections.Generic;

// Build ONE proper track: clean layout, no overlaps, single continuous mesh.
var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded) return "FAIL scene";

    // Remove old track
    var oldTrack = GameObject.Find("Track");
    if (oldTrack != null) Object.DestroyImmediate(oldTrack);
    var track = new GameObject("Track");

    // === MATERIALS ===
    var roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    roadMat.color = new Color(0.22f, 0.22f, 0.24f);
    roadMat.SetFloat("_Smoothness", 0.45f);
    AssetDatabase.CreateAsset(roadMat, "Assets/Materials/TrackRoad.mat");

    var barrierMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    barrierMat.color = new Color(0.90f, 0.15f, 0.10f);
    barrierMat.SetFloat("_Smoothness", 0.5f);
    AssetDatabase.CreateAsset(barrierMat, "Assets/Materials/TrackBarrier.mat");

    var curbMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    curbMat.color = new Color(0.95f, 0.95f, 0.95f);
    curbMat.SetFloat("_Smoothness", 0.6f);
    AssetDatabase.CreateAsset(curbMat, "Assets/Materials/TrackCurb.mat");

    var runoffMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
    runoffMat.color = new Color(0.50f, 0.42f, 0.30f);
    runoffMat.SetFloat("_Smoothness", 0.15f);
    AssetDatabase.CreateAsset(runoffMat, "Assets/Materials/TrackRunoff.mat");

    // === TRACK CENTERLINE ===
    // Clean layout: no self-intersections, proper spacing
    // Format: (x, y, z) - y is elevation
    var pts = new List<Vector3>();

    // 1. Start/finish straight (going +Z, 120m, slight uphill)
    for (int i = 0; i <= 12; i++) pts.Add(new Vector3(0f, i * 0.05f, -120f + i * 20f));

    // 2. Fast right sweeper (R=80, 70 deg) - enters going +Z, exits going +X
    {
        Vector3 center = new Vector3(80f, 0.6f, 120f);
        float r = 80f;
        float startA = Mathf.PI; // 180 deg (pointing left, center at right)
        float sweep = -70f * Mathf.Deg2Rad; // clockwise
        for (int i = 0; i <= 14; i++)
        {
            float t = (float)i / 14f;
            float a = startA + sweep * t;
            float y = 0.6f + t * 0.2f;
            pts.Add(new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
        }
    }

    // 3. Short straight (going +X, 100m, flat)
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 dir = new Vector3(1f, 0f, 0f);
        for (int i = 1; i <= 10; i++)
            pts.Add(last + dir * (i * 10f));
    }

    // 4. Tight hairpin left (R=30, 170 deg) - U-turn
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 center = last + new Vector3(0f, 0f, -30f);
        float r = 30f;
        float startA = Mathf.PI * 0.5f; // pointing down
        float sweep = 170f * Mathf.Deg2Rad; // counter-clockwise
        for (int i = 0; i <= 18; i++)
        {
            float t = (float)i / 18f;
            float a = startA + sweep * t;
            float y = 0.8f - t * 0.3f;
            pts.Add(new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
        }
    }

    // 5. Straight (going -X, 150m, slight downhill)
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 dir = new Vector3(-1f, 0f, 0f);
        for (int i = 1; i <= 15; i++)
            pts.Add(last + dir * (i * 10f) + Vector3.up * (-0.02f * i));
    }

    // 6. Medium right (R=50, 80 deg)
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 center = last + new Vector3(0f, 0f, 50f);
        float r = 50f;
        float startA = -Mathf.PI * 0.5f; // pointing up... wait, need to check direction
        // The car is going -X, so the turn should be to the right (clockwise from -X)
        // Right turn from -X means turning toward -Z, so center is to the right (south)
        center = last + new Vector3(0f, 0f, -50f);
        float startA2 = Mathf.PI * 0.5f;
        float sweep = -80f * Mathf.Deg2Rad;
        for (int i = 0; i <= 12; i++)
        {
            float t = (float)i / 12f;
            float a = startA2 + sweep * t;
            float y = last.y - t * 0.2f;
            pts.Add(new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
        }
    }

    // 7. Straight (going +Z, 100m)
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 dir = new Vector3(0f, 0f, 1f);
        for (int i = 1; i <= 10; i++)
            pts.Add(last + dir * (i * 10f));
    }

    // 8. Chicane (left-right-left)
    {
        Vector3 last = pts[pts.Count - 1];
        // left
        pts.Add(last + new Vector3(-8f, 0f, 15f));
        pts.Add(last + new Vector3(-8f, 0f, 30f));
        // right
        pts.Add(last + new Vector3(8f, 0f, 45f));
        pts.Add(last + new Vector3(8f, 0f, 60f));
        // left
        pts.Add(last + new Vector3(-5f, 0f, 75f));
    }

    // 9. Back straight (going +Z, 150m)
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 dir = new Vector3(0f, 0f, 1f);
        for (int i = 1; i <= 15; i++)
            pts.Add(last + dir * (i * 10f));
    }

    // 10. Final corner (right, R=40, 90 deg) back to start
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 center = last + new Vector3(40f, 0f, 0f);
        float r = 40f;
        float startA = Mathf.PI; // pointing left
        float sweep = -90f * Mathf.Deg2Rad;
        for (int i = 0; i <= 12; i++)
        {
            float t = (float)i / 12f;
            float a = startA + sweep * t;
            float y = last.y - t * 0.5f;
            pts.Add(new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
        }
    }

    // 11. Return straight to start/finish
    {
        Vector3 last = pts[pts.Count - 1];
        Vector3 start = new Vector3(0f, 0f, -120f);
        Vector3 dir = (start - last).normalized;
        float dist = Vector3.Distance(last, start);
        int steps = Mathf.CeilToInt(dist / 10f);
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            pts.Add(Vector3.Lerp(last, start, t));
        }
    }

    // === SMOOTH SPLINE (Catmull-Rom with tension) ===
    int subdivisions = 6;
    var splinePoints = new List<(Vector3 pos, float bank, float width)>();

    for (int i = 0; i < pts.Count - 1; i++)
    {
        var p0 = pts[Mathf.Max(0, i - 1)];
        var p1 = pts[i];
        var p2 = pts[i + 1];
        var p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];

        for (int j = 0; j < subdivisions; j++)
        {
            float t = (float)j / subdivisions;
            float t2 = t * t;
            float t3 = t2 * t;

            Vector3 pos = 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );

            // bank: interpolate based on corner tightness
            float bank = 0f;
            // Simple bank estimation: use curvature
            Vector3 d1 = (p2 - p1).normalized;
            Vector3 d0 = (p1 - p0).normalized;
            float curvature = Vector3.Cross(d0, d1).y;
            bank = Mathf.Clamp(curvature * 30f, -8f, 8f);

            float width = 15f;
            splinePoints.Add((pos, bank, width));
        }
    }
    splinePoints.Add((pts[pts.Count - 1], 0f, 15f));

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

        Vector3 tangent;
        if (i < n - 1)
            tangent = (splinePoints[i + 1].pos - pos).normalized;
        else
            tangent = (pos - splinePoints[i - 1].pos).normalized;

        // skip zero-length tangents
        if (tangent.sqrMagnitude < 0.001f)
        {
            if (i > 0) tangent = (pos - splinePoints[i - 1].pos).normalized;
            else tangent = Vector3.forward;
        }

        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, tangent).normalized;
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = right * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);

        float halfW = width * 0.5f;
        vertices.Add(pos - bankedRight * halfW);
        vertices.Add(pos + bankedRight * halfW);

        float u = i * 6f;
        uvs.Add(new Vector2(0f, u));
        uvs.Add(new Vector2(1f, u));
    }

    for (int i = 0; i < n - 1; i++)
    {
        int bl = i * 2;
        int br = i * 2 + 1;
        int tl = (i + 1) * 2;
        int tr = (i + 1) * 2 + 1;

        triangles.Add(bl); triangles.Add(tl); triangles.Add(br);
        triangles.Add(br); triangles.Add(tl); triangles.Add(tr);
    }

    roadMesh.vertices = vertices.ToArray();
    roadMesh.uv = uvs.ToArray();
    roadMesh.triangles = triangles.ToArray();
    roadMesh.RecalculateNormals();
    roadMesh.RecalculateBounds();

    var roadGO = new GameObject("Road");
    roadGO.transform.SetParent(track.transform, false);
    var roadMF = roadGO.AddComponent<MeshFilter>();
    var roadMR = roadGO.AddComponent<MeshRenderer>();
    roadMF.mesh = roadMesh;
    var roadMatInst = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackRoad.mat");
    roadMR.material = roadMatInst;
    roadMR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

    var roadMC = roadGO.AddComponent<MeshCollider>();
    roadMC.sharedMesh = roadMesh;

    // === BARRIERS (only at key points, not every segment) ===
    var barrierMatInst = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackBarrier.mat");

    // Place barriers every 3rd spline point to reduce GameObject count
    for (int i = 0; i < n - 1; i += 3)
    {
        var (pos, bank, width) = splinePoints[i];
        Vector3 tangent;
        if (i < n - 1)
            tangent = (splinePoints[i + 1].pos - pos).normalized;
        else
            tangent = (pos - splinePoints[i - 1].pos).normalized;
        if (tangent.sqrMagnitude < 0.001f) continue;

        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, tangent).normalized;
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = right * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);

        float halfW = width * 0.5f + 1.5f;
        float segLen = 15f;

        for (int side = -1; side <= 1; side += 2)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Barrier_" + i + "_" + (side > 0 ? "R" : "L");
            wall.transform.SetParent(track.transform, false);
            Vector3 wallPos = pos + bankedRight * (side * halfW) + Vector3.up * 0.6f;
            wall.transform.position = wallPos;
            wall.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            wall.transform.localScale = new Vector3(0.35f, 1.2f, segLen);
            var wallRend = wall.GetComponent<Renderer>();
            wallRend.material = barrierMatInst;
        }
    }

    // === CURBS (every 2nd point) ===
    var curbMatInst = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackCurb.mat");

    for (int i = 0; i < n - 1; i += 2)
    {
        var (pos, bank, width) = splinePoints[i];
        Vector3 tangent;
        if (i < n - 1)
            tangent = (splinePoints[i + 1].pos - pos).normalized;
        else
            tangent = (pos - splinePoints[i - 1].pos).normalized;
        if (tangent.sqrMagnitude < 0.001f) continue;

        Vector3 up = Vector3.up;
        Vector3 right = Vector3.Cross(up, tangent).normalized;
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = right * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);

        float halfW = width * 0.5f;
        float segLen = Vector3.Distance(splinePoints[i].pos, splinePoints[Mathf.Min(i+2, n-1)].pos);

        for (int side = -1; side <= 1; side += 2)
        {
            var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            curb.name = "Curb_" + i + "_" + (side > 0 ? "R" : "L");
            curb.transform.SetParent(track.transform, false);
            Vector3 curbPos = pos + bankedRight * (side * (halfW + 0.6f)) + Vector3.up * 0.075f;
            curb.transform.position = curbPos;
            curb.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            curb.transform.localScale = new Vector3(1.2f, 0.15f, segLen);
            var curbRend = curb.GetComponent<Renderer>();
            curbRend.material = curbMatInst;
            curbRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(curb.GetComponent<Collider>());
        }
    }

    // === PLACEMENT ===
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
        rb.position = startPos + Vector3.up * 0.5f;
        rb.rotation = Quaternion.LookRotation(dir, Vector3.up);
        Physics.SyncTransforms();
        sb.AppendLine("PlayerCar at start: " + startPos);
    }

    var sf = GameObject.Find("StartFinish");
    if (sf != null)
    {
        Vector3 startPos = splinePoints[0].pos;
        Vector3 nextPos = splinePoints[1].pos;
        Vector3 dir = (nextPos - startPos).normalized;
        sf.transform.position = startPos + Vector3.up * 0.05f;
        sf.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        var bc = sf.GetComponent<BoxCollider>();
        if (bc != null) { bc.isTrigger = true; bc.size = new Vector3(18f, 4.5f, 6f); bc.center = Vector3.zero; }
        var fl = sf.GetComponent<FinishLine>();
        if (fl == null) fl = sf.AddComponent<FinishLine>();
        var rm = GameObject.Find("RaceManager").GetComponent<RaceManager>();
        fl.raceManager = rm;
        var sfRend = sf.GetComponent<MeshRenderer>();
        if (sfRend != null) sfRend.enabled = false;
        sb.AppendLine("StartFinish at start line");
    }

    EditorSceneManager.MarkSceneDirty(scene);
    sb.AppendLine("Track built: " + splinePoints.Count + " spline points, single mesh road");
    sb.AppendLine("Road mesh: " + roadMesh.vertexCount + " verts, " + (roadMesh.triangles.Length/3) + " tris");
    return sb.ToString();
}
catch (System.Exception e)
{
    return sb + "\nEX: " + e;
}
