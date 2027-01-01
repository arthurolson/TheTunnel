using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The Ribosome assembly movie in a container (chosen in TS Menu > Content > 3D movies, see
/// <see cref="MovieDefinition.RibosomeAssembly"/>): the order in which the small (30S) subunit of the bacterial ribosome
/// puts itself together, as James R. Williamson's lab at Scripps Research measured it.
/// The 16S rRNA is a tube along its backbone, its four domains in four pale colours (the 5' domain, the body; the central
/// domain, the platform; the 3' major domain, the head; and the 3' minor domain). The twenty proteins S2 to S21 are
/// smooth surfaces coloured by their class in the assembly map: red for the primary binders, which bind the rRNA by
/// themselves; amber for the secondary binders, which need a primary one there first; blue for the tertiary ones,
/// which need both. Each carries its name.
/// Before any protein binds, only the body is there (the 5' domain, as slide 4 begins): its pieces float apart, cut into a
/// few pieces moved out and turned, the chain stretched between them, all jostling, and all twenty proteins swim free
/// round it in the container, tumbling. Each of the other three domains fades in, still apart, as the first protein that
/// holds it lands (S20 brings the 3' minor domain, S8 the platform, S7 the head; see DomainComesAt), and closes up as its
/// proteins bind, as the body does.
/// Start runs the assembly by the clock: each protein leaves the swim and lands on the rRNA it touches in the finished
/// subunit at the time its binding rate gives (the Williamson lab's pulse-chase rates, slide 3), never before the proteins
/// it needs, and pulls those pieces in to their places, where they jostle less. The rates span more than a hundredfold, so
/// the clock runs on a log scale, as slide 3's axis does: the five fastest land within seconds of each other, the slowest
/// over a minute later. The Ribosome menu's Step slider shows the same assembly one landing at a time: how many proteins
/// have bound, in the order of their times; paused, or before Start, it moves the assembly back or on to that step and
/// it stays there, and ▶ goes on from there. Speed (⏪ ⏩ on the box) sets how fast the clock runs; Turn (the slider
/// under the box) turns the subunit round to see its other side; the movie menu's check row shows or hides the names.
/// The order is by those times, so it follows the assembly map (no protein comes before those it needs). It is one route
/// among the many in parallel that the lab found. The pieces apart, the order they close in, and the motion are
/// drawings, not structures: which proteins hold which rRNA is from the finished subunit (PDB 7K00).
/// The step, speed and turn are shared from the host, and each headset moves the proteins and the rRNA to them on its
/// own; the random motion, and so where each free protein is swimming, is each headset's own, not shared. It stops when
/// the movie is paused or at absolute zero.
/// Works when not connected too. Log tag [Ribosome].
/// </summary>
public class TunnelRibosome : NetworkBehaviour
{
    /// <summary>The <see cref="MovieDefinition.reaction"/> of this movie.</summary>
    public const string k_Reaction = "30S";

    /// <summary>The 16S rRNA's domains, in the order of their meshes.</summary>
    public static readonly string[] k_DomainNames = { "5' domain", "Central domain", "3' major domain", "3' minor domain" };

    /// <summary>What each domain becomes in the finished subunit.</summary>
    public static readonly string[] k_DomainParts = { "the body", "the platform", "the head", "the long helix down the front" };

    /// <summary>The proteins, in the order of their meshes: S2 to S21 (S1 is left out, as in the assembly map: it binds last, and loosely).</summary>
    public static readonly string[] k_ProteinNames =
        { "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12", "S13", "S14", "S15", "S16", "S17", "S18", "S19", "S20", "S21" };

    /// <summary>The classes of the assembly map.</summary>
    public enum Binder : byte { Primary, Secondary, Tertiary }

    /// <summary>The menu's settings: the step (how many proteins have bound), how fast Start goes through them, and how far the subunit is turned round (degrees).</summary>
    public enum Setting : byte { Step, Speed, Turn }

    /// <summary>How fast Start's clock runs (%; at 50, the whole assembly in about 75 seconds), and the turn's range (degrees).</summary>
    public const int k_DefaultSpeed = 50, k_MinSpeed = 10, k_MaxSpeed = 100, k_MinTurn = -180, k_MaxTurn = 180;

    /// <summary>At the default speed: when the first protein lands after Start, and when the last one does (seconds).</summary>
    public const float k_FirstSeconds = 3f, k_LastSeconds = 75f;

    /// <summary>The least time between two landings at the default speed (seconds), so that proteins as fast as each other land one by one.</summary>
    public const float k_LeastGap = 0.9f;

    /// <summary>The scale the containers are built with (see RibosomeBuilder): 0.0016 of the box's side per ångström, 0.72 mm per Å in a 45 cm box (the 30S is 17 cm tall), leaving room round it for the proteins to swim.</summary>
    public const float k_ScalePerSide = 0.0016f;

    /// <summary>One protein of the assembly map: its class, the proteins it needs bound first (the map's arrows), and how fast it binds (its kinetic group from the pulse-chase measurements: 1 the fastest).</summary>
    public readonly struct Protein
    {
        public readonly string name;
        public readonly Binder binder;
        public readonly string[] needs;
        /// <summary>How fast it binds, a minute, at 40 °C in the test tube (slide 3); 0 where none was measured.</summary>
        public readonly float perMinute;

        public Protein(string name, Binder binder, float perMinute, params string[] needs)
        {
            this.name = name;
            this.binder = binder;
            this.perMinute = perMinute;
            this.needs = needs;
        }
    }

    // The assembly map as the Williamson lab draws it (Sashital et al., eLife 2014, Fig. 1A; see Docs/Ribosome/README.md):
    // class and what each needs bound first; and how fast each binds at 40 °C, a minute, from the lab's pulse-chase
    // measurements (Talkington, Siuzdak & Williamson, Nature 2005, Fig. 2b and 3, read off the figures; the fastest group,
    // 20 or more a minute, at 25), as slide 3 draws them. S2, S7 and S21 have no rate (0): see BindMinutes.
    static readonly Protein[] k_Map =
    {
        new("S4", Binder.Primary, 25f),
        new("S17", Binder.Primary, 25f),
        new("S20", Binder.Primary, 25f),
        new("S8", Binder.Primary, 25f),
        new("S15", Binder.Primary, 9.5f),
        new("S7", Binder.Primary, 0f),
        new("S16", Binder.Secondary, 25f, "S4", "S20"),
        new("S6", Binder.Secondary, 11f, "S15"),
        new("S18", Binder.Secondary, 9f, "S15"),
        new("S9", Binder.Secondary, 1.5f, "S7"),
        new("S19", Binder.Secondary, 1.2f, "S7"),
        new("S13", Binder.Secondary, 0.7f, "S7"),
        new("S5", Binder.Tertiary, 2.2f, "S17", "S16", "S8"),
        new("S11", Binder.Tertiary, 1.3f, "S6", "S18"),
        new("S10", Binder.Tertiary, 1.6f, "S9"),
        new("S12", Binder.Tertiary, 0.2f, "S17", "S16", "S8", "S5"),
        new("S14", Binder.Tertiary, 0.25f, "S9", "S19"),
        new("S3", Binder.Tertiary, 0.4f, "S5", "S10"),
        new("S21", Binder.Tertiary, 0f, "S11", "S5"),
        new("S2", Binder.Tertiary, 0f, "S3"),
    };

    /// <summary>The colour of each class: red, amber, blue.</summary>
    public static readonly Color[] k_BinderColours = { new Color32(226, 72, 58, 255), new Color32(244, 178, 40, 255), new Color32(64, 140, 232, 255) };

    /// <summary>The order the proteins bind in, one a step (names).</summary>
    public static IReadOnlyList<string> order => s_Order ??= MakeOrder();
    static List<string> s_Order;

    /// <summary>How many steps there are (one protein each).</summary>
    public static int steps => k_Map.Length;

    /// <summary>How many proteins of a class there are in the map.</summary>
    public static int Total(Binder binder)
    {
        int n = 0;
        foreach (var p in k_Map)
            if (p.binder == binder)
                n++;
        return n;
    }

    /// <summary>A protein's entry in the map (by name).</summary>
    public static Protein Of(string protein)
    {
        foreach (var p in k_Map)
            if (p.name == protein)
                return p;
        return default;
    }

    /// <summary>
    /// When each protein binds (minutes after mixing, at 40 °C in the test tube): its mean time, one over its rate, but
    /// never before the proteins it needs (just after the last of them). S7, which has no rate, binds just before the first
    /// protein that needs it could; S21 and S2, which have none either, come after all the measured ones, as the lab's
    /// mass spectrometry and cryo-EM find them among the last.
    /// </summary>
    public static float BindMinutes(string protein)
    {
        s_Order ??= MakeOrder();
        return s_Minutes.TryGetValue(protein, out var m) ? m : -1f;
    }
    static Dictionary<string, float> s_Minutes;
    static float[] s_Seconds;

    /// <summary>When the n-th landing (1 to steps) comes after Start at the default speed (seconds): log time, as slide 3's axis.</summary>
    public static float BindSeconds(int n)
    {
        s_Order ??= MakeOrder();
        return n <= 0 ? 0f : s_Seconds[Mathf.Min(n, steps) - 1];
    }

    /// <summary>How long Start waits at a step before the next landing, at the default speed (seconds).</summary>
    public static float StepSeconds(int n) => n >= steps ? 0f : BindSeconds(n + 1) - BindSeconds(n);

    // The order: by binding time, and the clock: those times on a log scale between k_FirstSeconds and k_LastSeconds.
    static List<string> MakeOrder()
    {
        var minutes = new Dictionary<string, float>();
        float Needs(Protein p)
        {
            float latest = 0f;
            foreach (var n in p.needs)
                latest = Mathf.Max(latest, minutes.TryGetValue(n, out var m) ? m : float.PositiveInfinity);
            return latest;
        }
        float slowest = 0f;
        foreach (var p in k_Map)
            if (p.perMinute > 0f)
                slowest = Mathf.Max(slowest, 1f / p.perMinute);
        for (int pass = 0; pass < k_Map.Length && minutes.Count < k_Map.Length; pass++)
            foreach (var p in k_Map)
            {
                float own;
                if (p.perMinute > 0f)
                    own = 1f / p.perMinute;
                else
                {
                    // No rate: just ahead of the first protein that needs it, or else after all the measured ones.
                    own = float.PositiveInfinity;
                    foreach (var q in k_Map)
                        if (q.perMinute > 0f && System.Array.IndexOf(q.needs, p.name) >= 0)
                            own = Mathf.Min(own, 0.95f / q.perMinute);
                    if (float.IsPositiveInfinity(own))
                    {
                        own = slowest * 1.06f;
                        slowest = own;
                    }
                }
                float after = Needs(p);
                if (float.IsPositiveInfinity(after))
                    continue;
                if (!minutes.ContainsKey(p.name))
                    minutes[p.name] = Mathf.Max(own, after * 1.02f);
            }
        if (minutes.Count < k_Map.Length)
            Debug.LogError("[Ribosome] the assembly map has a loop: some proteins can never bind");
        var list = new List<string>();
        foreach (var p in k_Map)
            if (minutes.ContainsKey(p.name))
                list.Add(p.name);
        list.Sort((x, y) =>
        {
            int c = minutes[x].CompareTo(minutes[y]);
            return c != 0 ? c : System.Array.FindIndex(k_Map, q => q.name == x).CompareTo(System.Array.FindIndex(k_Map, q => q.name == y));
        });
        var seconds = new float[list.Count];
        float first = minutes[list[0]], span = Mathf.Log(minutes[list[^1]] / first);
        for (int i = 0; i < list.Count; i++)
        {
            float t = k_FirstSeconds + (k_LastSeconds - k_FirstSeconds) * (span > 0f ? Mathf.Log(minutes[list[i]] / first) / span : 0f);
            seconds[i] = i > 0 ? Mathf.Max(t, seconds[i - 1] + k_LeastGap) : t;
        }
        s_Minutes = minutes;
        s_Seconds = seconds;
        return list;
    }

    // How long the rRNA a protein holds takes to close in once the protein has landed (seconds at the default speed).
    const float k_SettleTime = 1.3f;

    // Random motion (Å): the rRNA's while apart and once held in place; a free protein's swim about its own spot, and a
    // bound one's jostle.
    const float k_WobbleApart = 5f, k_WobbleHeld = 0.6f, k_Swim = 55f, k_WobbleBound = 0.4f;

    // A protein takes this long at the default speed to go from where it swims to its place (seconds).
    const float k_FlyTime = 1.6f;

    // A domain other than the body comes in with the first protein to land that holds this share of its rings, or rides it
    // this much (of its anchors' weight).
    const float k_BringsHold = 0.1f, k_BringsRide = 0.5f;

    // Free proteins swim about spots this far from the middle (Å), clear of the rRNA apart.
    const float k_SwimRadius = 255f;

    // A name's height (as a share of the box's side) and how far it stands off its protein (Å).
    const float k_NameHeight = 0.034f;

    [SerializeField]
    [Tooltip("Metres per ångström, as a share of the container's smallest side (0.0024: 1.08 mm per Å in a 45 cm box, the 30S 25 cm tall).")]
    float m_ScalePerSide = k_ScalePerSide;

    [SerializeField] Material m_Material;
    [SerializeField]
    [Tooltip("The molecules' look, see-through by its tint's alpha: an rRNA domain while it fades in (every protein is drawn solid, free or bound).")]
    Material m_FadeMaterial;

    [SerializeField]
    [Tooltip("The 16S rRNA's four domains (k_DomainNames), folded, as tubes of rings (m_Shapes.sides vertices a ring).")]
    Mesh[] m_Domains = new Mesh[0];
    [SerializeField]
    [Tooltip("The proteins S2 to S21 (k_ProteinNames).")]
    Mesh[] m_Proteins = new Mesh[0];
    [SerializeField] Vector3[] m_DomainMiddles = new Vector3[0];
    [SerializeField] Vector3[] m_ProteinMiddles = new Vector3[0];
    [SerializeField] Vector3[] m_ProteinOutwards = new Vector3[0];
    [SerializeField] Vector3[] m_ProteinLabels = new Vector3[0];
    [SerializeField] float[] m_ProteinReaches = new float[0];
    [SerializeField]
    [Tooltip("The rRNA apart: where each ring sits before its proteins bind, which proteins bring it home, and the rings each protein rides.")]
    TunnelRibosomeShapes m_Shapes;
    [SerializeField]
    [Tooltip("The domain each protein touches most (index into k_DomainNames).")]
    int[] m_ProteinDomains = new int[0];

    readonly NetworkVariable<byte> m_Step = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_Speed = new(k_DefaultSpeed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<short> m_Turn = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly int[] m_LocalSettings = { 0, k_DefaultSpeed, 0 };

    TunnelContainer m_Container;
    TunnelMovie m_Movie;
    float m_Clock;            // the host's time into this step while it plays
    int m_WasStep = -1;       // the step as last seen (for the log)
    float m_LastLog;

    // What is shown: each protein's way in (0 away, 1 landed), how far the rRNA it holds has closed in (0 apart, 1 in
    // place), and each domain's average (0 apart, 1 as in the finished subunit), here.
    readonly float[] m_In = new float[20];
    readonly float[] m_Settle = new float[20];
    readonly float[] m_Fold = new float[4];
    readonly float[] m_DomainIn = new float[4];      // each domain: 0 not there yet, 1 faded in
    int[] m_DomainComes;                              // the step each domain comes in at (0: from the start)
    readonly List<MeshRenderer> m_DomainRenderers = new();
    GameObject m_Root;
    readonly List<Mesh> m_DomainShown = new();      // this movie's own copies of the domain meshes, moved each frame
    Vector3[][] m_DomainFolded, m_DomainNow;        // their vertices in place, and as drawn now
    Vector3[] m_RingCentre, m_RingMove;              // each ring's middle in place, and how far it is drawn from there now (Å)
    float[] m_RingFold;                              // each ring: 0 apart, 1 in place
    float m_Jostle;                                  // the random motion's own clock (stops when paused or at absolute zero)
    float m_RnaReach;                                // how far the rRNA as drawn now reaches from the middle (Å)
    Vector3[] m_SwimSpot;                            // each protein's spot to swim about while free (Å, the subunit's frame)
    readonly List<MeshRenderer> m_ProteinShown = new();
    readonly List<TextMeshPro> m_Names = new();
    MaterialPropertyBlock m_Block;
    float m_ShownTurn;
    int m_PausedAtStep = -1;                         // the step when it was paused (-1 while it isn't)
    bool m_Scrubbed;                                 // Step has been moved since it was paused
    static readonly int k_Tint = Shader.PropertyToID("_Color");

    /// <summary>The movie chosen is this one: the subunit is shown here.</summary>
    public bool active => m_Movie != null && m_Movie.definition.ribosome;

    /// <summary>Whether the proteins' names are shown (the movie menu's check row, shared).</summary>
    public bool namesShown => m_Movie != null && m_Movie.showSites;

    /// <summary>How many proteins have bound: the step, as shared (or here, not connected).</summary>
    public int step => Get(Setting.Step);

    /// <summary>The whole subunit has assembled.</summary>
    public bool complete => step >= steps;

    bool runsHere => !IsSpawned || IsServer;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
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
        m_Step.Value = (byte)m_LocalSettings[0];
        m_Speed.Value = (byte)m_LocalSettings[1];
        m_Turn.Value = (short)m_LocalSettings[2];
    }

    #region Its menu's settings

    /// <summary>One of the menu's settings, as shared (or here, not connected).</summary>
    public int Get(Setting setting) => !IsSpawned ? m_LocalSettings[(int)setting] : setting switch
    {
        Setting.Step => m_Step.Value,
        Setting.Speed => m_Speed.Value,
        _ => m_Turn.Value,
    };

    /// <summary>The lowest and highest a setting can be.</summary>
    public static (int min, int max) Range(Setting setting) => setting switch
    {
        Setting.Step => (0, steps),
        Setting.Speed => (k_MinSpeed, k_MaxSpeed),
        _ => (k_MinTurn, k_MaxTurn),
    };

    /// <summary>Changes one of the menu's settings, for everyone; the subunit follows. A step set by hand while it plays goes on from there.</summary>
    public void Set(Setting setting, int value)
    {
        var (min, max) = Range(setting);
        value = Mathf.Clamp(value, min, max);
        if (IsSpawned && !IsServer)
        {
            SetRpc((byte)setting, (short)value);
            return;
        }
        if (setting == Setting.Step)
            m_Clock = 0f;
        if (Get(setting) == value)
            return;
        m_LocalSettings[(int)setting] = value;
        if (IsSpawned)
        {
            if (setting == Setting.Step)
                m_Step.Value = (byte)value;
            else if (setting == Setting.Speed)
                m_Speed.Value = (byte)value;
            else
                m_Turn.Value = (short)value;
        }
        if (setting != Setting.Turn)
            Debug.Log($"[Ribosome] {name}: {setting} set to {value}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetRpc(byte setting, short value)
    {
        if (setting < m_LocalSettings.Length)
            Set((Setting)setting, value);
    }

    /// <summary>
    /// On the host (or here, not connected), when the movie is chosen: the 16S rRNA apart with its proteins free round it, at the default speed, its front
    /// to the front. A new container has no heat, and nothing moves at absolute zero, so it is warmed to 20 °C.
    /// </summary>
    public void UseDefaults()
    {
        if (!runsHere)
            return;
        Set(Setting.Step, 0);
        Set(Setting.Speed, k_DefaultSpeed);
        Set(Setting.Turn, 0);
        Warm();
    }

    // Brings a container with no heat to room temperature, so the proteins swim and land and Start runs the clock.
    void Warm()
    {
        if (m_Container != null && m_Container.temperature <= 0.01f)
        {
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
            Debug.Log($"[Ribosome] {name}: the container had no heat; warmed to 20 °C");
        }
    }

    /// <summary>
    /// On the host (or here, not connected), at Start and Play again: back to the 16S rRNA apart with every protein
    /// free, and the clock from zero. At Start (goOn), a step set by hand before it, part way through, is kept: it goes
    /// on from there.
    /// </summary>
    public string Begin(bool goOn = false)
    {
        if (!runsHere)
            return "";
        int from = step;
        bool keep = goOn && from > 0 && from < steps;
        if (!keep)
            Set(Setting.Step, 0);
        m_Clock = 0f;
        Warm();
        if (keep)
        {
            Debug.Log($"[Ribosome] {name}: Start goes on from step {from}, where Step was left");
            return $"going on from step {from} of {steps}, where Step was left: each protein after it lands when its binding rate says (slide 3), never before those it needs.";
        }
        return $"the body alone, its rRNA apart, and its {steps} proteins free; each lands when its binding rate says (slide 3), never before those it needs, and brings in the rRNA it holds.";
    }

    #endregion

    #region What the menu says

    /// <summary>The protein that binds at a step (1 to steps), or null.</summary>
    public static string ProteinAt(int n) => n >= 1 && n <= order.Count ? order[n - 1] : null;

    /// <summary>Which domain a protein touches most (index into k_DomainNames), or -1.</summary>
    public int DomainOf(string protein)
    {
        int i = System.Array.IndexOf(k_ProteinNames, protein);
        return i >= 0 && i < m_ProteinDomains.Length ? m_ProteinDomains[i] : -1;
    }

    /// <summary>
    /// The step at which a domain of the 16S rRNA comes in (index into k_DomainNames): 0 for the body (the 5' domain),
    /// there from the start; each other one with the first protein to land that holds a tenth of its rRNA or rides it
    /// mostly (in 7K00), so S20 brings the 3' minor domain, S8 the platform and S7 the head.
    /// </summary>
    public int DomainComesAt(int domain)
    {
        if (domain <= 0 || domain >= k_DomainNames.Length)
            return 0;
        if (m_DomainComes == null && m_Shapes != null && m_Shapes.Fits(m_Domains, k_ProteinNames.Length))
        {
            var come = new int[k_DomainNames.Length];
            int start = 0;
            for (int d = 0; d < come.Length; d++)
            {
                int rings = m_Shapes.domainRings[d];
                var hold = new float[k_ProteinNames.Length];
                var ride = new float[k_ProteinNames.Length];
                for (int r = start; r < start + rings; r++)
                    for (int k = 0; k < 3; k++)
                        if (m_Shapes.held[r * 3 + k] >= 0)
                            hold[m_Shapes.held[r * 3 + k]] += m_Shapes.heldWeights[r * 3 + k];
                for (int p = 0; p < k_ProteinNames.Length; p++)
                    for (int k = 0; k < 6; k++)
                    {
                        int ring = m_Shapes.anchors[p * 6 + k];
                        if (ring >= start && ring < start + rings)
                            ride[p] += m_Shapes.anchorWeights[p * 6 + k];
                    }
                come[d] = d == 0 ? 0 : steps;
                for (int s = 0; d > 0 && s < order.Count; s++)
                {
                    int p = System.Array.IndexOf(k_ProteinNames, order[s]);
                    if (hold[p] >= k_BringsHold * rings || ride[p] >= k_BringsRide)
                    {
                        come[d] = s + 1;
                        break;
                    }
                }
                start += rings;
            }
            m_DomainComes = come;
        }
        return m_DomainComes != null ? m_DomainComes[domain] : 0;
    }

    /// <summary>A class in words: primary, secondary or tertiary.</summary>
    public static string BinderWord(Binder b) => b == Binder.Primary ? "primary" : b == Binder.Secondary ? "secondary" : "tertiary";

    /// <summary>The step as words for the menu: what has just bound, and where.</summary>
    public string status
    {
        get
        {
            int n = step;
            if (n <= 0)
                return $"Step 0 of {steps}: the body alone (the 16S rRNA's 5' domain), its pieces apart, and its {steps} proteins swimming free. The rest of the rRNA comes in with the proteins that hold it.";
            var p = Of(ProteinAt(n));
            int d = DomainOf(p.name);
            string where = d >= 0 ? $" on the {k_DomainNames[d]} ({k_DomainParts[d]})" : "";
            string needs = p.needs.Length == 0 ? "binds the rRNA by itself" : $"needs {string.Join(" and ", p.needs)}";
            string done = n >= steps ? " The 30S subunit is complete." : "";
            string rate = p.perMinute > 0f ? $" About {p.perMinute:0.##} a minute at 40 °C." : " Its rate wasn't measured.";
            string brings = "";
            for (int k = 1; k < k_DomainNames.Length; k++)
                if (DomainComesAt(k) == n)
                    brings += $" It brings in the {k_DomainNames[k]} ({k_DomainParts[k]}).";
            return $"Step {n} of {steps}: {p.name} binds{where}. A {BinderWord(p.binder)} binder: it {needs}.{brings}{rate}{done}";
        }
    }

    /// <summary>The colours, and how many of each class have bound, for the menu.</summary>
    public string note
    {
        get
        {
            var (a, b, c) = bound;
            string Hex(Binder k) => ColorUtility.ToHtmlStringRGB(k_BinderColours[(int)k]);
            return $"<color=#{Hex(Binder.Primary)}>■ primary {a} of {Total(Binder.Primary)}</color>   <color=#{Hex(Binder.Secondary)}>■ secondary {b} of {Total(Binder.Secondary)}</color>   " +
                $"<color=#{Hex(Binder.Tertiary)}>■ tertiary {c} of {Total(Binder.Tertiary)}</color>";
        }
    }

    /// <summary>How many of each class have bound.</summary>
    public (int primary, int secondary, int tertiary) bound
    {
        get
        {
            int a = 0, b = 0, c = 0;
            for (int i = 0; i < Mathf.Min(step, order.Count); i++)
            {
                var k = Of(order[i]).binder;
                if (k == Binder.Primary) a++;
                else if (k == Binder.Secondary) b++;
                else c++;
            }
            return (a, b, c);
        }
    }

    #endregion

    #region Where things are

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

    // How the subunit lies in the container: its front (the side away from the large subunit, where most proteins
    // are) out of the container's front, its head up, turned round by Turn.
    Quaternion ViewTurn(float turn)
    {
        var front = Vector3.forward;
        if (m_Container != null && m_Container.frontFace / 2 != 1)
        {
            front = Vector3.zero;
            front[m_Container.frontFace / 2] = m_Container.frontFace % 2 == 0 ? -1f : 1f;
        }
        return Quaternion.LookRotation(front, Vector3.up) * Quaternion.AngleAxis(turn, Vector3.up);
    }

    // How fast the steps go: 1 at the default speed; stopped at absolute zero.
    float Pace() => m_Container != null && TunnelContainer.Kelvin(m_Container.temperature) < 1f ? 0f : Get(Setting.Speed) / (float)k_DefaultSpeed;

    // A protein's place now (subunit's frame, Å), with how far it has come in (0 free, 1 landed): free, it swims about
    // its own spot, clear of the rRNA; landed, it rides the rRNA it touches (wherever those rings are drawn now); between,
    // it goes from the one to the other.
    Vector3 ProteinPlace(int i, float e)
    {
        var site = m_ProteinMiddles[i];
        for (int k = 0; k < 6; k++)
        {
            int ring = m_Shapes.anchors[i * 6 + k];
            if (ring >= 0)
                site += m_RingMove[ring] * m_Shapes.anchorWeights[i * 6 + k];
        }
        site += Jostle(i * 7.31f, m_Jostle * 0.8f) * k_WobbleBound;
        if (e >= 1f)
            return site;
        var free = m_SwimSpot[i] + Jostle(i * 5.17f + 3f, m_Jostle * 0.3f) * k_Swim;
        float clear = m_RnaReach + m_ProteinReaches[i] * 0.9f;
        if (free.sqrMagnitude < clear * clear)
            free = free.normalized * clear;
        return Vector3.Lerp(free, site, e);
    }

    // Spots for the free proteins to swim about: spread round the subunit, each on the side its own place is.
    void PlaceSwimSpots()
    {
        int n = k_ProteinNames.Length;
        var spots = new List<Vector3>();
        for (int k = 0; k < n; k++)
        {
            float y = 1f - 2f * (k + 0.5f) / n, r = Mathf.Sqrt(1f - y * y), a = k * 2.39996f;
            spots.Add(new Vector3(r * Mathf.Cos(a), y * 0.8f, r * Mathf.Sin(a)).normalized);
        }
        m_SwimSpot = new Vector3[n];
        var taken = new bool[n];
        for (int i = 0; i < n; i++)
        {
            int best = -1;
            for (int k = 0; k < n; k++)
                if (!taken[k] && (best < 0 || Vector3.Dot(spots[k], m_ProteinOutwards[i]) > Vector3.Dot(spots[best], m_ProteinOutwards[i])))
                    best = k;
            taken[best] = true;
            m_SwimSpot[i] = spots[best] * k_SwimRadius;
        }
    }

    // A smooth, made-up push (about unit size) that changes slowly with place and time: the random motion. Things near
    // each other move together, so a helix stays a helix.
    static readonly Vector3[] k_Waves =
    {
        new(0.071f, 0.023f, -0.044f), new(-0.031f, 0.066f, 0.029f), new(0.048f, -0.052f, 0.061f), new(-0.058f, -0.018f, -0.069f),
    };
    static readonly Vector3[] k_Pushes =
    {
        new(0.62f, -0.41f, 0.38f), new(-0.27f, 0.71f, 0.45f), new(0.49f, 0.33f, -0.66f), new(-0.55f, -0.48f, -0.35f),
    };
    static readonly float[] k_Rates = { 1.3f, 1.9f, 2.6f, 1.6f };

    static Vector3 Jostle(Vector3 at, float time)
    {
        var push = Vector3.zero;
        for (int j = 0; j < k_Waves.Length; j++)
        {
            float phase = Vector3.Dot(k_Waves[j], at) + k_Rates[j] * time + j * 1.7f;
            push.x += k_Pushes[j].x * Mathf.Sin(phase);
            push.y += k_Pushes[j].y * Mathf.Sin(phase + 2.1f);
            push.z += k_Pushes[j].z * Mathf.Sin(phase + 4.2f);
        }
        return push * 0.5f;
    }

    static Vector3 Jostle(float seed, float time) => Jostle(new Vector3(seed * 13f, seed * -7f, seed * 5f), time);

    #endregion

    #region Going through the steps

    void Update()
    {
        if (!active)
        {
            HideAll();
            return;
        }
        if (runsHere && m_Movie.state == TunnelMovie.State.Playing && step < steps)
        {
            m_Clock += Mathf.Min(Time.deltaTime, 0.1f) * Pace();
            if (m_Clock >= StepSeconds(step))
            {
                m_Clock = 0f;
                Set(Setting.Step, step + 1);
                if (step >= steps)
                    m_Movie.Announce("The 30S subunit is complete: all twenty proteins in place, the 16S rRNA closed up round them. Play it again from the start (|◄, the top button on the box's right) to watch it once more, or slide Step back.");
            }
        }
        if (step != m_WasStep)
        {
            if (m_WasStep >= 0 && step > 0)
                Debug.Log($"[Ribosome] {name}: {status}");
            m_WasStep = step;
        }
        Show();
    }

    #endregion

    #region Drawing it

    void HideAll()
    {
        if (m_Root != null)
            Destroy(m_Root);
        m_Root = null;
        foreach (var mesh in m_DomainShown)
            if (mesh != null)
                Destroy(mesh);
        m_DomainShown.Clear();
        m_DomainRenderers.Clear();
        m_DomainComes = null;
        m_ProteinShown.Clear();
        m_Names.Clear();
        m_WasStep = -1;
    }

    bool Make()
    {
        if (m_Domains.Length != k_DomainNames.Length || m_Proteins.Length != k_ProteinNames.Length || m_ProteinMiddles.Length != k_ProteinNames.Length
            || m_Shapes == null || !m_Shapes.Fits(m_Domains, k_ProteinNames.Length))
        {
            if (Time.unscaledTime - m_LastLog > 10f)
            {
                m_LastLog = Time.unscaledTime;
                Debug.LogWarning($"[Ribosome] {name}: no meshes (run Tunnel > Movie > Build Ribosome Assembly)");
            }
            return false;
        }
        m_Block ??= new MaterialPropertyBlock();
        m_Root = new GameObject($"{name.Replace("(Clone)", "")} 30S subunit");
        int rings = m_Shapes.apart.Length, sides = m_Shapes.sides, start = 0;
        m_RingCentre = new Vector3[rings];
        m_RingMove = new Vector3[rings];
        m_RingFold = new float[rings];
        m_DomainFolded = new Vector3[m_Domains.Length][];
        m_DomainNow = new Vector3[m_Domains.Length][];
        float farthest = 0f;
        foreach (var apart in m_Shapes.apart)
            farthest = Mathf.Max(farthest, apart.magnitude);
        for (int d = 0; d < m_Domains.Length; d++)
        {
            var go = new GameObject($"16S rRNA {k_DomainNames[d]}");
            go.transform.SetParent(m_Root.transform, false);
            var mesh = Instantiate(m_Domains[d]);
            mesh.name = m_Domains[d].name;
            mesh.MarkDynamic();
            var bounds = m_Domains[d].bounds;
            bounds.Expand(2f * (farthest + k_WobbleApart * 2f));   // apart and jostling, never culled
            mesh.bounds = bounds;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m_Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_DomainRenderers.Add(renderer);
            m_DomainShown.Add(mesh);
            m_DomainFolded[d] = m_Domains[d].vertices;
            m_DomainNow[d] = (Vector3[])m_DomainFolded[d].Clone();
            for (int r = 0; r < m_Shapes.domainRings[d]; r++)
            {
                var middle = Vector3.zero;
                for (int k = 0; k < sides; k++)
                    middle += m_DomainFolded[d][r * sides + k];
                m_RingCentre[start + r] = middle / sides;
            }
            start += m_Shapes.domainRings[d];
            m_Fold[d] = 0f;
            m_DomainIn[d] = DomainComesAt(d) == 0 ? 1f : 0f;
        }
        for (int i = 0; i < m_Proteins.Length; i++)
        {
            var go = new GameObject(k_ProteinNames[i]);
            go.transform.SetParent(m_Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m_Proteins[i];
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m_Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            m_ProteinShown.Add(renderer);
            var label = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshPro>();
            label.transform.SetParent(m_Root.transform, false);
            label.text = k_ProteinNames[i];
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontStyle = FontStyles.Bold;
            label.rectTransform.sizeDelta = new Vector2(3f, 1f);
            label.fontSize = 10f;
            label.color = Color.Lerp(k_BinderColours[(int)Of(k_ProteinNames[i]).binder], Color.white, 0.35f);
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(10, 14, 22, 255);
            label.gameObject.SetActive(false);
            m_Names.Add(label);
            m_In[i] = 0f;
            m_Settle[i] = 0f;
        }
        PlaceSwimSpots();
        return true;
    }

    void Show()
    {
        if (m_Root == null && !Make())
            return;
        int n = step;
        // Paused, everything holds still; but Step moved while paused (by anyone) takes the proteins there, back or on,
        // and they stay until play goes on from there. Seen from the shared step, so the same on every headset.
        bool paused = m_Movie != null && m_Movie.state == TunnelMovie.State.Paused;
        if (!paused)
        {
            m_PausedAtStep = -1;
            m_Scrubbed = false;
        }
        else if (m_PausedAtStep < 0)
            m_PausedAtStep = n;
        else if (n != m_PausedAtStep)
            m_Scrubbed = true;
        float real = Mathf.Min(Time.deltaTime, 0.1f);
        float dt = paused && !m_Scrubbed ? 0f : real;   // proteins landing and leaving, the rRNA closing and opening
        float jostled = paused ? 0f : real;            // the random motion stays still while paused
        float pace = Mathf.Max(0.2f, Pace());
        // Each protein comes in toward whether it has bound at this step, and once it has landed the rRNA it holds closes
        // in; going back, the rRNA opens first and then the protein leaves.
        var list = order;
        float all = 0f;
        for (int i = 0; i < k_ProteinNames.Length; i++)
        {
            int rank = -1;
            for (int k = 0; k < list.Count; k++)
                if (list[k] == k_ProteinNames[i])
                    rank = k;
            bool bound = rank >= 0 && rank < n;
            if (bound)
            {
                m_In[i] = Mathf.MoveTowards(m_In[i], 1f, dt * pace / k_FlyTime);
                if (m_In[i] >= 1f)
                    m_Settle[i] = Mathf.MoveTowards(m_Settle[i], 1f, dt * pace / k_SettleTime);
            }
            else if (m_Settle[i] > 0f)
                m_Settle[i] = Mathf.MoveTowards(m_Settle[i], 0f, dt * pace / k_SettleTime);
            else
                m_In[i] = Mathf.MoveTowards(m_In[i], 0f, dt * pace / k_FlyTime);
            all += Mathf.SmoothStep(0f, 1f, m_Settle[i]);
        }
        all /= k_ProteinNames.Length;
        m_Jostle += jostled * Pace();

        // The body is there from the start; each other domain fades in, still apart, as the protein that brings it flies
        // in to land (and out again if Step goes back before it).
        for (int d = 0; d < m_DomainRenderers.Count; d++)
        {
            m_DomainIn[d] = Mathf.MoveTowards(m_DomainIn[d], n >= DomainComesAt(d) ? 1f : 0f, dt * pace / k_FlyTime);
            var renderer = m_DomainRenderers[d];
            renderer.enabled = m_DomainIn[d] > 0f;
            bool solid = m_DomainIn[d] >= 1f || m_FadeMaterial == null;
            renderer.sharedMaterial = solid ? m_Material : m_FadeMaterial;
            m_Block.Clear();
            if (!solid)
            {
                Color tint = m_Material != null && m_Material.HasProperty(k_Tint) ? m_Material.GetColor(k_Tint) : Color.white;
                tint.a = Mathf.SmoothStep(0f, 1f, m_DomainIn[d]);
                m_Block.SetColor(k_Tint, tint);
            }
            renderer.SetPropertyBlock(m_Block);
        }

        // Each ring of the rRNA: as far in as the proteins that hold it have closed it (what no protein holds follows the
        // whole), drawn that far from its place, and jostled, less the further in it is.
        int sides = m_Shapes.sides, ring = 0;
        float farthest = 0f;
        for (int d = 0; d < m_DomainShown.Count; d++)
        {
            float sum = 0f;
            int count = m_Shapes.domainRings[d];
            var folded = m_DomainFolded[d];
            var now = m_DomainNow[d];
            for (int r = 0; r < count; r++, ring++)
            {
                float held = 0f, fold = 0f;
                for (int k = 0; k < 3; k++)
                {
                    int p = m_Shapes.held[ring * 3 + k];
                    if (p < 0)
                        continue;
                    float w = m_Shapes.heldWeights[ring * 3 + k];
                    held += w;
                    fold += w * Mathf.SmoothStep(0f, 1f, m_Settle[p]);
                }
                fold += Mathf.Max(0f, 1f - held) * all;
                m_RingFold[ring] = fold;
                sum += fold;
                var apart = m_Shapes.apart[ring] * (1f - fold);
                var move = apart + Jostle(m_RingCentre[ring] + apart, m_Jostle) * Mathf.Lerp(k_WobbleApart, k_WobbleHeld, fold);
                m_RingMove[ring] = move;
                farthest = Mathf.Max(farthest, (m_RingCentre[ring] + move).sqrMagnitude);
                int v0 = r * sides;
                for (int k = 0; k < sides; k++)
                    now[v0 + k] = folded[v0 + k] + move;
            }
            m_Fold[d] = count > 0 ? sum / count : 1f;
            m_DomainShown[d].SetVertices(now);
        }
        m_RnaReach = Mathf.Sqrt(farthest) + 4.2f;   // and the tube's radius

        var t = m_Container != null ? m_Container.transform : transform;
        float scale = Scale();
        m_ShownTurn = Mathf.MoveTowardsAngle(m_ShownTurn, Get(Setting.Turn), 240f * Time.deltaTime);
        var turn = t.rotation * ViewTurn(m_ShownTurn);
        m_Root.transform.SetPositionAndRotation(t.position, turn);
        m_Root.transform.localScale = Vector3.one * scale;
        var half = HalfExtents();
        var head = Camera.main != null ? Camera.main.transform : null;
        bool names = namesShown;
        string newest = ProteinAt(n);
        for (int i = 0; i < m_ProteinShown.Count; i++)
        {
            var renderer = m_ProteinShown[i];
            var label = m_Names[i];
            float e = Mathf.SmoothStep(0f, 1f, m_In[i]);
            renderer.enabled = true;
            // Free, swimming and tumbling (kept inside the container); landing; bound. Every one solid and named.
            var place = ProteinPlace(i, e);
            var world = m_Root.transform.TransformPoint(place);
            var local = Quaternion.Inverse(t.rotation) * (world - t.position);
            float reach = m_ProteinReaches[i] * scale;
            var inside = sphere ? Vector3.ClampMagnitude(local, Mathf.Max(0.01f, half.x - reach))
                : Vector3.Max(Vector3.Min(local, half - Vector3.one * reach), -(half - Vector3.one * reach));
            renderer.transform.position = t.position + t.rotation * inside;
            var freeTurn = Quaternion.Euler(Jostle(i * 3.7f + 11f, m_Jostle * 0.25f) * 200f);
            var boundTurn = Quaternion.Euler(Jostle(i * 3.7f + 11f, m_Jostle * 0.9f) * 3f);
            renderer.transform.localRotation = Quaternion.Slerp(freeTurn, boundTurn, e);
            renderer.sharedMaterial = m_Material;
            var colour = k_BinderColours[(int)Of(k_ProteinNames[i]).binder];
            m_Block.Clear();
            Color tint = colour.linear / Mathf.GammaToLinearSpace(236f / 255f);
            tint.a = 1f;
            m_Block.SetColor(k_Tint, tint);
            renderer.SetPropertyBlock(m_Block);
            // Its name, just outside it, turned to whoever looks; the newest a little larger.
            bool named = names;
            if (label.gameObject.activeSelf != named)
                label.gameObject.SetActive(named);
            if (!named)
                continue;
            var at = renderer.transform.position + m_Root.transform.rotation * ((m_ProteinLabels[i] - m_ProteinMiddles[i]) * scale);
            label.transform.position = at;
            if (head != null)
                label.transform.rotation = Quaternion.LookRotation(at - head.position, Vector3.up);
            float height = k_NameHeight * Side() * (k_ProteinNames[i] == newest ? 1.35f : 1f);
            label.transform.localScale = Vector3.one * (height / scale);
        }
        if (Time.unscaledTime - m_LastLog > 30f && runsHere && m_Movie.state == TunnelMovie.State.Playing)
        {
            m_LastLog = Time.unscaledTime;
            Debug.Log($"[Ribosome] {name}: step {n} of {steps}");
        }
    }

    #endregion

    #region For the Editor tests

    /// <summary>How far each protein has come in here (0 swimming free, 1 landed), by name.</summary>
    public float ShownIn(string protein)
    {
        int i = System.Array.IndexOf(k_ProteinNames, protein);
        return i >= 0 ? m_In[i] : -1f;
    }

    /// <summary>How far the rRNA a protein holds has closed in here (0 apart, 1 in place), by name.</summary>
    public float ShownHeld(string protein)
    {
        int i = System.Array.IndexOf(k_ProteinNames, protein);
        return i >= 0 ? m_Settle[i] : -1f;
    }

    /// <summary>How far in each domain's rRNA is shown here, on average over its rings (0 apart, 1 as in the finished subunit).</summary>
    public float ShownFold(int domain) => domain >= 0 && domain < m_Fold.Length ? m_Fold[domain] : -1f;

    /// <summary>How far each domain of the rRNA has faded in here (0 not there, 1 there), and whether it is drawn at all.</summary>
    public (float shown, bool drawn) ShownDomain(int domain) => domain >= 0 && domain < m_DomainRenderers.Count && m_DomainRenderers[domain] != null
        ? (m_DomainIn[domain], m_DomainRenderers[domain].enabled) : (-1f, false);

    /// <summary>How many proteins are drawn here now, and how many names.</summary>
    public (int proteins, int names) shownCount
    {
        get
        {
            int p = 0, l = 0;
            foreach (var r in m_ProteinShown)
                if (r != null && r.enabled)
                    p++;
            foreach (var t in m_Names)
                if (t != null && t.gameObject.activeSelf)
                    l++;
            return (p, l);
        }
    }

    /// <summary>How many proteins have landed on the rRNA here now (the rest swim free).</summary>
    public int shownBound
    {
        get
        {
            int n = 0;
            foreach (var v in m_In)
                if (v >= 1f)
                    n++;
            return m_ProteinShown.Count > 0 ? n : 0;
        }
    }

    /// <summary>The drawn subunit (null when not shown).</summary>
    public GameObject shown => m_Root;

    /// <summary>A protein as drawn (null when not shown).</summary>
    public Renderer ShownProtein(string protein)
    {
        int i = System.Array.IndexOf(k_ProteinNames, protein);
        return i >= 0 && i < m_ProteinShown.Count ? m_ProteinShown[i] : null;
    }

    #endregion
}
