using UnityEngine;

/// <summary>
/// Umbre în colțul ochiului: o siluetă apare doar la marginea privirii și dispare
/// exact când te întorci spre ea. Punctele unde poate sta (libere, pe podea, vizibile din pat)
/// sunt calculate dinainte în editor (JOJO → Umbre în colțul ochiului + clipiri).
/// </summary>
public class PeripheralShadows : MonoBehaviour
{
    public EpisodeManager episode;
    public Transform playerHead;
    [Tooltip("Silueta (o copie a umbrei, cu Animator pe Idle).")]
    public GameObject figure;
    [Tooltip("Puncte libere pe podea, calculate în editor.")]
    public Vector3[] spots;

    [Header("Când")]
    public float startTime = 80f;
    public float endTime = 160f;
    [Tooltip("Pauza dintre apariții (secunde, aleator între cele două).")]
    public Vector2 gap = new Vector2(7f, 14f);
    [Tooltip("Cât stă maximum dacă nu te uiți spre ea.")]
    public float maxLifetime = 5f;

    [Header("Unde (unghi față de unde te uiți)")]
    [Tooltip("Apare între aceste unghiuri: la marginea vederii, nu în centru.")]
    public float minAngle = 40f;
    public float maxAngle = 58f;
    [Tooltip("Dacă te întorci până la unghiul ăsta spre ea, dispare.")]
    public float vanishAngle = 30f;

    [Header("Aspect")]
    [Range(0f, 1f)] public float eyeGlow = 0.6f;
    public string colorProperty = "_BaseColor";
    public string glowMaterialKeyword = "Ochi";
    [ColorUsage(false, true)] public Color glowColor = new Color(1f, 0.9f, 0.75f) * 3f;

    Renderer[] _r;
    MaterialPropertyBlock _mpb;
    float _next, _shownAt, _forcedUntil;
    bool _shown, _forced;

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (playerHead == null && episode != null) playerHead = episode.playerHead;
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
        if (figure != null) _r = figure.GetComponentsInChildren<Renderer>(true);
        _mpb = new MaterialPropertyBlock();
        Show(false);
        _next = startTime + Random.Range(0f, gap.x);
    }

    void Update()
    {
        if (episode == null || playerHead == null || figure == null) return;
        float t = episode.time;

        if (_forced)
        {
            if (Time.time >= _forcedUntil) { _forced = false; Show(false); }
            return;
        }

        bool window = t >= startTime && t <= endTime && episode.playing;
        if (_shown)
        {
            float a = AngleTo(figure.transform.position);
            if (!window || a < vanishAngle || Time.time - _shownAt > maxLifetime)
            {
                Show(false);
                _next = t + Random.Range(gap.x, gap.y);
            }
            else FacePlayer();
            return;
        }

        if (window && t >= _next && spots != null && spots.Length > 0)
        {
            // un punct aflat chiar la marginea privirii, într-o parte aleasă la întâmplare
            int start = Random.Range(0, spots.Length);
            for (int i = 0; i < spots.Length; i++)
            {
                var p = spots[(start + i) % spots.Length];
                float a = AngleTo(p);
                if (a >= minAngle && a <= maxAngle)
                {
                    figure.transform.position = p;
                    FacePlayer();
                    Show(true);
                    _shownAt = Time.time;
                    return;
                }
            }
            _next = t + 1f;   // nimic potrivit acum; mai încearcă peste o secundă
        }
    }

    /// Arată silueta într-un loc anume, câteva secunde, oriunde te-ai uita (folosit la clipiri).
    public void ShowAt(Vector3 pos, float seconds)
    {
        if (figure == null) return;
        figure.transform.position = pos;
        FacePlayer();
        Show(true);
        _forced = true;
        _forcedUntil = Time.time + seconds;
    }

    public void HideNow() { _forced = false; Show(false); }

    float AngleTo(Vector3 p)
    {
        Vector3 f = playerHead.forward; f.y = 0f;
        Vector3 d = p - playerHead.position; d.y = 0f;
        if (f.sqrMagnitude < 1e-4f || d.sqrMagnitude < 1e-4f) return 180f;
        return Vector3.Angle(f, d);
    }

    void FacePlayer()
    {
        Vector3 d = playerHead.position - figure.transform.position; d.y = 0f;
        if (d.sqrMagnitude > 1e-4f) figure.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
    }

    void Show(bool on)
    {
        _shown = on;
        if (_r == null) return;
        int id = Shader.PropertyToID(colorProperty);
        foreach (var r in _r)
        {
            r.enabled = on;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                bool glow = mats[i] != null && mats[i].name.Contains(glowMaterialKeyword);
                r.GetPropertyBlock(_mpb, i);
                Color c = glow ? glowColor * eyeGlow : Color.black;
                c.a = 1f;
                _mpb.SetColor(id, c);
                r.SetPropertyBlock(_mpb, i);
            }
        }
    }
}
