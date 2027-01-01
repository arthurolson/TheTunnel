using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tunnel > Menu > Build Menu Groups: gives the tunnel segment's TS Menu its three group buttons (Tunnel segment,
/// Content, Global ops; see <see cref="TunnelMenuGroups"/>), the 3D movies and Panels buttons under Content, the 3D movies
/// list and the Panels list that open beside the menu (see <see cref="TunnelMovieListMenu"/> and
/// <see cref="TunnelPanelListMenu"/>), and the TS Menu button on the segment's other
/// (left) wall, which brings the menu across (see <see cref="TunnelMenu"/>). Every other button stays where the other
/// builders put it, in the same menu panel, so running them again keeps the groups. Safe to run again: it replaces what
/// it made.
/// </summary>
static class MenuGroupsBuilder
{
    const string k_SegmentPath = "Assets/Tunnel/TG_TunnelSegment.prefab";
    const string k_ListName = "3D Movies List";
    const string k_PanelListName = "Panels List";

    [MenuItem("Tunnel/Menu/Build Menu Groups")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build()
    {
        var root = PrefabUtility.LoadPrefabContents(k_SegmentPath);
        try
        {
            var control = root.transform.Find("Control Panel");
            var menuPanel = control != null ? control.Find("Menu Panel") : null;
            var molecules = menuPanel != null ? menuPanel.Find("Molecules Button") : null;
            var moleculeList = control != null ? control.Find("Molecule List") : null;
            var rowSource = control != null ? control.Find("Container List/Box Row") : null;
            var containers = root.GetComponent<TunnelContainerMenu>();
            if (molecules == null || moleculeList == null || rowSource == null || containers == null)
                return "[TS Menu] Build Menu Groups FAILED: the segment needs its Molecules button and list and the Containers list (run Tunnel > Containers > Build Containers)";

            // The three group buttons, 3D movies and Panels, copies of the Molecules button.
            for (int g = 0; g < TunnelMenuGroups.k_GroupButtons.Length; g++)
                MenuButton(menuPanel, molecules, TunnelMenuGroups.k_GroupButtons[g], "+  " + TunnelMenuGroups.k_GroupTitles[g]);
            var moviesButton = MenuButton(menuPanel, molecules, "3D Movies Button", "3D movies");
            var panelsButton = MenuButton(menuPanel, molecules, "Panels Button", "Panels");

            var list = List(control, moleculeList, rowSource, k_ListName, "3D movies",
                "Press a movie: a box with it appears beside this list, its controls beside it. Then press ► on the box.",
                out var statusText, out var templateButton);
            var movieList = list.GetComponent<TunnelMovieListMenu>();
            if (movieList == null)
                movieList = list.AddComponent<TunnelMovieListMenu>();
            movieList.Configure(list, statusText, templateButton, containers);

            var panels = List(control, moleculeList, rowSource, k_PanelListName, "Panels",
                "Press a panel: its slides, signs and 3D movie go up on this wall.", out var panelStatus, out var panelTemplate);
            var panelList = panels.GetComponent<TunnelPanelListMenu>();
            if (panelList == null)
                panelList = panels.AddComponent<TunnelPanelListMenu>();
            panelList.Configure(panels, panelStatus, panelTemplate);

            // The TS Menu finds them by name, but has them set too.
            var menu = control.GetComponent<TunnelMenu>();
            if (menu != null)
            {
                var so = new SerializedObject(menu);
                so.FindProperty("m_MoviesButton").objectReferenceValue = moviesButton;
                so.FindProperty("m_MoviesLabel").objectReferenceValue = moviesButton.GetComponentInChildren<TMP_Text>(true);
                so.FindProperty("m_MovieList").objectReferenceValue = movieList;
                so.FindProperty("m_PanelsButton").objectReferenceValue = panelsButton;
                so.FindProperty("m_PanelsLabel").objectReferenceValue = panelsButton.GetComponentInChildren<TMP_Text>(true);
                so.FindProperty("m_PanelList").objectReferenceValue = panelList;
                so.FindProperty("m_OtherWallButton").objectReferenceValue = OtherWallButton(root.transform, control);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            TunnelMenuLayout.Arrange(menuPanel);
            PrefabUtility.SaveAsPrefabAsset(root, k_SegmentPath);
            return $"[TS Menu] Build Menu Groups: {string.Join(", ", TunnelMenuGroups.k_GroupTitles)} groups, the 3D movies and Panels buttons and lists, the other wall's TS Menu button ({k_SegmentPath})";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // A list where the Molecules list opens: a title, a line, and a row template the list copies once per row when it
    // opens (made again each time).
    static GameObject List(Transform control, Transform moleculeList, Transform rowSource, string name, string titleText, string line, out TMP_Text statusText, out Button templateButton)
    {
        var old = control.Find(name);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        var list = Object.Instantiate(moleculeList.gameObject, control, false);
        list.name = name;
        foreach (var unused in new[] { "Magnification", NozzleBuilder.k_RowName, "Scroll View", "Row Template" })
        {
            var child = list.transform.Find(unused);
            if (child != null)
                Object.DestroyImmediate(child.gameObject);
        }
        var listRect = (RectTransform)list.transform;
        var moleculeRect = (RectTransform)moleculeList;
        float top = moleculeRect.anchoredPosition.y + moleculeRect.sizeDelta.y * 0.5f;
        float right = moleculeRect.anchoredPosition.x + moleculeRect.sizeDelta.x * 0.5f;
        listRect.sizeDelta = new Vector2(680f, 700f);
        listRect.anchoredPosition = new Vector2(right - 340f, top - 350f);

        var title = (RectTransform)list.transform.Find("Title");
        title.anchoredPosition = new Vector2(-60f, 350f - 45f);
        title.GetComponent<TMP_Text>().text = titleText;
        var status = (RectTransform)list.transform.Find("Status");
        status.anchoredPosition = new Vector2(0f, 350f - 105f);
        status.sizeDelta = new Vector2(620f, 70f);
        statusText = status.GetComponent<TMP_Text>();
        statusText.richText = true;
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = 12f;
        statusText.fontSizeMax = 18f;
        statusText.textWrappingMode = TextWrappingModes.Normal;
        statusText.overflowMode = TextOverflowModes.Truncate;
        statusText.text = line;

        var template = Object.Instantiate(rowSource.gameObject, list.transform, false);
        template.name = "Row Template";
        template.SetActive(false);
        templateButton = template.GetComponent<Button>();
        templateButton.onClick = new Button.ButtonClickedEvent();
        list.SetActive(false);
        return list;
    }

    // A button in the menu panel copied from the Molecules button (made once, then reused), with its own label and no
    // listeners of its own (the TS Menu adds them when it starts).
    static Button MenuButton(Transform menuPanel, Transform source, string name, string text)
    {
        var existing = menuPanel.Find(name);
        var made = existing != null ? existing : Object.Instantiate(source.gameObject, menuPanel, false).transform;
        made.name = name;
        made.gameObject.SetActive(true);
        var button = made.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        var label = made.GetComponentInChildren<TMP_Text>(true);
        label.text = text;
        label.richText = true;
        return button;
    }

    const string k_OtherWallName = "Other Wall TS Menu";

    // The TS Menu button on the other side wall: its own small canvas (a child of the segment, not of the menu), where
    // the menu's own TS Menu button would be if the menu were mirrored across the tunnel. The menu moves it to the
    // opposite wall from itself whenever it changes wall.
    static Button OtherWallButton(Transform root, Transform control)
    {
        var old = root.Find(k_OtherWallName);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        var source = control.Find("TS Menu Button");
        var other = new GameObject(k_OtherWallName, typeof(RectTransform));
        other.layer = control.gameObject.layer;
        var rect = (RectTransform)other.transform;
        rect.SetParent(root, false);
        foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
        {
            var component = control.GetComponent(type);
            if (component != null && UnityEditorInternal.ComponentUtility.CopyComponent(component))
                UnityEditorInternal.ComponentUtility.PasteComponentAsNew(other);
        }
        var controlRect = (RectTransform)control;
        rect.anchorMin = controlRect.anchorMin;
        rect.anchorMax = controlRect.anchorMax;
        rect.pivot = controlRect.pivot;
        rect.sizeDelta = controlRect.sizeDelta;
        rect.localScale = controlRect.localScale;
        var p = controlRect.localPosition;
        rect.localPosition = new Vector3(-p.x, p.y, p.z);
        rect.localRotation = Quaternion.Euler(0f, 180f, 0f) * controlRect.localRotation;

        var button = Object.Instantiate(source.gameObject, rect, false);
        button.name = "TS Menu Button";
        var sourceRect = (RectTransform)source;
        var buttonRect = (RectTransform)button.transform;
        buttonRect.anchoredPosition = new Vector2(-sourceRect.anchoredPosition.x, sourceRect.anchoredPosition.y);
        var made = button.GetComponent<Button>();
        made.onClick = new Button.ButtonClickedEvent();
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = "TS Menu";
        return made;
    }
}
