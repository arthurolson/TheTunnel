using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The tubes on a capped HK97 pentamer (one penton and its five hexons, see <see cref="PentamerAssembly"/>), for the
/// HK97 assembly movie: on every edge of every capsomer (penton or hexon) one "+" tube end and one "−" end, placed so
/// that where two capsomers meet, one's "+" end is exactly where the other's "−" end is, the same circle facing the
/// same way; on each capsomer the tubes join its "+" ends to its "−" ends without crossing or touching. In the closed
/// capsid every tube carries on into the next, so they all join into closed loops, each going one way (+ to −).
/// Which tubes a pentamer has is its pattern: the penton's is one of the 10 pentagon patterns (the poliovirus
/// pentamers' <see cref="k_PentonPatterns"/>), and each hexon's is one of the 28 hexagon patterns turned one of 6
/// ways. Start chooses them afresh each time (see <see cref="ChooseStartPatterns"/>): the 10 penton patterns once and
/// two different ones again, and the 28 hexagon patterns twice and four different ones again, shuffled over the 60
/// hexons, so no pattern is favoured.
/// The host chooses a pentamer's pattern before it is made and shares it with everyone (a network variable), and every
/// headset draws the same tubes from meshes made beforehand by Tunnel > Movie > Build HK97 Assembly: one per pair of
/// ends of the penton, and one per pair of ends of one hexon, placed on the other four hexons by the pentamer's
/// five-fold turn. Works when not connected too. Log tag [Movie].
/// </summary>
public class CapsomerTubes : NetworkBehaviour
{
    /// <summary>
    /// The 10 pentagon patterns: which of the penton's 10 tube ends each tube joins, the ends numbered round it two to
    /// an edge (0 and 1 on the first, ...), alternately "+" and "−". The same as the poliovirus pentamers' (CapTubes).
    /// </summary>
    public static readonly int[][] k_PentonPatterns =
    {
        new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
        new[] { 0, 1, 2, 3, 4, 5, 6, 9, 7, 8 },
        new[] { 0, 1, 2, 3, 4, 9, 5, 6, 7, 8 },
        new[] { 0, 1, 2, 3, 4, 9, 5, 8, 6, 7 },
        new[] { 0, 1, 2, 5, 3, 4, 6, 9, 7, 8 },
        new[] { 0, 1, 2, 9, 3, 4, 5, 6, 7, 8 },
        new[] { 0, 1, 2, 9, 3, 4, 5, 8, 6, 7 },
        new[] { 0, 1, 2, 9, 3, 8, 4, 7, 5, 6 },
        new[] { 0, 3, 1, 2, 4, 9, 5, 6, 7, 8 },
        new[] { 0, 9, 1, 2, 3, 4, 5, 6, 7, 8 },
    };

    /// <summary>The penton's tube ends (2 on each of its 5 edges) and a hexon's (2 on each of its 6).</summary>
    public const int k_PentonEnds = 10, k_HexonEnds = 12;

    /// <summary>How many hexons a pentamer has.</summary>
    public const int k_Hexons = 5;

    /// <summary>A pattern that says "none chosen yet".</summary>
    public const ulong k_None = 0;

    // Bit 63 marks a chosen pattern; bits 0-3 the penton's; then 8 bits per hexon: 5 for its pattern, 3 for its turn.
    const ulong k_Chosen = 1UL << 63;

    [SerializeField, Tooltip("The tubes' material (the poliovirus pentamers' Tube.mat).")]
    Material m_TubeMaterial;

    [SerializeField, Tooltip("The capsid's centre and the pentamer's five-fold axis (its own coordinates).")]
    Vector3 m_CapsidCentre, m_Axis = Vector3.up;

    [SerializeField, Tooltip("The penton's 10 tube ends and the first hexon's 12 (their centre lines' ends, its own coordinates).")]
    Vector3[] m_PentonEnds = new Vector3[0], m_HexonEnds = new Vector3[0];

    [SerializeField, Tooltip("A tube for each pair of ends: penton (25), first hexon (36), see ChordIndex; each mesh's u is ångströms from its + end.")]
    Mesh[] m_PentonChords = new Mesh[0], m_HexonChords = new Mesh[0];

    [SerializeField, Tooltip("Each of those tubes' length (Å).")]
    float[] m_PentonLengths = new float[0], m_HexonLengths = new float[0];

