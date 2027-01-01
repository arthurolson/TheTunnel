using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The spike's spring, close up (chosen in TS Menu > Content > 3D movies, see <see cref="MovieDefinition.SpikeSpring"/>):
/// what makes the SARS-CoV-2 spike spring, and how two prolines stop it.
/// The three S2 chains from residue 912 to 1146 are drawn as tubes through their Cα atoms, so a helix shows as a coil:
/// HR1 (912-984) orange, the hinge (986-987) pale, the central helix CH (985-1034) blue, and below it, down to the stalk,
/// grey. Before it springs, the three S1s sit on top, see-through, their receptor-binding domains (RBDs) lying down,
/// holding HR1 folded back down beside CH.
/// Start: the antibody, if shown, comes in and binds an RBD; then, native, HR1 swings up at the hinge, pushing S1 and the
/// antibody up and off (they fade away), and joins CH in one long helix, a turn at a time from the hinge outward, until
/// the end of HR1 (912, where the fusion peptide hangs on) stands about 200 Å above the base: the shape that, in a cell,
/// throws the fusion peptide into the cell's membrane. That is the spring, and it goes off once.
/// With 2P (K986P, V987P, as in the vaccines) or HexaPro (four more prolines; one, A942P, is in HR1 here), the prolines
/// flash magenta, and the hinge with them: a proline can't sit inside a helix, so the hinge can't straighten. HR1
/// strains against it, three times, barely moving, and S1 stays on with the antibody on its RBD: the spike stays in its
/// first shape.
/// The antibody (the Spring menu's Antibody button, on by default): one Fab arm of an IgG (PDB 1IGT), drawn as its
/// backbone (light chain pale green, heavy chain green, as the other movie's IgGs), on the front copy's RBD, at the top
/// of its receptor-binding motif (where the other movie's IgGs land). The Fab is drawn where such an antibody would bind,
/// not from a structure of one bound.
/// The Spring menu: Prolines (none, 2P, HexaPro; each change makes a fresh spike, S1 back on), Spring (0 to 100%: how far
/// along, by hand; with prolines, how hard it is pushed; paused, or before Start, it moves the spring there and ▶ goes
/// on from there), and the Antibody button. Speed is ⏪ ⏩ on the box, and Turn the slider under it. The check row
/// shows the parts' names.
/// The two paths are baked (Docs/Spike/spring_path.py, from PDB 6XKL and 6XRA): the motion between the two shapes is a
/// drawing, not a simulation, though both ends are the structures.
/// The settings, how far along the spring is and how far in the antibody has come are shared from the host, and each
/// headset eases to them (how far S1 has been pushed off follows from the spring). Works when not connected too. Log tag [Spring].
/// </summary>
public class TunnelSpring : NetworkBehaviour
{
    /// <summary>The <see cref="MovieDefinition.reaction"/> of this movie.</summary>
    public const string k_Reaction = "S2 spring";

    /// <summary>The Spring menu's settings, in the order of its sliders.</summary>
    public enum Setting : byte { Prolines, Spring, Speed, Turn }

    /// <summary>The menu's settings until it says otherwise, and their limits.</summary>
    public const int k_DefaultSpeed = 50, k_MinSpeed = 10, k_MaxSpeed = 100, k_MinTurn = -180, k_MaxTurn = 180;

    /// <summary>How long (s, at the default speed) the spike waits after Start (and after the antibody binds) before HR1 moves, the spring takes to go off, and each strain with prolines (and the rest after it).</summary>
    public const float k_PauseSeconds = 1f, k_SpringSeconds = 8f, k_StrainSeconds = 2.6f, k_RestSeconds = 1.4f;

    /// <summary>How many times HR1 strains against the prolines after Start.</summary>
    public const int k_Strains = 3;

    /// <summary>Where the parts are, by residue: HR1 ends at 984; the hinge is 986-987; CH ends at 1034.</summary>
    public const int k_Hr1Last = 984, k_HingeFirst = 986, k_HingeLast = 987, k_ChLast = 1034, k_A942 = 942;

    /// <summary>How long (s, at the default speed) the antibody takes to come in and bind S1's RBD, after Start.</summary>
    public const float k_FabSeconds = 2.2f;

    // How S1 is pushed off, native: while HR1, swinging up, goes from k_Pushed[0] to k_Pushed[1] of the way along its
    // path (where it reaches S1, Docs/Spike/rbd_fab_place.py's numbers), S1 and the antibody rise k_PushRise (Å) and
    // fade away, the antibody drifting k_FabDrift farther out too (inside the box and the Sphere all the way).
    static readonly float[] k_Pushed = { 0.12f, 0.34f };
    const float k_PushRise = 22f, k_FabDrift = 8f;

    // With prolines, HR1 strains only this far along the held path (of the way): as far as it goes before it meets S1,
    // which stays on.
    const float k_HeldReach = 0.21f;

    // The antibody: on copy k_FabCopy's RBD (the front one at Turn 0), its Fab tip (a point just beyond the ends of its
    // loops' backbone) k_FabGap (Å) out from the RBD's epitope (less than none: the loops' tubes about 4.5 Å from the
    // RBD's atoms); the Fab leaning k_FabTilt from the epitope's own way out, toward k_FabAround round it (0 toward up),
    // and turned about itself by k_FabSpin (degrees; found by Docs/Spike/rbd_fab_place.py: clear of every S1 and RBD,
    // and of S2 as it strains, and inside the box and the Sphere). It comes in from k_FabArrive higher up.
    const int k_FabCopy = 2;
    const float k_FabTilt = 20f, k_FabAround = 180f, k_FabSpin = 330f, k_FabGap = -6f, k_FabArrive = 20f;

    // The prolines flash this often (per second), their balls this big (Å across) between flashes and at a flash.
    const float k_FlashRate = 1.25f, k_BallDim = 6f, k_BallLit = 11f;

    // The antibody's name's place among the names (not a residue).
    const int k_FabName = -2;

    // The tube: its radius (Å), its sides, and the points along it between one Cα and the next.
    const float k_TubeRadius = 1.7f;
    const int k_Sides = 6, k_Steps = 3;

    // How tall a name is, as a share of the container's width.
    const float k_NameHeight = 0.036f;

    static readonly Color32 k_Hr1 = new(240, 156, 44, 255), k_Hinge = new(246, 236, 246, 255), k_HeldHinge = new(232, 70, 214, 255);
    static readonly Color32 k_Ch = new(70, 120, 222, 255), k_Below = new(150, 158, 176, 255), k_LitHinge = new(255, 214, 252, 255);
    static readonly float[] k_Shade = { 1f, 0.86f, 1.12f };
    static readonly int k_Tint = Shader.PropertyToID("_Color");

