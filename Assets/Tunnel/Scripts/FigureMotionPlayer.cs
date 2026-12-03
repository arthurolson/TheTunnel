using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using XRMultiplayer;

/// <summary>
/// Lets the tunnel's figure perform a move once, such as the high jump or the standing broad jump from Eadweard
/// Muybridge's photographs (see <see cref="FigureMotion"/>): say "figure high jump" or press High jump in the TS Menu's
/// Figure moves list, and it runs up, jumps over a bar that appears in front of it, lands, turns and stands up again,
/// then goes back to its own standing and walking ("figure broad jump": it swings its arms, leaps forward, lands in a
/// crouch and stands up as it began). Everyone sees the same jump at the same time, whoever asked for it; it also works when not
/// connected. While it jumps the stick doesn't move it; picking it up stops the jump.
/// The move is laid over the figure's own animation: each frame, after the animator has posed it, the move swings
/// the thighs, shins, feet, arms, spine and head to the key pose's angles and places the body.
/// </summary>
public class FigureMotionPlayer : NetworkBehaviour
{
    [SerializeField]
    [Tooltip("The moves it can do (the first is the default for the menu button).")]
    FigureMotion[] m_Motions;

    [SerializeField]
    [Tooltip("The bar it jumps over: a child with the crossbar and two standards, hidden until a move with a bar plays.")]
    Transform m_Bar;

    TunnelFigure m_Figure;
    Animator m_Animator;
    Transform m_Body;
    Vector3 m_BodyLocalPosition;
    Quaternion m_BodyLocalRotation;
    AnimatorCullingMode m_Culling;

    // The move playing now (null: none), when it began, how much of its forward travel fits (walls), and where the
    // figure stood when it began (the move is laid out from there, the same on every headset).
    FigureMotion m_Playing;
    float m_Elapsed;
    float m_Reach = 1f;
    Pose m_Start;
    float m_StartHeight;
    bool m_Measured;
    readonly FigureMotion.Key m_Pose = new();

    // After the move, on a headset that doesn't drive the figure: the body stays where it landed until the network
    // brings the figure itself there.
    bool m_Holding;
    Pose m_Landing;
    float m_HoldUntil;

    // The figure's own standing pose, measured as the move starts: how high each foot and its toes sit above the
    // ground, and how far the foot slopes down from ankle to toes.
    float m_FootRest, m_ToesRest, m_FootSlope;

    Transform m_Hips, m_Spine, m_Chest, m_UpperChest, m_Neck, m_Head;
    Transform m_ThighL, m_ShinL, m_FootL, m_ToesL, m_ThighR, m_ShinR, m_FootR, m_ToesR;
    Transform m_ArmL, m_ForearmL, m_HandL, m_ArmR, m_ForearmR, m_HandR;

    static readonly List<FigureMotionPlayer> s_All = new();

    /// <summary>Every figure that can perform moves.</summary>
    public static IReadOnlyList<FigureMotionPlayer> all => s_All;

    /// <summary>Whether a move is playing (the stick waits until it's over).</summary>
    public bool playing => m_Playing != null;

    /// <summary>The move playing now, or null.</summary>
    public FigureMotion current => m_Playing;

    /// <summary>Seconds into the move playing now.</summary>
    public float elapsed => m_Elapsed;

    /// <summary>The moves it knows.</summary>
    public IReadOnlyList<FigureMotion> motions => m_Motions;

    /// <summary>Set by FigureBuilder.</summary>
    public void Configure(FigureMotion[] motions, Transform bar)
    {
        m_Motions = motions;
        m_Bar = bar;
    }

