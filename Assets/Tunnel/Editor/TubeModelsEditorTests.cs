using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Assembly menu's Pulses / DNA / RNA / ssRNA / Snakes (see <see cref="PentamerTubes"/> and
/// <see cref="PentamerAssembly.SetTubes"/>) in the Editor, not connected or with this Editor hosting: the menu has the five
/// rows; with Poliovirus assembly, Capped, started, each model is drawn in place of every loose capped pentamer's tubes
/// (the light one, the pulse material drawn from both sides); two closed capsids laid out as the capsid array does draw
/// the detailed ones at full detail, and keep their simpler tubes for further off; the models at each join of a loop
/// meet; as Snakes every loop of a closed capsid is one snake at every level of detail, its markings and colour by the
/// loop's length, crawling the way the loop goes, no more renderers than before, a copy the spawn nozzle would make
/// is snakes from the start, and loose pentamers keep plain tubes; back on Pulses the tubes return. Pentamers that close in the box with Snakes on freeze into a capsid of snakes, and DNA to Snakes and back
/// leaves nothing of either behind. Logs triangles, and pictures of a capsid in each style go to Logs/TubeModels.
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
        // The menu: five rows, in the order of PentamerTubes.Style.
        var panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tunnel/Movie/Movie_Panel.prefab");
        var rows = new[] { "Pulses Row", "DNA Row", "RNA Row", "ssRNA Row", "Snakes Row" }
            .Select(n => panelPrefab != null ? panelPrefab.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == n) : null).ToArray();
        Check(rows.All(r => r != null), "the Assembly menu has Pulses, DNA, RNA, ssRNA and Snakes rows");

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

        // Pressed on the menu itself, each row chooses its style, says so, and shows its whole name.
        movie.SetControls(true);
        yield return Frames(10);
        var shown = Object.FindObjectsByType<TunnelMoviePanel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .SelectMany(p => p.GetComponentsInChildren<UnityEngine.UI.Button>()).ToList();
        foreach (var (row, style) in new[] { ("DNA Row", PentamerTubes.Style.Dna), ("RNA Row", PentamerTubes.Style.Rna), ("ssRNA Row", PentamerTubes.Style.SsRna),
            ("Snakes Row", PentamerTubes.Style.Snakes), ("Pulses Row", PentamerTubes.Style.Pulses) })
        {
            var button = shown.FirstOrDefault(b => b.name == row);
            if (button != null && button.interactable)
                button.onClick.Invoke();
            yield return Frames(3);
            var label = button != null ? button.GetComponentInChildren<TMPro.TMP_Text>() : null;
            if (label != null)
                label.ForceMeshUpdate();
            Check(label != null && PentamerTubes.style == style && label.text.StartsWith("■") && !label.isTextTruncated && !label.isTextOverflowing,
                $"pressing {row} on the menu chooses {style} (now {PentamerTubes.style}, \"{(label != null ? label.text : "no row")}\"{(label != null && (label.isTextTruncated || label.isTextOverflowing) ? ", cut short" : "")})");
        }

        // Snakes.
        {
            var pulseLevels = capsids.ToDictionary(c => c, c => new[] { 1, 2 }.Select(level => c.LevelRenderers(level).Select(r => r.sharedMaterial).ToArray()).ToArray());
            var started = System.Diagnostics.Stopwatch.StartNew();
            assembly.SetTubes(PentamerTubes.Style.Snakes);
            yield return null;
            long took = started.ElapsedMilliseconds;
            yield return Frames(2);
            Check(PentamerTubes.style == PentamerTubes.Style.Snakes && assembly.tubes == PentamerTubes.Style.Snakes, $"Snakes chosen (a frame of {took} ms)");
            Check(SnakeSkins.full != null && SnakeSkins.simple != null && SnakeSkins.simple.IsKeywordEnabled("_SNAKE_SIMPLE"), "the snakes' two materials");
            var skins = SnakeSkins.full.GetTexture("_Skins") as Texture2DArray;
            Check(skins != null && skins.mipmapCount > 1 && SnakeSkins.simple.GetTexture("_Skins") == skins, $"one set of skins, {skins?.depth} pictures with {skins?.mipmapCount} mip levels");
            Check(loose.All(t => Enumerable.Range(0, t.count).All(i => !t.IsSnake(i) && MeshOf(t, i) == tubeMeshes[t][i] && t.Tube(i).sharedMaterial != SnakeSkins.full)),
                "loose pentamers show plain tubes");
            foreach (var c in capsids)
                CheckSnakes(c, Check);
            Check(capsids.All(c => new[] { 1, 2 }.All(level => c.LevelRenderers(level).Count == pulseLevels[c][level - 1].Length)), "as many renderers at each simpler level as with pulses");

            // Crawling head first the way the loop goes, in full and at each simpler level. Only what a camera sees is moved
            // on, so one watches.
            var watcher = Watch(capsids[0], eyes);
            var block = new MaterialPropertyBlock();
            for (int level = 0; level <= 2; level++)
            {
                capsids[0].lods?.ForceLOD(level);
                yield return Frames(5);
                Vector4 Place()
                {
                    if (level > 0)
                        return capsids[0].LevelRenderers(level).First(r => r.name.StartsWith("Loop ") && r.isVisible).sharedMaterial.GetVector("_Place");
                    closed.SelectMany(t => Enumerable.Range(0, t.count).Select(i => t.Tube(i))).First(r => r.isVisible && r.transform.IsChildOf(capsids[0].transform)).GetPropertyBlock(block);
                    return block.GetVector("_Place");
                }
                var was = Place();
                float from = Time.time;
                while (Time.time - from < 0.3f)
                    yield return null;
                var now = Place();
                float due = SnakeSkins.k_Speed * (Time.time - from), crawled = Mathf.Repeat(was.x - now.x, was.y);
                // (Its place is worked out in LateUpdate, so what is read here is a frame old each time.)
                Check(Mathf.Abs(crawled - due) < SnakeSkins.k_Speed * 0.15f, $"level {level}: a snake crawled {crawled:0.0} Å in {Time.time - from:0.00} s, head first ({due:0.0} Å due)");
            }
            // Two pictures a second (40 Å) apart: the heads lead.
            capsids[0].lods?.ForceLOD(0);
            yield return Frames(3);
            Picture(capsids[0], eyes, "tunnel-snakes-crawl-1.png");
            capsids[0].lods?.ForceLOD(0);
            for (float since = Time.time; Time.time - since < 1f;)
                yield return null;
            Picture(capsids[0], eyes, "tunnel-snakes-crawl-2.png");
            capsids[0].lods?.ForceLOD(-1);
            Object.Destroy(watcher.targetTexture);
            Object.Destroy(watcher.gameObject);

            // As the spawn nozzle makes them: snakes from the start.
            var like = capsids[0];
            var copy = PolioCapsid.MakeCopy(assembly.capsidPrefab, like, like.transform.position + Vector3.up * 0.6f, like.transform.rotation, like.transform.localScale.x, new System.Random(7), 1, 1);
            yield return Frames(2);
            Check(copy != null, "a copy as the spawn nozzle makes them");
            if (copy != null)
            {
                CheckSnakes(copy, Check);
                if (copy.TryGetComponent(out Unity.Netcode.NetworkObject copied) && copied.IsSpawned)
                    copied.Despawn(true);
                else
                    Object.Destroy(copy.gameObject);
            }
            for (int level = 0; level <= 2; level++)
                Picture(like, eyes, $"tunnel-snakes-capsid-{level}.png", level);
            Note("Snakes: pictures at each level of detail in Logs/TubeModels");

            assembly.SetTubes(PentamerTubes.Style.Pulses);
            yield return Frames(2);
            Check(capsids.All(c => new[] { 1, 2 }.All(level => c.LevelRenderers(level).Select(r => r.sharedMaterial).SequenceEqual(pulseLevels[c][level - 1]))), "back on Pulses: the simpler levels' pulses return");
            var left = new MaterialPropertyBlock();
            closed[0].Tube(0).GetPropertyBlock(left);
            Check(left.GetColor("_BaseColor") == closed[0].LoopColour(0) && left.GetVector("_Place") == Vector4.zero, "and each tube its loop's colour");
        }

        assembly.SetTubes(PentamerTubes.Style.Pulses);
        yield return Frames(2);
        bool back = closed.Concat(loose).All(t => Enumerable.Range(0, t.count).All(i => MeshOf(t, i) == tubeMeshes[t][i]));
        Check(back, "back on Pulses: the tubes return");
        Check(loose.All(t => !t.Tube(0).sharedMaterial.name.EndsWith("(both sides)")), "with their own material");

        // The 12 in the box close and freeze into a capsid while Snakes is on: snakes at once. Then straight from DNA to
        // Snakes and back, with no Pulses between.
        var container = movie.GetComponentInParent<TunnelContainer>();
        var toClose = assembly.inside.Where(p => p != null).ToList();
        if (container == null || toClose.Count != 12)
        {
            Check(false, $"12 pentamers to close ({toClose.Count})");
            yield break;
        }
        assembly.SetTubes(PentamerTubes.Style.Snakes);
        assembly.SetFreezeClosed(true);
        movie.Play();
        container.SetTemperature(0f);
        yield return Frames(2);
        float scale = Mathf.Abs(toClose[0].transform.lossyScale.x);
        var poses = PentamerEditorTests.CapsidPoses(toClose[0], new Pose(container.transform.position - toClose[0].capsidCentre * scale, Quaternion.identity), scale);
        for (int i = 0; i < 12; i++)
            PentamerEditorTests.Place(toClose[i], poses[i]);
        Physics.SyncTransforms();
        int frozen = assembly.frozen;
        for (float since = Time.realtimeSinceStartup; assembly.frozen == frozen && Time.realtimeSinceStartup - since < 5f;)
            yield return null;
        yield return Frames(3);
        var whole = assembly.lastCapsid;
        Check(assembly.frozen == frozen + 1 && whole != null, "12 capped pentamers close in the box with Snakes on and freeze into a capsid");
        if (whole == null)
            yield break;
        CheckSnakes(whole, Check);
        Picture(whole, eyes, "tunnel-snakes-closed-in-box.png");
        var its = whole.pieces.Select(p => p.GetComponent<PentamerTubes>()).ToList();
        var asSnakes = its.ToDictionary(t => t, t => Enumerable.Range(0, t.count).Select(i => MeshOf(t, i)).ToArray());
        assembly.SetTubes(PentamerTubes.Style.Dna);
        yield return Frames(3);
        var place = new MaterialPropertyBlock();
        bool NoSnakes() => its.All(t => Enumerable.Range(0, t.count).All(i =>
        {
            t.Tube(i).GetPropertyBlock(place);
            return !t.IsSnake(i) && t.Tube(i).sharedMaterial != SnakeSkins.full && place.GetVector("_Place") == Vector4.zero;
        })) && new[] { 1, 2 }.All(level => whole.LevelRenderers(level).All(r => r.sharedMaterial.shader != SnakeSkins.simple.shader));
        Check(NoSnakes() && its.All(t => Enumerable.Range(0, t.count).All(i => MeshOf(t, i) != asSnakes[t][i])), "from Snakes straight to DNA: DNA's models, nothing of the snakes left");
        assembly.SetTubes(PentamerTubes.Style.Snakes);
        yield return Frames(3);
        Check(its.All(t => Enumerable.Range(0, t.count).All(i => MeshOf(t, i) == asSnakes[t][i])), "from DNA straight to Snakes: the plain tubes' shapes again");
        CheckSnakes(whole, Check);
        assembly.SetTubes(PentamerTubes.Style.Pulses);
        yield return Frames(3);
        Check(NoSnakes(), "and back on Pulses nothing of the snakes is left");
        if (whole.TryGetComponent(out Unity.Netcode.NetworkObject itself) && itself.IsSpawned)
            itself.Despawn(true);
        else
            Object.Destroy(whole.gameObject);
    }

    // A camera that watches a capsid from the eyes' side for a few frames, onto a small picture of its own.
    static Camera Watch(PolioCapsid capsid, Pose eyes)
    {
        var camera = new GameObject("Tube Models Watcher").AddComponent<Camera>();
        camera.targetTexture = new RenderTexture(256, 256, 24);
        camera.stereoTargetEye = StereoTargetEyeMask.None;
        camera.nearClipPlane = 0.01f;
        var centre = capsid.transform.position;
        camera.transform.position = centre + (eyes.position - centre).normalized * 0.8f;
        camera.transform.LookAt(centre);
        return camera;
    }

    // Every loop of a closed capsid is one snake: in full each of its tubes knows its place along it, one after another,
    // and at each simpler level its own mesh is drawn with the simple material.
    static void CheckSnakes(PolioCapsid c, System.Action<bool, string> Check)
    {
        var tubes = c.pieces.Select(p => p.GetComponent<PentamerTubes>()).ToList();
        var loops = c.Loops().OrderByDescending(l => l.Count).ToList();
        var block = new MaterialPropertyBlock();
        int wrong = 0;
        float worst = 0f;
        for (int rank = 0; rank < loops.Count; rank++)
        {
            float length = loops[rank].Sum(x => tubes[x.piece].Length(x.tube)), along = 0f;
            float? first = null;
            foreach (var (piece, tube) in loops[rank])
            {
                var renderer = tubes[piece].Tube(tube);
                renderer.GetPropertyBlock(block);
                var place = block.GetVector("_Place");
                Vector3 centre = block.GetVector("_Centre");
                if (!tubes[piece].IsSnake(tube) || renderer.sharedMaterial != SnakeSkins.full || Mathf.Abs(place.y - length) > 0.5f
                    || (renderer.transform.TransformPoint(centre) - c.transform.position).magnitude > 0.01f * c.transform.lossyScale.x)
                    wrong++;
                if (first == null)
                    first = place.x;
                // Each tube starts where the one before it ends.
                float gap = Mathf.Repeat(place.x - first.Value - along + 0.5f * length, length) - 0.5f * length;
                if (Mathf.RoundToInt(block.GetFloat("_Rank")) != rank % SnakeSkins.k_Ranks || tubes[piece].LoopColour(tube) != PolioCapsid.LoopColour(rank))
                    wrong++;
                if (renderer.isVisible == tubes[loops[rank][0].piece].Tube(loops[rank][0].tube).isVisible)
                    worst = Mathf.Max(worst, Mathf.Abs(gap));
                along += tubes[piece].Length(tube);
            }
        }
        Check(wrong == 0, $"{c.name}: {loops.Count} loops, each one snake in its loop's colour ({wrong} tubes not; its tubes follow on to within {worst:0.0} Å as last drawn)");
        Check(c.lods != null && c.lods.lodCount == 3 && new[] { 1, 2 }.All(level =>
        {
            var drawn = c.LevelRenderers(level).Where(r => r.name.StartsWith("Loop ")).ToList();
            return drawn.Count == loops.Count && drawn.Select((r, rank) => r.sharedMaterial.shader == SnakeSkins.simple.shader && r.sharedMaterial.IsKeywordEnabled("_SNAKE_SIMPLE")
                && Mathf.RoundToInt(r.sharedMaterial.GetFloat("_Rank")) == rank % SnakeSkins.k_Ranks && r.sharedMaterial.GetVector("_Place").z > 0f).All(ok => ok);
        }), $"{c.name}: and at the middle and far levels, simply drawn");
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

    static void Picture(PolioCapsid capsid, Pose eyes, string name, int level = 0)
    {
        var bounds = new Bounds(capsid.transform.position, Vector3.zero);
        foreach (var r in capsid.GetComponentsInChildren<Renderer>())
            if (r.enabled)
                bounds.Encapsulate(r.bounds);
        capsid.lods?.ForceLOD(level);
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