    readonly NetworkVariable<ulong> m_Shared = new(k_None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    ulong m_Local;
    ulong m_Drawn = k_None;

    /// <summary>Its pattern (<see cref="k_None"/> until chosen).</summary>
    public ulong pattern => IsSpawned ? m_Shared.Value : m_Local;

    /// <summary>The tubes' material.</summary>
    public Material tubeMaterial => m_TubeMaterial;

    #region Patterns

    static List<int[]> s_Hexagon;
    static List<int> s_HexagonTurns;

    /// <summary>
    /// The 28 hexagon patterns: the ways 6 tubes can join a hexon's 12 ends (two per edge, alternately + and −)
    /// without crossing, counting turns of the hexon alike (132 ways in place). Each is its partner list: end i joins
    /// end pattern[i]. Worked out the same way on every headset, so a pattern's number means the same everywhere.
    /// </summary>
    public static IReadOnlyList<int[]> hexagonPatterns
    {
        get
        {
            if (s_Hexagon == null)
                MakeHexagonPatterns();
            return s_Hexagon;
        }
    }

    /// <summary>How many different ways pattern p looks turned (6 with no symmetry; 1, 2 or 3 with some).</summary>
    public static int DistinctTurns(int p)
    {
        if (s_Hexagon == null)
            MakeHexagonPatterns();
        return s_HexagonTurns[p];
    }

    /// <summary>Every non-crossing way to join n ends round a circle in pairs (n even), as partner lists, always in the same order.</summary>
    public static List<int[]> Matchings(int n)
    {
        var found = new List<int[]>();
        var partner = new int[n];
        // The first end of a group joins one with an even number of ends between them; those between are matched
        // among themselves, then the rest of the group: so no two tubes cross.
        void Nest(List<int> group, Action then)
        {
            if (group.Count == 0)
            {
                then();
                return;
            }
            int a = group[0];
            for (int k = 1; k < group.Count; k += 2)
            {
                int b = group[k];
                partner[a] = b;
                partner[b] = a;
                var inner = group.GetRange(1, k - 1);
                var rest = group.GetRange(k + 1, group.Count - k - 1);
                Nest(inner, () => Nest(rest, then));
            }
        }
        Nest(Enumerable.Range(0, n).ToList(), () => found.Add((int[])partner.Clone()));
        return found;
    }

    static void MakeHexagonPatterns()
    {
        var patterns = new List<int[]>();
        var turns = new List<int>();
        var seen = new HashSet<string>();
        foreach (var m in Matchings(k_HexonEnds))
        {
            if (seen.Contains(Key(m)))
                continue;
            var orbit = Enumerable.Range(0, 6).Select(t => Key(Turned(m, t))).Distinct().ToList();
            foreach (var k in orbit)
                seen.Add(k);
            patterns.Add(m);
            turns.Add(orbit.Count);
        }
        s_Hexagon = patterns;
        s_HexagonTurns = turns;
    }

    static string Key(int[] partner) => string.Join(",", partner);

    /// <summary>A hexagon partner list turned by <paramref name="turn"/> sixths (each a whole edge, two ends).</summary>
    public static int[] Turned(int[] partner, int turn)
    {
        int n = partner.Length, shift = 2 * turn;
        var turned = new int[n];
        for (int i = 0; i < n; i++)
            turned[(i + shift) % n] = (partner[i] + shift) % n;
        return turned;
    }

    /// <summary>A pentamer's pattern: its penton's pattern (0 to 9), and each hexon's pattern (0 to 27) and turn (0 to 5).</summary>
    public static ulong Encode(int penton, IList<int> hexons, IList<int> turns)
    {
        ulong value = k_Chosen | (ulong)(penton & 0xF);
        for (int k = 0; k < k_Hexons; k++)
            value |= (ulong)((hexons[k] & 0x1F) | ((turns[k] % 6) << 5)) << (4 + 8 * k);
        return value;
    }

    /// <summary>The penton's pattern (0 to 9), or -1 for none.</summary>
    public static int PentonPattern(ulong value) => (value & k_Chosen) == 0 ? -1 : (int)(value & 0xF);

    /// <summary>Hexon k's pattern (0 to 27) and turn (0 to 5).</summary>
    public static (int pattern, int turn) HexonPattern(ulong value, int k)
    {
        int bits = (int)((value >> (4 + 8 * k)) & 0xFF);
        return (bits & 0x1F, (bits >> 5) % 6);
    }

    /// <summary>"penton 3, hexons 12/2 0/0 27/5 4/1 9/3", for the log.</summary>
    public static string Describe(ulong value) => PentonPattern(value) < 0 ? "no pattern" :
        $"penton {PentonPattern(value)}, hexons {string.Join(" ", Enumerable.Range(0, k_Hexons).Select(k => $"{HexonPattern(value, k).pattern}/{HexonPattern(value, k).turn}"))}";

    /// <summary>
    /// The patterns Start gives 12 capped pentamers: the 10 penton patterns once and two different ones again, and
    /// for the 60 hexons the 28 hexagon patterns twice and four different ones again, shuffled over them, each turned
    /// one of its 6 ways, chosen afresh each time so that no pattern is favoured.
    /// </summary>
    public static ulong[] ChooseStartPatterns(int pentamers = 12)
    {
        var pentons = Enumerable.Range(0, k_PentonPatterns.Length).ToList();
        pentons.AddRange(Shuffled(Enumerable.Range(0, k_PentonPatterns.Length).ToList()).Take(Mathf.Max(0, pentamers - pentons.Count)));
        pentons = Shuffled(pentons).Take(pentamers).ToList();
        int count = hexagonPatterns.Count, wanted = pentamers * k_Hexons;
        var hexons = new List<int>();
        while (hexons.Count + count <= wanted)
            hexons.AddRange(Enumerable.Range(0, count));
        hexons.AddRange(Shuffled(Enumerable.Range(0, count).ToList()).Take(wanted - hexons.Count));
        hexons = Shuffled(hexons);
        var result = new ulong[pentamers];
        for (int i = 0; i < pentamers; i++)
            result[i] = Encode(pentons[i], hexons.Skip(i * k_Hexons).Take(k_Hexons).ToList(),
                Enumerable.Range(0, k_Hexons).Select(_ => UnityEngine.Random.Range(0, 6)).ToList());
        return result;
    }

    /// <summary>A pattern for one more pentamer: this penton pattern, and hexons chosen at random.</summary>
    public static ulong RandomPattern(int penton) =>
        Encode(penton, Enumerable.Range(0, k_Hexons).Select(_ => UnityEngine.Random.Range(0, hexagonPatterns.Count)).ToList(),
            Enumerable.Range(0, k_Hexons).Select(_ => UnityEngine.Random.Range(0, 6)).ToList());

    static List<int> Shuffled(List<int> list)
    {
        var copy = new List<int>(list);
        for (int i = copy.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return copy;
    }

    /// <summary>Which tube joins + end <paramref name="plus"/> (even) to − end <paramref name="minus"/> (odd) of n ends.</summary>
    public static int ChordIndex(int plus, int minus, int n) => (plus / 2) * (n / 2) + minus / 2;

    #endregion

    #region Its pattern (chosen on the host before it is made, or here not connected)

    /// <summary>
    /// Gives it its pattern before it is made for everyone (in the inactive copy the movie makes): shared with
    /// everyone as it is spawned, and drawn.
    /// </summary>
    public void Preset(ulong value)
    {
        m_Local = value;
        var network = NetworkManager.Singleton;
        if (!IsSpawned && network != null && network.IsListening && network.IsServer)
            m_Shared.Value = value;
        Draw();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        m_Shared.OnValueChanged += (_, _) => Draw();
        Draw();
    }

    void Start() => Draw();

    void Draw()
    {
        ulong value = pattern;
        if (value == m_Drawn || PentonPattern(value) < 0)
            return;
        m_Drawn = value;
        int tubes = DrawOn(transform, value);
        Debug.Log($"[Movie] {name}: {tubes} tubes ({Describe(value)})");
    }

    #endregion

    #region Drawing (every headset)

    /// <summary>
    /// Puts this pentamer's tubes for a pattern on <paramref name="piece"/> (the pentamer itself, or its copy in a
    /// frozen capsid): the penton's 5 and each hexon's 6, as children in its own frame, and sets its
    /// <see cref="PentamerTubes"/> (ends and lengths) so the capsid can find its loops. Returns how many tubes.
    /// </summary>
    public int DrawOn(Transform piece, ulong value)
    {
        var old = piece.Find("Tubes");
        if (old != null)
        {
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }
        int penton = PentonPattern(value);
        if (penton < 0 || m_PentonChords.Length == 0 || m_HexonChords.Length == 0)
            return 0;
        var holder = new GameObject("Tubes").transform;
        holder.SetParent(piece, false);
        holder.gameObject.layer = piece.gameObject.layer;
        var renderers = new List<MeshRenderer>();
        var plusWalls = new List<int>();
        var minusWalls = new List<int>();
        var lengths = new List<float>();
        var plusEnds = new List<Vector3>();
        var minusEnds = new List<Vector3>();
        void Add(Mesh mesh, float length, Pose pose, Vector3 plusEnd, Vector3 minusEnd, int plusWall, int minusWall)
        {
            var tube = new GameObject($"Tube {renderers.Count + 1}", typeof(MeshFilter), typeof(MeshRenderer));
            tube.layer = piece.gameObject.layer;
            tube.transform.SetParent(holder, false);
            tube.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            tube.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = tube.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = m_TubeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderers.Add(renderer);
            lengths.Add(length);
            plusEnds.Add(pose.position + pose.rotation * plusEnd);
            minusEnds.Add(pose.position + pose.rotation * minusEnd);
            plusWalls.Add(plusWall);
            minusWalls.Add(minusWall);
        }
        // The penton's five.
        var pairs = k_PentonPatterns[Mathf.Clamp(penton, 0, k_PentonPatterns.Length - 1)];
        for (int i = 0; i < pairs.Length; i += 2)
        {
            int plus = pairs[i], minus = pairs[i + 1];
            if (plus % 2 == 1)
                (plus, minus) = (minus, plus);
            int chord = ChordIndex(plus, minus, k_PentonEnds);
            Add(m_PentonChords[chord], m_PentonLengths[chord], Pose.identity, m_PentonEnds[plus], m_PentonEnds[minus], plus, minus);
        }
        // Each hexon's six: the first hexon's tubes, turned a fifth of a circle k times about the pentamer's axis.
        for (int k = 0; k < k_Hexons; k++)
        {
            var (p, turn) = HexonPattern(value, k);
            var partner = Turned(hexagonPatterns[Mathf.Clamp(p, 0, hexagonPatterns.Count - 1)], turn);
            var q = Quaternion.AngleAxis(72f * k, m_Axis);
            var pose = new Pose(m_CapsidCentre - q * m_CapsidCentre, q);
            for (int plus = 0; plus < k_HexonEnds; plus += 2)
            {
                int minus = partner[plus];
                int chord = ChordIndex(plus, minus, k_HexonEnds);
                Add(m_HexonChords[chord], m_HexonLengths[chord], pose, m_HexonEnds[plus], m_HexonEnds[minus],
                    100 * (k + 1) + plus, 100 * (k + 1) + minus);
            }
        }
        if (!piece.TryGetComponent(out PentamerTubes tubes))
            tubes = piece.gameObject.AddComponent<PentamerTubes>();
        tubes.Configure(renderers.ToArray(), plusWalls.ToArray(), minusWalls.ToArray(), lengths.ToArray(), plusEnds.ToArray(), minusEnds.ToArray());
        return renderers.Count;
    }

    /// <summary>How far its tubes reach from the capsid's centre at most (its own units).</summary>
    public float reach
    {
        get
        {
            float r = 0f;
            foreach (var mesh in m_PentonChords.Concat(m_HexonChords))
                if (mesh != null)
                    foreach (var v in mesh.vertices)
                        r = Mathf.Max(r, (v - m_CapsidCentre).magnitude);
            return r;
        }
    }

    #endregion

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build HK97 Assembly.</summary>
    public void Configure(Material tube, Vector3 capsidCentre, Vector3 axis, Vector3[] pentonEnds, Vector3[] hexonEnds,
        Mesh[] pentonChords, float[] pentonLengths, Mesh[] hexonChords, float[] hexonLengths)
    {
        m_TubeMaterial = tube;
        m_CapsidCentre = capsidCentre;
        m_Axis = axis.normalized;
        m_PentonEnds = pentonEnds;
        m_HexonEnds = hexonEnds;
        m_PentonChords = pentonChords;
        m_PentonLengths = pentonLengths;
        m_HexonChords = hexonChords;
        m_HexonLengths = hexonLengths;
    }
#endif
}
