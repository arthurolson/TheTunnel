using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tunnel > Menu > Test Menu Groups (in Play mode, SampleScene): presses the TS Menu's buttons as someone in the
/// headset would and checks the three groups. The menu opens with only Tunnel segment, Content and Global ops; each
/// one shows its own buttons, in order, under it and inside the panel, and hides the other groups'; pressing it again
/// closes it; the Align to QR line shows only with Tunnel segment; changing group closes a list open beside the menu.
/// Then Content's 3D movies button opens the list of every movie, and pressing a movie's row puts a box beside the
/// list with that movie chosen and its menu open. Only movies with a wall setup have a check box, and a pair's rows say
/// the two go up together. Ticked, Spike: locked or sprung puts the spike pair (both boxes, the slides and three signs)
/// onto the TS Menu's wall (the right), in a row that doesn't cover itself or the menu's button. Then the left wall's TS
/// Menu button brings the menu across, open, with its lists on its other side; a movie pressed there stands on the left;
/// ticked, Click DNA labelling puts the click pair on the left wall while the right keeps the spikes; the right wall's
/// button brings the menu home. The other segments keep what they had. Works not connected and with this Editor hosting.
/// </summary>
static class MenuGroupsEditorTests
{
    /// <summary>The last result, for whoever ran it from a script.</summary>
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    const System.Reflection.BindingFlags k_Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    [MenuItem("Tunnel/Menu/Test Menu Groups (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[TS Menu] enter Play mode in SampleScene first, then run Tunnel > Menu > Test Menu Groups");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [TS Menu] PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[TS Menu] menu groups test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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

    static IEnumerator Body(System.Action<bool, string> Check, List<GameObject> made)
    {
        var menu = Object.FindObjectsByType<TunnelMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(m => m.gameObject.activeInHierarchy).OrderBy(m => m.transform.position.z).FirstOrDefault();
        Check(menu != null, "the scene has a TS Menu");
        if (menu == null)
            yield break;
        var menuPanel = menu.transform.Find("Menu Panel");
        var groupButtons = TunnelMenuGroups.k_GroupButtons.Select(n => menuPanel != null ? menuPanel.Find(n) : null).ToArray();
        Check(groupButtons.All(b => b != null), "the menu panel has the Tunnel segment, Content and Global ops buttons");
        if (groupButtons.Any(b => b == null))
            yield break;
        TunnelMenuGroups.Group Open() => Get<TunnelMenuGroups.Group>(menu, "group");
        void Press(Transform t) => t.GetComponent<Button>().onClick.Invoke();

        // The menu open, with no group open.
        if (!Get<bool>(menu, "isOpen"))
        {
            Press(Get<Button>(menu, "m_MenuButton").transform);
            yield return Frames(5);
        }
        if (Open() != TunnelMenuGroups.Group.None)
        {
            Press(groupButtons[(int)Open() - 1]);
            yield return Frames(5);
        }
        Check(Get<bool>(menu, "isOpen") && menuPanel.gameObject.activeInHierarchy, "the TS Menu opens");
        var members = TunnelMenuGroups.k_Members.SelectMany(g => g).Select(n => menuPanel.Find(n)).Where(t => t != null).ToList();
        var active = menuPanel.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name).ToList();
        Check(active.SequenceEqual(TunnelMenuGroups.k_GroupButtons),
            $"at first it shows only the three group buttons (shows: {string.Join(", ", active)})");
        Check(members.Count == TunnelMenuGroups.k_Members.Sum(g => g.Length),
            $"every button of every group is in the menu panel ({members.Count} of {TunnelMenuGroups.k_Members.Sum(g => g.Length)})");
        Check(groupButtons.Select(b => b.GetComponentInChildren<TMP_Text>(true).text).SequenceEqual(new[] { "+  Tunnel segment", "+  Content", "+  Global ops" }),
            "the group buttons say + Tunnel segment, + Content, + Global ops");

        var panelRect = (RectTransform)menuPanel;
        for (int g = 0; g < 3; g++)
        {
            var which = (TunnelMenuGroups.Group)(g + 1);
            string title = TunnelMenuGroups.k_GroupTitles[g];
            Press(groupButtons[g]);
            yield return Frames(5);
            Check(Open() == which, $"{title}: pressing it opens it");
            var shown = menuPanel.Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name != "QR Status").ToList();
            var expected = new List<string>();
            for (int k = 0; k < 3; k++)
            {
                expected.Add(TunnelMenuGroups.k_GroupButtons[k]);
                if (k == g)
                    expected.AddRange(TunnelMenuGroups.k_Members[k]);
            }
            Check(shown.Select(t => t.name).SequenceEqual(expected),
                $"{title}: its {TunnelMenuGroups.k_Members[g].Length} buttons show under it, in order, and no other group's (shows: {string.Join(", ", shown.Select(t => t.name.Replace(" Button", "")))})");
            var ys = shown.Select(t => ((RectTransform)t).anchoredPosition.y).ToList();
            bool descending = ys.Zip(ys.Skip(1), (a, b) => a - b).All(d => Mathf.Abs(d - 56f) < 0.5f);
            float half = panelRect.sizeDelta.y * 0.5f;
            bool inside = shown.All(t => Mathf.Abs(((RectTransform)t).anchoredPosition.y) + ((RectTransform)t).sizeDelta.y * 0.5f <= half + 0.5f);
            Check(descending && inside, $"{title}: the buttons are one every 56 down the panel, all inside it (panel {panelRect.sizeDelta.y:0} tall)");
            Check(TunnelMenuGroups.k_Members[g].All(n => ((RectTransform)menuPanel.Find(n)).anchoredPosition.x > ((RectTransform)groupButtons[g]).anchoredPosition.x),
                $"{title}: its buttons sit a little to the right of the group button");
            bool fits = shown.All(t =>
            {
                var r = (RectTransform)t;
                return Mathf.Abs(r.anchoredPosition.x) + r.sizeDelta.x * r.localScale.x * 0.5f <= panelRect.sizeDelta.x * 0.5f + 0.5f;
            });
            Check(fits, $"{title}: no button sticks out past the panel's sides ({panelRect.sizeDelta.x:0} wide)");
            Check(groupButtons[g].GetComponentInChildren<TMP_Text>(true).text == "-  " + title, $"{title}: its button says - {title}");
            var qr = menuPanel.Find("QR Status");
            Check(qr == null || qr.gameObject.activeSelf == (which == TunnelMenuGroups.Group.Segment),
                $"{title}: the Align to QR line {(which == TunnelMenuGroups.Group.Segment ? "shows" : "is hidden")}");
            Press(groupButtons[g]);
            yield return Frames(5);
            Check(Open() == TunnelMenuGroups.Group.None && members.All(t => !t.gameObject.activeSelf),
                $"{title}: pressing it again closes it");
        }

