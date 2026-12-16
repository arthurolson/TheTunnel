using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes the Chiral separation movie's parts (see <see cref="PentamerAssembly"/> and
/// <see cref="MovieDefinition.ChiralSeparation"/>) from the Poliovirus assembly movie's (run Tunnel > Movie > Build
/// Pentamer Assembly first): its plain pentamer and 10 capped ones, and its frozen capsid, each made again in two kinds
/// told apart by the colour of the protein:
/// <list type="bullet">
/// <item>sage green, with the usual magnets;</item>
/// <item>plum, with its magnets reversed (each + where the green ones have a −), so it holds to plum pentamers and is
/// pushed away by green ones.</item>
/// </list>
/// The two colours are muted (about half as saturated as the loops' and darker than the tubes), so the light gold
/// tubes before a capsid closes, and the bright loop colours (every hue round the wheel) after, stand out on both; and
/// they are far enough apart to tell at a glance, also for red-green colour blindness. The report gives the colour
/// differences (CIELAB ΔE) it was chosen by. The pentamers keep the poliovirus pentamer's shape, tubes, red "+" and blue
/// "−" pegs and weight. They are network prefabs (in every list the poliovirus pentamer's toy is in), and the movie goes
/// on the Box and Sphere containers. Runs from Tunnel > Movie > Build Chiral Separation (and Build Containers puts the
/// movie on the containers). Log tag [Movie].
/// </summary>
static class ChiralBuilder
{
    const string k_Folder = "Assets/Tunnel/Movie/Assembly/Chiral";
    const string k_ContainerFolder = "Assets/Tunnel/Containers";

    /// <summary>The movie's name.</summary>
    public const string k_Title = "Chiral separation";

    /// <summary>The two kinds: their names (colours), protein colours, and whether their magnets are reversed.</summary>
    public static readonly (string name, Color colour, bool reversed)[] k_Kinds =
    {
        ("green", new Color(0.25f, 0.45f, 0.27f, 1f), false),
        ("plum", new Color(0.45f, 0.25f, 0.40f, 1f), true),
    };

    /// <summary>Where a kind's plain pentamer (cap 0) or capped pentamer n is saved.</summary>
    public static string PiecePath(string kind, int cap) =>
        $"{k_Folder}/Toy_{PentamerAssembly.k_ChiralMolecule} {kind}{(cap > 0 ? $" cap {cap}" : "")}_Networked.prefab";

    /// <summary>Where a kind's frozen capsid is saved.</summary>
    public static string CapsidPath(string kind) => $"{k_Folder}/Toy_Chiral polio capsid {kind}_Networked.prefab";

    static string MaterialPath(string kind) => $"{k_Folder}/Chiral pentamer {kind}.mat";

