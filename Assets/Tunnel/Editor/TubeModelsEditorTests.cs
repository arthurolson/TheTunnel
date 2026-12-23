using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Assembly menu's Pulses / DNA / RNA / ssRNA (see <see cref="PentamerTubes"/> and
/// <see cref="PentamerAssembly.SetTubes"/>) in the Editor, not connected or with this Editor hosting: the menu has the four
/// rows; with Poliovirus assembly, Capped, started, each model is drawn in place of every loose capped pentamer's tubes
/// (the light one, the pulse material drawn from both sides); two closed capsids laid out as the capsid array does draw
/// the detailed ones at full detail, and keep their simpler tubes for further off; the models at each join of a loop
/// meet; back on Pulses the tubes return. Logs triangles, and pictures of a capsid in each style go to Logs/TubeModels.
/// Runs from Tunnel > Movie > Test Tube Models (in Play mode); logs PASS or FAIL with the tag [Movie].
/// </summary>
static class TubeModelsEditorTests
{
    public static string lastReport { get; private set; } = "";
    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Tube Models (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Movie] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Tube Models");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Movie] Tube models test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Movie] Tube models test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        void Note(string what) => report.AppendLine($"  note {what}");
        GameObject box = null;
        TunnelMovie movie = null;
        var gravity = Physics.gravity;
        Physics.gravity = Vector3.zero;
        var body = Body(Check, Note, go => box = go, m => movie = m);
        while (true)
        {
            bool more;
            try
            {
                more = body.MoveNext();
            }
            catch (System.Exception e)
            {
                Check(false, $"the test stopped: {e}");
                more = false;
            }
            if (!more)
                break;
            yield return body.Current;
        }
        Physics.gravity = gravity;
        PentamerTubes.SetStyle(PentamerTubes.Style.Pulses);
        if (movie != null)
        {
            movie.activeAssembly?.SetTubes(PentamerTubes.Style.Pulses);
            movie.RemoveCapsidArray();
        }
        if (box != null)
        {
            if (box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned)
                networkObject.Despawn(true);
            else
                Object.Destroy(box);
        }
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++)
            yield return null;
    }

    static Mesh MeshOf(PentamerTubes tubes, int i) => tubes.Tube(i) != null && tubes.Tube(i).TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<string> Note, System.Action<GameObject> made, System.Action<TunnelMovie> movieMade)
    {
        // The menu: four rows, in the order of PentamerTubes.Style.
        var panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tunnel/Movie/Movie_Panel.prefab");
        var rows = new[] { "Pulses Row", "DNA Row", "RNA Row", "ssRNA Row" }
            .Select(n => panelPrefab != null ? panelPrefab.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == n) : null).ToArray();
        Check(rows.All(r => r != null), "the Assembly menu has Pulses, DNA, RNA and ssRNA rows");

        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var head = Camera.main != null ? Camera.main.transform : null;
        var eyes = head != null ? new Pose(head.position, head.rotation) : new Pose(new Vector3(-40f, 1.5f, -40f), Quaternion.identity);
        var flat = Vector3.ProjectOnPlane(eyes.rotation * Vector3.forward, Vector3.up).normalized;
        var box = Object.Instantiate(registry.containerBox, eyes.position + flat * 0.8f + Vector3.down * 0.3f, Quaternion.LookRotation(-flat));
        made(box);
        box.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var movie = box.GetComponent<TunnelContainer>().movie;
        movieMade(movie);
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.PoliovirusAssembly);
        yield return Frames(3);
        var assembly = movie.activeAssembly;
        Check(assembly != null, "Poliovirus assembly has its assembly");
        if (assembly == null)
            yield break;
        assembly.SetCapped(true);
        yield return Frames(2);
        movie.StartMovie();
        float waited = 0f;
        while (assembly.inside.Count < 12 && waited < 5f)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        var loose = assembly.inside.Select(p => p.GetComponent<PentamerTubes>()).Where(t => t != null && t.count > 0).ToList();
        Check(loose.Count == 12, $"12 capped pentamers in the box ({loose.Count})");
        movie.Pause();

        // Two closed capsids, as the capsid array lays them out.
        int count = movie.LayOutCapsidArray(eyes, 2);
        yield return Frames(4);
        var capsids = PolioCapsid.all.Where(c => c != null && c.hasTubes).ToList();
        Check(count == 2 && capsids.Count >= 2, $"two closed capsids laid out ({capsids.Count})");
        var closed = capsids.SelectMany(c => c.pieces.Select(p => p.GetComponent<PentamerTubes>())).Where(t => t != null && t.count > 0).ToList();
        var tubeMeshes = closed.Concat(loose).ToDictionary(t => t, t => Enumerable.Range(0, t.count).Select(i => MeshOf(t, i)).ToArray());

        foreach (var style in new[] { PentamerTubes.Style.Dna, PentamerTubes.Style.Rna, PentamerTubes.Style.SsRna })
        {
            var form = PentamerTubes.ModelOf(style).Value;
            var started = System.Diagnostics.Stopwatch.StartNew();
            assembly.SetTubes(style);
            long took = started.ElapsedMilliseconds;
            yield return Frames(2);
            Check(PentamerTubes.style == style && assembly.tubes == style, $"{style} chosen");
            int light = 0, detailed = 0, wrong = 0;
            foreach (var t in loose)
                for (int i = 0; i < t.count; i++)
                {
                    var mesh = MeshOf(t, i);
                    if (mesh != null && mesh.name == tubeMeshes[t][i].name + $" {form} model")
                        light += mesh.triangles.Length / 3;
                    else
                        wrong++;
                }
            Check(wrong == 0, $"{form}: every loose tube drawn as the light model ({wrong} not), {light} triangles for 12 pentamers, chosen in {took} ms");
            Check(loose.All(t => t.Tube(0).sharedMaterial != null && t.Tube(0).sharedMaterial.name.EndsWith("(both sides)")), $"{form}: the pulse material drawn from both sides");
            wrong = 0;
            foreach (var t in closed)
                for (int i = 0; i < t.count; i++)
                {
                    var mesh = MeshOf(t, i);
                    if (mesh != null && mesh.name == tubeMeshes[t][i].name + $" {form} model (detailed)")
                        detailed += mesh.triangles.Length / 3;
                    else
                        wrong++;
                }
            Check(wrong == 0, $"{form}: every closed capsid's tube drawn as the detailed model ({wrong} not), {detailed / Mathf.Max(1, capsids.Count)} triangles a capsid");
            Check(capsids.All(c => c.lods == null || c.lods.lodCount == 3), $"{form}: the capsids keep their three levels of detail");

            // At each join, one model's − end meets the next's + end: the nearest points of their ends' sides.
            var c0 = capsids[0];
            var pieces = c0.pieces.Select(p => p.GetComponent<PentamerTubes>()).ToList();
            float worst = 0f;
            int joins = 0;
            for (int p = 0; p < pieces.Count; p++)
                for (int i = 0; i < pieces[p].count; i++)
                {
                    var end = WorldEnd(pieces[p], i, true);
                    // The tube whose + end is nearest this − end, on another pentamer.
                    float best = float.MaxValue;
                    List<Vector3> next = null;
                    for (int q = 0; q < pieces.Count; q++)
                        if (q != p)
                            for (int j = 0; j < pieces[q].count; j++)
                            {
                                var start = WorldEnd(pieces[q], j, false);
                                float d = (Centre(start) - Centre(end)).magnitude;
                                if (d < best)
                                {
                                    best = d;
                                    next = start;
                                }
                            }
                    if (next == null || next.Count != end.Count)
                        continue;
                    float metersPerAngstrom = PentamerCharges.k_UnitsPerAngstrom * Mathf.Abs(c0.transform.lossyScale.x);
                    for (int e = 0; e < end.Count; e++)
                        worst = Mathf.Max(worst, (end[e] - next[e]).magnitude / Mathf.Max(1e-9f, metersPerAngstrom));
                    joins++;
                }
            Check(joins == 60 && worst < 0.05f, $"{form}: at all 60 joins the models meet ({joins} joins, {worst:0.000} Å apart at worst)");
            Picture(c0, eyes, $"tunnel-{form.ToString().ToLowerInvariant()}-capsid.png");
            Note($"{form}: pictures in Logs/TubeModels");
        }

        assembly.SetTubes(PentamerTubes.Style.Pulses);
        yield return Frames(2);
        bool back = closed.Concat(loose).All(t => Enumerable.Range(0, t.count).All(i => MeshOf(t, i) == tubeMeshes[t][i]));
        Check(back, "back on Pulses: the tubes return");
        Check(loose.All(t => !t.Tube(0).sharedMaterial.name.EndsWith("(both sides)")), "with their own material");
    }

    // A tube's model's vertices at one end (its sides, made in the same order for every tube), in the world.
    static List<Vector3> WorldEnd(PentamerTubes tubes, int i, bool minus)
    {
        var mesh = MeshOf(tubes, i);
        var form = PentamerTubes.ModelOf(PentamerTubes.style).Value;
        int ends = HelixModels.EndVertices(form, mesh.name.EndsWith("(detailed)"));
        var v = mesh.vertices;
        int first = v.Length - 4 * ends + (minus ? ends : 0);
        var transform = tubes.Tube(i).transform;
        return Enumerable.Range(first, ends).Select(k => transform.TransformPoint(v[k])).ToList();
    }

    static Vector3 Centre(List<Vector3> points) => points.Aggregate(Vector3.zero, (a, b) => a + b) / Mathf.Max(1, points.Count);

    static void Picture(PolioCapsid capsid, Pose eyes, string name)
    {
        var bounds = new Bounds(capsid.transform.position, Vector3.zero);
        foreach (var r in capsid.GetComponentsInChildren<Renderer>())
            if (r.enabled)
                bounds.Encapsulate(r.bounds);
        capsid.lods?.ForceLOD(0);
        var go = new GameObject("Tube Models Camera");
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camera.fieldOfView = 30f;
        camera.nearClipPlane = 0.01f;
        float size = bounds.extents.magnitude;
        var from = (eyes.position - bounds.center).normalized;
        go.transform.position = bounds.center + from * size / Mathf.Tan(15f * Mathf.Deg2Rad) * 1.05f;
        go.transform.LookAt(bounds.center);
        camera.cullingMask = 1 << capsid.gameObject.layer;
        var texture = new RenderTexture(1024, 1024, 24);
        camera.targetTexture = texture;
        camera.Render();
        RenderTexture.active = texture;
        var image = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
        RenderTexture.active = null;
        string folder = Path.Combine("Logs", "TubeModels");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, name), image.EncodeToPNG());
        Object.DestroyImmediate(image);
        camera.targetTexture = null;
        Object.DestroyImmediate(texture);
        Object.DestroyImmediate(go);
        capsid.lods?.ForceLOD(-1);
    }
}
