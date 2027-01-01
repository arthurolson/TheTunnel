using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Random = UnityEngine.Random;

/// <summary>
/// The Piezo channel movie in a container (chosen on the 3D movie menu's picker, see
/// <see cref="MovieDefinition.PiezoChannel"/>): Ardem Patapoutian's touch sensor (Nobel Prize in Physiology or Medicine
/// 2021, with David Julius). Across the middle of the container is a round patch of cell membrane, the outside of the
/// cell above and the inside below, a solid bilayer (lipid heads yellow, tails brown). In it sits one mouse Piezo1, a smooth surface of the cryo-EM structure in a lipid membrane (Yang et al.,
/// Nature 2022: PDB 7WLT), one colour per blade, its cap on the outside, curving the membrane into a dome.
/// Stretching the membrane (the Tension slider on the Piezo menu beside the movie menu, or the glass probe above it,
/// taken in a hand and pushed down into the membrane, as Patapoutian's lab poked their cells) flattens it: the
/// channel changes, point by point, into the flattened structure from the same paper (PDB 7WLU): the blades flatten,
/// the beam bends and the cap lifts. Flat enough, the pore opens, and once Start has put ions above the membrane,
/// sodium (yellow) and calcium (green) ions stream in through it with a crackle. The current through the channel is
/// drawn on a recording above the container, and enough coming in makes a nerve signal: a pop, a red flash of the
/// recording, and a buzz in the hand on the probe. Held stretched, the current fades (the channel inactivates, as the
/// real one does within milliseconds; slowed here to about two seconds to be watched); let go and stretch again and it
/// answers again. The movie menu's check row is "Piezo1 present": off, the gene is silenced, as in the experiment that
/// found it, and stretching does nothing.
/// Everything is solid and opaque, and a cut plane parallel to the container's front (the open face of a mixed reality
/// box set into a wall) slices it open: the Piezo menu's Cut slider moves it in and out, and what it opens shows as
/// solid faces in each part's colour, so the pore, the cap and the ions going through can be seen in cross-section.
/// The probe is an opaque glass rod with a bar from its top out through the front to a flat handle, so it can be
/// moved from outside a box set into a wall: right and left, in and out, up and down. On a box set into a wall the
/// recording lies flat on the wall above the opening.
/// The host decides how flat the channel is, how open, and when a nerve signal fires, and shares the settings, the
/// probe's place and those, so everyone sees and hears the same; each headset moves its own ions by them. Works when
/// not connected too. Log tag [Piezo].
/// </summary>
public class TunnelPiezo : NetworkBehaviour
{
    /// <summary>The <see cref="MovieDefinition.reaction"/> of the Piezo channel movie.</summary>
    public const string k_Reaction = "Piezo";

    /// <summary>The Piezo menu's settings.</summary>
    public enum Setting : byte { Tension, Ions, Speed, Cut }

    /// <summary>How many ions Start puts above the membrane until the Piezo menu says otherwise.</summary>
    public const int k_DefaultIons = 24;
    public const int k_MaxIons = 40;

    /// <summary>The Piezo menu's speed: a share (%) of the speed things move and change at.</summary>
    public const int k_DefaultSpeed = 50;
    public const int k_MinSpeed = 10;
    public const int k_MaxSpeed = 100;

    /// <summary>The Piezo menu's cut: how far in from the front (%) the cut plane is; 50 is through the pore, 0 cuts nothing.</summary>
    public const int k_DefaultCut = 50;

    // The membrane patch and the channel, in ångströms. The patch's frame: y out of the cell, the origin on the
    // channel's axis at the level of the membrane's middle far from it.
    public const float k_PatchRadius = 175f;
    const float k_HoleRadius = 30f;
    const float k_Leaflet = 20f; // from the membrane's middle to its lipid heads
    /// <summary>How much of the membrane (Å) one tile of its textures covers, along it (heads and section alike);
    /// the section texture's height is the bilayer's, 2 × 20 Å. PiezoBuilder draws them to this size.</summary>
    public const float k_LipidTile = 64f;

    // The membrane's middle far out, above the pore (make_mesh.py measures 7WLT and 7WLU): the channel rises as it flattens.
    const float k_FarCurved = 82f, k_FarFlat = 34f;

    // Where the cap and pore are, above the pore's middle (Å), as make_mesh.py measures them.
    const float k_CapBottom = 66f, k_CapTop = 130f, k_CapRadius = 34f, k_PoreTop = 45f, k_PoreBottom = -9f;

    // The glass probe: its radius, length, where it rests (tip above the membrane), how deep a dent stretches the
    // membrane fully and how deep it can go.
    const float k_ProbeRadius = 10f, k_ProbeLength = 70f, k_ProbeRest = 70f, k_FullDent = 40f, k_MaxDent = 60f, k_DentWidth = 50f;
    // 110 Å out, in the gap between two blades (they lie at about 85°, 205° and 325°), and behind the middle, so that
    // with the cut through the pore (the default) the dent it makes is on the half still drawn.
    static readonly Vector3 k_ProbeHome = new(-55f, 0f, -95f);

    // The probe's bar, from the rod's top forward (+z, out of the front) to the flat handle, long enough that the
    // handle is outside the container's front wherever the tip can go (z from k_ProbeBack to k_ProbeFront); the handle.
    const float k_BarLength = 355f, k_BarRadius = 6f, k_ProbeBack = -120f, k_ProbeFront = 140f;
    static readonly Vector3 k_HandleSize = new(52f, 12f, 40f);

    const float k_IonRadius = 6f; // drawn much bigger than a real ion (about 1 Å) to be seen

    [SerializeField]
    [Tooltip("The Piezo1 surface (Å, y out of the cell), with its blend shape to the flattened structure (Tunnel > Movie > Build Piezo Channel).")]
    Mesh m_ChannelMesh;

    [SerializeField]
    [Tooltip("The channel's material (vertex colours: the Orbital Model material).")]
    Material m_ChannelMaterial;

    [SerializeField]
    [Tooltip("The channel, membrane and ions, opaque and cut open by the Cut slider's plane (the Piezo Cut material, shader Tunnel/Piezo Cut).")]
    Material m_CutMaterial;

    [SerializeField]
    [Tooltip("The glass probe and its handle: opaque (URP Lit).")]
    Material m_ProbeMaterial;

    [SerializeField]
    [Tooltip("The recording's background and trace (URP Unlit; colours set on each).")]
    Material m_ScopeMaterial;

    [SerializeField]
    Material m_TraceMaterial;

    [SerializeField]
    [Tooltip("The patch's radius as a share of the container's smallest side.")]
    float m_PatchFill = 0.46f;

    [SerializeField]
    [Tooltip("How long (s, at the Piezo menu's 50% speed) the current takes to fade while the membrane stays stretched.")]
    float m_InactivationTime = 1.6f;

    [SerializeField]
    [Tooltip("How long (s, at 50% speed) the channel takes to recover once the membrane relaxes.")]
    float m_RecoveryTime = 1.2f;

    TunnelContainer m_Container;
    TunnelMovie m_Movie;

    // Shared: the settings, the probe's tip (Å, patch frame), how flat and open the channel is, whether ions are in,
    // how many have come in and how many nerve signals have fired.
    readonly NetworkVariable<byte> m_Tension = new(0);
    readonly NetworkVariable<byte> m_IonCount = new(k_DefaultIons);
    readonly NetworkVariable<byte> m_SpeedPercent = new(k_DefaultSpeed);
    readonly NetworkVariable<byte> m_CutPercent = new(k_DefaultCut);
    readonly NetworkVariable<Vector3> m_Probe = new(ProbeRestPlace());
    readonly NetworkVariable<float> m_FlatShared = new(0f);
    readonly NetworkVariable<float> m_OpenShared = new(0f);
    readonly NetworkVariable<bool> m_FilledShared = new(false);
    readonly NetworkVariable<int> m_IonsInShared = new(0);
    readonly NetworkVariable<int> m_SignalsShared = new(0);

    readonly int[] m_LocalSettings = { 0, k_DefaultIons, k_DefaultSpeed, k_DefaultCut };
    Vector3 m_LocalProbe = ProbeRestPlace();
    float m_LocalFlat, m_LocalOpen;
    bool m_LocalFilled;
    int m_LocalIonsIn, m_LocalSignals;

    // The host's own state (or here, not connected).
    float m_Available = 1f;   // how much of the channel is not inactivated
    float m_Charge;           // the nerve ending's charge toward a signal (1 fires)
    bool m_ProbeHeld;         // someone holds the probe
    float m_ProbeHeldUntil;

    static Vector3 ProbeRestPlace() => new(k_ProbeHome.x, k_ProbeRest, k_ProbeHome.z);

    /// <summary>The movie chosen is the Piezo channel: it is shown here.</summary>
    public bool active => m_Movie != null && m_Movie.definition.piezo;

    /// <summary>Whether Piezo1 is there (the movie menu's check row, shared); off, its gene is silenced.</summary>
    public bool present => m_Movie != null && m_Movie.showSites;

    /// <summary>How flat the channel is: 0 curved (7WLT), 1 flattened (7WLU).</summary>
    public float flatness => IsSpawned ? m_FlatShared.Value : m_LocalFlat;

    // The membrane's shape: curved round the channel as it flattens, or flat with no channel in it.
    float shapeFlat => present ? flatness : 1f;

    /// <summary>How open the pore is, 0 to 1.</summary>
    public float open => IsSpawned ? m_OpenShared.Value : m_LocalOpen;

    /// <summary>Whether Start has put ions above the membrane.</summary>
    public bool filled => IsSpawned ? m_FilledShared.Value : m_LocalFilled;