    [SerializeField] Material m_Material;
    [SerializeField]
    [Tooltip("The molecules' look, see-through by its tint's alpha: for S1.")]
    Material m_FadeMaterial;
    [SerializeField]
    [Tooltip("The prolines' glow, seen through everything (Tunnel/Glow Through).")]
    Material m_GlowMaterial;
    [SerializeField] Mesh[] m_S1 = new Mesh[3];
    [SerializeField] Mesh m_Rbd;
    [SerializeField]
    [Tooltip("For each copy, where its RBD lies down: position (Å) and turn, in the spike's frame.")]
    Vector3[] m_RbdDownAt = new Vector3[3];
    [SerializeField] Quaternion[] m_RbdDownTurn = new Quaternion[3];
    [SerializeField]
    [Tooltip("The two paths (Docs/Spike/spring_path.bin, made by spring_path.py): springing, and held by the prolines.")]
    TextAsset m_Path;
    [SerializeField]
    [Tooltip("The antibody: one Fab arm of the IgG (PDB 1IGT), in the IgG mesh's frame.")]
    Mesh m_Fab;
    [SerializeField]
    [Tooltip("The Fab's tip (Å, the IgG mesh's frame) and the way out of it.")]
    Vector3 m_FabTip, m_FabOut = Vector3.down;
    [SerializeField]
    [Tooltip("Where an antibody's Fab tip lands on the RBD (the top of its receptor-binding motif), and the way out of it, in the RBD mesh's frame.")]
    Vector3 m_Epitope, m_EpitopeOut = Vector3.up;

    TunnelContainer m_Container;
    TunnelMovie m_Movie;

    readonly NetworkVariable<byte> m_Prolines = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_Spring = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_Speed = new(k_DefaultSpeed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<short> m_Turn = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<bool> m_Antibody = new(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<byte> m_FabIn = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly int[] m_LocalSettings = { 0, 0, k_DefaultSpeed, 0 };
    bool m_LocalAntibody = true;
    float m_LocalFab;

    // The host's own: time since Start (s, at the default speed), whether Start's program is still running it, how long
    // it waits (for the antibody to bind, and a moment more) before HR1 moves, whether the antibody has been called in
    // (at Start, or the spring moved by hand), and what it has said.
    float m_Clock;
    bool m_Running;
    float m_FabWait = k_PauseSeconds;
    bool m_Called;
    bool m_SaidSprung, m_SaidHeld;
    float m_LastLog;

    // The paths, read from m_Path: residues per chain, chains, and each frame's Cα (chain by chain).
    int m_First, m_Residues, m_Chains;
    Vector3[][] m_Springing, m_Held;
    float m_Reach, m_Bottom, m_Top;   // the farthest anything goes from the axis, and the lowest and highest (Å)
    float m_S1Top = 160f;             // the top of S1 (Å)

    // As drawn here.
    GameObject m_Root;
    Mesh m_Tube;
    Vector3[] m_Ca, m_TubePoints, m_TubeNormals;
    Color32[] m_TubeColours;
    readonly List<MeshRenderer> m_S1Shown = new();
    readonly List<MeshRenderer> m_ProlinesShown = new();
    readonly List<(TextMeshPro label, int residue, float lift)> m_Names = new();
    MaterialPropertyBlock m_Block;
    MeshRenderer m_FabShown;
    Vector3 m_FabAnchor, m_FabDir = Vector3.up;
    Quaternion m_FabTurn = Quaternion.identity;
    float m_ShownFab, m_FabAlpha;
    bool m_HingeLit;
    float m_ShownSpring = -1f, m_ShownShed, m_ShownTurn;
    int m_ShownProlines = -1;
    float m_DrawnSpring = -1f;
    int m_DrawnProlines = -1;
    float m_PausedAt = -1f;            // the spring when it was paused (-1 while it isn't)
    bool m_Scrubbed;                   // the spring has been moved since it was paused
    static Mesh s_Ball;

    /// <summary>The movie chosen is this one: the spring is shown here.</summary>
    public bool active => m_Movie != null && m_Movie.definition != null && m_Movie.definition.spring;

    /// <summary>Whether the parts' names are shown (the movie menu's check row, shared).</summary>
    public bool namesShown => m_Movie != null && m_Movie.showSites;

    /// <summary>The prolines in this spike: 0 none (native), 1 2P, 2 HexaPro.</summary>
    public int prolines => Get(Setting.Prolines);

    /// <summary>How far along the spring is (0 to 1), as shared.</summary>
    public float spring => Get(Setting.Spring) / 100f;

    /// <summary>How far S1 (and the antibody on it) has been pushed off (0 on, 1 gone): native, as HR1 swings up into it; with prolines, never.</summary>
    public float shed => Pushed(spring);

    // How far S1 is pushed off with the spring this far along (0 to 1, as shared or drawn).
    float Pushed(float along) => prolines != 0 ? 0f
        : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k_Pushed[0], k_Pushed[1], Mathf.SmoothStep(0f, 1f, along)));

    /// <summary>Whether the antibody is shown (the Spring menu's Antibody button, shared).</summary>
    public bool antibodyShown => IsSpawned ? m_Antibody.Value : m_LocalAntibody;

    /// <summary>How far the antibody has come in (0 away, 1 bound), as shared.</summary>
    public float fabIn => IsSpawned ? m_FabIn.Value / 100f : m_LocalFab;

    /// <summary>Whether the paths are here: the container was built with them.</summary>
    public bool ready => Load();

