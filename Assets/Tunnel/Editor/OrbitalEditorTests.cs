using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

/// <summary>
/// Checks the Atorvastatin orbitals movie (see <see cref="TunnelOrbitals"/>) in the Editor, not connected or with this
/// Editor hosting: the data (76 atoms, 234 orbitals, HOMO 106, Mol*'s grid); an orbital's values and its levels against
/// numbers worked out separately with numpy from the same formula (make_orbital_data.py's data); surfaces facing out;
/// then in a box: choosing the movie on the movie menu shows the molecule, its orbital and the orbital menu right of
/// the box; the menu's ◄ ►, HOMO, LUMO and both sliders change what is shown (and how long each takes); the turn (and
/// by an interactor); the menu carried by its bar, laid on a tunnel wall, and back beside the box after the controls
/// are hidden; Start
/// does nothing; another movie hides it all, and choosing it again brings back the same orbital.
/// Runs from Tunnel > Movie > Test Orbitals (in Play mode); logs PASS or FAIL with the tag [Orbital].
/// </summary>
static class OrbitalEditorTests
{
    const string k_DataPath = "Assets/Tunnel/Movie/Orbitals/Atorvastatin.bytes";

    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Movie/Test Orbitals (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Orbital] enter Play mode in SampleScene first, then run Tunnel > Movie > Test Orbitals");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Orbital] PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Orbital] Atorvastatin orbitals test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        GameObject box = null;
        var body = Body(report, Check, go => box = go);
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
        if (box != null)
        {
            if (box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned)
                networkObject.Despawn(true);
            else
                Object.Destroy(box);
        }
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    static IEnumerator Body(StringBuilder report, System.Action<bool, string> Check, System.Action<GameObject> made)
    {
        // The data, and the numbers numpy gives for the same formula (Mol*'s collocation, cutoff 0.0015).
        var d = OrbitalData.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(k_DataPath));
        Check(d != null && d.atoms.Length == 76 && d.bonds.Length == 79 && d.orbitals.Length == 234 && d.homo == 106,
            $"Atorvastatin: {d?.atoms.Length} atoms, {d?.bonds.Length} bonds, {d?.orbitals.Length} orbitals, HOMO {d?.homo}");
        Check(d.dims == new Vector3Int(75, 54, 51), $"Mol*'s grid: {d.dims} points, {d.delta.x:0.000} bohr apart");
        var values = new float[d.pointCount];
        var clock = Stopwatch.StartNew();
        d.Evaluate(106, values);
        long evaluate = clock.ElapsedMilliseconds;
        double sum = values.Sum(v => (double)v * v);
        int peak = 0;
        for (int i = 1; i < values.Length; i++)
            if (Mathf.Abs(values[i]) > Mathf.Abs(values[peak]))
                peak = i;
        Check(peak == d.IndexOf(40, 28, 27) && Mathf.Abs(values[peak] - 0.337358f) < 1e-3f,
            $"HOMO's largest value {values[peak]:0.000000} at the point numpy finds (0.337358), worked out in {evaluate} ms");
        Check(Mathf.Abs((float)sum - 30.481287f) < 0.03f && Mathf.Abs(values[d.IndexOf(37, 27, 25)] - 0.209062f) < 1e-3f,
            $"sum of squares {sum:0.0000} (numpy 30.4813), value at (37, 27, 25) {values[d.IndexOf(37, 27, 25)]:0.000000} (numpy 0.209062)");
        var (positive, negative) = OrbitalData.IsoValues(values);
        Check(Mathf.Abs(positive - 0.053616f) < 0.001f && Mathf.Abs(negative + 0.053811f) < 0.001f,
            $"Mol*'s levels for the HOMO: +{positive:0.00000} / {negative:0.00000} (numpy +0.05362 / -0.05381)");
        var lowest = new float[d.pointCount];
        d.Evaluate(0, lowest);
        var (p0, n0) = OrbitalData.IsoValues(lowest);
        Check(float.IsNaN(p0) && Mathf.Abs(n0 + 0.172255f) < 0.002f, $"orbital 0 has one phase: +{p0} / {n0:0.00000} (numpy none / -0.17226)");

