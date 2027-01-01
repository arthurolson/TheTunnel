using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A 3D movie's controls on its box itself (see <see cref="TunnelMovie"/>), apart from its menu: down the box's right
/// side, as whoever faces its front sees it, a strip of video buttons: ⏮ back to the start (Play again), ▶ play (Start,
/// or go on after a pause), ⏸ pause and, for the movies that have a speed (the Click reaction, the Piezo channel,
/// Tafamidis and transthyretin, Ribosome assembly and the two spike movies), ⏪ slower and ⏩ faster with the speed
/// between them. The one of ▶ and ⏸ that is happening is lit (green playing, amber paused), the other pressable.
/// For the movies that turn (Ribosome assembly and the two spike movies) a Turn slider runs along the bottom edge of the
/// box's front and turns the model round.
/// On a mixed reality box set into a wall both lie flat on the wall just outside the box's opening, facing into the
/// tunnel; on a free box they stand at its right and under it, facing whoever looks at it, and follow the box as it
/// moves. Each headset draws its own; every press goes to the movie's shared calls, so everyone sees the same movie,
/// connected or not. Atorvastatin orbitals, with nothing to play, has none.
/// It is built inside the movie menu's prefab (Tunnel > Movie > Build 3D Movie) and set free of the menu when the menu
/// is shown, so carrying the menu away leaves it on the box; it is shown and hidden with the menu.
/// </summary>
public class TunnelMovieTransport : MonoBehaviour
{
    [SerializeField]
    [Tooltip("The strip of video buttons (a canvas of its own), beside the box's right edge.")]
    RectTransform m_Strip;

    [SerializeField]
    [Tooltip("⏮: back to the start (Play again).")]
    Button m_RestartButton;

    [SerializeField]
    [Tooltip("▶: Start, or go on after a pause.")]
    Button m_PlayButton;

    [SerializeField]
    [Tooltip("⏸: pause.")]
    Button m_PauseButton;

    [SerializeField]
    [Tooltip("⏪: slower (the movie's Speed, a step down).")]
    Button m_SlowerButton;

    [SerializeField]
    [Tooltip("⏩: faster (the movie's Speed, a step up).")]
    Button m_FasterButton;

    [SerializeField]
    [Tooltip("The speed, between ⏪ and ⏩.")]
    TMP_Text m_SpeedText;

    [SerializeField]
    [Tooltip("The Turn slider's strip (a canvas of its own), along the box's bottom edge.")]
    RectTransform m_TurnStrip;

    [SerializeField]
    Slider m_TurnSlider;

    [SerializeField]
    TMP_Text m_TurnText;

    [SerializeField]
    [Tooltip("Room between the box's edge and the strips (meters).")]
    float m_Gap = 0.015f;

    [SerializeField]
    [Tooltip("How much ⏪ and ⏩ change the speed (percent).")]
    int m_SpeedStep = 10;

    [SerializeField]
    [Tooltip("The Turn slider's strip is as wide as the box's front, but no narrower or wider than these (meters).")]
    Vector2 m_TurnWidth = new(0.24f, 0.8f);

    static readonly Color k_Pressable = new(0.95f, 0.96f, 0.98f, 1f);
    static readonly Color k_Playing = new(0.45f, 1f, 0.5f, 1f);
    static readonly Color k_Paused = new(1f, 0.82f, 0.35f, 1f);
    static readonly Color k_Unavailable = new(0.95f, 0.96f, 0.98f, 0.28f);

    TunnelMovie m_Movie;
    bool m_Bound;
    Graphic[] m_RestartIcons, m_PlayIcons, m_PauseIcons, m_SlowerIcons, m_FasterIcons;
    int m_TurnShown = int.MinValue;
    string m_TurnFor;

    /// <summary>The movie these controls play.</summary>
    public TunnelMovie movie => m_Movie;

    /// <summary>The strip of video buttons (for tests: where it is, and whether it is out).</summary>
    public RectTransform strip => m_Strip;

    /// <summary>The Turn slider's strip (for tests).</summary>
    public RectTransform turnStrip => m_TurnStrip;

    /// <summary>The Turn slider (for tests).</summary>
    public Slider turnSlider => m_TurnSlider;

    /// <summary>The speed as the strip shows it (for tests).</summary>
    public string speedShown => m_SpeedText != null ? m_SpeedText.text : "";

