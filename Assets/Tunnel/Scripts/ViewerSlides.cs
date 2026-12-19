using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The menu of a Viewer limited to a slide set (see <see cref="ViewerPanel.hasSlides"/>): a column of the slides'
/// headings beside the picture, on its right, top edges level. Tapping a heading shows that slide in the Viewer, for
/// everyone; the one showing is marked ► and bold. Nothing else of the Viewer can be reached: its frame, lists,
/// keyboard and show frame button stay hidden (see <see cref="ViewerContentOnly"/>).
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
        if (m_Canvas != null && m_Canvas.gameObject.activeSelf)
            Place();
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
        m_Canvas.SetPositionAndRotation(
            m_Screen.position + right * (half.x + m_Gap + menuHalf.x) + up * (half.y - menuHalf.y) + toViewer * 0.005f,
            m_Screen.rotation);
    }
}
