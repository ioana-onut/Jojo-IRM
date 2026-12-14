using UnityEngine;

/// O umbră de sperietură (atârnată de tavan sau ca un păianjen în colț), cu capul răsucit spre jucător.
/// Apare brusc la un moment din cronologie, poate spune o replică și dispare după câteva secunde.
public class CeilingScare : MonoBehaviour
{
    [Header("Cronologie (secundele din EpisodeManager)")]
    public EpisodeManager episode;
    public float appearTime = 69f;
    public float duration = 4f;

    [Header("Sunet")]
    public AudioSource voice;              // 3D, pe capul umbrei
    public AudioClip voiceClip;            // „I am in here”
    public float voiceDelay = 0.6f;        // vocea vine la scurt timp după ce apare
    public AudioClip stingClip;            // pocnet/trosnet la apariție (opțional)

    [Header("Aspect")]
    public Animator animator;
    public string animState = "Twitch";
    public Transform playerHead;
    [Range(0f, 1f)] public float headLook = 0.85f;    // cât își răsucește capul spre jucător
    [Tooltip("În câte secunde își întoarce capul spre jucător (0 = imediat).")]
    public float headTurnSeconds = 0f;
    [Tooltip("Cât de departe se poate răsuci capul față de corp (grade).")]
    public float headMaxAngle = 179f;
    public string colorProperty = "_BaseColor";
    public string glowMaterialKeyword = "Ochi";
    [ColorUsage(false, true)] public Color glowColor = new Color(1f, 0.9f, 0.75f) * 3f;

    Renderer[] _renderers;
    Transform _head, _neck;
    Vector3 _faceLocal = Vector3.forward;   // direcția feței, în spațiul osului „head”
    MaterialPropertyBlock _mpb;
    int _colorId;
    bool _shown;
    float _shownAt;
    bool _voicePlayed;
    float _lastT = -1f;
    float _yawSign;          // în ce parte se răsucește capul (fixată la apariție, ca să nu sară stânga-dreapta)

    float Unwrap(float yaw)
    {
        if (_yawSign == 0f) _yawSign = yaw >= 0f ? 1f : -1f;
        if (Mathf.Sign(yaw) != _yawSign && Mathf.Abs(yaw) > 90f) yaw += 360f * _yawSign;
        return Mathf.Clamp(yaw, -headMaxAngle, headMaxAngle);
    }

