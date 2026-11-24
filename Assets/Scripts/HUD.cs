using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    public CarController car;
    public Text speedText;
    public Text lapTimeText;
    public Text bestLapText;

    [Header("Racing feel")]
    public Text gearText;
    public Image rpmBar;
    public Image rpmBarBg;
    public Image rpmRedlineMarker;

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
        if (car != null)
        {
            if (speedText != null)
                speedText.text = car.SpeedKmh.ToString("0");

            if (gearText != null)
                gearText.text = car.IsShifting ? "·" : car.CurrentGear.ToString();

            if (rpmBar != null)
            {
                float rpmNorm = Mathf.Clamp01((car.Rpm - 900f) / (9000f - 900f));
                rpmBar.fillAmount = rpmNorm;
                // color: white -> yellow -> red near redline
                if (rpmNorm < 0.6f) rpmBar.color = new Color(0.85f, 0.9f, 1f, 1f);
                else if (rpmNorm < 0.85f) rpmBar.color = Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.85f, 0.9f, 1f), (0.85f - rpmNorm) / 0.25f);
                else rpmBar.color = Color.Lerp(new Color(1f, 0.15f, 0.1f), new Color(1f, 0.85f, 0.2f), (1f - rpmNorm) / 0.15f);
            }
        }

        if (lapRunning)
        {
            float t = Time.time - lapStart;
            if (lapTimeText != null) lapTimeText.text = "LAP  " + FormatTime(t);
        }

        if (bestLapText != null && bestLap < float.MaxValue)
        {
            bestLapText.text = "BEST  " + FormatTime(bestLap);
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
