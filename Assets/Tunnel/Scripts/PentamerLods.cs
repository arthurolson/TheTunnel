using UnityEngine;

/// <summary>
/// A capped pentamer's simpler shapes, for a closed capsid seen from further off (see <see cref="PolioCapsid"/>): its
/// plate alone (the protein under it can't be seen in a closed capsid) and its five tubes, each at two levels of
/// detail: middle (a few hundred triangles a tube) and far (a few dozen). The tubes' u is the same ångströms from
/// their + ends as the full tubes', so a loop's pulse runs along them too. Meshes only, in the pentamer's own frame
/// (as its full tubes are); nothing here is drawn on the pentamer itself. Made by Tunnel > Movie > Build Pentamer
/// Assembly.
/// </summary>
public class PentamerLods : MonoBehaviour
{
    [SerializeField, Tooltip("The plate, middle and far detail.")]
    Mesh m_PlateMiddle, m_PlateFar;

    [SerializeField, Tooltip("The tubes (in the order of PentamerTubes), middle and far detail.")]
    Mesh[] m_TubesMiddle = new Mesh[0], m_TubesFar = new Mesh[0];

    /// <summary>The two simpler levels: 1 middle, 2 far.</summary>
    public const int k_Levels = 2;

    /// <summary>The plate at a level (1 middle, 2 far).</summary>
    public Mesh Plate(int level) => level <= 1 ? m_PlateMiddle : m_PlateFar;

    /// <summary>Tube <paramref name="i"/> at a level (1 middle, 2 far), or null.</summary>
    public Mesh Tube(int level, int i)
    {
        var tubes = level <= 1 ? m_TubesMiddle : m_TubesFar;
        return tubes != null && i >= 0 && i < tubes.Length ? tubes[i] : null;
    }

    /// <summary>Whether it has every mesh for <paramref name="tubes"/> tubes.</summary>
    public bool Complete(int tubes) => m_PlateMiddle != null && m_PlateFar != null && m_TubesMiddle != null && m_TubesFar != null
        && m_TubesMiddle.Length == tubes && m_TubesFar.Length == tubes && System.Array.TrueForAll(m_TubesMiddle, m => m != null)
        && System.Array.TrueForAll(m_TubesFar, m => m != null);

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Pentamer Assembly.</summary>
    public void Configure(Mesh plateMiddle, Mesh plateFar, Mesh[] tubesMiddle, Mesh[] tubesFar)
    {
        m_PlateMiddle = plateMiddle;
        m_PlateFar = plateFar;
        m_TubesMiddle = tubesMiddle;
        m_TubesFar = tubesFar;
    }
#endif
}