    bool runsHere => !IsSpawned || IsServer;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
    }

    public override void OnDestroy()
    {
        HideAll();
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer)
            return;
        // What was here before it was shared (not connected) carries over.
        m_Prolines.Value = (byte)m_LocalSettings[0];
        m_Spring.Value = (byte)m_LocalSettings[1];
        m_Speed.Value = (byte)m_LocalSettings[2];
        m_Turn.Value = (short)m_LocalSettings[3];
        m_Antibody.Value = m_LocalAntibody;
        m_FabIn.Value = (byte)Mathf.RoundToInt(m_LocalFab * 100f);
    }

    #region Its menu's settings

    /// <summary>One of the menu's settings, as shared (or here, not connected).</summary>
    public int Get(Setting setting) => !IsSpawned ? m_LocalSettings[(int)setting] : setting switch
    {
        Setting.Prolines => m_Prolines.Value,
        Setting.Spring => m_Spring.Value,
        Setting.Speed => m_Speed.Value,
        _ => m_Turn.Value,
    };

    /// <summary>The lowest and highest a setting can be.</summary>
    public static (int min, int max) Range(Setting setting) => setting switch
    {
        Setting.Prolines => (0, 2),
        Setting.Spring => (0, 100),
        Setting.Speed => (k_MinSpeed, k_MaxSpeed),
        _ => (k_MinTurn, k_MaxTurn),
    };

    /// <summary>
    /// Changes one of the menu's settings, for everyone. Prolines makes a fresh spike (S1 back on, not sprung, no
    /// antibody until Start). Spring by hand stops Start's program, and the spring stays where it is put.
    /// </summary>
    public void Set(Setting setting, int value)
    {
        var (min, max) = Range(setting);
        value = Mathf.Clamp(value, min, max);
        if (IsSpawned && !IsServer)
        {
            SetRpc((byte)setting, (short)value);
            return;
        }
        if (setting == Setting.Spring && value > 0)
        {
            // By hand: the antibody is on at once (the spring, native, then pushes it off with S1).
            m_Called = true;
            if (antibodyShown)
                SetFab(1f);
        }
        if (Get(setting) == value)
            return;
        Write(setting, value);
        if (setting == Setting.Prolines)
        {
            m_Running = false;
            Write(Setting.Spring, 0);
            m_Called = false;
            SetFab(0f);
            Debug.Log($"[Spring] {name}: a fresh spike, {ProlineWords(value)}");
        }
        else if (setting == Setting.Speed)
            Debug.Log($"[Spring] {name}: Speed set to {value}%");
    }

    /// <summary>For Start's program and the menu: Spring set by the host, without stopping the program.</summary>
    void Write(Setting setting, int value)
    {
        m_LocalSettings[(int)setting] = value;
        if (!IsSpawned)
            return;
        switch (setting)
        {
            case Setting.Prolines: m_Prolines.Value = (byte)value; break;
            case Setting.Spring: m_Spring.Value = (byte)value; break;
            case Setting.Speed: m_Speed.Value = (byte)value; break;
            default: m_Turn.Value = (short)value; break;
        }
    }

    void SetFab(float value)
    {
        m_LocalFab = Mathf.Clamp01(value);
        if (IsSpawned && IsServer)
            m_FabIn.Value = (byte)Mathf.RoundToInt(m_LocalFab * 100f);
    }

    /// <summary>The Spring menu's Antibody button, for everyone: shown, it comes in to S1's RBD once Start has been pressed; hidden, it goes.</summary>
    public void SetAntibody(bool on)
    {
        if (IsSpawned && !IsServer)
        {
            SetAntibodyRpc(on);
            return;
        }
        if (antibodyShown == on)
            return;
        m_LocalAntibody = on;
        if (IsSpawned)
            m_Antibody.Value = on;
        if (!on)
            SetFab(0f);
        Debug.Log($"[Spring] {name}: the antibody {(on ? "shown" : "hidden")}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetAntibodyRpc(bool on) => SetAntibody(on);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetRpc(byte setting, short value)
    {
        if (setting < m_LocalSettings.Length)
        {
            if (setting == (byte)Setting.Spring)
                ByHand(value);
            Set((Setting)setting, value);
        }
    }

    /// <summary>
    /// The menu's Spring slider, by hand. While it plays, Start's program stops and the spring stays where it is put.
    /// Paused, the spring moves there (back or on) and stays, and ▶ goes on from there; before Start, Start goes on
    /// from there (see <see cref="Begin"/>).
    /// </summary>
    public void SetByHand(Setting setting, int value)
    {
        if (setting == Setting.Spring && runsHere)
            ByHand(value);
        Set(setting, value);
    }

    // On the host (or here, not connected): the Spring slider moved by hand (see SetByHand).
    void ByHand(int value)
    {
        var state = m_Movie != null ? m_Movie.state : TunnelMovie.State.Ready;
        if (state == TunnelMovie.State.Paused)
        {
            SeekTo(value);
            Debug.Log($"[Spring] {name}: paused, the spring moved by hand to {Mathf.Clamp(value, 0, 100)}%: ▶ goes on from there");
        }
        else if (state != TunnelMovie.State.Ready && state != TunnelMovie.State.Ended)
            m_Running = false;
    }

    // Start's program set to go on from this far along (0 to 100%): native, that far through the spring; with
    // prolines, that hard into the strain it was on (or the last), pushing on up. It runs once the movie plays.
    void SeekTo(int value)
    {
        value = Mathf.Clamp(value, 0, 100);
        float start = m_FabWait;
        // Back to nothing while the antibody is still coming in: the program goes on as it was.
        if (value == 0 && m_Clock < start)
            return;
        // Moved on: the antibody, if shown, has come in, as it would have by then (and S1, native, is pushed off as far
        // as the spring says).
        if (value > 0)
        {
            m_Called = true;
            if (antibodyShown && fabIn < 1f)
                SetFab(1f);
        }
        if (prolines == 0)
        {
            m_Clock = start + value / 100f * k_SpringSeconds;
            m_Running = value < 100;
            if (value < 100)
                m_SaidSprung = false;
            return;
        }
        float cycle = k_StrainSeconds + k_RestSeconds;
        int n = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, m_Clock - start) / cycle), 0, k_Strains - 1);
        m_Clock = start + n * cycle + Mathf.Asin(value / 100f) / Mathf.PI * k_StrainSeconds;
        m_Running = true;
        m_SaidHeld = false;
    }

    /// <summary>On the host (or here, not connected), when the movie is chosen: a native spike, S1 on, not sprung, the antibody shown (coming in at Start), at the default speed, its front to the front.</summary>
    public void UseDefaults()
    {
        if (!runsHere)
            return;
        m_Running = false;
        Set(Setting.Prolines, 0);
        Write(Setting.Spring, 0);
        m_Called = false;
        SetAntibody(true);
        SetFab(0f);
        Set(Setting.Speed, k_DefaultSpeed);
        Write(Setting.Turn, 0);
        Warm();
    }

    // Brings a container with no heat to room temperature, so Start runs the clock.
    void Warm()
    {
        if (m_Container != null && m_Container.temperature <= 0.01f)
        {
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
            Debug.Log($"[Spring] {name}: the container had no heat; warmed to 20 °C");
        }
    }

    /// <summary>
    /// On the host (or here, not connected), at Start and Play again: S1 back on, not sprung, and the program from the
    /// start: the antibody, if shown, comes in and binds S1's RBD, and then HR1 moves. At Start (goOn), a spring set by
    /// hand before it, part way, is kept: the antibody is on (native, pushed off as far as the spring says) and it goes on
    /// from there.
    /// </summary>
    public string Begin(bool goOn = false)
    {
        if (!runsHere)
            return "";
        int from = Get(Setting.Spring);
        m_FabWait = (antibodyShown ? k_FabSeconds : 0f) + k_PauseSeconds;
        m_SaidSprung = m_SaidHeld = false;
        m_Called = true;
        Warm();
        if (goOn && from > 0 && (prolines > 0 || from < 100))
        {
            if (antibodyShown)
                SetFab(1f);
            m_Clock = 0f;
            SeekTo(from);
            m_Running = true;
            Debug.Log($"[Spring] {name}: Start goes on from {from}%, where the Spring slider was left, {ProlineWords(prolines)}");
            return prolines == 0
                ? $"going on from {from}%, where Spring was left: HR1 swings on up to join the central helix."
                : $"going on from {from}%, where Spring was left: HR1 pushes against the hinge, where the {(prolines == 1 ? "two" : "six")} prolines flash.";
        }
        Write(Setting.Spring, 0);
        SetFab(0f);
        m_Clock = 0f;
        m_Running = true;
        Debug.Log($"[Spring] {name}: Start, {ProlineWords(prolines)}{(antibodyShown ? ", with the antibody" : "")}");
        string fab = antibodyShown ? "An antibody binds S1's RBD; then " : "";
        return prolines == 0
            ? $"{fab}HR1 swings up at the hinge, pushes S1{(antibodyShown ? " and the antibody" : "")} off and joins the central helix: the spring goes off."
            : $"{fab}HR1 pushes against the hinge, where the {(prolines == 1 ? "two" : "six")} prolines flash. Watch it hold: S1{(antibodyShown ? " and the antibody" : "")} stay on.";
    }

    static string ProlineWords(int p) => p == 0 ? "native (K986, V987)" : p == 1 ? "2P (K986P, V987P)" : "HexaPro (2P and F817P, A892P, A899P, A942P)";

    #endregion

    #region What the menu says

    /// <summary>What it is doing, for the menu.</summary>
    public string status
    {
        get
        {
            string fab = FabWords();
            return fab.Length > 0 ? $"{SpikeWords()} {fab}" : SpikeWords();
        }
    }

    // What the antibody is doing, if it is shown and has been called in.
    string FabWords()
    {
        if (!antibodyShown || fabIn <= 0f)
            return "";
        float off = shed;
        if (off > 0f)
            return off < 1f ? "The antibody goes with S1: the shape it bound is going." : "The antibody has gone with S1.";
        return fabIn < 1f ? "An antibody comes in to S1's RBD." : "The antibody holds S1's RBD, on the spike in its first shape.";
    }

    string SpikeWords()
    {
        float p = spring;
        if (p <= 0f && fabIn <= 0f)
            return prolines == 0
                ? "Prefusion: the three S1s sit on top and hold HR1 folded back down beside the central helix. Press ► (play, on the box's right)."
                : $"Prefusion, with {ProlineWords(prolines)}: the prolines sit at the hinge between HR1 and the central helix. Press ► (play, on the box's right).";
        if (p <= 0f)
            return prolines == 0
                ? "Prefusion: S1 sits on top and holds HR1 folded back down beside the central helix."
                : $"Prefusion, with {ProlineWords(prolines)}: S1 sits on top, and the prolines sit at the hinge.";
        if (prolines == 0)
        {
            if (p >= 1f)
                return "Sprung (postfusion): HR1 and the central helix are one helix about 180 Å long, and the end of HR1, where the fusion peptide hangs, stands at the top. S1 is gone.";
            float off = shed;
            return off > 0f && off < 1f
                ? $"Springing, {p * 100f:0}%: the hinge at 986-987 straightens and HR1 swings up, pushing S1 off (on a cell, ACE2 and the cell's proteases loosen it first)."
                : $"Springing, {p * 100f:0}%: the hinge at 986-987 straightens and HR1 joins the central helix, a turn at a time.";
        }
        return $"Held, pushed {p * 100f:0}%: a proline can't sit inside a helix, so the hinge at 986-987 can't straighten; HR1 stays folded down, and S1 stays on.";
    }

    /// <summary>The colours, for the menu.</summary>
    public string note
    {
        get
        {
            string Hex(Color32 c) => ColorUtility.ToHtmlStringRGB(c);
            string hinge = prolines == 0 ? $"<color=#{Hex(k_Hinge)}>■ hinge K986 V987</color>" : $"<color=#{Hex(k_HeldHinge)}>■ hinge P986 P987</color>";
            return $"<color=#{Hex(k_Hr1)}>■ HR1 912-984</color>   {hinge}   <color=#{Hex(k_Ch)}>■ central helix -1034</color>   <color=#{Hex(k_Below)}>■ down to the stalk</color>";
        }
    }

    #endregion

    #region The paths

    // Reads the paths once (false if there are none).
    bool Load()
    {
        if (m_Springing != null)
            return true;
        if (m_Path == null)
            return false;
        var bytes = m_Path.bytes;
        if (bytes.Length < 24 || bytes[0] != 'S' || bytes[1] != 'P' || bytes[2] != 'R' || bytes[3] != '1')
            return false;
        int at = 4;
        int Int()
        {
            int v = System.BitConverter.ToInt32(bytes, at);
            at += 4;
            return v;
        }
        m_First = Int();
        m_Residues = Int();
        m_Chains = Int();
        int springing = Int(), held = Int();
        int each = m_Residues * m_Chains;
        if (bytes.Length < at + (springing + held) * each * 12)
            return false;
        Vector3[][] Frames(int count)
        {
            var frames = new Vector3[count][];
            for (int f = 0; f < count; f++)
            {
                var frame = frames[f] = new Vector3[each];
                for (int i = 0; i < each; i++, at += 12)
                    frame[i] = new Vector3(System.BitConverter.ToSingle(bytes, at), System.BitConverter.ToSingle(bytes, at + 4), System.BitConverter.ToSingle(bytes, at + 8));
            }
            return frames;
        }
        m_Springing = Frames(springing);
        m_Held = Frames(held);
        float reach = 0f, bottom = float.MaxValue, top = float.MinValue;
        foreach (var frames in new[] { m_Springing, m_Held })
            foreach (var frame in frames)
                foreach (var p in frame)
                {
                    reach = Mathf.Max(reach, new Vector2(p.x, p.z).magnitude);
                    bottom = Mathf.Min(bottom, p.y);
                    top = Mathf.Max(top, p.y);
                }
        foreach (var mesh in m_S1)
            if (mesh != null)
            {
                var b = mesh.bounds;
                reach = Mathf.Max(reach, new Vector2(Mathf.Max(-b.min.x, b.max.x), Mathf.Max(-b.min.z, b.max.z)).magnitude * 0.85f);
                top = Mathf.Max(top, b.max.y);
                m_S1Top = b.max.y;
            }
        m_Reach = reach + k_TubeRadius;
        m_Bottom = bottom - k_TubeRadius;
        m_Top = top + k_TubeRadius;
        // Where the antibody binds: the epitope of copy k_FabCopy's RBD, lying down. Its way out: the epitope's own,
        // leaning k_FabTilt toward k_FabAround round it (0 toward up); the Fab's tip pointing back in along it, turned
        // about it by k_FabSpin (as rbd_fab_place.py does it).
        var rbdAt = k_FabCopy < m_RbdDownAt.Length ? m_RbdDownAt[k_FabCopy] : Vector3.zero;
        var rbdTurn = k_FabCopy < m_RbdDownTurn.Length ? m_RbdDownTurn[k_FabCopy] : Quaternion.identity;
        if (rbdTurn.x == 0f && rbdTurn.y == 0f && rbdTurn.z == 0f && rbdTurn.w == 0f)
            rbdTurn = Quaternion.identity;
        m_FabAnchor = rbdAt + rbdTurn * m_Epitope;
        var way = rbdTurn * (m_EpitopeOut.sqrMagnitude > 1e-6f ? m_EpitopeOut.normalized : Vector3.up);
        var side = Vector3.Cross(way, Vector3.up);
        side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
        var toward = Quaternion.AngleAxis(k_FabAround, way) * Vector3.Cross(side, way);
        m_FabDir = (way * Mathf.Cos(k_FabTilt * Mathf.Deg2Rad) + toward * Mathf.Sin(k_FabTilt * Mathf.Deg2Rad)).normalized;
        m_FabTurn = Quaternion.AngleAxis(k_FabSpin, m_FabDir) * Quaternion.FromToRotation(m_FabOut, -m_FabDir);
        return true;
    }

    /// <summary>For tests: where the antibody binds (the RBD's epitope, Å, the spike's frame) and its way out.</summary>
    public (Vector3 anchor, Vector3 way) fabPlace => Load() ? (m_FabAnchor, m_FabDir) : (Vector3.zero, Vector3.up);

    /// <summary>For tests: frames in the springing and held paths, residues per chain, chains.</summary>
    public (int springing, int held, int residues, int chains) pathSize => Load() ? (m_Springing.Length, m_Held.Length, m_Residues, m_Chains) : (0, 0, 0, 0);

    // The Cα at this point along a path (0 to 1), into m_Ca.
    void Pose(Vector3[][] frames, float along)
    {
        float f = Mathf.Clamp01(along) * (frames.Length - 1);
        int a = Mathf.Min(Mathf.FloorToInt(f), frames.Length - 2);
        float k = f - a;
        var from = frames[a];
        var to = frames[a + 1];
        for (int i = 0; i < m_Ca.Length; i++)
            m_Ca[i] = Vector3.LerpUnclamped(from[i], to[i], k);
    }

    /// <summary>For tests: where a residue's Cα is drawn now in this chain (Å, the spike's frame), or NaN.</summary>
    public Vector3 ShownCa(int chain, int residue)
    {
        int i = residue - m_First;
        if (m_Ca == null || chain < 0 || chain >= m_Chains || i < 0 || i >= m_Residues)
            return new Vector3(float.NaN, float.NaN, float.NaN);
        return m_Ca[chain * m_Residues + i];
    }

    /// <summary>For tests: the bend at the hinge as drawn now in this chain (degrees between 982→986 and 987→991; a helix is nearly straight).</summary>
    public float HingeBend(int chain)
    {
        var a = ShownCa(chain, 982);
        var b = ShownCa(chain, 986);
        var c = ShownCa(chain, 987);
        var d = ShownCa(chain, 991);
        return float.IsNaN(a.x) ? float.NaN : Vector3.Angle(b - a, d - c);
    }

    #endregion

    #region Where it is

    Vector3 HalfExtents()
    {
        if (m_Container == null)
            return Vector3.one * 0.2f;
        var size = m_Container.transform.lossyScale;
        var half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.5f;
        return sphere ? Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z)) : half;
    }

    bool sphere => m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere;

    float Side()
    {
        var half = HalfExtents();
        return 2f * Mathf.Min(half.x, half.z);
    }

    /// <summary>Metres per ångström it is drawn at: as large as fits, all of it, at every point of both paths and every turn.</summary>
    public float Scale()
    {
        if (!Load())
            return 0.001f;
        var half = HalfExtents();
        float height = m_Top - m_Bottom;
        if (sphere)
            return 0.94f * half.x / Mathf.Sqrt(m_Reach * m_Reach + height * height * 0.25f);
        return 0.94f * Mathf.Min(Mathf.Min(half.x, half.z) / m_Reach, 2f * half.y / height);
    }

    /// <summary>The spike frame's origin (residue 1146 on the axis) in the container's frame (metres): the whole drawn halfway up.</summary>
    Vector3 Origin(float scale) => Vector3.down * ((m_Bottom + m_Top) * 0.5f * scale);

    // How it stands in the container: S1 up, its front out of the container's front, turned round by Turn.
    Quaternion ViewTurn(float turn)
    {
        var front = Vector3.forward;
        if (m_Container != null && m_Container.frontFace / 2 != 1)
        {
            front = Vector3.zero;
            front[m_Container.frontFace / 2] = m_Container.frontFace % 2 == 0 ? -1f : 1f;
        }
        return Quaternion.LookRotation(front, Vector3.up) * Quaternion.AngleAxis(turn, Vector3.up);
    }

    // How fast it goes: 1 at the default speed; stopped at absolute zero.
    float Pace() => m_Container != null && TunnelContainer.Kelvin(m_Container.temperature) < 1f ? 0f : Get(Setting.Speed) / (float)k_DefaultSpeed;

    #endregion

    #region Start's program

    void Update()
    {
        if (!active)
        {
            HideAll();
            return;
        }
        if (runsHere)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f) * Pace();
            if (m_Running && m_Movie.state == TunnelMovie.State.Playing)
                Run(dt);
            if (m_Movie.state != TunnelMovie.State.Paused)
                FabComes(dt);
        }
        Show();
    }

    // The host's antibody: away until Start (or the spring moved by hand), or while it is hidden; then it comes in and
    // binds S1's RBD (and stays bound: native, it is drawn going off with S1 as the spring pushes it).
    void FabComes(float dt)
    {
        if (!antibodyShown || !m_Called)
        {
            if (m_LocalFab > 0f)
                SetFab(0f);
            return;
        }
        if (m_LocalFab >= 1f)
            return;
        SetFab(m_LocalFab + dt / k_FabSeconds);
        if (m_LocalFab >= 1f)
            Debug.Log($"[Spring] {name}: the antibody has bound S1's RBD");
    }

    // The host's program after Start: the antibody, if shown, binds S1's RBD; then the spring goes off, pushing S1 and
    // the antibody off (native), or strains and falls back, S1 and the antibody staying on (prolines).
    void Run(float dt)
    {
        m_Clock += dt;
        float t = m_Clock - m_FabWait;
        if (t <= 0f)
            return;
        if (prolines == 0)
        {
            float p = Mathf.Clamp01(t / k_SpringSeconds);
            Write(Setting.Spring, Mathf.RoundToInt(p * 100f));
            if (p >= 1f)
                m_Running = false;
            if (p >= 1f && !m_SaidSprung)
            {
                m_SaidSprung = true;
                Debug.Log($"[Spring] {name}: sprung (postfusion)");
                m_Movie.Announce("Sprung: HR1 and the central helix are one long helix now, the end of HR1 (912) at the top, where the fusion peptide would reach into the cell. " +
                    (antibodyShown ? "S1 was pushed off, and the antibody with it: the shape it bound is gone. " : "S1 was pushed off. ") +
                    "It never goes back. Try 2P on the Spring menu, then play it again from the start (|◄, the top button on the box's right).");
            }
            return;
        }
        float cycle = k_StrainSeconds + k_RestSeconds;
        int n = Mathf.FloorToInt(t / cycle);
        float u = t - n * cycle;
        float push = n < k_Strains && u < k_StrainSeconds ? Mathf.Sin(Mathf.PI * u / k_StrainSeconds) : 0f;
        Write(Setting.Spring, Mathf.RoundToInt(push * 100f));
        if (n >= k_Strains)
            m_Running = false;
        if (n >= k_Strains && !m_SaidHeld)
        {
            m_SaidHeld = true;
            Debug.Log($"[Spring] {name}: held by the prolines ({k_Strains} strains)");
            m_Movie.Announce($"Held: {k_Strains} times HR1 pushed, and {k_Strains} times the prolines at 986-987 kept the hinge bent. " +
                (antibodyShown ? "S1 is still on, and the antibody on it. " : "S1 is still on. ") +
                "This is the spike the vaccines carry: in its first shape, the shape antibodies need to learn.");
        }
    }

    #endregion

    #region Drawing it

    void HideAll()
    {
        if (m_Root != null)
            Destroy(m_Root);
        m_Root = null;
        if (m_Tube != null)
            Destroy(m_Tube);
        m_Tube = null;
        m_S1Shown.Clear();
        m_ProlinesShown.Clear();
        m_Names.Clear();
        m_FabShown = null;
        m_FabAlpha = 0f;
        m_HingeLit = false;
        m_ShownSpring = -1f;
        m_DrawnSpring = -1f;
        m_DrawnProlines = -1;
        m_ShownProlines = -1;
    }

    bool Make()
    {
        if (!Load())
        {
            if (Time.unscaledTime - m_LastLog > 10f)
            {
                m_LastLog = Time.unscaledTime;
                Debug.LogWarning($"[Spring] {name}: no paths (run Tunnel > Movie > Build Spike)");
            }
            return false;
        }
        m_Block ??= new MaterialPropertyBlock();
        m_Root = new GameObject($"{name.Replace("(Clone)", "")} S2 spring");
        int each = m_Residues * m_Chains;
        m_Ca = new Vector3[each];
        int along = (m_Residues - 1) * k_Steps + 1, count = m_Chains * along * k_Sides;
        m_TubePoints = new Vector3[count];
        m_TubeNormals = new Vector3[count];
        m_TubeColours = new Color32[count];
        var triangles = new int[m_Chains * (along - 1) * k_Sides * 6];
        int t = 0;
        for (int c = 0; c < m_Chains; c++)
            for (int s = 0; s < along - 1; s++)
                for (int k = 0; k < k_Sides; k++)
                {
                    int a = (c * along + s) * k_Sides, b = a + k_Sides;
                    int k1 = (k + 1) % k_Sides;
                    // (facing out: cross(b - a, c - a) points away from the tube's middle)
                    triangles[t++] = a + k; triangles[t++] = b + k1; triangles[t++] = b + k;
                    triangles[t++] = a + k; triangles[t++] = a + k1; triangles[t++] = b + k1;
                }
        m_Tube = new Mesh { name = "S2 spring", indexFormat = IndexFormat.UInt32 };
        m_Tube.MarkDynamic();
        m_Tube.vertices = m_TubePoints;
        m_Tube.triangles = triangles;
        m_Tube.bounds = new Bounds(new Vector3(0f, (m_Bottom + m_Top) * 0.5f, 0f), new Vector3(2f * m_Reach, m_Top - m_Bottom, 2f * m_Reach));
        var tube = Part("S2 912-1146", m_Root.transform, m_Tube, m_Material);
        tube.transform.localPosition = Vector3.zero;
        for (int c = 0; c < 3 && c < m_S1.Length; c++)
        {
            if (m_S1[c] != null)
                m_S1Shown.Add(Part($"S1 {c}", m_Root.transform, m_S1[c], m_FadeMaterial != null ? m_FadeMaterial : m_Material));
            if (m_Rbd != null && c < m_RbdDownAt.Length && c < m_RbdDownTurn.Length)
            {
                var rbd = Part($"RBD {c}", m_Root.transform, m_Rbd, m_FadeMaterial != null ? m_FadeMaterial : m_Material);
                rbd.transform.localRotation = m_RbdDownTurn[c];
                m_S1Shown.Add(rbd);
            }
        }
        if (m_Fab != null)
        {
            m_FabShown = Part("Antibody (Fab)", m_Root.transform, m_Fab, m_Material);
            m_FabShown.gameObject.SetActive(false);
        }
        Name("S1", -1, 0f);
        Name("antibody (Fab)", k_FabName, 0f);
        Name("HR1", 945, 9f);
        Name("hinge", k_HingeFirst, 8f);
        Name("central helix", 1012, 9f);
        Name("912: to the fusion peptide", m_First, 7f);
        return true;
    }

    void Name(string text, int residue, float lift)
    {
        var label = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshPro>();
        label.transform.SetParent(m_Root.transform, false);
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontStyle = FontStyles.Bold;
        label.rectTransform.sizeDelta = new Vector2(8f, 1f);
        label.fontSize = 10f;
        label.outlineWidth = 0.25f;
        label.outlineColor = new Color32(10, 14, 22, 255);
        label.gameObject.SetActive(false);
        m_Names.Add((label, residue, lift));
    }

    static MeshRenderer Part(string name, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    // Unity's own sphere, one across, for the prolines' glow.
    static Mesh Ball()
    {
        if (s_Ball == null)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s_Ball = ball.GetComponent<MeshFilter>().sharedMesh;
            Destroy(ball);
        }
        return s_Ball;
    }

    void Show()
    {
        if (m_Root == null && !Make())
            return;
        // Ease toward what is shared: smooth on every headset, however often the host's numbers come. Paused, it holds
        // still; but the spring moved while paused (by anyone) goes there, back or on, and stays until play goes on.
        float want = spring;
        bool paused = m_Movie != null && m_Movie.state == TunnelMovie.State.Paused;
        if (!paused)
        {
            m_PausedAt = -1f;
            m_Scrubbed = false;
        }
        else if (m_PausedAt < 0f)
            m_PausedAt = want;
        else if (!Mathf.Approximately(want, m_PausedAt))
            m_Scrubbed = true;
        float dt = paused && !m_Scrubbed ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
        // Back to nothing (a fresh spike: Play again, or new prolines): straight back to the first shape, S1 on, without
        // unspringing. (Between the strains with prolines it has eased nearly there already.)
        if (want <= 0f)
            m_ShownSpring = 0f;
        m_ShownSpring = m_ShownSpring < 0f || prolines != m_ShownProlines ? want : Mathf.MoveTowards(m_ShownSpring, want, dt * 1.6f);
        // S1 (and the antibody) pushed off as far as HR1 has come up, as drawn.
        m_ShownShed = Pushed(m_ShownSpring);
        float fab = antibodyShown ? fabIn : 0f;
        m_ShownFab = fab <= 0f ? 0f : Mathf.MoveTowards(m_ShownFab, fab, dt * 4f / k_FabSeconds);
        m_ShownProlines = prolines;
        m_ShownTurn = Mathf.MoveTowardsAngle(m_ShownTurn, Get(Setting.Turn), 240f * Time.deltaTime);

        if (!Mathf.Approximately(m_ShownSpring, m_DrawnSpring) || prolines != m_DrawnProlines)
        {
            m_DrawnSpring = m_ShownSpring;
            m_DrawnProlines = prolines;
            // With prolines, HR1 strains only as far as S1, which stays on.
            Pose(prolines == 0 ? m_Springing : m_Held, Mathf.SmoothStep(0f, 1f, m_ShownSpring) * (prolines == 0 ? 1f : k_HeldReach));
            BuildTube();
            ShowProlines();
        }

        var t = m_Container != null ? m_Container.transform : transform;
        float scale = Scale();
        var turn = t.rotation * ViewTurn(m_ShownTurn);
        m_Root.transform.SetPositionAndRotation(t.position + t.rotation * Origin(scale), turn);
        m_Root.transform.localScale = Vector3.one * scale;

        // S1: see-through, so HR1 shows under it; pushed up and fading as HR1 swings up into it.
        float alpha = 0.42f * (1f - m_ShownShed);
        var rise = Vector3.up * (k_PushRise * m_ShownShed);
        for (int i = 0; i < m_S1Shown.Count; i++)
        {
            var r = m_S1Shown[i];
            bool on = alpha > 0.01f;
            if (r.gameObject.activeSelf != on)
                r.gameObject.SetActive(on);
            if (!on)
                continue;
            int copy = m_Rbd != null ? i / 2 : i;
            bool isRbd = m_Rbd != null && i % 2 == 1;
            r.transform.localPosition = (isRbd && copy < m_RbdDownAt.Length ? m_RbdDownAt[copy] : Vector3.zero) + rise;
            m_Block.Clear();
            m_Block.SetVector(k_Tint, new Vector4(1f, 1f, 1f, alpha));
            r.SetPropertyBlock(m_Block);
        }

        // The prolines flash, swelling as they light, and the hinge flashes with them; brighter still the harder HR1 pushes.
        float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.35f, 0.35f, Mathf.Sin(Time.unscaledTime * k_FlashRate * 2f * Mathf.PI)));
        float glow = Mathf.Lerp(0.3f, 2.4f, lit) * (1f + 0.5f * m_ShownSpring);
        float across = Mathf.Lerp(k_BallDim, k_BallLit, lit);
        foreach (var ball in m_ProlinesShown)
        {
            ball.transform.localScale = Vector3.one * across;
            m_Block.Clear();
            m_Block.SetVector(k_Tint, new Vector4(glow, glow, glow, 1f));
            ball.SetPropertyBlock(m_Block);
        }
        bool hingeLit = prolines > 0 && lit > 0.5f;
        if (hingeLit != m_HingeLit)
        {
            m_HingeLit = hingeLit;
            Recolour();
        }

        ShowFab();
        ShowNames(scale, rise);
        if (Time.unscaledTime - m_LastLog > 30f && runsHere && m_Movie.state == TunnelMovie.State.Playing)
        {
            m_LastLog = Time.unscaledTime;
            Debug.Log($"[Spring] {name}: {status}");
        }
    }

    void ShowNames(float scale, Vector3 rise)
    {
        bool on = namesShown;
        var head = Camera.main != null ? Camera.main.transform : null;
        for (int i = 0; i < m_Names.Count; i++)
        {
            var (label, residue, lift) = m_Names[i];
            bool shown = on && (residue == k_FabName ? m_FabAlpha > 0.5f : residue >= 0 || m_ShownShed < 0.6f);
            if (label.gameObject.activeSelf != shown)
                label.gameObject.SetActive(shown);
            if (!shown)
                continue;
            if (residue == k_HingeFirst)
            {
                string text = prolines == 0 ? "K986 V987: the hinge" : "P986 P987: the hinge held";
                if (label.text != text)
                    label.text = text;
                label.color = prolines == 0 ? (Color)k_Hinge : Color.Lerp(k_HeldHinge, Color.white, 0.3f);
            }
            else if (residue == k_FabName)
                label.color = new Color(0.72f, 0.92f, 0.74f);
            else
                label.color = residue < 0 ? new Color(0.95f, 0.75f, 0.68f) : residue <= k_Hr1Last ? Color.Lerp(k_Hr1, Color.white, 0.3f) : Color.Lerp(k_Ch, Color.white, 0.35f);
            // Just beside chain A's residue (or above S1), out from the axis, turned to whoever looks.
            Vector3 local;
            if (residue == k_FabName)
                local = m_FabShown.transform.localPosition + m_FabShown.transform.localRotation * m_Fab.bounds.center + m_FabDir * 60f;
            else if (residue < 0)
                local = Vector3.up * (m_S1Top + 12f) + rise;
            else
            {
                var ca = ShownCa(0, residue);
                var outward = new Vector3(ca.x, 0f, ca.z);
                outward = outward.sqrMagnitude > 1f ? outward.normalized : Vector3.right;
                local = ca + outward * (lift + 6f);
            }
            var at = m_Root.transform.TransformPoint(local);
            label.transform.position = at;
            if (head != null)
                label.transform.rotation = Quaternion.LookRotation(at - head.position, Vector3.up);
            label.transform.localScale = Vector3.one * (k_NameHeight * Side() / scale);
        }
    }

    // The tube through each chain's Cα (Catmull-Rom, k_Steps points from one to the next), its rings kept from twisting.
    void BuildTube()
    {
        int along = (m_Residues - 1) * k_Steps + 1;
        for (int c = 0; c < m_Chains; c++)
        {
            int baseCa = c * m_Residues;
            Vector3 normal = Vector3.zero, previousTangent = Vector3.zero;
            for (int s = 0; s < along; s++)
            {
                int i = Mathf.Min(s / k_Steps, m_Residues - 2);
                float u = s / (float)k_Steps - i;
                var p0 = m_Ca[baseCa + Mathf.Max(i - 1, 0)];
                var p1 = m_Ca[baseCa + i];
                var p2 = m_Ca[baseCa + i + 1];
                var p3 = m_Ca[baseCa + Mathf.Min(i + 2, m_Residues - 1)];
                var point = CatmullRom(p0, p1, p2, p3, u);
                var tangent = (CatmullRomTangent(p0, p1, p2, p3, u)).normalized;
                if (tangent.sqrMagnitude < 1e-6f)
                    tangent = previousTangent.sqrMagnitude > 0f ? previousTangent : Vector3.up;
                if (s == 0)
                {
                    normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                }
                else
                {
                    normal = Quaternion.FromToRotation(previousTangent, tangent) * normal;
                    normal = Vector3.ProjectOnPlane(normal, tangent).normalized;
                }
                previousTangent = tangent;
                var binormal = Vector3.Cross(tangent, normal);
                int residue = m_First + Mathf.Clamp(Mathf.RoundToInt(s / (float)k_Steps), 0, m_Residues - 1);
                var colour = Colour(residue, c);
                int v = (c * along + s) * k_Sides;
                for (int k = 0; k < k_Sides; k++)
                {
                    float a = k * 2f * Mathf.PI / k_Sides;
                    var out_ = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    m_TubePoints[v + k] = point + out_ * k_TubeRadius;
                    m_TubeNormals[v + k] = out_;
                    m_TubeColours[v + k] = colour;
                }
            }
        }
        m_Tube.SetVertices(m_TubePoints);
        m_Tube.SetNormals(m_TubeNormals);
        m_Tube.SetColors(m_TubeColours);
    }

    // The tube's colours again (the hinge flashing), its shape as it is.
    void Recolour()
    {
        if (m_Tube == null || m_TubeColours == null)
            return;
        int along = (m_Residues - 1) * k_Steps + 1;
        for (int c = 0; c < m_Chains; c++)
            for (int s = 0; s < along; s++)
            {
                int residue = m_First + Mathf.Clamp(Mathf.RoundToInt(s / (float)k_Steps), 0, m_Residues - 1);
                if (residue < k_HingeFirst - 1 || residue > k_HingeLast + 1)
                    continue;
                var colour = Colour(residue, c);
                int v = (c * along + s) * k_Sides;
                for (int k = 0; k < k_Sides; k++)
                    m_TubeColours[v + k] = colour;
            }
        m_Tube.SetColors(m_TubeColours);
    }

    // The antibody: coming down onto S1's RBD once called in, its Fab tip on the RBD's epitope; native, pushed up and
    // off with S1, fading with it, as HR1 swings up.
    void ShowFab()
    {
        if (m_FabShown == null)
            return;
        float arrive = Mathf.SmoothStep(0f, 1f, m_ShownFab);
        float leave = m_ShownShed;
        m_FabAlpha = antibodyShown ? Mathf.Min(Mathf.SmoothStep(0f, 1f, m_ShownFab / 0.4f), 1f - leave) : 0f;
        bool on = m_FabAlpha > 0.01f;
        if (m_FabShown.gameObject.activeSelf != on)
            m_FabShown.gameObject.SetActive(on);
        if (!on)
            return;
        var away = m_FabDir * (k_FabGap + k_FabDrift * leave) + Vector3.up * (k_FabArrive * (1f - arrive) + k_PushRise * leave);
        m_FabShown.transform.localPosition = m_FabAnchor + away - m_FabTurn * m_FabTip;
        m_FabShown.transform.localRotation = m_FabTurn;
        bool solid = m_FabAlpha >= 0.99f || m_FadeMaterial == null;
        var material = solid ? m_Material : m_FadeMaterial;
        if (m_FabShown.sharedMaterial != material)
            m_FabShown.sharedMaterial = material;
        m_Block.Clear();
        if (!solid)
            m_Block.SetVector(k_Tint, new Vector4(1f, 1f, 1f, m_FabAlpha));
        m_FabShown.SetPropertyBlock(m_Block);
    }

    Color32 Colour(int residue, int chain)
    {
        Color32 c = residue <= k_Hr1Last ? k_Hr1
            : residue >= k_HingeFirst && residue <= k_HingeLast ? (prolines == 0 ? k_Hinge : m_HingeLit ? k_LitHinge : k_HeldHinge)
            : residue <= k_ChLast ? k_Ch : k_Below;
        float shade = k_Shade[chain % k_Shade.Length];
        return new Color32((byte)Mathf.Min(255, c.r * shade), (byte)Mathf.Min(255, c.g * shade), (byte)Mathf.Min(255, c.b * shade), 255);
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
    {
        float u2 = u * u, u3 = u2 * u;
        return 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (3f * p1 - p0 - 3f * p2 + p3) * u3);
    }

    static Vector3 CatmullRomTangent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
    {
        float u2 = u * u;
        return 0.5f * ((p2 - p0) + 2f * (2f * p0 - 5f * p1 + 4f * p2 - p3) * u + 3f * (3f * p1 - p0 - 3f * p2 + p3) * u2);
    }

    // The prolines: glowing balls at 986 and 987 in each chain (2P), and at 942 too (HexaPro; its other three are
    // outside the part drawn here).
    void ShowProlines()
    {
        int want = prolines == 0 ? 0 : prolines == 1 ? 2 : 3;
        if (m_ProlinesShown.Count != want * m_Chains)
        {
            foreach (var r in m_ProlinesShown)
                if (r != null)
                    Destroy(r.gameObject);
            m_ProlinesShown.Clear();
            if (m_GlowMaterial != null)
                for (int c = 0; c < m_Chains; c++)
                    for (int k = 0; k < want; k++)
                    {
                        var ball = Part($"Proline {(k == 0 ? k_HingeFirst : k == 1 ? k_HingeLast : k_A942)} {c}", m_Root.transform, Ball(), m_GlowMaterial);
                        ball.transform.localScale = Vector3.one * 6f;
                        m_ProlinesShown.Add(ball);
                    }
        }
        for (int i = 0; i < m_ProlinesShown.Count; i++)
        {
            int c = i / want, k = i % want;
            m_ProlinesShown[i].transform.localPosition = ShownCa(c, k == 0 ? k_HingeFirst : k == 1 ? k_HingeLast : k_A942);
        }
    }

    #endregion

    #region For the Editor tests

    /// <summary>How far along the spring is drawn here (0 to 1), and how far S1 has been pushed off.</summary>
    public (float spring, float shed) shown => (m_ShownSpring, m_ShownShed);

    /// <summary>The glowing prolines drawn here.</summary>
    public int prolinesShown => m_ProlinesShown.Count;

    /// <summary>How far in the antibody is drawn here (0 away, 1 bound), and how solid (0 not there, 1 solid).</summary>
    public (float arrive, float alpha) fabShown => (m_ShownFab, m_FabAlpha);

    /// <summary>The prolines' balls as drawn now (Å across), and whether the hinge is lit.</summary>
    public (float across, bool hingeLit) flashShown => (m_ProlinesShown.Count > 0 ? m_ProlinesShown[0].transform.localScale.x : 0f, m_HingeLit);

    /// <summary>For tests: how far the Fab's tip is drawn from where it binds, the RBD's epitope as the RBD is drawn now (Å).</summary>
    public float FabTipGap()
    {
        if (m_FabShown == null || !m_FabShown.gameObject.activeSelf)
            return float.NaN;
        var tip = m_FabShown.transform.localPosition + m_FabShown.transform.localRotation * m_FabTip;
        return (tip - (m_FabAnchor + Vector3.up * (k_PushRise * m_ShownShed))).magnitude;
    }

    /// <summary>For tests: every point of the Fab drawn inside the container (its own frame, with this much to spare, metres)?</summary>
    public bool FabInside(float spare)
    {
        if (m_FabShown == null || !m_FabShown.gameObject.activeSelf || m_Container == null)
            return true;
        var t = m_Container.transform;
        var half = HalfExtents();
        var points = m_Fab.vertices;
        for (int i = 0; i < points.Length; i += 3)
        {
            var local = Quaternion.Inverse(t.rotation) * (m_FabShown.transform.TransformPoint(points[i]) - t.position);
            if (sphere ? local.magnitude > half.x - spare : Mathf.Abs(local.x) > half.x - spare || Mathf.Abs(local.y) > half.y - spare || Mathf.Abs(local.z) > half.z - spare)
                return false;
        }
        return true;
    }

    /// <summary>The names shown here.</summary>
    public int namesShownCount
    {
        get
        {
            int n = 0;
            foreach (var (label, _, _) in m_Names)
                if (label != null && label.gameObject.activeInHierarchy)
                    n++;
            return n;
        }
    }

    /// <summary>The S1 parts drawn here.</summary>
    public int s1Shown
    {
        get
        {
            int n = 0;
            foreach (var r in m_S1Shown)
                if (r != null && r.gameObject.activeInHierarchy)
                    n++;
            return n;
        }
    }

    /// <summary>What is drawn, in world space: the tube's corners, for checking it stays in the container.</summary>
    public Bounds tubeBoundsWorld
    {
        get
        {
            if (m_Root == null || m_TubePoints == null)
                return default;
            var b = new Bounds(m_Root.transform.TransformPoint(m_TubePoints[0]), Vector3.zero);
            for (int i = 0; i < m_TubePoints.Length; i += 7)
                b.Encapsulate(m_Root.transform.TransformPoint(m_TubePoints[i]));
            return b;
        }
    }

    /// <summary>For tests: every tube point inside the container (its own frame, with this much to spare, metres)?</summary>
    public bool TubeInside(float spare)
    {
        if (m_Root == null || m_TubePoints == null || m_Container == null)
            return false;
        var t = m_Container.transform;
        var half = HalfExtents();
        for (int i = 0; i < m_TubePoints.Length; i += 3)
        {
            var local = Quaternion.Inverse(t.rotation) * (m_Root.transform.TransformPoint(m_TubePoints[i]) - t.position);
            if (sphere ? local.magnitude > half.x - spare : Mathf.Abs(local.x) > half.x - spare || Mathf.Abs(local.y) > half.y - spare || Mathf.Abs(local.z) > half.z - spare)
                return false;
        }
        return true;
    }

    /// <summary>The root drawn here (for tests and renders).</summary>
    public GameObject shownRoot => m_Root;

    #endregion
}
