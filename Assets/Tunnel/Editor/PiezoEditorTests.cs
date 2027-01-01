using System.Collections;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Piezo channel movie (see <see cref="TunnelPiezo"/> and <see cref="MovieDefinition.PiezoChannel"/>) in the
/// Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>it is the ninth built-in movie, and the Box and Sphere containers carry it with the Piezo1 mesh and its
/// flattened blend shape;</item>
/// <item>choosing it shows the channel, membrane, probe and recording, turns Piezo1 present on (the check row says so),
/// brings out the Piezo menu with its three sliders (Speed is on the box) and puts away the binding-site and binding-time sliders;</item>
/// <item>the patch faces the container's front; Cut starts at 50% (through the pore) and its slider moves the cut plane
/// the channel and membrane are drawn with, parallel to the front, and the recording stands above a box not in a wall;</item>
/// <item>before Start, Tension flattens the channel and opens it, but no ions come in and no nerve signal fires;</item>
/// <item>Start puts 24 ions above the membrane, all shown;</item>
/// <item>Tension 100%: the channel flattens, the pore opens, ions come in and a nerve signal fires (heard here);
/// held, the current fades; relaxed and stretched again, it opens again and fires again;</item>
/// <item>the glass probe pushed into the membrane does the same, and goes back up when let go; it moves right and left,
/// up, and in and out only so far that its handle stays outside the front;</item>
/// <item>Piezo1 present off (its gene silenced): the channel goes, and stretching lets nothing in;</item>
/// <item>the Ions slider changes how many are above; Play again starts the counts again; choosing another movie takes
/// it all away.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Piezo Channel (in Play mode); logs PASS or FAIL with the tag [Piezo].
/// </summary>
static class PiezoEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Piezo Channel (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Piezo] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Piezo Channel");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Piezo] Piezo channel test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Piezo] Piezo channel test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        GameObject box = null;
        var body = Body(Check, go => box = go, shared);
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

    // Waits up to 'seconds' until 'done' is true; 'each' runs every frame meanwhile.
    static IEnumerator Until(System.Func<bool> done, float seconds, System.Action each = null)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end && !done())
        {
            each?.Invoke();
            yield return null;
        }
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<GameObject> made, bool shared)
    {
        Check(MovieDefinition.BuiltIn.Count >= 9 && MovieDefinition.BuiltIn[8].piezo && !MovieDefinition.BuiltIn[8].clicks
            && MovieDefinition.IsBuiltInId(MovieDefinition.k_PiezoChannelId) && MovieDefinition.BuiltIn.Count(m => m.clicks) == 2,
            "the Piezo channel is the ninth built-in movie (and not taken for a click movie)");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var onBox = registry.containerBox.GetComponent<TunnelPiezo>();
        Check(onBox != null && registry.containerSphere.GetComponent<TunnelPiezo>() != null,
            "the Box and Sphere containers carry it (Tunnel > Movie > Build Piezo Channel)");
        var mesh = onBox != null ? new SerializedObject(onBox).FindProperty("m_ChannelMesh").objectReferenceValue as Mesh : null;
        Check(mesh != null && mesh.vertexCount > 10000 && mesh.blendShapeCount == 1 && mesh.GetBlendShapeName(0) == "Flattened",
            $"its Piezo1 mesh has {mesh?.vertexCount ?? 0} vertices and the flattened blend shape");

        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(registry.containerBox, at, Quaternion.Euler(0f, 30f, 0f));
        made(box);
        box.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        container.Resize(Vector3.one * 0.45f);
        yield return null;
        var movie = container.movie;
        var piezo = box.GetComponent<TunnelPiezo>();
        if (piezo == null || movie == null)
        {
            Check(false, "the box has its movie and the Piezo channel");
            yield break;
        }
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.PiezoChannel);
        yield return Frames(3);
        Check(movie.definition.piezo && piezo.active && piezo.present && piezo.shown, $"choosing it shows it, Piezo1 present ({movie.message})");
        Check(Mathf.Abs(piezo.Scale() - 0.45f * 0.46f / TunnelPiezo.k_PatchRadius) < 1e-5f, $"{piezo.Scale() * 1000f:0.00} mm per Å in a 45 cm box");
        yield return new WaitForSecondsRealtime(0.5f); // (the menu refreshes now and then)
        var panel = movie.panel;
        var labels = panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(labels.Contains("Piezo1 present"), "the movie menu's check row reads Piezo1 present");
        var piezoMenu = panel != null ? panel.transform.Find("Piezo Menu") : null;
        var sliders = piezoMenu != null ? piezoMenu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(piezoMenu != null && piezoMenu.gameObject.activeInHierarchy && sliders.Length == 3 && sliders.All(x => x.interactable),
            $"the Piezo menu is out beside it with {sliders.Length} sliders");
        var clickMenu = panel != null ? panel.transform.Find("Click Menu") : null;
        Check(clickMenu == null || !clickMenu.gameObject.activeInHierarchy, "the Click menu is not");
        var deadGroups = panel != null ? new[] { "Site Diameter", "Binding Time" }.Select(n => panel.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n)).ToArray() : new Transform[0];
        Check(deadGroups.Length == 2 && deadGroups.All(g => g != null && !g.gameObject.activeSelf), "the binding-site and binding-time sliders are put away for it");
        Check(piezo.Get(TunnelPiezo.Setting.Tension) == 0 && piezo.Get(TunnelPiezo.Setting.Ions) == TunnelPiezo.k_DefaultIons
            && piezo.Get(TunnelPiezo.Setting.Speed) == TunnelPiezo.k_DefaultSpeed && piezo.Get(TunnelPiezo.Setting.Cut) == TunnelPiezo.k_DefaultCut,
            "its settings start relaxed, 24 ions, 50% speed, cut through the middle");
        // The cut: a plane parallel to the front, keeping what is behind it.
        var front = container.frontNormal;
        var plane = piezo.cutPlaneShown;
        float CentreSide() => Vector3.Dot((Vector3)piezo.cutPlaneShown, box.transform.position) + piezo.cutPlaneShown.w;
        Check(Vector3.Dot(new Vector3(plane.x, plane.y, plane.z), -front) > 0.999f && Mathf.Abs(piezo.cutAt) < 0.5f && Mathf.Abs(CentreSide()) < 1e-3f,
            $"the cut plane faces the front and goes through the middle ({piezo.cutAt:0.0} Å, centre {CentreSide() * 1000f:0.0} mm)");
        Check(!piezo.scopeOnWall, "the recording stands above a box that is not in a wall");
        if (sliders.Length == 3)
        {
            sliders[2].value = 0f;
            yield return Frames(2);
            Check(piezo.Get(TunnelPiezo.Setting.Cut) == 0 && piezo.cutAt > 150f && CentreSide() > 0.05f,
                $"the Cut slider at 0 moves the plane out to the front: nothing cut away ({piezo.cutAt:0} Å)");
            sliders[2].value = 75f;
            yield return Frames(2);
            Check(piezo.cutAt < -50f && CentreSide() < -0.02f, $"at 75% only the back half is left ({piezo.cutAt:0} Å)");
            sliders[2].value = TunnelPiezo.k_DefaultCut;
            yield return Frames(2);
        }
        Check(piezo.flatness < 0.01f && piezo.open == 0f && piezo.shownFlatWeight < 1f, $"at rest it is curved and shut ({piezo.flatness:0.00})");

        // The menu's slider moves the setting.
        if (sliders.Length == 3)
        {
            sliders[0].value = 100f;
            yield return Frames(2);
            Check(piezo.Get(TunnelPiezo.Setting.Tension) == 100, "the Tension slider sets the tension");
        }
        else
            piezo.Set(TunnelPiezo.Setting.Tension, 100);
        float opened = 0f;
        yield return Until(() => piezo.flatness > 0.95f, 4f, () => opened = Mathf.Max(opened, piezo.open));
        yield return Frames(2);
        Check(piezo.flatness > 0.95f && piezo.shownFlatWeight > 90f && opened > 0.3f,
            $"before Start, stretched it flattens and opens (flat {piezo.flatness:0.00}, shown {piezo.shownFlatWeight:0}, open at most {opened:0.00})");
        Check(piezo.ionsIn == 0 && piezo.signals == 0 && piezo.ionCounts.outside == 0, "but with no ions nothing comes in and no signal fires");
        piezo.Set(TunnelPiezo.Setting.Tension, 0);
        yield return Until(() => piezo.flatness < 0.05f, 4f);
        yield return new WaitForSecondsRealtime(1.5f); // (it recovers)

        movie.StartMovie();
        yield return Frames(3);
        var counts = piezo.ionCounts;
        Check(movie.state == TunnelMovie.State.Playing && piezo.filled && counts.outside == TunnelPiezo.k_DefaultIons && piezo.ionsShown == TunnelPiezo.k_DefaultIons,
            $"Start: {counts.outside} ions above the membrane, {piezo.ionsShown} shown, {movie.state}");
        yield return new WaitForSecondsRealtime(1f);
        Check(piezo.ionsIn == 0 && piezo.signals == 0 && piezo.open == 0f, "relaxed, nothing comes in");

        // Stretched: it opens, ions come in, a nerve signal fires.
        int heard = piezo.signalsHeard;
        float most = 0f;
        piezo.Set(TunnelPiezo.Setting.Tension, 100);
        yield return Until(() => piezo.signals >= 1 && piezo.ionsIn > 3, 5f, () => most = Mathf.Max(most, piezo.open));
        Check(most > 0.6f, $"stretched, the pore opens (most {most:0.00})");
        Check(piezo.ionsIn > 3 && piezo.ionsSeenIn > 3 && piezo.ionCounts.inside + piezo.ionCounts.entering > 0,
            $"ions come in ({piezo.ionsIn}; {piezo.ionCounts.inside} inside now)");
        yield return Frames(2);
        Check(piezo.signals >= 1 && piezo.signalsHeard > heard, $"a nerve signal fires and is heard here ({piezo.signals})");
        // Held, the current fades.
        yield return Until(() => piezo.open < 0.05f, 5f);
        Check(piezo.open < 0.05f && piezo.flatness > 0.95f, $"held stretched, the current fades (open {piezo.open:0.00}, still flat {piezo.flatness:0.00})");
        int signalsHeld = piezo.signals, inHeld = piezo.ionsIn;
        yield return new WaitForSecondsRealtime(1f);
        Check(piezo.signals == signalsHeld, "and no more signals fire while it is held");
        // Relaxed, then stretched again: it answers again.
        piezo.Set(TunnelPiezo.Setting.Tension, 0);
        yield return Until(() => piezo.flatness < 0.05f, 4f);
        yield return new WaitForSecondsRealtime(1.5f);
        most = 0f;
        piezo.Set(TunnelPiezo.Setting.Tension, 100);
        yield return Until(() => piezo.signals > signalsHeld, 5f, () => most = Mathf.Max(most, piezo.open));
        Check(most > 0.6f && piezo.signals > signalsHeld && piezo.ionsIn > inHeld, $"relaxed and stretched again, it opens and fires again ({piezo.signals} signals)");
        piezo.Set(TunnelPiezo.Setting.Tension, 0);
        yield return Until(() => piezo.flatness < 0.05f, 4f);
        yield return new WaitForSecondsRealtime(1.5f);

        // The glass probe pushed into the membrane.
        var rest = TunnelPiezo.probeRest;
        Check((piezo.probeTip - rest).magnitude < 1f && piezo.probePress == 0f, "the glass probe rests above the membrane");
        Check(rest.z < piezo.cutAt - 50f, $"it rests behind the cut, where its dent is drawn ({rest.z:0} Å, the cut at {piezo.cutAt:0} Å)");
        int beforeProbe = piezo.signals;
        most = 0f;
        var down = new Vector3(rest.x, -25f, rest.z);
        yield return Until(() => piezo.signals > beforeProbe && piezo.flatness > 0.8f, 5f, () =>
        {
            piezo.PutProbe(down);
            most = Mathf.Max(most, piezo.open);
        });
        Check(piezo.probePress > 0.9f && piezo.flatness > 0.8f && most > 0.5f && piezo.signals > beforeProbe,
            $"pushed into the membrane, the probe stretches it: flat {piezo.flatness:0.00}, open at most {most:0.00}, {piezo.signals - beforeProbe} new signal(s)");
        piezo.LetGoProbe();
        yield return Until(() => (piezo.probeTip - rest).magnitude < 1f, 3f);
        Check((piezo.probeTip - rest).magnitude < 1f, $"let go, it goes back up ({piezo.probeTip})");
        // By its handle: right and left, up, in and out, the handle always outside the front.
        var handle = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Handle" && x.parent != null && x.parent.name == "Glass probe"
            && x.root.name.StartsWith(box.name.Replace("(Clone)", "")));
        float depth = box.transform.lossyScale.z * 0.5f;
        float Out() => handle != null ? Vector3.Dot(handle.position - box.transform.position, front) - depth : -1f;
        Check(handle != null && handle.GetComponent<BoxCollider>() != null && Out() > 0.01f, $"the probe's handle sticks out of the front ({Out() * 100f:0.0} cm)");
        piezo.PutProbe(new Vector3(rest.x - 60f, rest.y, rest.z));
        yield return Frames(2);
        Check(piezo.probeTip.x < rest.x - 50f, $"moved left by its handle ({piezo.probeTip.x - rest.x:0} Å)");
        piezo.PutProbe(new Vector3(rest.x, rest.y + 200f, rest.z));
        yield return Frames(2);
        Check(piezo.probeTip.y > rest.y + 10f && piezo.probeTip.y < rest.y + 200f, $"lifted, but kept inside the box ({piezo.probeTip.y - rest.y:0} Å up)");
        piezo.PutProbe(new Vector3(rest.x, rest.y, rest.z - 500f));
        yield return Frames(2);
        Check(piezo.probeTip.z < rest.z - 20f && Out() > 0.03f, $"pushed in as far as it goes, the handle is still outside ({piezo.probeTip.z:0} Å, {Out() * 100f:0.0} cm out)");
        piezo.PutProbe(new Vector3(rest.x, rest.y, rest.z + 500f));
        yield return Frames(2);
        Check(piezo.probeTip.z > rest.z + 30f && piezo.probeTip.z < 190f, $"pulled out, its tip stays in the box ({piezo.probeTip.z:0} Å)");
        piezo.LetGoProbe();
        yield return Until(() => (piezo.probeTip - rest).magnitude < 1f, 3f);
        yield return Until(() => piezo.flatness < 0.05f, 4f);
        yield return new WaitForSecondsRealtime(1.5f);

        // Silenced.
        movie.SetShowSites(false);
        yield return Frames(3);
        int inBefore = piezo.ionsIn, signalsBefore = piezo.signals;
        piezo.Set(TunnelPiezo.Setting.Tension, 100);
        yield return new WaitForSecondsRealtime(2f);
        var shownChannel = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(r => r.name == "Piezo1" && r.enabled).ToArray();
        Check(!piezo.present && piezo.open == 0f && piezo.ionsIn == inBefore && piezo.signals == signalsBefore,
            $"Piezo1 silenced: stretching lets nothing in ({piezo.status})");
        Check(shownChannel.Length == 0, "and the channel is not shown");
        movie.SetShowSites(true);
        piezo.Set(TunnelPiezo.Setting.Tension, 0);
        yield return Frames(3);

        // How many ions.
        piezo.Set(TunnelPiezo.Setting.Ions, 10);
        yield return Frames(3);
        counts = piezo.ionCounts;
        Check(counts.outside + counts.entering == 10, $"the Ions slider at 10: {counts.outside + counts.entering} above the membrane");
        yield return new WaitForSecondsRealtime(0.5f);
        labels = panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(labels.Contains("nerve signal") && labels.Contains("ions in"), "the menu's status line counts ions in and nerve signals");

        // Play again; another movie.
        movie.PlayAgain();
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Playing && piezo.signals == 0 && piezo.ionsIn == 0 && piezo.filled, "Play again starts the counts again");
        movie.SetMovie(MovieDefinition.ClickReaction);
        yield return Frames(3);
        Check(!piezo.active && !piezo.shown && !piezo.filled, "choosing another movie takes it away");
    }
}
