using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the "Spike: locked or sprung" movie (see <see cref="TunnelSpike"/> and <see cref="MovieDefinition.SpikeLockedOrSprung"/>)
/// on the Box and Sphere containers, so it can be chosen on their 3D movie menu. Its shapes come from
/// Docs/Spike/spike_meshes.bin (made by Docs/Spike/spike_meshes.py from PDB 6XKL, 6XRA and 1IGT): the prefusion spike's
/// three copies in three pieces each (S1, RBD, S2), its stalk, the postfusion rod, an IgG and one of its Fab arms (for
/// the spring close up), with simpler versions of each
/// for when they are small in view. They go into Assets/Tunnel/Movie/Spike/Spike Meshes.asset. Drawn with the Atorvastatin
/// orbitals' vertex-colour material, Spike Fade.mat (Tunnel/Model Fade) for S1 drifting away and S2 refolding, and Spike
/// Glow.mat (Tunnel/Glow Through) for the prolines.
/// It puts "Spike: the spring, close up" on them too (see <see cref="TunnelSpring"/>): its two paths from
/// Docs/Spike/spring_path.bin (made by Docs/Spike/spring_path.py from 6XKL and 6XRA), copied to
/// Assets/Tunnel/Movie/Spike/Spring Path.bytes, with S1, the RBD and the Fab from the spike's shapes.
/// Runs from Tunnel > Movie > Build Spike; Build Containers adds it too.
/// </summary>
static class SpikeBuilder
{
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_Folder = "Assets/Tunnel/Movie/Spike";
    const string k_MeshPath = k_Folder + "/Spike Meshes.asset";
    const string k_Source = "Docs/Spike/spike_meshes.bin";
    const string k_SpringSource = "Docs/Spike/spring_path.bin";
    const string k_SpringPath = k_Folder + "/Spring Path.bytes";
    const string k_ModelMaterialPath = "Assets/Tunnel/Movie/Orbitals/Orbital Model.mat";
    const string k_FlashMaterialPath = "Assets/Tunnel/Movie/Click Flash.mat";
    const int k_MaximumLods = 6, k_MinimumLodTriangles = 2000;

    // The numbers in the file after its meshes.
    class Places
    {
        public readonly Vector3[] downAt = new Vector3[3], upAt = new Vector3[3], axis = new Vector3[3], point = new Vector3[3];
        public readonly Quaternion[] downTurn = new Quaternion[3], upTurn = new Quaternion[3];
        public readonly float[] angle = new float[3], slide = new float[3];
        public readonly bool[] upInStructure = new bool[3];
        public Vector3 epitope, epitopeOut, fabTip, fabOut;
        public readonly Vector3[] prolines = new Vector3[18];
        public float preTop, postTop, stalk;
    }

