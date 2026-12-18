using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the Click reaction movie (see <see cref="TunnelClick"/> and <see cref="MovieDefinition.ClickReaction"/>) on the
/// Box and Sphere containers, so it can be chosen on their 3D movie menu. Its molecules are made in code from
/// ClickMolecules (PubChem 3D conformers) and drawn with the Atorvastatin orbitals' ball-and-stick material, so it has
/// no assets of its own. Runs from Tunnel > Movie > Build Click Reaction; Build Containers adds it too.
/// </summary>
static class ClickBuilder
{
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_ModelMaterialPath = "Assets/Tunnel/Movie/Orbitals/Orbital Model.mat";

    [MenuItem("Tunnel/Movie/Build Click Reaction")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        string report = "";
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { k_ContainerFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AddTo(root))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report += $"{(report.Length > 0 ? "; " : "")}the movie on {root.name}";
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Click] Build Click Reaction: {report}");
        return report;
    });

    /// <summary>Puts the Click reaction on a container that has a 3D movie (not a splat-box). True if it has it now.</summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var click = container.GetComponent<TunnelClick>();
        if (click == null)
            click = container.AddComponent<TunnelClick>();
        var so = new SerializedObject(click);
        so.FindProperty("m_Material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(click);
        return true;
    }
}
