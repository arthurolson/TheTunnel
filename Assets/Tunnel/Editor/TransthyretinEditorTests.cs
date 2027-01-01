using System.Collections;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Kind = TunnelTransthyretin.Kind;
using Setting = TunnelTransthyretin.Setting;

/// <summary>
/// Checks the Tafamidis and transthyretin movie (see <see cref="TunnelTransthyretin"/> and
/// <see cref="MovieDefinition.TafamidisTransthyretin"/>) in the Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>it is the tenth built-in movie, and the Box and Sphere containers carry it with its meshes;</item>
/// <item>choosing it turns tafamidis off (the check row says so), brings out its menu with three sliders (Speed is on the box), and shows
/// transthyretin and a short piece of amyloid before Start; the graph stands above the box;</item>
/// <item>Start: a transthyretin falls apart into two pairs, four copies, four misfolded ones, and the amyloid grows by
/// four, each step fading into the next; a new transthyretin takes its place; everything stays inside the box;</item>
/// <item>tafamidis let in goes into the sites, at most two on each, and is counted right; one holding it falls apart 25
/// times less often; one brought to a site by hand goes in; taken away, all of it goes;</item>
/// <item>one that falls apart all the same lets its tafamidis go;</item>
/// <item>once the amyloid fills the floor nothing more falls apart, and the menu says it is full and to play again;</item>
/// <item>Play again starts from the first amyloid and keeps the run before on the graph; the sliders change what is
/// there; choosing another movie takes it all away;</item>
/// <item>in a session, the host shares every molecule and the graph.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Transthyretin (in Play mode); logs PASS or FAIL with the tag [TTR].
/// </summary>
static class TransthyretinEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Transthyretin (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[TTR] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Transthyretin");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [TTR] Transthyretin test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[TTR] Transthyretin test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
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
            Check(!Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.Contains("Amyloid graph") || t.name.StartsWith("Container") && t.name.Contains("Tetramer")),
                "and nothing of it is left once the container goes");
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

    // Waits up to 'seconds' until 'done' is true; 'each' runs every frame meanwhile. The seconds are the movie's own: a
    // frame moves it on by 0.05 s at most, so a slow Editor (in the background, on battery) makes it slower too. Never
    // longer than two minutes by the clock.
    static IEnumerator Until(System.Func<bool> done, float seconds, System.Action each = null)
    {
        float ran = 0f, end = Time.realtimeSinceStartup + 120f;
        while (ran < seconds && Time.realtimeSinceStartup < end && !done())
        {
            each?.Invoke();
            yield return null;
            ran += Mathf.Min(Time.deltaTime, 0.05f);
        }
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<GameObject> made, bool shared, bool ball)
    {
        string on = ball ? "sphere: " : "box: ";
        Check(MovieDefinition.BuiltIn.Count >= 10 && MovieDefinition.BuiltIn[9].transthyretin && !MovieDefinition.BuiltIn[9].piezo && !MovieDefinition.BuiltIn[9].clicks
            && MovieDefinition.IsBuiltInId(MovieDefinition.k_TafamidisTransthyretinId), on + "it is the tenth built-in movie");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var prefab = ball ? registry.containerSphere : registry.containerBox;
        var carried = prefab.GetComponent<TunnelTransthyretin>();
        var so = carried != null ? new SerializedObject(carried) : null;
        Check(so != null && new[] { "m_Material", "m_FlashMaterial", "m_GraphMaterial", "m_LineMaterial", "m_Misfolded", "m_Drug", "m_Fibril", "m_FibrilEnd" }
            .All(p => so.FindProperty(p).objectReferenceValue != null) && so.FindProperty("m_Tetramers").arraySize == 4, on + "the container carries it, with its meshes and materials");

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
        var ttr = box.GetComponent<TunnelTransthyretin>();
        if (ttr == null || movie == null)
        {
            Check(false, on + "it has its movie");
            yield break;
        }
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.TafamidisTransthyretin);
        yield return Until(() => ttr.Count(Kind.Tetramer) > 0, 3f);
        yield return new WaitForSecondsRealtime(0.4f);
        Check(ttr.active && !ttr.drugIn && movie.state == TunnelMovie.State.Ready, on + $"chosen: ready, no tafamidis ({movie.message})");
        Check(ttr.Count(Kind.Tetramer) == TunnelTransthyretin.k_DefaultTetramers && ttr.amyloid == TunnelTransthyretin.k_Seed && ttr.layersShown == ttr.amyloid
            && ttr.shownCount == ttr.particles.Count, on + $"before Start, {ttr.shownCount} transthyretins and {ttr.layersShown} layers of amyloid are there already");
        var still = ttr.particles[0].position;
        yield return Frames(5);
        Check((ttr.particles[0].position - still).magnitude < 1e-4f, on + "and hold still");
        var panel = movie.panel;
        string Labels() => panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(Labels().Contains("□  Tafamidis"), on + "the check row reads Tafamidis, off");
        var menu = panel != null ? panel.transform.Find("Transthyretin Menu") : null;
        var sliders = menu != null ? menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(menu != null && menu.gameObject.activeInHierarchy && sliders.Length == 3 && sliders.All(x => x.interactable), on + $"its menu is out with {sliders.Length} sliders");
        Check(new[] { "Click Menu", "Piezo Menu" }.All(n => panel == null || panel.transform.Find(n) == null || !panel.transform.Find(n).gameObject.activeInHierarchy), on + "the Click and Piezo menus are not");
        var graph = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.Contains("Amyloid graph")).ToArray();
        Check(graph.Length == 1 && graph[0].position.y > box.transform.position.y + 0.225f, on + "the graph stands above it");

        // Falls apart: two pairs, four copies, misfolded, amyloid.
        movie.StartMovie();
        ttr.Set(Setting.Speed, 100);
        ttr.Set(Setting.Unsteady, 10);
        yield return Frames(2);
        Check(movie.state == TunnelMovie.State.Playing && ttr.amyloid == TunnelTransthyretin.k_Seed, on + $"Start: {movie.message}");
        int before = ttr.amyloid, fell = ttr.fallenApart, heard = ttr.fallsHeard;
        ttr.FallApartNow(ttr.particles.First(p => p.kind == (byte)Kind.Tetramer).id);
        Check(ttr.Count(Kind.Dimer) == 2 && ttr.fallenApart == fell + 1 && ttr.fallsHeard == heard + 1, on + "one falls apart into its two pairs, and it is heard");
        int copies = 0, misfolded = 0, folding = 0, leaving = 0, arriving = 0;
        float worst = 0f;
        void Watch()
        {
            copies = Mathf.Max(copies, ttr.Count(Kind.Copy));
            misfolded = Mathf.Max(misfolded, ttr.Count(Kind.Misfolded));
            folding = Mathf.Max(folding, ttr.fading.folding);
            leaving = Mathf.Max(leaving, ttr.fading.leaving);
            arriving = Mathf.Max(arriving, ttr.fading.arriving);
            foreach (var p in ttr.particles)
                worst = Mathf.Max(worst, ball ? p.position.magnitude : Mathf.Max(Mathf.Abs(p.position.x), Mathf.Max(Mathf.Abs(p.position.y), Mathf.Abs(p.position.z))));
        }
        int falls() => ttr.fallenApart - fell;
        yield return Until(() => ttr.amyloid >= before + 4, 30f, Watch);
        Check(copies >= 2 && misfolded >= 1, on + $"the pairs part into copies (up to {copies} at once), which lose their shape (up to {misfolded})");
        Check(ttr.amyloid >= before + 4 && ttr.amyloid <= before + 4 * falls(), on + $"and join the amyloid: {before} copies, now {ttr.amyloid} ({falls()} fell apart)");
        yield return Frames(2);
        Check(ttr.layersShown == ttr.amyloid, on + $"drawn as {ttr.layersShown} layers");
        yield return Until(() => ttr.fading == (0, 0, 0), 4f, Watch);
        Check(folding >= 1 && leaving >= 1 && arriving >= 1, on + $"each step fades into the next: up to {folding} losing their shape at once, {leaving} joining, {arriving} new layers");
        Check(ttr.fading == (0, 0, 0) && ttr.layersShown == ttr.amyloid, on + "and nothing is left half faded");
        yield return Until(() => ttr.Count(Kind.Tetramer) == TunnelTransthyretin.k_DefaultTetramers, 6f, Watch);
        Check(ttr.Count(Kind.Tetramer) == TunnelTransthyretin.k_DefaultTetramers, on + "a new transthyretin takes its place");
        Check(worst < 0.225f, on + $"everything stays inside ({worst * 100f:0.0} cm from the middle at most, of 22.5)");
        Check(ttr.graphPoints.now > 3, on + $"the graph has {ttr.graphPoints.now} points");

        // Tafamidis let in.
        movie.SetShowSites(true);
        yield return Frames(3);
        Check(ttr.drugIn && ttr.Count(Kind.Drug) + ttr.held.sites == TunnelTransthyretin.k_DefaultDrugs, on + $"tafamidis let in: {ttr.Count(Kind.Drug)} free, {ttr.held.sites} in sites");
        yield return Until(() => ttr.held.tetramers >= 4, 15f, Watch);
        Check(ttr.held.tetramers >= 4 && ttr.docksHeard >= 4, on + $"it goes in: {ttr.held.tetramers} transthyretins hold it, {ttr.held.sites} sites taken");
        Check(ttr.Count(Kind.Drug) + ttr.held.sites == TunnelTransthyretin.k_DefaultDrugs && ttr.particles.All(p => p.kind != (byte)Kind.Tetramer || p.detail <= 3), on + "none lost, none counted twice");
        Check(Mathf.Approximately(ttr.Rate(0), 25f * ttr.Rate(1)) && ttr.Rate(3) < ttr.Rate(1), on + $"holding it, one falls apart 25 times less often ({ttr.Rate(0):0.000} a second without, {ttr.Rate(1):0.0000} with)");
        yield return new WaitForSecondsRealtime(1f);
        Check(Labels().Contains("■  Tafamidis") && Labels().Contains("held by tafamidis"), on + "the menu says so");

        // By hand, into a free site.
        ttr.Set(Setting.Tafamidis, 20);
        yield return Frames(3);
        movie.Pause();
        yield return Frames(2);
        var open = ttr.particles.Where(p => p.kind == (byte)Kind.Tetramer && p.detail != 3).ToArray();
        var free = ttr.particles.Where(p => p.kind == (byte)Kind.Drug).ToArray();
        if (open.Length > 0 && free.Length > 0)
        {
            int site = (open[0].detail & 1) == 0 ? 0 : 1;
            movie.Play();
            bool In() => ttr.particles.Any(p => p.id == open[0].id && (p.detail & (1 << site)) != 0);
            yield return Until(In, 2f, () => ttr.PutAt(free[0].id, ttr.MouthOf(open[0].id, site)));
            Check(In(), on + "one brought to a site by hand goes in");
        }
        else
        {
            movie.Play();
            Check(open.Length == 0, on + "(every site was taken already: none to fill by hand)");
        }

        // One that falls apart all the same lets its tafamidis go.
        var full = ttr.particles.First(p => p.kind == (byte)Kind.Tetramer && p.detail != 0);
        int drugs = ttr.Count(Kind.Drug) + ttr.held.sites;
        ttr.FallApartNow(full.id);
        Check(ttr.Count(Kind.Drug) + ttr.held.sites == drugs, on + "one that falls apart all the same lets its tafamidis go");

        // In a session.
        if (shared)
        {
            yield return new WaitForSecondsRealtime(0.2f);
            Check(ttr.IsSpawned && Mathf.Abs(ttr.sharedCount - ttr.particles.Count) <= 1 && ttr.graphPoints.now > 3, on + $"the host shares {ttr.sharedCount} molecules and the graph's {ttr.graphPoints.now} points");
        }

        // Taken away.
        int amyloidThen = ttr.amyloid;
        movie.SetShowSites(false);
        yield return Frames(3);
        Check(ttr.Count(Kind.Drug) == 0 && ttr.held.sites == 0 && ttr.amyloid >= amyloidThen, on + "taken away, all the tafamidis goes; the amyloid stays");

        // The sliders, Play again, another movie.
        if (sliders.Length == 3)
        {
            sliders[0].value = 3f;
            yield return Until(() => ttr.Count(Kind.Tetramer) == 3, 3f);
            Check(ttr.Get(Setting.Transthyretin) == 3 && ttr.Count(Kind.Tetramer) == 3, on + "the Transthyretin slider at 3 leaves three");
        }
        yield return Until(() => ttr.graphPoints.now > 7, 6f);

        // The amyloid fills the floor: from Start it gets there by fours, stops, and says so.
        Check((TunnelTransthyretin.k_MaxLayers - TunnelTransthyretin.k_Seed) % 4 == 0, on + "from Start, the amyloid can be filled by fours");
        yield return Until(() => ttr.Count(Kind.Dimer) + ttr.Count(Kind.Copy) + ttr.Count(Kind.Misfolded) == 0 && ttr.Count(Kind.Tetramer) > 0, 12f);
        ttr.AmyloidNow(TunnelTransthyretin.k_MaxLayers - 4);
        ttr.Set(Setting.Unsteady, 100);
        yield return Until(() => ttr.full, 25f);
        int fellBy = ttr.fallenApart;
        Check(ttr.full && ttr.amyloid == TunnelTransthyretin.k_MaxLayers, on + $"the last four fill it ({ttr.amyloid} of {TunnelTransthyretin.k_MaxLayers} copies)");
        yield return new WaitForSecondsRealtime(4f);
        Check(ttr.fallenApart == fellBy && ttr.amyloid == TunnelTransthyretin.k_MaxLayers, on + "then nothing more falls apart");
        Check(Labels().Contains("The amyloid fills the floor. Play it again"), on + "and the menu says it is full, and to play again");
        movie.PlayAgain();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing && ttr.amyloid == TunnelTransthyretin.k_Seed && ttr.fallenApart == 0 && ttr.graphPoints.before > 5 && ttr.graphPoints.now <= 2,
            on + $"Play again starts anew, the run before ({ttr.graphPoints.before} points) kept on the graph");
        movie.SetMovie(MovieDefinition.PiezoChannel);
        yield return Frames(3);
        Check(!ttr.active && ttr.shownCount == 0 && ttr.particles.Count == 0 && ttr.layersShown == 0, on + "choosing another movie takes it away");
    }
}
