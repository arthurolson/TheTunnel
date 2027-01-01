using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Setting = TunnelRibosome.Setting;
using Binder = TunnelRibosome.Binder;

/// <summary>
/// Checks the Ribosome assembly movie (see <see cref="TunnelRibosome"/> and <see cref="MovieDefinition.RibosomeAssembly"/>)
/// in the Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>it is the eleventh built-in movie, and the Box and Sphere containers carry it, with the four domains of the 16S
/// rRNA, their apart shape and the twenty proteins;</item>
/// <item>the order: every protein once, by binding time from the rates on slide 3, none before the proteins it needs,
/// the first four fast primary binders, the body's proteins before any of the head's (5' to 3'), and the clock's
/// landings in that order;</item>
/// <item>choosing it shows the 16S rRNA, its pieces apart, and all twenty proteins swimming free round it, clear of it,
/// all inside the box, named, and brings out its menu with its Step slider (Speed and Turn are on the box);</item>
/// <item>Step: that many proteins land, in order, coloured by class, inside the box, each on the rRNA it holds and
/// pulling it in, so their domains close up and the head stays apart, while the rest swim on; stepping back sends the
/// last ones back to the swim;</item>
/// <item>Start goes on from the step set by the slider, through the steps by itself, faster at a higher Speed; at the last step every protein is in its
/// place in the finished subunit and every domain folded, and the menu says it is complete;</item>
/// <item>the check row hides and shows the names; the Turn slider on the box turns it round; Play again goes back to the start;</item>
/// <item>choosing another movie takes it all away; in a session the step is shared from the host.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Ribosome Assembly (in Play mode); logs PASS or FAIL with the tag [Ribosome].
/// </summary>
static class RibosomeEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Ribosome Assembly (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Ribosome] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Ribosome Assembly");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Ribosome] Ribosome assembly test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Ribosome] Ribosome assembly test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        CheckOrder(Check);
        foreach (bool ball in new[] { false, true })
        {
            GameObject made = null;
            var body = Body(Check, go => made = go, shared, ball);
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
            if (made == null)
                continue;
            if (made.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned)
                networkObject.Despawn(true);
            else
                Object.Destroy(made);
            yield return null;
            Check(!Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.EndsWith("30S subunit")), "and nothing of it is left once the container goes");
        }
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    // The order the proteins bind in, against the assembly map.
    static void CheckOrder(System.Action<bool, string> Check)
    {
        var order = TunnelRibosome.order.ToList();
        Check(order.Count == 20 && order.Distinct().Count() == 20 && TunnelRibosome.k_ProteinNames.All(order.Contains), $"the order has each of S2 to S21 once: {string.Join(" ", order)}");
        var before = new HashSet<string>();
        var late = new List<string>();
        foreach (var protein in order)
        {
            if (!TunnelRibosome.Of(protein).needs.All(before.Contains))
                late.Add(protein);
            before.Add(protein);
        }
        Check(late.Count == 0, "no protein comes before those it needs" + (late.Count > 0 ? $" (wrong: {string.Join(", ", late)})" : ""));
        Check(TunnelRibosome.Total(Binder.Primary) == 6 && TunnelRibosome.Total(Binder.Secondary) == 6 && TunnelRibosome.Total(Binder.Tertiary) == 8
            && order.Where(p => TunnelRibosome.Of(p).binder == Binder.Primary).All(p => TunnelRibosome.Of(p).needs.Length == 0)
            && order.Where(p => TunnelRibosome.Of(p).binder != Binder.Primary).All(p => TunnelRibosome.Of(p).needs.Length > 0),
            "six primary binders need nothing, the six secondary and eight tertiary need others first");
        Check(order.Take(4).All(p => TunnelRibosome.Of(p).binder == Binder.Primary && TunnelRibosome.Of(p).perMinute >= 20f), "the first four are fast primary binders (20 or more a minute)");
        bool byTime = true, rates = true;
        for (int i = 0; i < order.Count; i++)
        {
            var p = TunnelRibosome.Of(order[i]);
            float m = TunnelRibosome.BindMinutes(p.name);
            byTime &= i == 0 || m >= TunnelRibosome.BindMinutes(order[i - 1]);
            rates &= p.perMinute <= 0f || m >= 1f / p.perMinute - 1e-4f;
            rates &= p.needs.All(n => TunnelRibosome.BindMinutes(n) < m);
        }
        Check(byTime && rates, "the order is by binding time: each at one over its rate on slide 3, or just after those it needs");
        var body = new[] { "S4", "S16", "S17", "S20" };
        var headProteins = new[] { "S3", "S7", "S9", "S10", "S13", "S14", "S19" };
        Check(body.Max(p => order.IndexOf(p)) < headProteins.Min(p => order.IndexOf(p)), "the body's proteins (S4, S16, S17, S20) land before any of the head's (5' to 3')");
        bool clock = TunnelRibosome.BindSeconds(1) >= TunnelRibosome.k_FirstSeconds - 0.01f && Mathf.Abs(TunnelRibosome.BindSeconds(20) - TunnelRibosome.k_LastSeconds) < 2f;
        for (int n = 1; n < 20; n++)
            clock &= TunnelRibosome.StepSeconds(n) >= TunnelRibosome.k_LeastGap - 0.01f;
        Check(clock, $"the clock: first landing at {TunnelRibosome.BindSeconds(1):0.0} s, last at {TunnelRibosome.BindSeconds(20):0} s at the default speed, never two within {TunnelRibosome.k_LeastGap} s; "
            + $"S15 at {TunnelRibosome.BindSeconds(order.IndexOf("S15") + 1):0} s, S12 at {TunnelRibosome.BindSeconds(order.IndexOf("S12") + 1):0} s");
    }

    static IEnumerator Frames(int n)
    {
        int until = Time.frameCount + n;
        float end = Time.realtimeSinceStartup + 30f;
        while (Time.frameCount < until && Time.realtimeSinceStartup < end)
            yield return null;   // n frames the game drew, not n steps of the test
    }

    // Waits up to 'seconds' until 'done' is true. The seconds are the movie's own: a frame moves it on by 0.1 s at most,
    // so a slow Editor (in the background, on battery) makes it slower too. Never longer than two minutes by the clock.
    static IEnumerator Until(System.Func<bool> done, float seconds)
    {
        float ran = 0f, end = Time.realtimeSinceStartup + 120f;
        int frame = Time.frameCount;
        while (ran < seconds && Time.realtimeSinceStartup < end && !done())
        {
            yield return null;
            if (Time.frameCount == frame)
                continue;   // the test can be stepped more often than the game draws frames: count each frame once
            frame = Time.frameCount;
            ran += Mathf.Min(Time.deltaTime, 0.1f);
        }
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<GameObject> made, bool shared, bool ball)
    {
        string on = ball ? "sphere: " : "box: ";
        var builtIn = MovieDefinition.BuiltIn;
        Check(builtIn.Count >= 11 && builtIn[10].ribosome && !builtIn[10].transthyretin && !builtIn[10].piezo && !builtIn[10].clicks
            && MovieDefinition.IsBuiltInId(MovieDefinition.k_RibosomeAssemblyId) && builtIn.Count(m => m.ribosome) == 1, on + "it is the eleventh built-in movie");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var prefab = ball ? registry.containerSphere : registry.containerBox;
        var carried = prefab.GetComponent<TunnelRibosome>();
        var so = carried != null ? new SerializedObject(carried) : null;
        bool meshes = so != null && so.FindProperty("m_Material").objectReferenceValue != null && so.FindProperty("m_FadeMaterial").objectReferenceValue != null
            && so.FindProperty("m_Domains").arraySize == 4 && so.FindProperty("m_Proteins").arraySize == 20 && so.FindProperty("m_ProteinDomains").arraySize == 20;
        var shapes = so?.FindProperty("m_Shapes").objectReferenceValue as TunnelRibosomeShapes;
        if (meshes)
        {
            var domainMeshes = Enumerable.Range(0, 4).Select(i => so.FindProperty("m_Domains").GetArrayElementAtIndex(i).objectReferenceValue as Mesh).ToArray();
            meshes &= shapes != null && shapes.Fits(domainMeshes, 20) && shapes.apart.Any(a => a.magnitude > 20f)
                && Enumerable.Range(0, 20).All(p => shapes.held.Contains(p) && shapes.anchors.Skip(p * 6).Take(6).Any(r => r >= 0));
        }
        Check(meshes, on + "the container carries it: four rRNA domains, their apart shape (every protein holding some rRNA and riding it), twenty proteins, materials");

        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(prefab, at, Quaternion.Euler(0f, 30f, 0f));
        made(box);
        box.transform.localScale = Vector3.one * 0.45f;
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        container.Resize(Vector3.one * 0.45f);
        yield return null;
        var movie = container.movie;
        var ribosome = box.GetComponent<TunnelRibosome>();
        if (ribosome == null || movie == null)
        {
            Check(false, on + "it has its movie");
            yield break;
        }
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.RibosomeAssembly);
        yield return Until(() => ribosome.shown != null, 3f);
        yield return Frames(5);
        yield return new WaitForSecondsRealtime(0.4f);
        Check(ribosome.active && ribosome.namesShown && ribosome.step == 0 && movie.state == TunnelMovie.State.Ready, on + $"chosen: ready, step 0, names on ({movie.message})");
        Check(container.temperature > 0f, on + "a new container, with no heat, is warmed to 20 °C (nothing would move at absolute zero)");
        Check(ribosome.shown != null && ribosome.shownBound == 0 && ribosome.shownCount == (20, 20) && Enumerable.Range(0, 4).All(d => ribosome.ShownFold(d) < 0.05f),
            on + $"the 16S rRNA is there, its pieces apart, and all twenty proteins free and named ({ribosome.shownCount.proteins} drawn, {ribosome.shownCount.names} names, {ribosome.shownBound} landed)");
        // As slide 4 begins: the body alone; the other domains come in with the first protein that holds them.
        var landing = TunnelRibosome.order.ToList();
        Check(ribosome.DomainComesAt(0) == 0 && ribosome.DomainComesAt(1) == landing.IndexOf("S8") + 1 && ribosome.DomainComesAt(2) == landing.IndexOf("S7") + 1
            && ribosome.DomainComesAt(3) == landing.IndexOf("S20") + 1,
            on + $"the body is there from the start; S20 brings in the 3' minor domain (step {ribosome.DomainComesAt(3)}), S8 the platform (step {ribosome.DomainComesAt(1)}), S7 the head (step {ribosome.DomainComesAt(2)})");
        Check(ribosome.ShownDomain(0) == (1f, true) && Enumerable.Range(1, 3).All(d => ribosome.ShownDomain(d) == (0f, false)),
            on + "at step 0 only the body (the 5' domain) is drawn");
        // Every bit of the rRNA, apart and jostling, inside the container.
        float outside = 0f;
        foreach (var filter in ribosome.shown.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("16S")))
            foreach (var v in filter.sharedMesh.vertices)
            {
                var local = container.transform.InverseTransformPoint(filter.transform.TransformPoint(v));   // -0.5 to 0.5 inside
                outside = Mathf.Max(outside, ball ? local.magnitude : Mathf.Max(Mathf.Abs(local.x), Mathf.Max(Mathf.Abs(local.y), Mathf.Abs(local.z))));
            }
        Check(outside > 0f && outside < 0.5f, on + $"all of it inside the {(ball ? "sphere" : "box")} ({outside * 200f:0}% of the way to its wall at most)");
        // The free proteins: inside too, clear of the rRNA, and swimming.
        var proteinsNow = TunnelRibosome.k_ProteinNames.Select(p => ribosome.ShownProtein(p)).ToArray();
        float worstFree = 0f;
        foreach (var r in proteinsNow)
            foreach (var corner in new[] { r.bounds.min, r.bounds.max, r.bounds.center })
            {
                var local = container.transform.InverseTransformPoint(corner);
                worstFree = Mathf.Max(worstFree, ball ? (container.transform.InverseTransformPoint(r.bounds.center).magnitude) : Mathf.Max(Mathf.Abs(local.x), Mathf.Max(Mathf.Abs(local.y), Mathf.Abs(local.z))));
            }
        Check(worstFree < 0.53f, on + $"they are all inside it ({worstFree * 200f:0}% of the way to its wall at most, by their bounds)");
        var rnaApart = ribosome.shown.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("16S"))
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToArray();
        var reachOf = new SerializedObject(ribosome).FindProperty("m_ProteinReaches");
        float closest = float.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            var c = proteinsNow[i].bounds.center;
            float r = reachOf.GetArrayElementAtIndex(i).floatValue * ribosome.Scale();
            closest = Mathf.Min(closest, rnaApart.Min(v => (v - c).magnitude) / r);
        }
        Check(closest > 0.45f, on + $"and clear of the rRNA (the nearest comes within {closest * 100f:0}% of its own reach of it)");
        var wasAt = proteinsNow.Select(r => r.transform.position).ToArray();
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Frames(10);
        float swum = Enumerable.Range(0, 20).Max(i => (proteinsNow[i].transform.position - wasAt[i]).magnitude) / ribosome.Scale();
        Check(swum > 2f, on + $"and they swim ({swum:0} Å the most any moved in half a second)");
        var panel = movie.panel;
        string Labels() => panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(Labels().Contains("■  Proteins' names") && Labels().Contains("Step 0 of 20"), on + "the check row reads Proteins' names, on; the menu says step 0");
        var menu = panel != null ? panel.transform.Find("Ribosome Menu") : null;
        var sliders = menu != null ? menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(menu != null && menu.gameObject.activeInHierarchy && sliders.Length == 1 && sliders.All(x => x.interactable)
            && Mathf.Approximately(sliders[0].maxValue, TunnelRibosome.steps), on + $"its menu is out with {sliders.Length} slider, Step up to {TunnelRibosome.steps}");
        Check(new[] { "Click Menu", "Piezo Menu", "Transthyretin Menu" }.All(n => panel == null || panel.transform.Find(n) == null || !panel.transform.Find(n).gameObject.activeInHierarchy),
            on + "the Click, Piezo and Transthyretin menus are not");

        // Five steps by the slider.
        if (sliders.Length == 1)
            sliders[0].value = 5f;
        else
            ribosome.Set(Setting.Step, 5);
        var order = TunnelRibosome.order;
        yield return Until(() => order.Take(5).All(p => ribosome.ShownHeld(p) >= 1f), 9f);
        Check(ribosome.step == 5 && order.Take(5).All(p => ribosome.ShownIn(p) >= 1f) && order.Skip(5).All(p => ribosome.ShownIn(p) == 0f) && ribosome.shownBound == 5 && ribosome.shownCount == (20, 20),
            on + $"Step 5: the first five ({string.Join(", ", order.Take(5))}) have landed; the other fifteen swim on");
        Check(order.Take(5).All(p => ribosome.ShownHeld(p) >= 1f), on + "and each has pulled in the rRNA it holds");
        // Each one drawn on the rRNA as it is drawn now (its surface's middle no further from the nearest rRNA than its own reach).
        var rnaNow = ribosome.shown.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("16S"))
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToArray();
        var reaches = new SerializedObject(ribosome).FindProperty("m_ProteinReaches");
        float worst = 0f;
        foreach (var p in order.Take(5))
        {
            var centre = ribosome.ShownProtein(p).bounds.center;
            float nearest = rnaNow.Min(v => (v - centre).magnitude) / ribosome.Scale();
            worst = Mathf.Max(worst, nearest / reaches.GetArrayElementAtIndex(System.Array.IndexOf(TunnelRibosome.k_ProteinNames, p)).floatValue);
        }
        Check(rnaNow.Length > 0 && worst < 1f, on + $"they sit on the rRNA, not off it (nearest rRNA at {worst * 100f:0}% of a protein's reach at most)");
        var colour = ribosome.ShownProtein(order[0]).GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        colour.GetPropertyBlock(block);
        var tint = block.GetColor("_Color");
        Check(tint.r > tint.b * 2f, on + $"{order[0]} is drawn red, a primary binder");
        float half = 0.225f;
        bool inside = order.Take(5).All(p =>
        {
            var local = box.transform.InverseTransformPoint(ribosome.ShownProtein(p).transform.position);
            return ball ? local.magnitude * 0.45f < half : Mathf.Max(Mathf.Abs(local.x), Mathf.Max(Mathf.Abs(local.y), Mathf.Abs(local.z))) * 0.45f < half;
        });
        Check(inside, on + "they are inside it");
        Check(ribosome.ShownFold(0) > 0.6f && ribosome.ShownFold(2) < 0.2f, on + $"the 5' domain has closed up round them ({ribosome.ShownFold(0):0.00}); the head is still apart ({ribosome.ShownFold(2):0.00})");
        Check(ribosome.ShownDomain(1) == (1f, true) && ribosome.ShownDomain(3) == (1f, true) && ribosome.ShownDomain(2) == (0f, false),
            on + "the platform and the 3' minor domain have faded in with S8 and S20; the head isn't there yet");
        yield return new WaitForSecondsRealtime(0.4f);
        Check(Labels().Contains($"Step 5 of 20: {order[4]} binds"), on + "the menu says what has just bound");

        // Back two.
        ribosome.Set(Setting.Step, 3);
        yield return Until(() => ribosome.ShownIn(order[3]) == 0f && ribosome.ShownIn(order[4]) == 0f, 8f);
        Check(ribosome.shownBound == 3 && ribosome.shownCount.proteins == 20 && ribosome.ShownIn(order[2]) >= 1f, on + "stepping back to 3 sends the last two back to the swim");
        Check(ribosome.ShownDomain(1) == (0f, false) && ribosome.ShownDomain(3) == (1f, true), on + "and the platform fades out with S8; the 3' minor domain stays with S20");

        // Start goes on from the step the slider set, through the steps by itself.
        ribosome.Set(Setting.Speed, 100);
        movie.StartMovie();
        yield return Frames(2);
        Check(movie.state == TunnelMovie.State.Playing && ribosome.step == 3, on + $"Start: goes on from step 3, playing ({movie.message})");
        yield return Until(() => ribosome.step >= 5, 15f);
        Check(ribosome.step >= 5, on + $"it goes on by itself: step {ribosome.step} after a few seconds at 100%");

        // The end, by the slider.
        ribosome.Set(Setting.Step, TunnelRibosome.steps);
        yield return Until(() => TunnelRibosome.k_ProteinNames.All(p => ribosome.ShownHeld(p) >= 1f), 8f);
        yield return Frames(2);
        Check(ribosome.complete && TunnelRibosome.k_ProteinNames.All(p => ribosome.ShownIn(p) >= 1f) && Enumerable.Range(0, 4).All(d => ribosome.ShownFold(d) > 0.999f),
            on + "the last step: all twenty in, every domain closed up");
        Check(Enumerable.Range(0, 4).All(d => ribosome.ShownDomain(d) == (1f, true)), on + "and all four domains drawn, solid");
        var root = ribosome.shown.transform;
        float off = 0f;
        var middles = new SerializedObject(ribosome).FindProperty("m_ProteinMiddles");
        for (int i = 0; i < 20; i++)
            off = Mathf.Max(off, (ribosome.ShownProtein(TunnelRibosome.k_ProteinNames[i]).transform.position - root.TransformPoint(middles.GetArrayElementAtIndex(i).vector3Value)).magnitude);
        Check(off < 0.002f, on + $"every protein in its place in the finished subunit, give or take its jostling ({off * 1000f:0.0} mm off at most)");
        // Where each protein is drawn, not only where its transform is: its surface round its middle, on the rRNA
        // (the middle is its atoms' mean, the box round its surface a little off that; up to 15 Å allowed).
        float drawn = 0f;
        for (int i = 0; i < 20; i++)
            drawn = Mathf.Max(drawn, (ribosome.ShownProtein(TunnelRibosome.k_ProteinNames[i]).bounds.center - root.TransformPoint(middles.GetArrayElementAtIndex(i).vector3Value)).magnitude);
        Check(drawn < 15f * ribosome.Scale(), on + $"and drawn there, on the rRNA, not out in space ({drawn / ribosome.Scale():0} Å off at most)");
        yield return new WaitForSecondsRealtime(0.4f);
        Check(Labels().Contains("The 30S subunit is complete"), on + "and the menu says the subunit is complete");

        // Names, turn.
        movie.SetShowSites(false);
        yield return Frames(3);
        Check(!ribosome.namesShown && ribosome.shownCount == (20, 0), on + "the check row off hides the names");
        movie.SetShowSites(true);
        var turnBefore = root.rotation;
        var turnSlider = panel != null && panel.transport != null ? panel.transport.turnSlider : null;
        if (turnSlider != null)
            turnSlider.value = 90f; // the Turn slider on the box
        else
            ribosome.Set(Setting.Turn, 90);
        yield return Until(() => Quaternion.Angle(root.rotation, turnBefore) > 89f, 3f);
        Check(turnSlider != null && ribosome.Get(Setting.Turn) == 90, on + "the Turn slider on the box sets Turn");
        Check(Quaternion.Angle(root.rotation, turnBefore) > 89f && Quaternion.Angle(root.rotation, turnBefore) < 91f, on + "Turn 90 turns it round by 90°");

        if (shared)
            Check(ribosome.IsSpawned && ribosome.step == TunnelRibosome.steps, on + "in a session the step is the shared one");

        // Play again, another movie.
        movie.PlayAgain();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing && ribosome.step == 0, on + "Play again goes back to the start (the rRNA apart, every protein free) and plays");
        movie.SetMovie(MovieDefinition.TafamidisTransthyretin);
        yield return Frames(3);
        Check(!ribosome.active && ribosome.shown == null, on + "choosing another movie takes it away");
    }
}
