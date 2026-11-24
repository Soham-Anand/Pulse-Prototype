using UnityEngine;

// Attach to the start/finish trigger. Forwards trigger events to the RaceManager,
// which validates car ownership and travel direction.
public class FinishLine : MonoBehaviour
{
    public RaceManager raceManager;

    void OnTriggerEnter(Collider other)
    {
        if (raceManager == null) return;
        raceManager.OnCarCrossedLine(other);
    }
}
