using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Makes the containers' Antibody action, their 3D movie (see <see cref="TunnelMovie"/>):
/// the capsids' binding sites (<see cref="CapsidSites"/>) on the symmetry axes found from each capsid's own surface
/// (2-folds for TBSV, 5-folds for poliovirus, 3-folds for Zika) and on SARS-CoV-2's spikes; the antibody's Fab tips
/// (<see cref="AntibodyBinder"/>) found from its chains; the movie's menu (<see cref="TunnelMoviePanel"/>, from the
/// TS Menu's rows and the browser's keyboard, with a bar along its top to carry it by); and then the containers again,
/// which carry the movie (Tunnel > Containers > Build Containers).
/// It also makes the Ligand binding movie's parts (see <see cref="BuildLigandBinding"/>): EGFR's capture sphere (on its
/// pocket's mouth) and its ligand's bound pose, from the crystal structure 9S3X, and the ligand's binder; and the New
/// movie menu (<see cref="TunnelNewMoviePanel"/>) that the movie menu opens.
/// Runs from Tunnel > Movie > Build 3D Movie (everything) or Tunnel > Movie > Build Ligand Binding (EGFR, its ligand
/// and the menu only).
/// </summary>
static class MovieBuilder
{
    const string k_Folder = "Assets/Tunnel/Movie";
    const string k_PanelPath = k_Folder + "/Movie_Panel.prefab";
    const string k_NewMoviePath = k_Folder + "/NewMovie_Panel.prefab";
    static string k_AntibodyPath => MoleculeLibraryBuilder.ToyPath("IGG"); // in Assets/Molecules/proteins
    const string k_SegmentPath = "Assets/Tunnel/TG_TunnelSegment.prefab";
    const string k_BrowserPath = "Assets/Tunnel/BrowserPanel.prefab";

    // The capsids and the symmetry axes their sites stand on: 2 = 2-folds, 3 = 3-folds, 5 = 5-folds.
    static readonly (string name, int fold)[] k_Capsids = { ("TBSV", 2), ("2PLV", 5), ("Zika", 3) };

    const float k_UnitsPerAngstrom = 0.2f / 167f; // as the molecule library
    const float k_SiteDiameterFraction = 0.1f;   // of the capsid's diameter

    const float k_CanvasScale = 0.0004f;                   // meters per canvas unit, as the palette
    const float k_MenuScale = k_CanvasScale * 0.8f;        // the movie menu and the movies' own menus: 0.8 of that
    static readonly Vector2 k_CanvasSize = new(620f, 700f);  // 20 x 22 cm with every row out (it shows only the rows used)
    const string k_TrianglePath = k_Folder + "/PlayTriangle.png";
    static readonly Vector2 k_NewMovieCanvasSize = new(1200f, 1000f); // 48 x 40 cm, two columns

    // The bar along the menu's top that hands take it by (meters): its size, and the room it takes above the canvas.
    internal static readonly Vector3 k_BarSize = new(0.16f, 0.018f, 0.01f);
    internal const float k_BarSpace = 0.035f;

    [MenuItem("Tunnel/Movie/Build 3D Movie")]
    public static string Build() => BuilderScratchScene.Run(BuildAll);

