using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tunnel > Molecules > Add Detail Levels: gives every molecule's meshes simpler versions of themselves (Unity's mesh
/// detail levels), so a molecule that looks small in the headset, far off or a 6 cm ligand in a box, draws a few
/// hundred triangles instead of tens of thousands, and one seen up close still draws all of them. Unity picks the level
/// each frame by how big the molecule looks; reading a mesh's triangles still gives the full model, so colliders,
/// volumes and binding sites are unchanged. Meshes that a collider uses are left alone, and so are splats (their flat
/// patches would break). The Molecule Library adds them to toys it makes; run this for toys made before, or again
/// after rebuilding one. It only adds levels a mesh doesn't have yet.
/// </summary>
public static class MoleculeDetailLevels
{
    /// <summary>Meshes with fewer triangles than this are cheap enough as they are.</summary>
    public const int MinimumTriangles = 2000;

    /// <summary>How many simpler versions at most (each about half the one before).</summary>
    public const int MaximumLevels = 8;

    static readonly string[] k_PrefabFolders = { "Assets/Molecules", "Assets/Tunnel" };

    [MenuItem("Tunnel/Molecules/Add Detail Levels")]
    public static string AddToAll()
    {
        var colliderMeshes = new HashSet<Mesh>();
        var drawn = new HashSet<Mesh>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", k_PrefabFolders))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null)
                continue;
            foreach (var collider in prefab.GetComponentsInChildren<MeshCollider>(true))
            {
                if (collider.sharedMesh != null)
                    colliderMeshes.Add(collider.sharedMesh);
            }
            foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                    drawn.Add(filter.sharedMesh);
            }
        }

        int meshes = 0, models = 0;
        long before = 0, smallest = 0;
        var importers = new HashSet<ModelImporter>();
        foreach (var mesh in drawn)
        {
            string path = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(path) || colliderMeshes.Contains(mesh) || !path.StartsWith("Assets/Molecules/") || Triangles(mesh) < MinimumTriangles)
                continue;

            if (AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                // A model file (2PLV's OBJ surface): its importer makes the levels.
                if (!importer.generateMeshLods)
                    importers.Add(importer);
                continue;
            }
            if (Path.GetExtension(path) != ".asset" || mesh.lodCount > 1)
                continue;

            before += Triangles(mesh);
            if (Add(mesh))
            {
                meshes++;
                smallest += mesh.GetLod(0, mesh.lodCount - 1).indexCount / 3;
                EditorUtility.SetDirty(mesh);
            }
        }
        AssetDatabase.SaveAssets();

        foreach (var importer in importers)
        {
            importer.generateMeshLods = true;
            importer.SaveAndReimport();
            models++;
        }

        string log = $"[Molecules] detail levels added to {meshes} meshes ({before:N0} triangles in full, {smallest:N0} at their simplest) " +
            $"and {models} model file(s); {colliderMeshes.Count} collider meshes left alone";
        Debug.Log(log);
        return log;
    }

    /// <summary>
    /// Adds detail levels to one mesh made by the Molecule Library (not yet saved, or saved as an .asset), if it is big
    /// enough to need them and has none. True if it now has them.
    /// </summary>
    public static bool Add(Mesh mesh)
    {
        if (mesh == null || mesh.lodCount > 1 || Triangles(mesh) < MinimumTriangles || !mesh.isReadable)
            return false;
        MeshLodUtility.GenerateMeshLods(mesh, MaximumLevels);
        return mesh.lodCount > 1;
    }

    static long Triangles(Mesh mesh)
    {
        long count = 0;
        for (int i = 0; i < mesh.subMeshCount; i++)
            count += mesh.GetIndexCount(i) / 3;
        return count;
    }
}
