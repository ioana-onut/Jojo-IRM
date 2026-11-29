using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class CalibrationTimer : MonoBehaviour
{
    [Header("UI")]
    public TMP_Text timerText;

    [Header("Timer Settings")]
    public float duration = 60f;

    [Header("Events")]
    public UnityEvent onTimerCompleted = new UnityEvent();

    private float remainingTime;
    private bool timerRunning;

    private void OnEnable()
    {
        remainingTime = duration;
        timerRunning = true;

        UpdateTimerText();
    }

    private void Update()
    {
        if (!timerRunning)
            return;

        remainingTime -= Time.unscaledDeltaTime;

        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            timerRunning = false;

            UpdateTimerText();

            Debug.Log("[Jojo] Perioada de relaxare s-a incheiat.");

            onTimerCompleted.Invoke();
            return;
        }

        UpdateTimerText();
    }

    private void UpdateTimerText()
    {
        int totalSeconds = Mathf.CeilToInt(remainingTime);

        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;

        timerText.text = $"{minutes:00}:{seconds:00}";
    }
}