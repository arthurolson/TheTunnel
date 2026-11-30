using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// The marks painted on a Tunnel Segment's walls and arch. They are kept in a canvas texture laid over the inside of
/// the shell (a thin surface just in front of it, see <see cref="TunnelSegmentGeometry.BuildPaintMesh"/>), so they sit
/// on top of the wall's colour and texture. A marker (<see cref="TunnelMarker"/>) adds brush stamps in the canvas's
/// coordinates (<see cref="TunnelSegmentGeometry.ToPaintCanvas"/>):
///  - solid paint and pencil lines: hard round stamps, each pixel painted once per stroke (a stencil), so a
///    see-through colour stays even along the stroke;
///  - airbrush: soft grainy stamps that build up;
///  - eraser: takes paint off.
/// A pencil line still being drawn is a preview, on a second texture, until it is finished.
/// Shared: every stamp goes to everyone, and the host keeps them all, so a player who joins later gets the marks
/// already made. Clear takes every mark off for everyone. Works locally when not connected.
/// The canvas is made the first time something is painted, and the surface is drawn only while there is paint.
/// The same paint also goes on other surfaces (<see cref="IPaintSurface"/>): a real whiteboard found by the camera
/// (<see cref="WhiteboardSurface"/>) is given its own, local to the headset that found it (see <see cref="UseSurface"/>).
/// </summary>
public class TunnelSegmentPaint : NetworkBehaviour
{
    [SerializeField]
    TunnelSegmentGeometry m_Geometry;

    [SerializeField]
    [Tooltip("Tunnel/Paint Overlay: draws the canvas over the inside of the shell.")]
    Material m_OverlayMaterial;

    [SerializeField]
    [Tooltip("Tunnel/Paint Brush: draws stamps into the canvas.")]
    Shader m_BrushShader;

    [SerializeField]
    [Tooltip("Size of a canvas texel on the wall (meters).")]
    float m_Texel = 0.003f;

    [SerializeField]
    int m_MaxCanvasSize = 4096;

    [SerializeField]
    [Tooltip("How far in front of the shell the paint is drawn (meters).")]
    float m_Inset = 0.003f;

    [SerializeField]
    [Tooltip("The host keeps at most this many stamps for players who join later (the oldest go first).")]
    int m_MaxHistoryStamps = 500000;

    [SerializeField]
    [Tooltip("Every headset keeps the record of the marks, not just the host, so any player can copy them (Copy to wall).")]
    bool m_HistoryOnEveryHeadset;

    /// <summary>Every segment's paint.</summary>
    public static readonly List<TunnelSegmentPaint> all = new();

    public TunnelSegmentGeometry geometry => m_Geometry;

    // A surface other than a tunnel segment (a whiteboard), set at runtime.
    IPaintSurface m_Other;

    /// <summary>What this paints on: the segment's walls and arch, or another surface.</summary>
    public IPaintSurface surface => m_Other ?? (m_Geometry != null ? m_Geometry : null);

    /// <summary>Whether it can be painted on now.</summary>
    public bool paintable => surface is { paintable: true };

    const int k_HardPass = 0, k_AirPass = 1, k_ErasePass = 2;
    const int k_MaxStampsPerMessage = 1000;
    const float k_PackMin = -0.25f, k_PackRange = 1.5f; // u, v packed as 0..65535 over -0.25..1.25

    static readonly int s_Canvas = Shader.PropertyToID("_Canvas");
    static readonly int s_Preview = Shader.PropertyToID("_Preview");
    static readonly int s_CanvasSize = Shader.PropertyToID("_CanvasSize");

    RenderTexture m_CanvasTexture, m_PreviewTexture;
    Material m_Brush, m_Overlay;
    MeshRenderer m_Surface;
    Mesh m_SurfaceMesh;
    bool m_HasPaint;

    // To draw, in order, at the end of the frame: stamps, ends of strokes (the stencil cleared), a clear.
    enum OpKind : byte { Stamps, EndStroke, Clear }
    readonly List<(OpKind kind, PaintStyle style, Vector2[] uvs)> m_Pending = new();