    void Awake()
    {
        m_RestartIcons = Icons(m_RestartButton);
        m_PlayIcons = Icons(m_PlayButton);
        m_PauseIcons = Icons(m_PauseButton);
        m_SlowerIcons = Icons(m_SlowerButton);
        m_FasterIcons = Icons(m_FasterButton);
        m_RestartButton?.onClick.AddListener(Restart);
        m_PlayButton?.onClick.AddListener(Play);
        m_PauseButton?.onClick.AddListener(Pause);
        m_SlowerButton?.onClick.AddListener(() => StepSpeed(-m_SpeedStep));
        m_FasterButton?.onClick.AddListener(() => StepSpeed(m_SpeedStep));
        if (m_TurnSlider != null)
        {
            m_TurnSlider.wholeNumbers = true;
            m_TurnSlider.onValueChanged.AddListener(v => SetTurn(Mathf.RoundToInt(v)));
        }
    }

    // A button's symbol: the shapes under it named Icon (triangles and bars; see MovieBuilder).
    static Graphic[] Icons(Button button)
    {
        if (button == null)
            return new Graphic[0];
        var icons = new System.Collections.Generic.List<Graphic>();
        foreach (var g in button.GetComponentsInChildren<Graphic>(true))
            if (g != button.targetGraphic && g.name.StartsWith("Icon"))
                icons.Add(g);
        return icons.ToArray();
    }

    /// <summary>
    /// Made for this movie: set free of its menu (so carrying the menu leaves it on the box) and put beside the box.
    /// </summary>
    public void Bind(TunnelMovie movie)
    {
        m_Movie = movie;
        m_Bound = movie != null;
        if (transform.parent != null)
        {
            string menu = transform.parent.name;
            transform.SetParent(null, false);
            name = $"{menu.Replace(" 3D Movie Menu", "")} 3D Movie Box Controls";
        }
        m_TurnShown = int.MinValue;
        Refresh();
        Place();
    }

    #region Pressed

    /// <summary>⏮: back to the start (Play again), for everyone.</summary>
    public void Restart()
    {
        if (m_Movie == null || !m_Movie.canPlayAgain)
            return;
        Debug.Log($"[Movie] {m_Movie.name}: ⏮ on the box (Play again)");
        m_Movie.PlayAgain();
    }

    /// <summary>▶: Start if it hasn't started (or has ended), else go on after a pause, for everyone.</summary>
    public void Play()
    {
        if (m_Movie == null)
            return;
        var state = m_Movie.state;
        if (state == TunnelMovie.State.Paused)
        {
            Debug.Log($"[Movie] {m_Movie.name}: ▶ on the box (go on)");
            m_Movie.Play();
        }
        else if (state == TunnelMovie.State.Ready || state == TunnelMovie.State.Ended)
        {
            Debug.Log($"[Movie] {m_Movie.name}: ▶ on the box (Start)");
            m_Movie.StartMovie();
        }
    }

    /// <summary>⏸: pause, for everyone (everything in the box holds still; a slider can still move the movie along).</summary>
    public void Pause()
    {
        if (m_Movie == null || m_Movie.state != TunnelMovie.State.Playing)
            return;
        Debug.Log($"[Movie] {m_Movie.name}: ⏸ on the box");
        m_Movie.Pause();
    }

    /// <summary>⏪ and ⏩: the movie's shared Speed, this much slower or faster (percent), within its range.</summary>
    public void StepSpeed(int by)
    {
        if (!GetSpeed(out int value, out int min, out int max))
            return;
        int next = Mathf.Clamp(value + by, min, max);
        if (next == value)
            return;
        Debug.Log($"[Movie] {m_Movie.name}: {(by < 0 ? "⏪" : "⏩")} on the box, speed {value}% -> {next}%");
        SetSpeed(next);
    }

    #endregion

    #region The movies' own settings

    /// <summary>The movie's shared Speed (percent) and its range, for the movies that have one.</summary>
    public bool GetSpeed(out int value, out int min, out int max)
    {
        value = min = max = 0;
        var def = m_Movie != null ? m_Movie.definition : null;
        if (def == null)
            return false;
        if (def.clicks && m_Movie.TryGetComponent(out TunnelClick click))
        {
            value = click.Get(TunnelClick.Setting.Speed);
            (min, max) = TunnelClick.Range(TunnelClick.Setting.Speed);
            return true;
        }
        if (def.piezo && m_Movie.TryGetComponent(out TunnelPiezo piezo))
        {
            value = piezo.Get(TunnelPiezo.Setting.Speed);
            (min, max) = TunnelPiezo.Range(TunnelPiezo.Setting.Speed);
            return true;
        }
        if (def.transthyretin && m_Movie.TryGetComponent(out TunnelTransthyretin ttr))
        {
            value = ttr.Get(TunnelTransthyretin.Setting.Speed);
            (min, max) = TunnelTransthyretin.Range(TunnelTransthyretin.Setting.Speed);
            return true;
        }
        if (def.ribosome && m_Movie.TryGetComponent(out TunnelRibosome ribosome))
        {
            value = ribosome.Get(TunnelRibosome.Setting.Speed);
            (min, max) = TunnelRibosome.Range(TunnelRibosome.Setting.Speed);
            return true;
        }
        if (def.spike && m_Movie.TryGetComponent(out TunnelSpike spike))
        {
            value = spike.Get(TunnelSpike.Setting.Speed);
            (min, max) = TunnelSpike.Range(TunnelSpike.Setting.Speed);
            return true;
        }
        if (def.spring && m_Movie.TryGetComponent(out TunnelSpring spring))
        {
            value = spring.Get(TunnelSpring.Setting.Speed);
            (min, max) = TunnelSpring.Range(TunnelSpring.Setting.Speed);
            return true;
        }
        return false;
    }

