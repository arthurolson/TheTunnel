using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// What the person in the headset has been looking at, for the [FPS] log: twice a second it notes which things in the
/// tunnel are in view (anything the headset's cameras draw, grouped by kind: "EGFR ligand", "SplatBox", "BrowserPanel")
/// and how many triangles they hold at full detail, and over a log interval it sums that up as the kinds in view most
/// of the time. Read beside the frame rate, it shows what each thing costs. The hands, the palm buttons and other
/// fittings that are always there are left out.
/// </summary>
public class ViewInventory
{
    static readonly Regex k_Clean = new(@"\(Clone\)|_Networked|^Toy_|^Container_|\s+\d+$");

    static readonly HashSet<string> k_Ignored = new()
    {
        "MRInteractionSetup", "Environment", "UI", "Virtual Table", "Host Gravity", "Hand Laser Toggle", "Co-Location",
        "XRI_Network_Game_Manager", "Permissions Manager", "Saved States Runner",
    };

    /// <summary>How often the list of things in the scene is gathered again (seconds).</summary>
    const float k_RefreshInterval = 10f;

    readonly List<Renderer> m_Renderers = new();
    readonly Dictionary<Mesh, int> m_Triangles = new();
    readonly Dictionary<Transform, string> m_Groups = new();
    readonly HashSet<Transform> m_RootsNow = new();
    readonly Dictionary<string, int> m_CountNow = new();
    readonly Dictionary<string, int> m_SamplesSeen = new();
    readonly Dictionary<string, int> m_MostAtOnce = new();
    float m_NextRefresh;
    int m_Samples;
    long m_TriangleSum;

    /// <summary>
    /// The kind of thing a root object is, as the log names it ("TG_TunnelSegment(Clone)" is "TG_TunnelSegment",
    /// "Toy_EGFR ligand_Networked(Clone)" is "EGFR ligand"), or null for fittings that are always there.
    /// </summary>
    public static string Group(string rootName)
    {
        if (string.IsNullOrEmpty(rootName))
            return null;
        string name = k_Clean.Replace(rootName, "").Trim();
        if (name.Length == 0 || k_Ignored.Contains(name) || k_Ignored.Contains(rootName))
            return null;
        return name;
    }

    /// <summary>Notes what is in view now. Call it a couple of times a second.</summary>
    public void Sample()
    {
        if (Time.unscaledTime >= m_NextRefresh)
        {
            m_NextRefresh = Time.unscaledTime + k_RefreshInterval;
            m_Renderers.Clear();
            m_Renderers.AddRange(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            m_Groups.Clear();
            m_Triangles.Clear(); // meshes come and go (paint, orbitals), so counts are taken again
        }

        m_RootsNow.Clear();
        m_CountNow.Clear();
        long triangles = 0;
        foreach (var renderer in m_Renderers)
        {
            if (renderer == null || !renderer.isVisible)
                continue;
            var root = renderer.transform.root;
            if (!m_Groups.TryGetValue(root, out string group))
                m_Groups[root] = group = Group(root.name);
            if (group == null)
                continue;
            triangles += TrianglesOf(renderer);
            if (m_RootsNow.Add(root))
                m_CountNow[group] = m_CountNow.TryGetValue(group, out int n) ? n + 1 : 1;
        }

        m_Samples++;
        m_TriangleSum += triangles;
        foreach (var (group, count) in m_CountNow)
        {
            m_SamplesSeen[group] = m_SamplesSeen.TryGetValue(group, out int seen) ? seen + 1 : 1;
            if (!m_MostAtOnce.TryGetValue(group, out int most) || count > most)
                m_MostAtOnce[group] = count;
        }
    }

    /// <summary>
    /// The kinds in view at least a third of the time since the last <see cref="Reset"/>, most-seen first, with how
    /// many were in view at once and the share of the time ("EGFR ligand x26 80%, SplatBox 60%"), then the triangles
    /// in view on average at full detail. Empty if nothing was sampled.
    /// </summary>
    public string Summary(int most = 8)
    {
        if (m_Samples == 0)
            return "";
        var kinds = m_SamplesSeen.Where(k => k.Value * 3 >= m_Samples)
            .OrderByDescending(k => k.Value).ThenBy(k => k.Key).Take(most)
            .Select(k => $"{k.Key}{(m_MostAtOnce[k.Key] > 1 ? $" x{m_MostAtOnce[k.Key]}" : "")} {100 * k.Value / m_Samples}%");
        string list = string.Join(", ", kinds);
        return $"in view: {(list.Length > 0 ? list : "nothing in particular")}; {m_TriangleSum / m_Samples / 1000:N0}k triangles in view at full detail";
    }

    /// <summary>Starts a new interval.</summary>
    public void Reset()
    {
        m_Samples = 0;
        m_TriangleSum = 0;
        m_SamplesSeen.Clear();
        m_MostAtOnce.Clear();
    }

    int TrianglesOf(Renderer renderer)
    {
        Mesh mesh = renderer switch
        {
            SkinnedMeshRenderer skinned => skinned.sharedMesh,
            MeshRenderer => renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null,
            _ => null,
        };
        if (mesh == null)
            return 0;
        if (!m_Triangles.TryGetValue(mesh, out int count))
        {
            long sum = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                sum += mesh.GetIndexCount(i) / 3;
            m_Triangles[mesh] = count = (int)sum;
        }
        return count;
    }
}
