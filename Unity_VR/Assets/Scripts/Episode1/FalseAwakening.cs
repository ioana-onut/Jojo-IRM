using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Falsa trezire (frecventă în paralizia în somn): la final pare că se face dimineață,
/// apoi brusc e iar noapte și umbra e aplecată chiar deasupra feței tale.
/// După un scurt întuneric total, abia atunci vine răsăritul adevărat (SunriseController).
///
/// Se pornește din EpisodeManager → On Episode End (în locul răsăritului direct).
/// </summary>
public class FalseAwakening : MonoBehaviour
{
    [Header("Referințe")]
    public EpisodeManager episode;
    public SunriseController sunrise;
    public Skybox skybox;
    public Light outsideLight;
    public Light fillLight;
    public AudioSource sfx;                 // 2D, pentru pasăre și pocnet
    public AudioClip birdClip;
    public AudioClip stingClip;
    public AudioClip breathClip;            // respirație chiar lângă față (opțional)
    public AudioClip laughClip;             // râsul de la final

    [Header("Dimineața falsă")]
    public float fakeSunriseSeconds = 7f;
    [Range(0f, 1f)] public float fakeSunriseAmount = 0.65f;
    public float calmHoldSeconds = 1.5f;
    public Color outsideMorningColor = new Color32(255, 214, 173, 255);
    public float outsideMorningIntensity = 300f;
    public Color fillMorningColor = new Color32(216, 198, 184, 255);
    public float fillIntensityMultiplier = 1.5f;

    [Header("Înapoi în coșmar")]
    public float faceSeconds = 3f;
    [Tooltip("Primul întuneric (după fața de lângă pat).")]
    public float firstBlackSeconds = 3f;
    [Tooltip("Cât apare iar, râzând.")]
    public float laughSeconds = 3f;
    [Range(0f, 1f)] public float laughVolume = 1f;
    [Tooltip("Celelalte umbre care apar lângă pat la râs (pe lângă cea principală). Puse de meniul JOJO.")]
    public GameObject[] laughFigures;
    [Tooltip("Cât de tare dau din cap când râd (grade).")]
    public float laughHeadBob = 9f;
    public string colorProperty = "_BaseColor";
    public string glowMaterialKeyword = "Ochi";
    [ColorUsage(false, true)] public Color glowColor = new Color(1f, 0.9f, 0.75f) * 3f;
    [Tooltip("Întunericul de dinainte de trezirea adevărată.")]
    public float blackSeconds = 3f;
    [Tooltip("Cât de mult se apleacă umbra peste tine (emote-ul lean din ShadowFigure).")]
    [Range(0f, 1f)] public float leanOverFace = 1f;

    bool _running;
    bool _laughing;
    float _laughStart;
    readonly System.Collections.Generic.List<Transform> _laughHeads = new System.Collections.Generic.List<Transform>();
    MaterialPropertyBlock _mpb;
    Color _outN, _fillN; float _outNI, _fillNI;
    Vignette _vig; ColorAdjustments _col;

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (sunrise == null) sunrise = FindFirstObjectByType<SunriseController>();
        if (outsideLight != null) { _outN = outsideLight.color; _outNI = outsideLight.intensity; }
        if (fillLight != null) { _fillN = fillLight.color; _fillNI = fillLight.intensity; }