    // Sets the movie's shared Speed (each movie's own Set goes to the host when connected).
    void SetSpeed(int value)
    {
        var def = m_Movie != null ? m_Movie.definition : null;
        if (def == null)
            return;
        if (def.clicks && m_Movie.TryGetComponent(out TunnelClick click))
            click.Set(TunnelClick.Setting.Speed, value);
        else if (def.piezo && m_Movie.TryGetComponent(out TunnelPiezo piezo))
            piezo.Set(TunnelPiezo.Setting.Speed, value);
        else if (def.transthyretin && m_Movie.TryGetComponent(out TunnelTransthyretin ttr))
            ttr.Set(TunnelTransthyretin.Setting.Speed, value);
        else if (def.ribosome && m_Movie.TryGetComponent(out TunnelRibosome ribosome))
            ribosome.Set(TunnelRibosome.Setting.Speed, value);
        else if (def.spike && m_Movie.TryGetComponent(out TunnelSpike spike))
            spike.Set(TunnelSpike.Setting.Speed, value);
        else if (def.spring && m_Movie.TryGetComponent(out TunnelSpring spring))
            spring.Set(TunnelSpring.Setting.Speed, value);
    }

    /// <summary>The movie's shared Turn (degrees) and its range, for the movies that turn.</summary>
    public bool GetTurn(out int value, out int min, out int max)
    {
        value = min = max = 0;
        var def = m_Movie != null ? m_Movie.definition : null;
        if (def == null)
            return false;
        if (def.ribosome && m_Movie.TryGetComponent(out TunnelRibosome ribosome))
        {
            value = ribosome.Get(TunnelRibosome.Setting.Turn);
            (min, max) = TunnelRibosome.Range(TunnelRibosome.Setting.Turn);
            return true;
        }
        if (def.spike && m_Movie.TryGetComponent(out TunnelSpike spike))
        {
            value = spike.Get(TunnelSpike.Setting.Turn);
            (min, max) = TunnelSpike.Range(TunnelSpike.Setting.Turn);
            return true;
        }
        if (def.spring && m_Movie.TryGetComponent(out TunnelSpring spring))
        {
            value = spring.Get(TunnelSpring.Setting.Turn);
            (min, max) = TunnelSpring.Range(TunnelSpring.Setting.Turn);
            return true;
        }
        return false;
    }

    /// <summary>The Turn slider on the box: turns the model round, for everyone.</summary>
    public void SetTurn(int degrees)
    {
        var def = m_Movie != null ? m_Movie.definition : null;
        if (def == null)
            return;
        if (def.ribosome && m_Movie.TryGetComponent(out TunnelRibosome ribosome))
            ribosome.Set(TunnelRibosome.Setting.Turn, degrees);
        else if (def.spike && m_Movie.TryGetComponent(out TunnelSpike spike))
            spike.Set(TunnelSpike.Setting.Turn, degrees);
        else if (def.spring && m_Movie.TryGetComponent(out TunnelSpring spring))
            spring.Set(TunnelSpring.Setting.Turn, degrees);
        SetText(m_TurnText, TurnLabel(degrees));
    }

    static string TurnLabel(int degrees) => $"Turn: {degrees}°";

    #endregion

    void Update()
    {
        // Set free of its menu, it goes when its box goes (the box can be despawned without its menu going first).
        if (m_Bound && m_Movie == null)
        {
            Destroy(gameObject);
            return;
        }
        Refresh();
    }

    void LateUpdate() => Place();

