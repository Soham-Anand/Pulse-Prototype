using System.Collections.Generic;
using UnityEngine;

// Attach to the start/finish trigger. Forwards trigger events to the RaceManager,
// which validates car ownership and travel direction.
//
// A car is built from several colliders, and each one fires its own OnTriggerEnter.
// Only the first collider of a rigidbody to enter counts as a crossing; the crossing
// re-arms once every collider of that rigidbody has left the trigger.
public class FinishLine : MonoBehaviour
{
    public RaceManager raceManager;

    private readonly Dictionary<Rigidbody, int> inside = new Dictionary<Rigidbody, int>();

    void OnTriggerEnter(Collider other)
    {
        var body = other.attachedRigidbody;
        if (body != null)
        {
            inside.TryGetValue(body, out int count);
            inside[body] = count + 1;
            if (count > 0) return;
        }
        if (raceManager != null) raceManager.OnCarCrossedLine(other, transform.forward);
    }

    void OnTriggerExit(Collider other)
    {
        var body = other.attachedRigidbody;
        if (body == null || !inside.TryGetValue(body, out int count)) return;
        if (count <= 1) inside.Remove(body);
        else inside[body] = count - 1;
    }
}