        // Another group closes the one open, and any list beside the menu.
        Press(groupButtons[1]);
        yield return Frames(5);
        Press(menuPanel.Find("Molecules Button"));
        yield return Frames(5);
        var moleculeList = menu.transform.Find("Molecule List");
        Check(moleculeList != null && moleculeList.gameObject.activeInHierarchy, "Content > Molecules opens the molecule list");
        Press(groupButtons[2]);
        yield return Frames(5);
        Check(Open() == TunnelMenuGroups.Group.Global && TunnelMenuGroups.k_Members[1].All(n => !menuPanel.Find(n).gameObject.activeSelf),
            "pressing Global ops closes Content and opens Global ops");
        Check(moleculeList == null || !moleculeList.gameObject.activeInHierarchy, "and the molecule list closes");

        // Content > 3D movies.
        Press(groupButtons[1]);
        yield return Frames(5);
        var moviesButton = menuPanel.Find("3D Movies Button");
        var movieList = Get<TunnelMovieListMenu>(menu, "m_MovieList");
        Check(movieList != null, "the TS Menu has a 3D movies list");
        if (movieList == null)
            yield break;
        Press(moviesButton);
        yield return Frames(5);
        var label = moviesButton.GetComponentInChildren<TMP_Text>(true);
        Check(movieList.shown && label.text == "Hide 3D movies", "Content > 3D movies opens the 3D movies list (the button then says Hide 3D movies)");
        int builtIn = MovieDefinition.BuiltIn.Count;
        Check(movieList.listed.Count >= builtIn && movieList.listed.Take(builtIn).Select(m => m.name).SequenceEqual(MovieDefinition.BuiltIn.Select(m => m.name)),
            $"it lists every movie: the {builtIn} built in, then {movieList.listed.Count - builtIn} made here");
        var rows = movieList.transform.Cast<Transform>().Where(t => t.name.StartsWith("Movie Row ") && t.gameObject.activeSelf).ToList();
        Check(rows.Count == movieList.listed.Count && rows.Select(r => r.GetComponentInChildren<TMP_Text>(true).text).Zip(movieList.listed, (t, m) => t.StartsWith(m.name)).All(x => x),
            $"one row per movie, each with its name ({rows.Count} rows)");
        var listRect = (RectTransform)movieList.transform;
        var checks = movieList.transform.Cast<Transform>().Where(t => t.name.StartsWith("Wall Check ") && t.gameObject.activeSelf).ToList();
        bool rowsInside = rows.Concat(checks).All(r =>
        {
            var p = ((RectTransform)r).anchoredPosition;
            var s = ((RectTransform)r).sizeDelta;
            return Mathf.Abs(p.x) + s.x * 0.5f <= listRect.sizeDelta.x * 0.5f + 0.5f && Mathf.Abs(p.y) + s.y * 0.5f <= listRect.sizeDelta.y * 0.5f + 0.5f;
        });
        Check(rowsInside, $"the rows and their check boxes fit inside the list ({listRect.sizeDelta.x:0} x {listRect.sizeDelta.y:0})");
        var withSetup = movieList.listed.Where(TunnelMovieListMenu.HasWallSetup).Select(m => m.id).ToList();
        Check(withSetup.Count == 8 && checks.Select(c => c.name.Substring("Wall Check ".Length)).SequenceEqual(withSetup),
            $"only the movies with a wall setup have a check box ({checks.Count}: {string.Join(", ", withSetup)})");
        string RowText(string id) => rows[movieList.listed.FindIndex(m => m.id == id)].GetComponentInChildren<TMP_Text>(true).text;
        Check(RowText("spike-spring").Contains("with Spike: locked or sprung, one wall") && RowText("spike-locked-or-sprung").Contains("with Spike: the spring")
            && RowText("click-dna-labelling").Contains("with Click reaction, one wall") && !RowText("piezo-channel").Contains("one wall"),
            "a pair's rows say the two go up together on one wall");

