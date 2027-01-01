using UnityEngine;
using TMPro;

/// <summary>
/// The TS Menu's three groups, so the menu stays short: Tunnel segment (the segment's colour, texture, adding and removing
/// segments, aligning to the floor's QR code), Content (what people put in the tunnel: molecules, containers, 3D movies,
/// signs, paint, figures, browsers and Viewers) and Global ops (saved states, Delete, Clear all). The menu first shows
/// only the three group buttons; pressing one opens its buttons under it, and pressing it again, or another group,
/// closes them. Lays the buttons out one every 56 units from the top and sizes the panel to hold what shows (its top
/// stays where it is). Buttons not in the panel are skipped. Used by <see cref="TunnelMenu"/> each time the group
/// changes, and by the builders that add buttons (through TunnelMenuLayout), which leave it with no group open.
/// </summary>
public static class TunnelMenuGroups
{
    /// <summary>Which group's buttons the TS Menu shows.</summary>
    public enum Group : byte
    {
        None,
        Segment,
        Content,
        Global,
    }

    /// <summary>The group buttons' names in the menu panel, in order (made by Tunnel > Menu > Build Menu Groups).</summary>
    public static readonly string[] k_GroupButtons = { "Segment Group Button", "Content Group Button", "Global Group Button" };

    /// <summary>What the group buttons say.</summary>
    public static readonly string[] k_GroupTitles = { "Tunnel segment", "Content", "Global ops" };

    /// <summary>Each group's buttons, in the order they show.</summary>
    public static readonly string[][] k_Members =
    {
        new[] { "Colors Button", "Textures Button", "Add Segment Button", "Remove Segment Button", "Align Button" },
        new[] { "Molecules Button", "Containers Button", "3D Movies Button", "Panels Button", "Signage Button", "Paint Button", "New Figure Button", "New Browser Button", "New Viewer Button" },
        new[] { "Saved States Button", "Delete Button", "Clear All Button" },
    };

    const float k_Spacing = 56f;
    const float k_GroupX = -8f;   // the group buttons sit a little left of the panel's middle,
    const float k_MemberX = 12f;  // and a group's buttons a little right, still inside the panel
    const float k_PanelTop = 135f; // the panel's top edge in the control panel (just under the TS Menu button)

    /// <summary>The group a button belongs to, or None (a group button, or one no group lists).</summary>
    public static Group GroupOf(string buttonName)
    {
        for (int g = 0; g < k_Members.Length; g++)
            if (System.Array.IndexOf(k_Members[g], buttonName) >= 0)
                return (Group)(g + 1);
        return Group.None;
    }

    /// <summary>
    /// Shows the group buttons and the open group's buttons under its own, hides the rest, and sizes the panel.
    /// The Align to QR status line shows only with the Tunnel segment group, just under the panel.
    /// </summary>
    public static void Arrange(Transform menuPanel, Group open)
    {
        if (menuPanel == null)
            return;
        var shown = new System.Collections.Generic.List<(RectTransform button, bool member)>();
        for (int g = 0; g < k_GroupButtons.Length; g++)
        {
            var groupButton = menuPanel.Find(k_GroupButtons[g]) as RectTransform;
            bool isOpen = open == (Group)(g + 1);
            if (groupButton != null)
            {
                shown.Add((groupButton, false));
                var label = groupButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    string text = (isOpen ? "-  " : "+  ") + k_GroupTitles[g];
                    if (label.text != text)
                        label.text = text;
                }
            }
            foreach (var name in k_Members[g])
                if (menuPanel.Find(name) is RectTransform member)
                {
                    member.gameObject.SetActive(isOpen || groupButton == null);
                    if (isOpen || groupButton == null)
                        shown.Add((member, true));
                }
        }

        // Group buttons a little left of the middle, a group's buttons a little right of it. With no group buttons (an
        // older panel), every button keeps its own x.
        bool hasGroupButtons = menuPanel.Find(k_GroupButtons[0]) != null;
        var panel = (RectTransform)menuPanel;
        float height = k_Spacing * shown.Count + 10f;
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);
        panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, k_PanelTop - height * 0.5f);
        float top = k_Spacing * (shown.Count - 1) * 0.5f;
        for (int i = 0; i < shown.Count; i++)
        {
            var (button, member) = shown[i];
            float x = hasGroupButtons ? (member ? k_MemberX : k_GroupX) : button.anchoredPosition.x;
            button.anchoredPosition = new Vector2(x, top - k_Spacing * i);
            button.SetSiblingIndex(i);
        }

        if (menuPanel.Find("QR Status") is RectTransform status)
        {
            status.gameObject.SetActive(!hasGroupButtons || open == Group.Segment);
            status.anchoredPosition = new Vector2(status.anchoredPosition.x, -height - 8f);
        }
    }
}
