using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// JOJO – Dirijorul episodului: pornește fiecare element la secunda lui.
///
/// Totul e calculat din `time` (secunde de la începutul episodului), așa că poți
/// trage slider-ul Time în Inspector, în Play, ca să sari direct la orice moment.
///
/// Toate câmpurile de sunet sunt opționale: dacă un AudioSource/clip lipsește, e ignorat.
/// Volumul pus pe fiecare AudioSource în Inspector = volumul MAXIM al acelui sunet.
///
/// intensityScale (0..1) scalează toate sunetele și apropierea umbrei.
/// În Episodul 2 îl va controla pulsul (calm → valoare mică).
/// </summary>
public class EpisodeManager : MonoBehaviour
{
    [Header("Control")]
    public bool playOnStart = true;
    public bool playing;
    [Range(0f, 180f)] public float time;
    public float episodeLength = 180f;
    [Tooltip("1 = episod complet. În Episodul 2 va fi controlat de puls.")]
    [Range(0f, 1f)] public float intensityScale = 1f;
    [Tooltip("Viteza cronologiei (FearLoop o crește când jucătorul intră în panică).")]
    public float timeScale = 1f;
    [Tooltip("Frica jucătorului 0..1 (o setează FearLoop): inima bate mai tare și mai repede.")]
    [Range(0f, 1f)] public float fear;

    [Header("Referințe")]
    public ShadowFigure shadow;
    [Tooltip("Ușa (cu originea pe balama).")]
    public Transform door;
    [Tooltip("Cu cât se deschide ușa (grade). Dacă se deschide în sens greșit, pune minus.")]
    public float doorOpenAngle = 70f;
    [Tooltip("Main Camera. Gol = se caută singur.")]
    public Transform playerHead;
    [Tooltip("XR Origin (VR) – pentru senzația de plutire.")]
    public Transform xrOrigin;

    [Header("Cronologie (secunde)")]
    public float stepsStart = 20f;
    public float stepsEnd = 40f;
    public float knockTime = 42f;
    public float handleTime = 50f;
    public float doorOpenStart = 52f;
    public float doorOpenDuration = 7f;
    public float shadowAppearStart = 60f;
    public float shadowAppearEnd = 78f;
    public float shadowArriveTime = 140f;
    public float whispersStart = 62f;
    public float headTiltStart = 95f;
    public float headTiltEnd = 105f;
    public float heartbeatStart = 110f;
    public float breathingStart = 115f;
    public float murmursStart = 120f;
    public float randomSoundsStart = 115f;
    public float leanStart = 140f;
    public float leanEnd = 160f;
    public float armStart = 145f;
    public float armEnd = 160f;
    public float tiltStart = 165f;

    [Header("Animații speciale ale umbrei")]
    [Tooltip("Starea din Animator care rulează când umbra apare în ușă (mâna pe toc, capul iese).")]
    public string peekState = "Peek";
    [Tooltip("Momentele (secunde) în care capul se smucește.")]
    public float[] twitchTimes = { 100f, 128f };
    public string twitchState = "Twitch";
    public float twitchDuration = 3f;

    [Header("Sunete – fundal")]
    [Tooltip("Ton jos de fundal (loop, 2D), tot episodul, foarte încet.")]
    public AudioSource drone;

    [Header("Sunete – hol și ușă")]
    [Tooltip("Pași pe hol (loop), pus pe hol, în spatele ușii.")]
    public AudioSource hallSteps;
    [Tooltip("De unde pornesc pașii (capătul holului). Gol = pașii stau pe loc.")]
    public Transform hallStepsFrom;
    [Tooltip("Unde ajung pașii (în fața ușii, pe hol).")]
    public Transform hallStepsTo;
    [Tooltip("Bătăi în ușă (clip pus pe AudioSource), pe ușă.")]
    public AudioSource knock;
    [Tooltip("De câte ori se aude clipul de bătaie (ex. 3 bătăi rare).")]
    public int knockCount = 1;
    [Tooltip("Pauza dintre bătăi, în secunde.")]
    public float knockSpacing = 1.8f;
    [Tooltip("AudioSource pe ușă, pentru clanță și scârțâit.")]
    public AudioSource doorSource;
    public AudioClip handleClip;
    public AudioClip creakClip;

    [Header("Sunete – cameră")]
    [Tooltip("Șoapte (loop), câte vrei. Se plimbă în cerc prin cameră.")]
    public AudioSource[] whisperSources;
    public float whisperRadius = 2.2f;
    public float whisperHeight = 1.5f;
    public float whisperSpeed = 0.15f;

    [Tooltip("AudioSource pentru scârțâitul podelei – urmărește umbra.")]
    public AudioSource floorCreakSource;
    public AudioClip[] floorCreakClips;
    public float floorCreakInterval = 1.6f;
    [Tooltip("Bifat = scârțâitul se aude exact când piciorul umbrei atinge podeaua.")]
    public bool syncCreaksWithFeet = true;

