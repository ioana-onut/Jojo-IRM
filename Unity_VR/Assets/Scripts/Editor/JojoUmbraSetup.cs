#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// JOJO – meniu de editor: înlocuiește silueta veche (Slender) cu umbra nouă din Blender.
/// Meniu: JOJO → Pune umbra nouă în scenă
/// </summary>
public static class JojoUmbraSetup
{
    const string ModelPath = "Assets/Models/Umbra/Umbra.fbx";
    const string ControllerPath = "Assets/Animations/AC_Umbra_Noua.controller";
    const string GlowMatPath = "Assets/Materials/M_Umbra_Ochi.mat";

    [MenuItem("JOJO/Pune umbra nouă în scenă")]
    public static void Setup()
    {
        // 1) Importul modelului: Generic + clipuri cu nume curate
        var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (imp == null) { Debug.LogError($"[JOJO] Nu găsesc {ModelPath}"); return; }
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        ConfigureClips(imp);

        var animClips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                                     .Where(c => !c.name.StartsWith("__preview__")).ToArray();
        AnimationClip Clip(string n) => animClips.FirstOrDefault(c => c.name == n);

        // 2) Animator Controller nou
        if (!AssetDatabase.IsValidFolder("Assets/Animations")) AssetDatabase.CreateFolder("Assets", "Animations");
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = ctrl.layers[0].stateMachine;
        AnimatorState idle = null;
        foreach (var n in new[] { "Idle", "Walk", "Twitch", "Peek", "Atarnat", "Colt" })
        {
            var st = sm.AddState(n);
            st.motion = Clip(n);
            if (n == "Idle") idle = st;
            if (Clip(n) == null) Debug.LogWarning($"[JOJO] Lipsește clipul '{n}' din model.");
        }
        if (idle != null) sm.defaultState = idle;

        // 3) Materiale
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        var glow = AssetDatabase.LoadAssetAtPath<Material>(GlowMatPath);
        if (glow == null)
        {
            glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(glow, GlowMatPath);
        }
        glow.SetColor("_BaseColor", new Color(1f, 0.9f, 0.75f) * 2.5f);
        EditorUtility.SetDirty(glow);

        Material body = null;
        foreach (var guid in AssetDatabase.FindAssets("M_Umbra t:Material"))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.name == "M_Umbra") { body = m; break; }
        }
        if (body == null) Debug.LogWarning("[JOJO] Nu găsesc materialul M_Umbra – corpul rămâne cu materialul din Blender.");

        // 4) Umbra nouă în scenă, în locul celei vechi
        var oldSF = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                          .FirstOrDefault(s => s.gameObject.name != "Umbra");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = "Umbra";
        Undo.RegisterCreatedObjectUndo(go, "Umbra nouă");
        if (oldSF != null)
        {
            go.transform.SetPositionAndRotation(oldSF.transform.position, oldSF.transform.rotation);
        }

        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                bool isGlow = mats[i] != null && mats[i].name.Contains("Ochi");
                if (isGlow) mats[i] = glow;
                else if (body != null) mats[i] = body;
            }
            r.sharedMaterials = mats;
        }

        var anim = go.GetComponent<Animator>();
        if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var newSF = go.AddComponent<ShadowFigure>();
        if (oldSF != null) EditorUtility.CopySerialized(oldSF, newSF);
        newSF.animator = anim;

        // 5) Legăm managerul de episod și răsăritul de umbra nouă
        foreach (var em in Object.FindObjectsByType<EpisodeManager>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(em, "Umbra nouă");
            em.shadow = newSF;
            EditorUtility.SetDirty(em);
        }
        foreach (var sr in Object.FindObjectsByType<SunriseController>(FindObjectsSortMode.None))
        {
            var so = new SerializedObject(sr);
            var p = so.FindProperty("shadowFigure");
            if (p != null) { p.objectReferenceValue = newSF; so.ApplyModifiedProperties(); }
        }

        // 6) Ascundem umbra veche (nu o ștergem)
        if (oldSF != null)
        {
            Undo.RecordObject(oldSF.gameObject, "Umbra nouă");
            oldSF.gameObject.SetActive(false);
        }

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[JOJO] Umbra nouă e în scenă. Clipuri: {string.Join(", ", animClips.Select(c => c.name))}. " +
                  $"Umbra veche: {(oldSF != null ? oldSF.gameObject.name + " (ascunsă)" : "negăsită")}.");
    }


    /// Clipuri: nume curate, buclă la Idle/Walk și TOT mișcarea șoldurilor „coaptă” în animație
    /// (altfel Unity o ia drept root motion, o aruncă și corpul intră în podea).
    static void ConfigureClips(ModelImporter imp)
    {
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        var clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            foreach (var n in new[] { "Idle", "Walk", "Twitch", "Peek" })
                if (c.takeName.Contains(n) || c.name.Contains(n)) c.name = n;
            c.loopTime = c.name == "Idle" || c.name == "Walk" || c.name == "Atarnat" || c.name == "Colt";
            c.lockRootRotation = true;      c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;       c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true;    c.keepOriginalPositionXZ = true;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();
    }

    [MenuItem("JOJO/Repară animațiile umbrei (picioare în podea)")]
    public static void FixClips()
    {
        var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (imp == null) { Debug.LogError($"[JOJO] Nu găsesc {ModelPath}"); return; }
        ConfigureClips(imp);
        // controllerul păstrează legătura cu clipurile după nume; le reasignăm ca să fim siguri
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        if (ctrl != null)
        {
            foreach (var st in ctrl.layers[0].stateMachine.states)
            {
                var cl = clips.FirstOrDefault(c => c.name == st.state.name);
                if (cl != null) st.state.motion = cl;
            }
            // stări noi (pozele de sperietură) dacă lipsesc
            foreach (var n in new[] { "Atarnat", "Colt" })
            {
                var cl = clips.FirstOrDefault(c => c.name == n);
                if (cl != null && !ctrl.layers[0].stateMachine.states.Any(x => x.state.name == n))
                    ctrl.layers[0].stateMachine.AddState(n).motion = cl;
            }
            EditorUtility.SetDirty(ctrl);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[JOJO] Animațiile umbrei: mișcarea șoldurilor e acum în animație (Bake Into Pose).");
    }


    [MenuItem("JOJO/Diagnostic picioare umbră (în Play)")]
    public static void FeetDiag()
    {
        var sf = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                       .FirstOrDefault(x => x.gameObject.name == "Umbra");
        if (sf == null) { Debug.LogError("[JOJO] Nu găsesc Umbra."); return; }
        var sb = new System.Text.StringBuilder();
        sb.Append($"Umbra pos={sf.transform.position:F3} scale={sf.transform.lossyScale:F3}\n");
        foreach (var smr in sf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var m = new Mesh(); smr.BakeMesh(m, true);
            float minY = float.MaxValue;
            foreach (var v in m.vertices) minY = Mathf.Min(minY, smr.transform.TransformPoint(v).y);
            sb.Append($"{smr.name}: cel mai jos punct y={minY:F3}, enabled={smr.enabled}\n");
            Object.DestroyImmediate(m);
        }
        foreach (var n in new[] { "hips", "foot.L", "foot.R" })
        {
            var t = sf.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
            if (t != null) sb.Append($"{n}: y={t.position.y:F3}\n");
        }
        var origin = sf.transform.position + Vector3.up * 1.5f;
        var all = Physics.RaycastAll(origin, Vector3.down, 5f);
        sb.Append("podea sub umbră (doar obiecte cu collider): " + (all.Length > 0 ? string.Join(", ", all.Select(h => $"{h.collider.name} y={h.point.y:F3}")) : "fără collider") + "\n");
        Debug.Log("[JOJO] Diagnostic picioare:\n" + sb);
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/jojo_diag_picioare.txt"), sb.ToString()); } catch { }
    }

    [MenuItem("JOJO/Verifică de ce nu se vede mâna (în Play, pe pauză)")]
    public static void CheckHandVisibility()
    {
        if (!Application.isPlaying) { Debug.LogError("[JOJO] Rulează asta în Play (pune pauză când mâna ar trebui să fie pe perete)."); return; }
        var sf = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                       .FirstOrDefault(s => s.gameObject.name == "Umbra");
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        var cam = Camera.main;
        var sb = new System.Text.StringBuilder();
        if (sf == null || cam == null) { Debug.LogError("[JOJO] Lipsește Umbra sau camera principală."); return; }
        Vector3 eye = cam.transform.position;
        sb.Append($"time={(em != null ? em.time : -1f):F1}  cameră={eye:F2}\n");
        sb.Append($"umbra pos={sf.transform.position:F2} rotY={sf.transform.eulerAngles.y:F1}\n");
        if (sf.peekPoint != null) sb.Append($"PeekPoint={sf.peekPoint.position:F2} rotY={sf.peekPoint.eulerAngles.y:F1} grip așteptat={sf.peekPoint.TransformPoint(new Vector3(-0.31f, 1.70f, 0.56f)):F2}\n");
        if (em != null && em.door != null) sb.Append($"ușa={em.door.name} pos={em.door.position:F2} rotY={em.door.eulerAngles.y:F1}\n");
        var anim = sf.animator;
        if (anim != null)
        {
            var st = anim.GetCurrentAnimatorStateInfo(0);
            string nm = new[] { "Idle", "Walk", "Twitch", "Peek" }.FirstOrDefault(n => st.IsName(n)) ?? "?";
            sb.Append($"animator: {nm} t={st.normalizedTime:F2} speed={anim.speed:F2}\n");
        }
        foreach (var r in sf.GetComponentsInChildren<Renderer>())
        {
            var mpb = new MaterialPropertyBlock();
            string a = "";
            for (int i = 0; i < r.sharedMaterials.Length; i++) { r.GetPropertyBlock(mpb, i); a += $" {r.sharedMaterials[i]?.name}:a={mpb.GetColor("_BaseColor").a:F2}"; }
            sb.Append($"renderer {r.name} enabled={r.enabled} visibleByCam={r.isVisible}{a}\n");
        }
        var added = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy || mf.transform.IsChildOf(sf.transform)) continue;
            if (mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
        }
        Physics.SyncTransforms();
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        try
        {
            foreach (var t in sf.GetComponentsInChildren<Transform>())
            {
                if (!(t.name == "hand.L" || t.name.EndsWith(".03.L") || t.name == "head")) continue;
                Vector3 p = t.position;
                var hits = Physics.RaycastAll(eye, (p - eye).normalized, Vector3.Distance(eye, p) - 0.02f)
                                  .Where(h => !h.collider.transform.IsChildOf(cam.transform.root)).OrderBy(h => h.distance).ToArray();
                sb.Append($"{t.name} @ {p:F2}: " + (hits.Length == 0 ? "SE VEDE" : "ascuns de " + string.Join(", ", hits.Take(3).Select(h => $"{h.collider.name} ({h.distance:F2} m)"))) + "\n");
            }
        }
        finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.Destroy(mc); }
        Debug.Log("[JOJO] Vizibilitate mână:\n" + sb);
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/jojo_diag_mana.txt"), sb.ToString()); } catch { }
    }

    [MenuItem("JOJO/Apropiere mai lentă a umbrei")]
    public static void SlowerApproach()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        if (em == null) { Debug.LogError("[JOJO] Nu găsesc EpisodeManager."); return; }
        Undo.RecordObject(em, "Apropiere mai lentă");
        em.shadowArriveTime = 162f;
        em.leanStart = 162f; em.leanEnd = 172f;
        em.armStart = 165f; em.armEnd = 175f;
        em.twitchTimes = new[] { 100f, 135f };
        EditorUtility.SetDirty(em);
        EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
        Debug.Log("[JOJO] Umbra ajunge acum la pat la 162 s (în loc de 140 s). Salvează scena.");
    }

    static AudioClip FindClip(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:AudioClip"))
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }

    static System.Collections.Generic.List<MeshCollider> TempColliders(Transform skip)
    {
        var added = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy || mf.GetComponent<Collider>() != null) continue;
            if ((skip != null && mf.transform.IsChildOf(skip)) || mf.transform.root.name.StartsWith("Umbra")) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
        }
        Physics.SyncTransforms();
        return added;
    }

    /// Creează (sau refolosește) o copie a umbrei pentru o sperietură, cu animator, materiale, sunet și CeilingScare.
    static CeilingScare MakeScareFigure(string objName, string state, ShadowFigure main, EpisodeManager em, Transform cam)
    {
        var go = GameObject.Find(objName);
        if (go == null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            go = (GameObject)PrefabUtility.InstantiatePrefab(model, main.gameObject.scene);
            go.name = objName;
            Undo.RegisterCreatedObjectUndo(go, objName);
        }
        var anim = go.GetComponent<Animator>(); if (anim == null) anim = Undo.AddComponent<Animator>(go);
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var srcR = main.GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (srcR != null) r.sharedMaterials = srcR.sharedMaterials;
            r.updateWhenOffscreen = true;
        }
        var voiceT = go.transform.Find("Voce");
        if (voiceT == null) { voiceT = new GameObject("Voce").transform; voiceT.SetParent(go.transform, false); }
        var src = voiceT.GetComponent<AudioSource>(); if (src == null) src = voiceT.gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1.2f; src.maxDistance = 12f; src.volume = 1f;
        var cs = go.GetComponent<CeilingScare>(); if (cs == null) cs = Undo.AddComponent<CeilingScare>(go);
        cs.episode = em; cs.animator = anim; cs.voice = src; cs.playerHead = cam; cs.animState = state;
        cs.glowMaterialKeyword = main.glowMaterialKeyword; cs.colorProperty = main.colorProperty;
        return cs;
    }

    /// Pune clipul pe obiect (în editor) și întoarce poziția celui mai înalt os și a capului.
    static (float maxY, Vector3 head) SamplePose(GameObject go, string clipName)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
        if (clip == null) { Debug.LogError($"[JOJO] Lipsește animația {clipName}. Rulează întâi „Repară animațiile umbrei”."); return (0f, go.transform.position); }
        Vector3 keepPos = go.transform.position; Quaternion keepRot = go.transform.rotation;
        clip.SampleAnimation(go, 0f);
        go.transform.SetPositionAndRotation(keepPos, keepRot);      // clipul poate muta rădăcina; o punem la loc
        float maxY = float.MinValue; Vector3 head = go.transform.position;
        foreach (var t in go.GetComponentsInChildren<Transform>())
        {
            if (t == go.transform || t.GetComponent<Renderer>() != null || t.name == "Voce") continue;
            maxY = Mathf.Max(maxY, t.position.y);
            if (t.name == "head") head = t.position;
        }
        // oasele revin la poza din fișier (scriptul calculează direcția feței din ea)
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (t != go.transform && t.name != "Voce" && PrefabUtility.IsPartOfPrefabInstance(t))
                PrefabUtility.RevertObjectOverride(t, InteractionMode.AutomatedAction);
        go.transform.SetPositionAndRotation(keepPos, keepRot);      // revert-ul poate atinge și rădăcina
        return (maxY, head);
    }

    [MenuItem("JOJO/Sperietură: umbra în picioare, în colțul camerei")]
    public static void StandingCornerFigure()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        var main = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(x => x.gameObject.name == "Umbra");
        Transform cam = em != null && em.playerHead != null ? em.playerHead : (Camera.main != null ? Camera.main.transform : null);
        if (em == null || main == null || cam == null || main.doorPoint == null || main.peekPoint == null) { Debug.LogError("[JOJO] Lipsește EpisodeManager, Umbra, camera, DoorPoint sau PeekPoint."); return; }
        foreach (var n in new[] { "Umbra_Tavan", "Umbra_Atarnata", "Umbra_Colt" })
        { var o = GameObject.Find(n); if (o != null) Undo.DestroyObjectImmediate(o); }

        Vector3 eye = cam.position;
        Vector3 into = main.peekPoint.forward; into.y = 0f; into.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, into).normalized;
        Vector3 door = main.doorPoint.position;
        Vector3 c0, fwd; string log;
        var added = TempColliders(main.transform);
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        try
        {
            float h = door.y + 1.0f;
            Vector3 b = door + into * 1.0f; b.y = h;
            float wallAlong = Physics.Raycast(b, -into, out var dw, 3f) ? Vector3.Dot(dw.point - door, into) : 0.2f;
            float side = Vector3.Dot(eye - door, right) > 0f ? -1f : 1f;       // colțul din fața ta, nu cel din spatele patului
            Vector3 sdir = right * side;
            Vector3 q = door + into * (wallAlong + 0.5f); q.y = h;
            if (!Physics.Raycast(q, sdir, out var sw, 8f)) { Debug.LogError("[JOJO] N-am găsit peretele lateral."); return; }
            Vector3 n2 = sw.normal; n2.y = 0f; if (Vector3.Dot(n2, sdir) > 0f) n2 = -n2; n2.Normalize();
            c0 = sw.point - into * 0.5f; c0.y = door.y;
            fwd = (into + n2).normalized;                                       // diagonala colțului, spre cameră
            // dacă în colț e mobilă, o mută puțin spre cameră
            Vector3 probe = c0 + fwd * 0.45f + Vector3.up * 1.0f;
            float free = Physics.Raycast(probe, -fwd, out var hit, 0.6f) ? hit.distance : 0.6f;
            if (free < 0.4f) c0 += fwd * (0.4f - free);
            log = $"colțul din {(side < 0 ? "stânga" : "dreapta")} ușii (perete lateral {sw.collider.name})";
        }
        finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.DestroyImmediate(mc); }

        var cs = MakeScareFigure("Umbra_Colt_Camera", "Idle", main, em, cam);
        var go = cs.gameObject;
        Undo.RecordObject(go.transform, "Umbra în colțul camerei");
        // stă cu fața în colț; doar capul se întoarce încet spre tine
        Vector3 toEye = eye - (c0 + fwd * 0.42f); toEye.y = 0f; toEye.Normalize();
        Vector3 faceDir = Vector3.Slerp(-fwd, -toEye, 0.0f);
        // întoarsă puțin din colț spre tine, ca răsucirea capului să nu treacă de ~150°
        float sgn = Vector3.SignedAngle(-fwd, toEye, Vector3.up) >= 0f ? 1f : -1f;
        faceDir = Quaternion.AngleAxis(35f * sgn, Vector3.up) * -fwd;
        go.transform.SetPositionAndRotation(c0 + fwd * 0.42f, Quaternion.LookRotation(faceDir, Vector3.up));
        var (maxY, head) = SamplePose(go, "Idle");
        go.transform.Find("Voce").position = head;
        cs.appearTime = 66f; cs.duration = 6f; cs.voiceDelay = 3.2f;
        cs.headLook = 1f; cs.headTurnSeconds = 3f; cs.headMaxAngle = 150f;
        var vc = FindClip("voce_tavan"); if (vc != null) cs.voiceClip = vc;
        cs.stingClip = null;                                                      // apare în liniște
        EditorUtility.SetDirty(cs); EditorSceneManager.MarkSceneDirty(go.scene); Selection.activeGameObject = go;
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/jojo_diag_colt.txt"),
            $"{log}\ncolț {c0:F2} fwd {fwd:F2}\numbra {go.transform.position:F2} rotY {go.transform.eulerAngles.y:F1}\ncap {head:F2}\nochi {eye:F2}\n"); } catch { }
        Debug.Log($"[JOJO] Umbra din colț pusă: {log}. Apare la {cs.appearTime:F0} s, întoarce capul în {cs.headTurnSeconds:F0} s, vorbește la +{cs.voiceDelay:F1} s, dispare după {cs.duration:F0} s.");
    }

    [MenuItem("JOJO/Sperietură: umbra atârnată deasupra patului")]
    public static void HangingFigure()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        var main = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(x => x.gameObject.name == "Umbra");
        Transform cam = em != null && em.playerHead != null ? em.playerHead : (Camera.main != null ? Camera.main.transform : null);
        if (em == null || main == null || cam == null || main.doorPoint == null) { Debug.LogError("[JOJO] Lipsește EpisodeManager, Umbra, camera sau DoorPoint."); return; }
        var old = GameObject.Find("Umbra_Tavan");
        if (old != null) Undo.DestroyObjectImmediate(old);

        Vector3 eye = cam.position;
        Vector3 dir = main.doorPoint.position - eye; dir.y = 0f; dir.Normalize();
        Vector3 above = eye + dir * 0.35f;                    // puțin în fața ochilor, ca s-o vezi când te uiți în sus
        float ceilY;
        var added = TempColliders(main.transform);
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        try { ceilY = Physics.Raycast(eye, Vector3.up, out var up, 5f) ? up.point.y : eye.y + 1.2f; }
        finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.DestroyImmediate(mc); }

        var cs = MakeScareFigure("Umbra_Atarnata", "Atarnat", main, em, cam);
        var go = cs.gameObject;
        Undo.RecordObject(go.transform, "Umbra atârnată");
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(dir, Vector3.down));   // cu capul în jos
        var (maxY, head) = SamplePose(go, "Atarnat");
        Vector3 shift = new Vector3(above.x - head.x, ceilY - 0.07f - maxY, above.z - head.z);
        go.transform.position = shift;
        Vector3 headW = head + shift;
        go.transform.Find("Voce").position = headW;
        cs.appearTime = 70f; cs.duration = 4f; cs.voiceDelay = 0.5f;
        var vc = FindClip("voce_tavan"); if (vc != null) cs.voiceClip = vc;
        if (cs.stingClip == null) cs.stingClip = FindClip("trosnet_2");
        EditorUtility.SetDirty(cs); EditorSceneManager.MarkSceneDirty(go.scene); Selection.activeGameObject = go;
        float gap = headW.y - eye.y;
        Debug.Log($"[JOJO] Umbra atârnată: tavan la {ceilY:F2} m, capul ei la {gap:F2} m deasupra ochilor tăi. Apare la {cs.appearTime:F0} s, {cs.duration:F0} s. " +
                  (gap < 0.3f ? "ATENȚIE: e prea jos față de capul tău în modul ăsta (fără cască, camera e mai sus decât când stai întinsă). " : "") +
                  (cs.voiceClip == null ? "Lipsește vocea (voce_tavan)." : "Voce: " + cs.voiceClip.name));
    }

    [MenuItem("JOJO/Sperietură: umbra-păianjen în colțul de lângă ușă")]
    public static void CornerFigure()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        var main = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(x => x.gameObject.name == "Umbra");
        Transform cam = em != null && em.playerHead != null ? em.playerHead : (Camera.main != null ? Camera.main.transform : null);
        if (em == null || main == null || cam == null || main.doorPoint == null || main.peekPoint == null) { Debug.LogError("[JOJO] Lipsește EpisodeManager, Umbra, camera, DoorPoint sau PeekPoint."); return; }

        Vector3 eye = cam.position;
        Vector3 into = main.peekPoint.forward; into.y = 0f; into.Normalize();        // normala peretelui cu ușa (spre cameră)
        Vector3 right = Vector3.Cross(Vector3.up, into).normalized;
        Vector3 door = main.doorPoint.position;
        Vector3 c0, fwd; float ceilY; string log;
        var added = TempColliders(main.transform);
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        try
        {
            // fața peretelui cu ușa, măsurată lângă PeekPoint
            Vector3 b = door + into * 1.0f; b.y = eye.y;
            ceilY = Physics.Raycast(b, Vector3.up, out var up, 5f) ? up.point.y : eye.y + 1.2f;
            float h = ceilY - 0.5f;
            b.y = h;
            float wallAlong = Physics.Raycast(b, -into, out var dw, 3f) ? Vector3.Dot(dw.point - door, into) : 0.2f;
            // colțul din partea opusă față de tine (îl vezi din față)
            float side = Vector3.Dot(eye - door, right) > 0f ? -1f : 1f;
            Vector3 sdir = right * side;
            Vector3 q = door + into * (wallAlong + 0.4f); q.y = h;
            if (!Physics.Raycast(q, sdir, out var sw, 8f)) { Debug.LogError("[JOJO] N-am găsit peretele lateral."); return; }
            Vector3 n2 = sw.normal; n2.y = 0f; if (Vector3.Dot(n2, sdir) > 0f) n2 = -n2; n2.Normalize();
            c0 = sw.point - into * 0.4f;                        // colțul (pe peretele cu ușa)
            fwd = (into + n2).normalized;
            log = $"colț în {(side < 0 ? "stânga" : "dreapta")} ușii, peretele lateral {sw.collider.name} la {sw.distance:F2} m, tavan la {ceilY:F2} m";
        }
        finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.DestroyImmediate(mc); }

        var cs = MakeScareFigure("Umbra_Colt", "Colt", main, em, cam);
        var go = cs.gameObject;
        Undo.RecordObject(go.transform, "Umbra în colț");
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(fwd, Vector3.up));
        var (maxY, head) = SamplePose(go, "Colt");
        Vector3 root = c0 + fwd * (0.35f * 1.414f) * 0.75f;     // spatele în colț
        root.y = ceilY - 0.08f - maxY;
        go.transform.position = root;
        go.transform.Find("Voce").position = head + root;
        cs.appearTime = 64f; cs.duration = 5f; cs.voiceClip = null; cs.voiceDelay = 0.5f;
        if (cs.stingClip == null) cs.stingClip = FindClip("trosnet_4");
        EditorUtility.SetDirty(cs); EditorSceneManager.MarkSceneDirty(go.scene); Selection.activeGameObject = go;
        Debug.Log($"[JOJO] Umbra-păianjen pusă: {log}. Apare la {cs.appearTime:F0} s, {cs.duration:F0} s.");
    }

    [MenuItem("JOJO/Activează bucla fricii + vederea care pulsează")]
    public static void AddFearLoop()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        if (em == null) { Debug.LogError("[JOJO] Nu găsesc EpisodeManager."); return; }
        var vp = em.GetComponent<VisionPulse>();
        if (vp == null) vp = Undo.AddComponent<VisionPulse>(em.gameObject);
        vp.episode = em; vp.shadow = em.shadow; vp.playerHead = em.playerHead; vp.heartbeat = em.heartbeat;
        EditorUtility.SetDirty(vp);
        var fl = em.GetComponent<FearLoop>();
        if (fl == null) fl = Undo.AddComponent<FearLoop>(em.gameObject);
        fl.episode = em; fl.playerHead = em.playerHead; fl.ownVignette = false;
        EditorUtility.SetDirty(fl);
        EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
        Selection.activeGameObject = em.gameObject;
        Debug.Log("[JOJO] Bucla fricii e pe EpisodeManager. Mișcările bruște ale capului = panică; liniștea = episodul se stinge.");
    }

    [MenuItem("JOJO/Bucla fricii: pornește ⁄ oprește  (în Play: tasta F)")]
    public static void ToggleFearLoop()
    {
        var fl = Object.FindFirstObjectByType<FearLoop>();
        if (fl == null) { Debug.LogError("[JOJO] Bucla fricii nu e în scenă. Rulează întâi „Activează bucla fricii”."); return; }
        if (Application.isPlaying) fl.Toggle();
        else
        {
            Undo.RecordObject(fl, "Bucla fricii");
            fl.active = !fl.active;
            EditorUtility.SetDirty(fl);
            EditorSceneManager.MarkSceneDirty(fl.gameObject.scene);
            Debug.Log("[JOJO] Bucla fricii: " + (fl.active ? "PORNITĂ" : "OPRITĂ (scenariul complet)") + ". Salvează scena.");
        }
    }

    static GameObject PlainFigure(string objName, ShadowFigure main)
    {
        var go = GameObject.Find(objName);
        if (go == null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            go = (GameObject)PrefabUtility.InstantiatePrefab(model, main.gameObject.scene);
            go.name = objName;
            Undo.RegisterCreatedObjectUndo(go, objName);
        }
        var anim = go.GetComponent<Animator>(); if (anim == null) anim = Undo.AddComponent<Animator>(go);
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var srcR = main.GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (srcR != null) r.sharedMaterials = srcR.sharedMaterials; r.updateWhenOffscreen = true; }
        var voice = go.transform.Find("Voce");
        if (voice == null) { voice = new GameObject("Voce").transform; voice.SetParent(go.transform, false); voice.localPosition = new Vector3(0f, 1.9f, 0.15f); }
        var src = voice.GetComponent<AudioSource>(); if (src == null) src = voice.gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 0.8f; src.maxDistance = 10f;
        return go;
    }

    [MenuItem("JOJO/Falsă trezire la final")]
    public static void SetupFalseAwakening()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        var sr = Object.FindFirstObjectByType<SunriseController>();
        if (em == null || sr == null) { Debug.LogError("[JOJO] Lipsește EpisodeManager sau SunriseController."); return; }
        var fa = sr.GetComponent<FalseAwakening>();
        if (fa == null) fa = Undo.AddComponent<FalseAwakening>(sr.gameObject);
        fa.episode = em; fa.sunrise = sr;
        // referințele și culorile dimineții, luate din răsăritul colegei
        var so = new SerializedObject(sr);
        fa.skybox = so.FindProperty("episodeSkybox")?.objectReferenceValue as Skybox;
        fa.outsideLight = so.FindProperty("outsideLight")?.objectReferenceValue as Light;
        fa.fillLight = so.FindProperty("fillLight")?.objectReferenceValue as Light;
        var p = so.FindProperty("outsideMorningColor"); if (p != null) fa.outsideMorningColor = p.colorValue;
        p = so.FindProperty("outsideMorningIntensity"); if (p != null) fa.outsideMorningIntensity = p.floatValue;
        p = so.FindProperty("fillMorningColor"); if (p != null) fa.fillMorningColor = p.colorValue;
        p = so.FindProperty("fillIntensityMultiplier"); if (p != null) fa.fillIntensityMultiplier = p.floatValue;

        var src = sr.GetComponent<AudioSource>(); if (src == null) src = Undo.AddComponent<AudioSource>(sr.gameObject);
        src.playOnAwake = false; src.spatialBlend = 0f; src.volume = 1f;
        fa.sfx = src;
        fa.birdClip = FindClip("pasare_dimineata") ?? FindClip("pasare");
        fa.stingClip = FindClip("trosnet_3") ?? FindClip("trosnet");
        fa.breathClip = FindClip("respiratie") ?? FindClip("respiratie_grea");
        fa.laughClip = FindClip("ras_umbra");

        // încă două umbre, de o parte și de alta a patului, pentru râs
        var main = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(x => x.gameObject.name == "Umbra");
        Transform cam = em.playerHead != null ? em.playerHead : (Camera.main != null ? Camera.main.transform : null);
        if (main != null && cam != null && main.doorPoint != null)
        {
            float floorY = main.doorPoint.position.y;
            Vector3 eye = cam.position;
            Vector3 fwd = main.doorPoint.position - eye; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            var figs = new System.Collections.Generic.List<GameObject>();
            var added = TempColliders(main.transform);
            bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            try
            {
                System.Func<Vector3, bool> free = q =>
                    !Physics.CheckCapsule(q + Vector3.up * 0.35f, q + Vector3.up * 1.9f, 0.24f) &&
                    Physics.Raycast(q + Vector3.up * 2.0f, Vector3.down, out var down, 2.4f) && Mathf.Abs(down.point.y - floorY) < 0.1f;
                int k = 1;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 want = eye + right * side * 0.95f + fwd * 0.25f; want.y = floorY;
                    Vector3 best = want; float bestD = float.MaxValue; bool found = false;
                    for (float x = -1.2f; x <= 1.2f; x += 0.1f)
                        for (float z = -1.2f; z <= 1.2f; z += 0.1f)
                        {
                            var q = want + right * x + fwd * z; q.y = floorY;
                            float d = (q - want).sqrMagnitude;
                            if (d < bestD && Vector3.Dot(q - eye, right * side) > 0.45f && free(q)) { best = q; bestD = d; found = true; }
                        }
                    var g = PlainFigure("Umbra_Ras_" + k++, main);
                    Undo.RecordObject(g.transform, "Umbre râs");
                    Vector3 look = eye - best; look.y = 0f;
                    g.transform.SetPositionAndRotation(best, Quaternion.LookRotation(look.normalized, Vector3.up));
                    figs.Add(g);
                    if (!found) Debug.LogWarning($"[JOJO] Lângă pat, în partea {(side < 0 ? "stângă" : "dreaptă")}, n-am găsit loc liber; am pus-o unde ar fi trebuit.");
                }
            }
            finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.DestroyImmediate(mc); }
            fa.laughFigures = figs.ToArray();
            fa.glowMaterialKeyword = main.glowMaterialKeyword; fa.colorProperty = main.colorProperty;
        }

        // EpisodeManager → On Episode End: falsa trezire în loc de răsăritul direct
        Undo.RecordObject(em, "Falsă trezire");
        for (int i = em.onEpisodeEnd.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            var target = em.onEpisodeEnd.GetPersistentTarget(i);
            string m = em.onEpisodeEnd.GetPersistentMethodName(i);
            if ((target == sr && m == "StartSunrise") || (target == fa && m == "Begin"))
                UnityEditor.Events.UnityEventTools.RemovePersistentListener(em.onEpisodeEnd, i);
        }
        UnityEditor.Events.UnityEventTools.AddPersistentListener(em.onEpisodeEnd, fa.Begin);
        EditorUtility.SetDirty(em); EditorUtility.SetDirty(fa);
        EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
        Selection.activeGameObject = sr.gameObject;
        Debug.Log("[JOJO] Falsa trezire e legată la finalul episodului (răsăritul adevărat vine după ea). " +
                  (fa.skybox == null || fa.outsideLight == null ? "ATENȚIE: n-am găsit cerul sau luminile din SunriseController." : ""));
    }

    [MenuItem("JOJO/Șoaptă în spatele tău")]
    public static void SetupBehindPresence()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        if (em == null) { Debug.LogError("[JOJO] Nu găsesc EpisodeManager."); return; }
        var bp = Object.FindFirstObjectByType<BehindPresence>();
        if (bp == null)
        {
            var go = new GameObject("Prezenta_Spate");
            Undo.RegisterCreatedObjectUndo(go, "Șoaptă în spate");
            go.transform.SetParent(em.transform, false);
            bp = go.AddComponent<BehindPresence>();
        }
        bp.episode = em; bp.playerHead = em.playerHead;
        bp.whispers = new[] { FindClip("soapta_1"), FindClip("soapta_2"), FindClip("soapta_3") }.Where(c => c != null).ToArray();
        bp.breath = FindClip("respiratie") ?? FindClip("respiratie_grea");
        EditorUtility.SetDirty(bp);
        EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
        Selection.activeGameObject = bp.gameObject;
        Debug.Log($"[JOJO] Șoapta din spate: {bp.whispers.Length} șoapte, respirație: {(bp.breath != null ? bp.breath.name : "lipsă")}. Momente: {string.Join(", ", bp.moments)} s.");
    }

    [MenuItem("JOJO/Bâzâit + plutire și cădere")]
    public static void SetupBuzzAndFloat()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        if (em == null) { Debug.LogError("[JOJO] Nu găsesc EpisodeManager."); return; }
        var bz = Object.FindFirstObjectByType<SleepBuzz>();
        if (bz == null)
        {
            var go = new GameObject("Bazait");
            Undo.RegisterCreatedObjectUndo(go, "Bâzâit");
            go.transform.SetParent(em.transform, false);
            bz = go.AddComponent<SleepBuzz>();
        }
        bz.episode = em;
        bz.buzzClip = FindClip("bazait");
        Undo.RecordObject(em, "Plutire");
        em.enableFloat = true;
        em.dropClip = FindClip("cadere");
        EditorUtility.SetDirty(bz); EditorUtility.SetDirty(em);
        EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
        Debug.Log($"[JOJO] Bâzâit: {(bz.buzzClip != null ? "ok" : "lipsește bazait.wav")}. Plutire de la {em.floatStart:F0} s, cădere la {em.dropTime:F0} s " +
                  $"({(em.dropClip != null ? "cu sunet" : "fără sunet")}). XR Origin: {(em.xrOrigin != null ? em.xrOrigin.name : "LIPSĂ – pune-l în EpisodeManager")}.");
    }

    [MenuItem("JOJO/Umbre în colțul ochiului + clipiri")]
    public static void SetupPeripheralAndBlinks()
    {
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        var main = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(x => x.gameObject.name == "Umbra");
        Transform cam = em != null && em.playerHead != null ? em.playerHead : (Camera.main != null ? Camera.main.transform : null);
        if (em == null || main == null || cam == null || main.doorPoint == null || main.peekPoint == null) { Debug.LogError("[JOJO] Lipsește EpisodeManager, Umbra, camera, DoorPoint sau PeekPoint."); return; }

        // 1) silueta (copie a umbrei, doar Idle)
        var fig = GameObject.Find("Umbra_Periferie");
        if (fig == null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            fig = (GameObject)PrefabUtility.InstantiatePrefab(model, main.gameObject.scene);
            fig.name = "Umbra_Periferie";
            Undo.RegisterCreatedObjectUndo(fig, "Umbra periferie");
        }
        var anim = fig.GetComponent<Animator>(); if (anim == null) anim = Undo.AddComponent<Animator>(fig);
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var srcR = main.GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (var r in fig.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (srcR != null) r.sharedMaterials = srcR.sharedMaterials; r.updateWhenOffscreen = true; }

        // 2) puncte libere pe podea, vizibile din pat, în cameră
        float floorY = main.doorPoint.position.y;
        Vector3 eye = cam.position;
        Vector3 into = main.peekPoint.forward; into.y = 0f; into.Normalize();
        Vector3 door = main.doorPoint.position;
        var spots = new System.Collections.Generic.List<Vector3>();
        Vector3 foot;
        var added = TempColliders(main.transform);
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        try
        {
            System.Func<Vector3, bool> free = q =>
                !Physics.CheckCapsule(q + Vector3.up * 0.35f, q + Vector3.up * 1.9f, 0.26f) &&
                Physics.Raycast(q + Vector3.up * 2.0f, Vector3.down, out var down, 2.4f) && Mathf.Abs(down.point.y - floorY) < 0.1f;
            System.Func<Vector3, bool> seen = q =>
                !Physics.Linecast(eye, q + Vector3.up * 1.6f) || !Physics.Linecast(eye, q + Vector3.up * 1.0f);
            for (float x = -5f; x <= 5f; x += 0.3f)
                for (float z = -5f; z <= 5f; z += 0.3f)
                {
                    var q = new Vector3(eye.x + x, floorY, eye.z + z);
                    float dist = new Vector2(x, z).magnitude;
                    if (dist < 1.6f || dist > 4.5f) continue;
                    if (Vector3.Dot(q - door, into) < 0.3f) continue;          // nu pe hol
                    if (free(q) && seen(q)) spots.Add(q);
                }
            // picioarele patului: dinspre capul patului (HeadPoint) spre BedPoint, puțin dincolo de pat
            var hp = GameObject.Find("HeadPoint"); var bp = GameObject.Find("BedPoint");
            Vector3 a = hp != null ? hp.transform.position : eye;
            Vector3 b = bp != null ? bp.transform.position : eye + into;
            Vector3 dir = b - a; dir.y = 0f; dir.Normalize();
            foot = b + dir * 1.0f; foot.y = floorY;
            for (int i = 0; i < 12 && !free(foot); i++) foot += dir * 0.1f;
        }
        finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.DestroyImmediate(mc); }

        var root = em.transform.Find("Efecte_Vedere");
        if (root == null) { root = new GameObject("Efecte_Vedere").transform; Undo.RegisterCreatedObjectUndo(root.gameObject, "Efecte"); root.SetParent(em.transform, false); }
        var footT = root.Find("PicioarelePatului");
        if (footT == null) { footT = new GameObject("PicioarelePatului").transform; footT.SetParent(root, false); }
        footT.position = foot;

        var ps = root.GetComponent<PeripheralShadows>(); if (ps == null) ps = Undo.AddComponent<PeripheralShadows>(root.gameObject);
        ps.episode = em; ps.playerHead = cam; ps.figure = fig; ps.spots = spots.ToArray();
        ps.glowMaterialKeyword = main.glowMaterialKeyword; ps.colorProperty = main.colorProperty;
        var hb = root.GetComponent<HeavyBlinks>(); if (hb == null) hb = Undo.AddComponent<HeavyBlinks>(root.gameObject);
        hb.episode = em; hb.figures = ps; hb.bedFoot = footT;
        fig.transform.position = foot;
        EditorUtility.SetDirty(ps); EditorUtility.SetDirty(hb);
        EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log($"[JOJO] Umbre în colțul ochiului: {spots.Count} locuri libere în cameră. Picioarele patului la {foot:F2}. Clipiri la {string.Join(", ", hb.blinks.Select(x => x.time))} s.");
    }

    [MenuItem("JOJO/Așază umbra pe podea")]
    public static void SnapToFloor()
    {
        var sf = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                       .FirstOrDefault(s => s.gameObject.name == "Umbra");
        if (sf == null) { Debug.LogError("[JOJO] Nu găsesc Umbra în scenă."); return; }

        var pts = new System.Collections.Generic.List<Transform>();
        if (sf.peekPoint != null) pts.Add(sf.peekPoint);
        if (sf.doorPoint != null) pts.Add(sf.doorPoint);
        if (sf.waypoints != null) foreach (var w in sf.waypoints) if (w != null && !pts.Contains(w)) pts.Add(w);
        if (sf.endPoint != null && !pts.Contains(sf.endPoint)) pts.Add(sf.endPoint);

        var added = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
            if (mf.transform.IsChildOf(sf.transform)) continue;
            string n = mf.name.ToLower();
            if (n.Contains("slender") || n.Contains("hand")) continue;
            if (mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            added.Add(mc);
        }
        Physics.SyncTransforms();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        var log = new System.Text.StringBuilder();
        try
        {
            foreach (var t in pts)
            {
                Vector3 o = t.position + Vector3.up * 0.6f;
                var hits = Physics.RaycastAll(o, Vector3.down, 3f);
                // cea mai de sus suprafață orizontală sub punct
                var best = hits.Where(h => h.normal.y > 0.6f || Vector3.Dot(h.normal, Vector3.down) > 0.6f)
                               .OrderBy(h => h.distance).FirstOrDefault();
                if (best.collider == null) { log.Append($"{t.name}: n-am găsit podea\n"); continue; }
                Undo.RecordObject(t, "Podea umbră");
                var p = t.position; float old = p.y; p.y = best.point.y; t.position = p;
                log.Append($"{t.name}: y {old:F3} → {p.y:F3} ({best.collider.name})\n");
            }
            Undo.RecordObject(sf.transform, "Podea umbră");
            var first = pts.Count > 0 ? pts[0] : null;
            if (first != null) sf.transform.position = first.position;
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            foreach (var mc in added) Object.DestroyImmediate(mc);
        }
        EditorSceneManager.MarkSceneDirty(sf.gameObject.scene);
        Debug.Log("[JOJO] Umbra așezată pe podea:\n" + log);
    }

    // ------------------------------------------------------------------------------------------

    /// Grip-ul din animația Peek, în coordonatele locale ale umbrei (Unity).
    static (Vector3, Quaternion, float, float, string) _peekResult;
    static readonly Vector3 GripLocal = new Vector3(-0.31f, 1.70f, 0.56f);

    [MenuItem("JOJO/Poziționează PeekPoint automat lângă toc")]
    public static void AutoPeekPoint()
    {
        var sf = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                       .FirstOrDefault(s => s.gameObject.name == "Umbra");
        if (sf == null || sf.doorPoint == null) { Debug.LogError("[JOJO] Lipsește Umbra sau DoorPoint."); return; }

        Vector3 door = sf.doorPoint.position;
        Transform next = (sf.waypoints != null && sf.waypoints.Length > 0 && sf.waypoints[0] != null) ? sf.waypoints[0] : sf.endPoint;
        Vector3 into = next.position - door; into.y = 0f; into.Normalize();            // spre cameră
        Vector3 right = Vector3.Cross(Vector3.up, into).normalized;                     // dreapta umbrei
        float floorY = door.y;
        float handY = floorY + GripLocal.y;

        // obstacole exacte: coliziuni temporare pe obiectele scenei (fără umbră, ușă, geam, mâini, Slender)
        var added = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
            if (mf.transform.IsChildOf(sf.transform)) continue;
            string n = mf.name.ToLower();
            if (n.Contains("usa") || n.Contains("geam") || n.Contains("slender") || n.Contains("hand")) continue;
            if (mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            added.Add(mc);
        }
        Physics.SyncTransforms();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            Vector3 start = new Vector3(door.x, handY, door.z);
            var diag = new System.Text.StringBuilder();
            float firstOff = float.NaN, lastOff = float.NaN, edge = 0f, faceAlong = 0f;
            Collider wallCol = null;
            // de 2 ori: a doua oară direcția „spre cameră” e chiar normala peretelui (peretele poate fi rotit față de ușă)
            for (int pass = 0; pass < 2; pass++)
            {
                right = Vector3.Cross(Vector3.up, into).normalized;
                firstOff = lastOff = float.NaN; wallCol = null;
                for (float off = -1.0f; off <= 1.5f; off += 0.01f)
                {
                    var o = start + into * off;
                    if (Physics.Raycast(o, right, out var hh, 1.2f))
                    {
                        if (float.IsNaN(firstOff)) { firstOff = off; wallCol = hh.collider; }
                        lastOff = off;
                    }
                    else if (!float.IsNaN(firstOff)) break;
                }
                if (float.IsNaN(firstOff))
                { Debug.LogError("[JOJO] N-am găsit tocul în dreapta ușii."); return; }
                Physics.Raycast(start + into * ((firstOff + lastOff) * 0.5f), right, out var mid, 1.2f);
                edge = mid.collider != null ? mid.distance : 0.5f;
                // fața peretelui dinspre cameră: rază din cameră spre perete, puțin în dreapta tocului
                Vector3 probe = start + into * (lastOff + 0.8f) + right * (edge + 0.25f);
                if (Physics.Raycast(probe, -into, out var face, 2f))
                {
                    faceAlong = Vector3.Dot(face.point - start, into);
                    Vector3 n = face.normal; n.y = 0f;
                    if (Vector3.Dot(n, into) < 0f) n = -n;
                    diag.Append($"trecerea {pass}: perete {face.collider.name}, normală {n.normalized:F2}, unghi față de ușă {Vector3.SignedAngle(into, n, Vector3.up):F1}°\n");
                    if (n.sqrMagnitude > 0.01f) into = n.normalized;
                }
                else { faceAlong = lastOff + 0.01f; diag.Append($"trecerea {pass}: n-am lovit fața peretelui\n"); }
            }
            Debug.Log("[JOJO] Diagnostic ușă:\n" + diag);
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/jojo_diag_usa.txt"), diag.ToString()); } catch { }
            var hitName = wallCol != null ? wallCol.name : "?";
            float thick = Mathf.Max(0.05f, faceAlong - firstOff);

            // mâna: pe muchia tocului, cu 1.5 cm în fața peretelui (în cameră)
            Vector3 grip = start + into * (faceAlong + 0.015f) + right * edge;
            var rot = Quaternion.LookRotation(into, Vector3.up);
            Vector3 pos = grip - rot * new Vector3(GripLocal.x, 0f, GripLocal.z);
            // corpul trebuie să rămână în hol, în spatele peretelui
            float bodyAlong = Vector3.Dot(pos - start, into);
            float maxAlong = faceAlong - thick - 0.345f;   // fața capului iese 0.34 m în fața corpului
            if (bodyAlong > maxAlong) pos += into * (maxAlong - bodyAlong);
            pos.y = floorY;
            lastOff = faceAlong; firstOff = faceAlong - thick;
            _peekResult = (pos, rot, edge, lastOff - firstOff, hitName);
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            foreach (var mc in added) Object.DestroyImmediate(mc);
        }
        var (ppos, prot, pedge, pthick, wallName) = _peekResult;

        var pp = sf.peekPoint != null ? sf.peekPoint.gameObject : new GameObject("PeekPoint");
        if (sf.peekPoint == null) Undo.RegisterCreatedObjectUndo(pp, "PeekPoint");
        Undo.RecordObject(pp.transform, "PeekPoint");
        pp.transform.SetPositionAndRotation(ppos, prot);
        Undo.RecordObject(sf, "PeekPoint");
        sf.peekPoint = pp.transform;
        EditorUtility.SetDirty(sf);
        EditorSceneManager.MarkSceneDirty(sf.gameObject.scene);
        Selection.activeGameObject = pp;
        Debug.Log($"[JOJO] PeekPoint pus: tocul ({wallName}) la {pedge:F2} m în dreapta ușii, perete gros {pthick:F2} m. " +
                  "Verifică în Scene view: bila galbenă trebuie să fie pe muchia tocului.");
    }

    static Material UnlitTransparent(string path, Color col, int queueOffset)
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;
        m.SetFloat("_Surface", 1f);   // Transparent
        m.SetFloat("_Blend", 0f);     // Alpha
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 1f);    // fără să se vadă brațul „prin” corp
        m.SetFloat("_Cull", 2f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000 + queueOffset;
        m.SetColor("_BaseColor", col);
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("JOJO/Actualizează umbra (corp opac + PeekPoint)")]
    public static void UpdateUmbra()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        var body = UnlitTransparent("Assets/Materials/M_Umbra_Corp.mat", Color.black, 0);
        var glow = UnlitTransparent(GlowMatPath, new Color(1f, 0.9f, 0.75f) * 2.5f, 1);

        var sf = Object.FindObjectsByType<ShadowFigure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                       .FirstOrDefault(s => s.gameObject.name == "Umbra");
        if (sf == null) { Debug.LogError("[JOJO] Nu găsesc obiectul 'Umbra' (activ) cu ShadowFigure. Rulează întâi „Pune umbra nouă în scenă”."); return; }

        foreach (var r in sf.GetComponentsInChildren<Renderer>(true))
        {
            Undo.RecordObject(r, "Materiale umbră");
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                mats[i] = (mats[i] != null && mats[i].name.Contains("Ochi")) ? glow : body;
            r.sharedMaterials = mats;
        }

        Undo.RecordObject(sf, "Umbra opacă");
        sf.flickerAmount = 0f;
        sf.maxAlpha = 1f;

        if (sf.peekPoint == null && sf.doorPoint != null)
        {
            var pp = new GameObject("PeekPoint");
            Undo.RegisterCreatedObjectUndo(pp, "PeekPoint");
            Vector3 into = sf.endPoint != null ? sf.endPoint.position - sf.doorPoint.position : Vector3.forward;
            into.y = 0f;
            var rot = into.sqrMagnitude > 0.001f ? Quaternion.LookRotation(into.normalized) : Quaternion.identity;
            // în dreapta ușii (din perspectiva umbrei) și puțin înapoi, pe hol: golul ușii rămâne în stânga ei
            pp.transform.SetPositionAndRotation(sf.doorPoint.position + rot * new Vector3(0.55f, 0f, -0.35f), rot);
            sf.peekPoint = pp.transform;
            Selection.activeGameObject = pp;
        }
        EditorUtility.SetDirty(sf);
        EditorSceneManager.MarkSceneDirty(sf.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[JOJO] Umbra actualizată: corp opac, ochi/dinți/gheare care se sting la răsărit, PeekPoint " +
                  (sf.peekPoint != null ? $"'{sf.peekPoint.name}'" : "lipsă") + ".");
    }
}
#endif
