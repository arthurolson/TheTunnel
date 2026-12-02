using System;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// A splat-box: a box from the TS Menu's Containers list that frames a 3D portrait, chosen from the small menu beside
/// it (see <see cref="SplatBoxPanel"/>): one built into the app (see <see cref="SplatLibrary"/>, David Goodsell) or any
/// asset in the Tunnel's asset repository (see <see cref="TunnelAssetCatalog"/>), loaded while the app runs: a mesh,
/// molecule or virus fitted in the box; an image or video on a screen in it; a 360 image or video all round it. Other
/// scripts put one in the tunnel with <see cref="TunnelAssets.Spawn"/>.
/// A video plays for everyone together: paused or playing, and where, are shared (see <see cref="SetVideoPaused"/>).
/// The host's asset list goes with the box, so every headset reads an id from the same list.
/// The box is the container's (see <see cref="TunnelContainer"/>, shape SplatBox): it is grabbed by its edges, two
/// hands scale it, and it can be a mixed reality box set into a tunnel wall, but it has no walls, medium or heat, so
/// molecules pay it no attention. A portrait reads well only from the side it was captured from, so that side is
/// the box's +Z: as a mixed reality box its front is always +Z, upright, set into a wall facing into the tunnel, and a
/// new one is placed facing the middle of the tunnel.
/// The portrait always fills the box, a small margin all round, and keeps its own proportions: scaling the box scales
/// it with it, never stretched. Choosing another gives the box its proportions, keeping its largest side (set into a
/// wall, its front stays on the wall), or making it a set height for assets captured at no particular scale. A place
/// seen from above (a room without its ceiling, see <see cref="SplatLibrary.Splat.viewFromAbove"/>) sits on the box's
/// floor with room above it, so looking down through the box's front shows all of it; its box keeps its widest side
/// across the floor.
/// In a session the asset's id and height are shared, and so is its menu (shown or hidden, and where it is: facing
/// whoever last used it), and the box's size and pose come from its network transform; each headset loads the model
/// itself, from the app, its own copy or a download, and shows the asset's picture and how the download is going
/// until then. If it can't be loaded on one headset, that headset says why in the box, and the box still moves and
/// scales with everyone else's. Works locally when not connected.
/// </summary>
[RequireComponent(typeof(TunnelContainer))]
public class SplatBox : NetworkBehaviour
{
    [SerializeField]
    [Tooltip("The portraits built into the app (made by Tunnel > Containers > Build Splats).")]
    SplatLibrary m_Library;

    [SerializeField]
    [Tooltip("The menu beside the box that lists the portraits.")]
    SplatBoxPanel m_PanelPrefab;

    [SerializeField]
    [Tooltip("Room around the splat, as a fraction of its size (shared between the two sides).")]
    float m_Margin = 0.06f;

    [SerializeField]
    [Tooltip("Gap between the box's side and its menu (meters).")]
    float m_PanelGap = 0.04f;

    // The asset shown ("" for the library's first) and the height it is made (meters; 0 keeps the box's largest side).
    readonly NetworkVariable<FixedString128Bytes> m_Asset = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<float> m_Height = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // The asset list its asset comes from: the host's, which everyone then reads too.
    readonly NetworkVariable<FixedString512Bytes> m_Catalog = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // A video's state: paused or playing, and where (a playing video is at server time minus its anchor).
    readonly NetworkVariable<bool> m_VideoPaused = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<double> m_VideoAnchor = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<double> m_VideoPausedAt = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    // Its menu, the same for everyone: hidden beside a box set into a wall, and the way it faces (in the box's own
    // frame, so it turns with the box; zero: out of the box's front).
    readonly NetworkVariable<bool> m_MenuHidden = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Vector3> m_MenuFacing = new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    bool m_LocalVideoPaused;
    double m_LocalVideoAnchor, m_LocalVideoPausedAt;
    string m_LocalAsset = "";
    float m_LocalHeight;
    bool m_LocalMenuHidden;
    Vector3 m_LocalMenuFacing;

