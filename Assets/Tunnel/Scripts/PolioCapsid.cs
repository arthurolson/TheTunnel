using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Which pentamer sits in each of the capsid's 12 places, and turned which of its 5 ways: kinds 0 (plain) to 10
/// (capped), four bits a place, and turns 0 to 4, four bits a place. Shared with everyone in a session, so every
/// headset builds the same capsid.
/// </summary>
public struct CapsidLayout : INetworkSerializeByMemcpy, IEquatable<CapsidLayout>
{
    public ulong kinds;
    public ulong turns;
    public byte count;

    public int Kind(int place) => (int)((kinds >> (4 * place)) & 0xF);

    public int Turn(int place) => (int)((turns >> (4 * place)) & 0xF);

    public void Set(int place, int kind, int turn)
    {
        kinds = (kinds & ~(0xFUL << (4 * place))) | ((ulong)(kind & 0xF) << (4 * place));
        turns = (turns & ~(0xFUL << (4 * place))) | ((ulong)(turn & 0xF) << (4 * place));
        count = (byte)Mathf.Max(count, place + 1);
    }

    public bool Equals(CapsidLayout other) => kinds == other.kinds && turns == other.turns && count == other.count;

    public override bool Equals(object obj) => obj is CapsidLayout other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(kinds, turns, count);
}

/// <summary>
/// The patterns of the tubes of the pentamer in each of the capsid's 12 places (HK97's capped pentamers, see
/// <see cref="CapsomerTubes"/>; all <see cref="CapsomerTubes.k_None"/> for pentamers without chosen tubes). Shared
/// with everyone in a session, so every headset draws the same loops.
/// </summary>
public struct CapsidTubes : INetworkSerializeByMemcpy, IEquatable<CapsidTubes>
{
    public ulong p0, p1, p2, p3, p4, p5, p6, p7, p8, p9, p10, p11;

    public ulong Get(int place) => place switch
    {
        0 => p0, 1 => p1, 2 => p2, 3 => p3, 4 => p4, 5 => p5, 6 => p6, 7 => p7, 8 => p8, 9 => p9, 10 => p10, 11 => p11, _ => CapsomerTubes.k_None,
    };

    public void Set(int place, ulong value)
    {
        switch (place)
        {
            case 0: p0 = value; break;
            case 1: p1 = value; break;
            case 2: p2 = value; break;
            case 3: p3 = value; break;
            case 4: p4 = value; break;
            case 5: p5 = value; break;
            case 6: p6 = value; break;
            case 7: p7 = value; break;
            case 8: p8 = value; break;
            case 9: p9 = value; break;
            case 10: p10 = value; break;
            case 11: p11 = value; break;
        }
    }

    public bool Equals(CapsidTubes o) => p0 == o.p0 && p1 == o.p1 && p2 == o.p2 && p3 == o.p3 && p4 == o.p4 && p5 == o.p5
        && p6 == o.p6 && p7 == o.p7 && p8 == o.p8 && p9 == o.p9 && p10 == o.p10 && p11 == o.p11;

    public override bool Equals(object obj) => obj is CapsidTubes other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(p0, p1, p2, p3, p11);
}

/// <summary>
/// When and how a capsid was assembled, set by the host as it freezes and shared with everyone: how long the movie had
/// played (seconds of movie time), when (UTC, seconds since 1970), and how many frozen capsids were in the container
/// then, counting this one. For a capsid laid out at random in an array instead (see <see cref="PolioCapsid.MakeRandom"/>),
/// which one it is of how many (both 0 for an assembled one).
/// </summary>
public struct CapsidRecord : INetworkSerializeByMemcpy, IEquatable<CapsidRecord>
{
    public float assemblySeconds;
    public long assembledAtUtc;
    public byte inContainer;
    public byte arrayIndex, arrayCount;

    public DateTime assembledAt => DateTimeOffset.FromUnixTimeSeconds(assembledAtUtc).LocalDateTime;

    /// <summary>Whether it was laid out at random in an array, not assembled.</summary>
    public bool inArray => arrayCount > 0;

    public bool Equals(CapsidRecord other) => assemblySeconds == other.assemblySeconds && assembledAtUtc == other.assembledAtUtc && inContainer == other.inContainer
        && arrayIndex == other.arrayIndex && arrayCount == other.arrayCount;

    public override bool Equals(object obj) => obj is CapsidRecord other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(assemblySeconds, assembledAtUtc, inContainer, arrayIndex, arrayCount);
}

/// <summary>
/// A closed poliovirus capsid frozen into one molecule: when the Poliovirus assembly movie's 12 pentamers close into the
/// capsid (see <see cref="PentamerAssembly"/>), the host takes them away and makes this in their place, each pentamer
/// put exactly where it sits in the intact capsid, so they touch along every edge and their tubes meet. It is taken,
/// carried and scaled with two hands like the Tunnel's other molecules (it has their components), and it collides as a
/// sphere the capsid's size. Taken out of the container it stays in the tunnel; left in, Play again or Original /
/// Capped takes it away.
/// Capped pentamers' tubes join into closed loops across the capsid, each going one way (+ to −): it counts them, gives
/// each its own colour, and runs a pulse along each the way it goes (see <see cref="PentamerTubes"/>).
/// Which pentamer is in each place (and turned which way) is shared with everyone; each headset draws the capsid from
/// the pentamers' own meshes. Works when not connected too. Made by Tunnel > Movie > Build Pentamer Assembly.
/// Double-clicking the trigger while holding it opens a small panel beside it, for everyone (another double click
/// closes it): how long it took to assemble, when, and how many capsids were in the container then; for a capsid of
/// capped pentamers also how many loops its tubes make and the longest. With hands instead of controllers, hold it in
/// one hand and pinch twice with the other (thumb to index finger) to do the same.
/// The HK97 assembly movie's capsid is one too (Toy_HK97 capsid_Networked, made by Tunnel > Movie > Build HK97
/// Assembly): its pieces are HK97 pentamers (a penton and its five hexons each), and for capped ones each piece's
/// tubes are drawn from the pattern it had (see <see cref="CapsomerTubes"/>), shared with everyone.
/// A capped poliovirus capsid can also be made straight from a random layout, with no assembly (see
/// <see cref="MakeRandom"/>): Capsid array on the assembly menu lays out 25 of them in front of whoever asks.
/// So that many can be drawn at once on a headset, a capped capsid made of pentamers with simpler shapes (see
/// <see cref="PentamerLods"/>) draws itself at three levels of detail: in full (its 12 pentamers as they are) while
/// held here or close up; further off its plates as one mesh and each loop's tubes as one mesh, simpler (a few hundred
/// triangles a tube); and further still simpler again (a few dozen). Its loops' colours and pulses, or its snakes (see
/// <see cref="SnakeSkins"/>), run at every level.
/// Log tag [Movie].
/// </summary>
public class PolioCapsid : NetworkBehaviour
{
    [SerializeField]
    [Tooltip("The pentamers it is drawn from: 0 the plain one, 1 to 10 the capped ones.")]
    GameObject[] m_Kinds = new GameObject[0];

    [SerializeField]
    [Tooltip("How far each of those pentamers reaches from the capsid's centre (in the capsid's own units), for its sphere collider.")]
    float[] m_Reach = new float[0];

