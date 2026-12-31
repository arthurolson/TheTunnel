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
/// list with that movie chosen and its menu open. Works not connected and with this Editor hosting.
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
        bool rowsInside = rows.All(r =>
        {
            var p = ((RectTransform)r).anchoredPosition;
            var s = ((RectTransform)r).sizeDelta;
            return Mathf.Abs(p.x) + s.x * 0.5f <= listRect.sizeDelta.x * 0.5f + 0.5f && Mathf.Abs(p.y) + s.y * 0.5f <= listRect.sizeDelta.y * 0.5f + 0.5f;
        });
        Check(rowsInside, $"the rows fit inside the list ({listRect.sizeDelta.x:0} x {listRect.sizeDelta.y:0})");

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
