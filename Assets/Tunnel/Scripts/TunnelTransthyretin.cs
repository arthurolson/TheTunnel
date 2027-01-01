using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Random = UnityEngine.Random;

/// <summary>
/// The Tafamidis and transthyretin movie in a container (chosen on the 3D movie menu's picker, see
/// <see cref="MovieDefinition.TafamidisTransthyretin"/>): how the drug from Jeffery W. Kelly's lab at Scripps Research
/// prevents transthyretin amyloidosis.
/// Transthyretin (TTR) drifts about as it does in the blood: four copies of one protein held together, all the same
/// yellow-orange, with a darker seam where they meet (the surface of PDB 2QGB). Now and then one falls apart, first into
/// its two pairs and then into single copies: the slow step that sets the pace of the disease. They turn more orange as
/// they go. A single copy fades into one that has lost its shape, which joins an amyloid fibril on the container's floor
/// and fades into one more layer of it (the fold seen in patients' hearts, PDB 9PX6). A new transthyretin soon takes the
/// lost one's place, as the liver keeps making it.
/// The movie menu's check row lets tafamidis in: small lime molecules that go into the two sites between the pairs (PDB
/// 3TCT), lighting them up. A transthyretin that holds one hardly ever falls apart, so hardly any new amyloid is made;
/// the amyloid already there stays. Taken away again, the disease goes on.
/// Its own menu's sliders set how much transthyretin and tafamidis there is, how easily transthyretin falls apart (from
/// steady to a mutant) and how fast it all goes. Above the container a graph draws the amyloid as it grows, lime from
/// where tafamidis came in, with the run before it left as a faint line to compare.
/// A hand (or a laser) can take any molecule and move it, for everyone: tafamidis brought to one of the sites goes in.
/// Speeded up and simplified to be watched, not measured: in the blood a transthyretin lasts for many hours before it
/// falls apart, most copies find each other again, and the misfolded shape in between is drawn, not a structure.
/// The host moves the molecules and shares where they are ten times a second; works when not connected too. Log tag [TTR].
/// </summary>
public class TunnelTransthyretin : NetworkBehaviour
{
    /// <summary>The <see cref="MovieDefinition.reaction"/> of this movie.</summary>
    public const string k_Reaction = "TTR";

    /// <summary>How many transthyretins and tafamidis there are until the menu says otherwise, and at most (more would hold the headset's frame rate down).</summary>
    public const int k_DefaultTetramers = 6, k_MaxTetramers = 10, k_DefaultDrugs = 12, k_MaxDrugs = 20;

    /// <summary>How easily it falls apart (10 to 100: at the most, two and a half times as easily as usual) and how fast it all goes (%).</summary>
    public const int k_DefaultUnsteady = 40, k_DefaultSpeed = 50, k_MinPercent = 10, k_MaxPercent = 100;

    /// <summary>
    /// The copies in the amyloid at Start, in one fibril at most, and in all. Transthyretin adds four copies at a time,
    /// so what Start leaves room for must be a number of fours, or the amyloid stops short and is never full.
    /// </summary>
    public const int k_Seed = 8, k_LayersPerFibril = 80, k_Fibrils = 2, k_MaxLayers = k_LayersPerFibril * k_Fibrils;

    /// <summary>The menu's settings.</summary>
    public enum Setting : byte { Transthyretin, Tafamidis, Unsteady, Speed }

    /// <summary>What is in the container (besides the amyloid): whole transthyretin, a pair of copies, one copy, one that has lost its shape, tafamidis.</summary>
    public enum Kind : byte { Tetramer, Dimer, Copy, Misfolded, Drug }

    // How often one transthyretin falls apart (per second, at the default settings), and how much less often with
    // tafamidis in one of its sites or both.
    const float k_FallsApart = 1f / 30f;
    static readonly float[] k_Held = { 1f, 0.04f, 0.04f, 0.02f };

    // How long a pair stays together, and a single copy keeps its shape (seconds at the default speed), and how long
    // until a new transthyretin takes a lost one's place.
    const float k_PairLasts = 2.6f, k_CopyLasts = 3.6f, k_NewAfter = 3f;

    // How long a copy takes to fade into its misfolded shape, and that into a layer of the amyloid (seconds at the
    // default speed).
    const float k_FoldFade = 1.8f, k_JoinFade = 1.4f;

    // Folded copies' colour in a whole transthyretin (the meshes' own: FOLDED in make_meshes.py), a pair and a single copy.
    static readonly Color k_Whole = new Color32(250, 186, 58, 255), k_Pair = new Color32(248, 156, 44, 255), k_Single = new Color32(243, 128, 36, 255);

    // A free site draws tafamidis from this far (Å), and takes it this close to its mouth, which is this far along the
    // channel from the middle.
    const float k_SitePull = 110f, k_SiteReach = 16f, k_Mouth = 30f;

    // The second site holds tafamidis more loosely than the first (about 200 nM against 2 nM): it takes one less often.
    const float k_SecondSite = 0.35f;

    // Free tafamidis is drawn this much bigger than the rest, to be seen; it comes to its true size as it goes in.
    const float k_FreeDrugSize = 2f;

    // How far each kind reaches from its middle (Å), for bumping, and its mass (copies) for its speed.
    static readonly float[] k_Reach = { 33f, 27f, 21f, 17f, 11f };
    static readonly float[] k_Mass = { 4f, 2.4f, 1.4f, 1.2f, 0.7f };

    // The amyloid fibril's thickness (Å from its axis).
    const float k_FibrilReach = 42f;

    [SerializeField]
    [Tooltip("Metres per ångström, as a share of the container's smallest side (0.00198: 0.9 mm per Å in a 45 cm box, a transthyretin 7 cm across).")]
    float m_ScalePerSide = k_ScalePerSide;

    /// <summary>The scale the containers are built with (see TransthyretinBuilder).</summary>
    public const float k_ScalePerSide = 0.00198f;

    [SerializeField]
    [Tooltip("Speed of a single copy at room temperature and the default speed, as a share of the container's smallest side per second.")]
    float m_Speed = 0.22f;

    [SerializeField] Material m_Material;
    [SerializeField] Material m_FlashMaterial;
    [SerializeField]
    [Tooltip("The molecules' look, see-through by its tint's alpha: for a shape fading into another.")]
    Material m_FadeMaterial;
    [SerializeField] Material m_GraphMaterial;
    [SerializeField] Material m_LineMaterial;

    [SerializeField]
    [Tooltip("Whole transthyretin with neither site taken, site 1, site 2, both (its surface is lit lime round a taken site).")]
    Mesh[] m_Tetramers = new Mesh[0];
    [SerializeField] Mesh[] m_Dimers = new Mesh[0];
    [SerializeField] Mesh[] m_Copies = new Mesh[0];
    [SerializeField] Mesh m_Misfolded, m_Drug;
    [SerializeField]
    [Tooltip("A whole fibril, its layers in the order they join (the middle one, then one at each end by turns), and the end it shows.")]
    Mesh m_Fibril;
    [SerializeField] Mesh m_FibrilEnd;
    [SerializeField]
    [Tooltip("One layer of the fibril, about its own middle: a new one, while it fades in.")]
    Mesh m_FibrilLayer;
    [SerializeField] Vector3[] m_SitePlaces = new Vector3[2];
    [SerializeField] Quaternion[] m_SiteTurns = new Quaternion[2];
    [SerializeField] Vector3[] m_DimerPlaces = new Vector3[2];
    [SerializeField] Vector3[] m_CopyPlaces = new Vector3[4];
    [SerializeField] float m_Rise = 4.85f, m_Twist = 1.26f;

