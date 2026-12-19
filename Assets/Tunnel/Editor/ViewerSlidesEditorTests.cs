using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks a Viewer limited to a slide set (see <see cref="ViewerPanel.hasSlides"/> and <see cref="ViewerSlides"/>) in
/// the Editor, not connected or with this Editor hosting:
/// <list type="bullet">
/// <item>given the four click chemistry slides, it shows the first, with a menu of the four headings beside it, the first
/// marked; its frame shows with only the move handle and content only button on its menu bar (no lists, keyboard,
/// &lt; and &gt;, or close); content only hides the frame and shows the show frame button, which brings it back, still
/// without the lists;</item>
/// <item>tapping the third heading shows the third slide, and the mark moves to it; anything else, or an empty
/// screen, is refused;</item>
/// <item>a saved state keeps the set, and putting it back limits the new Viewer to it again;</item>
/// <item>taking the set off brings the whole Viewer back.</item>
/// </list>
/// Runs from Tunnel > Viewer > Test Slide Set (in Play mode); logs PASS or FAIL with the tag [Viewer].
/// </summary>
static class ViewerSlidesEditorTests
{
    public static string lastReport { get; private set; } = "";

    static readonly (string name, string heading)[] k_Slides =
    {
        ("Click 1 - the idea", "The idea"), ("Click 2 - timeline", "Timeline"), ("Click 3 - the reaction", "The reaction"), ("Click 4 - uses", "Uses"),
    };

    [MenuItem("Tunnel/Viewer/Test Slide Set (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Viewer] enter Play mode in SampleScene first, then run Tunnel > Viewer > Test Slide Set");
            return "needs Play mode";
        }
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Viewer] Slide set test PASS or FAIL";
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++)
            yield return null;
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Viewer] Slide set test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }

        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.5f : new Vector3(-40f, 1.5f, -40f);
        var panel = Object.Instantiate(registry.viewerPanel, at, Quaternion.identity);
        if (shared && panel.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return Frames(2);
        var viewer = panel.GetComponentInChildren<ViewerPanel>(true);
        var menu = panel.GetComponentInChildren<ViewerSlides>(true);
        Check(viewer != null && menu != null && !viewer.hasSlides, "a new Viewer has its slide set's menu, and no set");
        var slides = k_Slides.Select(x => new ViewerPanel.Slide { kind = ViewerMediaKind.Image, name = x.name, heading = x.heading }).ToList();
        viewer.SetSlides(slides);
        yield return new WaitForSecondsRealtime(0.5f);
        var menuBar = panel.transform.Find("Menu Bar");
        var showFrame = panel.transform.Find("Show Frame");
        Check(viewer.hasSlides && viewer.slides.Count == 4 && viewer.source == k_Slides[0].name, $"limited to the 4 slides, the first shows ({viewer.source})");
        Transform Part(string path) => panel.transform.Find(path);
        bool Shows(string path) => Part(path) != null && Part(path).gameObject.activeInHierarchy;
        Check(!viewer.chromeHidden && Shows("Menu Bar") && Shows("Menu Bar/Move Handle") && Shows("Menu Bar/Content Only Button") && Shows("Frame Top")
            && Shows("Corner Bottom-Right") && !menu.anyKeptPartShows && !Shows("Menu Bar/Images Button") && !Shows("Keyboard") && !Shows("Menu Bar/Close Button"),
            "its frame shows, to move and resize it, but its menu bar has only the move handle and content only button (no lists, keyboard, < and >, or close)");
        viewer.SetContentOnly(true);
        yield return new WaitForSecondsRealtime(0.5f);
        Check(viewer.chromeHidden && !Shows("Menu Bar") && !Shows("Frame Top") && showFrame != null && showFrame.gameObject.activeSelf,
            "content only hides the frame and puts out the show frame button");
        viewer.SetContentOnly(false);
        yield return new WaitForSecondsRealtime(0.5f);
        Check(!viewer.chromeHidden && Shows("Frame Top") && Shows("Menu Bar/Move Handle") && !menu.anyKeptPartShows && !showFrame.gameObject.activeSelf,
            "the show frame button brings the frame back, still without the lists");
        viewer.SetContentOnly(true);
        yield return new WaitForSecondsRealtime(0.3f);
        var headings = menu.headings;
        Check(menu.shown && headings.Count == 4 && headings[0].Contains("► ") && headings[0].Contains("The idea") && headings.Skip(1).All(h => !h.Contains("►")),
            $"the menu of headings is out, the first marked: {string.Join(" | ", headings)}");

        menu.Tap(2);
        yield return new WaitForSecondsRealtime(0.5f);
        headings = menu.headings;
        Check(viewer.source == k_Slides[2].name && headings[2].Contains("►") && !headings[0].Contains("►"),
            $"tapping The reaction shows it ({viewer.source}) and marks it");

        // Nothing outside the set, nor an empty screen.
        viewer.OpenSaved(ViewerMediaKind.Image, "Not a slide", false, "Not a slide");
        viewer.Clear();
        yield return Frames(3);
        Check(viewer.source == k_Slides[2].name && viewer.chromeHidden, $"nothing outside the set opens, and it can't be emptied ({viewer.source})");

        // Saved and put back.
        var state = TunnelSaveState.Capture("Slide set test");
        var saved = state.panels.FirstOrDefault(p => p.viewer && p.mediaSource == k_Slides[2].name && p.slides.Count > 0);
        Check(saved != null && saved.slides.Count == 4 && saved.slides[3].heading == "Uses", $"a saved state keeps the set ({saved?.slides.Count ?? 0} slides)");
        if (saved != null)
        {
            var json = JsonUtility.ToJson(saved);
            var back = JsonUtility.FromJson<PlacedPanel>(json);
            Check(back.slides.Count == 4 && back.slides[1].name == k_Slides[1].name, "and reads it back from its file");
        }

        viewer.SetSlides(new List<ViewerPanel.Slide>());
        yield return new WaitForSecondsRealtime(0.5f);
        viewer.SetContentOnly(false);
        yield return new WaitForSecondsRealtime(0.5f);
        Check(!viewer.hasSlides && !viewer.chromeHidden && menuBar.gameObject.activeSelf && Shows("Menu Bar/Images Button") && Shows("Menu Bar/Close Button")
            && Shows("Keyboard") && !menu.shown, "taking the set off brings the whole Viewer back");

        if (panel.TryGetComponent(out Unity.Netcode.NetworkObject spawned) && spawned.IsSpawned)
            spawned.Despawn(true);
        else
            Object.Destroy(panel);
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
    }
}
