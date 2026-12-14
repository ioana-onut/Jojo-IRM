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
    [Tooltip("Opțional: punct ascuns în spatele peretelui, lângă tocul ușii. Aici stă umbra cât apare (Peek): " +
             "se văd întâi degetele pe toc, apoi capul. Apoi iese în ușă (DoorPoint). Rotația punctului = direcția în care privește.")]
    public Transform peekPoint;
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

    [Header("Ochi și zâmbet (materialul cu numele care conține cuvântul de mai jos)")]
    public string glowMaterialKeyword = "Ochi";
    [ColorUsage(false, true)] public Color glowColor = new Color(1f, 0.9f, 0.75f) * 2.5f;
    [Range(0f, 1f)] public float glowLevel = 1f;
    [Tooltip("Cât de tare sclipesc ochii la o sclipire (1 = de două ori mai tare).")]
    public float glintBoost = 1.2f;
    public float glintIntervalMin = 4f;
    public float glintIntervalMax = 9f;

    [Header("Animație")]
    public Animator animator;
    public string idleState = "Idle";
    public string walkState = "Walk";
    public string peekState = "Peek";
    public float walkThreshold = 0.02f;
    [Tooltip("Viteza de mers (m/s). Animația Walk e încetinită/accelerată ca tălpile să nu alunece.")]
    public float pace = 0.18f;
    [Tooltip("Starea de „dat din cap” și cât de încet o joacă (0.5 = de două ori mai lent).")]
    public string twitchState = "Twitch";
    [Range(0.2f, 1f)] public float twitchPlayback = 1f;
    [Tooltip("Cât stă pe loc cât face gestul (s).")]
    public float twitchHold = 6.5f;
    [Tooltip("Cât de repede apare umbra (0.05 = în ~3 s de la deschiderea ușii).")]
    public float appearK = 0.05f;
    [Tooltip("Viteza la care animația Walk (viteză 1) are pasul natural, fără alunecare.")]
    public float strideSpeed = 0.39f;
    [Tooltip("Cât se retrage de la perete în hol înainte să vină spre ușă.")]
    public float wallClearance = 0.45f;

    Renderer[] _renderers;
    MaterialPropertyBlock _mpb;
    int _colorId;
    float _shownIntensity;
    bool _walking;
    float _dist;            // cât a mers efectiv pe traseu (m)
    bool _moving;           // e într-o rafală de mers
    float _holdUntil;       // stă pe loc (ex. cât dă din cap)
    float _speedSm;         // viteza netezită, pentru ritmul pașilor
    Vector3 _lastPos;
    Transform _spine, _chest, _chest1, _neck, _head, _upperArmR, _forearmR, _upperArmL, _forearmL;
    Transform[] _fingers;
    float _nextGlint = 3f, _glintStart = -10f;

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
        if (peekPoint != null) transform.SetPositionAndRotation(peekPoint.position, peekPoint.rotation);
        else if (doorPoint != null) transform.position = doorPoint.position;
        _lastPos = transform.position;
        _footL = FindBone("foot.L"); _footR = FindBone("foot.R");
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
        // pașii: detectăm când un picior atinge podeaua (după animație)
        CheckFoot(_footL, ref _hL, ref _descL);
        CheckFoot(_footR, ref _hR, ref _descR);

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

    /// <summary>Se declanșează când un picior al umbrei atinge podeaua (poziția piciorului).</summary>
    public event System.Action<Vector3> Footstep;
    [Header("Pași")]
    [Tooltip("Înălțimea maximă a gleznei (m) la care o coborâre e considerată pas.")]
    public float footstepMaxHeight = 0.2f;
    Transform _footL, _footR;
    float _hL = 99f, _hR = 99f, _lastStepTime;
    bool _descL, _descR;

    void CheckFoot(Transform foot, ref float prevH, ref bool desc)
    {
        if (foot == null) return;
        float h = foot.position.y - transform.position.y;
        if (h < prevH - 0.0005f) desc = true;
        else if (desc && h > prevH + 0.0005f)
        {
            desc = false;
            if (_walking && prevH < footstepMaxHeight * Mathf.Max(0.01f, transform.lossyScale.y)
                && Time.time - _lastStepTime > 0.25f)
            {
                _lastStepTime = Time.time;
                Footstep?.Invoke(foot.position);
            }
        }
        prevH = h;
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
        bool stepped = false;
        if (doorPoint != null && endPoint != null)
        {
            var pts = PathPoints();
            float total = PathLength(pts);
            float want = Mathf.InverseLerp(0.3f, 1f, k) * total;   // ritm constant, fără grabă la mijloc
            float lag = want - _dist;
            bool held = Time.time < _holdUntil;
            if (lag < -0.01f) { _dist = want; _moving = false; }                      // derulare înapoi
            else _moving = !held && lag > 0.003f;                                    // merge continuu, încet
            float before = _dist;
            if (_moving && Time.deltaTime > 0f)
                _dist = Mathf.MoveTowards(_dist, want, pace * Time.deltaTime);
            float v = Time.deltaTime > 0f ? (_dist - before) / Time.deltaTime : 0f;
            _speedSm = Mathf.Lerp(_speedSm, v, Mathf.Clamp01(Time.deltaTime * 3f));
            stepped = _speedSm > 0.02f;
            transform.position = PointAtDistance(pts, _dist);
        }

        // 2) Orientarea: la apariție (Peek) fix ca PeekPoint; apoi încotro merge, sau spre utilizator când stă.
        bool peeking = peekPoint != null && k < 0.3f;
        if (peeking) transform.rotation = peekPoint.rotation;
        Vector3 dir = Vector3.zero;
        Vector3 moveDir = transform.position - _lastPos;
        moveDir.y = 0f;
        if (_walking && moveDir.sqrMagnitude > 0.000001f) dir = moveDir;
        else if (playerHead != null) dir = playerHead.position - transform.position;
        dir.y = 0f;
        if (!peeking && dir.sqrMagnitude > 0.001f)
        {
            float rate = _walking ? turnSpeed * 4f : turnSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), Time.deltaTime * rate);
        }

        // 3) Animația: la apariție mereu Peek (și după derulări cu slider-ul); apoi Walk cât se mișcă, Idle când stă.
        if (animator != null && peeking && k > 0.0001f && animator.HasState(0, Animator.StringToHash(peekState)))
        {
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName(peekState) && !animator.IsInTransition(0))
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(peekState, 0.2f);
            }
            _walking = false;
        }
        else if (animator != null && Time.deltaTime > 0f)
        {
            bool shouldWalk = stepped;
            if (Time.time >= _holdUntil)
                animator.speed = _walking ? Mathf.Clamp(_speedSm / Mathf.Max(0.05f, strideSpeed), 0.15f, 1.5f) : 1f;
            if (shouldWalk != _walking && Time.time >= _holdUntil)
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
        float alpha = Mathf.InverseLerp(0f, Mathf.Max(0.001f, appearK), k) * maxAlpha;
        float noise = (Mathf.PerlinNoise(Time.time * flickerSpeed, 0f) - 0.5f) * 2f;
        alpha = Mathf.Clamp01(alpha + noise * flickerAmount * alpha);
        Color c = new Color(0f, 0f, 0f, alpha);
        // 5) Ochii și zâmbetul: strălucesc, apar odată cu umbra, cu o sclipire scurtă din când în când.
        float glint = 0f;
        if (Time.time >= _nextGlint)
        {
            _glintStart = Time.time;
            _nextGlint = Time.time + Random.Range(glintIntervalMin, glintIntervalMax);
        }
        float gt = Time.time - _glintStart;
        if (gt >= 0f && gt < 0.35f) glint = Mathf.Sin(gt / 0.35f * Mathf.PI);
        float baseA = Mathf.InverseLerp(0f, Mathf.Max(0.001f, appearK), k) * Mathf.Clamp01(maxAlpha);
        Color g = glowColor * glowLevel * (1f + glintBoost * glint);
        g.a = baseA;
        bool visible = baseA > 0.005f;

        foreach (var r in _renderers)
        {
            r.enabled = visible;      // complet stinsă = nimic rămas în scenă (nici ochii, nici dinții)
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                bool isGlow = mats[i] != null && mats[i].name.Contains(glowMaterialKeyword);
                r.GetPropertyBlock(_mpb, i);
                _mpb.SetColor(_colorId, isGlow ? g : c);
                r.SetPropertyBlock(_mpb, i);
            }
        }
    }

    /// <summary>Pornește o animație anume (ex. "Peek", "Twitch"). returnAfter > 0 = revine la Idle după atâtea secunde.</summary>
    public void PlayState(string state, float fade = 0.25f, float returnAfter = 0f)
    {
        if (animator == null) return;
        if (!animator.HasState(0, Animator.StringToHash(state)))
        {
            Debug.LogWarning($"[ShadowFigure] Animatorul nu are starea '{state}'.");
            return;
        }
        float sp = state == twitchState ? twitchPlayback : 1f;
        if (state == twitchState) { fade = Mathf.Max(fade, 0.8f); returnAfter = Mathf.Max(returnAfter, twitchHold) / sp; }
        animator.speed = sp;
        animator.CrossFadeInFixedTime(state, fade);
        _walking = false; _moving = false;       // se oprește cât face gestul, nu alunecă
        CancelInvoke(nameof(BackToIdle));
        if (returnAfter > 0f) { _holdUntil = Time.time + returnAfter; Invoke(nameof(BackToIdle), returnAfter); }
    }

    void BackToIdle()
    {
        if (animator == null) return;
        _walking = false;
        animator.CrossFadeInFixedTime(idleState, 0.4f);   // dacă mai are de mers, pornește singur Walk din Apply
    }

    public bool IsWalking => _walking;

    /// Traseul: din spatele tocului se retrage în hol, se aliniază cu ușa, intră pe ușă, apoi waypoint-uri.
    Vector3[] PathPoints()
    {
        var list = new System.Collections.Generic.List<Vector3>();
        Vector3 door = doorPoint.position;
        if (peekPoint != null)
        {
            Vector3 p = peekPoint.position;
            Vector3 into = peekPoint.forward; into.y = 0f; into.Normalize();
            list.Add(p);
            Vector3 back = p - into * wallClearance;                 // pas înapoi, departe de perete
            list.Add(back);
            float depth = Mathf.Min(Vector3.Dot(back - door, into), 0f);
            Vector3 hall = door + into * depth; hall.y = p.y;       // în hol, drept în fața ușii
            list.Add(hall);
        }
        list.Add(door);
        if (waypoints != null)
            foreach (var w in waypoints) list.Add(w != null ? w.position : list[list.Count - 1]);
        list.Add(endPoint.position);
        return list.ToArray();
    }

    static float PathLength(Vector3[] pts)
    {
        float total = 0f;
        for (int i = 1; i < pts.Length; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
        return total;
    }

    static Vector3 PointAtDistance(Vector3[] pts, float d)
    {
        for (int i = 1; i < pts.Length; i++)
        {
            float seg = Vector3.Distance(pts[i - 1], pts[i]);
            if (d <= seg) return Vector3.Lerp(pts[i - 1], pts[i], seg > 0f ? d / seg : 1f);
            d -= seg;
        }
        return pts[pts.Length - 1];
    }

    Vector3 PointOnPath(float t)
    {
        var pts = PathPoints();
        return PointAtDistance(pts, Mathf.Clamp01(t) * PathLength(pts));
    }

    void OnDrawGizmos()
    {
        if (doorPoint == null || endPoint == null) return;
        Gizmos.color = new Color(0.6f, 0.2f, 1f);
        var pts = PathPoints();
        for (int i = 0; i < pts.Length; i++)
        {
            Gizmos.DrawWireSphere(pts[i], 0.1f);
            if (i > 0) Gizmos.DrawLine(pts[i - 1], pts[i]);
        }
        if (peekPoint != null)
        {
            // unde se va prinde mâna de toc (din animația Peek) – aliniază bila galbenă cu muchia tocului
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(peekPoint.TransformPoint(new Vector3(-0.31f, 1.70f, 0.56f)), 0.04f);
            Gizmos.DrawLine(peekPoint.position, peekPoint.position + peekPoint.forward * 0.6f);
        }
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
        if (doorPoint != null && endPoint != null)
        {
            var pts = PathPoints();
            _dist = Mathf.InverseLerp(0.3f, 1f, intensity) * PathLength(pts);
        }
        _moving = false;
    }

    [ContextMenu("Reset la ușă")]
    public void ResetToDoor()
    {
        SnapIntensity(0f);
        headTilt = lean = armReach = 0f;
        if (peekPoint != null) transform.SetPositionAndRotation(peekPoint.position, peekPoint.rotation);
        else if (doorPoint != null) transform.position = doorPoint.position;
    }
}