    void Awake()
    {
        m_Figure = GetComponent<TunnelFigure>();
        m_Animator = GetComponentInChildren<Animator>(true);
        if (m_Animator != null)
        {
            m_Body = m_Animator.transform;
            m_BodyLocalPosition = m_Body.localPosition;
            m_BodyLocalRotation = m_Body.localRotation;
            if (m_Animator.isHuman)
            {
                Transform B(HumanBodyBones b) => m_Animator.GetBoneTransform(b);
                m_Hips = B(HumanBodyBones.Hips);
                m_Spine = B(HumanBodyBones.Spine);
                m_Chest = B(HumanBodyBones.Chest);
                m_UpperChest = B(HumanBodyBones.UpperChest);
                m_Neck = B(HumanBodyBones.Neck);
                m_Head = B(HumanBodyBones.Head);
                m_ThighL = B(HumanBodyBones.LeftUpperLeg);
                m_ShinL = B(HumanBodyBones.LeftLowerLeg);
                m_FootL = B(HumanBodyBones.LeftFoot);
                m_ToesL = B(HumanBodyBones.LeftToes);
                m_ThighR = B(HumanBodyBones.RightUpperLeg);
                m_ShinR = B(HumanBodyBones.RightLowerLeg);
                m_FootR = B(HumanBodyBones.RightFoot);
                m_ToesR = B(HumanBodyBones.RightToes);
                m_ArmL = B(HumanBodyBones.LeftUpperArm);
                m_ForearmL = B(HumanBodyBones.LeftLowerArm);
                m_HandL = B(HumanBodyBones.LeftHand);
                m_ArmR = B(HumanBodyBones.RightUpperArm);
                m_ForearmR = B(HumanBodyBones.RightLowerArm);
                m_HandR = B(HumanBodyBones.RightHand);
            }
        }
        if (m_Bar != null)
            m_Bar.gameObject.SetActive(false);
    }

    void OnEnable() => s_All.Add(this);

    void OnDisable()
    {
        s_All.Remove(this);
        Stop("it went away");
    }

    /// <summary>The move with this name or phrase ("highjump", "high jump"), or null.</summary>
    public FigureMotion Find(string motion)
    {
        if (m_Motions == null)
            return null;
        string wanted = Simplify(motion);
        foreach (var m in m_Motions)
        {
            if (m == null)
                continue;
            if (Simplify(m.motionName) == wanted)
                return m;
            foreach (var phrase in m.phrases)
                if (Simplify(phrase) == wanted)
                    return m;
        }
        return null;
    }

    static string Simplify(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "").Replace("-", "").ToLowerInvariant();

    /// <summary>
    /// The figure a player's words or button press mean: the one they drive, else the one nearest their head.
    /// </summary>
    public static FigureMotionPlayer Chosen()
    {
        var driven = TunnelFigure.driven;
        if (driven != null && driven.TryGetComponent(out FigureMotionPlayer player) && player.isActiveAndEnabled)
            return player;
        var head = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        FigureMotionPlayer nearest = null;
        float best = float.MaxValue;
        foreach (var p in s_All)
        {
            float d = (p.transform.position - head).sqrMagnitude;
            if (d < best)
            {
                best = d;
                nearest = p;
            }
        }
        return nearest;
    }

    /// <summary>
    /// Starts a move on the chosen figure (see <see cref="Chosen"/>), for everyone. Returns what happened, for the
    /// player's notice and the log.
    /// </summary>
    public static string PlayOnChosen(string motion, string why)
    {
        var player = Chosen();
        if (player == null)
        {
            Debug.Log($"[Figure] {why}: no figure in the tunnel to do \"{motion}\"");
            return "No figure: press New figure on the TS Menu first";
        }
        return player.Request(motion, why);
    }

