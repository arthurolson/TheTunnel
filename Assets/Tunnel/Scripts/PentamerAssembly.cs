using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// One edge where two pentamers hold together in the Poliovirus assembly movie: <see cref="b"/> sits where the intact
/// capsid puts it beside <see cref="a"/> (<see cref="pose"/>: across a's rim wall pose / 5, turned pose % 5 fifths of a
/// circle). While <see cref="held"/> they are joined fast; after that only their magnets hold them.
/// </summary>
public struct PentamerBond : INetworkSerializable, IEquatable<PentamerBond>
{
    public ulong a, b;
    public byte pose;
    public bool held;
    /// <summary>When the hold ends, on the movie's own clock (seconds it has played).</summary>
    public float heldUntil;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref a);
        serializer.SerializeValue(ref b);
        serializer.SerializeValue(ref pose);
        serializer.SerializeValue(ref held);
        serializer.SerializeValue(ref heldUntil);
    }

    public bool Joins(ulong x, ulong y) => (a == x && b == y) || (a == y && b == x);

    public bool Equals(PentamerBond other) => a == other.a && b == other.b && pose == other.pose && held == other.held && heldUntil == other.heldUntil;

    public override bool Equals(object obj) => obj is PentamerBond other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(a, b, pose);
}

/// <summary>
/// The Poliovirus assembly movie in a container (chosen on its 3D movie menu like the other movies, see
/// <see cref="MovieDefinition.PoliovirusAssembly"/>): poliovirus capsid pentamers moved by the container's heat
/// (at random, or flying straight and bouncing when its motion is ballistic, as when the box is shaken) come together
/// into the intact 12-pentamer capsid by the magnets in their rim walls (see <see cref="PentamerCharges"/>).
/// <list type="bullet">
/// <item>Every "+" pulls every "−" of the other pentamers and pushes their "+" (and "−" the other way round), the
/// force falling off as the square of the distance between the nearest points of their pegs, so a pentamer turned over
/// is pushed off, and longer pegs (the assembly menu's Charge length) reach farther.</item>
/// <item>Two pentamers that come together as they sit in the intact capsid (each within the Charge size of its place
/// and 30° of its turn) are put exactly in place and held fast for the hold time (the movie menu's second slider). Then the
/// hold lets go and only their magnets hold them, face to face: pulled back into place when knocked out of line, with
/// a quarter of the held edge's strength, and calmed so they don't rattle.</item>
/// <item>A pentamer that comes together with two (or more) at once sticks to each; the holds run one after the other,
/// each for the hold time, so the more edges hold a piece, the longer it stays together.</item>
/// <item>A collision hard enough knocks an edge apart: a held edge breaks under a sharp enough blow, and one held only
/// by its magnets comes apart when it is pushed out of line.</item>
/// </list>
/// The forces follow Oleg's law for toy self-assembly, L × M² = D × A (L: the pieces' size against the 3D-printed
/// toy's, M: the magnets' strength, D: the material's density, A: the shaking's acceleration), which keeps the
/// assembly the same at any size: at ×5 a pentamer is 2.5 times the print's 6.3 cm, so with the same magnets and
/// shaking it is made 2.5 times as dense, and everything happens √2.5 = 1.6 times slower than with the print.
/// When the 12 close into the capsid they are frozen into one molecule (see <see cref="PolioCapsid"/>), which hands can
/// take out of the container and scale. The assembly menu beside the movie menu sets the pegs' length, the magnets'
/// strength, and Original (12 plain pentamers) or Capped (12 each with its own pattern of tubes, which join into loops
/// when the capsid closes), and puts in one more pentamer.
/// The HK97 assembly movie (<see cref="MovieDefinition.HK97Assembly"/>) is a second one of these on the same container
/// (<see cref="molecule"/> "HK97 pentamer"): the same, with pentamers cut from the bacteriophage HK97 capsid, each a
/// penton and its five hexons with magnets on its five zigzag sides, at ×3; its capped ones get their tube patterns
/// chosen at Start (see <see cref="CapsomerTubes"/>). Only the one whose molecule the chosen movie assembles plays.
/// The Chiral separation movie (<see cref="MovieDefinition.ChiralSeparation"/>) is a third (<see cref="molecule"/>
/// "Chiral polio pentamer"), at ×3: the poliovirus pentamers in two kinds, told apart by colour (sage green and plum,
/// plain or capped), the second with its magnets reversed (see <see cref="PentamerCharges.reversed"/>). Start puts in
/// 15 of each (three more than a capsid needs, in a box as big as for 24): two of a kind hold together as before, a
/// pentamer meeting one of the other kind is pushed away and never holds to it, so the two kinds sort themselves out
/// as they assemble, each into capsids of its own colour. Once one kind has closed a capsid, Add pentamer adds the other.
/// In a session the host decides the edges (when they form, their holds, when they come apart, the freezing) and
/// everyone sees them; each headset moves the pentamers it simulates. Works when not connected too. Log tag [Movie].
/// </summary>
public class PentamerAssembly : NetworkBehaviour
{
    /// <summary>The molecule that assembles.</summary>
    public const string k_Molecule = "Polio pentamer";

    /// <summary>The HK97 assembly movie's piece: one penton and the five hexons round it (see <see cref="CapsomerTubes"/>).</summary>
    public const string k_HK97Molecule = "HK97 pentamer";

    /// <summary>The Chiral separation movie's pieces: poliovirus pentamers of two kinds, the second with its magnets reversed.</summary>
    public const string k_ChiralMolecule = "Chiral polio pentamer";

    /// <summary>How many Start puts in an empty container, and how many make the capsid.</summary>
    public const int k_Count = 12;

    /// <summary>The edges of the intact capsid (a dodecahedron's).</summary>
    public const int k_CapsidEdges = 30;

    /// <summary>How long a new edge holds fast at first (seconds; the movie menu's second slider, 10 s to 1 min).</summary>
    public const float k_DefaultHoldTime = 20f;

    /// <summary>The 3D-printed pentamer's width (meters): Oleg's law's L is the pentamers' size against it.</summary>
    public const float k_PrintWidth = 0.063f;

    [SerializeField]
    [Tooltip("The molecule whose pieces this assembles (its movie's 'assembles'): Polio pentamer, or HK97 pentamer.")]
    string m_Molecule = k_Molecule;

    [SerializeField]
    [Tooltip("The movie's name, for the log and the assembly menu.")]
    string m_Title = "Poliovirus assembly";

    [SerializeField]
    [Tooltip("How fast the pentamers move at room temperature at the print's size (m/s); larger ones faster (Oleg's law).")]
    float m_RoomSpeed = 0.1f;

    [SerializeField]
    [Tooltip("The pull of one + on one − at their place in the intact capsid (15 Å apart), as an acceleration of a pentamer at the print's size (m/s²).")]
    float m_MagnetAcceleration = 2f;

    [SerializeField]
    [Tooltip("How far apart (Å at true size) one + and one − are when their pull is Magnet acceleration.")]
    float m_PairSeparation = 15f;

    [SerializeField]
    [Tooltip("How close (Å) a + and a − get before their pull stops growing: the magnet's own size.")]
    float m_Softening = 6f;

    [SerializeField]
    [Tooltip("Pentamers farther apart than this (in pentamer widths, centre to centre) don't feel each other's magnets.")]
    float m_Reach = 1.4f;

    [SerializeField]
    [Tooltip("How far (degrees) a pentamer may be turned from its place beside another and still be taken as come together.")]
    float m_AlignAngle = 30f;

    [SerializeField]
    [Tooltip("The least distance (Å) from its place that counts as come together, however small the charges.")]
    float m_MinAlignDistance = 20f;

    [SerializeField]
    [Tooltip("A held edge breaks under a pull or blow of more than this times the lighter pentamer's weight (m/s²), times the magnets' strength (Oleg's law's M).")]
    float m_BreakAcceleration = 40f;

    [SerializeField]
    [Tooltip("An edge held only by its magnets has come apart when the two are out of line by this many times the alignment distance (or twice the angle).")]
    float m_ApartFactor = 2f;

    [SerializeField]
    [Tooltip("Seconds (at the print's size) two pentamers knocked apart wait before they can hold together again.")]
    float m_Rest = 1f;

    [SerializeField]
    [Tooltip("Oleg's law's M: the magnets' strength against the print's.")]
    float m_MagnetStrength = 1f;

    [SerializeField]
    [Tooltip("Oleg's law's A: the shaking's acceleration against the print's.")]
    float m_Shaking = 1f;

    [SerializeField]
    [Tooltip("The most an edge held only by its magnets pulls its two pentamers back into place, as an acceleration of the lighter (m/s², times the magnets' strength): a quarter of a held edge's, so a hard shake knocks it apart.")]
    float m_SeatAcceleration = 10f;

    [SerializeField]
    [Tooltip("How much an edge held only by its magnets calms its two pentamers' motion against each other (1: just enough that they settle without bouncing).")]
    float m_SeatDamping = 1f;

    [SerializeField]
    [Tooltip("Whether a closed capsid is frozen into one molecule (see PolioCapsid) that hands can take out of the container and scale.")]
    bool m_FreezeClosed = true;

    [SerializeField]
    [Tooltip("The plain pentamer (Toy_Polio pentamer_Networked), which Start puts in when Original is chosen.")]
    GameObject m_Pentamer;

    [SerializeField]
    [Tooltip("The capped pentamers 1 to 10, one for each pattern of tubes. When Capped is chosen, Start puts in all 10 and two of them again, chosen at random. HK97: the one capped pentamer, whose tubes are chosen each Start (see CapsomerTubes).")]
    GameObject[] m_CappedPentamers = new GameObject[0];

