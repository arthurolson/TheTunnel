using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityLabs.SmartUX.Network;

namespace UnityEngine.XR.Templates.MRTTabletopAssets
{
    /// <summary>
    /// A framed panel (the browser, 16:9, or the Viewer, shaped like what it shows) that is moved by its frame,
    /// resized from its corners and, when released, snapped onto the nearest Tunnel Segment wall (and then follows
    /// that tunnel when it moves). Unsnapped (its Unsnap button, <see cref="SetFree"/>) it comes off the wall and stays
    /// wherever it is let go, until snapped back. Corner markers only appear while a hand or controller is near that
    /// corner. The panel always stays upright. The bar above it and the keyboard below it can be moved by their handles (see
    /// <see cref="PanelAttachment"/>); they then keep that spot relative to the panel.
    /// Size, shape, wall attachment and where the bar and keyboard were moved are replicated; the pose is synced while
    /// someone holds it (ClaimableNetworkTransform).
    /// </summary>
    public class BrowserPanel : NetworkBehaviour
    {
        const float k_WidthSendThreshold = 0.002f;
        const float k_MinAspect = 0.25f;
        const float k_MaxAspect = 5f;

        [SerializeField]
        XRGrabInteractable m_Grab;

        [SerializeField]
        ClaimableNetworkBehaviour m_Claimable;

        [SerializeField]
        [Tooltip("World-space canvas behind the content, authored at a fixed pixel width; its height follows the shape.")]
        RectTransform m_Screen;

        [SerializeField]
        [Tooltip("Optional quad (1 x 1 m) showing the content, scaled to the screen.")]
        Transform m_ScreenQuad;

        [SerializeField]
        Transform m_FrameTop;

        [SerializeField]
        Transform m_FrameBottom;

        [SerializeField]
        Transform m_FrameLeft;

        [SerializeField]
        Transform m_FrameRight;

        [SerializeField]
        [Tooltip("Corner markers in order: top-left, top-right, bottom-left, bottom-right.")]
        XRSimpleInteractable[] m_Corners = new XRSimpleInteractable[4];

        [Header("Address bar and keyboard (constant size, follow the panel's edges)")]
        [SerializeField]
        Transform m_AddressBar;

        [SerializeField]
        [Tooltip("Gap between the top of the frame and the centre of the address bar (meters).")]
        float m_AddressBarGap = 0.04f;

        [SerializeField]
        Transform m_Keyboard;

        [SerializeField]
        [Tooltip("Drop from the bottom of the frame to the centre of the keyboard (meters).")]
        float m_KeyboardDrop = 0.13f;

        [SerializeField]
        [Tooltip("How far the keyboard sits out in front of the screen, towards the viewer (meters).")]
        float m_KeyboardForward = 0.12f;

        [SerializeField]
        [Tooltip("Keyboard tilt, top edge leaning away from the viewer like a desk keyboard (degrees).")]
        float m_KeyboardTilt = 40f;

        [SerializeField]
        [Tooltip("Optional bar under the frame (the Viewer's video controls); while shown, the keyboard sits lower.")]
        Transform m_Controls;

        [SerializeField]
        [Tooltip("Drop from the bottom of the frame to the centre of the controls (meters).")]
        float m_ControlsDrop = 0.06f;

        [SerializeField]
        [Tooltip("How much lower the keyboard sits while the controls are shown (meters).")]
        float m_ControlsSpace = 0.1f;

        [Header("Size (meters)")]
        [SerializeField]
        float m_Width = 1.2f;

        [SerializeField]
        float m_MinWidth = 0.3f;

        [SerializeField]
        float m_MaxWidth = 3.0f;

        [SerializeField]
        float m_MaxHeight = 2.2f;

        [SerializeField]
        [Tooltip("Width over height of the screen. The browser stays 16:9; the Viewer takes its content's shape.")]
        float m_Aspect = 16f / 9f;

        [SerializeField]
        float m_FrameThickness = 0.025f;

        [SerializeField]
        float m_FrameDepth = 0.015f;

        [Header("Behaviour")]
        [SerializeField]
        [Tooltip("A corner marker appears when a hand or controller comes this close to it (meters).")]
        float m_CornerRevealDistance = 0.15f;

