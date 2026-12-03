using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tunnel > Figure > Test High Jump (in Play mode, SampleScene): calls up a figure with the TS Menu's New figure
/// button, then has it jump twice, once from the words "figure, high jump!" (as the headset's speech recognizer would
/// pass them) and once from the TS Menu's Figure high jump button, and checks the jump: the bar shows, the hips rise
/// over it, the feet don't sink into the floor, the figure ends up past the bar facing back the way it came, the stick
/// is ignored meanwhile, and everything is put back afterwards. Works not connected and with this Editor hosting.
/// With <see cref="snapshots"/> set to a folder, it also saves a side view of every key pose there, to compare with
/// Muybridge's photographs.
/// </summary>
static class FigureMotionEditorTests
{
    /// <summary>The last result, for whoever ran it from a script.</summary>
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    const int k_SnapshotLayer = 31;

    /// <summary>A folder to save a side view of every key pose to during the first jump (null: none).</summary>
    public static string snapshots;

    [MenuItem("Tunnel/Figure/Test High Jump (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Figure] enter Play mode in SampleScene first, then run Tunnel > Figure > Test High Jump");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Figure] PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Figure] high jump test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        var made = new List<GameObject>();
        var body = Body(Check, made);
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

    static IEnumerator Body(System.Action<bool, string> Check, List<GameObject> made)
    {
        // Nothing to jump yet: the words do nothing.
        foreach (var f in TunnelFigure.all.ToList())
            made.Add(f.gameObject); // (figures left over are cleared at the end too)
        bool none = TunnelFigure.all.Count == 0;
        if (none)
            Check(!FigureVoice.Heard("figure high jump", "test"), "\"figure high jump\" with no figure in the tunnel does nothing");

        // A figure, from the TS Menu's New figure button (on the host when shared).
        var menu = Object.FindObjectsByType<TunnelMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        Check(menu != null, "the scene has a TS Menu");
        if (menu == null)
            yield break;
        var newFigure = (Button)typeof(TunnelMenu).GetField("m_NewFigureButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(menu);
        int before = TunnelFigure.all.Count;
        newFigure.onClick.Invoke();
        for (int i = 0; i < 60 && TunnelFigure.all.Count == before; i++)
            yield return null;
        Check(TunnelFigure.all.Count > before, "New figure called up a figure");
        if (TunnelFigure.all.Count == before)
            yield break;
        var figure = TunnelFigure.all[^1];
        made.Add(figure.gameObject);
        var player = figure.GetComponent<FigureMotionPlayer>();
        Check(player != null && player.Find("high jump") != null, "the figure knows the high jump");
        if (player == null || player.Find("high jump") == null)
            yield break;
        // Let it settle on whatever is under it.
        for (int i = 0; i < 30; i++)
            yield return null;

        Check(!FigureVoice.Heard("figure walk around", "test"), "\"figure walk around\" isn't a command");
        Check(!FigureVoice.Heard("high jump", "test"), "\"high jump\" without \"figure\" isn't a command");

        // First jump: the words.
        Check(FigureVoice.Heard("Figure, high jump!", "test"), "\"Figure, high jump!\" is heard as the command");
        yield return Jump(Check, figure, player, "said", snapshots);

        // Second jump: the TS Menu's button.
        var button = Object.FindObjectsByType<FigureMotionButton>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        Check(button != null, "the TS Menu has the Figure high jump button");
        if (button == null)
            yield break;
        button.Press();
        yield return Jump(Check, figure, player, "button", null);
    }

    static IEnumerator Jump(System.Action<bool, string> Check, TunnelFigure figure, FigureMotionPlayer player, string how, string snapshotFolder)
    {
        var motion = player.Find("highjump");
        var start = figure.transform.position;
        var startForward = Vector3.ProjectOnPlane(figure.transform.forward, Vector3.up).normalized;
        float h = figure.height;
        var anim = figure.GetComponentInChildren<Animator>();
        var body = anim.transform;
        var bodyLocal = body.localPosition;
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var feet = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }
            .Select(anim.GetBoneTransform).Where(t => t != null).ToArray();
        float restLowest = feet.Min(t => t.position.y) - start.y;
        // What has to clear the bar: the knees, ankles and toes, and the hips.
        var limbs = new[] { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.Hips }.Select(anim.GetBoneTransform).Where(t => t != null).ToArray();

        for (int i = 0; i < 30 && !player.playing; i++)
            yield return null;
        Check(player.playing, $"{how}: the jump starts");
        if (!player.playing)
            yield break;
        var bar = figure.transform.Find("High Jump Bar");
        Check(bar != null && bar.gameObject.activeSelf, $"{how}: the bar appears");
        float barTop = motion.barHeight * h;

        Camera camera = null;
        var layers = new Dictionary<Transform, int>();
        RenderTexture target = null;
        int nextKey = 0;
        if (snapshotFolder != null)
        {
            Directory.CreateDirectory(snapshotFolder);
            camera = new GameObject("High Jump Test Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = h * 1.0f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.15f, 0.15f, 0.15f);
            camera.nearClipPlane = 0.01f;
            target = new RenderTexture(480, 480, 24);
            camera.targetTexture = target;
            camera.enabled = false;
            // Only the figure and its bar, on a layer of their own while the pictures are taken.
            foreach (var t in figure.GetComponentsInChildren<Transform>(true))
                layers[t] = t.gameObject.layer;
            foreach (var t in layers.Keys)
                t.gameObject.layer = k_SnapshotLayer;
            camera.cullingMask = 1 << k_SnapshotLayer;
        }

        float peak = 0f, lowest = float.MaxValue, peakAt = 0f, overBar = float.MaxValue;
        string overBarWhat = "";
        float startedAt = Time.time;
        bool stickIgnored = true;
        while (player.playing && Time.time - startedAt < motion.duration + 2f)
        {
            yield return new WaitForEndOfFrame();
            float hipsUp = hips.position.y - start.y;
            if (hipsUp > peak)
            {
                peak = hipsUp;
                peakAt = player.elapsed;
            }
            lowest = Mathf.Min(lowest, feet.Min(t => t.position.y) - start.y - restLowest);
            float barAt = motion.barForward * h;
            foreach (var limb in limbs)
                if (Mathf.Abs(Vector3.Dot(limb.position - start, startForward) - barAt) < 0.06f * h && limb.position.y - start.y < overBar)
                {
                    overBar = limb.position.y - start.y;
                    overBarWhat = $"{limb.name} at {player.elapsed:F2} s";
                }
            if (Vector3.Distance(figure.transform.position, start) > 0.01f * h && player.playing)
                stickIgnored = false;
            if (camera != null && nextKey < motion.keys.Count && player.elapsed >= motion.keys[nextKey].time)
            {
                // From the figure's right side, as Muybridge's side camera saw the jumper, framing the path.
                var right = Vector3.Cross(Vector3.up, startForward);
                var middle = start + startForward * (1.45f * h) + Vector3.up * (0.75f * h);
                camera.orthographicSize = h * 1.6f;
                camera.aspect = 1f;
                camera.transform.SetPositionAndRotation(middle + right * (4f * h), Quaternion.LookRotation(-right, Vector3.up));
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(snapshotFolder, $"key{nextKey:00}.png"), picture.EncodeToPNG());
                Object.Destroy(picture);
                nextKey++;
            }
        }
        foreach (var pair in layers)
            if (pair.Key != null)
                pair.Key.gameObject.layer = pair.Value;
        if (camera != null)
        {
            Object.Destroy(camera.gameObject);
            target.Release();
        }
        Check(!player.playing, $"{how}: the jump ends ({Time.time - startedAt:F2} s; the move is {motion.duration:F2} s)");
        Check(stickIgnored, $"{how}: the figure itself stays put during the jump (only its body moves)");
        Check(peak > barTop, $"{how}: the hips rise over the bar ({peak / h:F2} heights at {peakAt:F2} s; the bar is {motion.barHeight:F2})");
        // (the joints, so with room for the sole under the ankle and toes)
        Check(overBar > barTop + 0.03f * h, $"{how}: the legs clear the bar (lowest joint {overBar / h:F2} heights up, {overBarWhat}; the bar is {motion.barHeight:F2})");
        Check(lowest > -0.03f * h, $"{how}: the feet stay out of the floor (lowest {lowest / h * 100f:F1}% of its height below where they stand)");
        // Let the network bring it, then look where it ended up.
        for (int i = 0; i < 20; i++)
            yield return null;
        float travel = motion.keys.Max(k => k.forward) * h;
        var moved = figure.transform.position - start;
        float along = Vector3.Dot(moved, startForward);
        Check(Mathf.Abs(along - travel) < 0.05f * travel, $"{how}: it lands {along:F3} m on, past the bar (the move goes {travel:F3} m)");
        float facing = Vector3.Angle(Vector3.ProjectOnPlane(figure.transform.forward, Vector3.up), -startForward);
        Check(facing < 3f, $"{how}: it ends facing back toward the bar ({facing:F1}° off)");
        Check(Vector3.Distance(body.localPosition, bodyLocal) < 1e-4f, $"{how}: its body is back in place on the figure");
        Check(bar == null || !bar.gameObject.activeSelf, $"{how}: the bar is gone");
        Check(Mathf.Abs(figure.transform.position.y - start.y) < 0.02f * h, $"{how}: it stands at the height it started");
    }
}
