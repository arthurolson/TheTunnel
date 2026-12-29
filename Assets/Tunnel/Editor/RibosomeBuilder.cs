using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the Ribosome assembly movie (see <see cref="TunnelRibosome"/> and <see cref="MovieDefinition.RibosomeAssembly"/>)
/// on the Box and Sphere containers, so it can be chosen on their 3D movie menu. Its shapes come from
/// Docs/Ribosome/ribosome_meshes.bin (made by Docs/Ribosome/ribosome_meshes.py from PDB 7K00): the four domains of the 16S
/// rRNA in place, the proteins S2 to S21, each centred on its own middle, and the rRNA's apart shape (where each ring sits
/// before its proteins bind, which proteins bring it home, which rings each protein rides). They go into
/// Assets/Tunnel/Movie/Ribosome/Ribosome Meshes.asset and Ribosome Shapes.asset. Drawn with the Atorvastatin orbitals' vertex-colour material, and
/// Ribosome Fade.mat (Tunnel/Model Fade) for a protein flying in or out.
/// Runs from Tunnel > Movie > Build Ribosome Assembly; Build Containers adds it too.
/// </summary>
static class RibosomeBuilder
{
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_Folder = "Assets/Tunnel/Movie/Ribosome";
    const string k_MeshPath = k_Folder + "/Ribosome Meshes.asset";
    const string k_ShapesPath = k_Folder + "/Ribosome Shapes.asset";
    const string k_Source = "Docs/Ribosome/ribosome_meshes.bin";
    const string k_ModelMaterialPath = "Assets/Tunnel/Movie/Orbitals/Orbital Model.mat";

    // Where each piece lies in the subunit (ångströms, Unity's axes): its middle, the way out from the subunit's middle,
    // how far it reaches, where its name goes, (unused: zero) and the domain it touches most.
    class Place
    {
        public Vector3 middle, outward, label, shift;
        public float reach;
        public int domain;
    }