        [SerializeField]
        [Tooltip("A corner marker also appears when a laser's end point lands this close to it (meters).")]
        float m_CornerRayRevealDistance = 0.12f;

        [SerializeField]
        [Tooltip("Gap left between the panel and the wall it snaps to (meters).")]
        float m_WallOffset = 0.012f;

        [SerializeField]
        [Tooltip("Walls farther than this from the released panel are ignored (meters).")]
        float m_MaxSnapDistance = 10f;

        [SerializeField]
        float m_SnapDuration = 0.2f;

        [SerializeField]
        [Tooltip("When unsnapped, the panel first comes this far off its wall, towards the viewer (meters).")]
        float m_UnsnapDistance = 0.3f;

        // Width < 0 means "not set yet"; the server fills in the authored width on spawn.
        readonly NetworkVariable<float> m_NetWidth = new(-1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<float> m_NetAspect = new(-1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // How far the bar and the keyboard were moved from their usual spots (panel space).
        readonly NetworkVariable<Vector3> m_NetBarOffset = new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<Vector3> m_NetKeyboardOffset = new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<NetworkObjectReference> m_NetTunnel = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // xyz = position in the tunnel's local frame, w = yaw in the tunnel's local frame (degrees).
        readonly NetworkVariable<Vector4> m_NetLocalPose = new(Vector4.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<bool> m_NetAttached = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // Unsnapped: stays where it is let go instead of snapping to a wall.
        readonly NetworkVariable<bool> m_NetFree = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        TunnelSegmentGeometry m_AttachedTunnel;
        bool m_Free;
        Vector3 m_AttachedLocalPosition;
        float m_AttachedLocalYaw;

        bool m_Moving;
        bool m_Snapping;
        float m_LastSentWidth = -1f;

        // corner drag state
        int m_DragCorner = -1;
        IXRSelectInteractor m_DragInteractor;
        Vector3 m_DragOppositeCorner;
        Vector3 m_DragRight;
        Vector3 m_DragUp;

        readonly List<XRBaseInteractor> m_Interactors = new();
        float m_NextInteractorRefresh;
        readonly bool[] m_CornerVisible = new bool[4];

        PanelAttachment m_BarAttachment;
        PanelAttachment m_KeyboardAttachment;

        float height => m_Width / m_Aspect;

        /// <summary>Width over height of the screen.</summary>
        public float aspect => m_Aspect;

        /// <summary>The screen's width (meters).</summary>
        public float width => m_Width;

        bool m_PresetFree;

        /// <summary>
        /// Sets up a panel before it appears (a saved state being put back): its screen's width and shape, and whether
        /// it stands free (unsnapped) or hangs on the nearest wall where it is put.
        /// </summary>
        public void Preset(float width, float aspect, bool free)
        {
            if (aspect > 0f)
                m_Aspect = Mathf.Clamp(aspect, k_MinAspect, k_MaxAspect);
            if (width > 0f)
                m_Width = ClampWidth(width);
            m_Free = free;
            m_PresetFree = free;
        }

        /// <summary>Unsnapped from the tunnel: the panel stays where it is let go (see <see cref="SetFree"/>).</summary>
        public bool isFree => m_Free;

        /// <summary>Whether the panel hangs on a tunnel wall (snapped to it), as everyone sees it.</summary>
        public bool isOnWall => IsSpawned ? m_NetAttached.Value : m_AttachedTunnel != null;

        /// <summary>Called when the panel is unsnapped or snapped back, by anyone.</summary>
        public event System.Action freeChanged;

        static int s_PanelCount;

        void Awake()
        {
            if (m_AddressBar != null)
                m_BarAttachment = m_AddressBar.GetComponent<PanelAttachment>();
            if (m_Keyboard != null)
                m_KeyboardAttachment = m_Keyboard.GetComponent<PanelAttachment>();

            // Page scripts call back into Unity by object name, so every panel's browser view needs its own.
            if (m_Screen != null)
            {
                var view = m_Screen.Find("BrowserPanel_WebView");
                if (view != null)
                    view.name = $"BrowserPanel_WebView_{++s_PanelCount}";
            }

            ApplyLayout();
            for (int i = 0; i < m_Corners.Length; i++)
                SetCornerVisible(i, false);

            if (m_Grab != null)
            {
                m_Grab.firstSelectEntered.AddListener(OnGrabStarted);
                m_Grab.lastSelectExited.AddListener(OnGrabEnded);
            }

            for (int i = 0; i < m_Corners.Length; i++)
            {
                if (m_Corners[i] == null)
                    continue;
                int corner = i;
                m_Corners[i].selectEntered.AddListener(args => OnCornerSelected(corner, args));
                m_Corners[i].selectExited.AddListener(args => OnCornerReleased(corner, args));
            }
        }

        ///<inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            m_NetWidth.OnValueChanged += OnNetWidthChanged;
            m_NetAspect.OnValueChanged += OnNetAspectChanged;
            m_NetBarOffset.OnValueChanged += OnNetOffsetChanged;
            m_NetKeyboardOffset.OnValueChanged += OnNetOffsetChanged;
            m_NetAttached.OnValueChanged += OnNetAttachmentChanged;
            m_NetLocalPose.OnValueChanged += OnNetLocalPoseChanged;
            m_NetFree.OnValueChanged += OnNetFreeChanged;

            if (IsServer && m_NetWidth.Value < 0f)
                m_NetWidth.Value = m_Width;
            if (IsServer && m_NetAspect.Value < 0f)
                m_NetAspect.Value = m_Aspect;
            if (IsServer && m_PresetFree)
                m_NetFree.Value = true;

            ApplyNetSize();
            ApplyNetOffsets();
            ApplyFree(m_NetFree.Value);

            // A replicated attachment wins; otherwise the server publishes the one adopted from the scene layout.
            if (m_NetAttached.Value)
                ReadAttachmentFromNetwork();
            else if (IsServer && m_AttachedTunnel != null)
                StartCoroutine(PublishAttachmentWhenTunnelSpawned());
        }

        IEnumerator PublishAttachmentWhenTunnelSpawned()
        {
            var tunnelObject = m_AttachedTunnel.GetComponentInParent<NetworkObject>();
            while (tunnelObject != null && !tunnelObject.IsSpawned)
                yield return null;
            if (m_AttachedTunnel != null && !m_NetAttached.Value)
                Attach(m_AttachedTunnel, m_AttachedLocalPosition, m_AttachedLocalYaw);
        }

        ///<inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            m_NetWidth.OnValueChanged -= OnNetWidthChanged;
            m_NetAspect.OnValueChanged -= OnNetAspectChanged;
            m_NetBarOffset.OnValueChanged -= OnNetOffsetChanged;
            m_NetKeyboardOffset.OnValueChanged -= OnNetOffsetChanged;
            m_NetAttached.OnValueChanged -= OnNetAttachmentChanged;
            m_NetLocalPose.OnValueChanged -= OnNetLocalPoseChanged;
            m_NetFree.OnValueChanged -= OnNetFreeChanged;
        }

        ///<inheritdoc/>
        public override void OnDestroy()
        {
            base.OnDestroy();
            if (m_Grab != null)
            {
                m_Grab.firstSelectEntered.RemoveListener(OnGrabStarted);
                m_Grab.lastSelectExited.RemoveListener(OnGrabEnded);
            }
        }

        void Start()
        {
            // Placed in the scene already on a wall: adopt it, so the panel follows that tunnel from the start.
            if ((!IsSpawned || IsServer) && !m_Free)
                AttachToClosestWallAtCurrentPose();
        }

        void Update()
        {
            UpdateCornerVisibility();

            if (m_DragCorner >= 0)
                UpdateCornerDrag();
        }

        void LateUpdate()
        {
            if (m_Moving || m_Snapping || m_DragCorner >= 0 || m_AttachedTunnel == null)
                return;
            // Someone else is holding it: their synced transform is authoritative.
            if (m_Claimable != null && m_Claimable.isOwnedRemotely)
                return;

            var tunnel = m_AttachedTunnel.transform;
            transform.SetPositionAndRotation(
                tunnel.TransformPoint(m_AttachedLocalPosition),
                Quaternion.Euler(0f, tunnel.eulerAngles.y + m_AttachedLocalYaw, 0f));
        }

        #region Moving

        void OnGrabStarted(SelectEnterEventArgs args)
        {
            m_Moving = true;
            StopSnap();
            Detach();
        }

        void OnGrabEnded(SelectExitEventArgs args)
        {
            m_Moving = false;
            if (!m_Free)
                SnapToClosestWall();
        }

        #endregion

        #region Unsnapping

        /// <summary>
        /// Unsnaps the panel from its wall (it comes a little way off it, towards the viewer, and from then on stays
        /// wherever it is let go), or snaps it back onto the nearest wall. Shared with everyone.
        /// </summary>
        public void SetFree(bool free)
        {
            if (free == m_Free)
                return;
            ApplyFree(free);
            if (IsSpawned)
                SetFreeRpc(free);

            StopSnap();
            if (free)
            {
                Detach();
                m_SnapRoutine = StartCoroutine(MoveRoutine(transform.position - transform.forward * m_UnsnapDistance, transform.rotation));
            }
            else
            {
                SnapToClosestWall();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetFreeRpc(bool free) => m_NetFree.Value = free;

        void OnNetFreeChanged(bool previous, bool current) => ApplyFree(current);

        void ApplyFree(bool free)
        {
            if (free == m_Free)
                return;
            m_Free = free;
            freeChanged?.Invoke();
        }

        /// <summary>Glides off the wall, holding the panel meanwhile so everyone sees it move.</summary>
        IEnumerator MoveRoutine(Vector3 endPos, Quaternion endRot)
        {
            m_Snapping = true;
            HoldOwnership(true);

            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            for (float t = 0f; t < m_SnapDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / m_SnapDuration);
                transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, k), Quaternion.Slerp(startRot, endRot, k));
                yield return null;
            }

            transform.SetPositionAndRotation(endPos, endRot);
            m_Snapping = false;
            m_SnapRoutine = null;
            HoldOwnership(false);
        }

