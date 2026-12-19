using System.Collections;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Click reaction movie (see <see cref="TunnelClick"/> and <see cref="MovieDefinition.ClickReaction"/>) in
/// the Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>it is the seventh built-in movie, and the Box and Sphere containers carry it;</item>
/// <item>choosing it turns Copper(I) catalyst on and the menu row says so; the Click menu comes out beside the movie
/// menu with its four sliders, and the movie menu's binding-site and binding-time sliders go; Start puts in 8 azides,
/// 8 alkynes and 4 copper pairs, all shown, at about 1 cm per ångström in a 45 cm box;</item>
/// <item>a copper pair put on an alkyne is taken up; an azide pushed onto that alkyne by hand clicks into one 1,4
/// triazole, with a click and a flash, and the copper pair moves on;</item>
/// <item>the Click menu's sliders: moving one changes its setting; fewer azides or alkynes take free ones out, more put
/// them in, the copper pairs follow their slider, and no triazole is ever taken apart (nor by turning copper off);</item>
/// <item>the chance without copper: about 1 in 2000 at 20 °C, 3 in 100 at 100 °C;</item>
/// <item>copper off takes the copper pairs out; heated to 100 °C, pushing azides onto alkynes by hand now and then makes
/// a 1,4 or 1,5 triazole;</item>
/// <item>40 s with copper on at room temperature and the default speed: the molecules move, stay inside, and click by themselves;</item>
/// <item>Play again starts over with 8 and 8; choosing another movie takes them all away.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Click Reaction (in Play mode); logs PASS or FAIL with the tag [Click].
/// </summary>
static class ClickEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    /// <summary>Seconds the run on its own lasts (0 to skip it).</summary>
    public static float runSeconds = 40f;

    [MenuItem("Tunnel/Movie/Test Click Reaction (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Click] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Click Reaction");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Click] Click reaction test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Click] Click reaction test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        void Note(string what) => report.AppendLine($"  note {what}");
        GameObject box = null;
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

    static IEnumerator Body(System.Action<bool, string> Check, System.Action<string> Note, System.Action<GameObject> made, bool shared)
    {
        Check(MovieDefinition.BuiltIn.Count == 7 && MovieDefinition.BuiltIn[6].clicks && MovieDefinition.IsBuiltInId(MovieDefinition.k_ClickReactionId),
            "the Click reaction is the seventh built-in movie");
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        Check(registry.containerBox.GetComponent<TunnelClick>() != null && registry.containerSphere.GetComponent<TunnelClick>() != null,
            "the Box and Sphere containers carry it (Tunnel > Movie > Build Click Reaction)");
        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(registry.containerBox, at, Quaternion.Euler(0f, 30f, 0f));
        made(box);
        box.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        container.Resize(Vector3.one * 0.45f); // (sharing it puts back the prefab's size)
        yield return null;
        var movie = container.movie;
        var click = box.GetComponent<TunnelClick>();
        if (click == null || movie == null)
        {
            Check(false, "the box has its movie and the Click reaction");
            yield break;
        }
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.ClickReaction);
        yield return Frames(3);
        Check(movie.definition.clicks && click.active && click.copper, $"choosing it turns Copper(I) catalyst on ({movie.message})");
        var panel = movie.panel;
        var labels = panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(labels.Contains("Copper(I) catalyst"), "the movie menu's check row reads Copper(I) catalyst");
        var clickMenu = panel != null ? panel.transform.Find("Click Menu") : null;
        var clickSliders = clickMenu != null ? clickMenu.GetComponentsInChildren<UnityEngine.UI.Slider>(true) : new UnityEngine.UI.Slider[0];
        Check(clickMenu != null && clickMenu.gameObject.activeInHierarchy && clickSliders.Length == 4 && clickSliders.All(x => x.interactable),
            $"the Click menu is out beside it with {clickSliders.Length} sliders that can be moved");
        var deadGroups = panel != null ? new[] { "Site Diameter", "Binding Time" }.Select(n => panel.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n)).ToArray() : new Transform[0];
        Check(deadGroups.Length == 2 && deadGroups.All(g => g != null && !g.gameObject.activeSelf), "the movie menu's binding-site and binding-time sliders are put away for it");
        Check(click.Get(TunnelClick.Setting.Azides) == 8 && click.Get(TunnelClick.Setting.Alkynes) == 8 && click.Get(TunnelClick.Setting.CopperPairs) == TunnelClick.k_CopperPairs
            && click.Get(TunnelClick.Setting.Speed) == TunnelClick.k_DefaultSpeed, $"its settings start at 8, 8, {TunnelClick.k_CopperPairs} pairs and {TunnelClick.k_DefaultSpeed}% speed");

        movie.StartMovie();
        yield return Frames(3);
        int azides = click.Count(TunnelClick.Kind.Azide), alkynes = click.Count(TunnelClick.Kind.Alkyne), pairs = click.Count(TunnelClick.Kind.Copper);
        Check(movie.state == TunnelMovie.State.Playing && azides == 8 && alkynes == 8 && pairs == TunnelClick.k_CopperPairs && click.shownCount == 16 + TunnelClick.k_CopperPairs,
            $"Start: {azides} azides, {alkynes} alkynes, {pairs} copper pairs, {click.shownCount} shown, {movie.state}");
        Check(Mathf.Abs(click.Scale() - 0.0099f) < 0.001f, $"about 1 cm per Å in a 45 cm box ({click.Scale() * 100f:0.00} cm)");
        if (shared)
            Check(click.sharedCount == 16 + TunnelClick.k_CopperPairs, $"the host shares all {16 + TunnelClick.k_CopperPairs} ({click.sharedCount})");
        Check(container.temperature > 0f, $"the container has heat ({TunnelContainer.Kelvin(container.temperature) - 273.15f:0} °C)");
        yield return new WaitForSecondsRealtime(1f); // (the menu refreshes now and then)
        labels = panel != null ? string.Join(" | ", panel.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text)) : "";
        Check(labels.Contains(" azides, ") && labels.Contains("triazoles made"), "the menu's status line counts them");

        // Paused, so nothing meets by itself: a copper pair onto an alkyne, then an azide pushed onto that alkyne by hand.
        movie.Pause();
        yield return Frames(2);
        var parts = click.particles;
        int freeCopper = click.Count(TunnelClick.Kind.Copper), azidesNow = click.Count(TunnelClick.Kind.Azide), alkynesNow = click.Count(TunnelClick.Kind.Alkyne);
        int made14Now = click.made14, made15Now = click.made15, heard = click.clicksHeard;
        var alkyne = parts.First(p => p.kind == (byte)TunnelClick.Kind.Alkyne && !p.copper);
        var pair = parts.First(p => p.kind == (byte)TunnelClick.Kind.Copper);
        var spot = new Vector3(0.05f, 0.02f, -0.03f);
        click.PutAt(alkyne.id, spot, true);
        click.PutAt(pair.id, spot + Vector3.right * 0.01f, false);
        yield return Frames(2);
        bool took = click.particles.Any(p => p.id == alkyne.id && p.copper);
        Check(took && click.Count(TunnelClick.Kind.Copper) == freeCopper - 1, $"an alkyne meeting a copper pair takes it ({click.Count(TunnelClick.Kind.Copper)} pairs left free)");
        var azide = click.particles.First(p => p.kind == (byte)TunnelClick.Kind.Azide);
        click.PutAt(alkyne.id, spot, true);
        click.PutAt(azide.id, spot - Vector3.right * 0.01f, true);
        yield return Frames(3);
        Check(click.made14 == made14Now + 1 && click.made15 == made15Now && click.Count(TunnelClick.Kind.Azide) == azidesNow - 1
            && click.Count(TunnelClick.Kind.Alkyne) == alkynesNow - 1 && click.Count(TunnelClick.Kind.Copper) + click.alkynesWithCopper == freeCopper,
            $"an azide pushed onto it clicks into a 1,4 triazole and the copper moves on ({click.status})");
        yield return Frames(3);
        Check(click.shownCount == click.particles.Count, $"what is shown follows ({click.shownCount} shown)");
        Check(click.clicksHeard == heard + 1 && click.flashesShown >= 1, $"with a click heard and a flash shown here ({click.clicksHeard - heard} click, {click.flashesShown} flash)");

        // The Click menu's sliders, with it paused: no triazole is ever taken apart.
        int Triazoles() => click.Count(TunnelClick.Kind.Triazole14) + click.Count(TunnelClick.Kind.Triazole15);
        int CopperInAll() => click.Count(TunnelClick.Kind.Copper) + click.alkynesWithCopper;
        int triazoles = Triazoles();
        Check(triazoles == 1, $"the triazole is in the container ({triazoles})");
        if (clickSliders.Length == 4)
        {
            clickSliders[0].value = 3; // azides: 8 → 3, but one has reacted: 7 free become 2
            yield return Frames(2);
            Check(click.Get(TunnelClick.Setting.Azides) == 3 && click.Count(TunnelClick.Kind.Azide) == 2,
                $"the azide slider to 3 takes 5 free azides out ({click.Count(TunnelClick.Kind.Azide)} left)");
        }
        click.Set(TunnelClick.Setting.Alkynes, 12);
        yield return Frames(2);
        Check(click.Count(TunnelClick.Kind.Alkyne) == 11, $"alkynes to 12 puts 4 more in ({click.Count(TunnelClick.Kind.Alkyne)} free)");
        click.Set(TunnelClick.Setting.Alkynes, 0);
        click.Set(TunnelClick.Setting.Azides, 0);
        yield return Frames(2);
        Check(click.Count(TunnelClick.Kind.Alkyne) == 0 && click.Count(TunnelClick.Kind.Azide) == 0 && Triazoles() == triazoles,
            $"none of either: every free one taken out, the triazole kept ({Triazoles()})");
        click.Set(TunnelClick.Setting.CopperPairs, 9);
        yield return Frames(2);
        Check(CopperInAll() == 9, $"copper pairs to 9 ({CopperInAll()} in the container)");
        click.Set(TunnelClick.Setting.CopperPairs, 2);
        yield return Frames(2);
        Check(CopperInAll() == 2, $"copper pairs to 2 ({CopperInAll()})");
        click.Set(TunnelClick.Setting.Speed, 100);
        Check(click.Get(TunnelClick.Setting.Speed) == 100, "speed to 100%");
        click.Set(TunnelClick.Setting.Speed, TunnelClick.k_DefaultSpeed);
        click.Set(TunnelClick.Setting.CopperPairs, TunnelClick.k_CopperPairs);
        click.Set(TunnelClick.Setting.Azides, 8);
        click.Set(TunnelClick.Setting.Alkynes, 8);
        yield return Frames(2);
        Check(click.Count(TunnelClick.Kind.Azide) == 8 && click.Count(TunnelClick.Kind.Alkyne) == 8 && Triazoles() == triazoles,
            $"back to 8 and 8: they are put in again, beside the triazole ({click.status})");

        // The odds without copper.
        float room = click.thermalChance;
        container.SetTemperature(TunnelContainer.k_MaxTemperature);
        yield return null;
        float hot = click.thermalChance;
        Check(room > 0.0003f && room < 0.001f && Mathf.Abs(hot - 0.03f) < 0.002f, $"without copper: {room * 2000f:0.0} in 2000 at 20 °C, {hot * 100f:0.0} in 100 at 100 °C");

        // Copper off; hot; azides pushed onto alkynes by hand now and then join.
        movie.SetShowSites(false);
        yield return Frames(3);
        Check(!click.copper && click.Count(TunnelClick.Kind.Copper) == 0 && click.alkynesWithCopper == 0 && Triazoles() == triazoles,
            "copper off takes the copper pairs out, and leaves the triazole");
        int before = click.made14 + click.made15;
        int tries = 0;
        for (; tries < 60 && click.made14 + click.made15 == before; tries++)
        {
            var list = click.particles;
            var a = list.FirstOrDefault(p => p.kind == (byte)TunnelClick.Kind.Azide);
            var b = list.FirstOrDefault(p => p.kind == (byte)TunnelClick.Kind.Alkyne);
            if (a.id == 0 || b.id == 0)
                break;
            var where = new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f));
            click.PutAt(a.id, where + Vector3.right * 0.18f, true); // apart first, so each meeting is a new one
            yield return null;
            click.PutAt(b.id, where, true);
            click.PutAt(a.id, where + Vector3.right * 0.005f, true);
            yield return Frames(2);
        }
        Check(click.made14 + click.made15 > before, $"hot, no copper, by hand: joined after {tries} meetings ({click.made14} × 1,4, {click.made15} × 1,5 in all)");

        // On its own: copper on, room temperature, 20 s.
        if (runSeconds > 0f)
        {
            movie.PlayAgain();
            container.SetTemperature(TunnelContainer.k_RoomTemperature);
            movie.SetShowSites(true);
            yield return Frames(3);
            Check(click.made14 == 0 && click.made15 == 0 && click.Count(TunnelClick.Kind.Azide) == 8 && click.Count(TunnelClick.Kind.Alkyne) == 8,
                $"Play again starts over: {click.status}");
            var start = click.particles.ToDictionary(p => p.id, p => p.position);
            float t0 = Time.realtimeSinceStartup;
            int frames = 0;
            bool inside = true;
            float half = 0.225f;
            while (Time.realtimeSinceStartup - t0 < runSeconds)
            {
                yield return null;
                frames++;
                foreach (var p in click.particles)
                    if (Mathf.Abs(p.position.x) > half || Mathf.Abs(p.position.y) > half || Mathf.Abs(p.position.z) > half)
                        inside = false;
            }
            float moved = click.particles.Where(p => start.ContainsKey(p.id)).Select(p => (p.position - start[p.id]).magnitude).DefaultIfEmpty(0f).Average();
            Check(moved > 0.02f && inside, $"in {runSeconds:0} s they move (on average {moved * 100f:0} cm from where they began) and stay inside");
            Check(click.made14 >= 1 && click.made15 == 0 && Triazoles() == click.made14,
                $"with copper, slowed to {click.Get(TunnelClick.Setting.Speed)}%, they click by themselves, only into 1,4, and every one stays: {click.status} ({frames / runSeconds:0} frames a second here)");
        }

        // Another movie: all taken away.
        movie.SetMovie(MovieDefinition.AntibodyAction);
        yield return Frames(3);
        Check(!click.active && click.particles.Count == 0 && click.shownCount == 0, "choosing another movie takes them all away");
    }
}
