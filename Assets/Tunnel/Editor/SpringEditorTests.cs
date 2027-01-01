using System.Collections;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Setting = TunnelSpring.Setting;

/// <summary>
/// Checks the Spike: the spring, close up movie (see <see cref="TunnelSpring"/> and <see cref="MovieDefinition.SpikeSpring"/>)
/// in the Editor, not connected or with this Editor hosting, in a box as tall as segment 7's (45 by 70 by 45 cm) and in a
/// Sphere:
/// <list type="bullet">
/// <item>it is the thirteenth built-in movie, and the containers carry it with its two paths (from 6XKL to 6XRA, and held);</item>
/// <item>choosing it brings out its menu with two sliders (Prolines and Spring; Speed and Turn are on the box), the Antibody button (on) and the parts' names; it starts
/// native, prefusion, S1 on, the end of HR1 low beside the central helix, no antibody yet; the antibody's place is
/// the one Docs/Spike/rbd_fab_place.py found;</item>
/// <item>Start: the antibody comes in and binds S1's RBD (its tip there, inside the container, S1 on), then the spring
/// goes off: HR1 swings up, pushing S1 and the antibody off together, joins the central helix, the hinge straightens,
/// and the end of HR1 (912) stands high above it; S1 and the antibody have gone; it says so; all of it stays inside the
/// container at every point and turn;</item>
/// <item>the Spring slider by hand sets how far along it is;</item>
/// <item>2P: a fresh spike, six prolines flashing at the hinge, the hinge flashing with them; Start: the antibody binds
/// S1's RBD, and S1 and the antibody stay on while HR1 strains three times, barely moving, the hinge never straightens;
/// HexaPro: nine prolines;</item>
/// <item>the Antibody button hides it and shows it again, for everyone;</item>
/// <item>the Turn slider turns it round; Play again brings S1 back; choosing another movie takes it all away;</item>
/// <item>in a session, the host shares the settings and how far along it is.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Spring (in Play mode); logs PASS or FAIL with the tag [Spring].
/// </summary>
static class SpringEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Spring (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Spring] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Spring");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Spring] Spring test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Spring] Spring test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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
            Check(!Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.EndsWith(" S2 spring")),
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
    // frame moves it on by 0.05 s at most. Never longer than two minutes by the clock.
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
        var builtIn = MovieDefinition.BuiltIn;
        Check(builtIn.Count >= 13 && builtIn[12].spring && !builtIn[12].spike && !builtIn[11].spring && MovieDefinition.IsBuiltInId(MovieDefinition.k_SpikeSpringId),
            on + "it is the thirteenth built-in movie");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var prefab = ball ? registry.containerSphere : registry.containerBox;
        var carried = prefab.GetComponent<TunnelSpring>();
        var (frames, held, residues, chains) = carried != null ? carried.pathSize : (0, 0, 0, 0);
        Check(carried != null && frames >= 30 && held >= 10 && residues == 235 && chains == 3,
            on + $"the container carries it, with its paths ({frames} frames springing, {held} held; {chains} chains of {residues})");

        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(prefab, at, Quaternion.Euler(0f, 30f, 0f));
        made(box);
        var size = ball ? Vector3.one * 0.45f : new Vector3(0.45f, 0.7f, 0.45f);
        box.transform.localScale = size;
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        container.Resize(size);
        yield return null;
        var movie = container.movie;
        var spring = box.GetComponent<TunnelSpring>();
        if (spring == null || movie == null)
        {
            Check(false, on + "it has its movie");
            yield break;
        }

        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.SpikeSpring);
        yield return Frames(3);
        yield return new WaitForSecondsRealtime(0.3f);
        Check(spring.active && spring.prolines == 0 && spring.spring == 0f && spring.shed == 0f && movie.state == TunnelMovie.State.Ready,
            on + $"chosen: ready, native, prefusion ({movie.message})");
        var panel = movie.panel;
        // The menu's texts and the box's controls' (set free of the menu, beside the box: the Turn slider's label is there).
        string Labels() => panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>()
            .Concat(panel.transport != null ? panel.transport.GetComponentsInChildren<TMPro.TMP_Text>() : new TMPro.TMP_Text[0]).Select(t => t.text)) : "";
        Check(Labels().Contains("■  Names of the parts"), on + "the check row shows the parts' names");
        var menu = panel != null ? panel.transform.Find("Spring Menu") : null;
        var sliders = menu != null ? menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(menu != null && menu.gameObject.activeInHierarchy && sliders.Length == 2 && sliders.All(x => x.interactable), on + $"its menu is out with {sliders.Length} sliders");
        var antibodyRow = menu != null ? menu.Find("Antibody Row")?.GetComponent<UnityEngine.UI.Button>() : null;
        Check(antibodyRow != null && antibodyRow.interactable && spring.antibodyShown && Labels().Contains("■  Antibody"),
            on + "and the Antibody button, on");
        Check(spring.fabIn == 0f && spring.fabShown.alpha == 0f, on + "no antibody before Start");
        var (fabAnchor, fabWay) = spring.fabPlace;
        Check((fabAnchor - new Vector3(11.3f, 156.9f, 7.9f)).magnitude < 0.5f && (fabWay - new Vector3(-0.133f, 0.593f, 0.794f)).magnitude < 0.02f,
            on + $"the antibody binds the front RBD's epitope at {fabAnchor:F1}, its way out {fabWay:F2} (as rbd_fab_place.py found it)");
        Check(new[] { "Spike Menu", "Click Menu", "Piezo Menu", "Transthyretin Menu", "Ribosome Menu" }.All(n => panel == null || panel.transform.Find(n) == null
            || !panel.transform.Find(n).gameObject.activeInHierarchy), on + "the other movies' menus are not");

        // Prefusion: S1 on, HR1 folded down beside the central helix.
        float scale = spring.Scale();
        var end0 = spring.ShownCa(0, 912);
        var chTop = spring.ShownCa(0, 1034);
        Check(spring.s1Shown == 6 && spring.namesShownCount >= 4 && end0.y < chTop.y - 10f,
            on + $"prefusion: S1 on, {spring.namesShownCount} names, the end of HR1 {chTop.y - end0.y:0} Å below the top of the central helix");
        Check(spring.TubeInside(0f), on + $"drawn at {scale * 1000f:0.00} mm per Å, inside the container");

        // Start, native: the antibody binds S1's RBD, then it springs, pushing S1 and the antibody off; always inside,
        // whatever the turn.
        spring.Set(Setting.Speed, TunnelSpring.k_MaxSpeed);
        movie.StartMovie();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing, on + $"Start: {movie.message}");
        bool inside = true, fabInside = true;
        float worstBend = 0f;
        int turnAt = 0;
        int[] turns = { 0, 90, -135, 45 };
        // The antibody binds S1's RBD before the spring starts.
        float boundGap = float.NaN, springWhenBound = 1f;
        float prefusionEnd = end0.y - chTop.y;
        yield return Until(() => spring.fabShown.arrive >= 0.999f, 20f, () => inside &= spring.TubeInside(0f));
        boundGap = spring.FabTipGap();
        springWhenBound = spring.shown.spring;
        fabInside &= spring.FabInside(0f);
        Check(spring.shed == 0f && spring.s1Shown == 6 && spring.fabIn >= 1f && spring.fabShown.alpha > 0.99f && springWhenBound < 0.05f && boundGap < 8f,
            on + $"S1 on, the antibody comes in and binds its RBD before the spring (its tip {boundGap:0.0} Å from the epitope; spring {springWhenBound * 100f:0}%)");
        Check(spring.status.Contains("antibody holds S1's RBD"), on + $"and the menu says so ({spring.status})");
        float leftAt = -1f, s1GoneAt = -1f;
        bool bothOnAsHr1Starts = true, togetherGone = true;
        yield return Until(() => spring.shown.spring >= 0.999f, 30f, () =>
        {
            inside &= spring.TubeInside(0f);
            fabInside &= spring.FabInside(0f);
            var shownNow = spring.shown;
            if (shownNow.spring > 0.05f && shownNow.spring < 0.2f)
                bothOnAsHr1Starts &= spring.s1Shown == 6 && spring.fabShown.alpha > 0.99f;
            if (leftAt < 0f && spring.fabShown.alpha <= 0.01f)
                leftAt = shownNow.spring;
            if (s1GoneAt < 0f && spring.s1Shown == 0)
                s1GoneAt = shownNow.spring;
            // The antibody goes with S1: never still solid once S1 is half gone.
            if (shownNow.shed > 0.5f && spring.fabShown.alpha > 0.6f)
                togetherGone = false;
            if (Time.frameCount % 40 == 0)
            {
                turnAt = (turnAt + 1) % turns.Length;
                spring.Set(Setting.Turn, turns[turnAt]);
            }
        });
        spring.Set(Setting.Turn, 0);
        yield return Frames(30);
        var end1 = spring.ShownCa(0, 912);
        chTop = spring.ShownCa(0, 1034);
        float bend = Enumerable.Range(0, 3).Max(spring.HingeBend);
        worstBend = Mathf.Max(worstBend, bend);
        Check(spring.shed >= 1f && spring.s1Shown == 0 && bothOnAsHr1Starts, on + "S1 and the antibody stay on as HR1 starts up, and S1 is gone once it has sprung");
        Check(spring.spring >= 1f && end1.y > chTop.y + 120f && bend < 35f,
            on + $"sprung: the end of HR1 {end1.y - chTop.y:0} Å above the top of the central helix, the hinge bent by {bend:0}° at most");
        Check(movie.message.Contains("Sprung") && movie.message.Contains("pushed off"), on + "and it says so");
        Check(leftAt > 0.15f && leftAt < 0.5f && s1GoneAt > 0.15f && s1GoneAt < 0.5f && togetherGone && spring.fabShown.alpha == 0f,
            on + $"HR1 swinging up pushes S1 and the antibody off together (the antibody gone by {leftAt * 100f:0}% of the way, S1 by {s1GoneAt * 100f:0}%)");
        Check(inside && fabInside, on + "all of it, the antibody too, stays inside the container as it springs, turned round");

        // By hand.
        if (sliders.Length == 2)
            sliders[1].value = 40f;
        else
            spring.SetByHand(Setting.Spring, 40);
        yield return Until(() => Mathf.Abs(spring.shown.spring - 0.4f) < 0.01f, 3f);
        Check(spring.Get(Setting.Spring) == 40 && Mathf.Abs(spring.shown.spring - 0.4f) < 0.01f, on + "the Spring slider at 40% shows it 40% along");

        // The Turn slider.
        var before = spring.shownRoot.transform.rotation;
        var turnSlider = panel != null && panel.transport != null ? panel.transport.turnSlider : null;
        if (turnSlider != null)
            turnSlider.value = 90f; // the Turn slider along the box's bottom edge
        else
            spring.Set(Setting.Turn, 90);
        yield return Until(() => Quaternion.Angle(before, spring.shownRoot.transform.rotation) > 89f, 2f);
        float turned = Quaternion.Angle(before, spring.shownRoot.transform.rotation);
        Check(Mathf.Abs(turned - 90f) < 2f && Labels().Contains("Turn: 90°"), on + $"the Turn slider at 90° turns it by {turned:0}°");
        spring.Set(Setting.Turn, 0);

        // 2P: a fresh spike, held.
        if (sliders.Length == 2)
            sliders[0].value = 1f;
        else
            spring.Set(Setting.Prolines, 1);
        yield return Frames(3);
        Check(spring.prolines == 1 && spring.spring == 0f && spring.shed == 0f && spring.prolinesShown == 6 && spring.s1Shown == 6 && spring.fabShown.alpha == 0f,
            on + $"2P: a fresh spike, S1 on, {spring.prolinesShown} prolines, no antibody");
        Check(Labels().Contains("K986P, V987P"), on + "the menu says which");
        // They flash: the balls swell and shrink, and the hinge lights and goes out with them.
        float smallest = float.MaxValue, largest = 0f;
        bool litSeen = false, darkSeen = false;
        yield return Until(() => false, 1.2f / 1.25f + 0.2f, () =>
        {
            var (across, hingeLit) = spring.flashShown;
            smallest = Mathf.Min(smallest, across);
            largest = Mathf.Max(largest, across);
            litSeen |= hingeLit;
            darkSeen |= !hingeLit;
        });
        Check(largest > 10f && smallest < 7f && litSeen && darkSeen,
            on + $"the prolines flash ({smallest:0.0} to {largest:0.0} Å across), and the hinge with them");
        movie.PlayAgain();
        yield return Frames(3);
        float most = 0f, highest = float.MinValue, leastFab = 1f;
        worstBend = float.MaxValue;
        bool fellBack = false, fabStayed = true, s1Stayed = true;
        yield return Until(() => movie.message.StartsWith("Held"), 40f, () =>
        {
            most = Mathf.Max(most, spring.shown.spring);
            highest = Mathf.Max(highest, spring.ShownCa(0, 912).y - spring.ShownCa(0, 1034).y);
            worstBend = Mathf.Min(worstBend, Enumerable.Range(0, 3).Min(spring.HingeBend));
            inside &= spring.TubeInside(0f);
            fabInside &= spring.FabInside(0f);
            s1Stayed &= spring.s1Shown == 6;
            if (spring.shown.spring > 0.02f)
            {
                leastFab = Mathf.Min(leastFab, spring.fabShown.alpha);
                fabStayed &= spring.FabTipGap() < 8f;
            }
            if (most > 0.9f && spring.shown.spring < 0.05f)
                fellBack = true;
        });
        Check(most > 0.9f && fellBack, on + $"Start: HR1 strains (pushed {most * 100f:0}%) and falls back");
        Check(leastFab > 0.99f && fabStayed && spring.fabShown.alpha > 0.99f && s1Stayed, on + "and S1 stays on through every strain, the antibody on its RBD");
        Check(movie.message.Contains("still on") && movie.message.Contains("antibody"), on + "the message says S1 and the antibody are still on");
        Check(worstBend > 50f && highest - prefusionEnd < 12f,
            on + $"the hinge stays bent ({worstBend:0}° at least) and the end of HR1 barely moves ({highest - prefusionEnd:0.0} Å up at most)");
        Check(movie.message.StartsWith("Held"), on + $"and it says so ({movie.message})");
        Check(inside && fabInside, on + "all of it, the antibody too, stays inside the container");

        // The Antibody button: hidden, then shown again (it comes back to S1's RBD).
        if (antibodyRow != null)
            antibodyRow.onClick.Invoke();
        else
            spring.SetAntibody(false);
        yield return Frames(3);
        Check(!spring.antibodyShown && spring.fabShown.alpha == 0f && Labels().Contains("□  Antibody"), on + "the Antibody button hides it");
        if (antibodyRow != null)
            antibodyRow.onClick.Invoke();
        else
            spring.SetAntibody(true);
        yield return Until(() => spring.fabShown.arrive >= 0.999f, 10f);
        Check(spring.antibodyShown && spring.fabShown.alpha > 0.99f && Labels().Contains("■  Antibody"), on + "and shows it again: it comes back and binds");

        // HexaPro.
        spring.Set(Setting.Prolines, 2);
        yield return Frames(3);
        Check(spring.prolinesShown == 9, on + $"HexaPro: {spring.prolinesShown} prolines (A942P in HR1 too)");

        if (shared)
        {
            Check(spring.IsSpawned && spring.Get(Setting.Prolines) == 2, on + "the host shares the prolines");
            Check(spring.antibodyShown && spring.fabIn == 0f, on + "and the antibody shown, away again for the fresh spike");
        }

        // Play again; another movie.
        spring.Set(Setting.Prolines, 0);
        spring.SetByHand(Setting.Spring, 100);
        yield return Frames(5);
        movie.PlayAgain();
        yield return Frames(5);
        Check(spring.s1Shown == 6 && spring.shown.spring < 0.05f, on + "Play again: S1 back on, not sprung");
        movie.SetMovie(MovieDefinition.PiezoChannel);
        yield return Frames(3);
        Check(!spring.active && spring.shownRoot == null, on + "choosing another movie takes it away");
    }
}
