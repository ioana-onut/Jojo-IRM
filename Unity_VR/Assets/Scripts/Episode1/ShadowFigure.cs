using UnityEngine;

/// <summary>
/// JOJO – Episodul 1: silueta-umbră (factorul "Intrus").
/// Se pune pe obiectul-rădăcină al siluetei (Slender), care are Animator cu AC_Umbra.
///
/// intensity 0..1 controlează tot:
///   0.0 – 0.3  : apare treptat în cadrul ușii (fade-in), stă pe loc
///   0.3 – 1.0  : se apropie încet de pat
/// Mai târziu, intensity va fi legată de puls (SetIntensity).
///
/// Materialul trebuie să aibă o culoare cu Reference "_BaseColor" (M_Umbra / SG_Umbra).
/// </summary>
public class ShadowFigure : MonoBehaviour
{
    [Header("Puncte din scenă")]
    [Tooltip("Gol (Empty) în cadrul ușii – aici apare umbra.")]
    public Transform doorPoint;
    [Tooltip("Puncte intermediare, în ordine, între ușă și pat (ca să ocolească pereți/mobilă). Poate fi gol.")]
    public Transform[] waypoints;
    [Tooltip("Gol (Empty) la picioarele patului – până aici ajunge la intensitate maximă.")]
    public Transform bedPoint;
    [Tooltip("Main Camera din XR Origin (capul utilizatorului). Gol = se caută singur.")]
    public Transform playerHead;

    [Header("Intensitate (0 = invizibilă, 1 = lângă pat)")]
    [Range(0f, 1f)] public float intensity = 0f;
    [Tooltip("Dacă e bifat, intensitatea crește singură în timp (pentru teste).")]
    public bool autoIncrease = true;
    [Tooltip("Câte secunde durează de la 0 la 1 când autoIncrease e bifat.")]
    public float secondsToFull = 90f;
    [Tooltip("Cât de repede urmează umbra valoarea de intensitate (evită salturile când vine de la puls).")]
    public float smoothing = 0.5f;

    [Header("Aspect")]
    public string colorProperty = "_BaseColor";
    [Range(0f, 1f)] public float maxAlpha = 1f;
    [Tooltip("Pâlpâire ușoară a opacității (0 = deloc).")]
    [Range(0f, 0.5f)] public float flickerAmount = 0.06f;
    public float flickerSpeed = 2f;
    [Tooltip("Cât de încet se întoarce spre utilizator.")]
    public float turnSpeed = 0.5f;

    [Header("Animație")]
    public Animator animator;
    public string idleState = "Idle";
    public string walkState = "Walk";
    [Tooltip("Viteza (m/s) peste care trece pe Walk.")]
    public float walkThreshold = 0.02f;

    [Header("Diagnostic (doar de citit, în Play)")]
    [SerializeField] float debugSpeed;
    [SerializeField] bool debugWalking;
    [SerializeField] bool debugAnimatorFound;
    [SerializeField] string debugAnimatorObject;

    Renderer[] _renderers;
    MaterialPropertyBlock _mpb;
    int _colorId;
    float _shownIntensity;
    bool _walking;
    Vector3 _lastPos;

    void Awake()
    {
        _renderers = GetComponentsInChildren<Renderer>();
        _mpb = new MaterialPropertyBlock();
        _colorId = Shader.PropertyToID(colorProperty);
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false; // poziția o controlează scriptul
    }

    void Start()
    {
        _shownIntensity = intensity;
        if (doorPoint != null)
        {
            transform.position = doorPoint.position;
            transform.rotation = doorPoint.rotation;
        }
        _lastPos = transform.position;
        debugAnimatorFound = animator != null;
        debugAnimatorObject = animator != null ? animator.gameObject.name : "-";
        Debug.Log($"[ShadowFigure] Start pe '{name}'. Animator găsit: {debugAnimatorFound} ({debugAnimatorObject}). " +
                  $"DoorPoint: {(doorPoint ? doorPoint.name : "LIPSĂ")}, BedPoint: {(bedPoint ? bedPoint.name : "LIPSĂ")}");
        Apply();
    }

    void Update()
    {
        if (autoIncrease)
            intensity = Mathf.Clamp01(intensity + Time.deltaTime / Mathf.Max(0.01f, secondsToFull));

        // urmărește lin valoarea țintă
        _shownIntensity = Mathf.MoveTowards(_shownIntensity, intensity, Time.deltaTime * smoothing);
        Apply();
    }

