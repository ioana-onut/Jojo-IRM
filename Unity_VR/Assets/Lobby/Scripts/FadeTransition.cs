using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class FadeTransition : MonoBehaviour
{
    [Header("References")]
    public CanvasGroup fadeCanvasGroup;
    public AudioSource ambientMusic;

    [Header("Transition Settings")]
    public float fadeDuration = 2f;

    [Header("Events")]
    public UnityEvent onFadeCompleted = new UnityEvent();

    private bool isTransitioning;

    private void Awake()
    {
        if (fadeCanvasGroup != null)
            fadeCanvasGroup.alpha = 0f;
    }

    public void BeginFade()
    {
        if (!Application.isPlaying || isTransitioning)
            return;

        if (fadeCanvasGroup == null)
        {
            Debug.LogError("[Jojo] Fade Canvas Group lipseste.");
            return;
        }

        isTransitioning = true;

        StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        float elapsedTime = 0f;

        float initialVolume = ambientMusic != null
            ? ambientMusic.volume
            : 0f;

        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsedTime / fadeDuration
            );

            fadeCanvasGroup.alpha = progress;

            if (ambientMusic != null)
            {
                ambientMusic.volume = Mathf.Lerp(
                    initialVolume,
                    0f,
                    progress
                );
            }

            yield return null;
        }

        fadeCanvasGroup.alpha = 1f;

        if (ambientMusic != null)
        {
            ambientMusic.volume = 0f;
            ambientMusic.Stop();
        }

        Debug.Log("[Jojo] Tranzitia s-a finalizat.");

        onFadeCompleted.Invoke();
    }

#if UNITY_EDITOR
    [ContextMenu("Test Fade")]
    private void TestFade()
    {
        BeginFade();
    }
#endif
}