        clock.Restart();
        var surface = d.Surface(values, positive, 1);
        long extract = clock.ElapsedMilliseconds;
        int outward = 0, triangles = surface.triangles.Count / 3;
        for (int t = 0; t < surface.triangles.Count; t += 3)
        {
            int a = surface.triangles[t], b = surface.triangles[t + 1], c = surface.triangles[t + 2];
            var face = Vector3.Cross(surface.vertices[b] - surface.vertices[a], surface.vertices[c] - surface.vertices[a]);
            if (Vector3.Dot(face, surface.normals[a] + surface.normals[b] + surface.normals[c]) > 0f)
                outward++;
        }
        Check(triangles > 500 && outward >= triangles * 0.98f, $"the HOMO's blue surface: {triangles} triangles in {extract} ms, {outward} facing the way its normals do");

        // In a box, chosen on its movie menu.
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>("Assets/Tunnel/TunnelPrefabs.asset");
        var head = Camera.main != null ? Camera.main.transform : null;
        var at = head != null ? head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.2f : new Vector3(-40f, 1.5f, -40f);
        var box = Object.Instantiate(registry.containerBox, at, Quaternion.identity);
        made(box);
        box.transform.localScale = new Vector3(0.5f, 0.4f, 0.4f);
        if (shared && box.TryGetComponent(out Unity.Netcode.NetworkObject networkObject))
            networkObject.Spawn(true);
        yield return null;
        var container = box.GetComponent<TunnelContainer>();
        var movie = container.movie;
        var orbitals = box.GetComponent<TunnelOrbitals>();
        Check(orbitals != null && !orbitals.active, "the box carries the orbitals movie, not shown while Antibody action is chosen");
        movie.SetControls(true);
        movie.SetMovie(MovieDefinition.AtorvastatinOrbitals);
        for (int i = 0; i < 3; i++)
            yield return null;
        Check(orbitals.active && orbitals.view != null && orbitals.view.activeSelf, $"chosen on the movie menu: the molecule is in the box (\"{movie.message}\")");
        Check(movie.panel != null && movie.panel.gameObject.activeSelf && orbitals.panel != null && orbitals.panel.gameObject.activeSelf,
            "the movie menu and the orbital menu are both out");
        if (head != null && orbitals.panel != null && movie.panel != null)
        {
            float orbitalSide = head.InverseTransformPoint(orbitals.panel.transform.position).x - head.InverseTransformPoint(box.transform.position).x;
            float movieSide = head.InverseTransformPoint(movie.panel.transform.position).x - head.InverseTransformPoint(box.transform.position).x;
            Check(orbitalSide > 0.2f && movieSide < -0.2f, $"the orbital menu is right of the box ({orbitalSide:0.00} m), the movie menu left ({movieSide:0.00} m)");
        }

        IEnumerator WaitShown(string what)
        {
            var started = Time.realtimeSinceStartup;
            while (!orbitals.upToDate && Time.realtimeSinceStartup - started < 10f)
                yield return null;
            Check(orbitals.upToDate, $"{what}: shown {Time.realtimeSinceStartup - started:0.00} s after it was chosen " +
                $"(worked out in {orbitals.shownMilliseconds} ms, {orbitals.shownTriangles} triangles, +{orbitals.shownPositive:0.0000} / {orbitals.shownNegative:0.0000})");
        }
        yield return WaitShown("the HOMO at first");
        Check(orbitals.orbital == 106 && Mathf.Abs(orbitals.shownPositive - positive) < 1e-4f, $"orbital {orbitals.orbital} (HOMO) at ×{orbitals.level:0.0}");
        // It fits the box.
        var bounds = orbitals.view.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        var inside = new Bounds(box.transform.position, box.transform.lossyScale);
        Check(inside.Contains(bounds.min) && inside.Contains(bounds.max), $"the molecule and its orbital fit in the box ({bounds.size.x:0.00} × {bounds.size.y:0.00} × {bounds.size.z:0.00} m)");
        var renderer = orbitals.view.transform.Find("Orbital").GetComponent<MeshRenderer>();
        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        Check(mesh.subMeshCount == 2 && mesh.GetIndexCount(0) > 0 && mesh.GetIndexCount(1) > 0 && renderer.sharedMaterials.Length == 2
            && renderer.sharedMaterials.All(m => m != null && m.shader.name == "Tunnel/Orbital Surface"),
            $"two phases: {mesh.GetIndexCount(0) / 3} blue triangles, {mesh.GetIndexCount(1) / 3} red");