    void Apply()
    {
        float k = _shownIntensity;

        // 1) Poziția: în prima parte doar apare, apoi merge pe traseu (ușă → puncte intermediare → pat).
        if (doorPoint != null && bedPoint != null)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, k));
            transform.position = PointOnPath(t);
        }

        // 2) Orientarea: când merge, se uită încotro merge; când stă, se întoarce lent spre utilizator.
        Vector3 dir = Vector3.zero;
        Vector3 moveDir = transform.position - _lastPos;
        moveDir.y = 0f;
        if (_walking && moveDir.sqrMagnitude > 0.000001f)
            dir = moveDir;
        else if (playerHead != null)
            dir = playerHead.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            float rate = _walking ? turnSpeed * 4f : turnSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), Time.deltaTime * rate);
        }

        // 3) Animația: Walk cât timp se mișcă, Idle când stă.
        if (animator != null && Time.deltaTime > 0f)
        {
            float speed = (transform.position - _lastPos).magnitude / Time.deltaTime;
            bool shouldWalk = speed > walkThreshold;
            debugSpeed = speed;
            debugWalking = _walking;
            if (shouldWalk != _walking)
            {
                _walking = shouldWalk;
                string target = _walking ? walkState : idleState;
                if (!animator.HasState(0, Animator.StringToHash(target)))
                    Debug.LogWarning($"[ShadowFigure] Animatorul nu are starea '{target}'. Verifică numele stărilor în AC_Umbra.");
                Debug.Log($"[ShadowFigure] trec pe {target} (viteză {speed:F2} m/s)");
                animator.CrossFadeInFixedTime(target, 0.6f);
            }
        }
        _lastPos = transform.position;

        // 4) Opacitatea: apare treptat + pâlpâire ușoară, ca un fum.
        float alpha = Mathf.InverseLerp(0f, 0.3f, k) * maxAlpha;
        float noise = (Mathf.PerlinNoise(Time.time * flickerSpeed, 0f) - 0.5f) * 2f;
        alpha = Mathf.Clamp01(alpha + noise * flickerAmount * alpha);

        Color c = new Color(0f, 0f, 0f, alpha);
        foreach (var r in _renderers)
        {
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(_colorId, c);
            r.SetPropertyBlock(_mpb);
        }
    }

    /// <summary>Punctul de pe traseul ușă → waypoints → pat, la fracțiunea t (0..1) din lungimea totală.</summary>
    Vector3 PointOnPath(float t)
    {
        int n = 2 + (waypoints != null ? waypoints.Length : 0);
        var pts = new Vector3[n];
        pts[0] = doorPoint.position;
        for (int i = 1; i < n - 1; i++)
            pts[i] = waypoints[i - 1] != null ? waypoints[i - 1].position : pts[i - 1];
        pts[n - 1] = bedPoint.position;

        float total = 0f;
        for (int i = 1; i < n; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
        if (total < 0.0001f) return pts[0];

        float target = Mathf.Clamp01(t) * total;
        for (int i = 1; i < n; i++)
        {
            float seg = Vector3.Distance(pts[i - 1], pts[i]);
            if (target <= seg || i == n - 1)
                return Vector3.Lerp(pts[i - 1], pts[i], seg > 0f ? Mathf.Clamp01(target / seg) : 1f);
            target -= seg;
        }
        return pts[n - 1];
    }

    void OnDrawGizmos()
    {
        if (doorPoint == null || bedPoint == null) return;
        Gizmos.color = new Color(0.6f, 0.2f, 1f);
        Vector3 prev = doorPoint.position;
        if (waypoints != null)
            foreach (var w in waypoints)
            {
                if (w == null) continue;
                Gizmos.DrawLine(prev, w.position);
                Gizmos.DrawWireSphere(w.position, 0.1f);
                prev = w.position;
            }
        Gizmos.DrawLine(prev, bedPoint.position);
        Gizmos.DrawWireSphere(doorPoint.position, 0.12f);
        Gizmos.DrawWireSphere(bedPoint.position, 0.12f);
    }

    /// <summary>Apelează din alt script (managerul de episod / puls). 0 = invizibilă, 1 = lângă pat.</summary>
    public void SetIntensity(float value)
    {
        autoIncrease = false;
        intensity = Mathf.Clamp01(value);
    }

    /// <summary>Pentru teste: repornește umbra de la ușă.</summary>
    [ContextMenu("Reset la ușă")]
    public void ResetToDoor()
    {
        intensity = 0f;
        _shownIntensity = 0f;
        if (doorPoint != null) transform.position = doorPoint.position;
    }
}
