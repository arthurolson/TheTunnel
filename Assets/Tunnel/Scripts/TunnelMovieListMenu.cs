using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The TS Menu's 3D movies list, under Content: one button per 3D movie, the built-in ones first and then those people
/// made (in a session, the host's). Pressing one puts a box in the tunnel for everyone, beside the list, with that movie
/// chosen and its menu showing, so Start is the next press (see <see cref="TunnelContainerMenu.PlaceWithMovie"/>).
/// The list is made when it opens, so a new built-in movie or one someone just made shows without rebuilding the menu.
/// A movie with a wall setup (see <see cref="MovieContexts"/>) has a check box beside it: ticked, pressing the movie
/// puts its whole setup, the box set into the wall with its slides and signs, on this wall (the TS Menu's) of this
/// segment instead (see <see cref="TunnelSaveStateMenu.PutMovieOnWall"/>). A pair of movies that share a setup (the
/// two click chemistry movies, the two spike movies) go up together, on one wall, whichever is pressed, and their rows
/// say so. The ticks are each person's own.
/// Opened and closed for everyone with the rest of the menu (see <see cref="TunnelMenu"/>); its panel and row template
/// are made by Tunnel > Menu > Build Menu Groups. Works locally when not connected.
/// </summary>
public class TunnelMovieListMenu : MonoBehaviour
{
    [SerializeField]
    GameObject m_ListPanel;

    [SerializeField]
    TMP_Text m_StatusText;

    [SerializeField]
    [Tooltip("A row to copy for each movie (inactive).")]
    Button m_RowTemplate;

    [SerializeField]
    TunnelContainerMenu m_Containers;

    [SerializeField]
    [Tooltip("Where the first row's top sits, from the panel's top (units).")]
    float m_RowsTop = 150f;

    [SerializeField]
    float m_RowStep = 62f;

    [SerializeField]
    float m_ColumnWidth = 320f;

    [SerializeField]
    [Tooltip("How many rows a column holds before the next column starts.")]
    int m_RowsPerColumn = 8;

    [SerializeField]
    [Tooltip("How wide each movie's check box is (units), added to the column.")]
    float m_CheckWidth = 60f;

    readonly List<Button> m_Rows = new();
    readonly List<Button> m_Checks = new();
    readonly Dictionary<string, GameObject> m_Ticks = new();
    readonly HashSet<string> m_InWall = new();
    string m_Listed;

    /// <summary>Whether the list is showing.</summary>
    public bool shown => m_ListPanel != null && m_ListPanel.activeSelf;

    /// <summary>The movie each row places now, in row order.</summary>
    public List<MovieDefinition> listed { get; } = new();

    /// <summary>Whether a movie has a check box (it has a wall setup).</summary>
    public static bool HasWallSetup(MovieDefinition movie) => movie != null && movie.builtIn && MovieContexts.For(movie.id) != null;

    /// <summary>Whether a movie's check box is ticked: pressing it then puts its whole wall setup in.</summary>
    public bool IsInWall(string movieId) => m_InWall.Contains(movieId);

    /// <summary>Ticks or clears a movie's check box (as pressing it does).</summary>
    public void SetInWall(string movieId, bool on)
    {
        if (on)
            m_InWall.Add(movieId);
        else
            m_InWall.Remove(movieId);
        if (m_Ticks.TryGetValue(movieId, out var tick) && tick != null)
            tick.SetActive(on);
    }

    /// <summary>Set by the builder.</summary>
    public void Configure(GameObject listPanel, TMP_Text status, Button rowTemplate, TunnelContainerMenu containers)
    {
        m_ListPanel = listPanel;
        m_StatusText = status;
        m_RowTemplate = rowTemplate;
        m_Containers = containers;
    }

