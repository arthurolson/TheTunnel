using UnityEngine;

/// <summary>
/// Lays out the TS Menu's buttons in its menu panel and sizes the panel to hold them (its top stays where it is), as
/// the menu shows itself when first opened: the three group buttons (Tunnel segment, Content, Global ops) with no group
/// open, or, in a panel that has no group buttons yet, every button in group order (see <see cref="TunnelMenuGroups"/>).
/// Buttons not in the prefab are skipped. Used by the builders that add buttons (Containers, Delete, Clear all, New
/// figure, Saved states, Paint, Signage, Menu groups).
/// </summary>
static class TunnelMenuLayout
{
    public static void Arrange(Transform menuPanel) => TunnelMenuGroups.Arrange(menuPanel, TunnelMenuGroups.Group.None);
}
