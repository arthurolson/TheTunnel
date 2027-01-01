using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A container's 3D movie: some molecules inside it, the actors, act out what is set for them, while the others go on
/// moving as the container's medium and heat move them. Which movie it plays is data (see <see cref="MovieDefinition"/>):
/// a receptor that carries binding sites and the binder that binds to them, how strongly, and how the receptor shows
/// what is bound to it. Two are built in, and people make more with the New movie menu (see
/// <see cref="TunnelNewMoviePanel"/>), stored on the host (see <see cref="MovieLibrary"/>) and listed for everyone on
/// every container's movie menu (see <see cref="movies"/>).
/// Antibody action, the first built-in movie, is antibodies binding viruses: the capsids (TBSV, poliovirus, Zika) and
/// SARS-CoV-2's spikes carry invisible binding sites (see <see cref="CapsidSites"/>), and an antibody (IGG) that touches
/// one is drawn in and binds (see <see cref="AntibodyBinder"/>). Any number bind, one per site; each virus turns greener
/// the more of its sites are taken, fully green when all are. Each antibody stays bound for the binding time
/// (<see cref="bindingTime"/>, 10 s to 1 min from when it bound), then lets go, is pushed off the site and is soon free
/// to bind again.
/// Ligand binding, the second, is EGFR proteins and many free EGFR ligands: each EGFR has an invisible capture sphere on
/// the mouth of its ligand's pocket (its radius set by the Capture radius slider, 2 to 30 Å at the molecules' true
/// scale, 10 Å at first; see <see cref="captureRadius"/>), and a free ligand that touches it glides into its pose in the
/// crystal structure (9S3X), stays bound for the binding time, and is then let go out of the pocket, resting briefly
/// before it can bind again. An EGFR with its ligand bound is light blue.
/// Atorvastatin orbitals, the third, binds nothing: the drug atorvastatin and one of its molecular orbitals are shown
/// in the container, chosen on an orbital menu of their own beside it (see <see cref="TunnelOrbitals"/>); Start and the
/// binding controls don't apply to it.
/// Poliovirus assembly, the fourth, is capsid pentamers assembling by the magnets in their rim walls (see
/// <see cref="PentamerAssembly"/>): Start puts 12 in an empty container; the first slider sets the charges' size and
/// the second how long a new edge holds fast. HK97 assembly, the fifth, is the same with HK97's pentamers (a penton and
/// its five hexons each, twice polio's size), assembled by its own <see cref="PentamerAssembly"/>.
/// A movie someone made fills the container with its receptors and binders when it is created, scattered and moving,
/// and sets the container's medium and heat whenever it is chosen.
/// The movie is chosen in TS Menu > Content > 3D movies (choosing another stops the one playing and lets everything
/// bound go). Its controls are in two places. On the box itself (see <see cref="TunnelMovieTransport"/>), a strip of
/// video buttons down its right side: ▶ starts it (making the binding sites live, and bringing a container at absolute
/// zero to room temperature first, as nothing would move) or lets it go on after a pause; ⏸ holds everything in the
/// container still; ⏮ (Play again) lets every bound binder go at once and, after a 5 second countdown, starts again
/// from the starting state (the container's contents and settings as they were when it started); ⏪ and ⏩ set the
/// speed of the movies that have one; and a Turn slider along the bottom of the box for those that turn. Beside the box,
/// a small menu (shown by the TS Menu's Containers list, see <see cref="TunnelMoviePanel"/>), which anyone can take by
/// its bar and move, or let go of against a tunnel wall to lie flat on it, for everyone: Show binding sites shows them
/// (to check them), and the sliders set how wide they are (see <see cref="siteDiameter"/>) or the capture radius, and
/// the binding time; Save starting state saves the container and every molecule in it as they were just before it
/// started (or as they are, before it has), under a name typed on the menu's keyboard, as a file in the 3D Movies
/// folder (see <see cref="folder"/>). A movie's own settings are on a menu of its own beside that one.
/// In a session everyone shares its state, the movie chosen, the sliders, the sites' visibility, the menu's place and
/// its messages, and the New movie menu (open or not, where it is, and everything set on it as it is set); the host decides bindings, releases and the restart, and keeps the movies people make; each player
/// saves starting states to their own headset.
/// </summary>
public class TunnelMovie : NetworkBehaviour
{
    public enum State : byte
    {
        /// <summary>Not started: the sites are not live.</summary>
        Ready,
        Playing,
        Paused,
        /// <summary>Stopped for good (not used by the Antibody action now; kept for saved states and older menus).</summary>
        Ended,
        /// <summary>Play again: every antibody has let go, and it starts again from the starting state when the countdown ends.</summary>
        Restarting,
    }

    /// <summary>
    /// Which kind of story it plays: binders on a virus's surface sites (Antibody action and movies like it), or
    /// binders in a protein's pocket (Ligand binding and movies like it). The movie itself is <see cref="definition"/>.
    /// </summary>
    public enum Scenario : byte
    {
        AntibodyAction,
        LigandBinding,
    }

    /// <summary>What people see the antibody movie called, on its menu, the Containers list and its saved states.</summary>
    public const string k_Title = "Antibody action";

    /// <summary>What people see the ligand movie called.</summary>
    public const string k_LigandTitle = "Ligand binding";

    /// <summary>A built-in movie's name as people see it.</summary>
    public static string TitleOf(Scenario scenario) => scenario == Scenario.LigandBinding ? k_LigandTitle : k_Title;

    /// <summary>The most molecules Create puts in a container (the spawn nozzle's limit per spray).</summary>
    public const int k_MaxReceptors = 10, k_MaxBinders = 100;

    /// <summary>The most triangles Create draws in all (the spawn nozzle's budget for one spray).</summary>
    public const int k_TriangleBudget = 3000000;

    [SerializeField]
    [Tooltip("The movie's controls, shown on the container.")]
    TunnelMoviePanel m_PanelPrefab;

    [SerializeField]
    [Tooltip("The molecules the TS Menu lists: Play again makes the starting state's molecules from their prefabs.")]
    TunnelPrefabRegistry m_Prefabs;

    [SerializeField]
    [Tooltip("Gap between the container's side and the panel (meters).")]
    float m_PanelGap = 0.04f;

    [SerializeField]
    [Tooltip("Seconds Play again waits, after letting every antibody go, before it starts again.")]
    float m_RestartDelay = 5f;

    [SerializeField]
    [Tooltip("The menu let go of with its middle this close to a flat tunnel wall (meters) lies flat on the wall.")]
    float m_PanelSnapDistance = 0.25f;

    /// <summary>The binding sites' diameters, as a fraction of each capsid's diameter: the slider's range.</summary>
    public const float k_MinSiteDiameter = 0.02f, k_MaxSiteDiameter = 0.3f, k_DefaultSiteDiameter = 0.1f;

    /// <summary>How long an antibody stays bound (seconds): the Binding time slider's range.</summary>
    public const float k_MinBindingTime = 10f, k_MaxBindingTime = 60f, k_DefaultBindingTime = 30f;

    /// <summary>The capture sphere's radius in Ligand binding (ångströms at the molecules' true scale): the slider's range.</summary>
    public const float k_MinCaptureRadius = 2f, k_MaxCaptureRadius = 30f, k_DefaultCaptureRadius = 10f;

    /// <summary>Where saved starting states go: the 3D Movies folder in the app's own storage.</summary>
    public static string folder => Path.Combine(Application.persistentDataPath, "3D Movies");

