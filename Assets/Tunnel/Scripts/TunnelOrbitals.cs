using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Debug = UnityEngine.Debug;

/// <summary>
/// The Atorvastatin orbitals movie in a container (chosen on the container's 3D movie menu like the other movies, see
/// <see cref="MovieDefinition.AtorvastatinOrbitals"/>): the drug atorvastatin as a ball-and-stick model in the middle
/// of the container, sized to fit inside it, with one of its molecular orbitals round it as see-through surfaces, blue
/// where the orbital is positive and red where it is negative, as in Mol*'s alpha-orbitals demo.
/// Its own small menu beside the container (see <see cref="TunnelOrbitalPanel"/>, on the side away from the movie menu;
/// anyone can carry it by the bar along its top, for everyone, and let go near a tunnel wall it lies flat on the wall)
/// picks the orbital by its number (0 to 233, as in Mol*; the HOMO, 106, at first) and sets the isosurface level as a
/// multiple of Mol*'s (×0.5 to ×3; at ×1 the surfaces hold 85% of the orbital). A hand that takes the molecule turns it
/// where it is. The orbital, the level and the turn are the same for everyone; works when not connected too.
/// The headset works an orbital out from its basis set when it is chosen (a fraction of a second, off the main thread)
/// and remembers the last few, so the level changes faster; the surfaces are ordinary meshes, light to draw.
/// Log tag [Orbital].
/// </summary>
public class TunnelOrbitals : NetworkBehaviour
{
    [SerializeField]
    [Tooltip("Molecules with orbitals (made by make_orbital_data.py), found by a movie's 'orbitals' name.")]
    TextAsset[] m_Data;

    [SerializeField]
    [Tooltip("The orbital menu shown beside the container (made by Tunnel > Movie > Build Orbitals).")]
    TunnelOrbitalPanel m_PanelPrefab;

    [SerializeField]
    Material m_ModelMaterial;

    [SerializeField]
    [Tooltip("Where the orbital is positive (blue).")]
    Material m_PositiveMaterial;

    [SerializeField]
    [Tooltip("Where the orbital is negative (red).")]
    Material m_NegativeMaterial;

    [SerializeField]
    [Tooltip("How much of the container's smallest side the molecule and its orbitals fill.")]
    float m_Fill = 0.85f;

    [SerializeField]
    [Tooltip("Gap between the container's side and the orbital menu (meters).")]
    float m_PanelGap = 0.04f;

    [SerializeField]
    [Tooltip("The menu let go of with its middle this close to a flat tunnel wall (meters) lies flat on the wall.")]
    float m_PanelSnapDistance = 0.25f;

    /// <summary>The isosurface level, as a multiple of Mol*'s (×1: the surfaces hold 85% of the orbital): the slider's range, in tenths.</summary>
    public const float k_MinLevel = 0.5f, k_MaxLevel = 3f, k_DefaultLevel = 1f;

    /// <summary>How far round each atom's middle the model reaches beyond its atoms, for fitting it in the container (Å).</summary>
    const float k_Margin = 3f;

