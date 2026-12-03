using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The TS Menu's Figure moves list, which opens beside the menu when someone presses New figure: one button per move
/// the figure knows (High jump, Broad jump), so the figure can do its moves when nobody can speak to it, for example
/// with the headset's microphone switched off. A line at the top says what to say instead ("figure broad jump"), or that
/// the microphone is off and how to turn it on, or that there is no figure yet. Opened and closed for everyone with the
/// rest of the menu (see <see cref="TunnelMenu"/>); the buttons are made by FigureBuilder, one per FigureMotion.
/// </summary>
public class FigureMoveMenu : MonoBehaviour
{
    [SerializeField]
    GameObject m_ListPanel;

    [SerializeField]
    TMP_Text m_StatusText;

    [SerializeField]
    [Tooltip("Closes the list (the TS Menu stays open).")]
    Button m_CloseButton;

    [SerializeField]
    [Tooltip("The words for each move, as FigureVoice hears them (filled in by FigureBuilder).")]
    string[] m_Phrases;

    string m_Shown;
    float m_NextCheck;

    /// <summary>The button that closes the list; the TS Menu listens to it.</summary>
    public Button closeButton => m_CloseButton;

    /// <summary>Whether the list is showing.</summary>
    public bool shown => m_ListPanel != null && m_ListPanel.activeSelf;

    /// <summary>Set by FigureBuilder.</summary>
    public void Configure(GameObject listPanel, TMP_Text status, Button close, string[] phrases)
    {
        m_ListPanel = listPanel;
        m_StatusText = status;
        m_CloseButton = close;
        m_Phrases = phrases;
    }

    public void ShowList(bool show)
    {
        if (m_ListPanel == null)
            return;
        m_ListPanel.SetActive(show);
        if (show)
        {
            m_Shown = null;
            m_NextCheck = 0f;
        }
    }

    void Update()
    {
        if (m_StatusText == null || m_ListPanel == null || !m_ListPanel.activeInHierarchy || Time.unscaledTime < m_NextCheck)
            return;
        m_NextCheck = Time.unscaledTime + 0.5f;
        string text = Status();
        if (text == m_Shown)
            return;
        m_Shown = text;
        m_StatusText.text = text;
    }

    /// <summary>The line at the top of the list now.</summary>
    public string Status()
    {
        var figure = FigureMotionPlayer.Chosen();
        if (figure == null)
            return "No figure yet: press New figure to call one up.";
        if (figure.playing)
            return $"The figure is doing its {figure.current.phrases[0]}.";
        if (FigureVoice.microphoneOff)
            return "<color=#FFB060>The headset's microphone is off</color>, so the figure can't hear you: press a move, " +
                "or turn the microphone on in the headset's privacy settings.";
        if (!string.IsNullOrEmpty(FigureVoice.unavailable))
            return "The figure can't hear on this headset: press a move.";
        var said = new StringBuilder("Press a move, or say ");
        if (m_Phrases != null)
            for (int i = 0; i < m_Phrases.Length; i++)
                said.Append(i == 0 ? "" : i == m_Phrases.Length - 1 ? " or " : ", ").Append($"\"figure {m_Phrases[i]}\"");
        return said.Append('.').ToString();
    }
}