    [SerializeField]
    [Tooltip("The frozen capsid (Toy_Polio capsid_Networked).")]
    GameObject m_CapsidPrefab;

    [SerializeField]
    [Tooltip("Chiral separation: the second kind's plain pentamer, its magnets reversed. Empty for a movie with one kind.")]
    GameObject m_ReversedPentamer;

    [SerializeField]
    [Tooltip("Chiral separation: the second kind's capped pentamers 1 to 10, their magnets reversed.")]
    GameObject[] m_ReversedCappedPentamers = new GameObject[0];

    [SerializeField]
    [Tooltip("Chiral separation: the capsid the second kind freezes into.")]
    GameObject m_ReversedCapsidPrefab;

    [SerializeField]
    [Tooltip("Chiral separation: the two kinds' names (their colours), the usual one first, for the menu and the log.")]
    string[] m_KindNames = { "green", "plum" };

    /// <summary>The pegs' length's range, as a fraction of the pentamer's width (the assembly menu's Charge length).</summary>
    public const float k_MinChargeLength = 0.02f, k_MaxChargeLength = 0.40f;

    /// <summary>The magnets' strength's range (the assembly menu's Magnet strength; 1 is their usual strength).</summary>
    public const float k_MinMagnetStrength = 0.1f, k_MaxMagnetStrength = 1.5f;

