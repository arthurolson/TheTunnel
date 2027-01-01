using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tunnel > Menu > Test Panels (in Play mode, SampleScene): presses the TS Menu's buttons as someone in the headset
/// would. Content > Panels opens the list of panels (click chemistry, Piezo, transthyretin, ribosome, spike), each row
/// saying whose it is. Pressing Click chemistry puts it on the TS Menu's wall (the right): the slides, the title sign,
/// the Click reaction box with its menu open, its sign and a blue "Next" button under it, nothing covering anything
/// else or the menu's button, all inside the segment. On slide 3, pressing Next takes away the click reaction's box and
/// sign and puts Click DNA labelling's in the same place, with a "Back" button; the slides are the same Viewer, in the
/// same place, still on slide 3, and the title the same sign. Back brings the click reaction again. A saved state taken
/// now keeps the buttons' actions. Then the TS Menu goes to the left wall, and Spike puts Andrew Ward's panel there,
/// the spring close-up first, its Next going to the spikes on the virus; the right wall keeps click chemistry. Works not
/// connected and with this Editor hosting.
/// </summary>
static class PanelsEditorTests
{
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    const System.Reflection.BindingFlags k_Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    [MenuItem("Tunnel/Menu/Test Panels (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Panel] enter Play mode in SampleScene first, then run Tunnel > Menu > Test Panels");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Panel] PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Panel] panels test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        var made = new List<GameObject>();
        var body = Body(Check, made);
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
        foreach (var go in made)
            if (go != null)
            {
                if (go.TryGetComponent(out Unity.Netcode.NetworkObject n) && n.IsSpawned)
                    n.Despawn(true);
                else
                    Object.Destroy(go);
            }
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    static T Get<T>(object owner, string name)
    {
        var type = owner.GetType();
        var field = type.GetField(name, k_Private);
        if (field != null)
            return (T)field.GetValue(owner);
        return (T)type.GetProperty(name, k_Private).GetValue(owner);
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++)
            yield return null;
    }

    static void Press(Component button) => button.GetComponent<Button>().onClick.Invoke();

    static IEnumerator Body(System.Action<bool, string> Check, List<GameObject> made)
    {
        var menu = Object.FindObjectsByType<TunnelMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(m => m.gameObject.activeInHierarchy).OrderBy(m => m.transform.position.z).FirstOrDefault();
        Check(menu != null, "the scene has a TS Menu");
        if (menu == null)
            yield break;
        var menuPanel = Get<GameObject>(menu, "m_MenuPanel").transform;
        var menuButton = Get<Button>(menu, "m_MenuButton");
        var content = menuPanel.Find(TunnelMenuGroups.k_GroupButtons[1]);
        var panelsButton = menuPanel.Find("Panels Button");
        var list = menu.transform.parent.GetComponentInChildren<TunnelPanelListMenu>(true);
        Check(panelsButton != null && list != null, "the TS Menu has a Panels button and list");
        if (panelsButton == null || list == null)
            yield break;

        // With a second segment beside this one, so a panel spilling past this segment's ends would show.
        if (TunnelSaveState.Segments().Count < 2)
        {
            var actions = menu.GetComponentInParent<TunnelSegmentLink>(true)?.GetComponentInChildren<TunnelSegmentActions>(true);
            var added = actions != null ? actions.AddSegmentAtEnd() : null;
            yield return Frames(10);
            if (added != null)
                made.Add(added);
        }
        if (menu.onLeftWall)
        {
            Press(Get<Button>(menu, "m_OtherWallButton"));
            yield return Frames(5);
        }
        if (!Get<bool>(menu, "isOpen"))
        {
            Press(menuButton);
            yield return Frames(5);
        }
        Press(content);
        yield return Frames(5);
        Check(panelsButton.gameObject.activeSelf, "Content shows the Panels button");
        Press(panelsButton);
        yield return Frames(5);
        var label = panelsButton.GetComponentInChildren<TMP_Text>(true);
        Check(list.shown && label.text == "Hide Panels", "Content > Panels opens the Panels list (the button then says Hide Panels)");
        var names = list.listed.Select(p => p.id).ToList();
        Check(names.SequenceEqual(new[] { "click-chemistry", "piezo-channel", "tafamidis-transthyretin", "ribosome-assembly", "spike" }),
            $"it lists the five panels in the tunnel's order ({string.Join(", ", names)})");
        var rowTexts = list.rows.Select(r => r.GetComponentInChildren<TMP_Text>(true).text).ToList();
        Check(rowTexts.Count == 5 && rowTexts[0].StartsWith("Click chemistry") && rowTexts[0].Contains("Sharpless") && rowTexts[4].Contains("Andrew Ward") && rowTexts[4].Contains("2 movies"),
            $"each row says what it's about and whose it is ({rowTexts.FirstOrDefault()?.Replace("\n", " / ")})");
        var listRect = (RectTransform)list.transform;
        Check(list.rows.All(r => { var rr = (RectTransform)r.transform; return Mathf.Abs(rr.anchoredPosition.y) + rr.sizeDelta.y * 0.5f <= listRect.sizeDelta.y * 0.5f + 1f; }),
            "the rows fit inside the list");

        int segment = TunnelSaveState.SegmentIndexOf(list.transform.position);
        int segments = TunnelSaveState.Segments().Count;
        var frame = TunnelSaveState.Segments()[segment].transform;
        float Across(Component c) => frame.InverseTransformPoint(c.transform.position).x;
        List<GameObject> Wall(bool right) => TunnelSaveState.OnWall(segment, right);
        string Elsewhere() => string.Join(",", Enumerable.Range(0, segments).Where(s => s != segment)
            .Select(s => TunnelSaveState.OnWall(s, false).Count + "/" + TunnelSaveState.OnWall(s, true).Count));
        string others = Elsewhere();
        List<TunnelContainer> Boxes(bool right) => Wall(right).Select(g => g.GetComponentInChildren<TunnelContainer>(true)).Where(c => c != null).ToList();
        List<TunnelSign> Signs(bool right) => Wall(right).Select(g => g.GetComponentInChildren<TunnelSign>(true)).Where(c => c != null).ToList();
        ViewerPanel ViewerOn(bool right) => Object.FindObjectsByType<ViewerPanel>(FindObjectsSortMode.None)
            .FirstOrDefault(v => TunnelSaveState.SegmentIndexOf(v.transform.position) == segment && (Across(v) > 0f) == right && v.hasSlides);
        string MovieIn(TunnelContainer box) => box != null && box.movie != null && box.movie.definition != null ? box.movie.definition.id : "none";
        List<TunnelSign> Buttons(bool right) => Signs(right).Where(s => TunnelPanels.IsButton(s.action)).ToList();

        // Along the tunnel and up, in the segment's frame: a thing's extent (boxes by their size, signs by theirs,
        // Viewers by their canvas), to check nothing covers anything else or the TS Menu's button.
        (float lo, float hi, float bottom, float top) Extent(GameObject go)
        {
            var c = frame.InverseTransformPoint(go.transform.position);
            var box = go.GetComponentInChildren<TunnelContainer>(true);
            if (box != null)
            {
                c = frame.InverseTransformPoint(box.transform.position);
                var half = box.transform.lossyScale * 0.5f;
                float along = Mathf.Abs(frame.InverseTransformDirection(box.transform.right).z) * half.x + Mathf.Abs(frame.InverseTransformDirection(box.transform.forward).z) * half.z;
                return (c.z - along, c.z + along, c.y - half.y, c.y + half.y);
            }
            var sign = go.GetComponentInChildren<TunnelSign>(true);
            if (sign != null)
            {
                c = frame.InverseTransformPoint(sign.transform.position);
                var h = sign.worldHalfSize;
                return (c.z - h.x, c.z + h.x, c.y - h.y, c.y + h.y);
            }
            var rect = go.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.GetComponent<Canvas>() != null);
            if (rect == null)
                return (c.z, c.z, c.y, c.y);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var local = corners.Select(p => frame.InverseTransformPoint(p)).ToArray();
            return (local.Min(p => p.z), local.Max(p => p.z), local.Min(p => p.y), local.Max(p => p.y));
        }
        bool Covers((float lo, float hi, float bottom, float top) a, (float lo, float hi, float bottom, float top) b) =>
            a.lo < b.hi - 0.01f && b.lo < a.hi - 0.01f && a.bottom < b.top - 0.01f && b.bottom < a.top - 0.01f;
        (float, float, float, float) ButtonExtent()
        {
            var corners = new Vector3[4];
            ((RectTransform)menuButton.transform).GetWorldCorners(corners);
            var local = corners.Select(p => frame.InverseTransformPoint(p)).ToArray();
            return (local.Min(p => p.z), local.Max(p => p.z), local.Min(p => p.y), local.Max(p => p.y));
        }
        string Clash(List<GameObject> things)
        {
            float half = TunnelSaveState.Segments()[segment].length * 0.5f + 0.05f;
            foreach (var a in things)
            {
                var ea = Extent(a);
                if (ea.lo < -half || ea.hi > half)
                    return $"{a.name} runs past the segment's end ({ea.lo:0.00} to {ea.hi:0.00})";
                if (Covers(ea, ButtonExtent()))
                    return $"{a.name} covers the TS Menu button";
                foreach (var b in things)
                    if (a != b && Covers(ea, Extent(b)))
                        return $"{a.name} ({ea.lo:0.00}..{ea.hi:0.00}, {ea.bottom:0.00}..{ea.top:0.00}) covers {b.name} ({Extent(b).lo:0.00}..{Extent(b).hi:0.00}, {Extent(b).bottom:0.00}..{Extent(b).top:0.00})";
            }
            return null;
        }
        IEnumerator Settle(bool right, string movie)
        {
            for (int i = 0; i < 300; i++)
            {
                yield return null;
                if (i > 10 && !TunnelSaveState.busy && Boxes(right).Count == 1 && MovieIn(Boxes(right)[0]) == movie && Buttons(right).Count > 0)
                    break;
            }
            yield return Frames(10);
        }
        string Layout(bool right) => string.Join("; ", Wall(right).Select(g => { var e = Extent(g); return $"{g.name.Replace("(Clone)", "")} z {e.lo:0.00}..{e.hi:0.00} y {e.bottom:0.00}..{e.top:0.00}"; }));

        // Click chemistry on the right wall (the TS Menu's).
        Press(list.rows[0]);
        yield return Settle(true, "click-reaction");
        var right = Wall(true);
        Debug.Log($"[Panel] right wall after Click chemistry: {Layout(true)}");
        Check(right.Count == 5, $"Click chemistry puts 5 things on the right wall: slides, title, box, sign, button ({right.Count})");
        var viewer = ViewerOn(true);
        Check(viewer != null && viewer.slides.Count == 4, $"the Viewer with the four click slides ({(viewer != null ? viewer.slides.Count : 0)})");
        var box = Boxes(true).FirstOrDefault();
        Check(MovieIn(box) == "click-reaction" && box.movie.controlsShown && box.isSetInWall, "the Click reaction box, set into the wall, its menu open");
        var title = Signs(true).FirstOrDefault(s => s.text.StartsWith("Click chemistry"));
        Check(title != null && string.IsNullOrEmpty(title.action), "the title sign, Click chemistry");
        var stageSign = Signs(true).FirstOrDefault(s => s.text.StartsWith("The click reaction"));
        Check(stageSign != null && !stageSign.text.Contains("next movie"), "the click reaction's sign, without its old line about the next movie");
        var next = Buttons(true).FirstOrDefault();
        Check(Buttons(true).Count == 1 && next.text.StartsWith("Next: click a glowing dye onto DNA") && next.action == "panel:click-chemistry:1" && next.actionButton != null && next.actionButton.gameObject.activeInHierarchy,
            $"a Next button under it, pressable ({next?.text})");
        if (next != null && stageSign != null && box != null)
        {
            var en = Extent(next.gameObject);
            var es = Extent(stageSign.gameObject);
            var eb = Extent(box.gameObject);
            Check(en.bottom > eb.top && en.top < es.bottom, $"the button sits between the box's top ({eb.top:0.00}) and the sign ({es.bottom:0.00}): {en.bottom:0.00} to {en.top:0.00}");
        }
        string clash = Clash(right);
        Check(clash == null, clash ?? "nothing covers anything else or the TS Menu's button, and all of it is within the segment");
        var font = next != null ? next.textMesh.font : null;
        Check(font != null && font.HasCharacter('►', true, true) && font.HasCharacter('◄', true, true), "the signs' font draws ► and ◄");

        // On slide 3, Next: Click DNA labelling in the click reaction's place; the slides and title as they were.
        if (viewer != null && viewer.slides.Count > 2)
        {
            viewer.ShowSlide(viewer.slides[2]);
            yield return Frames(20);
        }
        string slideTitle = viewer != null ? viewer.title : "";
        var viewerAt = viewer != null ? viewer.transform.position : Vector3.zero;
        var titleAt = title != null ? title.transform.position : Vector3.zero;
        var boxAt = box != null ? box.transform.position : Vector3.zero;
        var stageAt = stageSign != null ? stageSign.transform.position : Vector3.zero;
        if (next != null)
            next.actionButton.onClick.Invoke();
        yield return Settle(true, "click-dna-labelling");
        Debug.Log($"[Panel] right wall after Next: {Layout(true)}");
        right = Wall(true);
        Check(right.Count == 5, $"Next leaves 5 things on the right wall ({right.Count})");
        var dna = Boxes(true).FirstOrDefault();
        Check(Boxes(true).Count == 1 && MovieIn(dna) == "click-dna-labelling" && dna.movie.controlsShown, "the click reaction's box is gone and Click DNA labelling's is there, its menu open");
        Check(dna != null && Mathf.Abs(frame.InverseTransformPoint(dna.transform.position).z - frame.InverseTransformPoint(boxAt).z) < 0.01f,
            "in the same place along the wall");
        Check(viewer != null && ViewerOn(true) == viewer && (viewer.transform.position - viewerAt).magnitude < 0.001f && viewer.title == slideTitle,
            $"the slides are the same Viewer, in the same place, on the same slide ({slideTitle})");
        Check(title != null && Signs(true).Contains(title) && (title.transform.position - titleAt).magnitude < 0.001f, "the title is the same sign, where it was");
        var dnaSign = Signs(true).FirstOrDefault(s => s.text.StartsWith("Click DNA labelling"));
        Check(dnaSign != null && stageSign == null, "the click reaction's sign is gone and the DNA labelling sign is there");
        var back = Buttons(true).FirstOrDefault();
        Check(Buttons(true).Count == 1 && back.text.Contains("Back: the click reaction") && back.action == "panel:click-chemistry:0", $"a Back button ({back?.text})");
        clash = Clash(right);
        Check(clash == null, clash ?? "nothing covers anything else or the TS Menu's button");

        // Back.
        if (back != null)
            back.actionButton.onClick.Invoke();
        yield return Settle(true, "click-reaction");
        right = Wall(true);
        Check(right.Count == 5 && MovieIn(Boxes(true).FirstOrDefault()) == "click-reaction" && Buttons(true).FirstOrDefault()?.action == "panel:click-chemistry:1"
            && ViewerOn(true) == viewer && viewer.title == slideTitle,
            "Back brings the click reaction again, the slides still on their slide, and nothing left over");

        // A saved state keeps the buttons' actions.
        var state = TunnelSaveState.Capture("panel test");
        var savedButton = state.signs.FirstOrDefault(s => s.record.action == "panel:click-chemistry:1");
        var savedMember = state.signs.FirstOrDefault(s => s.record.action == "panel:click-chemistry");
        Check(savedButton != null && savedMember != null && state.signs.Count(s => s.record.text.StartsWith("Click chemistry") && string.IsNullOrEmpty(s.record.action)) >= 1,
            "a saved state keeps the Next button's and the stage sign's actions, and the title plain");

        // The TS Menu on the left wall: Ward's panel there, the spring close-up first, then the spikes on the virus.
        Press(Get<Button>(menu, "m_OtherWallButton"));
        yield return Frames(5);
        Check(menu.onLeftWall, "the left wall's TS Menu button brings the menu across");
        if (!list.shown)
        {
            if (!panelsButton.gameObject.activeSelf)
            {
                Press(content);
                yield return Frames(5);
            }
            Press(panelsButton);
            yield return Frames(5);
        }
        Check(list.shown && Across(list) < 0f, "the Panels list opens on the left wall");
        Press(list.rows[4]);
        yield return Settle(false, "spike-spring");
        var left = Wall(false);
        Debug.Log($"[Panel] left wall after Spike: {Layout(false)}");
        Check(left.Count == 5 && MovieIn(Boxes(false).FirstOrDefault()) == "spike-spring" && ViewerOn(false)?.slides.Count == 5
            && Signs(false).Any(s => s.text.StartsWith("Holding the spike still")) && Signs(false).Any(s => s.text.StartsWith("The spring, close up")),
            $"Spike puts Andrew Ward's panel on the left wall: slides, title, the spring close-up's box and sign, a button ({left.Count} things)");
        var wardNext = Buttons(false).FirstOrDefault();
        Check(wardNext != null && wardNext.text.StartsWith("Next: spikes on the virus, and antibodies"), $"its Next goes to the spikes on the virus ({wardNext?.text})");
        clash = Clash(left);
        Check(clash == null, clash ?? "nothing there covers anything else or the TS Menu's button");
        Check(Wall(true).Count == 5 && MovieIn(Boxes(true).FirstOrDefault()) == "click-reaction", "and the right wall keeps click chemistry");
        if (wardNext != null)
            wardNext.actionButton.onClick.Invoke();
        yield return Settle(false, "spike-locked-or-sprung");
        left = Wall(false);
        Debug.Log($"[Panel] left wall after Next: {Layout(false)}");
        Check(left.Count == 5 && MovieIn(Boxes(false).FirstOrDefault()) == "spike-locked-or-sprung" && Signs(false).Any(s => s.text.StartsWith("SARS-CoV-2 spikes"))
            && Buttons(false).FirstOrDefault()?.text.Contains("Back: the spring, close up") == true,
            "Next puts the spikes on the virus in its place, with a Back button");
        clash = Clash(left);
        Check(clash == null, clash ?? "nothing there covers anything else or the TS Menu's button");
        Check(Elsewhere() == others, $"the other segments' walls are as they were ({others})");

        // Leave the menu as found: home, no list, closed.
        Press(panelsButton);
        yield return Frames(5);
        Check(!list.shown && label.text == "Panels", "pressing Panels again hides the list");
        Press(Get<Button>(menu, "m_OtherWallButton"));
        yield return Frames(5);
        if (Get<bool>(menu, "isOpen"))
        {
            Press(menuButton);
            yield return Frames(5);
        }
        Check(!menu.onLeftWall && !Get<bool>(menu, "isOpen"), "the TS Menu goes home and closes");
    }
}
