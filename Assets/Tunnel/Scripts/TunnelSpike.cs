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
/// The "Spike: locked or sprung" movie in a container (chosen on the 3D movie menu's picker, see
/// <see cref="MovieDefinition.SpikeLockedOrSprung"/>): why the COVID-19 vaccines carry a spike held in its first shape,
/// the work of Andrew Ward's lab at Scripps Research with Jason McLellan's and Barney Graham's.
/// A patch of the virus's envelope, a lipid bilayer curved as a virion is (91 nm across, at the spikes' scale), stands
/// on the container's floor with SARS-CoV-2 spikes on it, scattered at random as on a real virion, each slowly tilting
/// on its stalk's hinge (up to 15°). The Spike menu's Turn slider turns the patch round. Each spike is three copies of
/// one protein: S1 (coral) with its receptor-binding domain (RBD, gold) on top, S2 (blue) under it, on a thin stalk. The
/// RBDs swing up and down by themselves. Now and then a native spike springs: its RBDs go up, S1 lets go and drifts away,
/// and S2 refolds into the long, thin postfusion rod (the surfaces of PDB 6XKL and 6XRA). It does this even with no cell
/// near, as purified spikes do.
/// The Spike menu's Prolines slider gives a fresh set of spikes: native, 2P (K986P and V987P, at the hinge that S2 has to
/// straighten to spring) or HexaPro (2P and four more). The prolines glow magenta through the spike, and a spike that has
/// them hardly ever springs. The movie menu's check row lets antibodies in (IgGs, PDB 1IGT): one that meets an RBD that is
/// up holds it with a Fab tip, and keeps it: a spike holding an antibody stays in its first shape, so it never springs.
/// A hand (or a laser) can take an antibody and move it, for everyone: brought to an RBD that is up, it binds.
/// Speeded up and simplified to be watched, not measured: the rates, the stalk and the swing of the RBDs are drawn,
/// and the antibody binds only where ACE2 would. The host decides and shares what happens ten times a second; works
/// when not connected too. Log tag [Spike].
/// </summary>
public class TunnelSpike : NetworkBehaviour
{
    /// <summary>The <see cref="MovieDefinition.reaction"/> of this movie.</summary>
    public const string k_Reaction = "Spike";

    /// <summary>The menu's settings (Turn: how far the patch of envelope is turned round, degrees).</summary>
    public enum Setting : byte { Prolines, Spikes, Antibodies, Speed, Turn }

    /// <summary>The spikes' prolines: none (the native spike), 2P, or HexaPro.</summary>
    public enum Prolines : byte { Native, TwoP, HexaPro }

    /// <summary>Where a spike is: in its first shape (prefusion), letting S1 go, or refolded (postfusion).</summary>
    public enum Stage : byte { Prefusion, Shedding, Postfusion }

    /// <summary>The menu's settings until it says otherwise, and their limits.</summary>
    public const int k_DefaultSpikes = 4, k_MaxSpikes = 12, k_DefaultAntibodies = 10, k_MaxAntibodies = 20;
    public const int k_DefaultSpeed = 50, k_MinPercent = 10, k_MaxPercent = 100, k_MinTurn = -180, k_MaxTurn = 180;

    /// <summary>The prolines of 2P and HexaPro, in the order the shapes file keeps their places (2P: the first two).</summary>
    public static readonly string[] k_ProlineNames = { "K986P", "V987P", "F817P", "A892P", "A899P", "A942P" };

    // How often a native spike springs (per second, at room temperature and the default speed, with one RBD up: about once
    // a minute, so the first of four goes some 15 s after Start and the spikes can be watched breathing before), and how
    // much less often with 2P and HexaPro.
    const float k_Springs = 1f / 60f;
    static readonly float[] k_ProlineHold = { 1f, 0.04f, 0.008f };

    // How often an RBD swings up and down by itself (per second).
    const float k_UpRate = 1f / 6f, k_DownRate = 1f / 4.5f;

    // How long a springing spike takes to let S1 go (its RBDs swing up first), and its S2 to refold.
    public const float k_Shed = 3.5f, k_RbdsUp = 0.9f, k_Refold = 2.5f;

    // An RBD swings between down and up in this long.
    const float k_Swing = 0.9f;

    // Sizes in ångströms: how far an antibody reaches (to bump), how near its Fab tip has to come to an RBD's epitope to
    // bind and from how far it is drawn there; the spikes' width (to bump antibodies), the membrane's thickness, and the
    // spikes' spacing on it.
    const float k_AntibodyReach = 52f, k_Catch = 34f, k_Pull = 120f, k_PreRadius = 60f, k_PostRadius = 30f;
    const float k_Membrane = 40f;

    /// <summary>
    /// The virus's envelope (Å): the radius to the outside of its lipid bilayer, drawn at the same scale as its spikes. A
    /// large virion, 120 nm across, for more envelope to stand spikes on: Ke et al. 2020 (Nature 588:498) measured 91 ± 11
    /// nm across to the outside of the bilayer for virions from Vero E6 cells, and 104 ± 13 nm from Calu-3 lung cells
    /// (Extended Data Fig. 2a).
    /// </summary>
    public const float k_VirionRadius = 600f;

    /// <summary>How far a spike tilts on its stalk's hinge, as it wanders (degrees; real ones tilt by up to 60°).</summary>
    public const float k_MaxTilt = 15f;

    // Where the spikes stand (Å from the top of the patch, across it): the n-th spike somewhere within this of the
    // middle, chosen at random but the same on every headset, and at least k_Apart from those before it (a sixth, in a
    // few sets in ten thousand, a little less). One entry per spike the menu allows.
    static readonly float[] k_SiteReach = { 25f, 110f, 115f, 125f, 145f, 170f, 195f, 215f, 230f, 245f, 260f, 275f };
    const float k_Apart = 100f;

    // How far round the virion the patch reaches at most (radians from its top): the top of a virion, rising from the
    // floor, with room round it for the spikes that lean out.
    const float k_MostRim = 35f * Mathf.Deg2Rad;

    [SerializeField]
    [Tooltip("Metres per ångström, as a share of the container's smallest side (0.00178: 0.8 mm per Å in a 45 cm box, a spike 20 cm tall).")]
    float m_ScalePerSide = k_ScalePerSide;

    /// <summary>The scale for a container of this size: metres per ångström per metre of its smallest side.</summary>
    public const float k_ScalePerSide = 0.00178f;

    [SerializeField]
    [Tooltip("An antibody's speed at room temperature and the default speed, as a share of the container's smallest side per second.")]
    float m_Speed = 0.12f;

    [SerializeField] Material m_Material;
    [SerializeField]
    [Tooltip("The molecules' look, see-through by its tint's alpha: for S1 drifting away and S2 refolding.")]
    Material m_FadeMaterial;
    [SerializeField]
    [Tooltip("The prolines' glow, seen through the spike (Tunnel/Glow Through).")]
    Material m_GlowMaterial;
    [SerializeField]
    [Tooltip("Flashes where a spike springs or an antibody binds (Click Flash.mat).")]
    Material m_FlashMaterial;

    [SerializeField] Mesh[] m_S1 = new Mesh[3];
    [SerializeField] Mesh[] m_S2 = new Mesh[3];
    [SerializeField] Mesh m_Rbd, m_Stalk, m_Postfusion, m_Antibody;

    [SerializeField]
    [Tooltip("For each copy, where its RBD lies down and up: position (Å) in the spike's frame.")]
    Vector3[] m_RbdDownAt = new Vector3[3], m_RbdUpAt = new Vector3[3];
    [SerializeField] Quaternion[] m_RbdDownTurn = new Quaternion[3], m_RbdUpTurn = new Quaternion[3];
    [SerializeField]
    [Tooltip("For each copy, the screw that swings its RBD from down to up: the axis, a point on it, the angle (degrees), the slide along it.")]
    Vector3[] m_ScrewAxis = new Vector3[3], m_ScrewPoint = new Vector3[3];
    [SerializeField] float[] m_ScrewAngle = new float[3], m_ScrewSlide = new float[3];
    [SerializeField]
    [Tooltip("The RBD's epitope (in the RBD mesh's frame, Å) and the way out of it.")]
    Vector3 m_Epitope, m_EpitopeOut = Vector3.up;
    [SerializeField]
    [Tooltip("The prolines' Cα (Å, spike's frame): copy 0's six, then copy 1's, then copy 2's, in the order of k_ProlineNames.")]
    Vector3[] m_ProlinePlaces = new Vector3[18];
    [SerializeField] float m_PreTop = 165f, m_PostTop = 203f, m_StalkLength = 80f;
    [SerializeField]
    [Tooltip("The IgG's first Fab tip (Å, the IgG mesh's frame) and the way out of it.")]
    Vector3 m_FabTip, m_FabOut = Vector3.down;