    public void ShowList(bool show)
    {
        if (m_ListPanel == null)
            return;
        m_ListPanel.SetActive(show);
        if (!show)
            return;
        Refresh();
        if (m_StatusText != null)
            m_StatusText.text = "Press a movie: a box with it appears beside this list, its controls beside it. Then press ► on the box.\n" +
                "Tick its box first to set it into this wall instead, with its slides and signs (a pair goes up together).";
    }

    /// <summary>Every movie there is: the built-in ones, then those people made (the host's, in a session), A to Z.</summary>
    static List<MovieDefinition> AllMovies()
    {
        // A container already in the tunnel knows the shared list (the host's movies); otherwise the ones made here.
        var any = FindAnyObjectByType<TunnelMovie>();
        if (any != null)
            return any.movies;
        var list = MovieDefinition.BuiltIn;
        list.AddRange(MovieLibrary.All());
        return list;
    }

    // Makes one row per movie, in columns, and sizes the panel to hold them (its top stays put).
    void Refresh()
    {
        if (m_RowTemplate == null)
            return;
        var movies = AllMovies();
        string key = string.Join("|", movies.ConvertAll(m => m.id + m.name));
        if (key == m_Listed)
            return;
        m_Listed = key;
        foreach (var row in m_Rows.Concat(m_Checks))
            if (row != null)
                Destroy(row.gameObject);
        m_Rows.Clear();
        m_Checks.Clear();
        m_Ticks.Clear();
        listed.Clear();
        float column = m_ColumnWidth + m_CheckWidth;

        var panel = (RectTransform)m_ListPanel.transform;
        int columns = Mathf.Max(1, Mathf.CeilToInt(movies.Count / (float)m_RowsPerColumn));
        int rows = Mathf.Min(movies.Count, m_RowsPerColumn);
        // Its top and its edge nearest the menu stay where they are (its right edge when it's left of the menu, its
        // left edge when the menu is on the other wall and the list is on its right).
        float oldTop = panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f;
        bool leftOfMenu = panel.anchoredPosition.x <= 0f;
        float nearEdge = panel.anchoredPosition.x + (leftOfMenu ? 0.5f : -0.5f) * panel.sizeDelta.x;
        var size = new Vector2(40f + column * columns, m_RowsTop + m_RowStep * rows + 20f);
        panel.sizeDelta = size;
        panel.anchoredPosition = new Vector2(nearEdge + (leftOfMenu ? -0.5f : 0.5f) * size.x, oldTop - size.y * 0.5f);
        // The title and line at the top stay at the top.
        foreach (Transform child in panel)
            if (child.name == "Title" || child.name == "Status")
            {
                var rect = (RectTransform)child;
                float fromTop = child.name == "Title" ? 45f : 105f;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, size.y * 0.5f - fromTop);
            }