    // -1: the HOMO (the file's own, whatever it is).
    readonly NetworkVariable<int> m_Orbital = new(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<float> m_Level = new(k_DefaultLevel, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Quaternion> m_Turn = new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // Where someone put the orbital menu, once they have moved it by its bar (until the controls are hidden).
    readonly NetworkVariable<bool> m_PanelMoved = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Vector3> m_PanelPosition = new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Quaternion> m_PanelRotation = new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    bool m_LocalPanelMoved;
    Pose m_LocalPanelPose = Pose.identity;
    bool m_PanelPlacedAtShared;
    UnityEngine.XR.Templates.MRTTabletopAssets.TunnelSegmentGeometry m_PanelWall;
    int m_LocalOrbital = -1;
    float m_LocalLevel = k_DefaultLevel;
    Quaternion m_LocalTurn = Quaternion.identity;

    TunnelContainer m_Container;
    TunnelMovie m_Movie;
    OrbitalData m_Loaded;
    string m_LoadedName;

    GameObject m_View;
    Transform m_ModelTransform;
    Mesh m_ModelMesh, m_SurfaceMesh;
    float m_ModelRadius;
    TunnelOrbitalPanel m_Panel;
    Vector3 m_PanelFacing;

    // The surfaces shown, and the one being worked out.
    int m_ShownOrbital = -2;
    float m_ShownLevel = -1f;
    Task<Result> m_Job;
    readonly List<(int orbital, float[] values, float positive, float negative)> m_Cache = new();
    const int k_Cached = 6;

    // Turning by hand: the hand's and the model's turn when taken, and this headset's turn while it holds it.
    UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor m_TurningBy;
    Quaternion m_HandAtTake, m_ModelAtTake;
    Quaternion m_OwnTurn = Quaternion.identity;
    float m_OwnTurnUntil;
    float m_NextShare;

    class Result
    {
        public int orbital;
        public float level, positive, negative;
        public float[] values;
        public bool cached;
        public OrbitalData.SurfaceMesh positiveMesh, negativeMesh;
        public long milliseconds;
        public Exception error;
    }

    /// <summary>The movie chosen is an orbitals movie whose molecule this container has: the model and its orbitals are shown.</summary>
    public bool active => data != null;

    /// <summary>The molecule and its orbitals the movie chosen shows, or null for a binding movie.</summary>
    public OrbitalData data
    {
        get
        {
            string wanted = m_Movie != null ? m_Movie.definition.orbitals : null;
            if (string.IsNullOrEmpty(wanted))
                return null;
            if (wanted == m_LoadedName)
                return m_Loaded;
            m_LoadedName = wanted;
            m_Loaded = null;
            var asset = m_Data == null ? null : Array.Find(m_Data, d => d != null && string.Equals(d.name, wanted, StringComparison.OrdinalIgnoreCase));
            if (asset == null)
                Debug.LogWarning($"[Orbital] {name}: no orbital data called {wanted} in this build");
            else
            {
                try
                {
                    m_Loaded = OrbitalData.Load(asset);
                    Debug.Log($"[Orbital] {name}: {wanted}: {m_Loaded.atoms.Length} atoms, {m_Loaded.orbitals.Length} orbitals (HOMO {m_Loaded.homo}), " +
                        $"grid {m_Loaded.dims.x}×{m_Loaded.dims.y}×{m_Loaded.dims.z}");
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Orbital] {name}: couldn't read {wanted}: {e.Message}");
                }
            }
            return m_Loaded;
        }
    }

    /// <summary>The orbital shown (0-based, as in Mol*), the same for everyone.</summary>
    public int orbital
    {
        get
        {
            var d = data;
            if (d == null)
                return 0;
            int value = IsSpawned ? m_Orbital.Value : m_LocalOrbital;
            return value < 0 ? Mathf.Max(0, d.homo) : Mathf.Clamp(value, 0, d.orbitals.Length - 1);
        }
    }

    /// <summary>The isosurface level as a multiple of Mol*'s (×0.5 to ×3, in tenths), the same for everyone.</summary>
    public float level => Mathf.Clamp(IsSpawned ? m_Level.Value : m_LocalLevel, k_MinLevel, k_MaxLevel);

    /// <summary>How the molecule is turned in its container, the same for everyone (this headset's own while it turns it).</summary>
    public Quaternion turn => m_TurningBy != null || Time.unscaledTime < m_OwnTurnUntil ? m_OwnTurn : IsSpawned ? m_Turn.Value : m_LocalTurn;

    /// <summary>Whether the surfaces shown are the orbital and level chosen (false while they are worked out).</summary>
    public bool upToDate => active && m_ShownOrbital == orbital && Mathf.Approximately(m_ShownLevel, level) && m_Job == null;

    /// <summary>The absolute levels the surfaces shown are drawn at (NaN for a phase not drawn), their triangles and how long they took.</summary>
    public float shownPositive { get; private set; } = float.NaN;
    public float shownNegative { get; private set; } = float.NaN;
    public int shownTriangles { get; private set; }
    public long shownMilliseconds { get; private set; }

    /// <summary>The model on this headset (null until shown), for tests.</summary>
    public GameObject view => m_View;

    public TunnelOrbitalPanel panel => m_Panel;

    /// <summary>The ball-and-stick model's material (vertex colours, lit), also used by the Click reaction movie.</summary>
    public Material modelMaterial => m_ModelMaterial;

    public TunnelContainer container => m_Container;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
    }

    public override void OnDestroy()
    {
        if (m_Panel != null)
            Destroy(m_Panel.gameObject);
        if (m_View != null)
            Destroy(m_View);
        if (m_ModelMesh != null)
            Destroy(m_ModelMesh);
        if (m_SurfaceMesh != null)
            Destroy(m_SurfaceMesh);
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        // What was chosen before it was shared (a container made while not connected) carries over.
        if (IsServer)
        {
            m_Orbital.Value = m_LocalOrbital;
            m_Level.Value = m_LocalLevel;
            m_Turn.Value = m_LocalTurn;
            if (m_LocalPanelMoved)
                StorePanelPose(m_LocalPanelPose.position, m_LocalPanelPose.rotation);
        }
    }