    TunnelContainer m_Container;
    Transform m_Content;
    string m_ContentFor;
    int m_Loading;
    bool m_HasModel;
    bool m_Surround;
    TunnelVideo m_Video;
    TMP_Text m_PlaceholderText;
    Material m_PlaceholderMaterial;
    Bounds m_Bounds = new(Vector3.zero, Vector3.one);
    bool m_FromAbove;
    Vector3 m_FittedFor;
    SplatBoxPanel m_Panel;
    Vector3 m_Facing;

    /// <summary>The id of the asset it shows (see <see cref="TunnelAssetCatalog"/>), the library's first by default.</summary>
    public string assetId
    {
        get
        {
            string id = IsSpawned ? m_Asset.Value.ToString() : m_LocalAsset;
            return string.IsNullOrEmpty(id) && m_Library != null ? m_Library.firstAssetId : id ?? "";
        }
    }

    /// <summary>How tall the asset is made (meters), or 0 to keep the box's largest side as it is.</summary>
    public float targetHeight => IsSpawned ? m_Height.Value : m_LocalHeight;

    public SplatLibrary library => m_Library;

    /// <summary>Room around the splat in the box, as a fraction of its size.</summary>
    public float margin => m_Margin;

    /// <summary>The name of the portrait shown.</summary>
    public string shownName => TunnelAssets.DisplayName(assetId);

    /// <summary>Its menu's latest message (what was chosen, or why nothing was).</summary>
    public string message { get; private set; } = "";

    /// <summary>How loading the portrait is going on this headset ("" once it is shown), or why it couldn't be.</summary>
    public string status { get; private set; } = "";

    /// <summary>The credit its license asks for, to show beside it, or "".</summary>
    public string attribution { get; private set; } = "";

    /// <summary>Its model has arrived on this headset (not the placeholder).</summary>
    public bool isShown => m_HasModel;

    /// <summary>Snapped into a tunnel wall (a mixed reality box): its menu can then be hidden (see <see cref="SplatBoxPanel"/>).</summary>
    public bool isSetInWall => m_Container != null && m_Container.isSetInWall;

    /// <summary>Its menu is hidden (only the small button beside the box shows, while it is set into a wall), for everyone.</summary>
    public bool menuHidden => IsSpawned ? m_MenuHidden.Value : m_LocalMenuHidden;

    /// <summary>The way its menu faces, in the box's own frame (zero: out of the box's front), the same for everyone.</summary>
    Vector3 menuFacing => IsSpawned ? m_MenuFacing.Value : m_LocalMenuFacing;

    /// <summary>It shows a video (loaded and ready to play).</summary>
    public bool hasVideo => m_Video != null;

    /// <summary>Its video is paused, for everyone.</summary>
    public bool videoPaused => IsSpawned ? m_VideoPaused.Value : m_LocalVideoPaused;

    /// <summary>The clock its video follows: the session's when connected, else this headset's.</summary>
    double Now => IsSpawned && NetworkManager != null ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

    /// <summary>Where its video should be now (seconds; not wrapped round its length).</summary>
    double VideoTime => videoPaused ? (IsSpawned ? m_VideoPausedAt.Value : m_LocalVideoPausedAt)
        : Now - (IsSpawned ? m_VideoAnchor.Value : m_LocalVideoAnchor);

    void Awake()
    {
        m_Container = GetComponent<TunnelContainer>();
        TunnelAssets.Register(m_Library);
    }

