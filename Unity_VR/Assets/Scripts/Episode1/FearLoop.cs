using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Bucla fricii (modelul panică–halucinație, Jalal 2016): frica prelungește și întețește episodul,
/// calmul îl scurtează.
///
/// Cât de agitată e jucătoarea se măsoară din cât de repede își mișcă capul.
///   • Panică: umbrele se apropie mai repede, inima bate mai tare, marginile imaginii se întunecă.
///   • Calm (după ce umbra a intrat în cameră): umbra se estompează și abia mai înaintează,
///     iar dacă rămâne calmă destul timp, episodul se termină mai devreme (vine răsăritul).
///
/// Scrie și un fișier CSV cu valorile pe secundă (pentru analiza din proiect).
/// </summary>
public class FearLoop : MonoBehaviour
{
    [Header("Referințe")]
    public EpisodeManager episode;
    [Tooltip("Main Camera. Gol = din EpisodeManager.")]
    public Transform playerHead;
    public bool active = true;
    [Tooltip("Tasta care pornește/oprește bucla în Play (pe PC).")]
    public UnityEngine.InputSystem.Key toggleKey = UnityEngine.InputSystem.Key.F;
    [Tooltip("Pe PC, fără cască, capul nu se mișcă și ai părea mereu calmă: bucla se oprește singură, dacă nu bifezi asta.")]
    public bool runWithoutHeadset = false;

    [Header("Agitație (viteza capului, grade/s)")]
    public float calmSpeed = 25f;
    public float panicSpeed = 110f;
    [Tooltip("Cât de repede crește frica la agitație maximă (pe secundă).")]
    public float fearRise = 0.6f;
    [Tooltip("Cât de repede scade frica când stai liniștită (pe secundă).")]
    public float fearDecay = 0.12f;

    [Header("Efectele panicii")]
    [Tooltip("La frică maximă, cronologia merge de atâtea ori mai repede.")]
    public float panicTimeScale = 1.8f;
    [Tooltip("Vigneta proprie (oprită: întunecarea vederii o face VisionPulse, care citește frica de aici).")]
    public bool ownVignette = false;
    [Range(0f, 1f)] public float vignetteCalm = 0.25f;
    [Range(0f, 1f)] public float vignettePanic = 0.6f;

    [Header("Ieșirea prin calm")]
    [Tooltip("Calmul începe să conteze cu atâtea secunde înainte ca umbra să ajungă la pat (scenariul complet rulează până atunci).")]
    public float calmCountsBeforeArrival = 25f;
    [Tooltip("Frica sub care se consideră calm.")]
    [Range(0f, 1f)] public float calmThreshold = 0.25f;
    [Tooltip("Câte secunde de calm continuu termină episodul.")]
    public float calmSecondsToEnd = 20f;
    [Tooltip("Cât de transparentă devine umbra când ești complet calmă.")]
    [Range(0f, 1f)] public float calmShadowAlpha = 0.35f;
    [Tooltip("Cât de încet merge cronologia când ești calmă (umbra abia mai înaintează).")]
    [Range(0.1f, 1f)] public float calmTimeScale = 0.6f;

    [Header("Stare (doar de citit)")]
    [Range(0f, 1f)] public float agitation;
    [Range(0f, 1f)] public float fear;
    [Range(0f, 1f)] public float calmProgress;
    public bool endedByCalm;

    Quaternion _lastRot;
    bool _hasLast;
    float _speedSm;
    Vignette _vig;
    System.IO.StreamWriter _csv;
    float _nextLog;
    float _baseAlpha = -1f;

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (playerHead == null && episode != null) playerHead = episode.playerHead;
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;

        if (ownVignette)
        {
            var go = new GameObject("FearLoop_Vignette");
            go.transform.SetParent(transform, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            _vig = prof.Add<Vignette>(true);
            _vig.color.Override(Color.black);
            _vig.smoothness.Override(0.6f);
            _vig.intensity.Override(0f);
            vol.sharedProfile = prof;
            var cam = playerHead != null ? playerHead.GetComponent<Camera>() : Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = true;
            }
        }