        int index = movieList.listed.FindIndex(m => m.name.Contains("spring"));
        if (index < 0)
            index = movieList.listed.Count - 1;
        var chosen = movieList.listed[index];
        var before = new HashSet<TunnelMovie>(Object.FindObjectsByType<TunnelMovie>(FindObjectsSortMode.None));
        rows[index].GetComponent<Button>().onClick.Invoke();
        TunnelMovie placed = null;
        for (int i = 0; i < 120 && (placed == null || placed.definition == null || placed.definition.name != chosen.name || !placed.controlsShown); i++)
        {
            yield return null;
            placed = Object.FindObjectsByType<TunnelMovie>(FindObjectsSortMode.None).FirstOrDefault(m => !before.Contains(m));
        }
        if (placed != null)
            made.Add(placed.gameObject);
        Check(placed != null, $"pressing \"{chosen.name}\" puts a box in the tunnel");
        if (placed != null)
        {
            Check(placed.definition != null && placed.definition.name == chosen.name, $"the box has \"{chosen.name}\" chosen (has: {placed.definition?.name ?? "none"})");
            Check(placed.controlsShown, "its movie menu is open, ready for Start");
            float away = Vector3.Distance(placed.transform.position, movieList.transform.position);
            Check(away < 2f, $"it stands beside the 3D movies list ({away:0.00} m from it)");
        }