    /// <summary>How many ions have come in through the pore since Start (counted on the host).</summary>
    public int ionsIn => IsSpawned ? m_IonsInShared.Value : m_LocalIonsIn;

    /// <summary>How many nerve signals have fired since Start.</summary>
    public int signals => IsSpawned ? m_SignalsShared.Value : m_LocalSignals;

    /// <summary>The probe's tip (Å, in the patch's frame: y out of the cell, 0 the membrane's middle far out).</summary>
    public Vector3 probeTip => IsSpawned ? m_Probe.Value : m_LocalProbe;

    /// <summary>How far the probe pushes the membrane in, 0 to 1 (1: as much as the Tension slider at 100%).</summary>
    public float probePress => Mathf.Clamp01(Dent(probeTip) / k_FullDent);

    /// <summary>One of the Piezo menu's settings, as shared (or here, not connected).</summary>
    public int Get(Setting setting) => !IsSpawned ? m_LocalSettings[(int)setting] : setting switch
    {
        Setting.Tension => m_Tension.Value,
        Setting.Ions => m_IonCount.Value,
        Setting.Speed => m_SpeedPercent.Value,
        _ => m_CutPercent.Value,
    };

    /// <summary>The lowest and highest a setting can be.</summary>
    public static (int min, int max) Range(Setting setting) => setting switch
    {
        Setting.Tension => (0, 100),
        Setting.Ions => (0, k_MaxIons),
        Setting.Speed => (k_MinSpeed, k_MaxSpeed),
        _ => (0, 100),
    };

    bool runsHere => !IsSpawned || IsServer;