        // The orbital menu.
        var panel = orbitals.panel;
        panel.Step(1);
        yield return WaitShown("► (the LUMO)");
        Check(orbitals.orbital == 107 && TunnelOrbitals.Label(orbitals.orbital, d.homo) == "LUMO", $"► shows orbital {orbitals.orbital}, the LUMO");
        var sliders = panel.GetComponentsInChildren<Slider>(true);
        var orbitalSlider = sliders.First(s => s.name.StartsWith("Orbital"));
        var levelSlider = sliders.First(s => s.name.StartsWith("Isosurface"));
        Check(Mathf.Approximately(orbitalSlider.maxValue, 233f) && Mathf.Approximately(orbitalSlider.value, 107f), $"the Orbital slider runs 0 to {orbitalSlider.maxValue} and shows {orbitalSlider.value}");
        float lumoLevel = orbitals.shownPositive;
        levelSlider.value = 20f; // ×2
        yield return WaitShown("Isosurface level ×2");
        Check(Mathf.Approximately(orbitals.level, 2f) && Mathf.Abs(orbitals.shownPositive - 2f * lumoLevel) < 1e-4f,
            $"the level slider at ×{orbitals.level:0.0}: the surface at +{orbitals.shownPositive:0.0000} (twice +{lumoLevel:0.0000})");
        orbitalSlider.value = 32f;
        yield return WaitShown("the Orbital slider at 32 (Mol*'s first)");
        Check(orbitals.orbital == 32 && Mathf.Abs(orbitals.shownPositive - 2f * 0.041855f) < 0.002f, $"orbital {orbitals.orbital} at ×2: +{orbitals.shownPositive:0.0000} (numpy ×2: +0.0837)");
        levelSlider.value = 10f;
        panel.Choose(d.homo + 1);
        yield return WaitShown("LUMO again (remembered)");
        Check(orbitals.orbital == 107, "the LUMO button");