        // Ticked: the movie's whole wall setup, on its wall of this segment.
        // With a second segment beside this one, so a setup spilling past this segment's ends would show.
        if (TunnelSaveState.Segments().Count < 2)
        {
            var actions = menu.GetComponentInParent<TunnelSegmentLink>(true)?.GetComponentInChildren<TunnelSegmentActions>(true);
            var added = actions != null ? actions.AddSegmentAtEnd() : null;
            yield return Frames(10);
            if (added != null)
                made.Add(added);
        }
        int segment = TunnelSaveState.SegmentIndexOf(movieList.transform.position);
        int segments = TunnelSaveState.Segments().Count;
        Check(segments >= 2, $"the tunnel has {segments} segments for this part");
        string Elsewhere() => string.Join(",", Enumerable.Range(0, segments).Where(s => s != segment)
            .Select(s => TunnelSaveState.OnWall(s, false).Count + "/" + TunnelSaveState.OnWall(s, true).Count));
        string others = Elsewhere();
        IEnumerator Ticked(string id, bool rightWall, int things)
        {
            var check = checks.FirstOrDefault(c => c.name == "Wall Check " + id);
            if (check == null)
            {
                Check(false, $"{id} has a check box");
                yield break;
            }
            check.GetComponent<Button>().onClick.Invoke();
            Check(movieList.IsInWall(id) && check.Find("Tick").gameObject.activeSelf, $"pressing {id}'s check box ticks it");
            rows[movieList.listed.FindIndex(m => m.id == id)].GetComponent<Button>().onClick.Invoke();
            for (int i = 0; i < 240; i++)
            {
                yield return null;
                if (i > 10 && !TunnelSaveState.busy && TunnelSaveState.OnWall(segment, rightWall).Count == things)
                    break;
            }
            yield return Frames(10);
            check.GetComponent<Button>().onClick.Invoke();
        }
        List<GameObject> Wall(bool right) => TunnelSaveState.OnWall(segment, right);
        TunnelContainer BoxOn(bool right) => Wall(right).Select(g => g.GetComponentInChildren<TunnelContainer>(true)).FirstOrDefault(c => c != null);
        string MovieIn(TunnelContainer box) => box != null && box.movie != null && box.movie.definition != null ? box.movie.definition.id : "none";

        var frame = TunnelSaveState.Segments()[segment].transform;
        float Across(Component c) => frame.InverseTransformPoint(c.transform.position).x;
        // Along the tunnel and up, in the segment's frame: a thing's extent there (boxes by their size, panels by their
        // canvases, signs by their size), to check nothing covers anything else or the TS Menu's button.
        (float lo, float hi, float bottom, float top) Extent(GameObject go)
        {
            var bounds = new Bounds(frame.InverseTransformPoint(go.transform.position), Vector3.zero);
            var box = go.GetComponentInChildren<TunnelContainer>(true);
            if (box != null)
            {
                var c = frame.InverseTransformPoint(box.transform.position);
                var half = box.transform.lossyScale * 0.5f;
                bounds = new Bounds(c, new Vector3(0f, half.y * 2f, Mathf.Abs(frame.InverseTransformDirection(box.transform.right).z) * half.x * 2f + Mathf.Abs(frame.InverseTransformDirection(box.transform.forward).z) * half.z * 2f));
            }
            else
            {
                var rects = go.GetComponentsInChildren<RectTransform>(false).Where(r => r.GetComponent<Canvas>() != null).ToList();
                foreach (var rect in rects.Take(1))
                {
                    var corners = new Vector3[4];
                    rect.GetWorldCorners(corners);
                    bounds = new Bounds(frame.InverseTransformPoint(corners[0]), Vector3.zero);
                    foreach (var corner in corners)
                        bounds.Encapsulate(frame.InverseTransformPoint(corner));
                }
            }
            return (bounds.min.z, bounds.max.z, bounds.min.y, bounds.max.y);
        }
        bool Covers((float lo, float hi, float bottom, float top) a, (float lo, float hi, float bottom, float top) b) =>
            a.lo < b.hi - 0.01f && b.lo < a.hi - 0.01f && a.bottom < b.top - 0.01f && b.bottom < a.top - 0.01f;
        (float, float, float, float) ButtonExtent()
        {
            var corners = new Vector3[4];
            ((RectTransform)Get<Button>(menu, "m_MenuButton").transform).GetWorldCorners(corners);
            var local = corners.Select(c => frame.InverseTransformPoint(c)).ToArray();
            return (local.Min(c => c.z), local.Max(c => c.z), local.Min(c => c.y), local.Max(c => c.y));
        }
        string Clash(List<GameObject> things)
        {
            var boxes = things.Where(g => g.GetComponentInChildren<TunnelContainer>(true) != null || g.GetComponentInChildren<ViewerPanel>(true) != null).ToList();
            float half = TunnelSaveState.Segments()[segment].length * 0.5f + 0.05f;
            foreach (var a in boxes)
            {
                var ea = Extent(a);
                if (ea.lo < -half || ea.hi > half)
                    return $"{a.name} runs past the segment's end ({ea.lo:0.00} to {ea.hi:0.00})";
                if (Covers(ea, ButtonExtent()))
                    return $"{a.name} covers the TS Menu button";
                foreach (var b in boxes)
                    if (a != b && Covers(ea, Extent(b)))
                        return $"{a.name} covers {b.name}";
            }
            return null;
        }

