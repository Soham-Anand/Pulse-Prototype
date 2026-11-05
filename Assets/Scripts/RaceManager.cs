using UnityEngine;
using UnityEngine.InputSystem;

public class RaceManager : MonoBehaviour
{
    public CarController playerCar;
    public HUD hud;
    public int totalLaps = 3;

    private int currentLap = 1;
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
            hud.StartLap();
        }
        raceStarted = true;
    }

    void Update()
    {
        if (!raceStarted || raceFinished) return;

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            playerCar.Respawn();
        }
    }

    public void OnCheckpointPassed()
    {
        if (hud != null) hud.FinishLap();
        currentLap++;
        if (currentLap > totalLaps)
        {
            raceFinished = true;
            if (hud != null) hud.StopLap();
            Debug.Log("Race finished!");
        }
    }

    public int GetCurrentLap() => currentLap;
}