    void Start()
    {
        if (!IsSpawned)
            SetVideoState(false, 0); // a video starts from the beginning
        ShowSplat();
        if (m_PanelPrefab != null && m_Panel == null)
        {
            m_Panel = Instantiate(m_PanelPrefab);
            m_Panel.name = $"{name.Replace("(Clone)", "")} Splat Menu";
            m_Panel.Bind(this);
            PlacePanel(true);
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
        {
            // Whoever placed it chose its asset before it was shared.
            if (m_Asset.Value.IsEmpty && !string.IsNullOrEmpty(m_LocalAsset))
            {
                m_Asset.Value = new FixedString128Bytes(m_LocalAsset);
                m_Height.Value = m_LocalHeight;
            }
            ShareCatalog();
            m_VideoPaused.Value = false;
            m_VideoAnchor.Value = Now;
            m_MenuHidden.Value = m_LocalMenuHidden;
            m_MenuFacing.Value = m_LocalMenuFacing;
        }
        else
            FollowCatalog();
        m_Asset.OnValueChanged += OnAssetChanged;
        m_Height.OnValueChanged += OnHeightChanged;
        m_Catalog.OnValueChanged += OnCatalogChanged;
        ShowSplat();
    }

    public override void OnNetworkDespawn()
    {
        m_Asset.OnValueChanged -= OnAssetChanged;
        m_Height.OnValueChanged -= OnHeightChanged;
        m_Catalog.OnValueChanged -= OnCatalogChanged;
        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        m_Loading++;
        if (m_Panel != null)
            Destroy(m_Panel.gameObject);
        if (m_PlaceholderMaterial != null)
            Destroy(m_PlaceholderMaterial);
        base.OnDestroy();
    }

    void OnEnable()
    {
        if (m_Panel != null)
            m_Panel.gameObject.SetActive(true);
    }

    void OnDisable()
    {
        if (m_Panel != null)
            m_Panel.gameObject.SetActive(false);
    }

    void OnAssetChanged(FixedString128Bytes previous, FixedString128Bytes current) => ShowSplat();

    void OnCatalogChanged(FixedString512Bytes previous, FixedString512Bytes current) => FollowCatalog();

    /// <summary>The host tells everyone which asset list it uses (so an id means the same asset to all).</summary>
    void ShareCatalog()
    {
        string url = TunnelAssetCatalog.source;
        if (url.Length < 500 && m_Catalog.Value.ToString() != url)
            m_Catalog.Value = new FixedString512Bytes(url);
    }

    /// <summary>A guest reads the host's asset list, if it isn't already, and shows its asset from that.</summary>
    void FollowCatalog()
    {
        string url = m_Catalog.Value.ToString();
        if (string.IsNullOrEmpty(url) || url == TunnelAssetCatalog.source)
            return;
        Debug.Log($"[Splat] {name}: using the host's asset list, {url}");
        _ = TunnelAssetCatalog.UseSource(url);
        if (!m_HasModel && TunnelAssets.BuiltIn(assetId) == null)
        {
            m_ContentFor = null; // load it again, from the host's list
            ShowSplat();
        }
    }

    /// <summary>Pauses or plays its video, for everyone, from where it is.</summary>
    public void SetVideoPaused(bool paused)
    {
        double at = VideoTime;
        if (IsSpawned)
            VideoStateRpc(paused, at);
        else
            SetVideoState(paused, at);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void VideoStateRpc(bool paused, double at) => SetVideoState(paused, at);

    void SetVideoState(bool paused, double at)
    {
        if (IsSpawned)
        {
            m_VideoPausedAt.Value = at;
            m_VideoAnchor.Value = Now - at;
            m_VideoPaused.Value = paused;
        }
        else
        {
            m_LocalVideoPausedAt = at;
            m_LocalVideoAnchor = Now - at;
            m_LocalVideoPaused = paused;
        }
    }

    /// <summary>Hides its menu (only the small button beside the box stays) or brings it back, for everyone.</summary>
    public void SetMenuHidden(bool hidden)
    {
        Debug.Log($"[Splat] {name}: menu {(hidden ? "hidden" : "shown")} ({(IsSpawned ? "for everyone" : "not connected, here only")})");
        if (IsSpawned)
            MenuHiddenRpc(hidden);
        else
            m_LocalMenuHidden = hidden;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void MenuHiddenRpc(bool hidden) => m_MenuHidden.Value = hidden;

    /// <summary>
    /// Turns its menu to face this headset's player, for everyone: called when they use the menu, so it faces whoever
    /// used it last. (Set into a wall, the menu lies on the wall whatever this says.)
    /// </summary>
    public void FaceMenuToMe()
    {
        var head = Camera.main != null ? Camera.main.transform.position : transform.position - transform.forward;
        var toHead = head - transform.position;
        toHead.y = 0f;
        if (toHead.sqrMagnitude < 1e-4f)
            return;
        var local = transform.InverseTransformDirection(toHead.normalized);
        // Barely turned: not worth sending.
        if (Vector3.Angle(MenuFacingWorld(), toHead) < 10f)
            return;
        if (IsSpawned)
            MenuFacingRpc(local);
        else
            m_LocalMenuFacing = local;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void MenuFacingRpc(Vector3 local) => m_MenuFacing.Value = local;

    // The way its menu faces, level, in the world: as shared, or out of the box's front until someone has used it.
    Vector3 MenuFacingWorld()
    {
        var t = transform;
        var local = menuFacing;
        var facing = local.sqrMagnitude > 1e-6f ? t.TransformDirection(local) : t.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude < 1e-6f)
        {
            // The box is tipped so its front points up or down: its top or bottom, level, instead.
            facing = t.up;
            facing.y = 0f;
        }
        return facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector3.forward;
    }

    void OnHeightChanged(float previous, float current)
    {
        if (IsOwner)
            FitBoxToSplat();
    }

    /// <summary>
    /// Shows this asset in the box, for everyone: a portrait built into the app or any mesh in the asset repository.
    /// Its height in meters, 0 to keep the box's largest side, or -1 for the asset's own (see
    /// <see cref="TunnelAssets.targetHeights"/>).
    /// </summary>
    public void Choose(string id, float height = -1f)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 120)
        {
            Debug.LogWarning($"[Splat] {name}: no asset \"{id}\"");
            return;
        }
        if (height < 0f)
            height = TunnelAssets.TargetHeight(id);
        message = $"Showing {TunnelAssets.DisplayName(id)}";
        if (id == assetId && Mathf.Approximately(height, targetHeight))
            return;
        Debug.Log($"[Splat] {name}: {id} chosen{(height > 0f ? $", {height:F2} m tall" : "")}");
        if (IsSpawned)
            ChooseRpc(new FixedString128Bytes(id), height);
        else
        {
            bool same = id == assetId;
            m_LocalAsset = id;
            m_LocalHeight = height;
            if (!same)
                SetVideoState(false, 0);
            if (same)
                FitBoxToSplat();
            else
                ShowSplat();
        }
    }

    /// <summary>The asset a new box starts with, set before it is shared (see <see cref="TunnelContainerMenu"/>).</summary>
    internal void Preset(string id, float height)
    {
        m_LocalAsset = id ?? "";
        m_LocalHeight = Mathf.Max(0f, height);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void ChooseRpc(FixedString128Bytes id, float height)
    {
        if (m_Asset.Value != id)
            SetVideoState(false, 0); // a new video starts from the beginning, for everyone
        ShareCatalog();
        m_Asset.Value = id;
        m_Height.Value = Mathf.Max(0f, height);
    }

    /// <summary>
    /// Puts the chosen portrait in the box (once per change): at once if it is built into the app or already loaded,
    /// otherwise its picture and how its download is going, until it arrives.
    /// </summary>
    void ShowSplat()
    {
        string id = assetId;
        if (id == m_ContentFor)
            return;
        m_ContentFor = id;
        // Every headset's menu says the same (how loading goes on this headset is the status, shown first until then).
        message = string.IsNullOrEmpty(id) ? "" : $"Showing {TunnelAssets.DisplayName(id)}";
        int loading = ++m_Loading;
        if (m_Content != null)
            Destroy(m_Content.gameObject);
        m_Content = null;
        m_HasModel = false;
        m_Surround = false;
        m_FromAbove = false;
        m_Video = null;
        status = "";
        attribution = TunnelAssetCatalog.Resolve(id)?.attribution ?? "";
        if (string.IsNullOrEmpty(id))
        {
            Debug.LogWarning($"[Splat] {name}: nothing to show");
            return;
        }

        // A holder that undoes any uneven scale of the box, and the model in it.
        var holder = new GameObject("Splat").transform;
        holder.SetParent(transform, false);
        m_Content = holder;
        if (TunnelAssets.BuiltIn(id) == null)
            ShowPlaceholder(id, holder);
        _ = LoadModel(id, holder, loading);
    }

    async Awaitable LoadModel(string id, Transform holder, int loading)
    {
        string title = TunnelAssets.DisplayName(id);
        try
        {
            var model = await TunnelAssets.Load(id, holder, progress =>
            {
                if (loading != m_Loading || this == null)
                    return;
                status = progress < 1f ? $"Downloading {title}: {progress * 100f:F0}%" : $"Opening {title}...";
                SetPlaceholderText(status);
            });
            if (this == null || loading != m_Loading || holder == null)
            {
                if (model != null)
                    Destroy(model);
                return;
            }
            // The placeholder goes, the model stays.
            for (int i = holder.childCount - 1; i >= 0; i--)
                if (holder.GetChild(i) != model.transform)
                    Destroy(holder.GetChild(i).gameObject);
            m_PlaceholderText = null;
            m_HasModel = true;
            status = "";
            var instance = model.GetComponent<TunnelAssetInstance>();
            m_Surround = instance != null && instance.surround;
            m_Video = instance != null ? instance.video : null;
            m_Bounds = MeshBounds(holder, Matrix4x4.identity, model.transform);
            // A picture is flat: give it a little depth, so its box isn't a sheet.
            var size = m_Bounds.size;
            size.z = Mathf.Max(size.z, 0.05f * Mathf.Max(size.x, size.y));
            m_Bounds.size = size;
            // A place seen from above: room over it, the model on the box's floor.
            float fromAbove = TunnelAssets.BuiltIn(id)?.viewFromAbove ?? 0f;
            m_FromAbove = fromAbove > 0f;
            if (m_FromAbove)
            {
                float height = Mathf.Max(size.y, size.z * fromAbove);
                m_Bounds = new Bounds(new Vector3(m_Bounds.center.x, m_Bounds.min.y + height * 0.5f, m_Bounds.center.z), new Vector3(size.x, height, size.z));
            }
            m_FittedFor = Vector3.zero;
            FitContent();
            // Whoever moves the box gives it the portrait's proportions; the network transform shares them.
            if ((!IsSpawned || IsOwner) && !m_Surround)
                FitBoxToSplat();
            Debug.Log($"[Splat] {name}: showing {title}, {m_Bounds.size.x:F2} x {m_Bounds.size.y:F2} x {m_Bounds.size.z:F2} in its own units{(m_FromAbove ? ", seen from above: room over it" : "")}");
        }
        catch (Exception e)
        {
            if (this == null || loading != m_Loading)
                return;
            status = $"Couldn't show {title}: {e.Message}";
            SetPlaceholderText(status);
            if (e is TunnelAssets.LoadException)
                Debug.LogWarning($"[Splat] {name}: {status}");
            else
                Debug.LogException(e);
        }
    }

    /// <summary>
    /// What the box shows while its portrait loads: the asset's picture, and under it how the download is going (or
    /// why it failed). Read from the box's front (+Z).
    /// </summary>
    void ShowPlaceholder(string id, Transform holder)
    {
        var placeholder = new GameObject("Placeholder").transform;
        placeholder.SetParent(holder, false);
        placeholder.localRotation = Quaternion.Euler(0f, 180f, 0f); // a quad and text read from -Z; the box's front is +Z

        var picture = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(picture.GetComponent<Collider>());
        picture.name = "Picture";
        picture.transform.SetParent(placeholder, false);
        picture.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        picture.transform.localScale = new Vector3(1f, 0.75f, 1f);
        if (m_PlaceholderMaterial != null)
            Destroy(m_PlaceholderMaterial);
        m_PlaceholderMaterial = TunnelAssets.PictureMaterial(null);
        var renderer = picture.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = m_PlaceholderMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _ = ShowThumbnail(id, picture.transform);

        var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshPro>();
        label.transform.SetParent(placeholder, false);
        label.rectTransform.sizeDelta = new Vector2(1f, 0.2f);
        label.transform.localPosition = new Vector3(0f, -0.4f, 0f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.05f;
        label.fontSizeMax = 0.6f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        m_PlaceholderText = label;
        SetPlaceholderText($"Loading {TunnelAssets.DisplayName(id)}...");

        // Fitted as the model will be, until it comes.
        m_Bounds = new Bounds(new Vector3(0f, -0.0125f, 0f), new Vector3(1f, 0.975f, 0.05f));
        m_FittedFor = Vector3.zero;
        FitContent();
    }

    async Awaitable ShowThumbnail(string id, Transform picture)
    {
        await TunnelAssetCatalog.Ready();
        var texture = await TunnelAssets.Thumbnail(TunnelAssetCatalog.Resolve(id));
        if (texture == null || picture == null || m_PlaceholderMaterial == null)
            return;
        m_PlaceholderMaterial.SetTexture("_MainTex", texture);
        // Its own proportions, within the same space.
        float aspect = texture.height / (float)Mathf.Max(1, texture.width);
        picture.localScale = aspect > 0.75f ? new Vector3(0.75f / aspect, 0.75f, 1f) : new Vector3(1f, aspect, 1f);
    }

    void SetPlaceholderText(string text)
    {
        if (m_PlaceholderText != null)
            m_PlaceholderText.text = text;
    }

    /// <summary>
    /// The bounds of every mesh under a transform, in its own coordinates taken through a further matrix (identity for
    /// its own coordinates).
    /// </summary>
    public static Bounds MeshBounds(Transform root, Matrix4x4 then, Transform only = null)
    {
        bool any = false;
        var bounds = new Bounds();
        var toRoot = then * root.worldToLocalMatrix;
        foreach (var filter in (only != null ? only : root).GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            if (mesh == null)
                continue;
            var m = toRoot * filter.transform.localToWorldMatrix;
            var b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = m.MultiplyPoint3x4(corner);
                if (!any)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else
                    bounds.Encapsulate(p);
            }
        }
        if (!any)
            return new Bounds(Vector3.zero, Vector3.one);
        bounds.size = Vector3.Max(bounds.size, Vector3.one * 1e-4f);
        return bounds;
    }

    /// <summary>
    /// The box's size that fits the portrait shown, a margin all round: the asset's set height if it has one, otherwise
    /// its largest side kept as it is (for a place seen from above, its largest side across the floor, so the room
    /// above it makes the box taller rather than the place smaller).
    /// </summary>
    Vector3 FittingSize()
    {
        var need = m_Bounds.size * (1f + m_Margin);
        float height = targetHeight;
        if (height > 0f && m_Bounds.size.y > 1e-4f && !m_FromAbove)
            return need * (height / m_Bounds.size.y);
        var s = transform.lossyScale;
        float largest = m_FromAbove ? Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) : Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
        float longest = m_FromAbove ? Mathf.Max(need.x, need.z) : Mathf.Max(need.x, Mathf.Max(need.y, need.z));
        return need * (largest / longest);
    }

    void FitBoxToSplat()
    {
        if (m_Content == null || m_Container == null || !m_HasModel)
            return;
        var size = FittingSize();
        if ((size - transform.localScale).sqrMagnitude > 1e-8f)
            m_Container.Resize(size);
    }

    /// <summary>
    /// Scales the splat evenly to fill the box (a margin all round, on its tightest axis) and centres it. Its holder
    /// undoes the box's own scale on each axis, so the splat is never stretched even if the box were.
    /// </summary>
    void FitContent()
    {
        if (m_Content == null)
            return;
        var lossy = transform.lossyScale;
        if (lossy == m_FittedFor)
            return;
        m_FittedFor = lossy;
        var s = new Vector3(Mathf.Max(Mathf.Abs(lossy.x), 1e-4f), Mathf.Max(Mathf.Abs(lossy.y), 1e-4f), Mathf.Max(Mathf.Abs(lossy.z), 1e-4f));
        if (m_Surround)
        {
            // A 360 picture all round the box at its own size (meters), whatever the box's size.
            m_Content.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            m_Content.localPosition = Vector3.zero;
            m_Content.localRotation = Quaternion.identity;
            return;
        }
        var need = m_Bounds.size * (1f + m_Margin);
        float k = Mathf.Min(s.x / need.x, Mathf.Min(s.y / need.y, s.z / need.z)); // meters per unit of the splat
        var undo = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        m_Content.localScale = k * undo;
        m_Content.localPosition = Vector3.Scale(-m_Bounds.center * k, undo);
        m_Content.localRotation = Quaternion.identity;
    }

    void LateUpdate()
    {
        FitContent();
        if (m_Video != null)
            m_Video.Follow(!videoPaused, VideoTime);
        if (m_Panel != null && m_Panel.gameObject.activeSelf)
            PlacePanel(false);
    }

    /// <summary>
    /// Its menu beside the box, half way up, in the same place for everyone: facing whoever last used it (out of the
    /// box's front until someone has), on the box's right as they see it, turning with the box and turning smoothly to
    /// a new player. On a mixed reality box set into a wall it lies flat on the wall, right of the box's front.
    /// </summary>
    void PlacePanel(bool snap)
    {
        var t = transform;
        var half = t.lossyScale * 0.5f;
        float Extent(Vector3 direction) => Mathf.Abs(Vector3.Dot(t.right, direction)) * Mathf.Abs(half.x)
            + Mathf.Abs(Vector3.Dot(t.up, direction)) * Mathf.Abs(half.y) + Mathf.Abs(Vector3.Dot(t.forward, direction)) * Mathf.Abs(half.z);
        float halfWidth = m_Panel.width * 0.5f;

        if (m_Container != null && m_Container.isSetInWall)
        {
            var normal = m_Container.frontNormal; // out of the wall, into the tunnel
            var right = -Vector3.Cross(Vector3.up, normal).normalized;
            var front = t.position + normal * Extent(normal);
            m_Panel.transform.SetPositionAndRotation(front + right * (Extent(right) + m_PanelGap + halfWidth) + normal * 0.01f,
                Quaternion.LookRotation(-normal, Vector3.up));
            m_Facing = normal;
            return;
        }

        var target = MenuFacingWorld();
        m_Facing = snap || m_Facing == Vector3.zero ? target : Vector3.Slerp(m_Facing, target, 1f - Mathf.Exp(-6f * Time.deltaTime)).normalized;
        var facing = m_Facing != Vector3.zero ? m_Facing : target;
        var side = -Vector3.Cross(Vector3.up, facing).normalized; // the right of whoever it faces
        m_Panel.transform.SetPositionAndRotation(t.position + side * (Extent(side) + m_PanelGap + halfWidth),
            Quaternion.LookRotation(-facing, Vector3.up));
    }

#if UNITY_EDITOR
    /// <summary>Set by the builder (Tunnel > Containers > Build Containers).</summary>
    public void Configure(SplatLibrary library, SplatBoxPanel panel)
    {
        m_Library = library;
        m_PanelPrefab = panel;
    }
#endif
}
