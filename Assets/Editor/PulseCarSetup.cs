using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// Pulse > Apply Car Setup
//
// Configures the PlayerCar as the Torche Torso: CarController tuning, Rigidbody mass,
// centre of mass and inertia, suspension, and a compound body collider sized from
// the car model. Everything is recorded for Undo. Save the scene afterwards.
public static class PulseCarSetup
{
    // 1435 kg kerb weight (DCT), 39/61 rear-biased weight split,
    // centre of mass 0.45 m above the road, inertia from the body size.
    public const float Mass = 1435f;
    public const float FrontWeightShare = 0.39f;
    public const float ComHeightAboveRoad = 0.45f;
    public static readonly Vector3 Inertia = new Vector3(2100f, 2300f, 550f); // pitch, yaw, roll (kg·m²)

    // Suspension: natural frequency and damping ratio per axle (estimates for a track-focused road car).
    const float FrontHz = 2.2f, RearHz = 2.4f, DampingRatio = 0.6f;
    const float FrontWheelMass = 22f, RearWheelMass = 25f;

    const string PhysicsFolder = "Assets/Physics";
    const string CollidersName = "BodyColliders";

    // CarController fields that hold scene references or personal settings and must survive a reset.
    static readonly HashSet<string> Preserve = new HashSet<string>
    {
        "frontLeft", "frontRight", "rearLeft", "rearRight",
        "visualFL", "visualFR", "visualRL", "visualRR",
        "caliperFL", "caliperFR", "caliperRL", "caliperRR",
        "spawnPoint", "engineVolume", "m_Script"
    };

    [MenuItem("Pulse/Apply Car Setup", priority = 0)]
    public static void Apply()
    {
        var car = Object.FindAnyObjectByType<CarController>();
        if (car == null)
        {
            EditorUtility.DisplayDialog("Pulse", "No CarController found in the open scene.", "OK");
            return;
        }
        var report = new StringBuilder("Pulse > Apply Car Setup\n");
        Undo.SetCurrentGroupName("Apply Car Setup");
        int group = Undo.GetCurrentGroup();

        ResetControllerToDefaults(car, report);
        var rb = car.GetComponent<Rigidbody>();
        float groundY = EstimateGroundY(car);
        ConfigureWheels(car, report);
        ConfigureRigidbody(car, rb, groundY, report);
        BuildBodyColliders(car, groundY, report);

        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        report.AppendLine("Done. Save the scene (Ctrl/Cmd+S) to keep these changes.");
        Debug.Log(report.ToString());
        PulseAssets.WriteReport("PulseSetupReport.txt", report.ToString());
    }

