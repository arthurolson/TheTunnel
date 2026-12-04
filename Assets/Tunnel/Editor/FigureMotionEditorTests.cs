using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tunnel > Figure > Test Moves (in Play mode, SampleScene): calls up a figure with the TS Menu's New figure button,
/// checks that the Figure moves list opens beside the menu with a button per move (and says when the microphone is
/// off), then has the figure do each move twice, once from the words (as the headset's speech recognizer would pass
/// them: "Figure, high jump!", "figure broad jump") and once from the move's button in the list, and checks each jump:
/// for the high jump the bar shows, the hips and legs clear it, it ends past the bar facing back; for the broad jump
/// both feet leave the ground, it lands as far on as the move goes, facing the way it started, standing as in the first
/// photograph; for both the feet don't sink into the floor, the stick is ignored meanwhile and everything is put back.
/// Works not connected and with this Editor hosting. With <see cref="snapshots"/> set to a folder, it also saves a side
/// view of every key pose there (one folder per move), to compare with Muybridge's photographs.
/// </summary>
static class FigureMotionEditorTests
{
    /// <summary>The last result, for whoever ran it from a script.</summary>
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    const int k_SnapshotLayer = 31;

    /// <summary>A folder to save a side view of every key pose to during the first jump of each move (null: none).</summary>
    public static string snapshots;