        #endregion

        #region Closing

        /// <summary>Removes this panel for every player.</summary>
        public void Close()
        {
            if (IsSpawned)
                CloseRpc();
            else
                Destroy(gameObject);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void CloseRpc()
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn(true);
        }

        #endregion

        #region Resizing

        void OnCornerSelected(int corner, SelectEnterEventArgs args)
        {
            if (m_DragCorner >= 0)
                return;

            StopSnap();
            Detach();
            HoldOwnership(true);

            // The opposite corner of the screen stays where it is; signs say which way the dragged corner lies.
            var (sx, sy) = CornerSigns(corner);
            m_DragRight = transform.right;
            m_DragUp = transform.up;
            m_DragOppositeCorner = transform.position - sx * m_DragRight * (m_Width * 0.5f) - sy * m_DragUp * (height * 0.5f);
            m_DragCorner = corner;
            m_DragInteractor = args.interactorObject;
        }

        void OnCornerReleased(int corner, SelectExitEventArgs args)
        {
            if (corner != m_DragCorner)
                return;

            m_DragCorner = -1;
            m_DragInteractor = null;
            SendWidth(true);
            HoldOwnership(false);
            if (!m_Free)
                SnapToClosestWall();
        }

        void UpdateCornerDrag()
        {
            if (m_DragInteractor == null)
                return;

            var (sx, sy) = CornerSigns(m_DragCorner);
            Vector3 hand;
            if (m_DragInteractor is NearFarInteractor nearFar && nearFar.selectionRegion.Value == NearFarInteractor.Region.Far)
            {
                // Laser drag: the corner goes where the laser crosses the panel's plane.
                var origin = nearFar.curveOrigin;
                var ray = new Ray(origin.position, origin.forward);
                if (!new Plane(Vector3.Cross(m_DragRight, m_DragUp), m_DragOppositeCorner).Raycast(ray, out float distance))
                    return;
                hand = ray.GetPoint(distance);
            }
            else
            {
                hand = m_DragInteractor.GetAttachTransform(m_Corners[m_DragCorner]).position;
            }

            Vector3 fromOpposite = hand - m_DragOppositeCorner;

            // Fixed aspect: the larger of the two pulls decides the width.
            float alongWidth = Vector3.Dot(fromOpposite, m_DragRight) * sx;
            float alongHeight = Vector3.Dot(fromOpposite, m_DragUp) * sy;
            float width = ClampWidth(Mathf.Max(alongWidth, alongHeight * m_Aspect));

            transform.position = m_DragOppositeCorner + sx * m_DragRight * (width * 0.5f) + sy * m_DragUp * (width / m_Aspect * 0.5f);
            SetWidthLocal(width);
            SendWidth(false);
        }

