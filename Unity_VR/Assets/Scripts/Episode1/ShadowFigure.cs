using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// JOJO – silueta-umbră (factorul "Intrus").
/// Se pune pe obiectul-rădăcină al siluetei (Slender), care are Animator cu AC_Umbra.
///
/// intensity 0..1 controlează apariția și drumul:
///   0.0 – 0.3  : apare treptat în cadrul ușii (fade-in), stă pe loc
///   0.3 – 1.0  : merge pe traseu: ușă → waypoints → punctul final (lângă cap)
///
/// headTilt, lean, armReach (0..1) sunt "emote"-urile, aplicate procedural pe oase.
/// De obicei le controlează EpisodeManager; le poți trage și manual în Inspector pentru test.
/// Materialul trebuie să aibă o culoare cu Reference "_BaseColor" (M_Umbra / SG_Umbra).
/// </summary>
public class ShadowFigure : MonoBehaviour
{
    [Header("Puncte din scenă")]
    [Tooltip("Gol (Empty) în cadrul ușii – aici apare umbra.")]
    public Transform doorPoint;
    [Tooltip("Puncte intermediare, în ordine (ex. Waypoint_1, BedPoint). Ocolesc pereți/mobilă.")]
    public Transform[] waypoints;
    [Tooltip("Punctul final: lângă capul utilizatorului (HeadPoint).")]
    [FormerlySerializedAs("bedPoint")]
    public Transform endPoint;
    [Tooltip("Main Camera din XR Origin (capul utilizatorului). Gol = se caută singur.")]
    public Transform playerHead;

    [Header("Intensitate (0 = invizibilă, 1 = la punctul final)")]
    [Range(0f, 1f)] public float intensity = 0f;
    [Tooltip("Bifat = crește singură (doar pentru teste fără EpisodeManager).")]
    public bool autoIncrease = false;
    public float secondsToFull = 80f;
    [Tooltip("Cât de repede urmează umbra valoarea de intensitate (evită salturile).")]
    public float smoothing = 0.5f;

    [Header("Emote (0..1)")]
    [Range(0f, 1f)] public float headTilt = 0f;
    [Range(0f, 1f)] public float lean = 0f;
    [Range(0f, 1f)] public float armReach = 0f;
    public float headTiltAngle = 25f;
    [Tooltip("Cât se apleacă trunchiul spre tine (grade, împărțit pe coloană).")]
    public float leanAngle = 65f;
    [Tooltip("Cât de sus ridică brațele spre tine (grade).")]
    public float armReachAngle = 80f;
    [Tooltip("Bifat = ambele mâini vin spre tine. Debifat = doar mâna dreaptă.")]
    public bool bothArms = true;
    [Tooltip("Cât se îndoaie degetele spre tine (grade), ca un gest de apucare.")]
    public float fingerCurlAngle = 25f;

    [Header("Aspect")]
    public string colorProperty = "_BaseColor";
    [Range(0f, 1f)] public float maxAlpha = 1f;
    [Range(0f, 0.5f)] public float flickerAmount = 0.06f;
    public float flickerSpeed = 2f;
    public float turnSpeed = 0.5f;

    [Header("Animație")]
    public Animator animator;
    public string idleState = "Idle";
    public string walkState = "Walk";
    public float walkThreshold = 0.02f;

    Renderer[] _renderers;
    MaterialPropertyBlock _mpb;
    int _colorId;
    float _shownIntensity;
    bool _walking;
    Vector3 _lastPos;
    Transform _spine, _chest, _chest1, _neck, _head, _upperArmR, _forearmR, _upperArmL, _forearmL;
    Transform[] _fingers;

    void Awake()
    {
        _renderers = GetComponentsInChildren<Renderer>();
        _mpb = new MaterialPropertyBlock();
        _colorId = Shader.PropertyToID(colorProperty);
        if (playerHead == null && Camera.main != null) playerHead = Camera.main.transform;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;

        _spine = FindBone("spine");
        _chest = FindBone("chest");
        _chest1 = FindBone("chest1");
        _neck = FindBone("neck");
        _head = FindBone("head");
        _upperArmR = FindBone("upper_arm.R");
        _forearmR = FindBone("forearm.R");
        _upperArmL = FindBone("upper_arm.L");
        _forearmL = FindBone("forearm.L");

        var fingers = new System.Collections.Generic.List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("f_") && t.name.Contains(".01.")) fingers.Add(t);
        _fingers = fingers.ToArray();

