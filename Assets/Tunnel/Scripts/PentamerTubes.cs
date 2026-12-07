using UnityEngine;

/// <summary>
/// A capped pentamer's five tubes (made by Tunnel > Movie > Build Pentamer Assembly): each runs from the "+" magnet of one rim
/// wall to the "−" magnet of another, so in the closed capsid they join into loops, each with a direction. Once the
/// capsid knows its loops (see <see cref="PolioCapsid"/>), each tube takes its loop's colour, with a pulse running along
/// the loop the way it goes (+ to −), fading to white at its head.
/// </summary>
public class PentamerTubes : MonoBehaviour
{
    [SerializeField, Tooltip("The tubes' renderers. Each tube's mesh has u: ångströms along it from its + end.")]
    MeshRenderer[] m_Tubes = new MeshRenderer[0];

    [SerializeField, Tooltip("The rim wall each tube starts at (its + end) and ends at (its − end).")]
    int[] m_PlusWalls = new int[0], m_MinusWalls = new int[0];

    [SerializeField, Tooltip("Each tube's length (Å).")]
    float[] m_Lengths = new float[0];

    [SerializeField, Tooltip("Each tube's ends, in the pentamer's own frame (toy units).")]
    Vector3[] m_PlusEnds = new Vector3[0], m_MinusEnds = new Vector3[0];

    /// <summary>How fast a pulse runs along a loop (Å per second).</summary>
    public const float k_PulseSpeed = 80f;

    /// <summary>About how long one pulse is (Å); each loop has a whole number of them.</summary>
    public const float k_PulseLength = 260f;

    static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int s_BaseMapST = Shader.PropertyToID("_BaseMap_ST");
    static MaterialPropertyBlock s_Block;

    Color[] m_Colours;
    float[] m_Offsets, m_Periods;

    public int count => m_Tubes.Length;
    public MeshRenderer Tube(int i) => m_Tubes[i];
    public int PlusWall(int i) => m_PlusWalls[i];
    public int MinusWall(int i) => m_MinusWalls[i];
    public float Length(int i) => m_Lengths[i];
    public Vector3 PlusEnd(int i) => m_PlusEnds[i];
    public Vector3 MinusEnd(int i) => m_MinusEnds[i];

    /// <summary>The tube that starts (its + end) at this rim wall, or -1.</summary>
    public int StartingAt(int wall)
    {
        for (int i = 0; i < m_PlusWalls.Length; i++)
            if (m_PlusWalls[i] == wall)
                return i;
        return -1;
    }

    /// <summary>Whether its tubes show loops (colours and pulses).</summary>
    public bool showsLoops => m_Colours != null;

    /// <summary>The colour of a tube's loop (or clear, before it has one).</summary>
    public Color LoopColour(int i) => m_Colours != null ? m_Colours[i] : Color.clear;

    /// <summary>
    /// Shows tube <paramref name="i"/> as part of a loop: its colour, and where along the loop the tube's + end is
    /// (Å from the loop's start) and the loop's pulse length (Å), so the pulse runs on from tube to tube.
    /// </summary>
    public void ShowLoop(int i, Color colour, float offset, float period)
    {
        if (m_Colours == null)
        {
            m_Colours = new Color[count];
            m_Offsets = new float[count];
            m_Periods = new float[count];
        }
        m_Colours[i] = colour;
        m_Offsets[i] = offset;
        m_Periods[i] = Mathf.Max(1f, period);
        Apply(i, Application.isPlaying ? Time.time : 0f);
    }

    void Update()
    {
        if (m_Colours == null)
            return;
        for (int i = 0; i < count; i++)
            Apply(i, Time.time);
    }

    void Apply(int i, float time)
    {
        var tube = m_Tubes[i];
        if (tube == null)
            return;
        s_Block ??= new MaterialPropertyBlock();
        var colour = m_Colours[i];
        float period = m_Periods[i];
        // u (Å from the tube's + end) + where the tube starts along the loop - how far the pulse has run, in pulses.
        float shift = Mathf.Repeat((m_Offsets[i] - k_PulseSpeed * time) / period, 1f);
        tube.GetPropertyBlock(s_Block);
        s_Block.SetColor(s_BaseColor, colour);
        s_Block.SetColor(s_EmissionColor, (Color.white - colour) * 1.1f);
        s_Block.SetVector(s_BaseMapST, new Vector4(1f / period, 1f, shift, 0f));
        tube.SetPropertyBlock(s_Block);
    }

    /// <summary>Set by Tunnel > Movie > Build Pentamer Assembly, and by <see cref="PolioCapsid"/> for its copies.</summary>
    public void Configure(MeshRenderer[] tubes, int[] plusWalls, int[] minusWalls, float[] lengths, Vector3[] plusEnds, Vector3[] minusEnds)
    {
        m_Tubes = tubes;
        m_PlusWalls = plusWalls;
        m_MinusWalls = minusWalls;
        m_Lengths = lengths;
        m_PlusEnds = plusEnds;
        m_MinusEnds = minusEnds;
    }
}