    #region Settings

    /// <summary>Chooses the orbital shown (0-based), for everyone.</summary>
    public void SetOrbital(int index)
    {
        var d = data;
        if (d != null)
            index = Mathf.Clamp(index, 0, d.orbitals.Length - 1);
        if (IsSpawned)
            SetOrbitalRpc(index);
        else
            m_LocalOrbital = index;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetOrbitalRpc(int index) => m_Orbital.Value = Mathf.Max(0, index);

    /// <summary>Sets the isosurface level (×0.5 to ×3 of Mol*'s, in tenths), for everyone.</summary>
    public void SetLevel(float multiple)
    {
        multiple = Mathf.Clamp(Mathf.Round(multiple * 10f) / 10f, k_MinLevel, k_MaxLevel);
        if (IsSpawned)
            SetLevelRpc(multiple);
        else
            m_LocalLevel = multiple;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetLevelRpc(float multiple) => m_Level.Value = Mathf.Clamp(Mathf.Round(multiple * 10f) / 10f, k_MinLevel, k_MaxLevel);

    /// <summary>Turns the molecule in its container (in the container's own axes), for everyone.</summary>
    public void SetTurn(Quaternion value, bool final)
    {
        value = Normalized(value);
        if (!IsSpawned)
        {
            m_LocalTurn = value;
            return;
        }
        if (final)
            SetTurnRpc(value);
        else
            SetTurnMovingRpc(value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetTurnRpc(Quaternion value) => m_Turn.Value = Normalized(value);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void SetTurnMovingRpc(Quaternion value) => m_Turn.Value = Normalized(value);

    static Quaternion Normalized(Quaternion q)
    {
        float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        return m < 1e-6f ? Quaternion.identity : new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
    }

    /// <summary>A name for an orbital: "HOMO", "LUMO", "HOMO−3", "LUMO+2".</summary>
    public static string Label(int index, int homo)
    {
        if (homo < 0)
            return "";
        if (index == homo)
            return "HOMO";
        if (index == homo + 1)
            return "LUMO";
        return index < homo ? $"HOMO−{homo - index}" : $"LUMO+{index - homo - 1}";
    }

    #endregion

    void Update()
    {
        if (!active)
        {
            if (m_View != null && m_View.activeSelf)
                m_View.SetActive(false);
            if (m_Panel != null && m_Panel.gameObject.activeSelf)
                m_Panel.gameObject.SetActive(false);
            m_TurningBy = null;
            return;
        }
        MakeView();
        if (!m_View.activeSelf)
            m_View.SetActive(true);
        Recompute();
        ShowPanel();
        Turning();
    }

    void LateUpdate()
    {
        if (m_View == null || !m_View.activeSelf || m_Container == null)
            return;
        // In the container's middle, turned with it, the same size whichever way it is turned.
        var t = m_Container.transform;
        var size = t.lossyScale;
        float side = m_Container.shape == TunnelContainer.Shape.Sphere ? Mathf.Abs(size.x) : Mathf.Min(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        float scale = side * 0.5f * m_Fill / Mathf.Max(0.1f, m_ModelRadius);
        m_View.transform.SetPositionAndRotation(t.position, t.rotation * turn);
        m_View.transform.localScale = Vector3.one * scale;
        RidePanelWithWall();
        if (m_Panel == null || !m_Panel.gameObject.activeSelf || m_Panel.ownPose)
            return;
        if (panelMoved)
            FollowSharedPose();
        else
        {
            m_PanelPlacedAtShared = false;
            PlacePanel(false);
        }
    }

    #region The model

    // The model: the ball-and-stick molecule and the orbital's surfaces, in ångströms, scaled to fit the container.
    void MakeView()
    {
        if (m_View != null)
            return;
        var d = data;
        m_View = new GameObject($"{name.Replace("(Clone)", "")} Orbitals");
        m_ModelMesh = BallAndStick(d);
        m_ModelMesh.name = $"{d.name} ball and stick";
        m_ModelRadius = 0f;
        foreach (var atom in d.atoms)
            m_ModelRadius = Mathf.Max(m_ModelRadius, d.ToModel(atom.bohr).magnitude);
        m_ModelRadius += k_Margin;

        var model = new GameObject("Ball and Stick");
        model.transform.SetParent(m_View.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = m_ModelMesh;
        var modelRenderer = model.AddComponent<MeshRenderer>();
        modelRenderer.sharedMaterial = m_ModelMaterial;
        modelRenderer.shadowCastingMode = ShadowCastingMode.Off;
        m_ModelTransform = model.transform;

        var surfaces = new GameObject("Orbital");
        surfaces.transform.SetParent(m_View.transform, false);
        m_SurfaceMesh = new Mesh { name = $"{d.name} orbital", indexFormat = IndexFormat.UInt32 };
        m_SurfaceMesh.MarkDynamic();
        surfaces.AddComponent<MeshFilter>().sharedMesh = m_SurfaceMesh;
        var surfaceRenderer = surfaces.AddComponent<MeshRenderer>();
        surfaceRenderer.sharedMaterials = new[] { m_PositiveMaterial, m_NegativeMaterial };
        surfaceRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // Taken by a hand (or a laser) to turn it: a ball round the molecule that pushes nothing.
        var ball = m_View.AddComponent<SphereCollider>();
        ball.radius = m_ModelRadius * 0.8f;
        ball.excludeLayers = ~0;
        var body = m_View.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var interactable = m_View.AddComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(OnTaken);
        interactable.selectExited.AddListener(OnLetGo);
        m_ShownOrbital = -2;
        Debug.Log($"[Orbital] {name}: showing {d.name}, {m_ModelMesh.triangles.Length / 3} triangles in its ball-and-stick model");
    }

    // Element colours as Mol*'s element-symbol theme (CPK).
    static Color ElementColour(int element) => element switch
    {
        1 => new Color(0.95f, 0.95f, 0.95f),
        6 => new Color(0.56f, 0.56f, 0.56f),
        7 => new Color(0.19f, 0.31f, 0.97f),
        8 => new Color(1f, 0.05f, 0.05f),
        9 => new Color(0.56f, 0.88f, 0.31f),
        15 => new Color(1f, 0.5f, 0f),
        16 => new Color(1f, 1f, 0.19f),
        17 => new Color(0.12f, 0.94f, 0.12f),
        _ => new Color(1f, 0.08f, 0.58f),
    };

    // A fifth of each element's van der Waals radius (Å): hydrogens small, the rest about the same.
    static float AtomRadius(int element) => 0.2f * element switch
    {
        1 => 1.1f, 6 => 1.7f, 7 => 1.55f, 8 => 1.52f, 9 => 1.47f, 15 => 1.8f, 16 => 1.8f, 17 => 1.75f, _ => 1.6f,
    };

    const float k_BondRadius = 0.12f, k_DoubleBondRadius = 0.075f, k_DoubleBondGap = 0.13f;

    /// <summary>
    /// The molecule's ball-and-stick mesh (ångströms, in the model's axes): a ball per atom and a stick per bond, each
    /// half in its atom's colour; a double bond is two thinner sticks side by side in the plane of a neighbour.
    /// </summary>
    public static Mesh BallAndStick(OrbitalData d)
    {
        var positions = new Vector3[d.atoms.Length];
        var elements = new int[d.atoms.Length];
        for (int a = 0; a < d.atoms.Length; a++)
        {
            positions[a] = d.ToModel(d.atoms[a].bohr);
            elements[a] = d.atoms[a].element;
        }
        var bonds = new int[d.bonds.Length * 3];
        for (int i = 0; i < d.bonds.Length; i++)
        {
            bonds[i * 3] = d.bonds[i].a;
            bonds[i * 3 + 1] = d.bonds[i].b;
            bonds[i * 3 + 2] = d.bonds[i].order;
        }
        return BallAndStick(positions, elements, bonds, null);
    }

    /// <summary>
    /// A ball-and-stick mesh from atoms (positions in ångströms, elements by atomic number) and bonds (a, b, order
    /// triples): a ball per atom and a stick per bond, each half in its atom's colour (its element's, or the colour given
    /// for it; a colour with alpha 0 means its element's); a double bond is two thinner sticks, a triple bond three.
    /// </summary>
    public static Mesh BallAndStick(Vector3[] positions, int[] elements, int[] bonds, Color[] colours)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var vertexColours = new List<Color>();
        var triangles = new List<int>();
        var (ballVertices, ballTriangles) = Icosphere(2);
        Color ColourOf(int a) => colours != null && a < colours.Length && colours[a].a > 0f ? colours[a] : ElementColour(elements[a]);
        for (int a = 0; a < positions.Length; a++)
        {
            float r = AtomRadius(elements[a]);
            var colour = ColourOf(a);
            int start = vertices.Count;
            foreach (var v in ballVertices)
            {
                vertices.Add(positions[a] + v * r);
                normals.Add(v);
                vertexColours.Add(colour);
            }
            foreach (int i in ballTriangles)
                triangles.Add(start + i);
        }
        for (int i = 0; i + 2 < bonds.Length; i += 3)
        {
            int ia = bonds[i], ib = bonds[i + 1], order = bonds[i + 2];
            var a = positions[ia];
            var b = positions[ib];
            var ca = ColourOf(ia);
            var cb = ColourOf(ib);
            var middle = (a + b) * 0.5f;
            if (order >= 2)
            {
                var side = SideOf(positions, bonds, ia, ib);
                var offsets = order >= 3 ? new[] { -1.2f, 0f, 1.2f } : new[] { -1f, 1f };
                foreach (float s in offsets)
                {
                    var offset = side * (k_DoubleBondGap * s);
                    Stick(vertices, normals, vertexColours, triangles, a + offset, middle + offset, k_DoubleBondRadius, ca);
                    Stick(vertices, normals, vertexColours, triangles, middle + offset, b + offset, k_DoubleBondRadius, cb);
                }
            }
            else
            {
                Stick(vertices, normals, vertexColours, triangles, a, middle, k_BondRadius, ca);
                Stick(vertices, normals, vertexColours, triangles, middle, b, k_BondRadius, cb);
            }
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(vertexColours);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Across a multiple bond, in the plane of a neighbouring atom (so the sticks are seen side by side, as drawn).
    static Vector3 SideOf(Vector3[] positions, int[] bonds, int ia, int ib)
    {
        var axis = (positions[ib] - positions[ia]).normalized;
        for (int i = 0; i + 2 < bonds.Length; i += 3)
        {
            int oa = bonds[i], ob = bonds[i + 1];
            int neighbour = oa == ia && ob != ib ? ob : ob == ia && oa != ib ? oa
                : oa == ib && ob != ia ? ob : ob == ib && oa != ia ? oa : -1;
            if (neighbour < 0)
                continue;
            var side = Vector3.ProjectOnPlane(positions[neighbour] - positions[ia], axis);
            if (side.sqrMagnitude > 1e-4f)
                return side.normalized;
        }
        var any = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right);
        return any.normalized;
    }

    internal static void Stick(List<Vector3> vertices, List<Vector3> normals, List<Color> colours, List<int> triangles, Vector3 from, Vector3 to, float radius, Color colour)
    {
        const int sides = 10;
        var axis = (to - from).normalized;
        var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        var w = Vector3.Cross(axis, u);
        int start = vertices.Count;
        for (int s = 0; s < sides; s++)
        {
            float angle = s * Mathf.PI * 2f / sides;
            var n = u * Mathf.Cos(angle) + w * Mathf.Sin(angle);
            vertices.Add(from + n * radius);
            vertices.Add(to + n * radius);
            normals.Add(n);
            normals.Add(n);
            colours.Add(colour);
            colours.Add(colour);
        }
        for (int s = 0; s < sides; s++)
        {
            int a = start + s * 2, b = start + ((s + 1) % sides) * 2;
            // Facing out: Cross(b - a, c - a) along n.
            triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
            triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
        }
        // Wound so each triangle faces out (checked once: flip both if the first faces in).
        int first = triangles.Count - sides * 6;
        var t0 = vertices[triangles[first]];
        var cross = Vector3.Cross(vertices[triangles[first + 1]] - t0, vertices[triangles[first + 2]] - t0);
        if (Vector3.Dot(cross, normals[triangles[first]]) < 0f)
            for (int i = first; i < triangles.Count; i += 3)
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
    }

    // A unit sphere from an icosahedron split this many times (2: 162 vertices, 320 triangles), facing out.
    internal static (List<Vector3>, List<int>) Icosphere(int splits)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        };
        for (int i = 0; i < v.Count; i++)
            v[i] = v[i].normalized;
        var f = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        for (int s = 0; s < splits; s++)
        {
            var middles = new Dictionary<long, int>();
            int Middle(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!middles.TryGetValue(key, out int m))
                {
                    m = v.Count;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    middles[key] = m;
                }
                return m;
            }
            var next = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            f = next;
        }
        for (int i = 0; i < f.Count; i += 3)
            if (Vector3.Dot(Vector3.Cross(v[f[i + 1]] - v[f[i]], v[f[i + 2]] - v[f[i]]), v[f[i]]) < 0f)
                (f[i + 1], f[i + 2]) = (f[i + 2], f[i + 1]);
        return (v, f);
    }

    #endregion

    #region Working out the surfaces

    // When the orbital or the level chosen isn't what is shown, works it out off the main thread (one at a time; the
    // latest choice is taken up when the one being worked out is done).
    void Recompute()
    {
        if (m_Job != null)
        {
            if (!m_Job.IsCompleted)
                return;
            var result = m_Job.Result;
            m_Job = null;
            Apply(result);
        }
        int wanted = orbital;
        float wantedLevel = level;
        if (m_ShownOrbital == wanted && Mathf.Approximately(m_ShownLevel, wantedLevel))
            return;
        var d = data;
        var cached = m_Cache.Find(c => c.orbital == wanted);
        float[] values = cached.values;
        m_Job = Task.Run(() =>
        {
            var result = new Result { orbital = wanted, level = wantedLevel, cached = values != null };
            var clock = Stopwatch.StartNew();
            try
            {
                if (values == null)
                {
                    values = new float[d.pointCount];
                    d.Evaluate(wanted, values);
                    (result.positive, result.negative) = OrbitalData.IsoValues(values);
                }
                else
                {
                    result.positive = cached.positive;
                    result.negative = cached.negative;
                }
                result.values = values;
                // The two phases side by side.
                Parallel.Invoke(
                    () => result.positiveMesh = d.Surface(values, result.positive * wantedLevel, 1),
                    () => result.negativeMesh = d.Surface(values, -result.negative * wantedLevel, -1));
            }
            catch (Exception e)
            {
                result.error = e;
            }
            result.milliseconds = clock.ElapsedMilliseconds;
            return result;
        });
    }

    void Apply(Result result)
    {
        if (result.error != null)
        {
            Debug.LogWarning($"[Orbital] {name}: couldn't work out orbital {result.orbital}: {result.error}");
            m_ShownOrbital = result.orbital;
            m_ShownLevel = result.level;
            return;
        }
        if (!result.cached)
        {
            m_Cache.RemoveAll(c => c.orbital == result.orbital);
            m_Cache.Add((result.orbital, result.values, result.positive, result.negative));
            if (m_Cache.Count > k_Cached)
                m_Cache.RemoveAt(0);
        }
        var p = result.positiveMesh;
        var n = result.negativeMesh;
        var vertices = new List<Vector3>(p.vertices.Count + n.vertices.Count);
        vertices.AddRange(p.vertices);
        vertices.AddRange(n.vertices);
        var normals = new List<Vector3>(vertices.Count);
        normals.AddRange(p.normals);
        normals.AddRange(n.normals);
        var negativeTriangles = new List<int>(n.triangles.Count);
        foreach (int i in n.triangles)
            negativeTriangles.Add(i + p.vertices.Count);
        m_SurfaceMesh.Clear();
        m_SurfaceMesh.subMeshCount = 2;
        m_SurfaceMesh.SetVertices(vertices);
        m_SurfaceMesh.SetNormals(normals);
        m_SurfaceMesh.SetTriangles(p.triangles, 0, false);
        m_SurfaceMesh.SetTriangles(negativeTriangles, 1, false);
        m_SurfaceMesh.RecalculateBounds();
        m_ShownOrbital = result.orbital;
        m_ShownLevel = result.level;
        shownPositive = float.IsNaN(result.positive) ? float.NaN : result.positive * result.level;
        shownNegative = float.IsNaN(result.negative) ? float.NaN : result.negative * result.level;
        shownTriangles = (p.triangles.Count + n.triangles.Count) / 3;
        shownMilliseconds = result.milliseconds;
        var d = data;
        Debug.Log($"[Orbital] {name}: orbital {result.orbital} ({Label(result.orbital, d.homo)}, {d.orbitals[result.orbital].energy:0.0000} Ha) at ×{result.level:0.0}: " +
            $"+{shownPositive:0.0000} / {shownNegative:0.0000}, {shownTriangles} triangles, {result.milliseconds} ms{(result.cached ? " (orbital remembered)" : "")}");
    }

    /// <summary>For tests: waits here (on the main thread) until the surfaces shown are the orbital and level chosen.</summary>
    public void FinishNow()
    {
        for (int i = 0; i < 4 && active && !upToDate; i++)
        {
            m_Job?.Wait();
            Recompute();
        }
    }

    #endregion

    #region Turning by hand

    void OnTaken(SelectEnterEventArgs args)
    {
        m_TurningBy = args.interactorObject;
        m_HandAtTake = m_TurningBy.GetAttachTransform(args.interactableObject).rotation;
        m_ModelAtTake = m_View.transform.rotation;
        m_OwnTurn = turn;
        m_NextShare = 0f;
        Debug.Log($"[Orbital] {name}: taken in hand to turn it");
    }

    void OnLetGo(SelectExitEventArgs args)
    {
        if (args.interactorObject != m_TurningBy)
            return;
        m_TurningBy = null;
        m_OwnTurnUntil = Time.unscaledTime + 1f;
        SetTurn(m_OwnTurn, true);
    }

    // While held, it turns as the hand turns, where it is (it stays in the container's middle).
    void Turning()
    {
        if (m_TurningBy == null || m_Container == null)
            return;
        var hand = m_TurningBy.GetAttachTransform(m_View.GetComponent<XRSimpleInteractable>()).rotation;
        var world = hand * Quaternion.Inverse(m_HandAtTake) * m_ModelAtTake;
        m_OwnTurn = Normalized(Quaternion.Inverse(m_Container.transform.rotation) * world);
        if (Time.unscaledTime >= m_NextShare)
        {
            m_NextShare = Time.unscaledTime + 1f / 15f;
            SetTurn(m_OwnTurn, false);
        }
    }

    #endregion

    #region Menu

    void ShowPanel()
    {
        bool want = m_Movie != null && m_Movie.controlsShown;
        if (!want)
        {
            if (m_Panel != null && m_Panel.gameObject.activeSelf)
                m_Panel.gameObject.SetActive(false);
            // Hidden, it goes back beside the container next time it's shown (as the movie menu does).
            if (panelMoved && (!IsSpawned || IsServer))
            {
                if (IsSpawned)
                    m_PanelMoved.Value = false;
                else
                    m_LocalPanelMoved = false;
            }
            return;
        }
        if (m_Panel == null)
        {
            if (m_PanelPrefab == null)
                return;
            m_Panel = Instantiate(m_PanelPrefab);
            m_Panel.name = $"{name.Replace("(Clone)", "")} Orbital Menu";
            m_Panel.Bind(this);
            m_PanelFacing = Vector3.zero;
        }
        if (!m_Panel.gameObject.activeSelf)
        {
            m_Panel.gameObject.SetActive(true);
            m_PanelPlacedAtShared = false;
            if (!panelMoved)
                PlacePanel(true);
        }
    }

    /// <summary>Whether someone has moved the orbital menu by its bar (it then stays where they put it, for everyone).</summary>
    public bool panelMoved => IsSpawned ? m_PanelMoved.Value : m_LocalPanelMoved;

    /// <summary>Where the orbital menu was put (meaningful once <see cref="panelMoved"/>).</summary>
    public Pose panelPose => IsSpawned ? new Pose(m_PanelPosition.Value, m_PanelRotation.Value) : m_LocalPanelPose;

    /// <summary>
    /// Shares where the orbital menu is now, for everyone: while it's carried (often, and it may be skipped) and where
    /// it's let go (always arrives). It stays there from then on, until the controls are hidden.
    /// </summary>
    public void SetPanelPose(Pose pose, bool final)
    {
        if (!IsSpawned)
        {
            m_LocalPanelMoved = true;
            m_LocalPanelPose = pose;
            return;
        }
        if (final)
            PanelPoseRpc(pose.position, pose.rotation);
        else
            PanelPoseMovingRpc(pose.position, pose.rotation);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void PanelPoseRpc(Vector3 position, Quaternion rotation) => StorePanelPose(position, rotation);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void PanelPoseMovingRpc(Vector3 position, Quaternion rotation) => StorePanelPose(position, rotation);

    void StorePanelPose(Vector3 position, Quaternion rotation)
    {
        m_PanelPosition.Value = position;
        m_PanelRotation.Value = rotation;
        m_PanelMoved.Value = true;
    }

    /// <summary>
    /// Where the orbital menu, let go of here, lies: flat on a tunnel wall if its middle (bar included) is within 25 cm
    /// of one (see <see cref="TunnelWallSnap"/>), else where it is. True if it went onto a wall.
    /// </summary>
    public bool SnapPanel(out Pose pose)
    {
        var t = m_Panel.transform;
        pose = new Pose(t.position, t.rotation);
        var middle = t.TransformPoint(new Vector3(0f, m_Panel.centreOffset, 0f));
        if (!TunnelWallSnap.TryFind(middle, new Vector2(m_Panel.width * 0.5f, m_Panel.totalHeight * 0.5f), m_Panel.back, m_PanelSnapDistance, out var onWall, out var wall))
            return false;
        pose = new Pose(onWall.position - onWall.rotation * new Vector3(0f, m_Panel.centreOffset, 0f), onWall.rotation);
        Debug.Log($"[Orbital] {name}: orbital menu set flat on the wall of {wall.name} at {pose.position.y:F2} m");
        return true;
    }

    // Moved by someone: the menu goes where they put it (gliding there while it's being carried).
    void FollowSharedPose()
    {
        var pose = panelPose;
        var t = m_Panel.transform;
        if (!m_PanelPlacedAtShared || (t.position - pose.position).sqrMagnitude > 1f)
        {
            m_PanelPlacedAtShared = true;
            t.SetPositionAndRotation(pose.position, pose.rotation);
        }
        else
        {
            float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
            t.SetPositionAndRotation(Vector3.Lerp(t.position, pose.position, k), Quaternion.Slerp(t.rotation, pose.rotation, k));
        }
    }

    // A menu laid flat on a tunnel wall goes with the tunnel when someone moves it (see TunnelWallRide): the host (or
    // this headset, not connected) moves where it was put by as much.
    void RidePanelWithWall()
    {
        if (m_Panel == null || !panelMoved || m_Panel.ownPose || (IsSpawned && !IsServer))
        {
            m_PanelWall = null;
            return;
        }
        if (m_PanelWall != null && TunnelWallRide.Moved(m_PanelWall, out var move))
        {
            var pose = panelPose;
            var position = move.MultiplyPoint3x4(pose.position);
            var rotation = move.rotation * pose.rotation;
            if (IsSpawned)
                StorePanelPose(position, rotation);
            else
                m_LocalPanelPose = new Pose(position, rotation);
            return;
        }
        m_PanelWall = PanelWallAt(panelPose);
    }

    // The wall a menu at this pose lies flat on (as SnapPanel lays it), or null.
    UnityEngine.XR.Templates.MRTTabletopAssets.TunnelSegmentGeometry PanelWallAt(Pose pose)
    {
        var middle = pose.position + pose.rotation * new Vector3(0f, m_Panel.centreOffset, 0f);
        if (!TunnelWallSnap.TryFind(middle, new Vector2(m_Panel.width * 0.5f, m_Panel.totalHeight * 0.5f), m_Panel.back, 0.05f, out var onWall, out var wall))
            return null;
        var snapped = onWall.position - onWall.rotation * new Vector3(0f, m_Panel.centreOffset, 0f);
        return (snapped - pose.position).sqrMagnitude < 1e-4f && Quaternion.Angle(onWall.rotation, pose.rotation) < 2f ? wall : null;
    }

    /// <summary>
    /// Beside the container, on its right as whoever looks at it sees it (the movie menu is on its left), half way up,
    /// facing them. On a mixed reality box set into a wall it lies flat on the wall, right of the box's front.
    /// </summary>
    public void PlacePanel(bool snap)
    {
        if (m_Panel == null || !m_Panel.gameObject.activeSelf || m_Container == null)
            return;
        var t = m_Container.transform;
        var half = t.lossyScale * 0.5f;
        float Extent(Vector3 direction) => m_Container.shape == TunnelContainer.Shape.Sphere
            ? Mathf.Abs(half.x)
            : Mathf.Abs(Vector3.Dot(t.right, direction) * half.x) + Mathf.Abs(Vector3.Dot(t.up, direction) * half.y) + Mathf.Abs(Vector3.Dot(t.forward, direction) * half.z);
        float halfWidth = m_Panel.width * 0.5f;
        if (m_Container.isSetInWall)
        {
            var normal = m_Container.frontNormal;
            var right = -Vector3.Cross(Vector3.up, normal).normalized;
            var front = t.position + normal * Extent(normal);
            m_Panel.transform.SetPositionAndRotation(front + right * (Extent(right) + m_PanelGap + halfWidth) + normal * 0.01f,
                Quaternion.LookRotation(-normal, Vector3.up));
            return;
        }
        var head = Camera.main != null ? Camera.main.transform.position : t.position - t.forward;
        var toHead = head - t.position;
        toHead.y = 0f;
        if (toHead.sqrMagnitude > 1e-4f)
        {
            toHead.Normalize();
            m_PanelFacing = snap || m_PanelFacing == Vector3.zero ? toHead : Vector3.Slerp(m_PanelFacing, toHead, 1f - Mathf.Exp(-3f * Time.deltaTime)).normalized;
        }
        var facing = m_PanelFacing != Vector3.zero ? m_PanelFacing : -t.forward;
        var side = -Vector3.Cross(Vector3.up, facing).normalized; // their right
        m_Panel.transform.SetPositionAndRotation(t.position + side * (Extent(side) + m_PanelGap + halfWidth), Quaternion.LookRotation(-facing, Vector3.up));
    }

    #endregion

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Orbitals.</summary>
    public void Configure(TextAsset[] data, TunnelOrbitalPanel panel, Material model, Material positive, Material negative)
    {
        m_Data = data;
        m_PanelPrefab = panel;
        m_ModelMaterial = model;
        m_PositiveMaterial = positive;
        m_NegativeMaterial = negative;
    }
#endif
}
