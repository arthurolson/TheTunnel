using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the Click reaction movie and Click DNA labelling (see <see cref="TunnelClick"/> and <see cref="MovieDefinition.ClickReaction"/>) on the
/// Box and Sphere containers, so it can be chosen on their 3D movie menu. Its molecules are made in code from
/// ClickMolecules (PubChem 3D conformers) and drawn with the Atorvastatin orbitals' ball-and-stick material; its one
/// assets are Click Flash.mat, the unlit, additive glow of the flash where two click together, and Click Dye.mat, the
/// unlit dyes of Click DNA labelling (both made here).
/// Runs from Tunnel > Movie > Build Click Reaction; Build Containers adds it too.
/// </summary>
static class ClickBuilder
{
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_ModelMaterialPath = "Assets/Tunnel/Movie/Orbitals/Orbital Model.mat";
    const string k_FlashMaterialPath = "Assets/Tunnel/Movie/Click Flash.mat";

    // The flash's material: URP Unlit, transparent and additive, so it glows over whatever is behind it.
    static Material FlashMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_FlashMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Click Flash" };
            AssetDatabase.CreateAsset(material, k_FlashMaterialPath);
        }
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f); // additive
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", 2f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.SetColor("_BaseColor", new Color(1f, 0.92f, 0.35f, 1f)); // yellow (each flash sets its own)
        EditorUtility.SetDirty(material);
        return material;
    }

    const string k_DyeMaterialPath = "Assets/Tunnel/Movie/Click Dye.mat";

    // The dyes' material for Click DNA labelling: URP Unlit, opaque, so a dye glows evenly (its colour, dim or
    // bright, is set on each dye).
    static Material DyeMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_DyeMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Click Dye" };
            AssetDatabase.CreateAsset(material, k_DyeMaterialPath);
        }
        material.SetColor("_BaseColor", new Color(0.62f, 1f, 0.55f, 1f));
        EditorUtility.SetDirty(material);
        return material;
    }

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
        so.FindProperty("m_FlashMaterial").objectReferenceValue = FlashMaterial();
        so.FindProperty("m_DyeMaterial").objectReferenceValue = DyeMaterial();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(click);
        return true;
    }
}
