using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the HK97 assembly movie (see <see cref="PentamerAssembly"/> and <see cref="HK97Builder"/>) in the Editor, not
/// connected or with this Editor hosting: the HK97 pentamer (a penton and five hexons in two colours, 10 charges on its
/// five zigzag sides, colliders following them); the tube patterns chosen at Start (the penton's 10 once each and two
/// different ones again, every one of the hexon's 28 twice and four different ones a third time, each turned at random);
/// then in a box beside Poliovirus assembly: choosing the movie and Start puts 12 pentamers in at ×3 and grows the box;
/// the assembly menu says HK97; Add pentamer; 12 put where they sit in the capsid have + facing − on every side, make
/// 30 edges and close; Capped: 12 capped pentamers with the chosen patterns close and freeze into one capsid whose tubes
/// all join, end to end across every capsomer edge, into closed loops, with a sphere collider, scaled with two hands, its
/// panel and its Only the tubes check box; its tubes' room and round turns, its plates' bevels; Original, and a plain
/// capsid's card without the box; a sphere in place of the box, filled with 12. Runs from Tunnel > Movie > Test HK97 Assembly (in Play mode); logs PASS or FAIL with the tag [Movie].
/// </summary>
static class HK97EditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test HK97 Assembly (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Movie] enter Play mode in SampleScene first, then run Tunnel > Movie > Test HK97 Assembly");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Movie] HK97 assembly test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Movie] HK97 assembly test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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
        var gravity = Physics.gravity;
        Physics.gravity = Vector3.zero;
        var body = Body(Check, Note, go => box = go);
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
        foreach (var capsid in PolioCapsid.all.Except(capsidsBefore).ToList())
            if (capsid != null)
                TunnelContainer.RemoveForEveryone(capsid.gameObject);
        if (box != null)
        {
            foreach (var assembly in box.GetComponents<PentamerAssembly>())
                foreach (var p in assembly.inside.ToList())
                    if (p != null)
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

    // The 12 places of the intact capsid, walking from one pentamer to its neighbours across every side.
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

    static void Place(PentamerCharges p, Pose pose)
    {
        p.body.position = pose.position;
        p.body.rotation = pose.rotation;
        p.transform.SetPositionAndRotation(pose.position, pose.rotation);
        p.body.linearVelocity = Vector3.zero;
        p.body.angularVelocity = Vector3.zero;
    }

    static IEnumerator Fixed(int steps)
    {
        for (int i = 0; i < steps; i++)
            yield return new WaitForFixedUpdate();
    }

    // A tube's direction at its + end (first ring to second) or its − end (last ring but one to last), in its frame.
    static Vector3 End(Mesh tube, bool plusEnd, int sides)
    {
        var v = tube.vertices;
        int row = sides + 1, rings = 0;
        var uv = tube.uv;
        while ((rings + 1) * row <= v.Length && uv[rings * row].y == 0f && (rings == 0 || uv[rings * row].x > uv[(rings - 1) * row].x))
            rings++;
        Vector3 Ring(int i) => Enumerable.Range(0, row - 1).Aggregate(Vector3.zero, (s, j) => s + v[i * row + j]) / (row - 1);
        return plusEnd ? Ring(1) - Ring(0) : Ring(rings - 1) - Ring(rings - 2);
    }

    /// <summary>
    /// The patterns Start chooses, many times over: the penton's 10 patterns once each and two different ones again;
    /// the hexon's 28 twice each and four different ones a third time; their turns spread over all six.
    /// </summary>
    static void Patterns(System.Action<bool, string> Check)
    {
        int draws = 200, pentonOk = 0, hexonOk = 0;
        var turns = new int[6];
        var extraPenton = new int[10];
        var extraHexon = new int[28];
        var seen = new HashSet<string>();
        for (int d = 0; d < draws; d++)
        {
            var values = CapsomerTubes.ChooseStartPatterns(PentamerAssembly.k_Count);
            seen.Add(string.Join(",", values));
            var pentons = values.Select(CapsomerTubes.PentonPattern).ToList();
            var pentonCounts = pentons.GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count());
            if (values.Length == 12 && pentonCounts.Count == 10 && pentonCounts.Keys.All(k => k >= 0 && k < 10) && pentonCounts.Values.Count(c => c == 2) == 2 && pentonCounts.Values.All(c => c <= 2))
                pentonOk++;
            foreach (var pair in pentonCounts.Where(p => p.Value == 2))
                extraPenton[pair.Key]++;
            var hexons = values.SelectMany(v => Enumerable.Range(0, 5).Select(k => CapsomerTubes.HexonPattern(v, k))).ToList();
            foreach (var (_, turn) in hexons)
                turns[Mathf.Clamp(turn, 0, 5)]++;
            var hexonCounts = hexons.GroupBy(h => h.pattern).ToDictionary(g => g.Key, g => g.Count());
            if (hexons.Count == 60 && hexonCounts.Count == 28 && hexonCounts.Keys.All(k => k >= 0 && k < 28) && hexonCounts.Values.All(c => c == 2 || c == 3) && hexonCounts.Values.Count(c => c == 3) == 4)
                hexonOk++;
            foreach (var pair in hexonCounts.Where(p => p.Value == 3))
                extraHexon[pair.Key]++;
        }
        Check(pentonOk == draws, $"over {draws} Starts the 12 pentons have every one of the 10 patterns and two different ones again each time ({pentonOk} of {draws}); " +
            $"the doubled ones spread over all 10 ({string.Join(" ", extraPenton)})");
        Check(hexonOk == draws, $"and the 60 hexons every one of the 28 patterns twice and four different ones a third time ({hexonOk} of {draws}); " +
            $"the third copies spread over all 28 ({extraHexon.Count(c => c > 0)} of 28 chosen at least once)");
        Check(turns.All(t => t > draws * 60 / 6 * 0.8f) && seen.Count == draws && extraPenton.All(c => c > 0) && extraHexon.All(c => c > 0),
            $"each hexon pattern turned at random ({string.Join(" ", turns)} of each turn); every Start different ({seen.Count} of {draws})");
        Check(CapsomerTubes.hexagonPatterns.Count == 28 && CapsomerTubes.Matchings(12).Count == 132 && CapsomerTubes.Matchings(10).Count == 42,
            $"a hexon's 12 ends can be joined without crossing in 132 ways, {CapsomerTubes.hexagonPatterns.Count} patterns up to turning; a penton's 10 in 42");
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<string> Note, System.Action<GameObject> made)
    {
        // The pentamer and its capped copy.
        var plainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HK97Builder.k_PlainPath);
        var cappedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HK97Builder.k_CappedPath);
        var capsidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HK97Builder.k_CapsidPath);
        var charges = plainPrefab != null ? plainPrefab.GetComponent<PentamerCharges>() : null;
        Check(charges != null && charges.count == 10 && charges.family == PentamerAssembly.k_HK97Molecule,
            $"the HK97 pentamer has {charges?.count} charges, for the {charges?.family} movie");
        if (charges == null || cappedPrefab == null || capsidPrefab == null)
            yield break;
        int plus = Enumerable.Range(0, charges.count).Count(i => charges.Sign(i) > 0);
        int sides = Enumerable.Range(0, charges.count).Select(charges.Wall).Distinct().Count();
        Check(plus == 5 && sides == 5, $"{plus} + and {charges.count - plus} −, one of each on each of its {sides} sides; {charges.widthAngstroms:0} Å across");
        var renderers = plainPrefab.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh != null && !r.name.StartsWith("Charge")).ToList();
        Color Colour(Renderer r) => r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : r.sharedMaterial.color;
        var colours = renderers.Select(Colour).Distinct().ToList();
        Check(renderers.Count == 2 && colours.Count == 2 && renderers.All(r => r.GetComponent<MeshFilter>().sharedMesh.lodCount > 1),
            $"drawn as its penton and its hexons in two colours ({string.Join(", ", renderers.Select(r => $"{r.name} #{ColorUtility.ToHtmlStringRGB(Colour(r))} {r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3:N0} triangles, {r.GetComponent<MeshFilter>().sharedMesh.lodCount} detail levels"))})");
        var tints = plainPrefab.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.AffordanceSystem.Rendering.MaterialPropertyBlockHelper>(true)
            .Select(h => new SerializedObject(h).FindProperty("m_Renderer").objectReferenceValue).ToList();
        Check(renderers.All(r => tints.Contains(r)), $"both tint when hovered ({tints.Count} tints)");
        var colliders = plainPrefab.GetComponentsInChildren<MeshCollider>(true).Where(c => !c.isTrigger).ToList();
        var grab = plainPrefab.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        Check(colliders.Count == 7 && colliders.All(c => c.convex && c.sharedMesh != null) && grab != null && colliders.All(c => grab.colliders.Contains(c)),
            $"its colliders follow its zigzag sides: {colliders.Count} convex hulls (a capsomer each, and the keel), all grabbable");
        var tubes = cappedPrefab.GetComponent<CapsomerTubes>();
        var cappedCharges = cappedPrefab.GetComponent<PentamerCharges>();
        Check(tubes != null && cappedCharges != null && cappedCharges.kind == 1 && cappedCharges.family == charges.family && cappedCharges.count == 10,
            $"the capped pentamer chooses its tubes when it is made, and has the plain one's charges");
        Patterns(Check);
        var lists = AssetDatabase.FindAssets("t:NetworkPrefabsList").Select(g => AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(g))).ToList();
        int listed = new[] { plainPrefab, cappedPrefab, capsidPrefab }.Count(p => lists.Any(l => l.PrefabList.Any(n => n.Prefab == p)));
        var ids = new[] { plainPrefab, cappedPrefab, capsidPrefab }.Select(p => new SerializedObject(p.GetComponent<Unity.Netcode.NetworkObject>()).FindProperty("GlobalObjectIdHash").uintValue).Distinct().Count();
        Check(listed == 3 && ids == 3, $"the pentamer, the capped one and the capsid are network prefabs ({listed} of 3 listed, {ids} network ids)");

        // In a box.
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 2f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(registry.containerBox, at, Quaternion.identity);
        made(box);
        box.transform.localScale = new Vector3(0.4f, 0.3f, 0.3f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        var movie = container.movie;
        var assemblies = box.GetComponents<PentamerAssembly>();
        var assembly = assemblies.FirstOrDefault(a => a.molecule == PentamerAssembly.k_HK97Molecule);
        var polio = assemblies.FirstOrDefault(a => a.molecule == PentamerAssembly.k_Molecule);
        Check(assembly != null && polio != null && !assembly.active, $"the box carries the HK97 assembly movie beside Poliovirus assembly ({assemblies.Length} assembly movies)");
        if (assembly == null)
            yield break;
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.HK97Assembly);
        movie.SetSiteDiameter(PentamerCharges.k_DefaultChargeSize);
        yield return Fixed(3);
        Check(assembly.active && !polio.active && movie.title == "HK97 assembly" && movie.activeAssembly == assembly,
            $"chosen on the movie menu: {movie.title} (\"{movie.message}\")");
        assembly.SetCapped(false);
        yield return Fixed(2);
        movie.StartMovie();
        yield return Fixed(5);
        var pieces = assembly.inside.ToList();
        Check(movie.isPlaying && pieces.Count == PentamerAssembly.k_Count && pieces.All(p => p.family == PentamerAssembly.k_HK97Molecule && p.kind == 0) && polio.inside.Count == 0,
            $"Start in an empty box: {pieces.Count} HK97 pentamers, {movie.state} (\"{movie.message}\")");
        var size = box.transform.lossyScale;
        if (pieces.Count < 2)
            yield break;
        var p0 = pieces[0];
        float expected = 3f * 0.15f * charges.widthAngstroms * MoleculeToyGeometry.k_UnitsPerAngstrom;
        Check(Mathf.Abs(p0.width - expected) < 0.005f && Mathf.Min(size.x, Mathf.Min(size.y, size.z)) >= 3.5f * p0.width,
            $"at ×3 a pentamer is {p0.width * 100f:0.0} cm across; the box grew to {size.x * 100f:0} × {size.y * 100f:0} × {size.z * 100f:0} cm");
        Check(container.motion == TunnelContainer.Motion.Ballistic, $"and shakes it: {container.motion} motion");
        yield return null;
        yield return null;
        var menu = movie.panel != null ? movie.panel.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Assembly Menu") : null;
        var menuText = menu != null ? string.Join(" | ", menu.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).Where(t => t.Length > 0)) : "";
        Check(menu != null && menu.gameObject.activeInHierarchy && menuText.Contains("HK97 assembly") && menuText.Contains($"({0.1f * charges.widthAngstroms:0} Å)"),
            $"the assembly menu shows beside the container: \"{menuText}\"");
        int before = assembly.inside.Count;
        movie.AddAssemblyPiece();
        yield return Fixed(3);
        var added = assembly.inside.Except(pieces).ToList();
        Check(assembly.inside.Count == before + 1 && added.All(p => p.family == PentamerAssembly.k_HK97Molecule), $"Add pentamer puts one more in: {assembly.inside.Count} (\"{movie.message}\")");
        foreach (var extra in added)
            TunnelContainer.RemoveForEveryone(extra.gameObject);
        yield return Fixed(2);

        // + faces − across every side of the intact capsid; it closes into 12 and 30 edges.
        assembly.SetFreezeClosed(false);
        float scale = Mathf.Abs(p0.transform.lossyScale.x);
        var poses = CapsidPoses(p0, new Pose(box.transform.position - p0.capsidCentre * scale, Quaternion.identity), scale);
        Check(poses.Count == PentamerAssembly.k_Count, $"walking from neighbour to neighbour the capsid closes into {poses.Count} places");
        container.SetTemperature(0f);
        assembly.ReleaseAll("test: placing the 12 in the capsid");
        foreach (var p in pieces)
            foreach (var joint in p.GetComponents<Joint>())
                Object.DestroyImmediate(joint);
        for (int i = 0; i < pieces.Count && i < poses.Count; i++)
            Place(pieces[i], poses[i]);
        Physics.SyncTransforms();
        float worstFacing = 0f;
        int likeOnLike = 0;
        foreach (var p in pieces)
            for (int i = 0; i < p.count; i++)
            {
                var me = p.WorldPosition(i);
                var nearest = pieces.Where(q => q != p).SelectMany(q => Enumerable.Range(0, q.count).Select(j => (q, j))).OrderBy(x => (x.q.WorldPosition(x.j) - me).sqrMagnitude).First();
                worstFacing = Mathf.Max(worstFacing, (nearest.q.WorldPosition(nearest.j) - me).magnitude / p.metersPerAngstrom);
                if (nearest.q.Sign(nearest.j) == p.Sign(i))
                    likeOnLike++;
            }
        Check(likeOnLike == 0 && worstFacing < 1f, $"every one of the 120 charges sits on an opposite one of its neighbour (at most {worstFacing:0.00} Å apart; {likeOnLike} like on like)");
        float deepest = 0f;
        int overlapping = 0;
        var pieceColliders = pieces.Select(p => p.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray()).ToList();
        for (int i = 0; i < pieces.Count; i++)
            for (int j = i + 1; j < pieces.Count; j++)
                foreach (var ci in pieceColliders[i])
                    foreach (var cj in pieceColliders[j])
                        if (Physics.ComputePenetration(ci, ci.transform.position, ci.transform.rotation, cj, cj.transform.position, cj.transform.rotation, out _, out float depth))
                        {
                            overlapping++;
                            deepest = Mathf.Max(deepest, depth);
                        }
        Note($"put in place: {overlapping} collider pairs overlap (deepest {deepest * 1000f:0.0} mm)");
        yield return Fixed(3);
        Check(assembly.bondCount == PentamerAssembly.k_CapsidEdges && assembly.closed,
            $"12 HK97 pentamers put where they sit in the capsid: {assembly.bondCount} edges, {assembly.status}");
        movie.PlayAgain();
        yield return Fixed(2);
        float waited = Time.realtimeSinceStartup;
        while (!movie.isPlaying && Time.realtimeSinceStartup - waited < 15f)
            yield return null;
        yield return Fixed(3);
        Check(assembly.bondCount == 0 && assembly.inside.Count == 12, $"Play again lets every edge go and plays again with {assembly.inside.Count}");

        // Capped: the chosen patterns, frozen into one capsid whose tubes all join into closed loops.
        assembly.SetFreezeClosed(true);
        assembly.SetCapped(true);
        yield return Fixed(2);
        Check(assembly.capped && assembly.chosenTubes && movie.state == TunnelMovie.State.Ready, $"Capped: ready (\"{movie.message}\")");
        movie.StartMovie();
        yield return Fixed(5);
        container.SetTemperature(0f);
        pieces = assembly.inside.ToList();
        var values = pieces.Select(p => p.GetComponent<CapsomerTubes>()?.pattern ?? 0UL).ToList();
        var pentons = values.Select(CapsomerTubes.PentonPattern).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var hexons = values.SelectMany(v => Enumerable.Range(0, 5).Select(k => CapsomerTubes.HexonPattern(v, k).pattern)).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        int drawnTubes = pieces.Sum(p => p.GetComponent<PentamerTubes>()?.count ?? 0);
        Check(pieces.Count == 12 && pieces.All(p => p.kind == 1) && pentons.Count == 10 && pentons.Values.Count(c => c == 2) == 2 && !pentons.ContainsKey(-1)
            && hexons.Count == 28 && hexons.Values.Count(c => c == 3) == 4 && hexons.Values.All(c => c >= 2) && drawnTubes == 12 * 35,
            $"Start puts in {pieces.Count} capped pentamers: penton patterns {string.Join(" ", Enumerable.Range(0, 10).Select(k => pentons.TryGetValue(k, out int c) ? c : 0))}; " +
            $"hexon patterns {hexons.Count} of 28, {hexons.Values.Count(c => c == 3)} three times; {drawnTubes} tubes drawn (\"{movie.message}\")");
        if (shared)
        {
            var spawned = pieces.Select(p => p.GetComponent<CapsomerTubes>()).Where(t => t != null && t.IsSpawned).ToList();
            Check(spawned.Count == 12, $"each pentamer's pattern is shared with everyone ({spawned.Count} of 12 spawned with theirs)");
        }
        movie.AddAssemblyPiece();
        yield return Fixed(3);
        added = assembly.inside.Except(pieces).ToList();
        var addedPattern = added.FirstOrDefault()?.GetComponent<CapsomerTubes>()?.pattern ?? 0UL;
        Check(added.Count == 1 && added[0].kind == 1 && CapsomerTubes.PentonPattern(addedPattern) >= 0 && (added[0].GetComponent<PentamerTubes>()?.count ?? 0) == 35,
            $"Add pentamer adds a capped one with tubes ({CapsomerTubes.Describe(addedPattern)})");
        foreach (var extra in added)
            TunnelContainer.RemoveForEveryone(extra.gameObject);
        if (pieces.Count < 12)
            yield break;

        // Put where they sit in the capsid, a little off as magnets hold them: freezing puts each exactly in its place.
        p0 = pieces[0];
        scale = Mathf.Abs(p0.transform.lossyScale.x);
        poses = CapsidPoses(p0, new Pose(box.transform.position - p0.capsidCentre * scale, Quaternion.identity), scale);
        Random.InitState(11);
        for (int i = 0; i < pieces.Count && i < poses.Count; i++)
        {
            var turn = Quaternion.AngleAxis(2f, Random.onUnitSphere);
            var middle = poses[i].position + poses[i].rotation * (pieces[i].centre * scale);
            var rotation = turn * poses[i].rotation;
            Place(pieces[i], new Pose(middle - rotation * (pieces[i].centre * scale) + Random.onUnitSphere * (2f * pieces[i].metersPerAngstrom), rotation));
        }
        Physics.SyncTransforms();
        int frozenBefore = assembly.frozen;
        float waitedFor = Time.realtimeSinceStartup;
        while (assembly.frozen == frozenBefore && Time.realtimeSinceStartup - waitedFor < 5f)
            yield return new WaitForFixedUpdate();
        yield return Fixed(3);
        var capsid = assembly.lastCapsid;
        if (capsid == null)
        {
            float worst = 0f;
            int pairsOver = 0;
            var cappedColliders = pieces.Where(p => p != null).Select(p => p.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray()).ToList();
            for (int i = 0; i < cappedColliders.Count; i++)
                for (int j = i + 1; j < cappedColliders.Count; j++)
                    foreach (var ci in cappedColliders[i])
                        foreach (var cj in cappedColliders[j])
                            if (Physics.ComputePenetration(ci, ci.transform.position, ci.transform.rotation, cj, cj.transform.position, cj.transform.rotation, out _, out float d))
                            {
                                pairsOver++;
                                worst = Mathf.Max(worst, d);
                            }
            Note($"not frozen: {assembly.bondCount} edges, {assembly.status}; {pairsOver} collider pairs overlap (deepest {worst * 1000f:0.0} mm)");
        }
        Check(assembly.frozen == frozenBefore + 1 && capsid != null && capsid.pieces.Count == 12 && pieces.All(p => p == null) && assembly.inside.Count == 0,
            $"12 capped HK97 pentamers put where they sit close and are frozen into one molecule ({capsid?.pieces.Count} drawn): \"{movie.message}\"");
        if (capsid == null)
            yield break;
        var kept = Enumerable.Range(0, 12).Select(k => capsid.tubes.Get(k)).ToList();
        Check(kept.OrderBy(v => v).SequenceEqual(values.OrderBy(v => v)), $"it keeps the 12 pentamers' patterns{(shared ? ", shared with everyone" : "")}");
        var capsidNetwork = capsid.GetComponent<Unity.Netcode.NetworkObject>();
        Check(capsidNetwork != null && capsidNetwork.IsSpawned == shared, $"it is {(shared ? $"made for everyone (network object {capsidNetwork?.NetworkObjectId})" : "made here (not connected)")}");

        // Its loops: every one of the 420 tubes in one, each tube's − end where the next one's + end is, going on the same way.
        var loops = capsid.Loops();
        var pieceTubes = capsid.pieces.Select(p => p.GetComponent<PentamerTubes>()).ToList();
        float worstGap = 0f, worstTurn = 0f;
        float perAngstrom = Mathf.Abs(capsid.pieces[0].lossyScale.x) * MoleculeToyGeometry.k_UnitsPerAngstrom;
        var used = new HashSet<(int, int)>();
        foreach (var loop in loops)
            for (int k = 0; k < loop.Count; k++)
            {
                var (p, t) = loop[k];
                var (q, u) = loop[(k + 1) % loop.Count];
                used.Add((q, u));
                var end = pieceTubes[p].transform.TransformPoint(pieceTubes[p].MinusEnd(t));
                var start = pieceTubes[q].transform.TransformPoint(pieceTubes[q].PlusEnd(u));
                worstGap = Mathf.Max(worstGap, (end - start).magnitude / perAngstrom);
                var outOf = pieceTubes[p].Tube(t).transform.TransformDirection(End(pieceTubes[p].Tube(t).GetComponent<MeshFilter>().sharedMesh, false, 12)).normalized;
                var into = pieceTubes[q].Tube(u).transform.TransformDirection(End(pieceTubes[q].Tube(u).GetComponent<MeshFilter>().sharedMesh, true, 12)).normalized;
                worstTurn = Mathf.Max(worstTurn, Vector3.Angle(outOf, into));
            }
        int inLoops = loops.Sum(l => l.Count);
        Check(loops.Count > 0 && inLoops == 420 && used.Count == 420 && worstGap < 0.5f && worstTurn < 5f,
            $"its 420 tubes make {capsid.loopsNote} ({inLoops} tubes in loops, each the next of exactly one); where tubes meet they are at most {worstGap:0.00} Å apart and turn at most {worstTurn:0.0}°");
        var loopColours = loops.Select(l => pieceTubes[l[0].piece].LoopColour(l[0].tube)).ToList();
        Check(pieceTubes.All(t => t.showsLoops) && loopColours.Distinct().Count() == loops.Count, $"each loop has its own colour ({loopColours.Distinct().Count()} colours)");
        // Room between its tubes, round turns back to the same side, and the plates' bevels (a penton's 5 sides and
        // five hexons' 6, 10 corners along each).
        CapsidTubeChecks.Shapes(capsid, 12, HK97Builder.k_TubeDiameter, 2f, Check);
        CapsidTubeChecks.Bevels(capsid, HK97Builder.k_BevelDepth, 12 * 350 * 8 / 10, Check);

        // Taken and scaled with two hands, a sphere collider round it, its panel.
        var capsidGrab = capsid.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        var transformer = capsid.GetComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
        var sphere = capsid.GetComponentInChildren<SphereCollider>(true);
        float reach = 0f;
        foreach (var filter in capsid.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null)
                continue;
            var m = filter.transform.localToWorldMatrix;
            foreach (var v in filter.sharedMesh.vertices)
                reach = Mathf.Max(reach, (m.MultiplyPoint3x4(v) - capsid.transform.position).magnitude);
        }
        float radius = sphere != null ? sphere.radius * Mathf.Abs(sphere.transform.lossyScale.x) : 0f;
        Check(capsidGrab != null && sphere != null && capsidGrab.colliders.Contains(sphere) && transformer != null && transformer.allowTwoHandedScaling
            && reach <= radius * 1.01f && reach >= radius * 0.95f && capsid.GetComponentsInChildren<Collider>(true).All(c => c == sphere),
            $"taken by hand and scaled with two hands ({transformer?.minimumScaleRatio:0.0} to {transformer?.maximumScaleRatio:0} times); one sphere collider {radius * 200f:0.0} cm across, the capsid reaching {reach * 100f:0.0} cm from its centre");
        var capsidSize = capsid.transform.localScale;
        capsid.transform.localScale = capsidSize * 2f;
        Physics.SyncTransforms();
        yield return Fixed(2);
        Check(Mathf.Abs(sphere.bounds.extents.x - 2f * radius) < 0.01f * radius, $"scaled ×2 its sphere collider is {sphere.bounds.extents.x * 200f:0.0} cm across");
        capsid.transform.localScale = capsidSize;
        capsid.ToggleInfo();
        yield return null;
        yield return null;
        string text = capsid.infoText;
        var card = capsid.transform.Find("Capsid Card");
        Check(capsid.infoShown && card != null && card.gameObject.activeInHierarchy && text.Contains("Patterned HK97 capsid") && text.Contains("Assembled in")
            && text.Contains($"{capsid.loops.Count} loops") && text.Contains($"the longest {capsid.loops.Max()} tubes"),
            $"double-clicked while held, its panel opens beside it: \"{text.Replace("\n", " / ")}\"");
        yield return CapsidTubeChecks.OnlyTubes(capsid, shared, Check);
        capsid.ToggleInfo();
        yield return null;
        yield return null;
        Check(!capsid.infoShown, "and a second double click closes it");

        // Original: the plain pentamers again; Play again takes the capsid left in the box away.
        movie.PlayAgain();
        yield return Fixed(2);
        waited = Time.realtimeSinceStartup;
        while (!movie.isPlaying && Time.realtimeSinceStartup - waited < 15f)
            yield return null;
        yield return Fixed(3);
        Check(capsid == null && assembly.inside.Count == 12 && assembly.inside.All(p => p.kind == 1), $"left in the box, Play again takes the capsid away and puts 12 capped pentamers back (\"{movie.message}\")");
        assembly.SetCapped(false);
        yield return Fixed(3);
        yield return null;
        movie.StartMovie();
        yield return Fixed(5);
        var plain = assembly.inside.ToList();
        Check(!assembly.capped && plain.Count == 12 && plain.All(p => p.kind == 0 && p.family == PentamerAssembly.k_HK97Molecule), $"Original and Start: {plain.Count} plain HK97 pentamers (\"{movie.message}\")");

        // Plain, frozen: its card has no Only the tubes box (it has nothing but its protein to show).
        if (plain.Count == 12)
        {
            container.SetTemperature(0f);
            p0 = plain[0];
            scale = Mathf.Abs(p0.transform.lossyScale.x);
            poses = CapsidPoses(p0, new Pose(box.transform.position - p0.capsidCentre * scale, Quaternion.identity), scale);
            for (int i = 0; i < plain.Count && i < poses.Count; i++)
                Place(plain[i], poses[i]);
            Physics.SyncTransforms();
            frozenBefore = assembly.frozen;
            waitedFor = Time.realtimeSinceStartup;
            while (assembly.frozen == frozenBefore && Time.realtimeSinceStartup - waitedFor < 5f)
                yield return new WaitForFixedUpdate();
            yield return Fixed(3);
            var plainCapsid = assembly.lastCapsid;
            if (plainCapsid != null && plainCapsid != capsid)
            {
                plainCapsid.ToggleInfo();
                yield return null;
                yield return null;
                Check(plainCapsid.infoShown && !plainCapsid.hasTubes && plainCapsid.onlyTubesRow == null && !plainCapsid.onlyTubes,
                    $"a plain capsid's card has no Only the tubes box (\"{plainCapsid.infoText.Replace("\n", " / ")}\")");
                plainCapsid.ToggleInfo();
                TunnelContainer.RemoveForEveryone(plainCapsid.gameObject);
            }
            else
                Check(false, "12 plain HK97 pentamers put in place freeze into a capsid");
            yield return Fixed(2);
        }

        // Poliovirus assembly in the same box: its own pentamers, the HK97 ones taken away.
        movie.SetMovie(MovieDefinition.PoliovirusAssembly);
        yield return Fixed(3);
        movie.StartMovie();
        yield return Fixed(5);
        Check(polio.active && !assembly.active && polio.inside.Count == 12 && polio.inside.All(p => p.family == PentamerAssembly.k_Molecule)
            && PentamerCharges.all.Count(p => p != null && p.isActiveAndEnabled && p.family == PentamerAssembly.k_HK97Molecule && container.Contains(p.body.worldCenterOfMass)) == 0,
            $"Poliovirus assembly in the same box: {polio.inside.Count} poliovirus pentamers, no HK97 ones left (\"{movie.message}\")");

        // A sphere in place of the box, from the assembly menu's Sphere box: Start fills it with 12 at ×3.
        movie.SetMovie(MovieDefinition.HK97Assembly);
        yield return Fixed(3);
        yield return null;
        var boxRow = movie.panel != null ? movie.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "Box Row") : null;
        var sphereRow = movie.panel != null ? movie.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "Sphere Row") : null;
        string RowText(UnityEngine.UI.Button b) => b != null ? b.GetComponentInChildren<TMPro.TMP_Text>(true).text : "";
        Check(boxRow != null && sphereRow != null && boxRow.gameObject.activeInHierarchy && sphereRow.interactable && RowText(boxRow).StartsWith("■") && RowText(sphereRow).StartsWith("□"),
            $"the assembly menu offers the container's shape: \"{RowText(boxRow)}\", \"{RowText(sphereRow)}\"");
        if (sphereRow == null)
            yield break;
        var containersBefore = Object.FindObjectsByType<TunnelContainer>(FindObjectsInactive.Exclude).ToList();
        sphereRow.onClick.Invoke();
        yield return Fixed(3);
        yield return null;
        var sphereContainer = Object.FindObjectsByType<TunnelContainer>(FindObjectsInactive.Exclude).Except(containersBefore).FirstOrDefault();
        if (sphereContainer != null)
            made(sphereContainer.gameObject);
        var sphereMovie = sphereContainer != null ? sphereContainer.movie : null;
        var sphereAssembly = sphereContainer != null ? sphereContainer.GetComponents<PentamerAssembly>().FirstOrDefault(a => a.molecule == PentamerAssembly.k_HK97Molecule) : null;
        var sphereNetwork = sphereContainer != null ? sphereContainer.GetComponent<Unity.Netcode.NetworkObject>() : null;
        Check(sphereContainer != null && sphereContainer.shape == TunnelContainer.Shape.Sphere && box == null && sphereMovie != null && sphereMovie.title == "HK97 assembly"
            && sphereAssembly != null && sphereAssembly.active && sphereNetwork != null && sphereNetwork.IsSpawned == shared,
            $"Sphere puts a sphere in the box's place{(shared ? ", for everyone" : " (not connected)")}, {(sphereContainer != null ? sphereContainer.transform.lossyScale.x * 100f : 0f):0} cm across, " +
            $"the box gone ({(box == null ? "yes" : "no")}): {sphereMovie?.title} (\"{sphereMovie?.message}\")");
        if (sphereAssembly == null)
            yield break;
        sphereMovie.StartMovie();
        yield return Fixed(5);
        var inSphere = sphereAssembly.inside.ToList();
        float across = sphereContainer.transform.lossyScale.x;
        Check(inSphere.Count == 12 && inSphere.All(p => p.family == PentamerAssembly.k_HK97Molecule && sphereContainer.Contains(p.body.worldCenterOfMass)) && across >= 3.5f * 1.2f * inSphere[0].width,
            $"Start fills the sphere with {inSphere.Count} HK97 pentamers, all in it; it grew to {across * 100f:0} cm across (a pentamer {(inSphere.Count > 0 ? inSphere[0].width * 100f : 0f):0.0} cm)");
        float until = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < until)
            yield return null;
        int stayed = inSphere.Count(p => p != null && sphereContainer.Contains(p.body.worldCenterOfMass));
        Check(stayed == 12, $"shaken for 3 s they stay in it ({stayed} of 12, {sphereContainer.motion} motion)");
        yield return null;
        var spherePanelRow = sphereMovie.panel != null ? sphereMovie.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "Sphere Row") : null;
        Check(spherePanelRow != null && RowText(spherePanelRow).StartsWith("■"), $"and its menu says so: \"{RowText(spherePanelRow)}\"");
    }
}
