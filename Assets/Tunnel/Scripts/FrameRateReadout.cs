using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// The headset's frame rate, shown under the Gravity button over the right palm: frames per second over the last half
/// second, against the display's own rate (green when it keeps up, yellow below 95%, red below 80%), and the slowest
/// frame in that time. Every 10 seconds the same is written to the log as [FPS], so how each activity runs can be read
/// back afterwards with adb logcat. Each headset measures its own frames; nothing is shared.
/// </summary>
public class FrameRateReadout : MonoBehaviour
{
    [SerializeField]
    TMP_Text m_Label;

    [SerializeField]
    [Tooltip("How often the palm readout changes (seconds).")]
    float m_LabelInterval = 0.5f;

    [SerializeField]
    [Tooltip("How often a summary is written to the log (seconds).")]
    float m_LogInterval = 10f;

    static readonly List<XRDisplaySubsystem> s_Displays = new();

    int m_Frames;
    float m_Time;
    float m_Slowest;

    int m_LogFrames;
    float m_LogTime;
    float m_LogSlowest;
    float m_LogLowest = float.MaxValue;

    /// <summary>The label the readout writes to.</summary>
    public TMP_Text label
    {
        get => m_Label;
        set => m_Label = value;
    }

    /// <summary>The headset display's refresh rate (72, 90, 120 Hz), or 0 when there's no headset (the Editor).</summary>
    public static float displayRate
    {
        get
        {
            SubsystemManager.GetSubsystems(s_Displays);
            foreach (var display in s_Displays)
            {
                if (display.running && display.TryGetDisplayRefreshRate(out float rate) && rate > 0f)
                    return rate;
            }
            return 0f;
        }
    }

    /// <summary>
    /// Puts a frame rate line on a palm canvas, under <paramref name="above"/>, in the style of
    /// <paramref name="style"/>, and adds the readout to <paramref name="owner"/> (which stays active, so the
    /// measuring and logging go on while the palm is turned away).
    /// </summary>
    public static FrameRateReadout AddTo(GameObject owner, RectTransform canvas, RectTransform above, TMP_Text style)
    {
        if (owner == null || canvas == null)
            return null;

        var labelObject = new GameObject("Frame Rate", typeof(RectTransform));
        var rect = (RectTransform)labelObject.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        float width = canvas.rect.width > 1f ? canvas.rect.width - 10f : 210f;
        const float height = 56f;
        rect.sizeDelta = new Vector2(width, height);
        float top = canvas.rect.height * 0.5f;
        if (above != null)
            top = above.anchoredPosition.y - above.rect.height * above.localScale.y * 0.5f;
        rect.anchoredPosition = new Vector2(0f, top - 6f - height * 0.5f);

        var text = labelObject.AddComponent<TextMeshProUGUI>();
        if (style != null)
        {
            text.font = style.font;
            text.fontSharedMaterial = style.fontSharedMaterial;
            // The button's text is scaled up inside the button, so match the size it shows at, a little smaller.
            float scale = canvas.lossyScale.y > 0f ? style.transform.lossyScale.y / canvas.lossyScale.y : 1f;
            text.fontSize = style.fontSize * scale * 0.8f;
            text.color = style.color;
        }
        else
        {
            text.fontSize = 22f;
        }
        text.enableAutoSizing = false;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.richText = true;
        text.text = "… fps";

        // The canvas grows to hold the line (it's centred on the palm, so it grows both ways).
        float bottom = rect.anchoredPosition.y - height * 0.5f - 4f;
        canvas.sizeDelta = new Vector2(canvas.sizeDelta.x, Mathf.Max(canvas.sizeDelta.y, 2f * Mathf.Abs(bottom)));

        var readout = owner.GetComponent<FrameRateReadout>() ?? owner.AddComponent<FrameRateReadout>();
        readout.m_Label = text;
        return readout;
    }

    /// <summary>What the palm shows: the rate in colour, out of the display's rate, then the slowest frame.</summary>
    public static string Text(float fps, float display, float slowestSeconds)
    {
        string colour = display <= 0f ? "#FFFFFF" : fps >= display * 0.95f ? "#5CE65C" : fps >= display * 0.8f ? "#FFD24D" : "#FF5C5C";
        string of = display > 0f ? $" of {display:0}" : "";
        return $"<color={colour}>{fps:0} fps</color>{of}\n<size=75%>slowest frame {slowestSeconds * 1000f:0} ms</size>";
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f)
            return;

        m_Frames++;
        m_Time += dt;
        m_Slowest = Mathf.Max(m_Slowest, dt);
        m_LogFrames++;
        m_LogTime += dt;
        m_LogSlowest = Mathf.Max(m_LogSlowest, dt);

        if (m_Time >= m_LabelInterval)
        {
            float fps = m_Frames / m_Time;
            m_LogLowest = Mathf.Min(m_LogLowest, fps);
            if (m_Label != null)
                m_Label.text = Text(fps, displayRate, m_Slowest);
            m_Frames = 0;
            m_Time = 0f;
            m_Slowest = 0f;
        }

        if (m_LogTime >= m_LogInterval)
        {
            float lowest = m_LogLowest == float.MaxValue ? m_LogFrames / m_LogTime : m_LogLowest;
            float display = displayRate;
            string of = display > 0f ? $" (display {display:0} Hz)" : "";
            Debug.Log($"[FPS] {m_LogFrames / m_LogTime:0.0} fps over {m_LogTime:0} s{of}, " +
                $"lowest half second {lowest:0} fps, slowest frame {m_LogSlowest * 1000f:0} ms");
            ResetLog();
        }
    }

    // Time away (headset off, the app in the background) isn't a slow frame: start counting again.
    void OnApplicationPause(bool paused)
    {
        if (paused)
            return;
        m_Frames = 0;
        m_Time = 0f;
        m_Slowest = 0f;
        ResetLog();
    }

    void ResetLog()
    {
        m_LogFrames = 0;
        m_LogTime = 0f;
        m_LogSlowest = 0f;
        m_LogLowest = float.MaxValue;
    }
}