    readonly NetworkVariable<float> m_SharedChargeLength = new(PentamerCharges.k_DefaultChargeLength, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<float> m_SharedMagnetStrength = new(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_SharedCapped = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_SharedTubes = new((byte)PentamerTubes.Style.Pulses, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    float m_LocalChargeLength = PentamerCharges.k_DefaultChargeLength;
    float m_LocalMagnetStrength = 1f;
    bool m_LocalCapped;

    readonly NetworkList<PentamerBond> m_Bonds = new();
    readonly List<PentamerBond> m_LocalBonds = new();

    TunnelMovie m_Movie;
    TunnelContainer m_Container;
    readonly List<PentamerCharges> m_Inside = new();

    // What the edges and magnets need of each pentamer inside (m_Snapshots[i] is m_Inside[i]'s), worked out once a
    // physics step rather than once for each pair, and the edges as a set, so the 30 pentamers of Chiral separation
    // (870 pairs, 100 pairs of charges each) take a few milliseconds a step rather than most of a frame.
    sealed class Snapshot
    {
        public bool valid;
        public Vector3 centre;
        public float scale, width, metersPerAngstrom;
        public ulong key;
        public Vector3[] at = Array.Empty<Vector3>(), tip = Array.Empty<Vector3>();
        public int[] sign = Array.Empty<int>();
        // For the magnets: whether it is pushed here (simulated here, not in a hand), how strongly, its softening and
        // reach (squared), its centre of mass, and what it has felt this step.
        public bool receives, pulled;
        public float kqq, eps2, reach2;
        public Vector3 centreOfMass, force, torque;
    }

    readonly List<Snapshot> m_Snapshots = new();
    readonly HashSet<(ulong, ulong)> m_Bonded = new();
    readonly Dictionary<ulong, int> m_PieceSizes = new(), m_PieceEdges = new();
    readonly List<ulong> m_KeyList = new();
    readonly HashSet<(ulong, ulong)> m_WantedJoints = new();
    readonly List<(ulong, ulong)> m_JointKeys = new();

    /// <summary>
    /// How long the assembly movies' own work took on this headset (milliseconds, all containers together), and in how
    /// many physics steps, since <see cref="TakeStepTime"/> last asked: the frame rate log shows it.
    /// </summary>
    static double s_StepMilliseconds;
    static int s_Steps;

    /// <summary>The assembly movies' own time per physics step since the last call (ms), and the steps; then starts again.</summary>
    public static (double millisecondsPerStep, int steps) TakeStepTime()
    {
        var result = (s_Steps > 0 ? s_StepMilliseconds / s_Steps : 0.0, s_Steps);
        s_StepMilliseconds = 0.0;
        s_Steps = 0;
        return result;
    }
    readonly HashSet<(ulong, ulong)> m_BrokeHere = new();
    readonly Dictionary<(ulong, ulong), Joint> m_Joints = new();
    float m_JointStrength = 1f;
    float m_Clock;
    readonly Dictionary<(ulong, ulong), float> m_RestUntil = new();
    int m_Formed, m_KnockedApart, m_HoldsEnded;
    bool m_Closed;
    float m_NextReport;
    float m_ClosedAt = -1f;
    int m_Frozen;
    // Chiral separation: capsids frozen of each kind since it started (the usual kind, the reversed one).
    int m_FrozenUsual, m_FrozenReversed;

    // The leaderboard (see AssemblyLeaderboard): this run's capsids so far, whether it is on the board yet, and the
    // board as the host shares it (the best runs, as JSON), and which of the host's boards' versions that is.
    readonly List<AssemblyCapsidStats> m_RunCapsids = new();
    bool m_RunRecorded;
    readonly NetworkVariable<Unity.Collections.FixedString4096Bytes> m_SharedBoard = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    string m_LocalBoard = "";
    int m_BoardVersion = -1;
    bool m_BoardSharedSpawned;
    string m_BoardRead;
    AssemblyBoard m_Board = new();
    PolioCapsid m_LastCapsid;

    /// <summary>Whether it has two kinds of pentamer, the second with its magnets reversed (Chiral separation).</summary>
    public bool twoKinds => m_ReversedPentamer != null;

    /// <summary>Chiral separation: how many of each kind Start puts in, three more than a capsid needs.</summary>
    public const int k_ChiralEach = 15;

    /// <summary>How many Start puts in an empty container: 12, or 15 of each kind (Chiral separation).</summary>
    public int startCount => twoKinds ? 2 * k_ChiralEach : k_Count;

    /// <summary>
    /// How many pieces the container is given room for when Start fills it: 12, or for Chiral separation 24 (its 30
    /// pentamers go in a box as big as for 24, so they meet more often).
    /// </summary>
    public int roomFor => twoKinds ? 2 * k_Count : k_Count;

    /// <summary>The movie's leaderboard as the host shares it: its best runs, Original and Capped (see <see cref="AssemblyLeaderboard"/>).</summary>
    public AssemblyBoard board
    {
        get
        {
            string shared = IsSpawned ? m_SharedBoard.Value.ToString() : m_LocalBoard;
            if (shared != m_BoardRead)
            {
                m_BoardRead = shared;
                m_Board = AssemblyLeaderboard.Read(shared);
            }
            return m_Board;
        }
    }

    /// <summary>Chiral separation: the two kinds' names, the usual one first (null for a movie with one kind).</summary>
    public IList<string> kindNames => twoKinds ? m_KindNames : null;

    /// <summary>Chiral separation: the colours the menu writes the two kinds' names in, lighter than their pentamers' so they read on it.</summary>
    public static readonly string[] k_KindTextColours = { "#7FC487", "#C88FBE" };

    /// <summary>Chiral separation: how many capsids of the usual kind, and of the reversed kind, have frozen since it started.</summary>
    public (int usual, int reversed) frozenKinds => (m_FrozenUsual, m_FrozenReversed);

    /// <summary>A kind's name (Chiral separation: its colour): the usual one, or the one with its magnets reversed.</summary>
    public string KindName(bool reversed) => m_KindNames != null && m_KindNames.Length == 2 ? m_KindNames[reversed ? 1 : 0] : reversed ? "reversed" : "usual";

    /// <summary>The second kind's prefabs (Chiral separation): the plain pentamer, the capped ones, the capsid.</summary>
    public GameObject reversedPentamerPrefab => m_ReversedPentamer;
    public IReadOnlyList<GameObject> reversedCappedPrefabs => m_ReversedCappedPentamers;
    public GameObject reversedCapsidPrefab => m_ReversedCapsidPrefab;

    /// <summary>Whether the movie chosen on its container is this one (Poliovirus assembly, HK97 assembly or Chiral separation).</summary>
    public bool active => m_Movie != null && m_Movie.definition.selfAssembly && string.Equals(m_Movie.definition.assembles, m_Molecule, StringComparison.OrdinalIgnoreCase);

    /// <summary>The molecule whose pieces this assembles: Polio pentamer, or HK97 pentamer.</summary>
    public string molecule => m_Molecule;

    /// <summary>The movie's name: Poliovirus assembly, or HK97 assembly.</summary>
    public string title => m_Title;

    /// <summary>How wide one of its pieces is (Å at true size): 178 for the poliovirus pentamer.</summary>
    public float pieceWidthAngstroms => m_Pentamer != null && m_Pentamer.TryGetComponent(out PentamerCharges p) ? p.widthAngstroms : 178f;

    /// <summary>Whether its capped pieces carry tubes chosen at each Start (HK97, see <see cref="CapsomerTubes"/>) rather than one fixed pattern each.</summary>
    public bool chosenTubes => m_CappedPentamers.Any(p => p != null && p.GetComponent<CapsomerTubes>() != null);

    /// <summary>How many edges hold now.</summary>
    public int bondCount => IsSpawned ? m_Bonds.Count : m_LocalBonds.Count;

    public PentamerBond Bond(int i) => IsSpawned ? m_Bonds[i] : m_LocalBonds[i];

    /// <summary>The pentamers in the container (as of the last physics step).</summary>
    public IReadOnlyList<PentamerCharges> inside => m_Inside;

    /// <summary>Seconds it has played (on the host).</summary>
    public float clock => m_Clock;

    /// <summary>Edges formed, knocked apart, and whose hold ended, since it started (on the host).</summary>
    public int formed => m_Formed;
    public int knockedApart => m_KnockedApart;
    public int holdsEnded => m_HoldsEnded;

    /// <summary>Whether all 12 pentamers are one closed capsid (30 edges).</summary>
    public bool closed => m_Closed;

    /// <summary>How many capsids closed and were frozen into one piece since it started.</summary>
    public int frozen => m_Frozen;

    /// <summary>The last capsid frozen (or null).</summary>
    public PolioCapsid lastCapsid => m_LastCapsid;

    bool decides => !IsSpawned || IsServer;

    #region Settings (the assembly menu's; shared in a session, decided on the host)

    /// <summary>How far the pegs stand out of their walls, as a fraction of the pentamer's width (the assembly menu's Charge length).</summary>
    public float chargeLength => IsSpawned ? m_SharedChargeLength.Value : m_LocalChargeLength;

    /// <summary>How hard the magnets pull (1: their usual strength), the assembly menu's Magnet strength.</summary>
    public float magnetStrength => IsSpawned ? m_SharedMagnetStrength.Value : m_LocalMagnetStrength;

    /// <summary>Whether Start puts in 12 capped pentamers (the 10 patterns of tubes, two of them twice) rather than 12 plain ones.</summary>
    public bool capped => IsSpawned ? m_SharedCapped.Value : m_LocalCapped;

    /// <summary>Whether a closed capsid is frozen into one molecule.</summary>
    public bool freezeClosed => m_FreezeClosed;

    /// <summary>For tests: whether a closed capsid is frozen into one molecule.</summary>
    public void SetFreezeClosed(bool value) => m_FreezeClosed = value;

    /// <summary>The plain pentamer's prefab.</summary>
    public GameObject pentamerPrefab => m_Pentamer;

    /// <summary>The capped pentamers' prefabs (1 to 10, one for each pattern of tubes).</summary>
    public IReadOnlyList<GameObject> cappedPrefabs => m_CappedPentamers;

    /// <summary>The frozen capsid's prefab.</summary>
    public GameObject capsidPrefab => m_CapsidPrefab;

    /// <summary>Sets the pegs' length (a fraction of the pentamer's width), for everyone.</summary>
    public void SetChargeLength(float fraction)
    {
        float value = Mathf.Clamp(Mathf.Round(fraction * 100f) / 100f, k_MinChargeLength, k_MaxChargeLength);
        if (!IsSpawned)
            m_LocalChargeLength = value;
        else if (IsServer)
            m_SharedChargeLength.Value = value;
        else
            SetChargeLengthRpc(value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetChargeLengthRpc(float value) => SetChargeLength(value);

    /// <summary>Sets the magnets' strength (1: their usual strength), for everyone; edges already together take it at once.</summary>
    public void SetMagnetStrength(float strength)
    {
        float value = Mathf.Clamp(Mathf.Round(strength * 20f) / 20f, k_MinMagnetStrength, k_MaxMagnetStrength);
        if (!IsSpawned)
            m_LocalMagnetStrength = value;
        else if (IsServer)
            m_SharedMagnetStrength.Value = value;
        else
            SetMagnetStrengthRpc(value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetMagnetStrengthRpc(float value) => SetMagnetStrength(value);

    /// <summary>
    /// Original (false) or Capped (true), for everyone: the pentamers in the container (and a frozen capsid still in
    /// it) are taken away, and Start puts in the plain ones or 12 capped ones.
    /// </summary>
    public void SetCapped(bool value)
    {
        if (IsSpawned && !IsServer)
        {
            SetCappedRpc(value);
            return;
        }
        if (value && m_CappedPentamers.Count(p => p != null) == 0)
        {
            m_Movie.Announce("There are no capped pentamers (run Tunnel > Movie > Build Pentamer Assembly).");
            return;
        }
        if (IsSpawned)
            m_SharedCapped.Value = value;
        else
            m_LocalCapped = value;
        int taken = m_Movie.EmptyAssembly(value ? "capped pentamers chosen" : "original pentamers chosen");
        string capped = chosenTubes
            ? "Capped: Start puts in 12 capped pentamers; their pentons have all 10 pentagon patterns of tubes and two of them again, their 60 hexons all 28 hexagon patterns twice and four again, chosen at random each Start, and the tubes join into loops when the capsid closes"
            : twoKinds
            ? $"Capped: Start puts in {k_ChiralEach} capped {KindName(false)} pentamers and {k_ChiralEach} capped {KindName(true)} ones (magnets reversed), each kind all 10 patterns of tubes and {k_ChiralEach - 10} of them again chosen at random, and the tubes join into loops when a capsid closes"
            : "Capped: Start puts in 12 capped pentamers, all 10 patterns of tubes and two of them again chosen at random, and the tubes join into loops when the capsid closes";
        string original = twoKinds
            ? $"Original: Start puts in {k_ChiralEach} plain {KindName(false)} pentamers and {k_ChiralEach} plain {KindName(true)} ones (magnets reversed)"
            : "Original: Start puts in 12 plain pentamers";
        m_Movie.Announce($"{(value ? capped : original)}." +
            (taken > 0 ? $" {taken} taken out of the container." : ""));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetCappedRpc(bool value) => SetCapped(value);

    /// <summary>How the capped pentamers' tubes are drawn, for everyone (see <see cref="SetTubes"/>).</summary>
    public PentamerTubes.Style tubes => PentamerTubes.style;

    /// <summary>
    /// Draws every capped pentamer's tubes, in the container and in closed capsids (the spawn nozzle's and the capsid
    /// array's too), for everyone: as pulses, as DNA, RNA or ssRNA models in their place, or each closed capsid's loops
    /// as snakes (see <see cref="PentamerTubes"/>).
    /// </summary>
    public void SetTubes(PentamerTubes.Style value)
    {
        if (IsSpawned && !IsServer)
        {
            SetTubesRpc((byte)value);
            return;
        }
        // Every assembly movie's, so a headset joining later is told the same by each.
        foreach (var assembly in FindObjectsByType<PentamerAssembly>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (assembly.IsSpawned)
                assembly.m_SharedTubes.Value = (byte)value;
        PentamerTubes.SetStyle(value);
        Debug.Log($"[Movie] {name}: tubes drawn as {TubesName(value)}");
        m_Movie?.Announce(value switch
        {
            PentamerTubes.Style.Snakes => "Tubes: each loop of a closed capsid is a snake, crawling round with its head just behind its own tail; its markings go by the loop's length.",
            PentamerTubes.Style.Dna or PentamerTubes.Style.Rna or PentamerTubes.Style.SsRna =>
                $"Tubes: each capped pentamer's tubes drawn as {TubesName(value)}, light while they assemble and in detail once a capsid closes, the pulse running along them.",
            _ => "Tubes: a pulse runs round each loop of a closed capsid.",
        });
    }

    static string TubesName(PentamerTubes.Style value) => value switch
    {
        PentamerTubes.Style.Dna => "DNA (a B-form double helix)",
        PentamerTubes.Style.Rna => "RNA (an A-form double helix)",
        PentamerTubes.Style.SsRna => "single-stranded RNA (one strand of an A-form helix)",
        PentamerTubes.Style.Snakes => "snakes",
        _ => "pulses",
    };

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetTubesRpc(byte value) => SetTubes((PentamerTubes.Style)value);

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        m_SharedTubes.OnValueChanged += OnSharedTubes;
        if (m_SharedTubes.Value != (byte)PentamerTubes.Style.Pulses)
            PentamerTubes.SetStyle((PentamerTubes.Style)m_SharedTubes.Value);
    }

    public override void OnNetworkDespawn()
    {
        m_SharedTubes.OnValueChanged -= OnSharedTubes;
        base.OnNetworkDespawn();
    }

    void OnSharedTubes(byte before, byte now) => PentamerTubes.SetStyle((PentamerTubes.Style)now);

    /// <summary>
    /// Box or Sphere on the assembly menu: puts the movie in a container of that shape in this one's place, for
    /// everyone (on the host): a new container (a sphere as roomy as the box, a box as wide as the sphere) with this
    /// movie chosen and its settings (Original or Capped, hold time, charge size and length, magnet strength, heat,
    /// viscosity, motion), and this container and its pieces gone; Start then fills the new one. Frozen capsids stay.
    /// Returns the new container (here, or on the host; null when asked of the host from elsewhere, or unchanged).
    /// </summary>
    public TunnelContainer SetContainerShape(TunnelContainer.Shape shape)
    {
        if (IsSpawned && !IsServer)
        {
            SetContainerShapeRpc((byte)shape);
            return null;
        }
        var container = m_Movie != null ? m_Movie.container : null;
        if (container == null || container.shape == shape || shape == TunnelContainer.Shape.SplatBox)
            return null;
        var registry = m_Movie.prefabs;
        var prefab = registry == null ? null : shape == TunnelContainer.Shape.Sphere ? registry.containerSphere : registry.containerBox;
        if (prefab == null)
        {
            m_Movie.Announce($"There is no {shape} container to change to (run Tunnel > Containers > Build Containers).");
            return null;
        }
        var t = container.transform;
        var size = t.lossyScale;
        float largest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        // A sphere of about the box's room (its volume about the box's), or a box as wide as the sphere.
        var newSize = shape == TunnelContainer.Shape.Sphere ? Vector3.one * Mathf.Min(1.5f, largest * k_SphereForBox) : Vector3.one * largest;

        // Placed and set up before it wakes, as the Containers list places one (its network transform takes its pose when made).
        var holder = new GameObject("Container Holder");
        holder.SetActive(false);
        var made = Instantiate(prefab, holder.transform);
        made.transform.SetPositionAndRotation(t.position, t.rotation);
        made.transform.localScale = newSize;
        var next = made.GetComponent<TunnelContainer>();
        next.Preset(false, 0, container.viscosity, container.temperature, container.motion);
        made.transform.SetParent(null, true);
        Destroy(holder);
        if (IsSpawned && made.TryGetComponent(out NetworkObject networkObject))
            networkObject.Spawn(true);

        // This movie on it, as set here.
        var movie = next.movie;
        var assembly = made.GetComponents<PentamerAssembly>().FirstOrDefault(a => a.m_Molecule == m_Molecule);
        if (movie != null)
        {
            movie.SetMovie(m_Movie.definition);
            movie.SetBindingTime(m_Movie.bindingTime);
            movie.SetSiteDiameter(m_Movie.siteDiameter);
            next.SetViscosity(container.viscosity);
            next.SetTemperature(container.temperature);
            next.SetMotion(container.motion);
            if (m_Movie.controlsShown)
                movie.SetControls(true);
        }
        if (assembly != null)
        {
            assembly.SetFreezeClosed(m_FreezeClosed);
            if (capped)
                assembly.SetCapped(true);
            assembly.SetChargeLength(chargeLength);
            assembly.SetMagnetStrength(magnetStrength);
        }
        string word = shape == TunnelContainer.Shape.Sphere ? "sphere" : "box";
        Debug.Log($"[Movie] {m_Title}: moved from the {container.shape} to a {word} {newSize.x * 100f:0} cm across ({(IsSpawned ? "for everyone" : "not connected")})");
        movie?.Announce($"{m_Title} in a {word} {newSize.x * 100f:0} cm across: Start fills it with {startCount} pentamers.");

        // This container goes, with the pieces in it (a frozen capsid stays in the tunnel).
        foreach (var piece in m_Inside.ToList())
            if (piece != null)
                TunnelContainer.RemoveForEveryone(piece.gameObject);
        TunnelContainer.RemoveForEveryone(container.gameObject);
        return next;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetContainerShapeRpc(byte shape) => SetContainerShape((TunnelContainer.Shape)shape);

    /// <summary>A sphere's width against a box's side for about the same room (the cube root of 6 / π).</summary>
    public const float k_SphereForBox = 1.24f;

    /// <summary>A piece to put in the container: its prefab, and (HK97 capped) the pattern of its tubes.</summary>
    public struct Piece
    {
        public GameObject prefab;
        public ulong tubes;
    }

    /// <summary>
    /// The pieces Start puts in: as <see cref="PiecesToStart"/>, and for HK97's capped pentamers the patterns of
    /// their tubes, chosen afresh (see <see cref="CapsomerTubes.ChooseStartPatterns"/>).
    /// </summary>
    public List<Piece> StartPieces()
    {
        if (capped && chosenTubes)
        {
            var prefab = m_CappedPentamers.First(p => p != null && p.GetComponent<CapsomerTubes>() != null);
            var patterns = CapsomerTubes.ChooseStartPatterns(k_Count);
            Debug.Log($"[Movie] {name}: {m_Title} Capped: pentons {string.Join(" ", patterns.Select(CapsomerTubes.PentonPattern))}; " +
                $"hexon patterns {string.Join(" ", patterns.SelectMany(t => Enumerable.Range(0, CapsomerTubes.k_Hexons).Select(k => CapsomerTubes.HexonPattern(t, k).pattern)).OrderBy(x => x))}");
            return patterns.Select(t => new Piece { prefab = prefab, tubes = t }).ToList();
        }
        return PiecesToStart().Select(p => new Piece { prefab = p }).ToList();
    }

    /// <summary>Gives a piece just made (not yet shared) the pattern of its tubes, if it has chosen tubes.</summary>
    public static void Apply(GameObject made, ulong tubes)
    {
        if (made != null && tubes != CapsomerTubes.k_None && made.TryGetComponent(out CapsomerTubes chosen))
            chosen.Preset(tubes);
    }

    /// <summary>Whether a piece is one of this movie's (a poliovirus pentamer, or an HK97 one).</summary>
    public bool Mine(PentamerCharges p) => p != null && string.Equals(p.family, m_Molecule, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The prefabs Start puts in: 12 plain pentamers, or capped ones: each of the 10 patterns of tubes once, and two
    /// different ones of them a second time, chosen at random each Start so that no pattern is favoured (Chiral
    /// separation: 15 of each kind, five patterns a second time).
    /// </summary>
    public List<GameObject> PiecesToStart()
    {
        if (capped && chosenTubes)
            return Enumerable.Repeat(m_CappedPentamers.First(p => p != null), k_Count).ToList();
        // Chiral separation: 15 of each kind, the usual ones first.
        int each = twoKinds ? k_ChiralEach : k_Count;
        var pieces = PiecesToStart(m_Pentamer, m_CappedPentamers, each);
        if (twoKinds)
            pieces.AddRange(PiecesToStart(m_ReversedPentamer, m_ReversedCappedPentamers, each));
        return pieces;
    }

    // One kind's (12, or 15): plain, or capped (the 10 patterns and as many different ones of them again as it takes).
    List<GameObject> PiecesToStart(GameObject plain, GameObject[] cappedOnes, int count)
    {
        if (capped)
        {
            var patterns = cappedOnes.Where(p => p != null).ToList();
            var again = patterns.OrderBy(_ => UnityEngine.Random.value).Take(Mathf.Max(0, count - patterns.Count)).ToList();
            if (again.Count > 0)
                Debug.Log($"[Movie] {name}: Capped: the 10 patterns, and {string.Join(" and ", again.Select(p => p.name))} again");
            return patterns.Concat(again).ToList();
        }
        return plain != null ? Enumerable.Repeat(plain, count).ToList() : new List<GameObject>();
    }

    /// <summary>
    /// The piece Add pentamer puts in: a plain one, or the capped one there are fewest of in the container (HK97: with
    /// the penton pattern there are fewest of, and hexon patterns chosen at random). Chiral separation: of the kind
    /// that has closed fewer capsids, so that once one kind has assembled the extra pentamers are of the other; when
    /// both have closed as many, of the kind there are fewer of in the container (either, when there are as many).
    /// </summary>
    public Piece PieceToAdd()
    {
        bool reversedOne = false;
        if (twoKinds)
        {
            int usual = 0, reversedHere = 0;
            foreach (var p in PentamerCharges.all)
                if (Mine(p) && p.isActiveAndEnabled && p.body != null && m_Container != null && m_Container.Contains(p.body.worldCenterOfMass))
                {
                    if (p.reversed)
                        reversedHere++;
                    else
                        usual++;
                }
            reversedOne = m_FrozenReversed != m_FrozenUsual
                ? m_FrozenReversed < m_FrozenUsual
                : reversedHere < usual || (reversedHere == usual && UnityEngine.Random.value < 0.5f);
        }
        var plain = reversedOne ? m_ReversedPentamer : m_Pentamer;
        var cappedOnes = reversedOne ? m_ReversedCappedPentamers : m_CappedPentamers;
        if (!capped)
            return new Piece { prefab = plain };
        if (chosenTubes)
        {
            var pentons = new int[CapsomerTubes.k_PentonPatterns.Length];
            foreach (var p in PentamerCharges.all)
                if (Mine(p) && p.isActiveAndEnabled && p.body != null && m_Container != null && m_Container.Contains(p.body.worldCenterOfMass)
                    && p.TryGetComponent(out CapsomerTubes tubes) && CapsomerTubes.PentonPattern(tubes.pattern) >= 0)
                    pentons[CapsomerTubes.PentonPattern(tubes.pattern)]++;
            int fewest = Enumerable.Range(0, pentons.Length).OrderBy(i => pentons[i]).ThenBy(_ => UnityEngine.Random.value).First();
            return new Piece { prefab = m_CappedPentamers.First(p => p != null && p.GetComponent<CapsomerTubes>() != null), tubes = CapsomerTubes.RandomPattern(fewest) };
        }
        var here = new Dictionary<int, int>();
        foreach (var p in PentamerCharges.all)
            if (p != null && p.isActiveAndEnabled && p.body != null && m_Container != null && m_Container.Contains(p.body.worldCenterOfMass) && p.reversed == reversedOne)
                here[p.kind] = here.TryGetValue(p.kind, out int n) ? n + 1 : 1;
        return new Piece
        {
            prefab = cappedOnes.Where(p => p != null)
                .OrderBy(p => here.TryGetValue(p.GetComponent<PentamerCharges>().kind, out int n) ? n : 0).FirstOrDefault(),
        };
    }

    /// <summary>A pentamer or capsid prefab of the movie's by its name in the Molecules list (as the starting state keeps them), or null.</summary>
    public GameObject PrefabNamed(string molecule)
    {
        foreach (var prefab in m_CappedPentamers.Append(m_Pentamer).Append(m_CapsidPrefab)
            .Concat(m_ReversedCappedPentamers ?? new GameObject[0]).Append(m_ReversedPentamer).Append(m_ReversedCapsidPrefab))
            if (prefab != null && string.Equals(CapsidSites.MoleculeName(prefab), molecule, StringComparison.OrdinalIgnoreCase))
                return prefab;
        return null;
    }

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Pentamer Assembly.</summary>
    public void Configure(GameObject pentamer, GameObject[] capped, GameObject capsid)
    {
        m_Pentamer = pentamer;
        m_CappedPentamers = capped;
        m_CapsidPrefab = capsid;
    }

    /// <summary>Set by Tunnel > Movie > Build Chiral Separation: the second kind's pentamers (magnets reversed) and capsid, and the two kinds' names.</summary>
    public void ConfigureReversed(GameObject pentamer, GameObject[] capped, GameObject capsid, string usualName, string reversedName)
    {
        m_ReversedPentamer = pentamer;
        m_ReversedCappedPentamers = capped;
        m_ReversedCapsidPrefab = capsid;
        m_KindNames = new[] { usualName, reversedName };
    }

    /// <summary>Set by Tunnel > Movie > Build HK97 Assembly: which molecule it assembles and its movie's name.</summary>
    public void SetMolecule(string molecule, string title)
    {
        m_Molecule = molecule;
        m_Title = title;
    }
#endif

    #endregion

    void Awake()
    {
        m_Movie = GetComponent<TunnelMovie>();
        m_Container = GetComponent<TunnelContainer>();
    }

    public override void OnDestroy()
    {
        DropJoints();
        base.OnDestroy();
    }

    #region Oleg's law

    /// <summary>Oleg's law's L for a pentamer: its width against the 3D print's.</summary>
    public static float ScaleOf(PentamerCharges p) => p.width / k_PrintWidth;

    /// <summary>Oleg's law's D for pieces of size L: L × M² / A.</summary>
    public float DensityFor(float L) => L * m_MagnetStrength * m_MagnetStrength / Mathf.Max(1e-3f, m_Shaking);

    /// <summary>How much slower than the print it all happens for pieces of size L: √(L / A).</summary>
    public float TimeScaleFor(float L) => Mathf.Sqrt(L / Mathf.Max(1e-3f, m_Shaking));

    /// <summary>The law's numbers for the pentamers here, as the menu shows them.</summary>
    public string olegNote
    {
        get
        {
            float L = m_Inside.Count > 0 && m_Inside[0] != null ? ScaleOf(m_Inside[0]) : 0f;
            if (L <= 0f)
                return "";
            return $"Oleg's law L·M² = D·A: pieces ×{L:0.0#} the print's size, magnets ×{m_MagnetStrength:0.#}, " +
                $"density ×{DensityFor(L):0.0#}, shaking ×{m_Shaking:0.#}: ×{TimeScaleFor(L):0.0#} slower than the print";
        }
    }

    // Its mass and motion as the law has them.
    void ApplyLaw(PentamerCharges p)
    {
        if (p.physics == null)
            return;
        float L = ScaleOf(p);
        p.physics.densityFactor = DensityFor(L);
        p.physics.roomSpeedOverride = m_RoomSpeed * Mathf.Sqrt(L * m_Shaking);
        p.physics.motionTimeScale = TimeScaleFor(L);
    }

    #endregion

    void FixedUpdate()
    {
        if (active && decides)
            ShareBoard();
        if (!active)
        {
            if (bondCount > 0 && decides)
                ClearBonds();
            DropJoints();
            m_Inside.Clear();
            return;
        }

        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        Step();
        s_StepMilliseconds += (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        s_Steps++;
    }

    // One physics step of the movie (while it is the container's movie).
    void Step()
    {
        m_Inside.Clear();
        foreach (var p in PentamerCharges.all)
            if (p != null && p.isActiveAndEnabled && p.body != null && m_Container.Contains(p.body.worldCenterOfMass) && Mine(p))
                m_Inside.Add(p);
        float size = m_Movie.siteDiameter, length = chargeLength;
        bool shown = m_Movie.showSites;
        foreach (var p in m_Inside)
        {
            p.Present(this, size, length, shown);
            ApplyLaw(p);
        }

        if (!m_Movie.isPlaying)
        {
            SyncJoints();
            return;
        }
        if (decides)
        {
            m_Clock += Time.fixedDeltaTime;
            Prune();
            EndHolds();
            CheckApart();
            FindNew();
            Count();
            Report();
        }
        SyncJoints();
        ApplyMagnets();
    }

    #region Edges (decided on the host, or here not connected)

    void AddBond(PentamerBond bond)
    {
        if (IsSpawned)
            m_Bonds.Add(bond);
        else
            m_LocalBonds.Add(bond);
    }

    void SetBond(int i, PentamerBond bond)
    {
        if (IsSpawned)
            m_Bonds[i] = bond;
        else
            m_LocalBonds[i] = bond;
    }

    void RemoveBondAt(int i)
    {
        if (IsSpawned)
            m_Bonds.RemoveAt(i);
        else
            m_LocalBonds.RemoveAt(i);
    }

    void ClearBonds()
    {
        if (IsSpawned)
            m_Bonds.Clear();
        else
            m_LocalBonds.Clear();
    }

    /// <summary>
    /// On the host (or here, not connected): every edge lets go (another movie chosen, Play again, or Original /
    /// Capped). Returns how many there were.
    /// </summary>
    public int ReleaseAll(string why)
    {
        int count = bondCount;
        if (count > 0)
            Debug.Log($"[Movie] {name}: {m_Title}: {count} edge{(count == 1 ? "" : "s")} let go ({why})");
        if (decides)
            ClearBonds();
        DropJoints();
        m_RestUntil.Clear();
        m_Closed = false;
        m_ClosedAt = -1f;
        return count;
    }

    /// <summary>Called when it starts (or starts again): its clock and counts begin again.</summary>
    public void Began()
    {
        m_Clock = 0f;
        m_Formed = m_KnockedApart = m_HoldsEnded = m_Frozen = m_FrozenUsual = m_FrozenReversed = 0;
        m_RunCapsids.Clear();
        m_RunRecorded = false;
        m_Closed = false;
        m_ClosedAt = -1f;
        m_NextReport = 30f;
        m_RestUntil.Clear();
    }

    static (ulong, ulong) Pair(ulong x, ulong y) => x < y ? (x, y) : (y, x);

    // Edges whose pentamers are gone or have left the container.
    void Prune()
    {
        for (int i = bondCount - 1; i >= 0; i--)
        {
            var bond = Bond(i);
            var a = PentamerCharges.Find(bond.a);
            var b = PentamerCharges.Find(bond.b);
            if (a == null || b == null || !m_Inside.Contains(a) || !m_Inside.Contains(b))
                RemoveBondAt(i);
        }
    }

    /// <summary>Ends every edge's hold now: only their magnets hold them from here on.</summary>
    public void EndHoldsNow()
    {
        for (int i = 0; i < bondCount; i++)
        {
            var bond = Bond(i);
            if (bond.held)
            {
                bond.heldUntil = m_Clock;
                SetBond(i, bond);
            }
        }
        EndHolds();
        SyncJoints();
    }

    void EndHolds()
    {
        for (int i = 0; i < bondCount; i++)
        {
            var bond = Bond(i);
            if (!bond.held || m_Clock < bond.heldUntil)
                continue;
            bond.held = false;
            SetBond(i, bond);
            m_HoldsEnded++;
            Debug.Log($"[Movie] {name}: {m_Title}: an edge's hold ended at {m_Clock:0} s; only its magnets hold it now");
        }
    }

    /// <summary>How far b is from its place beside a in the intact capsid (meters) and how far turned (degrees).</summary>
    public static (float distance, float angle) OutOfLine(PentamerCharges a, PentamerCharges b, int pose)
    {
        var target = Target(a, pose);
        return ((b.transform.position - target.position).magnitude, Quaternion.Angle(b.transform.rotation, target.rotation));
    }

    /// <summary>Where the intact capsid puts a neighbour beside a (in the world).</summary>
    public static Pose Target(PentamerCharges a, int pose)
    {
        var g = a.NeighbourPose(pose);
        var t = a.transform;
        return new Pose(t.TransformPoint(g.position), t.rotation * g.rotation);
    }

    /// <summary>How near its place a pentamer has to come to count as come together (meters): the charges' size.</summary>
    public float AlignDistance(PentamerCharges p) =>
        Mathf.Max(m_Movie.siteDiameter * p.widthAngstroms, m_MinAlignDistance) * p.metersPerAngstrom;

    void CheckApart()
    {
        for (int i = bondCount - 1; i >= 0; i--)
        {
            var bond = Bond(i);
            var a = PentamerCharges.Find(bond.a);
            var b = PentamerCharges.Find(bond.b);
            if (a == null || b == null)
                continue;
            var (distance, angle) = OutOfLine(a, b, bond.pose);
            float tolerance = AlignDistance(a);
            bool broke = bond.held && m_Joints.TryGetValue(Pair(bond.a, bond.b), out var joint) && joint == null;
            bool apart = distance > m_ApartFactor * tolerance || angle > 2f * m_AlignAngle;
            if (!broke && !apart)
                continue;
            RemoveBondAt(i);
            // Its joint goes with it: a seat left behind would pull the two back together however far apart they were knocked.
            if (m_Joints.TryGetValue(Pair(bond.a, bond.b), out var gone) && gone != null)
                Destroy(gone);
            m_Joints.Remove(Pair(bond.a, bond.b));
            m_RestUntil[Pair(bond.a, bond.b)] = m_Clock + m_Rest * TimeScaleFor(ScaleOf(a));
            m_KnockedApart++;
            Debug.Log($"[Movie] {name}: {m_Title}: an edge {(bond.held ? "held fast" : "held by its magnets")} was knocked apart at {m_Clock:0} s " +
                $"({(broke ? "a blow broke its hold" : $"{distance * 100f:0.0} cm and {angle:0}° out of line")})");
        }
    }

    // Pairs of pentamers that have come together as they sit in the intact capsid.
    void FindNew()
    {
        TakeSnapshots(false);
        RefreshBonded();
        for (int i = 0; i < m_Inside.Count; i++)
        {
            var p = m_Inside[i];
            var sp = m_Snapshots[i];
            if (!sp.valid)
                continue;
            float tolerance = AlignDistance(p);
            float scale = sp.scale;
            float apart = p.neighbourDistance * scale;
            for (int j = 0; j < m_Inside.Count; j++)
            {
                if (i == j)
                    continue;
                var o = m_Inside[j];
                var so = m_Snapshots[j];
                if (!so.valid || o.reversed != p.reversed)
                    continue; // Chiral separation: two kinds never hold together (their magnets push them apart)
                if (Mathf.Abs(so.scale / scale - 1f) > 0.03f)
                    continue; // not the same size: they don't fit together
                float distance = (so.centre - sp.centre).magnitude;
                if (Mathf.Abs(distance - apart) > tolerance * 1.5f)
                    continue;
                ulong pk = sp.key, ok = so.key;
                if (pk > ok)
                    continue; // each pair once, from the one with the smaller key
                if (m_Bonded.Contains(Pair(pk, ok)) || (m_RestUntil.TryGetValue(Pair(pk, ok), out float rest) && m_Clock < rest))
                    continue;
                int best = -1;
                float bestAngle = m_AlignAngle;
                for (int pose = 0; pose < 25; pose++)
                {
                    var (d, angle) = OutOfLine(p, o, pose);
                    if (d <= tolerance && angle <= bestAngle)
                    {
                        best = pose;
                        bestAngle = angle;
                    }
                }
                if (best < 0)
                    continue;
                // The holds run one after the other: this one after the last hold of either pentamer ends.
                float start = m_Clock;
                for (int b = 0; b < bondCount; b++)
                {
                    var other = Bond(b);
                    if (other.held && (other.a == pk || other.b == pk || other.a == ok || other.b == ok))
                        start = Mathf.Max(start, other.heldUntil);
                }
                float hold = m_Movie.bindingTime;
                AddBond(new PentamerBond { a = pk, b = ok, pose = (byte)best, held = true, heldUntil = start + hold });
                m_Bonded.Add(Pair(pk, ok));
                m_Formed++;
                var (d0, a0) = OutOfLine(p, o, best);
                Debug.Log($"[Movie] {name}: {m_Title}: two pentamers came together at {m_Clock:0} s ({d0 * 100f:0.0} cm, {a0:0}° from their places); " +
                    $"edge {m_Formed} since it started, held {start + hold - m_Clock:0} s{(start > m_Clock ? $" (after the hold of {start - m_Clock:0} s before it)" : "")}");
            }
        }
    }

    // Pieces: which pentamers are joined, by any edge.
    readonly Dictionary<ulong, ulong> m_Parent = new();

    ulong Root(ulong x)
    {
        while (m_Parent.TryGetValue(x, out ulong up) && up != x)
            x = up;
        return x;
    }

    /// <summary>The largest piece (pentamers joined by edges) and its edges.</summary>
    public (int pentamers, int edges) Largest()
    {
        m_Parent.Clear();
        foreach (var p in m_Inside)
            if (p != null)
                m_Parent[p.key] = p.key;
        for (int i = 0; i < bondCount; i++)
        {
            var bond = Bond(i);
            if (!m_Parent.ContainsKey(bond.a) || !m_Parent.ContainsKey(bond.b))
                continue;
            ulong ra = Root(bond.a), rb = Root(bond.b);
            if (ra != rb)
                m_Parent[ra] = rb;
        }
        var sizes = m_PieceSizes;
        var edges = m_PieceEdges;
        sizes.Clear();
        edges.Clear();
        m_KeyList.Clear();
        m_KeyList.AddRange(m_Parent.Keys);
        foreach (var key in m_KeyList)
        {
            ulong r = Root(key);
            sizes[r] = sizes.TryGetValue(r, out int n) ? n + 1 : 1;
        }
        for (int i = 0; i < bondCount; i++)
        {
            var bond = Bond(i);
            if (!m_Parent.ContainsKey(bond.a))
                continue;
            ulong r = Root(bond.a);
            edges[r] = edges.TryGetValue(r, out int n) ? n + 1 : 1;
        }
        if (sizes.Count == 0)
            return (0, 0);
        // The most pentamers, then the most edges.
        int bestSize = -1, bestEdges = -1;
        foreach (var piece in sizes)
        {
            int pieceEdges = edges.TryGetValue(piece.Key, out int e) ? e : 0;
            if (piece.Value > bestSize || (piece.Value == bestSize && pieceEdges > bestEdges))
            {
                bestSize = piece.Value;
                bestEdges = pieceEdges;
            }
        }
        return (bestSize, bestEdges);
    }

    void Count()
    {
        var (pentamers, edges) = Largest();
        bool closedNow = pentamers >= k_Count && edges >= k_CapsidEdges;
        if (closedNow && m_FreezeClosed)
        {
            // Frozen into one piece (and out of the assembly), unless a hand holds one of its pentamers: then when let go.
            if (TryFreeze())
                return;
        }
        if (closedNow && !m_Closed)
        {
            m_ClosedAt = m_Clock;
            m_Movie.Announce($"The capsid is closed: 12 pentamers held by 30 edges, {m_Clock:0} s after it started " +
                $"({m_Formed} edges formed, {m_KnockedApart} knocked apart on the way).");
        }
        else if (!closedNow && m_Closed)
            Debug.Log($"[Movie] {name}: {m_Title}: the capsid opened again at {m_Clock:0} s (largest piece {pentamers} pentamers, {edges} edges)");
        m_Closed = closedNow;
    }

    /// <summary>
    /// On the host (or here, not connected): the closed capsid's 12 pentamers become one molecule (see
    /// <see cref="PolioCapsid"/>): their edges and joints go, they are taken away and the capsid made in their place,
    /// and the menu says so, with the loops their tubes make.
    /// </summary>
    bool TryFreeze()
    {
        // Largest() has just found the pieces: the capsid is the one with 12.
        var roots = m_Inside.GroupBy(p => Root(p.key)).Where(g => g.Count() >= k_Count).ToList();
        if (roots.Count == 0)
            return false;
        var members = roots[0].ToList();
        if (members.Any(p => p.physics != null && p.physics.isHeld))
            return false;
        var keys = new HashSet<ulong>(members.Select(p => p.key));
        for (int i = bondCount - 1; i >= 0; i--)
            if (keys.Contains(Bond(i).a) || keys.Contains(Bond(i).b))
                RemoveBondAt(i);
        foreach (var key in m_Joints.Keys.ToList())
            if (keys.Contains(key.Item1) || keys.Contains(key.Item2))
            {
                if (m_Joints[key] != null)
                    DestroyImmediate(m_Joints[key]);
                m_Joints.Remove(key);
            }
        // Its record: how long the movie had played, when, and how many capsids are in the container with it.
        int already = PolioCapsid.all.Count(c => c != null && m_Container != null && m_Container.Contains(c.transform.position));
        var record = new CapsidRecord
        {
            assemblySeconds = m_Clock,
            assembledAtUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            inContainer = (byte)Mathf.Min(255, already + 1),
        };
        bool reversedKind = members[0].reversed;
        var capsid = PolioCapsid.Freeze(members, reversedKind && m_ReversedCapsidPrefab != null ? m_ReversedCapsidPrefab : m_CapsidPrefab, record);
        if (capsid == null)
            return false;
        m_Frozen++;
        if (reversedKind)
            m_FrozenReversed++;
        else
            m_FrozenUsual++;
        m_ClosedAt = m_Clock;
        m_LastCapsid = capsid;
        foreach (var p in members)
            m_Inside.Remove(p);
        string loops = capsid.loops.Count > 0 ? $" Its tubes make {capsid.loopsNote}, each its own colour, a pulse running round each the way it goes (+ to −)." : "";
        string which = twoKinds ? $"A {KindName(reversedKind)} capsid" : "The capsid";
        string others = twoKinds ? $" {SortedNote()}" : "";
        string onBoard = Record(capsid, reversedKind);
        m_Movie.Announce($"{which} is closed, {m_Clock:0} s after it started ({m_Formed} edges formed, {m_KnockedApart} knocked apart on the way), " +
            $"and frozen into one molecule: take it out of the container by hand, and scale it with two hands.{loops}{others}{onBoard}");
        return true;
    }

    /// <summary>
    /// The leaderboard, on the host: a frozen capsid's numbers kept for this run; when the run is finished (its capsid,
    /// or in Chiral separation the first capsid of each kind) it goes on the board. Returns what the menu says of it.
    /// </summary>
    string Record(PolioCapsid capsid, bool reversedKind)
    {
        string kind = twoKinds ? KindName(reversedKind) : "";
        if (m_RunRecorded || m_RunCapsids.Any(c => c.kind == kind))
            return "";
        m_RunCapsids.Add(new AssemblyCapsidStats
        {
            kind = kind,
            seconds = m_Clock,
            loops = capsid.loops.Count,
            longest = capsid.loops.Count > 0 ? capsid.loops.Max() : 0,
        });
        if (twoKinds && m_RunCapsids.Count < 2)
            return $" When a {KindName(!reversedKind)} capsid closes too, the run goes on the leaderboard.";
        m_RunRecorded = true;
        var run = new AssemblyRun
        {
            name = AssemblyLeaderboard.PlayersNow(),
            seconds = m_Clock,
            capped = capped,
            capsids = m_RunCapsids.OrderBy(c => c.kind == KindName(true) ? 1 : 0).ToList(),
        };
        var (place, of) = AssemblyLeaderboard.Add(m_Title, run);
        ShareBoard();
        return $" {(twoKinds ? "Both kinds have assembled: " : "")}{AssemblyLeaderboard.Ordinal(place)} of {of} on the {(run.capped ? "Capped" : "Original")} leaderboard, {run.seconds:0} s.";
    }

    // On the host: the board shared afresh when it has changed (a run just finished here or on another container).
    void ShareBoard()
    {
        int version = AssemblyLeaderboard.Version(m_Title);
        if (version == m_BoardVersion && IsSpawned == m_BoardSharedSpawned)
            return;
        m_BoardVersion = version;
        m_BoardSharedSpawned = IsSpawned;
        string shared = AssemblyLeaderboard.Shared(AssemblyLeaderboard.Load(m_Title));
        if (IsSpawned)
            m_SharedBoard.Value = new Unity.Collections.FixedString4096Bytes(shared);
        else
            m_LocalBoard = shared;
    }

    void Report()
    {
        if (m_Clock < m_NextReport)
            return;
        m_NextReport = m_Clock + 30f;
        Debug.Log($"[Movie] {name}: {m_Title} playing {m_Clock:0} s: {status}; {m_Formed} edges formed, {m_KnockedApart} knocked apart, " +
            $"{m_HoldsEnded} holds ended; {(m_Container != null ? $"{TunnelContainer.Kelvin(m_Container.temperature) - 273.15f:0} °C, viscosity {m_Container.viscosity:0.0}, {m_Container.motion}" : "")}; {olegNote}");
    }

    /// <summary>"12 pentamers; 7 edges held fast, 2 by magnets only; largest piece 5 of 12", for the menu and the log.</summary>
    public string status
    {
        get
        {
            int held = 0, weak = 0;
            for (int i = 0; i < bondCount; i++)
                if (Bond(i).held)
                    held++;
                else
                    weak++;
            var (pentamers, edges) = Largest();
            int reversedHere = m_Inside.Count(p => p != null && p.reversed);
            string kinds = twoKinds ? $" ({m_Inside.Count - reversedHere} {KindName(false)}, {reversedHere} {KindName(true)})" : "";
            string frozen = twoKinds && m_Frozen > 0 ? $"; {m_Frozen} capsid{(m_Frozen == 1 ? "" : "s")} frozen" : "";
            return $"{m_Inside.Count} pentamer{(m_Inside.Count == 1 ? "" : "s")}{kinds}; {held} edge{(held == 1 ? "" : "s")} held fast, {weak} by magnets only; " +
                (pentamers >= k_Count && edges >= k_CapsidEdges ? "the capsid is closed" : $"largest piece {pentamers} of {k_Count}") + frozen;
        }
    }

    /// <summary>
    /// Chiral separation: how many capsids of each kind have frozen since it started (counted from the capsids in the
    /// container), as "2 green capsids and 1 plum so far".
    /// </summary>
    public string SortedNote()
    {
        int usual = 0, reversedOnes = 0;
        foreach (var c in PolioCapsid.all)
            if (c != null && m_Container != null && m_Container.Contains(c.transform.position))
            {
                if (m_ReversedCapsidPrefab != null && c.title == m_ReversedCapsidPrefab.GetComponent<PolioCapsid>()?.title)
                    reversedOnes++;
                else if (m_CapsidPrefab != null && c.title == m_CapsidPrefab.GetComponent<PolioCapsid>()?.title)
                    usual++;
            }
        return $"In the container: {usual} {KindName(false)} capsid{(usual == 1 ? "" : "s")} and {reversedOnes} {KindName(true)}.";
    }

    #endregion

    #region Joints and magnets (every headset, for the pentamers it simulates)

    static bool SimulatedHere(PentamerCharges p) =>
        p != null && p.body != null && !p.body.isKinematic && (p.physics == null || p.physics.simulatedHere);

    // A held edge is a fixed joint between the two; made where either is simulated, after putting it exactly in place.
    // (Every edge has a joint: a fixed one while it is held fast, then its magnets' seat.)
    void SyncJoints()
    {
        var wanted = m_WantedJoints;
        wanted.Clear();
        // When the assembly menu's Magnet strength changes, the edges already together take it at once.
        bool restrength = !Mathf.Approximately(m_JointStrength, magnets);
        m_JointStrength = magnets;
        for (int i = 0; i < bondCount; i++)
        {
            var bond = Bond(i);
            var key = Pair(bond.a, bond.b);
            wanted.Add(key);
            bool has = m_Joints.TryGetValue(key, out var joint);
            if (bond.held && has && joint == null)
            {
                if (!decides && m_BrokeHere.Add(key))
                    BrokeRpc(bond.a, bond.b); // broke on this headset: the host takes the edge away
                continue; // (here, CheckApart takes it away)
            }
            bool keep = (bond.held && has) || (!bond.held && has && joint is ConfigurableJoint);
            if (keep && !(restrength && joint != null))
                continue; // (a held one that broke is taken away by CheckApart)
            var a = PentamerCharges.Find(bond.a);
            var b = PentamerCharges.Find(bond.b);
            if (a == null || b == null)
                continue;
            if (keep)
            {
                if (joint is FixedJoint fixedJoint)
                    Strengthen(fixedJoint, a, b);
                else if (joint is ConfigurableJoint seat)
                    Strengthen(seat, a, b);
                continue;
            }
            if (joint != null)
                Destroy(joint);
            m_Joints[key] = bond.held ? Join(a, b, bond.pose) : Seat(a, b, bond.pose);
            m_BrokeHere.Remove(key);
        }
        m_JointKeys.Clear();
        m_JointKeys.AddRange(m_Joints.Keys);
        foreach (var key in m_JointKeys)
        {
            if (wanted.Contains(key))
                continue;
            if (m_Joints[key] != null)
                Destroy(m_Joints[key]);
            m_Joints.Remove(key);
        }
    }

    FixedJoint Join(PentamerCharges a, PentamerCharges b, int pose)
    {
        // Exactly in place: whichever of the two this headset moves (and isn't held) goes to its place beside the other.
        bool grabbedB = b.physics != null && b.physics.isHeld;
        bool grabbedA = a.physics != null && a.physics.isHeld;
        if (SimulatedHere(b) && !grabbedB)
        {
            var target = Target(a, pose);
            Place(b, target.position, target.rotation);
        }
        else if (SimulatedHere(a) && !grabbedA)
        {
            // a = b's pose times the inverse of b's place relative to a.
            var g = a.NeighbourPose(pose);
            float scale = Mathf.Abs(a.transform.lossyScale.x);
            var rotation = b.transform.rotation * Quaternion.Inverse(g.rotation);
            var position = b.transform.position - rotation * (g.position * scale);
            Place(a, position, rotation);
        }
        // They snap together as magnets do and move on as one, their momentum shared, so the joint doesn't have to
        // stop one arriving fast (which would break it at once).
        if (!grabbedA && !grabbedB && SimulatedHere(a) && SimulatedHere(b))
        {
            float ma = a.body.mass, mb = b.body.mass;
            var velocity = (a.body.linearVelocity * ma + b.body.linearVelocity * mb) / (ma + mb);
            var spin = (a.body.angularVelocity * ma + b.body.angularVelocity * mb) / (ma + mb);
            a.body.linearVelocity = b.body.linearVelocity = velocity;
            a.body.angularVelocity = b.body.angularVelocity = spin;
        }
        else if (SimulatedHere(b) && !grabbedB)
        {
            b.body.linearVelocity = a.body.GetPointVelocity(b.body.worldCenterOfMass);
            b.body.angularVelocity = a.body.angularVelocity;
        }
        var joint = b.gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = a.body;
        joint.enableCollision = false;
        Strengthen(joint, a, b);
        return joint;
    }

    /// <summary>The assembly menu's Magnet strength (1: the magnets' usual strength), which every magnet force is multiplied by.</summary>
    float magnets => magnetStrength;

    // How hard a blow breaks a held edge: the break acceleration of the lighter pentamer, times the magnets' strength.
    void Strengthen(FixedJoint joint, PentamerCharges a, PentamerCharges b)
    {
        float mass = Mathf.Min(a.body.mass, b.body.mass);
        float breakAcceleration = m_BreakAcceleration * m_MagnetStrength * magnets;
        joint.breakForce = breakAcceleration * mass;
        joint.breakTorque = breakAcceleration * mass * 0.5f * a.width;
    }

    // An edge held only by its magnets: its two pentamers sit face to face, each + on a −, as two magnets do. Pulled out
    // of line they are pulled back into their place beside each other (and turned back), harder the farther out, fully
    // at the distance and turn that count as come together, but never harder than the seat acceleration (a quarter of a
    // held edge's), so a shake or a blow stronger than that pulls them out of line until they come apart (CheckApart).
    // Their motion against each other is calmed, so they settle instead of rattling. (The charges' own pull between their
    // pegs is left out for the two: at their place it squeezes them together, and they would rattle against each other.)
    // A joint with soft, limited drives, which the physics solves steadily however many edges a pentamer has; made when
    // the hold ends, with b still in its place beside a.
    ConfigurableJoint Seat(PentamerCharges a, PentamerCharges b, int pose)
    {
        var joint = b.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody = a.body;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Vector3.zero;
        joint.connectedAnchor = a.NeighbourPose(pose).position;
        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Free;
        joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
        joint.rotationDriveMode = RotationDriveMode.Slerp;
        joint.enableCollision = true;
        Strengthen(joint, a, b);
        return joint;
    }

    // How hard a seat pulls its two pentamers back into place and turns them back: the seat acceleration of the lighter,
    // times the magnets' strength (and the assembly menu's Magnet strength), calmed just enough that they settle.
    void Strengthen(ConfigurableJoint joint, PentamerCharges a, PentamerCharges b)
    {
        float ma = a.body.mass, mb = b.body.mass;
        float pull = m_SeatAcceleration * m_MagnetStrength * magnets * Mathf.Min(ma, mb);
        float spring = pull / AlignDistance(a);
        float paired = ma * mb / (ma + mb);
        joint.xDrive = joint.yDrive = joint.zDrive = new JointDrive
        {
            positionSpring = spring,
            positionDamper = 2f * m_SeatDamping * Mathf.Sqrt(spring * paired),
            maximumForce = pull,
        };
        float twist = pull * 0.5f * a.width;
        float turnSpring = twist / (m_AlignAngle * Mathf.Deg2Rad);
        var ia = a.body.inertiaTensor;
        var ib = b.body.inertiaTensor;
        float inertia = Mathf.Min((ia.x + ia.y + ia.z) / 3f, (ib.x + ib.y + ib.z) / 3f) * 0.5f;
        joint.slerpDrive = new JointDrive
        {
            positionSpring = turnSpring,
            positionDamper = 2f * m_SeatDamping * Mathf.Sqrt(turnSpring * inertia),
            maximumForce = twist,
        };
    }

    static void Place(PentamerCharges p, Vector3 position, Quaternion rotation)
    {
        p.body.position = position;
        p.body.rotation = rotation;
        p.transform.SetPositionAndRotation(position, rotation);
    }

    void DropJoints()
    {
        foreach (var joint in m_Joints.Values)
            if (joint != null)
                Destroy(joint);
        m_Joints.Clear();
        m_BrokeHere.Clear();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void BrokeRpc(ulong a, ulong b)
    {
        for (int i = bondCount - 1; i >= 0; i--)
        {
            if (!Bond(i).Joins(a, b))
                continue;
            RemoveBondAt(i);
            m_RestUntil[Pair(a, b)] = m_Clock + m_Rest;
            m_KnockedApart++;
            Debug.Log($"[Movie] {name}: {m_Title}: a blow broke an edge's hold on another headset at {m_Clock:0} s");
        }
    }

    void ApplyMagnets()
    {
        // Joining edges may have just put pentamers exactly in place: where everything is now.
        TakeSnapshots(true);
        RefreshBonded();
        float length = chargeLength;
        for (int i = 0; i < m_Inside.Count; i++)
        {
            var p = m_Inside[i];
            var sp = m_Snapshots[i];
            sp.force = sp.torque = Vector3.zero;
            sp.pulled = false;
            sp.receives = sp.valid && SimulatedHere(p) && !(p.physics != null && p.physics.isHeld);
            if (!sp.receives)
                continue;
            float L = ScaleOf(p);
            float D = DensityFor(L);
            float metersPerAngstrom = sp.metersPerAngstrom;
            float eps = m_Softening * metersPerAngstrom, r0 = m_PairSeparation * metersPerAngstrom;
            // The force law F = K q q' r / (r² + ε²)^(3/2) (an inverse square, softened within the magnet's own size ε
            // so it falls smoothly to nothing where a + sits on a −), with each charge q = M L³ and K fixed so that
            // one pair 15 Å apart pulls a print-sized pentamer of the print's density at m_MagnetAcceleration.
            float referenceMass = p.body.mass / (D * L * L * L);
            float soft0 = r0 * r0 + eps * eps;
            float K = m_MagnetAcceleration * referenceMass * soft0 * Mathf.Sqrt(soft0) / (r0 * L * L);
            float q = m_MagnetStrength * L * L * L;
            sp.kqq = K * q * q * magnets;
            sp.eps2 = eps * eps;
            // It feels the magnets of the pentamers whose middles are within this of its own.
            float reach = m_Reach * sp.width + 2f * length * sp.width;
            sp.reach2 = reach * reach;
            sp.centreOfMass = p.body.worldCenterOfMass;
        }

        // Each charge is a peg from its place in the wall straight out (at to tip); two pull (or push) from their
        // nearest points. Each pair of pentamers is worked out once, for both: what one feels at its point, the other
        // feels at its own, the other way (each with its own pentamer's strength and softening).
        for (int i = 0; i < m_Inside.Count; i++)
        {
            var sp = m_Snapshots[i];
            if (!sp.valid)
                continue;
            for (int j = i + 1; j < m_Inside.Count; j++)
            {
                var so = m_Snapshots[j];
                if (!so.valid || !(sp.receives || so.receives))
                    continue;
                float apart2 = (so.centre - sp.centre).sqrMagnitude;
                bool toP = sp.receives && apart2 <= sp.reach2, toO = so.receives && apart2 <= so.reach2;
                if (!(toP || toO) || m_Bonded.Contains(Pair(sp.key, so.key)))
                    continue;
                sp.pulled |= toP;
                so.pulled |= toO;
                Vector3 forceP = Vector3.zero, torqueP = Vector3.zero, forceO = Vector3.zero, torqueO = Vector3.zero;
                for (int c = 0; c < sp.at.Length; c++)
                {
                    var x = sp.at[c];
                    var xTip = sp.tip[c];
                    int signP = sp.sign[c];
                    for (int k = 0; k < so.at.Length; k++)
                    {
                        var (at, from) = Nearest(x, xTip, so.at[k], so.tip[k]);
                        var d = at - from;
                        float d2 = d.sqrMagnitude;
                        float signs = signP * so.sign[k];
                        // Like charges push apart (along d for this one, against it for the other), unlike pull together.
                        if (toP)
                        {
                            float soft = d2 + sp.eps2;
                            var f = d * (sp.kqq * signs / (soft * Mathf.Sqrt(soft)));
                            forceP += f;
                            torqueP += Vector3.Cross(at - sp.centreOfMass, f);
                        }
                        if (toO)
                        {
                            float soft = d2 + so.eps2;
                            var f = d * (-so.kqq * signs / (soft * Mathf.Sqrt(soft)));
                            forceO += f;
                            torqueO += Vector3.Cross(from - so.centreOfMass, f);
                        }
                    }
                }
                sp.force += forceP;
                sp.torque += torqueP;
                so.force += forceO;
                so.torque += torqueO;
            }
        }

        // All of a pentamer's pulls add up to one push through its centre of mass and one twist about it: the same
        // motion as pushing at each place, in two calls to the physics rather than a hundred for each neighbour.
        for (int i = 0; i < m_Inside.Count; i++)
        {
            var sp = m_Snapshots[i];
            if (!sp.receives || !sp.pulled)
                continue;
            var body = m_Inside[i].body;
            body.AddForce(sp.force, ForceMode.Force);
            body.AddTorque(sp.torque, ForceMode.Force);
        }
    }

    // Where each pentamer inside is now (and with charges, each charge's peg and sign), for FindNew and ApplyMagnets.
    void TakeSnapshots(bool charges)
    {
        float length = chargeLength;
        while (m_Snapshots.Count < m_Inside.Count)
            m_Snapshots.Add(new Snapshot());
        for (int i = 0; i < m_Inside.Count; i++)
        {
            var p = m_Inside[i];
            var s = m_Snapshots[i];
            s.valid = p != null;
            if (!s.valid)
                continue;
            var t = p.transform;
            s.centre = p.worldCentre;
            s.scale = Mathf.Abs(t.lossyScale.x);
            s.metersPerAngstrom = p.metersPerAngstrom;
            s.width = p.width;
            s.key = p.key;
            if (!charges)
                continue;
            int n = p.count;
            if (s.at.Length != n)
            {
                s.at = new Vector3[n];
                s.tip = new Vector3[n];
                s.sign = new int[n];
            }
            var rotation = t.rotation;
            float peg = length * s.width;
            for (int c = 0; c < n; c++)
            {
                var at = p.WorldPosition(c);
                s.at[c] = at;
                s.tip[c] = at + rotation * p.Normal(c) * peg;
                s.sign[c] = p.Sign(c);
            }
        }
    }

    // The pairs joined by an edge now.
    void RefreshBonded()
    {
        m_Bonded.Clear();
        for (int i = 0; i < bondCount; i++)
        {
            var bond = Bond(i);
            m_Bonded.Add(Pair(bond.a, bond.b));
        }
    }

    /// <summary>The nearest points of two segments, a0–a1 and b0–b1: the one on the first, then the one on the second.</summary>
    public static (Vector3, Vector3) Nearest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
    {
        var u = a1 - a0;
        var v = b1 - b0;
        var w = a0 - b0;
        float a = Vector3.Dot(u, u), b = Vector3.Dot(u, v), c = Vector3.Dot(v, v), d = Vector3.Dot(u, w), e = Vector3.Dot(v, w);
        const float tiny = 1e-12f;
        float s, t;
        if (a <= tiny && c <= tiny)
            return (a0, b0);
        if (a <= tiny)
        {
            s = 0f;
            t = Mathf.Clamp01(e / c);
        }
        else if (c <= tiny)
        {
            t = 0f;
            s = Mathf.Clamp01(-d / a);
        }
        else
        {
            float denominator = a * c - b * b;
            s = denominator > tiny ? Mathf.Clamp01((b * e - c * d) / denominator) : 0f;
            t = (b * s + e) / c;
            if (t < 0f)
            {
                t = 0f;
                s = Mathf.Clamp01(-d / a);
            }
            else if (t > 1f)
            {
                t = 1f;
                s = Mathf.Clamp01((b - d) / a);
            }
        }
        return (a0 + u * s, b0 + v * t);
    }


    #endregion
}