    [MenuItem("Tunnel/Figure/Test Moves (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Figure] enter Play mode in SampleScene first, then run Tunnel > Figure > Test Moves");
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
        var report = new StringBuilder($"[Figure] moves test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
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

    const System.Reflection.BindingFlags k_Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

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
        var menuPanel = menu.transform.Find("Menu Panel");
        Check(menuPanel != null && menuPanel.Find("Figure Jump Button") == null, "the TS Menu itself has no Figure high jump button any more");
        var moves = (FigureMoveMenu)typeof(TunnelMenu).GetField("m_FigureMoves", k_Private).GetValue(menu);
        Check(moves != null, "the TS Menu has a Figure moves list");
        if (moves == null)
            yield break;
        if (moves.shown) // (left open by someone)
        {
            moves.closeButton.onClick.Invoke();
            for (int i = 0; i < 30 && moves.shown; i++)
                yield return null;
        }
        Check(!moves.shown, "the Figure moves list is hidden before New figure is pressed");
        var newFigure = (Button)typeof(TunnelMenu).GetField("m_NewFigureButton", k_Private).GetValue(menu);
        int before = TunnelFigure.all.Count;
        newFigure.onClick.Invoke();
        for (int i = 0; i < 60 && (TunnelFigure.all.Count == before || !moves.shown); i++)
            yield return null;
        Check(TunnelFigure.all.Count > before, "New figure called up a figure");
        Check(moves.shown && menuPanel.gameObject.activeInHierarchy, "New figure opened the Figure moves list beside the TS Menu");
        if (TunnelFigure.all.Count == before)
            yield break;
        var figure = TunnelFigure.all[^1];
        made.Add(figure.gameObject);
        var player = figure.GetComponent<FigureMotionPlayer>();
        Check(player != null && player.Find("high jump") != null && player.Find("broad jump") != null, "the figure knows the high jump and the broad jump");
        if (player == null || player.Find("high jump") == null || player.Find("broad jump") == null)
            yield break;
        var buttons = moves.GetComponentsInChildren<FigureMotionButton>(true);
        FigureMotionButton ButtonFor(string motion) => buttons.FirstOrDefault(b => (string)typeof(FigureMotionButton).GetField("m_Motion", k_Private).GetValue(b) == motion);
        Check(buttons.Length == player.motions.Count && ButtonFor("highjump") != null && ButtonFor("broadjump") != null,
            $"the list has a button for each move ({string.Join(", ", buttons.Select(b => b.GetComponentInChildren<TMPro.TMP_Text>().text))})");
        // Let it settle on whatever is under it, and the list fill in its line.
        for (int i = 0; i < 40; i++)
            yield return null;
        var status = moves.Status();
        Check(status.Contains("\"figure high jump\"") && status.Contains("\"figure broad jump\""), $"the list says what to say: {status}");
        // With the microphone off (as the recognizer reports it), the list says so.
        var voice = Object.FindAnyObjectByType<FigureVoice>();
        var unavailable = typeof(FigureVoice).GetField("m_Unavailable", k_Private);
        if (voice != null)
        {
            unavailable.SetValue(voice, "no microphone permission");
            status = moves.Status();
            unavailable.SetValue(voice, "");
            Check(status.Contains("microphone is off"), $"with the microphone off, the list says so: {status}");
        }
        else
            Check(false, "there is a FigureVoice");

        Check(!FigureVoice.Heard("figure walk around", "test"), "\"figure walk around\" isn't a command");
        Check(!FigureVoice.Heard("high jump", "test"), "\"high jump\" without \"figure\" isn't a command");

        // The silent listener's grammar and results (Vosk on the headset).
        string grammar = FigureVoice.Grammar(player.motions);
        Check(grammar.Contains("\"figure high jump\"") && grammar.Contains("\"figure broad jump\"") && grammar.Contains("\"[unk]\"")
            && !grammar.Contains("highjump"), $"the speech engine listens for the moves' phrases: {grammar}");
        Check(FigureVoice.ResultWords("{\n  \"text\" : \"figure broad jump\"\n}") == "figure broad jump"
            && FigureVoice.ResultWords("{\n  \"partial\" : \"figure [unk]\"\n}") == "figure"
            && FigureVoice.ResultWords("{\n  \"text\" : \"\"\n}") == "", "Vosk's results are read");

        // The high jump: the words, then its button.
        Check(FigureVoice.Heard("Figure, high jump!", "test"), "\"Figure, high jump!\" is heard as the command");
        yield return Jump(Check, figure, player, "highjump", "said", snapshots != null ? Path.Combine(snapshots, "highjump") : null);
        ButtonFor("highjump").Press();
        yield return Jump(Check, figure, player, "highjump", "button", null);

        // The broad jump: the words, then its button.
        Check(FigureVoice.Heard("figure broad jump", "test"), "\"figure broad jump\" is heard as the command");
        yield return Jump(Check, figure, player, "broadjump", "said", snapshots != null ? Path.Combine(snapshots, "broadjump") : null);
        ButtonFor("broadjump").Press();
        yield return Jump(Check, figure, player, "broadjump", "button", null);

        // Close: the list goes, the TS Menu stays.
        moves.closeButton.onClick.Invoke();
        for (int i = 0; i < 30 && moves.shown; i++)
            yield return null;
        Check(!moves.shown && menuPanel.gameObject.activeInHierarchy, "Close hides the Figure moves list and leaves the TS Menu open");
    }

    static IEnumerator Jump(System.Action<bool, string> Check, TunnelFigure figure, FigureMotionPlayer player, string motionName, string how, string snapshotFolder)
    {
        var motion = player.Find(motionName);
        how = $"{motion.phrases[0]}, {how}";
        bool hasBar = motion.barHeight > 0f;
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
        if (hasBar)
            Check(bar != null && bar.gameObject.activeSelf, $"{how}: the bar appears");
        else
            Check(bar == null || !bar.gameObject.activeSelf, $"{how}: no bar");
        float barTop = motion.barHeight * h;

        Camera camera = null;
        var layers = new Dictionary<Transform, int>();
        RenderTexture target = null;
        int nextKey = 0;
        if (snapshotFolder != null)
        {
            Directory.CreateDirectory(snapshotFolder);
            camera = new GameObject("Figure Moves Test Camera").AddComponent<Camera>();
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
        // Both feet off the ground (the highest the lower foot gets), and how far the toes slide while it gets ready: from
        // when it has eased into the move (its own stance has the feet apart, the move's together) until it pushes off.
        float flight = 0f, flightAt = 0f, slide = 0f, slideAt = 0f;
        var slides = new StringBuilder();
        float nextSlideLog = motion.blendIn;
        int flying = motion.keys.FindIndex(k => k.airborne > 0f);
        float takeoff = flying > 0 ? motion.keys[flying - 1].time : 0f;
        var toes = new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes }.Select(anim.GetBoneTransform).Where(t => t != null).ToArray();
        float[] toesStart = null;
        // The hands at the end (the broad jump ends standing as in its first photograph, arms up).
        var hands = new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand }.Select(anim.GetBoneTransform).Where(t => t != null).ToArray();
        var head = anim.GetBoneTransform(HumanBodyBones.Head);
        float handsOverHead = float.MinValue;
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
            float lowFoot = feet.Min(t => t.position.y) - start.y - restLowest;
            lowest = Mathf.Min(lowest, lowFoot);
            if (lowFoot > flight)
            {
                flight = lowFoot;
                flightAt = player.elapsed;
            }
            if (takeoff > 0f && player.elapsed >= motion.blendIn && toesStart == null)
                toesStart = toes.Select(t => Vector3.Dot(t.position - start, startForward)).ToArray();
            if (toesStart != null && player.elapsed < takeoff - 0.1f)
                for (int i = 0; i < toes.Length; i++)
                {
                    float s = Mathf.Abs(Vector3.Dot(toes[i].position - start, startForward) - toesStart[i]);
                    if (s > slide)
                    {
                        slide = s;
                        slideAt = player.elapsed;
                    }
                    if (i == 0 && player.elapsed >= nextSlideLog)
                    {
                        nextSlideLog += 0.1f;
                        slides.Append($" {player.elapsed:F1}:{(Vector3.Dot(toes[0].position - start, startForward) - toesStart[0]) / h:F2}/{(toes.Length > 1 ? (Vector3.Dot(toes[1].position - start, startForward) - toesStart[1]) / h : 0f):F2}");
                    }
                }
            if (player.elapsed > motion.lastKeyTime - 0.05f && player.elapsed <= motion.lastKeyTime && head != null && hands.Length > 0)
                handsOverHead = hands.Min(t => t.position.y) - head.position.y;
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
                float pathMiddle = motion.keys.Max(k => k.forward) * 0.5f;
                var middle = start + startForward * (pathMiddle * h) + Vector3.up * (0.75f * h);
                camera.orthographicSize = h * Mathf.Max(1.2f, pathMiddle + 0.3f);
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
        if (hasBar)
        {
            Check(peak > barTop, $"{how}: the hips rise over the bar ({peak / h:F2} heights at {peakAt:F2} s; the bar is {motion.barHeight:F2})");
            // (the joints, so with room for the sole under the ankle and toes)
            Check(overBar > barTop + 0.03f * h, $"{how}: the legs clear the bar (lowest joint {overBar / h:F2} heights up, {overBarWhat}; the bar is {motion.barHeight:F2})");
        }
        else
        {
            Check(flight > 0.08f * h, $"{how}: both feet leave the ground ({flight / h:F2} heights up at {flightAt:F2} s)");
            Check(slide < 0.1f * h, $"{how}: the feet stay put while it gets ready (toes slide {slide / h:F2} heights, most at {slideAt:F2} s;{slides})");
            Check(handsOverHead > 0f, $"{how}: it ends standing as in the first photograph, arms up (hands {handsOverHead / h:F2} heights over the head)");
        }
        Check(lowest > -0.03f * h, $"{how}: the feet stay out of the floor (lowest {lowest / h * 100f:F1}% of its height below where they stand)");
        // Let the network bring it, then look where it ended up.
        for (int i = 0; i < 20; i++)
            yield return null;
        float travel = motion.keys.Max(k => k.forward) * h;
        var moved = figure.transform.position - start;
        float along = Vector3.Dot(moved, startForward);
        Check(Mathf.Abs(along - travel) < 0.05f * travel, $"{how}: it lands {along:F3} m on (the move goes {travel:F3} m)");
        var endFacing = Quaternion.AngleAxis(motion.keys[^1].turn, Vector3.up) * startForward;
        float facing = Vector3.Angle(Vector3.ProjectOnPlane(figure.transform.forward, Vector3.up), endFacing);
        Check(facing < 3f, $"{how}: it ends facing {(Mathf.Abs(motion.keys[^1].turn) > 90f ? "back the way it came" : "the way it started")} ({facing:F1}° off)");
        Check(Vector3.Distance(body.localPosition, bodyLocal) < 1e-4f, $"{how}: its body is back in place on the figure");
        Check(bar == null || !bar.gameObject.activeSelf, $"{how}: the bar is gone");
        Check(Mathf.Abs(figure.transform.position.y - start.y) < 0.02f * h, $"{how}: it stands at the height it started");
    }
}