        static (float, float) CornerSigns(int corner) => corner switch
        {
            0 => (-1f, 1f),   // top-left
            1 => (1f, 1f),    // top-right
            2 => (-1f, -1f),  // bottom-left
            _ => (1f, -1f),   // bottom-right
        };

        void UpdateCornerVisibility()
        {
            if (Time.unscaledTime >= m_NextInteractorRefresh)
            {
                m_NextInteractorRefresh = Time.unscaledTime + 2f;
                m_Interactors.Clear();
                m_Interactors.AddRange(FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None));
            }

            for (int i = 0; i < m_Corners.Length; i++)
            {
                if (m_Corners[i] == null)
                    continue;

                bool visible = i == m_DragCorner || m_Corners[i].isHovered;
                if (!visible)
                {
                    Vector3 corner = m_Corners[i].transform.position;
                    float maxSqr = m_CornerRevealDistance * m_CornerRevealDistance;
                    float rayMaxSqr = m_CornerRayRevealDistance * m_CornerRayRevealDistance;
                    foreach (var interactor in m_Interactors)
                    {
                        if (interactor == null || !interactor.isActiveAndEnabled)
                            continue;
                        if ((interactor.GetAttachTransform(m_Corners[i]).position - corner).sqrMagnitude < maxSqr)
                        {
                            visible = true;
                            break;
                        }

                        // A laser pointing at (or next to) the corner reveals it, so it can then be grabbed from afar.
                        if (interactor is NearFarInteractor nearFar && nearFar.enableFarCasting)
                        {
                            var endType = nearFar.TryGetCurveEndPoint(out Vector3 end);
                            bool hit = endType is EndPointType.ValidCastHit or EndPointType.UI or EndPointType.AttachPoint;
                            if (hit && (end - corner).sqrMagnitude < rayMaxSqr)
                            {
                                visible = true;
                                break;
                            }
                        }
                    }
                }

                if (visible != m_CornerVisible[i])
                    SetCornerVisible(i, visible);
            }
        }

