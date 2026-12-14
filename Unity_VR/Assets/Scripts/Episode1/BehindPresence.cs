using UnityEngine;

/// <summary>
/// Prezența simțită: o respirație și o șoaptă chiar în spatele capului, aproape de ureche.
/// Sursa de sunet stă mereu în spatele tău (se rotește odată cu capul), deci n-o poți vedea niciodată,
/// și alunecă încet de la o ureche la cealaltă, prin spate.
/// </summary>
public class BehindPresence : MonoBehaviour
{
    public EpisodeManager episode;
    public Transform playerHead;

    [Header("Sunete")]
    public AudioClip[] whispers;
    public AudioClip breath;

    [Header("Momente (secunde din episod)")]
    public float[] moments = { 88f, 124f, 152f };
    [Tooltip("Cât durează fiecare apariție (respirația + șoapta).")]
    public float duration = 7f;
    [Range(0f, 1f)] public float volume = 1f;

    [Header("Poziție")]
    [Tooltip("Cât de aproape de cap (m).")]
    public float distance = 0.28f;
    [Tooltip("Unghiul de la care pornește și unde ajunge, în jurul capului (180 = exact în spate).")]
    public float fromAngle = 125f;
    public float toAngle = 235f;

    AudioSource _breath, _whisper;
    float _startedAt = -100f;
    float _lastT = -1f;
    int _w;

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (playerHead == null && episode != null) playerHead = episode.playerHead;
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
        _breath = MakeSource("Respiratie_spate", true);
        _whisper = MakeSource("Soapta_spate", false);
    }

    AudioSource MakeSource(string n, bool loop)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = loop;
        s.spatialBlend = 1f; s.minDistance = 0.15f; s.maxDistance = 4f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.dopplerLevel = 0f;
        s.spread = 0f;
        return s;
    }

    void Update()
    {
        if (episode == null || playerHead == null) return;
        float t = episode.time;
        bool natural = _lastT >= 0f && t > _lastT && t - _lastT < 1f;
        if (natural && moments != null)
            foreach (var m in moments)
                if (_lastT < m && t >= m) Begin();
        _lastT = t;

        float e = Time.time - _startedAt;
        bool on = e >= 0f && e < duration;
        float p = Mathf.Clamp01(e / Mathf.Max(0.1f, duration));

        // poziția: în spatele capului, doar după rotația orizontală, la nivelul urechilor
        Vector3 fwd = playerHead.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        float ang = Mathf.Lerp(fromAngle, toAngle, Mathf.SmoothStep(0f, 1f, p));
        Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * fwd;
        Vector3 pos = playerHead.position + dir * distance + Vector3.down * 0.03f;
        if (_breath != null) _breath.transform.position = pos;
        if (_whisper != null) _whisper.transform.position = pos + dir * 0.02f;

        // respirația și șoapta: intră încet, ies încet
        float env = on ? Mathf.Min(Mathf.SmoothStep(0f, 1f, e / 1.5f), Mathf.SmoothStep(0f, 1f, (duration - e) / 1.5f)) : 0f;
        if (_whisper != null)
        {
            _whisper.volume = volume * Mathf.Max(env, 0f);
            if (!on && _whisper.isPlaying) _whisper.Stop();
        }
        if (_breath != null && breath != null)
        {
            _breath.volume = volume * env;
            if (env > 0.001f && !_breath.isPlaying) { _breath.clip = breath; _breath.time = Random.Range(0f, Mathf.Max(0f, breath.length - duration - 1f)); _breath.Play(); }
            if (env <= 0.001f && _breath.isPlaying && !on) _breath.Stop();
        }
    }

    void Begin()
    {
        _startedAt = Time.time;
        if (_whisper != null && whispers != null && whispers.Length > 0)
        {
            var c = whispers[_w++ % whispers.Length];
            if (c != null) { _whisper.clip = c; _whisper.volume = volume; _whisper.PlayDelayed(1.2f); }
        }
    }

    /// Pentru test din Inspector (în Play): clic dreapta pe componentă → Test.
    [ContextMenu("Test")]
    void Test() { if (Application.isPlaying) Begin(); }
}