        // Turned, for everyone.
        orbitals.SetTurn(Quaternion.Euler(0f, 90f, 30f), true);
        for (int i = 0; i < 3; i++)
            yield return null;
        Check(Quaternion.Angle(orbitals.view.transform.rotation, box.transform.rotation * Quaternion.Euler(0f, 90f, 30f)) < 0.5f, "turned in its box");
        // By hand: taken by one of the rig's interactors, which then turns 40°, and let go.
        var interactable = orbitals.view.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
        var interactor = Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsSortMode.None)
            .FirstOrDefault(i => i.isActiveAndEnabled && i is UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor);
        if (interactor != null)
        {
            var selector = (UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)interactor;
            var attach = interactor.GetAttachTransform(interactable);
            var before = orbitals.view.transform.rotation;
            interactable.interactionManager.SelectEnter(selector, interactable);
            attach.rotation = Quaternion.AngleAxis(40f, Vector3.up) * attach.rotation;
            yield return null;
            yield return null;
            interactable.interactionManager.SelectExit(selector, interactable);
            yield return null;
            float turned = Quaternion.Angle(before, orbitals.view.transform.rotation);
            Check(Mathf.Abs(turned - 40f) < 1f, $"taken by {interactor.name} and turned 40°: the molecule turned {turned:0.0}°, where it was");
            Check((orbitals.view.transform.position - box.transform.position).sqrMagnitude < 1e-6f, "it stays in the middle of the box");
        }
        else
            Check(false, "no interactor in the scene to turn it by hand");

        // Carried by its bar: everyone's menu goes where it's put; let go near a wall it lies flat on it.
        Check(panel.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() != null && panel.transform.Find("Move Bar") != null,
            "the orbital menu has a bar to carry it by");
        var carriedTo = new Pose(box.transform.position + Vector3.up * 0.6f, Quaternion.Euler(0f, 30f, 0f));
        orbitals.SetPanelPose(carriedTo, true);
        for (int i = 0; i < 3; i++)
            yield return null;
        Check(orbitals.panelMoved && (panel.transform.position - carriedTo.position).magnitude < 0.01f, "carried somewhere, it stays there for everyone");
        var segment = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tunnel/TG_TunnelSegment.prefab"), new Vector3(60f, 0f, 60f), Quaternion.identity);
        segment.name = "Orbital Test Segment";
        yield return null;
        var geometry = segment.GetComponentInChildren<UnityEngine.XR.Templates.MRTTabletopAssets.TunnelSegmentGeometry>();
        var frame = geometry.transform;
        panel.transform.SetPositionAndRotation(frame.TransformPoint(new Vector3(geometry.width * 0.5f - 0.15f, 1.3f, 0f)), Quaternion.Euler(10f, 50f, 5f));
        bool onWall = panel.Settle();
        Check(onWall && Vector3.Angle(-panel.transform.forward, frame.TransformDirection(Vector3.left)) < 0.5f && orbitals.panelMoved,
            "let go of 15 cm from the tunnel wall, it lies flat on it facing in, for everyone");
        Check(Mathf.Abs(frame.InverseTransformPoint(panel.transform.position).x - (geometry.width * 0.5f - panel.back)) < 0.002f, "its back just off the wall");
        for (int i = 0; i < 70; i++) // past the second it places itself after being let go
            yield return null;
        Check(Vector3.Angle(-panel.transform.forward, frame.TransformDirection(Vector3.left)) < 0.5f, "and stays there");
        Object.Destroy(segment);

        // Start does nothing; another movie puts it all away, and choosing it again brings back the same orbital.
        movie.StartMovie();
        Check(movie.state == TunnelMovie.State.Ready && movie.message.Contains("nothing to start"), $"Start: \"{movie.message}\"");
        movie.SetMovie(MovieDefinition.LigandBinding);
        for (int i = 0; i < 3; i++)
            yield return null;
        Check(!orbitals.active && !orbitals.view.activeSelf && !orbitals.panel.gameObject.activeSelf, "Ligand binding chosen: the molecule and the orbital menu are gone");
        movie.SetMovie(MovieDefinition.AtorvastatinOrbitals);
        for (int i = 0; i < 3; i++)
            yield return null;
        yield return WaitShown("chosen again");
        Check(orbitals.view.activeSelf && orbitals.orbital == 107, $"chosen again: orbital {orbitals.orbital} as it was");
        movie.SetControls(false);
        yield return null;
        Check(!orbitals.panel.gameObject.activeSelf && orbitals.view.activeSelf, "controls hidden: the orbital menu goes, the molecule stays");
        Check(!orbitals.panelMoved, "hiding the controls puts it back beside the box next time");
        movie.SetControls(true);
        for (int i = 0; i < 3; i++)
            yield return null;
        if (head != null)
        {
            float side = head.InverseTransformPoint(orbitals.panel.transform.position).x - head.InverseTransformPoint(box.transform.position).x;
            Check(orbitals.panel.gameObject.activeSelf && side > 0.2f, $"shown again, it is right of the box ({side:0.00} m)");
        }
    }
}
