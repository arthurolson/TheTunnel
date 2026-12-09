using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Checks shared by the Poliovirus and HK97 assembly tests (see <see cref="PentamerEditorTests"/> and
/// <see cref="HK97EditorTests"/>) on a frozen capped capsid: its tubes keep room between them and turn back round in a
/// half circle where they leave and come back to the same side; its plates have a bevel round their top edges; and the
/// Only the tubes check box on its card hides its protein and plates, leaving the tubes.
/// </summary>
static class CapsidTubeChecks
{
    // A tube's centre line (its rings' middles), in the world; its mesh is rows of sides + 1 vertices, the seam twice.
    static List<Vector3> CentreLine(Renderer tube, int sides)
    {
        var mesh = tube.GetComponent<MeshFilter>().sharedMesh;
        var v = mesh.vertices;
        var uv = mesh.uv;
        int row = sides + 1, rings = 0;
        while ((rings + 1) * row <= v.Length && uv[rings * row].y == 0f && (rings == 0 || uv[rings * row].x > uv[(rings - 1) * row].x))
            rings++;
        var m = tube.transform.localToWorldMatrix;
        return Enumerable.Range(0, rings).Select(i => m.MultiplyPoint3x4(Enumerable.Range(0, sides).Aggregate(Vector3.zero, (s, j) => s + v[i * row + j]) / sides)).ToList();
    }

    /// <summary>
    /// Room between tubes (closest centre lines of two tubes of one pentamer that do not join, less a tube's width), and
    /// every tube that leaves and comes back to the same side a half circle (its centre line as far from the middle of
    /// its ends as they are, all the way round).
    /// </summary>
    public static void Shapes(PolioCapsid capsid, int sides, float diameter, float leastRoom, System.Action<bool, string> Check)
    {
        float perAngstrom = Mathf.Abs(capsid.pieces[0].lossyScale.x) * MoleculeToyGeometry.k_UnitsPerAngstrom;
        float room = float.MaxValue, worstRound = 0f, worstDepth = 0f;
        int uTurns = 0, pairs = 0;
        foreach (var piece in capsid.pieces)
        {
            var tubes = piece.GetComponent<PentamerTubes>();
            if (tubes == null)
                continue;
            var lines = Enumerable.Range(0, tubes.count).Select(t => CentreLine(tubes.Tube(t), sides)).Where(l => l.Count > 2).ToList();
            foreach (var line in lines)
            {
                Vector3 a = line[0], b = line[^1];
                float turn = Vector3.Angle(line[1] - a, b - line[^2]);
                if (turn < 165f)
                    continue;
                // Leaves and comes back square to the same side: a half circle on the ends' distance across.
                uTurns++;
                var middle = (a + b) * 0.5f;
                float r = (b - a).magnitude * 0.5f;
                var across = (b - a).normalized;
                float depth = 0f;
                foreach (var p in line)
                {
                    worstRound = Mathf.Max(worstRound, Mathf.Abs((p - middle).magnitude - r) / r);
                    depth = Mathf.Max(depth, Vector3.ProjectOnPlane(p - middle, across).magnitude);
                }
                worstDepth = Mathf.Max(worstDepth, Mathf.Abs(depth - r) / r);
            }
            for (int i = 0; i < lines.Count; i++)
                for (int j = i + 1; j < lines.Count; j++)
                {
                    var ends = new[] { lines[j][0], lines[j][^1] };
                    if (ends.Any(e => (e - lines[i][0]).magnitude < 0.5f * perAngstrom || (e - lines[i][^1]).magnitude < 0.5f * perAngstrom))
                        continue; // joined end to end
                    pairs++;
                    float closest = float.MaxValue;
                    foreach (var p in lines[i])
                        foreach (var q in lines[j])
                            closest = Mathf.Min(closest, (p - q).sqrMagnitude);
                    room = Mathf.Min(room, Mathf.Sqrt(closest) / perAngstrom - diameter);
                }
        }
        Check(pairs > 0 && room >= leastRoom, $"its tubes ({diameter:0} Å wide) keep at least {room:0.0} Å between them ({pairs} pairs of tubes in a pentamer that do not join)");
        Check(uTurns > 0 && worstRound < 0.1f && worstDepth < 0.1f,
            $"the {uTurns} tubes that leave and come back to the same side turn back in a half circle (within {worstRound * 100f:0}% of round, as deep as half their ends' distance within {worstDepth * 100f:0}%)");
    }

    /// <summary>
    /// A bevel round the top of every plate, this deep (Å): its strip's top and bottom corners face the same way, tilted
    /// out from straight up, one this far below the other.
    /// </summary>
    public static void Bevels(PolioCapsid capsid, float depth, int atLeast, System.Action<bool, string> Check)
    {
        float perAngstrom = Mathf.Abs(capsid.pieces[0].lossyScale.x) * MoleculeToyGeometry.k_UnitsPerAngstrom;
        var centre = capsid.transform.position;
        var tubeRenderers = new HashSet<Renderer>(capsid.pieces.Select(p => p.GetComponent<PentamerTubes>()).Where(t => t != null)
            .SelectMany(t => Enumerable.Range(0, t.count).Select(t.Tube)));
        int found = 0;
        float least = 90f, most = 0f;
        foreach (var filter in capsid.pieces.SelectMany(p => p.GetComponentsInChildren<MeshFilter>()))
        {
            if (filter.sharedMesh == null || tubeRenderers.Contains(filter.GetComponent<Renderer>()))
                continue;
            var v = filter.sharedMesh.vertices;
            var n = filter.sharedMesh.normals;
            var m = filter.transform.localToWorldMatrix;
            foreach (var group in Enumerable.Range(0, v.Length).GroupBy(i => n[i]).Where(g => g.Count() == 2))
            {
                var two = group.Select(i => m.MultiplyPoint3x4(v[i])).ToArray();
                var normal = m.MultiplyVector(group.Key).normalized;
                float r0 = (two[0] - centre).magnitude, r1 = (two[1] - centre).magnitude;
                float tilt = Vector3.Angle(normal, ((two[0] + two[1]) * 0.5f - centre).normalized);
                if (Mathf.Abs(Mathf.Abs(r0 - r1) / perAngstrom - depth) > 0.2f || tilt < 15f || tilt > 75f)
                    continue;
                found++;
                least = Mathf.Min(least, tilt);
                most = Mathf.Max(most, tilt);
            }
        }
        Check(found >= atLeast, $"its plates have a bevel {depth:0.0} Å deep round their top edges ({found} bevel corners, at least {atLeast} wanted; tilted {least:0}° to {most:0}° from straight up)");
    }

    /// <summary>
    /// Its card's Only the tubes check box (poked or pointed at, as the card has the panels' raycasters): checked, its
    /// protein and plates are hidden and its tubes, sphere collider and grab stay; unchecked, all of it shows again.
    /// The card must be open.
    /// </summary>
    public static IEnumerator OnlyTubes(PolioCapsid capsid, bool shared, System.Action<bool, string> Check)
    {
        var row = capsid.onlyTubesRow;
        var card = capsid.transform.Find("Capsid Card");
        var label = row != null ? row.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
        Check(row != null && row.gameObject.activeInHierarchy && row.interactable && label != null && label.text.StartsWith("□  Only the tubes")
            && card.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>() != null && card.GetComponent<UnityEngine.UI.GraphicRaycaster>() != null,
            $"its card has a check box, poked by hand or pointed at: \"{label?.text}\"");
        if (row == null)
            yield break;
        var tubeRenderers = capsid.pieces.Select(p => p.GetComponent<PentamerTubes>()).Where(t => t != null)
            .SelectMany(t => Enumerable.Range(0, t.count).Select(t.Tube)).ToList();
        var geometry = capsid.pieces.SelectMany(p => p.GetComponentsInChildren<MeshRenderer>(true)).Where(r => !tubeRenderers.Contains(r)).ToList();
        var sphere = capsid.GetComponentInChildren<SphereCollider>(true);
        var grab = capsid.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        row.onClick.Invoke();
        yield return null;
        yield return null;
        int hidden = geometry.Count(r => !r.enabled);
        int tubesShown = tubeRenderers.Count(r => r.enabled && r.gameObject.activeInHierarchy);
        Check(capsid.onlyTubes && geometry.Count > 0 && hidden == geometry.Count && tubesShown == tubeRenderers.Count && label.text.StartsWith("■")
            && sphere != null && sphere.enabled && grab != null && grab.enabled && grab.colliders.Contains(sphere),
            $"checked, its protein and plates are hidden ({hidden} of {geometry.Count}) and its {tubesShown} tubes stay; its sphere collider and grab stay{(shared ? "; shared with everyone" : " (not connected)")}");
        row.onClick.Invoke();
        yield return null;
        yield return null;
        int shown = geometry.Count(r => r.enabled);
        Check(!capsid.onlyTubes && shown == geometry.Count && label.text.StartsWith("□"), $"unchecked, all of it shows again ({shown} of {geometry.Count})");
    }
}