    [Tooltip("Bătăi de inimă (loop, 2D – Spatial Blend 0).")]
    public AudioSource heartbeat;
    [Tooltip("Respirație grea (loop) – urmărește capul umbrei.")]
    public AudioSource breathing;
    [Tooltip("Murmure (loop).")]
    public AudioSource murmurs;

    [Tooltip("Sunete scurte din colțuri diferite (trosnete, șoapte scurte).")]
    public AudioSource randomSource;
    public AudioClip[] randomClips;
    public float randomIntervalMin = 5f;
    public float randomIntervalMax = 11f;
    public float randomRadius = 2.5f;

    [Header("Plutire (factorul vestibulo-motor)")]
    public bool enableTilt = true;
    [Tooltip("Înclinare maximă, în grade. Ține-o mică (2–3) – rău de mișcare.")]
    public float tiltMaxDegrees = 3f;
    [Tooltip("Plutirea: patul (de fapt tu) se ridică încet câțiva cm și se leagănă.")]
    public bool enableFloat = true;
    public float floatStart = 128f;
    [Tooltip("Cât de sus plutești (m). Ține-o mică (3–8 cm) – rău de mișcare.")]
    public float floatHeight = 0.06f;
    [Tooltip("Înclinare ușoară spre picioare în timp ce plutești (grade).")]
    public float floatPitch = 1.5f;
    [Tooltip("Momentul căderii: o scurtă prăbușire de câțiva cm, cu bufnitură și vibrație.")]
    public float dropTime = 158f;
    public float dropDepth = 0.12f;
    public AudioClip dropClip;

    [Header("Final")]
    [Tooltip("În câte secunde se sting sunetele după final.")]
    public float outroFadeSeconds = 4f;
    public UnityEvent onEpisodeEnd;

    // stare internă
    float _lastTime = -1f;
    float _nextRandom;
    float _creakTimer;
    bool _ended;
    float _outro = 1f;
    Quaternion _doorBase;
    SleepBuzz _buzz;
    Vector3 _xrBasePos;
    Quaternion _xrBaseRot;
    AudioSource[] _loops;
    float[] _maxVol;

    void OnEnable()  { if (shadow != null) shadow.Footstep += OnShadowFootstep; }
    void OnDisable() { if (shadow != null) shadow.Footstep -= OnShadowFootstep; }

    void OnShadowFootstep(Vector3 footPos)
    {
        if (!syncCreaksWithFeet || !playing || floorCreakSource == null || floorCreakClips == null || floorCreakClips.Length == 0) return;
        floorCreakSource.transform.position = footPos;
        var clip = floorCreakClips[Random.Range(0, floorCreakClips.Length)];
        if (clip != null) floorCreakSource.PlayOneShot(clip, intensityScale * Random.Range(0.8f, 1f));
    }

    void Start()
    {
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
        if (door != null) _doorBase = door.rotation;
        if (xrOrigin != null) { _xrBasePos = xrOrigin.position; _xrBaseRot = xrOrigin.rotation; }

        // Sursele în buclă pornesc mute; volumul lor din Inspector devine maximul.
        var list = new System.Collections.Generic.List<AudioSource> { drone, hallSteps, heartbeat, breathing, murmurs };
        if (whisperSources != null) list.AddRange(whisperSources);
        _loops = list.ToArray();
        _maxVol = new float[_loops.Length];
        for (int i = 0; i < _loops.Length; i++)
        {
            var s = _loops[i];
            if (s == null) continue;
            _maxVol[i] = s.volume;
            s.loop = true;
            s.volume = 0f;
            s.playOnAwake = false;
            if (s.clip != null) s.Play();
        }

        if (shadow != null) shadow.SnapIntensity(0f);
        if (playOnStart) Restart();
    }

    [ContextMenu("Restart episod")]
    public void Restart()
    {
        time = 0f;
        _lastTime = -1f;
        _ended = false;
        _outro = 1f;
        _nextRandom = randomSoundsStart;
        playing = true;
        if (shadow != null) shadow.ResetToDoor();
    }

    void Update()
    {
        if (playing) time += Time.deltaTime * Mathf.Max(0f, timeScale);
        time = Mathf.Clamp(time, 0f, episodeLength);

        // Dacă slider-ul a fost tras (salt), nu redăm sunetele "sărite".
        bool jumped = _lastTime >= 0f && Mathf.Abs(time - _lastTime) > 1f;
        Evaluate(time, jumped);
        _lastTime = time;

        if (time >= episodeLength && !_ended)
        {
            _ended = true;
            playing = false;
            onEpisodeEnd?.Invoke();
        }

        // După final: toate sunetele în buclă se sting treptat.
        _outro = _ended ? Mathf.MoveTowards(_outro, 0f, Time.deltaTime / Mathf.Max(0.1f, outroFadeSeconds)) : 1f;
    }

