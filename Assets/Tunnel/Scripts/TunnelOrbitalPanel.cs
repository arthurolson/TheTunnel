using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The orbital menu of the Atorvastatin orbitals movie (see <see cref="TunnelOrbitals"/>), beside the container on the
/// side away from the movie menu, while the movie is chosen and the container's 3D movie controls are shown. The
/// Orbital slider picks the orbital by its number (0 to the last, as in Mol*), and ◄ ► step one at a time, HOMO and
/// LUMO jump to the highest occupied and lowest empty one; its label says which it is (HOMO−2, LUMO+1), its energy (eV)
/// and whether it is occupied. The Isosurface level slider sets where the surfaces are drawn, ×0.5 to ×3 of Mol*'s level
/// (at ×1 they hold 85% of the orbital; higher draws them tighter round the atoms), and says the level in atomic
/// units. Its status says when an orbital is being worked out, and that a hand can turn the molecule.
/// Everything set here is set for everyone. Made by Tunnel > Movie > Build Orbitals.
/// </summary>
public class TunnelOrbitalPanel : MonoBehaviour
{
    [SerializeField]
    TMP_Text m_Title;

    [SerializeField]
    Slider m_OrbitalSlider;

    [SerializeField]
    TMP_Text m_OrbitalText;

    [SerializeField]
    Button m_Previous;

    [SerializeField]
    Button m_Next;

    [SerializeField]
    Button m_Homo;

    [SerializeField]
    Button m_Lumo;

    [SerializeField]
    Slider m_LevelSlider;

    [SerializeField]
    TMP_Text m_LevelText;

    [SerializeField]
    TMP_Text m_Status;

    [SerializeField]
    [Tooltip("The panel's width (meters).")]
    float m_Width = 0.25f;

    TunnelOrbitals m_Orbitals;
    int m_OrbitalShown = -1;
    float m_LevelShown = -1f;
    string m_RangeFor;
    // Set here a moment ago: the sliders don't follow the shared value until it has caught up.
    float m_OwnChangeUntil;

    public float width => m_Width;

    public TunnelOrbitals orbitals => m_Orbitals;

    public void Bind(TunnelOrbitals orbitals) => m_Orbitals = orbitals;

    void Awake()
    {
        m_Previous?.onClick.AddListener(() => Step(-1));
        m_Next?.onClick.AddListener(() => Step(1));
        m_Homo?.onClick.AddListener(() => Choose(m_Orbitals != null && m_Orbitals.data != null ? m_Orbitals.data.homo : 0));
        m_Lumo?.onClick.AddListener(() => Choose(m_Orbitals != null && m_Orbitals.data != null ? m_Orbitals.data.homo + 1 : 0));
        if (m_OrbitalSlider != null)
        {
            m_OrbitalSlider.wholeNumbers = true;
            m_OrbitalSlider.onValueChanged.AddListener(OnOrbitalMoved);
        }
        if (m_LevelSlider != null)
        {
            // In tenths: 5 to 30 is ×0.5 to ×3.
            m_LevelSlider.minValue = TunnelOrbitals.k_MinLevel * 10f;
            m_LevelSlider.maxValue = TunnelOrbitals.k_MaxLevel * 10f;
            m_LevelSlider.wholeNumbers = true;
            m_LevelSlider.SetValueWithoutNotify(TunnelOrbitals.k_DefaultLevel * 10f);
            m_LevelSlider.onValueChanged.AddListener(OnLevelMoved);
        }
    }

    /// <summary>Shows the orbital this many along (+1 the next, -1 the one before), for everyone.</summary>
    public void Step(int by)
    {
        if (m_Orbitals == null)
            return;
        Choose(m_Orbitals.orbital + by);
    }

    /// <summary>Shows this orbital (0-based), for everyone.</summary>
    public void Choose(int index)
    {
        if (m_Orbitals == null || m_Orbitals.data == null)
            return;
        index = Mathf.Clamp(index, 0, m_Orbitals.data.orbitals.Length - 1);
        m_Orbitals.SetOrbital(index);
        m_OrbitalShown = index;
        m_OwnChangeUntil = Time.unscaledTime + 0.5f;
        m_OrbitalSlider?.SetValueWithoutNotify(index);
        ShowOrbital(index);
    }

    void OnOrbitalMoved(float value)
    {
        if (m_Orbitals == null)
            return;
        m_OrbitalShown = Mathf.RoundToInt(value);
        m_OwnChangeUntil = Time.unscaledTime + 0.5f;
        m_Orbitals.SetOrbital(m_OrbitalShown);
        ShowOrbital(m_OrbitalShown);
    }

    void OnLevelMoved(float tenths)
    {
        if (m_Orbitals == null)
            return;
        m_LevelShown = tenths / 10f;
        m_OwnChangeUntil = Time.unscaledTime + 0.5f;
        m_Orbitals.SetLevel(m_LevelShown);
        ShowLevel(m_LevelShown);
    }

