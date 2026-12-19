using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Random = UnityEngine.Random;

/// <summary>
/// The Click reaction movie in a container (chosen on the 3D movie menu's picker, see
/// <see cref="MovieDefinition.ClickReaction"/>): K. Barry Sharpless's click chemistry, the copper-catalysed
/// azide–alkyne cycloaddition (CuAAC) found by Meldal and by Sharpless and Fokin in 2002.
/// Start puts benzyl azides and phenylacetylenes in the container (8 of each unless the Click menu beside the movie menu
/// says otherwise) as ball-and-stick models (PubChem 3D conformers;
/// the azide's three nitrogens bright blue, the alkyne's two triple-bonded carbons orange), moving about by the
/// container's heat. The movie menu's check row is "Copper(I) catalyst": with it on, pairs of copper atoms move among
/// them (copper-coloured; two coppers work together, Worrell, Malik and Fokin, Science 2013); an alkyne that meets a
/// pair takes it on its end, and an azide that meets that alkyne snaps onto it: the two become one
/// 1-benzyl-4-phenyl-1,2,3-triazole, its new ring lit green, with a loud click and a yellow flash of light where it happened
/// for everyone (and a buzz in the hand of whoever holds one), and the copper pair moves on. A triazole, once made,
/// stays: nothing in the container takes it apart.
/// The Click menu's sliders set how many azides, alkynes and copper pairs there are and how fast they move; moved
/// while it plays, free ones are put in or taken out at once (never a triazole), and the next Start uses them. With copper off they hardly ever join at room temperature; heated
/// (the container's heat, up to 100 °C) they join now and then, half into the 1,4 and half into the 1,5 triazole, as
/// in Huisgen's uncatalysed reaction. The speeds and odds are made to be watched, not measured.
/// <para>The same container also plays Click DNA labelling (<see cref="MovieDefinition.ClickDnaLabelling"/>, reaction
/// <see cref="k_DnaReaction"/>): stiff pieces of DNA two turns long (10 unless the Click menu says otherwise), half of
/// them carrying an alkyne (an EdU in the middle, its alkyne in the major groove, as cells make it when fed EdU: Salic
/// and Mitchison, PNAS 2008), among dye azides (8) and the copper pairs. A copper pair is taken up only at the alkyne's
/// tip, and a dye azide that meets that tip clicks on: the dye, barely glowing while it was an azide, lights up bright
/// (as fluorogenic dye azides do, the CalFluors of Bertozzi's lab, JACS 2015), so the labelled DNA stands out from the
/// unlabelled, which never takes a dye. Drawn at about 2 mm per ångström in a 45 cm box, the alkyne, azide and copper
/// pair bigger than life.</para>
/// Watched, not played: a hand (or a laser) can still take a molecule and move it, for everyone.
/// The menu's status line counts the azides, alkynes and each triazole made (the DNA, and how many are labelled). The
/// host moves the molecules and shares where they are ten times a second; works when not connected too. Log tag [Click].
/// </summary>
public class TunnelClick : NetworkBehaviour
{
    /// <summary>The <see cref="MovieDefinition.reaction"/> of the Click reaction movie.</summary>
    public const string k_Reaction = "CuAAC";

    /// <summary>The <see cref="MovieDefinition.reaction"/> of the Click DNA labelling movie.</summary>
    public const string k_DnaReaction = "CuAAC-DNA";

    /// <summary>How many pieces of DNA (half with an alkyne) and dye azides Start puts in for DNA labelling, until the Click menu says otherwise.</summary>
    public const int k_DnaPieces = 10, k_Dyes = 8;

    /// <summary>How many azides (and as many alkynes) Start puts in the container until the Click menu says otherwise.</summary>
    public const int k_Pairs = 8;

    /// <summary>How many pairs of copper atoms move among them while copper is on, until the Click menu says otherwise.</summary>
    public const int k_CopperPairs = 4;

    /// <summary>The most azides (or alkynes) the Click menu's slider allows: more would hold the headset's frame rate down.</summary>
    public const int k_MaxEach = 20;

    /// <summary>The most copper pairs the Click menu's slider allows (and the fewest, while copper is on).</summary>
    public const int k_MaxCopperPairs = 10;
    public const int k_MinCopperPairs = 1;

    /// <summary>The Click menu's speed: a share (%) of the molecules' thermal speed, slowed so each click can be watched.</summary>
    public const int k_DefaultSpeed = 30;
    public const int k_MinSpeed = 10;
    public const int k_MaxSpeed = 100;

    /// <summary>The Click menu's settings (for DNA labelling, Azides are the dye azides and Alkynes the pieces of DNA, half with an alkyne).</summary>
    public enum Setting : byte { Azides, Alkynes, CopperPairs, Speed }

    public enum Kind : byte { Azide, Alkyne, Triazole14, Triazole15, Copper, Dna, AlkyneDna, DyeAzide, LabelledDna }

    const int k_Kinds = 9;

    // Copper pairs among the DNA are drawn this much bigger than the rest (at DNA's scale they would be hard to see).
    const float k_DnaCopperSize = 2f;

    // How close (Å) to the tip of a DNA's alkyne a copper pair or dye azide must come to react with it.
    const float k_TipReach = 5f;

    // Within this far (Å) of a DNA's alkyne tip, a copper pair (to a tip without copper) or a dye azide (to a tip holding
    // copper) drifts toward it while it plays, so a click comes often enough to watch: the tip is a small target in a big box.
    const float k_TipPull = 65f;

    [SerializeField]
    [Tooltip("The molecules' material (vertex colours); empty: the Atorvastatin orbitals' ball-and-stick material on this container.")]
    Material m_Material;

    [SerializeField]
    [Tooltip("Metres per ångström, as a share of the container's smallest side (0.022: 1 cm per Å in a 45 cm box).")]
    float m_ScalePerSide = 0.022f;

    [SerializeField]
    [Tooltip("The same for DNA labelling (0.0045: 2 mm per Å in a 45 cm box, a piece of DNA 14 cm long).")]
    float m_DnaScalePerSide = 0.0045f;

    [SerializeField]
    [Tooltip("The dyes' balls (an unlit material: they glow); empty: drawn as the molecules are.")]
    Material m_DyeMaterial;

    [SerializeField]
    [Tooltip("Thermal speed at room temperature, as a share of the container's smallest side per second (at the Click menu's 100%).")]
    float m_Speed = 0.5f;

    [SerializeField]
    [Tooltip("The flash where two click together (an unlit, additive material); none: no flash.")]
    Material m_FlashMaterial;

    [SerializeField]
    [Tooltip("How long a click's flash lasts (seconds).")]
    float m_FlashTime = 0.8f;

    [SerializeField]
    [Tooltip("Chance that an azide meeting an alkyne that holds copper clicks.")]
    float m_CopperChance = 0.7f;

    [SerializeField]
    [Tooltip("Chance that an azide meeting an alkyne without copper joins, at 100 °C (falls steeply as it cools: about 1 in 2000 at 20 °C).")]
    float m_HotChance = 0.03f;

