using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Poliovirus assembly movie (see <see cref="PentamerAssembly"/>) in the Editor, not connected or with this
/// Editor hosting: the pentamer's 10 charges, + facing − across every edge of the intact capsid, and its neighbours'
/// places closing into 12; then in a box: choosing the movie and Start puts 12 pentamers in at ×5, opening the box to
/// 60 cm, and its walls close in to 42 cm with all 12 still inside; the assembly menu, Charge size, Charge length, Magnet strength, Show charges and Add pentamer; 12 pentamers
/// put where they sit in the capsid are found as 30 edges and a closed capsid, held one after the other; a hold ending
/// leaves the edge held by its magnets; magnets alone pull a pentamer the right way round into its place and don't take
/// one turned over; a hard blow knocks an edge apart; Play again and another movie let every edge go; Capped: 12
/// different capped pentamers close and freeze into one capsid, with a sphere collider round it and its tubes in
/// coloured, pulsing loops, taken and scaled with two hands as any molecule, staying when taken out of the box through
/// Play again; Original; and a timed run from scattered pentamers, reported (not judged).
/// Runs from Tunnel > Movie > Test Pentamer Assembly (in Play mode); logs PASS or FAIL with the tag [Movie].
/// </summary>
static class PentamerEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    /// <summary>Seconds of movie time the timed run from scattered pentamers lasts (0 to skip it).</summary>
    public static float runSeconds = 300f;

    [MenuItem("Tunnel/Movie/Test Pentamer Assembly (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Movie] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Pentamer Assembly");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Movie] Poliovirus assembly test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Movie] Poliovirus assembly test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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
        // The app starts with gravity off; the Editor's scene has it on, which would pile them on the box's floor.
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
        Time.timeScale = timeScale;
        Physics.gravity = gravity;
        foreach (var capsid in PolioCapsid.all.Except(capsidsBefore).ToList())
            if (capsid != null)
                TunnelContainer.RemoveForEveryone(capsid.gameObject);
        if (box != null)
        {
            var assembly = box.GetComponent<PentamerAssembly>();
            foreach (var p in assembly != null ? assembly.inside.ToList() : new List<PentamerCharges>())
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

    // The 12 places of the intact capsid, walking from one pentamer to its neighbours across every wall.
    internal static List<Pose> CapsidPoses(PentamerCharges p, Pose first, float scale)
    {
        var poses = new List<Pose> { first };
        for (int i = 0; i < poses.Count && poses.Count < 40; i++)
        {
            for (int w = 0; w < 5; w++)
            {
                var g = p.NeighbourPose(w, 0);
                var next = new Pose(poses[i].position + poses[i].rotation * (g.position * scale), poses[i].rotation * g.rotation);
                // The same place reached turned another way has its origin elsewhere: compare their middles.
                var middle = next.position + next.rotation * (p.centre * scale);
                if (poses.All(q => (q.position + q.rotation * (p.centre * scale) - middle).magnitude > 0.05f * p.width))
                    poses.Add(next);
            }
        }
        return poses;
    }

    internal static void Place(PentamerCharges p, Pose pose)
    {
        p.body.position = pose.position;
        p.body.rotation = pose.rotation;
        p.transform.SetPositionAndRotation(pose.position, pose.rotation);
        p.body.linearVelocity = Vector3.zero;
        p.body.angularVelocity = Vector3.zero;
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

    static IEnumerator Fixed(int steps)
    {
        for (int i = 0; i < steps; i++)
            yield return new WaitForFixedUpdate();
    }

    static IEnumerator MovieSeconds(PentamerAssembly assembly, float seconds, float limit)
    {
        float until = assembly.clock + seconds, started = Time.realtimeSinceStartup;
        while (assembly.clock < until && Time.realtimeSinceStartup - started < limit)
            yield return null;
    }

    /// <summary>
    /// For tuning: plays the movie from scattered pentamers in several boxes side by side, each with one of
    /// <paramref name="values"/> for the movie's setting <paramref name="field"/> (a PentamerAssembly field such as
    /// m_MagnetAcceleration), for <paramref name="seconds"/> of movie time at 4 times speed, and logs how each box's
    /// largest piece grew ([Movie] Tune). <paramref name="motion"/> is Random or Ballistic.
    /// </summary>
    public static string Tune(string field, float[] values, float seconds, string motion = "Random", float holdTime = PentamerAssembly.k_DefaultHoldTime,
        string settings = "", float chargeSize = PentamerCharges.k_DefaultChargeSize)
    {
        if (!Application.isPlaying || running)
            return "needs Play mode, and no test running";
        running = true;
        TunnelSaveState.Run(TuneRun(field, values, seconds, motion, holdTime, settings, chargeSize));
        return $"tuning {field} over {string.Join(", ", values)}: watch the log for [Movie] Tune";
    }

    static IEnumerator TuneRun(string field, float[] values, float seconds, string motion, float holdTime, string settings, float chargeSize)
    {
        // Other settings for every box, as "m_Name=value;m_Other=value".
        var fixedSettings = settings.Split(';', System.StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('='))
            .Select(x => (typeof(PentamerAssembly).GetField(x[0].Trim(), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance),
                float.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture))).ToList();
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var info = typeof(PentamerAssembly).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var boxes = new List<GameObject>();
        var lines = new List<StringBuilder>();
        for (int i = 0; i < values.Length; i++)
        {
            var box = Object.Instantiate(registry.containerBox, new Vector3(-40f + 1.5f * i, 1.5f, -40f), Quaternion.identity);
            box.name = $"Tune {field} {values[i]}";
            boxes.Add(box);
            lines.Add(new StringBuilder($"[Movie] Tune {field} = {values[i]} ({motion}, hold {holdTime:0} s, charge size {chargeSize * 100f:0}%{(settings != "" ? ", " + settings : "")}):"));
        }
        yield return null;
        float timeScale = Time.timeScale;
        var gravity = Physics.gravity;
        Physics.gravity = Vector3.zero;
        try
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                var movie = boxes[i].GetComponent<TunnelMovie>();
                foreach (var (fixedField, value) in fixedSettings)
                    fixedField?.SetValue(boxes[i].GetComponent<PentamerAssembly>(), value);
                info?.SetValue(boxes[i].GetComponent<PentamerAssembly>(), values[i]);
                movie.SetMovie(MovieDefinition.PoliovirusAssembly);
                movie.SetBindingTime(holdTime);
                movie.SetSiteDiameter(chargeSize);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[Movie] Tune: {e}");
        }
        yield return Fixed(2);
        foreach (var box in boxes)
        {
            box.GetComponent<TunnelMovie>().StartMovie();
            if (System.Enum.TryParse(motion, out TunnelContainer.Motion m))
                box.GetComponent<TunnelContainer>().SetMotion(m);
        }
        yield return Fixed(3);
        Time.timeScale = 4f;
        var assemblies = boxes.Select(b => b.GetComponent<PentamerAssembly>()).ToList();
        var closedAt = new float[boxes.Count];
        for (float t = 15f; t <= seconds; t += 15f)
        {
            yield return MovieSeconds(assemblies[0], 15f, 60f);
            for (int i = 0; i < boxes.Count; i++)
            {
                var (n, e) = assemblies[i].Largest();
                lines[i].Append($" {assemblies[i].clock:0}s {n}/{e}");
                if (assemblies[i].closed && closedAt[i] == 0f)
                    closedAt[i] = assemblies[i].clock;
            }
            if (closedAt.All(c => c > 0f))
                break;
        }
        Time.timeScale = timeScale;
        Physics.gravity = gravity;
        for (int i = 0; i < boxes.Count; i++)
        {
            var a = assemblies[i];
            lines[i].Append($"; {a.formed} formed, {a.knockedApart} knocked apart, {a.holdsEnded} holds ended; {(closedAt[i] > 0f ? $"closed at {closedAt[i]:0} s" : "not closed")}; {a.inside.Count} in the box");
            Debug.Log(lines[i].ToString());
            foreach (var p in a.inside.ToList())
                TunnelContainer.RemoveForEveryone(p.gameObject);
            Object.Destroy(boxes[i]);
        }
        running = false;
    }

    // A tube mesh's direction at its + end (first ring to second) or its − end (last ring but one to last), in its frame.
    static Vector3 End(Mesh tube, bool plusEnd)
    {
        var uv = tube.uv;
        var v = tube.vertices;
        const int row = 17; // 16 sides, the seam twice
        int rings = 0;
        while ((rings + 1) * row <= v.Length && uv[rings * row].y == 0f && (rings == 0 || uv[rings * row].x > uv[(rings - 1) * row].x))
            rings++;
        Vector3 Ring(int i) => Enumerable.Range(0, row - 1).Aggregate(Vector3.zero, (s, j) => s + v[i * row + j]) / (row - 1);
        return plusEnd ? Ring(1) - Ring(0) : Ring(rings - 1) - Ring(rings - 2);
    }

    static IEnumerator Real(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until)
            yield return null;
    }

    // Waits for Play again's countdown to end and the movie to play.
    static IEnumerator PlayingAgain(TunnelMovie movie)
    {
        yield return Fixed(2);
        float waited = Time.realtimeSinceStartup;
        while (!movie.isPlaying && Time.realtimeSinceStartup - waited < 15f)
            yield return null;
        yield return Fixed(3);
    }

    // Pentamers in the container now (the movie's or not).
    static List<PentamerCharges> In(TunnelContainer container) =>
        PentamerCharges.all.Where(p => p != null && p.isActiveAndEnabled && p.body != null && container.Contains(p.body.worldCenterOfMass)).ToList();

    /// <summary>
    /// Capped: the 10 capped pentamers and two different ones of them again (and Add pentamer adds capped ones); put where they sit in the capsid, a
    /// little off as magnets hold them, they close and freeze into one capsid (one network object in place of the 12),
    /// with a sphere collider round it, its tubes in coloured, pulsing loops; it is taken and scaled with two hands as any
    /// molecule (and its size is shared); taken out of the container it stays when Play again puts the pentamers back,
    /// even with the container carried off and turned, and stays in the tunnel; left in, Play again takes it away;
    /// Original puts back the plain pentamers.
    /// </summary>
    static IEnumerator FrozenCapsid(System.Action<bool, string> Check, System.Action<string> Note, GameObject box, TunnelMovie movie,
        TunnelContainer container, PentamerAssembly assembly, PentamerCharges charges, bool shared)
    {
        var capsidPrefab = assembly.capsidPrefab;
        Check(assembly.cappedPrefabs.Count == 10 && assembly.cappedPrefabs.All(c => c != null && c.GetComponent<PentamerTubes>() != null && c.GetComponent<PentamerCharges>().count == charges.count)
            && capsidPrefab != null && capsidPrefab.GetComponent<PolioCapsid>() != null,
            $"the movie has 10 capped pentamers, each with five tubes and the plain one's charges, and the capsid {capsidPrefab?.name}");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var lists = AssetDatabase.FindAssets("t:NetworkPrefabsList").Select(g => AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(g))).ToList();
        int listed = assembly.cappedPrefabs.Append(capsidPrefab).Count(p => lists.Any(l => l.PrefabList.Any(n => n.Prefab == p)));
        Check(listed == 11, $"the caps and the capsid are network prefabs ({listed} of 11 listed)");

        movie.SetMovie(MovieDefinition.PoliovirusAssembly);
        assembly.SetFreezeClosed(true);
        container.SetTemperature(0f);
        yield return Fixed(2);
        assembly.SetCapped(true);
        yield return Fixed(2);
        Check(assembly.capped && movie.state == TunnelMovie.State.Ready, $"Capped: ready (\"{movie.message}\")");
        movie.StartMovie();
        yield return Fixed(5);
        container.SetTemperature(0f);
        var pieces = assembly.inside.ToList();
        int kinds = pieces.Select(p => p.kind).Distinct().Count();
        var twice = pieces.GroupBy(p => p.kind).Where(g => g.Count() == 2).Select(g => g.Key).ToList();
        Check(movie.isPlaying && pieces.Count == 12 && kinds == 10 && twice.Count == 2 && pieces.All(p => p.kind > 0 && p.GetComponent<PentamerTubes>() != null),
            $"Start puts in {pieces.Count} capped pentamers, {kinds} different ones, caps {string.Join(" and ", twice)} twice (\"{movie.message}\")");
        movie.AddAssemblyPiece();
        yield return Fixed(3);
        var added = assembly.inside.Except(pieces).ToList();
        Check(added.Count == 1 && added[0].kind > 0, $"Add pentamer adds a capped one ({added.FirstOrDefault()?.name})");
        foreach (var extra in added)
            TunnelContainer.RemoveForEveryone(extra.gameObject);
        if (pieces.Count < 12)
            yield break;

        // Put where they sit in the capsid, a little off, as magnets hold them in the headset (a few ångströms apart,
        // a few degrees turned): freezing puts each exactly in its place.
        foreach (var p in pieces)
            p.body.linearVelocity = p.body.angularVelocity = Vector3.zero;
        var p0 = pieces[0];
        float scale = Mathf.Abs(p0.transform.lossyScale.x);
        var poses = CapsidPoses(p0, new Pose(box.transform.position - p0.capsidCentre * scale, Quaternion.identity), scale);
        Random.InitState(7);
        for (int i = 0; i < pieces.Count && i < poses.Count; i++)
        {
            var turn = Quaternion.AngleAxis(2.5f, Random.onUnitSphere);
            var middle = poses[i].position + poses[i].rotation * (pieces[i].centre * scale);
            var rotation = turn * poses[i].rotation;
            var position = middle - rotation * (pieces[i].centre * scale) + Random.onUnitSphere * (2.5f * pieces[i].metersPerAngstrom);
            Place(pieces[i], new Pose(position, rotation));
        }
        Physics.SyncTransforms();
        int frozenBefore = assembly.frozen;
        float waitedFor = Time.realtimeSinceStartup;
        while (assembly.frozen == frozenBefore && Time.realtimeSinceStartup - waitedFor < 5f)
            yield return new WaitForFixedUpdate();
        yield return Fixed(3);
        var capsid = assembly.lastCapsid;
        int gone = pieces.Count(p => p == null);
        Check(assembly.frozen == frozenBefore + 1 && capsid != null && capsid.pieces.Count == 12 && gone == 12 && assembly.inside.Count == 0 && assembly.bondCount == 0,
            $"12 capped pentamers put where they sit in the capsid close and are frozen into one molecule ({capsid?.pieces.Count} pentamers drawn, {gone} of 12 taken away, " +
            $"{assembly.inside.Count} left in the assembly): \"{movie.message}\"");
        if (capsid == null)
            yield break;

        // One molecule, shared: a network object (spawned when connected), taken and scaled with two hands as any molecule.
        var networkObject = capsid.GetComponent<Unity.Netcode.NetworkObject>();
        var grab = capsid.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        var transformer = capsid.GetComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
        var networkTransform = capsid.GetComponent<Unity.Netcode.Components.NetworkTransform>();
        var sphere = capsid.GetComponentInChildren<SphereCollider>(true);
        Check(networkObject != null && networkObject.IsSpawned == shared && (!shared || capsid.layout.count == 12),
            $"it is {(shared ? $"made for everyone (network object {networkObject?.NetworkObjectId}, its layout shared: {capsid.layout.count} pentamers)" : "made here (not connected)")}");
        Check(grab != null && sphere != null && grab.colliders.Contains(sphere) && transformer != null && transformer.allowTwoHandedScaling
            && networkTransform != null && networkTransform.SyncScaleX && networkTransform.SyncScaleY && networkTransform.SyncScaleZ
            && capsid.GetComponent<XRMultiplayer.NetworkPhysicsInteractable>() != null && capsid.GetComponent<MoleculeGravity>() != null,
            $"taken by hand and scaled with two hands as the other molecules ({transformer?.minimumScaleRatio:0.0} to {transformer?.maximumScaleRatio:0} times), its size shared");

        // Its sphere collider: round the whole capsid, as big as it reaches.
        float reach = 0f;
        foreach (var filter in capsid.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null || filter.GetComponent<PentamerTubes>() != null)
                continue;
            var m = filter.transform.localToWorldMatrix;
            foreach (var v in filter.sharedMesh.vertices)
                reach = Mathf.Max(reach, (m.MultiplyPoint3x4(v) - capsid.transform.position).magnitude);
        }
        float radius = sphere != null ? sphere.radius * Mathf.Abs(sphere.transform.lossyScale.x) : 0f;
        Check(sphere != null && !sphere.isTrigger && sphere.enabled && (sphere.transform.TransformPoint(sphere.center) - capsid.transform.position).magnitude < 0.002f
            && reach <= radius * 1.01f && reach >= radius * 0.95f,
            $"a sphere collider round it, {radius * 200f:0.0} cm across, its centre the capsid's; the capsid reaches {reach * 100f:0.0} cm from its centre");
        var others = capsid.GetComponentsInChildren<Collider>(true).Where(c => c != sphere).ToList();
        Check(others.Count == 0, $"and no other collider ({others.Count})");

        // Its loops: every tube in one, each tube's − end exactly where the next one's + end is, going on the same way.
        var loops = capsid.Loops();
        var tubes = capsid.pieces.Select(p => p.GetComponent<PentamerTubes>()).ToList();
        float worstGap = 0f, worstTurn = 0f;
        float perAngstrom = Mathf.Abs(capsid.pieces[0].lossyScale.x) * MoleculeToyGeometry.k_UnitsPerAngstrom;
        foreach (var loop in loops)
            for (int k = 0; k < loop.Count; k++)
            {
                var (p, t) = loop[k];
                var (q, u) = loop[(k + 1) % loop.Count];
                var end = tubes[p].transform.TransformPoint(tubes[p].MinusEnd(t));
                var start = tubes[q].transform.TransformPoint(tubes[q].PlusEnd(u));
                worstGap = Mathf.Max(worstGap, (end - start).magnitude / perAngstrom);
                var outOf = tubes[p].transform.TransformDirection(End(tubes[p].Tube(t).GetComponent<MeshFilter>().sharedMesh, false)).normalized;
                var into = tubes[q].transform.TransformDirection(End(tubes[q].Tube(u).GetComponent<MeshFilter>().sharedMesh, true)).normalized;
                worstTurn = Mathf.Max(worstTurn, Vector3.Angle(outOf, into));
            }
        int inLoops = loops.Sum(l => l.Count);
        Check(loops.Count > 0 && inLoops == 60 && capsid.loops.Count == loops.Count && worstGap < 0.5f && worstTurn < 5f,
            $"its 60 tubes make {capsid.loopsNote} ({inLoops} tubes in loops); where tubes meet they are at most {worstGap:0.00} Å apart and turn at most {worstTurn:0.0}°");
        var colours = loops.Select(l => tubes[l[0].piece].LoopColour(l[0].tube)).ToList();
        bool oneColourEach = loops.All(l => l.All(x => tubes[x.piece].LoopColour(x.tube) == tubes[l[0].piece].LoopColour(l[0].tube)));
        Check(tubes.All(t => t.showsLoops) && oneColourEach && colours.Distinct().Count() == loops.Count,
            $"each loop has its own colour ({colours.Distinct().Count()} colours for {loops.Count} loops)");
        // Room between its tubes, round turns back to the same side, and the plates' bevels (5 sides, 24 corners along each).
        CapsidTubeChecks.Shapes(capsid, 16, CapTubes.k_Diameter, 4f, Check);
        CapsidTubeChecks.Bevels(capsid, CapTubes.k_BevelDepth, 12 * 120 * 8 / 10, Check);
        // In full detail, as when held (further off it draws simpler loops, and its full tubes' pulses wait).
        capsid.lods?.ForceLOD(0);
        yield return null;
        var firstTube = tubes[0].Tube(0);
        var block = new MaterialPropertyBlock();
        firstTube.GetPropertyBlock(block);
        float pulseBefore = block.GetVector("_BaseMap_ST").z;
        yield return null;
        yield return null;
        firstTube.GetPropertyBlock(block);
        float pulseAfter = block.GetVector("_BaseMap_ST").z;
        capsid.lods?.ForceLOD(-1);
        var tubeMaterial = firstTube.sharedMaterial;
        Check(tubeMaterial.shader.name == "Universal Render Pipeline/Lit" && tubeMaterial.IsKeywordEnabled("_EMISSION") && !Mathf.Approximately(pulseBefore, pulseAfter),
            $"the pulses run along the loops ({tubeMaterial.shader.name}, emission {(tubeMaterial.IsKeywordEnabled("_EMISSION") ? "on" : "off")}, pulse at {pulseBefore:0.000} then {pulseAfter:0.000})");

        // Its record and its panel: a double click while holding it opens the panel beside it; another closes it.
        var record = capsid.record;
        var age = System.DateTime.Now - record.assembledAt;
        Check(record.assemblySeconds >= 0f && record.assemblySeconds <= assembly.clock + 0.1f && age.TotalSeconds >= 0 && age.TotalMinutes < 2 && record.inContainer == 1,
            $"it keeps its record: assembled in {record.assemblySeconds:0.0} s of movie time, at {record.assembledAt:HH:mm:ss}, {record.inContainer} capsid in the container then");
        grab.activated.Invoke(new UnityEngine.XR.Interaction.Toolkit.ActivateEventArgs());
        grab.activated.Invoke(new UnityEngine.XR.Interaction.Toolkit.ActivateEventArgs());
        yield return null;
        Check(!capsid.infoShown, "a double click while nobody holds it opens nothing");
        capsid.ToggleInfo(); // as a double click while held does
        yield return null;
        yield return null;
        var card = capsid.transform.Find("Capsid Card");
        string text = capsid.infoText;
        bool beside = card != null && (card.position - capsid.transform.position).magnitude > radius;
        Check(capsid.infoShown && card != null && card.gameObject.activeInHierarchy && beside && text.Contains("Patterned poliovirus capsid") && text.Contains("Assembled in")
            && text.Contains("1 capsid in the container") && text.Contains($"{capsid.loops.Count} loops") && text.Contains($"the longest {capsid.loops.Max()} tubes"),
            $"double-clicked while held, a panel opens beside it ({(card != null ? (card.position - capsid.transform.position).magnitude * 100f : 0f):0} cm from its centre): \"{text.Replace("\n", " / ")}\"");
        yield return CapsidTubeChecks.OnlyTubes(capsid, shared, Check);
        capsid.ToggleInfo();
        yield return null;
        yield return null;
        Check(!capsid.infoShown && (card == null || !card.gameObject.activeInHierarchy), "and a second double click closes it");

        // Scaled with two hands (as the grab transformer sets its scale): its sphere collider grows with it.
        var size = capsid.transform.localScale;
        capsid.transform.localScale = size * 2f;
        Physics.SyncTransforms();
        yield return Fixed(2);
        float grown = sphere.bounds.extents.x;
        Check(Mathf.Abs(grown - 2f * radius) < 0.01f * radius && (!shared || networkTransform.CanCommitToTransform),
            $"scaled ×2 its sphere collider is {grown * 200f:0.0} cm across{(shared ? " (this host owns its transform, so its size goes to everyone)" : "")}");
        capsid.transform.localScale = size;
        Physics.SyncTransforms();

        // Taken out of the container, Play again puts the pentamers back where they were at Start and the capsid stays;
        // with the container carried off and turned too.
        var outside = box.transform.position + Vector3.right * (box.transform.lossyScale.x + 0.6f);
        capsid.GetComponent<Rigidbody>().position = outside;
        capsid.transform.position = outside;
        Physics.SyncTransforms();
        yield return Fixed(1);
        movie.PlayAgain();
        yield return PlayingAgain(movie);
        yield return Real(4f);
        var back = In(container);
        Check(capsid != null && PolioCapsid.all.Contains(capsid) && back.Count == 12 && back.All(p => p.kind > 0) && movie.isPlaying,
            $"with the capsid taken out, Play again puts {back.Count} capped pentamers back and 4 s later they are still in; the capsid stays (\"{movie.message}\")");
        var earlier = PentamerCharges.all.ToList();
        box.transform.SetPositionAndRotation(box.transform.position - Vector3.right * 0.6f + Vector3.forward * 0.3f, Quaternion.AngleAxis(30f, Vector3.up) * box.transform.rotation);
        Physics.SyncTransforms();
        yield return Fixed(1);
        movie.PlayAgain();
        yield return PlayingAgain(movie);
        // (Moved by setting where it is, the container leaves its pentamers behind, as carrying it would not: only
        // those Play again makes count.)
        foreach (var old in earlier.Where(p => p != null && p.isActiveAndEnabled))
            TunnelContainer.RemoveForEveryone(old.gameObject);
        yield return Real(4f);
        var loose = PentamerCharges.all.Where(p => p != null && p.isActiveAndEnabled && !earlier.Contains(p)).ToList();
        int out4 = loose.Count(p => !container.Contains(p.body.worldCenterOfMass));
        Check(loose.Count == 12 && out4 == 0 && capsid != null && PolioCapsid.all.Contains(capsid),
            $"with the container carried off and turned, Play again puts {loose.Count} back in it and 4 s later {out4} are outside it; the capsid stays (\"{movie.message}\")");
        var where = capsid.transform.position;
        Check(capsid != null && !container.Contains(capsid.transform.position) && (capsid.transform.position - outside).magnitude < 0.5f,
            $"out of the container it stays in the tunnel ({(where - outside).magnitude * 100f:0} cm from where it was put, {Time.realtimeSinceStartup:0} s)");

        // Put back in, Play again takes it away with the rest.
        capsid.GetComponent<Rigidbody>().position = box.transform.position;
        capsid.transform.position = box.transform.position;
        Physics.SyncTransforms();
        yield return Fixed(1);
        movie.PlayAgain();
        yield return PlayingAgain(movie);
        yield return Fixed(3);
        Check(capsid == null, $"put back in the container, Play again takes it away (\"{movie.message}\")");

        // Original: the plain pentamers again.
        assembly.SetCapped(false);
        yield return Fixed(3);
        yield return null; // (those taken away go at the end of the frame, as between pressing Original and Start)
        movie.StartMovie();
        yield return Fixed(5);
        var plain = assembly.inside.ToList();
        Check(!assembly.capped && plain.Count == 12 && plain.All(p => p.kind == 0), $"Original and Start: {plain.Count} plain pentamers (\"{movie.message}\")");
        assembly.SetCapped(false);
        yield return Fixed(2);
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<string> Note, System.Action<GameObject> made)
    {
        // The pentamer.
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var toyPath = MoleculeLibraryBuilder.ToyPath(PentamerAssembly.k_Molecule);
        var toy = toyPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(toyPath) : null;
        var charges = toy != null ? toy.GetComponent<PentamerCharges>() : null;
        Check(charges != null && charges.count == 10, $"the {PentamerAssembly.k_Molecule} toy has {charges?.count} charges");
        if (charges == null)
            yield break;
        int plus = Enumerable.Range(0, charges.count).Count(i => charges.Sign(i) > 0);
        var walls = Enumerable.Range(0, charges.count).Select(charges.Wall).Distinct().Count();
        Check(plus == 5 && walls == 5, $"{plus} + and {charges.count - plus} −, two in each of its {walls} rim walls; {charges.widthAngstroms:0} Å across");
        var drawn = toy.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).FirstOrDefault(m => m != null && !m.name.StartsWith("Charge"));
        Check(drawn != null && drawn.lodCount > 1, $"it draws simpler versions of itself when small ({drawn?.lodCount} detail levels, {drawn?.vertexCount} vertices)");
        var collider = toy.GetComponentsInChildren<MeshCollider>(true).FirstOrDefault(c => !c.isTrigger);
        Check(collider != null && collider.convex && collider.sharedMesh != null, $"its collider follows its shape ({collider?.sharedMesh?.name})");

        // In a box.
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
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
        var assembly = box.GetComponent<PentamerAssembly>();
        Check(assembly != null && !assembly.active, "the box carries the Poliovirus assembly movie, not playing while Antibody action is chosen");
        if (assembly == null)
            yield break;
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.PoliovirusAssembly);
        movie.SetBindingTime(15f); // short holds, so the test sees one end
        movie.SetSiteDiameter(PentamerCharges.k_DefaultChargeSize);
        yield return Fixed(3);
        Check(assembly.active && movie.title == "Poliovirus assembly", $"chosen on the movie menu: {movie.title} (\"{movie.message}\")");
        movie.StartMovie();
        yield return Fixed(5);
        var pieces = assembly.inside.ToList();
        Check(movie.isPlaying && pieces.Count == PentamerAssembly.k_Count, $"Start in an empty box: {pieces.Count} pentamers, {movie.state} (\"{movie.message}\")");
        Check(container.motion == TunnelContainer.Motion.Ballistic, $"and shakes it: {container.motion} motion at {TunnelContainer.Kelvin(container.temperature) - 273.15f:0} °C");
        var size = box.transform.lossyScale;
        float side = TunnelMovie.k_PoliovirusSidePerMagnification * 5f;
        Check(Mathf.Min(size.x, Mathf.Min(size.y, size.z)) >= 0.6f - 0.01f && movie.isClosing && Vector3.Distance(movie.settledSize, Vector3.one * side) < 1e-4f,
            $"the box opened to {size.x * 100f:0} × {size.y * 100f:0} × {size.z * 100f:0} cm to put them in, and its walls are closing in to {side * 100f:0} cm");
        int steps = 0;
        while (movie.isClosing && steps < 400)
        {
            yield return Fixed(1);
            steps++;
        }
        size = box.transform.lossyScale;
        Check(!movie.isClosing && Vector3.Distance(size, Vector3.one * side) < 1e-3f && assembly.inside.Count == PentamerAssembly.k_Count,
            $"they closed in to {size.x * 100f:0} × {size.y * 100f:0} × {size.z * 100f:0} cm in {steps * Time.fixedDeltaTime:0.0} s, {assembly.inside.Count} pentamers still inside");
        pieces = assembly.inside.ToList();
        if (pieces.Count < 2)
            yield break;
        var p0 = pieces[0];
        float L = PentamerAssembly.ScaleOf(p0);
        Check(Mathf.Abs(p0.width - 5f * 0.15f * charges.widthAngstroms * MoleculeToyGeometry.k_UnitsPerAngstrom) < 0.005f,
            $"at ×5 a pentamer is {p0.width * 100f:0.0} cm across, ×{L:0.00} the print's 6.3 cm");
        var gravity = p0.physics;
        Check(gravity != null && Mathf.Abs(gravity.densityFactor - assembly.DensityFor(L)) < 1e-3f && Mathf.Abs(gravity.motionTimeScale - assembly.TimeScaleFor(L)) < 1e-3f,
            $"Oleg's law: density ×{gravity?.densityFactor:0.00}, {gravity?.motionTimeScale:0.00} times slower, {gravity?.roomSpeedOverride:0.000} m/s at room temperature; \"{assembly.olegNote}\"");
        Note($"the menu: \"{movie.panel?.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).FirstOrDefault(t => t.Contains("Hold time"))}\"");

        // The assembly menu beside the container: Original / Capped, Add pentamer, Charge length and Magnet strength.
        yield return null; // (the panel shows it in its next Update)
        yield return null;
        var menu = movie.panel != null ? movie.panel.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Assembly Menu") : null;
        Check(menu != null && menu.gameObject.activeInHierarchy && menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true).Length == 2,
            $"the assembly menu shows beside the container with its 2 sliders ({(menu == null ? "none" : menu.gameObject.activeInHierarchy ? "shown" : "hidden")}): " +
            $"\"{string.Join(" | ", menu != null ? menu.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).Where(t => t.Length > 0) : new string[0])}\"");

        // The charges' pegs: their thickness (Charge size) and length (Charge length), and Show charges.
        var peg = p0.transform.Find("Charges")?.GetChild(0);
        Check(peg != null && peg.GetComponent<MeshFilter>().sharedMesh.name == "Charge Peg" && Vector3.Angle(peg.up, p0.WorldNormal(0)) < 0.5f,
            $"each charge is a peg standing straight out of its wall ({peg?.GetComponent<MeshFilter>().sharedMesh.name}, {Vector3.Angle(peg?.up ?? Vector3.zero, p0.WorldNormal(0)):0.0}° from its wall's normal)");
        movie.SetSiteDiameter(0.3f);
        assembly.SetChargeLength(0.25f);
        yield return Fixed(2);
        yield return null;
        yield return null;
        float unit = charges.widthAngstroms * MoleculeToyGeometry.k_UnitsPerAngstrom;
        Check(peg != null && Mathf.Abs(peg.localScale.x - 0.3f * unit) < 1e-5f && Mathf.Abs(assembly.AlignDistance(p0) - 0.3f * charges.widthAngstroms * p0.metersPerAngstrom) < 1e-5f,
            $"Charge size 30%: the pegs {peg?.localScale.x * p0.transform.lossyScale.x * 100f:0.0} cm thick, and as near counts as come together");
        Check(peg != null && Mathf.Abs(peg.localScale.y - 0.25f * unit) < 1e-5f && Mathf.Approximately(assembly.chargeLength, 0.25f),
            $"Charge length 25%: the pegs stand {peg?.localScale.y * p0.transform.lossyScale.x * 100f:0.0} cm out of their walls");
        var lengthSlider = menu != null ? menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true).FirstOrDefault() : null;
        Note($"the Charge length slider reads {lengthSlider?.value:0}");
        assembly.SetMagnetStrength(0.5f);
        yield return Fixed(2);
        float weaker = p0.physics.densityFactor;
        Check(Mathf.Approximately(assembly.magnetStrength, 0.5f), $"Magnet strength 50%: {assembly.magnetStrength:0.00} (density ×{weaker:0.00}; \"{assembly.olegNote}\")");
        assembly.SetMagnetStrength(1f);
        movie.SetShowSites(false);
        yield return Fixed(2);
        yield return null;
        Check(peg != null && !peg.gameObject.activeInHierarchy, "Show charges off hides them");
        movie.SetShowSites(true);
        movie.SetSiteDiameter(PentamerCharges.k_DefaultChargeSize);
        assembly.SetChargeLength(PentamerCharges.k_DefaultChargeLength);
        yield return Fixed(2);
        yield return null;
        Check(peg != null && peg.gameObject.activeInHierarchy, "and on shows them again");
        int before13 = assembly.inside.Count;
        movie.AddAssemblyPiece();
        yield return Fixed(3);
        Check(assembly.inside.Count == before13 + 1, $"Add pentamer puts one more in: {assembly.inside.Count} (\"{movie.message}\")");
        foreach (var extra in assembly.inside.Except(pieces).ToList())
            TunnelContainer.RemoveForEveryone(extra.gameObject);
        yield return Fixed(2);

        // The capsid stays 12 pentamers on their magnets here, to be tested as such; frozen into one further on.
        assembly.SetFreezeClosed(false);

        // + faces − across every edge of the intact capsid; the capsid closes into 12.
        float scale = Mathf.Abs(p0.transform.lossyScale.x);
        var centre = box.transform.position;
        var first = new Pose(centre - p0.capsidCentre * scale, Quaternion.identity);
        var poses = CapsidPoses(p0, first, scale);
        Check(poses.Count == PentamerAssembly.k_Count, $"walking from neighbour to neighbour the capsid closes into {poses.Count} places");
        container.SetTemperature(0f);
        // Edges they made by chance while shaken during the checks above go first (with their joints and rests).
        // Their joints go now, not at the end of the frame, and they are put in place before another step can join two:
        // put in place still joined, they would fly apart.
        assembly.ReleaseAll("test: placing the 12 in the capsid");
        foreach (var p in pieces)
            foreach (var joint in p.GetComponents<Joint>())
                Object.DestroyImmediate(joint);
        foreach (var p in pieces)
            p.body.linearVelocity = p.body.angularVelocity = Vector3.zero;
        for (int i = 0; i < pieces.Count && i < poses.Count; i++)
            Place(pieces[i], poses[i]);
        Physics.SyncTransforms();
        var placedAt = pieces.Select(p => p.transform.position).ToList();
        // (What could push them: their colliders overlapping, joints, or another pentamer.)
        float deepest = 0f;
        int overlapping = 0;
        var colliders = pieces.Select(p => p.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray()).ToList();
        for (int i = 0; i < pieces.Count; i++)
            for (int j = i + 1; j < pieces.Count; j++)
                foreach (var ci in colliders[i])
                    foreach (var cj in colliders[j])
                        if (Physics.ComputePenetration(ci, ci.transform.position, ci.transform.rotation, cj, cj.transform.position, cj.transform.rotation, out _, out float depth))
                        {
                            overlapping++;
                            deepest = Mathf.Max(deepest, depth);
                        }
        Note($"put in place: {overlapping} collider pairs overlap (deepest {deepest * 1000f:0.0} mm); {pieces.Sum(p => p.GetComponents<Joint>().Length)} joints; " +
            $"{PentamerCharges.all.Count(p => p != null && p.isActiveAndEnabled)} pentamers in the scene");
        float energy = Energy(pieces[0], pieces[1]);
        var pair = poses.Count > 1 ? (poses[1].position - poses[0].position).magnitude : 0f;
        Check(energy < 0f, $"neighbours in the capsid: magnets' energy {energy:0.000} /Å (below zero: + faces −), {pair * 100f:0.0} cm centre to centre");
        yield return Fixed(3);
        int heldFast = Enumerable.Range(0, assembly.bondCount).Count(i => assembly.Bond(i).held);
        var drift = pieces.Select((p, i) => (p.transform.position - placedAt[i]).magnitude * 100f).ToList();
        Note($"3 steps after being put in place they moved up to {drift.Max():0.00} cm ({drift.Count(d => d > 0.5f)} over 5 mm), " +
            $"fastest {pieces.Max(p => p.body.linearVelocity.magnitude) * 100f:0.0} cm/s; kinematic {pieces.Count(p => p.body.isKinematic)}; held {pieces.Count(p => p.physics != null && p.physics.isHeld)}");
        Check(assembly.bondCount == PentamerAssembly.k_CapsidEdges && assembly.closed,
            $"12 pentamers put where they sit in the capsid: {assembly.bondCount} edges ({heldFast} held fast), {assembly.status}");
        var ends = Enumerable.Range(0, assembly.bondCount).Select(i => assembly.Bond(i).heldUntil - assembly.clock).OrderBy(t => t).ToList();
        Check(ends.Count > 0 && Mathf.Abs(ends[0] - movie.bindingTime) < 0.5f && ends.Last() > 2f * movie.bindingTime - 0.5f,
            $"their holds run one after the other: the first ends in {ends.FirstOrDefault():0} s, the last in {ends.LastOrDefault():0} s");
        int joints = pieces.Sum(p => p.GetComponents<FixedJoint>().Length);
        Check(joints == heldFast, $"{joints} joints hold them fast");
        container.SetTemperature(TunnelContainer.k_RoomTemperature);
        yield return MovieSeconds(assembly, movie.bindingTime + 1f, 30f);
        int afterHeld = Enumerable.Range(0, assembly.bondCount).Count(i => assembly.Bond(i).held);
        Check(assembly.holdsEnded > 0 && assembly.bondCount - afterHeld > 0,
            $"after {movie.bindingTime:0} s at 20 °C {assembly.holdsEnded} holds ended; {assembly.bondCount - afterHeld} edges held by magnets only, {afterHeld} fast; {assembly.status}");
        yield return MovieSeconds(assembly, 10f, 30f);
        Note($"10 s later: {assembly.status} ({assembly.knockedApart} knocked apart)");

        // Play again lets every edge go and puts the 12 back where they were at Start.
        movie.PlayAgain();
        yield return Fixed(2);
        Check(assembly.bondCount == 0 && pieces.All(p => p == null || p.GetComponents<FixedJoint>().Length == 0), $"Play again: every edge let go ({movie.state})");
        float waited = Time.realtimeSinceStartup;
        while (!movie.isPlaying && Time.realtimeSinceStartup - waited < 15f)
            yield return null;
        yield return Fixed(3);
        pieces = assembly.inside.ToList();
        Check(movie.isPlaying && pieces.Count == PentamerAssembly.k_Count, $"and it plays again with {pieces.Count} pentamers");

        // Magnets alone: two pentamers near their places, no heat, the rest out of the way.
        container.SetTemperature(0f);
        foreach (var p in pieces.Skip(2))
            TunnelContainer.RemoveForEveryone(p.gameObject);
        yield return Fixed(2);
        yield return null;
        var a = pieces[0];
        var b = pieces[1];
        int wall0 = 0;
        Place(a, new Pose(centre, Quaternion.identity));
        Physics.SyncTransforms();
        var near = PentamerAssembly.Target(a, wall0 * 5);
        // Straight out from the wall the two share, so its + and − stay facing the other's − and +.
        var outward = (a.transform.rotation * a.WallNormal(wall0)).normalized;
        // Well beyond where it counts as come together.
        float gap = 1.6f * assembly.AlignDistance(a);
        Place(b, new Pose(near.position + outward * gap, near.rotation));
        Physics.SyncTransforms();
        int formedBefore = assembly.formed;
        float startDistance = PentamerAssembly.OutOfLine(a, b, wall0 * 5).distance;
        yield return MovieSeconds(assembly, 3f, 20f);
        var (distance, angle) = PentamerAssembly.OutOfLine(a, b, wall0 * 5);
        Check(assembly.formed > formedBefore && assembly.bondCount == 1,
            $"magnets alone pull a pentamer {startDistance * 100f:0.0} cm from its place into it: {assembly.formed - formedBefore} edge formed ({distance * 100f:0.0} cm, {angle:0}° from its place)");

        // A hard blow knocks it apart.
        int knocked = assembly.knockedApart;
        // 4 m/s in one step: holding them together would take about 5 times the force the hold takes (2 m/s, about 1.25
        // times, is too near the limit for the physics solver to break it every time).
        b.body.AddForce(outward * (b.body.mass * 4f), ForceMode.Impulse);
        yield return MovieSeconds(assembly, 1f, 10f);
        Check(assembly.knockedApart > knocked && assembly.bondCount == 0, $"a hard blow knocks the edge apart ({assembly.knockedApart - knocked} knocked apart)");

        // Turned over (half a turn about the shared wall's normal through the middle of the edge, so it is still on
        // its own side of the wall, outside in): + sits on + and − on −.
        yield return MovieSeconds(assembly, 2f, 10f); // their rest after coming apart
        Place(a, new Pose(centre, Quaternion.identity));
        Physics.SyncTransforms();
        near = PentamerAssembly.Target(a, wall0 * 5);
        outward = (near.position - a.transform.position).normalized;
        var edgeMiddle = Vector3.zero;
        for (int i = 0; i < a.count; i++)
            if (a.Wall(i) == wall0)
                edgeMiddle += a.WorldPosition(i) / 2f;
        var turn = Quaternion.AngleAxis(180f, a.transform.rotation * a.WallNormal(wall0));
        var flippedPosition = edgeMiddle + turn * (near.position - edgeMiddle);
        var flipped = turn * near.rotation;
        near = new Pose(flippedPosition, near.rotation);
        Place(b, new Pose(near.position + outward * gap, flipped));
        Physics.SyncTransforms();
        float flippedEnergy;
        {
            Place(b, new Pose(near.position, flipped));
            Physics.SyncTransforms();
            flippedEnergy = Energy(a, b);
            Place(b, new Pose(near.position + outward * gap, flipped));
            Physics.SyncTransforms();
        }
        formedBefore = assembly.formed;
        float flippedStart = (b.worldCentre - a.worldCentre).magnitude;
        yield return MovieSeconds(assembly, 3f, 20f);
        float flippedEnd = (b.worldCentre - a.worldCentre).magnitude;
        Check(flippedEnergy > 0f && assembly.formed == formedBefore && flippedEnd >= flippedStart,
            $"one turned over at the same place: magnets' energy {flippedEnergy:+0.000;-0.000} /Å (pushes), no edge formed; they went from {flippedStart * 100f:0.0} to {flippedEnd * 100f:0.0} cm apart");

        // Another movie lets every edge go.
        Place(a, new Pose(centre, Quaternion.identity));
        Physics.SyncTransforms();
        near = PentamerAssembly.Target(a, wall0 * 5);
        Place(b, new Pose(near.position, near.rotation));
        Physics.SyncTransforms();
        yield return Fixed(3);
        int before = assembly.bondCount;
        movie.SetMovie(MovieDefinition.AntibodyAction);
        yield return Fixed(3);
        Check(before == 1 && assembly.bondCount == 0 && !assembly.active && b.GetComponents<FixedJoint>().Length == 0,
            $"choosing Antibody action lets go of {before} edge and stops the magnets");
        float left = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - left < 0.7f)
            yield return null;
        Check(Mathf.Approximately(b.physics.densityFactor, 1f) && Mathf.Approximately(b.physics.motionTimeScale, 1f),
            "out of the movie a pentamer weighs and moves as any molecule");
        TunnelContainer.RemoveForEveryone(a.gameObject);
        TunnelContainer.RemoveForEveryone(b.gameObject);
        yield return Fixed(2);

        // Capped: the 12 capped pentamers, which close and freeze into one capsid.
        var frozen = FrozenCapsid(Check, Note, box, movie, container, assembly, charges, shared);
        while (frozen.MoveNext()) // stepped here, so the test's report catches what goes wrong in it
            yield return frozen.Current;

        // A timed run from scattered pentamers at 20 °C (reported, not judged).
        if (runSeconds <= 0f)
            yield break;
        movie.SetMovie(MovieDefinition.PoliovirusAssembly);
        container.SetTemperature(TunnelContainer.k_RoomTemperature);
        yield return Fixed(2);
        movie.StartMovie();
        yield return Fixed(5);
        Check(movie.isPlaying && assembly.inside.Count == PentamerAssembly.k_Count, $"Start again in the emptied box: {assembly.inside.Count} pentamers");
        Time.timeScale = 4f;
        var started = Time.realtimeSinceStartup;
        var lines = new StringBuilder();
        int largest = 0;
        for (float t = 15f; t <= runSeconds; t += 15f)
        {
            yield return MovieSeconds(assembly, 15f, 60f);
            var (n, e) = assembly.Largest();
            largest = Mathf.Max(largest, n);
            lines.Append($" {assembly.clock:0} s: {n}/{e}");
            if (assembly.closed)
                break;
        }
        Time.timeScale = 1f;
        Check(assembly.inside.Count == PentamerAssembly.k_Count, $"after the run all {assembly.inside.Count} pentamers are still in the box");
        Note($"timed run, {container.motion}, hold {movie.bindingTime:0} s, charge size {movie.siteDiameter * 100f:0}%: largest piece (pentamers/edges) at{lines}; " +
            $"{assembly.formed} edges formed, {assembly.knockedApart} knocked apart, {assembly.holdsEnded} holds ended; largest ever {largest}; " +
            $"{(assembly.closed ? "the capsid closed" : "not closed")} ({Time.realtimeSinceStartup - started:0} s real time)");
    }
}