    void Evaluate(float t, bool jumped)
    {
        float s = intensityScale;

        // --- Fundal ---
        SetLoop(drone, Ramp(t, 0f, 6f));

        // --- Hol: pași, bătăi, clanță, ușa ---
        SetLoop(hallSteps, Ramp(t, stepsStart, stepsStart + 4f) * (1f - Ramp(t, stepsEnd - 3f, stepsEnd)));
        if (hallSteps != null && hallStepsFrom != null && hallStepsTo != null)
            hallSteps.transform.position = Vector3.Lerp(hallStepsFrom.position, hallStepsTo.position,
                                                        Ramp(t, stepsStart, stepsEnd));
        if (!jumped)
        {
            if (knock != null && knock.clip != null)
                for (int i = 0; i < Mathf.Max(1, knockCount); i++)
                    if (Crossed(knockTime + i * knockSpacing)) knock.PlayOneShot(knock.clip, s);
            if (Crossed(handleTime) && doorSource != null && handleClip != null) doorSource.PlayOneShot(handleClip, s);
            if (Crossed(doorOpenStart) && doorSource != null && creakClip != null) doorSource.PlayOneShot(creakClip, s);
        }
        if (door != null)
        {
            float open = Mathf.SmoothStep(0f, 1f, Ramp(t, doorOpenStart, doorOpenStart + doorOpenDuration));
            door.rotation = Quaternion.AngleAxis(open * doorOpenAngle, Vector3.up) * _doorBase;
        }

        // --- Umbra: apariție + drum ---
        if (shadow != null)
        {
            float k;
            if (t < shadowAppearStart) k = 0f;
            else if (t < shadowAppearEnd) k = Mathf.Lerp(0f, 0.3f, Ramp(t, shadowAppearStart, shadowAppearEnd));
            else k = Mathf.Lerp(0.3f, 1f, Ramp(t, shadowAppearEnd, shadowArriveTime));
            // intensityScale mai mic = umbra rămâne mai departe
            if (k > 0.3f) k = 0.3f + (k - 0.3f) * s;
            if (jumped) shadow.SnapIntensity(k); else shadow.SetIntensity(k);

            if (!jumped)
            {
                if (Crossed(shadowAppearStart) && !string.IsNullOrEmpty(peekState))
                    shadow.PlayState(peekState, 0.2f);
                if (twitchTimes != null)
                    foreach (var tt in twitchTimes)
                        if (Crossed(tt)) shadow.PlayState(twitchState, 0.08f, twitchDuration);
            }

            shadow.headTilt = Mathf.SmoothStep(0f, 1f, Ramp(t, headTiltStart, headTiltEnd));
            shadow.lean = Mathf.SmoothStep(0f, 1f, Ramp(t, leanStart, leanEnd)) * s;
            shadow.armReach = Mathf.SmoothStep(0f, 1f, Ramp(t, armStart, armEnd)) * s;
        }

        // --- Șoapte care se plimbă prin cameră ---
        if (whisperSources != null && playerHead != null)
        {
            float wv = Ramp(t, whispersStart, whispersStart + 10f);
            for (int i = 0; i < whisperSources.Length; i++)
            {
                var w = whisperSources[i];
                if (w == null) continue;
                float phase = i * Mathf.PI * 2f / whisperSources.Length;
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float a = phase + dirSign * Time.time * whisperSpeed * (1f + 0.3f * i);
                Vector3 c = playerHead.position;
                w.transform.position = new Vector3(c.x + Mathf.Cos(a) * whisperRadius,
                                                   whisperHeight + Mathf.Sin(Time.time * 0.3f + i) * 0.3f,
                                                   c.z + Mathf.Sin(a) * whisperRadius);
                SetLoop(w, wv);
            }
        }

        // --- Scârțâit de podea la pașii umbrei ---
        // Implicit: sincronizat cu pașii din animație (evenimentul Footstep). Varianta veche, cu interval fix,
        // rămâne doar dacă debifezi syncCreaksWithFeet.
        if (!syncCreaksWithFeet && shadow != null && floorCreakSource != null && floorCreakClips != null && floorCreakClips.Length > 0)
        {
            floorCreakSource.transform.position = shadow.transform.position;
            if (shadow.IsWalking && !jumped)
            {
                _creakTimer -= Time.deltaTime;
                if (_creakTimer <= 0f)
                {
                    _creakTimer = floorCreakInterval * Random.Range(0.8f, 1.3f);
                    var clip = floorCreakClips[Random.Range(0, floorCreakClips.Length)];
                    if (clip != null) floorCreakSource.PlayOneShot(clip, s);
                }
            }
        }

        // --- Inimă, respirație, murmure ---
        // inima: pornește la heartbeatStart, dar se aude și mai devreme dacă jucătorul se sperie
        SetLoop(heartbeat, Mathf.Max(Ramp(t, heartbeatStart, heartbeatStart + 12f), fear * Ramp(t, shadowAppearStart, shadowAppearStart + 3f)));
        if (heartbeat != null) heartbeat.pitch = Mathf.Lerp(1f, 1.25f, Ramp(t, heartbeatStart, episodeLength) * s) + 0.35f * fear;

        SetLoop(breathing, Ramp(t, breathingStart, breathingStart + 10f));
        if (breathing != null && shadow != null)
            breathing.transform.position = shadow.transform.position + Vector3.up * 1.7f;

        SetLoop(murmurs, Ramp(t, murmursStart, murmursStart + 12f));

        // --- Sunete scurte din colțuri diferite ---
        if (randomSource != null && randomClips != null && randomClips.Length > 0 && playerHead != null)
        {
            if (jumped) _nextRandom = t + Random.Range(randomIntervalMin, randomIntervalMax);
            else if (t >= randomSoundsStart && t >= _nextRandom)
            {
                _nextRandom = t + Random.Range(randomIntervalMin, randomIntervalMax) / Mathf.Max(0.3f, s);
                Vector2 r = Random.insideUnitCircle.normalized * randomRadius;
                randomSource.transform.position = playerHead.position + new Vector3(r.x, Random.Range(-0.5f, 1f), r.y);
                var clip = randomClips[Random.Range(0, randomClips.Length)];
                if (clip != null) randomSource.PlayOneShot(clip, s);
            }
        }

        // --- Plutire: te ridici încet, apoi cazi scurt (factorul vestibulo-motor) ---
        if ((enableTilt || enableFloat) && xrOrigin != null && playerHead != null)
            xrOrigin.SetPositionAndRotation(_xrBasePos, _xrBaseRot);
        if (enableFloat && xrOrigin != null && playerHead != null)
        {
            float env = Mathf.SmoothStep(0f, 1f, Ramp(t, floatStart, floatStart + 12f));
            float bob = 1f + 0.25f * Mathf.Sin(t * 1.05f);
            float y, pitch;
            if (t < dropTime) { y = floatHeight * env * bob; pitch = floatPitch * env; }
            else
            {
                float d = t - dropTime;
                float atDrop = floatHeight * env * bob;
                if (d < 0.25f) { float q = d / 0.25f; y = Mathf.Lerp(atDrop, -dropDepth, q * q); }
                else y = Mathf.Lerp(-dropDepth, 0f, Mathf.SmoothStep(0f, 1f, (d - 0.25f) / 2.5f));
                pitch = floatPitch * (1f - Mathf.Clamp01(d / 0.5f));
            }
            xrOrigin.position += Vector3.up * y * s;
            Vector3 right = playerHead.right; right.y = 0f;
            if (right.sqrMagnitude > 0.001f && Mathf.Abs(pitch) > 0.001f)
                xrOrigin.RotateAround(playerHead.position, right.normalized, -pitch * s);
            if (!jumped && Crossed(dropTime))
            {
                if (dropClip != null) AudioSource.PlayClipAtPoint(dropClip, playerHead.position + Vector3.down * 0.3f, 1f);
                if (_buzz == null) _buzz = FindFirstObjectByType<SleepBuzz>();
                if (_buzz != null) _buzz.Pulse(0.9f, 0.35f);
            }
        }
        if (enableTilt && xrOrigin != null && playerHead != null)
        {
            float amount = Ramp(t, tiltStart, tiltStart + 8f) * s;
            float roll = Mathf.Sin(t * 0.4f) * tiltMaxDegrees * amount;
            Vector3 fwd = playerHead.forward; fwd.y = 0f;
            if (amount > 0f && fwd.sqrMagnitude > 0.001f)
                xrOrigin.RotateAround(playerHead.position, fwd.normalized, roll);
        }
    }

    // --- utilitare ---

    /// <summary>0 înainte de a, 1 după b, liniar între.</summary>
    static float Ramp(float t, float a, float b)
    {
        if (b <= a) return t >= a ? 1f : 0f;
        return Mathf.Clamp01((t - a) / (b - a));
    }

    bool Crossed(float moment) => _lastTime < moment && time >= moment;

    void SetLoop(AudioSource src, float level)
    {
        if (src == null) return;
        int i = System.Array.IndexOf(_loops, src);
        float max = i >= 0 ? _maxVol[i] : 1f;
        src.volume = max * Mathf.Clamp01(level) * intensityScale * _outro;
    }
}