    [SerializeField]
    [Tooltip("Its name on its card, plain and capped, and in the log.")]
    string m_Title = "Poliovirus capsid", m_PatternedTitle = "Patterned poliovirus capsid", m_LogName = "Polio capsid";

    [SerializeField]
    [Tooltip("Two trigger clicks within this many seconds, while holding it, show or hide its card.")]
    float m_DoubleClickTime = 0.6f;

    [SerializeField]
    [Tooltip("With hands: the free hand's thumb and index tips closer than this (metres) is a pinch.")]
    float m_PinchClose = 0.015f;

    [SerializeField]
    [Tooltip("With hands: they must open past this (metres) before the next pinch counts.")]
    float m_PinchOpen = 0.035f;

    readonly NetworkVariable<CapsidLayout> m_SharedLayout = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    CapsidLayout m_LocalLayout;
    readonly NetworkVariable<CapsidRecord> m_SharedRecord = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    CapsidRecord m_LocalRecord;
    readonly NetworkVariable<CapsidTubes> m_SharedTubes = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    CapsidTubes m_LocalTubes;
    readonly NetworkVariable<bool> m_SharedInfoShown = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    bool m_LocalInfoShown;
    readonly NetworkVariable<bool> m_SharedOnlyTubes = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    bool m_LocalOnlyTubes;
    bool m_OnlyTubesShown;
    readonly List<Renderer> m_Geometry = new();
    UnityEngine.UI.Button m_OnlyTubesRow;
    TextMeshProUGUI m_OnlyTubesText;
    XRGrabInteractable m_Grab;
    float m_LastClick = -10f;
    bool m_FreeHandPinching;
    float m_LastPinch = -10f;
    GameObject m_Card;
    TextMeshProUGUI m_CardText;
    bool m_Built;
    readonly List<Transform> m_Pieces = new();
    List<int> m_Loops = new();

    // Its loops as shown: their tubes in order (piece, tube), colour, pulse length (Å), where each tube starts along it (Å)
    // and its own length (Å).
    readonly List<(List<(int piece, int tube)> tubes, Color colour, float period, float[] starts, float length)> m_LoopData = new();

    // A loop of its simpler levels: a material (shared by both levels, so they draw batched as the Tunnel's other lit
    // things do), coloured and pulsing as the full tubes are; another for its snake, made when first wanted; and the
    // loop's renderers at the two levels.
    class LevelLoop
    {
        public Material pulse, snake;
        public float period, length;
        public Renderer middle, far;
        public bool visible => (middle != null && middle.isVisible) || (far != null && far.isVisible);
    }

    readonly List<LevelLoop> m_LevelLoops = new();
    bool m_LevelSnakes; // the simpler levels show snakes now
    float m_SnakeRadius; // its tubes' radius, in its own units
    readonly List<Mesh> m_LodMeshes = new();
    LODGroup m_Lods;
    static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int s_BaseMapST = Shader.PropertyToID("_BaseMap_ST");

    /// <summary>
    /// How big on screen (as a fraction of the view's height, after the quality level's LOD bias) it is drawn in full,
    /// and at the middle level; smaller than that it is drawn at the far level. A capsid at ×3 (18 cm) is in full
    /// within about 20 cm of the eyes on a Quest, at the middle level within about 90 cm. Held here, it is in full.
    /// </summary>
    public const float k_FullDetail = 0.25f, k_MiddleDetail = 0.06f;

    /// <summary>Every capsid in the scene.</summary>
    public static readonly List<PolioCapsid> all = new();

    /// <summary>Which pentamer is in each place, and turned which way.</summary>
    public CapsidLayout layout => IsSpawned ? m_SharedLayout.Value : m_LocalLayout;

    /// <summary>The patterns of its pieces' chosen tubes, place by place (HK97 capped).</summary>
    public CapsidTubes tubes => IsSpawned ? m_SharedTubes.Value : m_LocalTubes;

    /// <summary>Its name: Poliovirus capsid, or HK97 capsid.</summary>
    public string title => m_Title;

    /// <summary>When and how it was assembled.</summary>
    public CapsidRecord record => IsSpawned ? m_SharedRecord.Value : m_LocalRecord;

    /// <summary>Whether its card shows (for everyone).</summary>
    public bool infoShown => IsSpawned ? m_SharedInfoShown.Value : m_LocalInfoShown;

    /// <summary>
    /// Whether only its tubes show (for everyone): its pentamers' protein and plates hidden, the tubes in their loops'
    /// colours left, so the loops' paths round the capsid can be followed. It is still taken and scaled by its sphere
    /// collider as before. Set by the check box on its card (capped capsids only).
    /// </summary>
    public bool onlyTubes => IsSpawned ? m_SharedOnlyTubes.Value : m_LocalOnlyTubes;

    /// <summary>Whether its pentamers have tubes (a capped capsid): only then does its card offer showing only them.</summary>
    public bool hasTubes => m_Pieces.Any(p => p != null && p.TryGetComponent(out PentamerTubes t) && t.count > 0);

    /// <summary>Its card's check box "Only the tubes" (null until the card is first shown, or on a plain capsid's card).</summary>
    public UnityEngine.UI.Button onlyTubesRow => m_OnlyTubesRow != null && m_OnlyTubesRow.gameObject.activeSelf ? m_OnlyTubesRow : null;

    /// <summary>Its card's text, as shown when it shows.</summary>
    public string infoText => InfoText();

    /// <summary>Its pentamers as drawn (12 once it is made).</summary>
    public IReadOnlyList<Transform> pieces => m_Pieces;

    /// <summary>Its loops' lengths (how many tubes each crosses), longest first; none if its pentamers have no tubes.</summary>
    public IReadOnlyList<int> loops => m_Loops;

    /// <summary>"8 loops, of 3, 3, 3, 5, 6, 8, 12 and 20 tubes", or "" with no tubes.</summary>
    public string loopsNote => LoopsNote(m_Loops);

    /// <summary>Its levels of detail (null for a capsid drawn only in full: plain, HK97, or pentamers without simpler shapes).</summary>
    public LODGroup lods => m_Lods;

    /// <summary>Its simpler levels' renderers: level 1 (middle) or 2 (far); empty without them.</summary>
    public IReadOnlyList<Renderer> LevelRenderers(int level) => m_Lods != null && level < m_Lods.lodCount ? m_Lods.GetLODs()[level].renderers : Array.Empty<Renderer>();

    void OnEnable()
    {
        all.Add(this);
        if (m_Grab != null || TryGetComponent(out m_Grab))
        {
            m_Grab.activated.AddListener(OnActivated);
            m_Grab.selectEntered.AddListener(OnHeld);
            m_Grab.selectExited.AddListener(OnLetGo);
        }
    }

    void OnDisable()
    {
        all.Remove(this);
        if (m_Grab != null)
        {
            m_Grab.activated.RemoveListener(OnActivated);
            m_Grab.selectEntered.RemoveListener(OnHeld);
            m_Grab.selectExited.RemoveListener(OnLetGo);
        }
    }

    public override void OnDestroy()
    {
        foreach (var mesh in m_LodMeshes)
            if (mesh != null)
                Destroy(mesh);
        m_LodMeshes.Clear();
        foreach (var loop in m_LevelLoops)
        {
            if (loop.pulse != null)
                Destroy(loop.pulse);
            if (loop.snake != null)
                Destroy(loop.snake);
        }
        m_LevelLoops.Clear();
        base.OnDestroy();
    }

