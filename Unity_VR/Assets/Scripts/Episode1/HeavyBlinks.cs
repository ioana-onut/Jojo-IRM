using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ochii care se închid singuri: pleoapele cad încet, se face negru o clipă,
/// iar când ochii se deschid, ceva din cameră s-a schimbat.
/// </summary>
public class HeavyBlinks : MonoBehaviour
{
    public enum Change { Nothing, ShadowCloser, FigureAtBedFoot }

    [System.Serializable]
    public struct Blink
    {
        public float time;          // secunda din episod
        public Change change;
    }

    public EpisodeManager episode;
    public PeripheralShadows figures;
    [Tooltip("Unde apare silueta la picioarele patului (calculat în editor).")]
    public Transform bedFoot;

    public Blink[] blinks =
    {
        new Blink { time = 84f,  change = Change.Nothing },
        new Blink { time = 97f,  change = Change.ShadowCloser },
        new Blink { time = 112f, change = Change.FigureAtBedFoot },
        new Blink { time = 134f, change = Change.ShadowCloser },
    };

    [Header("Pleoapele")]
    [Tooltip("Cât durează căderea pleoapelor (s).")]
    public float closeSeconds = 0.6f;
    [Tooltip("Cât stă negru (s).")]
    public float closedSeconds = 0.5f;
    [Tooltip("Cât durează deschiderea (s).")]
    public float openSeconds = 0.35f;
    [Tooltip("Cu cât avansează umbra la o clipire (secunde din cronologie).")]
    public float shadowJump = 6f;
    [Tooltip("Cât stă silueta de la picioarele patului după ce deschizi ochii.")]
    public float bedFootSeconds = 2.2f;

    Vignette _vig;
    ColorAdjustments _col;
    float _lastT = -1f;
    bool _busy;

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (figures == null) figures = FindFirstObjectByType<PeripheralShadows>();
        var go = new GameObject("HeavyBlinks_Volume");
        go.transform.SetParent(transform, false);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true; vol.priority = 40f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        _vig = prof.Add<Vignette>(true); _vig.color.Override(Color.black); _vig.smoothness.Override(1f); _vig.intensity.Override(0f);
        _col = prof.Add<ColorAdjustments>(true); _col.postExposure.Override(0f);
        vol.sharedProfile = prof;
        _vig.active = false; _col.active = false;
    }

    void Update()
    {
        if (episode == null) return;
        float t = episode.time;
        bool natural = _lastT >= 0f && t > _lastT && t - _lastT < 1f;
        if (natural && !_busy && blinks != null)
            foreach (var b in blinks)
                if (_lastT < b.time && t >= b.time) { StartCoroutine(DoBlink(b.change)); break; }
        _lastT = t;
    }

    void Lids(float closed)   // 0 = deschis, 1 = închis
    {
        bool on = closed > 0.001f;
        _vig.active = on; _col.active = on;
        // pleoapele: marginile se strâng de sus și de jos, apoi totul se întunecă
        _vig.intensity.value = Mathf.Lerp(0f, 1f, Mathf.Clamp01(closed * 1.4f));
        _col.postExposure.value = -10f * Mathf.Pow(Mathf.Clamp01((closed - 0.35f) / 0.65f), 1.5f);
    }

    IEnumerator DoBlink(Change change)
    {
        _busy = true;
        // pleoapele cad greu: o mică încercare de a le ține deschise, apoi se închid
        for (float e = 0f; e < closeSeconds; e += Time.deltaTime)
        {
            float p = e / closeSeconds;
            float droop = Mathf.SmoothStep(0f, 1f, p) - 0.12f * Mathf.Sin(p * Mathf.PI) * (p < 0.6f ? 1f : 0f);
            Lids(Mathf.Clamp01(droop));
            yield return null;
        }
        Lids(1f);

        // în întuneric, ceva se schimbă
        if (change == Change.ShadowCloser && episode != null)
            episode.time = Mathf.Min(episode.time + shadowJump, episode.shadowArriveTime);
        else if (change == Change.FigureAtBedFoot && figures != null && bedFoot != null)
            figures.ShowAt(bedFoot.position, closedSeconds + openSeconds + bedFootSeconds);

        yield return new WaitForSeconds(closedSeconds);

        for (float e = 0f; e < openSeconds; e += Time.deltaTime)
        {
            Lids(1f - Mathf.SmoothStep(0f, 1f, e / openSeconds));
            yield return null;
        }
        Lids(0f);

        // silueta de la picioarele patului dispare la o clipire scurtă
        if (change == Change.FigureAtBedFoot && figures != null)
        {
            yield return new WaitForSeconds(bedFootSeconds);
            for (float e = 0f; e < 0.15f; e += Time.deltaTime) { Lids(e / 0.15f); yield return null; }
            Lids(1f);
            figures.HideNow();
            yield return new WaitForSeconds(0.12f);
            for (float e = 0f; e < 0.2f; e += Time.deltaTime) { Lids(1f - e / 0.2f); yield return null; }
            Lids(0f);
        }
        _lastT = episode != null ? episode.time : _lastT;   // saltul din cronologie nu declanșează alte clipiri
        _busy = false;
    }
}
