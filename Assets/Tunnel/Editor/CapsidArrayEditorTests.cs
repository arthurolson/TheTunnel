using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks Capsid array (see <see cref="TunnelMovie.LayOutCapsidArray()"/>) in the Editor, not connected or with this
/// Editor hosting: in a box with Poliovirus assembly chosen, it lays out 25 closed capped capsids 5 by 5, 1.3 m from the
/// camera, a row a frame, facing it and parked there, turned to the side round the box in front of the camera (or
/// straight ahead with <see cref="boxInFront"/> false), each a random layout of the 10 capped pentamers and two of them again (each turned one of its 5
/// ways), no two alike, each with its loops, its sphere collider and grab, and a card saying it was laid out at random;
/// each draws itself at three levels of detail (its full pentamers; plates and one mesh a loop, simpler; and simpler
/// still), each loop of the simpler levels in its loop's colour; Only the tubes hides the plates at every level; a
/// second Capsid array replaces them; one of them attached at the spawn nozzle sprays new random capped capsids, each
/// its own layout, at its size, flying off; and Original / Capped (as Play again does) takes them away. It reports the
/// triangles and renderers of the 25 drawn in full (as before) and at each simpler level, which level each would be
/// drawn at on a Quest 3 from where they are laid out, and the Editor's own frame counts with every capsid forced to
/// each level.
/// Runs from Tunnel > Movie > Test Capsid Array (in Play mode); logs PASS or FAIL with the tag [Movie].
/// </summary>
static class CapsidArrayEditorTests
{
    public static string lastReport { get; private set; } = "";
    public static bool running { get; private set; }

    /// <summary>
    /// The box in front of the camera (as for someone who taps its menu: the array goes round it), or behind it, so
    /// the array is laid out straight ahead, all of it in the Game view for its counts.
    /// </summary>
    public static bool boxInFront = true;

    // A Quest 3's view, for which level each capsid would be drawn at: about 96° high per eye, and the Android quality
    // level's LOD bias.
    const float k_QuestFieldOfView = 96f;

