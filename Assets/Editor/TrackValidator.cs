using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Pulse > Validate Track
//
// Sweeps a car-sized box along the whole circuit looking for anything solid on the
// racing surface (like the old invisible walls), checks the asphalt has no holes or
// steps, and checks barrier placement. Writes Logs/PulseTrackReport.txt.
public static class TrackValidator
{
    const float ClearHeight = 1.8f;      // box from 0.2 m to 2.0 m above the surface
    const float MaxStep = 0.03f;         // m between neighbouring stations

    [MenuItem("Pulse/Validate Track", priority = 2)]
    public static void ValidateMenu()
    {
        string text = Validate();
        PulseAssets.WriteReport("PulseTrackReport.txt", text);
    }

    public static string Validate()
    {
        var sb = new StringBuilder("Pulse > Validate Track\n");
        int problems = 0;

        var path = Object.FindAnyObjectByType<TrackPath>();
        if (path == null || path.Count < 3)
        {
            sb.AppendLine("FAIL  No TrackPath in the scene. Run Pulse > Rebuild Track first.");
            Debug.LogError(sb.ToString());
            return sb.ToString();
        }

        foreach (var root in path.gameObject.scene.GetRootGameObjects())
        {
            if (root.name.StartsWith("Wall"))
            {
                sb.AppendLine($"FAIL  Leftover boundary wall in the scene: {root.name}");
                problems++;
            }
        }

        Physics.SyncTransforms();
        var car = Object.FindAnyObjectByType<CarController>();
        var carColliders = car != null ? new HashSet<Collider>(car.GetComponentsInChildren<Collider>(true)) : new HashSet<Collider>();
        float lane = path.halfWidth + path.curbWidth - 0.2f;
        var buffer = new Collider[32];
        var obstacles = new Dictionary<Collider, List<int>>();

        // 1. Nothing solid above the racing surface.
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 up = path.Up(i);
            Vector3 c = path.center[i] + up * (0.2f + ClearHeight * 0.5f);
            Quaternion rot = Quaternion.LookRotation(path.Tangent(i), up);
            int hits = Physics.OverlapBoxNonAlloc(c, new Vector3(lane, ClearHeight * 0.5f, path.spacing * 0.5f), buffer, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits; h++)
            {
                var col = buffer[h];
                if (carColliders.Contains(col) || col.GetComponentInParent<TrackSurface>() != null) continue;
                if (!obstacles.TryGetValue(col, out var list)) obstacles[col] = list = new List<int>();
                list.Add(i);
            }
        }
        foreach (var kv in obstacles)
        {
            int first = kv.Value[0];
            sb.AppendLine($"FAIL  '{Path(kv.Key.transform)}' blocks the track at {first * path.spacing:F0} m ({kv.Value.Count} stations), near {path.center[first]}");
            problems++;
        }

        // 2. Continuous asphalt: rays down across the width at every station.
        int holes = 0, steps = 0;
        float[] lanes = { -0.9f, -0.6f, -0.3f, 0f, 0.3f, 0.6f, 0.9f };
        var prev = new float[lanes.Length];
        var have = new bool[lanes.Length];
        for (int i = 0; i <= path.Count; i++)
        {
            int k = path.Wrap(i);
            Vector3 up = path.Up(k);
            for (int l = 0; l < lanes.Length; l++)
            {
                Vector3 p = path.center[k] + path.right[k] * (lanes[l] * path.halfWidth);
                bool found = FirstHitIgnoring(p + up * 3f, -up, 3.5f, carColliders, out RaycastHit hit);
                var surface = found ? hit.collider.GetComponentInParent<TrackSurface>() : null;
                if (surface == null || surface.surfaceName != "Asphalt")
                {
                    if (holes++ < 5) sb.AppendLine($"FAIL  No asphalt under {p} (station {k}, lane {lanes[l]:+0.0;-0.0;0})" +
                                                   (hit.collider != null ? $", hit '{hit.collider.name}' instead" : ""));
                    have[l] = false;
                    continue;
                }
                if (have[l] && Mathf.Abs(hit.point.y - prev[l]) > MaxStep + Mathf.Abs(path.center[k].y - path.center[path.Wrap(k - 1)].y))
                {
                    if (steps++ < 5) sb.AppendLine($"FAIL  Step of {Mathf.Abs(hit.point.y - prev[l]) * 100f:F1} cm at {hit.point} (station {k})");
                }
                prev[l] = hit.point.y;
                have[l] = true;
            }
        }
        if (holes > 0) { sb.AppendLine($"FAIL  {holes} asphalt sample points have no road under them."); problems++; }
        if (steps > 0) { sb.AppendLine($"FAIL  {steps} steps larger than {MaxStep * 100f:F0} cm in the road surface."); problems++; }

        // 3. Barriers leave room for the curbs and some runoff.
        float minRoom = path.halfWidth + path.curbWidth + 2f - 0.01f;
        float minL = path.barrierLeft.Min(), minR = path.barrierRight.Min();
        if (minL < minRoom || minR < minRoom)
        {
            sb.AppendLine($"FAIL  Barrier only {Mathf.Min(minL, minR):F1} m from the centre line (needs {minRoom:F1} m).");
            problems++;
        }

        // 4. Start/finish gate sits on the track.
        var finish = Object.FindAnyObjectByType<FinishLine>();
        if (finish == null) { sb.AppendLine("FAIL  No FinishLine in the scene."); problems++; }
        else
        {
            int si = path.Closest(finish.transform.position);
            float off = Vector3.Distance(finish.transform.position, path.center[si]);
            if (off > 1f) { sb.AppendLine($"FAIL  Start/finish gate is {off:F1} m off the centre line."); problems++; }
        }

        sb.AppendLine($"Checked {path.Count} stations over {path.length:F0} m: " +
                      $"{(problems == 0 ? "PASS, nothing blocks the track" : $"{problems} problem(s)")}. " +
                      $"Barriers {Mathf.Min(minL, minR):F1}–{Mathf.Max(path.barrierLeft.Max(), path.barrierRight.Max()):F1} m from centre.");

        if (problems == 0) Debug.Log(sb.ToString());
        else Debug.LogError(sb.ToString());
        return sb.ToString();
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

    static bool FirstHitIgnoring(Vector3 origin, Vector3 dir, float distance, HashSet<Collider> ignore, out RaycastHit best)
    {
        best = default;
        float bestD = float.MaxValue;
        foreach (var h in Physics.RaycastAll(origin, dir, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (ignore.Contains(h.collider) || h.distance >= bestD) continue;
            best = h;
            bestD = h.distance;
        }
        return bestD < float.MaxValue;
    }
}
