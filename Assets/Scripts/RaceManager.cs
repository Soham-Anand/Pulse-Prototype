using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class RaceManager : MonoBehaviour
{
    public CarController playerCar;
    public HUD hud;
    public int totalLaps = 3;
    public Text lapCountText;

    private int crossings = 0;   // start/finish gate crossings this session
    private bool raceStarted = false;
    private bool raceFinished = false;

    void Start()
    {
        if (playerCar != null)
        {
            playerCar.Respawn();
        }
        if (hud != null)
        {
            hud.StartLap(); // timer runs from spawn; first gate pass resets it properly
        }
        UpdateLapText("Lap 1/" + totalLaps);
        raceStarted = true;
    }

    void Update()
    {
        if (!raceStarted || raceFinished) return;

        if (playerCar != null && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            playerCar.Respawn();
        }
    }

    void UpdateLapText(string s)
    {
        if (lapCountText != null) lapCountText.text = s;
    }

    // Called by FinishLine when the start/finish trigger fires.
    public void OnCarCrossedLine(Collider other)
    {
        if (!raceStarted || raceFinished || playerCar == null) return;
        if (!other.transform.IsChildOf(playerCar.transform)) return;

        // Ignore wrong-way crossings: count only passes in the gate's forward direction.
        var rb = other.attachedRigidbody;
        Vector3 vel = rb != null ? rb.linearVelocity : playerCar.transform.forward;
        if (Vector3.Dot(vel, transform.forward) <= 0f) return;

        OnCheckpointPassed();
    }

    public void OnCheckpointPassed()
    {
        crossings++;
        if (crossings == 1)
        {
            // First pass of the line begins lap 1 for real — restart the timer.
            if (hud != null) hud.StartLap();
            UpdateLapText("Lap 1/" + totalLaps);
            return;
        }

        int completedLap = crossings - 1;
        if (hud != null) hud.FinishLap();
        if (completedLap >= totalLaps)
        {
            raceFinished = true;
            if (hud != null) hud.StopLap();
            UpdateLapText("Finish!");
            Debug.Log("Race finished! " + completedLap + " laps completed.");
        }
        else
        {
            UpdateLapText("Lap " + (completedLap + 1) + "/" + totalLaps);
        }
    }

    public int GetCurrentLap()
    {
        if (crossings == 0) return 1;            // still rolling to the start line
        if (raceFinished) return totalLaps;
        return Mathf.Min(crossings, totalLaps);  // after N crossings we are driving lap N
    }
}
