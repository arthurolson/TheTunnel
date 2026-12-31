using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;

/// <summary>
/// A container's 3D movie menu (see <see cref="TunnelMovie"/>), shown beside the container. Its top row chooses the
/// movie from every one there is (the four built in, Antibody action, Ligand binding, Atorvastatin orbitals and
/// Poliovirus assembly, then
/// those people made), with ◄
/// and ► (or a tap on the name for the next); choosing another while one plays stops it. Under it, New movie... opens
/// the New movie menu beside this one, for everyone (see <see cref="TunnelNewMoviePanel"/>), and Delete movie deletes
/// the movie chosen, for everyone, if someone made it (a second tap confirms; the built-in two can't be deleted). The
/// picker shows each movie's magnification (Ligand binding ×20); choosing a movie sets the Molecules list's Magnification to it, and
/// when molecules in the container are at another size the status says so ("EGFR here is ×10; this movie is ×20") and
/// Match size, between New movie... and Delete, makes them the movie's size for everyone (before Start). Then Start,
/// Pause, Play, Play again
/// (everything bound lets go, and after a 5 second countdown it starts again from the starting state), Show binding
/// sites (the capture spheres, in Ligand binding), a slider for the binding sites' diameter (2% to 30% of each
/// capsid's) in Antibody action or the capture radius (2 to 30 Å) in Ligand binding, the binding time (10 s to 1 min,
/// how long each antibody or ligand stays bound) and Save starting state (which asks for a name on its keyboard,
/// then saves; the name offered is the movie's). Its status shows what is happening, what is in the container (viruses
/// and antibodies, or EGFRs and ligands), and the latest message.
/// With Atorvastatin orbitals chosen, Start, Pause, Play, Play again, the sites and both sliders don't apply and are
/// greyed; the status says which orbital is shown, chosen on the orbital menu (see <see cref="TunnelOrbitalPanel"/>).
/// With Poliovirus assembly chosen, the sliders are the charges' size and how long a new edge holds fast, and its own
/// menu stands beside this one: Original or Capped (12 plain pentamers, or 12 each with its own pattern of tubes), with
/// Capped how their tubes are drawn (Pulses, DNA, RNA or ssRNA models in their place, or Snakes: see <see cref="PentamerTubes"/>), Add
/// pentamer, Charge length and Magnet strength, and Box or Sphere (the container they assemble in, changed for a new
/// one in its place; see <see cref="PentamerAssembly"/>). HK97 assembly and Chiral separation have the same menu. Under
/// it is the movie's leaderboard (see <see cref="AssemblyLeaderboard"/>): its header shows the best time, Original or
/// Capped as chosen, and a tap opens it to the best runs (Chiral separation: each kind's capsid with its own time,
/// loops and longest tube); it opens by itself when a run finishes.
/// Anyone can take it by the bar along its top and move it, for everyone; let go of within 25 cm of a flat tunnel
/// wall, it lies flat on the wall, like a sign. Hiding the controls (TS Menu > Containers) and showing them again
/// puts it back beside the container.
/// Made by Tunnel > Movie > Build 3D Movie.
/// </summary>
public class TunnelMoviePanel : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Shows the movie chosen; a tap chooses the next.")]
    Button m_ScenarioRow;

    [SerializeField]
    [Tooltip("Chooses the movie before this one in the list.")]
    Button m_PrevMovieButton;

    [SerializeField]
    [Tooltip("Chooses the movie after this one in the list.")]
    Button m_NextMovieButton;

    [SerializeField]
    [Tooltip("Opens the New movie menu beside this one.")]
    Button m_NewMovieRow;

    [SerializeField]
    [Tooltip("Deletes the movie chosen, if someone made it (a second tap confirms).")]
    Button m_DeleteMovieRow;

    [SerializeField]
    [Tooltip("Match size: makes the molecules in the container the movie's magnification, for everyone.")]
    Button m_MatchSizeRow;

    [SerializeField]
    [Tooltip("The New movie menu (made by Tunnel > Movie > Build 3D Movie).")]
    TunnelNewMoviePanel m_NewMoviePrefab;

    [SerializeField]
    Button m_StartRow;

    [SerializeField]
    Button m_PauseRow;

    [SerializeField]
    Button m_PlayRow;

    [SerializeField]
    Button m_SitesRow;

    [SerializeField]
    Button m_SaveRow;

    [SerializeField]
    Button m_PlayAgainRow;

    [SerializeField]
    Slider m_BindingTimeSlider;

    [SerializeField]
    TMP_Text m_BindingTimeText;

    [SerializeField]
    [Tooltip("What hands take it by: the bar along its top.")]
    XRGrabInteractable m_Grab;

    [SerializeField]
    [Tooltip("Room the bar takes above the canvas (meters).")]
    float m_BarSpace = 0.035f;

    [SerializeField]
    [Tooltip("Poliovirus assembly's own menu beside this one (shown only for that movie).")]
    GameObject m_AssemblyMenu;

    [SerializeField]
    Button m_OriginalRow, m_CappedRow, m_AddPieceRow, m_CapsidArrayRow;

    [SerializeField]
    Button[] m_TubeRows = new Button[0]; // Pulses, DNA, RNA, ssRNA, Snakes (PentamerTubes.Style, in order)

    [SerializeField]
    Button m_BoxRow, m_SphereRow;

    [SerializeField]
    [Tooltip("The assembly movies' leaderboard under their menu: its header row (a tap opens or closes it).")]
    Button m_LeaderboardRow;

    [SerializeField]
    [Tooltip("The leaderboard's runs, under its header (out while it is open).")]
    GameObject m_LeaderboardBody;

    [SerializeField]
    TMP_Text m_LeaderboardText;

    // Whether this headset has the leaderboard open, and the newest run it has seen on the board of the assembly it showed.
    bool m_LeaderboardOpen;
    string m_LatestSeen;
    PentamerAssembly m_LatestSeenOn;

    [SerializeField]
    Slider m_ChargeLengthSlider, m_MagnetStrengthSlider;

    [SerializeField]
    TMP_Text m_ChargeLengthText, m_MagnetStrengthText;

    float m_ChargeLengthShown = -1f, m_MagnetStrengthShown = -1f;

    [SerializeField]
    [Tooltip("The Click reaction's own menu beside this one (shown only for that movie): how many azides, alkynes and copper pairs, and how fast.")]
    GameObject m_ClickMenu;

    [SerializeField]
    [Tooltip("The Click menu's sliders and their labels, in the order of TunnelClick.Setting: azides, alkynes, copper pairs, speed.")]
    Slider[] m_ClickSliders = new Slider[0];

    [SerializeField]
    TMP_Text[] m_ClickTexts = new TMP_Text[0];

    readonly int[] m_ClickShown = { -1, -1, -1, -1 };

    [SerializeField]
    [Tooltip("The Piezo channel's own menu beside this one (shown only for that movie): the membrane's tension, how many ions, how fast, and where the cut is.")]
    GameObject m_PiezoMenu;

    [SerializeField]
    [Tooltip("The Piezo menu's sliders and their labels, in the order of TunnelPiezo.Setting: tension, ions, speed, cut.")]
    Slider[] m_PiezoSliders = new Slider[0];

    [SerializeField]
    TMP_Text[] m_PiezoTexts = new TMP_Text[0];

    readonly int[] m_PiezoShown = { -1, -1, -1, -1 };

    [SerializeField]
    [Tooltip("Tafamidis and transthyretin's own menu beside this one (shown only for that movie): how much transthyretin and tafamidis, how easily it falls apart, and how fast.")]
    GameObject m_TransthyretinMenu;

    [SerializeField]
    [Tooltip("The Transthyretin menu's sliders and their labels, in the order of TunnelTransthyretin.Setting.")]
    Slider[] m_TransthyretinSliders = new Slider[0];

    [SerializeField]
    TMP_Text[] m_TransthyretinTexts = new TMP_Text[0];

    readonly int[] m_TransthyretinShown = { -1, -1, -1, -1 };

    [SerializeField]
    [Tooltip("Ribosome assembly's own menu beside this one (shown only for that movie): the step, how fast Start goes through the steps, and the turn.")]
    GameObject m_RibosomeMenu;

    [SerializeField]
    [Tooltip("The Ribosome menu's sliders and their labels, in the order of TunnelRibosome.Setting.")]
    Slider[] m_RibosomeSliders = new Slider[0];

    [SerializeField]
    TMP_Text[] m_RibosomeTexts = new TMP_Text[0];

    readonly int[] m_RibosomeShown = { -1, -1, int.MinValue };

    [SerializeField]
    [Tooltip("Spike: locked or sprung's own menu beside this one (shown only for that movie): the prolines, how many spikes and antibodies, how fast, and the turn.")]
    GameObject m_SpikeMenu;

    [SerializeField]
    [Tooltip("The Spike menu's sliders and their labels, in the order of TunnelSpike.Setting.")]
    Slider[] m_SpikeSliders = new Slider[0];

    [SerializeField]
    TMP_Text[] m_SpikeTexts = new TMP_Text[0];

    readonly int[] m_SpikeShown = { -1, -1, -1, -1, int.MinValue };
    bool m_SpikeAntibodiesShown;

    [SerializeField]
    [Tooltip("Spike: the spring, close up's own menu beside this one (shown only for that movie): the prolines, how far along the spring is, how fast, the turn, and the antibody.")]
    GameObject m_SpringMenu;

    [SerializeField]
    [Tooltip("The Spring menu's sliders and their labels, in the order of TunnelSpring.Setting.")]
    Slider[] m_SpringSliders = new Slider[0];

    [SerializeField]
    TMP_Text[] m_SpringTexts = new TMP_Text[0];

    [SerializeField]
    [Tooltip("The Spring menu's Antibody button: shows the antibody that binds S2's first shape, or hides it.")]
    Button m_SpringAntibodyRow;

    readonly int[] m_SpringShown = { -1, -1, -1, int.MinValue };

    [SerializeField]
    Slider m_DiameterSlider;

    [SerializeField]
    TMP_Text m_DiameterText;

    [SerializeField]
    TMP_Text m_Title;

    [SerializeField]
    TMP_Text m_Status;

    [SerializeField]
    XRKeyboard m_Keyboard;

    [SerializeField]
    [Tooltip("The panel's height (meters).")]
    float m_Height = 0.2f;

    [SerializeField]
    [Tooltip("The panel's width (meters).")]
    float m_Width = 0.25f;

    TunnelMovie m_Movie;
    MovieSnapshot m_Saving;
    bool m_SavingAtStart;
    string m_Note = "";
    float m_NextRefresh;
    float m_DiameterShown = -1f;
    float m_BindingTimeShown = -1f;
    string m_MovieShown;
    bool m_PocketShown;
    TunnelNewMoviePanel m_NewMovie;
    string m_DeleteArmedFor;
    float m_DeleteArmedUntil;
    bool m_Holding;
    float m_OwnPoseUntil;
    float m_NextShare;

    public float height => m_Height;

    public float width => m_Width;

    /// <summary>Its whole height, the bar included (meters).</summary>
    public float totalHeight => m_Height + m_BarSpace;

    /// <summary>How far the middle of the whole menu (bar included) is above the canvas's middle (meters).</summary>
    public float centreOffset => m_BarSpace * 0.5f;

    /// <summary>How far its back is behind its face (meters): on a wall, the back is just off the wall.</summary>
    public float back => 0.012f;

    /// <summary>Whether a hand on this headset holds it.</summary>
    public bool held => m_Holding;

    /// <summary>
    /// Whether this headset places it itself: while held here, and a moment after letting go (until everyone's
    /// shared place for it has caught up).
    /// </summary>
    public bool ownPose => m_Holding || Time.unscaledTime < m_OwnPoseUntil;

    /// <summary>Whether its keyboard is out for a name (the panel then stays put).</summary>
    public bool typing => m_Saving != null && m_Keyboard != null && m_Keyboard.isOpen;

    public void Bind(TunnelMovie movie)
    {
        m_Movie = movie;
        m_Movie.PlacePanel(true);
    }

    /// <summary>Its New movie menu, once it has been opened on this headset.</summary>
    public TunnelNewMoviePanel newMovieMenu => m_NewMovie;

    /// <summary>Along the menu, the way away from its container (where the New movie menu goes).</summary>
    public Vector3 awayFromContainer
    {
        get
        {
            var right = transform.right;
            var container = m_Movie != null ? m_Movie.container : null;
            if (container == null)
                return -right;
            return Vector3.Dot(transform.position - container.transform.position, right) >= 0f ? right : -right;
        }
    }

    void Awake()
    {
        m_ScenarioRow?.onClick.AddListener(() => StepMovie(1));
        m_PrevMovieButton?.onClick.AddListener(() => StepMovie(-1));
        m_NextMovieButton?.onClick.AddListener(() => StepMovie(1));
        m_NewMovieRow?.onClick.AddListener(ToggleNewMovie);
        m_DeleteMovieRow?.onClick.AddListener(DeleteMovie);
        m_MatchSizeRow?.onClick.AddListener(() => m_Movie?.MatchSize());
        m_StartRow?.onClick.AddListener(() => m_Movie?.StartMovie());
        m_PauseRow?.onClick.AddListener(() => m_Movie?.Pause());
        m_PlayRow?.onClick.AddListener(() => m_Movie?.Play());
        m_SitesRow?.onClick.AddListener(() => m_Movie?.SetShowSites(!m_Movie.showSites));
        m_SaveRow?.onClick.AddListener(StartSaving);
        m_PlayAgainRow?.onClick.AddListener(() => m_Movie?.PlayAgain());
        m_OriginalRow?.onClick.AddListener(() => Assembly()?.SetCapped(false));
        m_CappedRow?.onClick.AddListener(() => Assembly()?.SetCapped(true));
        for (int i = 0; i < m_TubeRows.Length; i++)
        {
            var value = (PentamerTubes.Style)i;
            m_TubeRows[i]?.onClick.AddListener(() => Assembly()?.SetTubes(value));
        }
        m_AddPieceRow?.onClick.AddListener(() => m_Movie?.AddAssemblyPiece());
        m_CapsidArrayRow?.onClick.AddListener(() => m_Movie?.LayOutCapsidArray());
        m_BoxRow?.onClick.AddListener(() => Assembly()?.SetContainerShape(TunnelContainer.Shape.Box));
        m_SphereRow?.onClick.AddListener(() => Assembly()?.SetContainerShape(TunnelContainer.Shape.Sphere));
        m_LeaderboardRow?.onClick.AddListener(() => m_LeaderboardOpen = !m_LeaderboardOpen);
        if (m_ChargeLengthSlider != null)
        {
            // Whole percent of a pentamer's width.
            m_ChargeLengthSlider.minValue = PentamerAssembly.k_MinChargeLength * 100f;
            m_ChargeLengthSlider.maxValue = PentamerAssembly.k_MaxChargeLength * 100f;
            m_ChargeLengthSlider.wholeNumbers = true;
            m_ChargeLengthSlider.SetValueWithoutNotify(PentamerCharges.k_DefaultChargeLength * 100f);
            m_ChargeLengthSlider.onValueChanged.AddListener(v => Assembly()?.SetChargeLength(v / 100f));
        }
        if (m_MagnetStrengthSlider != null)
        {
            // Percent of the magnets' usual strength, in steps of 5.
            m_MagnetStrengthSlider.minValue = PentamerAssembly.k_MinMagnetStrength * 20f;
            m_MagnetStrengthSlider.maxValue = PentamerAssembly.k_MaxMagnetStrength * 20f;
            m_MagnetStrengthSlider.wholeNumbers = true;
            m_MagnetStrengthSlider.SetValueWithoutNotify(20f);
            m_MagnetStrengthSlider.onValueChanged.AddListener(v => Assembly()?.SetMagnetStrength(v / 20f));
        }
        for (int i = 0; i < m_ClickSliders.Length; i++)
        {
            var slider = m_ClickSliders[i];
            if (slider == null)
                continue;
            var setting = (TunnelClick.Setting)i;
            var (min, max) = TunnelClick.Range(setting);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(v => Click()?.Set(setting, Mathf.RoundToInt(v)));
        }
        for (int i = 0; i < m_PiezoSliders.Length; i++)
        {
            var slider = m_PiezoSliders[i];
            if (slider == null)
                continue;
            var setting = (TunnelPiezo.Setting)i;
            var (min, max) = TunnelPiezo.Range(setting);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(v => Piezo()?.Set(setting, Mathf.RoundToInt(v)));
        }
        for (int i = 0; i < m_TransthyretinSliders.Length; i++)
        {
            var slider = m_TransthyretinSliders[i];
            if (slider == null)
                continue;
            var setting = (TunnelTransthyretin.Setting)i;
            var (min, max) = TunnelTransthyretin.Range(setting);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(v => Transthyretin()?.Set(setting, Mathf.RoundToInt(v)));
        }
        for (int i = 0; i < m_RibosomeSliders.Length; i++)
        {
            var slider = m_RibosomeSliders[i];
            if (slider == null)
                continue;
            var setting = (TunnelRibosome.Setting)i;
            var (min, max) = TunnelRibosome.Range(setting);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(v => Ribosome()?.Set(setting, Mathf.RoundToInt(v)));
        }
        for (int i = 0; i < m_SpikeSliders.Length; i++)
        {
            var slider = m_SpikeSliders[i];
            if (slider == null)
                continue;
            var setting = (TunnelSpike.Setting)i;
            var (min, max) = TunnelSpike.Range(setting);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(v => Spike()?.Set(setting, Mathf.RoundToInt(v)));
        }
        for (int i = 0; i < m_SpringSliders.Length; i++)
        {
            var slider = m_SpringSliders[i];
            if (slider == null)
                continue;
            var setting = (TunnelSpring.Setting)i;
            var (min, max) = TunnelSpring.Range(setting);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(v => Spring()?.SetByHand(setting, Mathf.RoundToInt(v)));
        }
        m_SpringAntibodyRow?.onClick.AddListener(() =>
        {
            var spring = Spring();
            spring?.SetAntibody(!spring.antibodyShown);
        });
        if (m_BindingTimeSlider != null)
        {
            // Whole seconds.
            m_BindingTimeSlider.minValue = TunnelMovie.k_MinBindingTime;
            m_BindingTimeSlider.maxValue = TunnelMovie.k_MaxBindingTime;
            m_BindingTimeSlider.wholeNumbers = true;
            m_BindingTimeSlider.SetValueWithoutNotify(TunnelMovie.k_DefaultBindingTime);
            m_BindingTimeSlider.onValueChanged.AddListener(OnBindingTimeMoved);
        }
        if (m_Grab != null)
        {
            m_Grab.firstSelectEntered.AddListener(OnTaken);
            m_Grab.lastSelectExited.AddListener(OnLetGo);
        }
        if (m_DiameterSlider != null)
        {
            // Whole percent of the capsid's diameter.
            m_DiameterSlider.minValue = TunnelMovie.k_MinSiteDiameter * 100f;
            m_DiameterSlider.maxValue = TunnelMovie.k_MaxSiteDiameter * 100f;
            m_DiameterSlider.wholeNumbers = true;
            m_DiameterSlider.SetValueWithoutNotify(TunnelMovie.k_DefaultSiteDiameter * 100f);
            m_DiameterSlider.onValueChanged.AddListener(OnDiameterMoved);
        }
        if (m_Keyboard != null)
        {
            m_Keyboard.onTextSubmitted.AddListener(OnNameSubmitted);
            m_Keyboard.onTextUpdated.AddListener(OnNameTyped);
            m_Keyboard.onClosed.AddListener(OnKeyboardClosed);
        }
    }

    /// <summary>
    /// Puts its keyboard (tilted toward whoever types) this far toward them from the panel, and a little below its
    /// bottom edge (clear of the panel's status, which shows the name typed): just in front of the container.
    /// </summary>
    public void PlaceKeyboard(float forward)
    {
        if (m_Keyboard == null || m_Keyboard.transform.parent == null)
            return;
        m_Keyboard.transform.parent.localPosition = new Vector3(0f, -m_Height * 0.5f - 0.2f, -forward);
    }

    void OnDestroy()
    {
        if (m_NewMovie != null)
            Destroy(m_NewMovie.gameObject);
        if (m_Grab != null)
        {
            m_Grab.firstSelectEntered.RemoveListener(OnTaken);
            m_Grab.lastSelectExited.RemoveListener(OnLetGo);
        }
        if (m_Keyboard != null)
        {
            m_Keyboard.onTextSubmitted.RemoveListener(OnNameSubmitted);
            m_Keyboard.onTextUpdated.RemoveListener(OnNameTyped);
            m_Keyboard.onClosed.RemoveListener(OnKeyboardClosed);
        }
    }

    void OnDisable()
    {
        // Put away here only (the controls hidden for everyone close it for everyone; see TunnelMovie.SetControls).
        if (m_NewMovie != null)
            m_NewMovie.HideHere();
        if (m_Keyboard != null && m_Keyboard.isOpen)
            m_Keyboard.Close(false);
        m_Saving = null;
        m_Holding = false;
    }

    #region Moving

    void OnTaken(SelectEnterEventArgs args)
    {
        m_Holding = true;
        m_NextShare = 0f;
        Debug.Log($"[Movie] {name} taken in hand");
    }

    void OnLetGo(SelectExitEventArgs args)
    {
        m_Holding = false;
        m_OwnPoseUntil = Time.unscaledTime + 1f;
        if (isActiveAndEnabled)
            StartCoroutine(SettleAfterLetGo());
    }

    IEnumerator SettleAfterLetGo()
    {
        yield return null; // after the interaction toolkit has let go
        if (m_Movie == null || m_Holding)
            yield break;
        Settle();
    }

    /// <summary>
    /// Let go of here: flat on a tunnel wall if one is within 25 cm, else where it is; shared with everyone. True if
    /// it went onto a wall.
    /// </summary>
    public bool Settle()
    {
        if (m_Movie == null)
            return false;
        bool onWall = m_Movie.SnapPanel(out var pose);
        transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (TryGetComponent(out Rigidbody body))
        {
            body.position = pose.position;
            body.rotation = pose.rotation;
        }
        PlaceKeyboard(0.12f);
        m_Movie.SetPanelPose(pose, true);
        m_OwnPoseUntil = Time.unscaledTime + 1f;
        if (m_NewMovie != null)
            m_NewMovie.GoBesideMenu(true);
        if (onWall)
            XRMultiplayer.PlayerHudNotification.Instance?.ShowText($"{m_Movie.title} menu on the wall: take it by its bar to move it", 2f);
        return onWall;
    }

    // While carried, everyone sees it move.
    void ShareWhileHeld()
    {
        if (!m_Holding || m_Movie == null || Time.unscaledTime < m_NextShare)
            return;
        m_NextShare = Time.unscaledTime + 1f / 15f;
        m_Movie.SetPanelPose(new Pose(transform.position, transform.rotation), false);
        if (m_NewMovie != null)
            m_NewMovie.GoBesideMenu(false);
    }

    #endregion

    #region Movies

    /// <summary>
    /// Chooses the movie this many places along the list (+1 the next, -1 the one before, round the ends), for
    /// everyone. One playing stops.
    /// </summary>
    public void StepMovie(int by)
    {
        if (m_Movie == null)
            return;
        var list = m_Movie.movies;
        if (list.Count == 0)
            return;
        int at = list.FindIndex(m => m.id == m_Movie.definition.id);
        if (at < 0)
            at = 0;
        var next = list[((at + by) % list.Count + list.Count) % list.Count];
        m_DeleteArmedFor = null;
        m_Movie.SetMovie(next);
        m_NextRefresh = 0f;
    }

    /// <summary>Opens the New movie menu beside this one, for everyone (or puts it away for everyone if it is open).</summary>
    public void ToggleNewMovie()
    {
        if (m_Movie == null)
            return;
        if (m_Movie.newMovieOpen)
            m_Movie.CloseNewMovie();
        else if (MakeNewMovie())
            m_NewMovie.Open(m_Movie, this);
        SyncNewMovie();
        m_NextRefresh = 0f;
    }

    // The New movie menu on this headset, made (hidden) the first time it's wanted.
    bool MakeNewMovie()
    {
        if (m_NewMovie != null)
            return true;
        if (m_NewMoviePrefab == null)
        {
            m_Note = "No New movie menu in this build.";
            return false;
        }
        m_NewMovie = Instantiate(m_NewMoviePrefab);
        m_NewMovie.name = $"{name} New Movie Menu";
        m_NewMovie.gameObject.SetActive(false);
        return true;
    }

    // The New movie menu shown or hidden on this headset as it is for everyone.
    void SyncNewMovie()
    {
        bool want = m_Movie != null && m_Movie.newMovieOpen && isActiveAndEnabled;
        bool shown = m_NewMovie != null && m_NewMovie.gameObject.activeSelf;
        if (want == shown)
            return;
        if (!want)
            m_NewMovie.HideHere();
        else if (MakeNewMovie())
            m_NewMovie.ShowHere(m_Movie, this);
        m_NextRefresh = 0f;
    }

    // A made movie: a first tap asks, a second within a few seconds deletes it for everyone.
    void DeleteMovie()
    {
        if (m_Movie == null)
            return;
        var movie = m_Movie.definition;
        if (movie.builtIn)
        {
            m_Note = $"{movie.name} is built in: it can't be deleted.";
            m_NextRefresh = 0f;
            return;
        }
        if (m_DeleteArmedFor != movie.id || Time.unscaledTime > m_DeleteArmedUntil)
        {
            m_DeleteArmedFor = movie.id;
            m_DeleteArmedUntil = Time.unscaledTime + 4f;
            m_Note = $"Tap Delete again to delete \"{movie.name}\" for everyone.";
            m_NextRefresh = 0f;
            return;
        }
        m_DeleteArmedFor = null;
        m_Movie.DeleteMovie(movie.id);
        m_NextRefresh = 0f;
    }

    #endregion

    bool ligands => m_Movie != null && m_Movie.definition.pocket;

    // Poliovirus assembly: the sliders are the charges' size and how long a new edge holds fast.
    bool assembly => m_Movie != null && m_Movie.definition.selfAssembly;

    // The slider sets the sites' diameter (whole percent) or, in Ligand binding, the capture radius (whole ångströms).
    float SliderSetting => m_Movie == null ? 0f : ligands ? m_Movie.captureRadius : m_Movie.siteDiameter * 100f;

    void OnDiameterMoved(float value)
    {
        if (m_Movie == null)
            return;
        m_DiameterShown = value;
        if (ligands)
            m_Movie.SetCaptureRadius(value);
        else
            m_Movie.SetSiteDiameter(value / 100f);
        ShowDiameter();
    }

    // The slider's range and its tick labels for the movie chosen (both run 2 to 30: percent, or ångströms).
    void ShowScenario()
    {
        if (m_DiameterSlider == null)
            return;
        bool ligand = ligands;
        m_DiameterSlider.minValue = ligand ? TunnelMovie.k_MinCaptureRadius : TunnelMovie.k_MinSiteDiameter * 100f;
        m_DiameterSlider.maxValue = ligand ? TunnelMovie.k_MaxCaptureRadius : TunnelMovie.k_MaxSiteDiameter * 100f;
        var ticks = m_DiameterSlider.transform.parent != null ? m_DiameterSlider.transform.parent.Find("Ticks") : null;
        if (ticks != null)
            foreach (Transform tick in ticks)
                if (tick.TryGetComponent(out TMP_Text label))
                {
                    string number = label.text.Replace("%", "").Replace(" Å", "").Trim();
                    label.text = ligand ? $"{number} Å" : $"{number}%";
                }
        m_DiameterShown = -1f; // shows the new setting
    }

    void OnBindingTimeMoved(float seconds)
    {
        if (m_Movie == null)
            return;
        m_BindingTimeShown = seconds;
        m_Movie.SetBindingTime(seconds);
        ShowBindingTime();
    }

    void ShowBindingTime()
    {
        if (m_BindingTimeText == null || m_BindingTimeSlider == null)
            return;
        float seconds = m_BindingTimeSlider.value;
        string time = seconds >= 60f ? "1 min" : $"{seconds:0} s";
        string text = assembly
            ? $"Hold time: {time}  <color=#AAA>a new edge holds fast, then only its magnets</color>"
            : $"Binding time: {time}  <color=#AAA>each {(m_Movie != null ? m_Movie.definition.BinderWord(1) : "binder")} stays bound</color>";
        if (m_BindingTimeText.text != text)
            m_BindingTimeText.text = text;
    }

    void ShowDiameter()
    {
        if (m_DiameterText == null || m_DiameterSlider == null)
            return;
        string text = ligands
            ? $"Capture radius: {m_DiameterSlider.value:0} Å  <color=#AAA>round each pocket's mouth</color>"
            : assembly
            ? $"Charge size: {m_DiameterSlider.value:0}%  <color=#AAA>of a pentamer's width ({m_DiameterSlider.value / 100f * (Assembly()?.pieceWidthAngstroms ?? 178f):0} Å): how near counts as come together</color>"
            : $"Binding site diameter: {m_DiameterSlider.value:0}%  <color=#AAA>of each capsid's</color>";
        if (m_DiameterText.text != text)
            m_DiameterText.text = text;
    }

    void Update()
    {
        SyncNewMovie();
        ShareWhileHeld();
        if (m_Movie != null && (m_Movie.definition.id != m_MovieShown || m_Movie.definition.pocket != m_PocketShown))
        {
            m_DiameterShown = -1f;
            m_MovieShown = m_Movie.definition.id;
            m_PocketShown = m_Movie.definition.pocket;
            ShowScenario();
            m_BindingTimeShown = -1f;
            m_NextRefresh = 0f;
        }
        // The sliders follow a change made by another player, not their own.
        if (m_Movie != null && m_DiameterSlider != null && !Mathf.Approximately(SliderSetting, m_DiameterShown))
        {
            m_DiameterShown = SliderSetting;
            m_DiameterSlider.SetValueWithoutNotify(Mathf.Round(m_DiameterShown));
            ShowDiameter();
        }
        if (m_Movie != null && m_BindingTimeSlider != null && !Mathf.Approximately(m_Movie.bindingTime, m_BindingTimeShown))
        {
            m_BindingTimeShown = m_Movie.bindingTime;
            m_BindingTimeSlider.SetValueWithoutNotify(Mathf.Round(m_BindingTimeShown));
            ShowBindingTime();
        }
        ShowAssemblyMenu();
        ShowClickMenu();
        ShowPiezoMenu();
        ShowTransthyretinMenu();
        ShowRibosomeMenu();
        ShowSpikeMenu();
        ShowSpringMenu();
        if (m_Movie == null || Time.unscaledTime < m_NextRefresh)
            return;
        m_NextRefresh = Time.unscaledTime + 0.2f;
        var state = m_Movie.state;
        var movie = m_Movie.definition;
        var list = m_Movie.movies;
        int at = list.FindIndex(m => m.id == movie.id);
        bool running = state == TunnelMovie.State.Playing || state == TunnelMovie.State.Paused || state == TunnelMovie.State.Restarting;
        string where = at >= 0 ? $"{at + 1} of {list.Count}" : "deleted";
        string size = movie.magnification > 0 ? $" {movie.sizeLabel}" : "";
        SetRow(m_ScenarioRow, $"<b>{movie.name}{size}</b>  <color=#AAA>· {where}{(running ? ", ◄ ► stops it" : "")}</color>", list.Count > 1);
        SetRow(m_PrevMovieButton, "◄", list.Count > 1);
        SetRow(m_NextMovieButton, "►", list.Count > 1);
        bool menuOpen = m_Movie.newMovieOpen;
        SetRow(m_NewMovieRow, menuOpen ? "<color=#7F7>New movie...</color>" : "New movie...", true);
        bool canMatch = m_Movie.canMatchSize;
        SetRow(m_MatchSizeRow, canMatch ? $"Match {movie.sizeLabel}" : "Match size", canMatch);
        bool armed = m_DeleteArmedFor == movie.id && Time.unscaledTime <= m_DeleteArmedUntil;
        SetRow(m_DeleteMovieRow, armed ? "<color=#F55>Tap again</color>" : "Delete", !movie.builtIn);
        bool orbitals = movie.showsOrbitals;
        if (orbitals)
            SetRow(m_StartRow, "<color=#AAA>Nothing to start: use the orbital menu</color>", false);
        else
            SetRow(m_StartRow, $"{(state == TunnelMovie.State.Ended ? "Start again" : "Start")}  <color=#AAA>{movie.name}</color>", state == TunnelMovie.State.Ready || state == TunnelMovie.State.Ended);
        SetRow(m_PauseRow, "Pause", state == TunnelMovie.State.Playing && !orbitals);
        SetRow(m_PlayRow, "Play", state == TunnelMovie.State.Paused && !orbitals);
        SetRow(m_PlayAgainRow, state == TunnelMovie.State.Restarting
                ? $"Starting again in {m_Movie.countdown} s..."
                : state == TunnelMovie.State.Ready
                ? "Play again  <color=#AAA>(once it has started)</color>"
                : "Play again  <color=#AAA>all let go, then from the start</color>",
            m_Movie.canPlayAgain && !orbitals);
        bool clicks = movie.clicks, piezo = movie.piezo, ttr = movie.transthyretin, ribosome = movie.ribosome, spike = movie.spike, spring = movie.spring;
        SetRow(m_SitesRow, (m_Movie.showSites ? "■" : "□") + (clicks ? "  Copper(I) catalyst" : piezo ? "  Piezo1 present  <color=#AAA>(off: its gene silenced)</color>" : ttr ? "  Tafamidis  <color=#AAA>(off: the disease)</color>" : ribosome ? "  Proteins' names" : spring ? "  Names of the parts" : spike ? "  Antibodies  <color=#AAA>(off: none in the box)</color>" : ligands ? "  Show capture spheres" : assembly ? "  Show charges (+ red, − blue)" : "  Show binding sites"), !orbitals);
        bool slidersOff = orbitals || clicks || piezo || ttr || ribosome || spike || spring;
        if (m_DiameterSlider != null && m_DiameterSlider.interactable == slidersOff)
            m_DiameterSlider.interactable = !slidersOff;
        if (m_BindingTimeSlider != null && m_BindingTimeSlider.interactable == slidersOff)
            m_BindingTimeSlider.interactable = !slidersOff;
        // The Click reaction, the Piezo channel, transthyretin and the ribosome have neither binding sites nor a binding
        // time: their sliders go (their own are on a menu of their own).
        bool ownMenu = clicks || piezo || ttr || ribosome || spike || spring;
        foreach (var text in new[] { m_DiameterText, m_BindingTimeText })
            if (text != null && text.transform.parent != null && text.transform.parent != transform && text.transform.parent.gameObject.activeSelf == ownMenu)
                text.transform.parent.gameObject.SetActive(!ownMenu);
        SetRow(m_SaveRow, state == TunnelMovie.State.Ready ? "Save starting state..." : "Save starting state...  <color=#AAA>as it was at the start</color>", m_Saving == null);

        string stateText = state switch
        {
            TunnelMovie.State.Ready => "Ready",
            TunnelMovie.State.Playing => "<color=#7F7>Playing</color>",
            TunnelMovie.State.Paused => "<color=#FD6>Paused</color>",
            TunnelMovie.State.Restarting => $"<color=#FD6>Starting again in {m_Movie.countdown} s</color>",
            _ => "<color=#AAA>The end</color>",
        };
        if (m_Title != null)
        {
            string title = $"{m_Movie.title}  <size=70%>{stateText}</size>";
            if (m_Title.text != title)
                m_Title.text = title;
        }
        if (m_Status != null && orbitals)
        {
            var shown = m_Movie.GetComponent<TunnelOrbitals>();
            string what = shown != null && shown.data != null
                ? $"<color=#AAA>In the container:</color> {shown.data.name}, orbital {shown.orbital} ({TunnelOrbitals.Label(shown.orbital, shown.data.homo)}) at ×{shown.level:0.0}\n"
                : "<color=#F55>This build has no orbitals for this movie.</color>\n";
            string text = what + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && clicks)
        {
            var click = m_Movie.GetComponent<TunnelClick>();
            string text = (click != null ? $"<color=#AAA>In the container:</color> {click.status}\n<color=#AAA><size=80%>{click.note}</size></color>\n"
                    : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && piezo)
        {
            var channel = m_Movie.GetComponent<TunnelPiezo>();
            string text = (channel != null ? $"<color=#AAA>In the container:</color> {channel.status}\n<color=#AAA><size=80%>{channel.note}</size></color>\n"
                    : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && ttr)
        {
            var shown = m_Movie.GetComponent<TunnelTransthyretin>();
            string text = (shown != null ? $"<color=#AAA>In the container:</color> {shown.status}\n<color=#AAA><size=80%>{shown.note}</size></color>\n"
                    : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && ribosome)
        {
            var shown = m_Movie.GetComponent<TunnelRibosome>();
            string text = (shown != null ? $"{shown.status}\n<color=#AAA><size=80%>{shown.note}</size></color>\n"
                    : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && spring)
        {
            var shown = m_Movie.GetComponent<TunnelSpring>();
            string text = (shown != null ? $"<color=#AAA>In the container:</color> {shown.status}\n<color=#AAA><size=80%>{shown.note}</size></color>\n"
                    : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && spike)
        {
            var shown = m_Movie.GetComponent<TunnelSpike>();
            string text = (shown != null ? $"<color=#AAA>In the container:</color> {shown.status}\n<color=#AAA><size=80%>{shown.note}</size></color>\n"
                    : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null && assembly)
        {
            var pieces = Assembly();
            string law = pieces != null ? pieces.olegNote : "";
            string text = (pieces != null ? $"<color=#AAA>In the container:</color> {pieces.status}\n" : "<color=#F55>This container can't play it (rebuild the containers).</color>\n")
                + (law.Length > 0 ? $"<color=#AAA><size=80%>{law}</size></color>\n" : "")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
        else if (m_Status != null)
        {
            int capsids = m_Movie.CountCapsids(), covered = m_Movie.CountCovered(), antibodies = m_Movie.CountAntibodies(), bound = m_Movie.CountBound();
            string coveredText = covered == 0 ? "" : ligands ? $" ({covered} with {movie.BinderWord(1)} bound)" : $" ({covered} fully covered)";
            string sizeNote = m_Movie.sizeNote;
            string text = $"<color=#AAA>In the container:</color> {capsids} {movie.ReceptorWord(capsids)}{coveredText}, "
                + $"{antibodies} free {movie.BinderWord(antibodies)}, {bound} bound\n"
                + (sizeNote.Length > 0 ? $"<color=#FD6>{sizeNote}{(state == TunnelMovie.State.Ready || state == TunnelMovie.State.Ended ? " Match size resizes them." : "")}</color>\n" : "")
                + (m_Note.Length > 0 ? m_Note : m_Movie.message);
            if (m_Status.text != text)
                m_Status.text = text;
        }
    }

    // The container's assembly for the movie chosen: its Poliovirus assembly or its HK97 assembly (or null).
    PentamerAssembly Assembly() => m_Movie != null ? m_Movie.activeAssembly : null;

    // The container's Click reaction while that movie is chosen (or null).
    TunnelClick Click() => m_Movie != null && m_Movie.definition.clicks ? m_Movie.GetComponent<TunnelClick>() : null;

    // The Click reaction's menu: out only for that movie, on the side away from the container; its sliders follow a
    // change made by another player.
    void ShowClickMenu()
    {
        if (m_ClickMenu == null)
            return;
        var click = Click();
        if (m_ClickMenu.activeSelf != (click != null))
            m_ClickMenu.SetActive(click != null);
        if (click == null)
            return;
        var place = m_ClickMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_ClickMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        for (int i = 0; i < m_ClickSliders.Length && i < m_ClickShown.Length; i++)
        {
            var setting = (TunnelClick.Setting)i;
            int value = click.Get(setting);
            if (m_ClickSliders[i] != null && value != m_ClickShown[i])
            {
                m_ClickShown[i] = value;
                m_ClickSliders[i].SetValueWithoutNotify(value);
            }
            if (i < m_ClickTexts.Length)
                SetText(m_ClickTexts[i], ClickLabel(setting, value, click.copper, click.dna));
        }
    }

    // The container's Piezo channel while that movie is chosen (or null).
    TunnelPiezo Piezo() => m_Movie != null && m_Movie.definition.piezo ? m_Movie.GetComponent<TunnelPiezo>() : null;

    // The Piezo channel's menu: out only for that movie, on the side away from the container; its sliders follow a
    // change made by another player.
    void ShowPiezoMenu()
    {
        if (m_PiezoMenu == null)
            return;
        var piezo = Piezo();
        if (m_PiezoMenu.activeSelf != (piezo != null))
            m_PiezoMenu.SetActive(piezo != null);
        if (piezo == null)
            return;
        var place = m_PiezoMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_PiezoMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        for (int i = 0; i < m_PiezoSliders.Length && i < m_PiezoShown.Length; i++)
        {
            var setting = (TunnelPiezo.Setting)i;
            int value = piezo.Get(setting);
            if (m_PiezoSliders[i] != null && value != m_PiezoShown[i])
            {
                m_PiezoShown[i] = value;
                m_PiezoSliders[i].SetValueWithoutNotify(value);
            }
            if (i < m_PiezoTexts.Length)
                SetText(m_PiezoTexts[i], PiezoLabel(setting, value, piezo.probePress));
        }
    }

    // The container's Tafamidis and transthyretin while that movie is chosen (or null).
    TunnelTransthyretin Transthyretin() => m_Movie != null && m_Movie.definition.transthyretin ? m_Movie.GetComponent<TunnelTransthyretin>() : null;

    // Its menu: out only for that movie, on the side away from the container; its sliders follow a change made by
    // another player.
    void ShowTransthyretinMenu()
    {
        if (m_TransthyretinMenu == null)
            return;
        var ttr = Transthyretin();
        if (m_TransthyretinMenu.activeSelf != (ttr != null))
            m_TransthyretinMenu.SetActive(ttr != null);
        if (ttr == null)
            return;
        var place = m_TransthyretinMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_TransthyretinMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        for (int i = 0; i < m_TransthyretinSliders.Length && i < m_TransthyretinShown.Length; i++)
        {
            var setting = (TunnelTransthyretin.Setting)i;
            int value = ttr.Get(setting);
            if (m_TransthyretinSliders[i] != null && value != m_TransthyretinShown[i])
            {
                m_TransthyretinShown[i] = value;
                m_TransthyretinSliders[i].SetValueWithoutNotify(value);
            }
            if (i < m_TransthyretinTexts.Length)
                SetText(m_TransthyretinTexts[i], TransthyretinLabel(setting, value, ttr.drugIn));
        }
    }

    // The container's Ribosome assembly while that movie is chosen (or null).
    TunnelRibosome Ribosome() => m_Movie != null && m_Movie.definition.ribosome ? m_Movie.GetComponent<TunnelRibosome>() : null;

    // Its menu: out only for that movie, on the side away from the container; its sliders follow the steps as they go
    // and a change made by another player.
    void ShowRibosomeMenu()
    {
        if (m_RibosomeMenu == null)
            return;
        var ribosome = Ribosome();
        if (m_RibosomeMenu.activeSelf != (ribosome != null))
            m_RibosomeMenu.SetActive(ribosome != null);
        if (ribosome == null)
            return;
        var place = m_RibosomeMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_RibosomeMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        for (int i = 0; i < m_RibosomeSliders.Length && i < m_RibosomeShown.Length; i++)
        {
            var setting = (TunnelRibosome.Setting)i;
            int value = ribosome.Get(setting);
            if (m_RibosomeSliders[i] != null && value != m_RibosomeShown[i])
            {
                m_RibosomeShown[i] = value;
                m_RibosomeSliders[i].SetValueWithoutNotify(value);
            }
            if (i < m_RibosomeTexts.Length)
                SetText(m_RibosomeTexts[i], RibosomeLabel(setting, value));
        }
    }

    // The container's Spike: locked or sprung while that movie is chosen (or null).
    TunnelSpike Spike() => m_Movie != null && m_Movie.definition.spike ? m_Movie.GetComponent<TunnelSpike>() : null;

    // Spike: locked or sprung's menu: out (on the side away from the wall) while that movie is chosen, its sliders and
    // labels following the shared settings.
    void ShowSpikeMenu()
    {
        if (m_SpikeMenu == null)
            return;
        var spike = Spike();
        if (m_SpikeMenu.activeSelf != (spike != null))
            m_SpikeMenu.SetActive(spike != null);
        if (spike == null)
            return;
        var place = m_SpikeMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_SpikeMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        bool antibodiesIn = spike.antibodiesIn;
        bool relabel = antibodiesIn != m_SpikeAntibodiesShown;
        m_SpikeAntibodiesShown = antibodiesIn;
        for (int i = 0; i < m_SpikeSliders.Length && i < m_SpikeShown.Length; i++)
        {
            var setting = (TunnelSpike.Setting)i;
            int value = spike.Get(setting);
            if (m_SpikeSliders[i] != null && value != m_SpikeShown[i])
            {
                m_SpikeShown[i] = value;
                m_SpikeSliders[i].SetValueWithoutNotify(value);
                relabel = true;
            }
            if (relabel && i < m_SpikeTexts.Length)
                SetText(m_SpikeTexts[i], SpikeLabel(setting, value, antibodiesIn));
        }
    }

    // The container's Spike: the spring, close up while that movie is chosen (or null).
    TunnelSpring Spring() => m_Movie != null && m_Movie.definition != null && m_Movie.definition.spring ? m_Movie.GetComponent<TunnelSpring>() : null;

    // Spike: the spring, close up's menu: out (on the side away from the wall) while that movie is chosen, its sliders
    // and labels following the shared settings.
    void ShowSpringMenu()
    {
        if (m_SpringMenu == null)
            return;
        var spring = Spring();
        if (m_SpringMenu.activeSelf != (spring != null))
            m_SpringMenu.SetActive(spring != null);
        if (spring == null)
            return;
        var place = m_SpringMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_SpringMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        int prolines = spring.Get(TunnelSpring.Setting.Prolines);
        for (int i = 0; i < m_SpringSliders.Length && i < m_SpringShown.Length; i++)
        {
            var setting = (TunnelSpring.Setting)i;
            int value = spring.Get(setting);
            // (the Spring label says different things with prolines, so it follows them too)
            int key = setting == TunnelSpring.Setting.Spring ? value + 1000 * prolines : value;
            if (key == m_SpringShown[i])
                continue;
            m_SpringShown[i] = key;
            if (m_SpringSliders[i] != null)
                m_SpringSliders[i].SetValueWithoutNotify(value);
            if (i < m_SpringTexts.Length)
                SetText(m_SpringTexts[i], SpringLabel(setting, value, prolines));
        }
        SetRow(m_SpringAntibodyRow, spring.antibodyShown
            ? "■  Antibody  <color=#AAA>binds S2's first shape once S1 has gone</color>"
            : "□  Antibody  <color=#AAA>(off: none)</color>", true);
    }

    static string SpringLabel(TunnelSpring.Setting setting, int value, int prolines) => setting switch
    {
        TunnelSpring.Setting.Prolines => value switch
        {
            0 => "Prolines: none  <color=#AAA>K986, V987: the hinge can straighten</color>",
            1 => "Prolines: 2P  <color=#AAA>K986P, V987P, as in the vaccines</color>",
            _ => "Prolines: HexaPro  <color=#AAA>2P, and A942P in HR1 (three more out of view)</color>",
        },
        TunnelSpring.Setting.Spring => prolines == 0
            ? $"Spring: {value}%  <color=#AAA>{(value == 0 ? "prefusion: HR1 folded down" : value >= 100 ? "postfusion: one long helix" : "HR1 swinging up to join the central helix")}</color>"
            : $"Spring: {value}%  <color=#AAA>{(value == 0 ? "prefusion, held by the prolines" : "pushed: the hinge stays bent")}</color>",
        TunnelSpring.Setting.Speed => $"Speed: {value}%  <color=#AAA>{(value < 40 ? "slower" : value <= 60 ? "slowed down to watch" : "faster")}</color>",
        _ => $"Turn: {value}°  <color=#AAA>{(value == 0 ? "as it started" : "turned round")}</color>",
    };

    static string SpikeLabel(TunnelSpike.Setting setting, int value, bool antibodiesIn) => setting switch
    {
        TunnelSpike.Setting.Prolines => value switch
        {
            0 => "Prolines: none  <color=#AAA>the native spike: it springs</color>",
            1 => "Prolines: 2P  <color=#AAA>K986P, V987P, as in the vaccines</color>",
            _ => "Prolines: HexaPro  <color=#AAA>2P and four more</color>",
        },
        TunnelSpike.Setting.Spikes => $"Spikes: {value}  <color=#AAA>three copies each, on the envelope</color>",
        TunnelSpike.Setting.Antibodies => antibodiesIn
            ? $"Antibodies: {value}  <color=#AAA>grab one and bring it to an RBD</color>"
            : $"Antibodies: {value}  <color=#AAA>(out: the check row lets them in)</color>",
        TunnelSpike.Setting.Speed => $"Speed: {value}%  <color=#AAA>{(value < 40 ? "slowed down to watch" : value <= 60 ? "minutes pass in seconds" : "faster")}</color>",
        _ => $"Turn: {value}°  <color=#AAA>{(value == 0 ? "the patch of envelope as it started" : "the patch turned round")}</color>",
    };

    static string RibosomeLabel(TunnelRibosome.Setting setting, int value) => setting switch
    {
        TunnelRibosome.Setting.Step => value == 0
            ? $"Step: 0 of {TunnelRibosome.steps}  <color=#AAA>all free</color>"
            : $"Step: {value} of {TunnelRibosome.steps}  <color=#AAA>{TunnelRibosome.ProteinAt(value)} binds ({TunnelRibosome.BinderWord(TunnelRibosome.Of(TunnelRibosome.ProteinAt(value)).binder)})</color>",
        TunnelRibosome.Setting.Speed => $"Speed: {value}%  <color=#AAA>{TunnelRibosome.k_LastSeconds * TunnelRibosome.k_DefaultSpeed / Mathf.Max(1, value):0} s for all twenty after Start</color>",
        _ => $"Turn: {value}°  <color=#AAA>{(value == 0 ? "the side away from the large subunit" : Mathf.Abs(value) >= 150 ? "the side that faces the large subunit" : "turned round")}</color>",
    };

    static string TransthyretinLabel(TunnelTransthyretin.Setting setting, int value, bool drugIn) => setting switch
    {
        TunnelTransthyretin.Setting.Transthyretin => $"Transthyretin: {value}  <color=#AAA>four copies each; the liver makes more</color>",
        TunnelTransthyretin.Setting.Tafamidis => drugIn
            ? $"Tafamidis: {value}  <color=#AAA>two sites on each transthyretin</color>"
            : $"Tafamidis: {value}  <color=#AAA>(it is out: the check row lets it in)</color>",
        TunnelTransthyretin.Setting.Unsteady => $"Falls apart: {value}%  <color=#AAA>{(value < 25 ? "hardly ever" : value <= 55 ? "now and then, as usual" : "easily, as some mutants do")}</color>",
        _ => $"Speed: {value}%  <color=#AAA>{(value < 40 ? "slower, to watch one" : value <= 60 ? "hours pass in seconds" : "faster")}</color>",
    };

    static string PiezoLabel(TunnelPiezo.Setting setting, int value, float probe) => setting switch
    {
        TunnelPiezo.Setting.Tension => probe > 0.02f
            ? $"Tension: {value}%  <color=#AAA>(the probe adds {probe * 100f:0}%)</color>"
            : $"Tension: {value}%  <color=#AAA>{(value < 40 ? "relaxed: the dome stays curved" : value < 75 ? "stretching" : "stretched flat")}</color>",
        TunnelPiezo.Setting.Ions => $"Ions: {value}  <color=#AAA>sodium (yellow), calcium (green)</color>",
        TunnelPiezo.Setting.Cut => $"Cut: {value}%  <color=#AAA>{(value <= 0 ? "whole, nothing cut away" : value < 40 ? "the front cut away" : value <= 60 ? "through the pore" : "the back half only")}</color>",
        _ => $"Speed: {value}%  <color=#AAA>{(value < 40 ? "slowed down to watch" : value < 80 ? "faster" : "fastest")}</color>",
    };

    static string ClickLabel(TunnelClick.Setting setting, int value, bool copper, bool dna) => setting switch
    {
        TunnelClick.Setting.Azides when dna => $"Dye azides: {value}  <color=#AAA>a dye on a tether, the blue end reacts</color>",
        TunnelClick.Setting.Alkynes when dna => $"DNA: {value}  <color=#AAA>half with an alkyne (orange) in the middle</color>",
        TunnelClick.Setting.Azides => $"Azides: {value}  <color=#AAA>benzyl azide, the blue end reacts</color>",
        TunnelClick.Setting.Alkynes => $"Alkynes: {value}  <color=#AAA>phenylacetylene, the orange end reacts</color>",
        TunnelClick.Setting.CopperPairs => copper
            ? $"Copper(I) pairs: {value}  <color=#AAA>the catalyst, used again and again</color>"
            : $"Copper(I) pairs: {value}  <color=#AAA>(copper is off: the check row on the movie menu)</color>",
        _ => $"Speed: {value}%  <color=#AAA>{(value < 40 ? "slowed down to watch each click" : value < 80 ? "faster" : "full thermal speed")}</color>",
    };

    // Poliovirus assembly's menu: out only for that movie; its sliders follow a change made by another player.
    void ShowAssemblyMenu()
    {
        if (m_AssemblyMenu == null)
            return;
        var pieces = assembly ? Assembly() : null;
        if (m_AssemblyMenu.activeSelf != (pieces != null))
            m_AssemblyMenu.SetActive(pieces != null);
        if (pieces == null)
            return;
        // On the side away from the container.
        var place = m_AssemblyMenu.transform.localPosition;
        float side = Vector3.Dot(awayFromContainer, transform.right) >= 0f ? 1f : -1f;
        if (!Mathf.Approximately(place.x, side * Mathf.Abs(place.x)))
            m_AssemblyMenu.transform.localPosition = new Vector3(side * Mathf.Abs(place.x), place.y, place.z);
        float width = pieces.pieceWidthAngstroms;
        // Its title: the movie's name (the menu is shared by Poliovirus assembly, HK97 assembly and Chiral separation).
        var title = m_AssemblyMenu.transform.Find("Title");
        if (title != null && title.TryGetComponent(out TMP_Text titleText))
            SetText(titleText, pieces.title);
        if (m_ChargeLengthSlider != null && !Mathf.Approximately(pieces.chargeLength, m_ChargeLengthShown))
        {
            m_ChargeLengthShown = pieces.chargeLength;
            m_ChargeLengthSlider.SetValueWithoutNotify(Mathf.Round(m_ChargeLengthShown * 100f));
        }
        if (m_MagnetStrengthSlider != null && !Mathf.Approximately(pieces.magnetStrength, m_MagnetStrengthShown))
        {
            m_MagnetStrengthShown = pieces.magnetStrength;
            m_MagnetStrengthSlider.SetValueWithoutNotify(Mathf.Round(m_MagnetStrengthShown * 20f));
        }
        SetText(m_ChargeLengthText, $"Charge length: {pieces.chargeLength * 100f:0}%  <color=#AAA>({pieces.chargeLength * width:0} Å): how far the pegs stand out, and so how far the magnets reach</color>");
        float magnets = pieces.magnetStrength;
        string magnetNote = magnets < 0.5f ? "weak: pieces fall apart" : magnets > 1.2f ? "strong: pieces hold, mistakes too" : "how hard + pulls −";
        SetText(m_MagnetStrengthText, $"Magnet strength: {magnets * 100f:0}%  <color=#AAA>{magnetNote}</color>");
        bool ready = m_Movie.state == TunnelMovie.State.Ready || m_Movie.state == TunnelMovie.State.Ended;
        // (Chiral separation: 15 of each kind, the second with its magnets reversed.)
        string count = pieces.twoKinds ? $"{PentamerAssembly.k_ChiralEach} {pieces.KindName(false)} + {PentamerAssembly.k_ChiralEach} {pieces.KindName(true)}" : "12";
        SetRow(m_OriginalRow, (pieces.capped ? "□" : "■") + $"  Original  <color=#AAA>{count} plain</color>", true);
        SetRow(m_CappedRow, (pieces.capped ? "■" : "□") + $"  Capped  <color=#AAA>{count} with tubes</color>", pieces.cappedPrefabs.Count > 0);
        // How the capped pentamers' tubes are drawn (not HK97's, whose tubes are chosen each Start).
        bool tubeStyles = pieces.capped && !pieces.chosenTubes;
        for (int i = 0; i < m_TubeRows.Length; i++)
        {
            var value = (PentamerTubes.Style)i;
            string label = value switch { PentamerTubes.Style.Dna => "DNA", PentamerTubes.Style.Rna => "RNA", PentamerTubes.Style.SsRna => "ssRNA", PentamerTubes.Style.Snakes => "Snakes", _ => "Pulses" };
            SetRow(m_TubeRows[i], $"{(pieces.tubes == value ? "■" : "□")}  {label}", tubeStyles);
        }
        SetRow(m_AddPieceRow, m_CapsidArrayRow != null ? "Add pentamer" : ready ? "Add pentamer  <color=#AAA>one more; Start plays</color>" : "Add pentamer  <color=#AAA>one more, joining in</color>", true);
        if (m_CapsidArrayRow != null)
        {
            bool canArray = m_Movie.canLayOutArray;
            m_CapsidArrayRow.gameObject.SetActive(canArray);
            SetRow(m_CapsidArrayRow, $"Capsid array  <color=#AAA>{TunnelMovie.k_ArrayCount} random</color>", canArray);
        }
        var container = m_Movie.container;
        bool sphere = container != null && container.shape == TunnelContainer.Shape.Sphere;
        bool canChange = container != null && container.shape != TunnelContainer.Shape.SplatBox && m_Movie.prefabs != null;
        SetRow(m_BoxRow, (sphere ? "□" : "■") + "  Box", canChange);
        SetRow(m_SphereRow, (sphere ? "■" : "□") + "  Sphere", canChange);
        ShowLeaderboard(pieces);
    }

    // The leaderboard under the assembly menu: its header says the best time; it opens by itself when a run finishes
    // while the movie plays (on every headset), and a tap on its header opens or closes it.
    void ShowLeaderboard(PentamerAssembly pieces)
    {
        if (m_LeaderboardRow == null)
            return;
        var board = pieces.board;
        string latest = board.latest ?? "";
        if (pieces == m_LatestSeenOn && latest != m_LatestSeen && latest.Length > 0 && m_Movie.isPlaying)
            m_LeaderboardOpen = true;
        m_LatestSeenOn = pieces;
        m_LatestSeen = latest;
        bool capped = pieces.capped;
        var ranked = AssemblyLeaderboard.Ranked(board, capped);
        string best = ranked.Count > 0 ? $"best {ranked[0].seconds:0} s, {ranked[0].name}" : "no runs yet";
        SetRow(m_LeaderboardRow, $"{(m_LeaderboardOpen ? "■" : "□")}  Leaderboard  <color=#AAA>{(capped ? "Capped" : "Original")}: {best}</color>", true);
        if (m_LeaderboardBody != null && m_LeaderboardBody.activeSelf != m_LeaderboardOpen)
            m_LeaderboardBody.SetActive(m_LeaderboardOpen);
        if (m_LeaderboardOpen)
            SetText(m_LeaderboardText, AssemblyLeaderboard.Text(board, capped, pieces.kindNames, PentamerAssembly.k_KindTextColours));
    }

    static void SetText(TMP_Text text, string value)
    {
        if (text != null && text.text != value)
            text.text = value;
    }

    static void SetRow(Button row, string text, bool interactable)
    {
        if (row == null)
            return;
        if (row.interactable != interactable)
            row.interactable = interactable;
        var label = row.GetComponentInChildren<TMP_Text>(true);
        if (label != null && label.text != text)
            label.text = text;
    }

    #region Saving

    void StartSaving()
    {
        if (m_Movie == null)
            return;
        // Kept now: what is saved is the state when Save was pressed (or at the movie's start), whatever the name.
        m_Saving = m_Movie.StateToSave(out m_SavingAtStart);
        if (m_Keyboard == null)
        {
            Save(TunnelMovie.NextName(m_Movie.title));
            return;
        }
        m_Keyboard.Open(TunnelMovie.NextName(m_Movie.title));
        ShowTyped(m_Keyboard.text);
    }

    void OnNameTyped(KeyboardTextEventArgs args)
    {
        if (m_Saving != null)
            ShowTyped(args.keyboardText);
    }

    // The name as it's typed (the keyboard has no box of its own that shows it).
    void ShowTyped(string text)
    {
        string name = TunnelMovie.CleanName(text);
        string exists = name.Length > 0 && TunnelMovie.Exists(name) ? "  <color=#FD6>(replaces the one of that name)</color>" : "";
        m_Note = $"Name: <b>{name}</b><color=#7F7>|</color>{exists}\n<color=#AAA>Type a name for this starting state ({Molecules(m_Saving.molecules.Count)}"
            + $"{(m_SavingAtStart ? ", as at the start" : "")}), then press Enter.</color>";
        m_NextRefresh = 0f;
    }

    static string Molecules(int count) => count == 1 ? "1 molecule" : $"{count} molecules";

    void OnNameSubmitted(KeyboardTextEventArgs args)
    {
        if (m_Saving == null)
            return;
        string name = TunnelMovie.CleanName(args.keyboardText);
        if (name.Length == 0)
        {
            m_Note = "Type a name first, then press Enter.";
            m_NextRefresh = 0f;
            return;
        }
        var snapshot = m_Saving;
        m_Saving = null; // so closing the keyboard doesn't count as giving up
        if (m_Keyboard != null && m_Keyboard.isOpen)
            m_Keyboard.Close(true);
        m_Saving = snapshot;
        Save(name);
    }

    void OnKeyboardClosed(KeyboardTextEventArgs args)
    {
        if (m_Saving == null)
            return;
        m_Saving = null;
        m_Note = "Not saved.";
        m_NextRefresh = 0f;
    }

    void Save(string name)
    {
        var snapshot = m_Saving;
        m_Saving = null;
        if (snapshot == null)
            return;
        try
        {
            bool replaced = TunnelMovie.Exists(name);
            m_Movie.Save(name, snapshot);
            m_Note = $"Saved \"{TunnelMovie.CleanName(name)}\" to 3D Movies{(replaced ? " (replacing the one of that name)" : "")}: the container and {Molecules(snapshot.molecules.Count)}.";
        }
        catch (System.Exception e)
        {
            m_Note = $"Couldn't save: {e.Message}";
            Debug.LogException(e);
        }
        m_NextRefresh = 0f;
    }

    #endregion

    void LateUpdate()
    {
        // A note of the panel's own (about saving) gives way to the movie's next message.
        if (m_Note.Length > 0 && m_Movie != null && m_Movie.message != m_LastMessage)
        {
            m_LastMessage = m_Movie.message;
            if (m_Saving == null)
                m_Note = "";
        }
    }

    string m_LastMessage;

#if UNITY_EDITOR
    /// <summary>Set by Tunnel > Movie > Build 3D Movie.</summary>
    public void Configure(Button start, Button pause, Button play, Button sites, Button save, Slider diameter, TMP_Text diameterText,
        TMP_Text title, TMP_Text status, XRKeyboard keyboard, float width, float height,
        Button playAgain, Slider bindingTime, TMP_Text bindingTimeText, XRGrabInteractable grab, float barSpace, Button scenario,
        Button previousMovie, Button nextMovie, Button newMovie, Button deleteMovie, TunnelNewMoviePanel newMoviePrefab, Button matchSize)
    {
        m_MatchSizeRow = matchSize;
        m_ScenarioRow = scenario;
        m_PrevMovieButton = previousMovie;
        m_NextMovieButton = nextMovie;
        m_NewMovieRow = newMovie;
        m_DeleteMovieRow = deleteMovie;
        m_NewMoviePrefab = newMoviePrefab;
        m_PlayAgainRow = playAgain;
        m_BindingTimeSlider = bindingTime;
        m_BindingTimeText = bindingTimeText;
        m_Grab = grab;
        m_BarSpace = barSpace;
        m_DiameterSlider = diameter;
        m_DiameterText = diameterText;
        m_Width = width;
        m_StartRow = start;
        m_PauseRow = pause;
        m_PlayRow = play;
        m_SitesRow = sites;
        m_SaveRow = save;
        m_Title = title;
        m_Status = status;
        m_Keyboard = keyboard;
        m_Height = height;
    }

    /// <summary>
    /// Set by Tunnel > Movie > Build 3D Movie: Poliovirus assembly's menu beside this one (with its Capsid array row,
    /// shown for Poliovirus assembly only: see <see cref="TunnelMovie.LayOutCapsidArray()"/>).
    /// </summary>
    public void ConfigureAssembly(GameObject menu, Button original, Button cappedRow, Button add, Slider chargeLength, TMP_Text chargeLengthText,
        Slider magnetStrength, TMP_Text magnetStrengthText, Button box = null, Button sphere = null, Button capsidArray = null, Button[] tubeRows = null)
    {
        m_TubeRows = tubeRows ?? new Button[0];
        m_CapsidArrayRow = capsidArray;
        m_BoxRow = box;
        m_SphereRow = sphere;
        m_AssemblyMenu = menu;
        m_OriginalRow = original;
        m_CappedRow = cappedRow;
        m_AddPieceRow = add;
        m_ChargeLengthSlider = chargeLength;
        m_ChargeLengthText = chargeLengthText;
        m_MagnetStrengthSlider = magnetStrength;
        m_MagnetStrengthText = magnetStrengthText;
    }

    /// <summary>Set by Tunnel > Movie > Build 3D Movie: the assembly movies' leaderboard under their menu.</summary>
    public void ConfigureClick(GameObject menu, Slider[] sliders, TMP_Text[] texts)
    {
        m_ClickMenu = menu;
        m_ClickSliders = sliders;
        m_ClickTexts = texts;
    }

    public void ConfigurePiezo(GameObject menu, Slider[] sliders, TMP_Text[] texts)
    {
        m_PiezoMenu = menu;
        m_PiezoSliders = sliders;
        m_PiezoTexts = texts;
    }

    public void ConfigureTransthyretin(GameObject menu, Slider[] sliders, TMP_Text[] texts)
    {
        m_TransthyretinMenu = menu;
        m_TransthyretinSliders = sliders;
        m_TransthyretinTexts = texts;
    }

    public void ConfigureRibosome(GameObject menu, Slider[] sliders, TMP_Text[] texts)
    {
        m_RibosomeMenu = menu;
        m_RibosomeSliders = sliders;
        m_RibosomeTexts = texts;
    }

    public void ConfigureSpike(GameObject menu, Slider[] sliders, TMP_Text[] texts)
    {
        m_SpikeMenu = menu;
        m_SpikeSliders = sliders;
        m_SpikeTexts = texts;
    }

    public void ConfigureSpring(GameObject menu, Slider[] sliders, TMP_Text[] texts, Button antibody)
    {
        m_SpringMenu = menu;
        m_SpringSliders = sliders;
        m_SpringTexts = texts;
        m_SpringAntibodyRow = antibody;
    }

    public void ConfigureLeaderboard(Button header, GameObject body, TMP_Text text)
    {
        m_LeaderboardRow = header;
        m_LeaderboardBody = body;
        m_LeaderboardText = text;
    }
#endif
}
