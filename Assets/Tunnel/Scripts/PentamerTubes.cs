using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// A capped pentamer's five tubes (made by Tunnel > Movie > Build Pentamer Assembly): each runs from the "+" magnet of one rim
/// wall to the "−" magnet of another, so in the closed capsid they join into loops, each with a direction. Once the
/// capsid knows its loops (see <see cref="PolioCapsid"/>), each tube takes its loop's colour, with a pulse running along
/// the loop the way it goes (+ to −), fading to white at its head. The Assembly menu's Pulses, DNA, RNA, ssRNA and Snakes
/// (see <see cref="style"/>, shared by <see cref="PentamerAssembly"/>) draw the tubes as they are, or put in their place a
/// Gaussian model of a DNA or an RNA double helix or of single-stranded RNA along each tube's centre line (see
/// <see cref="HelixModels"/>), a whole number of turns on each tube so they meet at the joins, the pulse running along
/// them. The models are light while the pentamers assemble and detailed in a closed capsid (made a tube a frame while
/// they assemble, so they show as soon as it closes); a capsid further off draws its simpler tubes as before. As Snakes, each loop of a closed
/// capsid is one snake instead of a pulse, crawling the way the loop goes with its head just behind its own tail (see
/// <see cref="SnakeSkins"/>); loose pentamers show plain tubes, as only a closed loop has a place for a head and a tail.
/// HK97's capsomers, whose tubes are chosen each Start, keep their tubes and pulses.
/// </summary>
public class PentamerTubes : MonoBehaviour
{
    /// <summary>How the tubes are drawn: with a pulse running along each loop, or as a model of DNA, of RNA or of
    /// single-stranded RNA in place of the tubes, or each closed loop as a snake.</summary>
    public enum Style : byte
    {
        Pulses,
        Dna,
        Rna,
        SsRna,
        Snakes,
    }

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
    static Style s_Style = Style.Pulses;
    static readonly List<PentamerTubes> s_Enabled = new();

    Color[] m_Colours;
    float[] m_Offsets, m_Periods;
    int[] m_Ranks; // each tube's loop's place by length (0 the longest), or -1 if it can't be a snake
    float[] m_LoopLengths;
    Vector3[] m_Centres;
    Material m_PulseMaterial;
    MeshFilter[] m_Filters;
    Mesh[] m_TubeMeshes;

    /// <summary>How every capped pentamer's tubes are drawn here (Pulses at first; see <see cref="PentamerAssembly.SetTubes"/>).</summary>
    public static Style style => s_Style;

    /// <summary>Draws every capped pentamer's tubes here, now and from now on, as pulses, as DNA, RNA or ssRNA models, or as snakes.</summary>
    public static void SetStyle(Style value)
    {
        if (value == s_Style)
            return;
        s_Style = value;
        foreach (var tubes in s_Enabled.ToArray())
            tubes.ShowStyle();
    }

    /// <summary>The model drawn in place of the tubes in this style, if any.</summary>
    public static HelixModels.Form? ModelOf(Style value) => value switch
    {
        Style.Dna => HelixModels.Form.Dna,
        Style.Rna => HelixModels.Form.Rna,
        Style.SsRna => HelixModels.Form.SsRna,
        _ => null,
    };

    /// <summary>Tube <paramref name="i"/>'s own mesh (the tube, even while a model is drawn in its place).</summary>
    public Mesh TubeMesh(int i)
    {
        Remember();
        if (m_TubeMeshes != null && i < m_TubeMeshes.Length && m_TubeMeshes[i] != null)
            return m_TubeMeshes[i];
        return m_Tubes[i] != null && m_Tubes[i].TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
    }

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
    /// (Å from the loop's start) and the loop's pulse length (Å), so the pulse runs on from tube to tube. For its snake
    /// also the loop's place by length (<paramref name="rank"/>, 0 the longest; -1: it can't be a snake), its length (Å)
    /// and the capsid's centre (in the world).
    /// </summary>
    public void ShowLoop(int i, Color colour, float offset, float period, int rank = -1, float loopLength = 0f, Vector3 capsidCentre = default)
    {
        bool first = m_Colours == null;
        if (first)
        {
            m_Colours = new Color[count];
            m_Offsets = new float[count];
            m_Periods = new float[count];
            m_Ranks = Enumerable.Repeat(-1, count).ToArray();
            m_LoopLengths = new float[count];
            m_Centres = new Vector3[count];
        }
        m_Colours[i] = colour;
        m_Offsets[i] = offset;
        m_Periods[i] = Mathf.Max(1f, period);
        m_Ranks[i] = rank;
        m_LoopLengths[i] = Mathf.Max(1f, loopLength);
        m_Centres[i] = m_Tubes[i] != null ? m_Tubes[i].transform.InverseTransformPoint(capsidCentre) : Vector3.zero;
        // In a closed capsid now: its models, if it shows them, the detailed ones.
        if (first && ModelOf(s_Style) != null)
            ShowMeshes();
        if (IsSnake(i))
            m_Tubes[i].sharedMaterial = SnakeSkins.full;
        Apply(i, Application.isPlaying ? Time.time : 0f);
    }

