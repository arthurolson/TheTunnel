using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Chiral separation movie (see <see cref="MovieDefinition.ChiralSeparation"/> and
/// <see cref="PentamerAssembly"/>) in the Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>its two kinds of pentamer (green, and plum with its magnets reversed), plain and capped, and their capsids:
/// network prefabs, coloured apart from each other and from the tubes;</item>
/// <item>in a box: Start puts in 15 of each at ×3 in a box as big as for 24, and shakes it; the assembly menu says so;</item>
/// <item>a plum pentamer where a green one's neighbour sits is pushed away and never held, a green one there is held;</item>
/// <item>12 of each put where they sit in a capsid freeze into a green capsid and a plum one, each drawn in its colour;</item>
/// <item>Capped: 15 capped of each; 12 capped plum close into a plum capsid whose tubes make loops;</item>
/// <item>once only the plum kind has closed a capsid, Add pentamer adds green ones;</item>
/// <item>the leaderboard (kept in a folder of the test's own): a run goes on it when a capsid of each kind has closed,
/// with each kind's numbers, and the menu's leaderboard opens to it; a plum capsid alone isn't a run;</item>
/// <item>a timed run from scattered pentamers in the shaken box, reported: no edge ever joins two kinds.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Chiral Separation (in Play mode); logs PASS or FAIL with the tag [Movie].
/// </summary>
static class ChiralEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    /// <summary>Seconds of movie time the timed run from scattered pentamers lasts (0 to skip it).</summary>
    public static float runSeconds = 120f;

    [MenuItem("Tunnel/Movie/Test Chiral Separation (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Movie] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Chiral Separation");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Movie] Chiral separation test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Movie] Chiral separation test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        void Note(string what) => report.AppendLine($"  note {what}");
        GameObject box = null;
        var capsidsBefore = PolioCapsid.all.ToList();
        float timeScale = Time.timeScale;
        var gravity = Physics.gravity;
        Physics.gravity = Vector3.zero; // (the app starts with gravity off)
        // (The leaderboard kept in a folder of the test's own, empty.)
        string boardFolder = AssemblyLeaderboard.folder;
        AssemblyLeaderboard.folder = System.IO.Path.Combine(Application.temporaryCachePath, "LeaderboardTest");
        if (System.IO.Directory.Exists(AssemblyLeaderboard.folder))
            System.IO.Directory.Delete(AssemblyLeaderboard.folder, true);
        AssemblyLeaderboard.Forget();
        var body = Body(Check, Note, go => box = go, shared);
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
        Time.timeScale = timeScale;
        Physics.gravity = gravity;
        AssemblyLeaderboard.folder = boardFolder;
        AssemblyLeaderboard.Forget();
        foreach (var capsid in PolioCapsid.all.Except(capsidsBefore).ToList())
            if (capsid != null)
                TunnelContainer.RemoveForEveryone(capsid.gameObject);
        if (box != null)
        {
            foreach (var p in PentamerCharges.all.ToList())
                if (p != null && p.family == PentamerAssembly.k_ChiralMolecule)
                    TunnelContainer.RemoveForEveryone(p.gameObject);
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

    static IEnumerator Fixed(int steps)
    {
        for (int i = 0; i < steps; i++)
            yield return new WaitForFixedUpdate();
    }

    static void Place(PentamerCharges p, Pose pose)
    {
        p.body.position = pose.position;
        p.body.rotation = pose.rotation;
        p.transform.SetPositionAndRotation(pose.position, pose.rotation);
        p.body.linearVelocity = Vector3.zero;
        p.body.angularVelocity = Vector3.zero;
    }

    // The 12 places of the intact capsid round a first one, walking from neighbour to neighbour.
    static List<Pose> CapsidPoses(PentamerCharges p, Pose first, float scale)
    {
        var poses = new List<Pose> { first };
        for (int i = 0; i < poses.Count && poses.Count < 40; i++)
            for (int w = 0; w < 5; w++)
            {
                var g = p.NeighbourPose(w, 0);
                var next = new Pose(poses[i].position + poses[i].rotation * (g.position * scale), poses[i].rotation * g.rotation);
                var middle = next.position + next.rotation * (p.centre * scale);
                if (poses.All(q => (q.position + q.rotation * (p.centre * scale) - middle).magnitude > 0.05f * p.width))
                    poses.Add(next);
            }
        return poses;
    }

    // The magnets' energy between two pentamers (sum of s s' / r, in 1 / ångström): below zero they pull together.
    static float Energy(PentamerCharges a, PentamerCharges b)
    {
        float e = 0f, perAngstrom = a.metersPerAngstrom;
        for (int i = 0; i < a.count; i++)
            for (int j = 0; j < b.count; j++)
                e += a.Sign(i) * b.Sign(j) / Mathf.Max(1f, (a.WorldPosition(i) - b.WorldPosition(j)).magnitude / perAngstrom);
        return e;
    }

    // Clears every edge and joint, and stills the pieces, so they can be put where the test wants them.
    static void Release(PentamerAssembly assembly, IEnumerable<PentamerCharges> pieces, string why)
    {
        assembly.ReleaseAll(why);
        foreach (var p in pieces)
            if (p != null)
            {
                foreach (var joint in p.GetComponents<Joint>())
                    Object.DestroyImmediate(joint);
                p.body.linearVelocity = p.body.angularVelocity = Vector3.zero;
            }
    }

    // Puts 12 pentamers where they sit in a capsid centred at 'at', each a little off (as magnets hold them).
    static void CloseCapsid(List<PentamerCharges> pieces, Vector3 at, int seed)
    {
        var p0 = pieces[0];
        float scale = Mathf.Abs(p0.transform.lossyScale.x);
        var poses = CapsidPoses(p0, new Pose(at - p0.capsidCentre * scale, Quaternion.identity), scale);
        Random.InitState(seed);
        for (int i = 0; i < pieces.Count && i < poses.Count; i++)
        {
            var turn = Quaternion.AngleAxis(2f, Random.onUnitSphere);
            var middle = poses[i].position + poses[i].rotation * (pieces[i].centre * scale);
            var rotation = turn * poses[i].rotation;
            Place(pieces[i], new Pose(middle - rotation * (pieces[i].centre * scale) + Random.onUnitSphere * (2f * pieces[i].metersPerAngstrom), rotation));
        }
    }

    // Puts pentamers out of the box, in a row beyond its right side, a pentamer's width and a half apart.
    static void Park(List<PentamerCharges> pieces, Transform box)
    {
        for (int i = 0; i < pieces.Count; i++)
            if (pieces[i] != null)
                Place(pieces[i], new Pose(box.position + box.right * (box.lossyScale.x + 0.3f + i * 1.5f * pieces[i].width) + box.up * 0.5f, Quaternion.identity));
    }

    // The colour a capsid's protein is drawn in (its first drawn part that isn't a tube).
    static Color ProteinColour(PolioCapsid capsid)
    {
        var renderer = capsid.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => !r.name.StartsWith("Tube ") && r.sharedMaterial != null && r.GetComponent<PentamerTubes>() == null);
        return renderer != null && renderer.sharedMaterial.HasProperty("_BaseColor") ? renderer.sharedMaterial.GetColor("_BaseColor") : Color.clear;
    }

    static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<string> Note, System.Action<GameObject> made, bool shared)
    {
        // The two kinds, as built.
        var (greenName, green, _) = ChiralBuilder.k_Kinds[0];
        var (plumName, plum, _) = ChiralBuilder.k_Kinds[1];
        var greenPlain = AssetDatabase.LoadAssetAtPath<GameObject>(ChiralBuilder.PiecePath(greenName, 0));
        var plumPlain = AssetDatabase.LoadAssetAtPath<GameObject>(ChiralBuilder.PiecePath(plumName, 0));
        var gc = greenPlain != null ? greenPlain.GetComponent<PentamerCharges>() : null;
        var pc = plumPlain != null ? plumPlain.GetComponent<PentamerCharges>() : null;
        Check(gc != null && pc != null && !gc.reversed && pc.reversed && gc.family == PentamerAssembly.k_ChiralMolecule && pc.family == gc.family,
            $"a green pentamer and a plum one with its magnets reversed ({greenPlain?.name}, {plumPlain?.name}; run Tunnel > Movie > Build Chiral Separation if missing)");
        if (gc == null || pc == null)
            yield break;
        bool opposite = gc.count == pc.count && Enumerable.Range(0, gc.count).All(i => gc.Sign(i) == -pc.Sign(i) && gc.Position(i) == pc.Position(i));
        Check(opposite, $"each plum charge sits where the green one's opposite does ({gc.count} charges, {Enumerable.Range(0, gc.count).Count(i => gc.Sign(i) > 0)} + on green)");
        var (dGreen, dPlum, apart, deuteranope) = ChiralBuilder.ColourDistances();
        Check(dGreen >= 40f && dPlum >= 40f && apart >= 40f && deuteranope >= 25f,
            $"colours: green ΔE {dGreen:0} and plum ΔE {dPlum:0} from the nearest tube colour (gold before, every loop colour after), ΔE {apart:0} apart ({deuteranope:0} with deuteranopia)");

        // In a box.
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.5f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(registry.containerBox, at, Quaternion.identity);
        made(box);
        box.transform.localScale = new Vector3(0.4f, 0.3f, 0.3f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        var movie = container.movie;
        var assembly = box.GetComponents<PentamerAssembly>().FirstOrDefault(a => a.molecule == PentamerAssembly.k_ChiralMolecule);
        Check(assembly != null && assembly.twoKinds && assembly.cappedPrefabs.Count == 10 && assembly.reversedCappedPrefabs.Count == 10
            && assembly.capsidPrefab != null && assembly.reversedCapsidPrefab != null,
            $"the box carries the Chiral separation movie: 1 + 10 pentamers and a capsid of each kind");
        if (assembly == null || !assembly.twoKinds)
            yield break;
        var lists = AssetDatabase.FindAssets("t:NetworkPrefabsList").Select(g => AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(g))).ToList();
        var prefabs = assembly.cappedPrefabs.Concat(assembly.reversedCappedPrefabs)
            .Append(assembly.pentamerPrefab).Append(assembly.reversedPentamerPrefab).Append(assembly.capsidPrefab).Append(assembly.reversedCapsidPrefab).ToList();
        int listed = prefabs.Count(p => lists.Any(l => l.PrefabList.Any(n => n.Prefab == p)));
        var ids = prefabs.Select(p => new SerializedObject(p.GetComponent<Unity.Netcode.NetworkObject>()).FindProperty("GlobalObjectIdHash").uintValue).Distinct().Count();
        Check(listed == 24 && ids == 24, $"they are network prefabs ({listed} of 24 listed, {ids} distinct network ids)");

        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.ChiralSeparation);
        movie.SetBindingTime(15f);
        yield return Fixed(3);
        Check(assembly.active && movie.title == "Chiral separation", $"chosen on the movie menu: {movie.title} (\"{movie.message}\")");
        movie.StartMovie();
        yield return Fixed(5);
        var pieces = assembly.inside.ToList();
        int plumCount = pieces.Count(p => p.reversed);
        Check(movie.isPlaying && pieces.Count == 30 && plumCount == 15, $"Start in an empty box: {pieces.Count} pentamers, {pieces.Count - plumCount} green and {plumCount} plum (\"{movie.message}\")");
        Check(container.motion == TunnelContainer.Motion.Ballistic, $"and shakes it: {container.motion} motion");
        var size = box.transform.lossyScale;
        if (pieces.Count < 30)
            yield break;
        var g0 = pieces.First(p => !p.reversed);
        float roomFor24 = Mathf.Max(0.12f * 3f, 3.75f * g0.width) * Mathf.Pow(2f, 1f / 3f);
        Check(Mathf.Abs(size.x - roomFor24) < 0.01f && Mathf.Abs(size.y - roomFor24) < 0.01f && Mathf.Abs(size.z - roomFor24) < 0.01f,
            $"the box is {size.x * 100f:0} × {size.y * 100f:0} × {size.z * 100f:0} cm, as big as for 24 ({roomFor24 * 100f:0} cm)");
        Check(Mathf.Abs(g0.width - 3f * 0.15f * gc.widthAngstroms * MoleculeToyGeometry.k_UnitsPerAngstrom) < 0.005f,
            $"at ×3 a pentamer is {g0.width * 100f:0.0} cm across (×5 would be {5f / 3f * g0.width * 100f:0.0})");
        var greenDrawn = g0.GetComponentsInChildren<MeshRenderer>().First(r => !r.name.StartsWith("Tube ") && r.transform.parent?.name != "Charges");
        var plumDrawn = pieces.First(p => p.reversed).GetComponentsInChildren<MeshRenderer>().First(r => !r.name.StartsWith("Tube ") && r.transform.parent?.name != "Charges");
        Check(Near(greenDrawn.sharedMaterial.GetColor("_BaseColor"), green) && Near(plumDrawn.sharedMaterial.GetColor("_BaseColor"), plum),
            "the green ones are drawn green and the plum ones plum");
        var plusPeg = pieces.First(p => p.reversed).transform.Find("Charges")?.GetComponentsInChildren<MeshRenderer>(true)
            .Select((r, i) => (r, i)).FirstOrDefault(x => x.r.name.StartsWith("+"));
        Check(plusPeg != null && plusPeg.Value.r.sharedMaterial.name.Contains("Plus") && pc.Sign(int.Parse(plusPeg.Value.r.name.Substring(2))) > 0,
            "a plum pentamer's red + pegs stand where its reversed + charges are");
        yield return null;
        yield return null;
        var menu = movie.panel != null ? movie.panel.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Assembly Menu") : null;
        string menuText = string.Join(" | ", menu != null ? menu.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).Where(t => t.Length > 0) : new string[0]);
        Check(menu != null && menu.gameObject.activeInHierarchy && menuText.Contains("Chiral separation") && menuText.Contains("15 green + 15 plum"),
            $"the assembly menu shows Chiral separation and both kinds: \"{menuText}\"");
        movie.AddAssemblyPiece();
        yield return Fixed(3);
        var added = assembly.inside.Except(pieces).ToList();
        Check(added.Count == 1, $"Add pentamer puts one more in ({added.FirstOrDefault()?.name}: \"{movie.message}\")");
        foreach (var extra in added)
            TunnelContainer.RemoveForEveryone(extra.gameObject);
        yield return Fixed(2);

        // Two kinds side by side: a plum one where a green one's neighbour sits is pushed away; a green one is held.
        assembly.SetFreezeClosed(false);
        container.SetTemperature(0f);
        var greens = pieces.Where(p => !p.reversed).ToList();
        var plums = pieces.Where(p => p.reversed).ToList();
        Release(assembly, pieces, "test: placing two kinds side by side");
        var centre = box.transform.position;
        // Everyone out of the box for now, side by side beyond it (out of the movie until put back in).
        float scale = Mathf.Abs(g0.transform.lossyScale.x);
        Park(pieces, box.transform);
        var a = greens[0];
        Place(a, new Pose(centre - a.capsidCentre * scale, Quaternion.identity));
        var neighbour = PentamerAssembly.Target(a, 0);
        var b = plums[0];
        Place(b, new Pose(neighbour.position + (neighbour.rotation * b.centre * scale + neighbour.position - a.worldCentre).normalized * (4f * b.metersPerAngstrom), neighbour.rotation));
        Physics.SyncTransforms();
        float eMixed = Energy(a, b);
        float before = (b.worldCentre - a.worldCentre).magnitude;
        for (int i = 0; i < 40; i++)
            yield return new WaitForFixedUpdate();
        bool mixedBond = Enumerable.Range(0, assembly.bondCount).Any(i => assembly.Bond(i).Joins(a.key, b.key));
        float after = (b.worldCentre - a.worldCentre).magnitude;
        Check(eMixed > 0f && !mixedBond && after > before,
            $"a plum pentamer where a green one's neighbour sits: magnets' energy {eMixed:+0.00;-0.00} (pushed apart), no edge, pushed from {before * 100f:0.0} to {after * 100f:0.0} cm");
        Park(new List<PentamerCharges> { b }, box.transform);
        // (The plum one pushed the green one too: back in its place, still.)
        Place(a, new Pose(centre - a.capsidCentre * scale, Quaternion.identity));
        Physics.SyncTransforms();
        neighbour = PentamerAssembly.Target(a, 0);
        var c = greens[1];
        Place(c, new Pose(neighbour.position + (neighbour.rotation * c.centre * scale + neighbour.position - a.worldCentre).normalized * (4f * c.metersPerAngstrom), neighbour.rotation));
        Physics.SyncTransforms();
        float eSame = Energy(a, c);
        float waited = Time.realtimeSinceStartup;
        while (!Enumerable.Range(0, assembly.bondCount).Any(i => assembly.Bond(i).Joins(a.key, c.key)) && Time.realtimeSinceStartup - waited < 3f)
            yield return new WaitForFixedUpdate();
        bool sameBond = Enumerable.Range(0, assembly.bondCount).Any(i => assembly.Bond(i).Joins(a.key, c.key));
        Check(eSame < 0f && sameBond, $"a green one there instead: magnets' energy {eSame:+0.00;-0.00} (pulled together), and held");

        // 12 of each where they sit in a capsid: a green capsid and a plum one, each drawn in its colour.
        assembly.SetFreezeClosed(true);
        Release(assembly, pieces, "test: closing a capsid of each kind");
        float apartBy = 0.22f * size.x;
        // (The three of each a capsid doesn't need wait beyond the box.)
        Park(greens.Skip(PentamerAssembly.k_Count).Concat(plums.Skip(PentamerAssembly.k_Count)).ToList(), box.transform);
        CloseCapsid(greens.Take(PentamerAssembly.k_Count).ToList(), centre - box.transform.right * apartBy, 3);
        CloseCapsid(plums.Take(PentamerAssembly.k_Count).ToList(), centre + box.transform.right * apartBy, 5);
        Physics.SyncTransforms();
        int frozenBefore = assembly.frozen;
        waited = Time.realtimeSinceStartup;
        while (assembly.frozen < frozenBefore + 2 && Time.realtimeSinceStartup - waited < 6f)
            yield return new WaitForFixedUpdate();
        yield return Fixed(3);
        var capsids = PolioCapsid.all.Where(k => k != null && container.Contains(k.transform.position)).ToList();
        var greenCapsid = capsids.FirstOrDefault(k => k.title == "Green poliovirus capsid");
        var plumCapsid = capsids.FirstOrDefault(k => k.title == "Plum poliovirus capsid");
        Check(assembly.frozen == frozenBefore + 2 && greenCapsid != null && plumCapsid != null && assembly.inside.Count == 0,
            $"12 green and 12 plum put where they sit in a capsid freeze into a green capsid and a plum one ({string.Join(", ", capsids.Select(k => k.title))}): \"{movie.message}\"");
        if (greenCapsid != null && plumCapsid != null)
            Check(Near(ProteinColour(greenCapsid), green) && Near(ProteinColour(plumCapsid), plum),
                $"each capsid is drawn in its kind's colour (#{ColorUtility.ToHtmlStringRGB(ProteinColour(greenCapsid))}, #{ColorUtility.ToHtmlStringRGB(ProteinColour(plumCapsid))})");
        Note($"status: \"{assembly.status}\"; {assembly.SortedNote()}");

        // The leaderboard: with a capsid of each kind closed, the run is on it with both kinds' numbers, and the menu's
        // leaderboard has opened to it.
        yield return null;
        yield return null;
        var board = assembly.board;
        var run = board.runs.FirstOrDefault(r => r.id == board.latest);
        Check(run != null && !run.capped && board.runs.Count == 1 && run.capsids.Count == 2 && run.capsids[0].kind == "green" && run.capsids[1].kind == "plum"
                && Mathf.Approximately(run.seconds, Mathf.Max(run.capsids[0].seconds, run.capsids[1].seconds)),
            $"both kinds closed: the run is on the Original leaderboard ({(run != null ? $"{run.name}, {run.seconds:0.0} s; {string.Join("; ", run.capsids.Select(k => $"{k.kind} {k.seconds:0.0} s"))}" : "none")}): \"{movie.message}\"");
        Check(System.IO.File.Exists(System.IO.Path.Combine(AssemblyLeaderboard.folder, "chiral-separation.json")), "and kept in its file");
        var boardRow = movie.panel != null ? movie.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "Leaderboard Row") : null;
        var boardBody = boardRow != null ? boardRow.transform.parent.Find("Body") : null;
        string boardText = boardBody != null ? boardBody.GetComponentInChildren<TMPro.TMP_Text>(true).text : "";
        string boardHeader = boardRow != null ? boardRow.GetComponentInChildren<TMPro.TMP_Text>(true).text : "";
        Check(boardRow != null && boardRow.gameObject.activeInHierarchy && boardBody.gameObject.activeSelf && boardHeader.Contains("best") && boardText.Contains("green") && boardText.Contains("plum"),
            $"the menu's leaderboard opened to it: \"{boardHeader}\" / \"{boardText}\"");

        // Capped: 15 capped of each kind; 12 capped plum close into a plum capsid whose tubes make loops.
        assembly.SetCapped(true);
        yield return Fixed(2);
        container.SetTemperature(0f);
        movie.StartMovie();
        yield return Fixed(5);
        container.SetTemperature(0f);
        pieces = assembly.inside.ToList();
        plums = pieces.Where(p => p.reversed).ToList();
        int cappedKinds = plums.Select(p => p.kind).Distinct().Count();
        Check(pieces.Count == 30 && plums.Count == 15 && pieces.All(p => p.kind > 0 && p.GetComponent<PentamerTubes>() != null) && cappedKinds == 10,
            $"Capped: Start puts in {pieces.Count} capped pentamers, {plums.Count} plum ({cappedKinds} patterns among them) (\"{movie.message}\")");
        if (plums.Count == 15)
        {
            Release(assembly, pieces, "test: closing a capped plum capsid");
            Park(pieces.Where(p => !p.reversed).Concat(plums.Skip(PentamerAssembly.k_Count)).ToList(), box.transform);
            CloseCapsid(plums.Take(PentamerAssembly.k_Count).ToList(), centre, 9);
            Physics.SyncTransforms();
            frozenBefore = assembly.frozen;
            waited = Time.realtimeSinceStartup;
            while (assembly.frozen == frozenBefore && Time.realtimeSinceStartup - waited < 5f)
                yield return new WaitForFixedUpdate();
            yield return Fixed(3);
            var capsid = assembly.lastCapsid;
            Check(capsid != null && capsid.title == "Plum poliovirus capsid" && capsid.hasTubes && capsid.loops.Count > 0 && Near(ProteinColour(capsid), plum),
                $"12 capped plum pentamers close into a plum capsid whose tubes make {capsid?.loopsNote}");
            Check(AssemblyLeaderboard.Ranked(assembly.board, true).Count == 0 && movie.message.Contains("When a green capsid closes too"),
                $"a plum capsid alone isn't a run: no Capped runs on the board (\"{movie.message}\")");

            // Only the plum kind has assembled: Add pentamer adds green ones (the old rule, fewer in the box, would alternate).
            var before3 = PentamerCharges.all.Where(p => p != null).ToList();
            for (int i = 0; i < 3; i++)
            {
                movie.AddAssemblyPiece();
                yield return Fixed(2);
            }
            var extras = PentamerCharges.all.Where(p => p != null && !before3.Contains(p)).ToList();
            Check(assembly.frozenKinds == (0, 1) && extras.Count == 3 && extras.All(p => !p.reversed),
                $"with only a plum capsid closed ({assembly.frozenKinds.usual} green, {assembly.frozenKinds.reversed} plum), Add pentamer three times adds {extras.Count(p => !p.reversed)} green and {extras.Count(p => p.reversed)} plum (\"{movie.message}\")");
        }

        // A timed run from scattered pentamers, shaken: reported, and no edge may ever join two kinds.
        if (ChiralEditorTests.runSeconds <= 0f)
            yield break;
        assembly.SetCapped(false);
        yield return Fixed(2);
        container.SetTemperature(TunnelContainer.k_RoomTemperature);
        movie.StartMovie();
        yield return Fixed(5);
        pieces = assembly.inside.ToList();
        Time.timeScale = 4f;
        int mixed = 0, largest = 0;
        float until = assembly.clock + runSeconds, started = Time.realtimeSinceStartup;
        while (assembly.clock < until && Time.realtimeSinceStartup - started < runSeconds)
        {
            for (int i = 0; i < assembly.bondCount; i++)
            {
                var bond = assembly.Bond(i);
                var x = PentamerCharges.Find(bond.a);
                var y = PentamerCharges.Find(bond.b);
                if (x != null && y != null && x.reversed != y.reversed)
                    mixed++;
            }
            largest = Mathf.Max(largest, assembly.Largest().pentamers);
            yield return new WaitForFixedUpdate();
        }
        Time.timeScale = 1f;
        Check(mixed == 0, $"in {assembly.clock:0} s of movie time from {pieces.Count} scattered pentamers no edge ever joined a green one to a plum one ({mixed} seen)");
        Note($"that run: {assembly.formed} edges formed, {assembly.knockedApart} knocked apart, largest piece {largest}, {assembly.frozen} capsids frozen; \"{assembly.status}\"");
    }
}
