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
/// <item>choosing it leaves the antibodies out (the check row says so) and brings out its menu with three sliders (Speed and Turn are on the box);</item>
/// <item>Start stands four native spikes on the membrane (a lipid bilayer curved as a large virion is, 120 nm across), with no
/// prolines shown, apart from each other, each standing on the envelope and tilting by up to 15°; the Turn slider turns
/// them round; one that springs sheds S1 and becomes a rod, and is heard;</item>
/// <item>2P holds a spike 25 times longer than none, HexaPro longer still; the Prolines slider gives fresh spikes, with
/// two glowing prolines on each copy for 2P and six for HexaPro;</item>
/// <item>antibodies let in are all there and can reach every RBD, however the spikes tilt and are turned; one brought to an up RBD binds it and is heard;
/// a spike holding one never springs, and one made to spring lets it go; everything stays inside the container;</item>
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
        // A box as segment 7's is, 45 cm across and 70 cm high; a Sphere 45 cm across.
        var size = ball ? Vector3.one * 0.45f : new Vector3(0.45f, 0.7f, 0.45f);
        box.transform.localScale = size;
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        container.Resize(size);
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
        // The menu's texts and the box's controls' (set free of the menu, beside the box: the Turn slider's label is there).
        string Labels() => panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>()
            .Concat(panel.transport != null ? panel.transport.GetComponentsInChildren<TMPro.TMP_Text>() : new TMPro.TMP_Text[0]).Select(t => t.text)) : "";
        Check(Labels().Contains("□  Antibodies"), on + "the check row reads Antibodies, off");
        var menu = panel != null ? panel.transform.Find("Spike Menu") : null;
        var sliders = menu != null ? menu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(menu != null && menu.gameObject.activeInHierarchy && sliders.Length == 3 && sliders.All(x => x.interactable), on + $"its menu is out with {sliders.Length} sliders");
        Check(new[] { "Click Menu", "Piezo Menu", "Transthyretin Menu", "Ribosome Menu", "Spring Menu" }.All(n => panel == null || panel.transform.Find(n) == null
            || !panel.transform.Find(n).gameObject.activeInHierarchy), on + "the other movies' menus are not");

        // Start: native spikes; one springs.
        movie.StartMovie();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing && spikes.spikes.Count == TunnelSpike.k_DefaultSpikes && spikes.shownSpikes == TunnelSpike.k_DefaultSpikes
            && spikes.spikes.All(s => s.stage == (byte)Stage.Prefusion), on + $"Start: {movie.message}");
        Check(spikes.prolinesShown == 0 && spikes.membraneSize.x > 0f, on + "on a membrane, with no prolines shown");
        var lipids = spikes.membraneLipids;
        Check(lipids.top > 1000 && lipids.edge > 200, on + $"the membrane is a lipid bilayer ({lipids.top} heads on top, {lipids.edge} along its cut edge)");
        {
            // Curved as the virion is: every vertex within the bilayer's thickness of a ball of the virion's radius.
            float s = spikes.Scale(), middle = (TunnelSpike.k_VirionRadius - 20f) * s, off = 0f;
            var mesh = spikes.membraneMesh;
            var vertices = mesh != null ? mesh.vertices : new Vector3[0];
            foreach (var v in vertices)
                off = Mathf.Max(off, Mathf.Abs((v + Vector3.up * middle).magnitude - middle));
            int triangles = mesh != null ? (int)(mesh.GetIndexCount(0) / 3) : 0;
            Check(vertices.Length > 0 && off <= 21f * s && mesh.bounds.size.y > 1.5f * 40f * s, on +
                $"the membrane curves as a {2f * TunnelSpike.k_VirionRadius / 10f:0} nm virion does (within {off / s:0.0} Å of its bilayer; {mesh?.bounds.size.y / s:0} Å from its top to its rim; {triangles} triangles)");
            var (centre, radius) = spikes.virion;
            float worstFoot = 0f, closest = float.MaxValue;
            var list = spikes.spikes;
            for (int i = 0; i < list.Count; i++)
            {
                var (foot, _) = spikes.SpikePlace(i, list.Count, list[i].id);
                worstFoot = Mathf.Max(worstFoot, Mathf.Abs((foot - centre).magnitude - radius));
                for (int j = 0; j < i; j++)
                    closest = Mathf.Min(closest, (foot - spikes.SpikePlace(j, list.Count, list[j].id).at).magnitude);
            }
            Check(worstFoot < 0.5f * s && closest >= 95f * s, on + $"each spike stands on the envelope, {closest / s:0} Å from the nearest at least");
            var fits = Enumerable.Range(1, TunnelSpike.k_MaxSpikes).Select(n => spikes.MeasureFit(n, ball)).ToArray();
            Check(fits.All(f => f >= 0.4f), on + $"drawn at {string.Join(", ", fits.Select(f => f.ToString("0.00")))} of full size for 1 to {TunnelSpike.k_MaxSpikes} spikes");
            if (!ball)
            {
                // The box set into segment 7's wall is taller than it is wide: the spikes are drawn no smaller for that.
                var tall = Enumerable.Range(1, TunnelSpike.k_MaxSpikes).Select(n => spikes.MeasureFit(n, false, 1.6f)).ToArray();
                Check(tall.Zip(fits, (t, f) => t >= f - 0.005f).All(x => x), on + $"in a box 1.6 times as tall as wide, drawn at {string.Join(", ", tall.Select(f => f.ToString("0.00")))}");
            }
        }
        {
            // Each tilts, by up to 15°, and moves.
            var least = new float[spikes.spikes.Count];
            var most = new float[spikes.spikes.Count];
            for (int i = 0; i < least.Length; i++)
                least[i] = float.MaxValue;
            yield return Until(() => false, 4f, () =>
            {
                for (int i = 0; i < least.Length; i++)
                {
                    float tilt = spikes.TiltOf(i);
                    least[i] = Mathf.Min(least[i], tilt);
                    most[i] = Mathf.Max(most[i], tilt);
                }
            });
            float swing = Enumerable.Range(0, least.Length).Min(i => most[i] - least[i]);
            Check(most.Max() <= TunnelSpike.k_MaxTilt + 0.05f && swing > 1f, on + $"each spike tilts on its hinge, by {most.Max():0.0}° at most, each moving by {swing:0.0}° or more");
        }
        {
            // The Turn slider turns the patch round.
            int far = Enumerable.Range(0, spikes.spikes.Count).OrderByDescending(i => spikes.SiteOf(i).magnitude).First();
            float Bearing()
            {
                var (foot, _) = spikes.SpikePlace(far, spikes.spikes.Count, spikes.spikes[far].id);
                return Mathf.Atan2(foot.x, foot.z) * Mathf.Rad2Deg;
            }
            float before = Bearing();
            var turnSlider = panel != null && panel.transport != null ? panel.transport.turnSlider : null;
            if (turnSlider != null)
                turnSlider.value = 90f; // the Turn slider along the box's bottom edge
            else
                spikes.Set(Setting.Turn, 90);
            yield return new WaitForSecondsRealtime(1.2f);
            float turned = Mathf.Abs(Mathf.DeltaAngle(before, Bearing()));
            Check(spikes.Get(Setting.Turn) == 90 && Mathf.Abs(turned - 90f) < 3f && Labels().Contains("Turn: 90°"), on + $"the Turn slider at 90° turns the spikes round by {turned:0}°");
        }
        // One still standing (native spikes also spring by themselves, so the first may have gone already).
        int one = Mathf.Max(0, Enumerable.Range(0, spikes.spikes.Count).FirstOrDefault(i => spikes.spikes[i].stage == (byte)Stage.Prefusion));
        int heard = spikes.springsHeard, sprungBefore = spikes.sprung;
        spikes.SpringNowAt(one);
        yield return Until(() => spikes.spikes[one].stage == (byte)Stage.Postfusion && spikes.ShownAsRod(one), TunnelSpike.k_Shed + TunnelSpike.k_Refold + 3f);
        Check(spikes.spikes[one].stage == (byte)Stage.Postfusion && spikes.ShownAsRod(one), on + "one that springs sheds S1 and becomes a rod");
        Check(spikes.springsHeard > heard && spikes.sprung > sprungBefore, on + $"and it is heard and counted ({spikes.sprung} sprung)");

        // The prolines.
        float none = spikes.SpringRate(0, 0), twoP = spikes.SpringRate(1, 0), hexa = spikes.SpringRate(2, 0);
        Check(Mathf.Abs(none / twoP - 25f) < 0.01f && hexa < twoP && spikes.SpringRate(0, 3) > none, on +
            $"2P holds a spike 25 times longer than none, HexaPro longer still, and up RBDs make it spring sooner ({none * 60f:0.00}, {twoP * 60f:0.000}, {hexa * 60f:0.0000} a minute)");
        if (sliders.Length == 3)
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
            // Every RBD that is up can be reached: an antibody bound there is inside the walls by its own reach (52 Å),
            // as the spikes tilt, at several turns.
            float furthest = 0f;
            void Reach()
            {
                var scale = container.transform.lossyScale;
                var half = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)) * 0.5f;
                if (ball)
                    half = Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
                var room = half - Vector3.one * (52f * spikes.Scale());
                for (int s = 0; s < spikes.spikes.Count; s++)
                    for (int c = 0; c < 3; c++)
                    {
                        var p = spikes.BoundPlace(s, c);
                        furthest = Mathf.Max(furthest, ball ? p.magnitude / room.x
                            : Mathf.Max(Mathf.Abs(p.x) / room.x, Mathf.Max(Mathf.Abs(p.y) / room.y, Mathf.Abs(p.z) / room.z)));
                    }
            }
            foreach (int turn in new[] { 90, -135, 45, 0 })
            {
                spikes.Set(Setting.Turn, turn);
                yield return new WaitForSecondsRealtime(1f);
                yield return Until(() => false, 1.5f, Reach);
            }
            Check(furthest <= 1f, on + $"every RBD can be reached by an antibody, however the spikes tilt and are turned ({furthest * 100f:0}% of the room it has at most)");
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
        Check(spikes.SpringRateAt(slot) == 0f && Bound() && spikes.spikes[slot].stage == (byte)Stage.Prefusion,
            on + "a spike holding an antibody never springs, so the antibody stays on");
        spikes.SpringNowAt(slot);
        yield return Until(() => !Bound(), TunnelSpike.k_Shed + 2f);
        Check(!Bound() && spikes.antibodies.Count == TunnelSpike.k_DefaultAntibodies, on + "made to spring all the same, it lets go");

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
        // The most spikes: all on the envelope, apart, and in the container.
        if (sliders.Length == 3)
            sliders[1].value = TunnelSpike.k_MaxSpikes;
        else
            spikes.Set(Setting.Spikes, TunnelSpike.k_MaxSpikes);
        yield return Until(() => spikes.shownSpikes == TunnelSpike.k_MaxSpikes, 3f);
        yield return Frames(3);
        {
            float s = spikes.Scale();
            var list = spikes.spikes;
            float closest = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
                for (int j = 0; j < i; j++)
                    closest = Mathf.Min(closest, (spikes.SpikePlace(i, list.Count, list[i].id).at - spikes.SpikePlace(j, list.Count, list[j].id).at).magnitude);
            Check(list.Count == TunnelSpike.k_MaxSpikes && spikes.shownSpikes == TunnelSpike.k_MaxSpikes && closest >= 95f * s,
                on + $"the Spikes slider at {TunnelSpike.k_MaxSpikes} stands {spikes.shownSpikes}, {closest / s:0} Å apart at least, drawn at {s * 1000f:0.00} mm per Å");
            float farthest = Enumerable.Range(0, list.Count).Max(i => spikes.SiteOf(i).magnitude);
            Check(farthest <= spikes.patchReach - 30f, on + $"each stands on the patch ({farthest:0} Å from its top at most, its rim {spikes.patchReach:0} Å)");
        }
        if (sliders.Length == 3)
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