    void Awake()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "head") _head = t;
            if (t.name == "neck") _neck = t;
        }
        // direcția feței: de la centrul capului spre ochi/zâmbet (punctele care strălucesc de lângă cap)
        if (_head != null) _faceLocal = Quaternion.Inverse(_head.rotation) * FaceDirection();
        _mpb = new MaterialPropertyBlock();
        _colorId = Shader.PropertyToID(colorProperty);
        if (episode == null) episode = FindFirstObjectByType<EpisodeManager>();
        if (playerHead == null && episode != null) playerHead = episode.playerHead;
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
        SetVisible(false);
    }

    void Update()
    {
        if (episode == null) return;
        float t = episode.time;
        bool shouldShow = t >= appearTime && t < appearTime + duration;
        bool natural = _lastT >= 0f && Mathf.Abs(t - _lastT) < 1f;   // nu la sărituri cu slider-ul

        if (shouldShow && !_shown)
        {
            SetVisible(true);
            _shown = true; _shownAt = Time.time; _voicePlayed = false; _yawSign = 0f;
            if (animator != null && !string.IsNullOrEmpty(animState)) animator.Play(animState, 0, 0f);
            if (natural && voice != null && stingClip != null) voice.PlayOneShot(stingClip);
        }
        else if (!shouldShow && _shown)
        {
            SetVisible(false);
            _shown = false;
        }

        if (_shown && !_voicePlayed && natural && Time.time - _shownAt >= voiceDelay)
        {
            if (voice != null && voiceClip != null) voice.PlayOneShot(voiceClip);
            _voicePlayed = true;
        }
        _lastT = t;
    }

    void LateUpdate()
    {
        if (!_shown || _head == null || playerHead == null) return;
        // capul răsucit spre jucător (după animație)
        Vector3 to = (playerHead.position - _head.position).normalized;
        Vector3 axis0 = transform.up;
        float wT = headLook * (headTurnSeconds > 0f ? Mathf.SmoothStep(0f, 1f, (Time.time - _shownAt) / headTurnSeconds) : 1f);
        if (_neck != null)
        {
            // jumătate din răsucire o face gâtul, ca pielea să nu se strângă într-un singur punct
            Vector3 f0 = _head.rotation * _faceLocal;
            float y0 = Vector3.SignedAngle(Vector3.ProjectOnPlane(f0, axis0), Vector3.ProjectOnPlane(to, axis0), axis0);
            y0 = Unwrap(y0);
            _neck.rotation = Quaternion.AngleAxis(y0 * wT * 0.5f, axis0) * _neck.rotation;
        }
        Vector3 face = _head.rotation * _faceLocal;
        // răsucire în jurul verticalei corpului (ca o bufniță), apoi aplecare spre jucător
        Vector3 axis = transform.up;
        float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(face, axis), Vector3.ProjectOnPlane(to, axis), axis);
        yaw = Mathf.Clamp(yaw, -headMaxAngle, headMaxAngle);
        if (_neck == null) yaw = Unwrap(yaw);
        float w = headLook * (headTurnSeconds > 0f ? Mathf.SmoothStep(0f, 1f, (Time.time - _shownAt) / headTurnSeconds) : 1f);
        Quaternion yawQ = Quaternion.AngleAxis(yaw * w, axis);
        Vector3 face2 = yawQ * face;
        Quaternion fr = Quaternion.FromToRotation(face2, to);
        fr.ToAngleAxis(out float pa, out Vector3 pax);
        if (pa > 180f) pa -= 360f;
        fr = Quaternion.AngleAxis(Mathf.Clamp(pa, -35f, 35f), pax);      // niciodată nu se uită în sus/jos mai mult de 35°
        Quaternion pitch = Quaternion.Slerp(Quaternion.identity, fr, w);
        _head.rotation = pitch * yawQ * _head.rotation;
    }

    Vector3 FaceDirection()
    {
        var smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null || _head == null) return transform.forward;
        var mats = smr.sharedMaterials;
        int glow = -1;
        for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.Contains(glowMaterialKeyword)) glow = i;
        if (glow < 0) return transform.forward;
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        var verts = baked.vertices;
        var idx = baked.GetTriangles(glow);
        Vector3 sum = Vector3.zero; int n = 0;
        var m = smr.transform.localToWorldMatrix;
        foreach (var i in idx)
        {
            Vector3 w = m.MultiplyPoint3x4(verts[i]);
            if ((w - _head.position).sqrMagnitude < 0.45f * 0.45f) { sum += w; n++; }   // doar ochii și zâmbetul, nu unghiile
        }
        Destroy(baked);
        if (n == 0) return transform.forward;
        Vector3 d = sum / n - _head.position;
        d -= Vector3.Project(d, transform.up) * 0.5f;      // ochii sunt puțin sub centrul capului; nu vrem privire în jos
        return d.sqrMagnitude > 1e-6f ? d.normalized : transform.forward;
    }

    void SetVisible(bool on)
    {
        if (_renderers == null) return;
        foreach (var r in _renderers)
        {
            r.enabled = on;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                bool glow = mats[i] != null && mats[i].name.Contains(glowMaterialKeyword);
                r.GetPropertyBlock(_mpb, i);
                Color c = glow ? glowColor : Color.black;
                c.a = 1f;
                _mpb.SetColor(_colorId, c);
                r.SetPropertyBlock(_mpb, i);
            }
        }
    }
}
