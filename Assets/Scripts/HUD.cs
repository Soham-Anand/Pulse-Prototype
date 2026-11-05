using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    public CarController car;
    public Text speedText;
    public Text lapTimeText;
    public Text bestLapText;

    private float lapStart = 0f;
    private float bestLap = float.MaxValue;
    private bool lapRunning = false;

    void Start()
    {
        if (speedText == null || lapTimeText == null || bestLapText == null)
        {
            Debug.LogWarning("HUD: Assign UI Text fields!");
        }
    }

    void Update()
    {
        if (car != null && speedText != null)
        {
            speedText.text = car.SpeedKmh.ToString("0") + " km/h";
        }

        if (lapRunning)
        {
            float t = Time.time - lapStart;
            if (lapTimeText != null) lapTimeText.text = "Lap: " + FormatTime(t);
        }

        if (bestLapText != null && bestLap < float.MaxValue)
        {
            bestLapText.text = "Best: " + FormatTime(bestLap);
        }
    }

    public void StartLap()
    {
        lapStart = Time.time;
        lapRunning = true;
    }

    public void FinishLap()
    {
        if (!lapRunning) return;
        float t = Time.time - lapStart;
        if (t < bestLap) bestLap = t;
        lapStart = Time.time;
    }

    public void StopLap()
    {
        lapRunning = false;
    }

    string FormatTime(float t)
    {
        int m = (int)(t / 60f);
        float s = t % 60f;
        return m.ToString("0") + ":" + s.ToString("00.000");
    }
}