    // Held here: drawn in full, however far it is held out; let go: by how big it looks again.
    void OnHeld(SelectEnterEventArgs args)
    {
        if (m_Lods != null)
            m_Lods.ForceLOD(0);
    }

    void OnLetGo(SelectExitEventArgs args)
    {
        if (m_Lods != null && (m_Grab == null || !m_Grab.isSelected))
            m_Lods.ForceLOD(-1);
    }

    void Start() => Build();

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        m_SharedLayout.OnValueChanged += (_, _) => Build();
        m_SharedTubes.OnValueChanged += (_, _) => Build();
        Build();
    }

    #region Freezing (on the host, or here not connected)

    /// <summary>
    /// The capsid's 12 places, with the first at the origin unturned, for a pentamer at this scale (its lossy scale):
    /// found by walking from the first to its neighbours across every rim wall.
    /// </summary>
    public static List<Pose> Places(PentamerCharges p, float scale)
    {
        var centre = p.centre * scale;
        Vector3 Middle(Pose pose) => pose.position + pose.rotation * centre;
        float apart = 0.05f * p.widthAngstroms * MoleculeToyGeometry.k_UnitsPerAngstrom * scale;
        var places = new List<Pose> { Pose.identity };
        for (int i = 0; i < places.Count && places.Count < 40; i++)
            for (int w = 0; w < 5; w++)
            {
                var g = p.NeighbourPose(w, 0);
                var next = new Pose(places[i].position + places[i].rotation * (g.position * scale), places[i].rotation * g.rotation);
                if (places.All(q => (Middle(q) - Middle(next)).magnitude > apart))
                    places.Add(next);
            }
        return places;
    }

    /// <summary>A place turned a fifth of a circle <paramref name="turn"/> times about the pentamer's axis (through its middle).</summary>
    public static Pose Turned(PentamerCharges p, float scale, Pose place, int turn)
    {
        var centre = p.centre * scale;
        var q = Quaternion.AngleAxis(72f * turn, p.axis);
        return new Pose(place.position + place.rotation * (centre - q * centre), place.rotation * q);
    }

    /// <summary>
    /// On the host (or here, not connected): these 12 pentamers, closed into a capsid but held loosely by their magnets
    /// (a little apart, a little turned), become one capsid made from <paramref name="prefab"/>: each pentamer's place
    /// and turn in the intact capsid are worked out (the nearest of the 12 places and of its 5 turns), the capsid is put
    /// where they were on average, they are taken away, and it is made in their place for everyone. Returns it, or
    /// null (and leaves them) if two would take the same place or there is no prefab.
    /// </summary>
    public static PolioCapsid Freeze(IList<PentamerCharges> pieces, GameObject prefab, CapsidRecord record = default)
    {
        string log = prefab != null && prefab.TryGetComponent(out PolioCapsid kind) ? kind.m_LogName : "Polio capsid";
        if (prefab == null || pieces.Count == 0)
        {
            Debug.LogWarning($"[Movie] {log}: no capsid prefab (run Tunnel > Movie > Build Pentamer Assembly); not frozen");
            return null;
        }
        var p0 = pieces[0];
        float s = Mathf.Abs(p0.transform.lossyScale.x);
        var centre = p0.centre * s;
        Vector3 Middle(Pose pose) => pose.position + pose.rotation * centre;
        var places = Places(p0, s);
        if (places.Count != PentamerAssembly.k_Count)
        {
            Debug.LogWarning($"[Movie] {log}: found {places.Count} places, not {PentamerAssembly.k_Count}; not frozen");
            return null;
        }

        // Each pentamer's place and turn, judged from where it is relative to the first.
        var first = new Pose(p0.transform.position, p0.transform.rotation);
        var inverse = Quaternion.Inverse(first.rotation);
        var ideal = new Pose[pieces.Count];
        var layout = new CapsidLayout();
        var chosen = new CapsidTubes();
        var taken = new HashSet<int>();
        for (int i = 0; i < pieces.Count; i++)
        {
            var t = pieces[i].transform;
            var relative = new Pose(inverse * (t.position - first.position), inverse * t.rotation);
            int place = Enumerable.Range(0, places.Count).OrderBy(k => (Middle(places[k]) - Middle(relative)).sqrMagnitude).First();
            if (!taken.Add(place))
            {
                Debug.LogWarning($"[Movie] {log}: two pentamers nearest place {place}; not frozen");
                return null;
            }
            int turn = Enumerable.Range(0, 5).OrderByDescending(k => Mathf.Abs(Quaternion.Dot(Turned(p0, s, places[place], k).rotation, relative.rotation))).First();
            ideal[i] = Turned(p0, s, places[place], turn);
            layout.Set(place, pieces[i].kind, turn);
            if (pieces[i].TryGetComponent(out CapsomerTubes pattern))
                chosen.Set(place, pattern.pattern);
        }

        // The capsid's frame: where each pentamer says the first place is, averaged.
        var position = Vector3.zero;
        var sum = Vector4.zero;
        var reference = Quaternion.identity;
        float moved = 0f;
        for (int i = 0; i < pieces.Count; i++)
        {
            var t = pieces[i].transform;
            var rotation = t.rotation * Quaternion.Inverse(ideal[i].rotation);
            position += t.position - rotation * ideal[i].position;
            if (i == 0)
                reference = rotation;
            var q = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w);
            sum += Quaternion.Dot(rotation, reference) < 0f ? -q : q;
        }
        position /= pieces.Count;
        sum.Normalize();
        var frame = new Quaternion(sum.x, sum.y, sum.z, sum.w);
        for (int i = 0; i < pieces.Count; i++)
        {
            var to = new Pose(position + frame * ideal[i].position, frame * ideal[i].rotation);
            moved = Mathf.Max(moved, (Middle(to) - pieces[i].worldCentre).magnitude / pieces[i].metersPerAngstrom);
        }

        // Where it goes: its middle at the capsid's centre, turned as the first place's frame, at their size.
        var capsidCentre = position + frame * (p0.capsidCentre * s);
        var prefabCapsid = prefab.GetComponent<PolioCapsid>();
        float s0 = prefabCapsid != null && prefabCapsid.m_Kinds.Length > 0 && prefabCapsid.m_Kinds[0] != null
            ? Mathf.Abs(prefabCapsid.m_Kinds[0].transform.localScale.x) : s;
        float scale = Mathf.Abs(prefab.transform.localScale.x) * s / s0;
        bool spawned = p0.TryGetComponent(out NetworkObject pieceObject) && pieceObject.IsSpawned;

        foreach (var p in pieces)
            TunnelContainer.RemoveForEveryone(p.gameObject);

        var capsid = Make(prefab, capsidCentre, frame, scale, layout, record, chosen, spawned);
        Debug.Log($"[Movie] {log}: {pieces.Count} pentamers frozen into one capsid at ×{scale / Mathf.Abs(prefab.transform.localScale.x):0.#} " +
            $"(each moved up to {moved:0.0} Å into its place); {(capsid.loops.Count > 0 ? capsid.loopsNote : "no tubes")}");
        return capsid;
    }

    // Made from the prefab here, at this size, knowing its layout, record and tubes from the start (shared with everyone
    // when spawned, and spawned), still, and drawn.
    // Unparked (parked false), it flies off when pushed or thrown (as the spawn nozzle's copies do) instead of waiting
    // where it is made until someone first takes it.
    static PolioCapsid Make(GameObject prefab, Vector3 position, Quaternion rotation, float scale, CapsidLayout layout, CapsidRecord record,
        CapsidTubes tubes, bool spawned, bool parked = true)
    {
        var holder = new GameObject("Polio Capsid Holder");
        holder.SetActive(false);
        var made = Instantiate(prefab, holder.transform);
        made.transform.localScale = Vector3.one * scale;
        made.transform.SetPositionAndRotation(position, rotation);
        var capsid = made.GetComponent<PolioCapsid>();
        capsid.m_LocalLayout = layout;
        capsid.m_LocalRecord = record;
        capsid.m_LocalTubes = tubes;
        if (spawned)
        {
            capsid.m_SharedLayout.Value = layout;
            capsid.m_SharedRecord.Value = record;
            capsid.m_SharedTubes.Value = tubes;
        }
        if (!parked && made.TryGetComponent(out XRMultiplayer.NetworkPhysicsInteractable networkPhysics))
            networkPhysics.spawnLocked = false;
        made.transform.SetParent(null, true);
        Destroy(holder);
        if (spawned && made.TryGetComponent(out NetworkObject networkObject))
            networkObject.Spawn(true);
        if (made.TryGetComponent(out Rigidbody body) && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        capsid.Build();
        return capsid;
    }

    /// <summary>
    /// A random layout of the capped pentamers, as Capped's Start puts them in: each of the <paramref name="cappedKinds"/>
    /// capped kinds (1 to 10, one for each pattern of tubes) once and two different ones of them again, shuffled over the
    /// capsid's 12 places, each turned a random one of its 5 ways.
    /// </summary>
    public static CapsidLayout RandomLayout(System.Random random, int cappedKinds = 10)
    {
        var kinds = Enumerable.Range(1, cappedKinds).ToList();
        var extras = Enumerable.Range(1, cappedKinds).OrderBy(_ => random.Next()).Take(PentamerAssembly.k_Count - cappedKinds).ToList();
        kinds.AddRange(extras);
        while (kinds.Count < PentamerAssembly.k_Count)
            kinds.Add(1 + random.Next(cappedKinds));
        kinds = kinds.Take(PentamerAssembly.k_Count).OrderBy(_ => random.Next()).ToList();
        var layout = new CapsidLayout();
        for (int place = 0; place < PentamerAssembly.k_Count; place++)
            layout.Set(place, kinds[place], random.Next(5));
        return layout;
    }

    /// <summary>
    /// On the host (or here, not connected): a closed capped capsid made straight from a random layout (see
    /// <see cref="RandomLayout"/>), with no assembly, centred here, turned so, at this magnification (×5: 30 cm across),
    /// for everyone. Parked where it is made until someone takes it or pushes it, as a placed molecule is. Its card
    /// says which of the array it is. Null if the prefab has no capped pentamers to draw it from.
    /// </summary>
    public static PolioCapsid MakeRandom(GameObject prefab, Vector3 position, Quaternion rotation, float magnification, System.Random random,
        int arrayIndex = 0, int arrayCount = 0)
    {
        if (!CanMakeRandom(prefab))
        {
            Debug.LogWarning($"[Movie] {(prefab != null && prefab.TryGetComponent(out PolioCapsid kind) ? kind.m_LogName : "Polio capsid")}: " +
                "no capped pentamers to lay out (run Tunnel > Movie > Build Pentamer Assembly)");
            return null;
        }
        return Make(prefab, position, rotation, Mathf.Abs(prefab.transform.localScale.x) * magnification, RandomLayout(random, CappedKinds(prefab)),
            RandomRecord(arrayIndex, arrayCount), default, HostHere());
    }

    /// <summary>
    /// Whether random capped capsids can be made from this capsid prefab: the poliovirus capsid, whose capped
    /// pentamers have simpler shapes for far off (see <see cref="PentamerLods"/>) and no tubes chosen piece by piece (as
    /// HK97's have).
    /// </summary>
    public static bool CanMakeRandom(GameObject prefab) => prefab != null && prefab.TryGetComponent(out PolioCapsid kind) && kind.m_Kinds.Length > 1
        && kind.m_Kinds.Skip(1).All(k => k != null && k.GetComponent<PentamerLods>() != null && k.GetComponent<CapsomerTubes>() == null);

    static int CappedKinds(GameObject prefab) => Mathf.Min(prefab.GetComponent<PolioCapsid>().m_Kinds.Length - 1, 10);

    static bool HostHere()
    {
        var manager = NetworkManager.Singleton;
        return manager != null && manager.IsListening && manager.IsServer;
    }

    static CapsidRecord RandomRecord(int index, int count) => new()
    {
        assembledAtUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        arrayIndex = (byte)Mathf.Clamp(index, 0, 255),
        arrayCount = (byte)Mathf.Clamp(count, 0, 255),
    };

    /// <summary>Whether it is made of capped pentamers (with tubes).</summary>
    public bool capped => Enumerable.Range(0, layout.count).Any(k => layout.Kind(k) > 0);

    /// <summary>
    /// The prefab a capsid was made from (found among the network prefabs, or the assembly movies' capsids, by its
    /// network prefab id), or null.
    /// </summary>
    public static GameObject PrefabOf(PolioCapsid capsid)
    {
        if (capsid == null || !capsid.TryGetComponent(out NetworkObject networkObject))
            return null;
        uint id = networkObject.PrefabIdHash;
        bool Same(GameObject prefab) => prefab != null && prefab.GetComponent<PolioCapsid>() != null
            && prefab.TryGetComponent(out NetworkObject p) && p.PrefabIdHash == id;
        var prefabs = NetworkManager.Singleton != null ? NetworkManager.Singleton.NetworkConfig?.Prefabs : null;
        if (prefabs != null)
        {
            foreach (var entry in prefabs.Prefabs)
                if (Same(entry?.Prefab))
                    return entry.Prefab;
            foreach (var list in prefabs.NetworkPrefabsLists)
                if (list != null)
                    foreach (var entry in list.PrefabList)
                        if (Same(entry?.Prefab))
                            return entry.Prefab;
        }
        foreach (var assembly in FindObjectsByType<PentamerAssembly>(FindObjectsInactive.Include))
            if (Same(assembly.capsidPrefab))
                return assembly.capsidPrefab;
        return null;
    }

    /// <summary>
    /// On the host (or here, not connected): a copy of <paramref name="like"/> from its prefab, for the spawn nozzle
    /// (see <see cref="SpawnNozzle"/>): for a capped poliovirus capsid a new random capped capsid (see
    /// <see cref="RandomLayout"/>), its card saying it is <paramref name="index"/> of <paramref name="count"/> made
    /// together; for any other capsid one laid out as it is. At this size (its local scale), here, turned so, not
    /// parked (it flies off as pushed), for everyone.
    /// </summary>
    public static PolioCapsid MakeCopy(GameObject prefab, PolioCapsid like, Vector3 position, Quaternion rotation, float scale, System.Random random,
        int index, int count)
    {
        if (prefab == null || like == null)
            return null;
        if (like.capped && CanMakeRandom(prefab))
            return Make(prefab, position, rotation, scale, RandomLayout(random, CappedKinds(prefab)), RandomRecord(index, count), default, HostHere(), false);
        return Make(prefab, position, rotation, scale, like.layout, like.record, like.tubes, HostHere(), false);
    }

    #endregion

    #region Drawing and loops (every headset)

    // Draws its 12 pentamers from their own meshes, each in its place, once it knows its layout.
    void Build()
    {
        var layout = this.layout;
        if (m_Built || layout.count < PentamerAssembly.k_Count || m_Kinds.Length == 0 || m_Kinds[0] == null)
            return;
        // Pieces with chosen tubes wait for their patterns.
        var tubes = this.tubes;
        for (int k = 0; k < layout.count; k++)
        {
            int kind = layout.Kind(k);
            if (kind < m_Kinds.Length && m_Kinds[kind] != null && m_Kinds[kind].GetComponent<CapsomerTubes>() != null && CapsomerTubes.PentonPattern(tubes.Get(k)) < 0)
                return;
        }
        m_Built = true;
        var plain = m_Kinds[0].GetComponent<PentamerCharges>();
        float s0 = Mathf.Abs(m_Kinds[0].transform.localScale.x);
        var places = Places(plain, s0);
        var centre = plain.capsidCentre * s0;
        for (int k = 0; k < places.Count && k < layout.count; k++)
        {
            int kind = layout.Kind(k);
            var prefab = kind < m_Kinds.Length && m_Kinds[kind] != null ? m_Kinds[kind] : m_Kinds[0];
            var pose = Turned(plain, s0, places[k], layout.Turn(k));
            var piece = new GameObject($"Pentamer {k + 1} ({CapsidSites.MoleculeName(prefab)})").transform;
            piece.SetParent(transform, false);
            piece.localPosition = pose.position - centre;
            piece.localRotation = pose.rotation;
            piece.localScale = prefab.transform.localScale;
            Copy(prefab, piece);
            if (prefab.TryGetComponent(out CapsomerTubes chosen))
                chosen.DrawOn(piece, tubes.Get(k));
            m_Pieces.Add(piece);
        }
        m_Loops = ShowLoops();
        // Its drawn protein and plates (all but the tubes), for showing only the tubes.
        m_Geometry.Clear();
        foreach (var piece in m_Pieces)
        {
            var tubeRenderers = piece.TryGetComponent(out PentamerTubes t) ? Enumerable.Range(0, t.count).Select(t.Tube).Where(r => r != null).ToList() : new List<MeshRenderer>();
            m_Geometry.AddRange(piece.GetComponentsInChildren<MeshRenderer>(true).Where(r => !tubeRenderers.Contains(r)));
        }
        m_OnlyTubesShown = false;
        // Its sphere collider just round the pentamers it is made of (capped ones reach less far than plain ones).
        float reach = 0f;
        for (int k = 0; k < layout.count; k++)
            reach = Mathf.Max(reach, layout.Kind(k) < m_Reach.Length ? m_Reach[layout.Kind(k)] : 0f);
        var sphere = GetComponentInChildren<SphereCollider>(true);
        if (sphere != null && reach > 0f)
            sphere.radius = reach / Mathf.Max(1e-6f, Mathf.Abs(sphere.transform.localScale.x));
        string levels = MakeLevels(layout, reach);
        Debug.Log($"[Movie] {m_LogName} {name}: drawn from {m_Pieces.Count} pentamers{(m_Loops.Count > 0 ? $"; {loopsNote}" : "")}{levels}" +
            $"{(sphere != null ? $"; a sphere collider {sphere.radius / Mathf.Abs(m_Kinds[0].transform.localScale.x) / MoleculeToyGeometry.k_UnitsPerAngstrom:0} Å in radius" : "")}");
    }

    // The prefab's drawn meshes (and tubes) copied onto a piece, where they sit in the prefab.
    static void Copy(GameObject prefab, Transform piece)
    {
        var root = prefab.transform;
        var copies = new Dictionary<MeshRenderer, MeshRenderer>();
        foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeSelf || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;
            var m = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var part = new GameObject(renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(piece, false);
            part.transform.localPosition = m.GetColumn(3);
            part.transform.localRotation = m.rotation;
            part.transform.localScale = m.lossyScale;
            part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var copy = part.GetComponent<MeshRenderer>();
            copy.sharedMaterials = renderer.sharedMaterials;
            copy.shadowCastingMode = renderer.shadowCastingMode;
            copy.receiveShadows = renderer.receiveShadows;
            copies[renderer] = copy;
        }
        if (!prefab.TryGetComponent(out PentamerTubes tubes) || tubes.count == 0)
            return;
        var renderers = new MeshRenderer[tubes.count];
        for (int t = 0; t < tubes.count; t++)
            renderers[t] = tubes.Tube(t) != null && copies.TryGetValue(tubes.Tube(t), out var copy) ? copy : null;
        piece.gameObject.AddComponent<PentamerTubes>().Configure(renderers,
            Enumerable.Range(0, tubes.count).Select(tubes.PlusWall).ToArray(), Enumerable.Range(0, tubes.count).Select(tubes.MinusWall).ToArray(),
            Enumerable.Range(0, tubes.count).Select(tubes.Length).ToArray(), Enumerable.Range(0, tubes.count).Select(tubes.PlusEnd).ToArray(),
            Enumerable.Range(0, tubes.count).Select(tubes.MinusEnd).ToArray());
    }

    /// <summary>
    /// The loops its pentamers' tubes make: a tube's − end meets the + end of the next tube (on the neighbour across that
    /// wall), and so on round until back where it started. Each loop is its tubes in order: (piece, tube). Empty if its
    /// pentamers have no tubes.
    /// </summary>
    public List<List<(int piece, int tube)>> Loops()
    {
        var loops = new List<List<(int, int)>>();
        var tubes = m_Pieces.Select(p => p.GetComponent<PentamerTubes>()).ToArray();
        if (tubes.Length == 0 || tubes.Any(t => t == null || t.count == 0))
            return loops;
        // Each tube's ends in the capsid's own space.
        Vector3 At(int piece, Vector3 local)
        {
            var p = m_Pieces[piece];
            return p.localPosition + p.localRotation * Vector3.Scale(p.localScale, local);
        }
        var starts = new List<(int piece, int tube, Vector3 at)>();
        for (int i = 0; i < tubes.Length; i++)
            for (int t = 0; t < tubes[i].count; t++)
                starts.Add((i, t, At(i, tubes[i].PlusEnd(t))));
        var next = new Dictionary<(int, int), (int, int)>();
        for (int i = 0; i < tubes.Length; i++)
            for (int t = 0; t < tubes[i].count; t++)
            {
                var end = At(i, tubes[i].MinusEnd(t));
                var nearest = starts.OrderBy(x => (x.at - end).sqrMagnitude).First();
                next[(i, t)] = (nearest.piece, nearest.tube);
            }
        var seen = new HashSet<(int, int)>();
        foreach (var start in next.Keys)
        {
            if (seen.Contains(start))
                continue;
            var loop = new List<(int, int)>();
            var at = start;
            while (seen.Add(at))
            {
                loop.Add(at);
                at = next[at];
            }
            loops.Add(loop);
        }
        return loops;
    }

    // Gives each loop its own colour, with a pulse running along it the way it goes (or a snake crawling, but on HK97's,
    // which keep their pulses). Returns the loops' lengths (in tubes), longest first.
    List<int> ShowLoops()
    {
        var loops = Loops().OrderByDescending(l => l.Count).ToList();
        var tubes = m_Pieces.Select(p => p.GetComponent<PentamerTubes>()).ToArray();
        m_LoopData.Clear();
        bool snakes = !m_Kinds.Any(k => k != null && k.GetComponent<CapsomerTubes>() != null);
        for (int l = 0; l < loops.Count; l++)
        {
            var colour = LoopColour(l);
            float length = loops[l].Sum(x => tubes[x.piece].Length(x.tube));
            float period = length / Mathf.Max(1, Mathf.Round(length / PentamerTubes.k_PulseLength));
            float along = 0f;
            var starts = new float[loops[l].Count];
            for (int i = 0; i < loops[l].Count; i++)
            {
                var (p, t) = loops[l][i];
                starts[i] = along;
                tubes[p].ShowLoop(t, colour, along, period, snakes ? l : -1, length, transform.position);
                along += tubes[p].Length(t);
            }
            m_LoopData.Add((loops[l], colour, period, starts, length));
        }
        return loops.Select(l => l.Count).ToList();
    }

    // Its simpler levels, when every pentamer it is made of has simpler shapes (capped poliovirus ones, see PentamerLods):
    // for each, its 12 plates as one mesh and each loop's tubes as one mesh (each tube's u moved on by where it starts
    // along the loop, so one pulse runs along the whole loop), put under an LOD group with its full pentamers. Returns a
    // note for the log ("" without them).
    string MakeLevels(CapsidLayout layout, float reach)
    {
        var simpler = new PentamerLods[m_Pieces.Count];
        var frames = new Matrix4x4[m_Pieces.Count];
        Material tubeMaterial = null, plateMaterial = null;
        for (int k = 0; k < m_Pieces.Count; k++)
        {
            int kind = layout.Kind(k);
            var prefab = kind < m_Kinds.Length ? m_Kinds[kind] : null;
            if (prefab == null || !prefab.TryGetComponent(out simpler[k]) || !prefab.TryGetComponent(out PentamerTubes tubes) || tubes.count == 0
                || !simpler[k].Complete(tubes.count) || tubes.Tube(0) == null)
                return "";
            // The simpler shapes are in the pentamer's own frame, as its full tubes are.
            frames[k] = Matrix4x4.TRS(m_Pieces[k].localPosition, m_Pieces[k].localRotation, m_Pieces[k].localScale)
                * prefab.transform.worldToLocalMatrix * tubes.Tube(0).transform.localToWorldMatrix;
            tubeMaterial ??= tubes.Tube(0).sharedMaterial;
            plateMaterial ??= prefab.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.enabled && r.gameObject.activeSelf
                && !Enumerable.Range(0, tubes.count).Any(t => tubes.Tube(t) == r))?.sharedMaterial;
        }
        if (m_LoopData.Count == 0 || tubeMaterial == null)
            return "";

        // A material for each loop, its colour and its pulse.
        var loopRenderers = new Renderer[m_LoopData.Count, PentamerLods.k_Levels];
        var loopMaterials = m_LoopData.Select((loop, l) =>
        {
            var material = new Material(tubeMaterial) { name = $"{tubeMaterial.name} loop {l + 1}" };
            material.SetColor(s_BaseColor, loop.colour);
            material.SetColor(s_EmissionColor, (Color.white - loop.colour) * 1.1f);
            ShowPulse(material, loop.period, Application.isPlaying ? Time.time : 0f);
            return material;
        }).ToArray();
        var levels = new List<Renderer[]>();
        int[] triangles = new int[PentamerLods.k_Levels + 1];
        foreach (int level in Enumerable.Range(1, PentamerLods.k_Levels))
        {
            var holder = new GameObject(level == 1 ? "Middle Detail" : "Far Detail").transform;
            holder.SetParent(transform, false);
            var renderers = new List<Renderer>();
            MeshRenderer Part(string partName, Mesh mesh, Material material)
            {
                var part = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(holder, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderers.Add(renderer);
                m_LodMeshes.Add(mesh);
                triangles[level] += (int)(mesh.GetIndexCount(0) / 3);
                return renderer;
            }

            var plates = new Mesh { name = $"{m_LogName} plates {level}" };
            plates.CombineMeshes(Enumerable.Range(0, m_Pieces.Count).Select(k => new CombineInstance { mesh = simpler[k].Plate(level), transform = frames[k] }).ToArray(), true, true);
            var plateRenderer = Part("Plates", plates, plateMaterial != null ? plateMaterial : tubeMaterial);
            m_Geometry.Add(plateRenderer);

            for (int l = 0; l < m_LoopData.Count; l++)
            {
                var (tubes, _, _, starts, _) = m_LoopData[l];
                var parts = tubes.Select(x => new CombineInstance { mesh = simpler[x.piece].Tube(level, x.tube), transform = frames[x.piece] }).ToArray();
                var loop = new Mesh { name = $"{m_LogName} loop {l + 1} {level}" };
                loop.CombineMeshes(parts, true, true);
                // Each tube's u (Å from its + end) moved on by where it starts along the loop.
                var uv = loop.uv;
                int at = 0;
                for (int i = 0; i < parts.Length; i++)
                {
                    int n = parts[i].mesh.vertexCount;
                    for (int v = at; v < at + n; v++)
                        uv[v].x += starts[i];
                    at += n;
                }
                loop.uv = uv;
                loop.UploadMeshData(true);
                loopRenderers[l, level - 1] = Part($"Loop {l + 1}", loop, loopMaterials[l]);
            }
            plates.UploadMeshData(true);
            levels.Add(renderers.ToArray());
        }

        for (int l = 0; l < loopMaterials.Length; l++)
            m_LevelLoops.Add(new LevelLoop
            {
                pulse = loopMaterials[l],
                period = m_LoopData[l].period,
                length = m_LoopData[l].length,
                middle = loopRenderers[l, 0],
                far = loopRenderers[l, 1],
            });
        m_SnakeRadius = SnakeSkins.k_Radius * PentamerCharges.k_UnitsPerAngstrom * Mathf.Abs(m_Pieces[0].localScale.x);
        ShowLevelStyle();

        // Full detail: its pentamers as they are.
        var full = m_Pieces.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).ToArray();
        foreach (var r in m_Pieces.SelectMany(p => p.GetComponentsInChildren<MeshRenderer>(true)))
            triangles[0] += r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null ? (int)Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i)) / 3 : 0;
        m_Lods = GetComponent<LODGroup>();
        if (m_Lods == null)
            m_Lods = gameObject.AddComponent<LODGroup>();
        m_Lods.fadeMode = LODFadeMode.None;
        m_Lods.SetLODs(new[] { new LOD(k_FullDetail, full), new LOD(k_MiddleDetail, levels[0]), new LOD(0f, levels[1]) });
        m_Lods.localReferencePoint = Vector3.zero;
        m_Lods.size = 2f * Mathf.Max(reach, 1e-4f);
        if (m_Grab != null && m_Grab.isSelected)
            m_Lods.ForceLOD(0);
        return $"; drawn in full ({triangles[0]} triangles, {full.Length} renderers) up close or held, else {triangles[1]} ({levels[0].Length} renderers) " +
            $"or far off {triangles[2]} ({levels[1].Length})";
    }

    // Its simpler levels' loops as pulses or as snakes, as the style is now.
    void ShowLevelStyle()
    {
        bool snakes = PentamerTubes.style == PentamerTubes.Style.Snakes && SnakeSkins.simple != null;
        if (snakes == m_LevelSnakes)
            return;
        m_LevelSnakes = snakes;
        for (int l = 0; l < m_LevelLoops.Count; l++)
        {
            var loop = m_LevelLoops[l];
            if (snakes && loop.snake == null)
                loop.snake = new Material(SnakeSkins.simple) { name = $"{SnakeSkins.simple.name} loop {l + 1}" };
            var material = snakes ? loop.snake : loop.pulse;
            if (loop.middle != null)
                loop.middle.sharedMaterial = material;
            if (loop.far != null)
                loop.far.sharedMaterial = material;
            ShowLevelLoop(l, Application.isPlaying ? Time.time : 0f);
        }
    }

    // A simpler level's loop where its pulse, or its snake, has got to by this time.
    void ShowLevelLoop(int l, float time)
    {
        var loop = m_LevelLoops[l];
        if (m_LevelSnakes)
            SnakeSkins.Show(loop.snake, l, loop.length, m_SnakeRadius, time);
        else
            ShowPulse(loop.pulse, loop.period, time);
    }

    // A simpler level's loop: its pulse where it has run to by this time (as PentamerTubes does for a tube; the loop's
    // u already counts from the loop's start).
    static void ShowPulse(Material material, float period, float time) =>
        material.SetVector(s_BaseMapST, new Vector4(1f / period, 1f, Mathf.Repeat(-PentamerTubes.k_PulseSpeed * time / period, 1f), 0f));

    /// <summary>Loop <paramref name="i"/>'s colour: hues spread round the colour wheel, none twice.</summary>
    public static Color LoopColour(int i)
    {
        float hue = Mathf.Repeat(0.02f + i * 0.61803f, 1f);
        return Color.HSVToRGB(hue, 0.8f, 1f);
    }

    /// <summary>"8 loops, of 3, 3, 3, 5, 6, 8, 12 and 20 tubes", or "".</summary>
    public static string LoopsNote(IList<int> loops)
    {
        if (loops == null || loops.Count == 0)
            return "";
        var lengths = loops.OrderBy(n => n).Select(n => n.ToString()).ToList();
        string list = lengths.Count == 1 ? lengths[0] : string.Join(", ", lengths.Take(lengths.Count - 1)) + " and " + lengths[^1];
        return $"{loops.Count} loop{(loops.Count == 1 ? "" : "s")}, of {list} tube{(loops.Count == 1 && loops[0] == 1 ? "" : "s")}";
    }

    #endregion

    #region Its card

    // A trigger click while it is held: the second within the double-click time shows or hides its card.
    void OnActivated(ActivateEventArgs args)
    {
        if (m_Grab == null || !m_Grab.isSelected)
            return;
        if (Time.unscaledTime - m_LastClick > m_DoubleClickTime)
        {
            m_LastClick = Time.unscaledTime;
            return;
        }
        m_LastClick = -10f;
        ToggleInfo();
    }

    // With hands there's no trigger: while one hand holds it, two pinches of the other hand within the double-click
    // time show or hide its card. Only the headset of the person holding it watches, so each double pinch counts once.
    void Update()
    {
        var free = FreeHand();
        if (free == null || !HandPalm.TryGetJoint(free.Value, UnityEngine.XR.Hands.XRHandJointID.ThumbTip, out var thumb)
            || !HandPalm.TryGetJoint(free.Value, UnityEngine.XR.Hands.XRHandJointID.IndexTip, out var index))
        {
            m_FreeHandPinching = false;
            return;
        }

        float gap = Vector3.Distance(thumb, index);
        if (m_FreeHandPinching)
        {
            if (gap > m_PinchOpen)
                m_FreeHandPinching = false;
            return;
        }
        if (gap >= m_PinchClose)
            return;

        m_FreeHandPinching = true;
        if (Time.unscaledTime - m_LastPinch > m_DoubleClickTime)
        {
            m_LastPinch = Time.unscaledTime;
            return;
        }
        m_LastPinch = -10f;
        Debug.Log($"[Movie] {m_LogName} {name}: double pinch with the {free.Value} hand while holding it");
        ToggleInfo();
    }

    // The hand not holding it, when exactly one hand (or controller) holds it here; null otherwise (not held, held
    // with both hands to scale it, or held by something without a side).
    UnityEngine.XR.Hands.Handedness? FreeHand()
    {
        if (m_Grab == null || !m_Grab.isSelected || m_Grab.interactorsSelecting.Count != 1)
            return null;
        return m_Grab.interactorsSelecting[0].handedness switch
        {
            UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left => UnityEngine.XR.Hands.Handedness.Right,
            UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Right => UnityEngine.XR.Hands.Handedness.Left,
            _ => null,
        };
    }

    /// <summary>Shows its card if hidden, or hides it, for everyone (a double click while holding it does this).</summary>
    public void ToggleInfo()
    {
        bool show = !infoShown;
        if (!IsSpawned)
            m_LocalInfoShown = show;
        else if (IsServer)
            m_SharedInfoShown.Value = show;
        else
            SetInfoShownRpc(show);
        Debug.Log($"[Movie] {m_LogName} {name}: card {(show ? "shown" : "hidden")} ({(IsSpawned ? "for everyone" : "not connected, here only")})");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetInfoShownRpc(bool show) => m_SharedInfoShown.Value = show;

    /// <summary>Shows only its tubes (hiding its protein and plates), or everything again, for everyone (its card's check box).</summary>
    public void SetOnlyTubes(bool only)
    {
        if (!IsSpawned)
            m_LocalOnlyTubes = only;
        else if (IsServer)
            m_SharedOnlyTubes.Value = only;
        else
            SetOnlyTubesRpc(only);
        Debug.Log($"[Movie] {m_LogName} {name}: {(only ? "only its tubes shown" : "all of it shown")} ({(IsSpawned ? "for everyone" : "not connected, here only")})");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetOnlyTubesRpc(bool only) => m_SharedOnlyTubes.Value = only;

    // Its protein and plates hidden or shown, as Only the tubes says (only its tubes are left when there are some).
    void ShowGeometry()
    {
        bool hide = onlyTubes && hasTubes;
        if (hide == m_OnlyTubesShown || !m_Built)
            return;
        m_OnlyTubesShown = hide;
        foreach (var renderer in m_Geometry)
            if (renderer != null)
                renderer.enabled = !hide;
    }

    string InfoText()
    {
        var r = record;
        bool capped = Enumerable.Range(0, layout.count).Any(k => layout.Kind(k) > 0);
        var lines = r.inArray ? new List<string>
        {
            $"<b>{(capped ? m_PatternedTitle : m_Title)}</b>",
            $"Made at random, not assembled: {r.arrayIndex} of {r.arrayCount} made together",
            r.assembledAtUtc > 0 ? $"on {r.assembledAt:d MMM yyyy} at {r.assembledAt:HH:mm:ss}" : "",
        } : new List<string>
        {
            $"<b>{(capped ? m_PatternedTitle : m_Title)}</b>",
            $"Assembled in {Duration(r.assemblySeconds)}",
            r.assembledAtUtc > 0 ? $"on {r.assembledAt:d MMM yyyy} at {r.assembledAt:HH:mm:ss}" : "",
            r.inContainer > 0 ? $"{r.inContainer} capsid{(r.inContainer == 1 ? "" : "s")} in the container then" : "",
        };
        if (capped)
            lines.Add(m_Loops.Count > 0 ? $"{m_Loops.Count} loop{(m_Loops.Count == 1 ? "" : "s")}; the longest {m_Loops.Max()} tubes" : "no loops");
        return string.Join("\n", lines.Where(l => l.Length > 0));
    }

    static string Duration(float seconds) => seconds < 60f ? $"{seconds:0} s" : $"{Mathf.FloorToInt(seconds / 60f)} min {Mathf.FloorToInt(seconds % 60f):00} s";

    void LateUpdate()
    {
        ShowLevelStyle();
        for (int l = 0; l < m_LevelLoops.Count; l++)
            if (m_LevelLoops[l].visible)
                ShowLevelLoop(l, Time.time);
        ShowGeometry();
        bool shown = infoShown && m_Built;
        if (!shown)
        {
            if (m_Card != null)
                m_Card.SetActive(false);
            return;
        }
        if (m_Card == null)
            m_Card = MakeCard(out m_CardText);
        m_Card.SetActive(true);
        string text = InfoText();
        if (m_CardText.text != text)
            m_CardText.text = text;
        // Its check box, on a capped capsid's card only (a plain capsid has nothing but its protein to show).
        bool tubes = hasTubes;
        if (m_OnlyTubesRow != null && m_OnlyTubesRow.gameObject.activeSelf != tubes)
        {
            m_OnlyTubesRow.gameObject.SetActive(tubes);
            ((RectTransform)m_Card.transform).sizeDelta = new Vector2(k_CardWidth, tubes ? k_CardHeight + k_RowHeight + 16f : k_CardHeight);
            ((RectTransform)m_CardText.transform).offsetMin = new Vector2(22f, tubes ? k_RowHeight + 24f : 16f);
        }
        string box = (onlyTubes ? "■" : "□") + "  Only the tubes  <color=#AAA>hide the protein and plates</color>";
        if (m_OnlyTubesText != null && m_OnlyTubesText.text != box)
            m_OnlyTubesText.text = box;
        // Beside it (to the right as seen by whoever looks), facing them, at a readable size whatever its scale.
        var head = Camera.main != null ? Camera.main.transform : null;
        var sphere = GetComponentInChildren<SphereCollider>();
        float reach = sphere != null ? sphere.radius * Mathf.Abs(sphere.transform.lossyScale.x) : 0.15f;
        var toCapsid = head != null ? transform.position - head.position : Vector3.forward;
        float distance = Mathf.Max(0.1f, toCapsid.magnitude);
        float width = Mathf.Clamp(distance * 0.35f, 0.2f, 1f); // meters across
        var right = Vector3.Cross(Vector3.up, toCapsid.normalized);
        if (right.sqrMagnitude < 1e-4f)
            right = Vector3.right;
        right.Normalize();
        var t = m_Card.transform;
        t.position = transform.position + right * (reach + width * 0.55f);
        t.rotation = Quaternion.LookRotation(t.position - (head != null ? head.position : transform.position - Vector3.forward), Vector3.up);
        t.localScale = Vector3.one / Mathf.Max(Mathf.Abs(transform.lossyScale.x), 1e-4f) * (width / k_CardWidth);
    }

    const float k_CardWidth = 500f, k_CardHeight = 270f, k_RowHeight = 64f;

    // Its card: a small dark panel with its text, as the Tunnel's menus are (a world-space canvas), and (capped) its
    // check box Only the tubes, poked by hand or clicked with a controller's ray as the menus' buttons are.
    GameObject MakeCard(out TextMeshProUGUI text)
    {
        var card = new GameObject("Capsid Card", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler),
            typeof(UnityEngine.UI.GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster));
        card.transform.SetParent(transform, false);
        card.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : gameObject.layer;
        card.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)card.transform;
        rect.sizeDelta = new Vector2(k_CardWidth, k_CardHeight);
        var background = new GameObject("Background", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        background.transform.SetParent(card.transform, false);
        var fill = (RectTransform)background.transform;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        background.GetComponent<UnityEngine.UI.Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.88f);
        var words = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        words.transform.SetParent(card.transform, false);
        var area = (RectTransform)words.transform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(22f, 16f);
        area.offsetMax = new Vector2(-22f, -16f);
        text = words.GetComponent<TextMeshProUGUI>();
        text.enableAutoSizing = true;
        text.fontSizeMin = 14f;
        text.fontSizeMax = 40f;
        text.alignment = TextAlignmentOptions.Left;
        text.color = Color.white;
        text.raycastTarget = false;

        var row = new GameObject("Only Tubes Row", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        row.layer = card.layer;
        row.transform.SetParent(card.transform, false);
        var place = (RectTransform)row.transform;
        place.anchorMin = new Vector2(0f, 0f);
        place.anchorMax = new Vector2(1f, 0f);
        place.pivot = new Vector2(0.5f, 0f);
        place.offsetMin = new Vector2(16f, 12f);
        place.offsetMax = new Vector2(-16f, 12f + k_RowHeight);
        var image = row.GetComponent<UnityEngine.UI.Image>();
        image.color = new Color(0.2f, 0.24f, 0.32f, 0.95f);
        m_OnlyTubesRow = row.GetComponent<UnityEngine.UI.Button>();
        m_OnlyTubesRow.targetGraphic = image;
        var colours = m_OnlyTubesRow.colors;
        colours.highlightedColor = new Color(0.75f, 0.85f, 1f, 1f);
        colours.pressedColor = new Color(0.6f, 0.7f, 0.9f, 1f);
        m_OnlyTubesRow.colors = colours;
        m_OnlyTubesRow.onClick.AddListener(() => SetOnlyTubes(!onlyTubes));
        var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.layer = card.layer;
        label.transform.SetParent(row.transform, false);
        var labelArea = (RectTransform)label.transform;
        labelArea.anchorMin = Vector2.zero;
        labelArea.anchorMax = Vector2.one;
        labelArea.offsetMin = new Vector2(16f, 4f);
        labelArea.offsetMax = new Vector2(-12f, -4f);
        m_OnlyTubesText = label.GetComponent<TextMeshProUGUI>();
        m_OnlyTubesText.enableAutoSizing = true;
        m_OnlyTubesText.fontSizeMin = 14f;
        m_OnlyTubesText.fontSizeMax = 30f;
        m_OnlyTubesText.alignment = TextAlignmentOptions.MidlineLeft;
        m_OnlyTubesText.color = Color.white;
        m_OnlyTubesText.richText = true;
        m_OnlyTubesText.raycastTarget = false;
        row.SetActive(false);
        return card;
    }

    #endregion

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Pentamer Assembly.</summary>
    public void Configure(GameObject[] kinds, float[] reach)
    {
        m_Kinds = kinds;
        m_Reach = reach;
    }

    /// <summary>Set by Tunnel > Movie > Build HK97 Assembly: its names on its card and in the log.</summary>
    public void SetTitles(string title, string patternedTitle, string logName)
    {
        m_Title = title;
        m_PatternedTitle = patternedTitle;
        m_LogName = logName;
    }
#endif
}
