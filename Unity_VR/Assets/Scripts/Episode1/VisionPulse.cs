using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Vederea se întunecă pe măsură ce umbra se apropie și pulsează în ritmul inimii.
/// Marginile se strâng (vignetă), imaginea se întunecă și se decolorează la fiecare bătaie.
/// Dacă sunetul inimii se aude, pulsul urmează exact bătăile lui; altfel folosește un ritm calculat.
/// </summary>
public class VisionPulse : MonoBehaviour
{
    [Header("Referințe")]
    public EpisodeManager episode;
    public ShadowFigure shadow;
    public Transform playerHead;
    [Tooltip("Sunetul inimii (din EpisodeManager, dacă e gol).")]
    public AudioSource heartbeat;

    [Header("Apropiere")]
    [Tooltip("De la distanța asta (m) începe întunecarea.")]
    public float farDistance = 5f;
    [Tooltip("La distanța asta (m) întunecarea e maximă.")]
    public float nearDistance = 0.8f;

    [Header("Vignetă")]
    public Color vignetteColor = new Color(0.04f, 0f, 0.01f);
    [Range(0f, 1f)] public float vignetteFar = 0.15f;
    [Range(0f, 1f)] public float vignetteNear = 0.55f;
    [Range(0f, 1f)] public float vignetteMax = 0.8f;

    [Header("Puls")]
    [Tooltip("Cât de puternic pulsează la început / când umbra e lângă tine.")]
    public float pulseFar = 0.04f;
    public float pulseNear = 0.18f;
    [Tooltip("Ritmul inimii (bătăi/minut) când e departe / aproape (dacă nu se aude sunetul inimii).")]
    public float bpmFar = 65f;
    public float bpmNear = 125f;
    [Tooltip("Cât se întunecă toată imaginea la apropiere (expunere) și la fiecare bătaie.")]
    public float darkenNear = 0.6f;
    public float darkenPulse = 0.5f;
    [Tooltip("Cât se decolorează imaginea la apropiere.")]
    public float desaturateNear = 35f;

    [Header("Stare (doar de citit)")]
    [Range(0f, 1f)] public float approach;
    [Range(0f, 1f)] public float beat;

    Vignette _vig;
    ColorAdjustments _col;
    float _phase, _env, _envMax = 0.05f, _endFade = 1f;
    readonly float[] _buf = new float[256];

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (episode != null)
        {
            if (shadow == null) shadow = episode.shadow;
            if (playerHead == null) playerHead = episode.playerHead;
            if (heartbeat == null) heartbeat = episode.heartbeat;
        }
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;

        var go = new GameObject("VisionPulse_Volume");
        go.transform.SetParent(transform, false);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true; vol.priority = 20f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        _vig = prof.Add<Vignette>(true);
        _vig.color.Override(vignetteColor);
        _vig.smoothness.Override(0.75f);
        _vig.intensity.Override(0f);
        _col = prof.Add<ColorAdjustments>(true);
        _col.postExposure.Override(0f);
        _col.saturation.Override(0f);
        vol.sharedProfile = prof;

        var cam = playerHead != null ? playerHead.GetComponent<Camera>() : Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }
    }

    void Update()
    {
        if (episode == null || playerHead == null) return;
        float dt = Time.deltaTime;
        float t = episode.time;
        float fear = episode.fear;

        // 1) Cât de aproape e umbra (doar după ce a apărut)
        float a = 0f;
        if (shadow != null && t >= episode.shadowAppearStart)
        {
            Vector3 d = shadow.transform.position - playerHead.position; d.y = 0f;
            a = Mathf.InverseLerp(farDistance, nearDistance, d.magnitude);
            a = Mathf.SmoothStep(0f, 1f, a) * Mathf.Clamp01(shadow.maxAlpha);   // dispare odată cu umbra (calm / răsărit)
        }
        approach = Mathf.MoveTowards(approach, a, dt * 0.5f);

        // 2) Bătaia: din sunetul inimii dacă se aude, altfel ritm calculat (lub-dub)
        float b;
        if (heartbeat != null && heartbeat.isPlaying && heartbeat.volume > 0.02f)
        {
            heartbeat.GetOutputData(_buf, 0);
            float rms = 0f; for (int i = 0; i < _buf.Length; i++) rms += _buf[i] * _buf[i];
            rms = Mathf.Sqrt(rms / _buf.Length);
            _envMax = Mathf.Max(_envMax * (1f - dt * 0.2f), rms, 0.01f);
            float target = Mathf.Clamp01(rms / _envMax);
            _env = target > _env ? Mathf.Lerp(_env, target, dt * 30f) : Mathf.Lerp(_env, target, dt * 6f);
            b = _env;
        }
        else
        {
            float bpm = Mathf.Lerp(bpmFar, bpmNear, Mathf.Max(approach, fear));
            _phase = (_phase + dt * bpm / 60f) % 1f;
            float x1 = _phase / 0.06f, x2 = (_phase - 0.25f) / 0.07f;
            b = Mathf.Clamp01(Mathf.Exp(-x1 * x1) + 0.6f * Mathf.Exp(-x2 * x2));
        }
        beat = b;

        // 3) Se stinge la trezire
        bool ended = t >= episode.episodeLength - 0.02f || !episode.playing && t > 1f;
        _endFade = Mathf.MoveTowards(_endFade, ended ? 0f : 1f, dt / 4f);

        float level = Mathf.Max(approach, fear * 0.6f);
        float amp = Mathf.Lerp(pulseFar, pulseNear, level);
        bool on = t >= episode.shadowAppearStart;
        float k = (on ? 1f : 0f) * _endFade;

        _vig.intensity.value = Mathf.Min(vignetteMax, (Mathf.Lerp(vignetteFar, vignetteNear, level) + amp * b) * k);
        _col.postExposure.value = -(darkenNear * level + darkenPulse * amp / Mathf.Max(0.01f, pulseNear) * level * b) * k;
        _col.saturation.value = -desaturateNear * level * k;
    }
}
