using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the Tafamidis and transthyretin movie (see <see cref="TunnelTransthyretin"/> and
/// <see cref="MovieDefinition.TafamidisTransthyretin"/>) on the Box and Sphere containers, so it can be chosen on their
/// 3D movie menu. Its shapes come from Docs/Transthyretin/ttr_meshes.bin (made by Docs/Transthyretin/make_meshes.py from
/// PDB 2QGB, 3TCT and 9PX6) and go into Assets/Tunnel/Movie/Transthyretin/Transthyretin Meshes.asset, with a whole
/// amyloid fibril built up from its one layer. Drawn with the Atorvastatin orbitals' vertex-colour material, and
/// Transthyretin Fade.mat (Tunnel/Model Fade) for a shape fading into another; the graph's background and lines are two unlit materials made here, the flash is Click Flash.mat.
/// Runs from Tunnel > Movie > Build Transthyretin; Build Containers adds it too.
/// </summary>
static class TransthyretinBuilder
{
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_Folder = "Assets/Tunnel/Movie/Transthyretin";
    const string k_MeshPath = k_Folder + "/Transthyretin Meshes.asset";
    const string k_Source = "Docs/Transthyretin/ttr_meshes.bin";
    const string k_ModelMaterialPath = "Assets/Tunnel/Movie/Orbitals/Orbital Model.mat";
    const string k_FlashMaterialPath = "Assets/Tunnel/Movie/Click Flash.mat";

    // The numbers in the file after its meshes: where tafamidis lies in each site, the middles of the pairs and copies, and the fibril's rise and twist.
    class Places
    {
        public readonly Vector3[] site = new Vector3[2], dimer = new Vector3[2], copy = new Vector3[4];
        public readonly Quaternion[] turn = new Quaternion[2];
        public float rise, twist;
    }

    [MenuItem("Tunnel/Movie/Build Transthyretin")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        var (meshes, _) = Read();
        if (meshes == null)
            return "no meshes";
        SaveMeshes(meshes);
        string report = $"{meshes.Count} meshes";
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { k_ContainerFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AddTo(root))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report += $"; the movie on {root.name}";
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[TTR] Build Transthyretin: {report}");
        return report;
    });

    /// <summary>Puts the movie on a container that has a 3D movie (not a splat-box). True if it has it now.</summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var (made, places) = Read();
        if (made == null)
            return false;
        var meshes = LoadMeshes();
        if (made.Keys.Any(name => !meshes.ContainsKey(name)))
        {
            SaveMeshes(made);
            meshes = LoadMeshes();
        }
        var ttr = container.GetComponent<TunnelTransthyretin>();
        if (ttr == null)
            ttr = container.AddComponent<TunnelTransthyretin>();
        var so = new SerializedObject(ttr);
        so.FindProperty("m_Material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        so.FindProperty("m_FlashMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_FlashMaterialPath);
        so.FindProperty("m_FadeMaterial").objectReferenceValue = FadeMaterial();
        so.FindProperty("m_ScalePerSide").floatValue = TunnelTransthyretin.k_ScalePerSide;
        so.FindProperty("m_GraphMaterial").objectReferenceValue = UnlitMaterial("Amyloid Graph", new Color(0.05f, 0.08f, 0.12f, 1f));
        so.FindProperty("m_LineMaterial").objectReferenceValue = UnlitMaterial("Amyloid Line", new Color(1f, 0.54f, 0.24f, 1f));
        void Meshes(string property, params string[] names)
        {
            var list = so.FindProperty(property);
            list.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = meshes[names[i]];
        }
        Meshes("m_Tetramers", "Tetramer", "Tetramer 1", "Tetramer 2", "Tetramer 12");
        Meshes("m_Dimers", "Dimer 0", "Dimer 1");
        Meshes("m_Copies", "Copy 0", "Copy 1", "Copy 2", "Copy 3");
        so.FindProperty("m_Misfolded").objectReferenceValue = meshes["Misfolded"];
        so.FindProperty("m_Drug").objectReferenceValue = meshes["Tafamidis"];
        so.FindProperty("m_Fibril").objectReferenceValue = meshes["Fibril"];
        so.FindProperty("m_FibrilEnd").objectReferenceValue = meshes["Fibril end"];
        so.FindProperty("m_FibrilLayer").objectReferenceValue = meshes["Fibril layer"];
        void Vectors(string property, Vector3[] values)
        {
            var list = so.FindProperty(property);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).vector3Value = values[i];
        }
        Vectors("m_SitePlaces", places.site);
        Vectors("m_DimerPlaces", places.dimer);
        Vectors("m_CopyPlaces", places.copy);
        var turns = so.FindProperty("m_SiteTurns");
        turns.arraySize = 2;
        for (int i = 0; i < 2; i++)
            turns.GetArrayElementAtIndex(i).quaternionValue = places.turn[i];
        so.FindProperty("m_Rise").floatValue = places.rise;
        so.FindProperty("m_Twist").floatValue = places.twist;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ttr);
        return true;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie", "Transthyretin");
    }

    // The file's meshes (in ångströms, already in Unity's axes), and a whole fibril made from its one layer.
    static (Dictionary<string, Mesh>, Places) Read()
    {
        string file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, k_Source);
        if (!File.Exists(file))
        {
            Debug.LogError($"[TTR] {k_Source} is missing: run Docs/Transthyretin/make_meshes.py (see its notes)");
            return (null, null);
        }
        using var reader = new BinaryReader(File.OpenRead(file));
        if (new string(reader.ReadChars(4)) != "TTR1")
        {
            Debug.LogError($"[TTR] {k_Source} is not a TTR1 file");
            return (null, null);
        }
        Vector3 Vector() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        var meshes = new Dictionary<string, Mesh>();
        int count = reader.ReadInt32();
        for (int m = 0; m < count; m++)
        {
            string name = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            int nv = reader.ReadInt32(), nt = reader.ReadInt32();
            var positions = new Vector3[nv];
            var normals = new Vector3[nv];
            var colours = new Color32[nv];
            var triangles = new int[nt * 3];
            for (int i = 0; i < nv; i++)
                positions[i] = Vector();
            for (int i = 0; i < nv; i++)
                normals[i] = Vector();
            for (int i = 0; i < nv; i++)
            {
                // (vertex colours reach the shader as they are, so they go in as the linear colours it lights)
                Color c = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                colours[i] = c.linear;
            }
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = reader.ReadInt32();
            meshes[name] = Make(name, positions, normals, colours, triangles);
        }
        var places = new Places();
        for (int i = 0; i < 2; i++)
        {
            places.site[i] = Vector();
            places.turn[i] = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }
        for (int i = 0; i < 2; i++)
            places.dimer[i] = Vector();
        for (int i = 0; i < 4; i++)
            places.copy[i] = Vector();
        places.rise = reader.ReadSingle();
        places.twist = reader.ReadSingle();
        meshes["Fibril"] = Fibril(meshes["Fibril layer"], places.rise, places.twist);
        return (meshes, places);
    }

    static Mesh Make(string name, Vector3[] positions, Vector3[] normals, Color32[] colours, int[] triangles)
    {
        var mesh = new Mesh { name = name };
        mesh.indexFormat = positions.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = positions;
        mesh.normals = normals;
        mesh.colors32 = colours;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    // A whole fibril: its layers one after another in the order they join it (see TunnelTransthyretin.LayerAt), so drawing the
    // first n layers' triangles draws the fibril as it is with n copies in it.
    static Mesh Fibril(Mesh layer, float rise, float twist)
    {
        int n = TunnelTransthyretin.k_LayersPerFibril;
        var p = layer.vertices;
        var normal = layer.normals;
        var c = layer.colors32;
        var t = layer.triangles;
        var positions = new Vector3[p.Length * n];
        var normals = new Vector3[p.Length * n];
        var colours = new Color32[p.Length * n];
        var triangles = new int[t.Length * n];
        for (int i = 0; i < n; i++)
        {
            int at = TunnelTransthyretin.LayerAt(i);
            var turn = Quaternion.AngleAxis(at * twist, Vector3.right);
            for (int v = 0; v < p.Length; v++)
            {
                positions[i * p.Length + v] = turn * p[v] + Vector3.right * (at * rise);
                normals[i * p.Length + v] = turn * normal[v];
                colours[i * p.Length + v] = c[v];
            }
            for (int k = 0; k < t.Length; k++)
                triangles[i * t.Length + k] = t[k] + i * p.Length;
        }
        return Make("Fibril", positions, normals, colours, triangles);
    }

    static Dictionary<string, Mesh> LoadMeshes()
    {
        var found = new Dictionary<string, Mesh>();
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(k_MeshPath))
            if (asset is Mesh mesh)
                found[mesh.name] = mesh;
        return found;
    }

    // Into one asset; a mesh that is there already keeps its identity (so the containers keep pointing at it).
    static void SaveMeshes(Dictionary<string, Mesh> meshes)
    {
        EnsureFolder();
        var holder = AssetDatabase.LoadMainAssetAtPath(k_MeshPath);
        var there = LoadMeshes();
        foreach (var (name, mesh) in meshes)
        {
            if (there.TryGetValue(name, out var old))
            {
                Refill(old, mesh);
                EditorUtility.SetDirty(old);
            }
            else if (holder == null)
            {
                // The asset's own object, which Unity names after its file: an empty mesh, so the others keep their names.
                holder = new Mesh();
                AssetDatabase.CreateAsset(holder, k_MeshPath);
                AssetDatabase.AddObjectToAsset(mesh, holder);
            }
            else
                AssetDatabase.AddObjectToAsset(mesh, holder);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(k_MeshPath);
    }

    // Puts one mesh's shape into another. (EditorUtility.CopySerialized changes the saved shape, but the Editor goes on
    // drawing the old one until it is restarted.)
    static void Refill(Mesh old, Mesh mesh)
    {
        old.Clear();
        old.indexFormat = mesh.indexFormat;
        old.vertices = mesh.vertices;
        old.normals = mesh.normals;
        old.colors32 = mesh.colors32;
        old.subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++)
            old.SetTriangles(mesh.GetTriangles(i), i);
        old.RecalculateBounds();
        old.UploadMeshData(false);
    }

    // The molecules' own look (Orbital Model.mat's settings), see-through by its tint's alpha.
    static Material FadeMaterial()
    {
        EnsureFolder();
        string path = $"{k_Folder}/Transthyretin Fade.mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Tunnel/Shaders/ModelFade.shader");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = "Transthyretin Fade" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        var model = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        foreach (string setting in new[] { "_Ambient", "_Highlight", "_Shininess" })
            material.SetFloat(setting, model.GetFloat(setting));
        EditorUtility.SetDirty(material);
        return material;
    }

    // URP Unlit, opaque, seen from both sides (each line sets its own colour).
    static Material UnlitMaterial(string name, Color colour)
    {
        EnsureFolder();
        string path = $"{k_Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", colour);
        material.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