    [MenuItem("Tunnel/Movie/Build Ribosome Assembly")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        var (meshes, _, shapes) = Read();
        if (meshes == null)
            return "no meshes";
        SaveMeshes(meshes);
        SaveShapes(shapes);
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
        Debug.Log($"[Ribosome] Build Ribosome Assembly: {report}");
        return report;
    });

    /// <summary>Puts the movie on a container that has a 3D movie (not a splat-box). True if it has it now.</summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var (made, places, shapes) = Read();
        if (made == null)
            return false;
        var saved = AssetDatabase.LoadAssetAtPath<TunnelRibosomeShapes>(k_ShapesPath);
        if (saved == null)
            saved = SaveShapes(shapes);
        var meshes = LoadMeshes();
        if (made.Keys.Any(name => !meshes.ContainsKey(name)))
        {
            SaveMeshes(made);
            meshes = LoadMeshes();
        }
        var ribosome = container.GetComponent<TunnelRibosome>();
        if (ribosome == null)
            ribosome = container.AddComponent<TunnelRibosome>();
        var so = new SerializedObject(ribosome);
        so.FindProperty("m_Material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        so.FindProperty("m_FadeMaterial").objectReferenceValue = FadeMaterial();
        so.FindProperty("m_Shapes").objectReferenceValue = saved;
        so.FindProperty("m_ScalePerSide").floatValue = TunnelRibosome.k_ScalePerSide;
        void Meshes(string property, IReadOnlyList<string> names)
        {
            var list = so.FindProperty(property);
            list.arraySize = names.Count;
            for (int i = 0; i < names.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = meshes[names[i]];
        }
        void Vectors(string property, IReadOnlyList<Vector3> values)
        {
            var list = so.FindProperty(property);
            list.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                list.GetArrayElementAtIndex(i).vector3Value = values[i];
        }
        void Floats(string property, IReadOnlyList<float> values)
        {
            var list = so.FindProperty(property);
            list.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                list.GetArrayElementAtIndex(i).floatValue = values[i];
        }
        var domains = TunnelRibosome.k_DomainNames;
        var proteins = TunnelRibosome.k_ProteinNames;
        Meshes("m_Domains", domains);
        Meshes("m_Proteins", proteins);
        Vectors("m_DomainMiddles", domains.Select(d => places[d].middle).ToArray());
        Vectors("m_ProteinMiddles", proteins.Select(p => places[p].middle).ToArray());
        Vectors("m_ProteinOutwards", proteins.Select(p => places[p].outward).ToArray());
        Vectors("m_ProteinLabels", proteins.Select(p => places[p].label).ToArray());
        Floats("m_ProteinReaches", proteins.Select(p => places[p].reach).ToArray());
        var touches = so.FindProperty("m_ProteinDomains");
        touches.arraySize = proteins.Length;
        for (int i = 0; i < proteins.Length; i++)
            touches.GetArrayElementAtIndex(i).intValue = places[proteins[i]].domain;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ribosome);
        return true;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie", "Ribosome");
    }

    // The file's meshes (in ångströms, already in Unity's axes), where each piece lies, and the rRNA's apart shape.
    static (Dictionary<string, Mesh>, Dictionary<string, Place>, TunnelRibosomeShapes) Read()
    {
        string file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, k_Source);
        if (!File.Exists(file))
        {
            Debug.LogError($"[Ribosome] {k_Source} is missing: run Docs/Ribosome/ribosome_meshes.py (see its notes)");
            return (null, null, null);
        }
        using var reader = new BinaryReader(File.OpenRead(file));
        if (new string(reader.ReadChars(4)) != "RIB2")
        {
            Debug.LogError($"[Ribosome] {k_Source} is not a RIB2 file: run Docs/Ribosome/ribosome_meshes.py again");
            return (null, null, null);
        }
        Vector3 Vector() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        string Name() => System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
        var meshes = new Dictionary<string, Mesh>();
        int count = reader.ReadInt32();
        for (int m = 0; m < count; m++)
        {
            string name = Name();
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
            var mesh = Make(name, positions, normals, colours, triangles);
            if (reader.ReadInt32() != 0)
            {
                Debug.LogError($"[Ribosome] {k_Source}: {name} has a loose shape, which RIB2 files don't");
                return (null, null, null);
            }
            meshes[name] = mesh;
        }
        var places = new Dictionary<string, Place>();
        int placeCount = reader.ReadInt32();
        for (int i = 0; i < placeCount; i++)
        {
            string name = Name();
            places[name] = new Place { middle = Vector(), outward = Vector(), reach = reader.ReadSingle(), label = Vector(), shift = Vector(), domain = reader.ReadInt32() };
        }
        // The file draws each protein where it sits in the subunit; the movie puts each one at its middle itself (and
        // turns it about its middle as it flies in), so each protein mesh is centred on its own middle. Without this
        // every protein showed twice as far out as it should, floating off the rRNA.
        foreach (var (name, place) in places)
            if (place.domain >= 0 && meshes.TryGetValue(name, out var protein))
            {
                var positions = protein.vertices;
                for (int i = 0; i < positions.Length; i++)
                    positions[i] -= place.middle;
                protein.vertices = positions;
                protein.RecalculateBounds();
            }
        // The rRNA apart: ring by ring for each domain, then the rings each protein rides.
        var shapes = ScriptableObject.CreateInstance<TunnelRibosomeShapes>();
        shapes.sides = reader.ReadInt32();
        var rings = new List<int>();
        var apart = new List<Vector3>();
        var held = new List<int>();
        var heldWeights = new List<float>();
        for (int d = 0; d < TunnelRibosome.k_DomainNames.Length; d++)
        {
            int ringCount = reader.ReadInt32();
            rings.Add(ringCount);
            for (int r = 0; r < ringCount; r++)
                apart.Add(Vector());
            for (int r = 0; r < ringCount * 3; r++)
                held.Add(reader.ReadInt32());
            for (int r = 0; r < ringCount * 3; r++)
                heldWeights.Add(reader.ReadSingle());
        }
        var anchors = new List<int>();
        var anchorWeights = new List<float>();
        for (int p = 0; p < TunnelRibosome.k_ProteinNames.Length; p++)
        {
            for (int k = 0; k < 6; k++)
                anchors.Add(reader.ReadInt32());
            for (int k = 0; k < 6; k++)
                anchorWeights.Add(reader.ReadSingle());
        }
        shapes.domainRings = rings.ToArray();
        shapes.apart = apart.ToArray();
        shapes.held = held.ToArray();
        shapes.heldWeights = heldWeights.ToArray();
        shapes.anchors = anchors.ToArray();
        shapes.anchorWeights = anchorWeights.ToArray();
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            Debug.LogWarning($"[Ribosome] {k_Source}: {reader.BaseStream.Length - reader.BaseStream.Position} bytes left over");
        return (meshes, places, shapes);
    }

    // Writes the rRNA's apart shape to Ribosome Shapes.asset (into the asset that is there, so the prefabs keep it).
    static TunnelRibosomeShapes SaveShapes(TunnelRibosomeShapes shapes)
    {
        EnsureFolder();
        var there = AssetDatabase.LoadAssetAtPath<TunnelRibosomeShapes>(k_ShapesPath);
        if (there == null)
        {
            AssetDatabase.CreateAsset(shapes, k_ShapesPath);
            there = shapes;
        }
        else
        {
            EditorUtility.CopySerialized(shapes, there);
            there.name = Path.GetFileNameWithoutExtension(k_ShapesPath);
            EditorUtility.SetDirty(there);
        }
        AssetDatabase.SaveAssets();
        return there;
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

    // Puts one mesh's shape (and blend shapes) into another. (EditorUtility.CopySerialized changes the saved shape, but
    // the Editor goes on drawing the old one until it is restarted.)
    static void Refill(Mesh old, Mesh mesh)
    {
        old.Clear();
        old.ClearBlendShapes();
        old.indexFormat = mesh.indexFormat;
        old.vertices = mesh.vertices;
        old.normals = mesh.normals;
        old.colors32 = mesh.colors32;
        old.subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++)
            old.SetTriangles(mesh.GetTriangles(i), i);
        int n = mesh.vertexCount;
        for (int s = 0; s < mesh.blendShapeCount; s++)
        {
            var delta = new Vector3[n];
            var normalDelta = new Vector3[n];
            mesh.GetBlendShapeFrameVertices(s, 0, delta, normalDelta, null);
            old.AddBlendShapeFrame(mesh.GetBlendShapeName(s), mesh.GetBlendShapeFrameWeight(s, 0), delta, normalDelta, null);
        }
        old.bounds = mesh.bounds;
        old.UploadMeshData(false);
    }

    // The molecules' own look (Orbital Model.mat's settings), see-through by its tint's alpha.
    static Material FadeMaterial()
    {
        EnsureFolder();
        string path = $"{k_Folder}/Ribosome Fade.mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Tunnel/Shaders/ModelFade.shader");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = "Ribosome Fade" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        var model = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        foreach (string setting in new[] { "_Ambient", "_Highlight", "_Shininess" })
            material.SetFloat(setting, model.GetFloat(setting));
        EditorUtility.SetDirty(material);
        return material;
    }
}
