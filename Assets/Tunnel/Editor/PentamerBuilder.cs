using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Makes the Poliovirus assembly movie's parts (see <see cref="PentamerAssembly"/>), from the Polio pentamer's toy (made
/// by the molecule library from Polio pentamer.obj) and its holes (Polio pentamer charges.json, both made by
/// Source~/make_pentamer.py from polio1.fbx):
/// <list type="bullet">
/// <item>The pentamer, made twice as thick toward the capsid's centre (so none can be trapped in an almost closed
/// capsid), with its 10 charges as red "+" and blue "−" pegs, and colliders that fit: the convex hull of the pentamer as
/// it was before it was thickened (3% smaller, so twelve close into a capsid without their walls rubbing) and a narrow
/// keel down its middle as deep as the thickened pentamer. It weighs what the unthickened pentamer does.</item>
/// <item>10 capped pentamers (Toy_Polio pentamer cap 1 to 10_Networked, one for each pattern of tubes): the same pentamer cut off just above its
/// magnets' holes, a smooth plate over the cut and five round tubes on it, each its own pattern (see
/// <see cref="CapTubes"/>), so their tubes join into closed loops across the closed capsid.</item>
/// <item>The frozen capsid (Toy_Polio capsid_Networked, see <see cref="PolioCapsid"/>): the toy's own grab, two-hand
/// scaling, network and physics components, a sphere collider the capsid's size, drawn from the pentamers.</item>
/// </list>
/// They are network prefabs (in every list the pentamer's toy is in), and the movie goes on the Box and Sphere
/// containers with them. Runs from Tunnel > Movie > Build Pentamer Assembly (and Build Containers puts the movie on the
/// containers).
/// </summary>
static class PentamerBuilder
{
    const string k_MoleculeFolder = "Assets/Molecules/viral capsids/Polio pentamer";
    const string k_ChargesPath = k_MoleculeFolder + "/Polio pentamer charges.json";
    const string k_Folder = "Assets/Tunnel/Movie/Assembly";
    const string k_PieceFolder = k_Folder + "/Pentamers";
    const string k_PegPath = k_Folder + "/Charge Peg.asset";
    const string k_PlusPath = k_Folder + "/Charge Plus.mat";
    const string k_MinusPath = k_Folder + "/Charge Minus.mat";
    const string k_MeshPath = k_PieceFolder + "/Polio pentamer_Thick.asset";
    const string k_ColliderPath = k_PieceFolder + "/Polio pentamer_Collider.asset";
    const string k_KeelPath = k_PieceFolder + "/Polio pentamer_Keel.asset";
    const string k_TubeMaterialPath = k_PieceFolder + "/Tube.mat";
    const string k_PulsePath = k_PieceFolder + "/Tube pulse.asset";
    const string k_ContainerFolder = "Assets/Tunnel/Containers";

    /// <summary>The frozen capsid's prefab.</summary>
    public const string k_CapsidPath = k_PieceFolder + "/Toy_Polio capsid_Networked.prefab";

    /// <summary>How many capped pentamers there are (their patterns: CapTubes.k_CapPatterns).</summary>
    public const int k_CapCount = 10;

    /// <summary>Where capped pentamer n (1 to 10) is saved.</summary>
    public static string CapPrefabPath(int n) => $"{k_PieceFolder}/Toy_{PentamerAssembly.k_Molecule} cap {n}_Networked.prefab";

    // How much smaller the collider is than the pentamer, about its middle.
    const float k_ColliderShrink = 0.97f;

    // Meshes with at least this many triangles get simpler versions of themselves (detail levels), at most this many.
    const int k_MinimumLodTriangles = 2000;
    const int k_MaximumLods = 8;

    // A closed capped capsid's simpler levels (see PentamerLods): sides round each tube and points along it, and the
    // plate's points along each wall and rings, for the middle and far levels.
    const int k_MiddleSides = 6, k_MiddleSamples = 20, k_MiddlePerWall = 6, k_MiddleRings = 3;
    const int k_FarSides = 4, k_FarSamples = 8, k_FarPerWall = 2, k_FarRings = 1;

    // How far (Å) above the magnets' holes the capped pentamers are cut.
    const float k_CutAboveHoles = 2f;

    [System.Serializable]
    class ChargesFile
    {
        public float[] capsidCentre;
        public float[] axis;
        public Wall[] walls;
        public Charge[] charges;
    }

    [System.Serializable]
    class Wall
    {
        public float[] normal;
    }

    [System.Serializable]
    class Charge
    {
        public float[] position;
        public int wall;
        public int charge;
        public float holeRadius;
        public float holeDepth;
    }

    [MenuItem("Tunnel/Movie/Build Pentamer Assembly")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        string report = BuildPieces();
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
        Debug.Log($"[Movie] Build Pentamer Assembly: {report}");
        return report;
    });

    /// <summary>
    /// Puts the Poliovirus assembly movie on a container that has a 3D movie (not a splat-box), with its settings as
    /// the code has them (any already there are replaced) and its pentamers and capsid. True if it has it now.
    /// </summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        // Its Poliovirus assembly (a container also has an HK97 assembly, see HK97Builder).
        var assembly = container.GetComponents<PentamerAssembly>().FirstOrDefault(a => a.molecule == PentamerAssembly.k_Molecule);
        if (assembly == null)
            assembly = container.AddComponent<PentamerAssembly>();
        else
        {
            // The code's settings, copied onto the one there (which keeps its place in the prefab).
            var scratch = new GameObject("Pentamer Assembly defaults") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                EditorUtility.CopySerialized(scratch.AddComponent<PentamerAssembly>(), assembly);
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }
        string toyPath = MoleculeLibraryBuilder.ToyPath(PentamerAssembly.k_Molecule);
        var pentamer = toyPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(toyPath) : null;
        var capped = Enumerable.Range(1, k_CapCount).Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(CapPrefabPath(n))).Where(p => p != null).ToArray();
        assembly.Configure(pentamer, capped, AssetDatabase.LoadAssetAtPath<GameObject>(k_CapsidPath));
        return true;
    }

    static Vector3 V(float[] a) => new(a[0], a[1], a[2]);

    // The OBJ's coordinates as Unity imports them: x negated (right-handed to left-handed).
    static Vector3 Imported(Vector3 v) => new(-v.x, v.y, v.z);

    static string BuildPieces()
    {
        string toyPath = MoleculeLibraryBuilder.ToyPath(PentamerAssembly.k_Molecule);
        if (toyPath == null)
        {
            MoleculeLibraryBuilder.UpdateLibrary();
            toyPath = MoleculeLibraryBuilder.ToyPath(PentamerAssembly.k_Molecule);
        }
        if (toyPath == null)
            return $"no {PentamerAssembly.k_Molecule} toy (is {k_MoleculeFolder}/Polio pentamer.obj there?)";
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(k_ChargesPath);
        if (json == null)
            return $"no {k_ChargesPath}";
        var file = JsonUtility.FromJson<ChargesFile>(json.text);
        if (!MoleculeLibraryBuilder.ModelToToy(k_MoleculeFolder, out var meshToToy, out string modelPath))
            return $"no model in {k_MoleculeFolder}";

        // Check that the import negated x, as the charges' conversion assumes: the model's first vertex as written,
        // x negated, is one of the imported mesh's.
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var imported = model.GetComponentInChildren<MeshFilter>().sharedMesh;
        var first = File.ReadLines(modelPath).First(l => l.StartsWith("v ")).Split(' ').Skip(1).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        float miss = imported.vertices.Min(v => (v - Imported(new Vector3(first[0], first[1], first[2]))).sqrMagnitude);
        if (miss > 1e-6f)
            return $"the OBJ's import doesn't negate x as expected (nearest vertex {Mathf.Sqrt(miss):0.0000} Å off): charges not placed";

        // The model, its holes and walls in the imported mesh's own coordinates (ångströms, the OBJ's with x negated).
        var centreModel = Imported(V(file.capsidCentre));
        var axisModel = Imported(V(file.axis)).normalized;
        var wallsModel = file.walls.Select(w => Imported(V(w.normal)).normalized).ToArray();
        var modelVertices = imported.vertices;
        var modelTriangles = imported.triangles;
        var modelNormals = imported.normals;
        if (modelNormals.Length != modelVertices.Length)
        {
            var temporary = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = modelVertices, triangles = modelTriangles };
            temporary.RecalculateNormals();
            modelNormals = temporary.normals;
            Object.DestroyImmediate(temporary);
        }
        var unthickened = imported.vertices;
        string thickened = Thicken(modelVertices, wallsModel, centreModel, axisModel);
        var keel = Keel(unthickened, modelVertices, centreModel, axisModel);

        Vector3 Point(float[] p) => meshToToy.MultiplyPoint3x4(Imported(V(p)));
        Vector3 Direction(float[] d) => meshToToy.MultiplyVector(Imported(V(d))).normalized;

        var signs = file.charges.Select(c => c.charge).ToArray();
        var walls = file.charges.Select(c => c.wall).ToArray();
        var normals = file.walls.Select(w => Direction(w.normal)).ToArray();
        var centre = Point(file.capsidCentre);
        var axis = Direction(file.axis);
        var holes = file.charges.Select(c => Point(c.position)).ToArray();
        var positions = Matched(holes, signs, walls, normals, centre, axis, out float moved);

        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie", "Assembly");
        if (!AssetDatabase.IsValidFolder(k_PieceFolder))
            AssetDatabase.CreateFolder(k_Folder, "Pentamers");

        // Its mesh in the toy's frame, with simpler versions of itself.
        var vertices = modelVertices.Select(v => meshToToy.MultiplyPoint3x4(v)).ToArray();
        var mesh = new Mesh { name = "Polio pentamer_Thick", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.triangles = modelTriangles;
        mesh.normals = modelNormals.Select(n => meshToToy.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        if (mesh.triangles.Length / 3 >= k_MinimumLodTriangles)
            MeshLodUtility.GenerateMeshLods(mesh, k_MaximumLods);
        mesh = SaveMesh(mesh, k_MeshPath);

        // Its width across, perpendicular to its axis (ångströms), and the volume its surface encloses (toy units) as
        // it was before it was thickened: it weighs what the real pentamer does, so its magnets move it as before.
        var across = Quaternion.FromToRotation(axis, Vector3.up);
        var flat = vertices.Select(v => across * v).ToArray();
        float width = Mathf.Max(flat.Max(v => v.x) - flat.Min(v => v.x), flat.Max(v => v.z) - flat.Min(v => v.z)) / MoleculeToyGeometry.k_UnitsPerAngstrom;
        var unthickenedToy = unthickened.Select(v => meshToToy.MultiplyPoint3x4(v)).ToArray();
        float volume = Mathf.Abs(SignedVolume(unthickenedToy, modelTriangles));

        // A collider that fits its walls: the convex hull of the pentamer as it was before it was thickened, a little
        // smaller about its middle; and its keel (see Keel).
        var middle = unthickenedToy.Aggregate(Vector3.zero, (s, v) => s + v) / unthickenedToy.Length;
        var hull = SaveMesh(ColliderMesh("Polio pentamer_Collider", unthickenedToy, middle), k_ColliderPath);
        var keelMesh = SaveMesh(ColliderMesh("Polio pentamer_Keel", keel.Select(v => meshToToy.MultiplyPoint3x4(v)).ToArray(), middle, 1f), k_KeelPath);

        var peg = PegMesh();
        var toy = AssetDatabase.LoadAssetAtPath<GameObject>(toyPath);
        var template = toy.GetComponentsInChildren<MeshRenderer>(true).First().sharedMaterial;
        var plus = SaveMaterial(MoleculeToyGeometry.ColouredMaterial(template, new Color(0.92f, 0.12f, 0.1f, 1f), "Charge Plus"), k_PlusPath);
        var minus = SaveMaterial(MoleculeToyGeometry.ColouredMaterial(template, new Color(0.1f, 0.35f, 1f, 1f), "Charge Minus"), k_MinusPath);

        // The toy as a pentamer of this kind: drawn with this mesh, colliding as this hull and the keel, its charges,
        // its weight, and anything more (a capped one's tubes). Saved over the toy (kind 0) or as a new prefab.
        void Make(string path, int kind, Mesh drawn, Mesh collider, System.Action<GameObject> extra = null)
        {
            var root = PrefabUtility.LoadPrefabContents(toyPath);
            try
            {
                var filter = root.GetComponentsInChildren<MeshFilter>(true).First(f => f.transform.parent != null && f.transform.parent.name.EndsWith("_Visual") || f.name.EndsWith("_Visual"));
                filter.sharedMesh = drawn;
                foreach (var old in root.GetComponentsInChildren<PentamerTubes>(true))
                    Object.DestroyImmediate(old);
                foreach (var old in root.GetComponentsInChildren<PentamerLods>(true))
                    Object.DestroyImmediate(old);
                foreach (var old in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Tube ")).ToList())
                    if (old != null)
                        Object.DestroyImmediate(old.gameObject);

                var holder = MoleculeToyGeometry.ColliderHolder(root);
                foreach (var old in holder.GetComponents<Collider>())
                    Object.DestroyImmediate(old);
                holder.transform.localPosition = Vector3.zero;
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localScale = Vector3.one;
                var hullCollider = holder.AddComponent<MeshCollider>();
                hullCollider.sharedMesh = collider;
                hullCollider.convex = true;
                var keelCollider = holder.AddComponent<MeshCollider>();
                keelCollider.sharedMesh = keelMesh;
                keelCollider.convex = true;
                if (root.TryGetComponent(out XRGrabInteractable grab) && grab.colliders.Count > 0)
                {
                    grab.colliders.Clear();
                    grab.colliders.Add(hullCollider);
                    grab.colliders.Add(keelCollider);
                }

                if (root.TryGetComponent(out MoleculeGravity physics))
                {
                    var so = new SerializedObject(physics);
                    so.FindProperty("m_Volume").floatValue = volume;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                var charges = root.GetComponent<PentamerCharges>();
                if (charges == null)
                    charges = root.AddComponent<PentamerCharges>();
                charges.Configure(positions, signs, walls, normals, centre, axis, width, peg, plus, minus);
                charges.SetKind(kind);
                extra?.Invoke(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            if (kind > 0)
                NewNetworkId(path);
        }

        Make(toyPath, 0, mesh, hull);
        var plain = AssetDatabase.LoadAssetAtPath<GameObject>(toyPath);
        var plainCharges = plain.GetComponent<PentamerCharges>();

        // Check: every + meets a − across each edge of the intact capsid.
        int pairs = 0;
        float worst = 0f;
        for (int w = 0; w < 5; w++)
        {
            var g = plainCharges.NeighbourPose(w, 0);
            for (int i = 0; i < positions.Length; i++)
            {
                if (walls[i] != w)
                    continue;
                var there = positions.Select((p, j) => (place: g.position + g.rotation * p, j)).OrderBy(x => (x.place - positions[i]).sqrMagnitude).First();
                float apart = (there.place - positions[i]).magnitude / MoleculeToyGeometry.k_UnitsPerAngstrom;
                if (signs[there.j] == -signs[i])
                    pairs++;
                worst = Mathf.Max(worst, apart);
            }
        }
        string report = $"{toyPath}: {thickened}; {positions.Length} charges ({signs.Count(s => s > 0)} +, {signs.Count(s => s < 0)} −), each at most {moved:0.0} Å from its hole, {width:0} Å across; " +
            $"{mesh.triangles.Length / 3} triangles in {mesh.lodCount} detail levels; volume {volume / Mathf.Pow(MoleculeToyGeometry.k_UnitsPerAngstrom, 3):N0} Å³ (as unthickened); " +
            $"in the intact capsid {pairs} of {positions.Length} charges face an opposite one (at most {worst:0.0} Å apart); collider its hull unthickened ({hull.vertexCount} points, ×{k_ColliderShrink}) and a keel {k_KeelWidth * 100f:0}% as wide as its inner face";

        // The capped pentamers: the same pentamer cut off just above its magnets' holes, a smooth plate over the cut
        // and five tubes on it in one of the patterns (see CapTubes).
        var capped = new List<string>();
        float cut = 0f;
        foreach (var c in file.charges)
        {
            float mouth = (Imported(V(c.position)) - centreModel).magnitude;
            cut = Mathf.Max(cut, Mathf.Sqrt(mouth * mouth + c.holeDepth * c.holeDepth) + c.holeRadius);
        }
        cut += k_CutAboveHoles;
        var below = new List<Vector3>();
        var belowNormals = new List<Vector3>();
        var belowTriangles = new List<int>();
        ClipToSphere(modelVertices, modelNormals, modelTriangles, centreModel, cut, below, belowNormals, belowTriangles);
        var belowToy = below.Select(v => meshToToy.MultiplyPoint3x4(v)).ToArray();
        var belowNormalsToy = belowNormals.Select(v => meshToToy.MultiplyVector(v).normalized).ToArray();
        // The plate a bevel's depth above the cut, so its bevel comes down to the cut at the rim walls.
        float plateRadius = (cut + CapTubes.k_BevelDepth) * MoleculeToyGeometry.k_UnitsPerAngstrom;
        var frame = new CapTubes.Frame(centre, axis, normals, positions, signs, walls);
        var (plate, plateNormals, plateTriangles) = CapTubes.Plate(frame, plateRadius,
            CapTubes.k_BevelWidth * MoleculeToyGeometry.k_UnitsPerAngstrom, CapTubes.k_BevelDepth * MoleculeToyGeometry.k_UnitsPerAngstrom);
        var tubeMaterial = TubeMaterial();
        // The plate alone, simpler, for the capsid seen from further off (the same for every capped pentamer).
        Mesh PlateMesh(string name, (Vector3[] v, Vector3[] n, int[] t) made)
        {
            var m = new Mesh { name = name, vertices = made.v, normals = made.n, triangles = made.t };
            m.RecalculateBounds();
            return SaveMesh(m, $"{k_PieceFolder}/{name}.asset");
        }
        var plateMiddle = PlateMesh($"{PentamerAssembly.k_Molecule} cap plate_Middle", CapTubes.Plate(frame, plateRadius,
            CapTubes.k_BevelWidth * MoleculeToyGeometry.k_UnitsPerAngstrom, CapTubes.k_BevelDepth * MoleculeToyGeometry.k_UnitsPerAngstrom, k_MiddlePerWall, k_MiddleRings));
        var plateFar = PlateMesh($"{PentamerAssembly.k_Molecule} cap plate_Far", CapTubes.Plate(frame, plateRadius, 0f, 0f, k_FarPerWall, k_FarRings));
        int middleTriangles = 0, farTriangles = 0;
        var hullBase = unthickened.Where(v => (v - centreModel).sqrMagnitude <= cut * cut).Select(v => meshToToy.MultiplyPoint3x4(v)).Concat(plate).ToArray();
        var cappedPrefabs = new List<GameObject>();
        for (int n = 1; n <= k_CapCount; n++)
        {
            int pattern = CapTubes.k_CapPatterns[n - 1];
            var tubes = CapTubes.Tubes(frame, pattern, plateRadius, MoleculeToyGeometry.k_UnitsPerAngstrom, out string room);
            string name = $"{PentamerAssembly.k_Molecule} cap {n}";
            var capMesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            capMesh.vertices = belowToy.Concat(plate).ToArray();
            capMesh.normals = belowNormalsToy.Concat(plateNormals).ToArray();
            capMesh.triangles = belowTriangles.Concat(plateTriangles.Select(i => i + belowToy.Length)).ToArray();
            capMesh.RecalculateBounds();
            if (capMesh.triangles.Length / 3 >= k_MinimumLodTriangles)
                MeshLodUtility.GenerateMeshLods(capMesh, k_MaximumLods);
            capMesh = SaveMesh(capMesh, $"{k_PieceFolder}/{name}_Mesh.asset");
            var tubeMeshes = new List<Mesh>();
            for (int t = 0; t < tubes.Count; t++)
            {
                var tubeMesh = new Mesh { name = $"{name} tube {t + 1}" };
                tubeMesh.vertices = tubes[t].vertices;
                tubeMesh.normals = tubes[t].normals;
                tubeMesh.uv = tubes[t].uv;
                tubeMesh.triangles = tubes[t].triangles;
                tubeMesh.RecalculateBounds();
                tubeMeshes.Add(SaveMesh(tubeMesh, $"{k_PieceFolder}/{name}_Tube{t + 1}.asset"));
            }
            // The tubes simpler, for the capsid seen from further off.
            Mesh[] Simpler(string level, int sides, int samples) => tubes.Select((full, t) =>
            {
                var low = CapTubes.Simplified(frame, full, sides, samples, MoleculeToyGeometry.k_UnitsPerAngstrom);
                var m = new Mesh { name = $"{name} tube {t + 1} {level}", vertices = low.vertices, normals = low.normals, uv = low.uv, triangles = low.triangles };
                m.RecalculateBounds();
                return SaveMesh(m, $"{k_PieceFolder}/{name}_Tube{t + 1}_{level}.asset");
            }).ToArray();
            var tubesMiddle = Simpler("Middle", k_MiddleSides, k_MiddleSamples);
            var tubesFar = Simpler("Far", k_FarSides, k_FarSamples);
            middleTriangles = tubesMiddle.Sum(m => (int)m.GetIndexCount(0) / 3);
            farTriangles = tubesFar.Sum(m => (int)m.GetIndexCount(0) / 3);
            var capHull = SaveMesh(ColliderMesh($"{name}_Collider", hullBase.Concat(tubes.SelectMany(t => t.vertices)).ToArray(), middle), $"{k_PieceFolder}/{name}_Collider.asset");
            Make(CapPrefabPath(n), n, capMesh, capHull, root =>
            {
                var renderers = new MeshRenderer[tubes.Count];
                for (int t = 0; t < tubes.Count; t++)
                {
                    var tube = new GameObject($"Tube {t + 1}", typeof(MeshFilter), typeof(MeshRenderer));
                    tube.transform.SetParent(root.transform, false);
                    tube.GetComponent<MeshFilter>().sharedMesh = tubeMeshes[t];
                    renderers[t] = tube.GetComponent<MeshRenderer>();
                    renderers[t].sharedMaterial = tubeMaterial;
                }
                root.AddComponent<PentamerTubes>().Configure(renderers, tubes.Select(t => t.plusWall).ToArray(), tubes.Select(t => t.minusWall).ToArray(),
                    tubes.Select(t => t.length).ToArray(), tubes.Select(t => t.plusEnd).ToArray(), tubes.Select(t => t.minusEnd).ToArray());
                root.AddComponent<PentamerLods>().Configure(plateMiddle, plateFar, tubesMiddle, tubesFar);
            });
            cappedPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>(CapPrefabPath(n)));
            capped.Add($"cap {n}: pattern {pattern}, tubes {string.Join("/", tubes.Select(t => $"{t.plusWall}→{t.minusWall}"))}, {room}");
        }

        string stale = RemoveStaleCaps();
        string capsid = BuildCapsid(toyPath, plain, cappedPrefabs, vertices, volume);
        string listed = Register(plain, cappedPrefabs.Append(AssetDatabase.LoadAssetAtPath<GameObject>(k_CapsidPath)).ToList());
        string lods = $"simpler levels for a closed capsid: plates of {plateMiddle.GetIndexCount(0) / 3} and {plateFar.GetIndexCount(0) / 3} triangles, " +
            $"five tubes of {middleTriangles} and {farTriangles} triangles in all ({k_MiddleSides} sides × {k_MiddleSamples} points, {k_FarSides} × {k_FarSamples})";
        return $"{report}. Capped ({lods}; cut {cut:0.0} Å from the capsid's centre, just above the holes, the plate {CapTubes.k_BevelDepth:0.#} Å above it with a bevel {CapTubes.k_BevelWidth:0.#} Å wide down to it; tubes {CapTubes.k_Diameter:0} Å wide, a quarter sunk, U-turns half circles): {string.Join("; ", capped)}. {stale}{capsid}. {listed}";
    }

    /// <summary>
    /// The frozen capsid's prefab: the pentamer's toy with its drawn parts, charges and colliders taken off (keeping its
    /// grab, two-hand scaling, network transform, network ownership and physics, as every molecule toy has them), a
    /// sphere collider the capsid's size, at ×1 as its pentamers are, and weighing as its 12 pentamers do.
    /// </summary>
    static string BuildCapsid(string toyPath, GameObject plain, List<GameObject> capped, Vector3[] thickVertices, float pentamerVolume)
    {
        var root = PrefabUtility.LoadPrefabContents(toyPath);
        float s0 = Mathf.Abs(plain.transform.localScale.x);
        float radius;
        float[] reach = new float[0];
        try
        {
            root.name = "Toy_Polio capsid_Networked";
            foreach (var old in root.GetComponentsInChildren<PentamerTubes>(true))
                Object.DestroyImmediate(old);
            Object.DestroyImmediate(root.GetComponent<PentamerCharges>());
            // Its drawn parts go (it is drawn from its pentamers when made, see PolioCapsid).
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true).ToList())
            {
                if (renderer == null)
                    continue;
                var part = renderer.transform;
                while (part.parent != null && part.parent != root.transform)
                    part = part.parent;
                if (part != root.transform)
                    Object.DestroyImmediate(part.gameObject);
            }
            // Its hover colour tinted the toy's one drawn mesh, gone now: without it the hand still takes it.
            foreach (var helper in root.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.AffordanceSystem.Rendering.MaterialHelperBase>(true).ToList())
                if (helper != null && helper.transform != root.transform)
                    Object.DestroyImmediate(helper.gameObject);
            root.transform.localScale = Vector3.one;

            // The capsid's 12 places, and how far its pentamers reach from its centre.
            var charges = plain.GetComponent<PentamerCharges>();
            var places = PolioCapsid.Places(charges, s0);
            var centre = charges.capsidCentre * s0;
            radius = 0f;
            foreach (var place in places)
                foreach (var v in thickVertices)
                    radius = Mathf.Max(radius, (place.position + place.rotation * (v * s0) - centre).magnitude);

            var holder = MoleculeToyGeometry.ColliderHolder(root);
            foreach (var old in holder.GetComponents<Collider>())
                Object.DestroyImmediate(old);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
            var sphere = holder.AddComponent<SphereCollider>();
            sphere.center = Vector3.zero;
            sphere.radius = radius;
            if (root.TryGetComponent(out XRGrabInteractable grab))
            {
                grab.colliders.Clear();
                grab.colliders.Add(sphere);
            }
            if (root.TryGetComponent(out MoleculeGravity physics))
            {
                var so = new SerializedObject(physics);
                so.FindProperty("m_Volume").floatValue = PentamerAssembly.k_Count * pentamerVolume * s0 * s0 * s0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var capsid = root.GetComponent<PolioCapsid>();
            if (capsid == null)
                capsid = root.AddComponent<PolioCapsid>();
            var kinds = new[] { plain }.Concat(capped).ToArray();
            reach = kinds.Select(k => Reach(k, charges.capsidCentre, s0)).ToArray();
            capsid.Configure(kinds, reach);
            PrefabUtility.SaveAsPrefabAsset(root, k_CapsidPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        NewNetworkId(k_CapsidPath);
        float Angstroms(float r) => r / s0 / MoleculeToyGeometry.k_UnitsPerAngstrom;
        return $"capsid {k_CapsidPath}: a sphere collider {Angstroms(radius):0} Å in radius as built, made just round its pentamers when it is " +
            $"(plain {Angstroms(reach.FirstOrDefault()):0} Å, capped {(reach.Length > 1 ? Angstroms(reach.Skip(1).Min()) : 0f):0} to {(reach.Length > 1 ? Angstroms(reach.Skip(1).Max()) : 0f):0} Å)";
    }

    // How far a pentamer prefab's drawn parts reach from the capsid's centre, in the capsid's units (its pentamers at s0).
    internal static float Reach(GameObject prefab, Vector3 capsidCentre, float s0)
    {
        float reach = 0f;
        var root = prefab.transform;
        foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeSelf || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;
            var m = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            foreach (var v in filter.sharedMesh.vertices)
                reach = Mathf.Max(reach, (m.MultiplyPoint3x4(v) - capsidCentre).magnitude * s0);
        }
        return reach;
    }

    // A prefab saved from another's contents keeps the other's network id until it is worked out again: give it its own.
    internal static void NewNetworkId(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null || !prefab.TryGetComponent(out NetworkObject networkObject))
            return;
        typeof(NetworkObject).GetMethod("OnValidate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            ?.Invoke(networkObject, null);
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssetIfDirty(prefab);
    }

    // Capped pentamers from earlier builds that had more of them (cap 11 and 12, when two patterns were built twice):
    // taken out of the network prefab lists, and their prefabs and meshes deleted.
    static string RemoveStaleCaps()
    {
        var number = new System.Text.RegularExpressions.Regex(@"cap (\d+)[_ ]");
        var paths = AssetDatabase.FindAssets("", new[] { k_PieceFolder }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => number.Match(System.IO.Path.GetFileName(p)) is { Success: true } m && int.Parse(m.Groups[1].Value) > k_CapCount)
            .Distinct().ToList();
        if (paths.Count == 0)
            return "";
        var prefabs = paths.Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null).ToList();
        foreach (var guid in AssetDatabase.FindAssets("t:NetworkPrefabsList"))
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(guid));
            if (list == null)
                continue;
            foreach (var entry in list.PrefabList.Where(e => prefabs.Contains(e.Prefab)).ToList())
                list.Remove(entry);
            EditorUtility.SetDirty(list);
        }
        foreach (var path in paths)
            AssetDatabase.DeleteAsset(path);
        return $"Removed {paths.Count} assets of capped pentamers past {k_CapCount}. ";
    }

    // The capped pentamers and the capsid go into every network prefab list the pentamer's toy is in.
    internal static string Register(GameObject plain, List<GameObject> prefabs)
    {
        int lists = 0, added = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:NetworkPrefabsList"))
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(AssetDatabase.GUIDToAssetPath(guid));
            if (list == null || !list.PrefabList.Any(p => p.Prefab == plain))
                continue;
            lists++;
            foreach (var prefab in prefabs)
                if (prefab != null && !list.PrefabList.Any(p => p.Prefab == prefab))
                {
                    list.Add(new NetworkPrefab { Prefab = prefab });
                    added++;
                }
            EditorUtility.SetDirty(list);
        }
        var hashes = prefabs.Append(plain).Where(p => p != null).Select(p => new SerializedObject(p.GetComponent<NetworkObject>()).FindProperty("GlobalObjectIdHash").uintValue).ToList();
        return $"network prefabs: {added} added to {lists} lists; {hashes.Distinct().Count()} distinct network ids for {hashes.Count} prefabs";
    }

    // The tubes' material: URP Lit, a light gold until its loop gives it a colour, its pulse (an emission map run along
    // the tubes, see PentamerTubes) dark until then.
    internal static Material TubeMaterial()
    {
        var pulse = AssetDatabase.LoadAssetAtPath<Texture2D>(k_PulsePath);
        if (pulse == null)
        {
            pulse = CapTubes.Pulse();
            AssetDatabase.CreateAsset(pulse, k_PulsePath);
        }
        else
        {
            var made = CapTubes.Pulse();
            EditorUtility.CopySerialized(made, pulse);
            pulse.name = "Tube pulse";
            Object.DestroyImmediate(made);
            EditorUtility.SetDirty(pulse);
        }
        var lit = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Tube" };
        lit.SetColor("_BaseColor", new Color(0.95f, 0.82f, 0.45f, 1f));
        var material = SaveMaterial(lit, k_TubeMaterialPath);
        material.SetTexture("_EmissionMap", pulse);
        // Not quite black: URP turns emission off in a material whose emission colour is black, and each tube's own
        // emission colour (set once its capsid closes, see PentamerTubes) would then never show. This faint, unseen.
        material.SetColor("_EmissionColor", new Color(0.01f, 0.01f, 0.01f, 1f));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// The magnets' places: in this model a wall's two holes don't meet their partners face to face in the intact
    /// capsid (each lands 15 Å beside it), so magnets right in the holes would pull a pair off its place, sliding it
    /// along the wall. As in the inch model's pegs, each wall's + and − are put at matching places either side of the
    /// capsid's 2-fold axis through that wall (about 7.5 Å from each hole), so that in the intact capsid every +
    /// sits on a −, and a pentamer turned over puts like on like. <paramref name="moved"/>: the most any moved (Å).
    /// </summary>
    static Vector3[] Matched(Vector3[] holes, int[] signs, int[] walls, Vector3[] normals, Vector3 centre, Vector3 axis, out float moved)
    {
        var positions = (Vector3[])holes.Clone();
        moved = 0f;
        for (int w = 0; w < normals.Length; w++)
        {
            int plus = -1, minus = -1;
            for (int i = 0; i < holes.Length; i++)
            {
                if (walls[i] != w)
                    continue;
                if (signs[i] > 0)
                    plus = i;
                else
                    minus = i;
            }
            if (plus < 0 || minus < 0)
                continue;
            // In the wall's plane: along the 2-fold axis, and across it (the 2-fold turns across into minus across).
            var n = normals[w];
            var twoFold = Vector3.ProjectOnPlane(axis, n).normalized;
            var across = Vector3.Cross(n, twoFold);
            Vector3 p = holes[plus] - centre, m = holes[minus] - centre;
            float along = (Vector3.Dot(p, twoFold) + Vector3.Dot(m, twoFold)) / 2f;
            float side = (Vector3.Dot(p, across) - Vector3.Dot(m, across)) / 2f;
            positions[plus] = centre + twoFold * along + across * side + n * Vector3.Dot(p, n);
            positions[minus] = centre + twoFold * along - across * side + n * Vector3.Dot(m, n);
            moved = Mathf.Max(moved, (positions[plus] - holes[plus]).magnitude, (positions[minus] - holes[minus]).magnitude);
        }
        moved /= MoleculeToyGeometry.k_UnitsPerAngstrom;
        return positions;
    }

    internal static Material SaveMaterial(Material material, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.CopyPropertiesFromMaterial(material);
            existing.shader = material.shader;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }


    /// <summary>
    /// The pentamer made twice as thick toward the capsid's centre: its flat inner face is moved straight toward the
    /// centre by the height of its rim walls (their inner edge to their outer edge), so the walls are twice as tall.
    /// The walls are planes through the capsid's centre, so moving their inner edges straight toward it keeps them in
    /// their planes, at the same angle, still meshing with the other pentamers; the inner face stays flat. Twelve close
    /// into a capsid whose hollow is too small to hold a pentamer, so none is trapped inside an almost closed capsid.
    /// Works on the model's mesh (ångströms, Unity's coordinates); returns what it did.
    /// </summary>
    static string Thicken(Vector3[] vertices, Vector3[] wallNormals, Vector3 centre, Vector3 axis)
    {
        float Height(Vector3 v) => Vector3.Dot(v - centre, axis);
        float inner = vertices.Min(Height);
        float wallLow = float.MaxValue, wallHigh = float.MinValue;
        foreach (var v in vertices)
        {
            if (!wallNormals.Any(n => Mathf.Abs(Vector3.Dot(v - centre, n)) < 0.05f))
                continue;
            float h = Height(v);
            wallLow = Mathf.Min(wallLow, h);
            wallHigh = Mathf.Max(wallHigh, h);
        }
        float walls = wallHigh - wallLow;
        float wanted = inner - walls;
        float factor = wanted / inner;
        int moved = 0;
        for (int i = 0; i < vertices.Length; i++)
        {
            if (Height(vertices[i]) > inner + k_InnerFaceBand)
                continue;
            vertices[i] = centre + (vertices[i] - centre) * factor;
            moved++;
        }
        return $"inner face moved from {inner:0.0} to {wanted:0.0} Å from the capsid's centre ({moved} vertices), its rim walls from {walls:0.0} to {2f * walls:0.0} Å tall";
    }

    // The inner face: the vertices no more than this (Å) above the pentamer's lowest point (the next are 5 Å above).
    const float k_InnerFaceBand = 0.5f;

    // How wide the keel is against the inner face (see Keel).
    const float k_KeelWidth = 0.15f;

    /// <summary>
    /// The keel: a post down the pentamer's middle from its inner face as it was before it was thickened to its
    /// thickened inner face, a fraction as wide. A pentamer collides as its convex hull before it was thickened, and
    /// its keel: as deep as the thickened pentamer, so none fits in the capsid's hollow, but well away from its walls,
    /// so two pentamers coming together a little turned don't strike each other with their deep inner parts (colliding
    /// with walls that deep, they bounced apart before their magnets could bring them into place). The drawn pentamer
    /// keeps its full walls. Points in the imported model's coordinates.
    /// </summary>
    static Vector3[] Keel(Vector3[] unthickened, Vector3[] thickened, Vector3 centre, Vector3 axis)
    {
        float Height(Vector3 v) => Vector3.Dot(v - centre, axis);
        float inner = thickened.Min(Height), innerBefore = unthickened.Min(Height);
        var bottom = thickened.Where(v => Height(v) <= inner + k_InnerFaceBand).Select(v =>
        {
            var onAxis = centre + axis * Height(v);
            return onAxis + (v - onAxis) * k_KeelWidth;
        }).ToArray();
        // Up to a little above the inner face before thickening, so it meets the pentamer's own collider.
        var top = bottom.Select(v => centre + (v - centre) * ((innerBefore + 2f) / inner));
        return bottom.Concat(top).ToArray();
    }

    // A convex collider's mesh from these points (the toy's frame): their farthest in many directions, a little
    // nearer its middle.
    internal static Mesh ColliderMesh(string name, Vector3[] points, Vector3 middle, float shrink = k_ColliderShrink)
    {
        var support = SupportPoints(points);
        var mesh = new Mesh { name = name };
        mesh.vertices = support.Select(v => middle + (v - middle) * shrink).ToArray();
        mesh.triangles = Enumerable.Range(1, support.Count - 2).SelectMany(i => new[] { 0, i, i + 1 }).ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    // How far (Å) above the magnets' holes the capped pentamers are cut.

    /// <summary>
    /// The part of a mesh within this distance of a centre: triangles wholly inside kept, those across the sphere cut
    /// along it (the new corners where their edges cross it, shared by the triangles on each side of an edge).
    /// </summary>
    internal static void ClipToSphere(Vector3[] vertices, Vector3[] normals, int[] triangles, Vector3 centre, float radius,
        List<Vector3> outVertices, List<Vector3> outNormals, List<int> outTriangles)
    {
        var kept = new Dictionary<int, int>();
        var crossing = new Dictionary<(int, int), int>();
        bool Inside(int i) => (vertices[i] - centre).sqrMagnitude <= radius * radius;
        int Keep(int i)
        {
            if (!kept.TryGetValue(i, out int o))
            {
                o = outVertices.Count;
                kept[i] = o;
                outVertices.Add(vertices[i]);
                outNormals.Add(normals[i]);
            }
            return o;
        }
        int Cross(int inside, int outside)
        {
            if (crossing.TryGetValue((inside, outside), out int o))
                return o;
            Vector3 p = vertices[inside] - centre, d = vertices[outside] - vertices[inside];
            float a = d.sqrMagnitude, b = 2f * Vector3.Dot(p, d), c = p.sqrMagnitude - radius * radius;
            float t = Mathf.Clamp01((-b + Mathf.Sqrt(Mathf.Max(0f, b * b - 4f * a * c))) / (2f * a));
            o = outVertices.Count;
            crossing[(inside, outside)] = o;
            outVertices.Add(vertices[inside] + d * t);
            outNormals.Add(Vector3.Lerp(normals[inside], normals[outside], t).normalized);
            return o;
        }
        var polygon = new List<int>(4);
        for (int t = 0; t < triangles.Length; t += 3)
        {
            int[] tri = { triangles[t], triangles[t + 1], triangles[t + 2] };
            bool[] inside = { Inside(tri[0]), Inside(tri[1]), Inside(tri[2]) };
            if (!inside[0] && !inside[1] && !inside[2])
                continue;
            polygon.Clear();
            for (int k = 0; k < 3; k++)
            {
                int here = tri[k], next = tri[(k + 1) % 3];
                bool hereIn = inside[k], nextIn = inside[(k + 1) % 3];
                if (hereIn)
                    polygon.Add(Keep(here));
                if (hereIn != nextIn)
                    polygon.Add(hereIn ? Cross(here, next) : Cross(next, here));
            }
            for (int k = 1; k + 1 < polygon.Count; k++)
                outTriangles.AddRange(new[] { polygon[0], polygon[k], polygon[k + 1] });
        }
    }

    // The points of a shape farthest out in each of 800 directions spread evenly round: its convex hull's corners, near
    // enough, in far fewer points than its mesh (for a convex collider).
    internal static List<Vector3> SupportPoints(Vector3[] points)
    {
        const int directions = 800;
        var chosen = new HashSet<int>();
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int i = 0; i < directions; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / directions, r = Mathf.Sqrt(1f - y * y);
            var d = new Vector3(Mathf.Cos(golden * i) * r, y, Mathf.Sin(golden * i) * r);
            int best = 0;
            float most = float.MinValue;
            for (int j = 0; j < points.Length; j++)
            {
                float s = Vector3.Dot(points[j], d);
                if (s > most)
                {
                    most = s;
                    best = j;
                }
            }
            chosen.Add(best);
        }
        return chosen.Select(i => points[i]).ToList();
    }

    // The volume a closed surface encloses (sum of its triangles' signed tetrahedra from the origin).
    internal static float SignedVolume(Vector3[] vertices, int[] triangles)
    {
        double volume = 0;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var a = vertices[triangles[i]];
            var b = vertices[triangles[i + 1]];
            var c = vertices[triangles[i + 2]];
            volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
        }
        return (float)volume;
    }


    // Saves a mesh, keeping the asset (and so its references) if there is one already.
    internal static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    /// <summary>
    /// The magnets' places: in this model a wall's two holes don't meet their partners face to face in the intact
    /// capsid (each lands 15 Å beside it), so magnets right in the holes would pull a pair off its place, sliding it
    /// along the wall. As in the inch model's pegs, each wall's + and − are put at matching places either side of the
    /// capsid's 2-fold axis through that wall (about 7.5 Å from each hole), so that in the intact capsid every +
    /// sits on a −, and a pentamer turned over puts like on like. <paramref name="moved"/>: the most any moved (Å).
    /// </summary>

    // A cylinder 1 across and 1 long, from its base at the origin up the y axis, capped at both ends (16 sides, 64
    // triangles): light enough for 10 on each of a few dozen pentamers.
    internal static Mesh PegMesh()
    {
        const int sides = 16;
        var vertices = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();
        // The side: its own vertices, with normals straight out, so it looks round.
        for (int i = 0; i <= sides; i++)
        {
            float angle = 2f * Mathf.PI * i / sides;
            var out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            vertices.Add(out_ * 0.5f);
            vertices.Add(out_ * 0.5f + Vector3.up);
            normals.Add(out_);
            normals.Add(out_);
        }
        for (int i = 0; i < sides; i++)
        {
            int a = 2 * i, b = a + 1, c = a + 2, d = a + 3;
            // Unity's front faces wind clockwise as seen from outside.
            triangles.AddRange(new[] { a, b, c, c, b, d });
        }
        // The caps: flat, with their own vertices.
        void Cap(float y, Vector3 normal)
        {
            int centre = vertices.Count;
            vertices.Add(new Vector3(0f, y, 0f));
            normals.Add(normal);
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * 0.5f, y, Mathf.Sin(angle) * 0.5f));
                normals.Add(normal);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = centre + 1 + i, b = centre + 1 + (i + 1) % sides;
                if (normal.y > 0f)
                    triangles.AddRange(new[] { centre, b, a });
                else
                    triangles.AddRange(new[] { centre, a, b });
            }
        }
        Cap(1f, Vector3.up);
        Cap(0f, Vector3.down);

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(k_PegPath);
        var mesh = existing != null ? existing : new Mesh { name = "Charge Peg" };
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        if (existing != null)
            EditorUtility.SetDirty(existing);
        else
            AssetDatabase.CreateAsset(mesh, k_PegPath);
        return mesh;
    }
}