        void SetCornerVisible(int corner, bool visible)
        {
            m_CornerVisible[corner] = visible;
            if (m_Corners[corner] == null)
                return;
            foreach (var r in m_Corners[corner].GetComponentsInChildren<Renderer>(true))
                r.enabled = visible;
            foreach (var c in m_Corners[corner].colliders)
                c.enabled = visible;
        }

        void SetWidthLocal(float width)
        {
            m_Width = ClampWidth(width);
            ApplyLayout();
        }

        float ClampWidth(float width) =>
            Mathf.Clamp(width, Mathf.Min(m_MinWidth, m_MaxHeight * m_Aspect), Mathf.Min(m_MaxWidth, m_MaxHeight * m_Aspect));

        /// <summary>
        /// Reshapes the screen to the content's width over height, keeping about the same area, and keeps it on its
        /// wall. Called by the player whose content it is; everyone else gets the new shape from them.
        /// </summary>
        public void SetContentAspect(float contentAspect)
        {
            contentAspect = Mathf.Clamp(contentAspect, k_MinAspect, k_MaxAspect);
            if (Mathf.Abs(contentAspect - m_Aspect) < 0.001f)
                return;

            float area = m_Width * height;
            m_Aspect = contentAspect;
            SetWidthLocal(Mathf.Sqrt(area * contentAspect));
            if (IsSpawned)
            {
                m_LastSentWidth = m_Width;
                SetSizeRpc(m_Width, m_Aspect);
            }

            RefitToWall();
        }

        /// <summary>Re-places the bar, controls and keyboard (after the controls are shown or hidden).</summary>
        public void RefreshLayout() => ApplyLayout();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetSizeRpc(float width, float newAspect)
        {
            m_NetAspect.Value = newAspect;
            m_NetWidth.Value = width;
        }

        void OnNetAspectChanged(float previous, float current) => ApplyNetSize();

        void ApplyNetSize()
        {
            if (m_DragCorner >= 0)
                return;
            if (m_NetAspect.Value > 0f)
                m_Aspect = Mathf.Clamp(m_NetAspect.Value, k_MinAspect, k_MaxAspect);
            SetWidthLocal(m_NetWidth.Value > 0f ? m_NetWidth.Value : m_Width);
        }