    /// <summary>One spike as shared: its id, stage, which RBDs are up (bits), which hold an antibody (bits), its prolines.</summary>
    public struct Spike : INetworkSerializable, IEquatable<Spike>
    {
        public ushort id;
        public byte stage, up, bound, prolines;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref stage);
            serializer.SerializeValue(ref up);
            serializer.SerializeValue(ref bound);
            serializer.SerializeValue(ref prolines);
        }

        public bool Equals(Spike o) => id == o.id && stage == o.stage && up == o.up && bound == o.bound && prolines == o.prolines;
    }

    /// <summary>One antibody as shared: its id, where it is bound (spike slot x 3 + copy; 255 free), and where it is (container's frame, metres).</summary>
    public struct Antibody : INetworkSerializable, IEquatable<Antibody>
    {
        public const byte k_Free = 255;
        public ushort id;
        public byte on;
        public Vector3 position;
        public Quaternion rotation;

        public bool free => on == k_Free;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref on);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotation);
        }

        public bool Equals(Antibody o) => id == o.id && on == o.on && position == o.position && rotation == o.rotation;
    }

    NetworkList<Spike> m_SharedSpikes;
    NetworkList<Antibody> m_SharedAntibodies;
    readonly NetworkVariable<byte> m_ProlineSetting = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_SpikeCount = new(k_DefaultSpikes, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_AntibodyCount = new(k_DefaultAntibodies, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_SpeedPercent = new(k_DefaultSpeed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<ushort> m_Sprung = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<short> m_Turn = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // The host's clock for the spikes' tilting (seconds of the movie's own time), so every headset tilts them alike.
    readonly NetworkVariable<float> m_SharedClock = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly int[] m_LocalSettings = { 0, k_DefaultSpikes, k_DefaultAntibodies, k_DefaultSpeed, 0 };
    int m_SprungHere;

    // The host's own (or this headset's, not connected).
    class LiveSpike
    {
        public Spike s;
        public float left; // seconds of shedding left
    }
    class LiveAntibody
    {
        public Antibody p;
        public Vector3 velocity, spin;
        public float heldUntil;
    }
    readonly List<LiveSpike> m_Spikes = new();
    readonly List<LiveAntibody> m_Antibodies = new();
    ushort m_NextId;
    int m_MadeWith = -1;
    bool m_Filled;
    float m_NextShare, m_ActiveSince = -1f, m_LastLog;

    TunnelContainer m_Container;
    TunnelMovie m_Movie;
    MaterialPropertyBlock m_Block;

    /// <summary>Whether this movie is chosen on its container.</summary>
    public bool active => m_Movie != null && m_Movie.definition != null && m_Movie.definition.spike;

    /// <summary>Whether antibodies are let in (the movie menu's check row).</summary>
    public bool antibodiesIn => m_Movie != null && m_Movie.showSites;

    /// <summary>The prolines new spikes are made with.</summary>
    public Prolines prolines => (Prolines)Get(Setting.Prolines);

    /// <summary>How many spikes have sprung since Start.</summary>
    public int sprung => IsSpawned ? m_Sprung.Value : m_SprungHere;

    bool runsHere => !IsSpawned || IsServer;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
        m_SharedSpikes = new NetworkList<Spike>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        m_SharedAntibodies = new NetworkList<Antibody>(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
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
            if ((Setting)i == Setting.Turn)
                m_Turn.Value = (short)m_LocalSettings[i];
            else
                Variable((Setting)i).Value = (byte)m_LocalSettings[i];
        m_SharedClock.Value = m_Clock;
        m_Sprung.Value = (ushort)m_SprungHere;
        Share();
    }

    #region Its menu's settings

    // (Turn is a short of its own: see m_Turn)
    NetworkVariable<byte> Variable(Setting setting) => setting switch
    {
        Setting.Prolines => m_ProlineSetting,
        Setting.Spikes => m_SpikeCount,
        Setting.Antibodies => m_AntibodyCount,
        Setting.Speed => m_SpeedPercent,
        _ => throw new ArgumentOutOfRangeException(nameof(setting)),
    };

    /// <summary>One of the menu's settings, as shared (or here, not connected).</summary>
    public int Get(Setting setting) => !IsSpawned ? m_LocalSettings[(int)setting] : setting == Setting.Turn ? m_Turn.Value : Variable(setting).Value;

    /// <summary>The lowest and highest a setting can be.</summary>
    public static (int min, int max) Range(Setting setting) => setting switch
    {
        Setting.Prolines => (0, 2),
        Setting.Spikes => (1, k_MaxSpikes),
        Setting.Antibodies => (1, k_MaxAntibodies),
        Setting.Speed => (k_MinPercent, k_MaxPercent),
        _ => (k_MinTurn, k_MaxTurn),
    };

    /// <summary>Changes one of the menu's settings, for everyone; what is in the container follows (new prolines: a fresh set of spikes).</summary>
    public void Set(Setting setting, int value)
    {
        var (min, max) = Range(setting);
        value = Mathf.Clamp(value, min, max);
        if (IsSpawned && !IsServer)
        {
            SetRpc((byte)setting, (short)value);
            return;
        }
        if (Get(setting) == value)
            return;
        m_LocalSettings[(int)setting] = value;
        if (IsSpawned)
        {
            if (setting == Setting.Turn)
                m_Turn.Value = (short)value;
            else
                Variable(setting).Value = (byte)value;
        }
        if (setting != Setting.Turn) // (not every step of a drag)
            Debug.Log($"[Spike] {name}: {setting} set to {(setting == Setting.Prolines ? ((Prolines)value).ToString() : value.ToString())}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetRpc(byte setting, short value)
    {
        if (setting < m_LocalSettings.Length)
            Set((Setting)setting, value);
    }

    /// <summary>On the host (or here, not connected), when the movie is chosen: its settings as they start (native spikes).</summary>
    public void UseDefaults()
    {
        if (!runsHere)
            return;
        Clear();
        Set(Setting.Prolines, 0);
        Set(Setting.Spikes, k_DefaultSpikes);
        Set(Setting.Antibodies, k_DefaultAntibodies);
        Set(Setting.Speed, k_DefaultSpeed);
        Set(Setting.Turn, 0);
    }

    #endregion

    #region What the menu says

    /// <summary>For tests and the menu: the spikes, as this headset has them (slot order).</summary>
    public List<Spike> spikes
    {
        get
        {
            var all = new List<Spike>();
            if (runsHere)
                foreach (var live in m_Spikes)
                    all.Add(live.s);
            else
                foreach (var s in m_SharedSpikes)
                    all.Add(s);
            return all;
        }
    }

    /// <summary>For tests and the menu: the antibodies, as this headset has them.</summary>
    public List<Antibody> antibodies
    {
        get
        {
            var all = new List<Antibody>();
            if (runsHere)
                foreach (var live in m_Antibodies)
                    all.Add(live.p);
            else
                foreach (var p in m_SharedAntibodies)
                    all.Add(p);
            return all;
        }
    }

    static int Bits(int b) => (b & 1) + ((b >> 1) & 1) + ((b >> 2) & 1);

    /// <summary>For the movie menu's status line: the spikes and the antibodies on them.</summary>
    public string status
    {
        get
        {
            int pre = 0, post = 0, up = 0, held = 0;
            foreach (var s in spikes)
            {
                if (s.stage == (byte)Stage.Prefusion)
                {
                    pre++;
                    up += Bits(s.up);
                }
                else
                    post++;
            }
            foreach (var a in antibodies)
                held += a.free ? 0 : 1;
            string kind = prolines switch { Prolines.TwoP => " (2P)", Prolines.HexaPro => " (HexaPro)", _ => " (native)" };
            string abs = antibodiesIn ? $"; <color=#8FD9A8>{held} antibod{(held == 1 ? "y" : "ies")} holding RBDs</color>" : "";
            return $"{pre} prefusion spike{(pre == 1 ? "" : "s")}{kind}, {up} RBD{(up == 1 ? "" : "s")} up; " +
                $"<color=#7FA6E0>{post} sprung (postfusion)</color>{abs}";
        }
    }

    /// <summary>For the movie menu: a line on what is going on.</summary>
    public string note => prolines switch
    {
        Prolines.Native => "Native spikes: now and then one springs, S1 drifts away and S2 refolds into a long rod. Antibodies that stop the virus no longer fit it.",
        Prolines.TwoP => "2P: two prolines (glowing) at the hinge S2 must straighten to spring. The spikes stay in their first shape, as in the mRNA vaccines.",
        _ => "HexaPro: 2P and four more prolines. Steadier still, and cells make ten times as much of it.",
    };

    #endregion

    #region Starting

    /// <summary>
    /// On the host (or here, not connected): empties the container and stands as many spikes on the membrane as the menu
    /// says, with its prolines, and the antibodies if they are let in. A container with no heat is brought to room
    /// temperature (with none, nothing moves).
    /// </summary>
    public string Fill()
    {
        if (!runsHere)
            return "";
        m_Spikes.Clear();
        m_Antibodies.Clear();
        SetSprung(0);
        if (m_Container != null && m_Container.temperature <= 0.01f)
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
        int n = Get(Setting.Spikes);
        for (int i = 0; i < n; i++)
            AddSpike();
        m_MadeWith = Get(Setting.Prolines);
        int antibodies = antibodiesIn ? Get(Setting.Antibodies) : 0;
        for (int i = 0; i < antibodies; i++)
            AddAntibody();
        m_Filled = true;
        Share();
        Debug.Log($"[Spike] {name}: filled with {n} {prolines} spikes and {antibodies} antibodies, {Scale() * 1000f:0.00} mm per Å, speed {Get(Setting.Speed)}%");
        return $"{n} {ProlineWord(prolines)} spike{(n == 1 ? "" : "s")} on the membrane{(antibodies > 0 ? $", {antibodies} antibodies" : ", no antibodies")}.";
    }

    /// <summary>The prolines, said in a word or two.</summary>
    public static string ProlineWord(Prolines p) => p switch { Prolines.TwoP => "2P", Prolines.HexaPro => "HexaPro", _ => "native" };

    /// <summary>On the host (or here, not connected): takes everything away.</summary>
    public void Clear()
    {
        if (!runsHere)
            return;
        m_Spikes.Clear();
        m_Antibodies.Clear();
        SetSprung(0);
        m_Filled = false;
        m_ActiveSince = -1f;
        m_MadeWith = -1;
        Share();
    }

    void SetSprung(int n)
    {
        m_SprungHere = Mathf.Min(n, ushort.MaxValue);
        if (IsSpawned && IsServer)
            m_Sprung.Value = (ushort)m_SprungHere;
    }

    ushort NextId()
    {
        if (m_NextId == 0)
            m_NextId = 1;
        return m_NextId++;
    }

    void AddSpike()
    {
        // One RBD up to start, as most spikes are seen.
        m_Spikes.Add(new LiveSpike { s = new Spike { id = NextId(), up = (byte)(1 << Random.Range(0, 3)), prolines = (byte)Get(Setting.Prolines) } });
    }

    LiveAntibody AddAntibody()
    {
        float r = k_AntibodyReach * Scale();
        var live = new LiveAntibody { p = new Antibody { id = NextId(), on = Antibody.k_Free, rotation = Random.rotationUniform } };
        // Somewhere free above the spikes, if there is room (24 tries).
        for (int attempt = 0; attempt < 24; attempt++)
        {
            live.p.position = RandomAbove(r);
            bool clear = OutOfSpikes(live.p.position, r) == live.p.position;
            for (int i = 0; clear && i < m_Antibodies.Count; i++)
                clear = (m_Antibodies[i].p.position - live.p.position).magnitude >= 2f * r;
            if (clear)
                break;
        }
        live.velocity = Random.onUnitSphere * ThermalSpeed() * 0.7f;
        live.spin = Random.onUnitSphere * 0.5f;
        m_Antibodies.Add(live);
        return live;
    }

    #endregion

    #region The container, the membrane and where the spikes stand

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

    // The container's narrowest width across (metres): a box may be taller than it is wide, which leaves the spikes as big
    // and gives them more room above.
    float Side()
    {
        var half = HalfExtents();
        return 2f * Mathf.Min(half.x, half.z);
    }

    // How tall the container is for its width (1 for a cube or a ball), in steps of 0.05.
    float Aspect()
    {
        if (sphere)
            return 1f;
        var half = HalfExtents();
        return Mathf.Clamp(Mathf.Round(half.y / Mathf.Max(1e-4f, Mathf.Min(half.x, half.z)) * 20f) / 20f, 0.3f, 4f);
    }

    /// <summary>Metres per ångström everything is drawn at.</summary>
    public float Scale() => Side() * m_ScalePerSide * Fit();

    // How much smaller everything is drawn with this many spikes, so an antibody can reach every RBD that is up without
    // passing through the walls: measured once (see MeasureFit) for the furthest a spike can stand, leaning out with the
    // envelope's curve and its own tilt, at every turn. The same for any size of container of the same shape (a box's
    // height for its width counts: a flat one draws smaller).
    static readonly Dictionary<int, float> s_Fits = new();

    float Fit()
    {
        int n = Mathf.Clamp(Get(Setting.Spikes), 1, k_MaxSpikes);
        float aspect = Aspect();
        int key = (n * 2 + (sphere ? 1 : 0)) * 1000 + Mathf.RoundToInt(aspect * 20f);
        if (!s_Fits.TryGetValue(key, out float fit))
            s_Fits[key] = fit = MeasureFit(n, sphere, aspect);
        return fit;
    }

    /// <summary>
    /// For tests and the fit: the largest share of full size at which, in a box this tall for its width (1: a cube) or a
    /// ball, everything fits with this many spikes: an antibody bound to any RBD that is up stays its own reach inside
    /// the walls, and the spikes' heads inside them, however a spike stands, is turned and tilts.
    /// </summary>
    public float MeasureFit(int count, bool round, float aspect = 1f)
    {
        if (m_RbdDownAt == null || m_RbdDownAt.Length < 3 || m_ScrewAxis == null || m_ScrewAxis.Length < 3)
            return 1f;
        float reach = k_SiteReach[Mathf.Clamp(count, 1, k_MaxSpikes) - 1];
        bool Fits(float fit)
        {
            // In ångströms: the container's half width at this fit, and its half height.
            float h = 0.5f / (m_ScalePerSide * fit), hy = round ? h : h * aspect;
            var (centreY, _) = Envelope(new Vector3(h, hy, h), round, 1f);
            float room = h - k_AntibodyReach, headRoom = h - k_PreRadius;
            float roomUp = hy - k_AntibodyReach, headRoomUp = hy - k_PreRadius;
            // (a cube looks the same turned by 90°, a ball turned any way: the spike's own turns and tilts cover the rest)
            for (int a = 0; a < (round ? 1 : 3); a++)
            {
                float angle = a * Mathf.PI / 6f;
                var normal = Normal(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach);
                var stand = new Vector3(0f, centreY, 0f) + normal * k_VirionRadius;
                var lean = Quaternion.FromToRotation(Vector3.up, normal);
                var site = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                for (int w = 0; w < 17; w++)
                {
                    var tilt = w == 16 ? Quaternion.identity : TiltTurn(NotOut(new Vector2(Mathf.Cos(w * Mathf.PI / 8f), Mathf.Sin(w * Mathf.PI / 8f)), site));
                    for (int y = 0; y < 8; y++)
                    {
                        var turn = lean * tilt * Quaternion.AngleAxis(y * 45f, Vector3.up);
                        var top = stand + turn * (Vector3.up * (m_StalkLength + m_PreTop - k_PreRadius));
                        if (round ? top.magnitude > headRoom : Mathf.Abs(top.x) > headRoom || Mathf.Abs(top.z) > headRoom || top.y > headRoomUp)
                            return false;
                        for (int copy = 0; copy < 3; copy++)
                            for (ushort id = 0; id < 3; id++)
                            {
                                var at = AntibodyOn(stand, turn, 1f, copy, 1f, 0f, (ushort)(id * 2 + 1)).at;
                                if (round ? at.magnitude > room : Mathf.Abs(at.x) > room || Mathf.Abs(at.y) > roomUp || Mathf.Abs(at.z) > room)
                                    return false;
                            }
                    }
                }
            }
            return true;
        }
        if (Fits(1f))
            return 1f;
        float low = 0.3f, high = 1f;
        for (int i = 0; i < 8; i++)
        {
            float mid = (low + high) * 0.5f;
            if (Fits(mid))
                low = mid;
            else
                high = mid;
        }
        Debug.Log($"[Spike] {name}: with {count} spikes in a {(round ? "sphere" : "box")}, drawn at {low:0.00} of full size so everything fits{(round || aspect == 1f ? "" : $" ({aspect:0.00} times as tall as wide)")}");
        return low;
    }

    float Heat() => m_Container != null ? m_Container.temperature : TunnelContainer.k_RoomTemperature;

    // How fast time runs in it: 1 at the default speed; stopped at absolute zero.
    float Pace() => TunnelContainer.Kelvin(Heat()) < 1f ? 0f : Get(Setting.Speed) / (float)k_DefaultSpeed;

    // Warmer, a spike springs more often: twice as often every 10 °C (from 20 °C).
    float HeatFactor() => Mathf.Clamp(Mathf.Pow(2f, (Heat() - TunnelContainer.k_RoomTemperature) / 10f), 0.05f, 8f);

    float ThermalSpeed()
    {
        float viscosity = m_Container != null ? Mathf.Max(0.2f, m_Container.viscosity) : 1f;
        return m_Speed * Side() * Pace() * Mathf.Sqrt(TunnelContainer.Kelvin(Heat()) / TunnelContainer.k_RoomKelvin / viscosity);
    }

    // The spikes stand facing the container's front: x across it, y up, z out of it.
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

    // The patch of envelope, as part of a ball (the virion) whose centre is straight below the container's middle: that
    // centre's height and how far round the ball the patch reaches (radians from its top), for a container of this half
    // size at this scale (metres per Å; 1 for ångströms). In a box its edge rests on the floor (the top of a virion
    // rising from it); in a sphere its top is a fifth of the way down. Never further round than k_MostRim, nor past a
    // wall.
    static (float centreY, float rim) Envelope(Vector3 half, bool round, float scale)
    {
        float outer = k_VirionRadius * scale, inner = (k_VirionRadius - k_Membrane) * scale;
        if (round)
        {
            float centre = -0.6f * half.x - outer, wall = half.x * 0.97f;
            float cos = (wall * wall - outer * outer - centre * centre) / (2f * centre * outer);
            return (centre, Mathf.Min(Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)), k_MostRim));
        }
        float across = 0.99f * Mathf.Min(half.x, half.z);
        float rim = Mathf.Min(Mathf.Asin(Mathf.Min(across / outer, 0.97f)), k_MostRim);
        return (-half.y - inner * Mathf.Cos(rim), rim);
    }

    (float centreY, float rim) Envelope() => Envelope(HalfExtents(), sphere, Scale());

    /// <summary>For tests: the virion's centre (container's frame, metres), and the radius to the outside of its envelope.</summary>
    public (Vector3 centre, float radius) virion => (Vector3.up * Envelope().centreY, k_VirionRadius * Scale());

    /// <summary>For tests: how far across the patch reaches from its top to its rim (Å, along the envelope's flat projection).</summary>
    public float patchReach => k_VirionRadius * Mathf.Sin(Envelope().rim);

    /// <summary>The membrane's top, at its middle (container's frame, metres, height).</summary>
    public float MembraneTop() => Envelope().centreY + k_VirionRadius * Scale();

    // The way out of the envelope (unit) under a place on the patch, given across it from its top (Å).
    static Vector3 Normal(Vector2 across)
    {
        float r2 = Mathf.Min(across.sqrMagnitude, k_VirionRadius * k_VirionRadius * 0.95f);
        var flat = across.sqrMagnitude > 1e-6f ? across.normalized * Mathf.Sqrt(r2) : Vector2.zero;
        return new Vector3(flat.x, Mathf.Sqrt(k_VirionRadius * k_VirionRadius - r2), flat.y) / k_VirionRadius;
    }

    // A lean with what goes outward taken away, for a spike standing out toward the patch's edge (it would lean out over
    // the walls): from none at 40 Å from the middle to all of it at 100 Å.
    static Vector2 NotOut(Vector2 lean, Vector2 site)
    {
        float r = site.magnitude, edge = Mathf.Clamp01((r - 40f) / 60f);
        if (edge <= 0f)
            return lean;
        var out_ = site / r;
        float outward = Vector2.Dot(lean, out_);
        return outward > 0f ? lean - out_ * (outward * edge) : lean;
    }

    // A spike tilted on its hinge toward 'lean' (across the envelope; length 1 is the most it tilts).
    static Quaternion TiltTurn(Vector2 lean)
    {
        float amount = Mathf.Min(lean.magnitude, 1f);
        return amount < 1e-4f ? Quaternion.identity : Quaternion.AngleAxis(k_MaxTilt * amount, new Vector3(lean.y, 0f, -lean.x).normalized);
    }

    // The same number in [0, 1) on every headset for these.
    static float Hash01(int a, int b, int c) => Jitter(a, b, c) + 0.5f;

    // Where each slot's spike stands (Å across the patch from its top, before the turn): chosen from the first spike's id,
    // so a fresh set stands afresh, and one added or taken away leaves the others where they are.
    readonly Vector2[] m_Sites = new Vector2[k_MaxSpikes];
    int m_SitesSeed = -1;

    void PlaceSites(int seed)
    {
        if (seed == m_SitesSeed)
            return;
        m_SitesSeed = seed;
        for (int k = 0; k < k_MaxSpikes; k++)
        {
            var best = Vector2.zero;
            float bestApart = -1f;
            for (int attempt = 0; attempt < 128 && bestApart < k_Apart; attempt++)
            {
                float r = k_SiteReach[k] * Mathf.Sqrt(Hash01(seed, k * 256 + attempt, 21)), a = 2f * Mathf.PI * Hash01(seed, k * 256 + attempt, 22);
                var site = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float apart = float.MaxValue;
                for (int j = 0; j < k; j++)
                    apart = Mathf.Min(apart, (site - m_Sites[j]).magnitude);
                if (apart > bestApart)
                    (best, bestApart) = (site, apart);
            }
            m_Sites[k] = best;
        }
    }

    /// <summary>For tests: where the spike in each slot stands across the patch (Å from its top, before the turn).</summary>
    public Vector2 SiteOf(int slot) => slot >= 0 && slot < k_MaxSpikes ? m_Sites[slot] : Vector2.zero;

    // How far round the patch is turned here: toward the menu's Turn, smoothly.
    float m_ShownTurn;

    // The movie's own time here, for the spikes' tilting: the host's, followed by the others.
    float m_Clock;

    // Each slot's spike where it stands now, worked out once a frame (and again when the spikes change).
    readonly (Vector3 at, Quaternion turn)[] m_Poses = new (Vector3, Quaternion)[k_MaxSpikes];
    readonly Vector2[] m_Leans = new Vector2[k_MaxSpikes];
    int m_PosesFrame = -1, m_PosesSeed = -1, m_PosesCount = -1;
    float m_PosesScale;

    void Pose()
    {
        int count = runsHere ? m_Spikes.Count : m_SharedSpikes.Count;
        int seed = count == 0 ? -1 : runsHere ? m_Spikes[0].s.id : m_SharedSpikes[0].id;
        float scale = Scale();
        if (m_PosesFrame == Time.frameCount && m_PosesSeed == seed && m_PosesCount == count && Mathf.Approximately(m_PosesScale, scale))
            return;
        (m_PosesFrame, m_PosesSeed, m_PosesCount, m_PosesScale) = (Time.frameCount, seed, count, scale);
        if (count == 0)
            return;
        PlaceSites(seed);
        // Each spike wanders on its hinge, slowly and its own way; it doesn't lean toward a near neighbour, so their
        // heads don't meet, nor out over the patch's edge.
        for (int k = 0; k < count; k++)
        {
            int id = runsHere ? m_Spikes[k].s.id : m_SharedSpikes[k].id;
            float F(int c) => 0.35f + 0.45f * Hash01(id, c, 31);
            float P(int c) => 2f * Mathf.PI * Hash01(id, c, 32);
            var lean = new Vector2(0.65f * Mathf.Sin(m_Clock * F(1) + P(1)) + 0.35f * Mathf.Sin(m_Clock * F(2) + P(2)),
                0.65f * Mathf.Sin(m_Clock * F(3) + P(3)) + 0.35f * Mathf.Sin(m_Clock * F(4) + P(4)));
            lean = Vector2.ClampMagnitude(lean, 1f);
            for (int j = 0; j < count; j++)
            {
                var toward = m_Sites[j] - m_Sites[k];
                float apart = toward.magnitude, near = Mathf.Clamp01((200f - apart) / 75f);
                if (j == k || near <= 0f || apart < 1e-3f)
                    continue;
                toward /= apart;
                float into = Vector2.Dot(lean, toward);
                if (into > 0f)
                    lean -= toward * (into * near);
            }
            m_Leans[k] = NotOut(lean, m_Sites[k]);
        }
        var view = ViewTurn() * Quaternion.AngleAxis(m_ShownTurn, Vector3.up);
        float centreY = Envelope().centreY;
        for (int k = 0; k < count; k++)
        {
            int id = runsHere ? m_Spikes[k].s.id : m_SharedSpikes[k].id;
            var normal = Normal(m_Sites[k]);
            // Each spike turned its own way about its axis, the same on every headset.
            var yaw = Quaternion.AngleAxis(id * 137.5f % 360f, Vector3.up);
            m_Poses[k] = (Vector3.up * centreY + view * (normal * (k_VirionRadius * scale)),
                view * Quaternion.FromToRotation(Vector3.up, normal) * TiltTurn(m_Leans[k]) * yaw);
        }
    }

    /// <summary>For tests: how far the spike in this slot is tilted from straight out of the envelope under it (degrees).</summary>
    public float TiltOf(int slot)
    {
        Pose();
        if (slot < 0 || slot >= m_PosesCount)
            return -1f;
        var (at, turn) = m_Poses[slot];
        return Vector3.Angle(turn * Vector3.up, at - virion.centre);
    }

    /// <summary>Where the spike in this slot stands (container's frame, metres: on the envelope's top), and how it is turned.</summary>
    public (Vector3 at, Quaternion turn) SpikePlace(int slot, int count, ushort id)
    {
        Pose();
        return slot >= 0 && slot < m_PosesCount ? m_Poses[slot] : (Vector3.up * MembraneTop(), ViewTurn());
    }

    Vector3 RandomAbove(float r)
    {
        var half = HalfExtents();
        float low = MembraneTop() + (m_StalkLength + m_PreTop * 0.6f) * Scale();
        if (sphere)
        {
            for (int i = 0; i < 20; i++)
            {
                var p = Random.insideUnitSphere * Mathf.Max(0.01f, half.x - r);
                if (p.y > low)
                    return p;
            }
            return Vector3.up * Mathf.Max(low, 0f);
        }
        var room = Vector3.Max(half - Vector3.one * r, Vector3.one * 0.01f);
        return new Vector3(Random.Range(-room.x, room.x), Random.Range(Mathf.Min(low, room.y), room.y), Random.Range(-room.z, room.z));
    }

    // How an RBD lies at a share of its swing up (0 down, 1 up): position (Å) and turn, in the spike's frame (its origin
    // on the membrane). It turns about one axis and slides along it, as a hinge would.
    (Vector3 at, Quaternion turn) RbdPose(int copy, float up)
    {
        var swing = Quaternion.AngleAxis(m_ScrewAngle[copy] * up, m_ScrewAxis[copy]);
        var at = m_ScrewPoint[copy] + swing * (m_RbdDownAt[copy] - m_ScrewPoint[copy]) + m_ScrewAxis[copy] * (m_ScrewSlide[copy] * up);
        return (at + Vector3.up * m_StalkLength, swing * m_RbdDownTurn[copy]);
    }

    /// <summary>For tests: how far (Å) the swing's end is from the RBD's up place in the structure, for one copy.</summary>
    public float SwingError(int copy)
    {
        var (at, turn) = RbdPose(copy, 1f);
        return (at - Vector3.up * m_StalkLength - m_RbdUpAt[copy]).magnitude + Quaternion.Angle(turn, m_RbdUpTurn[copy]) * 0.1f;
    }

    // Which way each copy's S1 drifts as it lets go (spike's frame): out from the axis and up.
    Vector3 DriftOf(int copy)
    {
        var c = copy < m_S1.Length && m_S1[copy] != null ? m_S1[copy].bounds.center : Vector3.zero;
        var out_ = new Vector3(c.x, 0f, c.z);
        out_ = out_.sqrMagnitude > 1e-4f ? out_.normalized : Vector3.right;
        return (out_ + Vector3.up * 1.4f).normalized;
    }

    // An antibody bound to an RBD: where it is and how it is turned (container's frame, metres), with the RBD at this
    // share of its swing up, and S1 drifted this far (Å) and this much turned.
    (Vector3 at, Quaternion turn) BoundPose(int slot, int count, ushort spikeId, int copy, float up, float drift, ushort antibodyId)
    {
        var (spikeAt, spikeTurn) = SpikePlace(slot, count, spikeId);
        return AntibodyOn(spikeAt, spikeTurn, Scale(), copy, up, drift, antibodyId);
    }

    // The same, for a spike standing here, turned so, at this scale (metres per Å; 1 for ångströms).
    (Vector3 at, Quaternion turn) AntibodyOn(Vector3 spikeAt, Quaternion spikeTurn, float scale, int copy, float up, float drift, ushort antibodyId)
    {
        var (rbdAt, rbdTurn) = RbdPose(copy, up);
        rbdAt += DriftOf(copy) * drift;
        var epitope = spikeAt + spikeTurn * ((rbdAt + rbdTurn * m_Epitope) * scale);
        var outward = spikeTurn * (rbdTurn * m_EpitopeOut);
        // The Fab tip on the epitope, the Fab pointing into it; turned about that line its own way.
        var turn = Quaternion.AngleAxis(antibodyId * 71f % 360f, outward) * Quaternion.FromToRotation(m_FabOut, -outward);
        return (epitope - turn * (m_FabTip * scale), turn);
    }

    /// <summary>For tests: where an antibody would sit bound to this copy's RBD on the spike in this slot, fully up (container's frame, metres).</summary>
    public Vector3 BoundPlace(int slot, int copy)
    {
        var all = spikes;
        if (slot < 0 || slot >= all.Count)
            return Vector3.zero;
        return BoundPose(slot, all.Count, all[slot].id, copy, 1f, 0f, 0).at;
    }

    // A place moved out of the spikes, if it was in one (r: how far the antibody reaches): each spike a round column
    // along its axis up to its top, rounded off there; and out of the envelope.
    Vector3 OutOfSpikes(Vector3 position, float r)
    {
        float scale = Scale();
        var list = spikes;
        for (int i = 0; i < list.Count; i++)
        {
            var (at, turn) = SpikePlace(i, list.Count, list[i].id);
            bool pre = list[i].stage == (byte)Stage.Prefusion;
            float radius = (pre ? k_PreRadius : k_PostRadius) * scale + r;
            float top = (pre ? m_StalkLength + m_PreTop - k_PreRadius : m_PostTop - k_PostRadius) * scale;
            var axis = turn * Vector3.up;
            var axisPoint = at + axis * Mathf.Clamp(Vector3.Dot(position - at, axis), 0f, top);
            var away = position - axisPoint;
            float d = away.magnitude;
            if (d < radius)
                position = axisPoint + (d > 1e-5f ? away / d : axis) * radius;
        }
        var (centre, outer) = virion;
        var out_ = position - centre;
        if (out_.magnitude < outer + r)
            position = centre + (out_.sqrMagnitude > 1e-10f ? out_.normalized : Vector3.up) * (outer + r);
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
        // The turn the menu asks for, reached smoothly; and the clock the spikes tilt by, the host's for everyone.
        m_ShownTurn = Mathf.MoveTowardsAngle(m_ShownTurn, Get(Setting.Turn), 240f * Time.deltaTime);
        m_Clock += Flow();
        if (IsSpawned && !IsServer)
        {
            float behind = m_SharedClock.Value - m_Clock;
            m_Clock = Mathf.Abs(behind) > 1f ? m_SharedClock.Value : m_Clock + behind * Mathf.Min(1f, Time.deltaTime * 2f);
        }
        if (runsHere)
        {
            // Chosen but not started: the spikes are there already, still, so there is something to see.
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
        MenuFollowed();
        bool playing = m_Movie != null && m_Movie.state == TunnelMovie.State.Playing;
        if (!playing)
            return;
        float pace = dt * Pace();
        Breathe(pace);
        Spring(pace);
        Move(dt);
        Bind(dt);
        Bump();
        Walls();
    }

    // The spikes and antibodies follow the menu: new prolines make a fresh set of spikes; a count changed adds or takes
    // away (from the end); the check row lets antibodies in or takes the free ones out.
    void MenuFollowed()
    {
        bool changed = false;
        if (m_MadeWith != Get(Setting.Prolines))
        {
            m_MadeWith = Get(Setting.Prolines);
            foreach (var a in m_Antibodies)
                Free(a);
            int n = m_Spikes.Count;
            m_Spikes.Clear();
            for (int i = 0; i < n; i++)
                AddSpike();
            SetSprung(0);
            Debug.Log($"[Spike] {name}: a fresh set of {n} {prolines} spikes");
            changed = true;
        }
        int wanted = Get(Setting.Spikes);
        while (m_Spikes.Count < wanted)
        {
            AddSpike();
            changed = true;
        }
        while (m_Spikes.Count > wanted)
        {
            int slot = m_Spikes.Count - 1;
            foreach (var a in m_Antibodies)
                if (!a.p.free && a.p.on / 3 == slot)
                    Free(a);
            m_Spikes.RemoveAt(slot);
            changed = true;
        }
        int antibodiesWanted = antibodiesIn ? Get(Setting.Antibodies) : 0;
        while (m_Antibodies.Count < antibodiesWanted)
        {
            AddAntibody();
            changed = true;
        }
        for (int i = m_Antibodies.Count - 1; i >= 0 && m_Antibodies.Count > antibodiesWanted; i--)
            if (m_Antibodies[i].p.free || !antibodiesIn)
            {
                Unhold(m_Antibodies[i]);
                m_Antibodies.RemoveAt(i);
                changed = true;
            }
        if (changed)
            Share();
    }

    // An antibody lets go of its RBD, pushed off outward.
    void Free(LiveAntibody a)
    {
        if (a.p.free)
            return;
        Unhold(a);
        a.p.on = Antibody.k_Free;
        a.velocity = Random.onUnitSphere * ThermalSpeed();
    }

    // The RBD an antibody held may swing down again.
    void Unhold(LiveAntibody a)
    {
        if (a.p.free)
            return;
        int slot = a.p.on / 3, copy = a.p.on % 3;
        if (slot < m_Spikes.Count)
            m_Spikes[slot].s.bound &= (byte)~(1 << copy);
    }

    // RBDs swing up and down by themselves; one an antibody holds stays up.
    void Breathe(float pace)
    {
        foreach (var live in m_Spikes)
        {
            if (live.s.stage != (byte)Stage.Prefusion)
                continue;
            for (int copy = 0; copy < 3; copy++)
            {
                int bit = 1 << copy;
                bool up = (live.s.up & bit) != 0;
                if ((live.s.bound & bit) != 0)
                    continue;
                if (Random.value < (up ? k_DownRate : k_UpRate) * pace)
                    live.s.up ^= (byte)bit;
            }
        }
    }

    /// <summary>How often a spike with these prolines and RBDs up springs here now (per second of the movie's time).</summary>
    public float SpringRate(int prolinesOf, int rbdsUp) => k_Springs * k_ProlineHold[Mathf.Clamp(prolinesOf, 0, 2)] * (1f + rbdsUp) * 0.5f * HeatFactor();

    /// <summary>How often the spike in this slot springs here now: never once an antibody holds it, or once it has sprung.</summary>
    public float SpringRateAt(int slot)
    {
        if (slot < 0 || slot >= m_Spikes.Count)
            return 0f;
        var s = m_Spikes[slot].s;
        return s.stage != (byte)Stage.Prefusion || s.bound != 0 ? 0f : SpringRate(s.prolines, Bits(s.up));
    }

    // Now and then a spike springs: its RBDs go up, S1 lets go and drifts off, and S2 refolds. A spike an antibody holds
    // never does (so its antibodies stay on); if one is made to (a test), they go with S1 and then let go.
    void Spring(float pace)
    {
        for (int slot = 0; slot < m_Spikes.Count; slot++)
        {
            var live = m_Spikes[slot];
            if (live.s.stage == (byte)Stage.Shedding)
            {
                live.left -= pace;
                if (live.left > 0f)
                    continue;
                live.s.stage = (byte)Stage.Postfusion;
                live.s.up = 0;
                // What its antibodies held has gone with S1, so they let go.
                int gone = 0;
                foreach (var a in m_Antibodies)
                    if (!a.p.free && a.p.on / 3 == slot)
                    {
                        Free(a);
                        gone++;
                    }
                live.s.bound = 0;
                Debug.Log($"[Spike] {name}: spike {slot + 1} has refolded (postfusion){(gone > 0 ? $"; {gone} antibodies let go" : "")}");
                Share();
                continue;
            }
            if (Random.value >= SpringRateAt(slot) * pace)
                continue;
            SpringNow(slot);
        }
    }

    void SpringNow(int slot)
    {
        var live = m_Spikes[slot];
        live.s.stage = (byte)Stage.Shedding;
        live.s.up = 7;
        live.left = k_Shed;
        SetSprung(m_SprungHere + 1);
        Debug.Log($"[Spike] {name}: a {(Prolines)live.s.prolines} spike sprang (slot {slot + 1}); {m_SprungHere} so far");
        Share();
        var (at, turn) = SpikePlace(slot, m_Spikes.Count, live.s.id);
        Tell(true, live.s.id, 0, at + turn * Vector3.up * ((m_StalkLength + m_PreTop * 0.8f) * Scale()));
    }

    void Move(float dt)
    {
        const float settle = 0.8f; // how fast the velocity forgets itself (per second)
        float pace = Pace(), speed = ThermalSpeed();
        int count = m_Spikes.Count;
        foreach (var live in m_Antibodies)
        {
            if (!live.p.free)
            {
                // Where its RBD holds it (on the host, for sharing; each headset draws it from its own swing).
                int slot = live.p.on / 3;
                if (slot < count)
                    (live.p.position, live.p.rotation) = BoundPose(slot, count, m_Spikes[slot].s.id, live.p.on % 3, 1f, 0f, live.p.id);
                continue;
            }
            if (Time.unscaledTime < live.heldUntil)
                continue;
            live.velocity = live.velocity * (1f - settle * dt) + Random.insideUnitSphere * (speed * Mathf.Sqrt(2f * settle * dt) * 1.7f);
            live.velocity = Vector3.ClampMagnitude(live.velocity, speed * 3f);
            live.spin = live.spin * (1f - settle * dt) + Random.insideUnitSphere * (Mathf.Sqrt(2f * settle * dt) * 0.9f * pace);
            live.p.position += live.velocity * dt;
            float angle = live.spin.magnitude * dt * Mathf.Rad2Deg;
            if (angle > 0f)
                live.p.rotation = Quaternion.AngleAxis(angle, live.spin.normalized) * live.p.rotation;
        }
    }

    // A free antibody near an RBD that is up drifts toward it; its Fab tip there, it binds (and holds the RBD up).
    void Bind(float dt)
    {
        float scale = Scale(), pull = k_Pull * scale, catchAt = k_Catch * scale;
        int count = m_Spikes.Count;
        foreach (var a in m_Antibodies)
        {
            if (!a.p.free)
                continue;
            var tip = a.p.position + a.p.rotation * (m_FabTip * scale);
            int best = -1;
            float bestD = pull;
            Vector3 bestAt = default;
            for (int slot = 0; slot < count; slot++)
            {
                var s = m_Spikes[slot].s;
                if (s.stage != (byte)Stage.Prefusion)
                    continue;
                for (int copy = 0; copy < 3; copy++)
                {
                    int bit = 1 << copy;
                    if ((s.up & bit) == 0 || (s.bound & bit) != 0)
                        continue;
                    var (at, _) = BoundPose(slot, count, s.id, copy, 1f, 0f, a.p.id);
                    float d = (at - a.p.position).magnitude;
                    if (d < bestD)
                        (best, bestD, bestAt) = (slot * 3 + copy, d, at);
                }
            }
            if (best < 0)
                continue;
            bool byHand = Time.unscaledTime < a.heldUntil;
            if (bestD > catchAt)
            {
                if (!byHand)
                    a.velocity += (bestAt - a.p.position).normalized * (ThermalSpeed() * 2.2f * dt);
                continue;
            }
            var spike = m_Spikes[best / 3];
            spike.s.bound |= (byte)(1 << (best % 3));
            a.p.on = (byte)best;
            a.heldUntil = 0f;
            Debug.Log($"[Spike] {name}: an antibody bound an RBD (spike {best / 3 + 1}, copy {best % 3}){(byHand ? ", brought by hand" : "")}");
            Share();
            Tell(false, spike.s.id, a.p.id, tip);
        }
    }

    // Antibodies that touch are pushed apart, and kept out of the spikes and the membrane.
    void Bump()
    {
        float r = k_AntibodyReach * Scale();
        for (int i = 0; i < m_Antibodies.Count; i++)
            for (int j = i + 1; j < m_Antibodies.Count; j++)
            {
                var a = m_Antibodies[i];
                var b = m_Antibodies[j];
                if (!a.p.free && !b.p.free)
                    continue;
                var between = b.p.position - a.p.position;
                float d = between.magnitude;
                if (d >= 2f * r)
                    continue;
                var normal = d > 1e-5f ? between / d : Random.onUnitSphere;
                float push = (2f * r - d) * 0.5f;
                bool moveA = a.p.free && Time.unscaledTime >= a.heldUntil, moveB = b.p.free && Time.unscaledTime >= b.heldUntil;
                if (moveA)
                    a.p.position -= normal * push * (moveB ? 1f : 2f);
                if (moveB)
                    b.p.position += normal * push * (moveA ? 1f : 2f);
                float closing = Vector3.Dot(b.velocity - a.velocity, normal);
                if (closing < 0f)
                {
                    a.velocity += normal * closing;
                    b.velocity -= normal * closing;
                }
            }
        foreach (var live in m_Antibodies)
        {
            if (!live.p.free || Time.unscaledTime < live.heldUntil)
                continue;
            // (near an RBD it is drawn to, it may come close to the spike: only its middle is kept out)
            var clear = OutOfSpikes(live.p.position, r * 0.6f);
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
        float r = k_AntibodyReach * Scale();
        foreach (var live in m_Antibodies)
        {
            if (!live.p.free)
                continue;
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

    // Shares the spikes and antibodies (the host, ten times a second and after each change).
    void Share()
    {
        m_NextShare = Time.unscaledTime + 0.1f;
        if (!IsSpawned || !IsServer)
            return;
        m_SharedClock.Value = m_Clock;
        while (m_SharedSpikes.Count > m_Spikes.Count)
            m_SharedSpikes.RemoveAt(m_SharedSpikes.Count - 1);
        for (int i = 0; i < m_Spikes.Count; i++)
        {
            if (i >= m_SharedSpikes.Count)
                m_SharedSpikes.Add(m_Spikes[i].s);
            else if (!m_SharedSpikes[i].Equals(m_Spikes[i].s))
                m_SharedSpikes[i] = m_Spikes[i].s;
        }
        while (m_SharedAntibodies.Count > m_Antibodies.Count)
            m_SharedAntibodies.RemoveAt(m_SharedAntibodies.Count - 1);
        for (int i = 0; i < m_Antibodies.Count; i++)
        {
            if (i >= m_SharedAntibodies.Count)
                m_SharedAntibodies.Add(m_Antibodies[i].p);
            else if (!m_SharedAntibodies[i].Equals(m_Antibodies[i].p))
                m_SharedAntibodies[i] = m_Antibodies[i].p;
        }
    }

    #endregion

    #region What everyone sees and hears

    // Tells everyone that a spike sprang, or that an antibody bound.
    void Tell(bool sprang, ushort spike, ushort antibody, Vector3 where)
    {
        if (IsSpawned)
            HappenedRpc(sprang, spike, antibody, where);
        else
            Happened(sprang, spike, antibody, where);
    }

    [Rpc(SendTo.Everyone)]
    void HappenedRpc(bool sprang, ushort spike, ushort antibody, Vector3 where) => Happened(sprang, spike, antibody, where);

    void Happened(bool sprang, ushort spike, ushort antibody, Vector3 where)
    {
        if (m_ShownAntibodies.TryGetValue(antibody, out var s) && s.heldBy is XRBaseInputInteractor hand)
            hand.SendHapticImpulse(0.6f, 0.15f);
        m_Flashes.Add(new Flash { where = where, sprang = sprang });
        if (sprang)
            springsHeard++;
        else
            bindsHeard++;
        var t = m_Container != null ? m_Container.transform : transform;
        Play(sprang, t.position + t.rotation * where);
    }

    /// <summary>For tests: how often this headset has heard a spike spring, and an antibody bind.</summary>
    public int springsHeard { get; private set; }
    public int bindsHeard { get; private set; }

    static AudioClip s_SpringSound, s_BindSound;
    AudioSource m_Audio;

    void Play(bool sprang, Vector3 where)
    {
        // A spring let go: a falling twang. An antibody taking hold: a soft high click.
        if (s_SpringSound == null)
            s_SpringSound = MakeSound("Spike sprang", 0.6f, (330f, 0.7f, 5f), (220f, 0.6f, 4f), (110f, 0.5f, 3f));
        if (s_BindSound == null)
            s_BindSound = MakeSound("Antibody bound", 0.25f, (880f, 0.5f, 14f), (1320f, 0.3f, 18f));
        if (m_Audio == null)
        {
            var go = new GameObject("Spike Sound");
            go.transform.SetParent(transform, false);
            m_Audio = go.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0.8f;
            m_Audio.minDistance = 0.8f;
            m_Audio.maxDistance = 15f;
            m_Audio.dopplerLevel = 0f;
        }
        m_Audio.transform.position = where;
        m_Audio.PlayOneShot(sprang ? s_SpringSound : s_BindSound, sprang ? 0.6f : 0.35f);
    }

    // A few tones that start together and die away (frequency, loudness, how fast), the spring's sliding down as it goes.
    static AudioClip MakeSound(string name, float seconds, params (float hz, float volume, float fade)[] tones)
    {
        const int rate = 44100;
        var data = new float[(int)(rate * seconds)];
        bool falls = name.Contains("sprang");
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, v = 0f;
            foreach (var (hz, volume, fade) in tones)
            {
                float f = falls ? hz * (1f - 0.35f * t / seconds) : hz;
                v += Mathf.Sin(2f * Mathf.PI * f * t) * volume * Mathf.Exp(-fade * t);
            }
            data[i] = Mathf.Clamp(v * Mathf.Min(1f, t * 400f), -1f, 1f) * 0.5f;
        }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    struct Flash
    {
        public Vector3 where;
        public bool sprang;
        public float age;
        public GameObject go;
    }
    readonly List<Flash> m_Flashes = new();
    static Mesh s_Ball;
    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int k_Tint = Shader.PropertyToID("_Color");
    static readonly Color k_Magenta = new(1f, 0.25f, 0.85f, 0.9f), k_Gold = new(1f, 0.85f, 0.3f, 1f), k_Blue = new(0.55f, 0.7f, 1f, 1f);

    void ShowFlashes(Transform t, float scale)
    {
        for (int i = m_Flashes.Count - 1; i >= 0; i--)
        {
            var flash = m_Flashes[i];
            flash.age += Time.deltaTime;
            float k = flash.age / 0.8f;
            if (k >= 1f || m_FlashMaterial == null)
            {
                if (flash.go != null)
                    Destroy(flash.go);
                m_Flashes.RemoveAt(i);
                continue;
            }
            if (flash.go == null)
                flash.go = MakePart("Spike flash", null, Ball(), m_FlashMaterial).gameObject;
            float grow = 1f - (1f - k) * (1f - k) * (1f - k);
            flash.go.transform.SetPositionAndRotation(t.position + t.rotation * flash.where, t.rotation);
            flash.go.transform.localScale = Vector3.one * ((flash.sprang ? 160f : 30f) * scale * (0.4f + 0.8f * grow));
            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            var colour = flash.sprang ? k_Blue : k_Gold;
            colour.a = (1f - k) * (1f - k) * (flash.sprang ? 0.45f : 0.7f);
            m_Block.SetColor(k_BaseColor, colour);
            flash.go.GetComponent<MeshRenderer>().SetPropertyBlock(m_Block);
            m_Flashes[i] = flash;
        }
    }

    // Unity's own sphere, one across, for flashes and the prolines' glow.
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

    // A spike as drawn here: its parts in its own frame (Å), and how far along its swing, shedding and refolding it is here.
    class ShownSpike
    {
        public ushort id;
        public GameObject root;
        public MeshRenderer[] s1 = new MeshRenderer[3], s2 = new MeshRenderer[3], rbd = new MeshRenderer[3];
        public MeshRenderer stalk, post;
        public readonly List<MeshRenderer> prolines = new();
        public byte prolinesOf = 255;
        public readonly float[] up = new float[3];
        public float shed = -1f, refold = -1f; // seconds since it began to shed, to refold, here (-1: not yet)
        public float pulse = 1f;
    }
    readonly List<ShownSpike> m_ShownSpikes = new();

    // An antibody as drawn here.
    class ShownAntibody
    {
        public GameObject go;
        public MeshRenderer renderer;
        public Vector3 position;
        public Quaternion rotation;
        public float pulse = 1f, fade = 1f;
        public byte on = Antibody.k_Free;
        public IXRSelectInteractor heldBy;
        public Vector3 holdOffset, handVelocity;
        public Quaternion holdTurn;
        public float nextSend;
    }
    readonly Dictionary<ushort, ShownAntibody> m_ShownAntibodies = new();
    readonly List<ushort> m_Gone = new();
    GameObject m_MembraneShown;
    Mesh m_MembraneMesh;
    Vector3 m_MembraneSize;
    float m_MembraneRim, m_MembraneScale, m_MembraneNext;
    bool m_MembraneRound;

    void HideAll()
    {
        foreach (var flash in m_Flashes)
            if (flash.go != null)
                Destroy(flash.go);
        m_Flashes.Clear();
        foreach (var s in m_ShownSpikes)
            if (s.root != null)
                Destroy(s.root);
        m_ShownSpikes.Clear();
        foreach (var a in m_ShownAntibodies.Values)
            if (a.go != null)
                Destroy(a.go);
        m_ShownAntibodies.Clear();
        if (m_MembraneShown != null)
            Destroy(m_MembraneShown);
        if (m_MembraneMesh != null)
            Destroy(m_MembraneMesh);
        m_MembraneShown = null;
        m_MembraneMesh = null;
    }

    // The time that passes for swings, fades and drifts: the movie's own, stopped while it is paused.
    float Flow() => m_Movie != null && m_Movie.state == TunnelMovie.State.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * Mathf.Max(0.2f, Pace());

    void Show()
    {
        var t = m_Container != null ? m_Container.transform : transform;
        float scale = Scale();
        ShowMembrane(t);
        var list = spikes;
        // A slot that now holds another spike (fresh prolines, or fewer spikes) starts again.
        while (m_ShownSpikes.Count > list.Count)
        {
            Destroy(m_ShownSpikes[^1].root);
            m_ShownSpikes.RemoveAt(m_ShownSpikes.Count - 1);
        }
        for (int slot = 0; slot < list.Count; slot++)
        {
            if (slot >= m_ShownSpikes.Count)
                m_ShownSpikes.Add(MakeSpike(list[slot]));
            else if (m_ShownSpikes[slot].id != list[slot].id)
            {
                Destroy(m_ShownSpikes[slot].root);
                m_ShownSpikes[slot] = MakeSpike(list[slot]);
            }
            ShowSpike(m_ShownSpikes[slot], list[slot], slot, list.Count, t, scale);
        }
        ShowAntibodies(list, t, scale);
        Holding(t);
        ShowFlashes(t, scale);
        if (Time.unscaledTime - m_LastLog > 30f && runsHere && m_Movie.state == TunnelMovie.State.Playing)
        {
            m_LastLog = Time.unscaledTime;
            Debug.Log($"[Spike] {name}: {status} ({sprung} sprang)");
        }
    }

    ShownSpike MakeSpike(Spike s)
    {
        var shown = new ShownSpike { id = s.id, root = new GameObject($"{name.Replace("(Clone)", "")} Spike {s.id}") };
        var pre = new GameObject("Prefusion").transform;
        pre.SetParent(shown.root.transform, false);
        pre.localPosition = Vector3.up * m_StalkLength;
        for (int copy = 0; copy < 3; copy++)
        {
            shown.s2[copy] = MakePart($"S2 {copy}", pre, m_S2[copy], m_Material);
            shown.s1[copy] = MakePart($"S1 {copy}", pre, m_S1[copy], m_Material);
            shown.rbd[copy] = MakePart($"RBD {copy}", shown.root.transform, m_Rbd, m_Material);
            shown.up[copy] = (s.up >> copy & 1) != 0 ? 1f : 0f;
        }
        shown.stalk = MakePart("Stalk", pre, m_Stalk, m_Material);
        shown.post = MakePart("Postfusion", shown.root.transform, m_Postfusion, m_Material);
        shown.post.gameObject.SetActive(false);
        // Come into a session where it has sprung already: it is simply a rod.
        if (s.stage == (byte)Stage.Postfusion)
            shown.shed = shown.refold = k_Refold + k_Shed;
        return shown;
    }

    void ShowSpike(ShownSpike shown, Spike s, int slot, int count, Transform t, float scale)
    {
        float flow = Flow();
        var (at, turn) = SpikePlace(slot, count, s.id);
        shown.pulse = Mathf.Max(0f, shown.pulse - Time.deltaTime * 2f);
        shown.root.transform.SetPositionAndRotation(t.position + t.rotation * at, t.rotation * turn);
        shown.root.transform.localScale = Vector3.one * Mathf.Max(scale * (1f - shown.pulse * shown.pulse), scale * 0.02f);

        // Its stage, as this headset sees it.
        if (s.stage != (byte)Stage.Prefusion && shown.shed < 0f)
            shown.shed = 0f;
        if (shown.shed >= 0f)
            shown.shed += flow;
        if (s.stage == (byte)Stage.Postfusion && shown.refold < 0f)
            shown.refold = 0f;
        if (shown.refold >= 0f)
            shown.refold += flow;

        // The RBDs swing toward where they are now (all up while it sheds).
        for (int copy = 0; copy < 3; copy++)
        {
            float target = shown.shed >= 0f || (s.up >> copy & 1) != 0 ? 1f : 0f;
            shown.up[copy] = Mathf.MoveTowards(shown.up[copy], target, flow / k_Swing);
        }

        // S1 and the RBDs drift off and fade once the RBDs are up; S2 then fades into the rod.
        float drift = shown.shed < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((shown.shed - k_RbdsUp) / (k_Shed - k_RbdsUp)));
        float s1Alpha = 1f - Mathf.SmoothStep(0.25f, 1f, drift);
        bool s1Shown = s1Alpha > 0.01f && (shown.refold < 0f || shown.refold < 0.5f);
        for (int copy = 0; copy < 3; copy++)
        {
            var out_ = DriftOf(copy) * (drift * 110f);
            shown.s1[copy].transform.localPosition = out_;
            var (rbdAt, rbdTurn) = RbdPose(copy, Mathf.SmoothStep(0f, 1f, shown.up[copy]));
            shown.rbd[copy].transform.localPosition = rbdAt + out_;
            shown.rbd[copy].transform.localRotation = rbdTurn;
            Fade(shown.s1[copy], s1Alpha, s1Shown);
            Fade(shown.rbd[copy], s1Alpha, s1Shown);
        }
        float refold = shown.refold < 0f ? 0f : Mathf.Clamp01(shown.refold / k_Refold);
        float s2Alpha = 1f - Mathf.SmoothStep(0f, 1f, refold);
        for (int copy = 0; copy < 3; copy++)
            Fade(shown.s2[copy], s2Alpha, s2Alpha > 0.01f);
        Fade(shown.stalk, s2Alpha, s2Alpha > 0.01f);
        float postAlpha = Mathf.SmoothStep(0f, 1f, refold);
        Fade(shown.post, postAlpha, postAlpha > 0.01f);
        shown.post.transform.localScale = new Vector3(1f, Mathf.Lerp(0.75f, 1f, postAlpha), 1f);
        ShowProlines(shown, s, s2Alpha);
    }

    // A part drawn as it is, see-through by this much (through the fade material), or not at all.
    void Fade(MeshRenderer renderer, float alpha, bool shown)
    {
        if (renderer.gameObject.activeSelf != shown)
            renderer.gameObject.SetActive(shown);
        if (!shown)
            return;
        bool solid = alpha >= 0.999f || m_FadeMaterial == null;
        var material = solid ? m_Material : m_FadeMaterial;
        if (renderer.sharedMaterial != material)
            renderer.sharedMaterial = material;
        if (solid)
        {
            if (renderer.HasPropertyBlock())
                renderer.SetPropertyBlock(null);
            return;
        }
        m_Block ??= new MaterialPropertyBlock();
        m_Block.Clear();
        m_Block.SetVector(k_Tint, new Vector4(1f, 1f, 1f, alpha));
        renderer.SetPropertyBlock(m_Block);
    }

    // The spike's prolines (2P: two in each copy, HexaPro: six), glowing magenta through it, a little brighter in a pulse.
    void ShowProlines(ShownSpike shown, Spike s, float alpha)
    {
        if (shown.prolinesOf != s.prolines)
        {
            foreach (var r in shown.prolines)
                Destroy(r.gameObject);
            shown.prolines.Clear();
            shown.prolinesOf = s.prolines;
            int each = s.prolines == (byte)Prolines.HexaPro ? 6 : s.prolines == (byte)Prolines.TwoP ? 2 : 0;
            if (m_GlowMaterial != null)
                for (int copy = 0; copy < 3; copy++)
                    for (int k = 0; k < each; k++)
                    {
                        var ball = MakePart($"{k_ProlineNames[k]} {copy}", shown.root.transform.GetChild(0), Ball(), m_GlowMaterial);
                        ball.transform.localPosition = m_ProlinePlaces[copy * 6 + k];
                        ball.transform.localScale = Vector3.one * (k < 2 ? 9f : 7f);
                        shown.prolines.Add(ball);
                    }
        }
        bool on = alpha > 0.05f;
        float beat = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
        foreach (var r in shown.prolines)
        {
            if (r.gameObject.activeSelf != on)
                r.gameObject.SetActive(on);
            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            m_Block.SetColor(k_BaseColor, new Color(k_Magenta.r, k_Magenta.g, k_Magenta.b, k_Magenta.a * alpha * beat));
            r.SetPropertyBlock(m_Block);
        }
    }

    // The patch of the virus's envelope: a lipid bilayer curved as a virion's surface is, turned with the menu's Turn.
    // It is made to its size, so its heads stay round; while a container is being resized it is made again now and then,
    // and grown or shrunk in between.
    void ShowMembrane(Transform t)
    {
        float scale = Scale(), thick = k_Membrane * scale;
        var (centreY, rim) = Envelope();
        bool changed = Mathf.Abs(rim - m_MembraneRim) > 1e-4f || Mathf.Abs(scale - m_MembraneScale) > 1e-7f;
        if (m_MembraneShown == null || m_MembraneRound != sphere || changed && Time.unscaledTime >= m_MembraneNext)
        {
            if (m_MembraneShown == null)
                m_MembraneShown = MakePart($"{name.Replace("(Clone)", "")} Membrane", null, null, m_Material).gameObject;
            var old = m_MembraneMesh;
            m_MembraneMesh = Bilayer(sphere, rim, scale);
            m_MembraneShown.GetComponent<MeshFilter>().sharedMesh = m_MembraneMesh;
            if (old != null)
                Destroy(old);
            m_MembraneRound = sphere;
            m_MembraneRim = rim;
            m_MembraneScale = scale;
            m_MembraneNext = Time.unscaledTime + 0.3f;
        }
        float across = 2f * k_VirionRadius * scale * Mathf.Sin(rim);
        m_MembraneSize = new Vector3(across, thick, across);
        // (the mesh's middle is the middle of the bilayer at the patch's top)
        var view = ViewTurn() * Quaternion.AngleAxis(m_ShownTurn, Vector3.up);
        m_MembraneShown.transform.SetPositionAndRotation(t.position + t.rotation * (Vector3.up * (centreY + (k_VirionRadius - k_Membrane * 0.5f) * scale)),
            t.rotation * view);
        m_MembraneShown.transform.localScale = Vector3.one * (scale / Mathf.Max(1e-9f, m_MembraneScale));
    }

    /// <summary>For tests: the membrane's size here (metres: across its rim, and thick), or zero if it isn't drawn.</summary>
    public Vector3 membraneSize => m_MembraneShown != null ? m_MembraneSize : Vector3.zero;

    /// <summary>For tests: how many lipid heads the membrane shows (on top, and along its cut edge in both layers).</summary>
    public (int top, int edge) membraneLipids => m_MembraneShown != null ? m_MembraneLipids : (0, 0);

    /// <summary>For tests: the membrane's mesh as drawn (in its own frame, metres before its scale), or null.</summary>
    public Mesh membraneMesh => m_MembraneShown != null ? m_MembraneMesh : null;

    // A lipid (Å): how far apart neighbours stand, how big its head is, and how thick each of its two tails.
    const float k_LipidSpacing = 8.7f, k_HeadRadius = 4.2f, k_TailRadius = 1.5f;

    // (vertex colours reach the shader as they are, so they go in as the linear colours it lights)
    static readonly Color32 k_HeadColour = new Color(178 / 255f, 160 / 255f, 200 / 255f).linear,
        k_TailColour = new Color(0.94f, 0.88f, 0.66f).linear, k_CoreColour = new Color(0.70f, 0.62f, 0.44f).linear;

    (int top, int edge) m_MembraneLipids;

    // The same small jitter on every headset, so the lipids don't stand in perfect rows.
    static float Jitter(int a, int b, int c)
    {
        unchecked
        {
            uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f - 0.5f;
        }
    }

    // The bilayer, in metres about the middle of its top, reaching 'rim' radians round the virion: made flat first,
    // a round patch as wide as that arc, then bent onto the ball. From above, one leaflet's heads packed close (with
    // 'underside', the lower leaflet's too); along the cut edge, both leaflets' lipids, heads out and their two tails
    // (one kinked, as an unsaturated tail is) meeting in the middle; behind them the tails' core, set back from the edge.
    Mesh Bilayer(bool underside, float rim, float scale)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var colours = new List<Color32>();
        var triangles = new List<int>();
        float middle = (k_VirionRadius - k_Membrane * 0.5f) * scale;
        float half = k_Membrane * 0.5f * scale, radius = middle * rim;
        float spacing = k_LipidSpacing * scale, head = k_HeadRadius * scale, tail = k_TailRadius * scale;
        int tops = 0, edges = 0;

        int Vertex(Vector3 p, Vector3 n, Color32 c)
        {
            positions.Add(p);
            normals.Add(n);
            colours.Add(c);
            return positions.Count - 1;
        }

        // A head seen from above (or below): a low dome, its top and a ring round it.
        void Dome(Vector3 at, float up)
        {
            int apex = Vertex(at + Vector3.up * (head * up), Vector3.up * up, k_HeadColour);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vertex(at + out_ * head, (out_ + Vector3.up * (up * 0.6f)).normalized, k_HeadColour);
            }
            for (int k = 0; k < 6; k++)
                triangles.AddRange(new[] { apex, apex + 1 + k, apex + 1 + (k + 1) % 6 });
        }

        // A head seen whole: a small round ball (an icosahedron).
        void Ball(Vector3 at, float r)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var corners = new[]
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            int first = positions.Count;
            foreach (var c in corners)
                Vertex(at + c.normalized * r, c.normalized, k_HeadColour);
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            foreach (int f in faces)
                triangles.Add(first + f);
        }

        // A tail: a thin three-sided tube through these points.
        void Tail(params Vector3[] points)
        {
            for (int i = 0; i + 1 < points.Length; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                var along = (b - a).normalized;
                var side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var other = Vector3.Cross(along, side);
                int first = positions.Count;
                for (int k = 0; k < 3; k++)
                {
                    float angle = k * 2f * Mathf.PI / 3f;
                    var n = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    Vertex(a + n * tail, n, k_TailColour);
                    Vertex(b + n * tail, n, k_TailColour);
                }
                for (int k = 0; k < 3; k++)
                {
                    int a0 = first + 2 * k, b0 = a0 + 1, a1 = first + 2 * ((k + 1) % 3), b1 = a1 + 1;
                    triangles.AddRange(new[] { a0, b0, b1, a0, b1, a1 });
                }
            }
        }

        // The core: a round plate from 'low' to 'high', set back 'inset' from the edge, in rings fine enough to bend.
        void Plate(float inset, float low, float high)
        {
            const int sides = 64, rings = 16;
            float r = radius - inset;
            foreach (float y in new[] { high, low })
            {
                var n = Vector3.up * (y == high ? 1f : -1f);
                int centre = Vertex(new Vector3(0f, y, 0f), n, k_CoreColour);
                for (int ring = 1; ring <= rings; ring++)
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * 2f * Mathf.PI / sides;
                        Vertex(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r * ring / rings) + Vector3.up * y, n, k_CoreColour);
                    }
                for (int i = 0; i < sides; i++)
                    triangles.AddRange(new[] { centre, centre + 1 + i, centre + 1 + (i + 1) % sides });
                for (int ring = 1; ring < rings; ring++)
                    for (int i = 0; i < sides; i++)
                    {
                        int a0 = centre + 1 + (ring - 1) * sides + i, a1 = centre + 1 + (ring - 1) * sides + (i + 1) % sides;
                        int b0 = a0 + sides, b1 = a1 + sides;
                        triangles.AddRange(new[] { a0, b0, b1, a0, b1, a1 });
                    }
            }
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * 2f * Mathf.PI / sides, a1 = (i + 1) * 2f * Mathf.PI / sides;
                var p = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var q = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                int at = positions.Count;
                Vertex(p * r + Vector3.up * high, p, k_CoreColour);
                Vertex(q * r + Vector3.up * high, q, k_CoreColour);
                Vertex(q * r + Vector3.up * low, q, k_CoreColour);
                Vertex(p * r + Vector3.up * low, p, k_CoreColour);
                triangles.AddRange(new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
            }
        }

        // The tails' core, behind the lipids along the edge.
        Plate(2f * head + tail, -half + (underside ? head : 0f), half - head);

        // The heads from above, packed close in rows (and from below, with 'underside'), short of the edge's own lipids.
        float rowStep = spacing * 0.8660254f, inside = radius - 2f * head - spacing * 0.35f;
        int nx = Mathf.CeilToInt(radius / spacing) + 1, nz = Mathf.CeilToInt(radius / rowStep) + 1;
        foreach (float up in underside ? new[] { 1f, -1f } : new[] { 1f })
            for (int j = -nz; j <= nz; j++)
                for (int i = -nx; i <= nx; i++)
                {
                    float x = (i + ((j & 1) != 0 ? 0.5f : 0f)) * spacing + Jitter(i, j, up > 0f ? 1 : 2) * spacing * 0.16f;
                    float z = j * rowStep + Jitter(i, j, up > 0f ? 3 : 4) * spacing * 0.16f;
                    if (x * x + z * z > inside * inside)
                        continue;
                    Dome(new Vector3(x, up * (half - head * (1f + Jitter(i, j, 5) * 0.2f)), z), up);
                    tops++;
                }

        // Along the cut edge: lipids of both leaflets, heads out, their tails meeting in the middle.
        float edgeAt = radius - head;
        int around = Mathf.Max(3, Mathf.FloorToInt(2f * Mathf.PI * edgeAt / spacing));
        for (int k = 0; k < around; k++)
        {
            float angle = k * 2f * Mathf.PI / around;
            var out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var side = new Vector3(-out_.z, 0f, out_.x);
            var at = out_ * edgeAt;
            foreach (float up in new[] { 1f, -1f })
            {
                Ball(at + Vector3.up * (up * (half - head)), head);
                edges++;
                float from = up * (half - head * 1.6f), to = up * tail * 0.4f, mid = (from + to) * 0.5f;
                var left = at - side * (spacing * 0.22f) - out_ * (tail * 0.5f);
                var right = at + side * (spacing * 0.22f) - out_ * (tail * 0.5f);
                float wobble = Jitter(k, up > 0f ? 7 : 8, 9) * spacing * 0.12f;
                // a straight (saturated) tail, and one kinked out at its double bond
                Tail(left + Vector3.up * from, left + Vector3.up * mid + side * wobble, left + Vector3.up * to + side * wobble);
                Tail(right + Vector3.up * from, right + Vector3.up * (from * 0.4f + to * 0.6f) + side * (spacing * 0.2f),
                    right + Vector3.up * to + side * (spacing * 0.1f + wobble));
            }
        }
        m_MembraneLipids = (tops, edges);

        // Bent onto the virion: a point 'd' across the flat patch goes d along the ball's surface, its height out from it.
        for (int i = 0; i < positions.Count; i++)
        {
            var p = positions[i];
            float d = Mathf.Sqrt(p.x * p.x + p.z * p.z), angle = d / middle;
            var normal = d < 1e-9f ? Vector3.up : new Vector3(Mathf.Sin(angle) * p.x / d, Mathf.Cos(angle), Mathf.Sin(angle) * p.z / d);
            positions[i] = normal * (middle + p.y) - Vector3.up * middle;
            normals[i] = Quaternion.FromToRotation(Vector3.up, normal) * normals[i];
        }

        var mesh = new Mesh { name = "Membrane (lipid bilayer of the virion's envelope)" };
        if (positions.Count > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetColors(colours);
        // Triangles facing out by their normals, whichever way round they were written.
        for (int i = 0; i < triangles.Count; i += 3)
        {
            var face = Vector3.Cross(positions[triangles[i + 1]] - positions[triangles[i]], positions[triangles[i + 2]] - positions[triangles[i]]);
            if (Vector3.Dot(face, normals[triangles[i]] + normals[triangles[i + 1]] + normals[triangles[i + 2]]) < 0f)
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
        }
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    void ShowAntibodies(List<Spike> list, Transform t, float scale)
    {
        m_Gone.Clear();
        m_Gone.AddRange(m_ShownAntibodies.Keys);
        foreach (var p in antibodies)
        {
            m_Gone.Remove(p.id);
            if (!m_ShownAntibodies.TryGetValue(p.id, out var s))
                m_ShownAntibodies[p.id] = s = new ShownAntibody { position = p.position, rotation = p.rotation };
            if (s.go == null)
                MakeAntibody(p.id, s);
            var wanted = (p.position, p.rotation);
            float alpha = 1f;
            int slot = p.on / 3;
            if (!p.free && slot < list.Count && slot < m_ShownSpikes.Count && s.heldBy == null)
            {
                // On its RBD as this headset draws it: swinging with it, drifting off with S1.
                var shown = m_ShownSpikes[slot];
                int copy = p.on % 3;
                float drift = shown.shed < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((shown.shed - k_RbdsUp) / (k_Shed - k_RbdsUp)));
                wanted = BoundPose(slot, list.Count, list[slot].id, copy, Mathf.SmoothStep(0f, 1f, shown.up[copy]), drift * 110f, p.id);
                alpha = 1f - Mathf.SmoothStep(0.25f, 1f, drift);
            }
            if (s.heldBy == null)
            {
                // Here as shared: straight there for the host (gliding onto an RBD), smoothly toward it for the others.
                bool gliding = s.on != p.on;
                float k = runsHere && !gliding ? 1f : 1f - Mathf.Exp(-Time.deltaTime * (gliding ? 6f : 12f));
                s.position = Vector3.Lerp(s.position, wanted.Item1, k);
                s.rotation = Quaternion.Slerp(s.rotation, wanted.Item2, k);
                if ((s.position - wanted.Item1).magnitude < 2f * scale)
                    s.on = p.on;
            }
            s.pulse = Mathf.Max(0f, s.pulse - Time.deltaTime * 2f);
            s.go.transform.SetPositionAndRotation(t.position + t.rotation * s.position, t.rotation * s.rotation);
            s.go.transform.localScale = Vector3.one * Mathf.Max(scale * (1f - s.pulse * s.pulse), scale * 0.02f);
            Fade(s.renderer, alpha, alpha > 0.01f);
        }
        foreach (var id in m_Gone)
        {
            if (m_ShownAntibodies[id].go != null)
                Destroy(m_ShownAntibodies[id].go);
            m_ShownAntibodies.Remove(id);
        }
    }

    void MakeAntibody(ushort id, ShownAntibody s)
    {
        s.renderer = MakePart($"{name.Replace("(Clone)", "")} Antibody {id}", null, m_Antibody, m_Material);
        s.go = s.renderer.gameObject;
        // Taken by a hand (or a laser) to move it: a ball that pushes nothing.
        var ball = s.go.AddComponent<SphereCollider>();
        ball.radius = k_AntibodyReach;
        ball.excludeLayers = ~0;
        var body = s.go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var interactable = s.go.AddComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(args => OnTaken(id, args));
        interactable.selectExited.AddListener(args => OnLetGo(id, args));
    }

    #endregion

    #region Moving an antibody by hand

    void OnTaken(ushort id, SelectEnterEventArgs args)
    {
        if (!m_ShownAntibodies.TryGetValue(id, out var s) || s.go == null)
            return;
        var t = m_Container != null ? m_Container.transform : transform;
        var attach = args.interactorObject.GetAttachTransform(args.interactableObject);
        s.heldBy = args.interactorObject;
        var handLocal = Quaternion.Inverse(t.rotation) * (attach.position - t.position);
        var handTurn = Quaternion.Inverse(t.rotation) * attach.rotation;
        s.holdOffset = Quaternion.Inverse(handTurn) * (s.position - handLocal);
        s.holdTurn = Quaternion.Inverse(handTurn) * s.rotation;
        Debug.Log($"[Spike] {name}: antibody {id} taken by hand");
    }

    void OnLetGo(ushort id, SelectExitEventArgs args)
    {
        if (!m_ShownAntibodies.TryGetValue(id, out var s) || s.heldBy != args.interactorObject)
            return;
        s.heldBy = null;
        MoveTo(id, s.position, s.rotation, s.handVelocity, true);
    }

    // While this headset holds one: it follows the hand here at once, and the host is told where it is.
    void Holding(Transform t)
    {
        foreach (var pair in m_ShownAntibodies)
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
            float r = k_AntibodyReach * Scale() * 0.8f;
            var wanted = handLocal + handTurn * s.holdOffset;
            wanted = sphere ? Vector3.ClampMagnitude(wanted, Mathf.Max(0.01f, half.x - r))
                : Vector3.Max(Vector3.Min(wanted, half - Vector3.one * r), -(half - Vector3.one * r));
            if (Time.deltaTime > 0f)
                s.handVelocity = Vector3.Lerp(s.handVelocity, (wanted - s.position) / Time.deltaTime, 0.3f);
            s.position = wanted;
            s.rotation = handTurn * s.holdTurn;
            s.on = Antibody.k_Free;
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

    // On the host (or here, not connected): one is where a hand put it, and is left alone while held. Taken off an RBD by
    // hand, it lets go of it.
    void Moved(ushort id, Vector3 position, Quaternion rotation, Vector3 velocity, bool letGo)
    {
        var live = m_Antibodies.Find(l => l.p.id == id);
        if (live == null)
            return;
        if (!live.p.free)
        {
            // Still in the hand that brought it, it stays on its RBD; pulled well away, it lets go.
            if ((position - live.p.position).magnitude < k_Pull * Scale())
                return;
            Unhold(live);
            live.p.on = Antibody.k_Free;
        }
        live.p.position = position;
        live.p.rotation = rotation;
        live.velocity = Vector3.ClampMagnitude(velocity, ThermalSpeed() * 3f);
        live.heldUntil = letGo ? 0f : Time.unscaledTime + 0.5f;
    }

    #endregion

    #region For tests

    /// <summary>For tests: how many spikes and antibodies are drawn here, and how many the host shares (in a session).</summary>
    public int shownSpikes => m_ShownSpikes.Count;
    public int shownAntibodies => m_ShownAntibodies.Count;
    public (int spikes, int antibodies) sharedCount => (m_SharedSpikes.Count, m_SharedAntibodies.Count);

    /// <summary>For tests: how many glowing prolines are drawn here (on all spikes), and how many of the spikes' parts.</summary>
    public int prolinesShown
    {
        get
        {
            int n = 0;
            foreach (var s in m_ShownSpikes)
                foreach (var r in s.prolines)
                    n += r.gameObject.activeInHierarchy ? 1 : 0;
            return n;
        }
    }

    /// <summary>For tests: whether the spike in this slot is drawn here as a postfusion rod alone (S1 gone, S2 refolded).</summary>
    public bool ShownAsRod(int slot) => slot < m_ShownSpikes.Count && m_ShownSpikes[slot].post.gameObject.activeSelf
        && !m_ShownSpikes[slot].s1[0].gameObject.activeSelf && !m_ShownSpikes[slot].s2[0].gameObject.activeSelf;

    /// <summary>For tests: how far up this copy's RBD is drawn here on the spike in this slot (0 down, 1 up).</summary>
    public float ShownUp(int slot, int copy) => slot < m_ShownSpikes.Count ? m_ShownSpikes[slot].up[copy] : -1f;

    /// <summary>For tests: the spike in this slot springs now (on the host, or here not connected).</summary>
    public void SpringNowAt(int slot)
    {
        if (runsHere && slot < m_Spikes.Count && m_Spikes[slot].s.stage == (byte)Stage.Prefusion)
            SpringNow(slot);
    }

    /// <summary>For tests: puts this copy's RBD of the spike in this slot up (on the host, or here not connected).</summary>
    public void PutUp(int slot, int copy)
    {
        if (runsHere && slot < m_Spikes.Count)
        {
            m_Spikes[slot].s.up |= (byte)(1 << copy);
            Share();
        }
    }

    /// <summary>For tests: puts an antibody at a place in the container's frame (metres), turned this way, as a hand holding it would (for half a second).</summary>
    public void PutAt(ushort id, Vector3 position, Quaternion rotation) => Moved(id, position, rotation, Vector3.zero, false);

    /// <summary>For tests: where an antibody would be put to bind this copy's RBD of the spike in this slot (its place and turn when bound).</summary>
    public (Vector3 at, Quaternion turn) BindingPose(int slot, int copy, ushort antibodyId)
    {
        var all = spikes;
        return slot < all.Count ? BoundPose(slot, all.Count, all[slot].id, copy, 1f, 0f, antibodyId) : (Vector3.zero, Quaternion.identity);
    }

    #endregion
}