        // The menu starts on the right wall: a ticked spike movie puts the spike pair there, together.
        Check(!menu.onLeftWall && Across(menu) > 0f, $"the TS Menu starts on the right wall ({Across(menu):0.00} m across)");
        int leftBefore = Wall(false).Count;
        yield return Ticked("spike-locked-or-sprung", true, 6);
        var right = Wall(true);
        var rightBoxes = right.Select(g => g.GetComponentInChildren<TunnelContainer>(true)).Where(c => c != null).ToList();
        var viewer = right.Select(g => g.GetComponentInChildren<ViewerPanel>(true)).FirstOrDefault(v => v != null);
        Check(right.Count == 6 && rightBoxes.Select(MovieIn).OrderBy(n => n).SequenceEqual(new[] { "spike-locked-or-sprung", "spike-spring" })
            && rightBoxes.All(b => b.isMixedReality && b.isSetInWall),
            $"ticked, Spike: locked or sprung puts both spike boxes into segment {segment + 1}'s right wall, the TS Menu's ({right.Count} things: {string.Join(", ", rightBoxes.Select(MovieIn))})");
        Check(viewer != null && viewer.slides.Count == 5, $"with the Viewer of 5 slides ({(viewer != null ? viewer.slides.Count : 0)})");
        Check(right.Count(g => g.GetComponentInChildren<TunnelSign>(true) != null) == 3, "and the three signs");
        string clash = Clash(right);
        Check(clash == null, clash ?? "nothing covers anything else or the TS Menu's button, and all of it is within the segment");
        Check(Wall(false).Count == leftBefore, $"the left wall is as it was ({Wall(false).Count} things)");
        Check(rightBoxes.All(b => b.movie.controlsShown), "their movie menus are open, ready for Start");