    // Pencil lines being drawn, by marker: line, control polygon and control points.
    readonly Dictionary<ulong, (PaintStyle style, Vector2[] uvs)[]> m_Previews = new();
    bool m_PreviewDirty;

    // The host's record of everything drawn, for players who join later.
    readonly List<(OpKind kind, PaintStyle style, ushort[] packed)> m_History = new();
    int m_HistoryStamps;

    readonly List<Mesh> m_MeshPool = new();
    readonly List<(PaintStyle style, Vector2[] uvs)> m_Run = new(), m_Single = new();
    CommandBuffer m_Commands;

    void Awake()
    {
        if (m_Geometry == null)
            m_Geometry = GetComponentInChildren<TunnelSegmentGeometry>(true);
    }

    void OnEnable()
    {
        all.Add(this);
        if (surface != null)
            surface.rebuilt += OnGeometryRebuilt;
    }

    void OnDisable()
    {
        all.Remove(this);
        if (surface != null)
            surface.rebuilt -= OnGeometryRebuilt;
    }

    /// <summary>
    /// Paints on another surface (a whiteboard) instead of a segment: drawn with these materials, its canvas texels
    /// <paramref name="texel"/> meters across. Not shared over the network.
    /// </summary>
    public void UseSurface(IPaintSurface other, Material overlay, Shader brush, float texel)
    {
        if (isActiveAndEnabled && surface != null)
            surface.rebuilt -= OnGeometryRebuilt;
        m_Other = other;
        m_OverlayMaterial = overlay;
        m_BrushShader = brush;
        m_Texel = texel;
        if (isActiveAndEnabled && surface != null)
            surface.rebuilt += OnGeometryRebuilt;
    }