    /// <summary>One molecule (or copper pair) in the container, as shared: where it is in the container's frame (metres, not scaled with it) and how it is turned.</summary>
    public struct Particle : INetworkSerializable, IEquatable<Particle>
    {
        public ushort id;
        public byte kind;
        public bool copper; // an alkyne holding a copper pair
        public Vector3 position;
        public Quaternion rotation;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref kind);
            serializer.SerializeValue(ref copper);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotation);
        }

        public bool Equals(Particle other) => id == other.id && kind == other.kind && copper == other.copper && position == other.position && rotation == other.rotation;
    }

    NetworkList<Particle> m_Shared;
    readonly NetworkVariable<int> m_Made14 = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<int> m_Made15 = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_Azides = new(k_Pairs, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_Alkynes = new(k_Pairs, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_CopperCount = new(k_CopperPairs, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_SpeedPercent = new(k_DefaultSpeed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // The same settings on this headset while not connected.
    readonly int[] m_LocalSettings = { k_Pairs, k_Pairs, k_CopperPairs, k_DefaultSpeed };

    // The host's own state (or this headset's, not connected): every particle, with its velocity and spin.
    class Live
    {
        public Particle p;
        public Vector3 velocity, spin;
        public float heldUntil;
        public ulong heldBy = ulong.MaxValue;
    }
    readonly List<Live> m_Live = new();
    readonly HashSet<long> m_Touching = new();
    int m_LocalMade14, m_LocalMade15;
    ushort m_NextId = 1;
    float m_NextShare;
    bool m_Filled;

    // What this headset shows: one object per particle, by id.
    class Shown
    {
        public GameObject go;
        public byte kind = 255;
        public bool copper;
        public Transform copperPair;
        public Vector3 position;
        public Quaternion rotation;
        public float pulse;
        public IXRSelectInteractor heldBy;
        public Vector3 holdOffset;
        public Quaternion holdTurn;
        public Vector3 lastSent;
        public Vector3 handVelocity;
        public float nextSend;
    }
    readonly Dictionary<ushort, Shown> m_Shown = new();
    readonly List<ushort> m_Gone = new();

    TunnelContainer m_Container;
    TunnelMovie m_Movie;
    static Mesh[] s_Meshes;
    static float[] s_Radius;
    static Vector3[] s_End, s_Out, s_Dye;
    static AudioClip s_ClickSound;
    float m_LastLog;
    string m_FilledReaction = "";
    readonly HashSet<long> m_AtTip = new();

    /// <summary>The movie chosen is the Click reaction (or Click DNA labelling): its molecules are shown here.</summary>
    public bool active => m_Movie != null && m_Movie.definition.clicks;

    /// <summary>The movie chosen is Click DNA labelling.</summary>
    public bool dna => m_Movie != null && m_Movie.definition.reaction == k_DnaReaction;

    string reaction => m_Movie != null ? m_Movie.definition.reaction ?? "" : "";

    // What reacts as the azide and as the alkyne in the movie chosen.
    Kind azideKind => dna ? Kind.DyeAzide : Kind.Azide;
    Kind alkyneKind => dna ? Kind.AlkyneDna : Kind.Alkyne;

    static bool IsAzide(Kind kind) => kind == Kind.Azide || kind == Kind.DyeAzide;
    static bool IsAlkyne(Kind kind) => kind == Kind.Alkyne || kind == Kind.AlkyneDna;

    /// <summary>A piece of DNA (plain, with an alkyne or labelled): a stiff rod, not a ball.</summary>
    public static bool IsDna(byte kind) => kind == (byte)Kind.Dna || kind == (byte)Kind.AlkyneDna || kind == (byte)Kind.LabelledDna;

    /// <summary>Whether the copper(I) catalyst is on (the movie menu's check row, shared).</summary>
    public bool copper => m_Movie != null && m_Movie.showSites;

    /// <summary>One of the Click menu's settings, as shared (or here, not connected).</summary>
    public int Get(Setting setting) => !IsSpawned ? m_LocalSettings[(int)setting] : setting switch
    {
        Setting.Azides => m_Azides.Value,
        Setting.Alkynes => m_Alkynes.Value,
        Setting.CopperPairs => m_CopperCount.Value,
        _ => m_SpeedPercent.Value,
    };

    /// <summary>The lowest and highest a setting can be.</summary>
    public static (int min, int max) Range(Setting setting) => setting switch
    {
        Setting.Azides or Setting.Alkynes => (0, k_MaxEach),
        Setting.CopperPairs => (k_MinCopperPairs, k_MaxCopperPairs),
        _ => (k_MinSpeed, k_MaxSpeed),
    };

    /// <summary>
    /// Changes one of the Click menu's settings, for everyone. While it plays, the azides or alkynes in the container
    /// follow at once: the difference is put in, or taken out from those still free (a triazole is never taken apart).
    /// </summary>
    public void Set(Setting setting, int value)
    {
        var (min, max) = Range(setting);
        value = Mathf.Clamp(value, min, max);
        if (IsSpawned && !IsServer)
        {
            SetRpc((byte)setting, (byte)value);
            return;
        }
        Apply(setting, value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetRpc(byte setting, byte value) => Set((Setting)setting, value);

    // On the host (or here, not connected).
    void Apply(Setting setting, int value)
    {
        int before = Get(setting);
        if (before == value)
            return;
        if (IsSpawned)
        {
            var variable = setting switch { Setting.Azides => m_Azides, Setting.Alkynes => m_Alkynes, Setting.CopperPairs => m_CopperCount, _ => m_SpeedPercent };
            variable.Value = (byte)value;
        }
        else
            m_LocalSettings[(int)setting] = value;
        if (m_Filled && (setting == Setting.Azides || setting == Setting.Alkynes))
            Adjust(setting == Setting.Azides ? azideKind : alkyneKind, value - before);
        Debug.Log($"[Click] {name}: {setting} set to {value}{(setting == Setting.Speed ? "%" : "")}");
    }

    /// <summary>
    /// On the host (or here, not connected), when a click movie is chosen: its molecules go, and the Click menu's
    /// counts go to that movie's own (alkynes: the alkynes, or the pieces of DNA; azides: the azides, or the dye azides).
    /// </summary>
    public void UseDefaults(int alkynes, int azides)
    {
        if (!runsHere)
            return;
        if (m_Filled || m_Live.Count > 0)
            Clear();
        Apply(Setting.Alkynes, Mathf.Clamp(alkynes, 0, k_MaxEach));
        Apply(Setting.Azides, Mathf.Clamp(azides, 0, k_MaxEach));
    }

    // Puts in, or takes out of those still free (not held, an alkyne without copper first), as many of a kind as asked.
    // For DNA, the pieces: half with an alkyne, half without, as near as can be.
    void Adjust(Kind kind, int change)
    {
        bool pieces = kind == Kind.AlkyneDna;
        int Tagged() => Count(Kind.AlkyneDna) + Count(Kind.LabelledDna);
        for (int i = 0; i < change; i++)
            Add(pieces ? (Tagged() <= Count(Kind.Dna) ? Kind.AlkyneDna : Kind.Dna) : kind);
        for (int i = 0; i < -change; i++)
        {
            var take = !pieces ? kind : Tagged() > Count(Kind.Dna) ? Kind.AlkyneDna : Kind.Dna;
            var gone = Free(take) ?? (pieces ? Free(take == Kind.Dna ? Kind.AlkyneDna : Kind.Dna) : null);
            if (gone == null)
                break;
            m_Live.Remove(gone);
            if (gone.p.copper)
                Add(Kind.Copper).p.position = gone.p.position; // the copper pair it held stays in the container
        }
        Share();
    }

    // One of a kind that can be taken out: not held, one without copper first.
    Live Free(Kind kind)
    {
        Live gone = null;
        foreach (var live in m_Live)
            if (live.p.kind == (byte)kind && Time.unscaledTime >= live.heldUntil && (gone == null || gone.p.copper && !live.p.copper))
                gone = live;
        return gone;
    }

    /// <summary>How many 1,4 and 1,5 triazoles have been made since Start.</summary>
    public int made14 => IsSpawned ? m_Made14.Value : m_LocalMade14;
    public int made15 => IsSpawned ? m_Made15.Value : m_LocalMade15;

    /// <summary>How many particles of a kind are in the container now (copper: copper pairs moving free).</summary>
    public int Count(Kind kind)
    {
        int n = 0;
        foreach (var p in Particles())
            if (p.kind == (byte)kind)
                n++;
        return n;
    }

    /// <summary>How many alkynes hold a copper pair now.</summary>
    public int alkynesWithCopper
    {
        get
        {
            int n = 0;
            foreach (var p in Particles())
                if (IsAlkyne((Kind)p.kind) && p.copper)
                    n++;
            return n;
        }
    }

    /// <summary>How many pieces of DNA have a dye clicked on.</summary>
    public int labelled => Count(Kind.LabelledDna);

    /// <summary>For the movie menu's status line: what is in the container.</summary>
    public string status
    {
        get
        {
            if (dna)
            {
                int plain = Count(Kind.Dna), tagged = Count(Kind.AlkyneDna), marked = labelled, dyes = Count(Kind.DyeAzide);
                string held = copper ? $" ({alkynesWithCopper} holding copper)" : "";
                return $"{plain + tagged + marked} DNA: {tagged + marked} with an alkyne{held}, {plain} without; {dyes} dye azide{(dyes == 1 ? "" : "s")}; " +
                    $"<color=#7CFF8A>labelled: {marked} of {tagged + marked}</color>";
            }
            int az = Count(Kind.Azide), al = Count(Kind.Alkyne);
            string cu = copper ? $" ({alkynesWithCopper} holding copper)" : "";
            return $"{az} azide{(az == 1 ? "" : "s")}, {al} alkyne{(al == 1 ? "" : "s")}{cu}; triazoles made: " +
                $"<color=#5AD19A>{made14} × 1,4</color>, <color=#FFB347>{made15} × 1,5</color>";
        }
    }

    /// <summary>For the movie menu: a line on what copper does now.</summary>
    public string note => dna
        ? copper
            ? "Copper(I) on: the alkyne on half the DNA takes a pair of coppers; a dye azide that meets it clicks on and lights up. DNA without an alkyne never takes a dye."
            : "No copper: at room temperature the dye hardly ever clicks on. Heated, now and then (real DNA this hot would come apart)."
        : copper
        ? "Copper(I) on: an alkyne takes a pair of coppers, then an azide snaps on: only the 1,4 triazole. (Slowed to be watched: the Click menu sets the speed.)"
        : "No copper: at room temperature they hardly ever join. Heat the container: now and then a 1,4 or a 1,5 triazole, half each.";

    /// <summary>The objects shown on this headset, by particle (for tests).</summary>
    public int shownCount => m_Shown.Count;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
        m_Shared = new NetworkList<Particle>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    }

    public override void OnDestroy()
    {
        foreach (var flash in m_Flashes)
            if (flash.go != null)
                Destroy(flash.go);
        foreach (var s in m_Shown.Values)
            if (s.go != null)
                Destroy(s.go);
        m_Shown.Clear();
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        // What was here before it was shared (not connected) carries over.
        if (IsServer)
        {
            m_Azides.Value = (byte)m_LocalSettings[(int)Setting.Azides];
            m_Alkynes.Value = (byte)m_LocalSettings[(int)Setting.Alkynes];
            m_CopperCount.Value = (byte)m_LocalSettings[(int)Setting.CopperPairs];
            m_SpeedPercent.Value = (byte)m_LocalSettings[(int)Setting.Speed];
        }
        if (IsServer && m_Live.Count > 0)
        {
            m_Made14.Value = m_LocalMade14;
            m_Made15.Value = m_LocalMade15;
            Share();
        }
    }

    IEnumerable<Particle> Particles()
    {
        if (IsSpawned && !IsServer)
        {
            foreach (var p in m_Shared)
                yield return p;
            yield break;
        }
        foreach (var live in m_Live)
            yield return live.p;
    }

    bool runsHere => !IsSpawned || IsServer;

    #region Starting

    /// <summary>
    /// On the host (or here, not connected): empties the container of the reaction's molecules and puts in
    /// as many azides and alkynes as the Click menu says, scattered and moving, and its copper pairs if copper is on.
    /// A container with no heat is brought to room temperature (with none, nothing moves).
    /// </summary>
    public string Fill()
    {
        if (!runsHere)
            return "";
        Meshes();
        m_Live.Clear();
        m_Touching.Clear();
        m_AtTip.Clear();
        SetMade(0, 0);
        if (m_Container != null && m_Container.temperature <= 0.01f)
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
        int azides = Get(Setting.Azides), alkynes = Get(Setting.Alkynes), pairs = Get(Setting.CopperPairs);
        bool pieces = dna;
        // DNA first (the longest), so each finds room.
        for (int i = 0; pieces && i < alkynes; i++)
            Add(i % 2 == 0 ? Kind.AlkyneDna : Kind.Dna);
        for (int i = 0; i < Mathf.Max(azides, pieces ? 0 : alkynes); i++)
        {
            if (i < azides)
                Add(azideKind);
            if (!pieces && i < alkynes)
                Add(Kind.Alkyne);
        }
        if (copper)
            for (int i = 0; i < pairs; i++)
                Add(Kind.Copper);
        m_Filled = true;
        m_FilledReaction = reaction;
        Share();
        string with = copper ? ", with copper(I)" : ", no copper";
        if (pieces)
        {
            int tagged = (alkynes + 1) / 2;
            Debug.Log($"[Click] {name}: DNA labelling: {alkynes} pieces of DNA ({tagged} with an alkyne), {azides} dye azides{(copper ? $", {pairs} copper pairs" : "")}, " +
                $"{Scale() * 1000f:0.0} mm per Å, heat {TunnelContainer.Kelvin(Heat()) - 273.15f:0} °C, speed {Get(Setting.Speed)}%");
            return $"{alkynes} piece{(alkynes == 1 ? "" : "s")} of DNA ({tagged} with an alkyne) and {azides} dye azide{(azides == 1 ? "" : "s")} put in{with}.";
        }
        Debug.Log($"[Click] {name}: filled with {azides} azides and {alkynes} alkynes{(copper ? $" and {pairs} copper pairs" : "")}, " +
            $"{Scale() * 100f:0.00} cm per Å, heat {TunnelContainer.Kelvin(Heat()) - 273.15f:0} °C, speed {Get(Setting.Speed)}%");
        return $"{azides} benzyl azide{(azides == 1 ? "" : "s")} and {alkynes} phenylacetylene{(alkynes == 1 ? "" : "s")} put in{with}.";
    }

    /// <summary>On the host (or here, not connected): takes the reaction's molecules away.</summary>
    public void Clear()
    {
        if (!runsHere)
            return;
        m_Live.Clear();
        m_Touching.Clear();
        m_AtTip.Clear();
        m_Filled = false;
        m_FilledReaction = "";
        SetMade(0, 0);
        Share();
    }

    void SetMade(int m14, int m15)
    {
        if (IsSpawned)
        {
            m_Made14.Value = m14;
            m_Made15.Value = m15;
        }
        else
        {
            m_LocalMade14 = m14;
            m_LocalMade15 = m15;
        }
    }

    Live Add(Kind kind)
    {
        var half = HalfExtents();
        float r = Bound((byte)kind);
        var live = new Live { p = new Particle { id = m_NextId++, kind = (byte)kind, rotation = Random.rotationUniform } };
        // Somewhere free, if there is room (16 tries).
        for (int attempt = 0; attempt < 16; attempt++)
        {
            live.p.position = RandomInside(half, r);
            bool clear = true;
            foreach (var other in m_Live)
                if ((other.p.position - live.p.position).magnitude < r + Bound(other.p.kind))
                {
                    clear = false;
                    break;
                }
            if (clear)
                break;
        }
        live.velocity = Random.onUnitSphere * ThermalSpeed(kind) * 0.7f;
        live.spin = Random.onUnitSphere * 1.2f;
        m_Live.Add(live);
        return live;
    }

    // A place moved in from the walls, if it was beyond them (r: how far the particle reaches).
    Vector3 Inside(Vector3 position, float r)
    {
        var half = HalfExtents();
        if (m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere)
            return Vector3.ClampMagnitude(position, Mathf.Max(0.01f, half.x - r));
        var room = Vector3.Max(half - Vector3.one * r, Vector3.one * 0.01f);
        return Vector3.Max(Vector3.Min(position, room), -room);
    }

    Vector3 RandomInside(Vector3 half, float r)
    {
        if (m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere)
            return Random.insideUnitSphere * Mathf.Max(0.01f, half.x - r);
        var room = Vector3.Max(half - Vector3.one * r, Vector3.one * 0.01f);
        return new Vector3(Random.Range(-room.x, room.x), Random.Range(-room.y, room.y), Random.Range(-room.z, room.z));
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
        if (m_Container.shape == TunnelContainer.Shape.Sphere)
            half = Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
        return half;
    }

    float Side()
    {
        var half = HalfExtents();
        return 2f * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
    }

    /// <summary>Metres per ångström the molecules are drawn at.</summary>
    public float Scale() => Side() * (dna ? m_DnaScalePerSide : m_ScalePerSide);

    // How much bigger than the scale a kind is drawn (copper among the DNA, to be seen).
    float Size(byte kind) => kind == (byte)Kind.Copper && dna ? k_DnaCopperSize : 1f;

    // How far a particle reaches from its middle (metres); for DNA, from its axis.
    float Radius(byte kind)
    {
        Meshes();
        return s_Radius[kind] * Size(kind) * Scale();
    }

    // How far a particle reaches from its middle every way (metres): for DNA, end to end.
    float Bound(byte kind) => IsDna(kind) ? (ClickDna.k_HalfLength + ClickDna.k_Radius) * Scale() : Radius(kind);

    // A particle's bumping shape: a segment (DNA's axis) or a point, thickened by Radius.
    void Segment(Live live, out Vector3 from, out Vector3 to)
    {
        if (!IsDna(live.p.kind))
        {
            from = to = live.p.position;
            return;
        }
        var half = live.p.rotation * (Vector3.right * (ClickDna.k_HalfLength * Scale()));
        from = live.p.position - half;
        to = live.p.position + half;
    }

    // How far a particle reaches along one of the container's axes from its middle (metres): for DNA, as it is turned.
    float Reach(Live live, int axis)
    {
        float r = Radius(live.p.kind) * 0.8f;
        if (!IsDna(live.p.kind))
            return r;
        var along = live.p.rotation * Vector3.right;
        return Mathf.Abs(along[axis]) * ClickDna.k_HalfLength * Scale() + r;
    }

    // Where a DNA's alkyne tip is now, in the container's frame (metres).
    Vector3 Tip(Live live) => live.p.position + live.p.rotation * (s_End[live.p.kind] * Scale());

    /// <summary>For tests: where a particle's reactive end is, in the container's frame (metres).</summary>
    public Vector3 EndOf(ushort id)
    {
        Meshes();
        var live = m_Live.Find(l => l.p.id == id);
        return live == null ? Vector3.zero : Tip(live);
    }

    float Heat() => m_Container != null ? m_Container.temperature : TunnelContainer.k_RoomTemperature;

    // The thermal speed (metres a second): as the square root of the absolute temperature, slower in a thicker medium,
    // a product (twice the mass) slower by √2, a piece of DNA (made to look four times the mass) by half.
    float ThermalSpeed(Kind kind)
    {
        float kelvin = TunnelContainer.Kelvin(Heat());
        float viscosity = m_Container != null ? Mathf.Max(0.2f, m_Container.viscosity) : 1f;
        float mass = kind == Kind.Triazole14 || kind == Kind.Triazole15 ? 2f : IsDna((byte)kind) ? 4f : 1f;
        return m_Speed * speedShare * Side() * Mathf.Sqrt(kelvin / TunnelContainer.k_RoomKelvin / mass) / Mathf.Sqrt(viscosity);
    }

    // The Click menu's speed, as a share of the thermal speed.
    float speedShare => Get(Setting.Speed) / 100f;

    // The chance that an azide meeting an alkyne without copper joins it: m_HotChance at 100 °C, falling as an
    // Arrhenius law (about 1 in 2000 at 20 °C), none at absolute zero.
    float ThermalChance()
    {
        float kelvin = TunnelContainer.Kelvin(Heat());
        if (kelvin < 1f)
            return 0f;
        const float activation = 5600f; // Ea / R, kelvin: a factor of 60 between 20 °C and 100 °C
        return m_HotChance * Mathf.Exp(-activation * (1f / kelvin - 1f / TunnelContainer.k_MaxKelvin));
    }

    #endregion

    #region The molecules' meshes

    static readonly Color k_AzideColour = new(0.35f, 0.55f, 1f, 1f);
    static readonly Color k_AlkyneColour = new(1f, 0.7f, 0.28f, 1f);
    static readonly Color k_RingColour = new(0.35f, 0.82f, 0.6f, 1f);
    static readonly Color k_CopperColour = new(0.88f, 0.54f, 0.31f, 1f);

    // One mesh per kind (Å, centred), how far each reaches, and where each reactive end is.
    static void Meshes()
    {
        if (s_Meshes != null)
            return;
        s_Meshes = new Mesh[k_Kinds];
        s_Radius = new float[k_Kinds];
        s_End = new Vector3[k_Kinds];
        s_Out = new Vector3[k_Kinds];
        s_Dye = new Vector3[k_Kinds];
        // DNA labelling's: the DNA (its radius from its axis), and the dye azide.
        foreach (var (kind, model) in new[]
        {
            (Kind.Dna, ClickDna.Dna(false, false)), (Kind.AlkyneDna, ClickDna.Dna(true, false)),
            (Kind.LabelledDna, ClickDna.Dna(true, true)), (Kind.DyeAzide, ClickDna.DyeAzide()),
        })
        {
            s_Meshes[(int)kind] = model.mesh;
            s_Radius[(int)kind] = kind == Kind.DyeAzide ? ClickDna.k_DyeAzideRadius : ClickDna.k_Radius;
            s_End[(int)kind] = model.end;
            s_Out[(int)kind] = model.outward;
            s_Dye[(int)kind] = model.dye;
        }
        Make(Kind.Azide, ClickMolecules.Azide, k_AzideColour);
        Make(Kind.Alkyne, ClickMolecules.Alkyne, k_AlkyneColour);
        Make(Kind.Triazole14, ClickMolecules.Triazole14, k_RingColour);
        Make(Kind.Triazole15, ClickMolecules.Triazole15, k_RingColour);
        // A copper pair: two copper atoms 2.5 Å apart (drawn as balls, as the molecules' atoms are).
        var pair = TunnelOrbitals.BallAndStick(new[] { new Vector3(-1.25f, 0f, 0f), new Vector3(1.25f, 0f, 0f) }, new[] { 29, 29 },
            Array.Empty<int>(), new[] { k_CopperColour, k_CopperColour });
        // Copper's ball is drawn at a fifth of 1.6 Å (the mesher's default); make it bigger, about copper's radius.
        var vertices = pair.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            var centre = new Vector3(Mathf.Sign(vertices[i].x) * 1.25f, 0f, 0f);
            vertices[i] = centre + (vertices[i] - centre) * 3.5f;
        }
        pair.vertices = vertices;
        pair.RecalculateBounds();
        pair.name = "Copper pair";
        s_Meshes[(int)Kind.Copper] = pair;
        s_Radius[(int)Kind.Copper] = 2.4f;
    }

    static void Make(Kind kind, ClickMolecules.Molecule m, Color marked)
    {
        int n = m.elements.Length;
        var positions = new Vector3[n];
        var centre = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            positions[i] = new Vector3(m.xyz[i * 3], m.xyz[i * 3 + 1], m.xyz[i * 3 + 2]);
            centre += positions[i];
        }
        centre /= n;
        float reach = 0f;
        for (int i = 0; i < n; i++)
        {
            positions[i] -= centre;
            reach = Mathf.Max(reach, positions[i].magnitude);
        }
        var colours = new Color[n];
        foreach (int i in m.marked)
            colours[i] = marked;
        var mesh = TunnelOrbitals.BallAndStick(positions, m.elements, m.bonds, colours);
        mesh.name = m.name;
        s_Meshes[(int)kind] = mesh;
        // The middle half of the reach: where two of them really meet (they are long and thin).
        s_Radius[(int)kind] = reach * 0.55f;
        s_End[(int)kind] = m.end >= 0 ? positions[m.end] : Vector3.zero;
        s_Out[(int)kind] = s_End[(int)kind].normalized;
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
        if (runsHere && m_Filled && m_FilledReaction != reaction)
            Clear(); // the other click movie chosen: its molecules go
        if (runsHere)
        {
            Simulate(Mathf.Min(Time.deltaTime, 0.05f));
            if (IsSpawned && Time.unscaledTime >= m_NextShare)
                Share();
        }
        Show();
    }

    void Simulate(float dt)
    {
        if (m_Live.Count == 0)
            return;
        bool playing = m_Movie != null && m_Movie.state == TunnelMovie.State.Playing;
        var half = HalfExtents();
        bool sphere = m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere;
        CopperFollowsMenu();
        if (playing)
        {
            const float settle = 0.6f; // how fast the velocity forgets itself (per second): low, so they travel and meet
            foreach (var live in m_Live)
            {
                if (Time.unscaledTime < live.heldUntil)
                    continue;
                float vT = ThermalSpeed((Kind)live.p.kind);
                live.velocity = live.velocity * (1f - settle * dt) + Random.insideUnitSphere * (vT * Mathf.Sqrt(2f * settle * dt) * 1.7f);
                float tumble = IsDna(live.p.kind) ? 0.35f : 1f; // a long piece of DNA turns slowly
                live.spin = live.spin * (1f - settle * dt) + Random.insideUnitSphere * (Mathf.Sqrt(2f * settle * dt) * 2f * speedShare * tumble);
                live.p.position += live.velocity * dt;
                float angle = live.spin.magnitude * dt * Mathf.Rad2Deg;
                if (angle > 0f)
                    live.p.rotation = Quaternion.AngleAxis(angle, live.spin.normalized) * live.p.rotation;
            }
        }
        if (dna)
            MeetDna(playing ? dt : 0f);
        else
            Meet();
        // Inside the walls, bouncing off them (after they meet, so a bump never leaves one beyond a wall).
        foreach (var live in m_Live)
        {
            float r = Radius(live.p.kind) * 0.8f;
            if (sphere)
            {
                float limit = Mathf.Max(0.01f, half.x - (IsDna(live.p.kind) ? Bound(live.p.kind) * 0.9f : r));
                if (live.p.position.magnitude > limit)
                {
                    var normal = live.p.position.normalized;
                    live.p.position = normal * limit;
                    if (Vector3.Dot(live.velocity, normal) > 0f)
                        live.velocity = Vector3.Reflect(live.velocity, normal);
                }
                continue;
            }
            for (int axis = 0; axis < 3; axis++)
            {
                float limit = Mathf.Max(0.01f, half[axis] - Reach(live, axis));
                if (live.p.position[axis] > limit || live.p.position[axis] < -limit)
                {
                    var pos = live.p.position;
                    pos[axis] = Mathf.Clamp(pos[axis], -limit, limit);
                    live.p.position = pos;
                    var v = live.velocity;
                    v[axis] = -Mathf.Abs(v[axis]) * Mathf.Sign(pos[axis]);
                    live.velocity = v;
                }
            }
        }
    }

    // Copper pairs come and go with the menu's check row, and as many as the Click menu says move about (a pair on an
    // alkyne counts; one too many is taken out once free).
    void CopperFollowsMenu()
    {
        int free = 0, held = 0;
        foreach (var live in m_Live)
        {
            if (live.p.kind == (byte)Kind.Copper)
                free++;
            if (live.p.copper)
                held++;
        }
        if (!copper)
        {
            if (free + held == 0)
                return;
            m_Live.RemoveAll(l => l.p.kind == (byte)Kind.Copper);
            foreach (var live in m_Live)
                live.p.copper = false;
            Debug.Log($"[Click] {name}: copper off: the copper pairs taken out");
            Share();
            return;
        }
        int wanted = Get(Setting.CopperPairs);
        if (free + held < wanted)
        {
            for (int i = free + held; i < wanted; i++)
                Add(Kind.Copper);
            Debug.Log($"[Click] {name}: copper(I): {wanted - free - held} copper pair{(wanted - free - held == 1 ? "" : "s")} put in ({wanted} in all)");
            Share();
        }
        else if (free + held > wanted && free > 0)
        {
            int extra = Mathf.Min(free, free + held - wanted);
            for (int i = m_Live.Count - 1; i >= 0 && extra > 0; i--)
                if (m_Live[i].p.kind == (byte)Kind.Copper)
                {
                    m_Live.RemoveAt(i);
                    extra--;
                }
            Share();
        }
    }

    // Two that meet: an alkyne and a copper pair (the alkyne takes it), an azide and an alkyne (they may click);
    // anything else just bumps.
    void Meet()
    {
        for (int i = 0; i < m_Live.Count; i++)
            for (int j = i + 1; j < m_Live.Count; j++)
            {
                var a = m_Live[i];
                var b = m_Live[j];
                float reach = Radius(a.p.kind) + Radius(b.p.kind);
                var between = b.p.position - a.p.position;
                float d = between.magnitude;
                long key = ((long)a.p.id << 16) | b.p.id;
                if (d >= reach)
                {
                    m_Touching.Remove(key);
                    continue;
                }
                bool first = m_Touching.Add(key);
                if (first && React(a, b))
                    return; // the list changed; the rest wait for the next frame
                // They bump: pushed apart along the line between them.
                var normal = d > 1e-5f ? between / d : Random.onUnitSphere;
                float push = (reach - d) * 0.5f;
                if (Time.unscaledTime >= a.heldUntil)
                    a.p.position -= normal * push;
                if (Time.unscaledTime >= b.heldUntil)
                    b.p.position += normal * push;
                float closing = Vector3.Dot(b.velocity - a.velocity, normal);
                if (closing < 0f)
                {
                    a.velocity += normal * closing;
                    b.velocity -= normal * closing;
                }
            }
    }

    // DNA labelling: only at the tip of a DNA's alkyne does anything react (a copper pair taken up, a dye azide clicked
    // on); every other meeting is a bump, a piece of DNA bumping as a rod (its axis, thickened). dt: the time step while
    // it plays (0 paused), for the drift toward a tip.
    void MeetDna(float dt)
    {
        float tipReach = k_TipReach * Scale(), pull = k_TipPull * Scale();
        for (int i = 0; i < m_Live.Count; i++)
        {
            var a = m_Live[i];
            if (a.p.kind != (byte)Kind.AlkyneDna)
                continue;
            var tip = Tip(a);
            for (int j = 0; j < m_Live.Count; j++)
            {
                var b = m_Live[j];
                bool reacts = b.p.kind == (byte)Kind.DyeAzide || b.p.kind == (byte)Kind.Copper && !a.p.copper;
                if (!reacts)
                    continue;
                long key = ((long)a.p.id << 16) | b.p.id;
                var toTip = tip - b.p.position;
                float d = toTip.magnitude;
                bool drawn = b.p.kind == (byte)Kind.Copper || a.p.copper;
                if (dt > 0f && drawn && d < pull + Radius(b.p.kind) && d > 1e-5f && Time.unscaledTime >= b.heldUntil)
                    b.velocity += toTip / d * (ThermalSpeed((Kind)b.p.kind) * 1.3f * dt);
                if (d >= Radius(b.p.kind) + tipReach)
                {
                    m_AtTip.Remove(key);
                    continue;
                }
                if (m_AtTip.Add(key) && React(a, b))
                    return; // the list changed; the rest wait for the next frame
            }
        }
        for (int i = 0; i < m_Live.Count; i++)
            for (int j = i + 1; j < m_Live.Count; j++)
            {
                var a = m_Live[i];
                var b = m_Live[j];
                float reach = Radius(a.p.kind) + Radius(b.p.kind);
                Segment(a, out var a0, out var a1);
                Segment(b, out var b0, out var b1);
                // A quick miss: too far apart, middle to middle.
                if ((b.p.position - a.p.position).sqrMagnitude > Sq(reach + (IsDna(a.p.kind) || IsDna(b.p.kind) ? (a1 - a0).magnitude * 0.5f + (b1 - b0).magnitude * 0.5f : 0f)))
                    continue;
                Closest(a0, a1, b0, b1, out var ca, out var cb);
                var between = cb - ca;
                float d = between.magnitude;
                if (d >= reach)
                    continue;
                var normal = d > 1e-5f ? between / d : Random.onUnitSphere;
                float push = (reach - d) * 0.5f;
                if (Time.unscaledTime >= a.heldUntil)
                    a.p.position -= normal * push;
                if (Time.unscaledTime >= b.heldUntil)
                    b.p.position += normal * push;
                float closing = Vector3.Dot(b.velocity - a.velocity, normal);
                if (closing < 0f)
                {
                    a.velocity += normal * closing;
                    b.velocity -= normal * closing;
                }
            }
    }

    static float Sq(float x) => x * x;

    // The closest points of two segments (either may be a point).
    static void Closest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
    {
        var d1 = q1 - p1;
        var d2 = q2 - p2;
        var r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-9f && e <= 1e-9f)
        {
            c1 = p1;
            c2 = p2;
            return;
        }
        if (a <= 1e-9f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-9f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > 1e-9f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp01((b - c) / a);
                }
            }
        }
        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
    }

    // True if they reacted (the list changed).
    bool React(Live a, Live b)
    {
        var ka = (Kind)a.p.kind;
        var kb = (Kind)b.p.kind;
        if (ka == Kind.Copper && IsAlkyne(kb) || IsAlkyne(ka) && kb == Kind.Copper)
        {
            var alkyne = IsAlkyne(ka) ? a : b;
            var pair = ka == Kind.Copper ? a : b;
            if (alkyne.p.copper)
                return false;
            alkyne.p.copper = true;
            m_Live.Remove(pair);
            // A dye azide already at this tip meets it anew, now with copper.
            long id = alkyne.p.id;
            m_AtTip.RemoveWhere(key => key >> 16 == id);
            return true;
        }
        if (!(IsAzide(ka) && IsAlkyne(kb) || IsAlkyne(ka) && IsAzide(kb)))
            return false;
        var azide = IsAzide(ka) ? a : b;
        var alk = IsAlkyne(ka) ? a : b;
        bool onDna = alk.p.kind == (byte)Kind.AlkyneDna;
        bool held = Time.unscaledTime < azide.heldUntil || Time.unscaledTime < alk.heldUntil;
        Kind product;
        if (alk.p.copper)
        {
            // Pushed together by hand, it clicks every time; meeting by chance, most times.
            if (!held && !onDna && Random.value > m_CopperChance) // (on DNA, a dye drawn to the tip clicks the first time)
                return false;
            product = Kind.Triazole14;
        }
        else
        {
            float chance = ThermalChance();
            if (held)
                chance = Mathf.Max(chance, 0.15f); // a hand gets the odds up a little, not to copper's
            if (Random.value > chance)
                return false;
            product = Random.value < 0.5f ? Kind.Triazole14 : Kind.Triazole15;
        }
        // On DNA, the dye goes onto the DNA where its alkyne was, and the DNA stays where it is (and as it is turned).
        var where = onDna ? Tip(alk) : (azide.p.position + alk.p.position) * 0.5f;
        var made = onDna
            ? new Live
            {
                p = new Particle { id = m_NextId++, kind = (byte)Kind.LabelledDna, position = alk.p.position, rotation = alk.p.rotation },
                velocity = alk.velocity,
                spin = alk.spin,
            }
            : new Live
            {
                p = new Particle
                {
                    id = m_NextId++,
                    kind = (byte)product,
                    position = where,
                    rotation = Quaternion.Slerp(azide.p.rotation, alk.p.rotation, 0.5f),
                },
                velocity = (azide.velocity + alk.velocity) * 0.5f,
                spin = (azide.spin + alk.spin) * 0.5f,
            };
        bool hadCopper = alk.p.copper;
        m_Live.Remove(azide);
        m_Live.Remove(alk);
        m_Live.Add(made);
        if (hadCopper)
        {
            // The copper pair moves on, clear of the new triazole, so it doesn't knock it about (off the DNA, outwards).
            var pair = Add(Kind.Copper);
            var away = onDna ? (made.p.rotation * s_Out[(int)Kind.AlkyneDna] + Random.onUnitSphere * 0.6f).normalized : Random.onUnitSphere;
            float clear = onDna ? Radius((byte)Kind.DyeAzide) * 1.6f + Radius((byte)Kind.Copper) : Radius(made.p.kind) + Radius((byte)Kind.Copper);
            pair.p.position = Inside(where + away * clear * 1.05f, Radius((byte)Kind.Copper) * 0.8f);
            pair.velocity = away * ThermalSpeed(Kind.Copper);
        }
        if (product == Kind.Triazole14 || onDna)
            SetMade(made14 + 1, made15);
        else
            SetMade(made14, made15 + 1);
        if (onDna)
            Debug.Log($"[Click] {name}: click! a dye on DNA ({(hadCopper ? "copper" : $"no copper, {TunnelContainer.Kelvin(Heat()) - 273.15f:0} °C")}" +
                $"{(held ? ", by hand" : "")}): {made14} labelled so far");
        else
            Debug.Log($"[Click] {name}: click! a {(product == Kind.Triazole14 ? "1,4" : "1,5")} triazole ({(hadCopper ? "copper" : $"no copper, {TunnelContainer.Kelvin(Heat()) - 273.15f:0} °C")}" +
                $"{(held ? ", by hand" : "")}): {made14} × 1,4, {made15} × 1,5 so far");
        Share();
        if (IsSpawned)
            ClickedRpc(made.p.id, azide.p.id, alk.p.id, where);
        else
            Clicked(made.p.id, azide.p.id, alk.p.id, where);
        return true;
    }

    // Shares where everything is (the host, ten times a second and after each change).
    void Share()
    {
        m_NextShare = Time.unscaledTime + 0.1f;
        if (!IsSpawned || !IsServer)
            return;
        int n = m_Live.Count;
        while (m_Shared.Count > n)
            m_Shared.RemoveAt(m_Shared.Count - 1);
        for (int i = 0; i < n; i++)
        {
            var p = m_Live[i].p;
            if (i < m_Shared.Count)
            {
                if (!m_Shared[i].Equals(p))
                    m_Shared[i] = p;
            }
            else
                m_Shared.Add(p);
        }
    }

    #endregion

    #region What everyone sees and hears

    [Rpc(SendTo.Everyone)]
    void ClickedRpc(ushort product, ushort azide, ushort alkyne, Vector3 where) => Clicked(product, azide, alkyne, where);

    // A click, where it happened (in the container's frame): a loud click, a flash of light, the new triazole swelling
    // for a moment, and a buzz in the hand of whoever here held one of the two.
    void Clicked(ushort product, ushort azide, ushort alkyne, Vector3 where)
    {
        var t = m_Container != null ? m_Container.transform : transform;
        var world = t.position + t.rotation * where;
        foreach (var id in new[] { azide, alkyne })
            if (m_Shown.TryGetValue(id, out var s) && s.go != null && s.heldBy is XRBaseInputInteractor hand)
                hand.SendHapticImpulse(0.9f, 0.18f);
        m_PulseFor = product;
        m_Flashes.Add(new Flash { where = where, age = 0f });
        clicksHeard++;
        PlayClick(world);
    }

    ushort m_PulseFor;

    /// <summary>For tests: how many clicks this headset has heard (and seen flash).</summary>
    public int clicksHeard { get; private set; }

    /// <summary>For tests: how many flashes show now.</summary>
    public int flashesShown => m_Flashes.Count;

    AudioSource m_ClickSource;

    // Played on an audio source of its own, so it carries: full volume within 2 m, half heard from the room around.
    void PlayClick(Vector3 where)
    {
        if (s_ClickSound == null)
            s_ClickSound = MakeClickSound();
        if (m_ClickSource == null)
        {
            var go = new GameObject("Click Sound");
            go.transform.SetParent(transform, false);
            m_ClickSource = go.AddComponent<AudioSource>();
            m_ClickSource.playOnAwake = false;
            m_ClickSource.spatialBlend = 0.6f;
            m_ClickSource.minDistance = 2f;
            m_ClickSource.maxDistance = 25f;
            m_ClickSource.rolloffMode = AudioRolloffMode.Logarithmic;
            m_ClickSource.dopplerLevel = 0f;
        }
        m_ClickSource.transform.position = where;
        m_ClickSource.PlayOneShot(s_ClickSound, 1f);
    }

    // A loud snap: a hard crack of noise, a woody knock under it and a bright ring over it, gone in 150 ms.
    static AudioClip MakeClickSound()
    {
        const int rate = 44100;
        int n = rate * 150 / 1000;
        var data = new float[n];
        var rng = new System.Random(7);
        float peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float crack = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 900f);
            float knock = Mathf.Sin(2f * Mathf.PI * 850f * t) * Mathf.Exp(-t * 45f);
            float ring = (0.6f * Mathf.Sin(2f * Mathf.PI * 2600f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 3900f * t)) * Mathf.Exp(-t * 70f);
            data[i] = 1.2f * crack + 0.9f * knock + 0.7f * ring;
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        for (int i = 0; i < n; i++)
            data[i] = data[i] / peak * 0.98f;
        var clip = AudioClip.Create("Click", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // A flash where two clicked together: a ball of yellow-white light that swells to twice a triazole's size and fades
    // (yellow, so it isn't taken for a dye's green glow).
    struct Flash
    {
        public Vector3 where;
        public float age;
        public GameObject go;
    }
    readonly List<Flash> m_Flashes = new();
    static Mesh s_FlashMesh;
    MaterialPropertyBlock m_FlashBlock;
    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly Color k_FlashColour = new(1f, 0.92f, 0.35f, 1f);

    void ShowFlashes(Transform t, float scale)
    {
        for (int i = m_Flashes.Count - 1; i >= 0; i--)
        {
            var flash = m_Flashes[i];
            flash.age += Time.deltaTime;
            float k = flash.age / Mathf.Max(0.05f, m_FlashTime);
            if (k >= 1f || m_FlashMaterial == null)
            {
                if (flash.go != null)
                    Destroy(flash.go);
                m_Flashes.RemoveAt(i);
                continue;
            }
            if (flash.go == null)
            {
                flash.go = new GameObject("Click Flash");
                flash.go.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var renderer = flash.go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = m_FlashMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            // Fast out to full size, then fading; brightest at the start.
            float grow = 1f - (1f - k) * (1f - k) * (1f - k);
            float across = dna ? 2.2f * ClickDna.k_DyeRadius * 2f : 2f * s_Radius[(int)Kind.Triazole14]; // a triazole's size, or about twice a dye's
            float size = across * scale * (0.4f + 1.8f * grow);
            flash.go.transform.SetPositionAndRotation(t.position + t.rotation * flash.where, t.rotation);
            flash.go.transform.localScale = Vector3.one * size;
            m_FlashBlock ??= new MaterialPropertyBlock();
            var colour = k_FlashColour;
            colour.a = (1f - k) * (1f - k);
            m_FlashBlock.SetColor(k_BaseColor, colour);
            flash.go.GetComponent<MeshRenderer>().SetPropertyBlock(m_FlashBlock);
            m_Flashes[i] = flash;
        }
    }

    // A unit-diameter sphere (Unity's own), for flashes, dyes and their glow.
    static Mesh SphereMesh()
    {
        if (s_FlashMesh == null)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s_FlashMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sphere);
        }
        return s_FlashMesh;
    }

    // A dye barely glows while it is an azide, and glows bright once clicked onto DNA (a fluorogenic dye).
    static readonly Color k_DyeDim = new(0.2f, 0.36f, 0.26f, 1f);
    static readonly Color k_DyeBright = new(0.62f, 1f, 0.55f, 1f);
    static readonly Color k_DyeGlow = new(0.5f, 1f, 0.45f, 0.45f);

    // The dye's ball on a dye azide or a labelled DNA, and on a labelled one a soft glow round it.
    void AddDye(Shown s, Material material)
    {
        var kind = (Kind)s.kind;
        if (kind != Kind.DyeAzide && kind != Kind.LabelledDna)
            return;
        bool lit = kind == Kind.LabelledDna;
        m_DyeBlock ??= new MaterialPropertyBlock();
        var dye = new GameObject("Dye");
        dye.transform.SetParent(s.go.transform, false);
        dye.transform.localPosition = s_Dye[(int)kind];
        dye.transform.localScale = Vector3.one * (ClickDna.k_DyeRadius * 2f);
        dye.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
        var renderer = dye.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = m_DyeMaterial != null ? m_DyeMaterial : material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        m_DyeBlock.SetColor(k_BaseColor, lit ? k_DyeBright : k_DyeDim);
        renderer.SetPropertyBlock(m_DyeBlock);
        if (!lit || m_FlashMaterial == null)
            return;
        var glow = new GameObject("Glow");
        glow.transform.SetParent(dye.transform, false);
        glow.transform.localScale = Vector3.one * 2.4f;
        glow.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
        var glowRenderer = glow.AddComponent<MeshRenderer>();
        glowRenderer.sharedMaterial = m_FlashMaterial;
        glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        glowRenderer.receiveShadows = false;
        m_DyeBlock.SetColor(k_BaseColor, k_DyeGlow);
        glowRenderer.SetPropertyBlock(m_DyeBlock);
    }

    MaterialPropertyBlock m_DyeBlock;

    void HideAll()
    {
        foreach (var flash in m_Flashes)
            if (flash.go != null)
                Destroy(flash.go);
        m_Flashes.Clear();
        if (m_Shown.Count == 0)
            return;
        foreach (var s in m_Shown.Values)
            if (s.go != null)
                Destroy(s.go);
        m_Shown.Clear();
    }

    void Show()
    {
        Meshes();
        var material = m_Material != null ? m_Material : TryGetComponent(out TunnelOrbitals orbitals) ? orbitals.modelMaterial : null;
        var t = m_Container != null ? m_Container.transform : transform;
        float scale = Scale();
        m_Gone.Clear();
        m_Gone.AddRange(m_Shown.Keys);
        foreach (var p in Particles())
        {
            m_Gone.Remove(p.id);
            if (!m_Shown.TryGetValue(p.id, out var s))
            {
                s = new Shown { position = p.position, rotation = p.rotation };
                if (p.id == m_PulseFor)
                    s.pulse = 1f;
                m_Shown[p.id] = s;
            }
            if (s.go == null || s.kind != p.kind)
                MakeObject(p, s, material);
            if (s.copper != p.copper)
                ShowCopper(s, p.copper, material);
            if (s.heldBy == null)
            {
                // Here as shared: straight there for the host, smoothly toward it for the others.
                float k = runsHere ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 12f);
                s.position = Vector3.Lerp(s.position, p.position, k);
                s.rotation = Quaternion.Slerp(s.rotation, p.rotation, k);
            }
            s.pulse = Mathf.Max(0f, s.pulse - Time.deltaTime * 1.4f);
            s.go.transform.SetPositionAndRotation(t.position + t.rotation * s.position, t.rotation * s.rotation);
            float swell = IsDna(p.kind) ? 0.12f : 0.35f; // a long piece of DNA swells less
            s.go.transform.localScale = Vector3.one * (scale * Size(p.kind) * (1f + swell * Mathf.Sin(s.pulse * Mathf.PI)));
        }
        foreach (var id in m_Gone)
        {
            if (m_Shown[id].go != null)
                Destroy(m_Shown[id].go);
            m_Shown.Remove(id);
        }
        Holding(t);
        ShowFlashes(t, scale);
        if (Time.unscaledTime - m_LastLog > 30f && runsHere && m_Live.Count > 0)
        {
            m_LastLog = Time.unscaledTime;
            Debug.Log($"[Click] {name}: {status.Replace("<color=#7CFF8A>", "").Replace("<color=#5AD19A>", "").Replace("<color=#FFB347>", "").Replace("</color>", "")}; copper {(copper ? "on" : "off")}, " +
                $"{TunnelContainer.Kelvin(Heat()) - 273.15f:0} °C, {(m_Movie != null ? m_Movie.state.ToString() : "?")}");
        }
    }

    void MakeObject(Particle p, Shown s, Material material)
    {
        if (s.go != null)
            Destroy(s.go);
        s.kind = p.kind;
        s.copper = false;
        s.copperPair = null;
        var kind = (Kind)p.kind;
        s.go = new GameObject($"{name.Replace("(Clone)", "")} {kind} {p.id}");
        s.go.AddComponent<MeshFilter>().sharedMesh = s_Meshes[p.kind];
        var renderer = s.go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        // Taken by a hand (or a laser) to move it: a ball (for DNA, a capsule) that pushes nothing.
        if (IsDna(p.kind))
        {
            var rod = s.go.AddComponent<CapsuleCollider>();
            rod.direction = 0;
            rod.radius = s_Radius[p.kind] * 1.1f;
            rod.height = 2f * (ClickDna.k_HalfLength + rod.radius);
            rod.excludeLayers = ~0;
        }
        else
        {
            var ball = s.go.AddComponent<SphereCollider>();
            ball.radius = s_Radius[p.kind] * 1.1f;
            ball.excludeLayers = ~0;
        }
        AddDye(s, material);
        var body = s.go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var interactable = s.go.AddComponent<XRSimpleInteractable>();
        ushort id = p.id;
        interactable.selectEntered.AddListener(args => OnTaken(id, args));
        interactable.selectExited.AddListener(args => OnLetGo(id, args));
    }

    // An alkyne holding copper shows the pair on its triple-bonded end (on DNA, bigger, as its free copper pairs are).
    void ShowCopper(Shown s, bool on, Material material)
    {
        s.copper = on;
        if (on && s.copperPair == null)
        {
            var pair = new GameObject("Copper");
            pair.transform.SetParent(s.go.transform, false);
            var end = s_End[s.kind];
            var outward = s_Out[s.kind];
            bool onDna = s.kind == (byte)Kind.AlkyneDna;
            pair.transform.localPosition = end + outward * (onDna ? 2.6f * k_DnaCopperSize : 2.6f);
            pair.transform.localRotation = Quaternion.FromToRotation(Vector3.right, Vector3.Cross(outward, onDna ? Vector3.right : Vector3.up).normalized);
            pair.transform.localScale = Vector3.one * (onDna ? k_DnaCopperSize : 1f);
            pair.AddComponent<MeshFilter>().sharedMesh = s_Meshes[(int)Kind.Copper];
            var renderer = pair.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            s.copperPair = pair.transform;
        }
        if (s.copperPair != null)
            s.copperPair.gameObject.SetActive(on);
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
        s.lastSent = s.position;
        Debug.Log($"[Click] {name}: {(Kind)s.kind} {id} taken by hand");
    }

    void OnLetGo(ushort id, SelectExitEventArgs args)
    {
        if (!m_Shown.TryGetValue(id, out var s) || s.heldBy != args.interactorObject)
            return;
        s.heldBy = null;
        Move(id, s.position, s.rotation, s.handVelocity, true);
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
            var wanted = handLocal + handTurn * s.holdOffset;
            // Kept inside the container.
            var half = HalfExtents();
            float r = Radius(s.kind) * 0.8f;
            if (m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere)
                wanted = Vector3.ClampMagnitude(wanted, Mathf.Max(0.01f, half.x - r));
            else
                wanted = Vector3.Max(Vector3.Min(wanted, half - Vector3.one * r), -(half - Vector3.one * r));
            if (Time.deltaTime > 0f)
                s.handVelocity = Vector3.Lerp(s.handVelocity, (wanted - s.position) / Time.deltaTime, 0.3f);
            s.position = wanted;
            s.rotation = handTurn * s.holdTurn;
            if (Time.unscaledTime >= s.nextSend)
            {
                s.nextSend = Time.unscaledTime + 0.05f;
                Move(pair.Key, s.position, s.rotation, s.handVelocity, false);
            }
        }
    }

    void Move(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity, bool letGo)
    {
        if (IsSpawned && !IsServer)
        {
            if (letGo)
                MoveRpc(id, position, rotation, velocity, true);
            else
                MoveMovingRpc(id, position, rotation, velocity);
            return;
        }
        Moved(id, position, rotation, velocity, letGo);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void MoveRpc(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity, bool letGo) => Moved(id, position, rotation, velocity, letGo);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void MoveMovingRpc(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity) => Moved(id, position, rotation, velocity, false);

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

    /// <summary>
    /// For tests: puts a particle at a place in the container's frame (metres), still, either as a hand holding it
    /// would (held for half a second) or as if it had drifted there.
    /// </summary>
    public void PutAt(ushort id, Vector3 position, bool byHand)
    {
        Moved(id, position, Quaternion.identity, Vector3.zero, false);
        var live = m_Live.Find(l => l.p.id == id);
        if (live != null && !byHand)
            live.heldUntil = 0f;
    }

    /// <summary>For tests: the chance now that an azide meeting an alkyne without copper joins it.</summary>
    public float thermalChance => ThermalChance();

    /// <summary>For tests: how many particles the host shares (in a session).</summary>
    public int sharedCount => m_Shared.Count;

    /// <summary>For tests: the particles on the host (or here), with their ids, kinds and places.</summary>
    public List<Particle> particles => new(Particles());

    #endregion
}