        // The left wall's TS Menu button brings the menu across.
        var otherButton = menu.otherWallButton;
        Check(otherButton != null && otherButton.gameObject.activeInHierarchy && Across(otherButton) < 0f,
            $"the left wall has a TS Menu button ({(otherButton != null ? Across(otherButton).ToString("0.00") : "none")} m across)");
        if (otherButton != null)
        {
            otherButton.onClick.Invoke();
            yield return Frames(5);
        }
        Check(menu.onLeftWall && Across(menu) < 0f && Get<bool>(menu, "isOpen"), $"pressing it brings the TS Menu, open, to the left wall ({Across(menu):0.00} m across)");
        Check(otherButton != null && Across(otherButton) > 0f, "and the right wall now has the button that brings it back");
        Press(groupButtons[1]);
        yield return Frames(5);
        Press(moviesButton);
        yield return Frames(5);
        Check(movieList.shown && Across(movieList.transform) < 0f, "its 3D movies list opens on the left wall");
        float listZ = frame.InverseTransformPoint(movieList.transform.position).z, menuZ = frame.InverseTransformPoint(menu.transform.position).z;
        Check(listZ > menuZ, $"beside the menu, the same way along the tunnel as on the right wall ({listZ:0.00} against the menu's {menuZ:0.00})");
        rows = movieList.transform.Cast<Transform>().Where(t => t.name.StartsWith("Movie Row ") && t.gameObject.activeSelf).ToList();
        checks = movieList.transform.Cast<Transform>().Where(t => t.name.StartsWith("Wall Check ") && t.gameObject.activeSelf).ToList();
        before = new HashSet<TunnelMovie>(Object.FindObjectsByType<TunnelMovie>(FindObjectsSortMode.None));
        rows[movieList.listed.FindIndex(m => m.id == "piezo-channel")].GetComponent<Button>().onClick.Invoke();
        TunnelMovie onLeft = null;
        for (int i = 0; i < 120 && (onLeft == null || !onLeft.controlsShown); i++)
        {
            yield return null;
            onLeft = Object.FindObjectsByType<TunnelMovie>(FindObjectsSortMode.None).FirstOrDefault(m => !before.Contains(m));
        }
        if (onLeft != null)
            made.Add(onLeft.gameObject);
        Check(onLeft != null && Across(onLeft) < 0f, $"a movie pressed there stands by the left wall ({(onLeft != null ? Across(onLeft).ToString("0.00") : "none")} m across)");

        yield return Ticked("click-dna-labelling", false, 5);
        var left = Wall(false);
        var leftBoxes = left.Select(g => g.GetComponentInChildren<TunnelContainer>(true)).Where(c => c != null).ToList();
        Check(leftBoxes.Select(MovieIn).OrderBy(n => n).SequenceEqual(new[] { "click-dna-labelling", "click-reaction" }) && leftBoxes.All(b => b.isSetInWall),
            $"ticked, Click DNA labelling puts both click boxes into the left wall ({left.Count} things: {string.Join(", ", leftBoxes.Select(MovieIn))})");
        clash = Clash(left);
        Check(clash == null, clash ?? "nothing there covers anything else or the TS Menu's button");
        Check(Wall(true).Count == 6, $"and the right wall keeps the spike pair ({Wall(true).Count} things)");
        Check(Elsewhere() == others, $"the other segments' walls are as they were (left/right counts {others})");
        Check(!movieList.IsInWall("spike-locked-or-sprung") && !movieList.IsInWall("click-dna-labelling"), "pressing a check box again clears it");
        made.AddRange(Wall(false));
        made.AddRange(Wall(true));
        foreach (var box in leftBoxes.Concat(rightBoxes))
            if (box != null)
                made.AddRange(Object.FindObjectsByType<MoleculeGravity>(FindObjectsSortMode.None).Where(m => box.Contains(m.transform.position)).Select(m => m.gameObject));

        // Home again.
        if (otherButton != null)
        {
            otherButton.onClick.Invoke();
            yield return Frames(5);
        }
        Check(!menu.onLeftWall && Across(menu) > 0f && otherButton != null && Across(otherButton) < 0f, "the right wall's button brings the TS Menu home, and the left wall's button is back");
        Press(groupButtons[1]);
        yield return Frames(5);
        Press(moviesButton);
        yield return Frames(5);
        Check(movieList.shown && Across(movieList.transform) > 0f, "its 3D movies list opens on the right wall again");

        Press(moviesButton);
        yield return Frames(5);
        Check(!movieList.shown && label.text == "3D movies", "pressing 3D movies again hides the list");

        // Leave the menu as found: no group open, closed.
        Press(groupButtons[1]);
        yield return Frames(5);
        Press(Get<Button>(menu, "m_MenuButton").transform);
        yield return Frames(5);
        Check(!Get<bool>(menu, "isOpen"), "the TS Menu closes");
    }
}