        for (int i = 0; i < movies.Count; i++)
        {
            var movie = movies[i];
            int columnIndex = i / m_RowsPerColumn, rowIndex = i % m_RowsPerColumn;
            var row = Instantiate(m_RowTemplate, panel, false);
            row.name = $"Movie Row {i + 1}";
            row.gameObject.SetActive(true);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            float x = (columnIndex - (columns - 1) * 0.5f) * column;
            float y = size.y * 0.5f - m_RowsTop - m_RowStep * rowIndex - m_RowStep * 0.5f;
            // The movie's button on the left of its column, its check box (if it has a wall setup) on the right.
            rect.anchoredPosition = new Vector2(x - m_CheckWidth * 0.5f, y);
            rect.sizeDelta = new Vector2(m_ColumnWidth - 20f, m_RowStep - 8f);
            var context = HasWallSetup(movie) ? MovieContexts.For(movie.id) : null;
            var label = row.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.richText = true;
                label.text = !movie.builtIn ? $"{movie.name}  <color=#AAA>made here</color>"
                    : context != null && context.note.Length > 0 ? $"{movie.name}\n<size=75%><color=#AAA>{context.note}</color></size>" : movie.name;
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = 20f;
            }
            row.onClick = new Button.ButtonClickedEvent();
            row.interactable = true;
            var chosen = movie;
            row.onClick.AddListener(() => Press(chosen));
            m_Rows.Add(row);
            listed.Add(movie);
            if (context != null)
                MakeCheck(panel, movie.id, new Vector2(x + (m_ColumnWidth - 20f) * 0.5f + 4f, y));
        }
        Debug.Log($"[Movie] 3D movies list: {movies.Count} movies");
    }

    // A square button beside a movie's row whose filled middle shows when it is ticked.
    void MakeCheck(RectTransform panel, string movieId, Vector2 left)
    {
        var check = Instantiate(m_RowTemplate, panel, false);
        check.name = $"Wall Check {movieId}";
        check.gameObject.SetActive(true);
        var rect = (RectTransform)check.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        float side = Mathf.Min(m_CheckWidth - 8f, m_RowStep - 8f);
        rect.anchoredPosition = new Vector2(left.x + m_CheckWidth * 0.5f, left.y);
        rect.sizeDelta = new Vector2(side, side);
        foreach (var text in check.GetComponentsInChildren<TMP_Text>(true))
            text.text = "";
        var tick = new GameObject("Tick", typeof(RectTransform), typeof(Image));
        tick.layer = check.gameObject.layer;
        var tickRect = (RectTransform)tick.transform;
        tickRect.SetParent(rect, false);
        tickRect.anchorMin = tickRect.anchorMax = tickRect.pivot = new Vector2(0.5f, 0.5f);
        tickRect.sizeDelta = new Vector2(side * 0.55f, side * 0.55f);
        var image = tick.GetComponent<Image>();
        image.color = new Color(0.55f, 0.85f, 1f);
        image.raycastTarget = false;
        tick.SetActive(m_InWall.Contains(movieId));
        m_Ticks[movieId] = tick;
        check.onClick = new Button.ButtonClickedEvent();
        check.interactable = true;
        check.onClick.AddListener(() => SetInWall(movieId, !IsInWall(movieId)));
        m_Checks.Add(check);
    }

    /// <summary>
    /// Pressing a movie's row: with its check box ticked, puts its wall setup on its wall of this segment, for everyone;
    /// otherwise puts a box with it beside the list.
    /// </summary>
    public void Press(MovieDefinition movie)
    {
        if (movie != null && IsInWall(movie.id) && HasWallSetup(movie))
            PutOnWall(movie);
        else
            Place(movie);
    }

    /// <summary>Puts a movie's whole wall setup (with its pair's) on this wall of this segment, for everyone.</summary>
    public void PutOnWall(MovieDefinition movie)
    {
        var savedStates = GetComponentInParent<TunnelSaveStateMenu>(true);
        if (savedStates == null)
            savedStates = transform.root.GetComponentInChildren<TunnelSaveStateMenu>(true);
        var context = MovieContexts.For(movie.id);
        if (savedStates == null || context == null)
        {
            Debug.LogWarning($"[Movie] can't set up {movie.name} on its wall: {(context == null ? "it has no wall setup" : "no Saved states menu on this segment")}");
            Place(movie);
            return;
        }
        if (m_StatusText != null)
            m_StatusText.text = $"Setting up {context.group.name} on this wall: press ► on its box.";
        savedStates.PutMovieOnWall(movie.id);
    }

    /// <summary>Puts a box with this movie beside the list, for everyone (as pressing its row does when not ticked).</summary>
    public void Place(MovieDefinition movie)
    {
        if (m_Containers == null || movie == null)
        {
            Debug.LogWarning("[Movie] the 3D movies list has no Containers menu to place a box with (run Tunnel > Menu > Build Menu Groups)");
            return;
        }
        if (m_StatusText != null)
            m_StatusText.text = $"Placing a box for {movie.name}: press ► on its box.";
        m_Containers.PlaceWithMovie(movie);
    }
}
