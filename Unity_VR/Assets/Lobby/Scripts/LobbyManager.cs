using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class LobbyManager : MonoBehaviour
{
    [Header("Lobby Panels")]
    public GameObject introductionPanel;
    public GameObject safetyPanel;
    public GameObject consentPanel;
    public GameObject calibrationPanel;
    public GameObject readyPanel;

    [Header("Events")]
    public UnityEvent onStartRequested = new UnityEvent();

    private GameObject currentPanel;

    private bool safetyTransitionRunning;
    private bool startRequested;

    private void Start()
    {
        ShowPanel(introductionPanel);
    }

    private void ShowPanel(GameObject panel)
    {
        introductionPanel.SetActive(false);
        safetyPanel.SetActive(false);
        consentPanel.SetActive(false);
        calibrationPanel.SetActive(false);
        readyPanel.SetActive(false);

        currentPanel = panel;
        currentPanel.SetActive(true);
    }

    public void ShowSafety()
    {
        if (currentPanel != introductionPanel)
            return;

        ShowPanel(safetyPanel);
    }

    public void ConfirmSafety()
    {
        if (currentPanel != safetyPanel ||
            safetyTransitionRunning)
            return;

        safetyTransitionRunning = true;

        StartCoroutine(SafetyTransition());
    }

    private IEnumerator SafetyTransition()
    {
        yield return new WaitForSecondsRealtime(1f);

        if (currentPanel == safetyPanel)
            ShowPanel(consentPanel);

        safetyTransitionRunning = false;
    }

    public void ConfirmConsent()
    {
        if (currentPanel != consentPanel)
            return;

        ShowPanel(calibrationPanel);
    }

    public void FinishCalibration()
    {
        if (currentPanel != calibrationPanel)
            return;

        ShowPanel(readyPanel);
    }

    public void StartExperience()
    {
        if (currentPanel != readyPanel || startRequested)
            return;

        startRequested = true;

        Debug.Log("[Jojo] Utilizatorul a solicitat pornirea experientei.");

        onStartRequested.Invoke();
    }
}