    [MenuItem("Tunnel/Movie/Build Chiral Separation")]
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
        Debug.Log($"[Movie] Build Chiral Separation: {report}");
        return report;
    });

    /// <summary>
    /// Puts the Chiral separation movie on a container that has a 3D movie (not a splat-box), with its settings as the
    /// code has them (any already there are replaced) and its two kinds of pentamer and capsid. True if it has it now.
    /// </summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var assembly = container.GetComponents<PentamerAssembly>().FirstOrDefault(a => a.molecule == PentamerAssembly.k_ChiralMolecule);
        if (assembly == null)
            assembly = container.AddComponent<PentamerAssembly>();
        else
        {
            var scratch = new GameObject("Chiral Assembly defaults") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                EditorUtility.CopySerialized(scratch.AddComponent<PentamerAssembly>(), assembly);
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }
        assembly.SetMolecule(PentamerAssembly.k_ChiralMolecule, k_Title);
        GameObject[] Caps(string kind) => Enumerable.Range(1, PentamerBuilder.k_CapCount)
            .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(PiecePath(kind, n))).Where(p => p != null).ToArray();
        var (usual, reversed) = (k_Kinds[0].name, k_Kinds[1].name);
        assembly.Configure(AssetDatabase.LoadAssetAtPath<GameObject>(PiecePath(usual, 0)), Caps(usual), AssetDatabase.LoadAssetAtPath<GameObject>(CapsidPath(usual)));
        assembly.ConfigureReversed(AssetDatabase.LoadAssetAtPath<GameObject>(PiecePath(reversed, 0)), Caps(reversed),
            AssetDatabase.LoadAssetAtPath<GameObject>(CapsidPath(reversed)), usual, reversed);
        return true;
    }

    static string BuildPieces()
    {
        string toyPath = MoleculeLibraryBuilder.ToyPath(PentamerAssembly.k_Molecule);
        var plain = toyPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(toyPath) : null;
        var capsid = AssetDatabase.LoadAssetAtPath<GameObject>(PentamerBuilder.k_CapsidPath);
        var caps = Enumerable.Range(1, PentamerBuilder.k_CapCount).Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(PentamerBuilder.CapPrefabPath(n))).ToList();
        if (plain == null || plain.GetComponent<PentamerCharges>() == null || capsid == null || caps.Any(c => c == null))
            return "no poliovirus pentamers to start from (run Tunnel > Movie > Build Pentamer Assembly)";
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie/Assembly", "Chiral");

        var template = Protein(plain).First().sharedMaterial;
        var made = new List<GameObject>();
        var notes = new List<string>();
        foreach (var (kind, colour, reversed) in k_Kinds)
        {
            var material = PentamerBuilder.SaveMaterial(MoleculeToyGeometry.ColouredMaterial(template, colour, $"Chiral pentamer {kind}"), MaterialPath(kind));
            var pieces = new List<GameObject>();
            for (int cap = 0; cap <= PentamerBuilder.k_CapCount; cap++)
            {
                var source = cap == 0 ? toyPath : PentamerBuilder.CapPrefabPath(cap);
                string path = PiecePath(kind, cap);
                var root = PrefabUtility.LoadPrefabContents(source);
                try
                {
                    foreach (var renderer in Protein(root))
                        renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                    root.GetComponent<PentamerCharges>().SetChiral(PentamerAssembly.k_ChiralMolecule, reversed);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                PentamerBuilder.NewNetworkId(path);
                pieces.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }
            made.AddRange(pieces);

            // Its capsid: the poliovirus capsid, drawn from this kind's pentamers.
            string capsidPath = CapsidPath(kind);
            var capsidRoot = PrefabUtility.LoadPrefabContents(PentamerBuilder.k_CapsidPath);
            try
            {
                var frozen = capsidRoot.GetComponent<PolioCapsid>();
                var reach = new SerializedObject(frozen).FindProperty("m_Reach");
                var reaches = Enumerable.Range(0, reach.arraySize).Select(i => reach.GetArrayElementAtIndex(i).floatValue).ToArray();
                frozen.Configure(pieces.ToArray(), reaches);
                string title = char.ToUpperInvariant(kind[0]) + kind.Substring(1);
                frozen.SetTitles($"{title} poliovirus capsid", $"Patterned {kind} poliovirus capsid", $"{title} polio capsid");
                PrefabUtility.SaveAsPrefabAsset(capsidRoot, capsidPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(capsidRoot);
            }
            PentamerBuilder.NewNetworkId(capsidPath);
            made.Add(AssetDatabase.LoadAssetAtPath<GameObject>(capsidPath));
            notes.Add($"{kind} #{ColorUtility.ToHtmlStringRGB(colour)}{(reversed ? " (magnets reversed)" : "")}: {pieces.Count} pentamers and {System.IO.Path.GetFileNameWithoutExtension(capsidPath)}");
        }
        string listed = PentamerBuilder.Register(plain, made);
        return $"{string.Join("; ", notes)}. {ColourReport()}. {listed}";
    }

    // A pentamer's protein (and a capped one's plate): its drawn parts but the tubes.
    static IEnumerable<MeshRenderer> Protein(GameObject root) =>
        root.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.StartsWith("Tube ") && r.transform.parent?.name != "Charges");

    #region Colours

    /// <summary>
    /// How far each kind's colour is from the nearest tube colour (CIELAB ΔE): the tubes' light gold before a capsid
    /// closes, and the loops' colours after (60 of them, as <see cref="PolioCapsid.LoopColour"/> gives them); and from
    /// each other, also as seen with deuteranopia.
    /// </summary>
    public static (float green, float plum, float apart, float apartDeuteranope) ColourDistances()
    {
        var tubes = new List<Color> { new(0.95f, 0.82f, 0.45f, 1f) };
        for (int i = 0; i < 60; i++)
            tubes.Add(PolioCapsid.LoopColour(i));
        float Nearest(Color c) => tubes.Min(t => DeltaE(c, t));
        var a = k_Kinds[0].colour;
        var b = k_Kinds[1].colour;
        return (Nearest(a), Nearest(b), DeltaE(a, b), Vector3.Distance(Lab(Deuteranope(Linear(a))), Lab(Deuteranope(Linear(b)))));
    }

    static string ColourReport()
    {
        var (green, plum, apart, deuteranope) = ColourDistances();
        return $"colours: green is ΔE {green:0} and plum ΔE {plum:0} from the nearest tube colour (gold before, any loop's after; the poliovirus pentamer's blue is 11), " +
            $"and ΔE {apart:0} from each other ({deuteranope:0} with deuteranopia)";
    }

    public static float DeltaE(Color a, Color b) => Vector3.Distance(Lab(Linear(a)), Lab(Linear(b)));

    static Vector3 Linear(Color c)
    {
        static float L(float x) => x <= 0.04045f ? x / 12.92f : Mathf.Pow((x + 0.055f) / 1.055f, 2.4f);
        return new Vector3(L(c.r), L(c.g), L(c.b));
    }

    // Linear sRGB as a deuteranope sees it (Machado et al. 2009, severity 1).
    static Vector3 Deuteranope(Vector3 c) => new(
        Mathf.Max(0f, 0.367322f * c.x + 0.860646f * c.y - 0.227968f * c.z),
        Mathf.Max(0f, 0.280085f * c.x + 0.672501f * c.y + 0.047413f * c.z),
        Mathf.Max(0f, -0.011820f * c.x + 0.042940f * c.y + 0.968881f * c.z));

    static Vector3 Lab(Vector3 c)
    {
        float x = (0.4124f * c.x + 0.3576f * c.y + 0.1805f * c.z) / 0.95047f;
        float y = 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z;
        float z = (0.0193f * c.x + 0.1192f * c.y + 0.9505f * c.z) / 1.08883f;
        static float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
        return new Vector3(116f * F(y) - 16f, 500f * (F(x) - F(y)), 200f * (F(y) - F(z)));
    }

    #endregion
}
