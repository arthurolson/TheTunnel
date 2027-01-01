using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The TS Menu's Panels list, under Content: one button per panel (each lab's slides, title and 3D movies; see
/// <see cref="TunnelPanels"/>), saying what it's about and whose it is. Pressing one puts that panel, at its first
/// stage, on the wall the TS Menu is on in this segment, for everyone, in place of what was on that wall (see
/// <see cref="TunnelSaveStateMenu.PutPanelOnWall"/>). Opened and closed for everyone with the rest of the menu (see
/// <see cref="TunnelMenu"/>); its panel and row template are made by Tunnel > Menu > Build Menu Groups. Works locally
/// when not connected.
/// </summary>
public class TunnelPanelListMenu : MonoBehaviour
{
    [SerializeField]
    GameObject m_ListPanel;

    [SerializeField]
    TMP_Text m_StatusText;

    [SerializeField]
    [Tooltip("A row to copy for each panel (inactive).")]
    Button m_RowTemplate;

    [SerializeField]
    [Tooltip("Where the first row's top sits, from the panel's top (units).")]
    float m_RowsTop = 150f;

    [SerializeField]
    float m_RowStep = 70f;

    [SerializeField]
    float m_RowWidth = 520f;

    readonly List<Button> m_Rows = new();
    bool m_Made;

    /// <summary>Whether the list is showing.</summary>
    public bool shown => m_ListPanel != null && m_ListPanel.activeSelf;

    /// <summary>The panel each row puts up, in row order.</summary>
    public List<TunnelPanels.Panel> listed { get; } = new();

    /// <summary>The rows, in order.</summary>
    public IReadOnlyList<Button> rows => m_Rows;

    /// <summary>Set by the builder.</summary>
    public void Configure(GameObject listPanel, TMP_Text status, Button rowTemplate)
    {
        m_ListPanel = listPanel;
        m_StatusText = status;
        m_RowTemplate = rowTemplate;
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
            m_StatusText.text = "Press a panel: its slides, signs and 3D movie go up on this wall, in place of what's on it.\n" +
                "Where a panel has more than one movie, the blue button under the movie's sign goes to the next.";
    }

    // One row per panel, down the list, and the panel sized to hold them (its top and the edge nearest the menu stay put).
    void Refresh()
    {
        if (m_RowTemplate == null || m_Made)
            return;
        m_Made = true;
        foreach (var row in m_Rows)
            if (row != null)
                Destroy(row.gameObject);
        m_Rows.Clear();
        listed.Clear();
        var panels = TunnelPanels.all;

        var panel = (RectTransform)m_ListPanel.transform;
        float oldTop = panel.anchoredPosition.y + panel.sizeDelta.y * 0.5f;
        bool leftOfMenu = panel.anchoredPosition.x <= 0f;
        float nearEdge = panel.anchoredPosition.x + (leftOfMenu ? 0.5f : -0.5f) * panel.sizeDelta.x;
        var size = new Vector2(Mathf.Max(panel.sizeDelta.x, m_RowWidth + 60f), m_RowsTop + m_RowStep * Mathf.Max(1, panels.Count) + 20f);
        panel.sizeDelta = size;
        panel.anchoredPosition = new Vector2(nearEdge + (leftOfMenu ? -0.5f : 0.5f) * size.x, oldTop - size.y * 0.5f);
        foreach (Transform child in panel)
            if (child.name == "Title" || child.name == "Status")
            {
                var rect = (RectTransform)child;
                float fromTop = child.name == "Title" ? 45f : 105f;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, size.y * 0.5f - fromTop);
            }

        for (int i = 0; i < panels.Count; i++)
        {
            var chosen = panels[i];
            var row = Instantiate(m_RowTemplate, panel, false);
            row.name = $"Panel Row {i + 1}";
            row.gameObject.SetActive(true);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, size.y * 0.5f - m_RowsTop - m_RowStep * i - m_RowStep * 0.5f);
            rect.sizeDelta = new Vector2(m_RowWidth, m_RowStep - 8f);
            var label = row.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.richText = true;
                string who = chosen.who.Length > 0 ? chosen.who : "";
                string note = chosen.note.Length > 0 ? (who.Length > 0 ? " · " : "") + chosen.note : "";
                label.text = $"{chosen.name}\n<size=70%><color=#AAA>{who}{note}</color></size>";
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = 20f;
            }
            row.onClick = new Button.ButtonClickedEvent();
            row.interactable = true;
            row.onClick.AddListener(() => Press(chosen));
            m_Rows.Add(row);
            listed.Add(chosen);
        }
        Debug.Log($"[Panel] Panels list: {panels.Count} panels");
    }

    /// <summary>Puts a panel, at its first stage, on this wall (the TS Menu's) of this segment, for everyone.</summary>
    public void Press(TunnelPanels.Panel panel)
    {
        var savedStates = GetComponentInParent<TunnelSaveStateMenu>(true);
        if (savedStates == null)
            savedStates = transform.root.GetComponentInChildren<TunnelSaveStateMenu>(true);
        if (savedStates == null || panel == null)
        {
            Debug.LogWarning("[Panel] can't put up a panel: no Saved states menu on this segment");
            return;
        }
        if (m_StatusText != null)
            m_StatusText.text = $"Putting up {panel.name} on this wall." + (panel.stages.Count > 1 ? " The blue button under its movie's sign goes to the next movie." : " Press ► on its box to start it.");
        savedStates.PutPanelOnWall(panel.id);
    }
}
