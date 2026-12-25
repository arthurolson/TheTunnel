using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// Checks that what is on the tunnel's walls stays in its place there when someone moves the tunnel (see
/// <see cref="TunnelWallRide"/>), in the Editor, not connected or with this Editor hosting. Puts back the "Transthyretin"
/// saved state (five segments, with signs on three walls and boxes set into them), lays its palettes on a wall, and then
/// moves the tunnel by its first segment the ways a hand does: turned in small starts and stops, turned very slowly,
/// turned fast, and carried and raised. After each, every sign, palette and mixed reality box must be where it was on its
/// wall, to a millimeter. Last, a sign taken off the wall must stay where it was put when the tunnel turns.
/// Runs from Tunnel > Signage > Test Moving The Tunnel (in Play mode, SampleScene); it replaces what is in the tunnel.
/// Logs PASS or FAIL with the tag [Sign].
/// </summary>
static class WallRideEditorTests
{
    const string k_State = "Docs/Transthyretin/Transthyretin state 20261223-150000-ttr.json";

    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Signage/Test Moving The Tunnel (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Sign] enter Play mode in SampleScene first, then run Tunnel > Signage > Test Moving The Tunnel");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [Sign] moving the tunnel test PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[Sign] moving the tunnel test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }
        var body = Body(Check);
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
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    // One thing on a wall: its segment, and its pose in that segment's frame when the test began.
    class Placed
    {
        public string name;
        public Transform thing, segment;
        public Vector3 position;
        public Quaternion rotation;

        public Placed(string name, Transform thing)
        {
            this.name = name;
            this.thing = thing;
            segment = TunnelSegmentGeometry.all.Where(s => s != null && s.isActiveAndEnabled)
                .OrderBy(s => Mathf.Abs(s.transform.InverseTransformPoint(thing.position).z)).First().transform;
            position = segment.InverseTransformPoint(thing.position);
            rotation = Quaternion.Inverse(segment.rotation) * thing.rotation;
        }

        public float off => (segment.TransformPoint(position) - thing.position).magnitude;
        public float turned => Quaternion.Angle(segment.rotation * rotation, thing.rotation);
    }

    static IEnumerator Body(System.Action<bool, string> Check)
    {
        var menu = Object.FindObjectsByType<TunnelSaveStateMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        Check(menu != null, "there is a tunnel with a TS Menu");
        if (menu == null)
            yield break;
        string back = null;
        TunnelSaveState.Restore(TunnelStateStore.Parse(File.ReadAllText(k_State), "20261223-150000-ttr"), menu.prefabs, 0, r => back = r);
        for (float until = Time.realtimeSinceStartup + 60f; back == null && Time.realtimeSinceStartup < until;)
            yield return null;
        yield return new WaitForSeconds(1f);
        var first = Object.FindObjectsByType<TunnelSegmentLink>(FindObjectsSortMode.None).FirstOrDefault(l => l.previous == null && l.next != null);
        Check(first != null && TunnelSign.all.Count == 6 && TunnelSign.all.All(s => s.IsOnWall(out _)), $"the state is back, its {TunnelSign.all.Count} signs on their walls");
        if (first == null)
            yield break;

        // The palettes laid on the right wall of the third segment.
        var third = first.next.next.GetComponentInChildren<TunnelSegmentGeometry>();
        int n = 0;
        foreach (var palette in TunnelPalette.all)
        {
            var at = third.transform.TransformPoint(new Vector3(third.width * 0.5f - 0.02f, 1.2f, -0.6f + 0.8f * n++));
            var facing = Quaternion.LookRotation(third.transform.right, third.transform.up);
            palette.transform.SetPositionAndRotation(at, facing);
            if (palette.TryGetComponent(out Rigidbody rigidbody))
            {
                rigidbody.position = at;
                rigidbody.rotation = facing;
            }
        }
        yield return new WaitForSeconds(0.3f);

        var things = TunnelSign.all.Select(s => new Placed($"sign \"{s.text.Split('\n')[0]}\"", s.transform))
            .Concat(TunnelPalette.all.Select(p => new Placed("palette", p.transform)))
            .Concat(Object.FindObjectsByType<TunnelContainer>(FindObjectsSortMode.None).Where(c => c.isSetInWall).Select(c => new Placed("box", c.transform))).ToList();
        Check(things.Count(t => t.name == "palette") == 2 && things.Count(t => t.name == "box") >= 3, $"{things.Count} things on the walls to follow");

        var tunnel = first.transform;
        var moves = new (string how, int frames, System.Action<int> step)[]
        {
            ("turned 8 degrees in starts and stops", 72, i => { if (i % 4 != 3) tunnel.Rotate(0f, 0.15f, 0f, Space.World); }),
            ("turned 1.6 degrees very slowly", 80, i => tunnel.Rotate(0f, -0.02f, 0f, Space.World)),
            ("turned 90 degrees fast", 30, i => tunnel.Rotate(0f, 3f, 0f, Space.World)),
            ("carried 1 m and raised 10 cm, in starts and stops", 50, i => { if (i % 3 != 2) tunnel.position += new Vector3(0.03f, 0.003f, 0.01f); }),
        };
        foreach (var (how, frames, step) in moves)
        {
            var before = new Pose(tunnel.position, tunnel.rotation);
            for (int i = 0; i < frames; i++)
            {
                step(i);
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
            bool moved = Quaternion.Angle(before.rotation, tunnel.rotation) > 1f || (before.position - tunnel.position).magnitude > 0.5f;
            var worst = things.OrderByDescending(t => t.off).First();
            float turn = things.Max(t => t.turned);
            Check(moved && worst.off < 0.001f && turn < 0.2f, $"{how}: everything kept its place (furthest off, {worst.name}: {worst.off * 1000f:0.00} mm; {turn:0.00} degrees)");
            if (worst.off >= 0.001f)
                foreach (var t in things.Where(t => t.off >= 0.001f))
                    Check(false, $"   {t.name} is {t.off * 100f:0.0} cm off its place");
        }

        // Off the wall, a sign is free: it stays where it was put.
        var sign = TunnelSign.all[0];
        var body = sign.GetComponent<Rigidbody>();
        var put = sign.transform.position - sign.transform.forward * 0.3f;
        sign.transform.position = put;
        if (body != null)
            body.position = put;
        yield return new WaitForSeconds(0.2f);
        for (int i = 0; i < 20; i++)
        {
            tunnel.Rotate(0f, -0.5f, 0f, Space.World);
            yield return null;
        }
        yield return new WaitForSeconds(0.2f);
        Check((sign.transform.position - put).magnitude < 0.001f, $"a sign 30 cm off the wall stays where it was put when the tunnel turns ({(sign.transform.position - put).magnitude * 1000f:0.0} mm)");
    }
}