    /// <summary>What is out and what can be pressed, as the movie is now (and the Turn slider following a change made by someone else).</summary>
    public void Refresh()
    {
        if (m_Movie == null)
            return;
        var def = m_Movie.definition;
        bool playable = def != null && !def.showsOrbitals;
        SetActive(m_Strip, playable);
        bool turns = GetTurn(out int turn, out int turnMin, out int turnMax) && playable;
        SetActive(m_TurnStrip, turns);
        if (!playable)
            return;

        var state = m_Movie.state;
        bool ready = state == TunnelMovie.State.Ready || state == TunnelMovie.State.Ended;
        bool playing = state == TunnelMovie.State.Playing, paused = state == TunnelMovie.State.Paused;
        // The one happening is lit and not pressable; the other is pressable.
        SetButton(m_PlayButton, m_PlayIcons, ready || paused, playing ? k_Playing : ready || paused ? k_Pressable : k_Unavailable);
        SetButton(m_PauseButton, m_PauseIcons, playing, paused ? k_Paused : playing ? k_Pressable : k_Unavailable);
        bool again = m_Movie.canPlayAgain;
        SetButton(m_RestartButton, m_RestartIcons, again, again ? k_Pressable : k_Unavailable);

        bool hasSpeed = GetSpeed(out int speed, out int speedMin, out int speedMax);
        SetActive(m_SlowerButton, hasSpeed);
        SetActive(m_FasterButton, hasSpeed);
        SetActive(m_SpeedText, hasSpeed);
        if (hasSpeed)
        {
            SetButton(m_SlowerButton, m_SlowerIcons, speed > speedMin, speed > speedMin ? k_Pressable : k_Unavailable);
            SetButton(m_FasterButton, m_FasterIcons, speed < speedMax, speed < speedMax ? k_Pressable : k_Unavailable);
            SetText(m_SpeedText, $"{speed}%");
        }

        if (turns && m_TurnSlider != null)
        {
            // A new movie: the slider's range is its own.
            if (m_TurnFor != def.id)
            {
                m_TurnFor = def.id;
                m_TurnSlider.minValue = turnMin;
                m_TurnSlider.maxValue = turnMax;
                m_TurnShown = int.MinValue;
            }
            if (turn != m_TurnShown)
            {
                m_TurnShown = turn;
                m_TurnSlider.SetValueWithoutNotify(turn);
                SetText(m_TurnText, TurnLabel(turn));
            }
        }
    }

    /// <summary>
    /// Puts the strip beside the box's right edge and the Turn slider under its bottom edge (see
    /// <see cref="TunnelMovie.BoxControlPoses"/>), the slider as wide as the box's front.
    /// </summary>
    public void Place()
    {
        if (m_Movie == null || m_Strip == null)
            return;
        float stripHalfWidth = m_Strip.sizeDelta.x * m_Strip.localScale.x * 0.5f;
        float turnHalfHeight = m_TurnStrip != null ? m_TurnStrip.sizeDelta.y * m_TurnStrip.localScale.y * 0.5f : 0f;
        m_Movie.BoxControlPoses(stripHalfWidth, turnHalfHeight, m_Gap, out var right, out var bottom, out float frontWidth);
        m_Strip.SetPositionAndRotation(right.position, right.rotation);
        if (m_TurnStrip == null || !m_TurnStrip.gameObject.activeSelf)
            return;
        float scale = Mathf.Max(1e-6f, m_TurnStrip.localScale.x);
        float width = Mathf.Clamp(frontWidth, m_TurnWidth.x, m_TurnWidth.y) / scale;
        if (Mathf.Abs(m_TurnStrip.sizeDelta.x - width) > 0.5f)
            m_TurnStrip.sizeDelta = new Vector2(width, m_TurnStrip.sizeDelta.y);
        m_TurnStrip.SetPositionAndRotation(bottom.position, bottom.rotation);
    }

    static void SetButton(Button button, Graphic[] icons, bool pressable, Color colour)
    {
        if (button == null)
            return;
        if (button.interactable != pressable)
            button.interactable = pressable;
        foreach (var icon in icons)
            if (icon != null && icon.color != colour)
                icon.color = colour;
    }

    static void SetActive(Component thing, bool on)
    {
        if (thing != null && thing.gameObject.activeSelf != on)
            thing.gameObject.SetActive(on);
    }

    static void SetText(TMP_Text text, string value)
    {
        if (text != null && text.text != value)
            text.text = value;
    }

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build 3D Movie.</summary>
    public void Configure(RectTransform strip, Button restart, Button play, Button pause, Button slower, Button faster, TMP_Text speed,
        RectTransform turnStrip, Slider turn, TMP_Text turnText)
    {
        m_Strip = strip;
        m_RestartButton = restart;
        m_PlayButton = play;
        m_PauseButton = pause;
        m_SlowerButton = slower;
        m_FasterButton = faster;
        m_SpeedText = speed;
        m_TurnStrip = turnStrip;
        m_TurnSlider = turn;
        m_TurnText = turnText;
    }
#endif
}
