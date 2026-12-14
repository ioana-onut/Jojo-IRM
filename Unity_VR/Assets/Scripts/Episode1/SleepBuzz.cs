using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Bâzâitul și vibrațiile de la începutul paraliziei în somn: un zumzet electric în urechi
/// și o vibrație prin tot corpul (controllerele), care cresc și apoi se retrag.
/// Revine scurt înainte să apară umbra și la senzația de cădere.
/// </summary>
public class SleepBuzz : MonoBehaviour
{
    public EpisodeManager episode;
    public AudioClip buzzClip;
    [Range(0f, 1f)] public float volume = 0.7f;
    [Range(0f, 1f)] public float hapticStrength = 0.35f;

    [System.Serializable]
    public struct Wave { public float start, peak, end; }

    [Tooltip("Valurile de bâzâit (secunde din episod): pornește, e maxim, se stinge.")]
    public Wave[] waves =
    {
        new Wave { start = 1f, peak = 9f, end = 19f },      // trezirea în paralizie
        new Wave { start = 54f, peak = 58f, end = 63f },    // chiar înainte să apară umbra
    };

    [Header("Stare (doar de citit)")]
    [Range(0f, 1f)] public float level;

    AudioSource _src;
    float _nextHaptic;
    readonly List<InputDevice> _devices = new List<InputDevice>();

    void Start()
    {
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        _src = gameObject.AddComponent<AudioSource>();
        _src.clip = buzzClip; _src.loop = true; _src.playOnAwake = false;
        _src.spatialBlend = 0f;           // „în cap”, nu dintr-un loc anume
        _src.volume = 0f;
    }

    void Update()
    {
        if (episode == null) return;
        float t = episode.time;
        float l = 0f;
        if (waves != null)
            foreach (var w in waves)
            {
                float up = Mathf.InverseLerp(w.start, w.peak, t);
                float down = 1f - Mathf.InverseLerp(w.peak, w.end, t);
                if (t >= w.start && t <= w.end) l = Mathf.Max(l, Mathf.SmoothStep(0f, 1f, Mathf.Min(up, down)));
            }
        if (!episode.playing && t >= episode.episodeLength) l = 0f;
        level = Mathf.MoveTowards(level, l, Time.deltaTime * 2f);

        if (_src != null && buzzClip != null)
        {
            _src.volume = volume * level;
            _src.pitch = 1f + 0.04f * Mathf.Sin(Time.time * 0.7f) * level;
            if (level > 0.001f && !_src.isPlaying) _src.Play();
            if (level <= 0.001f && _src.isPlaying) _src.Stop();
        }

        // vibrații în ambele controllere, în valuri scurte
        if (level > 0.02f && Time.time >= _nextHaptic)
        {
            _nextHaptic = Time.time + 0.1f;
            float amp = hapticStrength * level * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 3f, 0f));
            Pulse(amp, 0.12f);
        }
    }

    /// Un impuls de vibrație în ambele mâini (folosit și de alte scripturi, ex. la cădere).
    public void Pulse(float amplitude, float seconds)
    {
        _devices.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, _devices);
        foreach (var d in _devices)
            if (d.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                d.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), seconds);
    }
}
