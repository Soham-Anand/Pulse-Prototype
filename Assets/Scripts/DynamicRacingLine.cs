using UnityEngine;
using UnityEngine.InputSystem;

// Pulse toggleable Dynamic Braking-Zone Racing Line ([L] key).
// Projects an apex-hugging ribbon 180 m ahead of the player car and colors each
// segment live against the car's current speed vs. safe corner/braking speed:
//   Green = flat out, Amber = lift/prepare, Red = hard braking.
public class DynamicRacingLine : MonoBehaviour
{
    public CarController car;
    public TrackPath path;
    public HUD hud;
    public bool lineEnabled = true;

    const int SegmentCount = 90;       // ~180 m ahead at 2 m spacing
    const float RibbonHalfWidth = 0.36f;
    const float LiftAboveRoad = 0.032f;

    private MeshFilter mf;
    private MeshRenderer mr;
    private Mesh mesh;
    private Vector3[] verts;
    private Color[] colors;
    private int[] tris;
    private float[] apexOffset;
    private float[] cornerSpeed;
    private int lastStation = -1;

    void Start()
    {
        if (car == null) car = Object.FindAnyObjectByType<CarController>();
        if (path == null) path = Object.FindAnyObjectByType<TrackPath>();
        if (hud == null) hud = Object.FindAnyObjectByType<HUD>();
        if (path == null || path.Count < 10) { enabled = false; return; }

        PrecomputeIdealLine();
        BuildMeshObject();
    }

    void PrecomputeIdealLine()
    {
        int n = path.Count;
        apexOffset = new float[n];
        cornerSpeed = new float[n];
        float maxLat = Mathf.Max(1.5f, path.halfWidth - 2.1f);

        for (int i = 0; i < n; i++)
        {
            float k = path.curvature[i];
            float kAhead = path.curvature[path.Wrap(i + 12)];
            apexOffset[i] = Mathf.Clamp(k * 250f - kAhead * 80f, -maxLat * 0.80f, maxLat * 0.80f);
            float absK = Mathf.Abs(k);
            cornerSpeed[i] = absK > 1e-4f ? Mathf.Sqrt(1.02f * 9.81f / absK) : 95f;
        }
        apexOffset = TrackGeometry.SmoothClosed(apexOffset, 8, 2);
    }

    void BuildMeshObject()
    {
        var go = new GameObject("Pulse_DynamicRacingLine");
        go.transform.SetParent(transform, false);
        mf = go.AddComponent<MeshFilter>();
        mr = go.AddComponent<MeshRenderer>();

        // Sprites/Default natively renders vertex colors + alpha cleanly in URP
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(shader);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        int vCount = (SegmentCount + 1) * 2;
        verts = new Vector3[vCount];
        colors = new Color[vCount];
        tris = new int[SegmentCount * 6];
        for (int s = 0; s < SegmentCount; s++)
        {
            int v = s * 2;
            int t = s * 6;
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
            tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }

        mesh = new Mesh { name = "DynamicRacingLineMesh" };
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.triangles = tris;
        mf.sharedMesh = mesh;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
        {
            lineEnabled = !lineEnabled;
            if (hud != null) hud.ShowCameraToast(lineEnabled ? "RACING LINE: ON" : "RACING LINE: OFF");
        }

        bool show = lineEnabled && car != null && path != null && !car.overrideInputs && (hud == null || hud.IsHudVisible);
        if (mr != null && mr.enabled != show) mr.enabled = show;
        if (!show) return;

        lastStation = path.Closest(car.transform.position, lastStation);
        float carSpeed = car.SpeedKmh / 3.6f;

        // Backward braking envelope from far end of horizon back toward the car
        const float brakeDecel = 1.05f * 9.81f;
        float runningAllowed = 95f;
        var allowedSpeed = new float[SegmentCount + 1];
        for (int s = SegmentCount; s >= 0; s--)
        {
            int st = path.Wrap(lastStation + 3 + s);
            runningAllowed = Mathf.Min(cornerSpeed[st], Mathf.Sqrt(runningAllowed * runningAllowed + 2f * brakeDecel * path.spacing));
            allowedSpeed[s] = runningAllowed;
        }

        Color colGreen = new Color(0.14f, 0.88f, 0.45f, 1f);
        Color colAmber = new Color(1.00f, 0.78f, 0.12f, 1f);
        Color colRed = new Color(0.96f, 0.14f, 0.12f, 1f);

        for (int s = 0; s <= SegmentCount; s++)
        {
            int st = path.Wrap(lastStation + 3 + s);
            Vector3 up = path.Up(st);
            Vector3 right = path.right[st];
            Vector3 center = path.center[st] + right * apexOffset[st] + up * LiftAboveRoad;

            verts[s * 2] = center - right * RibbonHalfWidth;
            verts[s * 2 + 1] = center + right * RibbonHalfWidth;

            // Compare car speed vs. allowed speed at this point along the braking zone
            float excess = carSpeed - allowedSpeed[s];
            Color c;
            if (excess <= -3.5f) c = colGreen;
            else if (excess < 1.5f) c = Color.Lerp(colGreen, colAmber, (excess + 3.5f) / 5.0f);
            else c = Color.Lerp(colAmber, colRed, Mathf.Clamp01((excess - 1.5f) / 6.0f));

            // Soft fade-in near car nose and fade-out at horizon
            float fadeIn = Mathf.Clamp01(s / 5f);
            float fadeOut = Mathf.Clamp01((SegmentCount - s) / 14f);
            c.a = 0.72f * fadeIn * fadeOut;

            colors[s * 2] = c;
            colors[s * 2 + 1] = c;
        }

        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }
}