        void SendWidth(bool force)
        {
            if (!IsSpawned || (!force && Mathf.Abs(m_Width - m_LastSentWidth) < k_WidthSendThreshold))
                return;
            m_LastSentWidth = m_Width;
            SetWidthRpc(m_Width);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetWidthRpc(float width) => m_NetWidth.Value = width;

        void OnNetWidthChanged(float previous, float current) => ApplyNetSize();

        /// <summary>
        /// Sizes the screen and places the frame bars and corner markers around it. The frame keeps a constant
        /// thickness whatever the panel size.
        /// </summary>
        void ApplyLayout()
        {
            float w = m_Width, h = height, t = m_FrameThickness, d = m_FrameDepth;
            if (m_Screen != null && m_Screen.sizeDelta.x > 0f)
            {
                float pixelWidth = m_Screen.sizeDelta.x;
                m_Screen.sizeDelta = new Vector2(pixelWidth, pixelWidth / m_Aspect);
                m_Screen.localScale = Vector3.one * (w / pixelWidth);
            }

            if (m_ScreenQuad != null)
            {
                m_ScreenQuad.localPosition = new Vector3(0f, 0f, -0.002f);
                m_ScreenQuad.localRotation = Quaternion.identity;
                m_ScreenQuad.localScale = new Vector3(w, h, 1f);
            }

            // The frame sits just behind the screen (+Z is towards the wall when snapped).
            float z = d * 0.5f;
            SetBar(m_FrameTop, new Vector3(0f, (h + t) * 0.5f, z), new Vector3(w, t, d));
            SetBar(m_FrameBottom, new Vector3(0f, -(h + t) * 0.5f, z), new Vector3(w, t, d));
            SetBar(m_FrameLeft, new Vector3(-(w + t) * 0.5f, 0f, z), new Vector3(t, h, d));
            SetBar(m_FrameRight, new Vector3((w + t) * 0.5f, 0f, z), new Vector3(t, h, d));

            for (int i = 0; i < m_Corners.Length; i++)
            {
                if (m_Corners[i] == null)
                    continue;
                var (sx, sy) = CornerSigns(i);
                m_Corners[i].transform.localPosition = new Vector3(sx * (w + t) * 0.5f, sy * (h + t) * 0.5f, 0f);
                m_Corners[i].transform.localRotation = Quaternion.identity;
            }

            if (m_AddressBar != null)
                Place(m_AddressBar, m_BarAttachment, new Vector3(0f, h * 0.5f + t + m_AddressBarGap, 0f), Quaternion.identity);

            bool controlsShown = m_Controls != null && m_Controls.gameObject.activeSelf;
            if (m_Controls != null)
            {
                m_Controls.localPosition = new Vector3(0f, -(h * 0.5f + t) - m_ControlsDrop, -0.005f);
                m_Controls.localRotation = Quaternion.identity;
            }

            if (m_Keyboard != null)
            {
                // -Z is towards the viewer; tilting about +X leans the top edge back.
                float drop = m_KeyboardDrop + (controlsShown ? m_ControlsSpace : 0f);
                Place(m_Keyboard, m_KeyboardAttachment, new Vector3(0f, -(h * 0.5f + t) - drop, -m_KeyboardForward),
                    Quaternion.Euler(m_KeyboardTilt, 0f, 0f));
            }
        }

        /// <summary>Puts the bar or keyboard at its usual spot, or where it was moved to relative to that spot.</summary>
        static void Place(Transform item, PanelAttachment attachment, Vector3 localPosition, Quaternion localRotation)
        {
            if (attachment != null)
            {
                attachment.SetDefaultPose(localPosition, localRotation);
                return;
            }

            item.localPosition = localPosition;
            item.localRotation = localRotation;
        }

        static void SetBar(Transform bar, Vector3 position, Vector3 size)
        {
            if (bar == null)
                return;
            bar.localPosition = position;
            bar.localRotation = Quaternion.identity;
            bar.localScale = size;
        }

        #endregion

        #region Moving the bar and keyboard

        /// <summary>Called by a <see cref="PanelAttachment"/> as it is moved; shares where it is now.</summary>
        internal void OnAttachmentMoved(PanelAttachment attachment)
        {
            if (!IsSpawned)
                return;
            if (attachment == m_BarAttachment)
                SetOffsetRpc(0, attachment.offset);
            else if (attachment == m_KeyboardAttachment)
                SetOffsetRpc(1, attachment.offset);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetOffsetRpc(int which, Vector3 offset)
        {
            if (which == 0)
                m_NetBarOffset.Value = offset;
            else
                m_NetKeyboardOffset.Value = offset;
        }

        void OnNetOffsetChanged(Vector3 previous, Vector3 current) => ApplyNetOffsets();

        void ApplyNetOffsets()
        {
            if (m_BarAttachment != null)
                m_BarAttachment.SetOffsetFromNetwork(m_NetBarOffset.Value);
            if (m_KeyboardAttachment != null)
                m_KeyboardAttachment.SetOffsetFromNetwork(m_NetKeyboardOffset.Value);
        }

        #endregion

        #region Wall snapping

        struct WallTarget
        {
            public TunnelSegmentGeometry tunnel;
            public Vector3 localPosition;
            public float localYaw;
            public float distance;
        }

        // keepFacing: the face of the wall the panel already faces (a panel put somewhere on purpose, such as a saved
        // state's Viewer being put back, keeps its side whoever stands where); otherwise the face the viewer sees.
        bool TryFindClosestWall(out WallTarget best, bool keepFacing = false)
        {
            best = new WallTarget { distance = float.MaxValue };
            float halfPanelW = m_Width * 0.5f + m_FrameThickness;
            float halfPanelH = height * 0.5f + m_FrameThickness;
            // The keyboard hangs below the frame; keep it above the floor. (The address bar may rise into the arch.)
            float below = halfPanelH + (m_Keyboard != null ? m_KeyboardDrop + 0.08f : 0f)
                + (m_Controls != null && m_Controls.gameObject.activeSelf ? m_ControlsSpace : 0f);

            var head = Camera.main != null ? Camera.main.transform : null;
            foreach (var tunnel in FindObjectsByType<TunnelSegmentGeometry>(FindObjectsSortMode.None))
            {
                Vector3 local = tunnel.transform.InverseTransformPoint(transform.position);
                // Which face to use is decided by where the viewer stands, not where the panel happens to be:
                // a panel pushed slightly through the wall must not flip to the outside and read backwards.
                Vector3 viewer = head != null ? tunnel.transform.InverseTransformPoint(head.position) : local;
                float halfWidth = tunnel.width * 0.5f;
                float halfLength = tunnel.length * 0.5f;

                foreach (float side in new[] { -1f, 1f })
                {
                    float dx = Mathf.Abs(local.x - side * halfWidth);
                    float dz = Mathf.Max(0f, Mathf.Abs(local.z) - halfLength);
                    float dy = Mathf.Max(0f, Mathf.Max(local.y - tunnel.wallHeight, -local.y));
                    float distance = Mathf.Sqrt(dx * dx + dz * dz + dy * dy);
                    if (distance >= best.distance || distance > m_MaxSnapDistance)
                        continue;

                    // Viewer on the inside of this wall -> inner face; otherwise the outer face. Kept facing: inner face
                    // if the panel looks into this wall from inside (its forward points out through it).
                    bool inside = keepFacing
                        ? tunnel.transform.InverseTransformDirection(transform.forward).x * side > 0f
                        : viewer.x * side < halfWidth;
                    float x = side * (halfWidth + (inside ? -m_WallOffset : m_WallOffset));
                    float z = halfPanelW <= halfLength ? Mathf.Clamp(local.z, -halfLength + halfPanelW, halfLength - halfPanelW) : 0f;
                    float y = below + halfPanelH <= tunnel.wallHeight
                        ? Mathf.Clamp(local.y, below, tunnel.wallHeight - halfPanelH)
                        : tunnel.wallHeight * 0.5f;

                    // The viewer looks along the panel's forward, into the wall.
                    bool facesPlusX = inside ? side > 0f : side < 0f;
                    best = new WallTarget
                    {
                        tunnel = tunnel,
                        localPosition = new Vector3(x, y, z),
                        localYaw = facesPlusX ? 90f : -90f,
                        distance = distance,
                    };
                }
            }

            return best.tunnel != null;
        }

        void SnapToClosestWall()
        {
            if (!TryFindClosestWall(out var target))
                return;

            StopSnap();
            m_SnapRoutine = StartCoroutine(SnapRoutine(target));
        }

        Coroutine m_SnapRoutine;

        IEnumerator SnapRoutine(WallTarget target)
        {
            m_Snapping = true;
            HoldOwnership(true);

            var tunnel = target.tunnel.transform;
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            for (float t = 0f; t < m_SnapDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / m_SnapDuration);
                Vector3 endPos = tunnel.TransformPoint(target.localPosition);
                Quaternion endRot = Quaternion.Euler(0f, tunnel.eulerAngles.y + target.localYaw, 0f);
                transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, k), Quaternion.Slerp(startRot, endRot, k));
                yield return null;
            }