    [MenuItem("Tunnel/Movie/Build Movie Menus")]
    public static string BuildMenus() => BuilderScratchScene.Run(() =>
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel", "Movie");
        string log = $"[Movie] {BuildNewMoviePanel()}; {BuildPanel()}";
        AssetDatabase.SaveAssets();
        Debug.Log(log);
        return log;
    });

    [MenuItem("Tunnel/Movie/Build Movie Panel")]
    public static string BuildMoviePanel() => BuilderScratchScene.Run(() =>
    {
        string log = $"[Movie] {BuildPanel()}";
        AssetDatabase.SaveAssets();
        Debug.Log(log);
        return log;
    });

    [MenuItem("Tunnel/Movie/Build Ligand Binding")]
    public static string BuildLigandMovie() => BuilderScratchScene.Run(() =>
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel", "Movie");
        string log = $"[Movie] {BuildLigandBinding(SiteMaterial())}; {BuildNewMoviePanel()}; {BuildPanel()}";
        AssetDatabase.SaveAssets();
        Debug.Log(log);
        return log;
    });

    static string BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel", "Movie");
        var log = new StringBuilder("[Movie] ");
        var siteMaterial = SiteMaterial();
        var antibody = AssetDatabase.LoadAssetAtPath<GameObject>(k_AntibodyPath);
        foreach (var (name, fold) in k_Capsids)
            log.Append(BuildCapsid(name, fold, antibody, siteMaterial)).Append("; ");
        log.Append(BuildVirion(antibody, siteMaterial)).Append("; ");
        log.Append(BuildAntibody()).Append("; ");
        log.Append(BuildLigandBinding(siteMaterial)).Append("; ");
        log.Append(BuildNewMoviePanel()).Append("; ");
        log.Append(BuildPanel()).Append("; ");
        AssetDatabase.SaveAssets();
        log.Append(ContainerBuilder.Build());
        Debug.Log(log.ToString());
        return log.ToString();
    }

    // Shown sites: see-through yellow.
    static Material SiteMaterial()
    {
        string path = $"{k_Folder}/BindingSite.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "BindingSite" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", new Color(1f, 0.85f, 0.15f, 0.45f));
        material.SetFloat("_Surface", 1f); // transparent
        material.SetFloat("_Blend", 0f);   // alpha
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    static List<Vector3> Vertices(GameObject prefab, IEnumerable<MeshFilter> filters = null)
    {
        var points = new List<Vector3>();
        foreach (var filter in filters ?? prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            foreach (var v in filter.sharedMesh.vertices)
                points.Add(m.MultiplyPoint3x4(v));
        }
        return points;
    }

    #region Capsids

    static string BuildCapsid(string name, int fold, GameObject antibody, Material siteMaterial)
    {
        string path = MoleculeLibraryBuilder.ToyPath(name);
        var prefab = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
        if (prefab == null)
            return $"{name}: no toy";
        var points = Vertices(prefab);
        float radius = points.Max(p => p.magnitude);
        var symmetry = new Symmetry(points, 1f * k_UnitsPerAngstrom);
        var fiveFolds = symmetry.FiveFolds(out string fit);
        var axes = fold switch
        {
            5 => fiveFolds,
            3 => Symmetry.ThreeFolds(fiveFolds),
            _ => Symmetry.TwoFolds(fiveFolds),
        };

        // Each site's base: the outermost surface within the site's footprint around the axis.
        float footprint = radius * k_SiteDiameterFraction; // the site's radius
        var bases = axes.Select(axis =>
        {
            float best = 0f;
            foreach (var p in points)
            {
                float along = Vector3.Dot(p, axis);
                if (along > 0f && (p - axis * along).sqrMagnitude <= footprint * footprint && along > best)
                    best = along;
            }
            return best > 0f ? best : radius;
        }).ToArray();
        float check = symmetry.Score(axes[0], 360f / fold);

        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var sites = root.GetComponent<CapsidSites>() ?? root.AddComponent<CapsidSites>();
            sites.Configure($"{fold}-fold", axes.ToArray(), bases, radius, antibody, siteMaterial);
            EditorUtility.SetDirty(sites);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return $"{name}: {axes.Count} {fold}-fold sites ({fit}; {fold}-fold match {check:P0}), outer radius {radius / k_UnitsPerAngstrom:0} Å, " +
            $"site bases {bases.Min() / k_UnitsPerAngstrom:0}-{bases.Max() / k_UnitsPerAngstrom:0} Å";
    }

    static string k_VirionPath => MoleculeLibraryBuilder.ToyPath("SARS"); // in Assets/Molecules/viral capsids

    /// <summary>
    /// SARS-CoV-2's binding sites: its spikes, from the cylinders that enclose them (its "Spike N" colliders, made by
    /// Tunnel > Molecules > Build SARS Toy). An antibody binds at the middle of a spike's outer end.
    /// </summary>
    public static string BuildVirion() => BuildVirion(AssetDatabase.LoadAssetAtPath<GameObject>(k_AntibodyPath), SiteMaterial());

    static string BuildVirion(GameObject antibody, Material siteMaterial)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(k_VirionPath) == null)
            return "SARS: no toy";
        var root = PrefabUtility.LoadPrefabContents(k_VirionPath);
        try
        {
            var holder = root.transform.Find("Collider");
            var spikes = holder == null ? new List<Transform>() : holder.Cast<Transform>()
                .Where(t => t.name.StartsWith("Spike ") && t.GetComponent<MeshCollider>() != null).ToList();
            if (spikes.Count == 0)
                return "SARS: no spike colliders (Tunnel > Molecules > Build SARS Toy first)";
            var toRoot = root.transform.worldToLocalMatrix;
            var points = new Vector3[spikes.Count];
            var axes = new Vector3[spikes.Count];
            var lengths = new float[spikes.Count];
            var diameters = new float[spikes.Count];
            for (int i = 0; i < spikes.Count; i++)
            {
                // Each cylinder runs along its +z from its position, its length its z scale, its diameter its x.
                var spike = spikes[i];
                var start = toRoot.MultiplyPoint3x4(spike.position);
                var end = toRoot.MultiplyPoint3x4(spike.TransformPoint(Vector3.forward));
                axes[i] = (end - start).normalized;
                points[i] = end;
                lengths[i] = (end - start).magnitude;
                diameters[i] = toRoot.MultiplyVector(spike.TransformVector(Vector3.right)).magnitude;
            }
            float radius = points.Max(p => p.magnitude);
            var sites = root.GetComponent<CapsidSites>() ?? root.AddComponent<CapsidSites>();
            sites.ConfigureProtrusions("spikes", "virion", points, axes, lengths, diameters, radius, antibody, siteMaterial);
            EditorUtility.SetDirty(sites);
            PrefabUtility.SaveAsPrefabAsset(root, k_VirionPath);
            return $"SARS: {spikes.Count} spike sites, tips {points.Min(p => p.magnitude) / k_UnitsPerAngstrom:0}-{radius / k_UnitsPerAngstrom:0} Å out";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>
    /// Finds a capsid's icosahedral symmetry from its surface's vertices: how well the surface lands on itself when
    /// turned about a direction (the fraction of vertices that land within about an ångström of another). A 5-fold
    /// axis is searched for over the sphere of directions and refined; a second one 63.4° from it; then the two are
    /// made exactly icosahedral and refined together, and the rest of the axes follow from them.
    /// </summary>
    class Symmetry
    {
        readonly HashSet<long> m_Grid = new();
        readonly List<Vector3> m_Sample = new();
        readonly float m_Cell;
        static readonly float k_Neighbour = Mathf.Rad2Deg * Mathf.Acos(1f / Mathf.Sqrt(5f)); // 63.43°

        public Symmetry(List<Vector3> points, float cell)
        {
            m_Cell = cell;
            foreach (var p in points)
                m_Grid.Add(Key(Cell(p.x), Cell(p.y), Cell(p.z)));
            var random = new System.Random(1);
            for (int i = 0; i < 2500; i++)
                m_Sample.Add(points[random.Next(points.Count)]);
        }

        int Cell(float v) => Mathf.FloorToInt(v / m_Cell);

        static long Key(int x, int y, int z) => ((long)(x + 100000) << 40) | ((long)(y + 100000) << 20) | (long)(z + 100000);

        bool Near(Vector3 p)
        {
            int x = Cell(p.x), y = Cell(p.y), z = Cell(p.z);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                        if (m_Grid.Contains(Key(x + i, y + j, z + k)))
                            return true;
            return false;
        }

        public float Score(Vector3 axis, float angle, int samples = int.MaxValue)
        {
            var turn = Quaternion.AngleAxis(angle, axis);
            int count = Mathf.Min(samples, m_Sample.Count), hits = 0;
            for (int i = 0; i < count; i++)
                if (Near(turn * m_Sample[i]))
                    hits++;
            return hits / (float)count;
        }

        Vector3 Refine(Vector3 axis, float angle, float step)
        {
            float best = Score(axis, angle);
            while (step > 0.02f)
            {
                bool better = false;
                var u = Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.up).normalized;
                var v = Vector3.Cross(axis, u);
                foreach (var direction in new[] { u, -u, v, -v, (u + v).normalized, (u - v).normalized, (v - u).normalized, -(u + v).normalized })
                {
                    var candidate = Quaternion.AngleAxis(step, Vector3.Cross(axis, direction)) * axis;
                    float score = Score(candidate, angle);
                    if (score > best)
                    {
                        best = score;
                        axis = candidate;
                        better = true;
                    }
                }
                if (!better)
                    step *= 0.5f;
            }
            return axis.normalized;
        }

        // Two neighbouring 5-folds made exactly 63.43° apart.
        static (Vector3, Vector3) Exact(Vector3 a, Vector3 b)
        {
            a.Normalize();
            var across = (b - Vector3.Dot(b, a) * a).normalized;
            return (a, Mathf.Cos(k_Neighbour * Mathf.Deg2Rad) * a + Mathf.Sin(k_Neighbour * Mathf.Deg2Rad) * across);
        }

        float FrameScore(Quaternion turn, Vector3 a, Vector3 b) =>
            Score(turn * a, 72f) + Score(turn * b, 72f) + Score(turn * (a + b).normalized, 180f);

        public List<Vector3> FiveFolds(out string fit)
        {
            // A first 5-fold: the best of a few thousand directions (a hemisphere: an axis either way is the same).
            const int directions = 4000;
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            Vector3 first = Vector3.forward;
            float best = -1f;
            for (int i = 0; i < directions; i++)
            {
                float z = 1f - (i + 0.5f) / directions, r = Mathf.Sqrt(1f - z * z);
                var direction = new Vector3(r * Mathf.Cos(golden * i), r * Mathf.Sin(golden * i), z);
                float score = Score(direction, 72f, 600);
                if (score > best)
                {
                    best = score;
                    first = direction;
                }
            }
            first = Refine(first, 72f, 2f);

            // A neighbouring one, round the ring 63.4° from it.
            var side = Vector3.Cross(first, Mathf.Abs(first.x) < 0.9f ? Vector3.right : Vector3.up).normalized;
            var start = Quaternion.AngleAxis(k_Neighbour, side) * first;
            Vector3 second = start;
            best = -1f;
            for (int i = 0; i < 288; i++) // 72° (the rest repeat) in quarter degrees
            {
                var direction = Quaternion.AngleAxis(i * 0.25f, first) * start;
                float score = Score(direction, 72f);
                if (score > best)
                {
                    best = score;
                    second = direction;
                }
            }
            second = Refine(second, 72f, 0.5f);

            // Exactly icosahedral, then turned as a whole to fit best.
            var (a, b) = Exact(first, second);
            var turn = Quaternion.identity;
            float frame = FrameScore(turn, a, b);
            for (float step = 1f; step > 0.02f;)
            {
                bool better = false;
                foreach (var axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    var candidate = Quaternion.AngleAxis(step, axis) * turn;
                    float score = FrameScore(candidate, a, b);
                    if (score > frame)
                    {
                        frame = score;
                        turn = candidate;
                        better = true;
                    }
                }
                if (!better)
                    step *= 0.5f;
            }
            a = turn * a;
            b = turn * b;

            var axes = new List<Vector3> { a, -a };
            for (int k = 0; k < 5; k++)
            {
                var neighbour = Quaternion.AngleAxis(72f * k, a) * b;
                axes.Add(neighbour);
                axes.Add(-neighbour);
            }
            fit = $"5-fold match {Score(a, 72f):P0}";
            return axes;
        }

        static IEnumerable<(int, int)> Neighbours(List<Vector3> fiveFolds)
        {
            for (int i = 0; i < fiveFolds.Count; i++)
                for (int j = i + 1; j < fiveFolds.Count; j++)
                    if (Vector3.Dot(fiveFolds[i], fiveFolds[j]) > 0.4f)
                        yield return (i, j);
        }

        /// <summary>The 30 2-folds: between each pair of neighbouring 5-folds.</summary>
        public static List<Vector3> TwoFolds(List<Vector3> fiveFolds) =>
            Neighbours(fiveFolds).Select(pair => (fiveFolds[pair.Item1] + fiveFolds[pair.Item2]).normalized).ToList();

        /// <summary>The 20 3-folds: in the middle of each triangle of neighbouring 5-folds.</summary>
        public static List<Vector3> ThreeFolds(List<Vector3> fiveFolds)
        {
            var pairs = new HashSet<(int, int)>(Neighbours(fiveFolds));
            var result = new List<Vector3>();
            for (int i = 0; i < fiveFolds.Count; i++)
                for (int j = i + 1; j < fiveFolds.Count; j++)
                    for (int k = j + 1; k < fiveFolds.Count; k++)
                        if (pairs.Contains((i, j)) && pairs.Contains((i, k)) && pairs.Contains((j, k)))
                            result.Add((fiveFolds[i] + fiveFolds[j] + fiveFolds[k]).normalized);
            return result;
        }
    }

    #endregion

    #region Antibody

    /// <summary>
    /// The antibody's two Fab tips. Its chains are two light chains (the smaller meshes) and two heavy chains; the Fc
    /// is the part of the heavy chains farthest from both light chains. Each Fab arm is a light chain with the heavy
    /// chain beside it, its direction out from the antibody's centre through the arm's middle, and its tip the arm's
    /// far end along that direction (where the antigen binding site is).
    /// </summary>
    static string BuildAntibody()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_AntibodyPath);
        if (prefab == null)
            return "antibody: no IGG toy";
        var chains = prefab.GetComponentsInChildren<MeshFilter>(true)
            .Where(f => f.sharedMesh != null)
            .Select(f => Vertices(prefab, new[] { f }))
            .OrderBy(c => c.Count)
            .ToList();
        if (chains.Count < 4)
            return $"antibody: {chains.Count} chains, expected 4";
        Vector3 Centre(IEnumerable<Vector3> points)
        {
            var sum = Vector3.zero;
            int n = 0;
            foreach (var p in points)
            {
                sum += p;
                n++;
            }
            return sum / Mathf.Max(n, 1);
        }

        var light = chains.Take(2).ToList();
        var heavy = chains.Skip(2).SelectMany(c => c).ToList();
        var centre = Centre(chains.SelectMany(c => c));
        var lightCentres = light.Select(Centre).ToList();
        var fc = Centre(heavy.OrderByDescending(p => Mathf.Min((p - lightCentres[0]).magnitude, (p - lightCentres[1]).magnitude)).Take(heavy.Count / 3));

        var tips = new Vector3[2];
        var arms = new Vector3[2];
        var report = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            var own = lightCentres[i];
            var other = lightCentres[1 - i];
            var fab = light[i].Concat(heavy.Where(p => (p - own).magnitude < (p - fc).magnitude && (p - own).magnitude < (p - other).magnitude)).ToList();
            var arm = (Centre(fab) - centre).normalized;
            float end = fab.Max(p => Vector3.Dot(p - centre, arm));
            var top = Centre(fab.Where(p => Vector3.Dot(p - centre, arm) > end - 8f * k_UnitsPerAngstrom));
            tips[i] = top + arm * (end - Vector3.Dot(top - centre, arm));
            arms[i] = arm;
            report.Add($"{(tips[i] - centre).magnitude / k_UnitsPerAngstrom:0} Å out, {Vector3.Angle(arm, fc - centre):0}° from the Fc");
        }

        var root = PrefabUtility.LoadPrefabContents(k_AntibodyPath);
        try
        {
            var binder = root.GetComponent<AntibodyBinder>() ?? root.AddComponent<AntibodyBinder>();
            binder.Configure(tips, arms);
            EditorUtility.SetDirty(binder);
            PrefabUtility.SaveAsPrefabAsset(root, k_AntibodyPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return $"antibody Fab tips: {string.Join(", ", report)}; arms {Vector3.Angle(arms[0], arms[1]):0}° apart";
    }

    #endregion

    #region Ligand binding

    const string k_Protein = "EGFR";
    const string k_Ligand = "EGFR ligand";

    // Both models come from Mol* as GLB files of PDB entry 9S3X (EGFR T790M/L858R with the covalent inhibitor
    // NCL-26007, which Mol* exports with the cysteine it is bonded to): their vertices are in the structure's own
    // coordinates, so the ligand's place on EGFR is where the two meshes already are (each file's node matrix only
    // re-centres it, and the library centres each toy on its own bounds instead).

    // The ligand model's part that is the cysteine its inhibitor bonds to (the first of 9S3X-ligand.glb's two meshes;
    // the second is the inhibitor, NCL-26007), and what it is called.
    const int k_BondedResiduePart = 0;
    const string k_BondedResidue = "Cys775";

    // Light blue: an EGFR with its ligand bound.
    static readonly Color k_BoundBlue = new(0.55f, 0.82f, 1f);

    // EGFR's body collider: this many convex pieces of its surface (a single convex shape fills the cleft the ligand
    // binds in, so its pocket would lie 19 Å inside it and no free ligand could reach a 10 Å capture sphere), leaving
    // out the surface within this distance of where the ligand sits (Å), so its pocket stays open.
    const int k_BodyPieces = 8;
    const float k_PocketOpening = 14f;

    /// <summary>
    /// The Ligand binding movie's parts. EGFR's toy gets one binding site, its ligand's pocket: the pose a bound ligand
    /// takes, which is the ligand toy placed as in the crystal structure, and a capture sphere centred on that bound
    /// ligand (the middle of its mesh). Both models' meshes (egfr.glb and 9S3X-ligand.glb, from Mol*) are in the
    /// structure's coordinates, and each is mapped into its toy as the molecule library did (see
    /// <see cref="MoleculeLibraryBuilder.ModelToToy"/>), so the pose is one toy's frame in the other's. Its body
    /// collider follows its surface and leaves the pocket open (see <see cref="BuildOpenPocketBody"/>). The ligand's toy
    /// gets a binder with no Fab arms (it glides straight into its pose).
    /// </summary>
    static string BuildLigandBinding(Material siteMaterial)
    {
        string proteinFolder = MoleculeLibraryBuilder.FolderOf(k_Protein);
        string ligandFolder = MoleculeLibraryBuilder.FolderOf(k_Ligand);
        string proteinPath = MoleculeLibraryBuilder.ToyPath(k_Protein);
        if (proteinPath == null || ligandFolder == null)
            return "ligand binding: no EGFR toy or EGFR ligand folder (Tunnel > Molecules > Update Molecule Library)";
        if (!MoleculeLibraryBuilder.ModelToToy(ligandFolder, out _, out string ligandModel))
            return "ligand binding: no ligand model";
        if (!ligandModel.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase) && !ligandModel.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase))
            return $"ligand binding: {ligandModel} is not a GLB from Mol* (only those keep the structure's coordinates)";

        // The free ligand is the inhibitor alone: its toy is made again without the cysteine it is bonded to in the
        // crystal, which goes on EGFR instead, shown only while a ligand sits bound.
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ligandModel);
        var parts = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToList();
        var residue = parts.Count > 1 ? parts.FirstOrDefault(f => f.transform.GetSiblingIndex() == k_BondedResiduePart) : null;
        bool Inhibitor(MeshFilter f) => f != residue;
        var ligandPrefab = MoleculeLibraryBuilder.RebuildToy(ligandFolder, "ligands", Inhibitor);
        if (ligandPrefab == null)
            return "ligand binding: couldn't make the ligand's toy";
        string ligandPath = AssetDatabase.GetAssetPath(ligandPrefab);
        // Its volume (its weight) was just recorded on the asset: written to disk now, or loading its contents below
        // reads the file as the template left it (2PLV's volume, 20,000 times the ligand's).
        AssetDatabase.SaveAssetIfDirty(ligandPrefab);
        if (!MoleculeLibraryBuilder.ModelToToy(proteinFolder, out var proteinMeshToToy, out _)
            || !MoleculeLibraryBuilder.ModelToToy(ligandFolder, out var ligandMeshToToy, out _, Inhibitor))
            return "ligand binding: no EGFR or ligand model";

        // A point of the structure goes into each model's meshes the same way (Unity's glTF import mirrors x), so the
        // ligand toy's frame in the protein toy's is one mapping after the other's inverse.
        var pose = proteinMeshToToy * ligandMeshToToy.inverse;
        var poseScale = pose.lossyScale;
        if (Mathf.Abs(poseScale.x - 1f) > 1e-3f || Mathf.Abs(poseScale.y - 1f) > 1e-3f || Mathf.Abs(poseScale.z - 1f) > 1e-3f)
            return $"ligand binding: the two toys aren't at one scale ({poseScale})";
        // The capture sphere is centred on the bound ligand: its toy's origin is the middle of its mesh.
        var captureCentre = pose.GetPosition();

        var protein = PrefabUtility.LoadPrefabContents(proteinPath);
        float radius;
        string body;
        string bonded = "";
        GameObject shown;
        try
        {
            radius = Vertices(protein).Max(p => p.magnitude);
            body = BuildOpenPocketBody(protein, proteinPath, captureCentre);
            shown = residue != null ? BuildBondedResidue(protein, residue, proteinMeshToToy, out bonded) : null;
            PrefabUtility.SaveAsPrefabAsset(protein, proteinPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(protein);
        }

        // The capture sphere goes on the pocket's mouth, which a free ligand can reach (the pocket is at the end of a
        // narrow channel); found with the body just made.
        string mouthReport = FindPocketMouth(proteinPath, captureCentre, out var mouth, out var way);

        protein = PrefabUtility.LoadPrefabContents(proteinPath);
        try
        {
            shown = protein.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == $"Bound {k_BondedResidue}")?.gameObject;
            var sites = protein.GetComponent<CapsidSites>() ?? protein.AddComponent<CapsidSites>();
            sites.ConfigurePocket(mouth, way, pose.GetPosition(), pose.rotation, radius, ligandPrefab, siteMaterial, k_BoundBlue,
                k_UnitsPerAngstrom, shown);
            EditorUtility.SetDirty(sites);
            PrefabUtility.SaveAsPrefabAsset(protein, proteinPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(protein);
        }

        var ligand = PrefabUtility.LoadPrefabContents(ligandPath);
        float ligandVolume;
        try
        {
            var binder = ligand.GetComponent<AntibodyBinder>() ?? ligand.AddComponent<AntibodyBinder>();
            binder.Configure(new Vector3[0], new Vector3[0]);
            EditorUtility.SetDirty(binder);
            PrefabUtility.SaveAsPrefabAsset(ligand, ligandPath);
            ligandVolume = ligand.GetComponent<MoleculeGravity>().volume;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(ligand);
        }

        var offset = pose.GetPosition() / k_UnitsPerAngstrom;
        return $"ligand binding: the free ligand is the inhibitor alone ({SpawnNozzle.Triangles(ligandPrefab):N0} triangles, {ligandVolume / Mathf.Pow(k_UnitsPerAngstrom, 3):N0} Å³); {body}; {bonded}; " +
            $"the bound ligand at ({offset.x:0.00}, {offset.y:0.00}, {offset.z:0.00}) Å in EGFR's toy, " +
            $"{offset.magnitude:0.0} Å from its centre, turned {Quaternion.Angle(Quaternion.identity, pose.rotation):0.00}°; {mouthReport}";
    }

    // The mouth: where the channel from the pocket opens wide enough for a free ligand (this far from the body, Å).
    const float k_MouthOpening = 9f;

    /// <summary>
    /// Where a protein's pocket opens on its surface (its toy's coordinates), and the way out of the pocket through it.
    /// From the pocket's centre it looks along 3,000 directions at how far the body (its colliders, in this scratch
    /// scene) is from each point along the way, out past the protein: the way out is the direction whose narrowest
    /// point is widest before it opens out, and the mouth is the point on it from which the body stays at least
    /// <see cref="k_MouthOpening"/> Å away all the way out (a free ligand fits there). EGFR's pocket lies at the end of a
    /// channel about 10 Å across, which a free ligand, 9 by 12 by 18 Å, almost never finds its way down by itself:
    /// its centre is 20 Å below the mouth.
    /// </summary>
    static string FindPocketMouth(string proteinPath, Vector3 pocket, out Vector3 mouth, out Vector3 way)
    {
        mouth = pocket;
        way = pocket.sqrMagnitude > 1e-12f ? pocket.normalized : Vector3.up;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(proteinPath));
        try
        {
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;
            Physics.SyncTransforms();
            var bodies = instance.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && c.enabled).ToArray();
            if (bodies.Length == 0)
                return "no body to find the pocket's mouth from (capture sphere on the pocket)";
            float Gap(Vector3 p) => bodies.Min(b => (b.ClosestPoint(p) - p).magnitude) / k_UnitsPerAngstrom;
            float reach = Vertices(instance).Max(p => p.magnitude) / k_UnitsPerAngstrom + 20f;
            int steps = Mathf.CeilToInt(reach);
            var random = new System.Random(7); // the same every time
            float bestClear = -1f;
            int bestMouth = steps;
            for (int found = 0, tried = 0; found < 3000 && tried < 20000; tried++)
            {
                var d = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f);
                if (d.sqrMagnitude > 1f || d.sqrMagnitude < 0.01f)
                    continue;
                found++;
                d.Normalize();
                var gaps = new float[steps];
                for (int t = 0; t < steps; t++)
                    gaps[t] = Gap(pocket + d * t * k_UnitsPerAngstrom);
                // From the far end back: the mouth is where it stays open all the way out.
                int at = steps - 1;
                for (int t = steps - 1; t >= 0 && gaps[t] >= k_MouthOpening; t--)
                    at = t;
                float clear = float.MaxValue;
                for (int t = 0; t < at; t++)
                    clear = Mathf.Min(clear, gaps[t]);
                if (at == 0)
                    clear = gaps[0];
                if (clear > bestClear + 0.05f || (Mathf.Abs(clear - bestClear) <= 0.05f && at < bestMouth))
                {
                    bestClear = clear;
                    bestMouth = at;
                    way = d;
                }
            }
            mouth = pocket + way * bestMouth * k_UnitsPerAngstrom;
            float fromCentre = mouth.magnitude / k_UnitsPerAngstrom;
            return $"its pocket's mouth {bestMouth} Å out from the pocket along a channel {2f * bestClear:0} Å across, {fromCentre:0} Å from the protein's centre: the capture sphere is centred there";
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    /// <summary>
    /// The residue the ligand is bonded to (Cys775), in its atoms' colours, as a hidden part of the protein's toy
    /// ("Bound Cys775", not tinted with it), placed as in the crystal: shown only while a ligand sits bound. Its meshes
    /// and materials go in the protein's meshes asset. No collider: it lies inside the protein.
    /// </summary>
    static GameObject BuildBondedResidue(GameObject protein, MeshFilter residue, Matrix4x4 proteinMeshToToy, out string report)
    {
        foreach (Transform child in protein.transform.Cast<Transform>().ToList())
            if (child.name.StartsWith("Bound Cys"))
                Object.DestroyImmediate(child.gameObject);
        string meshPath = AssetDatabase.GetAssetPath(protein.GetComponentsInChildren<MeshFilter>(true)
            .First(f => f.sharedMesh != null && f.transform.IsChildOf(protein.transform.GetChild(0))).sharedMesh);
        foreach (var old in AssetDatabase.LoadAllAssetsAtPath(meshPath).Where(o => o != null && o.name.StartsWith(k_BondedResidue + "_")).ToList())
            Object.DestroyImmediate(old, true);

        // Its mesh is in the structure's coordinates, as EGFR's own mesh is: the same mapping takes it into EGFR's toy.
        var parts = MoleculeLibraryBuilder.ColouredParts(new List<MeshFilter> { residue }, f => proteinMeshToToy, k_BondedResidue);
        var holder = new GameObject($"Bound {k_BondedResidue}");
        holder.transform.SetParent(protein.transform, false);
        holder.layer = protein.transform.GetChild(0).gameObject.layer;
        int triangles = 0;
        foreach (var (mesh, material) in parts)
        {
            AssetDatabase.AddObjectToAsset(mesh, meshPath);
            AssetDatabase.AddObjectToAsset(material, meshPath);
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = holder.layer;
            part.transform.SetParent(holder.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            triangles += mesh.triangles.Length / 3;
        }
        holder.SetActive(false);
        report = $"{k_BondedResidue} ({triangles:N0} triangles, {parts.Count} colours) shown on EGFR only while a ligand is bound";
        return holder;
    }

    /// <summary>
    /// Gives a protein a body collider that follows its surface and leaves its ligand's pocket open: its surface split
    /// into <see cref="k_BodyPieces"/> patches (k-means on its vertices, the same every time), each patch's convex hull a
    /// collider, without the surface within <see cref="k_PocketOpening"/> Å of the pocket. Replaces the one convex
    /// shape the molecule library gave it; the pieces' meshes go in its meshes asset.
    /// </summary>
    static string BuildOpenPocketBody(GameObject protein, string proteinPath, Vector3 pocket)
    {
        var holder = protein.transform.Find("Collider");
        var surface = protein.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.transform.IsChildOf(protein.transform.GetChild(0))).ToList();
        if (holder == null || surface.Count == 0)
            return "no collider holder or surface";
        var toRoot = protein.transform.worldToLocalMatrix;
        var points = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var filter in surface)
        {
            var m = toRoot * filter.transform.localToWorldMatrix;
            int start = points.Count;
            points.AddRange(filter.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)));
            triangles.AddRange(filter.sharedMesh.triangles.Select(t => t + start));
        }

        // k-means, seeded by farthest points from the centre outward, so it comes out the same every time.
        var centres = new List<Vector3> { points.OrderByDescending(p => p.sqrMagnitude).First() };
        while (centres.Count < k_BodyPieces)
            centres.Add(points.OrderByDescending(p => centres.Min(c => (p - c).sqrMagnitude)).First());
        var patch = new int[points.Count];
        for (int round = 0; round < 30; round++)
        {
            for (int i = 0; i < points.Count; i++)
            {
                float nearest = float.MaxValue;
                for (int c = 0; c < centres.Count; c++)
                {
                    float d = (points[i] - centres[c]).sqrMagnitude;
                    if (d < nearest)
                    {
                        nearest = d;
                        patch[i] = c;
                    }
                }
            }
            for (int c = 0; c < centres.Count; c++)
            {
                var members = Enumerable.Range(0, points.Count).Where(i => patch[i] == c).ToList();
                if (members.Count > 0)
                    centres[c] = members.Aggregate(Vector3.zero, (sum, i) => sum + points[i]) / members.Count;
            }
        }

        // The old collider and pieces go; the holder sits at the toy's origin.
        string meshPath = AssetDatabase.GetAssetPath(surface[0].sharedMesh);
        foreach (var old in AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().Where(m => m.name.Contains("_Body ") || m.name.EndsWith("_Collider")).ToList())
            Object.DestroyImmediate(old, true);
        foreach (var collider in holder.GetComponentsInChildren<Collider>(true))
        {
            if (collider.gameObject == holder.gameObject)
                Object.DestroyImmediate(collider);
            else
                Object.DestroyImmediate(collider.gameObject);
        }
        holder.localPosition = Vector3.zero;
        holder.localRotation = Quaternion.identity;
        holder.localScale = Vector3.one;

        float opening = k_PocketOpening * k_UnitsPerAngstrom;
        string name = CapsidSites.MoleculeName(protein);
        int made = 0;
        for (int c = 0; c < centres.Count; c++)
        {
            var keep = Enumerable.Range(0, points.Count).Where(i => patch[i] == c && (points[i] - pocket).magnitude > opening).ToList();
            var index = new Dictionary<int, int>();
            for (int i = 0; i < keep.Count; i++)
                index[keep[i]] = i;
            var kept = new List<int>();
            for (int t = 0; t < triangles.Count; t += 3)
                if (index.TryGetValue(triangles[t], out int a) && index.TryGetValue(triangles[t + 1], out int b) && index.TryGetValue(triangles[t + 2], out int d))
                    kept.AddRange(new[] { a, b, d });
            if (kept.Count < 12)
                continue;
            var mesh = new Mesh { name = $"{name}_Body {made + 1}" };
            mesh.SetVertices(keep.Select(i => points[i]).ToList());
            mesh.SetTriangles(kept, 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, meshPath);
            var piece = new GameObject($"Body {made + 1}");
            piece.layer = holder.gameObject.layer;
            piece.transform.SetParent(holder, false);
            var collider = piece.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            made++;
        }
        return $"{name}'s body: {made} convex pieces, its pocket open within {k_PocketOpening:0} Å";
    }

    #endregion

    #region Panel

    static string BuildPanel()
    {
        var segment = PrefabUtility.LoadPrefabContents(k_SegmentPath);
        var browser = PrefabUtility.LoadPrefabContents(k_BrowserPath);
        try
        {
            var control = segment.transform.Find("Control Panel");
            var panel = new GameObject("Movie Panel");

            var canvasObject = new GameObject("Movie Canvas", typeof(RectTransform));
            canvasObject.layer = control.gameObject.layer;
            var canvas = (RectTransform)canvasObject.transform;
            canvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(canvasObject);
            }
            canvas.sizeDelta = k_CanvasSize;
            canvas.localScale = Vector3.one * k_MenuScale;
            canvas.localPosition = Vector3.zero;
            canvas.localRotation = Quaternion.identity;

            var menuPanel = control.Find("Menu Panel").GetComponent<Image>();
            var background = UiObject("Background", canvas, Vector2.zero, k_CanvasSize).gameObject.AddComponent<Image>();
            // Its top edge stays put as the menu grows or shrinks to the rows the movie uses.
            var backgroundRect = background.rectTransform;
            backgroundRect.anchorMin = new Vector2(0f, 1f);
            backgroundRect.anchorMax = new Vector2(1f, 1f);
            backgroundRect.pivot = new Vector2(0.5f, 1f);
            backgroundRect.anchoredPosition = Vector2.zero;
            backgroundRect.sizeDelta = new Vector2(0f, k_CanvasSize.y);
            background.sprite = menuPanel.sprite;
            background.type = menuPanel.type;
            background.color = menuPanel.color;

            var titleTemplate = control.Find("Container List/Title").gameObject;
            var title = Text(titleTemplate, canvas, "Title", TunnelMovie.k_Title, new Vector2(0f, k_CanvasSize.y * 0.5f - 42f), new Vector2(560f, 64f));
            title.alignment = TextAlignmentOptions.Left;

            var rowTemplate = control.Find("Container List/Box Row").gameObject;
            Button Row(string name, Vector2 position, float width, string text, bool centred)
            {
                var row = Object.Instantiate(rowTemplate, canvas, false);
                row.name = name;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
                rect.sizeDelta = new Vector2(width, 56f);
                var button = row.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                var label = row.GetComponentInChildren<TMP_Text>(true);
                label.text = text;
                label.richText = true;
                if (centred)
                {
                    label.alignment = TextAlignmentOptions.Center;
                    label.fontStyle = FontStyles.Bold;
                }
                return button;
            }
            // The rows, from the top: the check row (Show binding sites, or what it is for the movie chosen), the two
            // sliders, Save starting state and the status. The movie is chosen in TS Menu > Content > 3D movies and
            // played from the controls on the box, so there is no picker and no Start here. The menu stacks only the
            // rows the movie uses at run time (see TunnelMoviePanel.Layout); these are the places with every row out.
            float half = k_CanvasSize.y * 0.5f;
            var sites = Row("Sites Row", new Vector2(0f, half - 110f), 560f, "□  Show binding sites", false);

            // The sites' diameter: the Containers list's viscosity slider, 2% to 30% of the capsid's diameter.
            var diameterGroup = Object.Instantiate(control.Find("Container List/Viscosity").gameObject, canvas, false);
            diameterGroup.name = "Site Diameter";
            var diameterRect = (RectTransform)diameterGroup.transform;
            diameterRect.anchoredPosition = new Vector2(0f, half - 210f);
            diameterRect.sizeDelta = new Vector2(540f, 60f);
            var diameter = diameterGroup.GetComponentInChildren<Slider>(true);
            diameter.name = "Site Diameter Slider";
            diameter.onValueChanged = new Slider.SliderEvent();
            diameter.minValue = TunnelMovie.k_MinSiteDiameter * 100f;
            diameter.maxValue = TunnelMovie.k_MaxSiteDiameter * 100f;
            diameter.wholeNumbers = true;
            diameter.SetValueWithoutNotify(TunnelMovie.k_DefaultSiteDiameter * 100f);
            foreach (var labelName in new[] { "Value Text", "Type Text" })
            {
                var label = diameter.transform.Find(labelName);
                if (label != null)
                    label.GetComponent<TMP_Text>().text = "";
            }
            var diameterText = diameterGroup.transform.Find("Viscosity Text").GetComponent<TMP_Text>();
            diameterText.name = "Site Diameter Text";
            diameterText.text = "Binding site diameter: 10%";
            var ticks = diameterGroup.transform.Find("Ticks");
            var tickValues = new[] { 2, 5, 10, 15, 20, 25, 30 };
            while (ticks.childCount > tickValues.Length)
                Object.DestroyImmediate(ticks.GetChild(ticks.childCount - 1).gameObject);
            for (int i = 0; i < tickValues.Length; i++)
            {
                var tick = (RectTransform)ticks.GetChild(i);
                float at = (tickValues[i] - diameter.minValue) / (diameter.maxValue - diameter.minValue);
                tick.name = $"Tick {tickValues[i]}";
                tick.anchorMin = tick.anchorMax = new Vector2(at, 0.5f);
                tick.GetComponent<TMP_Text>().text = $"{tickValues[i]}%";
            }

            // The binding time: another copy, 10 s to 1 min in whole seconds.
            var timeGroup = Object.Instantiate(control.Find("Container List/Viscosity").gameObject, canvas, false);
            timeGroup.name = "Binding Time";
            var timeRect = (RectTransform)timeGroup.transform;
            timeRect.anchoredPosition = new Vector2(0f, half - 350f);
            timeRect.sizeDelta = new Vector2(540f, 60f);
            var bindingTime = timeGroup.GetComponentInChildren<Slider>(true);
            bindingTime.name = "Binding Time Slider";
            bindingTime.onValueChanged = new Slider.SliderEvent();
            bindingTime.minValue = TunnelMovie.k_MinBindingTime;
            bindingTime.maxValue = TunnelMovie.k_MaxBindingTime;
            bindingTime.wholeNumbers = true;
            bindingTime.SetValueWithoutNotify(TunnelMovie.k_DefaultBindingTime);
            foreach (var labelName in new[] { "Value Text", "Type Text" })
            {
                var label = bindingTime.transform.Find(labelName);
                if (label != null)
                    label.GetComponent<TMP_Text>().text = "";
            }
            var bindingTimeText = timeGroup.transform.Find("Viscosity Text").GetComponent<TMP_Text>();
            bindingTimeText.name = "Binding Time Text";
            bindingTimeText.text = $"Binding time: {TunnelMovie.k_DefaultBindingTime:0} s";
            var timeTicks = timeGroup.transform.Find("Ticks");
            var timeValues = new[] { 10, 20, 30, 40, 50, 60 };
            while (timeTicks.childCount > timeValues.Length)
                Object.DestroyImmediate(timeTicks.GetChild(timeTicks.childCount - 1).gameObject);
            for (int i = 0; i < timeValues.Length; i++)
            {
                var tick = (RectTransform)timeTicks.GetChild(i);
                float at = (timeValues[i] - bindingTime.minValue) / (bindingTime.maxValue - bindingTime.minValue);
                tick.name = $"Tick {timeValues[i]} s";
                tick.anchorMin = tick.anchorMax = new Vector2(at, 0.5f);
                tick.GetComponent<TMP_Text>().text = $"{timeValues[i]} s";
            }

            var save = Row("Save Row", new Vector2(0f, half - 460f), 560f, "Save starting state...", false);
            var status = Text(titleTemplate, canvas, "Status", "", new Vector2(0f, half - 583f), new Vector2(560f, 170f));
            status.fontSize = 22f;
            status.fontStyle = FontStyles.Normal;
            status.alignment = TextAlignmentOptions.TopLeft;
            status.textWrappingMode = TextWrappingModes.Normal;

            // The browser's keyboard, tilted toward whoever uses it, in front of the panel's bottom edge; out only while
            // a name is typed.
            var keys = browser.transform.Find("Keyboard").GetComponentInChildren<XRKeyboard>(true);
            var keyboardRoot = new GameObject("Keyboard").transform;
            keyboardRoot.SetParent(panel.transform, false);
            keyboardRoot.localPosition = new Vector3(0f, -k_CanvasSize.y * k_MenuScale * 0.5f - 0.06f, -0.14f);
            keyboardRoot.localRotation = Quaternion.Euler(40f, 0f, 0f);
            var keyboardObject = Object.Instantiate(keys.gameObject, keyboardRoot, false);
            keyboardObject.name = keys.gameObject.name;
            keyboardObject.transform.localPosition = keys.transform.localPosition;
            keyboardObject.transform.localRotation = keys.transform.localRotation;
            keyboardObject.transform.localScale = keys.transform.localScale;
            var keyboard = keyboardObject.GetComponent<XRKeyboard>();
            keyboard.closeOnSubmit = false;
            keyboardObject.SetActive(false);

            // The bar along its top, which hands take it by (one hand moves it, kept upright; two don't scale it).
            var grab = BuildBar(panel, title.font, k_CanvasSize.y, k_MenuScale);

            var component = panel.AddComponent<TunnelMoviePanel>();

            // The assembly movies' own menu, beside this one at its top (out only for them): Original or Capped,
            // Add pentamer, the pegs' length and the magnets' strength, and a box or a sphere (see PentamerAssembly).
            var assemblyMenu = new GameObject("Assembly Menu", typeof(RectTransform));
            assemblyMenu.layer = canvasObject.layer;
            var assemblyCanvas = (RectTransform)assemblyMenu.transform;
            assemblyCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(assemblyMenu);
            }
            var assemblySize = new Vector2(k_CanvasSize.x, 705f);
            assemblyCanvas.sizeDelta = assemblySize;
            assemblyCanvas.localScale = Vector3.one * k_MenuScale;
            assemblyCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - assemblySize.y) * 0.5f * k_MenuScale, 0f);
            assemblyCanvas.localRotation = Quaternion.identity;
            var assemblyBackground = UiObject("Background", assemblyCanvas, Vector2.zero, assemblySize).gameObject.AddComponent<Image>();
            assemblyBackground.sprite = menuPanel.sprite;
            assemblyBackground.type = menuPanel.type;
            assemblyBackground.color = menuPanel.color;
            var assemblyTitle = Text(titleTemplate, assemblyCanvas, "Title", "Poliovirus assembly", new Vector2(0f, 300.5f), new Vector2(560f, 64f));
            assemblyTitle.alignment = TextAlignmentOptions.Left;
            Button AssemblyRow(string name, Vector2 position, float width, string text)
            {
                var row = Object.Instantiate(rowTemplate, assemblyCanvas, false);
                row.name = name;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
                rect.sizeDelta = new Vector2(width, 56f);
                var button = row.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                var label = row.GetComponentInChildren<TMP_Text>(true);
                label.text = text;
                label.richText = true;
                return button;
            }
            var original = AssemblyRow("Original Row", new Vector2(-142f, 232.5f), 276f, "■  Original");
            var cappedRow = AssemblyRow("Capped Row", new Vector2(142f, 232.5f), 276f, "□  Capped");
            // How the capped pentamers' tubes are drawn: Pulses, DNA, RNA or ssRNA models, or Snakes (PentamerTubes.Style, in
            // order), side by side, each as wide as its name needs, 6 apart, with less room round the name than the wide rows.
            var tubeWidths = new[] { 113f, 93f, 93f, 116f, 121f };
            var tubeRows = new[] { "Pulses", "DNA", "RNA", "ssRNA", "Snakes" }.Select((label, i) =>
                AssemblyRow($"{label} Row", new Vector2(-280f + tubeWidths.Take(i).Sum(w => w + 6f) + tubeWidths[i] * 0.5f, 167.5f), tubeWidths[i],
                    $"{(i == 0 ? "■" : "□")}  {label}")).ToArray();
            foreach (var row in tubeRows)
            {
                var label = row.GetComponentInChildren<TMP_Text>(true).rectTransform;
                label.offsetMin = new Vector2(10f, label.offsetMin.y);
                label.offsetMax = new Vector2(-6f, label.offsetMax.y);
            }
            var addPiece = AssemblyRow("Add Pentamer Row", new Vector2(-142f, 102.5f), 276f, "Add pentamer");
            // 25 closed capped capsids, each laid out at random, in front of whoever taps it (Poliovirus assembly only).
            var capsidArray = AssemblyRow("Capsid Array Row", new Vector2(142f, 102.5f), 276f, "Capsid array");
            // The container they assemble in: a box, or a sphere put in its place.
            var boxRow = AssemblyRow("Box Row", new Vector2(-142f, -294.5f), 276f, "■  Box");
            var sphereRow = AssemblyRow("Sphere Row", new Vector2(142f, -294.5f), 276f, "□  Sphere");
            (Slider slider, TMP_Text text) AssemblySlider(string name, float y, float min, float max, float value, int[] tickValues, string unit, float perTick, RectTransform parent = null)
            {
                var group = Object.Instantiate(control.Find("Container List/Viscosity").gameObject, parent != null ? parent : assemblyCanvas, false);
                group.name = name;
                var rect = (RectTransform)group.transform;
                rect.anchoredPosition = new Vector2(0f, y);
                rect.sizeDelta = new Vector2(540f, 60f);
                var slider = group.GetComponentInChildren<Slider>(true);
                slider.name = $"{name} Slider";
                slider.onValueChanged = new Slider.SliderEvent();
                slider.minValue = min;
                slider.maxValue = max;
                slider.wholeNumbers = true;
                slider.SetValueWithoutNotify(value);
                foreach (var labelName in new[] { "Value Text", "Type Text" })
                {
                    var label = slider.transform.Find(labelName);
                    if (label != null)
                        label.GetComponent<TMP_Text>().text = "";
                }
                var text = group.transform.Find("Viscosity Text").GetComponent<TMP_Text>();
                text.name = $"{name} Text";
                text.text = name;
                var sliderTicks = group.transform.Find("Ticks");
                while (sliderTicks.childCount > tickValues.Length)
                    Object.DestroyImmediate(sliderTicks.GetChild(sliderTicks.childCount - 1).gameObject);
                for (int i = 0; i < tickValues.Length && i < sliderTicks.childCount; i++)
                {
                    var tick = (RectTransform)sliderTicks.GetChild(i);
                    float at = (tickValues[i] * perTick - min) / (max - min);
                    tick.name = $"Tick {tickValues[i]}";
                    tick.anchorMin = tick.anchorMax = new Vector2(at, 0.5f);
                    tick.GetComponent<TMP_Text>().text = $"{tickValues[i]}{unit}";
                }
                return (slider, text);
            }
            // The pegs' length, 2% to 40% of a pentamer's width; the magnets' strength, 10% to 150% in steps of 5%.
            var (chargeLength, chargeLengthText) = AssemblySlider("Charge Length", -22.5f, PentamerAssembly.k_MinChargeLength * 100f, PentamerAssembly.k_MaxChargeLength * 100f,
                PentamerCharges.k_DefaultChargeLength * 100f, new[] { 2, 10, 20, 30, 40 }, "%", 1f);
            var (magnetStrength, magnetStrengthText) = AssemblySlider("Magnet Strength", -162.5f, PentamerAssembly.k_MinMagnetStrength * 20f, PentamerAssembly.k_MaxMagnetStrength * 20f,
                20f, new[] { 10, 50, 100, 150 }, "%", 0.2f);
            // Its leaderboard, under it (a canvas of its own, so a tap reaches it there): a header row, a tap on which
            // opens or closes the runs under it (see AssemblyLeaderboard).
            var boardObject = new GameObject("Leaderboard", typeof(RectTransform));
            boardObject.layer = canvasObject.layer;
            var boardCanvas = (RectTransform)boardObject.transform;
            boardCanvas.SetParent(assemblyCanvas, false);
            foreach (var type in new[] { typeof(Canvas), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(boardObject);
            }
            var boardSize = new Vector2(k_CanvasSize.x, 600f);
            boardCanvas.anchorMin = boardCanvas.anchorMax = boardCanvas.pivot = new Vector2(0.5f, 0.5f);
            boardCanvas.sizeDelta = boardSize;
            boardCanvas.localScale = Vector3.one;
            boardCanvas.localRotation = Quaternion.identity;
            boardCanvas.anchoredPosition = new Vector2(0f, -(assemblySize.y + boardSize.y) * 0.5f - 12f);
            var boardRow = Object.Instantiate(rowTemplate, boardCanvas, false);
            boardRow.name = "Leaderboard Row";
            var boardRowRect = (RectTransform)boardRow.transform;
            boardRowRect.anchorMin = boardRowRect.anchorMax = boardRowRect.pivot = new Vector2(0.5f, 0.5f);
            boardRowRect.anchoredPosition = new Vector2(0f, boardSize.y * 0.5f - 32f);
            boardRowRect.sizeDelta = new Vector2(560f, 56f);
            var boardHeader = boardRow.GetComponent<Button>();
            boardHeader.onClick = new Button.ButtonClickedEvent();
            var boardHeaderLabel = boardRow.GetComponentInChildren<TMP_Text>(true);
            boardHeaderLabel.text = "□  Leaderboard";
            boardHeaderLabel.richText = true;
            var boardBody = UiObject("Body", boardCanvas, new Vector2(0f, -34f), new Vector2(boardSize.x, boardSize.y - 68f));
            var boardBackground = boardBody.gameObject.AddComponent<Image>();
            boardBackground.sprite = menuPanel.sprite;
            boardBackground.type = menuPanel.type;
            boardBackground.color = menuPanel.color;
            boardBackground.raycastTarget = false;
            var boardText = Text(titleTemplate, boardBody, "Runs", "", Vector2.zero, new Vector2(boardSize.x - 50f, boardSize.y - 100f));
            boardText.fontSize = 21f;
            boardText.fontStyle = FontStyles.Normal;
            boardText.alignment = TextAlignmentOptions.TopLeft;
            boardText.textWrappingMode = TextWrappingModes.Normal;
            boardText.raycastTarget = false;
            boardBody.gameObject.SetActive(false);
            component.ConfigureLeaderboard(boardHeader, boardBody.gameObject, boardText);

            // The Click reaction's own menu, in the same place (out only for that movie): how many azides, alkynes and
            // copper pairs, and how fast they move (see TunnelClick).
            var clickMenu = new GameObject("Click Menu", typeof(RectTransform));
            clickMenu.layer = canvasObject.layer;
            var clickCanvas = (RectTransform)clickMenu.transform;
            clickCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(clickMenu);
            }
            var clickSize = new Vector2(k_CanvasSize.x, 540f);
            clickCanvas.sizeDelta = clickSize;
            clickCanvas.localScale = Vector3.one * k_MenuScale;
            clickCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - clickSize.y) * 0.5f * k_MenuScale, 0f);
            clickCanvas.localRotation = Quaternion.identity;
            var clickBackground = UiObject("Background", clickCanvas, Vector2.zero, clickSize).gameObject.AddComponent<Image>();
            clickBackground.sprite = menuPanel.sprite;
            clickBackground.type = menuPanel.type;
            clickBackground.color = menuPanel.color;
            var clickTitle = Text(titleTemplate, clickCanvas, "Title", "Click reaction", new Vector2(0f, 220f), new Vector2(560f, 64f));
            clickTitle.alignment = TextAlignmentOptions.Left;
            var (azides, azidesText) = AssemblySlider("Azides", 100f, 0f, TunnelClick.k_MaxEach, TunnelClick.k_Pairs, new[] { 0, 5, 10, 15, 20 }, "", 1f, clickCanvas);
            var (alkynes, alkynesText) = AssemblySlider("Alkynes", -40f, 0f, TunnelClick.k_MaxEach, TunnelClick.k_Pairs, new[] { 0, 5, 10, 15, 20 }, "", 1f, clickCanvas);
            var (copperPairs, copperText) = AssemblySlider("Copper Pairs", -180f, TunnelClick.k_MinCopperPairs, TunnelClick.k_MaxCopperPairs, TunnelClick.k_CopperPairs,
                new[] { 1, 4, 7, 10 }, "", 1f, clickCanvas);
            clickMenu.SetActive(false);
            // Speed is ⏪ ⏩ on the box (TunnelMovieTransport): no slider for it here.
            component.ConfigureClick(clickMenu, new[] { azides, alkynes, copperPairs, null }, new[] { azidesText, alkynesText, copperText, null });

            // The Piezo channel's own menu, in the same place (out only for that movie): the membrane's tension, how
            // many ions, and how fast (see TunnelPiezo).
            var piezoMenu = new GameObject("Piezo Menu", typeof(RectTransform));
            piezoMenu.layer = canvasObject.layer;
            var piezoCanvas = (RectTransform)piezoMenu.transform;
            piezoCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(piezoMenu);
            }
            var piezoSize = new Vector2(k_CanvasSize.x, 540f);
            piezoCanvas.sizeDelta = piezoSize;
            piezoCanvas.localScale = Vector3.one * k_MenuScale;
            piezoCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - piezoSize.y) * 0.5f * k_MenuScale, 0f);
            piezoCanvas.localRotation = Quaternion.identity;
            var piezoBackground = UiObject("Background", piezoCanvas, Vector2.zero, piezoSize).gameObject.AddComponent<Image>();
            piezoBackground.sprite = menuPanel.sprite;
            piezoBackground.type = menuPanel.type;
            piezoBackground.color = menuPanel.color;
            var piezoTitle = Text(titleTemplate, piezoCanvas, "Title", "Piezo channel", new Vector2(0f, 220f), new Vector2(560f, 64f));
            piezoTitle.alignment = TextAlignmentOptions.Left;
            var (tension, tensionText) = AssemblySlider("Tension", 100f, 0f, 100f, 0f, new[] { 0, 25, 50, 75, 100 }, "%", 1f, piezoCanvas);
            var (ions, ionsText) = AssemblySlider("Ions", -40f, 0f, TunnelPiezo.k_MaxIons, TunnelPiezo.k_DefaultIons, new[] { 0, 10, 20, 30, 40 }, "", 1f, piezoCanvas);
            var (piezoCut, piezoCutText) = AssemblySlider("Cut", -180f, 0f, 100f, TunnelPiezo.k_DefaultCut, new[] { 0, 25, 50, 75, 100 }, "%", 1f, piezoCanvas);
            piezoMenu.SetActive(false);
            component.ConfigurePiezo(piezoMenu, new[] { tension, ions, null, piezoCut }, new[] { tensionText, ionsText, null, piezoCutText });

            // Tafamidis and transthyretin's own menu, in the same place (out only for that movie): how much of each,
            // how easily transthyretin falls apart, and how fast it goes (see TunnelTransthyretin).
            var ttrMenu = new GameObject("Transthyretin Menu", typeof(RectTransform));
            ttrMenu.layer = canvasObject.layer;
            var ttrCanvas = (RectTransform)ttrMenu.transform;
            ttrCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(ttrMenu);
            }
            var ttrSize = new Vector2(k_CanvasSize.x, 540f);
            ttrCanvas.sizeDelta = ttrSize;
            ttrCanvas.localScale = Vector3.one * k_MenuScale;
            ttrCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - ttrSize.y) * 0.5f * k_MenuScale, 0f);
            ttrCanvas.localRotation = Quaternion.identity;
            var ttrBackground = UiObject("Background", ttrCanvas, Vector2.zero, ttrSize).gameObject.AddComponent<Image>();
            ttrBackground.sprite = menuPanel.sprite;
            ttrBackground.type = menuPanel.type;
            ttrBackground.color = menuPanel.color;
            var ttrTitle = Text(titleTemplate, ttrCanvas, "Title", "Transthyretin", new Vector2(0f, 220f), new Vector2(560f, 64f));
            ttrTitle.alignment = TextAlignmentOptions.Left;
            var (tetramers, tetramersText) = AssemblySlider("Transthyretin", 100f, 1f, TunnelTransthyretin.k_MaxTetramers, TunnelTransthyretin.k_DefaultTetramers,
                new[] { 1, 4, 7, 10 }, "", 1f, ttrCanvas);
            var (drugs, drugsText) = AssemblySlider("Tafamidis", -40f, 1f, TunnelTransthyretin.k_MaxDrugs, TunnelTransthyretin.k_DefaultDrugs, new[] { 1, 5, 10, 15, 20 }, "", 1f, ttrCanvas);
            var (unsteady, unsteadyText) = AssemblySlider("Falls Apart", -180f, TunnelTransthyretin.k_MinPercent, TunnelTransthyretin.k_MaxPercent, TunnelTransthyretin.k_DefaultUnsteady,
                new[] { 10, 40, 70, 100 }, "%", 1f, ttrCanvas);
            ttrMenu.SetActive(false);
            component.ConfigureTransthyretin(ttrMenu, new[] { tetramers, drugs, unsteady, null }, new[] { tetramersText, drugsText, unsteadyText, null });

            // Ribosome assembly's own menu, in the same place (out only for that movie): the step (how many proteins have
            // bound), how fast Start goes through the steps, and the turn (see TunnelRibosome).
            var ribosomeMenu = new GameObject("Ribosome Menu", typeof(RectTransform));
            ribosomeMenu.layer = canvasObject.layer;
            var ribosomeCanvas = (RectTransform)ribosomeMenu.transform;
            ribosomeCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(ribosomeMenu);
            }
            var ribosomeSize = new Vector2(k_CanvasSize.x, 260f);
            ribosomeCanvas.sizeDelta = ribosomeSize;
            ribosomeCanvas.localScale = Vector3.one * k_MenuScale;
            ribosomeCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - ribosomeSize.y) * 0.5f * k_MenuScale, 0f);
            ribosomeCanvas.localRotation = Quaternion.identity;
            var ribosomeBackground = UiObject("Background", ribosomeCanvas, Vector2.zero, ribosomeSize).gameObject.AddComponent<Image>();
            ribosomeBackground.sprite = menuPanel.sprite;
            ribosomeBackground.type = menuPanel.type;
            ribosomeBackground.color = menuPanel.color;
            var ribosomeTitle = Text(titleTemplate, ribosomeCanvas, "Title", "Ribosome", new Vector2(0f, 80f), new Vector2(560f, 64f));
            ribosomeTitle.alignment = TextAlignmentOptions.Left;
            var (ribosomeStep, ribosomeStepText) = AssemblySlider("Step", -40f, 0f, TunnelRibosome.steps, 0f, new[] { 0, 5, 10, 15, 20 }, "", 1f, ribosomeCanvas);
            ribosomeMenu.SetActive(false);
            // Speed is ⏪ ⏩ on the box, and Turn the slider under it (TunnelMovieTransport).
            component.ConfigureRibosome(ribosomeMenu, new[] { ribosomeStep, null, null }, new[] { ribosomeStepText, null, null });

            // Spike: locked or sprung's own menu, in the same place (out only for that movie): the prolines, how many
            // spikes and antibodies, how fast it goes, and how far the patch of envelope is turned (see TunnelSpike).
            var spikeMenu = new GameObject("Spike Menu", typeof(RectTransform));
            spikeMenu.layer = canvasObject.layer;
            var spikeCanvas = (RectTransform)spikeMenu.transform;
            spikeCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(spikeMenu);
            }
            var spikeSize = new Vector2(k_CanvasSize.x, 540f);
            spikeCanvas.sizeDelta = spikeSize;
            spikeCanvas.localScale = Vector3.one * k_MenuScale;
            spikeCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - spikeSize.y) * 0.5f * k_MenuScale, 0f);
            spikeCanvas.localRotation = Quaternion.identity;
            var spikeBackground = UiObject("Background", spikeCanvas, Vector2.zero, spikeSize).gameObject.AddComponent<Image>();
            spikeBackground.sprite = menuPanel.sprite;
            spikeBackground.type = menuPanel.type;
            spikeBackground.color = menuPanel.color;
            var spikeTitle = Text(titleTemplate, spikeCanvas, "Title", "Spike", new Vector2(0f, 220f), new Vector2(560f, 64f));
            spikeTitle.alignment = TextAlignmentOptions.Left;
            var (spikeProlines, spikeProlinesText) = AssemblySlider("Prolines", 100f, 0f, 2f, 0f, new[] { 0, 1, 2 }, "", 1f, spikeCanvas);
            var (spikeCount, spikeCountText) = AssemblySlider("Spikes", -40f, 1f, TunnelSpike.k_MaxSpikes, TunnelSpike.k_DefaultSpikes, new[] { 1, 4, 8, 12 }, "", 1f, spikeCanvas);
            var (spikeAntibodies, spikeAntibodiesText) = AssemblySlider("Antibodies", -180f, 1f, TunnelSpike.k_MaxAntibodies, TunnelSpike.k_DefaultAntibodies,
                new[] { 1, 5, 10, 15, 20 }, "", 1f, spikeCanvas);
            spikeMenu.SetActive(false);
            component.ConfigureSpike(spikeMenu, new[] { spikeProlines, spikeCount, spikeAntibodies, null, null },
                new[] { spikeProlinesText, spikeCountText, spikeAntibodiesText, null, null });

            // Spike: the spring, close up's own menu, in the same place (out only for that movie): the prolines, how far
            // along the spring is, how fast Start goes, the turn, and the Antibody button (see TunnelSpring).
            var springMenu = new GameObject("Spring Menu", typeof(RectTransform));
            springMenu.layer = canvasObject.layer;
            var springCanvas = (RectTransform)springMenu.transform;
            springCanvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(springMenu);
            }
            var springSize = new Vector2(k_CanvasSize.x, 500f);
            springCanvas.sizeDelta = springSize;
            springCanvas.localScale = Vector3.one * k_MenuScale;
            springCanvas.localPosition = new Vector3((k_CanvasSize.x + 30f) * k_MenuScale, (k_CanvasSize.y - springSize.y) * 0.5f * k_MenuScale, 0f);
            springCanvas.localRotation = Quaternion.identity;
            var springBackground = UiObject("Background", springCanvas, Vector2.zero, springSize).gameObject.AddComponent<Image>();
            springBackground.sprite = menuPanel.sprite;
            springBackground.type = menuPanel.type;
            springBackground.color = menuPanel.color;
            var springTitle = Text(titleTemplate, springCanvas, "Title", "Spring", new Vector2(0f, 200f), new Vector2(560f, 64f));
            springTitle.alignment = TextAlignmentOptions.Left;
            var (springProlines, springProlinesText) = AssemblySlider("Prolines", 80f, 0f, 2f, 0f, new[] { 0, 1, 2 }, "", 1f, springCanvas);
            var (springAlong, springAlongText) = AssemblySlider("Spring", -60f, 0f, 100f, 0f, new[] { 0, 25, 50, 75, 100 }, "%", 1f, springCanvas);
            var springAntibody = Object.Instantiate(rowTemplate, springCanvas, false);
            springAntibody.name = "Antibody Row";
            var springAntibodyRect = (RectTransform)springAntibody.transform;
            springAntibodyRect.anchorMin = springAntibodyRect.anchorMax = springAntibodyRect.pivot = new Vector2(0.5f, 0.5f);
            springAntibodyRect.anchoredPosition = new Vector2(0f, -190f);
            springAntibodyRect.sizeDelta = new Vector2(560f, 56f);
            var springAntibodyButton = springAntibody.GetComponent<Button>();
            springAntibodyButton.onClick = new Button.ButtonClickedEvent();
            var springAntibodyLabel = springAntibody.GetComponentInChildren<TMP_Text>(true);
            springAntibodyLabel.text = "■  Antibody";
            springAntibodyLabel.richText = true;
            springMenu.SetActive(false);
            component.ConfigureSpring(springMenu, new[] { springProlines, springAlong, null, null },
                new[] { springProlinesText, springAlongText, null, null }, springAntibodyButton);

            // The controls on the box itself (see TunnelMovieTransport), set free of this menu when it is shown: a strip
            // of video buttons down the box's right side, and a Turn slider along its bottom edge. Each is a canvas of
            // its own, at the TS Menu's size (they are pressed with a finger), its place set each frame from the box.
            var boxControls = new GameObject("Box Controls");
            boxControls.transform.SetParent(panel.transform, false);
            RectTransform BoxCanvas(string name, Vector2 size)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.layer = canvasObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(boxControls.transform, false);
                foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
                {
                    var source = control.GetComponent(type);
                    if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                        UnityEditorInternal.ComponentUtility.PasteComponentAsNew(go);
                }
                rect.sizeDelta = size;
                rect.localScale = Vector3.one * k_CanvasScale;
                rect.localRotation = Quaternion.identity;
                var back = UiObject("Background", rect, Vector2.zero, size).gameObject.AddComponent<Image>();
                back.rectTransform.anchorMin = Vector2.zero;
                back.rectTransform.anchorMax = Vector2.one;
                back.rectTransform.sizeDelta = Vector2.zero;
                back.sprite = menuPanel.sprite;
                back.type = menuPanel.type;
                back.color = menuPanel.color;
                return rect;
            }

            // The strip: ⏮ back to the start, ▶ play, ⏸ pause, then ⏪ slower, the speed and ⏩ faster. Each symbol is
            // drawn with shapes (a triangle sprite and bars) named Icon, which TunnelMovieTransport tints.
            var stripSize = new Vector2(110f, 560f);
            var strip = BoxCanvas("Transport Strip", stripSize);
            strip.localPosition = new Vector3(-(k_CanvasSize.x * 0.5f * k_MenuScale) - 0.05f, 0f, 0f);
            var triangle = TriangleSprite();
            Button VideoButton(string name, float y)
            {
                var row = Object.Instantiate(rowTemplate, strip, false);
                row.name = name;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, y);
                rect.sizeDelta = new Vector2(84f, 84f);
                var button = row.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                var label = row.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = "";
                    label.gameObject.SetActive(false);
                }
                return button;
            }
            void Icon(Button button, string name, Vector2 position, Vector2 size, bool isTriangle, bool pointsLeft = false)
            {
                var icon = UiObject($"Icon {name}", (RectTransform)button.transform, position, size).gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.color = Color.white;
                if (isTriangle)
                {
                    icon.sprite = triangle;
                    icon.preserveAspect = false;
                    if (pointsLeft)
                        icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                }
            }
            var restart = VideoButton("Restart Button", 222f);
            Icon(restart, "Bar", new Vector2(-15f, 0f), new Vector2(7f, 36f), false);
            Icon(restart, "Triangle", new Vector2(5f, 0f), new Vector2(30f, 36f), true, true);
            var play = VideoButton("Play Button", 130f);
            Icon(play, "Triangle", new Vector2(3f, 0f), new Vector2(38f, 44f), true);
            var pause = VideoButton("Pause Button", 38f);
            Icon(pause, "Bar Left", new Vector2(-10f, 0f), new Vector2(12f, 40f), false);
            Icon(pause, "Bar Right", new Vector2(10f, 0f), new Vector2(12f, 40f), false);
            var slower = VideoButton("Slower Button", -70f);
            Icon(slower, "Triangle Left", new Vector2(-11f, 0f), new Vector2(24f, 32f), true, true);
            Icon(slower, "Triangle Right", new Vector2(11f, 0f), new Vector2(24f, 32f), true, true);
            var speedShown = Text(titleTemplate, strip, "Speed Text", "50%", new Vector2(0f, -140f), new Vector2(104f, 40f));
            speedShown.fontSize = 22f;
            speedShown.fontStyle = FontStyles.Bold;
            speedShown.alignment = TextAlignmentOptions.Center;
            speedShown.textWrappingMode = TextWrappingModes.NoWrap;
            speedShown.raycastTarget = false;
            var faster = VideoButton("Faster Button", -210f);
            Icon(faster, "Triangle Left", new Vector2(-11f, 0f), new Vector2(24f, 32f), true);
            Icon(faster, "Triangle Right", new Vector2(11f, 0f), new Vector2(24f, 32f), true);

            // The Turn slider's strip: the Containers list's slider, stretched across it (TunnelMovieTransport makes the
            // strip as wide as the box's front).
            var turnSize = new Vector2(600f, 150f);
            var turnStrip = BoxCanvas("Turn Strip", turnSize);
            turnStrip.localPosition = new Vector3(0f, -(k_CanvasSize.y * 0.5f * k_MenuScale) - 0.05f, 0f);
            var turnGroup = Object.Instantiate(control.Find("Container List/Viscosity").gameObject, turnStrip, false);
            turnGroup.name = "Turn";
            var turnRect = (RectTransform)turnGroup.transform;
            turnRect.anchorMin = new Vector2(0f, 0.5f);
            turnRect.anchorMax = new Vector2(1f, 0.5f);
            turnRect.pivot = new Vector2(0.5f, 0.5f);
            turnRect.sizeDelta = new Vector2(-60f, 60f);
            turnRect.anchoredPosition = new Vector2(0f, -10f);
            var turn = turnGroup.GetComponentInChildren<Slider>(true);
            turn.name = "Turn Slider";
            turn.onValueChanged = new Slider.SliderEvent();
            turn.minValue = TunnelRibosome.k_MinTurn;
            turn.maxValue = TunnelRibosome.k_MaxTurn;
            turn.wholeNumbers = true;
            turn.SetValueWithoutNotify(0f);
            foreach (var labelName in new[] { "Value Text", "Type Text" })
            {
                var label = turn.transform.Find(labelName);
                if (label != null)
                    label.GetComponent<TMP_Text>().text = "";
            }
            var turnText = turnGroup.transform.Find("Viscosity Text").GetComponent<TMP_Text>();
            turnText.name = "Turn Text";
            turnText.text = "Turn: 0°";
            var turnTicks = turnGroup.transform.Find("Ticks");
            var turnValues = new[] { -180, -90, 0, 90, 180 };
            while (turnTicks.childCount > turnValues.Length)
                Object.DestroyImmediate(turnTicks.GetChild(turnTicks.childCount - 1).gameObject);
            for (int i = 0; i < turnValues.Length && i < turnTicks.childCount; i++)
            {
                var tick = (RectTransform)turnTicks.GetChild(i);
                float at = (turnValues[i] - turn.minValue) / (turn.maxValue - turn.minValue);
                tick.name = $"Tick {turnValues[i]}";
                tick.anchorMin = tick.anchorMax = new Vector2(at, 0.5f);
                tick.GetComponent<TMP_Text>().text = $"{turnValues[i]}°";
            }
            var transport = boxControls.AddComponent<TunnelMovieTransport>();
            transport.Configure(strip, restart, play, pause, slower, faster, speedShown, turnStrip, turn, turnText);

            component.Configure(sites, save, diameter, diameterText, title, status, keyboard,
                k_CanvasSize.x * k_MenuScale, k_CanvasSize.y * k_MenuScale, bindingTime, bindingTimeText, grab, k_BarSpace,
                AssetDatabase.LoadAssetAtPath<TunnelNewMoviePanel>(k_NewMoviePath), backgroundRect, transport);

            assemblyMenu.SetActive(false);
            component.ConfigureAssembly(assemblyMenu, original, cappedRow, addPiece, chargeLength, chargeLengthText, magnetStrength, magnetStrengthText, boxRow, sphereRow,
                capsidArray, tubeRows);
            PrefabUtility.SaveAsPrefabAsset(panel, k_PanelPath);
            Object.DestroyImmediate(panel);
            return $"panel {k_PanelPath}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(browser);
            PrefabUtility.UnloadPrefabContents(segment);
        }
    }

    /// <summary>
    /// The New movie menu (see <see cref="TunnelNewMoviePanel"/>): two columns, from the TS Menu's rows and the
    /// Containers list's slider, the browser's keyboard under it, and a bar along its top to carry it by. Left: name,
    /// receptor and binder (◄ ►), magnification, how many of each, the capture radius or sites' size, and the binding time. Right: the
    /// colour effect and colour, viscosity, heat and motion, Create and Close, and its status.
    /// </summary>
    static string BuildNewMoviePanel()
    {
        var segment = PrefabUtility.LoadPrefabContents(k_SegmentPath);
        var browser = PrefabUtility.LoadPrefabContents(k_BrowserPath);
        try
        {
            var control = segment.transform.Find("Control Panel");
            var size = k_NewMovieCanvasSize;
            var panel = new GameObject("New Movie Panel");
            var canvasObject = new GameObject("New Movie Canvas", typeof(RectTransform));
            canvasObject.layer = control.gameObject.layer;
            var canvas = (RectTransform)canvasObject.transform;
            canvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(canvasObject);
            }
            canvas.sizeDelta = size;
            canvas.localScale = Vector3.one * k_CanvasScale;
            canvas.localPosition = Vector3.zero;
            canvas.localRotation = Quaternion.identity;

            var menuPanel = control.Find("Menu Panel").GetComponent<Image>();
            var background = UiObject("Background", canvas, Vector2.zero, size).gameObject.AddComponent<Image>();
            background.sprite = menuPanel.sprite;
            background.type = menuPanel.type;
            background.color = menuPanel.color;

            float top = size.y * 0.5f;
            const float left = -300f, right = 300f;
            var titleTemplate = control.Find("Container List/Title").gameObject;
            var title = Text(titleTemplate, canvas, "Title", "New movie", new Vector2(0f, top - 40f), new Vector2(1140f, 64f));
            title.alignment = TextAlignmentOptions.Left;

            var rowTemplate = control.Find("Container List/Box Row").gameObject;
            Button Row(string name, Vector2 position, float width, string text, bool centred)
            {
                var row = Object.Instantiate(rowTemplate, canvas, false);
                row.name = name;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
                rect.sizeDelta = new Vector2(width, 56f);
                var button = row.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                var label = row.GetComponentInChildren<TMP_Text>(true);
                label.text = text;
                label.richText = true;
                if (centred)
                {
                    label.alignment = TextAlignmentOptions.Center;
                    label.fontStyle = FontStyles.Bold;
                }
                return button;
            }
            var sliderTemplate = control.Find("Container List/Viscosity").gameObject;
            Slider SliderGroup(string name, Vector2 position, float min, float max, bool whole, (float value, string label)[] ticksAt, out TMP_Text text)
            {
                var group = Object.Instantiate(sliderTemplate, canvas, false);
                group.name = name;
                var rect = (RectTransform)group.transform;
                rect.anchoredPosition = position;
                rect.sizeDelta = new Vector2(540f, 60f);
                var slider = group.GetComponentInChildren<Slider>(true);
                slider.name = $"{name} Slider";
                slider.onValueChanged = new Slider.SliderEvent();
                slider.minValue = min;
                slider.maxValue = max;
                slider.wholeNumbers = whole;
                slider.SetValueWithoutNotify(min);
                foreach (var labelName in new[] { "Value Text", "Type Text" })
                {
                    var label = slider.transform.Find(labelName);
                    if (label != null)
                        label.GetComponent<TMP_Text>().text = "";
                }
                text = group.transform.Find("Viscosity Text").GetComponent<TMP_Text>();
                text.name = $"{name} Text";
                text.richText = true;
                text.text = name;
                var ticks = group.transform.Find("Ticks");
                while (ticks.childCount > ticksAt.Length)
                    Object.DestroyImmediate(ticks.GetChild(ticks.childCount - 1).gameObject);
                while (ticks.childCount < ticksAt.Length)
                    Object.Instantiate(ticks.GetChild(ticks.childCount - 1).gameObject, ticks, false);
                for (int i = 0; i < ticksAt.Length; i++)
                {
                    var tick = (RectTransform)ticks.GetChild(i);
                    float at = (ticksAt[i].value - min) / (max - min);
                    tick.name = $"Tick {ticksAt[i].label}";
                    tick.anchorMin = tick.anchorMax = new Vector2(at, 0.5f);
                    tick.sizeDelta = new Vector2(Mathf.Max(tick.sizeDelta.x, 80f), tick.sizeDelta.y);
                    var label = tick.GetComponent<TMP_Text>();
                    label.text = ticksAt[i].label;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                }
                return slider;
            }
            (float, string)[] Ticks(params float[] values) => values.Select(v => (v, v.ToString("0"))).ToArray();

            // Left: what the movie is.
            var nameRow = Row("Name Row", new Vector2(left, top - 110f), 560f, "Name:", false);
            var receptorPrev = Row("Receptor Previous", new Vector2(left - 250f, top - 175f), 60f, "◄", true);
            var receptorRow = Row("Receptor Row", new Vector2(left, top - 175f), 420f, "Receptor:", false);
            var receptorNext = Row("Receptor Next", new Vector2(left + 250f, top - 175f), 60f, "►", true);
            var binderPrev = Row("Binder Previous", new Vector2(left - 250f, top - 240f), 60f, "◄", true);
            var binderRow = Row("Binder Row", new Vector2(left, top - 240f), 420f, "Binder:", false);
            var binderNext = Row("Binder Next", new Vector2(left + 250f, top - 240f), 60f, "►", true);
            var steps = TunnelMoleculeMenu.k_Steps;
            var magnification = SliderGroup("Magnification", new Vector2(left, top - 335f), 0f, steps.Length - 1, true,
                steps.Select((m, i) => ((float)i, m.ToString())).ToArray(), out var magnificationText);
            var receptors = SliderGroup("Receptors", new Vector2(left, top - 475f), 1f, TunnelMovie.k_MaxReceptors, true, Ticks(1, 2, 4, 6, 8, 10), out var receptorsText);
            var binders = SliderGroup("Binders", new Vector2(left, top - 615f), 1f, TunnelMovie.k_MaxBinders, true, Ticks(1, 25, 50, 75, 100), out var bindersText);
            var strength = SliderGroup("Strength", new Vector2(left, top - 755f), 2f, 30f, true, Ticks(2, 5, 10, 15, 20, 25, 30), out var strengthText);
            var time = SliderGroup("Binding Time", new Vector2(left, top - 895f), TunnelMovie.k_MinBindingTime, TunnelMovie.k_MaxBindingTime, true,
                new[] { 10f, 20f, 30f, 40f, 50f, 60f }.Select(v => (v, $"{v:0} s")).ToArray(), out var timeText);

            // Right: how it looks, and how it starts.
            var shift = Row("Shift Row", new Vector2(right, top - 110f), 560f, "■  Shift toward the colour", false);
            var solid = Row("Solid Row", new Vector2(right, top - 175f), 560f, "□  Solid colour while bound", false);
            var swatches = new Button[TunnelNewMoviePanel.k_Colours.Length];
            for (int i = 0; i < swatches.Length; i++)
            {
                var swatch = Row($"Colour {i + 1}", new Vector2(right - 250f + i * 92f + 20f, top - 240f), 80f, "", true);
                if (swatch.targetGraphic != null)
                    swatch.targetGraphic.color = TunnelNewMoviePanel.k_Colours[i];
                // Its own colour shows as it is (the rows' tint would darken it).
                var tint = swatch.colors;
                tint.normalColor = Color.white;
                tint.highlightedColor = new Color(0.85f, 0.85f, 0.85f);
                tint.selectedColor = Color.white;
                tint.pressedColor = new Color(0.7f, 0.7f, 0.7f);
                swatch.colors = tint;
                var label = swatch.GetComponentInChildren<TMP_Text>(true);
                label.color = new Color(0.1f, 0.1f, 0.12f);
                swatches[i] = swatch;
            }
            var viscosity = SliderGroup("Viscosity", new Vector2(right, top - 335f), 0f, 10f, true,
                Enumerable.Range(0, 11).Where(i => i % 2 == 0).Select(i => ((float)i, i == 0 ? "0" : i == 10 ? "1" : $".{i}")).ToArray(), out var viscosityText);
            var heat = SliderGroup("Heat", new Vector2(right, top - 475f), 0f, TunnelContainer.k_MaxTemperature, false,
                new[] { -273.15f, -200f, -100f, 0f, 50f, 100f }.Select(c => ((c + 273.15f) / TunnelContainer.k_RoomKelvin * TunnelContainer.k_RoomTemperature,
                    c < -273f ? "-273" : $"{c:0}")).ToArray(), out var heatText);
            var motion = Row("Motion Row", new Vector2(right, top - 590f), 560f, "■  Random motion   □  Ballistic", false);
            var create = Row("Create Button", new Vector2(right - 142f, top - 665f), 276f, "Create", true);
            var close = Row("Close Button", new Vector2(right + 142f, top - 665f), 276f, "Close", true);
            var status = Text(titleTemplate, canvas, "Status", "", new Vector2(right, top - 775f), new Vector2(560f, 150f));
            status.fontSize = 22f;
            status.fontStyle = FontStyles.Normal;
            status.alignment = TextAlignmentOptions.TopLeft;
            status.textWrappingMode = TextWrappingModes.Normal;

            // The browser's keyboard, tilted toward whoever types, under the menu; out only while the name is typed.
            var keys = browser.transform.Find("Keyboard").GetComponentInChildren<XRKeyboard>(true);
            var keyboardRoot = new GameObject("Keyboard").transform;
            keyboardRoot.SetParent(panel.transform, false);
            keyboardRoot.localPosition = new Vector3(0f, -size.y * k_CanvasScale * 0.5f - 0.2f, -0.12f);
            keyboardRoot.localRotation = Quaternion.Euler(40f, 0f, 0f);
            var keyboardObject = Object.Instantiate(keys.gameObject, keyboardRoot, false);
            keyboardObject.name = keys.gameObject.name;
            keyboardObject.transform.localPosition = keys.transform.localPosition;
            keyboardObject.transform.localRotation = keys.transform.localRotation;
            keyboardObject.transform.localScale = keys.transform.localScale;
            var keyboard = keyboardObject.GetComponent<XRKeyboard>();
            keyboard.closeOnSubmit = true;
            keyboardObject.SetActive(false);

            var grab = BuildBar(panel, title.font, size.y);
            var component = panel.AddComponent<TunnelNewMoviePanel>();
            component.Configure(title, status, nameRow, keyboard, receptorPrev, receptorRow, receptorNext, binderPrev, binderRow, binderNext,
                magnification, magnificationText, receptors, receptorsText, binders, bindersText, strength, strengthText, time, timeText, shift, solid, swatches,
                viscosity, viscosityText, heat, heatText, motion, create, close, grab,
                size.x * k_CanvasScale, size.y * k_CanvasScale, k_BarSpace);
            panel.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(panel, k_NewMoviePath);
            Object.DestroyImmediate(panel);
            return $"New movie menu {k_NewMoviePath}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(browser);
            PrefabUtility.UnloadPrefabContents(segment);
        }
    }

    /// <summary>
    /// The bar above the menu's top edge, with "Grab here to move" on it, and what makes the menu grabbable by it: a
    /// still (kinematic) body and a grab interactable whose only collider is the bar's, moved by the hand where it took
    /// it, kept upright and never scaled.
    /// </summary>
    internal static XRGrabInteractable BuildBar(GameObject panel, TMP_FontAsset font, float canvasHeight, float canvasScale = k_CanvasScale)
    {
        string path = $"{k_Folder}/MoveBar.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "MoveBar" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.44f));
        material.SetFloat("_Smoothness", 0.4f);
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);

        float top = canvasHeight * canvasScale * 0.5f;
        var bar = new GameObject("Move Bar", typeof(MeshFilter), typeof(MeshRenderer));
        bar.transform.SetParent(panel.transform, false);
        bar.transform.localPosition = new Vector3(0f, top + k_BarSpace * 0.5f, k_BarSize.z * 0.5f);
        bar.transform.localScale = k_BarSize;
        bar.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var renderer = bar.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // A grab box a little larger than the bar, so it's easy to take.
        var handle = new GameObject("Move Bar Grab");
        handle.transform.SetParent(panel.transform, false);
        handle.transform.localPosition = bar.transform.localPosition;
        var box = handle.AddComponent<BoxCollider>();
        box.size = new Vector3(k_BarSize.x + 0.02f, k_BarSpace, 0.03f);
        box.excludeLayers = ~0; // found by the hands and lasers, but pushes no molecule

        var labelObject = new GameObject("Move Bar Label", typeof(RectTransform));
        labelObject.transform.SetParent(panel.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.localPosition = new Vector3(0f, top + k_BarSpace * 0.5f, -0.0005f);
        labelRect.sizeDelta = new Vector2(k_BarSize.x, k_BarSize.y);
        var label = labelObject.AddComponent<TextMeshPro>();
        if (font != null)
            label.font = font;
        label.text = "Grab here to move";
        label.fontSize = 0.1f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.92f, 0.94f, 0.97f);
        label.textWrappingMode = TextWrappingModes.NoWrap;

        var body = panel.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var grab = panel.AddComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.useDynamicAttach = true;
        grab.trackScale = false;
        grab.colliders.Clear();
        grab.colliders.Add(box);
        var general = panel.AddComponent<XRGeneralGrabTransformer>();
        var generalSo = new SerializedObject(general);
        generalSo.FindProperty("m_AllowTwoHandedScaling").boolValue = false;
        generalSo.ApplyModifiedPropertiesWithoutUndo();
        panel.AddComponent<UnityEngine.XR.Templates.MRTTabletopAssets.UprightGrabTransformer>();
        return grab;
    }

    /// <summary>
    /// The ▶ the box's video buttons are drawn with (see TunnelMovieTransport): a white triangle pointing right, with
    /// soft edges, in Assets/Tunnel/Movie/PlayTriangle.png (made the first time, then kept). Turned half round, it points left.
    /// </summary>
    static Sprite TriangleSprite()
    {
        if (!System.IO.File.Exists(k_TrianglePath))
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var corners = new[] { new Vector2(6f, 4f), new Vector2(6f, 60f), new Vector2(60f, 32f) };
            var middle = (corners[0] + corners[1] + corners[2]) / 3f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float inside = float.MaxValue;
                    for (int e = 0; e < 3; e++)
                    {
                        var a = corners[e];
                        var b = corners[(e + 1) % 3];
                        var edge = (b - a).normalized;
                        var normal = new Vector2(-edge.y, edge.x);
                        if (Vector2.Dot(middle - a, normal) < 0f)
                            normal = -normal;
                        inside = Mathf.Min(inside, Vector2.Dot(p - a, normal));
                    }
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(inside + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            System.IO.File.WriteAllBytes(k_TrianglePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(k_TrianglePath, ImportAssetOptions.ForceSynchronousImport);
        }
        if (AssetImporter.GetAtPath(k_TrianglePath) is TextureImporter importer
            && (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || !importer.alphaIsTransparency))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(k_TrianglePath);
    }

    static RectTransform UiObject(string name, RectTransform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static TMP_Text Text(GameObject template, RectTransform parent, string name, string text, Vector2 position, Vector2 size)
    {
        var go = Object.Instantiate(template, parent, false);
        go.name = name;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var label = go.GetComponent<TMP_Text>();
        label.text = text;
        label.richText = true;
        label.enableAutoSizing = false;
        return label;
    }

    #endregion
}
