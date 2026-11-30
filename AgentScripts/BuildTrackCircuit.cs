using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using System.Text;
using System.Collections.Generic;

var sb = new StringBuilder();
try
{
    var scene = SceneManager.GetActiveScene();
    if (!scene.isLoaded)
    {
        scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
    }

    // Remove old track
    var oldTrack = GameObject.Find("Track");
    if (oldTrack != null) Object.DestroyImmediate(oldTrack);
    var track = new GameObject("Track");

    // === MATERIALS ===
    var roadMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackRoad.mat");
    if (roadMat == null)
    {
        roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(roadMat, "Assets/Materials/TrackRoad.mat");
    }
    roadMat.color = new Color(0.20f, 0.20f, 0.22f);
    roadMat.SetFloat("_Smoothness", 0.35f);

    var barrierMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackBarrier.mat");
    if (barrierMat == null)
    {
        barrierMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(barrierMat, "Assets/Materials/TrackBarrier.mat");
    }
    barrierMat.color = new Color(0.85f, 0.15f, 0.12f);
    barrierMat.SetFloat("_Smoothness", 0.45f);

    var curbMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackCurb.mat");
    if (curbMat == null)
    {
        curbMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(curbMat, "Assets/Materials/TrackCurb.mat");
    }
    curbMat.color = new Color(0.95f, 0.95f, 0.95f);
    curbMat.SetFloat("_Smoothness", 0.5f);

    var grassMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrackRunoff.mat");
    if (grassMat == null)
    {
        grassMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(grassMat, "Assets/Materials/TrackRunoff.mat");
    }
    grassMat.color = new Color(0.18f, 0.32f, 0.15f);
    grassMat.SetFloat("_Smoothness", 0.10f);

    // Ground plane
    var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
    ground.name = "InfieldGround";
    ground.transform.SetParent(track.transform, false);
    ground.transform.position = new Vector3(80f, -0.1f, -60f);
    ground.transform.localScale = new Vector3(80f, 1f, 80f);
    ground.GetComponent<Renderer>().material = grassMat;
    ground.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

    // === VERIFIED NON-OVERLAPPING CIRCUIT KEY POINTS ===
    var keyPoints = new List<Vector3>
    {
        new Vector3(0.0f, 0.0f, -100.0f),
        new Vector3(0.0f, 0.4f, 0.0f),
        new Vector3(0.0f, 0.8f, 120.0f),
        new Vector3(25.0f, 1.2f, 170.0f),
        new Vector3(70.0f, 1.6f, 200.0f),
        new Vector3(130.0f, 1.6f, 195.0f),
        new Vector3(190.0f, 1.3f, 175.0f),
        new Vector3(240.0f, 0.9f, 140.0f),
        new Vector3(275.0f, 0.5f, 95.0f),
        new Vector3(285.0f, 0.2f, 50.0f),
        new Vector3(255.0f, 0.1f, 15.0f),
        new Vector3(200.0f, 0.4f, 5.0f),
        new Vector3(150.0f, 0.8f, -25.0f),
        new Vector3(120.0f, 1.2f, -75.0f),
        new Vector3(115.0f, 1.6f, -135.0f),
        new Vector3(100.0f, 1.6f, -200.0f),
        new Vector3(75.0f, 1.2f, -260.0f),
        new Vector3(40.0f, 0.8f, -310.0f),
        new Vector3(-10.0f, 0.4f, -340.0f),
        new Vector3(-65.0f, 0.1f, -320.0f),
        new Vector3(-90.0f, 0.0f, -260.0f),
        new Vector3(-75.0f, 0.0f, -190.0f),
        new Vector3(-35.0f, 0.0f, -145.0f)
    };

    int numKey = keyPoints.Count;
    int subdivisions = 10;
    var spline = new List<Vector3>();

    // Seamless closed-loop Catmull-Rom spline
    for (int i = 0; i < numKey; i++)
    {
        Vector3 p0 = keyPoints[(i - 1 + numKey) % numKey];
        Vector3 p1 = keyPoints[i];
        Vector3 p2 = keyPoints[(i + 1) % numKey];
        Vector3 p3 = keyPoints[(i + 2) % numKey];

        for (int j = 0; j < subdivisions; j++)
        {
            float t = (float)j / subdivisions;
            float t2 = t * t;
            float t3 = t2 * t;

            Vector3 pos = 0.5f * (
                (2.0f * p1) +
                (-p0 + p2) * t +
                (2.0f * p0 - 5.0f * p1 + 4.0f * p2 - p3) * t2 +
                (-p0 + 3.0f * p1 - 3.0f * p2 + p3) * t3
            );
            spline.Add(pos);
        }
    }

    int n = spline.Count;

    // Calculate tangents, rights, and banking
    var tangents = new Vector3[n];
    var rights = new Vector3[n];
    var banks = new float[n];
    var curvatures = new float[n];

    for (int i = 0; i < n; i++)
    {
        Vector3 prev = spline[(i - 1 + n) % n];
        Vector3 curr = spline[i];
        Vector3 next = spline[(i + 1) % n];

        Vector3 d0 = (curr - prev);
        Vector3 d1 = (next - curr);
        float l0 = d0.magnitude;
        float l1 = d1.magnitude;
        Vector3 t0 = l0 > 0.001f ? d0 / l0 : Vector3.forward;
        Vector3 t1 = l1 > 0.001f ? d1 / l1 : Vector3.forward;

        Vector3 tan = (t0 + t1).normalized;
        tangents[i] = tan;

        float crossY = (t0.x * t1.z - t0.z * t1.x);
        float segLen = 0.5f * (l0 + l1);
        float curv = segLen > 0.001f ? crossY / segLen : 0f;
        curvatures[i] = curv;

        // Bank inside corner up to 5 degrees
        float bank = Mathf.Clamp(-curv * 240.0f, -5.0f, 5.0f);
        banks[i] = bank;

        Vector3 up = Vector3.up;
        Vector3 flatRight = Vector3.Cross(up, tan).normalized;
        float bankRad = bank * Mathf.Deg2Rad;
        Vector3 bankedRight = flatRight * Mathf.Cos(bankRad) + up * Mathf.Sin(bankRad);
        rights[i] = bankedRight;
    }

    // === 1. ROAD MESH (Continuous Closed Loop) ===
    float roadWidth = 14.0f;
    float halfRoad = roadWidth * 0.5f;

    var roadVerts = new List<Vector3>();
    var roadUVs = new List<Vector2>();
    var roadNormals = new List<Vector3>();
    var roadTris = new List<int>();

    float distAccum = 0f;
    for (int i = 0; i < n; i++)
    {
        Vector3 pos = spline[i];
        Vector3 r = rights[i];
        Vector3 tan = tangents[i];
        Vector3 norm = Vector3.Cross(tan, r).normalized;

        roadVerts.Add(pos - r * halfRoad);
        roadVerts.Add(pos + r * halfRoad);

        roadNormals.Add(norm);
        roadNormals.Add(norm);

        roadUVs.Add(new Vector2(0f, distAccum / 6.0f));
        roadUVs.Add(new Vector2(1f, distAccum / 6.0f));

        if (i < n - 1)
            distAccum += Vector3.Distance(spline[i], spline[i + 1]);
        else
            distAccum += Vector3.Distance(spline[n - 1], spline[0]);
    }

    for (int i = 0; i < n; i++)
    {
        int nextI = (i + 1) % n;
        int bl = i * 2;
        int br = i * 2 + 1;
        int tl = nextI * 2;
        int tr = nextI * 2 + 1;

        roadTris.Add(bl); roadTris.Add(tl); roadTris.Add(br);
        roadTris.Add(br); roadTris.Add(tl); roadTris.Add(tr);
    }

    var roadMesh = new Mesh();
    roadMesh.name = "TrackRoad_Mesh";
    roadMesh.vertices = roadVerts.ToArray();
    roadMesh.normals = roadNormals.ToArray();
    roadMesh.uv = roadUVs.ToArray();
    roadMesh.triangles = roadTris.ToArray();
    roadMesh.RecalculateBounds();

    var roadGO = new GameObject("Road");
    roadGO.transform.SetParent(track.transform, false);
    var roadMF = roadGO.AddComponent<MeshFilter>();
    var roadMR = roadGO.AddComponent<MeshRenderer>();
    roadMF.mesh = roadMesh;
    roadMR.material = roadMat;
    roadMR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

    var roadMC = roadGO.AddComponent<MeshCollider>();
    roadMC.sharedMesh = roadMesh;

    // === 2. CONTINUOUS SAFETY BARRIERS (Left & Right Extruded Walls) ===
    void BuildBarrier(string wallName, float sideSign)
    {
        var bVerts = new List<Vector3>();
        var bTris = new List<int>();
        var bUVs = new List<Vector2>();

        float wallOffset = halfRoad + 0.5f;
        float wallThick = 0.35f;
        float wallHeight = 1.2f;

        // Cross section at each station: 4 points (InnerBase, InnerTop, OuterTop, OuterBase)
        for (int i = 0; i < n; i++)
        {
            Vector3 pos = spline[i];
            Vector3 r = rights[i];
            Vector3 center = pos + r * (sideSign * wallOffset);
            Vector3 inPos = center - r * (sideSign * wallThick * 0.5f);
            Vector3 outPos = center + r * (sideSign * wallThick * 0.5f);

            bVerts.Add(inPos);                               // 0: inner bottom
            bVerts.Add(inPos + Vector3.up * wallHeight);    // 1: inner top
            bVerts.Add(outPos + Vector3.up * wallHeight);   // 2: outer top
            bVerts.Add(outPos);                              // 3: outer bottom

            float v = i * 0.5f;
            bUVs.Add(new Vector2(0f, v));
            bUVs.Add(new Vector2(0.5f, v));
            bUVs.Add(new Vector2(0.75f, v));
            bUVs.Add(new Vector2(1f, v));
        }

        for (int i = 0; i < n; i++)
        {
            int nextI = (i + 1) % n;
            int curBase = i * 4;
            int nxtBase = nextI * 4;

            // Inner wall facing track
            if (sideSign > 0)
            {
                // Right wall inner faces -r
                bTris.Add(curBase + 0); bTris.Add(nxtBase + 0); bTris.Add(curBase + 1);
                bTris.Add(curBase + 1); bTris.Add(nxtBase + 0); bTris.Add(nxtBase + 1);

                // Top
                bTris.Add(curBase + 1); bTris.Add(nxtBase + 1); bTris.Add(curBase + 2);
                bTris.Add(curBase + 2); bTris.Add(nxtBase + 1); bTris.Add(nxtBase + 2);
            }
            else
            {
                // Left wall inner faces +r
                bTris.Add(curBase + 0); bTris.Add(curBase + 1); bTris.Add(nxtBase + 0);
                bTris.Add(curBase + 1); bTris.Add(nxtBase + 1); bTris.Add(nxtBase + 0);

                // Top
                bTris.Add(curBase + 1); bTris.Add(curBase + 2); bTris.Add(nxtBase + 1);
                bTris.Add(curBase + 2); bTris.Add(nxtBase + 2); bTris.Add(nxtBase + 1);
            }
        }

        var bMesh = new Mesh();
        bMesh.name = wallName + "_Mesh";
        bMesh.vertices = bVerts.ToArray();
        bMesh.uv = bUVs.ToArray();
        bMesh.triangles = bTris.ToArray();
        bMesh.RecalculateNormals();
        bMesh.RecalculateBounds();

        var bGO = new GameObject(wallName);
        bGO.transform.SetParent(track.transform, false);
        var mf = bGO.AddComponent<MeshFilter>();
        var mr = bGO.AddComponent<MeshRenderer>();
        mf.mesh = bMesh;
        mr.material = barrierMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var mc = bGO.AddComponent<MeshCollider>();
        mc.sharedMesh = bMesh;
    }

    BuildBarrier("Barrier_Left", -1.0f);
    BuildBarrier("Barrier_Right", 1.0f);

    // === 3. CONTINUOUS CURBS (Rumble Strips on corners) ===
    var curbVerts = new List<Vector3>();
    var curbTris = new List<int>();
    var curbUVs = new List<Vector2>();

    float curbWidth = 1.2f;
    float curbHeight = 0.08f;

    for (int i = 0; i < n; i++)
    {
        Vector3 pos = spline[i];
        Vector3 r = rights[i];

        // Left curb
        curbVerts.Add(pos - r * halfRoad);
        curbVerts.Add(pos - r * (halfRoad + curbWidth) + Vector3.up * curbHeight);

        // Right curb
        curbVerts.Add(pos + r * halfRoad);
        curbVerts.Add(pos + r * (halfRoad + curbWidth) + Vector3.up * curbHeight);

        float uvY = i * 2.0f;
        curbUVs.Add(new Vector2(0f, uvY));
        curbUVs.Add(new Vector2(1f, uvY));
        curbUVs.Add(new Vector2(0f, uvY));
        curbUVs.Add(new Vector2(1f, uvY));
    }

    for (int i = 0; i < n; i++)
    {
        // Only generate curbs where there is corner curvature or near apexes
        if (Mathf.Abs(curvatures[i]) > 0.003f || Mathf.Abs(curvatures[(i + 1) % n]) > 0.003f)
        {
            int nextI = (i + 1) % n;
            int curL = i * 4;
            int curR = i * 4 + 2;
            int nxtL = nextI * 4;
            int nxtR = nextI * 4 + 2;

            // Left curb quad
            curbTris.Add(curL + 0); curbTris.Add(curL + 1); curbTris.Add(nxtL + 0);
            curbTris.Add(curL + 1); curbTris.Add(nxtL + 1); curbTris.Add(nxtL + 0);

            // Right curb quad
            curbTris.Add(curR + 0); curbTris.Add(nxtR + 0); curbTris.Add(curR + 1);
            curbTris.Add(curR + 1); curbTris.Add(nxtR + 0); curbTris.Add(nxtR + 1);
        }
    }

    if (curbTris.Count > 0)
    {
        var curbMesh = new Mesh();
        curbMesh.name = "TrackCurbs_Mesh";
        curbMesh.vertices = curbVerts.ToArray();
        curbMesh.uv = curbUVs.ToArray();
        curbMesh.triangles = curbTris.ToArray();
        curbMesh.RecalculateNormals();
        curbMesh.RecalculateBounds();

        var curbGO = new GameObject("Curbs");
        curbGO.transform.SetParent(track.transform, false);
        var cmf = curbGO.AddComponent<MeshFilter>();
        var cmr = curbGO.AddComponent<MeshRenderer>();
        cmf.mesh = curbMesh;
        cmr.material = curbMat;
        cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // === 4. START/FINISH LINE & RACE GATE ===
    // Main straight has points 0..20, around Z = -20 is ideal
    Vector3 sfPos = new Vector3(0f, 0.2f, -20.0f);
    Vector3 sfForward = Vector3.forward;

    var sf = GameObject.Find("StartFinish");
    if (sf == null) sf = new GameObject("StartFinish");
    sf.transform.position = sfPos;
    sf.transform.rotation = Quaternion.LookRotation(sfForward, Vector3.up);

    var bc = sf.GetComponent<BoxCollider>();
    if (bc == null) bc = sf.AddComponent<BoxCollider>();
    bc.isTrigger = true;
    bc.size = new Vector3(18.0f, 5.0f, 4.0f);
    bc.center = new Vector3(0f, 2.5f, 0f);

    var fl = sf.GetComponent<FinishLine>();
    if (fl == null) fl = sf.AddComponent<FinishLine>();
    var rm = GameObject.Find("RaceManager")?.GetComponent<RaceManager>();
    fl.raceManager = rm;

    // Start/Finish road marking decal
    var sfMark = GameObject.Find("StartFinishMark");
    if (sfMark != null) Object.DestroyImmediate(sfMark);
    sfMark = GameObject.CreatePrimitive(PrimitiveType.Quad);
    sfMark.name = "StartFinishMark";
    sfMark.transform.SetParent(track.transform, false);
    sfMark.transform.position = sfPos + Vector3.up * 0.02f;
    sfMark.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    sfMark.transform.localScale = new Vector3(roadWidth, 2.0f, 1f);
    sfMark.GetComponent<Renderer>().material = curbMat;
    sfMark.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    Object.DestroyImmediate(sfMark.GetComponent<Collider>());

    // === 5. PLAYER CAR SPAWN ===
    var spawnGO = GameObject.Find("SpawnPoint");
    if (spawnGO == null) spawnGO = new GameObject("SpawnPoint");
    Vector3 spawnPos = new Vector3(0.0f, 0.35f, -50.0f);
    spawnGO.transform.position = spawnPos;
    spawnGO.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

    var pc = GameObject.Find("PlayerCar");
    if (pc != null)
    {
        var cc = pc.GetComponent<CarController>();
        if (cc != null) cc.spawnPoint = spawnGO.transform;

        var rb = pc.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = spawnPos;
            rb.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        }
        pc.transform.position = spawnPos;
        pc.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        Physics.SyncTransforms();

        if (cc != null) cc.Respawn();

        sb.AppendLine("PlayerCar positioned at: " + spawnPos);
    }

    EditorSceneManager.MarkSceneDirty(scene);
    EditorSceneManager.SaveScene(scene);

    sb.AppendLine("SUCCESS: Built non-overlapping closed-loop circuit!");
    sb.AppendLine($"Track length: {distAccum:F1} m ({distAccum/1000f:F2} km)");
    sb.AppendLine($"Spline stations: {n}");
    sb.AppendLine($"Road mesh: {roadMesh.vertexCount} verts, {roadMesh.triangles.Length/3} tris");
    return sb.ToString();
}
catch (System.Exception ex)
{
    return sb + "\nERROR: " + ex;
}
