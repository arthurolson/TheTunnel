using UnityEngine;

/// <summary>
/// The quad a Viewer shows a look-around image on (see <see cref="LookAroundImage"/>), in place of its usual screen.
/// Over an arc it lies where the screen does, flat on the wall. All the way round it turns about the Viewer's vertical
/// axis to face this headset's wearer, so the thing can be walked round; that turn is this headset's own (no network
/// transform), so two people each see it facing them. Each eye's picture is picked by the ViewerLookAround shader from
/// the Viewer's fixed place and facing, set here every frame.
/// </summary>
public class LookAroundScreen : MonoBehaviour
{
    static readonly int k_Frames = Shader.PropertyToID("_Frames");
    static readonly int k_Count = Shader.PropertyToID("_Count");
    static readonly int k_Step = Shader.PropertyToID("_Step");
    static readonly int k_Span = Shader.PropertyToID("_Span");
    static readonly int k_Wrap = Shader.PropertyToID("_Wrap");
    static readonly int k_Center = Shader.PropertyToID("_Center");
    static readonly int k_Front = Shader.PropertyToID("_Front");
    static readonly int k_Right = Shader.PropertyToID("_Right");
    static readonly int k_Flows = Shader.PropertyToID("_Flows");
    static readonly int k_FlowRange = Shader.PropertyToID("_FlowRange");

    Transform m_Screen;
    Renderer m_Renderer;
    Material m_Material;
    LookAroundImage m_Image;
    Texture2DArray m_Texture;
    Texture2DArray m_Flows;

    /// <summary>The image showing, or null.</summary>
    public LookAroundImage image => m_Image;

    /// <summary>Whether it slides between pictures along their motion maps (rather than only fading).</summary>
    public bool sliding => m_Flows != null;

    /// <summary>The camera it faces and picks pictures for (the headset's; a test may set another).</summary>
    public Camera viewer { get; set; }

    /// <summary>Where the image is centred and which way it faces (the Viewer's screen's front), and its right as seen from there.</summary>
    public (Vector3 center, Vector3 front, Vector3 right) frame =>
        m_Screen == null ? (transform.position, -transform.forward, transform.right)
            : (m_Screen.position, -m_Screen.forward, m_Screen.right);

    /// <summary>A look-around quad beside a Viewer's screen quad (a Unity Quad: its picture faces -forward).</summary>
    public static LookAroundScreen Make(Transform screen)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Look-around";
        Object.Destroy(go.GetComponent<Collider>());
        go.layer = screen.gameObject.layer;
        go.transform.SetParent(screen.parent, false);
        var look = go.AddComponent<LookAroundScreen>();
        look.m_Screen = screen;
        look.m_Renderer = go.GetComponent<Renderer>();
        var template = Resources.Load<Material>("ViewerLookAround");
        look.m_Material = template != null ? new Material(template) : new Material(Shader.Find("Tunnel/ViewerLookAround"));
        look.m_Renderer.sharedMaterial = look.m_Material;
        look.m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        look.m_Renderer.receiveShadows = false;
        go.SetActive(false);
        return look;
    }

    /// <summary>Shows an image (its texture is kept and released by this quad); false with the reason if it can't.</summary>
    public bool Show(LookAroundImage image, out string error)
    {
        Clear();
        m_Texture = image.MakeTexture(out error);
        if (m_Texture == null)
            return false;
        m_Image = image;
        m_Material.SetTexture(k_Frames, m_Texture);
        m_Material.SetFloat(k_Count, image.frames);
        m_Material.SetFloat(k_Step, image.step);
        m_Material.SetFloat(k_Span, image.span);
        m_Material.SetFloat(k_Wrap, image.wraps ? 1f : 0f);
        // With motion maps it slides between pictures; without, it only fades.
        m_Flows = image.MakeFlowTexture();
        m_Material.SetTexture(k_Flows, m_Flows);
        m_Material.SetFloat(k_FlowRange, m_Flows != null ? image.flowRange : 0f);
        gameObject.SetActive(true);
        LateUpdate();
        return true;
    }

    /// <summary>Hides it and lets its pictures go.</summary>
    public void Clear()
    {
        if (m_Material != null)
        {
            m_Material.SetTexture(k_Frames, null);
            m_Material.SetTexture(k_Flows, null);
            m_Material.SetFloat(k_FlowRange, 0f);
        }
        if (m_Texture != null)
            Destroy(m_Texture);
        if (m_Flows != null)
            Destroy(m_Flows);
        m_Texture = null;
        m_Flows = null;
        m_Image = null;
        gameObject.SetActive(false);
    }

    /// <summary>The picture an eye at this place sees now (as the shader works it out).</summary>
    public float SliceFor(Vector3 eye)
    {
        var (center, front, right) = frame;
        return m_Image == null ? 0f : LookAroundImage.SliceFor(eye, center, front, right, m_Image.frames, m_Image.step, m_Image.span, m_Image.wraps);
    }

    void LateUpdate()
    {
        if (m_Image == null || m_Screen == null)
            return;
        var (center, front, right) = frame;
        var t = transform;
        t.localPosition = m_Screen.localPosition;
        t.localScale = m_Screen.localScale;
        if (m_Image.wraps)
        {
            // Turn about the Viewer's up to face this headset's wearer (their head, so both eyes share one quad).
            var cam = viewer != null ? viewer : Camera.main;
            var up = m_Screen.up;
            var toward = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - center, up) : Vector3.zero;
            if (toward.sqrMagnitude < 1e-6f)
                toward = front;
            t.rotation = Quaternion.LookRotation(-toward.normalized, up);
        }
        else
        {
            t.localRotation = m_Screen.localRotation;
        }
        m_Material.SetVector(k_Center, center);
        m_Material.SetVector(k_Front, front);
        m_Material.SetVector(k_Right, right);
    }

    void OnDestroy()
    {
        if (m_Texture != null)
            Destroy(m_Texture);
        if (m_Flows != null)
            Destroy(m_Flows);
        if (m_Material != null)
            Destroy(m_Material);
    }
}