            Attach(target.tunnel, target.localPosition, target.localYaw);
            m_Snapping = false;
            m_SnapRoutine = null;
            HoldOwnership(false);
        }

        void StopSnap()
        {
            if (m_SnapRoutine == null)
                return;
            StopCoroutine(m_SnapRoutine);
            m_SnapRoutine = null;
            m_Snapping = false;
            HoldOwnership(false);
        }

        /// <summary>After a change of shape: keep the panel on its wall, inside the tunnel's height and length.</summary>
        void RefitToWall()
        {
            if (m_AttachedTunnel == null || m_Moving || m_Snapping || m_DragCorner >= 0 || !TryFindClosestWall(out var target))
                return;
            var tunnel = target.tunnel.transform;
            transform.SetPositionAndRotation(tunnel.TransformPoint(target.localPosition),
                Quaternion.Euler(0f, tunnel.eulerAngles.y + target.localYaw, 0f));
            Attach(target.tunnel, target.localPosition, target.localYaw);
        }

        // Already on a wall where it was put (in the scene, or by a saved state): it keeps the side it faces.
        void AttachToClosestWallAtCurrentPose()
        {
            if (!TryFindClosestWall(out var target, true) || target.distance > m_WallOffset * 4f)
                return;
            Attach(target.tunnel, target.localPosition, target.localYaw);
        }

        void Attach(TunnelSegmentGeometry tunnel, Vector3 localPosition, float localYaw)
        {
            m_AttachedTunnel = tunnel;
            m_AttachedLocalPosition = localPosition;
            m_AttachedLocalYaw = localYaw;

            var tunnelObject = tunnel.GetComponentInParent<NetworkObject>();
            if (IsSpawned && tunnelObject != null && tunnelObject.IsSpawned)
                SetAttachmentRpc(new NetworkObjectReference(tunnelObject), new Vector4(localPosition.x, localPosition.y, localPosition.z, localYaw));
        }

        void Detach()
        {
            m_AttachedTunnel = null;
            if (IsSpawned)
                ClearAttachmentRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SetAttachmentRpc(NetworkObjectReference tunnel, Vector4 localPose)
        {
            m_NetTunnel.Value = tunnel;
            m_NetLocalPose.Value = localPose;
            m_NetAttached.Value = true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void ClearAttachmentRpc() => m_NetAttached.Value = false;

        void OnNetAttachmentChanged(bool previous, bool current) => ReadAttachmentFromNetwork();

        void OnNetLocalPoseChanged(Vector4 previous, Vector4 current) => ReadAttachmentFromNetwork();

        void ReadAttachmentFromNetwork()
        {
            if (m_Moving || m_Snapping || m_DragCorner >= 0)
                return;

            if (!m_NetAttached.Value || !m_NetTunnel.Value.TryGet(out NetworkObject tunnelObject))
            {
                m_AttachedTunnel = null;
                return;
            }

            m_AttachedTunnel = tunnelObject.GetComponentInChildren<TunnelSegmentGeometry>();
            Vector4 pose = m_NetLocalPose.Value;
            m_AttachedLocalPosition = pose;
            m_AttachedLocalYaw = pose.w;
        }

        #endregion

        void HoldOwnership(bool hold)
        {
            if (m_Claimable == null || !IsSpawned)
                return;
            m_Claimable.ShouldHoldOwnership = hold;
            if (hold)
                m_Claimable.ClaimOwnership();
        }
    }
}
