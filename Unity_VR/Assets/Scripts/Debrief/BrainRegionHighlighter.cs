using System.Collections;
using UnityEngine;
using TMPro;

/// <summary>
/// JOJO – Debriefing: aprinde pe rând zonele creierului.
///
/// Cum se folosește:
///  1. Pune scriptul pe obiectul "Creier".
///  2. În lista "Regions" trage Zona_Punte, Zona_amigdala și Zona_TPJ
///     în câmpul "Renderer" al fiecărei zone (textele sunt deja completate).
///  3. Apasă Play: zonele se aprind pe rând, câte "secondsPerRegion" secunde.
///
/// Textele (titleText, descriptionText) sunt opționale: dacă le lași goale,
/// zonele se aprind oricum, doar fără text.
/// </summary>
public class BrainRegionHighlighter : MonoBehaviour
{
    [System.Serializable]
    public class Region
    {
        public string name = "Zona";
        public Renderer renderer;
        public Color glowColor = new Color(1f, 0.6f, 0.2f);
        [TextArea(3, 6)] public string description;
    }

    [Header("Zone (în ordinea în care se aprind)")]
    public Region[] regions;

    [Header("Text (opțional)")]
    public TMP_Text titleText;
    public TMP_Text descriptionText;

    [Header("Aspect")]
    [Tooltip("Culoarea zonelor când sunt stinse.")]
    public Color offColor = new Color(0.35f, 0.38f, 0.45f);
    [Tooltip("Cât de tare strălucește zona aprinsă.")]
    public float glowIntensity = 2.5f;
    [Tooltip("În câte secunde se aprinde / se stinge o zonă.")]
    public float fadeSeconds = 1f;
    [Tooltip("Cât de repede pulsează zona aprinsă.")]
    public float pulseSpeed = 1f;

    [Header("Derulare")]
    public bool playOnStart = true;
    public float secondsPerRegion = 8f;
    [Tooltip("Bifat = după ultima zonă o ia de la capăt.")]
    public bool loop = false;

    Material[] _mats;
    float[] _glow;
    int _current = -1;
    Coroutine _routine;

    // Se apelează când adaugi scriptul: completează textele zonelor.
    void Reset()
    {
        regions = new Region[]
        {
            new Region
            {
                name = "Puntea – paralizia",
                glowColor = new Color(0.35f, 0.6f, 1f),
                description = "Puntea ține mușchii „opriți” în somnul REM, ca să nu îți joci visele. " +
                              "În paralizia în somn mintea se trezește, dar comanda asta rămâne activă încă puțin."
            },
            new Region
            {
                name = "Amigdala – frica",
                glowColor = new Color(1f, 0.3f, 0.25f),
                description = "Amigdala e alarma creierului. Când nu te poți mișca, intră în alertă: " +
                              "pulsul crește, iar frica face halucinațiile mai puternice."
            },
            new Region
            {
                name = "Joncțiunea temporo-parietală – „prezența”",
                glowColor = new Color(0.75f, 0.45f, 1f),
                description = "Zona asta îți spune unde se termină corpul tău. Când e perturbată, " +
                              "creierul simte pe cineva în cameră. Silueta nu e reală, e o greșeală de hartă a corpului."
            }
        };
    }

    void Awake()
    {
        if (regions == null) regions = new Region[0];
        _mats = new Material[regions.Length];
        _glow = new float[regions.Length];

        for (int i = 0; i < regions.Length; i++)
        {
            if (regions[i].renderer == null)
            {
                Debug.LogWarning($"[Jojo] Zona '{regions[i].name}' nu are Renderer setat.");
                continue;
            }
            _mats[i] = regions[i].renderer.material; // copie doar pentru zona asta
            _mats[i].EnableKeyword("_EMISSION");
        }

        SetText("", "");
        ApplyAll();
    }

    void Start()
    {
        if (playOnStart) Play();
    }

    void Update()
    {
        float step = Time.deltaTime / Mathf.Max(0.01f, fadeSeconds);
        for (int i = 0; i < _glow.Length; i++)
        {
            float target = (i == _current) ? 1f : 0f;
            _glow[i] = Mathf.MoveTowards(_glow[i], target, step);
        }
        ApplyAll();
    }

    void ApplyAll()
    {
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI * 2f);

        for (int i = 0; i < _mats.Length; i++)
        {
            var m = _mats[i];
            if (m == null) continue;

            float g = _glow[i];
            Color c = regions[i].glowColor;

            m.SetColor("_BaseColor", Color.Lerp(offColor, c, g));
            m.SetColor("_EmissionColor", c * (glowIntensity * g * pulse));
        }
    }

    // --- Funcții pe care le poți apela și din butoane / alte scripturi ---

    /// <summary>Aprinde zona cu indexul dat (0, 1, 2). -1 = toate stinse.</summary>
    public void ShowRegion(int index)
    {
        _current = (index >= 0 && index < regions.Length) ? index : -1;

        if (_current >= 0) SetText(regions[_current].name, regions[_current].description);
        else SetText("", "");
    }

    /// <summary>Trece la zona următoare. După ultima, le stinge pe toate.</summary>
    public void Next()
    {
        ShowRegion(_current + 1 < regions.Length ? _current + 1 : -1);
    }

    public void HideAll()
    {
        ShowRegion(-1);
    }

    /// <summary>Pornește derularea automată de la prima zonă.</summary>
    public void Play()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(PlayRoutine());
    }

    IEnumerator PlayRoutine()
    {
        do
        {
            for (int i = 0; i < regions.Length; i++)
            {
                ShowRegion(i);
                yield return new WaitForSeconds(secondsPerRegion);
            }
            ShowRegion(-1);
            yield return new WaitForSeconds(fadeSeconds + 0.5f);
        }
        while (loop);

        _routine = null;
    }

    void SetText(string title, string description)
    {
        if (titleText != null) titleText.text = title;
        if (descriptionText != null) descriptionText.text = description;
    }

    void OnDestroy()
    {
        if (_mats == null) return;
        foreach (var m in _mats)
            if (m != null) Destroy(m);
    }

#if UNITY_EDITOR
    [ContextMenu("Test – pornește derularea")]
    void TestPlay() { if (Application.isPlaying) Play(); }

    [ContextMenu("Test – zona următoare")]
    void TestNext() { if (Application.isPlaying) Next(); }
#endif
}