        try
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath,
                $"jojo_frica_{System.DateTime.Now:yyyyMMdd_HHmmss}.csv");
            _csv = new System.IO.StreamWriter(path);
            _csv.WriteLine("timp_real,timp_episod,viteza_cap,agitatie,frica,calm,opacitate_umbra,viteza_cronologie");
            Debug.Log("[JOJO] Bucla fricii scrie datele în " + path);
        }
        catch { _csv = null; }
    }

    void OnDestroy() { _csv?.Close(); }

    /// Pornește/oprește bucla. Când e oprită, episodul rulează exact după cronologie.
    public void Toggle()
    {
        active = !active;
        if (!active) ResetEffects();
        Debug.Log("[JOJO] Bucla fricii: " + (active ? "PORNITĂ" : "OPRITĂ (scenariul complet)"));
    }

    void ResetEffects()
    {
        fear = 0f; calmProgress = 0f; agitation = 0f;
        if (episode == null) return;
        episode.fear = 0f;
        episode.timeScale = 1f;
        if (episode.shadow != null && _baseAlpha >= 0f && !endedByCalm) episode.shadow.maxAlpha = _baseAlpha;
    }

    void Update()
    {
        if (episode == null || playerHead == null) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb[toggleKey].wasPressedThisFrame) Toggle();
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // 1) Agitația = viteza unghiulară a capului, netezită
        Quaternion r = playerHead.rotation;
        float speed = _hasLast ? Quaternion.Angle(_lastRot, r) / dt : 0f;
        _lastRot = r; _hasLast = true;
        _speedSm = Mathf.Lerp(_speedSm, speed, Mathf.Clamp01(dt * 4f));
        agitation = Mathf.InverseLerp(calmSpeed, panicSpeed, _speedSm);

        float t = episode.time;
        bool headset = UnityEngine.XR.XRSettings.isDeviceActive || runWithoutHeadset;
        bool inEpisode = active && headset && episode.playing && t >= episode.shadowAppearStart && t < episode.episodeLength;

        // 2) Frica: urcă repede cu agitația, coboară încet
        if (inEpisode)
            fear = Mathf.Clamp01(fear + (agitation * fearRise - (1f - agitation) * fearDecay) * dt);
        else
            fear = Mathf.MoveTowards(fear, 0f, dt * 0.5f);

        // 3) Calmul după ce umbra a intrat în cameră
        bool calmCounts = inEpisode && t >= episode.shadowArriveTime - calmCountsBeforeArrival;
        if (calmCounts)
        {
            if (fear < calmThreshold) calmProgress += dt / Mathf.Max(1f, calmSecondsToEnd);
            else calmProgress -= dt * fear / Mathf.Max(1f, calmSecondsToEnd) * 3f;   // panica pierde progresul mai repede
            calmProgress = Mathf.Clamp01(calmProgress);
        }

        // 4) Efecte
        if (!active || !headset)
        {
            if (episode.timeScale != 1f || episode.fear != 0f) ResetEffects();
        }
        else
        {
            episode.fear = fear;
            float c = Mathf.SmoothStep(0f, 1f, calmProgress);
            episode.timeScale = Mathf.Lerp(1f, panicTimeScale, fear) * Mathf.Lerp(1f, calmTimeScale, c);
            if (episode.shadow != null && !endedByCalm && t < episode.episodeLength - 0.02f)
            {
                if (_baseAlpha < 0f) _baseAlpha = episode.shadow.maxAlpha;
                episode.shadow.maxAlpha = Mathf.Lerp(_baseAlpha, _baseAlpha * calmShadowAlpha, c);
            }
            if (_vig != null)
            {
                float on = inEpisode ? 1f : 0f;
                _vig.intensity.value = on * Mathf.Lerp(vignetteCalm, vignettePanic, fear) * (1f - calmProgress * 0.7f);
            }
            if (calmProgress >= 1f && !endedByCalm && episode.playing)
            {
                endedByCalm = true;
                episode.episodeLength = episode.time + 0.01f;   // trezirea: pornește răsăritul, fără salt în cronologie
                Debug.Log("[JOJO] Episod încheiat prin calm.");
            }
        }

        // 5) Jurnal o dată pe secundă
        if (_csv != null && Time.time >= _nextLog)
        {
            _nextLog = Time.time + 1f;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            _csv.WriteLine(string.Join(",",
                Time.time.ToString("F1", ci), t.ToString("F1", ci), _speedSm.ToString("F0", ci),
                agitation.ToString("F2", ci), fear.ToString("F2", ci), calmProgress.ToString("F2", ci),
                (episode.shadow != null ? episode.shadow.maxAlpha : 0f).ToString("F2", ci), episode.timeScale.ToString("F2", ci)));
            _csv.Flush();
        }
    }
}
