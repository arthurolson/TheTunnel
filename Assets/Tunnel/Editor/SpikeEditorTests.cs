using System.Collections;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Setting = TunnelSpike.Setting;
using Stage = TunnelSpike.Stage;

/// <summary>
/// Checks the Spike: locked or sprung movie (see <see cref="TunnelSpike"/> and
/// <see cref="MovieDefinition.SpikeLockedOrSprung"/>) in the Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>it is the twelfth built-in movie, and the Box and Sphere containers carry it with its meshes;</item>
/// <item>each RBD's swing up ends where the RBD is up in the structure (PDB 6XKL);</item>
/// <item>choosing it leaves the antibodies out (the check row says so) and brings out its menu with four sliders;</item>
/// <item>Start stands four native spikes on the membrane (a lipid bilayer), with no prolines shown; one that springs
/// sheds S1 and becomes a rod, and is heard;</item>
/// <item>2P holds a spike 25 times longer than none, HexaPro longer still; the Prolines slider gives fresh spikes, with
/// two glowing prolines on each copy for 2P and six for HexaPro;</item>
/// <item>antibodies let in are all there and can reach every RBD; one brought to an up RBD binds it and is heard;
/// when that spike springs it lets go; everything stays inside the container;</item>
/// <item>the Spikes slider changes how many there are; Play again gives fresh spikes; choosing another movie takes it
/// all away;</item>
/// <item>in a session, the host shares every spike and antibody.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Spike (in Play mode); logs PASS or FAIL with the tag [Spike].
/// </summary>
static class SpikeEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Spike (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Spike] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Spike");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Spike] Spike test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Spike] Spike test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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
            Check(!Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.StartsWith("Spike ") && t.Find("Prefusion") != null),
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
        Check(builtIn.Count >= 12 && builtIn[11].spike && !builtIn[11].ribosome && !builtIn[11].transthyretin && !builtIn[11].piezo && !builtIn[11].clicks
            && MovieDefinition.IsBuiltInId(MovieDefinition.k_SpikeLockedOrSprungId), on + "it is the twelfth built-in movie");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var prefab = ball ? registry.containerSphere : registry.containerBox;
        var carried = prefab.GetComponent<TunnelSpike>();
        var so = carried != null ? new SerializedObject(carried) : null;
        bool Filled(string p)
        {
            var property = so.FindProperty(p);
            if (!property.isArray)
                return property.objectReferenceValue != null;
            for (int i = 0; i < property.arraySize; i++)
                if (property.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    return false;
            return property.arraySize == 3;
        }
        Check(so != null && new[] { "m_Material", "m_FadeMaterial", "m_GlowMaterial", "m_FlashMaterial", "m_S1", "m_S2", "m_Rbd", "m_Stalk", "m_Postfusion", "m_Antibody" }
            .All(Filled) && so.FindProperty("m_ProlinePlaces").arraySize == 18, on + "the container carries it, with its meshes and materials");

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
        var spikes = box.GetComponent<TunnelSpike>();
        if (spikes == null || movie == null)
        {
            Check(false, on + "it has its movie");
            yield break;
        }
        float worstSwing = Enumerable.Range(0, 3).Max(spikes.SwingError);
        Check(worstSwing < 6f, on + $"each RBD swings up to where it is up in the structure (within {worstSwing:0.0} Å)");

        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.SpikeLockedOrSprung);
        yield return Frames(3);
        yield return new WaitForSecondsRealtime(0.4f);
        Check(spikes.active && !spikes.antibodiesIn && spikes.prolines == TunnelSpike.Prolines.Native && movie.state == TunnelMovie.State.Ready,
            on + $"chosen: ready, native, no antibodies ({movie.message})");
        var panel = movie.panel;
        string Labels() => panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(Labels().Contains("□  Antibodies"), on + "the check row reads Antibodies, off");
        var menu = panel != null ? panel.transform.Find("Spike Menu") : null;
        var sliders = menu != null ? menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(menu != null && menu.gameObject.activeInHierarchy && sliders.Length == 4 && sliders.All(x => x.interactable), on + $"its menu is out with {sliders.Length} sliders");
        Check(new[] { "Click Menu", "Piezo Menu", "Transthyretin Menu", "Ribosome Menu" }.All(n => panel == null || panel.transform.Find(n) == null
            || !panel.transform.Find(n).gameObject.activeInHierarchy), on + "the other movies' menus are not");

        // Start: native spikes; one springs.
        movie.StartMovie();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing && spikes.spikes.Count == TunnelSpike.k_DefaultSpikes && spikes.shownSpikes == TunnelSpike.k_DefaultSpikes
            && spikes.spikes.All(s => s.stage == (byte)Stage.Prefusion), on + $"Start: {movie.message}");
        Check(spikes.prolinesShown == 0 && spikes.membraneSize.x > 0f, on + "on a membrane, with no prolines shown");
        var lipids = spikes.membraneLipids;
        Check(lipids.top > 1000 && lipids.edge > 200, on + $"the membrane is a lipid bilayer ({lipids.top} heads on top, {lipids.edge} along its cut edge)");
        int heard = spikes.springsHeard, sprungBefore = spikes.sprung;
        spikes.SpringNowAt(0);
        yield return Until(() => spikes.spikes[0].stage == (byte)Stage.Postfusion && spikes.ShownAsRod(0), TunnelSpike.k_Shed + TunnelSpike.k_Refold + 3f);
        Check(spikes.spikes[0].stage == (byte)Stage.Postfusion && spikes.ShownAsRod(0), on + "one that springs sheds S1 and becomes a rod");
        Check(spikes.springsHeard > heard && spikes.sprung > sprungBefore, on + $"and it is heard and counted ({spikes.sprung} sprung)");

        // The prolines.
        float none = spikes.SpringRate(0, 0), twoP = spikes.SpringRate(1, 0), hexa = spikes.SpringRate(2, 0);
        Check(Mathf.Abs(none / twoP - 25f) < 0.01f && hexa < twoP && spikes.SpringRate(0, 3) > none, on +
            $"2P holds a spike 25 times longer than none, HexaPro longer still, and up RBDs make it spring sooner ({none * 60f:0.00}, {twoP * 60f:0.000}, {hexa * 60f:0.0000} a minute)");
        if (sliders.Length == 4)
            sliders[0].value = 1f;
        else
            spikes.Set(Setting.Prolines, 1);
        yield return Until(() => spikes.prolinesShown == TunnelSpike.k_DefaultSpikes * 3 * 2, 3f);
        Check(spikes.prolines == TunnelSpike.Prolines.TwoP && spikes.spikes.All(s => s.stage == (byte)Stage.Prefusion && s.prolines == 1)
            && spikes.prolinesShown == TunnelSpike.k_DefaultSpikes * 3 * 2, on + $"2P: fresh spikes, {spikes.prolinesShown} glowing prolines");
        spikes.Set(Setting.Prolines, 2);
        yield return Until(() => spikes.prolinesShown == TunnelSpike.k_DefaultSpikes * 3 * 6, 3f);
        Check(spikes.prolines == TunnelSpike.Prolines.HexaPro && spikes.prolinesShown == TunnelSpike.k_DefaultSpikes * 3 * 6, on + $"HexaPro: {spikes.prolinesShown} glowing prolines");
        yield return new WaitForSecondsRealtime(0.6f);
        Check(Labels().Contains("Prolines: HexaPro") && Labels().Contains("(HexaPro)"), on + "the menu says so");

        // Antibodies.
        movie.SetShowSites(true);
        yield return Until(() => spikes.shownAntibodies == TunnelSpike.k_DefaultAntibodies, 3f);
        Check(spikes.antibodiesIn && spikes.antibodies.Count == TunnelSpike.k_DefaultAntibodies && spikes.shownAntibodies == TunnelSpike.k_DefaultAntibodies,
            on + $"antibodies let in: {spikes.antibodies.Count}");
        yield return new WaitForSecondsRealtime(0.6f);
        Check(Labels().Contains("■  Antibodies"), on + "the check row reads Antibodies, on");
        {
            // Every RBD that is up can be reached: an antibody bound there is inside the walls by its own reach (52 Å).
            var scale = container.transform.lossyScale;
            var half = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)) * 0.5f;
            if (ball)
                half = Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
            var room = half - Vector3.one * (52f * spikes.Scale());
            float furthest = 0f;
            for (int s = 0; s < spikes.spikes.Count; s++)
                for (int c = 0; c < 3; c++)
                {
                    var p = spikes.BoundPlace(s, c);
                    furthest = Mathf.Max(furthest, ball ? p.magnitude / room.x
                        : Mathf.Max(Mathf.Abs(p.x) / room.x, Mathf.Max(Mathf.Abs(p.y) / room.y, Mathf.Abs(p.z) / room.z)));
                }
            Check(furthest <= 1f, on + $"every RBD can be reached by an antibody ({furthest * 100f:0}% of the room it has at most)");
        }
        // One antibody brought by hand to an RBD put up; if another antibody drifting by takes that RBD first, try the
        // next one that is free.
        int slot = 1, copy = 0;
        var free = spikes.antibodies.First(a => a.free);
        int binds = spikes.bindsHeard;
        bool Bound() => spikes.antibodies.Any(a => a.id == free.id && a.on == slot * 3 + copy);
        bool Taken() => spikes.antibodies.Any(a => a.id != free.id && a.on == slot * 3 + copy);
        for (int attempt = 0; attempt < 6; attempt++)
        {
            var open = Enumerable.Range(0, spikes.spikes.Count * 3).Where(i => spikes.spikes[i / 3].stage == (byte)Stage.Prefusion
                && (spikes.spikes[i / 3].bound & (1 << (i % 3))) == 0).ToList();
            if (open.Count == 0)
                break;
            (slot, copy) = (open[0] / 3, open[0] % 3);
            spikes.PutUp(slot, copy);
            yield return Frames(2);
            var loose = spikes.antibodies.Where(a => a.free).ToList();
            if (loose.Count > 0)
                free = loose[0];
            binds = spikes.bindsHeard;
            yield return Until(() => Bound() || Taken(), 3f, () =>
            {
                var (place, turn) = spikes.BindingPose(slot, copy, free.id);
                spikes.PutAt(free.id, place, turn);
            });
            if (Bound())
                break;
        }
        var (want, _) = spikes.BindingPose(slot, copy, free.id);
        var got = spikes.antibodies.First(a => a.id == free.id).position;
        var wallScale = container.transform.lossyScale * 0.5f;
        Check(Bound() && (spikes.spikes[slot].bound & (1 << copy)) != 0, on + "one brought to an up RBD binds it" + (Bound() ? "" :
            $" (it is {(got - want).magnitude * 1000f:0} mm from where it binds, which is at {want} in a container of half size {wallScale})"));
        Check(spikes.bindsHeard > binds, on + "and it is heard");
        yield return new WaitForSecondsRealtime(1f);
        Check(Bound() && spikes.ShownUp(slot, copy) > 0.9f, on + "and holds that RBD up");
        float worst = 0f;
        void Watch()
        {
            var scale = container.transform.lossyScale;
            var half = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)) * 0.5f;
            if (ball)
                half = Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
            foreach (var a in spikes.antibodies)
                worst = Mathf.Max(worst, ball ? a.position.magnitude / half.x
                    : Mathf.Max(Mathf.Abs(a.position.x) / half.x, Mathf.Max(Mathf.Abs(a.position.y) / half.y, Mathf.Abs(a.position.z) / half.z)));
        }
        yield return Until(() => false, 3f, Watch);
        Check(worst <= 1.001f, on + $"the antibodies stay inside ({worst * 100f:0}% of the way to the wall at most)");
        spikes.SpringNowAt(slot);
        yield return Until(() => !Bound(), TunnelSpike.k_Shed + 2f);
        Check(!Bound() && spikes.antibodies.Count == TunnelSpike.k_DefaultAntibodies, on + "when that spike springs, it lets go");

        // In a session.
        if (shared)
        {
            yield return new WaitForSecondsRealtime(0.3f);
            var (sharedSpikes, sharedAntibodies) = spikes.sharedCount;
            Check(spikes.IsSpawned && sharedSpikes == spikes.spikes.Count && sharedAntibodies == spikes.antibodies.Count,
                on + $"the host shares {sharedSpikes} spikes and {sharedAntibodies} antibodies");
        }

        // Taken away; the Spikes slider; Play again; another movie.
        movie.SetShowSites(false);
        yield return Until(() => spikes.shownAntibodies == 0, 3f);
        Check(spikes.antibodies.Count == 0 && spikes.shownAntibodies == 0, on + "taken away, all the antibodies go");
        if (sliders.Length == 4)
            sliders[1].value = 2f;
        else
            spikes.Set(Setting.Spikes, 2);
        yield return Until(() => spikes.shownSpikes == 2, 3f);
        Check(spikes.Get(Setting.Spikes) == 2 && spikes.spikes.Count == 2 && spikes.shownSpikes == 2, on + "the Spikes slider at 2 leaves two");
        movie.PlayAgain();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing && spikes.spikes.Count == 2 && spikes.sprung == 0 && spikes.spikes.All(s => s.stage == (byte)Stage.Prefusion),
            on + $"Play again: fresh spikes ({movie.message})");
        movie.SetMovie(MovieDefinition.PiezoChannel);
        yield return Frames(3);
        Check(!spikes.active && spikes.shownSpikes == 0 && spikes.shownAntibodies == 0 && spikes.spikes.Count == 0, on + "choosing another movie takes it away");
    }
}