    /// <summary>One molecule in the container, as shared: where it is in the container's frame (metres, not scaled with it) and how it is turned.</summary>
    public struct Particle : INetworkSerializable, IEquatable<Particle>
    {
        public ushort id;
        public byte kind;
        /// <summary>A transthyretin: the sites taken (1, 2 or both). A pair: which (0, 1). A copy: which (0 to 3).</summary>
        public byte detail;
        public Vector3 position;
        public Quaternion rotation;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref kind);
            serializer.SerializeValue(ref detail);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotation);
        }

        public bool Equals(Particle other) => id == other.id && kind == other.kind && detail == other.detail && position == other.position && rotation == other.rotation;
    }

    NetworkList<Particle> m_Shared;
    // The graph: the copies in the amyloid at each step, with k_DrugIn set while tafamidis was in; this run and the last.
    NetworkList<ushort> m_Curve, m_Before;
    const ushort k_DrugIn = 0x8000;
    const int k_CurvePoints = 120;
    readonly NetworkVariable<float> m_CurveStep = new(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<float> m_BeforeStep = new(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<ushort> m_Layers = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<ushort> m_Fallen = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_TetramerCount = new(k_DefaultTetramers, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_DrugCount = new(k_DefaultDrugs, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_UnsteadyPercent = new(k_DefaultUnsteady, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_SpeedPercent = new(k_DefaultSpeed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // The same on the host, and on this headset while not connected.
    readonly int[] m_LocalSettings = { k_DefaultTetramers, k_DefaultDrugs, k_DefaultUnsteady, k_DefaultSpeed };
    readonly List<ushort> m_CurveHere = new(), m_BeforeHere = new();
    float m_StepHere = 1f, m_BeforeStepHere = 1f;
    int m_LayersHere, m_FallenHere;

    class Live
    {
        public Particle p;
        public Vector3 velocity, spin;
        public float left; // seconds until it changes (a pair, a copy)
        public float age;
        public float heldUntil;
    }
    readonly List<Live> m_Live = new();
    readonly HashSet<long> m_Tried = new();
    ushort m_NextId = 1;
    float m_NextShare, m_NewClock, m_SampleClock, m_ActiveSince = -1f;
    bool m_Filled;

    // What this headset shows: one object per molecule, by id.
    class Shown
    {
        public GameObject go;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public float turned; // how long it has been this kind here (for its colour)
        public MeshRenderer old; // the folded copy it was, fading away over it
        public float oldFor;
        public byte kind = 255, detail;
        public Vector3 position;
        public Quaternion rotation;
        public float pulse;
        public readonly GameObject[] drugs = new GameObject[2];
        public readonly float[] dockedFor = new float[2];
        public IXRSelectInteractor heldBy;
        public Vector3 holdOffset, handVelocity;
        public Quaternion holdTurn;
        public float nextSend;
    }
    readonly Dictionary<ushort, Shown> m_Shown = new();
    readonly List<ushort> m_Gone = new();

    TunnelContainer m_Container;
    TunnelMovie m_Movie;
    float m_LastLog;

    /// <summary>The movie chosen is this one: its molecules are shown here.</summary>
    public bool active => m_Movie != null && m_Movie.definition.transthyretin;

    /// <summary>Whether tafamidis is let in (the movie menu's check row, shared).</summary>
    public bool drugIn => m_Movie != null && m_Movie.showSites;

    /// <summary>How many copies the amyloid holds now.</summary>
    public int amyloid => IsSpawned ? m_Layers.Value : m_LayersHere;

    /// <summary>How many transthyretins have fallen apart since Start.</summary>
    public int fallenApart => IsSpawned ? m_Fallen.Value : m_FallenHere;

    /// <summary>The amyloid fills the container's floor: nothing more joins it until it is played again.</summary>
    public bool full => amyloid >= k_MaxLayers;

    bool runsHere => !IsSpawned || IsServer;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
        m_Shared = new NetworkList<Particle>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        m_Curve = new NetworkList<ushort>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        m_Before = new NetworkList<ushort>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    }

    public override void OnDestroy()
    {
        HideAll();
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer)
            return;
        // What was here before it was shared (not connected) carries over.
        for (int i = 0; i < m_LocalSettings.Length; i++)
            Variable((Setting)i).Value = (byte)m_LocalSettings[i];
        m_Layers.Value = (ushort)m_LayersHere;
        m_Fallen.Value = (ushort)m_FallenHere;
        ShareCurves();
        Share();
    }

    #region Its menu's settings

    NetworkVariable<byte> Variable(Setting setting) => setting switch
    {
        Setting.Transthyretin => m_TetramerCount,
        Setting.Tafamidis => m_DrugCount,
        Setting.Unsteady => m_UnsteadyPercent,
        _ => m_SpeedPercent,
    };

    /// <summary>One of the menu's settings, as shared (or here, not connected).</summary>
    public int Get(Setting setting) => IsSpawned ? Variable(setting).Value : m_LocalSettings[(int)setting];

    /// <summary>The lowest and highest a setting can be.</summary>
    public static (int min, int max) Range(Setting setting) => setting switch
    {
        Setting.Transthyretin => (1, k_MaxTetramers),
        Setting.Tafamidis => (1, k_MaxDrugs),
        _ => (k_MinPercent, k_MaxPercent),
    };

    /// <summary>Changes one of the menu's settings, for everyone; what is in the container follows.</summary>
    public void Set(Setting setting, int value)
    {
        var (min, max) = Range(setting);
        value = Mathf.Clamp(value, min, max);
        if (IsSpawned && !IsServer)
        {
            SetRpc((byte)setting, (byte)value);
            return;
        }
        if (Get(setting) == value)
            return;
        m_LocalSettings[(int)setting] = value;
        if (IsSpawned)
            Variable(setting).Value = (byte)value;
        Debug.Log($"[TTR] {name}: {setting} set to {value}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetRpc(byte setting, byte value)
    {
        if (setting < m_LocalSettings.Length)
            Set((Setting)setting, value);
    }

    /// <summary>On the host (or here, not connected), when the movie is chosen: its settings as they start, and the graph empty.</summary>
    public void UseDefaults()
    {
        if (!runsHere)
            return;
        Clear();
        Set(Setting.Transthyretin, k_DefaultTetramers);
        Set(Setting.Tafamidis, k_DefaultDrugs);
        Set(Setting.Unsteady, k_DefaultUnsteady);
        Set(Setting.Speed, k_DefaultSpeed);
    }

    #endregion

    #region What the menu says

    /// <summary>How many of a kind are in the container now (tafamidis: those free).</summary>
    public int Count(Kind kind)
    {
        int n = 0;
        if (runsHere)
        {
            foreach (var live in m_Live)
                if (live.p.kind == (byte)kind)
                    n++;
        }
        else
            foreach (var p in m_Shared)
                if (p.kind == (byte)kind)
                    n++;
        return n;
    }

    /// <summary>How many transthyretins hold tafamidis (in one site or both), and how many sites are taken.</summary>
    public (int tetramers, int sites) held
    {
        get
        {
            int tetramers = 0, sites = 0;
            void Look(Particle p)
            {
                if (p.kind != (byte)Kind.Tetramer || p.detail == 0)
                    return;
                tetramers++;
                sites += p.detail == 3 ? 2 : 1;
            }
            if (runsHere)
                foreach (var live in m_Live)
                    Look(live.p);
            else
                foreach (var p in m_Shared)
                    Look(p);
            return (tetramers, sites);
        }
    }

    /// <summary>For the movie menu's status line: what is in the container.</summary>
    public string status
    {
        get
        {
            int whole = Count(Kind.Tetramer), loose = Count(Kind.Dimer) * 2 + Count(Kind.Copy) + Count(Kind.Misfolded);
            string holding = drugIn ? $" (<color=#BEF53C>{held.tetramers} held by tafamidis</color>)" : "";
            return $"{whole} transthyretin{(whole == 1 ? "" : "s")}{holding}, {loose} loose cop{(loose == 1 ? "y" : "ies")}; " +
                $"<color=#FF8A3C>amyloid: {amyloid} copies</color>; {fallenApart} fell apart";
        }
    }

    /// <summary>For the movie menu: a line on what tafamidis does now.</summary>
    public string note => full
        ? "The amyloid fills the floor. Play it again (|◄, the top button on the box's right), with tafamidis in or out, and compare the two lines on the graph."
        : drugIn
        ? "Tafamidis in: it goes between the two pairs and holds them together. Hardly any new amyloid; what is there already stays."
        : "No tafamidis: now and then a transthyretin falls apart; its copies lose their shape and join the amyloid.";

    #endregion

    #region Starting

    /// <summary>
    /// On the host (or here, not connected): empties the container and puts in as much transthyretin as the menu says,
    /// tafamidis if it is let in, and a short piece of amyloid; the run before becomes the graph's faint line. A
    /// container with no heat is brought to room temperature (with none, nothing moves).
    /// </summary>
    public string Fill()
    {
        if (!runsHere)
            return "";
        if (m_CurveHere.Count > 5)
        {
            m_BeforeHere.Clear();
            m_BeforeHere.AddRange(m_CurveHere);
            m_BeforeStepHere = m_StepHere;
        }
        Empty();
        SetAmyloid(k_Seed, 0);
        if (m_Container != null && m_Container.temperature <= 0.01f)
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
        int tetramers = Get(Setting.Transthyretin), drugs = drugIn ? Get(Setting.Tafamidis) : 0;
        for (int i = 0; i < tetramers; i++)
            Add(Kind.Tetramer);
        for (int i = 0; i < drugs; i++)
            Add(Kind.Drug);
        m_Filled = true;
        Sample();
        Share();
        Debug.Log($"[TTR] {name}: filled with {tetramers} transthyretins, {drugs} tafamidis and an amyloid of {k_Seed} copies, {Scale() * 1000f:0.00} mm per Å, " +
            $"falls apart {Get(Setting.Unsteady)}, speed {Get(Setting.Speed)}%");
        return $"{tetramers} transthyretin{(tetramers == 1 ? "" : "s")} put in{(drugs > 0 ? $", with {drugs} tafamidis" : ", no tafamidis")}.";
    }

    /// <summary>On the host (or here, not connected): takes everything away, the graph's lines too.</summary>
    public void Clear()
    {
        if (!runsHere)
            return;
        Empty();
        m_BeforeHere.Clear();
        SetAmyloid(0, 0);
        m_Filled = false;
        m_ActiveSince = -1f;
        ShareCurves();
        Share();
    }

    void Empty()
    {
        m_Live.Clear();
        m_Tried.Clear();
        m_CurveHere.Clear();
        m_StepHere = 1f;
        m_SampleClock = m_NewClock = 0f;
    }

    void SetAmyloid(int layers, int fallen)
    {
        m_LayersHere = Mathf.Clamp(layers, 0, k_MaxLayers);
        m_FallenHere = Mathf.Min(fallen, ushort.MaxValue);
        if (!IsSpawned)
            return;
        m_Layers.Value = (ushort)m_LayersHere;
        m_Fallen.Value = (ushort)m_FallenHere;
    }

    Live Add(Kind kind, byte detail = 0)
    {
        float r = Reach(kind);
        var live = new Live { p = new Particle { id = NextId(), kind = (byte)kind, detail = detail, rotation = Random.rotationUniform } };
        // Somewhere free, if there is room (24 tries), and clear of the amyloid.
        for (int attempt = 0; attempt < 24; attempt++)
        {
            live.p.position = RandomInside(r);
            bool clear = OutOfFibrils(live.p.position, r) == live.p.position;
            for (int i = 0; clear && i < m_Live.Count; i++)
                clear = (m_Live[i].p.position - live.p.position).magnitude >= r + Reach((Kind)m_Live[i].p.kind);
            if (clear)
                break;
        }
        live.velocity = Random.onUnitSphere * ThermalSpeed(kind) * 0.7f;
        live.spin = Random.onUnitSphere * 0.5f;
        m_Live.Add(live);
        return live;
    }

    ushort NextId()
    {
        if (m_NextId == 0)
            m_NextId = 1;
        return m_NextId++;
    }

    #endregion

    #region The container's size and the molecules' scale

    // Half the container's size each way (metres), in its own axes.
    Vector3 HalfExtents()
    {
        if (m_Container == null)
            return Vector3.one * 0.2f;
        var size = m_Container.transform.lossyScale;
        var half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.5f;
        return sphere ? Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z)) : half;
    }

    bool sphere => m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere;

    float Side()
    {
        var half = HalfExtents();
        return 2f * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
    }

    /// <summary>Metres per ångström everything is drawn at.</summary>
    public float Scale() => Side() * m_ScalePerSide;

    float Reach(Kind kind) => k_Reach[(int)kind] * Scale();

    Vector3 RandomInside(float r)
    {
        var half = HalfExtents();
        if (sphere)
            return Random.insideUnitSphere * Mathf.Max(0.01f, half.x - r);
        var room = Vector3.Max(half - Vector3.one * r, Vector3.one * 0.01f);
        return new Vector3(Random.Range(-room.x, room.x), Random.Range(-room.y, room.y), Random.Range(-room.z, room.z));
    }

    float Heat() => m_Container != null ? m_Container.temperature : TunnelContainer.k_RoomTemperature;

    // How fast time runs in it: 1 at the default speed; stopped at absolute zero.
    float Pace() => TunnelContainer.Kelvin(Heat()) < 1f ? 0f : Get(Setting.Speed) / (float)k_DefaultSpeed;

    float ThermalSpeed(Kind kind)
    {
        float viscosity = m_Container != null ? Mathf.Max(0.2f, m_Container.viscosity) : 1f;
        return m_Speed * Side() * Pace() * Mathf.Sqrt(TunnelContainer.Kelvin(Heat()) / TunnelContainer.k_RoomKelvin / k_Mass[(int)kind] / viscosity);
    }

    // How the amyloid lies in the container: its x across the front, its y up, its z out of the front.
    Quaternion ViewTurn()
    {
        var front = Vector3.forward;
        if (m_Container != null && m_Container.frontFace / 2 != 1)
        {
            front = Vector3.zero;
            front[m_Container.frontFace / 2] = m_Container.frontFace % 2 == 0 ? -1f : 1f;
        }
        return Quaternion.LookRotation(front, Vector3.up);
    }

    // The middle of a fibril (container's frame, metres): along the floor, the first toward the back, the second in front.
    Vector3 FibrilMiddle(int fibril)
    {
        var half = HalfExtents();
        float side = Side();
        var turn = ViewTurn();
        float deep = Mathf.Abs((Quaternion.Inverse(turn) * half).z);
        float up = sphere ? -0.17f * side : -half.y + 0.105f * side;
        float z = (fibril == 0 ? -1f : 1f) * (sphere ? 0.1f * side : deep * 0.42f);
        return turn * new Vector3(0f, up, z);
    }

    static int LayersIn(int fibril, int layers) => Mathf.Clamp(layers - fibril * k_LayersPerFibril, 0, k_LayersPerFibril);

    // Where the nth layer of a fibril lies along it: the middle, then one at each end by turns.
    public static int LayerAt(int n) => n % 2 == 1 ? (n + 1) / 2 : -(n / 2);

    /// <summary>Where the next copy joins the amyloid (container's frame, metres).</summary>
    public Vector3 Tip() => LayerPlace(Mathf.Min(amyloid, k_MaxLayers - 1));

    // Where the nth copy of the amyloid lies (container's frame, metres).
    Vector3 LayerPlace(int n) =>
        FibrilMiddle(n / k_LayersPerFibril) + ViewTurn() * Vector3.right * (LayerAt(n % k_LayersPerFibril) * m_Rise * Scale());

    // A place moved out of the fibrils, if it was in one (r: how far the molecule reaches).
    Vector3 OutOfFibrils(Vector3 position, float r)
    {
        var along = ViewTurn() * Vector3.right;
        float reach = k_FibrilReach * Scale() + r * 0.8f;
        for (int f = 0; f < k_Fibrils; f++)
        {
            int layers = LayersIn(f, m_LayersHere);
            if (layers == 0)
                continue;
            var middle = FibrilMiddle(f);
            float half = layers * 0.5f * m_Rise * Scale();
            var nearest = middle + along * Mathf.Clamp(Vector3.Dot(position - middle, along), -half, half);
            var away = position - nearest;
            float d = away.magnitude;
            if (d < reach)
                position = nearest + (d > 1e-5f ? away / d : Vector3.up) * reach;
        }
        return position;
    }

    #endregion

    #region The host's simulation

    void Update()
    {
        if (!active)
        {
            if (runsHere && m_Filled)
                Clear();
            HideAll();
            return;
        }
        if (runsHere)
        {
            // Chosen but not started: transthyretin is there already, still, so there is something to see.
            if (m_ActiveSince < 0f)
                m_ActiveSince = Time.unscaledTime;
            if (!m_Filled && Time.unscaledTime - m_ActiveSince > 0.5f)
                Fill();
            Simulate(Mathf.Min(Time.deltaTime, 0.05f));
            if (IsSpawned && Time.unscaledTime >= m_NextShare)
                Share();
        }
        Show();
    }

    void Simulate(float dt)
    {
        if (!m_Filled)
            return;
        bool playing = m_Movie != null && m_Movie.state == TunnelMovie.State.Playing;
        MenuFollowed(playing ? dt * Pace() : 0f);
        if (playing)
        {
            float pace = dt * Pace();
            Change(pace);
            Move(dt);
            Dock(dt);
            JoinAmyloid(dt);
            m_SampleClock += pace;
            if (m_SampleClock >= m_StepHere && !(full && m_CurveHere.Count > 1 && (m_CurveHere[^1] & ~k_DrugIn) == k_MaxLayers))
            {
                m_SampleClock = 0f;
                Sample();
            }
        }
        Bump();
        Walls();
    }

    // As many transthyretins and tafamidis as the menu says: a lost transthyretin is replaced after a while (at once
    // when the slider asks for more before Start), and tafamidis comes and goes with the check row.
    void MenuFollowed(float pace)
    {
        int whole = Count(Kind.Tetramer), wanted = Get(Setting.Transthyretin);
        if (whole > wanted)
        {
            // Those without tafamidis go first.
            Live gone = null;
            foreach (var live in m_Live)
                if (live.p.kind == (byte)Kind.Tetramer && Time.unscaledTime >= live.heldUntil && (gone == null || live.p.detail < gone.p.detail))
                    gone = live;
            if (gone != null)
            {
                LetGoDrugs(gone);
                m_Live.Remove(gone);
                Share();
            }
        }
        else if (whole < wanted)
        {
            m_NewClock += pace;
            if (m_NewClock >= k_NewAfter || m_Movie.state != TunnelMovie.State.Playing)
            {
                m_NewClock = 0f;
                Add(Kind.Tetramer);
                Share();
            }
        }
        else
            m_NewClock = 0f;

        int drugs = held.sites + Count(Kind.Drug), drugsWanted = drugIn ? Get(Setting.Tafamidis) : 0;
        if (drugs == drugsWanted)
            return;
        for (; drugs < drugsWanted; drugs++)
            Add(Kind.Drug);
        for (int i = m_Live.Count - 1; i >= 0 && drugs > drugsWanted; i--)
            if (m_Live[i].p.kind == (byte)Kind.Drug && (!drugIn || Time.unscaledTime >= m_Live[i].heldUntil))
            {
                m_Live.RemoveAt(i);
                drugs--;
            }
        if (!drugIn)
        {
            foreach (var live in m_Live)
                if (live.p.kind == (byte)Kind.Tetramer)
                    live.p.detail = 0;
            Debug.Log($"[TTR] {name}: tafamidis taken away; amyloid {m_LayersHere} copies");
        }
        else if (drugsWanted > 0)
            Debug.Log($"[TTR] {name}: {drugsWanted} tafamidis let in; amyloid {m_LayersHere} copies");
        Share();
    }

    // Tafamidis comes out of a transthyretin's sites, at their mouths.
    void LetGoDrugs(Live tetramer)
    {
        for (int site = 0; site < 2; site++)
        {
            if ((tetramer.p.detail & (1 << site)) == 0)
                continue;
            var drug = Add(Kind.Drug);
            drug.p.position = Mouth(tetramer, site);
            drug.velocity = (drug.p.position - tetramer.p.position).normalized * ThermalSpeed(Kind.Drug);
        }
        tetramer.p.detail = 0;
    }

    /// <summary>For tests: how often a transthyretin with these sites taken (0 to 3) falls apart, per second at the speed set.</summary>
    public float Rate(int sites) => k_FallsApart * Get(Setting.Unsteady) / k_DefaultUnsteady * k_Held[sites & 3] * Pace();

    // What falls apart or loses its shape: a transthyretin into its two pairs, a pair into two copies, a copy into a
    // misfolded one.
    void Change(float pace)
    {
        // The amyloid's room left, counting what is on its way to it.
        int coming = m_LayersHere + Count(Kind.Dimer) * 2 + Count(Kind.Copy) + Count(Kind.Misfolded);
        float perSecond = k_FallsApart * Get(Setting.Unsteady) / k_DefaultUnsteady;
        for (int i = m_Live.Count - 1; i >= 0; i--)
        {
            var live = m_Live[i];
            live.age += pace;
            if (Time.unscaledTime < live.heldUntil)
                continue;
            switch ((Kind)live.p.kind)
            {
                case Kind.Tetramer:
                    if (coming + 4 <= k_MaxLayers && Random.value < perSecond * k_Held[live.p.detail & 3] * pace)
                    {
                        FallApart(live);
                        coming += 4;
                    }
                    break;
                case Kind.Dimer:
                    live.left -= pace;
                    if (live.left <= 0f)
                    {
                        m_Live.RemoveAt(i);
                        for (int k = 0; k < 2; k++)
                        {
                            int copy = live.p.detail * 2 + k;
                            Part(live, Kind.Copy, (byte)copy, m_CopyPlaces[copy] - m_DimerPlaces[live.p.detail], k_CopyLasts * Random.Range(0.6f, 1.5f));
                        }
                    }
                    break;
                case Kind.Copy:
                    live.left -= pace;
                    if (live.left <= 0f)
                    {
                        live.p.kind = (byte)Kind.Misfolded;
                        live.p.detail = 0;
                        live.age = 0f;
                    }
                    break;
            }
        }
    }

    void FallApart(Live tetramer)
    {
        int sites = tetramer.p.detail;
        LetGoDrugs(tetramer);
        m_Live.Remove(tetramer);
        for (int k = 0; k < 2; k++)
            Part(tetramer, Kind.Dimer, (byte)k, m_DimerPlaces[k], k_PairLasts * Random.Range(0.8f, 1.3f));
        SetAmyloid(m_LayersHere, m_FallenHere + 1);
        Debug.Log($"[TTR] {name}: a transthyretin{(sites != 0 ? " with tafamidis" : "")} fell apart ({m_FallenHere} so far); amyloid {m_LayersHere} copies");
        Share();
        Tell(false, tetramer.p.id, 0, tetramer.p.position);
    }

    // A part of something that came apart: where it was in it, moving away from its middle.
    void Part(Live whole, Kind kind, byte detail, Vector3 place, float lasts)
    {
        var offset = whole.p.rotation * (place * Scale());
        m_Live.Add(new Live
        {
            p = new Particle { id = NextId(), kind = (byte)kind, detail = detail, position = whole.p.position + offset, rotation = whole.p.rotation },
            velocity = whole.velocity + offset.normalized * ThermalSpeed(kind) * 0.5f,
            spin = whole.spin + Random.onUnitSphere * 0.6f,
            left = lasts,
        });
    }

    void Move(float dt)
    {
        const float settle = 0.8f; // how fast the velocity forgets itself (per second)
        float pace = Pace();
        foreach (var live in m_Live)
        {
            if (Time.unscaledTime < live.heldUntil)
                continue;
            float speed = ThermalSpeed((Kind)live.p.kind);
            live.velocity = live.velocity * (1f - settle * dt) + Random.insideUnitSphere * (speed * Mathf.Sqrt(2f * settle * dt) * 1.7f);
            live.velocity = Vector3.ClampMagnitude(live.velocity, speed * 3f);
            live.spin = live.spin * (1f - settle * dt) + Random.insideUnitSphere * (Mathf.Sqrt(2f * settle * dt) * 0.9f * pace);
            live.p.position += live.velocity * dt;
            float angle = live.spin.magnitude * dt * Mathf.Rad2Deg;
            if (angle > 0f)
                live.p.rotation = Quaternion.AngleAxis(angle, live.spin.normalized) * live.p.rotation;
        }
    }

    // Where tafamidis goes into a transthyretin's site: the channel's mouth on that side (container's frame, metres).
    Vector3 Mouth(Live tetramer, int site) =>
        tetramer.p.position + tetramer.p.rotation * new Vector3(Mathf.Sign(m_SitePlaces[site].x) * k_Mouth * Scale(), 0f, 0f);

    // Tafamidis drifts toward a free site near it, and goes in at its mouth.
    void Dock(float dt)
    {
        float scale = Scale(), reach = (k_SiteReach + k_Reach[(int)Kind.Drug]) * scale, pull = k_SitePull * scale;
        for (int i = m_Live.Count - 1; i >= 0; i--)
        {
            var drug = m_Live[i];
            if (drug.p.kind != (byte)Kind.Drug)
                continue;
            Live best = null;
            int bestSite = 0;
            float bestD = pull;
            foreach (var tetramer in m_Live)
            {
                if (tetramer.p.kind != (byte)Kind.Tetramer || tetramer.p.detail == 3)
                    continue;
                for (int site = 0; site < 2; site++)
                {
                    if ((tetramer.p.detail & (1 << site)) != 0)
                        continue;
                    // One with a site taken already draws it less than one with none.
                    float d = (Mouth(tetramer, site) - drug.p.position).magnitude * (tetramer.p.detail == 0 ? 1f : 1.6f);
                    if (d < bestD)
                    {
                        (best, bestSite, bestD) = (tetramer, site, d);
                    }
                }
            }
            if (best == null)
                continue;
            bool byHand = Time.unscaledTime < drug.heldUntil;
            var toMouth = Mouth(best, bestSite) - drug.p.position;
            long key = ((long)best.p.id << 17) | (uint)(drug.p.id << 1) | (uint)bestSite;
            if (toMouth.magnitude > reach)
            {
                m_Tried.Remove(key);
                if (!byHand)
                    drug.velocity += toMouth.normalized * (ThermalSpeed(Kind.Drug) * 2.2f * dt);
                continue;
            }
            // At the mouth: the first site takes it, the second less often (each time it comes by).
            if (!byHand && best.p.detail != 0 && (!m_Tried.Add(key) || Random.value > k_SecondSite))
                continue;
            best.p.detail |= (byte)(1 << bestSite);
            m_Live.RemoveAt(i);
            Debug.Log($"[TTR] {name}: tafamidis went into a transthyretin's {(best.p.detail == 3 ? "second" : "first")} site{(byHand ? ", by hand" : "")}");
            Share();
            Tell(true, best.p.id, drug.p.id, Mouth(best, bestSite));
        }
    }

    // A misfolded copy goes to the amyloid's end and joins it: one more layer.
    void JoinAmyloid(float dt)
    {
        for (int i = m_Live.Count - 1; i >= 0; i--)
        {
            var live = m_Live[i];
            if (live.p.kind != (byte)Kind.Misfolded || full)
                continue;
            var toTip = Tip() - live.p.position;
            float d = toTip.magnitude, speed = ThermalSpeed(Kind.Misfolded);
            if (Time.unscaledTime >= live.heldUntil)
            {
                // Drawn more the longer it has drifted, so it always gets there.
                float draw = Mathf.Clamp01((live.age - k_FoldFade * 0.5f) / 4f);
                live.velocity = Vector3.Lerp(live.velocity, toTip.normalized * speed * 1.8f, 1f - Mathf.Exp(-dt * Pace() * (0.6f + 3f * draw)));
            }
            // (not before it has lost its shape for all to see)
            if (d > 24f * Scale() || live.age < k_FoldFade)
                continue;
            m_Live.RemoveAt(i);
            SetAmyloid(m_LayersHere + 1, m_FallenHere);
            if (full)
                Debug.Log($"[TTR] {name}: the amyloid fills the floor ({m_LayersHere} copies)");
        }
    }

    // Two that touch are pushed apart, and all but the misfolded kept out of the amyloid.
    void Bump()
    {
        for (int i = 0; i < m_Live.Count; i++)
            for (int j = i + 1; j < m_Live.Count; j++)
            {
                var a = m_Live[i];
                var b = m_Live[j];
                var ka = (Kind)a.p.kind;
                var kb = (Kind)b.p.kind;
                // (parts of one that just came apart overlap at first: they ease apart by themselves)
                bool young = ka is Kind.Dimer or Kind.Copy && kb is Kind.Dimer or Kind.Copy;
                float reach = (Reach(ka) + Reach(kb)) * (young ? 0.8f : 1f);
                var between = b.p.position - a.p.position;
                float d = between.magnitude;
                if (d >= reach)
                    continue;
                var normal = d > 1e-5f ? between / d : Random.onUnitSphere;
                float push = (reach - d) * (young ? 0.04f : 0.5f), share = k_Mass[(int)kb] / (k_Mass[(int)ka] + k_Mass[(int)kb]);
                if (Time.unscaledTime >= a.heldUntil)
                    a.p.position -= normal * push * 2f * share;
                if (Time.unscaledTime >= b.heldUntil)
                    b.p.position += normal * push * 2f * (1f - share);
                float closing = Vector3.Dot(b.velocity - a.velocity, normal);
                if (closing < 0f)
                {
                    a.velocity += normal * closing * 2f * share;
                    b.velocity -= normal * closing * 2f * (1f - share);
                }
            }
        foreach (var live in m_Live)
        {
            if (live.p.kind == (byte)Kind.Misfolded || Time.unscaledTime < live.heldUntil)
                continue;
            var clear = OutOfFibrils(live.p.position, Reach((Kind)live.p.kind));
            if (clear == live.p.position)
                continue;
            var away = (clear - live.p.position).normalized;
            live.p.position = clear;
            if (Vector3.Dot(live.velocity, away) < 0f)
                live.velocity = Vector3.Reflect(live.velocity, away);
        }
    }

    // Inside the walls, bouncing off them.
    void Walls()
    {
        var half = HalfExtents();
        foreach (var live in m_Live)
        {
            float r = Reach((Kind)live.p.kind);
            if (sphere)
            {
                float limit = Mathf.Max(0.01f, half.x - r);
                if (live.p.position.magnitude <= limit)
                    continue;
                var normal = live.p.position.normalized;
                live.p.position = normal * limit;
                if (Vector3.Dot(live.velocity, normal) > 0f)
                    live.velocity = Vector3.Reflect(live.velocity, normal);
                continue;
            }
            for (int axis = 0; axis < 3; axis++)
            {
                float limit = Mathf.Max(0.01f, half[axis] - r);
                if (Mathf.Abs(live.p.position[axis]) <= limit)
                    continue;
                float sign = Mathf.Sign(live.p.position[axis]);
                live.p.position[axis] = sign * limit;
                live.velocity[axis] = -sign * Mathf.Abs(live.velocity[axis]);
            }
        }
    }

    // The graph's next point; when it is full, every second one goes and they come half as often.
    void Sample()
    {
        m_CurveHere.Add((ushort)(m_LayersHere | (drugIn ? k_DrugIn : 0)));
        if (m_CurveHere.Count > k_CurvePoints)
        {
            for (int i = m_CurveHere.Count / 2; i > 0; i--)
                if (i * 2 - 1 < m_CurveHere.Count)
                    m_CurveHere.RemoveAt(i * 2 - 1);
            m_StepHere *= 2f;
            ShareCurves();
        }
        else if (IsSpawned && m_Curve.Count == m_CurveHere.Count - 1)
            m_Curve.Add(m_CurveHere[^1]);
        else
            ShareCurves();
    }

    void ShareCurves()
    {
        if (!IsSpawned || !IsServer)
            return;
        m_Curve.Clear();
        foreach (var v in m_CurveHere)
            m_Curve.Add(v);
        m_Before.Clear();
        foreach (var v in m_BeforeHere)
            m_Before.Add(v);
        m_CurveStep.Value = m_StepHere;
        m_BeforeStep.Value = m_BeforeStepHere;
    }

    // Shares where everything is (the host, ten times a second and after each change).
    void Share()
    {
        m_NextShare = Time.unscaledTime + 0.1f;
        if (!IsSpawned || !IsServer)
            return;
        while (m_Shared.Count > m_Live.Count)
            m_Shared.RemoveAt(m_Shared.Count - 1);
        for (int i = 0; i < m_Live.Count; i++)
        {
            var p = m_Live[i].p;
            if (i >= m_Shared.Count)
                m_Shared.Add(p);
            else if (!m_Shared[i].Equals(p))
                m_Shared[i] = p;
        }
    }

    #endregion

    #region What everyone sees and hears

    // Tells everyone that tafamidis went in, or that a transthyretin fell apart.
    void Tell(bool docked, ushort tetramer, ushort drug, Vector3 where)
    {
        if (IsSpawned)
            HappenedRpc(docked, tetramer, drug, where);
        else
            Happened(docked, tetramer, drug, where);
    }

    [Rpc(SendTo.Everyone)]
    void HappenedRpc(bool docked, ushort tetramer, ushort drug, Vector3 where) => Happened(docked, tetramer, drug, where);

    void Happened(bool docked, ushort tetramer, ushort drug, Vector3 where)
    {
        foreach (var id in new[] { tetramer, drug })
            if (m_Shown.TryGetValue(id, out var s) && s.heldBy is XRBaseInputInteractor hand)
                hand.SendHapticImpulse(docked ? 0.6f : 0.9f, 0.15f);
        m_Flashes.Add(new Flash { where = where, docked = docked });
        if (docked)
            docksHeard++;
        else
            fallsHeard++;
        var t = m_Container != null ? m_Container.transform : transform;
        Play(docked, t.position + t.rotation * where);
    }

    /// <summary>For tests: how often this headset has heard tafamidis go in, and a transthyretin fall apart.</summary>
    public int docksHeard { get; private set; }
    public int fallsHeard { get; private set; }

    static AudioClip s_DockSound, s_FallSound;
    AudioSource m_Audio;

    void Play(bool docked, Vector3 where)
    {
        if (s_DockSound == null)
            s_DockSound = MakeSound("Tafamidis in", 0.35f, (740f, 0.6f, 9f), (1110f, 0.35f, 12f));
        if (s_FallSound == null)
            s_FallSound = MakeSound("Fell apart", 0.45f, (150f, 0.9f, 9f), (97f, 0.6f, 7f));
        if (m_Audio == null)
        {
            var go = new GameObject("Transthyretin Sound");
            go.transform.SetParent(transform, false);
            m_Audio = go.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0.8f;
            m_Audio.minDistance = 0.8f;
            m_Audio.maxDistance = 15f;
            m_Audio.dopplerLevel = 0f;
        }
        m_Audio.transform.position = where;
        m_Audio.PlayOneShot(docked ? s_DockSound : s_FallSound, docked ? 0.35f : 0.6f);
    }

    // A few tones that start together and die away (frequency, loudness, how fast).
    static AudioClip MakeSound(string name, float seconds, params (float hz, float volume, float fade)[] tones)
    {
        const int rate = 44100;
        var data = new float[(int)(rate * seconds)];
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            foreach (var (hz, volume, fade) in tones)
                data[i] += volume * Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * fade) * Mathf.Min(1f, t * 200f);
            data[i] *= 0.6f * Mathf.Clamp01((seconds - t) * 30f);
        }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    struct Flash
    {
        public Vector3 where;
        public bool docked;
        public float age;
        public GameObject go;
    }
    readonly List<Flash> m_Flashes = new();
    static Mesh s_Ball;
    MaterialPropertyBlock m_Block;
    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly Color k_Lime = new(0.75f, 0.96f, 0.24f, 1f), k_Orange = new(1f, 0.5f, 0.15f, 1f);

    void ShowFlashes(Transform t, float scale)
    {
        for (int i = m_Flashes.Count - 1; i >= 0; i--)
        {
            var flash = m_Flashes[i];
            flash.age += Time.deltaTime;
            float k = flash.age / 0.7f;
            if (k >= 1f || m_FlashMaterial == null)
            {
                if (flash.go != null)
                    Destroy(flash.go);
                m_Flashes.RemoveAt(i);
                continue;
            }
            if (flash.go == null)
            {
                flash.go = MakePart("Transthyretin flash", null, Ball(), m_FlashMaterial).gameObject;
            }
            float grow = 1f - (1f - k) * (1f - k) * (1f - k);
            flash.go.transform.SetPositionAndRotation(t.position + t.rotation * flash.where, t.rotation);
            flash.go.transform.localScale = Vector3.one * ((flash.docked ? 34f : 95f) * scale * (0.4f + 0.8f * grow));
            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            var colour = flash.docked ? k_Lime : k_Orange;
            colour.a = (1f - k) * (1f - k) * 0.7f;
            m_Block.SetColor(k_BaseColor, colour);
            flash.go.GetComponent<MeshRenderer>().SetPropertyBlock(m_Block);
            m_Flashes[i] = flash;
        }
    }

    // Unity's own sphere, one across, for flashes and glows.
    static Mesh Ball()
    {
        if (s_Ball == null)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s_Ball = ball.GetComponent<MeshFilter>().sharedMesh;
            Destroy(ball);
        }
        return s_Ball;
    }

    static MeshRenderer MakePart(string name, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    void HideAll()
    {
        foreach (var flash in m_Flashes)
            if (flash.go != null)
                Destroy(flash.go);
        m_Flashes.Clear();
        foreach (var s in m_Shown.Values)
            if (s.go != null)
                Destroy(s.go);
        m_Shown.Clear();
        Clear(m_Leaving);
        Clear(m_Arriving);
        m_LastAmyloid = -1;
        for (int f = 0; f < k_Fibrils; f++)
        {
            if (m_FibrilShown[f] != null)
                Destroy(m_FibrilShown[f]);
            if (m_FibrilMesh[f] != null)
                Destroy(m_FibrilMesh[f]);
            m_FibrilShown[f] = null;
            m_FibrilMesh[f] = null;
            m_FibrilLayers[f] = -1;
        }
        if (m_Graph != null)
            Destroy(m_Graph.gameObject);
        m_Graph = null;
    }

    void Show()
    {
        var t = m_Container != null ? m_Container.transform : transform;
        float scale = Scale();
        m_Gone.Clear();
        m_Gone.AddRange(m_Shown.Keys);
        if (runsHere)
            foreach (var live in m_Live)
                ShowOne(live.p, t, scale);
        else
            foreach (var p in m_Shared)
                ShowOne(p, t, scale);
        foreach (var id in m_Gone)
        {
            if (m_Shown[id].kind == (byte)Kind.Misfolded)
                FadeIntoAmyloid(m_Shown[id]);
            if (m_Shown[id].go != null)
                Destroy(m_Shown[id].go);
            m_Shown.Remove(id);
        }
        Holding(t);
        ShowJoining(t, scale);
        ShowFibrils(t, scale);
        ShowFlashes(t, scale);
        ShowGraph(t);
        if (Time.unscaledTime - m_LastLog > 30f && runsHere && m_Movie.state == TunnelMovie.State.Playing)
        {
            m_LastLog = Time.unscaledTime;
            Debug.Log($"[TTR] {name}: {Count(Kind.Tetramer)} transthyretins ({held.tetramers} holding tafamidis), {fallenApart} fell apart, amyloid {amyloid} copies; tafamidis {(drugIn ? "in" : "out")}");
        }
    }

    void ShowOne(Particle p, Transform t, float scale)
    {
        m_Gone.Remove(p.id);
        if (!m_Shown.TryGetValue(p.id, out var s))
            m_Shown[p.id] = s = new Shown { position = p.position, rotation = p.rotation, pulse = p.kind is (byte)Kind.Tetramer or (byte)Kind.Drug ? 1f : 0f };
        if (s.go == null || s.kind != p.kind)
            MakeObject(p, s);
        if (p.kind == (byte)Kind.Tetramer)
            ShowSites(p, s);
        if (s.heldBy == null)
        {
            // Here as shared: straight there for the host, smoothly toward it for the others.
            float k = runsHere ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 12f);
            s.position = Vector3.Lerp(s.position, p.position, k);
            s.rotation = Quaternion.Slerp(s.rotation, p.rotation, k);
        }
        // A new one grows to its size.
        s.pulse = Mathf.Max(0f, s.pulse - Time.deltaTime * 2f);
        float size = scale * (1f - s.pulse * s.pulse) * (p.kind == (byte)Kind.Drug ? k_FreeDrugSize : 1f) * Turn(p, s);
        s.go.transform.SetPositionAndRotation(t.position + t.rotation * s.position, t.rotation * s.rotation);
        s.go.transform.localScale = Vector3.one * Mathf.Max(size, scale * 0.02f);
    }

    // The time that passes for colours and fades: the movie's own, stopped while it is paused.
    float Flow() => m_Movie != null && m_Movie.state == TunnelMovie.State.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * Mathf.Max(0.2f, Pace());

    static readonly int k_Tint = Shader.PropertyToID("_Color");

    // Turns a folded copy's own yellow-orange into another colour, and lets this much of it show.
    void Tint(MeshRenderer renderer, Color colour, float alpha)
    {
        Color to = colour.linear, own = k_Whole.linear;
        Show(renderer, new Vector4(to.r / own.r, to.g / own.g, to.b / own.b, alpha));
    }

    void Show(MeshRenderer renderer, Vector4 tint)
    {
        m_Block ??= new MaterialPropertyBlock();
        m_Block.Clear();
        m_Block.SetVector(k_Tint, tint);
        renderer.SetPropertyBlock(m_Block);
    }

    // What comes apart turns more orange step by step: a pair from a whole transthyretin's colour, a single copy from a
    // pair's; and the copy that loses its shape fades away over the misfolded one, which grows to its size inside it.
    // Returns that size (1 for all others).
    float Turn(Particle p, Shown s)
    {
        s.turned += Flow();
        if (p.kind == (byte)Kind.Dimer)
            Tint(s.renderer, Color.Lerp(k_Whole, k_Pair, s.turned / (k_PairLasts * 0.7f)), 1f);
        else if (p.kind == (byte)Kind.Copy)
            Tint(s.renderer, Color.Lerp(k_Pair, k_Single, s.turned / (k_CopyLasts * 0.6f)), 1f);
        if (s.old == null)
            return 1f;
        s.oldFor += Flow();
        float k = Mathf.Clamp01(s.oldFor / k_FoldFade), size = Mathf.Lerp(0.7f, 1f, Mathf.SmoothStep(0f, 1f, k));
        if (k >= 1f)
        {
            Destroy(s.old.gameObject);
            s.old = null;
            return 1f;
        }
        s.old.transform.localScale = Vector3.one / size;
        Tint(s.old, k_Single, 1f - Mathf.SmoothStep(0f, 1f, k));
        return size;
    }

    Mesh MeshOf(byte kind, byte detail) => (Kind)kind switch
    {
        Kind.Tetramer => m_Tetramers.Length > 0 ? m_Tetramers[0] : null,
        Kind.Dimer => detail < m_Dimers.Length ? m_Dimers[detail] : null,
        Kind.Copy => detail < m_Copies.Length ? m_Copies[detail] : null,
        Kind.Misfolded => m_Misfolded,
        _ => m_Drug,
    };

    void MakeObject(Particle p, Shown s)
    {
        if (s.go != null && s.heldBy == null)
        {
            // The same molecule in another shape (a copy that lost its own): its mesh changes, and the old one fades away.
            if (p.kind == (byte)Kind.Misfolded && s.old == null && m_FadeMaterial != null)
            {
                s.old = MakePart("Folded", s.go.transform, s.filter.sharedMesh, m_FadeMaterial);
                s.old.sortingOrder = 2;
                s.oldFor = 0f;
            }
            s.kind = p.kind;
            s.turned = 0f;
            s.filter.sharedMesh = MeshOf(p.kind, p.detail);
            s.renderer.SetPropertyBlock(null);
            return;
        }
        if (s.go != null)
            Destroy(s.go);
        s.heldBy = null;
        s.kind = p.kind;
        s.detail = 0;
        s.turned = 0f;
        s.old = null;
        var renderer = s.renderer = MakePart($"{name.Replace("(Clone)", "")} {(Kind)p.kind} {p.id}", null, MeshOf(p.kind, p.detail), m_Material);
        s.go = renderer.gameObject;
        s.filter = s.go.GetComponent<MeshFilter>();
        // Taken by a hand (or a laser) to move it: a ball that pushes nothing.
        var ball = s.go.AddComponent<SphereCollider>();
        ball.radius = k_Reach[p.kind] * (p.kind == (byte)Kind.Drug ? 1.3f : 1f);
        ball.excludeLayers = ~0;
        var body = s.go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var interactable = s.go.AddComponent<XRSimpleInteractable>();
        ushort id = p.id;
        interactable.selectEntered.AddListener(args => OnTaken(id, args));
        interactable.selectExited.AddListener(args => OnLetGo(id, args));
    }

    // Tafamidis in a transthyretin's sites: it slides in from the mouth, then the surface round it lights up.
    void ShowSites(Particle p, Shown s)
    {
        int lit = 0;
        for (int site = 0; site < 2; site++)
        {
            bool taken = (p.detail & (1 << site)) != 0;
            if (!taken)
            {
                if (s.drugs[site] != null)
                    Destroy(s.drugs[site]);
                s.drugs[site] = null;
                s.dockedFor[site] = 0f;
                continue;
            }
            if (s.drugs[site] == null)
            {
                s.drugs[site] = MakePart("Tafamidis", s.go.transform, m_Drug, m_Material).gameObject;
                // A soft glow at the mouth of a taken site, so it can be told from across the room.
                if (m_FlashMaterial != null)
                {
                    var glow = MakePart("Glow", s.drugs[site].transform, Ball(), m_FlashMaterial);
                    m_Block ??= new MaterialPropertyBlock();
                    m_Block.Clear();
                    m_Block.SetColor(k_BaseColor, new Color(k_Lime.r, k_Lime.g, k_Lime.b, 0.14f));
                    glow.SetPropertyBlock(m_Block);
                }
            }
            s.dockedFor[site] = Mathf.Min(1f, s.dockedFor[site] + Time.deltaTime * 1.2f);
            float k = Mathf.SmoothStep(0f, 1f, s.dockedFor[site]);
            var mouth = new Vector3(Mathf.Sign(m_SitePlaces[site].x) * (k_Mouth + 6f), 0f, 0f);
            s.drugs[site].transform.localPosition = Vector3.Lerp(mouth, m_SitePlaces[site], k);
            s.drugs[site].transform.localRotation = m_SiteTurns[site];
            s.drugs[site].transform.localScale = Vector3.one * Mathf.Lerp(k_FreeDrugSize, 1f, k);
            if (s.drugs[site].transform.childCount > 0)
            {
                var glow = s.drugs[site].transform.GetChild(0);
                glow.position = s.go.transform.TransformPoint(new Vector3(Mathf.Sign(m_SitePlaces[site].x) * 19f, 0f, 0f));
                glow.localScale = Vector3.one * Mathf.Lerp(8f, 26f, k);
            }
            if (s.dockedFor[site] >= 1f)
                lit |= 1 << site;
        }
        if (lit != s.detail && lit < m_Tetramers.Length)
        {
            s.detail = (byte)lit;
            s.filter.sharedMesh = m_Tetramers[lit];
        }
    }

    // A misfolded copy that has just joined the amyloid, fading away as it settles into its layer's place; and that layer
    // (with the end it shows), fading in. The layers fading in are the last ones: the fibrils are drawn without them.
    class Joining
    {
        public MeshRenderer renderer, end;
        public Vector3 from;
        public Quaternion rotation;
        public int layer;
        public float age;
    }
    readonly List<Joining> m_Leaving = new(), m_Arriving = new();
    int m_LastAmyloid = -1;

    // It joined if it was last seen at one of the layers that have just come; otherwise it was taken away (Play again).
    void FadeIntoAmyloid(Shown s)
    {
        if (m_FadeMaterial == null || s.go == null || amyloid == 0)
            return;
        int nearest = -1;
        float best = 45f * Scale();
        for (int n = Mathf.Max(0, amyloid - 3); n <= Mathf.Min(amyloid, k_MaxLayers - 1); n++)
        {
            float d = (LayerPlace(n) - s.position).magnitude;
            if (d < best)
                (nearest, best) = (n, d);
        }
        if (nearest < 0)
            return;
        var ghost = MakePart($"{name.Replace("(Clone)", "")} Joining", null, m_Misfolded, m_FadeMaterial);
        ghost.sortingOrder = 2;
        m_Leaving.Add(new Joining { renderer = ghost, from = s.position, rotation = s.rotation, layer = nearest });
    }

    void ShowJoining(Transform t, float scale)
    {
        int total = amyloid;
        if (m_LastAmyloid <= 0 || total < m_LastAmyloid || total > m_LastAmyloid + 8 || m_FadeMaterial == null || m_FibrilLayer == null)
        {
            // Start, Play again, or just come into the session: the amyloid is simply there.
            Clear(m_Arriving);
            if (total < m_LastAmyloid)
                Clear(m_Leaving);
        }
        else
            for (int n = m_LastAmyloid; n < total; n++)
            {
                var layer = MakePart($"{name.Replace("(Clone)", "")} New layer", null, m_FibrilLayer, m_FadeMaterial);
                var end = MakePart("End", layer.transform, m_FibrilEnd, m_FadeMaterial);
                end.transform.localPosition = Vector3.right * (LayerAt(n % k_LayersPerFibril) > 0 ? 0.15f : -0.15f);
                // (drawn before what fades away over them)
                layer.sortingOrder = end.sortingOrder = 1;
                m_Arriving.Add(new Joining { renderer = layer, end = end, layer = n });
            }
        m_LastAmyloid = total;

        float flow = Flow();
        var along = t.rotation * ViewTurn();
        for (int i = m_Arriving.Count - 1; i >= 0; i--)
        {
            var a = m_Arriving[i];
            a.age += flow;
            if (a.age >= k_JoinFade)
            {
                Destroy(a.renderer.gameObject);
                m_Arriving.RemoveAt(i);
                continue;
            }
            float k = Mathf.SmoothStep(0f, 1f, a.age / k_JoinFade);
            a.renderer.transform.SetPositionAndRotation(t.position + t.rotation * LayerPlace(a.layer),
                along * Quaternion.AngleAxis(LayerAt(a.layer % k_LayersPerFibril) * m_Twist, Vector3.right));
            a.renderer.transform.localScale = Vector3.one * scale;
            Show(a.renderer, new Vector4(1f, 1f, 1f, k));
            Show(a.end, new Vector4(1f, 1f, 1f, k));
        }
        for (int i = m_Leaving.Count - 1; i >= 0; i--)
        {
            var a = m_Leaving[i];
            a.age += flow;
            if (a.age >= k_JoinFade)
            {
                Destroy(a.renderer.gameObject);
                m_Leaving.RemoveAt(i);
                continue;
            }
            float k = Mathf.SmoothStep(0f, 1f, a.age / k_JoinFade);
            a.renderer.transform.SetPositionAndRotation(t.position + t.rotation * Vector3.Lerp(a.from, LayerPlace(a.layer), k), t.rotation * a.rotation);
            a.renderer.transform.localScale = Vector3.one * scale;
            Show(a.renderer, new Vector4(1f, 1f, 1f, 1f - k));
        }
    }

    static void Clear(List<Joining> fading)
    {
        foreach (var a in fading)
            if (a.renderer != null)
                Destroy(a.renderer.gameObject);
        fading.Clear();
    }

    /// <summary>For tests: how many shapes are fading into another here: copies losing their shape, those joining the amyloid, and its new layers.</summary>
    public (int folding, int leaving, int arriving) fading
    {
        get
        {
            int folding = 0;
            foreach (var s in m_Shown.Values)
                folding += s.old != null ? 1 : 0;
            return (folding, m_Leaving.Count, m_Arriving.Count);
        }
    }

    // The amyloid: each fibril one mesh, of which as many layers are drawn as have joined it, and its two ends.
    readonly GameObject[] m_FibrilShown = new GameObject[k_Fibrils];
    readonly Mesh[] m_FibrilMesh = new Mesh[k_Fibrils];
    readonly int[] m_FibrilLayers = { -1, -1 };

    /// <summary>For tests: how many layers of amyloid are drawn here, with those still fading in.</summary>
    public int layersShown => Mathf.Max(0, m_FibrilLayers[0]) + Mathf.Max(0, m_FibrilLayers[1]) + m_Arriving.Count;

    void ShowFibrils(Transform t, float scale)
    {
        if (m_Fibril == null)
            return;
        for (int f = 0; f < k_Fibrils; f++)
        {
            int layers = LayersIn(f, amyloid - m_Arriving.Count);
            if (m_FibrilShown[f] == null)
            {
                if (layers == 0)
                {
                    m_FibrilLayers[f] = 0;
                    continue;
                }
                m_FibrilMesh[f] = Instantiate(m_Fibril);
                m_FibrilShown[f] = MakePart($"{name.Replace("(Clone)", "")} Amyloid {f + 1}", null, m_FibrilMesh[f], m_Material).gameObject;
                for (int end = 0; end < 2; end++)
                    MakePart("End", m_FibrilShown[f].transform, m_FibrilEnd, m_Material);
                m_FibrilLayers[f] = -1;
            }
            var go = m_FibrilShown[f];
            if (layers != m_FibrilLayers[f])
            {
                m_FibrilLayers[f] = layers;
                go.SetActive(layers > 0);
                int perLayer = (int)(m_Fibril.GetIndexCount(0) / k_LayersPerFibril);
                m_FibrilMesh[f].SetSubMesh(0, new SubMeshDescriptor(0, perLayer * layers) { bounds = m_Fibril.bounds },
                    MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                // (the ends stand out a hair past the layers they close)
                for (int end = 0; end < 2 && layers > 0; end++)
                {
                    int at = end == 0 ? layers / 2 : -((layers - 1) / 2);
                    var cap = go.transform.GetChild(end);
                    cap.localPosition = Vector3.right * (at * m_Rise + (end == 0 ? 0.15f : -0.15f));
                    cap.localRotation = Quaternion.AngleAxis(at * m_Twist, Vector3.right);
                }
            }
            go.transform.SetPositionAndRotation(t.position + t.rotation * FibrilMiddle(f), t.rotation * ViewTurn());
            go.transform.localScale = Vector3.one * scale;
        }
    }

    #endregion

    #region The graph

    Transform m_Graph;
    LineRenderer m_Now, m_NowDrug, m_Last;
    TextMeshPro m_GraphText;
    int m_GraphPoints = -1, m_GraphBefore = -1;
    const float k_GraphWidth = 0.34f, k_GraphHeight = 0.17f;

    /// <summary>For tests: the graph's points for this run and the one before, as this headset has them.</summary>
    public (int now, int before) graphPoints => (IsSpawned ? m_Curve.Count : m_CurveHere.Count, IsSpawned ? m_Before.Count : m_BeforeHere.Count);

    bool inWall => m_Container != null && m_Container.isSetInWall;

    // Above the container's top, turned to the main camera here; on a box set into a wall, flat on the wall just above
    // the opening.
    void ShowGraph(Transform t)
    {
        if (m_Graph == null)
            MakeGraph();
        float up = HalfExtents().y;
        if (inWall)
        {
            var normal = m_Container.frontNormal;
            float depth = Mathf.Abs(t.lossyScale[m_Container.frontFace / 2]) * 0.5f;
            m_Graph.SetPositionAndRotation(t.position + normal * (depth + 0.006f) + Vector3.up * (up + 0.115f), Quaternion.LookRotation(-normal, Vector3.up));
        }
        else
        {
            m_Graph.position = t.position + t.up * (up + 0.12f);
            var head = Camera.main != null ? Camera.main.transform.position : m_Graph.position - t.forward;
            var look = Vector3.ProjectOnPlane(m_Graph.position - head, Vector3.up);
            if (look.sqrMagnitude > 1e-6f)
                m_Graph.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
        var (now, before) = graphPoints;
        int key = now * 1000 + (int)(CurveStep(true) * 7f);
        if (key != m_GraphPoints || before != m_GraphBefore)
        {
            m_GraphPoints = key;
            m_GraphBefore = before;
            DrawLines(now, before);
        }
        string text = $"Amyloid: <color=#FF8A3C>{amyloid} copies</color>{(before > 0 ? "   <color=#9AA4B2>faint: the run before</color>" : "")}" +
            (drugIn ? "   <color=#BEF53C>tafamidis in</color>" : "");
        if (m_GraphText.text != text)
            m_GraphText.text = text;
    }

    float CurveStep(bool now) => now ? (IsSpawned ? m_CurveStep.Value : m_StepHere) : IsSpawned ? m_BeforeStep.Value : m_BeforeStepHere;

    ushort Point(bool now, int i) => now ? (IsSpawned ? m_Curve[i] : m_CurveHere[i]) : IsSpawned ? m_Before[i] : m_BeforeHere[i];

    // This run in orange, from where tafamidis came in (if it is in still) in lime, and the run before in grey, all to
    // one scale: at least a minute wide and 40 copies high.
    void DrawLines(int now, int before)
    {
        float seconds = Mathf.Max(60f, Mathf.Max((now - 1) * CurveStep(true), (before - 1) * CurveStep(false)));
        float most = 40f;
        for (int i = 0; i < now; i++)
            most = Mathf.Max(most, Point(true, i) & ~k_DrugIn);
        for (int i = 0; i < before; i++)
            most = Mathf.Max(most, Point(false, i) & ~k_DrugIn);
        Vector3 Place(bool run, int i) => new(-0.155f + 0.31f * Mathf.Min(1f, i * CurveStep(run) / seconds), -0.072f + 0.112f * (Point(run, i) & ~k_DrugIn) / most, 0f);
        int from = now;
        while (from > 0 && (Point(true, from - 1) & k_DrugIn) != 0)
            from--;
        void Draw(LineRenderer line, bool run, int first, int last)
        {
            int n = last - first;
            line.enabled = n > 1;
            line.positionCount = Mathf.Max(0, n);
            for (int i = 0; i < n; i++)
                line.SetPosition(i, Place(run, first + i));
        }
        Draw(m_Last, false, 0, before);
        Draw(m_Now, true, 0, Mathf.Min(now, from + 1));
        Draw(m_NowDrug, true, from, now);
    }

    void MakeGraph()
    {
        m_Graph = new GameObject($"{name.Replace("(Clone)", "")} Amyloid graph").transform;
        m_GraphPoints = m_GraphBefore = -1;
        var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(back.GetComponent<Collider>());
        back.name = "Background";
        back.transform.SetParent(m_Graph, false);
        back.transform.localScale = new Vector3(k_GraphWidth, k_GraphHeight, 1f);
        var renderer = back.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = m_GraphMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        LineRenderer Line(string name, Color colour, float width, float depth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(m_Graph, false);
            go.transform.localPosition = new Vector3(0f, 0f, depth);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.sharedMaterial = m_LineMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.numCapVertices = 2;
            var block = new MaterialPropertyBlock();
            block.SetColor(k_BaseColor, colour);
            line.SetPropertyBlock(block);
            line.positionCount = 0;
            return line;
        }
        m_Last = Line("The run before", new Color(0.42f, 0.46f, 0.52f, 1f), 0.0022f, -0.002f);
        m_Now = Line("Amyloid", new Color(1f, 0.54f, 0.24f, 1f), 0.0036f, -0.003f);
        m_NowDrug = Line("Amyloid with tafamidis", k_Lime, 0.0036f, -0.004f);
        m_GraphText = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshPro>();
        m_GraphText.transform.SetParent(m_Graph, false);
        m_GraphText.rectTransform.sizeDelta = new Vector2(0.32f, 0.03f);
        m_GraphText.transform.localPosition = new Vector3(0f, 0.065f, -0.003f);
        m_GraphText.enableAutoSizing = true;
        m_GraphText.fontSizeMin = 0.05f;
        m_GraphText.fontSizeMax = 0.15f;
        m_GraphText.alignment = TextAlignmentOptions.Center;
        m_GraphText.color = Color.white;
        m_GraphText.richText = true;
        m_GraphText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    #endregion

    #region Moving one by hand

    void OnTaken(ushort id, SelectEnterEventArgs args)
    {
        if (!m_Shown.TryGetValue(id, out var s) || s.go == null)
            return;
        var t = m_Container != null ? m_Container.transform : transform;
        var attach = args.interactorObject.GetAttachTransform(args.interactableObject);
        s.heldBy = args.interactorObject;
        // Kept where it was relative to the hand, in the container's frame.
        var handLocal = Quaternion.Inverse(t.rotation) * (attach.position - t.position);
        var handTurn = Quaternion.Inverse(t.rotation) * attach.rotation;
        s.holdOffset = Quaternion.Inverse(handTurn) * (s.position - handLocal);
        s.holdTurn = Quaternion.Inverse(handTurn) * s.rotation;
        Debug.Log($"[TTR] {name}: {(Kind)s.kind} {id} taken by hand");
    }

    void OnLetGo(ushort id, SelectExitEventArgs args)
    {
        if (!m_Shown.TryGetValue(id, out var s) || s.heldBy != args.interactorObject)
            return;
        s.heldBy = null;
        MoveTo(id, s.position, s.rotation, s.handVelocity, true);
    }

    // While this headset holds one: it follows the hand here at once, and the host is told where it is.
    void Holding(Transform t)
    {
        foreach (var pair in m_Shown)
        {
            var s = pair.Value;
            if (s.heldBy == null)
                continue;
            if (s.go == null || !(s.heldBy is Component c) || c == null)
            {
                s.heldBy = null;
                continue;
            }
            var attach = s.heldBy.GetAttachTransform(s.go.GetComponent<XRSimpleInteractable>());
            if (attach == null)
                continue;
            var handLocal = Quaternion.Inverse(t.rotation) * (attach.position - t.position);
            var handTurn = Quaternion.Inverse(t.rotation) * attach.rotation;
            var half = HalfExtents();
            float r = Reach((Kind)s.kind) * 0.8f;
            var wanted = handLocal + handTurn * s.holdOffset;
            wanted = sphere ? Vector3.ClampMagnitude(wanted, Mathf.Max(0.01f, half.x - r))
                : Vector3.Max(Vector3.Min(wanted, half - Vector3.one * r), -(half - Vector3.one * r));
            if (Time.deltaTime > 0f)
                s.handVelocity = Vector3.Lerp(s.handVelocity, (wanted - s.position) / Time.deltaTime, 0.3f);
            s.position = wanted;
            s.rotation = handTurn * s.holdTurn;
            if (Time.unscaledTime >= s.nextSend)
            {
                s.nextSend = Time.unscaledTime + 0.05f;
                MoveTo(pair.Key, s.position, s.rotation, s.handVelocity, false);
            }
        }
    }

    void MoveTo(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity, bool letGo)
    {
        if (!IsSpawned || IsServer)
            Moved(id, position, rotation, velocity, letGo);
        else if (letGo)
            LetGoRpc(id, position, rotation, velocity);
        else
            MovingRpc(id, position, rotation, velocity);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void LetGoRpc(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity) => Moved(id, position, rotation, velocity, true);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void MovingRpc(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity) => Moved(id, position, rotation, velocity, false);

    // On the host (or here, not connected): one is where a hand put it, and is left alone while held.
    void Moved(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity, bool letGo)
    {
        var live = m_Live.Find(l => l.p.id == id);
        if (live == null)
            return;
        live.p.position = position;
        live.p.rotation = rotation;
        live.velocity = Vector3.ClampMagnitude(velocity, ThermalSpeed((Kind)live.p.kind) * 3f);
        live.heldUntil = letGo ? 0f : Time.unscaledTime + 0.5f;
    }

    #endregion

    #region For tests

    /// <summary>For tests: what is in the container, with ids, kinds and places.</summary>
    public List<Particle> particles
    {
        get
        {
            var all = new List<Particle>();
            if (runsHere)
                foreach (var live in m_Live)
                    all.Add(live.p);
            else
                foreach (var p in m_Shared)
                    all.Add(p);
            return all;
        }
    }

    /// <summary>For tests: how many molecules are drawn here, and how many the host shares (in a session).</summary>
    public int shownCount => m_Shown.Count;
    public int sharedCount => m_Shared.Count;

    /// <summary>For tests: puts a molecule at a place in the container's frame (metres), as a hand holding it would (for half a second).</summary>
    public void PutAt(ushort id, Vector3 position) => Moved(id, position, Quaternion.identity, Vector3.zero, false);

    /// <summary>For tests: the mouth of a transthyretin's site (0 or 1), in the container's frame (metres).</summary>
    public Vector3 MouthOf(ushort id, int site)
    {
        var live = m_Live.Find(l => l.p.id == id);
        return live == null ? Vector3.zero : Mouth(live, site);
    }

    /// <summary>For tests: a transthyretin falls apart now.</summary>
    public void FallApartNow(ushort id)
    {
        var live = m_Live.Find(l => l.p.id == id && l.p.kind == (byte)Kind.Tetramer);
        if (live != null)
            FallApart(live);
    }

    /// <summary>For tests: the amyloid is this many copies long now, so filling it doesn't have to be waited for.</summary>
    public void AmyloidNow(int copies) => SetAmyloid(copies, m_FallenHere);

    #endregion
}
