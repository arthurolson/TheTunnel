using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A poliovirus capsid pentamer's magnets, for the Poliovirus assembly movie (see <see cref="PentamerAssembly"/>):
/// each of its 5 rim walls holds two magnetic charges by its two holes, shown as pegs (cylinders) standing straight out
/// of the wall, red "+" by the hole nearer the wall's middle and blue "−" by the one nearer its corner. Where two
/// pentamers meet in the intact capsid each "+" sits on the other's "−", so they hold together; one turned over puts
/// "+" on "+" and "−" on "−", and is pushed away. (The model's holes themselves land 15 Å apart there, so each charge
/// sits about 7.5 Å from its hole, at matching places either side of the middle of the edge, as the inch model's pegs
/// do.) A peg's thickness is the movie menu's Charge size slider and its length the assembly menu's Charge length
/// slider: the magnets pull from the nearest points of two pegs, so longer pegs reach farther. Outside a container
/// playing the movie they are shown at their usual size.
/// It also knows where the pentamer's neighbours sit in the intact capsid (see <see cref="NeighbourPose"/>), which the
/// movie uses to tell when two pentamers have come together the right way round.
/// Set up by Tunnel > Movie > Build Pentamer Assembly from the model's holes (Polio pentamer charges.json). The HK97
/// assembly movie's pentamers (a penton and its five hexons, Tunnel > Movie > Build HK97 Assembly) use it too: their
/// sides follow the hexons' zigzag, so each side's charges sit on the hexon edge the capsid's 2-fold axis crosses, and
/// each side keeps that 2-fold axis.
/// The Chiral separation movie's pentamers (Tunnel > Movie > Build Chiral Separation) are poliovirus pentamers in two
/// colours, one of them with its magnets reversed (<see cref="reversed"/>): its "+" sits where the usual one has its "−"
/// and the other way round, so two of a kind still hold together but a pentamer meeting one of the other kind finds
/// "+" on "+" and "−" on "−" and is pushed away.
/// </summary>
public class PentamerCharges : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Each charge's place in the pentamer (its own coordinates): in its wall, beside its hole's mouth, where it meets its partner in the intact capsid.")]
    Vector3[] m_Positions = new Vector3[0];

    [SerializeField]
    [Tooltip("+1 or -1 for each charge.")]
    int[] m_Signs = new int[0];

    [SerializeField]
    [Tooltip("Which rim wall (0 to 4) each charge is in.")]
    int[] m_Walls = new int[0];

    [SerializeField]
    [Tooltip("Each rim wall's outward normal (its own coordinates).")]
    Vector3[] m_WallNormals = new Vector3[0];

    [SerializeField]
    [Tooltip("The intact capsid's centre (its own coordinates).")]
    Vector3 m_CapsidCentre;

    [SerializeField]
    [Tooltip("The pentamer's 5-fold axis, out of the capsid (its own coordinates).")]
    Vector3 m_Axis = Vector3.up;

    [SerializeField]
    [Tooltip("How wide the pentamer is across (ångströms at true size).")]
    float m_WidthAngstroms = 178f;

    [SerializeField]
    [Tooltip("The peg each charge is shown as: a cylinder 1 across and 1 long, from its base at the origin up the y axis.")]
    Mesh m_PegMesh;

    [SerializeField]
    Material m_PlusMaterial;

    [SerializeField]
    Material m_MinusMaterial;

    [SerializeField]
    [Tooltip("Which pentamer it is: 0 the plain one, 1 to 10 the capped ones (each with its own pattern of tubes).")]
    int m_Kind;

    [SerializeField]
    [Tooltip("For pieces whose sides are not flat walls (HK97's): the capsid's 2-fold axis through the middle of each side (its own coordinates), which turns it onto its neighbour there. Empty: the 2-fold lies in the wall's plane (the poliovirus pentamer).")]
    Vector3[] m_TwoFolds = new Vector3[0];

    [SerializeField]
    [Tooltip("Which assembly movie's piece it is: the molecule its movie assembles (empty: Polio pentamer).")]
    string m_Family = "";

    [SerializeField]
    [Tooltip("Whether its magnets are reversed (the Chiral separation movie's second kind): each + where the usual pentamer has a −, and each − where it has a +.")]
    bool m_Reversed;

    /// <summary>Meters per ångström in the pentamer's own units (at ×1 a 167 Å capsid is 20 cm, as in The Tunnel).</summary>
    public const float k_UnitsPerAngstrom = MoleculeToyGeometry.k_UnitsPerAngstrom;

    /// <summary>The pegs' thickness as a fraction of the pentamer's width (the movie menu's Charge size), at first.</summary>
    public const float k_DefaultChargeSize = 0.2f;

    /// <summary>The pegs' length as a fraction of the pentamer's width (the assembly menu's Charge length), at first.</summary>
    public const float k_DefaultChargeLength = 0.1f;

    /// <summary>Every pentamer in the scene.</summary>
    public static readonly List<PentamerCharges> all = new();

    readonly List<Transform> m_Pegs = new();
    float m_ShownSize = -1f, m_ShownLength = -1f;
    bool m_Shown = true;
    PentamerAssembly m_SizedBy;
    float m_SizedAt = -10f;
    float m_WantedSize = k_DefaultChargeSize;
    float m_WantedLength = k_DefaultChargeLength;
    bool m_WantShown = true;
    Vector3 m_LastPosition;
    Quaternion m_LastRotation;
    bool m_HaveLast;
    // (Worked out when first asked for; not kept, as the Editor's script reload would leave it an empty array.)
    [System.NonSerialized] Pose[] m_Neighbours;

    NetworkObject m_NetworkObject;
    MoleculeGravity m_Physics;
    Rigidbody m_Body;

    public int count => m_Positions.Length;
    public Vector3 Position(int i) => m_Positions[i];
    /// <summary>Charge i's sign, +1 or -1 (reversed for a pentamer whose magnets are reversed).</summary>
    public int Sign(int i) => m_Reversed ? -m_Signs[i] : m_Signs[i];

    /// <summary>
    /// Whether its magnets are reversed (the Chiral separation movie's second kind): it holds to pentamers of its own
    /// kind and is pushed away by the others.
    /// </summary>
    public bool reversed => m_Reversed;
    public int Wall(int i) => m_Walls[i];
    public Vector3 WallNormal(int wall) => m_WallNormals[wall];
    public Vector3 capsidCentre => m_CapsidCentre;
    public Vector3 axis => m_Axis;
    public float widthAngstroms => m_WidthAngstroms;

    /// <summary>Which pentamer it is: 0 the plain one, 1 to 10 the capped ones.</summary>
    public int kind => m_Kind;

    /// <summary>Which assembly movie's piece it is: the molecule its movie assembles (Polio pentamer, HK97 pentamer).</summary>
    public string family => string.IsNullOrEmpty(m_Family) ? PentamerAssembly.k_Molecule : m_Family;
    public MoleculeGravity physics => m_Physics;
    public Rigidbody body => m_Body;

    /// <summary>Meters in the headset per ångström at its current size.</summary>
    public float metersPerAngstrom => Mathf.Abs(transform.lossyScale.x) * k_UnitsPerAngstrom;

    /// <summary>How wide it is in the headset (meters).</summary>
    public float width => m_WidthAngstroms * metersPerAngstrom;

    /// <summary>
    /// Stays the same for its life and is the same on every headset in a session (its network id), or, not connected,
    /// one of its own: how the movie's edges name it.
    /// </summary>
    public ulong key => m_NetworkObject != null && m_NetworkObject.IsSpawned ? m_NetworkObject.NetworkObjectId : (1UL << 40) | m_LocalKey;

    static uint s_NextLocalKey;
    uint m_LocalKey;

    /// <summary>Its velocity, measured from how it moved last physics step.</summary>
    public Vector3 velocity { get; private set; }

    /// <summary>Its spin, measured likewise (radians per second).</summary>
    public Vector3 spin { get; private set; }

    /// <summary>A pentamer by its <see cref="key"/>, or null.</summary>
    public static PentamerCharges Find(ulong key)
    {
        foreach (var p in all)
            if (p != null && p.key == key)
                return p;
        return null;
    }

    void Awake()
    {
        m_LocalKey = ++s_NextLocalKey;
        TryGetComponent(out m_Physics);
        TryGetComponent(out m_NetworkObject);
        TryGetComponent(out m_Body);
        MakePegs();
    }

    void OnEnable() => all.Add(this);

    void OnDisable() => all.Remove(this);

    void MakePegs()
    {
        if (m_PegMesh == null || m_Pegs.Count > 0)
            return;
        var holder = new GameObject("Charges").transform;
        holder.SetParent(transform, false);
        for (int i = 0; i < m_Positions.Length; i++)
        {
            var peg = new GameObject(Sign(i) > 0 ? $"+ {i}" : $"- {i}", typeof(MeshFilter), typeof(MeshRenderer));
            peg.layer = gameObject.layer;
            peg.transform.SetParent(holder, false);
            peg.transform.SetLocalPositionAndRotation(m_Positions[i], Quaternion.FromToRotation(Vector3.up, Normal(i)));
            peg.GetComponent<MeshFilter>().sharedMesh = m_PegMesh;
            var renderer = peg.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Sign(i) > 0 ? m_PlusMaterial : m_MinusMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Pegs.Add(peg.transform);
        }
        ShowPegs(k_DefaultChargeSize, k_DefaultChargeLength, true);
    }

    /// <summary>
    /// Sets the pegs' thickness and length (fractions of its width) and whether they show, for this physics step: a
    /// container playing the movie calls it every step for the pentamers in it; without that they go back to their usual look.
    /// </summary>
    public void Present(PentamerAssembly by, float size, float length, bool shown)
    {
        m_SizedBy = by;
        m_SizedAt = Time.time;
        m_WantedSize = size;
        m_WantedLength = length;
        m_WantShown = shown;
    }

    void Update()
    {
        bool claimed = m_SizedBy != null && Time.time - m_SizedAt < 0.5f;
        ShowPegs(claimed ? m_WantedSize : k_DefaultChargeSize, claimed ? m_WantedLength : k_DefaultChargeLength, claimed ? m_WantShown : true);
        // Out of the movie, it weighs and moves as any molecule does.
        if (!claimed && m_Physics != null && (m_Physics.densityFactor != 1f || m_Physics.roomSpeedOverride != 0f || m_Physics.motionTimeScale != 1f))
        {
            m_Physics.densityFactor = 1f;
            m_Physics.roomSpeedOverride = 0f;
            m_Physics.motionTimeScale = 1f;
        }
    }

    void ShowPegs(float size, float length, bool shown)
    {
        if (shown != m_Shown)
        {
            m_Shown = shown;
            foreach (var s in m_Pegs)
                if (s != null)
                    s.gameObject.SetActive(shown);
        }
        if (Mathf.Approximately(size, m_ShownSize) && Mathf.Approximately(length, m_ShownLength))
            return;
        m_ShownSize = size;
        m_ShownLength = length;
        // In its own units: its width in ångströms times the toy's units per ångström.
        float unit = m_WidthAngstroms * k_UnitsPerAngstrom;
        var scale = new Vector3(size * unit, length * unit, size * unit);
        foreach (var s in m_Pegs)
            if (s != null)
                s.localScale = scale;
    }

    /// <summary>Which way charge i's peg stands out of its wall (its own coordinates, length 1).</summary>
    public Vector3 Normal(int i) => m_WallNormals[m_Walls[i]].normalized;

    /// <summary>Which way charge i's peg stands out of its wall in the headset now (length 1).</summary>
    public Vector3 WorldNormal(int i) => transform.rotation * Normal(i);

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        var position = transform.position;
        var rotation = transform.rotation;
        if (m_HaveLast && dt > 0f)
        {
            velocity = (position - m_LastPosition) / dt;
            (rotation * Quaternion.Inverse(m_LastRotation)).ToAngleAxis(out float angle, out Vector3 around);
            if (angle > 180f)
                angle -= 360f;
            spin = float.IsFinite(around.x) ? around * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
        }
        m_LastPosition = position;
        m_LastRotation = rotation;
        m_HaveLast = true;
    }

    /// <summary>
    /// Its middle on its 5-fold axis (its own coordinates): the same whichever way round it is turned about the axis,
    /// unlike its origin (the middle of its bounding box, a few ångströms off the axis).
    /// </summary>
    public Vector3 centre => m_CapsidCentre + m_Axis * Vector3.Dot(-m_CapsidCentre, m_Axis);

    /// <summary>Its middle in the headset now.</summary>
    public Vector3 worldCentre => transform.TransformPoint(centre);

    /// <summary>How far apart two neighbours' middles are in the intact capsid (its own units).</summary>
    public float neighbourDistance
    {
        get
        {
            var g = NeighbourPose(0, 0);
            return (g.position + g.rotation * centre - centre).magnitude;
        }
    }

    /// <summary>A charge's place in the headset now.</summary>
    public Vector3 WorldPosition(int i) => transform.TransformPoint(m_Positions[i]);

    /// <summary>
    /// Where a neighbour sits in the intact capsid, in this pentamer's own frame (position in its own units, and
    /// turn): the one across rim wall <paramref name="wall"/>, turned by <paramref name="turn"/> fifths of a circle
    /// about its own axis (any of the five, the pentamer being five-fold). The neighbour is this pentamer turned half a
    /// circle about the capsid's 2-fold axis through the middle of the shared edge, which lies in the wall's plane
    /// (through the capsid's centre, toward the pentamer's axis).
    /// </summary>
    public Pose NeighbourPose(int wall, int turn)
    {
        if (m_Neighbours == null || m_Neighbours.Length != 25)
        {
            m_Neighbours = new Pose[25];
            for (int w = 0; w < 5; w++)
            {
                var n = m_WallNormals[w].normalized;
                var twoFold = m_TwoFolds != null && m_TwoFolds.Length == m_WallNormals.Length
                    ? m_TwoFolds[w].normalized : Vector3.ProjectOnPlane(m_Axis, n).normalized;
                var half = Quaternion.AngleAxis(180f, twoFold);
                for (int k = 0; k < 5; k++)
                {
                    var r = half * Quaternion.AngleAxis(72f * k, m_Axis);
                    // x -> C + R (x - C): its own origin goes to C - R C.
                    m_Neighbours[w * 5 + k] = new Pose(m_CapsidCentre - r * m_CapsidCentre, r);
                }
            }
        }
        return m_Neighbours[wall * 5 + turn];
    }

    /// <summary>The pose of index (wall * 5 + turn), see <see cref="NeighbourPose(int, int)"/>.</summary>
    public Pose NeighbourPose(int index) => NeighbourPose(index / 5, index % 5);

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Pentamer Assembly.</summary>
    public void Configure(Vector3[] positions, int[] signs, int[] walls, Vector3[] wallNormals, Vector3 capsidCentre, Vector3 axis,
        float widthAngstroms, Mesh peg, Material plus, Material minus)
    {
        m_Positions = positions;
        m_Signs = signs;
        m_Walls = walls;
        m_WallNormals = wallNormals;
        m_CapsidCentre = capsidCentre;
        m_Axis = axis.normalized;
        m_WidthAngstroms = widthAngstroms;
        m_PegMesh = peg;
        m_PlusMaterial = plus;
        m_MinusMaterial = minus;
        m_Neighbours = null;
    }

    /// <summary>Set by Tunnel > Movie > Build Pentamer Assembly.</summary>
    public void SetKind(int kind) => m_Kind = kind;

    /// <summary>Set by Tunnel > Movie > Build Chiral Separation: its movie, and whether its magnets are reversed.</summary>
    public void SetChiral(string family, bool reversed)
    {
        m_Family = family;
        m_Reversed = reversed;
    }

    /// <summary>Set by Tunnel > Movie > Build HK97 Assembly: its movie, and its sides' 2-fold axes.</summary>
    public void SetSides(string family, Vector3[] twoFolds)
    {
        m_Family = family;
        m_TwoFolds = twoFolds;
        m_Neighbours = null;
    }
#endif
}