        var go = new GameObject("FalseAwakening_Volume");
        go.transform.SetParent(transform, false);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true; vol.priority = 30f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        _vig = prof.Add<Vignette>(true); _vig.intensity.Override(0f); _vig.smoothness.Override(0.8f);
        _vig.color.Override(new Color(0.03f, 0f, 0.01f));
        _col = prof.Add<ColorAdjustments>(true); _col.postExposure.Override(0f);
        vol.sharedProfile = prof;
        // volumul nu face nimic până la final (intensitate 0)
        _vig.active = false; _col.active = false;
        _mpb = new MaterialPropertyBlock();
        ShowFigures(false);
    }

    /// Legat la EpisodeManager.onEpisodeEnd.
    public void Begin()
    {
        if (_running) return;
        _running = true;
        StartCoroutine(Run());
    }

    void ShowFigures(bool on)
    {
        if (laughFigures == null) return;
        int id = Shader.PropertyToID(colorProperty);
        foreach (var f in laughFigures)
        {
            if (f == null) continue;
            foreach (var r in f.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = on;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    bool glow = mats[i] != null && mats[i].name.Contains(glowMaterialKeyword);
                    r.GetPropertyBlock(_mpb, i);
                    Color c = glow ? glowColor : Color.black; c.a = 1f;
                    _mpb.SetColor(id, c);
                    r.SetPropertyBlock(_mpb, i);
                }
            }
        }
    }

    void LateUpdate()
    {
        if (!_laughing) return;
        // dau din cap în ritmul râsului, fiecare puțin decalat
        float e = Time.time - _laughStart;
        for (int i = 0; i < _laughHeads.Count; i++)
        {
            var h = _laughHeads[i];
            if (h == null) continue;
            float w = Mathf.Sin((e + i * 0.13f) * Mathf.PI * 2f * 4.2f) * laughHeadBob * Mathf.Clamp01(1.3f - e / 4f);
            h.rotation = Quaternion.AngleAxis(w, h.root.right) * h.rotation;
        }
    }

    float SkyBlend { set { if (skybox != null && skybox.material != null && skybox.material.HasProperty("_Blend")) skybox.material.SetFloat("_Blend", value); } }

    void Light01(float p)
    {
        SkyBlend = p;
        if (outsideLight != null)
        {
            outsideLight.color = Color.Lerp(_outN, outsideMorningColor, p);
            outsideLight.intensity = Mathf.Lerp(_outNI, outsideMorningIntensity, p);
        }
        if (fillLight != null)
        {
            fillLight.color = Color.Lerp(_fillN, fillMorningColor, p);
            fillLight.intensity = Mathf.Lerp(_fillNI, _fillNI * fillIntensityMultiplier, p);
        }
    }

    IEnumerator Run()
    {
        var shadow = episode != null ? episode.shadow : null;
        float alpha = shadow != null ? shadow.maxAlpha : 1f;
        float lean0 = shadow != null ? shadow.lean : 0f;

        // 1) Dimineața falsă: lumina vine, umbra se stinge, cântă o pasăre
        if (sfx != null && birdClip != null) sfx.PlayOneShot(birdClip, 0.8f);
        for (float e = 0f; e < fakeSunriseSeconds; e += Time.deltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, e / fakeSunriseSeconds);
            Light01(p * fakeSunriseAmount);
            if (shadow != null) shadow.maxAlpha = Mathf.Lerp(alpha, 0f, p);
            yield return null;
        }
        if (shadow != null) shadow.maxAlpha = 0f;
        yield return new WaitForSeconds(calmHoldSeconds);

        // 2) Brusc: noapte, umbra aplecată peste fața ta
        Light01(0f);
        if (shadow != null)
        {
            shadow.SnapIntensity(1f);          // lângă pat, chiar dacă episodul s-a terminat prin calm
            shadow.lean = leanOverFace;
            shadow.maxAlpha = Mathf.Max(alpha, 0.9f);
        }
        _vig.active = true; _col.active = true;
        if (sfx != null && stingClip != null) sfx.PlayOneShot(stingClip, 1f);
        if (sfx != null && breathClip != null) sfx.PlayOneShot(breathClip, 0.9f);
        for (float e = 0f; e < Mathf.Max(3f, faceSeconds); e += Time.deltaTime)
        {
            float pulse = Mathf.Exp(-Mathf.Pow((e % 0.5f) / 0.06f, 2f));      // inimă foarte rapidă
            _vig.intensity.value = 0.5f + 0.15f * pulse;
            _col.postExposure.value = -0.4f - 0.5f * pulse;
            yield return null;
        }

        // 3) Întuneric total
        if (shadow != null) shadow.maxAlpha = 0f;
        AudioListener.volume = 0f;
        _vig.intensity.value = 1f; _col.postExposure.value = -10f;
        yield return new WaitForSeconds(Mathf.Max(3f, firstBlackSeconds));

        // 4) Apare iar, râzând tare, și nu e singură: încă două lângă pat
        AudioListener.volume = 1f;
        if (shadow != null) shadow.maxAlpha = Mathf.Max(alpha, 0.95f);
        ShowFigures(true);
        _laughHeads.Clear();
        if (shadow != null) foreach (var tr in shadow.GetComponentsInChildren<Transform>()) if (tr.name == "head") _laughHeads.Add(tr);
        if (laughFigures != null)
            for (int i = 0; i < laughFigures.Length; i++)
            {
                var f = laughFigures[i]; if (f == null) continue;
                foreach (var tr in f.GetComponentsInChildren<Transform>()) if (tr.name == "head") _laughHeads.Add(tr);
                var src = f.GetComponentInChildren<AudioSource>();
                if (src != null && laughClip != null)
                {
                    src.clip = laughClip; src.volume = laughVolume;
                    src.pitch = i % 2 == 0 ? 0.88f : 1.12f;           // voci diferite
                    src.PlayDelayed(0.2f + 0.25f * i);
                }
            }
        _laughStart = Time.time; _laughing = true;
        if (laughClip != null)
        {
            Vector3 at = shadow != null ? shadow.transform.position + Vector3.up * 1.6f : transform.position;
            if (episode != null && episode.playerHead != null) at = Vector3.Lerp(at, episode.playerHead.position, 0.5f);
            AudioSource.PlayClipAtPoint(laughClip, at, laughVolume);
            if (sfx != null) sfx.PlayOneShot(laughClip, laughVolume * 0.5f);      // și în ambele urechi, ca să fie aproape
        }
        for (float e = 0f; e < Mathf.Max(3f, laughSeconds); e += Time.deltaTime)
        {
            float w = 0.5f + 0.5f * Mathf.Sin(e * Mathf.PI * 2f * 2.2f);           // pulsează odată cu râsul (lent, nu stroboscop)
            _vig.intensity.value = Mathf.Lerp(0.45f, 0.6f, w);
            _col.postExposure.value = Mathf.Lerp(-0.2f, -0.7f, w);
            yield return null;
        }

        // 5) Iar întuneric
        _laughing = false;
        ShowFigures(false);
        if (laughFigures != null) foreach (var f in laughFigures) { var src = f != null ? f.GetComponentInChildren<AudioSource>() : null; if (src != null) src.Stop(); }
        if (shadow != null) { shadow.maxAlpha = 0f; shadow.lean = lean0; }
        AudioListener.volume = 0f;
        _vig.intensity.value = 1f; _col.postExposure.value = -10f;
        yield return new WaitForSeconds(Mathf.Max(3f, blackSeconds));

        // 6) Trezirea adevărată: răsăritul colegei, din întuneric spre lumină
        AudioListener.volume = 1f;
        if (sunrise != null) sunrise.StartSunrise();
        for (float e = 0f; e < 3f; e += Time.deltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, e / 3f);
            _col.postExposure.value = Mathf.Lerp(-10f, 0f, p);
            _vig.intensity.value = Mathf.Lerp(1f, 0f, p);
            yield return null;
        }
        _vig.active = false; _col.active = false;
    }
}
