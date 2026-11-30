using System.Collections;
using UnityEngine;

public class SunriseController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Skybox episodeSkybox;
    [SerializeField] private Light outsideLight;
    [SerializeField] private Light fillLight;

    // NOU: Referinta catre umbra.
    [SerializeField] private ShadowFigure shadowFigure;

    [Header("Sunrise Settings")]
    [SerializeField] private float sunriseDuration = 15f;

    [Header("Outside Light - Morning")]
    [SerializeField]
    private Color outsideMorningColor =
        new Color32(255, 214, 173, 255);

    [SerializeField] private float outsideMorningIntensity = 300f;

    [Header("Fill Light - Morning")]
    [SerializeField]
    private Color fillMorningColor =
        new Color32(216, 198, 184, 255);

    [SerializeField] private float fillIntensityMultiplier = 1.5f;

    private Material originalSkyboxMaterial;
    private Material runtimeSkyboxMaterial;

    private Color outsideNightColor;
    private float outsideNightIntensity;

    private Color fillNightColor;
    private float fillNightIntensity;

    // NOU: Opacitatea initiala a umbrei.
    private float shadowInitialAlpha;

    private bool sunriseStarted;
    private bool initialized;

    private void Awake()
    {
        if (episodeSkybox == null ||
            episodeSkybox.material == null ||
            outsideLight == null ||
            fillLight == null)
        {
            Debug.LogError(
                "[Jojo] Referintele SunriseController sunt incomplete."
            );

            return;
        }

        // Cream o copie temporara a materialului.
        originalSkyboxMaterial = episodeSkybox.material;

        runtimeSkyboxMaterial = new Material(
            originalSkyboxMaterial
        );

        episodeSkybox.material = runtimeSkyboxMaterial;

        // Salvam configuratia nocturna originala.
        outsideNightColor = outsideLight.color;
        outsideNightIntensity = outsideLight.intensity;

        fillNightColor = fillLight.color;
        fillNightIntensity = fillLight.intensity;

        runtimeSkyboxMaterial.SetFloat("_Blend", 0f);

        initialized = true;
    }

    public void StartSunrise()
    {
        if (!initialized || sunriseStarted)
            return;

        sunriseStarted = true;

        // NOU: Salvam opacitatea umbrei
        // in momentul inceperii rasaritului.
        if (shadowFigure != null)
        {
            shadowInitialAlpha = shadowFigure.maxAlpha;
        }
        else
        {
            Debug.LogWarning(
                "[Jojo] Referinta ShadowFigure lipseste."
            );
        }

        Debug.Log("[Jojo] Rasaritul a inceput.");

        StartCoroutine(SunriseRoutine());
    }

    private IEnumerator SunriseRoutine()
    {
        float elapsedTime = 0f;
        float duration = Mathf.Max(0.01f, sunriseDuration);

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsedTime / duration
            );

            float smoothProgress = Mathf.SmoothStep(
                0f,
                1f,
                progress
            );

            ApplySunrise(smoothProgress);

            yield return null;
        }

        ApplySunrise(1f);

        Debug.Log("[Jojo] Rasaritul s-a finalizat.");
    }

    private void ApplySunrise(float progress)
    {
        // 1. Cerul, soarele si peisajul exterior.
        runtimeSkyboxMaterial.SetFloat("_Blend", progress);

        // 2. Lumina care patrunde prin fereastra.
        outsideLight.color = Color.Lerp(
            outsideNightColor,
            outsideMorningColor,
            progress
        );

        outsideLight.intensity = Mathf.Lerp(
            outsideNightIntensity,
            outsideMorningIntensity,
            progress
        );

        // 3. Lumina difuza din interiorul camerei.
        fillLight.color = Color.Lerp(
            fillNightColor,
            fillMorningColor,
            progress
        );

        fillLight.intensity = Mathf.Lerp(
            fillNightIntensity,
            fillNightIntensity * fillIntensityMultiplier,
            progress
        );

        // 4. NOU: Disparitia progresiva a umbrei.
        if (shadowFigure != null)
        {
            shadowFigure.maxAlpha = Mathf.Lerp(
                shadowInitialAlpha,
                0f,
                progress
            );
        }
    }

    private void OnDestroy()
    {
        if (runtimeSkyboxMaterial != null)
        {
            if (episodeSkybox != null)
                episodeSkybox.material = originalSkyboxMaterial;

            Destroy(runtimeSkyboxMaterial);
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test Sunrise")]
    private void TestSunrise()
    {
        if (Application.isPlaying)
            StartSunrise();
    }
#endif
}