    // Copies every tuning field from a fresh CarController, keeping references.
    static void ResetControllerToDefaults(CarController car, StringBuilder report)
    {
        var temp = new GameObject("PulseCarDefaults") { hideFlags = HideFlags.HideAndDontSave };
        var fresh = temp.AddComponent<CarController>();
        try
        {
            var src = new SerializedObject(fresh);
            var dst = new SerializedObject(car);
            var it = src.GetIterator();
            int copied = 0;
            if (it.NextVisible(true))
            {
                do
                {
                    if (Preserve.Contains(it.name)) continue;
                    dst.CopyFromSerializedProperty(it);
                    copied++;
                } while (it.NextVisible(false));
            }
            dst.ApplyModifiedProperties();
            report.AppendLine($"CarController: reset {copied} tuning fields to Torche Torso defaults (wheel, visual and spawn references kept).");
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    // Road height under the car in its local space, from the wheel colliders at rest.
    static float EstimateGroundY(CarController car)
    {
        float sum = 0f;
        int n = 0;
        foreach (var wc in new[] { car.frontLeft, car.frontRight, car.rearLeft, car.rearRight })
        {
            if (wc == null) continue;
            Vector3 local = car.transform.InverseTransformPoint(wc.transform.position);
            float restCompression = wc.suspensionDistance * (1f - wc.suspensionSpring.targetPosition);
            sum += local.y - restCompression - wc.radius;
            n++;
        }
        return n > 0 ? sum / n : 0f;
    }

    static void ConfigureWheels(CarController car, StringBuilder report)
    {
        float frontCorner = Mass * FrontWeightShare * 0.5f;
        float rearCorner = Mass * (1f - FrontWeightShare) * 0.5f;
        Configure(car.frontLeft, frontCorner, FrontHz, FrontWheelMass);
        Configure(car.frontRight, frontCorner, FrontHz, FrontWheelMass);
        Configure(car.rearLeft, rearCorner, RearHz, RearWheelMass);
        Configure(car.rearRight, rearCorner, RearHz, RearWheelMass);

        if (car.frontLeft != null && car.rearLeft != null && car.frontRight != null)
        {
            Undo.RecordObject(car, "Apply Car Setup");
            Vector3 fl = car.transform.InverseTransformPoint(car.frontLeft.transform.position);
            Vector3 fr = car.transform.InverseTransformPoint(car.frontRight.transform.position);
            Vector3 rl = car.transform.InverseTransformPoint(car.rearLeft.transform.position);
            car.wheelbase = fl.z - rl.z;
            car.trackWidth = fr.x - fl.x;
            report.AppendLine($"Geometry from wheel positions: wheelbase {car.wheelbase:F3} m, front track {car.trackWidth:F3} m.");
        }

        void Configure(WheelCollider wc, float cornerMass, float hz, float wheelMass)
        {
            if (wc == null) return;
            Undo.RecordObject(wc, "Apply Car Setup");
            float w = 2f * Mathf.PI * hz;
            var spring = wc.suspensionSpring;
            spring.spring = Mathf.Round(cornerMass * w * w / 100f) * 100f;
            spring.damper = Mathf.Round(2f * DampingRatio * Mathf.Sqrt(spring.spring * cornerMass) / 10f) * 10f;
            spring.targetPosition = 0.5f;
            wc.suspensionSpring = spring;
            wc.mass = wheelMass;
            // WheelCollider damping is a torque proportional to wheel speed; 0.25 costs ~60 kW at 300 km/h.
            wc.wheelDampingRate = 0.02f;
            report.AppendLine($"{wc.name}: spring {spring.spring:F0} N/m, damper {spring.damper:F0} N·s/m ({hz} Hz, ζ {DampingRatio}), wheel {wheelMass} kg");
        }
    }

    static void ConfigureRigidbody(CarController car, Rigidbody rb, float groundY, StringBuilder report)
    {
        if (rb == null) return;
        Undo.RecordObject(rb, "Apply Car Setup");
        rb.mass = Mass;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        float frontZ = 0f, rearZ = 0f;
        if (car.frontLeft != null && car.rearLeft != null)
        {
            frontZ = car.transform.InverseTransformPoint(car.frontLeft.transform.position).z;
            rearZ = car.transform.InverseTransformPoint(car.rearLeft.transform.position).z;
        }
        // Front axle carries FrontWeightShare, so the centre of mass sits that fraction of the wheelbase from the rear axle.
        float comZ = rearZ + FrontWeightShare * (frontZ - rearZ);
        float comX = 0f;
        if (car.frontLeft != null && car.frontRight != null)
            comX = (car.transform.InverseTransformPoint(car.frontLeft.transform.position).x +
                    car.transform.InverseTransformPoint(car.frontRight.transform.position).x) * 0.5f;

        rb.automaticCenterOfMass = false;
        rb.centerOfMass = new Vector3(comX, groundY + ComHeightAboveRoad, comZ);
        rb.automaticInertiaTensor = false;
        rb.inertiaTensor = Inertia;
        rb.inertiaTensorRotation = Quaternion.identity;
        report.AppendLine($"Rigidbody: {Mass} kg, centre of mass {rb.centerOfMass} (local; road at y {groundY:F3}), inertia {Inertia} kg·m².");
    }

    // Replaces the single box with a lower body, a cabin, and rounded bumpers, sized from the model.
    static void BuildBodyColliders(CarController car, float groundY, StringBuilder report)
    {
        var root = car.transform;
        var model = root.Find("GT3_P992");
        Bounds b = LocalRendererBounds(root, model != null ? model : root);
        if (b.size.sqrMagnitude < 0.01f)
        {
            report.AppendLine("Colliders: no renderers found under the car; kept the existing collider.");
            return;
        }

        var carMat = PulseAssets.PhysicsMaterial(PhysicsFolder, VehiclePhysicsMaterials.CreateCarBody());
        PulseAssets.PhysicsMaterial(PhysicsFolder, VehiclePhysicsMaterials.CreateBarrier());

        foreach (var old in root.GetComponents<Collider>())
            Undo.DestroyObjectImmediate(old);
        var oldGroup = root.Find(CollidersName);
        if (oldGroup != null) Undo.DestroyObjectImmediate(oldGroup.gameObject);

        var group = new GameObject(CollidersName);
        Undo.RegisterCreatedObjectUndo(group, "Apply Car Setup");
        group.transform.SetParent(root, false);

        float bottom = Mathf.Max(b.min.y, groundY + 0.10f);
        float top = b.max.y;
        float height = top - bottom;
        float width = b.size.x;
        float length = b.size.z;

        float lowerH = height * 0.45f;
        float r = Mathf.Min(lowerH * 0.5f, 0.3f);       // bumper radius
        float bodyY = bottom + lowerH * 0.5f;

        AddBox("Body", new Vector3(b.center.x, bodyY, b.center.z), new Vector3(width * 0.98f, lowerH, length - 2f * r));
        AddCapsule("FrontBumper", new Vector3(b.center.x, bottom + r, b.max.z - r), r, width * 0.94f);
        AddCapsule("RearBumper", new Vector3(b.center.x, bottom + r, b.min.z + r), r, width * 0.94f);
        float cabinH = height - lowerH;
        AddBox("Cabin", new Vector3(b.center.x, bottom + lowerH + cabinH * 0.5f, b.center.z - 0.08f * length),
            new Vector3(width * 0.72f, cabinH, length * 0.42f));

        report.AppendLine($"Colliders: model bounds {b.size.x:F2} × {b.size.y:F2} × {b.size.z:F2} m; " +
                          $"built Body, Cabin, FrontBumper, RearBumper with '{carMat.name}' material (bottom {bottom - groundY:F2} m above road).");

        void AddBox(string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(group.transform, false);
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            c.sharedMaterial = carMat;
        }

        void AddCapsule(string name, Vector3 center, float radius, float span)
        {
            var go = new GameObject(name);
            go.transform.SetParent(group.transform, false);
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 0; // along X
            c.center = center;
            c.radius = radius;
            c.height = span;
            c.sharedMaterial = carMat;
        }
    }

    // Torche Torso exterior size (m): width without mirrors, height, length.
    static readonly Vector3 RealSize = new Vector3(1.852f, 1.279f, 4.573f);

    // Car-local bounds of every mesh under the model, from mesh-space bounds so
    // the car's own rotation doesn't inflate them.
    static Bounds LocalRendererBounds(Transform space, Transform under)
    {
        bool any = false;
        var b = new Bounds();
        void Add(Transform t, Bounds mb)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                Vector3 local = space.InverseTransformPoint(t.TransformPoint(corner));
                if (!any) { b = new Bounds(local, Vector3.zero); any = true; }
                else b.Encapsulate(local);
            }
        }
        foreach (var mf in under.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() != null) Add(mf.transform, mf.sharedMesh.bounds);
        foreach (var smr in under.GetComponentsInChildren<SkinnedMeshRenderer>())
            Add(smr.transform, smr.localBounds);

        // Guard against stray geometry (ground planes, light cards) in the model.
        Vector3 max = RealSize * 1.2f;
        if (any && (b.size.x > max.x || b.size.y > max.y || b.size.z > max.z))
        {
            Debug.LogWarning($"Pulse: model bounds {b.size} look too large; using the default Torche Torso size {RealSize} instead.");
            b = new Bounds(new Vector3(b.center.x, b.min.y + RealSize.y * 0.5f, b.center.z), RealSize);
        }
        return b;
    }
}
