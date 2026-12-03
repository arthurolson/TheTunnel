using UnityEngine;
using UnityEngine.UI;
using XRMultiplayer;

/// <summary>
/// A move's button in the TS Menu's Figure moves list (High jump, Broad jump): the figure you drive (or the one nearest
/// you) does the move, for everyone, as if you had said "figure high jump". Put on the button by FigureBuilder.
/// </summary>
[RequireComponent(typeof(Button))]
public class FigureMotionButton : MonoBehaviour
{
    [SerializeField]
    [Tooltip("The move's name, as in its FigureMotion (e.g. highjump).")]
    string m_Motion = "highjump";

    public void Configure(string motion) => m_Motion = motion;

    void Awake() => GetComponent<Button>().onClick.AddListener(Press);

    /// <summary>What pressing it does (tests call this).</summary>
    public void Press()
    {
        string result = FigureMotionPlayer.PlayOnChosen(m_Motion, "Figure button pressed");
        PlayerHudNotification.Instance?.ShowText(result, 2f);
    }
}
