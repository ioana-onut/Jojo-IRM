using System.Linq;
using UnityEditor;
using UnityEngine;

/// În Play scrie automat în Logs/jojo_diag_auto.txt ce se vede din capul jucătorului la apariția umbrei.
[InitializeOnLoad]
static class JojoAutoDiag
{
    static readonly float[] Moments = { 63f, 66f, 68f, 70f, 75f };
    static float _last = -1f;
    static readonly System.Text.StringBuilder Log = new System.Text.StringBuilder();

    static JojoAutoDiag()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) { Log.Clear(); _last = -1f; } };
    }

    static void Tick()
    {
        if (!Application.isPlaying) return;
        var em = Object.FindFirstObjectByType<EpisodeManager>();
        if (em == null) return;
        float t = em.time;
        foreach (var m in Moments)
            if (_last >= 0f && _last < m && t >= m && t - _last < 1f) Report(em);
        _last = t;
    }

    static void Report(EpisodeManager em)
    {
        var sf = em.shadow; var cam = Camera.main;
        if (sf == null || cam == null) return;
        Vector3 eye = cam.transform.position;
        var sb = Log;
        sb.Append($"\n=== time {em.time:F1}  cameră {eye:F2}\n");
        sb.Append($"umbra {sf.transform.position:F2} rotY {sf.transform.eulerAngles.y:F1}\n");
        if (sf.animator != null)
        {
            var st = sf.animator.GetCurrentAnimatorStateInfo(0);
            string nm = new[] { "Idle", "Walk", "Twitch", "Peek" }.FirstOrDefault(n => st.IsName(n)) ?? "?";
            sb.Append($"animator {nm} t={st.normalizedTime:F2}\n");
        }
        if (em.door != null)
            foreach (var r in em.door.GetComponentsInChildren<Renderer>())
                sb.Append($"ușa {r.name} bounds min {r.bounds.min:F2} max {r.bounds.max:F2}\n");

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
            string Vis(Vector3 p)
            {
                var hits = Physics.RaycastAll(eye, (p - eye).normalized, Vector3.Distance(eye, p) - 0.02f)
                                  .Where(h => !h.collider.transform.IsChildOf(cam.transform.root)).OrderBy(h => h.distance).ToArray();
                return hits.Length == 0 ? "SE VEDE" : "ascuns de " + hits[0].collider.name;
            }
            foreach (var scare in Object.FindObjectsByType<CeilingScare>(FindObjectsSortMode.None))
            {
                var rr = scare.GetComponentsInChildren<Renderer>();
                var hd = scare.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "head");
                Vector3 vp = cam.GetComponent<Camera>() != null && hd != null ? cam.GetComponent<Camera>().WorldToViewportPoint(hd.position) : Vector3.zero;
                sb.Append($"sperietură {scare.name} pos {scare.transform.position:F2} apare {scare.appearTime:F0}-{scare.appearTime + scare.duration:F0} " +
                          $"renderere on={rr.Count(r => r.enabled)}/{rr.Length} " +
                          (hd != null ? $"cap {hd.position:F2}: {Vis(hd.position)}, în ecran x={vp.x:F2} y={vp.y:F2} z={vp.z:F1}" : "") + "\n");
            }
            foreach (var tr in sf.GetComponentsInChildren<Transform>())
                if (tr.name == "head" || tr.name == "hand.L" || tr.name == "f_middle.03.L" || tr.name == "hand.R")
                    sb.Append($"{tr.name} {tr.position:F2}: {Vis(tr.position)}\n");

            // hartă a golului ușii la 1.7 m: coloane = stânga→dreapta față de DoorPoint, rânduri = din hol (sus) spre cameră (jos)
            if (sf.doorPoint != null && sf.peekPoint != null && em.time < 64f)
            {
                Vector3 d = sf.doorPoint.position;
                Vector3 into = sf.peekPoint.forward; into.y = 0; into.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, into).normalized;
                sb.Append("hartă (. = se vede, # = ascuns), coloane -1.2..+1.2 m, rânduri adâncime -1.0..+0.6 m\n");
                for (float a = -1.0f; a <= 0.61f; a += 0.1f)
                {
                    sb.Append($"{a,5:F1} ");
                    for (float l = -1.2f; l <= 1.21f; l += 0.1f)
                    {
                        Vector3 p = d + into * a + right * l; p.y = d.y + 1.7f;
                        var hits = Physics.RaycastAll(eye, (p - eye).normalized, Vector3.Distance(eye, p) - 0.02f)
                                          .Where(h => !h.collider.transform.IsChildOf(cam.transform.root)).ToArray();
                        sb.Append(hits.Length == 0 ? '.' : '#');
                    }
                    sb.Append('\n');
                }
            }
        }
        finally { Physics.queriesHitBackfaces = bf; foreach (var mc in added) Object.Destroy(mc); }
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/jojo_diag_auto.txt"), sb.ToString()); } catch { }
    }
}