    readonly NetworkVariable<byte> m_State = new((byte)State.Ready, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_ShowSites = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_Controls = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<float> m_SiteDiameter = new(k_DefaultSiteDiameter, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<float> m_BindingTime = new(k_DefaultBindingTime, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<MovieEntry> m_Movie = new(MovieDefinition.AntibodyAction.ToEntry(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // The movies made with the New movie menu, as the host keeps them (see MovieLibrary).
    readonly NetworkList<MovieEntry> m_Library = new();
    readonly NetworkVariable<float> m_CaptureRadius = new(k_DefaultCaptureRadius, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_Countdown = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_PanelMoved = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Vector3> m_PanelPosition = new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Quaternion> m_PanelRotation = new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // The New movie menu, the same for everyone: open or not, the movie being set on it, whether its name has been
    // typed, its keyboard out, its notes, where it is and whether someone has moved it by hand.
    readonly NetworkVariable<bool> m_NewMovieOpen = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<MovieEntry> m_NewMovieDraft = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_NewMovieNameTyped = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_NewMovieTyping = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<FixedString128Bytes> m_NewMovieNote = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<FixedString128Bytes> m_NewMovieStartNote = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_NewMovieMoved = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Vector3> m_NewMoviePosition = new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Quaternion> m_NewMovieRotation = new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    float m_LocalSiteDiameter = k_DefaultSiteDiameter;
    float m_LocalBindingTime = k_DefaultBindingTime;
    MovieDefinition m_LocalMovie = MovieDefinition.AntibodyAction;
    MovieEntry m_DefinitionFor;
    MovieDefinition m_Definition;
    float m_LocalCaptureRadius = k_DefaultCaptureRadius;
    State m_LocalState;
    bool m_LocalShowSites;
    bool m_LocalControls;
    int m_LocalCountdown;
    bool m_LocalPanelMoved;
    Pose m_LocalPanelPose = Pose.identity;
    bool m_LocalNewMovieOpen, m_LocalNewMovieNameTyped, m_LocalNewMovieTyping, m_LocalNewMovieMoved;
    MovieEntry m_LocalNewMovieDraft;
    string m_LocalNewMovieNote = "", m_LocalNewMovieStartNote = "";
    Pose m_LocalNewMoviePose = Pose.identity;
    // This player's latest changes to the New movie menu, shown at once until the host's copy comes back with them.
    MovieEntry m_PendingDraft;
    ushort m_PendingDraftFields;
    float m_PendingDraftUntil;

    TunnelContainer m_Container;
    TunnelMoviePanel m_Panel;
    MovieSnapshot m_StartingState;
    Coroutine m_Restarting;
    string m_Message = "";
    // On the host (or here, not connected): bindings since it started, when the last was, and when it last said how it goes.
    int m_BindingsSinceStart;
    float m_PlayedFor;
    float m_LastBindingAt = -1f;
    float m_NextReport;
    Vector3 m_Facing;
    bool m_PanelPlacedAtShared;

    public State state => IsSpawned ? (State)m_State.Value : m_LocalState;
    public bool isPlaying => state == State.Playing;
    public bool isPaused => state == State.Paused;
    public bool isRestarting => state == State.Restarting;
    public bool showSites => IsSpawned ? m_ShowSites.Value : m_LocalShowSites;
    public bool controlsShown => IsSpawned ? m_Controls.Value : m_LocalControls;

    /// <summary>
    /// How wide the binding sites are, as a fraction of each capsid's diameter (<see cref="k_MinSiteDiameter"/> to
    /// <see cref="k_MaxSiteDiameter"/>; a tenth at first). Set from the panel's slider, for everyone.
    /// </summary>
    public float siteDiameter => IsSpawned ? m_SiteDiameter.Value : m_LocalSiteDiameter;

    /// <summary>
    /// How long each antibody stays bound, from when it binds (10 s to 1 min; half a minute at first), counted only
    /// while the movie plays. Set from the menu's Binding time slider, for everyone; a change applies to antibodies
    /// that bind from then on.
    /// </summary>
    public float bindingTime => Mathf.Clamp(IsSpawned ? m_BindingTime.Value : m_LocalBindingTime, k_MinBindingTime, k_MaxBindingTime);

    /// <summary>The movie it plays (chosen on its menu), the same for everyone.</summary>
    public MovieDefinition definition
    {
        get
        {
            if (!IsSpawned)
                return m_LocalMovie;
            var entry = m_Movie.Value;
            if (m_Definition == null || !entry.Equals(m_DefinitionFor))
            {
                m_DefinitionFor = entry;
                m_Definition = entry.ToDefinition();
            }
            return m_Definition;
        }
    }

    /// <summary>Which kind of movie it plays: binders on a virus's sites, or in a protein's pocket.</summary>
    public Scenario scenario => definition.pocket ? Scenario.LigandBinding : Scenario.AntibodyAction;

    /// <summary>What people see it called: Antibody action, Ligand binding, or the name someone gave it.</summary>
    public string title => definition.name;

    /// <summary>
    /// Every movie it can play, as its menu lists them: the two built in, then those people made (the host's, in a
    /// session), A to Z.
    /// </summary>
    public List<MovieDefinition> movies
    {
        get
        {
            var list = MovieDefinition.BuiltIn;
            if (IsSpawned)
                foreach (var entry in m_Library)
                    list.Add(entry.ToDefinition());
            else
                list.AddRange(MovieLibrary.All());
            return list;
        }
    }

    /// <summary>The molecules the TS Menu lists (the New movie menu picks receptors and binders from them).</summary>
    public TunnelPrefabRegistry prefabs => m_Prefabs;

    /// <summary>Whether a molecule with binding sites is a receptor in the movie it plays.</summary>
    public bool Includes(CapsidSites capsid) => definition.Includes(capsid);

    /// <summary>
    /// In Ligand binding, each EGFR's capture sphere radius in ångströms at the molecules' true scale (2 to 30 Å;
    /// 10 Å at first), so it grows with the protein's magnification. Set from the menu's slider, for everyone.
    /// </summary>
    public float captureRadius => Mathf.Clamp(IsSpawned ? m_CaptureRadius.Value : m_LocalCaptureRadius, k_MinCaptureRadius, k_MaxCaptureRadius);

    /// <summary>Seconds left before Play again starts it again (0 when it isn't counting down).</summary>
    public int countdown => IsSpawned ? m_Countdown.Value : m_LocalCountdown;

    /// <summary>Whether Play again can be pressed: it has been started (and isn't already starting again).</summary>
    public bool canPlayAgain => state == State.Playing || state == State.Paused || state == State.Ended;

    /// <summary>Whether someone has moved its menu (it then stays where they put it, for everyone, instead of beside the container).</summary>
    public bool panelMoved => IsSpawned ? m_PanelMoved.Value : m_LocalPanelMoved;

    /// <summary>Where its menu was put (meaningful once <see cref="panelMoved"/>).</summary>
    public Pose panelPose => IsSpawned ? new Pose(m_PanelPosition.Value, m_PanelRotation.Value) : m_LocalPanelPose;

    public TunnelContainer container => m_Container;

    /// <summary>Its menu on this headset, once it has been shown.</summary>
    public TunnelMoviePanel panel => m_Panel;

    /// <summary>The starting state Play again goes back to (kept when it started), or null.</summary>
    public MovieSnapshot startingState => m_StartingState;

    /// <summary>The latest message, shown on everyone's panel.</summary>
    public string message => m_Message;

    void Awake() => m_Container = GetComponent<TunnelContainer>();

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        m_State.OnValueChanged += OnStateChanged;
        if (IsServer)
        {
            // What it plays carries over from before it was shared (a container made while not connected).
            m_Movie.Value = m_LocalMovie.ToEntry();
            MovieLibrary.changed += ShareLibrary;
            ShareLibrary();
        }
    }

    public override void OnNetworkDespawn()
    {
        m_State.OnValueChanged -= OnStateChanged;
        MovieLibrary.changed -= ShareLibrary;
        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        MovieLibrary.changed -= ShareLibrary;
        // Its capsid array goes with it (on the host; the others' copies go when the host takes them away).
        if (Application.isPlaying && m_Array.Count > 0 && (!IsSpawned || IsServer))
            RemoveCapsidArray();
        if (m_Panel != null)
            Destroy(m_Panel.gameObject);
        base.OnDestroy();
    }

    // On the host: everyone's list of the movies people made is the host's.
    void ShareLibrary()
    {
        if (!IsSpawned || !IsServer)
            return;
        var stored = MovieLibrary.All();
        bool same = stored.Count == m_Library.Count;
        for (int i = 0; same && i < stored.Count; i++)
            same = stored[i].ToEntry().Equals(m_Library[i]);
        if (same)
            return;
        m_Library.Clear();
        foreach (var movie in stored)
            m_Library.Add(movie.ToEntry());
    }

    void OnStateChanged(byte previous, byte current) => StateChanged((State)previous, (State)current);

    void StateChanged(State previous, State current)
    {
        // Just before the sites first go live, everyone keeps the starting state, to save (and the host, to play again).
        if (current == State.Playing && (previous == State.Ready || previous == State.Ended))
        {
            m_StartingState = Capture();
            m_BindingsSinceStart = 0;
            m_PlayedFor = 0f;
            m_LastBindingAt = -1f;
            m_NextReport = 15f;
            if (AssemblyFor(definition) is PentamerAssembly assembly)
                assembly.Began();
        }
        if (current == State.Ready)
            m_StartingState = null;
        Debug.Log($"[Movie] {name}: {title} {previous} -> {current}");
    }

    #region Controls

    public void SetControls(bool on)
    {
        if (IsSpawned)
            SetControlsRpc(on);
        else
        {
            m_LocalControls = on;
            if (!on)
            {
                m_LocalPanelMoved = false;
                m_LocalNewMovieOpen = false;
                m_LocalNewMovieTyping = false;
            }
        }
    }

    // Hidden, its menu goes back beside the container next time it's shown, and the New movie menu closes.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetControlsRpc(bool on)
    {
        m_Controls.Value = on;
        if (!on)
        {
            m_PanelMoved.Value = false;
            m_NewMovieOpen.Value = false;
            m_NewMovieTyping.Value = false;
        }
    }

    public void SetShowSites(bool on)
    {
        if (IsSpawned)
            SetShowSitesRpc(on);
        else
            m_LocalShowSites = on;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetShowSitesRpc(bool on) => m_ShowSites.Value = on;

    public void SetSiteDiameter(float fraction)
    {
        fraction = Mathf.Clamp(fraction, k_MinSiteDiameter, k_MaxSiteDiameter);
        if (IsSpawned)
            SetSiteDiameterRpc(fraction);
        else
            m_LocalSiteDiameter = fraction;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetSiteDiameterRpc(float fraction) => m_SiteDiameter.Value = Mathf.Clamp(fraction, k_MinSiteDiameter, k_MaxSiteDiameter);

    /// <summary>Sets how long antibodies that bind from now on stay bound (10 to 60 s, whole seconds), for everyone.</summary>
    public void SetBindingTime(float seconds)
    {
        seconds = Mathf.Clamp(Mathf.Round(seconds), k_MinBindingTime, k_MaxBindingTime);
        if (IsSpawned)
            SetBindingTimeRpc(seconds);
        else
            m_LocalBindingTime = seconds;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetBindingTimeRpc(float seconds) => m_BindingTime.Value = Mathf.Clamp(Mathf.Round(seconds), k_MinBindingTime, k_MaxBindingTime);

    /// <summary>Chooses a built-in movie (see <see cref="SetMovie"/>).</summary>
    public void SetScenario(Scenario value) =>
        SetMovie(value == Scenario.LigandBinding ? MovieDefinition.LigandBinding : MovieDefinition.AntibodyAction);

    /// <summary>
    /// Chooses the movie it plays, for everyone. If one is playing (or paused, or starting again) it stops first: every
    /// bound binder lets go and it is ready to start, with what is in the container left as it is. Its sliders take the
    /// movie's settings, and a movie someone made sets the container's medium and heat as they made it.
    /// </summary>
    public void SetMovie(MovieDefinition movie)
    {
        if (movie == null)
            return;
        Debug.Log($"[Movie] {name}: {movie.name} chosen ({(IsSpawned ? (IsServer ? "for everyone" : "asking the host") : "not connected, here only")})");
        if (IsSpawned)
            SetMovieRpc(movie.ToEntry());
        else
            ChooseHere(movie);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetMovieRpc(MovieEntry movie) => ChooseHere(movie.ToDefinition());

    // On the host (or here, not connected). A movie with a magnification of its own sets the Molecules list's
    // Magnification to it (for everyone), so molecules added by hand from then on come out at the movie's size.
    void ChooseHere(MovieDefinition movie, bool setSize = true)
    {
        if (state != State.Ready && state != State.Ended)
        {
            if (m_Restarting != null)
            {
                StopCoroutine(m_Restarting);
                m_Restarting = null;
                SetCountdown(0);
            }
            int released = ReleaseAll($"{movie.name} chosen");
            SetState(State.Ready);
            Debug.Log($"[Movie] {name}: {title} stopped for {movie.name}; {released} let go");
        }
        if (movie.id != definition?.id)
            RemoveCapsidArray();
        if (IsSpawned)
            m_Movie.Value = movie.ToEntry();
        else
            m_LocalMovie = movie.Clone();
        SetCaptureRadius(movie.captureRadius > 0f ? movie.captureRadius : k_DefaultCaptureRadius);
        SetSiteDiameter(movie.siteDiameter > 0f ? movie.siteDiameter : k_DefaultSiteDiameter);
        SetBindingTime(movie.bindingTime > 0f ? movie.bindingTime : k_DefaultBindingTime);
        if (movie.hasStart)
            ApplyStart(movie);
        if (setSize && movie.magnification > 0)
            TunnelMoleculeMenu.SetMagnification(movie.sizeToUse);
        string size = movie.magnification > 0 ? $" at {movie.sizeLabel}" : "";
        if (movie.showsOrbitals)
        {
            Announce($"{movie.name} chosen: the molecule and one of its orbitals are in the container. Choose the orbital and its level on the orbital menu beside it.");
            return;
        }
        if (movie.clicks)
        {
            SetShowSites(true); // copper(I) on: the click reaction as Meldal and Sharpless found it
            var click = GetComponent<TunnelClick>();
            click?.UseDefaults(movie.receptors, movie.binders); // each click movie starts with its own counts
            int azides = click != null ? click.Get(TunnelClick.Setting.Azides) : movie.binders;
            int alkynes = click != null ? click.Get(TunnelClick.Setting.Alkynes) : movie.receptors;
            if (movie.reaction == TunnelClick.k_DnaReaction)
                Announce($"{movie.name} chosen: ► (play, on the box's right) puts in {alkynes} pieces of DNA, half with an alkyne, and {azides} dye azides (the Click menu beside " +
                    "this one sets how many and the copper; ◄◄ ►► on the box, the speed). Watch the DNA with an alkyne take a dye and light up.");
            else
                Announce($"{movie.name} chosen: ► (play, on the box's right) puts in {azides} azides and {alkynes} alkynes (the Click menu beside this one sets how many " +
                    "and the copper; ◄◄ ►► on the box, the speed). Copper(I) catalyst is on (the check row); turn it off and heat the container to compare.");
            return;
        }
        if (movie.piezo)
        {
            SetShowSites(true); // Piezo1 present
            GetComponent<TunnelPiezo>()?.UseDefaults();
            Announce($"{movie.name} chosen: one Piezo1 channel in a patch of membrane. Press ► (play, on the box's right) to put ions above it, then take the probe by " +
                "its handle at the front and press it down into the membrane, or slide Tension on the Piezo menu beside this one; Cut " +
                "shows it in cross-section. Piezo1 present is the check row (off: its gene silenced).");
            return;
        }
        if (movie.transthyretin)
        {
            SetShowSites(false); // no tafamidis: the disease first
            GetComponent<TunnelTransthyretin>()?.UseDefaults();
            Announce($"{movie.name} chosen. Press ► (play, on the box's right) and watch transthyretin fall apart and its copies join the amyloid; then let tafamidis in " +
                "with the check row, and watch it hold transthyretin together. The Transthyretin menu beside this one sets how much of each there is.");
            return;
        }
        if (movie.ribosome)
        {
            SetShowSites(true); // the proteins' names
            GetComponent<TunnelRibosome>()?.UseDefaults();
            Announce($"{movie.name} chosen: the body of the small ribosomal subunit alone (its 16S rRNA's 5' domain, its pieces apart), and its {TunnelRibosome.steps} proteins swimming free. " +
                "Press ► (play, on the box's right) to watch each land when its binding rate says and bring in the rest of the rRNA, or slide Step on the Ribosome menu beside this one " +
                "(paused, Step moves it back or on, and ► goes on from there). Turn, under the box, turns it round. Red: primary binders, amber: secondary, blue: tertiary.");
            return;
        }
        if (movie.spike)
        {
            SetShowSites(false); // no antibodies until the check row lets them in
            GetComponent<TunnelSpike>()?.UseDefaults();
            Announce($"{movie.name} chosen. Press ► (play, on the box's right) to stand native SARS-CoV-2 spikes on a patch of the virus's envelope and watch them spring; " +
                "then try 2P or HexaPro on the Spike menu beside this one, and let antibodies in with the check row.");
            return;
        }
        if (movie.spring)
        {
            SetShowSites(true); // the parts' names
            GetComponent<TunnelSpring>()?.UseDefaults();
            Announce($"{movie.name} chosen: the spike's S2, close up, under its three S1s (see-through). Press ► (play, on the box's right): an antibody binds S1's RBD, " +
                "then HR1 (orange) swings up, pushes S1 and the antibody off and joins the central helix (blue). Then try 2P on the Spring menu: the prolines " +
                "at the hinge hold it, and S1 and the antibody stay on.");
            return;
        }
        if (movie.selfAssembly)
        {
            SetShowSites(true); // the charges are what it is about
            int here = CountAssembling(movie);
            Announce($"{movie.name}{size} chosen: {(here > 0 ? $"{here} {Pieces(movie, here)} in the container" : $"► on the box puts {movie.receptors} {Pieces(movie, movie.receptors)} in the container")}. " +
                "Their magnets pull + to − and push like charges apart. Press ► (play, on the box's right).");
            return;
        }
        Announce(movie.builtIn ? $"{movie.name}{size} chosen: the Molecules list now makes molecules{size}. Press ► (play, on the box's right)."
            : $"{movie.name}{size} chosen: {movie.receptors} {movie.ReceptorWord(movie.receptors)} and {movie.binders} {movie.BinderWord(movie.binders)}. Press ► (play, on the box's right).");
    }

    // A movie someone made sets the container's medium and heat.
    void ApplyStart(MovieDefinition movie)
    {
        if (m_Container == null)
            return;
        m_Container.SetViscosity(movie.viscosity);
        m_Container.SetTemperature(movie.temperature);
        if (Enum.TryParse(movie.motion, out TunnelContainer.Motion motion))
            m_Container.SetMotion(motion);
    }

    /// <summary>
    /// Makes a new movie (from the New movie menu) for everyone: the host stores it (see <see cref="MovieLibrary"/>),
    /// lists it on every container's movie menu, chooses it here and fills this container with its receptors and
    /// binders at the movie's own magnification, scattered and moving (what was in the container goes first).
    /// </summary>
    public void CreateMovie(MovieDefinition movie)
    {
        if (movie == null)
            return;
        movie = movie.Clone();
        movie.magnification = movie.sizeToUse; // a movie always has one from now on
        int magnification = movie.magnification;
        Debug.Log($"[Movie] {name}: New movie \"{movie.name}\": {movie.receptors} {movie.receptor} and {movie.binders} {movie.binder} at ×{magnification:0.#} " +
            $"({(IsSpawned ? (IsServer ? "for everyone" : "asking the host") : "not connected, here only")})");
        if (IsSpawned)
            CreateMovieRpc(movie.ToEntry(), magnification);
        else
            CreateHere(movie, magnification);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void CreateMovieRpc(MovieEntry movie, int magnification) => CreateHere(movie.ToDefinition(), magnification);

    // On the host (or here, not connected).
    void CreateHere(MovieDefinition movie, int magnification)
    {
        var stored = MovieLibrary.Add(movie);
        if (stored == null)
        {
            Announce($"Couldn't store the movie \"{movie.name}\".");
            return;
        }
        ShareLibrary();
        ChooseHere(stored);
        string filled = Fill(stored, magnification);
        Announce($"New movie \"{stored.name}\" made and chosen: {filled} Press ► (play, on the box's right).");
    }

    #region Size

    /// <summary>
    /// The magnification a molecule is at: its size over its toy's in the Molecules list (0 if it isn't one of them).
    /// </summary>
    public float MagnificationOf(GameObject molecule)
    {
        var prefab = molecule != null ? PrefabFor(CapsidSites.MoleculeName(molecule)) : null;
        return prefab != null && prefab.transform.localScale.x > 0f ? molecule.transform.lossyScale.x / prefab.transform.localScale.x : 0f;
    }

    /// <summary>
    /// The molecules in the container whose size isn't the movie's magnification, by name, with the magnification they
    /// are at (rounded); empty when they all match, or the movie has none of its own.
    /// </summary>
    public List<(string name, int magnification)> SizesOff()
    {
        var off = new List<(string name, int magnification)>();
        var movie = definition;
        if (movie.magnification <= 0 || m_Container == null)
            return off;
        int wanted = movie.sizeToUse;
        foreach (var molecule in m_Container.Contents(true))
        {
            float at = MagnificationOf(molecule);
            if (at <= 0f || Mathf.Abs(at - wanted) < 0.05f * wanted)
                continue;
            string molecularName = CapsidSites.MoleculeName(molecule);
            int rounded = Mathf.Max(1, Mathf.RoundToInt(at));
            if (!off.Contains((molecularName, rounded)))
                off.Add((molecularName, rounded));
        }
        return off;
    }

    /// <summary>"EGFR here is ×10; this movie is ×20", or "" when the container's molecules are at the movie's size.</summary>
    public string sizeNote
    {
        get
        {
            var off = SizesOff();
            if (off.Count == 0)
                return "";
            string here = off.Count == 1
                ? $"{off[0].name} here is ×{off[0].magnification}"
                : string.Join(", ", off.Take(3).Select(o => $"{o.name} ×{o.magnification}")) + (off.Count > 3 ? ", ..." : "") + " here";
            return $"{here}; this movie is {definition.sizeLabel}.";
        }
    }

    /// <summary>Whether Match size can be pressed: some molecules here aren't at the movie's size, and it isn't running.</summary>
    public bool canMatchSize => (state == State.Ready || state == State.Ended) && SizesOff().Count > 0;

    /// <summary>
    /// Match size: every molecule in the container is made the movie's magnification, for everyone, staying where it is
    /// in the container. If they would crowd it (as Create would judge), the container grows first, and their places
    /// with it. Each headset resizes what it moves (its owner's), so everyone sees the same; only before Start.
    /// </summary>
    public void MatchSize()
    {
        if (!canMatchSize)
            return;
        int magnification = definition.sizeToUse;
        float grow = GrowthFor(m_Container.Contents(true), magnification);
        Debug.Log($"[Movie] {name}: Match size to ×{magnification} ({sizeNote}); container ×{grow:0.00} " +
            $"({(IsSpawned ? "for everyone" : "not connected, here only")})");
        if (IsSpawned)
            MatchSizeRpc(magnification, grow);
        else
            MatchHere(magnification, grow);
        Announce($"Match size: everything in the container is ×{magnification} now{(grow > 1.01f ? $"; the container grew to {m_Container.transform.lossyScale.x * (IsSpawned ? grow : 1f) * 100f:0} cm to hold them" : "")}.");
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void MatchSizeRpc(int magnification, float grow) => MatchHere(magnification, grow);

    // On each headset: resizes the molecules (and the container) it moves.
    void MatchHere(int magnification, float grow)
    {
        if (m_Container == null)
            return;
        var t = m_Container.transform;
        var centre = t.position;
        var inside = m_Container.Contents(true);
        if (grow > 1.001f && (!IsSpawned || IsOwner))
            t.localScale *= grow;
        int resized = 0;
        foreach (var molecule in inside)
        {
            var prefab = PrefabFor(CapsidSites.MoleculeName(molecule));
            if (prefab == null || !molecule.TryGetComponent(out MoleculeGravity physics) || !physics.simulatedHere)
                continue;
            var position = centre + (molecule.transform.position - centre) * Mathf.Max(1f, grow);
            molecule.transform.localScale = Vector3.one * prefab.transform.localScale.x * magnification;
            molecule.transform.position = position;
            if (physics.body != null)
                physics.body.position = position;
            resized++;
        }
        Physics.SyncTransforms();
        Debug.Log($"[Movie] {name}: {resized} molecule(s) made ×{magnification} here");
    }

    // How much larger the container must be for these molecules at this magnification (1 if it is large enough): room
    // for the largest side by side with space to move, and the molecules taking up at most a tenth of it.
    float GrowthFor(List<GameObject> molecules, float magnification)
    {
        if (m_Container == null || molecules.Count == 0)
            return 1f;
        float largest = 0f, volume = 0f;
        foreach (var molecule in molecules)
        {
            var prefab = PrefabFor(CapsidSites.MoleculeName(molecule));
            if (prefab == null)
                continue;
            float r = RadiusOf(prefab, magnification);
            largest = Mathf.Max(largest, r);
            volume += 4.19f * r * r * r;
        }
        var size = m_Container.transform.lossyScale;
        float smallest = m_Container.isBox ? Mathf.Min(size.x, Mathf.Min(size.y, size.z)) : size.x;
        float containerVolume = m_Container.isBox ? size.x * size.y * size.z : 0.5236f * size.x * size.x * size.x;
        float grow = Mathf.Max(2f * largest * 1.6f / Mathf.Max(1e-4f, smallest), Mathf.Pow(volume * 10f / Mathf.Max(1e-6f, containerVolume), 1f / 3f));
        return Mathf.Max(1f, grow);
    }

    #endregion

    /// <summary>Deletes a movie someone made, for everyone (never a built-in one). Containers that have it chosen and aren't playing it go back to Antibody action.</summary>
    public void DeleteMovie(string id)
    {
        if (string.IsNullOrEmpty(id) || MovieDefinition.IsBuiltInId(id))
            return;
        Debug.Log($"[Movie] {name}: delete the movie {id} ({(IsSpawned ? (IsServer ? "for everyone" : "asking the host") : "not connected, here only")})");
        if (IsSpawned)
            DeleteMovieRpc(id);
        else
            DeleteHere(id);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void DeleteMovieRpc(string id) => DeleteHere(id);

    // On the host (or here, not connected).
    void DeleteHere(string id)
    {
        var movie = MovieLibrary.Find(id);
        if (movie == null || !MovieLibrary.Delete(id))
        {
            Announce("That movie was already deleted.");
            return;
        }
        ShareLibrary();
        foreach (var container in FindObjectsByType<TunnelMovie>(FindObjectsInactive.Exclude))
            if (container != null && container.definition.id == id && (container.state == State.Ready || container.state == State.Ended))
                container.ChooseHere(MovieDefinition.AntibodyAction, false);
        Announce($"Deleted the movie \"{movie.name}\".");
    }

    /// <summary>
    /// On the host (or here, not connected): empties the container of molecules and puts in the movie's receptors and
    /// binders, as the Molecules list makes them at this magnification, scattered where they don't overlap (receptors
    /// first), each moving off in a random direction. A container too small for them all is made larger first. Returns
    /// what it did, for the movie's message.
    /// </summary>
    public string Fill(MovieDefinition movie, float magnification)
    {
        var receptor = PrefabFor(string.IsNullOrEmpty(movie.receptor) ? "2PLV" : movie.receptor);
        var binder = PrefabFor(movie.binder);
        if (m_Container == null || receptor == null || binder == null)
            return "nothing put in (no such molecules in the Molecules list).";
        magnification = Mathf.Max(0.1f, magnification);
        int receptors = Mathf.Clamp(movie.receptors, 0, k_MaxReceptors);
        int binders = Mathf.Clamp(movie.binders, 0, MostBinders(receptor, receptors, binder));

        foreach (var molecule in m_Container.Contents(true))
            TunnelContainer.RemoveForEveryone(molecule);

        float receptorRadius = RadiusOf(receptor, magnification);
        float binderRadius = RadiusOf(binder, magnification);

        // Big enough for every receptor side by side with room to move, and with the molecules taking up at most a
        // tenth of it.
        var t = m_Container.transform;
        var size = t.lossyScale;
        float smallest = m_Container.isBox ? Mathf.Min(size.x, Mathf.Min(size.y, size.z)) : size.x;
        float needSide = 2f * receptorRadius * 1.6f + 4f * binderRadius;
        float volume = receptors * Mathf.Pow(receptorRadius, 3f) * 4.19f + binders * Mathf.Pow(binderRadius, 3f) * 4.19f;
        float containerVolume = m_Container.isBox ? size.x * size.y * size.z : 0.5236f * size.x * size.x * size.x;
        float grow = Mathf.Max(needSide / Mathf.Max(1e-4f, smallest), Mathf.Pow(volume * 10f / Mathf.Max(1e-6f, containerVolume), 1f / 3f));
        string grew = "";
        if (grow > 1.01f)
        {
            t.localScale *= grow;
            Physics.SyncTransforms();
            grew = $" The container grew to {t.lossyScale.x * 100f:0} cm to hold them.";
            Debug.Log($"[Movie] {name}: container made {grow:0.00}× larger for {receptors} {movie.receptor} and {binders} {movie.binder} at ×{magnification:0.#}");
        }

        int madeReceptors = Scatter(receptor, receptors, magnification, receptorRadius, 0.05f);
        int madeBinders = Scatter(binder, binders, magnification, binderRadius, 0.15f);
        string what = $"{madeReceptors} {movie.ReceptorWord(madeReceptors)} and {madeBinders} {movie.BinderWord(madeBinders)} at ×{magnification:0.#}";
        Debug.Log($"[Movie] {name}: filled with {what} (asked for {movie.receptors} and {movie.binders})");
        string missing = madeReceptors < receptors || madeBinders < binders ? " (no room for the rest)" : "";
        string capped = binders < movie.binders ? $" (at most {binders} {movie.BinderWord(binders)} with {receptors} {movie.ReceptorWord(receptors)}: the triangle budget)" : "";
        return $"{what}{missing}{capped}.{grew}";
    }

    /// <summary>
    /// The most binders Create puts in with this many receptors: no more than 100, and within the triangle budget of a
    /// spray of the spawn nozzle (3 million triangles in all).
    /// </summary>
    public static int MostBinders(GameObject receptor, int receptors, GameObject binder)
    {
        int receptorTriangles = receptor != null ? SpawnNozzle.Triangles(receptor) : 0;
        int binderTriangles = binder != null ? Mathf.Max(1, SpawnNozzle.Triangles(binder)) : 1;
        int left = k_TriangleBudget - receptors * receptorTriangles;
        return Mathf.Clamp(left / binderTriangles, 1, k_MaxBinders);
    }

    // Puts this many of a molecule in the container where nothing else is, moving off at this speed in random
    // directions; returns how many it found room for.
    int Scatter(GameObject prefab, int count, float magnification, float radius, float speed, Action<GameObject> prepare = null)
    {
        var t = m_Container.transform;
        var half = t.lossyScale * 0.5f;
        int made = 0;
        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                Vector3 local;
                if (m_Container.isBox)
                {
                    // Inside, clear of the walls by its radius.
                    var room = new Vector3(Mathf.Max(0f, half.x - radius * 1.1f), Mathf.Max(0f, half.y - radius * 1.1f), Mathf.Max(0f, half.z - radius * 1.1f));
                    local = new Vector3(UnityEngine.Random.Range(-room.x, room.x), UnityEngine.Random.Range(-room.y, room.y), UnityEngine.Random.Range(-room.z, room.z));
                }
                else
                {
                    local = UnityEngine.Random.insideUnitSphere * Mathf.Max(0f, half.x - radius * 1.1f);
                }
                var position = t.position + t.rotation * local;
                if (Occupied(position, radius))
                    continue;
                var molecule = Make(prefab, position, UnityEngine.Random.rotation, prefab.transform.localScale.x * magnification,
                    UnityEngine.Random.onUnitSphere * speed, Vector3.zero, false, prepare);
                if (molecule != null)
                    made++;
                Physics.SyncTransforms();
                break;
            }
        }
        return made;
    }

    /// <summary>
    /// How far a molecule made from this prefab at this magnification reaches from its middle (meters): from its drawn
    /// meshes, so a small ligand's grab collider (stretched to 2 cm at ×1) doesn't count.
    /// </summary>
    public static float RadiusOf(GameObject prefab, float magnification)
    {
        if (prefab == null)
            return 0f;
        var root = prefab.transform;
        var toRoot = root.worldToLocalMatrix;
        float reach = 0f;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || Hidden(filter.transform, root))
                continue;
            var m = toRoot * filter.transform.localToWorldMatrix;
            var b = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = b.center + Vector3.Scale(b.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                reach = Mathf.Max(reach, m.MultiplyPoint3x4(p).magnitude);
            }
        }
        static bool Hidden(Transform part, Transform root)
        {
            for (var t = part; t != null && t != root; t = t.parent)
                if (!t.gameObject.activeSelf)
                    return true; // shown only now and then (EGFR's Cys775)
            return false;
        }
        // Box corners overstate a round molecule's reach a little; that only leaves a little more room.
        return reach * Mathf.Abs(root.localScale.x) * magnification * 0.85f;
    }

    /// <summary>
    /// How large a molecule made from this prefab at this magnification is (meters): the longest side of the box round
    /// its drawn meshes, as people would measure it (EGFR is 1.2 cm at ×1).
    /// </summary>
    public static float SizeOf(GameObject prefab, float magnification)
    {
        if (prefab == null)
            return 0f;
        var root = prefab.transform;
        var toRoot = root.worldToLocalMatrix;
        var bounds = new Bounds();
        bool any = false;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !filter.gameObject.activeInHierarchy && prefab.scene.IsValid())
                continue;
            var m = toRoot * filter.transform.localToWorldMatrix;
            var b = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                if (!any)
                    bounds = new Bounds(p, Vector3.zero);
                else
                    bounds.Encapsulate(p);
                any = true;
            }
        }
        var size = bounds.size;
        return Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * Mathf.Abs(root.localScale.x) * magnification;
    }

    static readonly Collider[] s_Overlaps = new Collider[64];

    // Whether another molecule already takes up this spot.
    static bool Occupied(Vector3 position, float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(position, radius * 1.05f, s_Overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var body = s_Overlaps[i].attachedRigidbody;
            if (body != null && body.TryGetComponent(out MoleculeGravity _))
                return true;
        }
        return false;
    }

    /// <summary>Sets the capture spheres' radius in ångströms (2 to 30, whole ångströms), for everyone.</summary>
    public void SetCaptureRadius(float angstroms)
    {
        angstroms = Mathf.Clamp(Mathf.Round(angstroms), k_MinCaptureRadius, k_MaxCaptureRadius);
        if (IsSpawned)
            SetCaptureRadiusRpc(angstroms);
        else
            m_LocalCaptureRadius = angstroms;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetCaptureRadiusRpc(float angstroms) => m_CaptureRadius.Value = Mathf.Clamp(Mathf.Round(angstroms), k_MinCaptureRadius, k_MaxCaptureRadius);

    /// <summary>
    /// Makes the binding sites live, if there is anything in the container for them to do. A container at absolute zero
    /// (no heat, as a new one is) is brought to room temperature first: with no heat nothing in it moves, and nothing
    /// would ever bind.
    /// </summary>
    public void StartMovie()
    {
        if (state != State.Ready && state != State.Ended)
            return;
        var movie = definition;
        if (movie.showsOrbitals)
        {
            Announce($"{movie.name} has nothing to start: choose the orbital and its level on the orbital menu beside the container.");
            return;
        }
        if (movie.selfAssembly)
        {
            StartAssembly(movie);
            return;
        }
        if (movie.clicks)
        {
            StartClick(movie);
            return;
        }
        if (movie.piezo)
        {
            StartPiezo(movie);
            return;
        }
        if (movie.transthyretin)
        {
            StartTransthyretin(movie);
            return;
        }
        if (movie.ribosome)
        {
            StartRibosome(movie);
            return;
        }
        if (movie.spike)
        {
            StartSpike(movie);
            return;
        }
        if (movie.spring)
        {
            StartSpring(movie);
            return;
        }
        int capsids = CountCapsids();
        if (capsids == 0)
        {
            // Another movie's molecules are in the container (EGFR and its ligands while Antibody action is chosen):
            // that is the movie they mean, so it is chosen for them, ready to start.
            var fits = movies.FirstOrDefault(m => m.id != movie.id && CountReceptors(m, true) > 0 && CountBinders(m, true) > 0);
            if (fits != null)
            {
                Debug.Log($"[Movie] {name}: Start with {movie.name} chosen, but the container holds {fits.name}'s molecules: choosing {fits.name}");
                SetMovie(fits);
                Announce($"{movie.name} was chosen, but the container holds {CountReceptors(fits, true)} {fits.ReceptorWord(CountReceptors(fits, true))} and " +
                    $"{CountBinders(fits, true)} {fits.BinderWord(CountBinders(fits, true))}: {fits.name} is chosen now. Press ► (play, on the box's right).");
                return;
            }
            Announce($"{movie.name} is chosen: it needs {Needs(movie)} inside the container.{Outside(movie)} " +
                "To play another movie, choose it in TS Menu > Content > 3D movies.");
            return;
        }
        string warmed = "";
        if (m_Container != null && m_Container.temperature <= 0f)
        {
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
            warmed = " The container had no heat, so it is now 20 °C (nothing moves without heat).";
            Debug.Log($"[Movie] {name}: the container was at absolute zero; warmed to 20 °C so the molecules move");
        }
        SetState(State.Playing);
        int free = CountAntibodies();
        Announce(movie.pocket
            ? $"Playing: {capsids} {movie.ReceptorWord(capsids)}, {free} free {movie.BinderWord(free)}; capture radius {captureRadius:0} Å, each stays bound {bindingTime:0} s.{warmed}"
            : $"Playing: {capsids} {movie.ReceptorWord(capsids)}, {free} {movie.BinderWord(free)}; each stays bound {bindingTime:0} s.{warmed}");
    }

    // Poliovirus assembly: an empty container gets its pentamers first (on the host, or here not connected).
    void StartAssembly(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartAssemblyRpc();
            return;
        }
        string filled = "";
        if (CountAssembling(movie) == 0)
        {
            filled = FillAssembly(movie) + " ";
            // Shaken, as the 3D-printed pentamers are shaken in a jar: they fly straight and meet more often than
            // when jostled at random (the Containers list switches it back).
            if (m_Container != null && m_Container.motion != TunnelContainer.Motion.Ballistic)
            {
                m_Container.SetMotion(TunnelContainer.Motion.Ballistic);
                filled += "The box is shaken (ballistic motion; Random in the Containers list jostles them instead). ";
            }
        }
        int here = CountAssembling(movie);
        if (here < 2)
        {
            Announce($"{movie.name} needs at least two {Pieces(movie, 2)} in the container (none in the Molecules list?).");
            return;
        }
        string warmed = "";
        if (m_Container != null && m_Container.temperature <= 0f)
        {
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
            warmed = " The container had no heat, so it is now 20 °C (nothing moves without heat).";
        }
        SetState(State.Playing);
        Announce($"{filled}Playing: {here} {Pieces(movie, here)}; each edge that comes together holds fast {bindingTime:0} s, then only its magnets hold it.{warmed}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartAssemblyRpc() => StartMovie();

    static string Pieces(MovieDefinition movie, int count) => count == 1 ? "pentamer" : "pentamers";

    /// <summary>A self-assembly movie's pieces in this container (pentamers, plain or capped, of that movie).</summary>
    public int CountAssembling(MovieDefinition movie)
    {
        int count = 0;
        foreach (var p in PentamerCharges.all)
            if (p != null && p.isActiveAndEnabled && Inside(p.body) && string.Equals(p.family, movie.assembles, StringComparison.OrdinalIgnoreCase))
                count++;
        return count;
    }

    /// <summary>
    /// The container's assembly for a self-assembly movie (its Poliovirus assembly or its HK97 assembly), or null:
    /// the one that assembles the movie's molecule.
    /// </summary>
    public PentamerAssembly AssemblyFor(MovieDefinition movie)
    {
        if (movie == null || !movie.selfAssembly)
            return null;
        foreach (var assembly in GetComponents<PentamerAssembly>())
            if (string.Equals(assembly.molecule, movie.assembles, StringComparison.OrdinalIgnoreCase))
                return assembly;
        return null;
    }

    /// <summary>The assembly of the movie chosen now (null unless it is a self-assembly movie this container has).</summary>
    public PentamerAssembly activeAssembly => AssemblyFor(definition);

    /// <summary>
    /// Add pentamer (on the assembly menu): one more pentamer in the container, where there is room, at the movie's
    /// magnification, moving off in a random direction: a plain one, or, with Capped, the capped one there are fewest
    /// of. While it plays it joins in at once. With no room in Poliovirus assembly's container (42 cm with 12 in it), the
    /// container opens up as at Start to put it in, and its walls close back in.
    /// </summary>
    public void AddAssemblyPiece()
    {
        if (IsSpawned && !IsServer)
        {
            AddAssemblyPieceRpc();
            return;
        }
        var movie = definition;
        var assembly = AssemblyFor(movie);
        if (assembly == null)
            return;
        var piece = assembly.PieceToAdd();
        var prefab = piece.prefab;
        if (prefab == null || m_Container == null)
        {
            Announce("No pentamer to put in (run Tunnel > Movie > Build Pentamer Assembly).");
            return;
        }
        int magnification = movie.sizeToUse;
        int before = CountAssembling(movie);
        int made = Scatter(prefab, 1, magnification, PieceRadius(prefab, magnification), 0.1f, go => PentamerAssembly.Apply(go, piece.tubes));
        string opened = "";
        if (made == 0 && movie.id == MovieDefinition.k_PoliovirusAssemblyId && m_Container.transform.parent == null)
        {
            var settled = settledSize;
            var now = m_Container.transform.lossyScale;
            var wanted = Vector3.Max(now, Vector3.one * (0.12f * magnification * (m_Container.isBox ? 1f : PentamerAssembly.k_SphereForBox)));
            if (Vector3.Distance(wanted, now) > 1e-4f)
            {
                m_Closing = false;
                m_Container.Resize(wanted);
                Physics.SyncTransforms();
                made = Scatter(prefab, 1, magnification, PieceRadius(prefab, magnification), 0.1f, go => PentamerAssembly.Apply(go, piece.tubes));
                CloseTo(Vector3.Min(settled, wanted));
                opened = $" The container opened to {wanted.x * 100f:0} cm to find room, and its walls are closing back in to {settled.x * 100f:0} cm.";
            }
        }
        string added = assembly.capped ? CapsidSites.MoleculeName(prefab)
            : assembly.twoKinds && prefab.TryGetComponent(out PentamerCharges kind) ? $"a {assembly.KindName(kind.reversed)} pentamer" : "a pentamer";
        Announce(made > 0 ? $"Added {added}: {before + made} in the container.{opened}"
            : $"There was no room for another pentamer: {before} in the container (make it bigger).");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void AddAssemblyPieceRpc() => AddAssemblyPiece();

    /// <summary>How many capsids Capsid array lays out (5 by 5), and at what magnification (×3: 18 cm across each).</summary>
    public const int k_ArrayCount = 25, k_ArrayMagnification = 3;

    // The capsids Capsid array laid out (on the host, or here not connected), taken away again by the next Capsid array,
    // Play again, Original / Capped or another movie.
    readonly List<PolioCapsid> m_Array = new();

    /// <summary>The capsids Capsid array laid out that are still there (on the host, or here not connected).</summary>
    public IReadOnlyList<PolioCapsid> capsidArray
    {
        get
        {
            m_Array.RemoveAll(c => c == null || !c.isActiveAndEnabled);
            return m_Array;
        }
    }

    /// <summary>Whether this movie can lay out a capsid array: Poliovirus assembly, with its capped pentamers built.</summary>
    public bool canLayOutArray
    {
        get
        {
            var movie = definition;
            var assembly = movie != null && movie.id == MovieDefinition.k_PoliovirusAssemblyId ? AssemblyFor(movie) : null;
            return assembly != null && assembly.capsidPrefab != null && assembly.cappedPrefabs.Count > 0;
        }
    }

    /// <summary>
    /// Capsid array (on the assembly menu): 25 closed capped poliovirus capsids, each its own random layout of the
    /// capped pentamers (see <see cref="PolioCapsid.MakeRandom"/>), laid out 5 by 5 in front of whoever asks, facing
    /// them, at ×3, for everyone; each can be taken, carried and scaled like any molecule, and its card says which it
    /// is. A second Capsid array replaces them; Play again, Original / Capped, another movie or taking the container away
    /// takes them away. Far off
    /// they draw themselves simpler, so all 25 can be seen at once.
    /// </summary>
    public void LayOutCapsidArray()
    {
        var head = Camera.main != null ? Camera.main.transform : null;
        var eyes = head != null ? new Pose(head.position, head.rotation) : new Pose(transform.position - transform.forward, transform.rotation);
        if (IsSpawned && !IsServer)
            LayOutCapsidArrayRpc(eyes.position, eyes.rotation);
        else
            LayOutCapsidArray(eyes, k_ArrayCount);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void LayOutCapsidArrayRpc(Vector3 eyes, Quaternion facing) => LayOutCapsidArray(new Pose(eyes, facing), k_ArrayCount);

    /// <summary>
    /// On the host (or here, not connected): as <see cref="LayOutCapsidArray()"/>, for someone whose eyes are here,
    /// looking that way: <paramref name="count"/> capsids in rows of up to 5, 1.3 m from them, the middle row a little
    /// below their eyes; straight ahead, or turned to the side if that would put them in this container, its panel or
    /// the tunnel's walls (see <see cref="ArrayDirection"/>). They are made a row a frame (one at once would stall every
    /// headset); <see cref="capsidArray"/> fills as they come. Returns how many it will make.
    /// </summary>
    public int LayOutCapsidArray(Pose eyes, int count)
    {
        var movie = definition;
        var assembly = AssemblyFor(movie);
        if (!canLayOutArray || assembly == null)
        {
            Announce("No capped poliovirus capsid to lay out (choose Poliovirus assembly; run Tunnel > Movie > Build Pentamer Assembly).");
            return 0;
        }
        int removed = RemoveCapsidArray();
        var prefab = assembly.capsidPrefab;
        // Each capsid's diameter at ×3, and a third more between them.
        var sphere = prefab.GetComponentInChildren<SphereCollider>(true);
        float across = sphere != null ? 2f * sphere.radius * Mathf.Abs(sphere.transform.lossyScale.x) * k_ArrayMagnification : 0.18f;
        float pitch = across * 1.3f;
        int columns = Mathf.Min(5, Mathf.Max(1, count)), rows = Mathf.CeilToInt(count / (float)columns);
        var size = new Vector2((columns - 1) * pitch + across, (rows - 1) * pitch + across);
        var forward = ArrayDirection(eyes, size, out float turned);
        var right = Vector3.Cross(Vector3.up, forward);
        var middle = eyes.position + forward * k_ArrayDistance + Vector3.down * 0.15f;
        var facing = Quaternion.LookRotation(-forward, Vector3.up);
        var places = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            int row = i / columns, column = i % columns;
            places.Add(middle + right * ((column - (columns - 1) * 0.5f) * pitch) + Vector3.up * (((rows - 1) * 0.5f - row) * pitch));
        }
        string where = Mathf.Abs(turned) < 1f ? "straight ahead" : $"turned {Mathf.Abs(turned):0}° to the {(turned > 0f ? "right" : "left")}, clear of the container and walls";
        Debug.Log($"[Movie] {name}: Capsid array: {count} random capped capsids, {columns} by {rows} at ×{k_ArrayMagnification}, {across * 100f:0} cm across, " +
            $"{k_ArrayDistance} m from {eyes.position:F2}, {where}{(removed > 0 ? $" (the {removed} before taken away)" : "")}");
        m_Laying = StartCoroutine(LayOut(prefab, places, facing, columns, count));
        return count;
    }

    /// <summary>How far from the eyes Capsid array lays its capsids out (meters).</summary>
    public const float k_ArrayDistance = 1.3f;

    Coroutine m_Laying;

    // A row a frame, then says how many loops they have.
    IEnumerator LayOut(GameObject prefab, List<Vector3> places, Quaternion facing, int perFrame, int count)
    {
        var random = new System.Random();
        var made = new List<PolioCapsid>();
        for (int i = 0; i < places.Count; i++)
        {
            if (i > 0 && i % perFrame == 0)
                yield return null;
            var capsid = PolioCapsid.MakeRandom(prefab, places[i], facing, k_ArrayMagnification, random, i + 1, count);
            if (capsid == null)
                continue;
            made.Add(capsid);
            m_Array.Add(capsid);
        }
        m_Laying = null;
        var loops = made.Where(c => c != null).Select(c => c.loops.Count).ToList();
        string range = loops.Count > 0 ? $"{loops.Min()} to {loops.Max()} loops each" : "";
        Debug.Log($"[Movie] {name}: Capsid array: {made.Count} laid out; {range}");
        Announce(made.Count > 0 ? $"Capsid array: {made.Count} capped capsids, each laid out at random ({range}). Take one to look closer; double-click it for its loops."
            : "No capsid could be laid out.");
    }

    /// <summary>
    /// The way (level) to lay out a capsid array of this size from these eyes: straight ahead if the grid there (and a
    /// little room round it) is clear of this container, its panel and the tunnel's walls, and none of them is between
    /// the eyes and it; otherwise the nearest turn
    /// to the side that is (50°, 90°, 130°, then behind), or straight ahead if none is. <paramref name="turned"/>: the
    /// turn (degrees, + to the right).
    /// </summary>
    public Vector3 ArrayDirection(Pose eyes, Vector2 size, out float turned)
    {
        var ahead = Vector3.ProjectOnPlane(eyes.rotation * Vector3.forward, Vector3.up);
        if (ahead.sqrMagnitude < 1e-4f)
            ahead = Vector3.ProjectOnPlane(eyes.rotation * Vector3.up, Vector3.up);
        ahead.Normalize();
        // What it must keep clear of: the container and its panel, a little room round them.
        var keepClear = new List<Bounds>();
        if (m_Container != null)
            foreach (var c in m_Container.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger)
                    keepClear.Add(c.bounds);
        if (m_Panel != null)
            foreach (var r in m_Panel.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.gameObject.activeInHierarchy)
                    keepClear.Add(r.bounds);
        foreach (float angle in new[] { 0f, 50f, -50f, 90f, -90f, 130f, -130f, 180f })
        {
            var forward = Quaternion.AngleAxis(angle, Vector3.up) * ahead;
            var right = Vector3.Cross(Vector3.up, forward);
            var middle = eyes.position + forward * k_ArrayDistance + Vector3.down * 0.15f;
            var grid = new Bounds(middle, Vector3.zero);
            foreach (var corner in new[] { -1f, 1f })
                foreach (var up in new[] { -1f, 1f })
                    grid.Encapsulate(middle + right * (corner * size.x * 0.5f) + Vector3.up * (up * size.y * 0.5f));
            grid.Expand(0.35f); // the capsids' depth, and room round them
            if (keepClear.Any(b => b.Intersects(grid)))
                continue;
            // Seen from the eyes: nothing of the container, its panel or a tunnel segment in the way of the grid's
            // middle, edges and corners (or just behind them).
            bool walled = false;
            for (int i = -1; i <= 1 && !walled; i++)
                for (int j = -1; j <= 1 && !walled; j++)
                {
                    var target = middle + right * (i * size.x * 0.5f) + Vector3.up * (j * size.y * 0.5f) + forward * 0.15f;
                    var to = target - eyes.position;
                    var ray = new Ray(eyes.position, to.normalized);
                    walled = keepClear.Any(k => k.IntersectRay(ray, out float d) && d < to.magnitude);
                    foreach (var hit in Physics.RaycastAll(ray, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
                        if (hit.collider.GetComponentInParent<UnityEngine.XR.Templates.MRTTabletopAssets.TunnelSegmentGeometry>() != null)
                            walled = true;
                }
            if (walled)
                continue;
            turned = angle;
            return forward;
        }
        turned = 0f;
        return ahead;
    }

    /// <summary>On the host (or here, not connected): takes away the capsids Capsid array laid out. Returns how many.</summary>
    public int RemoveCapsidArray()
    {
        if (m_Laying != null)
        {
            StopCoroutine(m_Laying);
            m_Laying = null;
        }
        int taken = 0;
        foreach (var capsid in capsidArray.ToList())
        {
            TunnelContainer.RemoveForEveryone(capsid.gameObject);
            taken++;
        }
        m_Array.Clear();
        return taken;
    }

    /// <summary>
    /// On the host (or here, not connected): every edge lets go, the pentamers in the container and any frozen capsid
    /// still in it are taken away (and a capsid array, see <see cref="LayOutCapsidArray()"/>), and the movie is ready to
    /// Start again (Original / Capped on the assembly menu). Returns how many were taken away.
    /// </summary>
    public int EmptyAssembly(string why)
    {
        if (m_Restarting != null)
        {
            StopCoroutine(m_Restarting);
            m_Restarting = null;
        }
        ReleaseAll(why);
        int taken = RemoveCapsidArray();
        foreach (var p in PentamerCharges.all.ToArray())
            if (p != null && p.isActiveAndEnabled && Inside(p.body))
            {
                TunnelContainer.RemoveForEveryone(p.gameObject);
                taken++;
            }
        foreach (var capsid in PolioCapsid.all.ToArray())
            if (capsid != null && capsid.TryGetComponent(out Rigidbody body) && Inside(body))
            {
                TunnelContainer.RemoveForEveryone(capsid.gameObject);
                taken++;
            }
        SetState(State.Ready);
        return taken;
    }

    /// <summary>The largest a box grows to (each way) to find room for a self-assembly movie's pieces (meters).</summary>
    const float k_MaxAssemblySide = 1.5f;

    /// <summary>
    /// On the host (or here, not connected): puts a self-assembly movie's pieces in the container at its
    /// magnification, scattered where they don't overlap and moving off in random directions. A box is made at least
    /// 12 cm per magnification across each way (60 cm at ×5; a sphere that wide) so they have room to move and meet,
    /// and grows further while they don't all find room.
    /// </summary>
    public string FillAssembly(MovieDefinition movie)
    {
        // Plain pentamers, or (Capped on the assembly menu) the 10 capped ones and two of them again, chosen at random
        // (HK97: 12 capped pentamers, the patterns of their tubes chosen at random).
        var assembly = AssemblyFor(movie);
        var pieces = assembly != null ? assembly.StartPieces() : new List<PentamerAssembly.Piece>();
        if (pieces.Count == 0 && PrefabFor(movie.assembles) is GameObject listed)
            pieces = Enumerable.Repeat(new PentamerAssembly.Piece { prefab = listed }, Mathf.Clamp(movie.receptors, 1, 60)).ToList();
        if (m_Container == null || pieces.Count == 0)
            return $"No {movie.assembles} to put in (run Tunnel > Movie > Build Pentamer Assembly).";
        // Another assembly movie's pieces left in the container go.
        foreach (var other in PentamerCharges.all.ToArray())
            if (other != null && other.isActiveAndEnabled && Inside(other.body) && !string.Equals(other.family, movie.assembles, StringComparison.OrdinalIgnoreCase))
                TunnelContainer.RemoveForEveryone(other.gameObject);
        int magnification = movie.sizeToUse;
        var t = m_Container.transform;
        var before = t.lossyScale;
        // At least 12 cm per magnification, and 3.75 pieces wide (the same for the poliovirus pentamers, 16 cm at ×5;
        // HK97's pentamers are twice as wide), for 12 pieces; Chiral separation as much more room as for 24 pieces (its
        // 30 go in that box).
        var first = pieces[0].prefab;
        float pieceWidth = first != null && first.TryGetComponent(out PentamerCharges charges)
            ? charges.widthAngstroms * PentamerCharges.k_UnitsPerAngstrom * Mathf.Abs(first.transform.localScale.x) * magnification : 0f;
        float side = Mathf.Max(0.12f * magnification, 3.75f * pieceWidth) * Mathf.Pow(Mathf.Max(1f, (assembly != null ? assembly.roomFor : pieces.Count) / (float)PentamerAssembly.k_Count), 1f / 3f);
        var size = t.lossyScale;
        // (A sphere as roomy as such a box: about 1.24 times as wide.)
        var wanted = m_Container.isBox
            ? new Vector3(Mathf.Max(size.x, side), Mathf.Max(size.y, side), Mathf.Max(size.z, side))
            : Vector3.one * Mathf.Max(size.x, side * PentamerAssembly.k_SphereForBox);
        string grew = "";
        if (wanted != size && t.parent == null)
        {
            m_Container.Resize(wanted);
            Physics.SyncTransforms();
            grew = $" The container grew to {wanted.x * 100f:0} × {wanted.y * 100f:0} × {wanted.z * 100f:0} cm to give them room.";
        }
        // Each where nothing else is; while some find no room, the container grows by a sixth each way (up to 1.5 m) and they try again.
        var left = new List<PentamerAssembly.Piece>(pieces);
        for (int round = 0; left.Count > 0 && round < 8; round++)
        {
            if (round > 0)
            {
                size = t.lossyScale;
                if (t.parent != null || Mathf.Min(size.x, Mathf.Min(size.y, size.z)) >= k_MaxAssemblySide)
                    break;
                wanted = Vector3.Min(size * (7f / 6f), Vector3.one * k_MaxAssemblySide);
                m_Container.Resize(Vector3.Max(wanted, size));
                Physics.SyncTransforms();
                wanted = t.lossyScale;
                grew = $" The container grew to {wanted.x * 100f:0} × {wanted.y * 100f:0} × {wanted.z * 100f:0} cm to give them room.";
            }
            left.RemoveAll(piece => Scatter(piece.prefab, 1, magnification, PieceRadius(piece.prefab, magnification), 0.1f,
                go => PentamerAssembly.Apply(go, piece.tubes)) > 0);
        }
        int made = pieces.Count - left.Count;
        string kind = assembly != null && assembly.capped ? "capped " : "";
        string kinds = "";
        if (assembly != null && assembly.twoKinds)
        {
            static bool Reversed(PentamerAssembly.Piece piece) => piece.prefab != null && piece.prefab.TryGetComponent(out PentamerCharges c) && c.reversed;
            int reversedOnes = pieces.Count(Reversed) - left.Count(Reversed);
            kinds = $" ({made - reversedOnes} {assembly.KindName(false)}, {reversedOnes} {assembly.KindName(true)} with their magnets reversed)";
        }
        grew += CloseInForAssembly(movie, before, magnification);
        Debug.Log($"[Movie] {name}: {movie.name}: put {made} {kind}pentamers in at ×{magnification}{kinds}{grew}");
        return $"{made} {kind}{Pieces(movie, made)}{kinds} put in at ×{magnification}.{grew}";
    }

    /// <summary>
    /// Poliovirus assembly's container at first, after Start opens it up to put the pentamers in: a box 8.4 cm per
    /// magnification across (42 cm at ×5; a sphere as roomy, 52 cm). Of the sizes tried in Capsid Assembly (36 to 60 cm
    /// boxes, 52 to 74 cm spheres), its pentamers come together fastest in this one.
    /// </summary>
    public const float k_PoliovirusSidePerMagnification = 0.084f;

    /// <summary>
    /// How fast a container's walls close in after Start opens it up: its size (taken as one vector) moves this many
    /// meters a second toward where it is going, so each side of a box shortens about 2.9 cm a second and 60 cm closes
    /// to 42 cm in about 6 s, as in Capsid Assembly's timed runs.
    /// </summary>
    public const float k_CloseSpeed = 0.05f;

    // The container's size its walls are closing in to (on the host, or here not connected), and the size they last
    // made it (if it is any other size, someone has resized it by hand, and they stop).
    bool m_Closing;
    Vector3 m_ClosingTo, m_ClosedTo;

    /// <summary>Whether the container's walls are closing in after Start opened it up to put pentamers in.</summary>
    public bool isClosing => m_Closing;

    /// <summary>The container's size once its walls have closed in (its size now when they aren't closing in).</summary>
    public Vector3 settledSize => m_Closing ? m_ClosingTo : m_Container != null ? m_Container.transform.lossyScale : Vector3.zero;

    // Poliovirus assembly, after Start opened the container to put the pentamers in: its walls close in to 42 cm (at
    // ×5; a sphere 52 cm), or to the size it was if that was bigger. Returns what to say ("" when it doesn't).
    string CloseInForAssembly(MovieDefinition movie, Vector3 before, int magnification)
    {
        if (movie.id != MovieDefinition.k_PoliovirusAssemblyId || m_Container == null || m_Container.transform.parent != null)
            return "";
        var now = m_Container.transform.lossyScale;
        float side = k_PoliovirusSidePerMagnification * magnification;
        var to = m_Container.isBox
            ? Vector3.Min(now, Vector3.Max(before, Vector3.one * side))
            : Vector3.one * Mathf.Min(now.x, Mathf.Max(before.x, side * PentamerAssembly.k_SphereForBox));
        if (Vector3.Distance(to, now) < 1e-4f)
            return "";
        CloseTo(to);
        return m_Container.isBox
            ? $" Its walls are closing in to {to.x * 100f:0} × {to.y * 100f:0} × {to.z * 100f:0} cm."
            : $" Its walls are closing in to {to.x * 100f:0} cm across.";
    }

    void CloseTo(Vector3 size)
    {
        m_ClosingTo = size;
        m_ClosedTo = m_Container != null ? m_Container.transform.lossyScale : size;
        m_Closing = true;
    }

    // The container's walls closing in, k_CloseSpeed, pushing the pentamers in ahead of them: slow enough that none is
    // left outside (each wall about a third of a millimetre a physics step), quick enough to be done in a few seconds.
    // Not while paused (the pentamers are held still) or counting down to play again. They stop if anyone resizes it
    // by hand.
    void FixedUpdate()
    {
        if (!m_Closing || (IsSpawned && !IsServer))
            return;
        if (m_Container == null || m_Container.transform.parent != null || Vector3.Distance(m_Container.transform.lossyScale, m_ClosedTo) > 1e-3f)
        {
            m_Closing = false;
            Debug.Log($"[Movie] {name}: the container's walls stopped closing in (resized by hand, or gone)");
            return;
        }
        if (state == State.Paused || state == State.Restarting)
            return;
        var next = Vector3.MoveTowards(m_Container.transform.lossyScale, m_ClosingTo, k_CloseSpeed * Time.fixedDeltaTime);
        m_Container.Resize(next, false);
        m_ClosedTo = m_Container.transform.lossyScale;
        if (Vector3.Distance(next, m_ClosingTo) > 1e-5f)
            return;
        m_Closing = false;
        Debug.Log($"[Movie] {name}: the container's walls have closed in: {next.x * 100f:0} × {next.y * 100f:0} × {next.z * 100f:0} cm");
    }

    // How far a self-assembly piece made from this prefab at this magnification reaches from its middle (meters): its
    // farthest point, as a flat pentamer reaches much less far than its bounding box's corners (those if its meshes
    // can't be read).
    static float PieceRadius(GameObject prefab, float magnification)
    {
        if (prefab == null)
            return 0f;
        var root = prefab.transform;
        var toRoot = root.worldToLocalMatrix;
        float reach = 0f;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !filter.gameObject.activeSelf || filter.name.StartsWith("Charge") || filter.transform.parent?.name == "Charges")
                continue;
            if (!filter.sharedMesh.isReadable)
                return RadiusOf(prefab, magnification);
            var m = toRoot * filter.transform.localToWorldMatrix;
            foreach (var v in filter.sharedMesh.vertices)
                reach = Mathf.Max(reach, m.MultiplyPoint3x4(v).magnitude);
        }
        return reach > 0f ? reach * Mathf.Abs(root.localScale.x) * magnification : RadiusOf(prefab, magnification);
    }

    // What binds in this movie, for its messages.
    string Binders(int count) => $"{count} {definition.BinderWord(count)}";

    // What a movie needs in the container, for the message when it can't start.
    static string Needs(MovieDefinition movie) => movie.id == MovieDefinition.k_AntibodyActionId || string.IsNullOrEmpty(movie.receptor)
        ? "a virus (TBSV, 2PLV, Zika or SARS-CoV-2) and some IGG antibodies"
        : $"{(movie.receptor == "EGFR" ? "an" : "a")} {movie.receptor} and some {movie.binder}s (Molecules list or spawn nozzle)";

    // The movie's molecules that are in the tunnel but not in this container.
    string Outside(MovieDefinition movie)
    {
        int receptors = CountReceptors(movie, false) - CountReceptors(movie, true);
        int binders = CountBinders(movie, false) - CountBinders(movie, true);
        if (receptors <= 0 && binders <= 0)
            return "";
        var parts = new List<string>();
        if (receptors > 0)
            parts.Add($"{receptors} {movie.ReceptorWord(receptors)}");
        if (binders > 0)
            parts.Add($"{binders} {movie.BinderWord(binders)}");
        return $" ({string.Join(" and ", parts)} {(receptors + binders == 1 ? "is" : "are")} outside it: carry {(receptors + binders == 1 ? "it" : "them")} in.)";
    }

    /// <summary>A movie's receptors in this container (or anywhere, with inside false).</summary>
    public int CountReceptors(MovieDefinition movie, bool inside)
    {
        int count = 0;
        foreach (var capsid in CapsidSites.all)
            if (capsid != null && capsid.isActiveAndEnabled && movie.Includes(capsid) && (!inside || Inside(capsid.body)))
                count++;
        return count;
    }

    /// <summary>A movie's free binders in this container (or anywhere, with inside false).</summary>
    public int CountBinders(MovieDefinition movie, bool inside)
    {
        int count = 0;
        foreach (var molecule in MoleculeGravity.all)
            if (molecule != null && molecule.isActiveAndEnabled && molecule.TryGetComponent(out AntibodyBinder binder) && binder.enabled
                && movie.IsBinder(molecule.gameObject) && (!inside || Inside(molecule.body)))
                count++;
        return count;
    }

    /// <summary>
    /// On the host (or here, not connected): a receptor in this container has just taken a binder. Counted for the
    /// log's reports of how the movie goes.
    /// </summary>
    public void NoteBinding(CapsidSites receptor)
    {
        m_BindingsSinceStart++;
        m_LastBindingAt = m_PlayedFor;
        Debug.Log($"[Movie] {name}: {title}: binding {m_BindingsSinceStart} since it started, {m_PlayedFor:0} s in ({CountBound()} bound now, {CountAntibodies()} free)");
    }

    // On the host (or here, not connected), while it plays: every half minute the log says how it goes, so a headset's
    // log shows whether binders reach their sites at all, and why not if they don't.
    void Report()
    {
        if (!isPlaying || (IsSpawned && !IsServer) || definition.selfAssembly || definition.clicks || definition.piezo || definition.transthyretin || definition.ribosome || definition.spike || definition.spring)
            return; // Poliovirus assembly, the Click reaction, the Piezo channel, transthyretin, the ribosome, the spikes and the spring report for themselves (see PentamerAssembly, TunnelClick, TunnelPiezo, TunnelTransthyretin, TunnelRibosome, TunnelSpike, TunnelSpring)
        m_PlayedFor += Time.deltaTime;
        if (m_PlayedFor < m_NextReport)
            return;
        m_NextReport = m_PlayedFor + 30f;
        var movie = definition;
        int receptors = CountCapsids(), free = CountAntibodies(), bound = CountBound();
        string heat = m_Container != null ? $"{TunnelContainer.Kelvin(m_Container.temperature) - 273.15f:0} °C, viscosity {m_Container.viscosity:0.0}, {m_Container.motion}" : "";
        string last = m_LastBindingAt < 0f ? "none yet" : $"the last {m_PlayedFor - m_LastBindingAt:0} s ago";
        Debug.Log($"[Movie] {name}: {title} playing {m_PlayedFor:0} s: {receptors} {movie.ReceptorWord(receptors)}, {free} free {movie.BinderWord(free)}, {bound} bound; " +
            $"{m_BindingsSinceStart} binding{(m_BindingsSinceStart == 1 ? "" : "s")} so far ({last}); {heat}" +
            (movie.pocket ? $"; capture radius {captureRadius:0} Å" : $"; sites {siteDiameter * 100f:0}% wide"));
        if (m_BindingsSinceStart == 0 && m_PlayedFor > 50f)
            Debug.LogWarning($"[Movie] {name}: nothing has bound in {m_PlayedFor:0} s: " +
                (receptors == 0 ? $"no {movie.ReceptorWord(1)} in the container" : free == 0 ? $"no free {movie.BinderWord(2)} in the container"
                    : m_Container != null && m_Container.temperature <= 0f ? "the container has no heat, so nothing moves" : $"try a larger {(movie.pocket ? "capture radius" : "binding site")} or more {movie.BinderWord(2)}"));
    }

    public void Pause()
    {
        if (state != State.Playing)
            return;
        SetState(State.Paused);
        Announce("Paused: everything in the container holds still.");
    }

    public void Play()
    {
        if (state != State.Paused)
            return;
        SetState(State.Playing);
        Announce("Playing again.");
    }

    /// <summary>
    /// Play again: every bound antibody lets go at once; after a 5 second countdown everything in the container is put
    /// back as it was when it started (the same molecules where they were, moving as they were, and the container's
    /// viscosity, heat and motion), and it plays again. The host does it, for everyone.
    /// </summary>
    public void PlayAgain()
    {
        if (!canPlayAgain)
            return;
        Debug.Log($"[Movie] {name}: Play again pressed ({(IsSpawned ? (IsServer ? "for everyone" : "asking the host") : "not connected, here only")})");
        if (IsSpawned)
            PlayAgainRpc();
        else
            BeginPlayAgain();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void PlayAgainRpc() => BeginPlayAgain();

    // On the host (or here, not connected).
    void BeginPlayAgain()
    {
        if (!canPlayAgain || m_Restarting != null)
            return;
        if (definition.clicks)
        {
            // The click reaction starts again at once with fresh azides and alkynes.
            var click = GetComponent<TunnelClick>();
            string filled = click != null ? click.Fill() : "";
            SetState(State.Playing);
            Announce($"Playing again: {filled}");
            return;
        }
        if (definition.piezo)
        {
            // The Piezo channel starts again at once: fresh ions, the counts from nothing.
            var piezo = GetComponent<TunnelPiezo>();
            string filled = piezo != null ? piezo.Fill() : "";
            SetState(State.Playing);
            Announce($"Playing again: {filled}");
            return;
        }
        if (definition.transthyretin)
        {
            // Transthyretin starts again at once; the run before stays on the graph as a faint line.
            var ttr = GetComponent<TunnelTransthyretin>();
            string filled = ttr != null ? ttr.Fill() : "";
            SetState(State.Playing);
            Announce($"Playing again: {filled} The faint line on the graph is the run before.");
            return;
        }
        if (definition.ribosome)
        {
            // The ribosome starts again at once from the body alone, its rRNA apart, its proteins free.
            var ribosome = GetComponent<TunnelRibosome>();
            string begun = ribosome != null ? ribosome.Begin() : "";
            SetState(State.Playing);
            Announce($"Playing again: {begun}");
            return;
        }
        if (definition.spike)
        {
            // The spikes start again at once: a fresh set, as the Spike menu says.
            var spikes = GetComponent<TunnelSpike>();
            string filled = spikes != null ? spikes.Fill() : "";
            SetState(State.Playing);
            Announce($"Playing again: {filled}");
            return;
        }
        if (definition.spring)
        {
            // The spring starts again at once: S1 back on, not sprung.
            var spring = GetComponent<TunnelSpring>();
            string begun = spring != null ? spring.Begin() : "";
            SetState(State.Playing);
            Announce($"Playing again: {begun}");
            return;
        }
        int released = ReleaseAll("Play again");
        RemoveCapsidArray();
        SetState(State.Restarting);
        Announce($"Play again: {Binders(released)} let go. Starting again in {Mathf.CeilToInt(m_RestartDelay)} s.");
        m_Restarting = StartCoroutine(Restart());
    }

    /// <summary>
    /// Start for the Click reaction (or Click DNA labelling): the host (or this headset, not connected) fills the
    /// container with azides and alkynes, or DNA and dye azides (see <see cref="TunnelClick.Fill"/>), and it plays.
    /// </summary>
    void StartClick(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartClickRpc();
            return;
        }
        var click = GetComponent<TunnelClick>();
        if (click == null)
        {
            Announce("This container can't play the Click reaction (run Tunnel > Movie > Build Click Reaction).");
            return;
        }
        string filled = click.Fill();
        SetState(State.Playing);
        Announce(movie.reaction == TunnelClick.k_DnaReaction
            ? $"{movie.name}: {filled} Watch for the click: the dye lights up on the DNA it clicks onto; DNA without an alkyne stays dark."
            : $"{movie.name}: {filled} Watch for the click and the green ring.");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartClickRpc()
    {
        if (state == State.Ready || state == State.Ended)
            StartClick(definition);
    }

    /// <summary>
    /// Start for the Piezo channel: the host (or this headset, not connected) puts ions above the membrane (see
    /// <see cref="TunnelPiezo.Fill"/>), and it plays.
    /// </summary>
    void StartPiezo(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartPiezoRpc();
            return;
        }
        var piezo = GetComponent<TunnelPiezo>();
        if (piezo == null)
        {
            Announce("This container can't play the Piezo channel (run Tunnel > Movie > Build Piezo Channel).");
            return;
        }
        string filled = piezo.Fill();
        SetState(State.Playing);
        Announce($"{movie.name}: {filled} Press the probe down by its handle (or slide Tension) and watch the channel open.");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartPiezoRpc()
    {
        if (state == State.Ready || state == State.Ended)
            StartPiezo(definition);
    }

    /// <summary>
    /// Start for Tafamidis and transthyretin: the host (or this headset, not connected) puts transthyretin in (see
    /// <see cref="TunnelTransthyretin.Fill"/>), and it plays.
    /// </summary>
    void StartTransthyretin(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartTransthyretinRpc();
            return;
        }
        var ttr = GetComponent<TunnelTransthyretin>();
        if (ttr == null)
        {
            Announce("This container can't play Tafamidis and transthyretin (run Tunnel > Movie > Build Transthyretin).");
            return;
        }
        string filled = ttr.Fill();
        SetState(State.Playing);
        Announce($"{movie.name}: {filled} " + (ttr.drugIn ? "Watch tafamidis go in and hold them together."
            : "Watch them fall apart now and then, and the amyloid grow; then let tafamidis in with the check row."));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartTransthyretinRpc()
    {
        if (state == State.Ready || state == State.Ended)
            StartTransthyretin(definition);
    }

    /// <summary>
    /// Start for Ribosome assembly: the host (or this headset, not connected) goes back to the 16S rRNA apart with its
    /// proteins free (see <see cref="TunnelRibosome.Begin"/>), and it plays: each protein lands at its time.
    /// </summary>
    void StartRibosome(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartRibosomeRpc();
            return;
        }
        var ribosome = GetComponent<TunnelRibosome>();
        if (ribosome == null)
        {
            Announce("This container can't play Ribosome assembly (run Tunnel > Movie > Build Ribosome Assembly).");
            return;
        }
        string begun = ribosome.Begin(true); // a step set by hand before Start: it goes on from there
        SetState(State.Playing);
        Announce($"{movie.name}: {begun} Watch each protein leave the swim, land, and pull its rRNA in.");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartRibosomeRpc()
    {
        if (state == State.Ready || state == State.Ended)
            StartRibosome(definition);
    }

    /// <summary>
    /// Start for Spike: locked or sprung: the host (or this headset, not connected) stands the spikes on the membrane
    /// (see <see cref="TunnelSpike.Fill"/>), and it plays.
    /// </summary>
    void StartSpike(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartSpikeRpc();
            return;
        }
        var spikes = GetComponent<TunnelSpike>();
        if (spikes == null)
        {
            Announce("This container can't play Spike: locked or sprung (run Tunnel > Movie > Build Spike).");
            return;
        }
        string filled = spikes.Fill();
        SetState(State.Playing);
        Announce($"{movie.name}: {filled} " + (spikes.prolines == TunnelSpike.Prolines.Native
            ? "Watch for one that springs: S1 drifts off and S2 shoots up into a rod."
            : "The glowing prolines hold them in their first shape."));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartSpikeRpc()
    {
        if (state == State.Ready || state == State.Ended)
            StartSpike(definition);
    }

    /// <summary>
    /// Start for Spike: the spring, close up: the host (or this headset, not connected) puts S1 back on and runs the
    /// program (see <see cref="TunnelSpring.Begin"/>): an antibody binds S1's RBD, then HR1 swings up and pushes S1 and the
    /// antibody off, or strains against the prolines and they stay on.
    /// </summary>
    void StartSpring(MovieDefinition movie)
    {
        if (IsSpawned && !IsServer)
        {
            StartSpringRpc();
            return;
        }
        var spring = GetComponent<TunnelSpring>();
        if (spring == null || !spring.ready)
        {
            Announce("This container can't play Spike: the spring, close up (run Tunnel > Movie > Build Spike).");
            return;
        }
        string begun = spring.Begin(true); // the spring set by hand before Start: it goes on from there
        SetState(State.Playing);
        Announce($"{movie.name}: {begun}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void StartSpringRpc()
    {
        if (state == State.Ready || state == State.Ended)
            StartSpring(definition);
    }

    /// <summary>On the host (or here, not connected): every antibody bound to a virus (and ligand bound to a protein) in the container lets go. Returns how many.</summary>
    public int ReleaseAll(string why)
    {
        int released = 0;
        foreach (var assembly in GetComponents<PentamerAssembly>())
            released += assembly.ReleaseAll(why);
        foreach (var capsid in CapsidSites.all.ToArray())
            if (capsid != null && Inside(capsid.body))
                released += capsid.ReleaseAll(why);
        return released;
    }

    IEnumerator Restart()
    {
        for (int left = Mathf.CeilToInt(m_RestartDelay); left > 0; left--)
        {
            SetCountdown(left);
            yield return new WaitForSeconds(Mathf.Min(1f, m_RestartDelay));
        }
        SetCountdown(0);
        int restored = RestoreStartingState();
        m_Restarting = null;
        SetState(State.Playing);
        Announce(restored >= 0
            ? $"Playing again from the start: {restored} molecule{(restored == 1 ? "" : "s")} as they were; " +
                (definition.selfAssembly ? $"each edge holds fast {bindingTime:0} s." : $"each {definition.BinderWord(1)} stays bound {bindingTime:0} s.")
            : "Playing again (no starting state was kept, so the container is as it was).");
    }

    void SetCountdown(int seconds)
    {
        if (IsSpawned)
            m_Countdown.Value = (byte)Mathf.Clamp(seconds, 0, 255);
        else
            m_LocalCountdown = seconds;
    }

    /// <summary>
    /// On the host (or here, not connected): takes the molecules now in the container away and makes those of the
    /// starting state in their places (in the container's own frame, so it works wherever the container is now),
    /// with their sizes, motion and spin, and sets the container's viscosity, heat and motion as they were. Returns
    /// how many molecules it made, or -1 if no starting state was kept.
    /// </summary>
    public int RestoreStartingState()
    {
        var snapshot = m_StartingState;
        if (snapshot == null || m_Container == null)
            return -1;
        foreach (var molecule in MoleculeGravity.all.ToArray())
            if (molecule != null && molecule.isActiveAndEnabled && Inside(molecule.body))
                TunnelContainer.RemoveForEveryone(molecule.gameObject);

        var c = snapshot.container;
        m_Container.SetViscosity(c.viscosity);
        m_Container.SetTemperature(c.temperatureSetting);
        if (Enum.TryParse(c.motion, out TunnelContainer.Motion motion))
            m_Container.SetMotion(motion);

        // Kept in the container's own frame, turned with it but not scaled (see Capture). Poliovirus assembly's container
        // opens up again to its size at Start, so they all go back where they were, and then closes back in.
        var t = m_Container.transform;
        var settled = settledSize;
        bool reopened = definition.id == MovieDefinition.k_PoliovirusAssemblyId && t.parent == null
            && string.Equals(c.shape, m_Container.shape.ToString(), StringComparison.Ordinal) && (c.size.x > settled.x || c.size.y > settled.y || c.size.z > settled.z);
        if (reopened)
        {
            m_Closing = false;
            m_Container.Resize(Vector3.Max(settled, c.size));
            Physics.SyncTransforms();
        }
        int made = 0;
        foreach (var m in snapshot.molecules)
        {
            var prefab = PrefabFor(m.molecule);
            foreach (var assembly in GetComponents<PentamerAssembly>())
                if (prefab == null)
                    prefab = assembly.PrefabNamed(m.molecule); // a capped pentamer (not in the Molecules list)
            if (prefab == null)
            {
                Debug.LogWarning($"[Movie] {name}: no {m.molecule} in the Molecules list to put back");
                continue;
            }
            ulong tubes = unchecked((ulong)m.tubes);
            Make(prefab, t.position + t.rotation * m.position, t.rotation * m.rotation, m.scale,
                t.rotation * m.velocity, t.rotation * m.spin, m.parked, go => PentamerAssembly.Apply(go, tubes));
            made++;
        }
        if (reopened)
            CloseTo(settled);
        Debug.Log($"[Movie] {name}: starting state put back, {made} of {snapshot.molecules.Count} molecules{(reopened ? ", the container opened up again to its size at Start and closing back in" : "")}");
        return made;
    }

    // The prefab the Molecules list makes a molecule of this name from.
    GameObject PrefabFor(string molecule)
    {
        if (m_Prefabs == null)
            return null;
        foreach (var entry in m_Prefabs.molecules)
            if (entry != null && entry.prefab != null && string.Equals(entry.name, molecule, StringComparison.OrdinalIgnoreCase))
                return entry.prefab;
        foreach (var entry in m_Prefabs.molecules)
            if (entry != null && entry.prefab != null && string.Equals(CapsidSites.MoleculeName(entry.prefab), molecule, StringComparison.OrdinalIgnoreCase))
                return entry.prefab;
        return null;
    }

    // One molecule, made as the Molecules list makes one: sized and placed before it wakes (its network transform
    // takes its pose when it's created), then spawned for everyone, moving (or parked, if it was).
    GameObject Make(GameObject prefab, Vector3 position, Quaternion rotation, float scale, Vector3 velocity, Vector3 spin, bool parked,
        Action<GameObject> prepare = null)
    {
        var holder = new GameObject("Movie Molecule Holder");
        holder.SetActive(false);
        var molecule = Instantiate(prefab, holder.transform);
        if (scale > 0f)
            molecule.transform.localScale = Vector3.one * scale;
        molecule.transform.SetPositionAndRotation(position, rotation);
        if (molecule.TryGetComponent(out XRMultiplayer.NetworkPhysicsInteractable networkPhysics))
            networkPhysics.spawnLocked = parked;
        prepare?.Invoke(molecule); // (HK97's capped pentamers: the pattern of their tubes, shared as they are spawned)
        molecule.transform.SetParent(null, true);
        Destroy(holder);

        if (IsSpawned && molecule.TryGetComponent(out NetworkObject networkObject))
            networkObject.Spawn(true);
        if (!parked && molecule.TryGetComponent(out Rigidbody body))
        {
            body.constraints = RigidbodyConstraints.None;
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.angularVelocity = spin;
        }
        return molecule;
    }

    void SetState(State value)
    {
        if (IsSpawned)
        {
            if (IsServer)
                m_State.Value = (byte)value;
            else
                SetStateRpc((byte)value);
            return;
        }
        var previous = m_LocalState;
        m_LocalState = value;
        if (previous != value)
            StateChanged(previous, value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetStateRpc(byte value) => m_State.Value = value;

    /// <summary>A message on everyone's panel (and in the log).</summary>
    public void Announce(string text)
    {
        if (IsSpawned)
            AnnounceRpc(text);
        else
            ShowMessage(text);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void AnnounceRpc(string text) => ShowMessage(text);

    void ShowMessage(string text)
    {
        m_Message = text;
        Debug.Log($"[Movie] {name}: {text}");
    }

    static string Viruses(int count) => count == 1 ? "1 virus" : $"{count} viruses";

    #endregion

    #region Cast

    bool Inside(Rigidbody body) => body != null && m_Container != null && m_Container.Contains(body.worldCenterOfMass);

    // Whether a molecule with sites plays in this movie as its receptor.
    bool InThisMovie(CapsidSites capsid) => definition.Includes(capsid);

    /// <summary>The movie's receptors in the container: viruses (Antibody action), EGFRs (Ligand binding), or a made movie's.</summary>
    public int CountCapsids()
    {
        int count = 0;
        foreach (var capsid in CapsidSites.all)
            if (capsid != null && InThisMovie(capsid) && Inside(capsid.body))
                count++;
        return count;
    }

    /// <summary>Those with every site taken: fully green viruses, or light blue EGFRs (their ligand bound).</summary>
    public int CountCovered()
    {
        int count = 0;
        foreach (var capsid in CapsidSites.all)
            if (capsid != null && InThisMovie(capsid) && capsid.fullyCovered && Inside(capsid.body))
                count++;
        return count;
    }

    /// <summary>The movie's free binders in the container: antibodies (Antibody action), ligands (Ligand binding), or a made movie's.</summary>
    public int CountAntibodies()
    {
        int count = 0;
        foreach (var molecule in MoleculeGravity.all)
            if (molecule != null && molecule.isActiveAndEnabled && molecule.TryGetComponent(out AntibodyBinder binder) && binder.enabled
                && definition.IsBinder(molecule.gameObject) && Inside(molecule.body))
                count++;
        return count;
    }

    /// <summary>Binders bound in the container: antibodies on viruses, or ligands in EGFR pockets.</summary>
    public int CountBound()
    {
        int count = 0;
        foreach (var capsid in CapsidSites.all)
            if (capsid != null && InThisMovie(capsid) && Inside(capsid.body))
                count += capsid.bindingCount;
        return count;
    }

    #endregion

    void Update()
    {
        ShowPanel();
        Report();
    }

    #region Panel

    void ShowPanel()
    {
        if (!controlsShown)
        {
            if (m_Panel != null)
                m_Panel.gameObject.SetActive(false);
            return;
        }
        if (m_Panel == null)
        {
            if (m_PanelPrefab == null)
                return;
            m_Panel = Instantiate(m_PanelPrefab);
            m_Panel.name = $"{name.Replace("(Clone)", "")} 3D Movie Menu";
            m_Panel.Bind(this);
        }
        if (!m_Panel.gameObject.activeSelf)
        {
            m_Panel.gameObject.SetActive(true);
            m_PanelPlacedAtShared = false;
            if (!panelMoved)
                PlacePanel(true);
        }
    }

    void LateUpdate()
    {
        RidePanelWithWall();
        if (m_Panel == null || !m_Panel.gameObject.activeSelf || m_Panel.ownPose)
            return;
        if (panelMoved)
            FollowSharedPose();
        else
        {
            m_PanelPlacedAtShared = false;
            PlacePanel(false);
        }
    }

    UnityEngine.XR.Templates.MRTTabletopAssets.TunnelSegmentGeometry m_PanelWall;

    /// <summary>
    /// A menu someone laid flat on a tunnel wall goes with the tunnel when someone moves it: the host (or this headset,
    /// when not connected) moves where it was put by the same amount (see <see cref="TunnelWallRide"/>).
    /// </summary>
    void RidePanelWithWall()
    {
        if (m_Panel == null || !panelMoved || m_Panel.ownPose || (IsSpawned && !IsServer))
        {
            m_PanelWall = null;
            return;
        }
        if (m_PanelWall != null && TunnelWallRide.Moved(m_PanelWall, out var move))
        {
            var pose = panelPose;
            var position = move.MultiplyPoint3x4(pose.position);
            var rotation = move.rotation * pose.rotation;
            if (IsSpawned)
                StorePanelPose(position, rotation);
            else
                m_LocalPanelPose = new Pose(position, rotation);
            return;
        }
        m_PanelWall = PanelWallAt(panelPose);
    }

    // The wall a menu at this pose lies flat on (as SnapPanel lays it), or null.
    UnityEngine.XR.Templates.MRTTabletopAssets.TunnelSegmentGeometry PanelWallAt(Pose pose)
    {
        var middle = pose.position + pose.rotation * new Vector3(0f, m_Panel.centreOffset, 0f);
        if (!TunnelWallSnap.TryFind(middle, new Vector2(m_Panel.width * 0.5f, m_Panel.totalHeight * 0.5f), m_Panel.back, 0.05f, out var onWall, out var wall))
            return null;
        var snapped = onWall.position - onWall.rotation * new Vector3(0f, m_Panel.centreOffset, 0f);
        return (snapped - pose.position).sqrMagnitude < 1e-4f && Quaternion.Angle(onWall.rotation, pose.rotation) < 2f ? wall : null;
    }

    // Moved by someone: the menu goes where they put it (gliding there while it's being carried).
    void FollowSharedPose()
    {
        var pose = panelPose;
        var t = m_Panel.transform;
        if (!m_PanelPlacedAtShared || (t.position - pose.position).sqrMagnitude > 1f)
        {
            m_PanelPlacedAtShared = true;
            t.SetPositionAndRotation(pose.position, pose.rotation);
        }
        else
        {
            float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
            t.SetPositionAndRotation(Vector3.Lerp(t.position, pose.position, k), Quaternion.Slerp(t.rotation, pose.rotation, k));
        }
        m_Panel.PlaceKeyboard(0.12f);
    }

    /// <summary>
    /// Shares where its menu is now, for everyone: while it's carried (often, and it may be skipped) and where it's
    /// let go (always arrives). From then on it stays there instead of beside the container, until the controls are
    /// hidden.
    /// </summary>
    public void SetPanelPose(Pose pose, bool final)
    {
        if (!IsSpawned)
        {
            m_LocalPanelMoved = true;
            m_LocalPanelPose = pose;
            return;
        }
        if (final)
            PanelPoseRpc(pose.position, pose.rotation);
        else
            PanelPoseMovingRpc(pose.position, pose.rotation);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void PanelPoseRpc(Vector3 position, Quaternion rotation) => StorePanelPose(position, rotation);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void PanelPoseMovingRpc(Vector3 position, Quaternion rotation) => StorePanelPose(position, rotation);

    void StorePanelPose(Vector3 position, Quaternion rotation)
    {
        m_PanelPosition.Value = position;
        m_PanelRotation.Value = rotation;
        m_PanelMoved.Value = true;
    }

    /// <summary>
    /// Where its menu, let go of here, lies: flat on a tunnel wall if its middle is within reach of one (see
    /// <see cref="TunnelWallSnap"/>), else where it is. True if it went onto a wall.
    /// </summary>
    public bool SnapPanel(out Pose pose)
    {
        var t = m_Panel.transform;
        pose = new Pose(t.position, t.rotation);
        // The canvas's middle isn't the whole menu's (the bar is above it): the whole menu, bar too, goes on the wall.
        var middle = t.TransformPoint(new Vector3(0f, m_Panel.centreOffset, 0f));
        if (!TunnelWallSnap.TryFind(middle, new Vector2(m_Panel.width * 0.5f, m_Panel.totalHeight * 0.5f), m_Panel.back, m_PanelSnapDistance, out var onWall, out var wall))
            return false;
        pose = new Pose(onWall.position - onWall.rotation * new Vector3(0f, m_Panel.centreOffset, 0f), onWall.rotation);
        Debug.Log($"[Movie] {name}: menu set flat on the wall of {wall.name} at {pose.position.y:F2} m");
        return true;
    }

    /// <summary>
    /// Beside the container, on its left as whoever looks at it sees it, half way up, facing them; it turns (and moves
    /// round) to face them only while they aren't typing. On a mixed reality box set into a wall it lies flat on the
    /// wall, left of the box's front, facing into the tunnel. (Once someone moves it, it stays where they put it.)
    /// </summary>
    public void PlacePanel(bool snap)
    {
        if (m_Panel == null)
            return;
        var t = m_Container != null ? m_Container.transform : transform;
        float halfWidth = m_Panel.width * 0.5f;

        if (m_Container != null && m_Container.isSetInWall)
        {
            var normal = m_Container.frontNormal; // out of the wall, into the tunnel
            var left = Vector3.Cross(Vector3.up, normal).normalized;
            var front = t.position + normal * Extent(normal);
            m_Panel.transform.SetPositionAndRotation(front + left * (Extent(left) + m_PanelGap + halfWidth) + normal * 0.01f,
                Quaternion.LookRotation(-normal, Vector3.up));
            m_Facing = normal;
            m_Panel.PlaceKeyboard(0.12f);
            return;
        }

        var head = Camera.main != null ? Camera.main.transform.position : t.position - t.forward;
        var toHead = head - t.position;
        toHead.y = 0f;
        if (toHead.sqrMagnitude > 1e-4f && (!m_Panel.typing || snap || m_Facing == Vector3.zero))
        {
            toHead.Normalize();
            m_Facing = snap || m_Facing == Vector3.zero ? toHead : Vector3.Slerp(m_Facing, toHead, 1f - Mathf.Exp(-3f * Time.deltaTime)).normalized;
        }
        var facing = m_Facing != Vector3.zero ? m_Facing : -t.forward;
        var side = Vector3.Cross(Vector3.up, facing).normalized; // their left
        m_Panel.transform.SetPositionAndRotation(t.position + side * (Extent(side) + m_PanelGap + halfWidth),
            Quaternion.LookRotation(-facing, Vector3.up));
        m_Panel.PlaceKeyboard(0.12f);
    }

    // How far the container reaches from its middle along a direction (its half size that way; a sphere's radius).
    float Extent(Vector3 direction)
    {
        var t = m_Container != null ? m_Container.transform : transform;
        var half = t.lossyScale * 0.5f;
        return m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere
            ? Mathf.Abs(half.x)
            : Mathf.Abs(Vector3.Dot(t.right, direction)) * Mathf.Abs(half.x) + Mathf.Abs(Vector3.Dot(t.up, direction)) * Mathf.Abs(half.y)
                + Mathf.Abs(Vector3.Dot(t.forward, direction)) * Mathf.Abs(half.z);
    }

    // Which way the controls on the box face (out of its front toward whoever looks at it), turning with them gently.
    Vector3 m_BoxFacing;

    /// <summary>
    /// Where the controls on the box itself go (see <see cref="TunnelMovieTransport"/>): the strip of video buttons
    /// beside the box's right edge and the Turn slider under its bottom edge, as whoever looks at its front sees them,
    /// both on the plane of its front and facing them, this gap (meters) from the box; their middles are given, from
    /// the strip's half width and the slider's half height. On a mixed reality box set into a wall they lie flat on the
    /// wall just outside its opening, facing into the tunnel; on a free box they face whoever looks at it, turning
    /// round with them gently (as the menu does). Also says how wide the box's front is (meters).
    /// </summary>
    public void BoxControlPoses(float stripHalfWidth, float turnHalfHeight, float gap, out Pose right, out Pose bottom, out float frontWidth)
    {
        var t = m_Container != null ? m_Container.transform : transform;
        Vector3 facing;
        float off;
        if (m_Container != null && m_Container.isSetInWall)
        {
            facing = m_Container.frontNormal; // out of the wall, into the tunnel
            off = 0.01f;
            m_BoxFacing = facing;
        }
        else
        {
            var head = Camera.main != null ? Camera.main.transform.position : t.position - t.forward;
            var toHead = head - t.position;
            toHead.y = 0f;
            if (toHead.sqrMagnitude > 1e-4f)
            {
                toHead.Normalize();
                m_BoxFacing = m_BoxFacing == Vector3.zero || !Application.isPlaying
                    ? toHead
                    : Vector3.Slerp(m_BoxFacing, toHead, 1f - Mathf.Exp(-3f * Time.deltaTime)).normalized;
            }
            facing = m_BoxFacing != Vector3.zero ? m_BoxFacing : -t.forward;
            off = 0.005f;
        }
        var up = Vector3.ProjectOnPlane(Vector3.up, facing);
        up = up.sqrMagnitude > 1e-6f ? up.normalized : t.up;
        var rightward = Vector3.Cross(facing, up).normalized; // their right, looking at the front
        var front = t.position + facing * (Extent(facing) + off);
        var rotation = Quaternion.LookRotation(-facing, up);
        right = new Pose(front + rightward * (Extent(rightward) + gap + stripHalfWidth), rotation);
        bottom = new Pose(front - up * (Extent(up) + gap + turnHalfHeight), rotation);
        frontWidth = 2f * Extent(rightward);
    }

    #endregion

    #region New movie menu

    /// <summary>Whether the New movie menu is open, for everyone (New movie... on any headset opens and closes it).</summary>
    public bool newMovieOpen => IsSpawned ? m_NewMovieOpen.Value : m_LocalNewMovieOpen;

    /// <summary>
    /// The movie being set on the New movie menu, the same for everyone (this player's own latest change shown at once,
    /// until the host's copy has it).
    /// </summary>
    public MovieEntry newMovieDraft
    {
        get
        {
            if (!IsSpawned)
                return m_LocalNewMovieDraft;
            var shared = m_NewMovieDraft.Value;
            if (m_PendingDraftFields == 0 || Time.unscaledTime >= m_PendingDraftUntil)
                return shared;
            var shown = MergeDraft(shared, m_PendingDraft, m_PendingDraftFields);
            if (shown.Equals(shared))
                m_PendingDraftFields = 0; // the host has it
            return shown;
        }
    }

    /// <summary>Whether someone has typed the New movie's name (choosing another receptor then keeps it).</summary>
    public bool newMovieNameTyped => IsSpawned ? m_NewMovieNameTyped.Value : m_LocalNewMovieNameTyped;

    /// <summary>Whether the New movie menu's keyboard is out for its name, on every headset.</summary>
    public bool newMovieTyping => newMovieOpen && (IsSpawned ? m_NewMovieTyping.Value : m_LocalNewMovieTyping);

    /// <summary>The New movie menu's latest note (or ""), and its note about the starting conditions (or "").</summary>
    public string newMovieNote => IsSpawned ? m_NewMovieNote.Value.ToString() : m_LocalNewMovieNote;

    public string newMovieStartNote => IsSpawned ? m_NewMovieStartNote.Value.ToString() : m_LocalNewMovieStartNote;

    /// <summary>Whether someone has taken the New movie menu by its bar and moved it (it then stays where they put it).</summary>
    public bool newMovieMoved => IsSpawned ? m_NewMovieMoved.Value : m_LocalNewMovieMoved;

    /// <summary>Where the New movie menu is, for everyone.</summary>
    public Pose newMoviePose => IsSpawned ? new Pose(m_NewMoviePosition.Value, m_NewMovieRotation.Value) : m_LocalNewMoviePose;

    /// <summary>
    /// Opens the New movie menu for everyone, set to this movie, with this note about its starting conditions, at
    /// this place (beside the movie menu as whoever opened it sees it).
    /// </summary>
    public void OpenNewMovie(MovieEntry draft, string startNote, Pose pose)
    {
        Debug.Log($"[Movie] {name}: New movie menu opened ({(IsSpawned ? "for everyone" : "not connected, here only")})");
        m_PendingDraftFields = 0;
        if (IsSpawned)
        {
            OpenNewMovieRpc(draft, startNote ?? "", pose.position, pose.rotation);
            return;
        }
        m_LocalNewMovieDraft = draft;
        m_LocalNewMovieNameTyped = false;
        m_LocalNewMovieTyping = false;
        m_LocalNewMovieNote = "";
        m_LocalNewMovieStartNote = startNote ?? "";
        m_LocalNewMovieMoved = false;
        m_LocalNewMoviePose = pose;
        m_LocalNewMovieOpen = true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void OpenNewMovieRpc(MovieEntry draft, string startNote, Vector3 position, Quaternion rotation)
    {
        m_NewMovieDraft.Value = draft;
        m_NewMovieNameTyped.Value = false;
        m_NewMovieTyping.Value = false;
        m_NewMovieNote.Value = default;
        m_NewMovieStartNote.Value = Fixed128(startNote);
        m_NewMovieMoved.Value = false;
        m_NewMoviePosition.Value = position;
        m_NewMovieRotation.Value = rotation;
        m_NewMovieOpen.Value = true;
    }

    /// <summary>Closes the New movie menu (and its keyboard), for everyone.</summary>
    public void CloseNewMovie()
    {
        Debug.Log($"[Movie] {name}: New movie menu closed ({(IsSpawned ? "for everyone" : "not connected, here only")})");
        if (IsSpawned)
            CloseNewMovieRpc();
        else
        {
            m_LocalNewMovieOpen = false;
            m_LocalNewMovieTyping = false;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void CloseNewMovieRpc()
    {
        m_NewMovieOpen.Value = false;
        m_NewMovieTyping.Value = false;
    }

    /// <summary>
    /// Changes what is set on the New movie menu, for everyone: only the settings named in <paramref name="fields"/>
    /// (see <see cref="TunnelNewMoviePanel.DraftFields"/>) are taken from <paramref name="edited"/>, so two players
    /// changing different settings at once both keep their change.
    /// </summary>
    public void EditNewMovie(MovieEntry edited, ushort fields)
    {
        if (fields == 0)
            return;
        if (!IsSpawned)
        {
            m_LocalNewMovieDraft = MergeDraft(m_LocalNewMovieDraft, edited, fields);
            return;
        }
        if (Time.unscaledTime >= m_PendingDraftUntil)
            m_PendingDraftFields = 0;
        m_PendingDraft = MergeDraft(m_PendingDraft, edited, fields);
        m_PendingDraftFields |= fields;
        m_PendingDraftUntil = Time.unscaledTime + 1.5f;
        EditNewMovieRpc(edited, fields);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void EditNewMovieRpc(MovieEntry edited, ushort fields)
    {
        if (m_NewMovieOpen.Value)
            m_NewMovieDraft.Value = MergeDraft(m_NewMovieDraft.Value, edited, fields);
    }

    /// <summary>The settings named in <paramref name="fields"/> taken from <paramref name="from"/>, the rest as in <paramref name="into"/>.</summary>
    public static MovieEntry MergeDraft(MovieEntry into, MovieEntry from, ushort fields)
    {
        var f = (TunnelNewMoviePanel.DraftFields)fields;
        if ((f & TunnelNewMoviePanel.DraftFields.Name) != 0)
            into.name = from.name;
        if ((f & TunnelNewMoviePanel.DraftFields.Receptor) != 0)
        {
            into.receptor = from.receptor;
            into.binder = from.binder;
            into.pocket = from.pocket;
        }
        if ((f & TunnelNewMoviePanel.DraftFields.Magnification) != 0)
            into.magnification = from.magnification;
        if ((f & TunnelNewMoviePanel.DraftFields.Receptors) != 0)
            into.receptors = from.receptors;
        if ((f & TunnelNewMoviePanel.DraftFields.Binders) != 0)
            into.binders = from.binders;
        if ((f & TunnelNewMoviePanel.DraftFields.CaptureRadius) != 0)
            into.captureRadius = from.captureRadius;
        if ((f & TunnelNewMoviePanel.DraftFields.SiteDiameter) != 0)
            into.siteDiameter = from.siteDiameter;
        if ((f & TunnelNewMoviePanel.DraftFields.BindingTime) != 0)
            into.bindingTime = from.bindingTime;
        if ((f & TunnelNewMoviePanel.DraftFields.ColourEffect) != 0)
            into.colourEffect = from.colourEffect;
        if ((f & TunnelNewMoviePanel.DraftFields.Colour) != 0)
            into.colour = from.colour;
        if ((f & TunnelNewMoviePanel.DraftFields.Viscosity) != 0)
            into.viscosity = from.viscosity;
        if ((f & TunnelNewMoviePanel.DraftFields.Temperature) != 0)
            into.temperature = from.temperature;
        if ((f & TunnelNewMoviePanel.DraftFields.Motion) != 0)
            into.motion = from.motion;
        return into;
    }

    /// <summary>Marks the New movie's name as typed by someone (or not), for everyone.</summary>
    public void SetNewMovieNameTyped(bool typed)
    {
        if (IsSpawned)
            NewMovieNameTypedRpc(typed);
        else
            m_LocalNewMovieNameTyped = typed;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void NewMovieNameTypedRpc(bool typed) => m_NewMovieNameTyped.Value = typed;

    /// <summary>Brings the New movie menu's keyboard out for its name, or puts it away, on every headset.</summary>
    public void SetNewMovieTyping(bool typing)
    {
        Debug.Log($"[Movie] {name}: New movie keyboard {(typing ? "out" : "put away")} ({(IsSpawned ? "for everyone" : "not connected, here only")})");
        if (IsSpawned)
            NewMovieTypingRpc(typing);
        else
            m_LocalNewMovieTyping = typing && m_LocalNewMovieOpen;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void NewMovieTypingRpc(bool typing) => m_NewMovieTyping.Value = typing && m_NewMovieOpen.Value;

    /// <summary>A note on the New movie menu (or "" for none), on every headset.</summary>
    public void SetNewMovieNote(string note)
    {
        note ??= "";
        if (note == newMovieNote)
            return;
        if (IsSpawned)
            NewMovieNoteRpc(note);
        else
            m_LocalNewMovieNote = note;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void NewMovieNoteRpc(string note) => m_NewMovieNote.Value = Fixed128(note);

    /// <summary>The New movie menu's note about its starting conditions (or "" for none), on every headset.</summary>
    public void SetNewMovieStartNote(string note)
    {
        note ??= "";
        if (note == newMovieStartNote)
            return;
        if (IsSpawned)
            NewMovieStartNoteRpc(note);
        else
            m_LocalNewMovieStartNote = note;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void NewMovieStartNoteRpc(string note) => m_NewMovieStartNote.Value = Fixed128(note);

    /// <summary>
    /// Shares where the New movie menu is now, for everyone: while it's carried (often, and it may be skipped) and where
    /// it's let go (always arrives). <paramref name="byHand"/>: someone took it by its bar (it then no longer goes with
    /// the movie menu when that is moved).
    /// </summary>
    public void SetNewMoviePose(Pose pose, bool final, bool byHand)
    {
        if (!IsSpawned)
        {
            m_LocalNewMoviePose = pose;
            if (byHand)
                m_LocalNewMovieMoved = true;
            return;
        }
        if (final)
            NewMoviePoseRpc(pose.position, pose.rotation, byHand);
        else
            NewMoviePoseMovingRpc(pose.position, pose.rotation, byHand);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void NewMoviePoseRpc(Vector3 position, Quaternion rotation, bool byHand) => StoreNewMoviePose(position, rotation, byHand);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void NewMoviePoseMovingRpc(Vector3 position, Quaternion rotation, bool byHand) => StoreNewMoviePose(position, rotation, byHand);

    void StoreNewMoviePose(Vector3 position, Quaternion rotation, bool byHand)
    {
        m_NewMoviePosition.Value = position;
        m_NewMovieRotation.Value = rotation;
        if (byHand)
            m_NewMovieMoved.Value = true;
    }

    // At most 125 bytes of UTF-8 fit in a shared note: cut by characters until it does.
    static FixedString128Bytes Fixed128(string text)
    {
        text ??= "";
        while (System.Text.Encoding.UTF8.GetByteCount(text) > 125)
            text = text.Substring(0, text.Length - 1);
        return new FixedString128Bytes(text);
    }

    #endregion

    #region Saving

    /// <summary>The container and every molecule in it, as they are now.</summary>
    public MovieSnapshot Capture()
    {
        var snapshot = new MovieSnapshot
        {
            savedFrom = Application.version,
            scenario = title,
            movie = definition.id,
            magnification = definition.magnification,
            bindingTime = bindingTime,
            siteDiameter = siteDiameter,
            captureRadius = captureRadius,
        };
        if (m_Container == null)
            return snapshot;
        var t = m_Container.transform;
        var inverse = Quaternion.Inverse(t.rotation);
        var c = snapshot.container;
        c.shape = m_Container.shape.ToString();
        c.mixedReality = m_Container.isMixedReality;
        c.setInWall = m_Container.isSetInWall;
        c.position = t.position;
        c.rotation = t.rotation;
        c.size = t.lossyScale;
        c.viscosity = m_Container.viscosity;
        c.temperatureSetting = m_Container.temperature;
        c.temperatureCelsius = TunnelContainer.Kelvin(m_Container.temperature) - 273.15f;
        c.motion = m_Container.motion.ToString();
        c.frontFace = m_Container.frontFace;

        foreach (var molecule in MoleculeGravity.all)
        {
            if (molecule == null || !molecule.isActiveAndEnabled || molecule.body == null || !Inside(molecule.body))
                continue;
            if (molecule.TryGetComponent(out AntibodyBinder binder) && !binder.enabled)
                continue; // binding: about to go
            if (molecule.TryGetComponent(out PolioCapsid _))
                continue; // a frozen capsid: made only by closing (see PentamerAssembly)
            var body = molecule.body;
            var m = molecule.transform;
            snapshot.molecules.Add(new MoleculeState
            {
                molecule = CapsidSites.MoleculeName(molecule.gameObject),
                position = inverse * (m.position - t.position),
                rotation = inverse * m.rotation,
                scale = m.lossyScale.x,
                velocity = body.isKinematic ? Vector3.zero : inverse * body.linearVelocity,
                spin = body.isKinematic ? Vector3.zero : inverse * body.angularVelocity,
                parked = molecule.isParked,
                antibodiesBound = molecule.TryGetComponent(out CapsidSites capsid) ? capsid.bindingCount : 0,
                assetId = molecule.TryGetComponent(out RepositoryMolecule repository) ? repository.assetId : "",
                frozen = molecule.isFrozen,
                tubes = molecule.TryGetComponent(out CapsomerTubes chosen) ? unchecked((long)chosen.pattern) : 0,
            });
        }
        return snapshot;
    }

    /// <summary>The state to save: the one just before the movie started, or, before it has, as things are now.</summary>
    public MovieSnapshot StateToSave(out bool atStart)
    {
        atStart = state != State.Ready && m_StartingState != null;
        return atStart ? m_StartingState : Capture();
    }

    /// <summary>Writes a starting state to the 3D Movies folder as name.json; returns the file's path.</summary>
    public string Save(string name, MovieSnapshot snapshot)
    {
        name = CleanName(name);
        if (name.Length == 0)
            throw new ArgumentException("no name");
        snapshot.name = name;
        snapshot.saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name + ".json");
        File.WriteAllText(path, JsonUtility.ToJson(snapshot, true));
        Debug.Log($"[Movie] saved {snapshot.molecules.Count} molecules to {path}");
        return path;
    }

    /// <summary>A name usable as a file name.</summary>
    public static string CleanName(string name)
    {
        name = (name ?? "").Replace("\n", " ").Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Length > 60 ? name.Substring(0, 60).Trim() : name;
    }

    /// <summary>A name not yet used in the 3D Movies folder, after the movie: Antibody action 1, Ligand binding 2, ...</summary>
    public static string NextName(string title = k_Title)
    {
        for (int i = 1; ; i++)
        {
            string name = $"{title} {i}";
            if (!File.Exists(Path.Combine(folder, name + ".json")))
                return name;
        }
    }

    public static bool Exists(string name) => File.Exists(Path.Combine(folder, CleanName(name) + ".json"));

    #endregion
}

/// <summary>A container and the molecules in it, as saved to the 3D Movies folder.</summary>
[Serializable]
public class MovieSnapshot
{
    public string name;
    public string saved;
    public string savedFrom; // the app's version
    [Tooltip("Which movie it is for, by name: \"Antibody action\", \"Ligand binding\" or one someone made (empty in states saved before it had a name).")]
    public string scenario;
    [Tooltip("The movie's id (see MovieDefinition.id; empty in older states).")]
    public string movie;
    [Tooltip("The movie's own magnification (0 in older states, or for a movie without one); each molecule keeps its own size in scale.")]
    public int magnification;
    [Tooltip("The movie's binding time (seconds), binding site diameter (fraction of a capsid's) and capture radius (Å); 0 in older states.")]
    public float bindingTime;
    public float siteDiameter;
    public float captureRadius;
    public ContainerState container = new();
    [Tooltip("Positions, rotations, velocities and spins in the container's own frame (meters, not scaled with it).")]
    public List<MoleculeState> molecules = new();
}

[Serializable]
public class ContainerState
{
    public string shape;
    public bool mixedReality;
    public bool setInWall;
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 size;
    public float viscosity;
    public float temperatureSetting;
    public float temperatureCelsius;
    public string motion;
    [Tooltip("Which face of a mixed reality box is its open front (-1 in older states: not kept).")]
    public int frontFace = -1;
}

[Serializable]
public class MoleculeState
{
    public string molecule;
    public Vector3 position;
    public Quaternion rotation;
    public float scale;
    public Vector3 velocity;
    public Vector3 spin;
    public bool parked;
    public int antibodiesBound;
    [Tooltip("For a molecule from the asset repository, its asset id (empty for one built into the app).")]
    public string assetId;
    [Tooltip("Frozen where it was put (the Molecules list's Freeze); false in older states.")]
    public bool frozen;
    [Tooltip("For a capped HK97 pentamer, the pattern of its tubes (see CapsomerTubes); 0 for anything else.")]
    public long tubes;
}