        string missing = "";
        if (_spine == null) missing += " spine";
        if (_head == null) missing += " head";
        if (_upperArmR == null) missing += " upper_arm.R";
        if (_upperArmL == null) missing += " upper_arm.L";
        if (missing.Length > 0)
            Debug.LogWarning($"[ShadowFigure] Nu am găsit oasele:{missing}");
        else
            Debug.Log($"[ShadowFigure] Oase găsite: brațe pe '{_upperArmR.parent.name}', degete: {_fingers.Length}");
    }

    void Start()
    {
        _shownIntensity = intensity;
        if (doorPoint != null) transform.position = doorPoint.position;
        _lastPos = transform.position;
        Apply();
    }

    void Update()
    {
        if (autoIncrease)
            intensity = Mathf.Clamp01(intensity + Time.deltaTime / Mathf.Max(0.01f, secondsToFull));

        _shownIntensity = Mathf.MoveTowards(_shownIntensity, intensity, Time.deltaTime * smoothing);
        Apply();
    }

    // După Animator: îndoim oasele peste animație.
    void LateUpdate()
    {
        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;

        if (lean > 0f)
        {
            float a = lean * leanAngle;
            Bend(_spine, right, a * 0.35f);
            Bend(_chest, right, a * 0.3f);
            Bend(_chest1, right, a * 0.2f);
            Bend(_neck, right, a * 0.15f);
        }
        if (headTilt > 0f)
            Bend(_head, fwd, headTilt * headTiltAngle);
        if (armReach > 0f)
        {
            if (playerHead != null)
            {
                // brațele țintesc fața utilizatorului
                AimArm(_upperArmR, _forearmR, armReach);
                if (bothArms)
                {
                    // mâna stângă rămâne puțin în urma celei drepte – mai neliniștitor
                    float lag = Mathf.Clamp01(armReach * 1.25f - 0.25f);
                    AimArm(_upperArmL, _forearmL, lag * 0.9f);
                }
            }
            else
            {
                // fără cap de țintit: brațele se ridică înainte
                Bend(_upperArmR, right, -armReach * armReachAngle);
                if (bothArms) Bend(_upperArmL, right, -armReach * armReachAngle * 0.9f);
            }
            if (_fingers != null)
                foreach (var f in _fingers)
                    Bend(f, right, armReach * fingerCurlAngle);
        }
    }

    /// <summary>Rotește brațul (și apoi antebrațul) ca să arate spre capul utilizatorului.</summary>
    void AimArm(Transform upper, Transform fore, float amount)
    {
        if (upper == null || fore == null || amount <= 0f) return;
        Vector3 target = playerHead.position;

        // brațul: de la umăr spre față
        Vector3 cur = (fore.position - upper.position).normalized;
        Vector3 want = (target - upper.position).normalized;
        upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), amount) * upper.rotation;

        // antebrațul: de la cot spre față (dacă are un copil – mâna)
        if (fore.childCount > 0)
        {
            Transform hand = fore.GetChild(0);
            Vector3 cur2 = (hand.position - fore.position).normalized;
            Vector3 want2 = (target - fore.position).normalized;
            fore.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur2, want2), amount * 0.8f) * fore.rotation;
        }
    }

    static void Bend(Transform bone, Vector3 axis, float angle)
    {
        if (bone == null) return;
        bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
    }

    Transform FindBone(string boneName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }

    void Apply()
    {
        float k = _shownIntensity;

        // 1) Poziția pe traseu.
        if (doorPoint != null && endPoint != null)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, k));
            transform.position = PointOnPath(t);
        }

        // 2) Orientarea: încotro merge când merge, spre utilizator când stă.
        Vector3 dir = Vector3.zero;
        Vector3 moveDir = transform.position - _lastPos;
        moveDir.y = 0f;
        if (_walking && moveDir.sqrMagnitude > 0.000001f) dir = moveDir;
        else if (playerHead != null) dir = playerHead.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            float rate = _walking ? turnSpeed * 4f : turnSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), Time.deltaTime * rate);
        }

        // 3) Animația: Walk cât se mișcă, Idle când stă.
        if (animator != null && Time.deltaTime > 0f)
        {
            float speed = (transform.position - _lastPos).magnitude / Time.deltaTime;
            bool shouldWalk = speed > walkThreshold;
            if (shouldWalk != _walking)
            {
                _walking = shouldWalk;
                string target = _walking ? walkState : idleState;
                if (!animator.HasState(0, Animator.StringToHash(target)))
                    Debug.LogWarning($"[ShadowFigure] Animatorul nu are starea '{target}'.");
                animator.CrossFadeInFixedTime(target, 0.6f);
            }
        }
        _lastPos = transform.position;

        // 4) Opacitatea.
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

    public bool IsWalking => _walking;

    Vector3 PointOnPath(float t)
    {
        int n = 2 + (waypoints != null ? waypoints.Length : 0);
        var pts = new Vector3[n];
        pts[0] = doorPoint.position;
        for (int i = 1; i < n - 1; i++)
            pts[i] = waypoints[i - 1] != null ? waypoints[i - 1].position : pts[i - 1];
        pts[n - 1] = endPoint.position;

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
        if (doorPoint == null || endPoint == null) return;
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
        Gizmos.DrawLine(prev, endPoint.position);
        Gizmos.DrawWireSphere(doorPoint.position, 0.12f);
        Gizmos.DrawWireSphere(endPoint.position, 0.12f);
    }

    /// <summary>0 = invizibilă la ușă, 1 = la punctul final.</summary>
    public void SetIntensity(float value)
    {
        autoIncrease = false;
        intensity = Mathf.Clamp01(value);
    }

    /// <summary>Sare direct la o intensitate, fără tranziție (pentru derulare în teste).</summary>
    public void SnapIntensity(float value)
    {
        SetIntensity(value);
        _shownIntensity = intensity;
    }

    [ContextMenu("Reset la ușă")]
    public void ResetToDoor()
    {
        SnapIntensity(0f);
        headTilt = lean = armReach = 0f;
        if (doorPoint != null) transform.position = doorPoint.position;
    }
}
