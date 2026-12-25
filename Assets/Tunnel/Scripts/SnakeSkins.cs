using UnityEngine;

/// <summary>
/// A closed capsid's loops as snakes (the Assembly menu's Snakes, see <see cref="PentamerTubes.Style.Snakes"/>; the same as
/// in the standalone Capsid Assembly game): one snake lies along each loop, the way the loop goes, in the loop's colour,
/// crawling round with its head just behind its own tail. Its markings go by the loop's place by length, longest first (16
/// kinds: diamondback, adder, coral snake, garter snake...), so no two loops of a usual capsid have the same.
///
/// So that a spray of dozens of capsids costs no more than with pulses, nothing is made on the headset: a loop's place by
/// length gives both its colour and its markings, so every capsid shares one texture (24 pieces of body, each repeated
/// along its snake, and 24 heads), made in the Editor by Tunnel > Movie > Build Snake Skins, which also makes this set,
/// kept in Resources. Two materials (shader Tunnel/Snake Tube): in full, for a capsid close up or held, and a simple one
/// for its middle and far levels of detail.
/// </summary>
public class SnakeSkins : ScriptableObject
{
    [SerializeField, Tooltip("Draws the snakes of a capsid close up or held.")]
    Material m_Full;

    [SerializeField, Tooltip("Draws the snakes of a capsid further off (lit at the vertices, no shine).")]
    Material m_Simple;

    /// <summary>How many kinds of markings there are, and how many ranks of loop (longest first) have a skin of their own.</summary>
    public const int k_Kinds = 16, k_Ranks = 24;

    /// <summary>How fast a snake crawls (Å per second).</summary>
    public const float k_Speed = 40f;

    /// <summary>The tubes' radius (Å; Editor/CapTubes.cs has their diameter).</summary>
    public const float k_Radius = 8f;

    /// <summary>
    /// The snakes are drawn in lengths of their own: 1 is a tenth of the tube's radius. The empty stretch between snout and
    /// tail tip, the head's widest place, its neck and where its body begins, from the snout, are in these (the shader has
    /// the same numbers).
    /// </summary>
    public const float k_Unit = k_Radius / 10f, k_Gap = 9f, k_Jaw = 17f, k_Neck = 33f, k_Body = 60f, k_Head = 36f;

    // The length of each kind's repeating piece of body: a whole number of its markings.
    static readonly float[] s_Pieces = { 140f, 130f, 126f, 140f, 150f, 132f, 144f, 144f, 136f, 144f, 144f, 140f, 144f, 144f, 120f, 144f };

    static readonly int s_Place = Shader.PropertyToID("_Place"), s_Centre = Shader.PropertyToID("_Centre"), s_Rank = Shader.PropertyToID("_Rank");
    static SnakeSkins s_Set;

    static SnakeSkins set
    {
        get
        {
            if (s_Set == null)
                s_Set = Resources.Load<SnakeSkins>("Snake Skins");
            return s_Set;
        }
    }

    /// <summary>The material for a capsid close up (null if Tunnel > Movie > Build Snake Skins hasn't been run).</summary>
    public static Material full => set != null ? set.m_Full : null;

    /// <summary>The material for a capsid further off (null likewise).</summary>
    public static Material simple => set != null ? set.m_Simple : null;

    /// <summary>The kind of markings of the loop with this place by length (0 the longest).</summary>
    public static int Kind(int rank) => rank % k_Kinds;

    /// <summary>The length of a kind's repeating piece of body (the snake's own lengths).</summary>
    public static float Piece(int kind) => s_Pieces[kind];

    /// <summary>
    /// Where the snake is now, for the shader: how far along its loop (Å) the place where u is 0 is, less how far the snake
    /// has crawled by this time; the loop's length (Å); the tube's radius (in the renderer's own units); its piece of body.
    /// </summary>
    static Vector4 Place(int rank, float start, float length, float radius, float time) =>
        new(Mathf.Repeat(start - k_Speed * time, length), length, radius, s_Pieces[Kind(rank)]);

    /// <summary>One tube of a loop: which loop by length, how far along it (Å) the tube starts, the loop's length (Å), the
    /// tube's radius and the capsid's centre (in the tube's own frame).</summary>
    public static void Show(MaterialPropertyBlock block, int rank, float start, float length, float radius, Vector3 centre, float time)
    {
        block.SetVector(s_Place, Place(rank, start, length, radius, time));
        block.SetVector(s_Centre, centre);
        block.SetFloat(s_Rank, rank % k_Ranks);
    }

    /// <summary>A whole loop drawn by a material of its own (a capsid's simpler levels, centred on the capsid).</summary>
    public static void Show(Material material, int rank, float length, float radius, float time)
    {
        material.SetVector(s_Place, Place(rank, 0f, length, radius, time));
        material.SetFloat(s_Rank, rank % k_Ranks);
    }

    /// <summary>
    /// How wide the snake is, as a share of the tube, this far (Å) along a loop of this length: 0 in the gap, a point at
    /// the tail, 1 along the body, a narrower neck, and a broader head with a round snout. (The shader has the same.)
    /// </summary>
    public static float Width(float along, float length)
    {
        length /= k_Unit;
        float x = Mathf.Repeat(along / k_Unit, length);
        float tail = x - 0.5f * k_Gap, head = length - 0.5f * k_Gap - x;
        if (tail <= 0f || head <= 0f)
            return 0f;
        float width = Mathf.Pow(Mathf.Clamp01(tail / Mathf.Min(0.4f * length, 120f)), 0.7f);
        if (head < k_Jaw)
            width *= 1.22f * Mathf.Sqrt(1f - Mathf.Pow(1f - head / k_Jaw, 2.5f));
        else if (head < k_Neck)
            width *= Mathf.Lerp(1.22f, 0.8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k_Jaw, k_Neck, head)));
        else if (head < k_Body)
            width *= Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k_Neck, k_Body, head)));
        return width;
    }

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Snake Skins.</summary>
    public void Configure(Material full, Material simple)
    {
        m_Full = full;
        m_Simple = simple;
    }
#endif
}
