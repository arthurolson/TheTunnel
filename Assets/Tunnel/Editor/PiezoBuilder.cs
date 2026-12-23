using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the Piezo channel movie (see <see cref="TunnelPiezo"/> and <see cref="MovieDefinition.PiezoChannel"/>) on the Box
/// and Sphere containers, so it can be chosen on their 3D movie menu. Makes its assets in Assets/Tunnel/Movie/Piezo:
/// the Piezo1 surface (from Docs/Piezo/piezo1_mesh.bin, made by Docs/Piezo/make_mesh.py from PDB 7WLT and 7WLU) with
/// its blend shape to the flattened structure; the Piezo Cut material (shader Tunnel/Piezo Cut) for the channel,
/// membrane and ions, with the membrane's textures it draws (lipid heads, their normal map, the bilayer edge-on); the
/// probe's material; and the recording's background and trace (URP Unlit).
/// Runs from Tunnel > Movie > Build Piezo Channel; Build Containers adds it too.
/// </summary>
static class PiezoBuilder
{
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_Folder = "Assets/Tunnel/Movie/Piezo";
    const string k_MeshPath = k_Folder + "/Piezo1 Mesh.asset";
    const string k_Source = "Docs/Piezo/piezo1_mesh.bin";
    const string k_ModelMaterialPath = "Assets/Tunnel/Movie/Orbitals/Orbital Model.mat";