    [MenuItem("Tunnel/Movie/Build Spike")]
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
        Debug.Log($"[Spike] Build Spike: {report}");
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
        var spike = container.GetComponent<TunnelSpike>();
        if (spike == null)
            spike = container.AddComponent<TunnelSpike>();
        var so = new SerializedObject(spike);
        so.FindProperty("m_Material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        so.FindProperty("m_FlashMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_FlashMaterialPath);
        so.FindProperty("m_FadeMaterial").objectReferenceValue = FadeMaterial();
        so.FindProperty("m_GlowMaterial").objectReferenceValue = GlowMaterial();
        so.FindProperty("m_ScalePerSide").floatValue = TunnelSpike.k_ScalePerSide;
        void Meshes(string property, params string[] names)
        {
            var list = so.FindProperty(property);
            list.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = meshes[names[i]];
        }
        Meshes("m_S1", "S1 0", "S1 1", "S1 2");
        Meshes("m_S2", "S2 0", "S2 1", "S2 2");
        so.FindProperty("m_Rbd").objectReferenceValue = meshes["RBD"];
        so.FindProperty("m_Stalk").objectReferenceValue = meshes["Stalk"];
        so.FindProperty("m_Postfusion").objectReferenceValue = meshes["Postfusion"];
        so.FindProperty("m_Antibody").objectReferenceValue = meshes["IgG"];
        void Vectors(string property, Vector3[] values)
        {
            var list = so.FindProperty(property);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).vector3Value = values[i];
        }
        void Turns(string property, Quaternion[] values)
        {
            var list = so.FindProperty(property);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).quaternionValue = values[i];
        }
        void Floats(string property, float[] values)
        {
            var list = so.FindProperty(property);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).floatValue = values[i];
        }
        Vectors("m_RbdDownAt", places.downAt);
        Vectors("m_RbdUpAt", places.upAt);
        Turns("m_RbdDownTurn", places.downTurn);
        Turns("m_RbdUpTurn", places.upTurn);
        Vectors("m_ScrewAxis", places.axis);
        Vectors("m_ScrewPoint", places.point);
        Floats("m_ScrewAngle", places.angle);
        Floats("m_ScrewSlide", places.slide);
        Vectors("m_ProlinePlaces", places.prolines);
        so.FindProperty("m_Epitope").vector3Value = places.epitope;
        so.FindProperty("m_EpitopeOut").vector3Value = places.epitopeOut;
        so.FindProperty("m_FabTip").vector3Value = places.fabTip;
        so.FindProperty("m_FabOut").vector3Value = places.fabOut;
        so.FindProperty("m_PreTop").floatValue = places.preTop;
        so.FindProperty("m_PostTop").floatValue = places.postTop;
        so.FindProperty("m_StalkLength").floatValue = places.stalk;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spike);
        AddSpringTo(container, meshes, places);
        return true;
    }

    // Spike: the spring, close up (see TunnelSpring): its two paths, and S1 and the RBD from the spike's own shapes.
    static void AddSpringTo(GameObject container, Dictionary<string, Mesh> meshes, Places places)
    {
        var path = SpringPath();
        if (path == null)
            return;
        var spring = container.GetComponent<TunnelSpring>();
        if (spring == null)
            spring = container.AddComponent<TunnelSpring>();
        var so = new SerializedObject(spring);
        so.FindProperty("m_Material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        so.FindProperty("m_FadeMaterial").objectReferenceValue = FadeMaterial();
        so.FindProperty("m_GlowMaterial").objectReferenceValue = GlowMaterial();
        so.FindProperty("m_Path").objectReferenceValue = path;
        var s1 = so.FindProperty("m_S1");
        s1.arraySize = 3;
        for (int i = 0; i < 3; i++)
            s1.GetArrayElementAtIndex(i).objectReferenceValue = meshes[$"S1 {i}"];
        so.FindProperty("m_Rbd").objectReferenceValue = meshes["RBD"];
        var at = so.FindProperty("m_RbdDownAt");
        var turn = so.FindProperty("m_RbdDownTurn");
        at.arraySize = turn.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            at.GetArrayElementAtIndex(i).vector3Value = places.downAt[i];
            turn.GetArrayElementAtIndex(i).quaternionValue = places.downTurn[i];
        }
        // The antibody: one Fab arm of the IgG, in the IgG's frame, so its tip is the IgG's.
        so.FindProperty("m_Fab").objectReferenceValue = meshes.TryGetValue("Fab", out var fab) ? fab : null;
        so.FindProperty("m_FabTip").vector3Value = places.fabTip;
        so.FindProperty("m_FabOut").vector3Value = places.fabOut;
        // Where it binds: the RBD's epitope (the one the other movie's IgGs land on), in the RBD mesh's frame.
        so.FindProperty("m_Epitope").vector3Value = places.epitope;
        so.FindProperty("m_EpitopeOut").vector3Value = places.epitopeOut;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spring);
    }

    // Docs/Spike/spring_path.bin (made by spring_path.py) as a TextAsset beside the spike's meshes, copied again when it changes.
    static TextAsset SpringPath()
    {
        string source = Path.Combine(Directory.GetParent(Application.dataPath).FullName, k_SpringSource);
        if (!File.Exists(source))
        {
            Debug.LogError($"[Spring] {k_SpringSource} is missing: run Docs/Spike/spring_path.py (see its notes)");
            return null;
        }
        EnsureFolder();
        string target = Path.Combine(Directory.GetParent(Application.dataPath).FullName, k_SpringPath);
        var bytes = File.ReadAllBytes(source);
        if (!File.Exists(target) || !bytes.SequenceEqual(File.ReadAllBytes(target)))
        {
            File.WriteAllBytes(target, bytes);
            AssetDatabase.ImportAsset(k_SpringPath, ImportAssetOptions.ForceSynchronousImport);
        }
        return AssetDatabase.LoadAssetAtPath<TextAsset>(k_SpringPath);
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie", "Spike");
    }

    // The file's meshes (in ångströms, already in Unity's axes) and the places after them.
    static (Dictionary<string, Mesh>, Places) Read()
    {
        string file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, k_Source);
        if (!File.Exists(file))
        {
            Debug.LogError($"[Spike] {k_Source} is missing: run Docs/Spike/spike_meshes.py (see its notes)");
            return (null, null);
        }
        using var reader = new BinaryReader(File.OpenRead(file));
        if (new string(reader.ReadChars(4)) != "SPK1")
        {
            Debug.LogError($"[Spike] {k_Source} is not a SPK1 file");
            return (null, null);
        }
        Vector3 Vector() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        Quaternion Turn() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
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
        for (int i = 0; i < 3; i++)
        {
            places.downAt[i] = Vector();
            places.downTurn[i] = Turn();
            places.upAt[i] = Vector();
            places.upTurn[i] = Turn();
            places.axis[i] = Vector();
            places.point[i] = Vector();
            places.angle[i] = reader.ReadSingle();
            places.slide[i] = reader.ReadSingle();
            places.upInStructure[i] = reader.ReadSingle() > 0.5f;
        }
        places.epitope = Vector();
        places.epitopeOut = Vector();
        for (int i = 0; i < 18; i++)
            places.prolines[i] = Vector();
        places.preTop = reader.ReadSingle();
        places.postTop = reader.ReadSingle();
        places.stalk = reader.ReadSingle();
        places.fabTip = Vector();
        places.fabOut = Vector();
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
        // Simpler versions for when it is small in view (several spikes and many antibodies in one box).
        if (triangles.Length / 3 >= k_MinimumLodTriangles)
            MeshLodUtility.GenerateMeshLods(mesh, k_MaximumLods);
        return mesh;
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

    // Puts one mesh's shape (and its simpler versions) into another. (EditorUtility.CopySerialized changes the saved
    // shape, but the Editor goes on drawing the old one until it is restarted.)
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
        if (old.GetIndexCount(0) / 3 >= k_MinimumLodTriangles)
            MeshLodUtility.GenerateMeshLods(old, k_MaximumLods);
        old.UploadMeshData(false);
    }

    // The molecules' own look (Orbital Model.mat's settings), see-through by its tint's alpha.
    static Material FadeMaterial()
    {
        EnsureFolder();
        string path = $"{k_Folder}/Spike Fade.mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Tunnel/Shaders/ModelFade.shader");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = "Spike Fade" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        var model = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        foreach (string setting in new[] { "_Ambient", "_Highlight", "_Shininess" })
            material.SetFloat(setting, model.GetFloat(setting));
        EditorUtility.SetDirty(material);
        return material;
    }

    // The prolines' magenta glow, seen through the spike.
    static Material GlowMaterial()
    {
        EnsureFolder();
        string path = $"{k_Folder}/Spike Glow.mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Tunnel/Shaders/GlowThrough.shader");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = "Spike Glow" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", new Color(1f, 0.25f, 0.85f, 0.9f));
        EditorUtility.SetDirty(material);
        return material;
    }
}