    void ShowOrbital(int index)
    {
        var d = m_Orbitals != null ? m_Orbitals.data : null;
        if (d == null || m_OrbitalText == null)
            return;
        var o = d.orbitals[index];
        string label = TunnelOrbitals.Label(index, d.homo);
        string occupied = o.occupancy > 0f ? "occupied" : "empty";
        string text = $"Orbital <b>{index}</b>  <b><color=#9CF>{label}</color></b>  <color=#AAA>{o.energy * 27.2114f:0.00} eV · {occupied}</color>";
        if (m_OrbitalText.text != text)
            m_OrbitalText.text = text;
    }

    void ShowLevel(float multiple)
    {
        if (m_LevelText == null || m_Orbitals == null)
            return;
        string absolute = "";
        if (m_Orbitals.upToDate)
        {
            float p = m_Orbitals.shownPositive, n = m_Orbitals.shownNegative;
            absolute = float.IsNaN(p) && float.IsNaN(n) ? "" : float.IsNaN(n) ? $"  <color=#AAA>+{p:0.000} a.u.</color>"
                : float.IsNaN(p) ? $"  <color=#AAA>{n:0.000} a.u.</color>" : $"  <color=#AAA>±{(p - n) * 0.5f:0.000} a.u.</color>";
        }
        string text = $"Isosurface level: <b>×{multiple:0.0}</b>{absolute}";
        if (m_LevelText.text != text)
            m_LevelText.text = text;
    }

    // The slider's range for the molecule shown (0 to its last orbital; its ticks are placed by the builder).
    void ShowRange()
    {
        var d = m_Orbitals.data;
        if (d == null || m_OrbitalSlider == null || m_RangeFor == d.name)
            return;
        m_RangeFor = d.name;
        m_OrbitalSlider.minValue = 0;
        m_OrbitalSlider.maxValue = d.orbitals.Length - 1;
        m_OrbitalShown = -1;
    }

    void Update()
    {
        if (m_Orbitals == null || m_Orbitals.data == null)
            return;
        ShowRange();
        var d = m_Orbitals.data;
        if (m_Title != null)
        {
            string title = $"{d.name} orbitals";
            if (m_Title.text != title)
                m_Title.text = title;
        }
        // The sliders follow a change made by another player (not their own, while the shared value catches up).
        bool own = Time.unscaledTime < m_OwnChangeUntil;
        int index = own && m_OrbitalShown >= 0 ? m_OrbitalShown : m_Orbitals.orbital;
        if (index != m_OrbitalShown)
        {
            m_OrbitalShown = index;
            m_OrbitalSlider?.SetValueWithoutNotify(index);
        }
        ShowOrbital(index);
        float level = own && m_LevelShown > 0f ? m_LevelShown : m_Orbitals.level;
        if (!Mathf.Approximately(level, m_LevelShown))
        {
            m_LevelShown = level;
            m_LevelSlider?.SetValueWithoutNotify(Mathf.Round(level * 10f));
        }
        ShowLevel(level);
        SetButton(m_Previous, "◄", index > 0);
        SetButton(m_Next, "►", index < d.orbitals.Length - 1);
        SetButton(m_Homo, index == d.homo ? "<color=#9CF>HOMO</color>" : "HOMO", d.homo >= 0);
        SetButton(m_Lumo, index == d.homo + 1 ? "<color=#9CF>LUMO</color>" : "LUMO", d.homo + 1 < d.orbitals.Length);
        if (m_Status != null)
        {
            string text = m_Orbitals.upToDate
                ? $"<color=#59F>■</color> positive  <color=#F44>■</color> negative   <color=#AAA>{m_Orbitals.shownTriangles:N0} triangles · {m_Orbitals.shownMilliseconds} ms</color>\n" +
                  "<color=#AAA>Take the molecule in a hand to turn it. Everyone sees the same orbital.</color>"
                : "<color=#FD6>Working out the orbital...</color>\n<color=#AAA>Take the molecule in a hand to turn it. Everyone sees the same orbital.</color>";
            if (m_Status.text != text)
                m_Status.text = text;
        }
    }

    static void SetButton(Button button, string text, bool interactable)
    {
        if (button == null)
            return;
        if (button.interactable != interactable)
            button.interactable = interactable;
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null && label.text != text)
            label.text = text;
    }

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build Orbitals.</summary>
    public void Configure(TMP_Text title, Slider orbital, TMP_Text orbitalText, Button previous, Button next, Button homo, Button lumo,
        Slider level, TMP_Text levelText, TMP_Text status, float width)
    {
        m_Title = title;
        m_OrbitalSlider = orbital;
        m_OrbitalText = orbitalText;
        m_Previous = previous;
        m_Next = next;
        m_Homo = homo;
        m_Lumo = lumo;
        m_LevelSlider = level;
        m_LevelText = levelText;
        m_Status = status;
        m_Width = width;
    }
#endif
}
