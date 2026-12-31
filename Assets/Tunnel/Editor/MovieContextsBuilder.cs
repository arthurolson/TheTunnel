using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tunnel > Movie > Set Movie Contexts from a Saved State: copies a saved state's file into the app as
/// Assets/Tunnel/Resources/MovieContexts.json, the reference each 3D movie's wall setup is taken from (its box set into
/// the wall, with its slides and signs; see <see cref="MovieContexts"/>), and logs which movie goes on which wall. Run it
/// again after a segment's wall changes in the reference state, then build.
/// </summary>
static class MovieContextsBuilder
{
    const string k_Target = "Assets/Tunnel/Resources/MovieContexts.json";

    [MenuItem("Tunnel/Movie/Set Movie Contexts from a Saved State...")]
    static void Choose()
    {
        string start = Path.GetFullPath("Docs/Spike");
        string path = EditorUtility.OpenFilePanel("A saved state for the movies' wall setups", start, "json");
        if (!string.IsNullOrEmpty(path))
            Set(path);
    }

    /// <summary>Uses this saved state's file as the reference.</summary>
    public static void Set(string path)
    {
        var state = TunnelStateStore.Parse(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
        if (state == null)
        {
            Debug.LogError($"[Movie] {path} isn't a saved state");
            return;
        }
        File.Copy(path, k_Target, true);
        AssetDatabase.ImportAsset(k_Target);
        MovieContexts.Reload();
        Log();
    }

    [MenuItem("Tunnel/Movie/Log Movie Contexts")]
    static void Log()
    {
        MovieContexts.Reload();
        var all = MovieContexts.all.Values.OrderBy(c => c.homeSegment).ToList();
        Debug.Log($"[Movie] {all.Count} movie wall setups from \"{MovieContexts.source}\":\n" + string.Join("\n", all.Select(c =>
            $"  {c.movieName}: segment {c.homeSegment + 1}, {c.note}{(c.mirrored ? " (mirrored across)" : "")}; " +
            $"box {c.box.state.container.size.x:F2} x {c.box.state.container.size.y:F2} x {c.box.state.container.size.z:F2} m, " +
            $"{c.panels.Count} slide Viewer{(c.panels.Count == 1 ? "" : "s")} ({string.Join(", ", c.panels.Select(p => p.slides.Count + " slides"))}), " +
            $"{c.signs.Count} sign{(c.signs.Count == 1 ? "" : "s")}")));
    }
}
