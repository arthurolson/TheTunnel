using System.Collections;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// Tunnel > Viewer > Test Look-around (in Play mode, SampleScene): checks look-around images (see
/// <see cref="LookAroundImage"/>). First the sum that picks each eye's picture: straight in front shows the middle of an
/// arc, its ends at 45° either side, beyond them the ends hold; moving left shows later pictures; two eyes 6.4 cm apart
/// at 1.2 m see different pictures; all the way round, it wraps. Then two new Viewers open the Mycoplasma look-around
/// images from Spatial Images: the 90° one hangs flat like any picture, and renders differently seen from in front and
/// from the side, with the cell solid in the middle and clear round it; the 360° one stands free with only its content,
/// turns to face each of two cameras in turn, and renders the cell from in front and from behind. Both have motion maps,
/// and halfway between two pictures the 90° one slides between them, sharper than a plain fade. Works not
/// connected and with this Editor hosting.
/// </summary>
public static class LookAroundEditorTests
{
    public const string Arc = "Mycoplasma look-around 90";
    public const string Round = "Mycoplasma look-around 360";

    public static string lastReport { get; private set; } = "";
    public static bool running { get; private set; }

    [MenuItem("Tunnel/Viewer/Test Look-around (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Viewer] enter Play mode in SampleScene first, then run Tunnel > Viewer > Test Look-around");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Viewer] look-around test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Viewer] look-around test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        var made = new System.Collections.Generic.List<GameObject>();
        var body = Body(Check, made, shared);
        while (true)
        {
            bool more;
            try
            {
                more = body.MoveNext();
            }
            catch (System.Exception e)
            {
                Check(false, $"the test stopped: {e}");
                more = false;
            }
            if (!more)
                break;
            yield return body.Current;
        }
        foreach (var go in made)
            if (go != null)
            {
                if (go.TryGetComponent(out Unity.Netcode.NetworkObject n) && n.IsSpawned)
                    n.Despawn(true);
                else
                    Object.Destroy(go);
            }
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Collections.Generic.List<GameObject> made, bool shared)
    {
        // The sum, for an image at the origin facing +z, so that someone in front of it, looking back along -z, has -x on their right.
        var c = Vector3.zero;
        var front = Vector3.forward;
        var right = Vector3.left;
        float Arc90(Vector3 eye) => LookAroundImage.SliceFor(eye, c, front, right, 61, 1.5f, 90f, false);
        float Round360(Vector3 eye) => LookAroundImage.SliceFor(eye, c, front, right, 120, 3f, 360f, true);
        Vector3 At(float degreesRight, float distance) => Quaternion.AngleAxis(-degreesRight, Vector3.up) * front * distance;
        Check(Mathf.Abs(Arc90(At(0, 1.2f)) - 30f) < 0.01f, $"90°: straight in front shows the middle picture (30 of 0-60: {Arc90(At(0, 1.2f)):0.00})");
        Check(Arc90(At(45, 1.2f)) < 0.01f && Mathf.Abs(Arc90(At(-45, 1.2f)) - 60f) < 0.01f,
            $"its ends at 45° right and left ({Arc90(At(45, 1.2f)):0.00}, {Arc90(At(-45, 1.2f)):0.00})");
        Check(Arc90(At(80, 1.2f)) == 0f && Arc90(At(-80, 1.2f)) == 60f, "beyond the arc the end pictures hold");
        Check(Arc90(At(-10, 1.2f)) > Arc90(At(0, 1.2f)), "moving left shows later pictures (the cell seems to turn right, as in the movie)");
        var head = At(0, 1.2f);
        float leftEye = Arc90(head - right * 0.032f), rightEye = Arc90(head + right * 0.032f);
        Check(leftEye - rightEye > 1.5f, $"two eyes 6.4 cm apart at 1.2 m see pictures {leftEye - rightEye:0.0} apart (3° of turn), the left eye the later");
        Check(Mathf.Abs(Round360(At(0, 1.5f))) < 0.01f && Mathf.Abs(Round360(At(180, 1.5f)) - 60f) < 0.01f,
            $"360°: in front picture 0, behind picture 60 of 120 ({Round360(At(180, 1.5f)):0.00})");
        Check(Mathf.Abs(Round360(At(3, 1.5f)) - 119f) < 0.01f && Mathf.Abs(Round360(At(-3, 1.5f)) - 1f) < 0.01f,
            "and it wraps: 3° right is picture 119, 3° left picture 1");

        // The Viewers.
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        LookAroundScreen arc = null, round = null;
        ViewerPanel arcViewer = null, roundViewer = null;
        for (int k = 0; k < 2; k++)
        {
            string name = k == 0 ? Arc : Round;
            var at = new Vector3(-40f + 4f * k, 1.5f, -40f);
            var panel = Object.Instantiate(registry.viewerPanel, at, Quaternion.identity);
            if (shared && panel.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
                networkObject.Spawn(true);
            made.Add(panel);
            yield return null;
            yield return null;
            var viewer = panel.GetComponentInChildren<ViewerPanel>(true);
            viewer.OpenSaved(ViewerMediaKind.SpatialImage, name, false, name);
            for (int i = 0; i < 600 && viewer.lookAround == null; i++)
                yield return null;
            yield return null;
            Check(viewer.lookAround != null, $"a Viewer opens \"{name}\" from Spatial Images as a look-around image");
            if (k == 0) { arc = viewer.lookAround; arcViewer = viewer; }
            else { round = viewer.lookAround; roundViewer = viewer; }
        }

        if (arc != null)
        {
            var img = arc.image;
            Check(img.frames == 61 && Mathf.Approximately(img.step, 1.5f) && !img.wraps && img.format == TextureFormat.ASTC_6x6,
                $"90°: {img.frames} pictures {img.step}° apart, {img.width}x{img.height} {img.format}");
            var screen = arcViewer.transform.GetComponentsInChildren<Renderer>(true);
            var browser = arcViewer.GetComponentInParent<BrowserPanel>();
            Check(browser == null || !browser.isFree, "it hangs like any picture (not stood free)");
            var (center, f, r) = arc.frame;
            var a = Render(arc, center + f * 1.2f, center);
            var b = Render(arc, center + Quaternion.AngleAxis(-35f, arc.transform.up) * f * 1.2f, center);
            Check(a.solidMiddle && a.clearCorners, $"from in front: the cell solid in the middle, clear round it (middle alpha {a.middle:0.00}, corners {a.corners:0.00})");
            Check(b.solidMiddle, "from 35° to the side the cell still shows");
            Check(Vector3.Dot(-arc.transform.forward, f) > 0.9999f, "and the quad stays flat where the screen is, whoever looks (it doesn't turn)");

            // Between two pictures it slides along their motion maps instead of only fading: from halfway between
            // pictures 29 and 30 (or 30 and 31) the sliding view (close up, at about the pictures' own resolution) is sharper than a plain fade (which shows both, each thing twice).
            Check(img.hasFlows && arc.sliding, $"it has motion maps ({img.flowSize}x{img.flowSize}, up to {img.flowRange * img.width:0} pixels), so it slides between pictures");
            var halfway = center + Quaternion.AngleAxis(-img.step * 0.5f, arc.transform.up) * f * 1.2f;
            float slice = arc.SliceFor(halfway);
            var material = arc.GetComponent<Renderer>().sharedMaterial;
            float range = material.GetFloat("_FlowRange");
            var slid = Render(arc, halfway, center, 512, 12f);
            material.SetFloat("_FlowRange", 0f);
            var faded = Render(arc, halfway, center, 512, 12f);
            material.SetFloat("_FlowRange", range);
            float sharpSlid = Sharpness(slid.pixels, 512), sharpFaded = Sharpness(faded.pixels, 512);
            SavePng(slid.pixels, 512, "Temp/LookAround halfway slid.png");
            SavePng(faded.pixels, 512, "Temp/LookAround halfway faded.png");
            Check(Mathf.Abs(slice - Mathf.Floor(slice) - 0.5f) < 0.05f && sharpSlid > sharpFaded * 1.2f,
                $"halfway between two pictures ({slice:0.00}) sliding is sharper than fading ({sharpSlid:0.00000} against {sharpFaded:0.00000}; the two renders are in Temp)");
        }

        if (round != null)
        {
            var img = round.image;
            Check(img.frames == 120 && Mathf.Approximately(img.step, 3f) && img.wraps, $"360°: {img.frames} pictures {img.step}° apart, all the way round");
            yield return null;
            var browser = roundViewer.GetComponentInParent<BrowserPanel>();
            Check(browser != null && browser.isFree && roundViewer.contentOnly, "it stands free with only its content showing");
            var (center, f, r) = round.frame;
            var front1 = center + f * 1.5f;
            var behind = center - f * 1.5f;
            var one = Render(round, front1, center);
            var two = Render(round, behind, center);
            Check(one.facing > 0.99f && two.facing > 0.99f, $"it turns to face each camera in turn (facing {one.facing:0.000} and {two.facing:0.000})");
            Check(one.solidMiddle && two.solidMiddle, "from in front and from behind it shows the cell");
            Check(Mathf.Abs(round.SliceFor(front1)) < 0.01f && Mathf.Abs(round.SliceFor(behind) - 60f) < 0.01f,
                $"in front shows picture 0, behind picture 60 ({round.SliceFor(behind):0.0})");
            Check(Difference(one.pixels, two.pixels) > 0.02f, $"and the two differ: the cell's other side ({Difference(one.pixels, two.pixels):0.000} mean difference)");
            // Two people 12° apart round it: the quad faces each the same way, so only the picture differs.
            var p1 = center + Quaternion.AngleAxis(-6f, round.transform.up) * f * 1.5f;
            var p2 = center + Quaternion.AngleAxis(6f, round.transform.up) * f * 1.5f;
            var v1 = Render(round, p1, center);
            var v2 = Render(round, p2, center);
            float s1 = round.SliceFor(p1), s2 = round.SliceFor(p2);
            Check(Mathf.Abs(Mathf.DeltaAngle(s1 * 3f, s2 * 3f)) > 11f && Difference(v1.pixels, v2.pixels) > 0.005f,
                $"two people 12° apart each see their own picture (pictures {s1:0.0} and {s2:0.0}; {Difference(v1.pixels, v2.pixels):0.000} mean difference)");
        }
        Debug.Log("[Viewer] look-around test: views rendered");
    }

    struct View
    {
        public Color32[] pixels;
        public float middle, corners, facing;
        public bool solidMiddle => middle > 0.9f;
        public bool clearCorners => corners < 0.05f;
    }

    // Renders only the look-around quad from a camera there, looking at the centre: its alpha in the middle and at the
    // corners, and how squarely the quad faces the camera (after it has turned, for one all the way round).
    static View Render(LookAroundScreen look, Vector3 from, Vector3 at, int size = 256, float fieldOfView = 40f)
    {
        const int layer = 31;
        var go = new GameObject("Look-around test camera");
        var cam = go.AddComponent<Camera>();
        go.transform.position = from;
        go.transform.LookAt(at, Vector3.up);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.cullingMask = 1 << layer;
        cam.fieldOfView = fieldOfView;
        cam.nearClipPlane = 0.05f;
        int oldLayer = look.gameObject.layer;
        look.gameObject.layer = layer;
        var oldViewer = look.viewer;
        look.viewer = cam;
        look.SendMessage("LateUpdate");
        var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        var pixels = tex.GetPixels32();
        float Alpha(int x, int y) => pixels[y * size + x].a / 255f;
        var view = new View
        {
            pixels = pixels,
            middle = (Alpha(size / 2, size / 2) + Alpha(size / 2 - 8, size / 2) + Alpha(size / 2 + 8, size / 2)) / 3f,
            corners = (Alpha(2, 2) + Alpha(size - 3, 2) + Alpha(2, size - 3) + Alpha(size - 3, size - 3)) / 4f,
            facing = Vector3.Dot(-look.transform.forward, Vector3.ProjectOnPlane(from - look.transform.position, look.transform.up).normalized),
        };
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Object.Destroy(tex);
        Object.Destroy(go);
        look.gameObject.layer = oldLayer;
        look.viewer = oldViewer;
        return view;
    }

    // How much neighbouring pixels differ in the middle half of a square picture: a double image (two pictures faded
    // together) is softer than one picture.
    static float Sharpness(Color32[] p, int size)
    {
        double sum = 0;
        int n = 0;
        for (int y = size / 4; y < size * 3 / 4; y++)
            for (int x = size / 4; x < size * 3 / 4; x++)
            {
                var a = p[y * size + x];
                var b = p[y * size + x + 1];
                // Squared, so one sharp edge counts for more than the same edge shown twice at half strength (a fade).
                double d = (System.Math.Abs(a.r - b.r) + System.Math.Abs(a.g - b.g) + System.Math.Abs(a.b - b.b)) / 765.0;
                sum += d * d;
                n++;
            }
        return (float)(sum / n);
    }

    static void SavePng(Color32[] p, int size, string path)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(p);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static float Difference(Color32[] a, Color32[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++)
            sum += (System.Math.Abs(a[i].r - b[i].r) + System.Math.Abs(a[i].g - b[i].g) + System.Math.Abs(a[i].b - b[i].b)) / 765.0;
        return (float)(sum / a.Length);
    }
}