    [MenuItem("Tunnel/Movie/Build Piezo Channel")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        var mesh = ChannelMesh();
        string report = mesh != null ? $"Piezo1 mesh {mesh.vertexCount} vertices, {mesh.triangles.Length / 3} triangles" : "no Piezo1 mesh";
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
        Debug.Log($"[Piezo] Build Piezo Channel: {report}");
        return report;
    });

    /// <summary>Puts the Piezo channel on a container that has a 3D movie (not a splat-box). True if it has it now.</summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var piezo = container.GetComponent<TunnelPiezo>();
        if (piezo == null)
            piezo = container.AddComponent<TunnelPiezo>();
        var so = new SerializedObject(piezo);
        so.FindProperty("m_ChannelMesh").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Mesh>(k_MeshPath) ?? ChannelMesh();
        so.FindProperty("m_ChannelMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath);
        so.FindProperty("m_CutMaterial").objectReferenceValue = CutMaterial();
        so.FindProperty("m_ProbeMaterial").objectReferenceValue = LitMaterial("Piezo Probe", new Color(0.62f, 0.8f, 0.92f, 1f), 0.85f);
        so.FindProperty("m_ScopeMaterial").objectReferenceValue = UnlitMaterial("Piezo Scope", new Color(0.05f, 0.08f, 0.12f, 1f));
        so.FindProperty("m_TraceMaterial").objectReferenceValue = UnlitMaterial("Piezo Trace", new Color(0.45f, 1f, 0.55f, 1f));
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(piezo);
        return true;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie", "Piezo");
    }

    /// <summary>
    /// The Piezo1 surface from make_mesh.py's file: ångströms, turned so y is out of the cell (the file's z), with the
    /// blend shape "Flattened" (weight 100: the flattened structure). Made again each time.
    /// </summary>
    public static Mesh ChannelMesh()
    {
        string file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, k_Source);
        if (!File.Exists(file))
        {
            Debug.LogError($"[Piezo] {k_Source} is missing: run Docs/Piezo/make_mesh.py (see its notes)");
            return null;
        }
        using var reader = new BinaryReader(File.OpenRead(file));
        if (new string(reader.ReadChars(4)) != "PZ02")
        {
            Debug.LogError($"[Piezo] {k_Source} is not a PZ02 file");
            return null;
        }
        int nv = reader.ReadInt32(), nt = reader.ReadInt32();
        // The file is right-handed with z up; Unity is left-handed with y up: swapping y and z keeps the protein's
        // hand, and (being a mirror) also turns the file's outward-facing triangles into Unity's clockwise front
        // faces, so their order is kept as it is. (Turned round, the surface was inside out: from outside you saw the
        // far wall's inside, flat and unshaded, and a cut showed through what should have hidden it.)
        Vector3[] Read()
        {
            var a = new Vector3[nv];
            for (int i = 0; i < nv; i++)
            {
                float x = reader.ReadSingle(), y = reader.ReadSingle(), z = reader.ReadSingle();
                a[i] = new Vector3(x, z, y);
            }
            return a;
        }
        var positions = Read();
        var delta = Read();
        var normals = Read();
        var normalDelta = Read();
        // The file's normals point into the protein: turned round (and their change to the flattened shape with
        // them) so the light falls on the outside.
        for (int i = 0; i < nv; i++)
        {
            normals[i] = -normals[i];
            normalDelta[i] = -normalDelta[i];
        }
        var colours = new Color32[nv];
        for (int i = 0; i < nv; i++)
        {
            var c = reader.ReadBytes(4);
            colours[i] = new Color32(c[0], c[1], c[2], c[3]);
        }
        var triangles = new int[nt * 3];
        for (int i = 0; i < nt; i++)
        {
            int a = reader.ReadInt32(), b = reader.ReadInt32(), c = reader.ReadInt32();
            triangles[i * 3] = a;
            triangles[i * 3 + 1] = b;
            triangles[i * 3 + 2] = c;
        }
        EnsureFolder();
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(k_MeshPath);
        bool isNew = mesh == null;
        if (isNew)
            mesh = new Mesh();
        mesh.Clear();
        mesh.name = "Piezo1 (7WLT, to 7WLU)";
        mesh.indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = positions;
        mesh.normals = normals;
        mesh.colors32 = colours;
        mesh.triangles = triangles;
        mesh.AddBlendShapeFrame("Flattened", 100f, delta, normalDelta, null);
        // Bounds that hold both shapes.
        var bounds = new Bounds(positions[0], Vector3.zero);
        for (int i = 0; i < nv; i++)
        {
            bounds.Encapsulate(positions[i]);
            bounds.Encapsulate(positions[i] + delta[i]);
        }
        mesh.bounds = bounds;
        if (isNew)
            AssetDatabase.CreateAsset(mesh, k_MeshPath);
        else
            EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Piezo] Piezo1 mesh: {nv} vertices, {nt} triangles, {bounds.size.x:0} x {bounds.size.y:0} x {bounds.size.z:0} Å");
        return mesh;
    }

    // The channel, membrane and ions: opaque, in their vertex colours, cut open by the Cut slider's plane (each
    // container makes its own copies to move the plane in).
    static Material CutMaterial()
    {
        EnsureFolder();
        string path = $"{k_Folder}/Piezo Cut.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Tunnel/Piezo Cut")) { name = "Piezo Cut" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = Shader.Find("Tunnel/Piezo Cut");
        material.SetColor("_Color", Color.white);
        material.SetFloat("_CapShade", 0.8f);
        material.SetVector("_CutPlane", new Vector4(0f, 0f, 0f, 1f));
        // The membrane's textures (used where a copy sets _Textured): its lipid heads seen from above, with their
        // bumps, and the bilayer seen edge-on, for its rim and where the Cut slider slices it.
        material.SetTexture("_HeadTex", HeadTexture(false));
        material.SetTexture("_HeadBump", HeadTexture(true));
        material.SetTexture("_SectionTex", SectionTexture());
        material.SetFloat("_BumpScale", 1f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // ---------------------------------------------------------------------------------------- the membrane's textures
    // Both cover TunnelPiezo.k_LipidTile Å along the membrane per tile, at 8 pixels per Å; soft-edged, so that at a
    // few millimetres per lipid in the headset they read as a packed surface without shimmering.
    const int k_PixelsPerAngstrom = 8;
    static readonly Color[] k_HeadColours =
    {
        new(0.96f, 0.80f, 0.38f), // most heads (phosphatidylcholine)
        new(0.92f, 0.68f, 0.30f), // phosphatidylethanolamine: a little more orange
        new(0.98f, 0.88f, 0.55f), // others: paler
    };
    static readonly Color k_Tail = new(0.88f, 0.74f, 0.46f);
    static readonly Color k_TailGap = new(0.46f, 0.34f, 0.18f);
    static readonly Color k_Glycerol = new(0.86f, 0.52f, 0.27f);

    // Where the heads are in one tile (Å): about one per 65 Å², spread evenly (Lloyd's relaxation on a torus).
    static Vector2[] HeadPlaces()
    {
        float tile = TunnelPiezo.k_LipidTile;
        int n = Mathf.RoundToInt(tile * tile / 65f);
        var random = new System.Random(7);
        var p = new Vector2[n];
        for (int i = 0; i < n; i++)
            p[i] = new Vector2((float)random.NextDouble() * tile, (float)random.NextDouble() * tile);
        const int grid = 128;
        for (int iteration = 0; iteration < 20; iteration++)
        {
            var sum = new Vector2[n];
            var count = new int[n];
            for (int gy = 0; gy < grid; gy++)
                for (int gx = 0; gx < grid; gx++)
                {
                    var q = new Vector2((gx + 0.5f) * tile / grid, (gy + 0.5f) * tile / grid);
                    int best = 0;
                    float bestD = float.MaxValue;
                    Vector2 bestOffset = default;
                    for (int i = 0; i < n; i++)
                    {
                        var d = Wrap(q - p[i], tile);
                        if (d.sqrMagnitude < bestD)
                        {
                            bestD = d.sqrMagnitude;
                            best = i;
                            bestOffset = d;
                        }
                    }
                    sum[best] += bestOffset;
                    count[best]++;
                }
            for (int i = 0; i < n; i++)
                if (count[i] > 0)
                {
                    p[i] += sum[i] / count[i];
                    p[i] = new Vector2(Mathf.Repeat(p[i].x, tile), Mathf.Repeat(p[i].y, tile));
                }
        }
        return p;
    }

    // The shortest way from one point to another on the tile's torus.
    static Vector2 Wrap(Vector2 d, float tile) =>
        new(d.x - tile * Mathf.Round(d.x / tile), d.y - tile * Mathf.Round(d.y / tile));

    // The lipid heads seen from above: rounded heads packed edge to edge, a few kinds of lipid in slightly different
    // colours, darker where the heads meet. With normalMap, their bumps instead (tangent space, for the shader).
    static Texture2D HeadTexture(bool normalMap)
    {
        float tile = TunnelPiezo.k_LipidTile;
        int size = Mathf.RoundToInt(tile * k_PixelsPerAngstrom);
        var places = HeadPlaces();
        var random = new System.Random(11);
        var kinds = new int[places.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            double r = random.NextDouble();
            kinds[i] = r < 0.6 ? 0 : r < 0.85 ? 1 : 2;
        }
        const float radius = 4.3f;
        var height = new float[size * size];
        var colours = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var q = new Vector2((x + 0.5f) / k_PixelsPerAngstrom, (y + 0.5f) / k_PixelsPerAngstrom);
                int best = 0;
                float bestD = float.MaxValue;
                for (int i = 0; i < places.Length; i++)
                {
                    float d = Wrap(q - places[i], tile).sqrMagnitude;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = i;
                    }
                }
                float u = Mathf.Sqrt(bestD) / radius;
                float h = u < 1f ? Mathf.Sqrt(1f - u * u) : 0f;
                height[y * size + x] = h * radius;
                var c = Color.Lerp(k_TailGap, k_HeadColours[kinds[best]], Mathf.SmoothStep(0f, 1f, h * 3f));
                colours[y * size + x] = c * (0.8f + 0.2f * h);
            }
        if (normalMap)
        {
            float step = 2f / k_PixelsPerAngstrom;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = height[y * size + (x + 1) % size] - height[y * size + (x + size - 1) % size];
                    float dy = height[(y + 1) % size * size + x] - height[(y + size - 1) % size * size + x];
                    var n = new Vector3(-dx / step, -dy / step, 1f).normalized;
                    colours[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
        }
        return SaveTexture(normalMap ? "Membrane Heads Normal" : "Membrane Heads", size, size, colours, normalMap, false);
    }

    // The bilayer seen edge-on, inner heads at the bottom (v 0) and outer heads at the top (v 1), 2 × 20 Å: in each
    // leaflet a lipid every 8 Å, its head, the glycerol that joins it to its two tails, and the tails reaching to the
    // middle, wavy, some with the kink of a double bond.
    static Texture2D SectionTexture()
    {
        float tile = TunnelPiezo.k_LipidTile;
        const float half = 20f;
        int w = Mathf.RoundToInt(tile * k_PixelsPerAngstrom), h = Mathf.RoundToInt(2f * half * k_PixelsPerAngstrom);
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float depth = Mathf.Abs((y + 0.5f) / k_PixelsPerAngstrom - half); // Å from the middle
            for (int x = 0; x < w; x++)
                pixels[y * w + x] = k_TailGap * (0.7f + 0.15f * depth / half);
        }
        var random = new System.Random(5);
        float R() => (float)random.NextDouble();
        // Rounded things drawn into it, wrapped round in x, each shaded as a sphere or tube (brighter at its middle).
        void Ball(Vector2 at, float radius, Color colour)
        {
            for (int k = -1; k <= 1; k++)
            {
                var c = at + new Vector2(k * tile, 0f);
                int x0 = Mathf.FloorToInt((c.x - radius) * k_PixelsPerAngstrom), x1 = Mathf.CeilToInt((c.x + radius) * k_PixelsPerAngstrom);
                int y0 = Mathf.FloorToInt((c.y + half - radius) * k_PixelsPerAngstrom), y1 = Mathf.CeilToInt((c.y + half + radius) * k_PixelsPerAngstrom);
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++)
                    {
                        var d = new Vector2((x + 0.5f) / k_PixelsPerAngstrom - c.x, (y + 0.5f) / k_PixelsPerAngstrom - half - c.y);
                        float u = d.magnitude / radius;
                        if (u >= 1f)
                            continue;
                        float shade = Mathf.Sqrt(1f - u * u);
                        // lit a little from above left
                        float light = 0.55f + 0.35f * shade + 0.12f * Mathf.Clamp(-d.x + d.y, -radius, radius) / radius;
                        float edge = Mathf.Clamp01((1f - u) * radius * k_PixelsPerAngstrom); // soft rim, a pixel or so
                        pixels[y * w + x] = Color.Lerp(pixels[y * w + x], colour * light, edge);
                    }
            }
        }
        for (int leaflet = 0; leaflet < 2; leaflet++)
        {
            float s = leaflet == 0 ? -1f : 1f; // inner (bottom), outer (top)
            for (int i = 0; i < 8; i++)
            {
                float x = (i + 0.5f) * 8f + (leaflet == 1 ? 4f : 0f) + (R() - 0.5f) * 1.6f;
                // two tails from the glycerol to near the middle
                for (int t = 0; t < 2; t++)
                {
                    float xc = x + (t == 0 ? -2f : 2f);
                    float phase = R() * 6.28f, end = 0.3f + R() * 1.2f;
                    bool kink = t == 1 && R() < 0.5f;
                    for (float depth = 11f; depth >= end; depth -= 0.2f)
                    {
                        float wobble = 0.3f * Mathf.Sin(depth * 1.25f + phase) + (kink && depth < 6.5f ? (6.5f - depth) * 0.25f : 0f);
                        Ball(new Vector2(xc + wobble, s * depth), 1.3f, k_Tail);
                    }
                }
                Ball(new Vector2(x, s * 12.2f), 2.3f, k_Glycerol);
                double r = random.NextDouble();
                var head = k_HeadColours[r < 0.6 ? 0 : r < 0.85 ? 1 : 2];
                Ball(new Vector2(x, s * 16f), 3.9f, head);
            }
        }
        return SaveTexture("Membrane Section", w, h, pixels, false, true);
    }

    // Writes a texture as a PNG in the Piezo folder and imports it to repeat along u (and, but for the section, v),
    // with mipmaps and trilinear, anisotropic filtering for the membrane seen at a slant.
    static Texture2D SaveTexture(string name, int w, int h, Color[] pixels, bool normalMap, bool clampV)
    {
        EnsureFolder();
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false, normalMap);
        texture.SetPixels(pixels);
        texture.Apply();
        string path = $"{k_Folder}/{name}.png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !normalMap;
        importer.mipmapEnabled = true;
        importer.wrapModeU = TextureWrapMode.Repeat;
        importer.wrapModeV = clampV ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // URP Lit, opaque and glossy (the glass probe and its handle).
    static Material LitMaterial(string name, Color colour, float smoothness)
    {
        EnsureFolder();
        string path = $"{k_Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (material == null)
        {
            material = new Material(lit) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.shader != lit)
        {
            material.shader = lit;
            material.shaderKeywords = new string[0];
        }
        material.SetFloat("_Surface", 0f);
        material.SetColor("_BaseColor", colour);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);
        material.renderQueue = -1;
        EditorUtility.SetDirty(material);
        return material;
    }

    // URP Unlit, opaque (each renderer sets its own colour).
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
