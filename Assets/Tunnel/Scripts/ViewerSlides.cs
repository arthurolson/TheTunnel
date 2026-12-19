using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The menu of a Viewer limited to a slide set (see <see cref="ViewerPanel.hasSlides"/>): a column of the slides'
/// headings beside the picture, on its right, top edges level. Tapping a heading shows that slide in the Viewer, for
/// everyone; the one showing is marked ► and bold. Its frame can be hidden and shown like any Viewer's (the menu bar's
/// "content only" button and the show frame button, see <see cref="ViewerContentOnly"/>), so it can be moved and
/// resized; while the frame shows, the menu bar keeps only its move handle, content only button and microphone, and
/// the keyboard stays hidden, so nothing else of the Viewer can be reached (the Viewer also refuses anything outside
/// the set).
/// Made at run time from the Viewer's own parts: the Show Frame canvas and the Images button. Log tag [Viewer].
/// </summary>
public class ViewerSlides : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Gap between the headings and the picture's right edge (meters).")]
    float m_Gap = 0.03f;

    [SerializeField]
    [Tooltip("A heading button's height (meters): big enough to read from the aisle.")]
    float m_RowHeight = 0.075f;

    [SerializeField]
    [Tooltip("A heading button's width, in its canvas units (as tall as the Viewer's Images button).")]
    float m_RowWidth = 380f;

    [SerializeField]
    [Tooltip("The gap when the frame shows (meters): clear of its right bar and corners.")]
    float m_FramedGap = 0.07f;

    // What a slide set keeps hidden while the frame shows: everything that reaches other media or closes the Viewer.
    static readonly string[] k_Kept =
    {
        "Menu Bar/Keyboard Button", "Menu Bar/Name Field", "Menu Bar/Close Button", "Menu Bar/Snap Button",
        "Menu Bar/Images Button", "Menu Bar/Videos Button", "Menu Bar/Spatial Images Button", "Menu Bar/Spatial Videos Button",
        "Menu Bar/Paste Button", "Menu Bar/Clear Button", "Menu Bar/Previous Button", "Menu Bar/Next Button",
        "Menu Bar/Media List", "Keyboard",
    };

    Transform[] m_KeptParts;
    // The parts this hid, to show again when the set is taken off.
    readonly List<GameObject> m_Hid = new();

    ViewerPanel m_Viewer;
    Transform m_Screen;
    RectTransform m_Canvas;
    readonly List<(Button button, TMP_Text label)> m_Rows = new();
    string m_Built;
    string m_Marked;
    float m_NextCheck;

    /// <summary>For tests: the headings on the menu, as shown (the one showing starts with ►).</summary>
    public List<string> headings
    {
        get
        {
            var list = new List<string>();
            foreach (var row in m_Rows)
                list.Add(row.label != null ? row.label.text : "");
            return list;
        }
    }

    /// <summary>For tests: whether any part of the Viewer that reaches other media (or closes it) shows.</summary>
    public bool anyKeptPartShows
    {
        get
        {
            Parts();
            foreach (var part in m_KeptParts)
                if (part != null && part.gameObject.activeInHierarchy)
                    return true;
            return false;
        }
    }

    /// <summary>For tests: whether the menu is out.</summary>
    public bool shown => m_Canvas != null && m_Canvas.gameObject.activeSelf;

    /// <summary>For tests: taps the heading at this place on the menu.</summary>
    public void Tap(int index)
    {
        if (index >= 0 && index < m_Rows.Count)
            m_Rows[index].button.onClick.Invoke();
    }

    void Awake()
    {
        m_Viewer = GetComponent<ViewerPanel>();
        m_Screen = transform.Find("Media");
    }

    void LateUpdate()
    {
        if (m_Viewer == null)
            return;
        // What the set and the slide showing are, four times a second (reading them makes strings).
        if (Time.unscaledTime >= m_NextCheck)
        {
            m_NextCheck = Time.unscaledTime + 0.25f;
            string text = m_Viewer.hasSlides && m_Viewer.hasContent ? m_Viewer.slidesText : "";
            if (text != m_Built)
                Build(text);
            if (m_Canvas != null && m_Canvas.gameObject.activeSelf)
            {
                string showing = m_Viewer.source;
                if (showing != m_Marked)
                    Mark(showing);
            }
        }
        KeepHidden(m_Viewer.hasSlides);
        if (m_Canvas != null && m_Canvas.gameObject.activeSelf)
            Place();
    }

    void Parts()
    {
        if (m_KeptParts != null)
            return;
        m_KeptParts = new Transform[k_Kept.Length];
        for (int i = 0; i < k_Kept.Length; i++)
            m_KeptParts[i] = transform.Find(k_Kept[i]);
    }

    // With a set, the parts that reach other media stay hidden (every frame: the Viewer's own menus may show them);
    // without one, those this hid come back.
    void KeepHidden(bool limited)
    {
        Parts();
        if (limited)
        {
            foreach (var part in m_KeptParts)
                if (part != null && part.gameObject.activeSelf)
                {
                    part.gameObject.SetActive(false);
                    if (!m_Hid.Contains(part.gameObject))
                        m_Hid.Add(part.gameObject);
                }
            return;
        }
        if (m_Hid.Count == 0)
            return;
        foreach (var go in m_Hid)
            if (go != null && go.name != "Media List") // (the list opens only when asked)
                go.SetActive(true);
        m_Hid.Clear();
    }

    void Build(string text)
    {
        m_Built = text;
        m_Marked = null;
        foreach (var row in m_Rows)
            if (row.button != null)
                Destroy(row.button.gameObject);
        m_Rows.Clear();
        var slides = ViewerPanel.ParseSlides(text);
        if (slides.Count == 0)
        {
            if (m_Canvas != null)
                m_Canvas.gameObject.SetActive(false);
            return;
        }
        if (m_Canvas == null && !MakeCanvas())
            return;
        var template = transform.Find("Menu Bar/Images Button") as RectTransform;
        if (template == null)
        {
            Debug.LogWarning("[Viewer] the slide set's menu has no button to copy (Menu Bar/Images Button)");
            return;
        }
        float height = template.rect.height;
        float spacing = height + 10f;
        m_Canvas.localScale = Vector3.one * (m_RowHeight / Mathf.Max(1f, height));
        m_Canvas.sizeDelta = new Vector2(m_RowWidth, spacing * slides.Count - 10f);
        for (int i = 0; i < slides.Count; i++)
        {
            var slide = slides[i];
            var copy = (RectTransform)Instantiate(template.gameObject, m_Canvas, false).transform;
            copy.name = $"Slide {i + 1}";
            copy.gameObject.SetActive(true);
            copy.anchorMin = copy.anchorMax = new Vector2(0.5f, 1f);
            copy.pivot = new Vector2(0.5f, 1f);
            copy.sizeDelta = new Vector2(m_RowWidth, height);
            copy.anchoredPosition = new Vector2(0f, -i * spacing);
            copy.localRotation = Quaternion.identity;
            copy.localScale = Vector3.one;
            // Its front and back fill the wider button.
            foreach (var part in copy.GetComponentsInChildren<RectTransform>(true))
                if (part != copy && (part.name == "Button Back" || part.name == "Button Front" || part.name == "MaskFill"))
                {
                    part.anchorMin = Vector2.zero;
                    part.anchorMax = Vector2.one;
                    part.offsetMin = part.offsetMax = Vector2.zero;
                }
            var button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() =>
            {
                Debug.Log($"[Viewer] slide chosen: {slide.heading} ({slide.name})");
                m_Viewer.ShowSlide(slide);
            });
            var label = copy.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(24f, 0f);
                label.rectTransform.offsetMax = new Vector2(-12f, 0f);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.richText = true;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.enableAutoSizing = false;
                label.fontSize = height * 0.42f;
                label.color = new Color(0.06f, 0.12f, 0.23f, 1f); // dark on the button's light blue
            }
            m_Rows.Add((button, label));
        }
        m_Canvas.gameObject.SetActive(true);
        Debug.Log($"[Viewer] slide set's menu: {slides.Count} headings");
    }

    // A canvas of its own (so a tap reaches it when the menu bar is hidden), scaled in Build to the rows' height.
    bool MakeCanvas()
    {
        var showFrame = transform.Find("Show Frame");
        var menuBar = transform.Find("Menu Bar");
        if (showFrame == null || menuBar == null)
        {
            Debug.LogWarning("[Viewer] the slide set's menu can't be made: no Show Frame or Menu Bar on this Viewer");
            return false;
        }
        var canvasObject = Instantiate(showFrame.gameObject, transform, false);
        canvasObject.name = "Slides Menu";
        foreach (Transform child in canvasObject.transform)
            Destroy(child.gameObject);
        m_Canvas = (RectTransform)canvasObject.transform;
        m_Canvas.localScale = menuBar.localScale;
        m_Canvas.pivot = new Vector2(0.5f, 0.5f);
        return true;
    }

    void Mark(string showing)
    {
        m_Marked = showing;
        var slides = ViewerPanel.ParseSlides(m_Built);
        for (int i = 0; i < m_Rows.Count && i < slides.Count; i++)
        {
            var label = m_Rows[i].label;
            if (label == null)
                continue;
            bool on = slides[i].name == showing;
            string text = on ? $"<b>►  {slides[i].heading}</b>" : $"     {slides[i].heading}";
            if (label.text != text)
                label.text = text;
        }
    }

    // On the picture's right, top edges level, a little in front of it.
    void Place()
    {
        if (m_Screen == null)
            return;
        Vector3 right = m_Screen.right, up = m_Screen.up, toViewer = -m_Screen.forward;
        Vector2 half = new Vector2(m_Screen.lossyScale.x, m_Screen.lossyScale.y) * 0.5f;
        Vector2 menuHalf = Vector2.Scale(m_Canvas.rect.size, m_Canvas.lossyScale) * 0.5f;
        float gap = m_Viewer.chromeHidden ? m_Gap : m_FramedGap;
        m_Canvas.SetPositionAndRotation(
            m_Screen.position + right * (half.x + gap + menuHalf.x) + up * (half.y - menuHalf.y) + toViewer * 0.005f,
            m_Screen.rotation);
    }
}
