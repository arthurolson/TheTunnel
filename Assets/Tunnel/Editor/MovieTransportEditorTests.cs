using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the 3D movies' controls on the box (see <see cref="TunnelMovieTransport"/>) and the smaller movie menu, in
/// Play mode:
/// <list type="bullet">
/// <item>the movie menu has no picker row and no New movie / Match size / Delete row, nor Start, Pause, Play or Play
/// again rows (the movie is chosen in TS Menu > Content > 3D movies and played from the box);</item>
/// <item>on a free box the strip of video buttons stands at the box's right as whoever looks at it sees it, facing
/// them, with the Turn slider under the box, and both follow the box when it moves;</item>
/// <item>on a mixed reality box set into a wall the strip lies flat on the wall right of the opening, facing into the
/// tunnel, level with the menu on the wall left of it;</item>
/// <item>moved before Start, the Ribosome's Step is where ▶ starts from; ⏸ pauses and ▶ goes on; ◄◄ and ►► step the
/// shared Speed; paused, the Step slider moves the ribosome there and it stays, and ▶ goes on from there;</item>
/// <item>the Turn slider on the box turns the ribosome round;</item>
/// <item>paused, the spring close up's Spring slider moves the spring there and it stays; ▶ goes on from there.</item>
/// </list>
/// Runs from Tunnel > Movie > Test Box Controls (in Play mode); logs PASS or FAIL with the tag [Movie].
/// </summary>
static class MovieTransportEditorTests
{
    const BindingFlags k_Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, k_Flags)?.GetValue(target);

    static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, k_Flags)?.Invoke(target, args);

    [MenuItem("Tunnel/Movie/Test Box Controls (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Movie] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Box Controls");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Movie] Box controls test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Movie] Box controls test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        var made = new System.Collections.Generic.List<GameObject>();
        var controls = new System.Collections.Generic.List<TunnelMovieTransport>();
        var body = Body(Check, made, controls, shared);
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
        {
            if (go == null)
                continue;
            if (go.TryGetComponent(out TunnelContainer c) && c.isSetInWall)
                c.SetMixedReality(false);
            if (go.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned)
                networkObject.Despawn(true);
            else
                Object.Destroy(go);
        }
        yield return Frames(3);
        Check(controls.Count > 0 && controls.All(t => t == null), "and the controls on the box go when the box goes");
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    static IEnumerator Frames(int n)
    {
        int until = Time.frameCount + n;
        float end = Time.realtimeSinceStartup + 30f;
        while (Time.frameCount < until && Time.realtimeSinceStartup < end)
            yield return null;
    }

    // Waits up to 'seconds' (a frame counts 0.1 s at most) until 'done' is true; never longer than two minutes by the clock.
    static IEnumerator Until(System.Func<bool> done, float seconds, System.Action each = null)
    {
        float ran = 0f, end = Time.realtimeSinceStartup + 120f;
        int frame = Time.frameCount;
        while (ran < seconds && Time.realtimeSinceStartup < end && !done())
        {
            yield return null;
            if (Time.frameCount == frame)
                continue;
            frame = Time.frameCount;
            ran += Mathf.Min(Time.deltaTime, 0.1f);
            each?.Invoke();
        }
    }

    static IEnumerator Body(System.Action<bool, string> Check, System.Collections.Generic.List<GameObject> made,
        System.Collections.Generic.List<TunnelMovieTransport> controls, bool shared)
    {
        // The menu's rows that are gone.
        var gone = new[] { "m_ScenarioRow", "m_PrevMovieButton", "m_NextMovieButton", "m_NewMovieRow", "m_MatchSizeRow", "m_DeleteMovieRow",
            "m_StartRow", "m_PauseRow", "m_PlayRow", "m_PlayAgainRow" };
        var left = gone.Where(n => typeof(TunnelMoviePanel).GetField(n, k_Flags) != null).ToList();
        Check(left.Count == 0, "the movie menu has no picker, New movie, Match size, Delete, Start, Pause, Play or Play again rows"
            + (left.Count > 0 ? $" (still: {string.Join(", ", left)})" : ""));

        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var head = Camera.main != null ? Camera.main.transform : null;
        if (registry == null || registry.containerBox == null || head == null)
        {
            Check(false, "a container box and a camera to test with");
            yield break;
        }

        // A free box, 1.2 m in front of the head, turned a little.
        var ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        var box = Object.Instantiate(registry.containerBox, head.position + ahead * 1.2f, Quaternion.Euler(0f, 30f, 0f));
        made.Add(box);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        container.Resize(Vector3.one * 0.45f);
        yield return null;
        var movie = container.movie;
        var ribosome = box.GetComponent<TunnelRibosome>();
        if (movie == null || ribosome == null)
        {
            Check(false, "the box has its movie and the ribosome");
            yield break;
        }
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.RibosomeAssembly);
        yield return Until(() => ribosome.shown != null, 3f);
        yield return Frames(5);
        var panel = movie.panel;
        var transport = panel != null ? panel.transport : null;
        if (transport == null)
        {
            Check(false, "the movie menu has its controls on the box (rebuild with Tunnel > Movie > Build Movie Panel)");
            yield break;
        }
        controls.Add(transport);
        Check(transport.movie == movie && transport.transform.parent == null && transport.strip.gameObject.activeInHierarchy && transport.turnStrip.gameObject.activeInHierarchy,
            "choosing Ribosome assembly brings out the strip of video buttons and the Turn slider, set free of the menu");

        // Where they are, as the head sees them.
        var toHead = head.position - box.transform.position;
        toHead.y = 0f;
        toHead.Normalize();
        var theirRight = Vector3.Cross(toHead, Vector3.up).normalized;
        float stripRight = Vector3.Dot(transport.strip.position - box.transform.position, theirRight);
        float menuRight = Vector3.Dot(panel.transform.position - box.transform.position, theirRight);
        Check(stripRight > 0.2f && menuRight < -0.2f, $"the strip is at the box's right as the head sees it ({stripRight * 100f:0} cm), the menu at its left ({menuRight * 100f:0} cm)");
        Check(Vector3.Angle(transport.strip.forward, -toHead) < 5f, "the strip faces the head");
        float turnBelow = box.transform.position.y - transport.turnStrip.position.y;
        Check(turnBelow > 0.2f && Mathf.Abs(Vector3.Dot(transport.turnStrip.position - box.transform.position, theirRight)) < 0.05f,
            $"the Turn slider is under the box's front ({turnBelow * 100f:0} cm below its middle)");
        var stripWas = transport.strip.position;
        var moveBy = Vector3.up * 0.3f;
        box.transform.position += moveBy;
        if (box.TryGetComponent(out Rigidbody boxBody))
            boxBody.position = box.transform.position;
        yield return Frames(3);
        Check(Vector3.Distance(transport.strip.position, stripWas + moveBy) < 0.01f, "they follow the box when it moves");

        // Before Start: the Step slider sets where ▶ starts from.
        var ribosomeMenu = panel.transform.Find("Ribosome Menu");
        var stepSlider = ribosomeMenu != null ? ribosomeMenu.GetComponentsInChildren<Slider>(true).FirstOrDefault() : null;
        Check(stepSlider != null && ribosomeMenu.GetComponentsInChildren<Slider>(true).Length == 1, "the Ribosome menu has only its Step slider");
        if (stepSlider != null)
            stepSlider.value = 3f;
        else
            ribosome.Set(TunnelRibosome.Setting.Step, 3);
        yield return Frames(3);
        Check(movie.state == TunnelMovie.State.Ready && ribosome.step == 3, "before Start, the Step slider moves it to step 3");
        Field<Button>(transport, "m_PlayButton").onClick.Invoke();
        yield return Frames(2);
        Check(movie.state == TunnelMovie.State.Playing && ribosome.step == 3, $"▶ starts it from step 3 ({movie.message})");

        // ⏸ then ▶.
        Field<Button>(transport, "m_PauseButton").onClick.Invoke();
        yield return Frames(2);
        Check(movie.state == TunnelMovie.State.Paused, "⏸ pauses it");
        transport.Refresh();
        Check(Field<Button>(transport, "m_PlayButton").interactable && !Field<Button>(transport, "m_PauseButton").interactable, "paused, ▶ can be pressed and ⏸ can't");
        Field<Button>(transport, "m_PlayButton").onClick.Invoke();
        yield return Frames(2);
        Check(movie.state == TunnelMovie.State.Playing, "▶ goes on");
        transport.Refresh();
        Check(!Field<Button>(transport, "m_PlayButton").interactable && Field<Button>(transport, "m_PauseButton").interactable, "playing, ⏸ can be pressed and ▶ can't");

        // ◄◄ and ►►.
        int speed = ribosome.Get(TunnelRibosome.Setting.Speed);
        Field<Button>(transport, "m_SlowerButton").onClick.Invoke();
        yield return Frames(2);
        int slower = ribosome.Get(TunnelRibosome.Setting.Speed);
        Field<Button>(transport, "m_FasterButton").onClick.Invoke();
        Field<Button>(transport, "m_FasterButton").onClick.Invoke();
        yield return Frames(2);
        int faster = ribosome.Get(TunnelRibosome.Setting.Speed);
        transport.Refresh();
        Check(slower == speed - 10 && faster == speed + 10 && transport.speedShown == $"{faster}%",
            $"◄◄ slows it ({speed}% to {slower}%), ►► twice speeds it up ({faster}%), and the strip shows {transport.speedShown}");

        // Paused, the Step slider moves it and it stays; ▶ goes on from there.
        Field<Button>(transport, "m_PauseButton").onClick.Invoke();
        yield return Frames(2);
        int scrubTo = Mathf.Min(ribosome.step + 3, TunnelRibosome.steps - 4);
        if (stepSlider != null)
            stepSlider.value = scrubTo;
        else
            ribosome.Set(TunnelRibosome.Setting.Step, scrubTo);
        var order = TunnelRibosome.order;
        yield return Until(() => order.Take(scrubTo).All(p => ribosome.ShownHeld(p) >= 1f), 9f);
        Check(movie.state == TunnelMovie.State.Paused && ribosome.step == scrubTo && order.Take(scrubTo).All(p => ribosome.ShownHeld(p) >= 1f),
            $"paused, the Step slider at {scrubTo} lands the proteins up to it, and it stays paused");
        yield return new WaitForSecondsRealtime(1.5f);
        Check(movie.state == TunnelMovie.State.Paused && ribosome.step == scrubTo, "and it stays at that step");
        ribosome.Set(TunnelRibosome.Setting.Speed, 100);
        int lowest = int.MaxValue;
        Field<Button>(transport, "m_PlayButton").onClick.Invoke();
        yield return Until(() => ribosome.step > scrubTo, 15f, () => lowest = Mathf.Min(lowest, ribosome.step));
        Check(movie.state == TunnelMovie.State.Playing && ribosome.step > scrubTo && lowest >= scrubTo,
            $"▶ goes on from step {scrubTo} (step {ribosome.step} now, never back below it)");

        // The Turn slider on the box.
        var root = ribosome.shown != null ? ribosome.shown.transform : null;
        var turnBefore = root != null ? root.rotation : Quaternion.identity;
        ribosome.Set(TunnelRibosome.Setting.Turn, 0);
        yield return Frames(2);
        turnBefore = root != null ? root.rotation : Quaternion.identity;
        transport.turnSlider.value = 90f;
        yield return Until(() => root != null && Quaternion.Angle(root.rotation, turnBefore) > 89f, 3f);
        transport.Refresh();
        var turnText = Field<TMPro.TMP_Text>(transport, "m_TurnText");
        Check(ribosome.Get(TunnelRibosome.Setting.Turn) == 90 && root != null && Mathf.Abs(Quaternion.Angle(root.rotation, turnBefore) - 90f) < 1f
            && turnText != null && turnText.text == "Turn: 90°", "the Turn slider under the box turns the ribosome round by 90°");

        // The spring close up: paused, the Spring slider moves it there and it stays; ▶ goes on from there.
        var spring = box.GetComponent<TunnelSpring>();
        if (spring != null)
        {
            movie.SetMovie(MovieDefinition.SpikeSpring);
            yield return Until(() => spring.shownRoot != null, 3f);
            yield return Frames(5);
            var springMenu = panel.transform.Find("Spring Menu");
            var springSliders = springMenu != null ? springMenu.GetComponentsInChildren<Slider>(true) : new Slider[0];
            Check(springSliders.Length == 2 && transport.turnStrip.gameObject.activeInHierarchy, "the Spring menu has Prolines and Spring; Turn is on the box");
            spring.Set(TunnelSpring.Setting.Speed, TunnelSpring.k_MaxSpeed);
            transport.Play();
            yield return Frames(3);
            transport.Pause();
            yield return Frames(2);
            Check(movie.state == TunnelMovie.State.Paused, "the spring movie started and paused");
            if (springSliders.Length == 2)
                springSliders[1].value = 60f;
            else
                spring.SetByHand(TunnelSpring.Setting.Spring, 60);
            yield return Until(() => Mathf.Abs(spring.shown.spring - 0.6f) < 0.01f, 4f);
            Check(movie.state == TunnelMovie.State.Paused && spring.Get(TunnelSpring.Setting.Spring) == 60 && Mathf.Abs(spring.shown.spring - 0.6f) < 0.01f && spring.shed >= 1f,
                $"paused, the Spring slider at 60% moves the spring there (shown {spring.shown.spring * 100f:0}%), S1 gone");
            yield return new WaitForSecondsRealtime(1f);
            Check(spring.Get(TunnelSpring.Setting.Spring) == 60, "and it stays there");
            int least = 100;
            transport.Play();
            yield return Until(() => spring.Get(TunnelSpring.Setting.Spring) >= 90, 20f, () => least = Mathf.Min(least, spring.Get(TunnelSpring.Setting.Spring)));
            Check(movie.state == TunnelMovie.State.Playing && spring.Get(TunnelSpring.Setting.Spring) >= 90 && least >= 60,
                $"▶ goes on from 60% (at {spring.Get(TunnelSpring.Setting.Spring)}% now, never back below 60%)");
        }
        else
            Check(false, "the box carries the spring close up");

        // A mixed reality box set into the wall of the tunnel's first segment.
        var segments = TunnelSaveState.Segments();
        if (segments.Count == 0)
        {
            Check(false, "the scene has a tunnel segment for a box in its wall");
            yield break;
        }
        var frame = segments[0].transform;
        var wallGo = Object.Instantiate(registry.containerBox);
        made.Add(wallGo);
        if (shared && wallGo.TryGetComponent(out Unity.Netcode.NetworkObject wallNetwork))
            wallNetwork.Spawn(true);
        yield return null;
        var wallBox = wallGo.GetComponent<TunnelContainer>();
        wallBox.Resize(Vector3.one * 0.3f);
        yield return null;
        var pose = new Pose(frame.position + frame.rotation * new Vector3(segments[0].width * 0.5f - 0.2f, 1.2f, -1.0f), frame.rotation * Quaternion.Euler(0f, 90f, 0f));
        wallGo.transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (wallGo.TryGetComponent(out Rigidbody wallBody))
        {
            wallBody.position = pose.position;
            wallBody.rotation = pose.rotation;
        }
        wallBox.SetMixedReality(true);
        bool snapped = Call(wallBox, "TrySnapToWall") is bool b && b;
        yield return null;
        Check(snapped && wallBox.isSetInWall, "a mixed reality box set into the wall");
        var wallMovie = wallBox.movie;
        if (!wallBox.isSetInWall || wallMovie == null)
            yield break;
        wallMovie.SetControls(true);
        wallMovie.SetMovie(MovieDefinition.SpikeSpring);
        yield return Frames(5);
        var wallTransport = wallMovie.panel != null ? wallMovie.panel.transport : null;
        if (wallTransport == null)
        {
            Check(false, "the wall box's menu has its controls on the box");
            yield break;
        }
        controls.Add(wallTransport);
        var normal = wallBox.frontNormal;
        var wallRight = Vector3.Cross(normal, Vector3.up).normalized;
        float stripOnWall = Vector3.Dot(wallTransport.strip.position - wallGo.transform.position, wallRight);
        float menuOnWall = Vector3.Dot(wallMovie.panel.transform.position - wallGo.transform.position, wallRight);
        Check(stripOnWall > 0.1f && menuOnWall < -0.1f, $"set in a wall, the strip is right of the opening ({stripOnWall * 100f:0} cm), the menu left of it ({menuOnWall * 100f:0} cm)");
        Check(Vector3.Angle(wallTransport.strip.forward, -normal) < 1f && Mathf.Abs(Vector3.Dot(wallTransport.strip.position - wallMovie.panel.transform.position, normal)) < 0.005f,
            "flat on the wall, facing into the tunnel, level with the menu");
        Check(Vector3.Angle(wallTransport.turnStrip.forward, -normal) < 1f && wallTransport.turnStrip.position.y < wallGo.transform.position.y - 0.1f,
            "and the Turn slider flat on the wall under the opening");
    }
}