    /// <summary>Asks for a move on this figure: the host starts it for everyone (here only, when not connected).</summary>
    public string Request(string motion, string why)
    {
        var m = Find(motion);
        if (m == null)
        {
            Debug.LogWarning($"[Figure] {name} doesn't know the move \"{motion}\"");
            return $"The figure doesn't know \"{motion}\"";
        }
        Debug.Log($"[Figure] {why}: {name} asked to do {m.motionName} ({(IsSpawned ? "for everyone" : "not connected, here only")})");
        if (playing)
            return $"The figure is already doing its {m_Playing.phrases[0]}";
        if (IsSpawned)
            RequestRpc(System.Array.IndexOf(m_Motions, m));
        else
            Begin(m, ReachFor(m), 0f);
        return $"Figure: {m.phrases[0]}";
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void RequestRpc(int motion, RpcParams rpcParams = default)
    {
        if (motion < 0 || m_Motions == null || motion >= m_Motions.Length || m_Motions[motion] == null)
            return;
        if (playing)
        {
            Debug.Log($"[Figure] {name} is already doing {m_Playing.motionName}; asked again by player {rpcParams.Receive.SenderClientId}");
            return;
        }
        PlayRpc(motion, ReachFor(m_Motions[motion]), NetworkManager.ServerTime.Time);
    }

    [Rpc(SendTo.ClientsAndHost)]
    void PlayRpc(int motion, float reach, double sentAt)
    {
        if (motion < 0 || m_Motions == null || motion >= m_Motions.Length || m_Motions[motion] == null)
            return;
        // Started a moment ago on the host: catch up, so everyone is at the same point of the move.
        float late = Mathf.Clamp((float)(NetworkManager.ServerTime.Time - sentAt), 0f, 0.5f);
        Begin(m_Motions[motion], reach, late);
    }

    // How much of the move's forward travel fits before a wall (1: all of it), so it doesn't jump into one.
    float ReachFor(FigureMotion m)
    {
        float travel = 0f;
        foreach (var key in m.keys)
            travel = Mathf.Max(travel, key.forward);
        if (travel <= 0f || m_Figure == null)
            return 1f;
        float h = m_Figure.height;
        var direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        var wanted = direction * (travel * h);
        var reached = m_Figure.Reach(transform.position, wanted);
        float reach = Mathf.Clamp01(Vector3.Dot(reached - transform.position, direction) / wanted.magnitude);
        if (reach < 0.999f)
            Debug.Log($"[Figure] {name}: a wall {reach * travel * h:F2} m ahead, so it jumps {reach * 100f:F0}% as far");
        return reach;
    }

    void Begin(FigureMotion m, float reach, float late)
    {
        if (m_Body == null || m_Hips == null || m.keys.Count == 0)
        {
            Debug.LogWarning($"[Figure] {name} can't do {m.motionName}: {(m_Hips == null ? "its body isn't a humanoid" : "the move has no key poses")}");
            return;
        }
        if (m_Playing != null || m_Holding)
            Restore();
        m_Playing = m;
        m_Elapsed = late;
        m_Reach = reach;
        m_Start = new Pose(transform.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, Vector3.up));
        m_StartHeight = m_Figure != null ? m_Figure.height : 1f;
        m_Measured = false;
        // Animate even when nobody looks, so the move starts every frame from the animator's pose.
        m_Culling = m_Animator.cullingMode;
        m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        ShowBar(m);
        Debug.Log($"[Figure] {name} starts {m.motionName}: {m.duration:F2} s, {m.keys.Count} key poses, bar {m.barHeight * m_StartHeight:F2} m high");
    }

    /// <summary>Stops the move at once and puts the figure back to its own pose where it stands.</summary>
    public void Stop(string why)
    {
        if (m_Playing == null && !m_Holding)
            return;
        Debug.Log($"[Figure] {name} stops {(m_Playing != null ? m_Playing.motionName : "landing")}: {why}");
        Restore();
    }

    void Restore()
    {
        if (m_Playing != null && m_Animator != null)
            m_Animator.cullingMode = m_Culling;
        m_Playing = null;
        m_Holding = false;
        if (m_Body != null)
            m_Body.SetLocalPositionAndRotation(m_BodyLocalPosition, m_BodyLocalRotation);
        if (m_Bar != null)
            m_Bar.gameObject.SetActive(false);
    }

    // The bar, sized and placed from the move: two standards and a crossbar, across the figure's path.
    void ShowBar(FigureMotion m)
    {
        if (m_Bar == null)
            return;
        bool show = m.barHeight > 0f;
        m_Bar.gameObject.SetActive(show);
        if (!show)
            return;
        float h = m_StartHeight;
        float barTop = m.barHeight * h, half = m.barWidth * h * 0.5f, thick = 0.012f * h;
        float standard = barTop + 0.08f * h;
        m_Bar.localScale = Vector3.one; // its parts are sized in meters, through the figure's own scale
        foreach (Transform part in m_Bar)
        {
            // Cylinders are 2 high and 1 across at scale 1.
            switch (part.name)
            {
                case "Left Standard":
                case "Right Standard":
                    float x = part.name.StartsWith("Left") ? -half : half;
                    SetPart(part, new Vector3(x, standard * 0.5f, 0f), Quaternion.identity, new Vector3(thick * 1.5f, standard * 0.5f, thick * 1.5f));
                    break;
                case "Crossbar":
                    SetPart(part, new Vector3(0f, barTop, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(thick, half, thick));
                    break;
                case "Left Foot":
                case "Right Foot":
                    float fx = part.name.StartsWith("Left") ? -half : half;
                    SetPart(part, new Vector3(fx, 0.005f * h, 0f), Quaternion.identity, new Vector3(0.12f * h, 0.005f * h, 0.12f * h));
                    break;
            }
        }
        PlaceBar();
    }

    // A part's pose and size in meters, whatever the figure's scale (the bar is its child).
    void SetPart(Transform part, Vector3 meters, Quaternion rotation, Vector3 size)
    {
        float s = Mathf.Max(1e-5f, transform.lossyScale.y);
        part.SetLocalPositionAndRotation(meters / s, rotation);
        part.localScale = size / s;
    }

    // The bar stays where the move began, across the path, even if the figure (or the network) moves it.
    void PlaceBar()
    {
        if (m_Bar == null || !m_Bar.gameObject.activeSelf || m_Playing == null)
            return;
        var ahead = m_Start.rotation * Vector3.forward * (m_Playing.barForward * m_StartHeight * m_Reach);
        m_Bar.SetPositionAndRotation(m_Start.position + ahead, m_Start.rotation);
    }

    void LateUpdate()
    {
        if (m_Holding)
        {
            Hold();
            return;
        }
        if (m_Playing == null)
            return;
        if (m_Figure != null && m_Figure.held)
        {
            Stop("picked up");
            return;
        }
        m_Elapsed += Time.deltaTime;
        var m = m_Playing;
        if (m_Elapsed >= m.duration)
        {
            Finish();
            return;
        }
        if (!m_Measured)
        {
            MeasureRest();
            m_Measured = true;
        }
        m.Sample(m_Elapsed, m_Pose);
        Apply(m_Pose, m.Weight(m_Elapsed));
        PlaceBar();
    }

    // The end of the move: whoever drives the figure moves it to where it landed, facing the way it ended up; the
    // others keep the body there until the network brings the figure.
    void Finish()
    {
        var landing = Frame(m_Playing.keys[^1]);
        string motion = m_Playing.motionName;
        if (m_Bar != null)
            m_Bar.gameObject.SetActive(false);
        m_Animator.cullingMode = m_Culling;
        m_Playing = null;
        bool drives = m_Figure == null || m_Figure.drivenHere;
        if (drives)
        {
            transform.SetPositionAndRotation(landing.position, landing.rotation);
            m_Body.SetLocalPositionAndRotation(m_BodyLocalPosition, m_BodyLocalRotation);
            Debug.Log($"[Figure] {name} finished {motion} at {landing.position:F2}");
        }
        else
        {
            m_Holding = true;
            m_Landing = landing;
            m_HoldUntil = Time.time + 2f;
            Hold();
            Debug.Log($"[Figure] {name} finished {motion}; waiting for the driver's headset to move it to {landing.position:F2}");
        }
    }

    void Hold()
    {
        float h = m_Figure != null ? m_Figure.height : 1f;
        bool arrived = Vector3.Distance(transform.position, m_Landing.position) < 0.01f * h &&
            Quaternion.Angle(transform.rotation, m_Landing.rotation) < 2f;
        if (arrived || Time.time > m_HoldUntil || (m_Figure != null && m_Figure.held))
        {
            m_Holding = false;
            m_Body.SetLocalPositionAndRotation(m_BodyLocalPosition, m_BodyLocalRotation);
            return;
        }
        m_Body.SetPositionAndRotation(m_Landing.position + m_Landing.rotation * Vector3.Scale(transform.lossyScale, m_BodyLocalPosition),
            m_Landing.rotation * m_BodyLocalRotation);
    }

    // Where the figure's feet and facing are at a key pose: forward from the start, turned.
    Pose Frame(FigureMotion.Key key)
    {
        var position = m_Start.position + m_Start.rotation * Vector3.forward * (key.forward * m_StartHeight * m_Reach);
        return new Pose(position, m_Start.rotation * Quaternion.Euler(0f, key.turn, 0f));
    }

    // The figure's standing pose as the animator gives it (the move hasn't touched this frame yet).
    void MeasureRest()
    {
        float ground = m_Start.position.y;
        m_FootRest = (Height(m_FootL, ground) + Height(m_FootR, ground)) * 0.5f;
        m_ToesRest = (Height(m_ToesL, ground) + Height(m_ToesR, ground)) * 0.5f;
        m_FootSlope = 0f;
        if (m_FootL != null && m_ToesL != null)
        {
            var d = m_ToesL.position - m_FootL.position;
            m_FootSlope = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }
    }

    static float Height(Transform t, float ground) => t != null ? t.position.y - ground : 0f;

    // Lays one pose over the animator's: the body placed and turned, then each joint swung to its angle, then the
    // body raised or lowered so the lower foot is on the ground (or the hips at their height, in the air).
    void Apply(FigureMotion.Key k, float w)
    {
        var frame = Frame(k);
        float s = transform.lossyScale.y;
        m_Body.SetPositionAndRotation(frame.position + frame.rotation * (m_BodyLocalPosition * s), frame.rotation * m_BodyLocalRotation);

        var turned = frame.rotation;
        var up = Vector3.up;

        // Pelvis: lean forward, roll to the right.
        var pelvisLocal = Quaternion.AngleAxis(k.lean, Vector3.right) * Quaternion.AngleAxis(-k.roll, Vector3.forward);
        var pelvis = turned * pelvisLocal;
        Rotate(m_Hips, turned * pelvisLocal * Quaternion.Inverse(turned), w);

        // Spine: twist, side bend and forward bend shared between the spine bones.
        var spineLocal = Quaternion.AngleAxis(k.spineTwist, Vector3.up) * Quaternion.AngleAxis(-k.spineSide, Vector3.forward) *
            Quaternion.AngleAxis(k.spineBend, Vector3.right);
        int count = (m_Spine != null ? 1 : 0) + (m_Chest != null ? 1 : 0) + (m_UpperChest != null ? 1 : 0);
        if (count > 0)
        {
            var share = Quaternion.Slerp(Quaternion.identity, spineLocal, 1f / count);
            var shareWorld = pelvis * share * Quaternion.Inverse(pelvis);
            Rotate(m_Spine, shareWorld, w);
            Rotate(m_Chest, shareWorld, w);
            Rotate(m_UpperChest, shareWorld, w);
        }
        var chest = pelvis * spineLocal;

        // Neck and head: a nod, half each.
        var nod = Quaternion.AngleAxis(k.neck * 0.5f, Vector3.right);
        var nodWorld = chest * nod * Quaternion.Inverse(chest);
        Rotate(m_Neck, nodWorld, w);
        Rotate(m_Head, nodWorld, w);

        // Legs from the pelvis, arms from the chest.
        Leg(pelvis, -1f, k.hipFlexL, k.hipOutL, k.kneeL, k.ankleL, m_ThighL, m_ShinL, m_FootL, m_ToesL, w);
        Leg(pelvis, 1f, k.hipFlexR, k.hipOutR, k.kneeR, k.ankleR, m_ThighR, m_ShinR, m_FootR, m_ToesR, w);
        Arm(chest, -1f, k.shoulderFlexL, k.shoulderOutL, k.elbowL, m_ArmL, m_ForearmL, m_HandL, w);
        Arm(chest, 1f, k.shoulderFlexR, k.shoulderOutR, k.elbowR, m_ArmR, m_ForearmR, m_HandR, w);

        // Up or down: the lower foot on the ground, or the hips at the key's height in the air.
        float ground = m_Start.position.y;
        float lowest = Mathf.Min(Mathf.Min(Height(m_FootL, ground), Height(m_FootR, ground)) - m_FootRest,
            Mathf.Min(Height(m_ToesL, ground), Height(m_ToesR, ground)) - m_ToesRest);
        float onGround = -lowest;
        float inAir = k.hips * m_StartHeight - Height(m_Hips, ground);
        float lift = Mathf.Lerp(onGround, inAir, Mathf.Clamp01(k.airborne));
        m_Body.position += up * lift;
    }

    // A thigh, shin and foot: the thigh's direction from flex and out, the knee bending about the thigh's hinge, the
    // foot at right angles to the shin less the toes' point.
    void Leg(Quaternion pelvis, float side, float flex, float outward, float knee, float ankle,
        Transform thigh, Transform shin, Transform foot, Transform toes, float w)
    {
        if (thigh == null || shin == null || foot == null)
            return;
        var swing = Quaternion.AngleAxis(side * outward, Vector3.forward);
        var thighDir = pelvis * (swing * Quaternion.AngleAxis(-flex, Vector3.right) * Vector3.down);
        var hinge = pelvis * (swing * Vector3.right);
        Aim(thigh, shin, thighDir, w);
        var shinDir = Quaternion.AngleAxis(knee, hinge) * thighDir;
        Aim(shin, foot, shinDir, w);
        if (toes != null)
        {
            var footDir = Quaternion.AngleAxis(ankle - 90f + m_FootSlope, hinge) * shinDir;
            Aim(foot, toes, footDir, w);
        }
    }

    // An upper arm and forearm: the arm's direction from flex and out, the elbow bending forward about its hinge.
    void Arm(Quaternion chest, float side, float flex, float outward, float elbow, Transform arm, Transform forearm, Transform hand, float w)
    {
        if (arm == null || forearm == null || hand == null)
            return;
        var swing = Quaternion.AngleAxis(side * outward, Vector3.forward);
        var armDir = chest * (swing * Quaternion.AngleAxis(-flex, Vector3.right) * Vector3.down);
        var hinge = chest * (swing * Vector3.right);
        Aim(arm, forearm, armDir, w);
        var forearmDir = Quaternion.AngleAxis(-elbow, hinge) * armDir;
        Aim(forearm, hand, forearmDir, w);
    }

    // Turns a bone (the least turn) so its child lies the given way from it, by the move's weight.
    static void Aim(Transform bone, Transform child, Vector3 direction, float w)
    {
        var now = child.position - bone.position;
        if (now.sqrMagnitude < 1e-12f || direction.sqrMagnitude < 1e-12f)
            return;
        var turn = Quaternion.FromToRotation(now, direction);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, w) * bone.rotation;
    }

    static void Rotate(Transform bone, Quaternion worldTurn, float w)
    {
        if (bone != null)
            bone.rotation = Quaternion.Slerp(Quaternion.identity, worldTurn, w) * bone.rotation;
    }
}