    float speedFactor => Get(Setting.Speed) / 50f;

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        m_Movie = GetComponent<TunnelMovie>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        // What was here before it was shared (not connected) carries over.
        if (IsServer)
        {
            m_Tension.Value = (byte)m_LocalSettings[(int)Setting.Tension];
            m_IonCount.Value = (byte)m_LocalSettings[(int)Setting.Ions];
            m_SpeedPercent.Value = (byte)m_LocalSettings[(int)Setting.Speed];
            m_CutPercent.Value = (byte)m_LocalSettings[(int)Setting.Cut];
            m_Probe.Value = m_LocalProbe;
            m_FlatShared.Value = m_LocalFlat;
            m_OpenShared.Value = m_LocalOpen;
            m_FilledShared.Value = m_LocalFilled;
            m_IonsInShared.Value = m_LocalIonsIn;
            m_SignalsShared.Value = m_LocalSignals;
        }
    }

    public override void OnDestroy()
    {
        HideAll();
        base.OnDestroy();
    }

    #region Settings

    /// <summary>Changes one of the Piezo menu's settings, for everyone.</summary>
    public void Set(Setting setting, int value)
    {
        var (min, max) = Range(setting);
        value = Mathf.Clamp(value, min, max);
        if (IsSpawned && !IsServer)
        {
            SetRpc((byte)setting, (byte)value);
            return;
        }
        if (Get(setting) == value)
            return;
        if (IsSpawned)
        {
            var variable = setting switch { Setting.Tension => m_Tension, Setting.Ions => m_IonCount, Setting.Speed => m_SpeedPercent, _ => m_CutPercent };
            variable.Value = (byte)value;
        }
        else
            m_LocalSettings[(int)setting] = value;
        Debug.Log($"[Piezo] {name}: {setting} set to {value}{(setting == Setting.Ions ? "" : "%")}");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void SetRpc(byte setting, byte value) => Set((Setting)setting, value);

    /// <summary>On the host (or here, not connected), when the movie is chosen: the membrane relaxed, the probe up, no ions.</summary>
    public void UseDefaults()
    {
        if (!runsHere)
            return;
        Clear();
        Set(Setting.Tension, 0);
        Set(Setting.Ions, k_DefaultIons);
        Set(Setting.Cut, k_DefaultCut);
        SetProbe(ProbeRestPlace());
        SetFlat(0f);
        SetOpen(0f);
        m_Available = 1f;
    }

    /// <summary>
    /// On the host (or here, not connected): Start. Ions go above the membrane (as many as the Piezo menu says), the
    /// counts start again from nothing, and a container with no heat is brought to room temperature.
    /// </summary>
    public string Fill()
    {
        if (!runsHere)
            return "";
        if (m_Container != null && m_Container.temperature <= 0.01f)
            m_Container.SetTemperature(TunnelContainer.k_RoomTemperature);
        SetFilled(true);
        SetCounts(0, 0);
        m_Charge = 0f;
        m_Available = 1f;
        m_IonsLocal.Clear();
        int ions = Get(Setting.Ions);
        Debug.Log($"[Piezo] {name}: started with {ions} ions above the membrane, Piezo1 {(present ? "present" : "silenced")}, tension {Get(Setting.Tension)}%, " +
            $"speed {Get(Setting.Speed)}%, {Scale() * 1000f:0.00} mm per Å");
        return $"{ions} sodium and calcium ions put above the membrane{(present ? "" : " (Piezo1 is silenced: turn the check row on)")}.";
    }

    /// <summary>On the host (or here, not connected): the ions go and the counts are cleared.</summary>
    public void Clear()
    {
        if (!runsHere)
            return;
        SetFilled(false);
        SetCounts(0, 0);
        m_Charge = 0f;
        m_IonsLocal.Clear();
    }

    void SetFilled(bool on)
    {
        if (IsSpawned)
            m_FilledShared.Value = on;
        else
            m_LocalFilled = on;
    }

    void SetCounts(int ionsIn, int signals)
    {
        if (IsSpawned)
        {
            m_IonsInShared.Value = ionsIn;
            m_SignalsShared.Value = signals;
        }
        else
        {
            m_LocalIonsIn = ionsIn;
            m_LocalSignals = signals;
        }
    }

    // The host keeps the exact value (its next step starts from it) and shares it when it has moved enough, or reached
    // flat or curved, so the shape never stalls short of where it is going.
    void SetFlat(float value)
    {
        m_LocalFlat = value;
        if (IsSpawned)
        {
            float shared = m_FlatShared.Value;
            if (Mathf.Abs(shared - value) > 0.002f || (value != shared && (value == 0f || value == 1f)))
                m_FlatShared.Value = value;
        }
    }

    void SetOpen(float value)
    {
        if (IsSpawned)
        {
            if (Mathf.Abs(m_OpenShared.Value - value) > 0.002f || (value == 0f) != (m_OpenShared.Value == 0f))
                m_OpenShared.Value = value;
        }
        else
            m_LocalOpen = value;
    }

    void SetProbe(Vector3 tip)
    {
        if (IsSpawned)
            m_Probe.Value = tip;
        else
            m_LocalProbe = tip;
    }

    #endregion

    #region The membrane's shape

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // The membrane's middle at r Å from the axis, curved and flattened, below its level far out (make_mesh.py).
    static float MiddleCurved(float r) => -50f * (1f - Smooth(40f, 125f, r));
    static float MiddleFlat(float r) => -14f * (1f - Smooth(40f, 120f, r));

    /// <summary>The membrane's middle (Å, patch frame) at a point, for a flatness, without the probe's dent.</summary>
    public static float Middle(float x, float z, float flat)
    {
        // (without the channel the membrane is drawn flat: callers pass 1)
        float r = Mathf.Sqrt(x * x + z * z);
        return Mathf.Lerp(MiddleCurved(r), MiddleFlat(r), flat);
    }

    // How far below the outer lipid heads (as they would be without it) the probe's tip is (Å).
    float Dent(Vector3 tip) => Mathf.Clamp(Middle(tip.x, tip.z, shapeFlat) + k_Leaflet - tip.y, 0f, k_MaxDent);

    // The dent the probe makes at a point (Å down).
    float DentAt(float x, float z, Vector3 tip, float dent)
    {
        if (dent <= 0f)
            return 0f;
        float dx = x - tip.x, dz = z - tip.z;
        return dent * Mathf.Exp(-(dx * dx + dz * dz) / (k_DentWidth * k_DentWidth));
    }

    /// <summary>Where the pore's middle is (Å, patch frame y): the channel rises as the dome flattens.</summary>
    public static float PoreHeight(float flat) => -Mathf.Lerp(k_FarCurved, k_FarFlat, flat);

    #endregion

    #region The container's size and the scale

    // The container's half size (m) along the patch's axes (its +z is the container's front, see PatchTurn).
    Vector3 HalfExtents()
    {
        if (m_Container == null)
            return Vector3.one * 0.2f;
        var size = m_Container.transform.lossyScale;
        var half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.5f;
        if (m_Container.shape == TunnelContainer.Shape.Sphere)
            half = Vector3.one * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
        if (FrontAxis() == 0)
            half = new Vector3(half.z, half.y, half.x);
        return half;
    }

    // The container's front axis (0 x, 2 z; a front on top or bottom counts as z: the membrane stays level).
    int FrontAxis() => m_Container != null && m_Container.frontFace / 2 == 0 ? 0 : 2;

    // The patch's turn in the container: its +z out of the container's front, its y the container's.
    Quaternion PatchTurn()
    {
        var front = Vector3.forward;
        if (m_Container != null && m_Container.frontFace / 2 != 1)
        {
            front = Vector3.zero;
            front[m_Container.frontFace / 2] = m_Container.frontFace % 2 == 0 ? -1f : 1f;
        }
        return Quaternion.LookRotation(front, Vector3.up);
    }

    // The patch's rotation in the world.
    Quaternion PatchRotation()
    {
        var t = m_Container != null ? m_Container.transform : transform;
        return t.rotation * PatchTurn();
    }

    float Side()
    {
        var half = HalfExtents();
        return 2f * Mathf.Min(half.x, Mathf.Min(half.y, half.z));
    }

    /// <summary>Metres per ångström the channel and membrane are drawn at.</summary>
    public float Scale() => Side() * m_PatchFill / k_PatchRadius;

    bool sphere => m_Container != null && m_Container.shape == TunnelContainer.Shape.Sphere;

    // Keeps a point (Å, patch frame) inside the container, r Å in from its walls.
    Vector3 Inside(Vector3 p, float r)
    {
        float scale = Scale();
        var half = HalfExtents() / Mathf.Max(scale, 1e-6f);
        if (sphere)
            return Vector3.ClampMagnitude(p, Mathf.Max(1f, half.x - r));
        var room = Vector3.Max(half - Vector3.one * r, Vector3.one);
        return Vector3.Max(Vector3.Min(p, room), -room);
    }

    #endregion

    #region The host's simulation

    void Update()
    {
        if (!active)
        {
            if (runsHere && filled)
                Clear();
            HideAll();
            return;
        }
        bool paused = m_Movie.state == TunnelMovie.State.Paused;
        float dt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
        if (runsHere)
            Simulate(dt);
        Show(dt);
    }

    void Simulate(float dt)
    {
        // The probe goes back up when nobody holds it.
        if (!m_ProbeHeld || Time.unscaledTime > m_ProbeHeldUntil)
        {
            m_ProbeHeld = false;
            var tip = probeTip;
            var rest = ProbeRestPlace();
            if ((tip - rest).sqrMagnitude > 0.25f)
                SetProbe(Vector3.MoveTowards(tip, rest, 160f * Mathf.Max(dt, Time.deltaTime)));
        }
        if (dt <= 0f)
            return;
        float sf = speedFactor;
        float drive = Mathf.Max(Get(Setting.Tension) / 100f, probePress);
        float flat = Mathf.Lerp(m_LocalFlat, drive, 1f - Mathf.Exp(-dt * 3f * sf));
        if (Mathf.Abs(flat - drive) < 0.002f)
            flat = drive;
        SetFlat(flat);
        // Open once flat enough, if the channel is there; held open, it inactivates; relaxed, it recovers.
        float could = present ? Smooth(0.45f, 0.8f, flat) : 0f;
        if (could > 0.05f)
            m_Available = Mathf.Max(0f, m_Available - dt * sf * could / Mathf.Max(0.1f, m_InactivationTime));
        else if (flat < 0.3f)
            m_Available = Mathf.Min(1f, m_Available + dt * sf / Mathf.Max(0.1f, m_RecoveryTime));
        float openNow = could * m_Available;
        if (openNow < 0.01f)
            openNow = 0f;
        SetOpen(openNow);
        // Ions coming in charge the nerve ending; enough fires a nerve signal.
        if (!filled || m_Movie.state != TunnelMovie.State.Playing)
            return;
        m_Charge += openNow * dt * 2.6f * sf;
        m_Charge -= m_Charge * dt * 0.7f * sf;
        if (m_Charge >= 1f)
        {
            m_Charge = 0f;
            int count = signals + 1;
            SetCounts(ionsIn, count);
            Debug.Log($"[Piezo] {name}: nerve signal {count} (pore {openNow * 100f:0}% open, {ionsIn} ions in so far)");
            if (IsSpawned)
                SignalRpc();
            else
                Signalled();
        }
    }

    [Rpc(SendTo.Everyone)]
    void SignalRpc() => Signalled();

    /// <summary>For tests: how many nerve signals this headset has heard (and seen flash).</summary>
    public int signalsHeard { get; private set; }

    // A nerve signal: a pop, the recording flashes red, and a buzz in the hand on the probe (here).
    void Signalled()
    {
        signalsHeard++;
        m_SignalFlash = 1f;
        if (m_ProbeHand is XRBaseInputInteractor hand)
            hand.SendHapticImpulse(0.9f, 0.15f);
        PlaySound(ref s_PopSound, MakePopSound, 1f, ScopeWorld());
    }

    #endregion

    #region Ions (each headset moves its own, by the shared opening)

    enum IonState : byte { Outside, Entering, Inside }

    class Ion
    {
        public bool calcium;
        public IonState state;
        public Vector3 position;   // Å, patch frame
        public Vector3 velocity;
        public float along;        // through the pore: 0 to 1
        public Vector3 from;       // where it set off for the pore
        public int portal;
        public float inside;       // seconds inside the cell
        public GameObject go;
    }

    readonly List<Ion> m_IonsLocal = new();
    float m_EntryBudget;

    /// <summary>For tests: how many ions this headset shows above, going through, and below the membrane.</summary>
    public (int outside, int entering, int inside) ionCounts
    {
        get
        {
            int o = 0, e = 0, i = 0;
            foreach (var ion in m_IonsLocal)
            {
                if (ion.state == IonState.Outside) o++;
                else if (ion.state == IonState.Entering) e++;
                else i++;
            }
            return (o, e, i);
        }
    }

    /// <summary>For tests: how many ions this headset has seen come in through the pore since Start.</summary>
    public int ionsSeenIn { get; private set; }

    float Ceiling() => HalfExtents().y / Mathf.Max(Scale(), 1e-6f) - k_IonRadius - 4f;

    Vector3 RandomOutside()
    {
        float top = Ceiling();
        for (int tries = 0; tries < 20; tries++)
        {
            var p = new Vector3(Random.Range(-k_PatchRadius, k_PatchRadius), 0f, Random.Range(-k_PatchRadius, k_PatchRadius));
            if (p.x * p.x + p.z * p.z > k_PatchRadius * k_PatchRadius * 0.9f)
                continue;
            float floor = Middle(p.x, p.z, shapeFlat) + k_Leaflet + k_IonRadius + 4f;
            p.y = Random.Range(Mathf.Max(floor, 0f) + 10f, Mathf.Max(floor + 12f, top));
            return Inside(p, k_IonRadius);
        }
        return new Vector3(0f, top * 0.7f, 0f);
    }

    void KeepIons()
    {
        int want = filled ? Get(Setting.Ions) : 0;
        int outside = 0;
        foreach (var ion in m_IonsLocal)
            if (ion.state != IonState.Inside)
                outside++;
        while (outside < want)
        {
            m_IonsLocal.Add(new Ion { calcium = Random.value < 0.35f, state = IonState.Outside, position = RandomOutside(), velocity = Random.insideUnitSphere * 20f });
            outside++;
        }
        for (int i = m_IonsLocal.Count - 1; i >= 0 && outside > want; i--)
            if (m_IonsLocal[i].state == IonState.Outside)
            {
                if (m_IonsLocal[i].go != null)
                    Destroy(m_IonsLocal[i].go);
                m_IonsLocal.RemoveAt(i);
                outside--;
            }
        if (!filled)
            for (int i = m_IonsLocal.Count - 1; i >= 0; i--)
            {
                if (m_IonsLocal[i].go != null)
                    Destroy(m_IonsLocal[i].go);
                m_IonsLocal.RemoveAt(i);
            }
    }

    // The way in: from where it is, to one of the three gaps under the cap, to the pore's top, down it, out below.
    Vector3 PathPoint(Ion ion, float t, float pore)
    {
        float a = (29f + 120f * ion.portal) * Mathf.Deg2Rad;
        var gap = new Vector3(Mathf.Cos(a) * (k_CapRadius + 6f), pore + k_CapBottom - 12f, Mathf.Sin(a) * (k_CapRadius + 6f));
        var top = new Vector3(0f, pore + k_PoreTop - 6f, 0f);
        var bottom = new Vector3(0f, pore + k_PoreBottom, 0f);
        var below = new Vector3(Mathf.Cos(a) * 20f, pore + k_PoreBottom - 35f, Mathf.Sin(a) * 20f);
        Vector3[] p = { ion.from, gap, top, bottom, below };
        float[] at = { 0f, 0.4f, 0.6f, 0.85f, 1f };
        for (int i = 1; i < p.Length; i++)
            if (t <= at[i])
                return Vector3.Lerp(p[i - 1], p[i], (t - at[i - 1]) / (at[i] - at[i - 1]));
        return below;
    }

    void MoveIons(float dt)
    {
        KeepIons();
        if (dt <= 0f || m_IonsLocal.Count == 0)
            return;
        float sf = speedFactor;
        float pore = PoreHeight(flatness);
        float top = Ceiling();
        bool playing = m_Movie.state == TunnelMovie.State.Playing;
        // Ions are let in at a rate set by how open the pore is.
        if (playing)
            m_EntryBudget += open * 7f * sf * dt;
        while (m_EntryBudget >= 1f)
        {
            m_EntryBudget -= 1f;
            Ion best = null;
            float bestD = float.MaxValue;
            foreach (var ion in m_IonsLocal)
                if (ion.state == IonState.Outside)
                {
                    float d = new Vector2(ion.position.x, ion.position.z).sqrMagnitude + (ion.position.y - (pore + k_CapBottom)) * (ion.position.y - (pore + k_CapBottom));
                    if (d < bestD)
                    {
                        bestD = d;
                        best = ion;
                    }
                }
            if (best == null)
            {
                m_EntryBudget = 0f;
                break;
            }
            best.state = IonState.Entering;
            best.along = 0f;
            best.from = best.position;
            best.portal = Random.Range(0, 3);
        }
        var tip = probeTip;
        float dent = Dent(tip);
        foreach (var ion in m_IonsLocal)
        {
            switch (ion.state)
            {
                case IonState.Entering:
                {
                    float length = Vector3.Distance(ion.from, PathPoint(ion, 0.4f, pore)) + 140f;
                    ion.along = Mathf.Min(1f, ion.along + dt * 110f * sf / length);
                    var before = ion.position;
                    ion.position = PathPoint(ion, ion.along, pore);
                    if (before.y > pore + k_PoreBottom && ion.position.y <= pore + k_PoreBottom)
                        CameIn();
                    if (ion.along >= 1f)
                    {
                        ion.state = IonState.Inside;
                        ion.inside = 0f;
                        ion.velocity = new Vector3(Random.Range(-1f, 1f), -1f, Random.Range(-1f, 1f)) * 30f;
                    }
                    break;
                }
                case IonState.Outside:
                case IonState.Inside:
                {
                    // A random walk, kept on its side of the membrane and inside the container.
                    ion.velocity += Random.insideUnitSphere * (220f * sf * dt);
                    ion.velocity = Vector3.ClampMagnitude(ion.velocity * (1f - 0.8f * dt), 60f * sf);
                    var p = ion.position + ion.velocity * dt;
                    float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                    if (r > k_PatchRadius - k_IonRadius)
                    {
                        float k = (k_PatchRadius - k_IonRadius) / r;
                        p.x *= k;
                        p.z *= k;
                        ion.velocity.x = -ion.velocity.x * 0.5f;
                        ion.velocity.z = -ion.velocity.z * 0.5f;
                    }
                    float middle = Middle(p.x, p.z, shapeFlat) - DentAt(p.x, p.z, tip, dent);
                    if (ion.state == IonState.Outside)
                    {
                        float floor = middle + k_Leaflet + k_IonRadius;
                        // Stay clear of the cap (it sits above the membrane's hole).
                        if (r < k_CapRadius + 10f)
                            floor = Mathf.Max(floor, pore + k_CapTop + k_IonRadius);
                        if (p.y < floor)
                        {
                            p.y = floor;
                            ion.velocity.y = Mathf.Abs(ion.velocity.y);
                        }
                        if (p.y > top)
                        {
                            p.y = top;
                            ion.velocity.y = -Mathf.Abs(ion.velocity.y);
                        }
                    }
                    else
                    {
                        float ceiling = Mathf.Min(middle - k_Leaflet - k_IonRadius, pore + k_PoreBottom - 20f + r * 0.6f);
                        if (p.y > ceiling)
                        {
                            p.y = ceiling;
                            ion.velocity.y = -Mathf.Abs(ion.velocity.y);
                        }
                        ion.inside += dt * sf;
                    }
                    ion.position = Inside(p, k_IonRadius);
                    break;
                }
            }
        }
        // Inside a while, an ion is taken away and another comes above (so the supply lasts).
        foreach (var ion in m_IonsLocal)
            if (ion.state == IonState.Inside && ion.inside > 6f)
            {
                ion.state = IonState.Outside;
                ion.position = RandomOutside();
                ion.velocity = Random.insideUnitSphere * 20f;
            }
    }

    // An ion came in through the pore here: a crackle, a light tick in the hand on the probe, and (on the host) the count.
    void CameIn()
    {
        ionsSeenIn++;
        if (runsHere)
        {
            if (IsSpawned)
                m_IonsInShared.Value++;
            else
                m_LocalIonsIn++;
        }
        if (m_ProbeHand is XRBaseInputInteractor hand)
            hand.SendHapticImpulse(0.25f, 0.02f);
        PlaySound(ref s_TickSound, MakeTickSound, 0.35f, null);
    }

    #endregion

    #region Showing it

    GameObject m_Root;
    Transform m_ChannelTransform;
    SkinnedMeshRenderer m_Channel;
    Mesh m_Membrane;
    readonly List<Vector3> m_MembraneVertices = new();
    float m_MembraneFlat = -1f;
    bool m_MembraneChannel;
    Vector3 m_MembraneProbe = Vector3.positiveInfinity;
    GameObject m_ProbeObject;
    Transform m_ScopeRoot;
    MeshRenderer m_ScopeBack;
    LineRenderer m_Trace;
    TextMeshPro m_ScopeText;
    readonly float[] m_TraceSamples = new float[150];
    int m_TraceAt;
    float m_TraceClock;
    float m_SignalFlash;
    MaterialPropertyBlock m_Block;
    Material m_SolidCut, m_MembraneCut, m_IonSolid; // this container's lit copies of the cut material: the channel, the membrane, and the ions (never cut: the flow stays in sight)
    readonly List<Material> m_CutCopies = new();   // every copy of the cut material made here (destroyed with it)
    readonly List<Material> m_PlaneCopies = new(); // the copies that need the cut plane each frame
    SkinnedMeshRenderer m_ChannelMarks;            // the channel again, by solid part, marking where the plane is inside each
    Transform m_Faces;                             // the quad in the plane the channel's cut faces are drawn on
    Mesh m_MembraneFace;                           // the membrane's cut face: a ribbon in the plane, along its curve and dent
    Vector4 m_MembraneFaceKey = Vector4.negativeInfinity; // what it was made for (cut, shape version)
    int m_MembraneVersion;                         // counts the membrane's rebuilds
    float m_MembraneShapeFlat, m_MembraneDent;     // the flatness and dent the membrane was last built with

    // The cut faces' render queues: after everything opaque that can stand in front of them (the ions and the probe).
    const int k_CutQueue = 2100;
    const float k_FaceShade = 0.85f; // the protein cut open: flat, in its copy's colour, a little darker than its lit outside
    static readonly int k_CutPlane = Shader.PropertyToID("_CutPlane");
    static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int k_Color = Shader.PropertyToID("_Color");
    static Mesh s_IonMesh;
    AudioSource m_Audio;

    const int k_Rings = 30, k_Segments = 72;

    /// <summary>For tests: whether the channel, membrane, probe and recording are shown here.</summary>
    public bool shown => m_Root != null && m_Root.activeSelf;

    /// <summary>For tests: the channel's blend shape weight (0 curved, 100 flattened).</summary>
    public float shownFlatWeight => m_Channel != null ? m_Channel.GetBlendShapeWeight(0) : -1f;

    /// <summary>For tests: how many ions are drawn here.</summary>
    public int ionsShown
    {
        get
        {
            int n = 0;
            foreach (var ion in m_IonsLocal)
                if (ion.go != null && ion.go.activeSelf)
                    n++;
            return n;
        }
    }

    void HideAll()
    {
        foreach (var ion in m_IonsLocal)
            if (ion.go != null)
                Destroy(ion.go);
        m_IonsLocal.Clear();
        if (m_Root != null)
            Destroy(m_Root);
        m_Root = null;
        if (m_ScopeRoot != null)
            Destroy(m_ScopeRoot.gameObject);
        m_ScopeRoot = null;
        m_ProbeHand = null;
        foreach (var material in m_CutCopies)
            if (material != null)
                Destroy(material);
        m_CutCopies.Clear();
        m_PlaneCopies.Clear();
        m_SolidCut = m_MembraneCut = m_IonSolid = null;
        m_ChannelMarks = null;
        m_Faces = null;
        if (m_MembraneFace != null)
            Destroy(m_MembraneFace);
        m_MembraneFace = null;
        m_MembraneFaceKey = Vector4.negativeInfinity;
    }

    void Show(float dt)
    {
        if (m_Root == null)
            Build();
        var t = m_Container != null ? m_Container.transform : transform;
        float scale = Scale();
        m_Root.transform.SetPositionAndRotation(t.position, PatchRotation());
        m_Root.transform.localScale = Vector3.one * scale;
        ShowCut();
        float flat = flatness;
        if (m_Channel != null)
        {
            m_Channel.SetBlendShapeWeight(0, flat * 100f);
            m_ChannelTransform.localPosition = new Vector3(0f, PoreHeight(flat), 0f);
            m_Channel.enabled = present;
            if (m_ChannelMarks != null)
            {
                m_ChannelMarks.SetBlendShapeWeight(0, flat * 100f);
                m_ChannelMarks.enabled = present;
            }
        }
        var tip = probeTip;
        bool channelThere = present;
        if (!Mathf.Approximately(flat, m_MembraneFlat) || (tip - m_MembraneProbe).sqrMagnitude > 0.01f || channelThere != m_MembraneChannel)
            BuildMembrane(flat, tip, channelThere);
        Holding(t, scale);
        if (m_ProbeObject != null)
            m_ProbeObject.transform.localPosition = tip;
        MoveIons(dt);
        ShowIons();
        ShowScope(dt, t);
    }

    /// <summary>For tests: where the cut plane is (Å along the patch's +z, out of the front; everything nearer the front is cut away).</summary>
    public float cutAt => HalfExtents().z / Mathf.Max(Scale(), 1e-6f) * (1f - 2f * Get(Setting.Cut) / 100f);

    /// <summary>For tests: the cut plane the channel's material has now (world: the normal toward what is kept, and the offset).</summary>
    public Vector4 cutPlaneShown => m_SolidCut != null ? m_SolidCut.GetVector(k_CutPlane) : Vector4.zero;

    // The cut plane, parallel to the front, as the Cut slider puts it; what is nearer the front than it is cut away.
    void ShowCut()
    {
        if (m_SolidCut == null)
            return;
        var root = m_Root.transform;
        var keep = -(root.rotation * Vector3.forward);
        var point = root.TransformPoint(new Vector3(0f, 0f, cutAt));
        var plane = new Vector4(keep.x, keep.y, keep.z, -Vector3.Dot(keep, point));
        foreach (var material in m_PlaneCopies)
            material.SetVector(k_CutPlane, plane);
        if (m_Faces != null)
        {
            // Over the whole of the container's section, in the plane.
            var half = HalfExtents() / Mathf.Max(Scale(), 1e-6f);
            m_Faces.localPosition = new Vector3(0f, 0f, cutAt);
            m_Faces.localScale = new Vector3(half.x * 2.04f, half.y * 2.04f, 1f);
        }
        ShowMembraneFace();
    }

    // The membrane's cut face: a ribbon lying in the plane, from a little below its inner heads to a little above its
    // outer ones all along the cut, bent as the membrane is (dome and dent), so the bilayer texture on it follows the
    // membrane; the stencil trims it to exactly where the plane is inside the membrane.
    void ShowMembraneFace()
    {
        if (m_MembraneFace == null || m_Membrane == null)
            return;
        float c = cutAt;
        var key = new Vector4(c, m_MembraneVersion, 0f, 0f);
        if (key == m_MembraneFaceKey)
            return;
        m_MembraneFaceKey = key;
        m_MembraneFace.Clear();
        float reach = k_PatchRadius * k_PatchRadius - c * c;
        if (reach <= 0f)
            return;
        float end = Mathf.Sqrt(reach) + 2f;
        int columns = Mathf.Max(2, Mathf.CeilToInt(2f * end / 4f));
        var vertices = new List<Vector3>(2 * (columns + 1));
        var uvs = new List<Vector3>(2 * (columns + 1));
        var triangles = new List<int>(6 * columns);
        const float over = 1.15f; // a little beyond the heads, so the stencil, not the ribbon, gives the edge
        for (int i = 0; i <= columns; i++)
        {
            float x = Mathf.Lerp(-end, end, i / (float)columns);
            float middle = Middle(x, c, m_MembraneShapeFlat) - DentAt(x, c, m_MembraneProbe, m_MembraneDent);
            vertices.Add(new Vector3(x, middle - over * k_Leaflet, c));
            vertices.Add(new Vector3(x, middle + over * k_Leaflet, c));
            uvs.Add(new Vector3(x / k_LipidTile, 0.5f - over * 0.5f, 1f));
            uvs.Add(new Vector3(x / k_LipidTile, 0.5f + over * 0.5f, 1f));
            if (i < columns)
            {
                int a = 2 * i;
                triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            }
        }
        m_MembraneFace.SetVertices(vertices);
        m_MembraneFace.SetUVs(0, uvs);
        m_MembraneFace.SetTriangles(triangles, 0);
        m_MembraneFace.RecalculateBounds();
    }

    // A copy of the cut material for one use (see the shader): 0 lit, 1 a part's mark, 2 a part's cut face, 3 the
    // stencil bit cleared over the whole section.
    Material CutCopy(string label, int use, int queue)
    {
        var material = new Material(m_CutMaterial) { name = $"Piezo {label}", renderQueue = queue };
        material.SetFloat("_Mode", use == 3 ? 2 : use);
        switch (use)
        {
            case 1: // every surface behind the plane flips the bit
                SetStates(material, CullMode.Off, CompareFunction.Always, false, 0, CompareFunction.Always, StencilOp.Invert, StencilOp.Invert);
                break;
            case 2: // drawn where the bit is set, and the bit cleared; a hair nearer than the plane, so the channel's
                    // faces win over the membrane's (on a mesh of its own in the same plane) where the two meet
                SetStates(material, CullMode.Off, CompareFunction.LessEqual, true, 15, CompareFunction.Equal, StencilOp.Zero, StencilOp.Zero);
                material.SetFloat("_OffsetFactor", -1f);
                material.SetFloat("_OffsetUnits", -1f);
                break;
            case 3:
                SetStates(material, CullMode.Off, CompareFunction.Always, false, 0, CompareFunction.Always, StencilOp.Zero, StencilOp.Zero);
                break;
        }
        if (use <= 1)
            m_PlaneCopies.Add(material);
        m_CutCopies.Add(material);
        return material;
    }

    static void SetStates(Material material, CullMode cull, CompareFunction zTest, bool zWrite, int colourMask,
        CompareFunction stencil, StencilOp pass, StencilOp zFail)
    {
        material.SetFloat("_Cull", (float)cull);
        material.SetFloat("_ZTest", (float)zTest);
        material.SetFloat("_ZWrite", zWrite ? 1f : 0f);
        material.SetFloat("_ColorMask", colourMask);
        material.SetFloat("_StencilComp", (float)stencil);
        material.SetFloat("_StencilPass", (float)pass);
        material.SetFloat("_StencilZFail", (float)zFail);
    }

    // The channel's solid parts: its triangles grouped into closed surfaces (each copy's blade, its share of the cap
    // and its pore helices), largest first, each with its copy's colour. Made once from the channel's mesh, with its
    // flattened blend shape: each part marks and faces the plane on its own, so where two overlap the plane is still
    // seen as inside (the later, smaller part's colour showing).
    static Mesh s_PartsMesh, s_PartsFrom, s_FaceQuad;
    static int s_PartCount;
    static Color[] s_PartColours;

    static void SplitIntoParts(Mesh mesh)
    {
        if (s_PartsFrom == mesh && s_PartsMesh != null)
            return;
        var v = mesh.vertices;
        var triangles = mesh.triangles;
        // The same place is the same point, across colour seams.
        var places = new Dictionary<Vector3Int, int>();
        var ids = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var q = Vector3Int.RoundToInt(v[i] * 100f);
            if (!places.TryGetValue(q, out int id))
                places[q] = id = places.Count;
            ids[i] = id;
        }
        var parent = new int[places.Count];
        for (int i = 0; i < parent.Length; i++)
            parent[i] = i;
        int Root(int x)
        {
            while (parent[x] != x)
                x = parent[x] = parent[parent[x]];
            return x;
        }
        for (int t = 0; t < triangles.Length; t += 3)
        {
            int a = Root(ids[triangles[t]]);
            parent[Root(ids[triangles[t + 1]])] = a;
            parent[Root(ids[triangles[t + 2]])] = a;
        }
        var groups = new Dictionary<int, List<int>>();
        for (int t = 0; t < triangles.Length; t += 3)
        {
            int r = Root(ids[triangles[t]]);
            if (!groups.TryGetValue(r, out var list))
                groups[r] = list = new List<int>();
            list.Add(triangles[t]);
            list.Add(triangles[t + 1]);
            list.Add(triangles[t + 2]);
        }
        var ordered = new List<List<int>>(groups.Values);
        ordered.Sort((a, b) => b.Count.CompareTo(a.Count));
        s_PartsMesh = Instantiate(mesh);
        s_PartsMesh.name = mesh.name + " (solid parts)";
        s_PartsMesh.subMeshCount = ordered.Count;
        s_PartCount = ordered.Count;
        s_PartColours = new Color[ordered.Count];
        var colours = mesh.colors32;
        for (int k = 0; k < ordered.Count; k++)
        {
            s_PartsMesh.SetTriangles(ordered[k], k, false);
            // its colour: the one most of its corners have
            var counts = new Dictionary<Color32, int>();
            foreach (int i in ordered[k])
            {
                var c = colours.Length > 0 ? colours[i] : new Color32(255, 255, 255, 255);
                counts.TryGetValue(c, out int m);
                counts[c] = m + 1;
            }
            int most = -1;
            foreach (var pair in counts)
                if (pair.Value > most)
                {
                    most = pair.Value;
                    s_PartColours[k] = pair.Key;
                }
        }
        s_PartsMesh.bounds = mesh.bounds;
        s_PartsFrom = mesh;
        Debug.Log($"[Piezo] the channel's solid parts: {ordered.Count} ({string.Join(", ", ordered.ConvertAll(o => (o.Count / 3).ToString()))} triangles)");
    }

    // A square of side 1 in its own xy plane, once per part's face (and once more to clear the bit), one submesh each.
    static Mesh FaceQuad(int faces)
    {
        if (s_FaceQuad != null && s_FaceQuad.subMeshCount == faces)
            return s_FaceQuad;
        s_FaceQuad = new Mesh { name = "Piezo cut faces" };
        s_FaceQuad.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) });
        s_FaceQuad.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
        s_FaceQuad.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
        s_FaceQuad.subMeshCount = faces;
        for (int k = 0; k < faces; k++)
            s_FaceQuad.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, k);
        s_FaceQuad.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.01f));
        return s_FaceQuad;
    }

    void Build()
    {
        m_Root = new GameObject($"{name.Replace("(Clone)", "")} Piezo");
        m_Block ??= new MaterialPropertyBlock();

        // The channel.
        var channel = new GameObject("Piezo1");
        channel.transform.SetParent(m_Root.transform, false);
        m_ChannelTransform = channel.transform;
        m_Channel = channel.AddComponent<SkinnedMeshRenderer>();
        m_Channel.sharedMesh = m_ChannelMesh;
        if (m_CutMaterial != null)
        {
            m_SolidCut = CutCopy("channel", 0, 2000);
            m_MembraneCut = CutCopy("membrane", 0, 2000);
            m_MembraneCut.SetFloat("_Textured", 1f);
            m_IonSolid = CutCopy("ions", 0, 2000);
            m_PlaneCopies.Remove(m_IonSolid); // its plane stays the default: nothing cut
        }
        else
            Debug.LogWarning($"[Piezo] {name}: no cut material (run Tunnel > Movie > Build Piezo Channel)");
        m_Channel.sharedMaterial = m_SolidCut != null ? m_SolidCut : m_ChannelMaterial;
        m_Channel.shadowCastingMode = ShadowCastingMode.Off;
        m_Channel.updateWhenOffscreen = false;
        if (m_ChannelMesh != null)
            m_Channel.localBounds = m_ChannelMesh.bounds;
        if (m_ChannelMesh == null)
            Debug.LogWarning($"[Piezo] {name}: no Piezo1 mesh (run Tunnel > Movie > Build Piezo Channel)");

        // The membrane: a solid bilayer, heads yellow, cut open to brown tails.
        var membrane = new GameObject("Membrane");
        membrane.transform.SetParent(m_Root.transform, false);
        m_Membrane = new Mesh { name = "Piezo membrane" };
        m_Membrane.MarkDynamic();
        membrane.AddComponent<MeshFilter>().sharedMesh = m_Membrane;
        var renderer = membrane.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = m_MembraneCut != null ? m_MembraneCut : m_ChannelMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        m_MembraneFlat = -1f;

        // The cut faces: each solid part (the membrane, then the channel's parts) marks where the plane lies inside
        // it, and its face is drawn there, in the plane, before the next part's turn.
        if (m_CutMaterial != null && m_ChannelMesh != null)
        {
            SplitIntoParts(m_ChannelMesh);
            renderer.sharedMaterials = new[] { m_MembraneCut, CutCopy("membrane mark", 1, k_CutQueue) };
            var marks = new GameObject("Piezo1 cut marks");
            marks.transform.SetParent(channel.transform, false);
            m_ChannelMarks = marks.AddComponent<SkinnedMeshRenderer>();
            m_ChannelMarks.sharedMesh = s_PartsMesh;
            var markMaterials = new Material[s_PartCount];
            for (int k = 0; k < s_PartCount; k++)
                markMaterials[k] = CutCopy($"part {k + 1} mark", 1, k_CutQueue + 2 * (k + 1));
            m_ChannelMarks.sharedMaterials = markMaterials;
            m_ChannelMarks.shadowCastingMode = ShadowCastingMode.Off;
            m_ChannelMarks.updateWhenOffscreen = false;
            m_ChannelMarks.localBounds = m_ChannelMesh.bounds;

            var faces = new GameObject("Cut faces");
            faces.transform.SetParent(m_Root.transform, false);
            m_Faces = faces.transform;
            faces.AddComponent<MeshFilter>().sharedMesh = FaceQuad(s_PartCount + 1);
            var faceMaterials = new Material[s_PartCount + 1];
            for (int k = 0; k < s_PartCount; k++)
            {
                var face = faceMaterials[k] = CutCopy($"part {k + 1} face", 2, k_CutQueue + 2 * (k + 1) + 1);
                face.SetColor("_FaceColor", s_PartColours[k] * k_FaceShade);
            }
            faceMaterials[s_PartCount] = CutCopy("cut cleared", 3, k_CutQueue + 2 * (s_PartCount + 1) + 1);

            var membraneFace = new GameObject("Membrane cut face");
            membraneFace.transform.SetParent(m_Root.transform, false);
            m_MembraneFace = new Mesh { name = "Piezo membrane cut face" };
            m_MembraneFace.MarkDynamic();
            m_MembraneFaceKey = Vector4.negativeInfinity;
            membraneFace.AddComponent<MeshFilter>().sharedMesh = m_MembraneFace;
            var membraneFaceRenderer = membraneFace.AddComponent<MeshRenderer>();
            var bilayer = CutCopy("membrane face", 2, k_CutQueue + 1);
            bilayer.SetColor("_FaceColor", new Color(0.62f, 0.5f, 0.3f)); // the lipid tails, if there is no texture
            bilayer.SetFloat("_Textured", 1f);
            bilayer.SetFloat("_OffsetFactor", 0f);
            bilayer.SetFloat("_OffsetUnits", 0f);
            membraneFaceRenderer.sharedMaterial = bilayer;
            membraneFaceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var faceRenderer = faces.AddComponent<MeshRenderer>();
            faceRenderer.sharedMaterials = faceMaterials;
            faceRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // The glass probe: a rod with a round tip, a bar from its top out through the front, and a flat handle there,
        // taken in a hand to move it right and left, in and out, and down into the membrane.
        m_ProbeObject = new GameObject("Glass probe");
        m_ProbeObject.transform.SetParent(m_Root.transform, false);
        m_ProbeObject.AddComponent<MeshFilter>().sharedMesh = ProbeMesh();
        var probeRenderer = m_ProbeObject.AddComponent<MeshRenderer>();
        probeRenderer.sharedMaterial = m_ProbeMaterial != null ? m_ProbeMaterial : m_ChannelMaterial;
        probeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        var handle = new GameObject("Handle");
        handle.transform.SetParent(m_ProbeObject.transform, false);
        handle.transform.localPosition = HandleCentre();
        var grip = handle.AddComponent<BoxCollider>();
        grip.size = k_HandleSize * 1.6f; // easier to take than it looks
        grip.excludeLayers = ~0;
        var rod = m_ProbeObject.AddComponent<CapsuleCollider>();
        rod.direction = 2;
        rod.radius = k_BarRadius * 3f;
        rod.height = k_BarLength;
        rod.center = new Vector3(0f, k_ProbeLength, k_BarLength * 0.5f);
        rod.excludeLayers = ~0;
        var body = m_ProbeObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var interactable = m_ProbeObject.AddComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(OnTaken);
        interactable.selectExited.AddListener(OnLetGo);

        // The recording, above the container, turned to whoever looks at it (flat on the wall above a box set into one).
        var scope = new GameObject($"{name.Replace("(Clone)", "")} Piezo recording");
        m_ScopeRoot = scope.transform;
        var back = new GameObject("Background");
        back.transform.SetParent(m_ScopeRoot, false);
        back.transform.localScale = new Vector3(0.34f, 0.15f, 1f);
        back.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
        m_ScopeBack = back.AddComponent<MeshRenderer>();
        m_ScopeBack.sharedMaterial = m_ScopeMaterial;
        m_ScopeBack.shadowCastingMode = ShadowCastingMode.Off;
        var trace = new GameObject("Trace");
        trace.transform.SetParent(m_ScopeRoot, false);
        trace.transform.localPosition = new Vector3(0f, 0f, -0.002f);
        m_Trace = trace.AddComponent<LineRenderer>();
        m_Trace.useWorldSpace = false;
        m_Trace.positionCount = m_TraceSamples.Length;
        m_Trace.widthMultiplier = 0.003f;
        m_Trace.sharedMaterial = m_TraceMaterial;
        m_Trace.shadowCastingMode = ShadowCastingMode.Off;
        m_Trace.numCapVertices = 2;
        m_ScopeText = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshPro>();
        m_ScopeText.transform.SetParent(m_ScopeRoot, false);
        m_ScopeText.rectTransform.sizeDelta = new Vector2(0.32f, 0.04f);
        m_ScopeText.transform.localPosition = new Vector3(0f, 0.052f, -0.003f);
        m_ScopeText.enableAutoSizing = true;
        m_ScopeText.fontSizeMin = 0.05f;
        m_ScopeText.fontSizeMax = 0.17f;
        m_ScopeText.alignment = TextAlignmentOptions.Center;
        m_ScopeText.color = Color.white;
        m_ScopeText.richText = true;
        m_ScopeText.textWrappingMode = TextWrappingModes.NoWrap;
        for (int i = 0; i < m_TraceSamples.Length; i++)
            m_TraceSamples[i] = 0f;
        Debug.Log($"[Piezo] {name}: shown at {Scale() * 1000f:0.00} mm per Å ({m_ChannelMesh?.vertexCount ?? 0} vertices in the channel)");
    }

    // The membrane, rebuilt when its shape or the probe's dent changes: outer and inner lipid heads,
    // and round its edge the bilayer cut open (heads yellow, tails brown); opaque, cut by the cut plane.
    void BuildMembrane(float flat, Vector3 tip, bool channel)
    {
        m_MembraneFlat = flat;
        m_MembraneProbe = tip;
        m_MembraneChannel = channel;
        if (!channel)
            flat = 1f; // without Piezo1 nothing curves it
        float hole = channel ? k_HoleRadius : 1f;
        float dent = Mathf.Clamp(Middle(tip.x, tip.z, channel ? flat : 1f) + k_Leaflet - tip.y, 0f, k_MaxDent);
        m_MembraneShapeFlat = flat;
        m_MembraneDent = dent;
        m_MembraneVersion++;
        var v = m_MembraneVertices;
        v.Clear();
        var normals = new List<Vector3>();
        var colours = new List<Color>();
        // Texture coordinates: the head sheets in tiles across the patch (no seam), tangents along its x so the heads'
        // normal map lies right; the rim and the hole's wall show the bilayer edge-on, a whole number of tiles round.
        var uvs = new List<Vector3>();
        var tangents = new List<Vector4>();
        var sheets = new List<int>();
        var edge = sheets;
        int ringVerts = k_Segments + 1;
        var head = new Color(0.95f, 0.78f, 0.35f);
        var tail = new Color(0.55f, 0.45f, 0.28f);
        for (int side = 0; side < 2; side++)
        {
            float off = side == 0 ? k_Leaflet : -k_Leaflet;
            int start = v.Count;
            for (int i = 0; i <= k_Rings; i++)
            {
                float r = Mathf.Lerp(hole, k_PatchRadius, Mathf.Pow(i / (float)k_Rings, 1.2f));
                for (int j = 0; j <= k_Segments; j++)
                {
                    float a = j * 2f * Mathf.PI / k_Segments;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    float y = Middle(x, z, flat) - DentAt(x, z, tip, dent) + off;
                    v.Add(new Vector3(x, y, z));
                    normals.Add(Vector3.up);
                    colours.Add(head);
                    uvs.Add(new Vector3(x / k_LipidTile, z / k_LipidTile, 0f));
                    tangents.Add(new Vector4(1f, 0f, 0f, side == 0 ? -1f : 1f));
                }
            }
            for (int i = 0; i < k_Rings; i++)
                for (int j = 0; j < k_Segments; j++)
                {
                    int a = start + i * ringVerts + j, b = a + 1, c = a + ringVerts, d = c + 1;
                    if (side == 0)
                        sheets.AddRange(new[] { a, b, c, b, d, c }); // facing out of the cell
                    else
                        sheets.AddRange(new[] { a, c, b, b, c, d }); // facing into it
                }
        }
        // Normals of the sheets from their shape.
        for (int side = 0; side < 2; side++)
            for (int i = 0; i <= k_Rings; i++)
                for (int j = 0; j <= k_Segments; j++)
                {
                    int k = side * (k_Rings + 1) * ringVerts + i * ringVerts + j;
                    var along = v[side * (k_Rings + 1) * ringVerts + Mathf.Min(i + 1, k_Rings) * ringVerts + j] - v[side * (k_Rings + 1) * ringVerts + Mathf.Max(i - 1, 0) * ringVerts + j];
                    var round = v[side * (k_Rings + 1) * ringVerts + i * ringVerts + (j + 1) % k_Segments] - v[side * (k_Rings + 1) * ringVerts + i * ringVerts + (j + k_Segments - 1) % k_Segments];
                    var n = Vector3.Cross(along, round).normalized;
                    if (n.y < 0f)
                        n = -n;
                    normals[k] = side == 0 ? n : -n;
                }
        // The cut edge: from the inner heads up to the outer heads, heads yellow and tails brown between.
        float[] heights = { -1f, -0.75f, -0.5f, 0.5f, 0.75f, 1f };
        Color[] bands = { head, head, tail, tail, head, head };
        int edgeStart = v.Count;
        float rimTiles = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * k_PatchRadius / k_LipidTile));
        for (int h = 0; h < heights.Length; h++)
            for (int j = 0; j <= k_Segments; j++)
            {
                float a = j * 2f * Mathf.PI / k_Segments;
                float x = Mathf.Cos(a) * k_PatchRadius, z = Mathf.Sin(a) * k_PatchRadius;
                v.Add(new Vector3(x, Middle(x, z, flat) - DentAt(x, z, tip, dent) + heights[h] * k_Leaflet, z));
                normals.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                colours.Add(bands[h]);
                uvs.Add(new Vector3(j / (float)k_Segments * rimTiles, (heights[h] + 1f) * 0.5f, 1f));
                tangents.Add(new Vector4(-Mathf.Sin(a), 0f, Mathf.Cos(a), 1f));
            }
        for (int h = 0; h < heights.Length - 1; h++)
            for (int j = 0; j < k_Segments; j++)
            {
                int a = edgeStart + h * ringVerts + j, b = a + 1, c = a + ringVerts, d = c + 1;
                edge.AddRange(new[] { a, c, b, b, c, d });
            }
        // The wall round the hole the channel sits in: it closes the bilayer, so the cut finds it solid.
        int innerStart = v.Count;
        float holeTiles = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * hole / k_LipidTile));
        for (int side = 0; side < 2; side++)
            for (int j = 0; j <= k_Segments; j++)
            {
                float a = j * 2f * Mathf.PI / k_Segments;
                v.Add(v[side * (k_Rings + 1) * ringVerts + j]);
                normals.Add(new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a)));
                colours.Add(tail);
                uvs.Add(new Vector3(j / (float)k_Segments * holeTiles, side == 0 ? 1f : 0f, 1f));
                tangents.Add(new Vector4(Mathf.Sin(a), 0f, -Mathf.Cos(a), 1f));
            }
        for (int j = 0; j < k_Segments; j++)
        {
            int top = innerStart + j, bottom = innerStart + ringVerts + j;
            edge.AddRange(new[] { top, bottom, top + 1, top + 1, bottom, bottom + 1 });
        }
        m_Membrane.Clear();
        m_Membrane.SetVertices(v);
        m_Membrane.SetNormals(normals);
        m_Membrane.SetColors(colours);
        m_Membrane.SetUVs(0, uvs);
        m_Membrane.SetTangents(tangents);
        m_Membrane.subMeshCount = 1;
        m_Membrane.SetTriangles(sheets, 0);
        m_Membrane.RecalculateBounds();
        ShowMembraneFace();
    }

    static Mesh s_ProbeMesh;

    // Where the handle's middle is from the probe's tip (Å, patch frame).
    static Vector3 HandleCentre() => new(0f, k_ProbeLength, k_BarLength);

    // A glass rod with a round tip, its tip at the origin and the rod up along y; from its top a bar forward (+z) to a
    // flat handle.
    static Mesh ProbeMesh()
    {
        if (s_ProbeMesh != null)
            return s_ProbeMesh;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colours = new List<Color>();
        var triangles = new List<int>();
        TunnelOrbitals.Stick(vertices, normals, colours, triangles, new Vector3(0f, k_ProbeRadius, 0f), new Vector3(0f, k_ProbeLength, 0f), k_ProbeRadius, Color.white);
        var (unit, faces) = TunnelOrbitals.Icosphere(2);
        int start = vertices.Count;
        foreach (var u in unit)
        {
            vertices.Add(u * k_ProbeRadius + new Vector3(0f, k_ProbeRadius, 0f));
            normals.Add(u);
            colours.Add(Color.white);
        }
        foreach (var f in faces)
            triangles.Add(start + f);
        // The bar, with a ball at the bend.
        TunnelOrbitals.Stick(vertices, normals, colours, triangles, new Vector3(0f, k_ProbeLength, 0f), HandleCentre(), k_BarRadius, Color.white);
        start = vertices.Count;
        foreach (var u in unit)
        {
            vertices.Add(u * k_BarRadius * 1.3f + new Vector3(0f, k_ProbeLength, 0f));
            normals.Add(u);
            colours.Add(Color.white);
        }
        foreach (var f in faces)
            triangles.Add(start + f);
        // The handle: a flat box.
        var centre = HandleCentre();
        var half = k_HandleSize * 0.5f;
        for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var n = Vector3.zero;
                n[axis] = sign;
                var a = Vector3.zero;
                a[(axis + 1) % 3] = 1f;
                var b = Vector3.Cross(n, a);
                int s0 = vertices.Count;
                foreach (var (i, j) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    var corner = n + a * i + b * j;
                    vertices.Add(centre + Vector3.Scale(corner, half));
                    normals.Add(n);
                    colours.Add(Color.white);
                }
                triangles.AddRange(new[] { s0, s0 + 2, s0 + 1, s0, s0 + 3, s0 + 2, s0, s0 + 1, s0 + 2, s0, s0 + 2, s0 + 3 }); // both sides
            }
        s_ProbeMesh = new Mesh { name = "Glass probe" };
        s_ProbeMesh.SetVertices(vertices);
        s_ProbeMesh.SetNormals(normals);
        s_ProbeMesh.SetColors(colours);
        s_ProbeMesh.SetTriangles(triangles, 0);
        s_ProbeMesh.RecalculateBounds();
        return s_ProbeMesh;
    }

    static Mesh s_QuadMesh;

    static Mesh QuadMesh()
    {
        if (s_QuadMesh != null)
            return s_QuadMesh;
        s_QuadMesh = new Mesh { name = "Piezo recording" };
        s_QuadMesh.SetVertices(new List<Vector3> { new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(-0.5f, 0.5f, 0f), new(0.5f, 0.5f, 0f) });
        s_QuadMesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        s_QuadMesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 }, 0); // both sides
        s_QuadMesh.RecalculateBounds();
        return s_QuadMesh;
    }

    static readonly Color k_Sodium = new(1f, 0.82f, 0.3f);
    static readonly Color k_Calcium = new(0.49f, 1f, 0.6f);

    void ShowIons()
    {
        if (s_IonMesh == null)
        {
            var (unit, faces) = TunnelOrbitals.Icosphere(1);
            s_IonMesh = new Mesh { name = "Ion" };
            s_IonMesh.SetVertices(unit);
            s_IonMesh.SetNormals(unit);
            var white = new List<Color>();
            foreach (var _ in unit)
                white.Add(Color.white);
            s_IonMesh.SetColors(white);
            s_IonMesh.SetTriangles(faces, 0);
            s_IonMesh.RecalculateBounds();
        }
        foreach (var ion in m_IonsLocal)
        {
            if (ion.go == null)
            {
                ion.go = new GameObject(ion.calcium ? "Ca2+" : "Na+");
                ion.go.transform.SetParent(m_Root.transform, false);
                ion.go.transform.localScale = Vector3.one * k_IonRadius;
                ion.go.AddComponent<MeshFilter>().sharedMesh = s_IonMesh;
                var r = ion.go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m_IonSolid != null ? m_IonSolid : m_ChannelMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                m_Block ??= new MaterialPropertyBlock();
                m_Block.Clear();
                m_Block.SetColor(k_Color, ion.calcium ? k_Calcium : k_Sodium);
                r.SetPropertyBlock(m_Block);
            }
            ion.go.transform.localPosition = ion.position;
        }
    }

    // Where the recording is: above the container's top, turned to the main camera here; on a box set into a wall,
    // flat on the wall just above the opening.
    Vector3 ScopeWorld()
    {
        var t = m_Container != null ? m_Container.transform : transform;
        if (inWall)
        {
            var normal = m_Container.frontNormal;
            float depth = Mathf.Abs(t.lossyScale[m_Container.frontFace / 2]) * 0.5f;
            return t.position + normal * (depth + 0.006f) + Vector3.up * (HalfExtents().y + 0.105f);
        }
        return t.position + t.up * (HalfExtents().y + 0.11f);
    }

    bool inWall => m_Container != null && m_Container.isSetInWall;

    /// <summary>For tests: whether the recording lies flat on the wall (its box is set into one).</summary>
    public bool scopeOnWall => m_ScopeRoot != null && inWall && Vector3.Dot(m_ScopeRoot.forward, -m_Container.frontNormal) > 0.99f;

    void ShowScope(float dt, Transform t)
    {
        if (m_ScopeRoot == null)
            return;
        var at = ScopeWorld();
        m_ScopeRoot.position = at;
        if (inWall)
            m_ScopeRoot.rotation = Quaternion.LookRotation(-m_Container.frontNormal, Vector3.up);
        else
        {
            var head = Camera.main != null ? Camera.main.transform.position : at - t.forward;
            var look = Vector3.ProjectOnPlane(at - head, Vector3.up);
            if (look.sqrMagnitude > 1e-6f)
                m_ScopeRoot.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
        // The current: sampled 30 times a second, the last 5 seconds drawn, newest on the right.
        if (dt > 0f)
        {
            m_TraceClock += dt;
            while (m_TraceClock >= 1f / 30f)
            {
                m_TraceClock -= 1f / 30f;
                m_TraceSamples[m_TraceAt] = filled ? open * (0.85f + 0.15f * Random.value) : 0f;
                m_TraceAt = (m_TraceAt + 1) % m_TraceSamples.Length;
            }
        }
        int n = m_TraceSamples.Length;
        for (int i = 0; i < n; i++)
        {
            float v = m_TraceSamples[(m_TraceAt + i) % n];
            m_Trace.SetPosition(i, new Vector3(-0.155f + 0.31f * i / (n - 1), -0.055f + v * 0.085f, 0f));
        }
        m_SignalFlash = Mathf.Max(0f, m_SignalFlash - Time.deltaTime * 1.5f);
        m_Block ??= new MaterialPropertyBlock();
        m_Block.Clear();
        m_Block.SetColor(k_BaseColor, Color.Lerp(new Color(0.05f, 0.08f, 0.12f, 1f), new Color(0.85f, 0.12f, 0.1f, 1f), m_SignalFlash));
        m_ScopeBack.SetPropertyBlock(m_Block);
        m_Block.Clear();
        m_Block.SetColor(k_BaseColor, present ? new Color(0.45f, 1f, 0.55f, 1f) : new Color(0.6f, 0.6f, 0.6f, 1f));
        m_Trace.SetPropertyBlock(m_Block);
        string text = !present ? "Current through Piezo1  <color=#AAA>(silenced: none)</color>"
            : $"Current through Piezo1   <color=#FF6B6B>nerve signals: {signals}</color>";
        if (m_ScopeText.text != text)
            m_ScopeText.text = text;
    }

    void PlaySound(ref AudioClip clip, System.Func<AudioClip> make, float volume, Vector3? where)
    {
        clip ??= make();
        if (m_Audio == null)
        {
            var go = new GameObject("Piezo Sound");
            go.transform.SetParent(transform, false);
            m_Audio = go.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0.6f;
            m_Audio.minDistance = 2f;
            m_Audio.maxDistance = 25f;
            m_Audio.rolloffMode = AudioRolloffMode.Logarithmic;
            m_Audio.dopplerLevel = 0f;
        }
        m_Audio.transform.position = where ?? transform.position;
        m_Audio.PlayOneShot(clip, volume);
    }

    static AudioClip s_TickSound, s_PopSound;

    // An ion coming in: a tiny crackle, as a patch-clamp rig's loudspeaker makes.
    static AudioClip MakeTickSound()
    {
        const int rate = 44100;
        int n = rate * 12 / 1000;
        var data = new float[n];
        var rng = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            data[i] = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 600f) * 0.8f;
        }
        var clip = AudioClip.Create("Piezo tick", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // A nerve signal: a sharp pop that drops in pitch, with a little noise, in 90 ms.
    static AudioClip MakePopSound()
    {
        const int rate = 44100;
        int n = rate * 90 / 1000;
        var data = new float[n];
        var rng = new System.Random(11);
        float phase = 0f, peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = Mathf.Lerp(1400f, 220f, Mathf.Clamp01(t / 0.05f));
            phase += 2f * Mathf.PI * f / rate;
            data[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 40f) + (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 300f) * 0.6f;
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        for (int i = 0; i < n; i++)
            data[i] = data[i] / peak * 0.95f;
        var clip = AudioClip.Create("Nerve signal", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    #endregion

    #region The probe, by hand

    IXRSelectInteractor m_ProbeHand;
    Vector3 m_ProbeOffset;
    float m_NextProbeSend;

    void OnTaken(SelectEnterEventArgs args)
    {
        m_ProbeHand = args.interactorObject;
        var attach = args.interactorObject.GetAttachTransform(args.interactableObject);
        m_ProbeOffset = probeTip - HandInPatch(attach);
        Debug.Log($"[Piezo] {name}: the glass probe taken by hand");
    }

    void OnLetGo(SelectExitEventArgs args)
    {
        if (m_ProbeHand != args.interactorObject)
            return;
        m_ProbeHand = null;
        MoveProbe(probeTip, true);
        Debug.Log($"[Piezo] {name}: the glass probe let go ({ionsIn} ions in, {signals} nerve signals so far)");
    }

    Vector3 HandInPatch(Transform attach)
    {
        var t = m_Container != null ? m_Container.transform : transform;
        return Quaternion.Inverse(PatchRotation()) * (attach.position - t.position) / Mathf.Max(Scale(), 1e-6f);
    }

    // While this headset holds the probe: it follows the hand (kept over the membrane, and no deeper than a dent can
    // go), and the host is told where it is.
    void Holding(Transform t, float scale)
    {
        if (m_ProbeHand == null || m_ProbeObject == null)
            return;
        if (!(m_ProbeHand is Component c) || c == null)
        {
            m_ProbeHand = null;
            return;
        }
        var attach = m_ProbeHand.GetAttachTransform(m_ProbeObject.GetComponent<XRSimpleInteractable>());
        if (attach == null)
            return;
        var wanted = HandInPatch(attach) + m_ProbeOffset;
        MoveProbe(wanted, false);
    }

    Vector3 ClampProbe(Vector3 tip)
    {
        // In and out only so far that the handle stays outside the front and the rod inside the container.
        tip.z = Mathf.Clamp(tip.z, k_ProbeBack, k_ProbeFront);
        var flat = new Vector2(tip.x, tip.z);
        if (flat.magnitude > k_PatchRadius - 20f)
            flat = flat.normalized * (k_PatchRadius - 20f);
        // Not into the channel's cap.
        if (flat.magnitude < k_CapRadius + 30f)
            flat = (flat.sqrMagnitude > 1f ? flat.normalized : new Vector2(1f, 0f)) * (k_CapRadius + 30f);
        float surface = Middle(flat.x, flat.y, shapeFlat) + k_Leaflet;
        float top = HalfExtents().y / Mathf.Max(Scale(), 1e-6f) - 10f;
        float y = Mathf.Clamp(tip.y, surface - k_MaxDent, Mathf.Max(surface, top - k_ProbeLength - k_HandleSize.y));
        return new Vector3(flat.x, y, flat.y);
    }

    void MoveProbe(Vector3 tip, bool letGo)
    {
        tip = ClampProbe(tip);
        if (IsSpawned && !IsServer)
        {
            if (!letGo)
            {
                if (m_ProbeObject != null)
                    m_ProbeObject.transform.localPosition = tip; // here at once
                if (Time.unscaledTime >= m_NextProbeSend)
                {
                    m_NextProbeSend = Time.unscaledTime + 0.05f;
                    ProbeMovingRpc(tip);
                }
            }
            else
                ProbeLetGoRpc();
            return;
        }
        ProbeMoved(tip, letGo);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
    void ProbeMovingRpc(Vector3 tip) => ProbeMoved(tip, false);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void ProbeLetGoRpc() => ProbeMoved(probeTip, true);

    // On the host (or here, not connected).
    void ProbeMoved(Vector3 tip, bool letGo)
    {
        SetProbe(ClampProbe(tip));
        m_ProbeHeld = !letGo;
        m_ProbeHeldUntil = letGo ? 0f : Time.unscaledTime + 0.5f;
    }

    /// <summary>For tests: puts the probe's tip at a place (Å, patch frame), as a hand holding it would (held for half a second).</summary>
    public void PutProbe(Vector3 tip) => ProbeMoved(tip, false);

    /// <summary>For tests: lets the probe go (it rises back to rest).</summary>
    public void LetGoProbe() => ProbeMoved(probeTip, true);

    /// <summary>The probe's place at rest (Å, patch frame).</summary>
    public static Vector3 probeRest => ProbeRestPlace();

    #endregion

    #region For the movie menu

    /// <summary>For the movie menu's status line: what the channel is doing.</summary>
    public string status
    {
        get
        {
            if (!present)
                return "Piezo1 silenced: stretching does nothing";
            string shape = flatness < 0.15f ? "curved" : flatness > 0.85f ? "flattened" : $"{flatness * 100f:0}% flattened";
            string pore = open > 0.05f ? $"pore <color=#7F7>{open * 100f:0}% open</color>" : "pore shut";
            return $"Piezo1 {shape}, {pore} · {ionsIn} ions in · <color=#F77>{signals} nerve signal{(signals == 1 ? "" : "s")}</color>";
        }
    }

    /// <summary>For the movie menu: a line on what to do.</summary>
    public string note => !present
        ? "The gene is silenced, as in the experiment that found it. Turn the check row on to put Piezo1 back."
        : !filled ? "Press ► (play, on the box's right) to put ions above the membrane, then press the probe down by its handle or slide Tension."
        : "Press the probe down into the membrane by its handle, or slide Tension: hold it and the current fades.";

    #endregion
}