    /// <summary>Whether tube <paramref name="i"/> is drawn as part of its loop's snake now.</summary>
    public bool IsSnake(int i) => s_Style == Style.Snakes && m_Ranks != null && m_Ranks[i] >= 0 && m_Tubes[i] != null && SnakeSkins.full != null;

    void Awake() => Remember();

    // The tubes' own meshes and material (once it has its tubes: a capsid's copy is given them after it is made).
    void Remember()
    {
        if (m_Filters != null && m_Filters.Length == m_Tubes.Length)
            return;
        m_Filters = new MeshFilter[m_Tubes.Length];
        m_TubeMeshes = new Mesh[m_Tubes.Length];
        for (int i = 0; i < m_Tubes.Length; i++)
        {
            if (m_Tubes[i] == null)
                continue;
            if (m_PulseMaterial == null)
                m_PulseMaterial = m_Tubes[i].sharedMaterial;
            if (m_Tubes[i].TryGetComponent(out m_Filters[i]))
                m_TubeMeshes[i] = m_Filters[i].sharedMesh;
        }
    }

    void OnEnable()
    {
        s_Enabled.Add(this);
        if (s_Style != Style.Pulses)
            ShowStyle();
    }

    void OnDisable() => s_Enabled.Remove(this);

    // Whether its tubes can be drawn as models: not HK97's capsomers (their tubes are chosen each Start).
    bool modelled => GetComponent<CapsomerTubes>() == null;

    // Tube i's mesh in this form: the tube itself (no form), the light model while the pentamer is loose, the
    // detailed one once its loops are known (it is in a closed capsid, its tubes meeting its neighbours').
    Mesh MeshFor(int i, HelixModels.Form? form)
    {
        var tube = m_TubeMeshes != null && i < m_TubeMeshes.Length ? m_TubeMeshes[i] : null;
        if (form is not HelixModels.Form f || !modelled)
            return tube;
        return HelixModels.Along(tube, f, PentamerCharges.k_UnitsPerAngstrom, detailed: m_Colours != null) ?? tube;
    }

    // While the pentamers assemble, their detailed models are made a tube a frame, so a capsid closing shows them at once.
    IEnumerator MakeDetailed(HelixModels.Form form)
    {
        yield return null; // not on the tap that chose the style, which makes the light ones
        for (int i = 0; i < count; i++)
        {
            if (ModelOf(s_Style) != form)
                yield break;
            if (m_TubeMeshes != null && i < m_TubeMeshes.Length && m_TubeMeshes[i] != null)
                HelixModels.Along(m_TubeMeshes[i], form, PentamerCharges.k_UnitsPerAngstrom, detailed: true);
            yield return null;
        }
    }

    // Each tube's mesh (the tube, or a model in its place) and material for the style, and how it shows now.
    void ShowStyle()
    {
        var form = ShowMeshes();
        if (form is HelixModels.Form made && m_Colours == null && Application.isPlaying && isActiveAndEnabled)
            StartCoroutine(MakeDetailed(made));
        if (m_Colours == null)
            return;
        float time = Application.isPlaying ? Time.time : 0f;
        for (int i = 0; i < count; i++)
        {
            if (m_Tubes[i] != null)
                m_Tubes[i].SetPropertyBlock(null); // what the style before set
            Apply(i, time);
        }
    }

    // Each tube's mesh and material for the style; returns the model's form, if any.
    HelixModels.Form? ShowMeshes()
    {
        Remember();
        var form = modelled ? ModelOf(s_Style) : null;
        var material = form != null ? HelixModels.TwoSided(m_PulseMaterial) : m_PulseMaterial;
        for (int i = 0; i < count; i++)
        {
            var tube = m_Tubes[i];
            if (tube == null)
                continue;
            if (m_Filters != null && i < m_Filters.Length && m_Filters[i] != null)
            {
                var mesh = MeshFor(i, form);
                if (mesh != null && m_Filters[i].sharedMesh != mesh)
                    m_Filters[i].sharedMesh = mesh;
            }
            var drawn = IsSnake(i) ? SnakeSkins.full : material;
            if (drawn != null && tube.sharedMaterial != drawn)
                tube.sharedMaterial = drawn;
        }
        return form;
    }

    void Update()
    {
        if (m_Colours == null)
            return;
        // Only tubes being drawn (a capsid further off draws simpler ones instead, see PolioCapsid).
        for (int i = 0; i < count; i++)
            if (m_Tubes[i] != null && m_Tubes[i].isVisible)
                Apply(i, Time.time);
    }

    void Apply(int i, float time)
    {
        var tube = m_Tubes[i];
        if (tube == null)
            return;
        s_Block ??= new MaterialPropertyBlock();
        if (IsSnake(i))
        {
            tube.GetPropertyBlock(s_Block);
            SnakeSkins.Show(s_Block, m_Ranks[i], m_Offsets[i], m_LoopLengths[i], SnakeSkins.k_Radius * PentamerCharges.k_UnitsPerAngstrom, m_Centres[i], time);
            tube.SetPropertyBlock(s_Block);
            return;
        }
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
        m_Filters = null; // its tubes' own meshes, read again
        if (Application.isPlaying && isActiveAndEnabled && s_Style != Style.Pulses)
            ShowStyle();
    }
}