    [MenuItem("Tunnel/Movie/Test Capsid Array (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Movie] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Capsid Array");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Movie] Capsid array test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Movie] Capsid array test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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
        if (movie != null)
            movie.RemoveCapsidArray();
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

    static int Triangles(IEnumerable<Renderer> renderers)
    {
        long sum = 0;
        foreach (var r in renderers)
            if (r != null && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null)
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++)
                    sum += f.sharedMesh.GetIndexCount(s) / 3;
        return (int)sum;
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++)
            yield return null;
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<string> Note, System.Action<GameObject> made, System.Action<TunnelMovie> movieMade)
    {
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var head = Camera.main != null ? Camera.main.transform : null;
        var eyes = head != null ? new Pose(head.position, head.rotation) : new Pose(new Vector3(-40f, 1.5f, -40f), Quaternion.identity);
        var flat = Vector3.ProjectOnPlane(eyes.rotation * Vector3.forward, Vector3.up).normalized;
        // The box in front, as it is for someone who taps its menu (beside it): the array must go round it.
        var box = Object.Instantiate(registry.containerBox, eyes.position + flat * (boxInFront ? 0.8f : -1.5f) + Vector3.down * 0.3f, Quaternion.LookRotation(-flat));
        made(box);
        box.transform.localScale = new Vector3(0.4f, 0.3f, 0.3f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var movie = box.GetComponent<TunnelContainer>().movie;
        movieMade(movie);
        movie.SetControls(true);
        Check(!movie.canLayOutArray, $"no Capsid array while {movie.title} is chosen");
        movie.SetMovie(MovieDefinition.PoliovirusAssembly);
        yield return Frames(3);
        Check(movie.canLayOutArray, $"Capsid array offered once Poliovirus assembly is chosen ({movie.title})");

        // The array.
        int before = PolioCapsid.all.Count;
        var started = System.Diagnostics.Stopwatch.StartNew();
        int count = movie.LayOutCapsidArray(eyes, TunnelMovie.k_ArrayCount);
        long slowest = started.ElapsedMilliseconds;
        int frames = 0;
        while (movie.capsidArray.Count < count && frames < 30)
        {
            var frame = System.Diagnostics.Stopwatch.StartNew();
            yield return null;
            slowest = System.Math.Max(slowest, frame.ElapsedMilliseconds);
            frames++;
        }
        long ms = started.ElapsedMilliseconds;
        yield return Frames(3);
        var array = movie.capsidArray.ToList();
        Check(count == 25 && array.Count == 25 && PolioCapsid.all.Count == before + 25,
            $"Capsid array lays out {array.Count} capsids, a row a frame ({frames} frames, {ms} ms in all, the slowest frame {slowest} ms)");
        if (array.Count == 0)
            yield break;
        Check(array.All(c => !shared || c.IsSpawned), $"each made for everyone ({array.Count(c => c.IsSpawned)} spawned)");
        Check(array.All(c => c.TryGetComponent(out MoleculeGravity g) && g.isParked), $"each parked where it is laid out until taken ({array.Count(c => c.GetComponent<MoleculeGravity>().isParked)} parked)");
        // 5 by 5, 1.3 m away, facing the eyes, clear of the box.
        var toward = -array[0].transform.forward;
        float turn = Vector3.SignedAngle(flat, Vector3.ProjectOnPlane(toward, Vector3.up), Vector3.up);
        var local = array.Select(c => Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(toward, Vector3.up))) * (c.transform.position - eyes.position)).ToList();
        int columns = local.Select(p => Mathf.Round(p.x * 100f)).Distinct().Count(), rows = local.Select(p => Mathf.Round(p.y * 100f)).Distinct().Count();
        Check(columns == 5 && rows == 5 && local.All(p => Mathf.Abs(p.z - TunnelMovie.k_ArrayDistance) < 0.01f),
            $"5 by 5 ({columns} columns, {rows} rows), {local.Average(p => p.z):0.00} m away, {local.Max(p => p.x) - local.Min(p => p.x):0.00} m across centre to centre, facing the eyes");
        var boxBounds = box.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).Select(c => c.bounds).ToList();
        bool hiddenByBox = array.Any(c =>
        {
            var to = c.transform.position - eyes.position;
            return boxBounds.Any(b => b.IntersectRay(new Ray(eyes.position, to.normalized), out float d) && d < to.magnitude);
        });
        Check(!hiddenByBox && (boxInFront ? Mathf.Abs(turn) > 1f : Mathf.Abs(turn) < 1f),
            boxInFront ? $"with the box in front, turned {turn:0}° to the side, none behind it or in it" : $"with the box behind, straight ahead ({turn:0}°)");
        var sphere = array[0].GetComponentInChildren<SphereCollider>();
        float across = sphere != null ? 2f * sphere.radius * Mathf.Abs(sphere.transform.lossyScale.x) : 0f;
        Check(across > 0.15f && across < 0.21f, $"each about 18 cm across (its sphere collider {across * 100f:0.0} cm) at ×{TunnelMovie.k_ArrayMagnification}");
        Check(array.All(c => c.TryGetComponent(out UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _) && c.TryGetComponent(out MoleculeGravity _)),
            "each taken, carried and scaled as a molecule (its grab and physics)");

        // Random layouts: the 10 capped kinds and two again, every turn one of 5, no two alike.
        bool layoutsOk = true;
        foreach (var c in array)
        {
            var l = c.layout;
            var kinds = Enumerable.Range(0, 12).Select(l.Kind).ToList();
            var turns = Enumerable.Range(0, 12).Select(l.Turn).ToList();
            bool ok = l.count == 12 && Enumerable.Range(1, 10).All(kinds.Contains) && kinds.All(k => k >= 1 && k <= 10)
                && kinds.GroupBy(k => k).Count(g => g.Count() == 2) == 2 && turns.All(t => t >= 0 && t <= 4);
            layoutsOk &= ok;
        }
        int distinct = array.Select(c => (c.layout.kinds, c.layout.turns)).Distinct().Count();
        int turned = array.SelectMany(c => Enumerable.Range(0, 12).Select(c.layout.Turn)).Distinct().Count();
        Check(layoutsOk && distinct == 25 && turned == 5, $"each the 10 capped pentamers and two of them again, turned all 5 ways between them; {distinct} different layouts");
        var loops = array.Select(c => c.loops.Count).ToList();
        Check(array.All(c => c.pieces.Count == 12 && c.loops.Count > 0 && c.loops.Sum() == 60),
            $"each closed with its tubes in loops: {loops.Min()} to {loops.Max()} loops, the longest {array.Max(c => c.loops.Max())} tubes");
        Check(array.All(c => c.infoText.Contains("Made at random")), $"its card says so: \"{array[0].infoText.Replace("\n", " / ")}\"");

        // Levels of detail.
        Check(array.All(c => c.lods != null && c.lods.lodCount == 3), $"each draws itself at 3 levels ({array.Count(c => c.lods != null)} with levels)");
        var c0 = array[0];
        var full = c0.lods.GetLODs()[0].renderers;
        var middle = c0.LevelRenderers(1);
        var far = c0.LevelRenderers(2);
        Check(middle.Count == c0.loops.Count + 1 && far.Count == c0.loops.Count + 1,
            $"the simpler levels: its plates and one mesh a loop ({middle.Count} and {far.Count} renderers for {c0.loops.Count} loops)");
        bool coloured = true;
        for (int l = 0; l < c0.loops.Count; l++)
        {
            var r = middle.FirstOrDefault(x => x.name == $"Loop {l + 1}");
            if (r == null)
            {
                coloured = false;
                continue;
            }
            var colour = r.sharedMaterial.GetColor("_BaseColor");
            coloured &= Mathf.Abs(colour.r - PolioCapsid.LoopColour(l).r) < 1e-3f && Mathf.Abs(colour.g - PolioCapsid.LoopColour(l).g) < 1e-3f;
        }
        Check(coloured && middle.Where(r => r.name.StartsWith("Loop")).All(r => far.Any(f => f.name == r.name && f.sharedMaterial == r.sharedMaterial)),
            "each simpler loop in its loop's colour, with its pulse, one material for both levels");

        // The counts, all 25: as before (in full) and at each level.
        int fullTris = array.Sum(c => Triangles(c.lods.GetLODs()[0].renderers)), fullRenderers = array.Sum(c => c.lods.GetLODs()[0].renderers.Length);
        int midTris = array.Sum(c => Triangles(c.LevelRenderers(1))), midRenderers = array.Sum(c => c.LevelRenderers(1).Count);
        int farTris = array.Sum(c => Triangles(c.LevelRenderers(2))), farRenderers = array.Sum(c => c.LevelRenderers(2).Count);
        Note($"25 capsids in full (as before): {fullTris:N0} triangles in {fullRenderers} renderers; middle level {midTris:N0} in {midRenderers}; far {farTris:N0} in {farRenderers}");
        Check(midTris * 10 < fullTris && farTris < 150000, $"the simpler levels cut the triangles {fullTris / Mathf.Max(1, midTris)}× and {fullTris / Mathf.Max(1, farTris)}×, " +
            $"the renderers {fullRenderers / Mathf.Max(1, midRenderers)}×");

        // Which level each would be drawn at on a Quest 3, from where they were laid out.
        const float bias = 0.7f; // Android's quality level (Medium)
        int[] at = new int[3];
        foreach (var c in array)
        {
            float d = Vector3.Distance(eyes.position, c.transform.position);
            float height = c.lods.size * Mathf.Abs(c.transform.lossyScale.x) / (2f * d * Mathf.Tan(k_QuestFieldOfView * 0.5f * Mathf.Deg2Rad)) * bias;
            at[height >= PolioCapsid.k_FullDetail ? 0 : height >= PolioCapsid.k_MiddleDetail ? 1 : 2]++;
        }
        int questTris = at[0] * fullTris / 25 + at[1] * midTris / 25 + at[2] * farTris / 25;
        Note($"on a Quest 3 (about {k_QuestFieldOfView:0}° high, LOD bias {bias}) from where they were laid out: {at[0]} in full, {at[1]} middle, {at[2]} far: about {questTris:N0} triangles");

        // The Editor's own counts for this frame, with every capsid forced to each level (the rest of the scene included).
        var counts = new List<string>();
        foreach (int level in new[] { -2, 0, 1, 2 })
        {
            foreach (var c in array)
            {
                c.gameObject.SetActive(level != -2);
                if (level >= 0)
                    c.lods.ForceLOD(level);
            }
            yield return Frames(4);
            counts.Add($"{(level == -2 ? "none" : level == 0 ? "in full" : level == 1 ? "middle" : "far")}: {UnityStats.triangles:N0} triangles, {UnityStats.drawCalls} draw calls, {UnityStats.setPassCalls} set-pass calls");
        }
        foreach (var c in array)
            c.lods.ForceLOD(-1);
        Note($"the Editor's Game view with all 25 at each level: {string.Join("; ", counts)}");
        yield return Frames(2);

        // Only the tubes: the plates hidden at every level.
        c0.SetOnlyTubes(true);
        yield return Frames(2);
        bool hidden = !c0.LevelRenderers(1).First(r => r.name == "Plates").enabled && !c0.LevelRenderers(2).First(r => r.name == "Plates").enabled
            && c0.LevelRenderers(1).Where(r => r.name.StartsWith("Loop")).All(r => r.enabled);
        Check(hidden, "Only the tubes hides its plates at every level, leaving the loops");
        c0.SetOnlyTubes(false);
        yield return Frames(2);

        // Again: replaced; then Capped (as Play again does) takes them away.
        var first = array.ToList();
        movie.LayOutCapsidArray(eyes, TunnelMovie.k_ArrayCount);
        yield return Frames(10);
        Check(first.All(c => c == null || !c.isActiveAndEnabled) && movie.capsidArray.Count == 25, $"a second Capsid array replaces them ({movie.capsidArray.Count} now)");
        var second = movie.capsidArray.ToList();

        // The spawn nozzle: one of them attached at its cup sprays new random capped capsids.
        if (SpawnNozzle.current != null)
            Object.DestroyImmediate(SpawnNozzle.current.gameObject);
        var nozzle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(NozzleBuilder.k_PrefabPath), eyes.position + new Vector3(30f, 0f, 30f),
            Quaternion.LookRotation(Vector3.right)).GetComponent<SpawnNozzle>();
        yield return null;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        var cradle = (Transform)typeof(SpawnNozzle).GetField("m_Cradle", flags).GetValue(nozzle);
        var source = second[0];
        var sourceMolecule = source.GetComponent<MoleculeGravity>();
        source.transform.position = cradle.position + cradle.forward * (TunnelMoleculeMenu.WorldRadius(source.gameObject) + 0.03f);
        Physics.SyncTransforms();
        typeof(SpawnNozzle).GetMethod("OnMoleculeReleased", flags).Invoke(nozzle, new object[] { sourceMolecule });
        yield return Frames(3);
        Check(nozzle.loaded == sourceMolecule && nozzle.maxCopies == SpawnNozzle.k_MaxCount,
            $"a capped capsid let go of at the spawn nozzle's cup is attached, up to {nozzle.maxCopies} a spray (\"{nozzle.message}\")");
        var beforeSpray = new HashSet<PolioCapsid>(PolioCapsid.all);
        nozzle.SetCount(6);
        nozzle.SpawnOrStop();
        float sprayStarted = Time.realtimeSinceStartup;
        yield return null;
        while (nozzle.spraying && Time.realtimeSinceStartup - sprayStarted < 20f)
            yield return null;
        yield return Frames(3);
        var sprayed = PolioCapsid.all.Except(beforeSpray).Where(c => c != null).ToList();
        int sprayedLayouts = sprayed.Select(c => (c.layout.kinds, c.layout.turns)).Append((source.layout.kinds, source.layout.turns)).Distinct().Count();
        Check(sprayed.Count == 6 && sprayed.All(c => c.capped && c.pieces.Count == 12 && c.loops.Count > 0 && c.lods != null) && sprayedLayouts == 7,
            $"Spawn sprays {sprayed.Count} capped capsids, each a new random layout ({sprayedLayouts - 1} different, none the attached one's), each with its levels of detail (\"{nozzle.message}\")");
        Check(sprayed.All(c => Mathf.Abs(c.transform.localScale.x - source.transform.localScale.x) < 1e-4f && !c.GetComponent<MoleculeGravity>().isParked
                && (!shared || c.IsSpawned) && c.infoText.Contains($"of 6 made together")),
            $"at the attached one's size, flying off, each card saying so: \"{(sprayed.Count > 0 ? sprayed[0].infoText.Replace("\n", " / ") : "")}\"");
        Object.Destroy(nozzle.gameObject);
        foreach (var c in sprayed)
            TunnelContainer.RemoveForEveryone(c.gameObject);
        yield return Frames(2);

        movie.EmptyAssembly("test");
        yield return Frames(3);
        Check(second.All(c => c == null || !c.isActiveAndEnabled) && movie.capsidArray.Count == 0, "Original / Capped and Play again take them away");
    }
}
