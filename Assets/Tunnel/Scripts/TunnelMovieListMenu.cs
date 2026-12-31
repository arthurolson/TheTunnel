using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The TS Menu's 3D movies list, under Content: one button per 3D movie, the built-in ones first and then those people
/// made (in a session, the host's). Pressing one puts a box in the tunnel for everyone, beside the list, with that movie
/// chosen and its menu showing, so Start is the next press (see <see cref="TunnelContainerMenu.PlaceWithMovie"/>).
/// The list is made when it opens, so a new built-in movie or one someone just made shows without rebuilding the menu.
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

    readonly List<Button> m_Rows = new();
    string m_Listed;

    /// <summary>Whether the list is showing.</summary>
    public bool shown => m_ListPanel != null && m_ListPanel.activeSelf;

    /// <summary>The movie each row places now, in row order.</summary>
    public List<MovieDefinition> listed { get; } = new();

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
            m_StatusText.text = "Press a movie: a box with it appears beside this list, its menu open. Then press Start.";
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
        foreach (var row in m_Rows)
            if (row != null)
                Destroy(row.gameObject);
        m_Rows.Clear();
        listed.Clear();

        var panel = (RectTransform)m_ListPanel.transform;
        int columns = Mathf.Max(1, Mathf.CeilToInt(movies.Count / (float)m_RowsPerColumn));
        int rows = Mathf.Min(movies.Count, m_RowsPerColumn);
        // Its top and its edge nearest the menu stay where they are.
        float oldTop = panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f;
        float oldRight = panel.anchoredPosition.x + panel.sizeDelta.x * 0.5f;
        var size = new Vector2(40f + m_ColumnWidth * columns, m_RowsTop + m_RowStep * rows + 20f);
        panel.sizeDelta = size;
        panel.anchoredPosition = new Vector2(oldRight - size.x * 0.5f, oldTop - size.y * 0.5f);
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
            int column = i / m_RowsPerColumn, rowIndex = i % m_RowsPerColumn;
            var row = Instantiate(m_RowTemplate, panel, false);
            row.name = $"Movie Row {i + 1}";
            row.gameObject.SetActive(true);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            float x = (column - (columns - 1) * 0.5f) * m_ColumnWidth;
            rect.anchoredPosition = new Vector2(x, size.y * 0.5f - m_RowsTop - m_RowStep * rowIndex - m_RowStep * 0.5f);
            rect.sizeDelta = new Vector2(m_ColumnWidth - 20f, m_RowStep - 8f);
            var label = row.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.richText = true;
                label.text = movie.builtIn ? movie.name : $"{movie.name}  <color=#AAA>made here</color>";
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = 20f;
            }
            row.onClick = new Button.ButtonClickedEvent();
            row.interactable = true;
            var chosen = movie;
            row.onClick.AddListener(() => Place(chosen));
            m_Rows.Add(row);
            listed.Add(movie);
        }
        Debug.Log($"[Movie] 3D movies list: {movies.Count} movies");
    }

    /// <summary>Puts a box with this movie beside the list, for everyone (as pressing its row does).</summary>
    public void Place(MovieDefinition movie)
    {
        if (m_Containers == null || movie == null)
        {
            Debug.LogWarning("[Movie] the 3D movies list has no Containers menu to place a box with (run Tunnel > Menu > Build Menu Groups)");
            return;
        }
        if (m_StatusText != null)
            m_StatusText.text = $"Placing a box for {movie.name}: press Start on its menu.";
        m_Containers.PlaceWithMovie(movie);
    }
}