    public override void OnDestroy()
    {
        foreach (var texture in new[] { m_CanvasTexture, m_PreviewTexture })
            if (texture != null)
                texture.Release();
        foreach (Object o in new Object[] { m_CanvasTexture, m_PreviewTexture, m_Brush, m_Overlay, m_SurfaceMesh })
            if (o != null)
                Destroy(o);
        foreach (var mesh in m_MeshPool)
            Destroy(mesh);
        m_Commands?.Release();
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer)
            RequestHistoryRpc();
    }

    void OnGeometryRebuilt()
    {
        if (m_SurfaceMesh == null)
            return;
        Destroy(m_SurfaceMesh);
        m_SurfaceMesh = surface.BuildPaintMesh(m_Inset);
        m_Surface.GetComponent<MeshFilter>().sharedMesh = m_SurfaceMesh;
    }

    #region Drawing (called on the painter's headset)

    /// <summary>The canvas's scale: meters per unit of u (along the tunnel) and v (around it).</summary>
    public Vector2 canvasMeters => surface.paintCanvasMeters;

    /// <summary>Draws stamps (canvas coordinates) for everyone.</summary>
    public void Draw(PaintStyle style, List<Vector2> uvs)
    {
        if (uvs.Count == 0)
            return;
        for (int start = 0; start < uvs.Count; start += k_MaxStampsPerMessage)
        {
            int count = Mathf.Min(k_MaxStampsPerMessage, uvs.Count - start);
            var part = uvs.GetRange(start, count).ToArray();
            var packed = Pack(part);
            AddOp(OpKind.Stamps, style, Unpack(packed)); // as everyone else gets them
            if (IsSpawned)
                DrawRpc(style, packed);
        }
    }

    /// <summary>A solid stroke ended here: the next one may paint over it.</summary>
    public void EndStroke()
    {
        AddOp(OpKind.EndStroke, default, null);
        if (IsSpawned)
            EndStrokeRpc();
    }

    /// <summary>Takes every mark off, for everyone.</summary>
    public void Clear()
    {
        if (IsSpawned)
            ClearRpc();
        else
            AddOp(OpKind.Clear, default, null);
    }

    /// <summary>
    /// Takes every mark off the tunnel's walls and the canvases, for everyone. Copies of paintings on the walls
    /// (<see cref="PaintingCopy"/>) keep theirs: a copy goes only when it is deleted itself.
    /// </summary>
    public static void ClearAll()
    {
        foreach (var paint in all.ToArray())
            if (paint != null && paint.GetComponent<PaintingCopy>() == null)
                paint.Clear();
    }

    /// <summary>The marks as a picture (transparent where nothing is painted), or null if nothing was painted here yet.</summary>
    public Texture2D ReadCanvas()
    {
        if (m_CanvasTexture == null || !m_CanvasTexture.IsCreated())
            return null;
        var previous = RenderTexture.active;
        RenderTexture.active = m_CanvasTexture;
        var picture = new Texture2D(m_CanvasTexture.width, m_CanvasTexture.height, TextureFormat.RGBA32, false);
        picture.ReadPixels(new Rect(0, 0, m_CanvasTexture.width, m_CanvasTexture.height), 0, 0);
        picture.Apply();
        RenderTexture.active = previous;
        return picture;
    }

    /// <summary>
    /// Shows a pencil line still being drawn, for everyone: its layers (line, control polygon, control points) are
    /// drawn over the marks until it is finished or cleared.
    /// </summary>
    public void SetPreview(ulong marker, (PaintStyle style, List<Vector2> uvs)[] layers)
    {
        var line = layers.Length > 0 ? layers[0] : default;
        var polygon = layers.Length > 1 ? layers[1] : default;
        var points = layers.Length > 2 ? layers[2] : default;
        // All three in one message: the points as they are, the rest thinned out to fit if they must be.
        var packedPoints = Pack(Thin(points.uvs, 64));
        var packedPolygon = Pack(Thin(polygon.uvs, 250));
        var packedLine = Pack(Thin(line.uvs, k_MaxStampsPerMessage - packedPoints.Length / 2 - packedPolygon.Length / 2));
        ApplyPreview(marker, line.style, packedLine, polygon.style, packedPolygon, points.style, packedPoints);
        if (IsSpawned)
            PreviewRpc(marker, line.style, packedLine, polygon.style, packedPolygon, points.style, packedPoints);
    }

    public void ClearPreview(ulong marker)
    {
        if (!m_Previews.ContainsKey(marker))
            return;
        RemovePreview(marker);
        if (IsSpawned)
            ClearPreviewRpc(marker);
    }

    /// <summary>
    /// Whether anything has been painted here (and not cleared). Known on the host, when not shared, or everywhere
    /// when every headset keeps the record.
    /// </summary>
    public bool hasMarks => m_History.Exists(op => op.kind == OpKind.Stamps && op.style.mode != PaintMode.Eraser);

    /// <summary>
    /// Paints everything painted here, in order, onto <paramref name="target"/> (which shares it as its own marks), a
    /// few thousand stamps a frame so the network keeps up. The marks keep their size in meters of this canvas, so
    /// the target should have the same canvas size.
    /// </summary>
    public System.Collections.IEnumerator ReplayInto(TunnelSegmentPaint target)
    {
        var history = m_History.ToArray();
        int stamps = 0, thisFrame = 0, drawsThisFrame = 0;
        var uvs = new List<Vector2>();
        foreach (var (kind, style, packed) in history)
        {
            if (target == null)
                yield break;
            if (kind == OpKind.EndStroke)
            {
                target.EndStroke();
            }
            else
            {
                if (kind != OpKind.Stamps || packed == null)
                    continue;
                uvs.Clear();
                uvs.AddRange(Unpack(packed));
                target.Draw(style, uvs);
                stamps += uvs.Count;
                thisFrame += uvs.Count;
            }
            // A few thousand stamps and a few dozen messages a frame, so the network keeps up.
            if (thisFrame >= 2000 || ++drawsThisFrame >= 60)
            {
                thisFrame = drawsThisFrame = 0;
                yield return null;
            }
        }
        if (target != null)
            target.EndStroke();
        Debug.Log($"[Paint] copied {stamps} stamps from {name} to {(target != null ? target.name : "nothing")}");
    }

    /// <summary>
    /// Everything painted here, in order, to keep in a saved state (see <see cref="TunnelSavedState"/>): known on the
    /// host or when not connected. Empty if nothing was painted.
    /// </summary>
    public PaintMarks SaveMarks()
    {
        var marks = new PaintMarks();
        foreach (var (kind, style, packed) in m_History)
        {
            if (kind == OpKind.Stamps && (packed == null || packed.Length == 0))
                continue;
            var bytes = packed != null ? new byte[packed.Length * 2] : System.Array.Empty<byte>();
            if (packed != null)
                System.Buffer.BlockCopy(packed, 0, bytes, 0, bytes.Length);
            marks.ops.Add(new PaintMarks.Op
            {
                endStroke = kind == OpKind.EndStroke,
                mode = (int)style.mode,
                color = style.color,
                diameter = style.diameter,
                stamps = System.Convert.ToBase64String(bytes),
            });
        }
        return marks;
    }

    /// <summary>
    /// Takes every mark off here and paints the saved ones back, in order, for everyone (on the host or when not
    /// connected), a few thousand stamps a frame so the network keeps up.
    /// </summary>
    public System.Collections.IEnumerator RestoreMarks(PaintMarks marks)
    {
        Clear();
        if (marks == null || marks.ops.Count == 0)
            yield break;
        yield return null;
        int stamps = 0, draws = 0, stampsThisFrame = 0, drawsThisFrame = 0;
        // A stroke was saved a frame's stamps at a time: batches in a row with the same style are put back as one.
        var uvs = new List<Vector2>();
        PaintStyle style = default;
        int frames = 1;
        foreach (var op in marks.ops)
        {
            if (this == null)
                yield break;
            if (!op.endStroke)
            {
                byte[] bytes;
                try { bytes = System.Convert.FromBase64String(op.stamps ?? ""); }
                catch (System.FormatException) { continue; }
                var packed = new ushort[bytes.Length / 2];
                System.Buffer.BlockCopy(bytes, 0, packed, 0, packed.Length * 2);
                if (packed.Length < 2)
                    continue;
                var opStyle = new PaintStyle((PaintMode)op.mode, op.color, op.diameter);
                if (uvs.Count > 0 && SameStyle(style, opStyle) && uvs.Count < k_MaxStampsPerMessage)
                {
                    uvs.AddRange(Unpack(packed));
                    continue;
                }
                Flush();
                style = opStyle;
                uvs.AddRange(Unpack(packed));
            }
            else
            {
                Flush();
                EndStroke();
                drawsThisFrame++;
            }
            // A few thousand stamps and a few dozen draws a frame, so the headset's canvas and the network keep up.
            if (stampsThisFrame >= 4000 || drawsThisFrame >= 60)
            {
                stampsThisFrame = drawsThisFrame = 0;
                frames++;
                yield return null;
            }
        }
        Flush();
        if (this != null)
            EndStroke();
        Debug.Log($"[SaveState] painted {stamps} saved stamps back on {name}: {marks.ops.Count} saved batches as {draws} draws over {frames} frames");
        if (PaintDebug.on && this != null)
            yield return SaveCanvasPicture("restored");

        void Flush()
        {
            if (uvs.Count == 0)
                return;
            Draw(style, uvs);
            stamps += uvs.Count;
            stampsThisFrame += uvs.Count;
            draws++;
            drawsThisFrame++;
            uvs.Clear();
        }
    }

    // For checking a headset's canvas against the saved marks: once everything waiting is drawn, saves the canvas as
    // a picture in the app's storage (Paint debug/<segment>-<time>-<how>.png). Only with paint-debug.txt there.
    System.Collections.IEnumerator SaveCanvasPicture(string what)
    {
        for (int guard = 0; guard < 3000 && this != null && m_Pending.Count > 0; guard++)
            yield return null;
        yield return null;
        if (this == null)
            yield break;
        var picture = ReadCanvas();
        if (picture == null)
            yield break;
        try
        {
            string folder = System.IO.Path.Combine(Application.persistentDataPath, "Paint debug");
            System.IO.Directory.CreateDirectory(folder);
            string file = System.IO.Path.Combine(folder,
                $"{name.Replace("(Clone)", "")}-{all.IndexOf(this)}-{System.DateTime.Now:HHmmss}-{what}-{(PaintDebug.batched ? "batched" : "one stroke a frame")}.png");
            System.IO.File.WriteAllBytes(file, picture.EncodeToPNG());
            Debug.Log($"[Paint] saved the canvas of {name} as {file}");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Paint] couldn't save the canvas picture: {e.Message}");
        }
        Destroy(picture);
    }

    static bool SameStyle(PaintStyle a, PaintStyle b) =>
        a.mode == b.mode && a.color.r == b.color.r && a.color.g == b.color.g && a.color.b == b.color.b
        && a.color.a == b.color.a && Mathf.Approximately(a.diameter, b.diameter);

    // At most this many stamps, evenly picked along the way (the first and last kept).
    static Vector2[] Thin(List<Vector2> uvs, int most)
    {
        if (uvs == null || uvs.Count == 0 || most <= 0)
            return System.Array.Empty<Vector2>();
        if (uvs.Count <= most)
            return uvs.ToArray();
        var thinned = new Vector2[most];
        for (int i = 0; i < most; i++)
            thinned[i] = uvs[Mathf.RoundToInt(i * (uvs.Count - 1) / (float)(most - 1))];
        return thinned;
    }

    #endregion

    #region Network

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void DrawRpc(PaintStyle style, ushort[] packed) => AddOp(OpKind.Stamps, style, Unpack(packed));

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void EndStrokeRpc() => AddOp(OpKind.EndStroke, default, null);

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void ClearRpc() => AddOp(OpKind.Clear, default, null);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void PreviewRpc(ulong marker, PaintStyle lineStyle, ushort[] line, PaintStyle polygonStyle, ushort[] polygon, PaintStyle pointStyle, ushort[] points)
        => ApplyPreview(marker, lineStyle, line, polygonStyle, polygon, pointStyle, points);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void ClearPreviewRpc(ulong marker) => RemovePreview(marker);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void RequestHistoryRpc(RpcParams rpcParams = default)
    {
        if (m_History.Count > 0)
            StartCoroutine(SendHistory(rpcParams.Receive.SenderClientId, m_History.ToArray()));
    }

    // A few kilobytes a frame, so the reliable channel's queue never overflows.
    System.Collections.IEnumerator SendHistory(ulong client, (OpKind kind, PaintStyle style, ushort[] packed)[] history)
    {
        int stamps = 0, bytesThisFrame = 0;
        foreach (var (kind, style, packed) in history)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.ConnectedClients.ContainsKey(client))
                yield break;
            HistoryRpc((byte)kind, style, packed ?? System.Array.Empty<ushort>(), RpcTarget.Single(client, RpcTargetUse.Temp));
            int count = packed != null ? packed.Length / 2 : 0;
            stamps += count;
            bytesThisFrame += 32 + count * 4;
            if (bytesThisFrame >= 8000)
            {
                bytesThisFrame = 0;
                yield return null;
            }
        }
        Debug.Log($"[Paint] sent {name}'s marks ({stamps} stamps) to player {client}");
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void HistoryRpc(byte kind, PaintStyle style, ushort[] packed, RpcParams rpcParams = default)
        => AddOp((OpKind)kind, style, kind == (byte)OpKind.Stamps ? Unpack(packed) : null);

    static ushort[] Pack(Vector2[] uvs)
    {
        var packed = new ushort[uvs.Length * 2];
        for (int i = 0; i < uvs.Length; i++)
        {
            packed[i * 2] = (ushort)Mathf.RoundToInt(Mathf.Clamp01((uvs[i].x - k_PackMin) / k_PackRange) * 65535f);
            packed[i * 2 + 1] = (ushort)Mathf.RoundToInt(Mathf.Clamp01((uvs[i].y - k_PackMin) / k_PackRange) * 65535f);
        }
        return packed;
    }

    static Vector2[] Unpack(ushort[] packed)
    {
        var uvs = new Vector2[packed.Length / 2];
        for (int i = 0; i < uvs.Length; i++)
            uvs[i] = new Vector2(packed[i * 2] / 65535f * k_PackRange + k_PackMin, packed[i * 2 + 1] / 65535f * k_PackRange + k_PackMin);
        return uvs;
    }

    void AddOp(OpKind kind, PaintStyle style, Vector2[] uvs)
    {
        if (kind == OpKind.Clear)
        {
            m_Pending.Clear();
            m_History.Clear();
            m_HistoryStamps = 0;
        }
        m_Pending.Add((kind, style, uvs));
        if (!IsSpawned || IsServer || m_HistoryOnEveryHeadset)
            Remember(kind, style, uvs);
    }

    void Remember(OpKind kind, PaintStyle style, Vector2[] uvs)
    {
        if (kind == OpKind.Clear)
            return;
        var packed = uvs != null ? Pack(uvs) : null;
        m_History.Add((kind, style, packed));
        m_HistoryStamps += uvs?.Length ?? 0;
        while (m_HistoryStamps > m_MaxHistoryStamps && m_History.Count > 1)
        {
            m_HistoryStamps -= m_History[0].packed != null ? m_History[0].packed.Length / 2 : 0;
            m_History.RemoveAt(0);
        }
    }

    void ApplyPreview(ulong marker, PaintStyle lineStyle, ushort[] line, PaintStyle polygonStyle, ushort[] polygon, PaintStyle pointStyle, ushort[] points)
    {
        m_Previews[marker] = new[] { (lineStyle, Unpack(line)), (polygonStyle, Unpack(polygon)), (pointStyle, Unpack(points)) };
        m_PreviewDirty = true;
    }

    void RemovePreview(ulong marker)
    {
        if (m_Previews.Remove(marker))
            m_PreviewDirty = true;
    }

    #endregion

    #region Rendering

    void LateUpdate()
    {
        if (m_Pending.Count == 0 && !m_PreviewDirty)
            return;
        if (surface != null && (surface.paintCanvasMeters.x <= 0f || surface.paintCanvasMeters.y <= 0f))
            return; // its size isn't known yet (a painting copy just arrived): the marks wait
        if (!EnsureCanvas())
        {
            m_Pending.Clear();
            m_PreviewDirty = false;
            return;
        }
        m_Commands ??= new CommandBuffer { name = "Tunnel Paint" };
        m_Commands.Clear();
        int meshes = 0;

        if (m_Pending.Count > 0)
        {
            BeginTarget(m_CanvasTexture);
            // Stamps in a row of the same kind (paint, airbrush or eraser) within one stroke go in one mesh: colour and
            // size are per stamp, so it looks the same, and a restore's thousands of small batches stay a few draws.
            // At most one end of a stroke (or clear) a frame, the last thing drawn, as when painting live: on the
            // headset (Vulkan) a frame that cleared the stencil several times lost most of a restored painting's paint.
            m_Run.Clear();
            int done = 0;
            foreach (var (kind, style, uvs) in m_Pending)
            {
                done++;
                if (kind == OpKind.Stamps)
                {
                    if (uvs == null || uvs.Length == 0)
                        continue;
                    if (m_Run.Count > 0 && Pass(m_Run[0].style) != Pass(style))
                        DrawRun(ref meshes);
                    m_Run.Add((style, uvs));
                    if (style.mode != PaintMode.Eraser)
                        m_HasPaint = true;
                    continue;
                }
                DrawRun(ref meshes);
                if (kind == OpKind.Clear)
                {
                    m_Commands.ClearRenderTarget(true, true, Color.clear);
                    m_HasPaint = false;
                }
                else
                {
                    m_Commands.ClearRenderTarget(true, false, Color.clear); // the stencil
                }
                if (!PaintDebug.batched)
                    break;
            }
            DrawRun(ref meshes);
            if (done >= m_Pending.Count)
                m_Pending.Clear();
            else
                m_Pending.RemoveRange(0, done); // the rest next frame
        }

        if (m_PreviewDirty)
        {
            m_PreviewDirty = false;
            BeginTarget(m_PreviewTexture);
            m_Commands.ClearRenderTarget(true, true, Color.clear);
            foreach (var layers in m_Previews.Values)
            {
                foreach (var (style, uvs) in layers)
                {
                    if (uvs == null || uvs.Length == 0)
                        continue;
                    DrawStamps(style, uvs, ref meshes);
                    m_Commands.ClearRenderTarget(true, false, Color.clear);
                }
            }
        }

        Graphics.ExecuteCommandBuffer(m_Commands);
        m_Surface.enabled = m_HasPaint || m_Previews.Count > 0;
    }

    void BeginTarget(RenderTexture target)
    {
        m_Commands.SetRenderTarget(target.colorBuffer, target.depthBuffer);
        // Canvas coordinates (0..1) fill the target, upright as the surface samples it (the command buffer adjusts
        // the projection for the graphics API and for drawing into a texture itself).
        m_Commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
    }

    static int Pass(PaintStyle style) => style.mode switch
    {
        PaintMode.Airbrush => k_AirPass,
        PaintMode.Eraser => k_ErasePass,
        _ => k_HardPass,
    };

    // Draws the stamps gathered in m_Run (all for one pass) as one mesh, and empties it.
    void DrawRun(ref int meshIndex)
    {
        if (m_Run.Count == 0)
            return;
        DrawStamps(m_Run, ref meshIndex);
        m_Run.Clear();
    }

    void DrawStamps(PaintStyle style, Vector2[] uvs, ref int meshIndex)
    {
        if (uvs == null || uvs.Length == 0)
            return;
        m_Single.Clear();
        m_Single.Add((style, uvs));
        DrawStamps(m_Single, ref meshIndex);
    }

    // One quad per stamp, in order, in one mesh (all the batches use the same pass): corners in canvas space, the
    // stamp's corner (-1..1) and centre for the brush shader, and its colour.
    void DrawStamps(List<(PaintStyle style, Vector2[] uvs)> batches, ref int meshIndex)
    {
        int count = 0;
        foreach (var (_, uvs) in batches)
            count += uvs?.Length ?? 0;
        if (count == 0)
            return;
        var meters = canvasMeters;
        var vertices = new Vector3[count * 4];
        var corners = new Vector2[count * 4];
        var centers = new Vector2[count * 4];
        var colors = new Color32[count * 4];
        var triangles = new int[count * 6];
        int i = 0;
        foreach (var (style, uvs) in batches)
        {
            if (uvs == null)
                continue;
            var half = new Vector2(style.diameter * 0.5f / meters.x, style.diameter * 0.5f / meters.y);
            foreach (var c in uvs)
            {
                for (int k = 0; k < 4; k++)
                {
                    var corner = new Vector2(k == 1 || k == 2 ? 1f : -1f, k >= 2 ? 1f : -1f);
                    vertices[i * 4 + k] = new Vector3(c.x + corner.x * half.x, c.y + corner.y * half.y, 0f);
                    corners[i * 4 + k] = corner;
                    centers[i * 4 + k] = c;
                    colors[i * 4 + k] = style.color;
                }
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
                i++;
            }
        }
        if (meshIndex == m_MeshPool.Count)
            m_MeshPool.Add(new Mesh { name = "Paint Stamps", indexFormat = IndexFormat.UInt32 });
        var mesh = m_MeshPool[meshIndex++];
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = corners;
        mesh.uv2 = centers;
        mesh.colors32 = colors;
        mesh.triangles = triangles;
        m_Commands.DrawMesh(mesh, Matrix4x4.identity, m_Brush, 0, Pass(batches[0].style));
    }

    bool EnsureCanvas()
    {
        if (m_CanvasTexture != null && m_CanvasTexture.IsCreated())
            return true;
        if (surface == null || m_BrushShader == null || m_OverlayMaterial == null)
        {
            Debug.LogWarning($"[Paint] {name} can't paint: missing its surface, brush shader or overlay material");
            return false;
        }

        var meters = canvasMeters;
        float width = meters.x / m_Texel, height = meters.y / m_Texel;
        float fit = Mathf.Min(1f, m_MaxCanvasSize / Mathf.Max(width, height));
        int w = Mathf.Max(64, Mathf.RoundToInt(width * fit)), h = Mathf.Max(64, Mathf.RoundToInt(height * fit));
        var depthFormat = SystemInfo.IsFormatSupported(GraphicsFormat.D24_UNorm_S8_UInt, GraphicsFormatUsage.Render)
            ? GraphicsFormat.D24_UNorm_S8_UInt : GraphicsFormat.D32_SFloat_S8_UInt;
        m_CanvasTexture = MakeTexture($"{name} Paint", w, h, depthFormat);
        m_PreviewTexture = MakeTexture($"{name} Pencil Preview", w, h, depthFormat);

        // Both start empty.
        var clear = new CommandBuffer { name = "Tunnel Paint Clear" };
        foreach (var texture in new[] { m_CanvasTexture, m_PreviewTexture })
        {
            clear.SetRenderTarget(texture.colorBuffer, texture.depthBuffer);
            clear.ClearRenderTarget(true, true, Color.clear);
        }
        Graphics.ExecuteCommandBuffer(clear);
        clear.Release();

        if (m_Brush == null)
            m_Brush = new Material(m_BrushShader) { name = "Paint Brush" };
        if (m_Surface == null)
        {
            m_Overlay = new Material(m_OverlayMaterial) { name = "Paint Overlay" };
            m_SurfaceMesh = surface.BuildPaintMesh(m_Inset);
            var go = new GameObject("Paint");
            go.transform.SetParent(surface.paintParent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m_SurfaceMesh;
            m_Surface = go.AddComponent<MeshRenderer>();
            m_Surface.sharedMaterial = m_Overlay;
            m_Surface.shadowCastingMode = ShadowCastingMode.Off;
            m_Surface.receiveShadows = false;
        }
        m_Overlay.SetTexture(s_Canvas, m_CanvasTexture);
        m_Overlay.SetTexture(s_Preview, m_PreviewTexture);
        m_Overlay.SetVector(s_CanvasSize, new Vector4(w, h, 0f, 0f));
        Debug.Log($"[Paint] {name}: canvas {w} x {h} ({meters.x / w * 1000f:0.0} mm texels)");
        return true;
    }

    /// <summary>
    /// For tracking down paint that doesn't come back on a headset: with a file paint-debug.txt in the app's storage,
    /// each restored canvas is saved as a picture; if the file says "batched", a frame draws every end of a stroke
    /// waiting (as before 30.11.2026.2) instead of at most one.
    /// </summary>
    static class PaintDebug
    {
        static bool s_Read, s_On, s_Batched;
        public static bool on { get { Read(); return s_On; } }
        public static bool batched { get { Read(); return s_Batched; } }

        static void Read()
        {
            if (s_Read)
                return;
            s_Read = true;
            try
            {
                string path = System.IO.Path.Combine(Application.persistentDataPath, "paint-debug.txt");
                if (!System.IO.File.Exists(path))
                    return;
                s_On = true;
                s_Batched = System.IO.File.ReadAllText(path).Contains("batched");
                Debug.Log($"[Paint] paint-debug.txt: restored canvases are saved as pictures; {(s_Batched ? "every end of a stroke waiting is drawn in one frame" : "one end of a stroke a frame")}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Paint] couldn't read paint-debug.txt: {e.Message}");
            }
        }
    }

    static RenderTexture MakeTexture(string name, int width, int height, GraphicsFormat depthFormat)
    {
        var texture = new RenderTexture(width, height, GraphicsFormat.R8G8B8A8_UNorm, depthFormat)
        {
            name = name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            autoGenerateMips = false,
        };
        texture.Create();
        return texture;
    }

    #endregion
}
