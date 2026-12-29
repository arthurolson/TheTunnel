using UnityEngine;

/// <summary>
/// The 16S rRNA apart, for the Ribosome assembly movie (<see cref="TunnelRibosome"/>): before any protein binds, where
/// each ring of its tube sits from its place in the finished subunit, which proteins bring each ring home, and which rings
/// each protein rides. Made by Tunnel > Movie > Build Ribosome Assembly from Docs/Ribosome/ribosome_meshes.bin. The
/// apart shape is a drawing, not a structure; which proteins hold which rRNA is from the finished subunit (PDB 7K00).
/// </summary>
public class TunnelRibosomeShapes : ScriptableObject
{
    [Tooltip("Vertices round each ring of a domain's tube: vertex v is on ring v / sides.")]
    public int sides = 8;

    [Tooltip("Rings in each domain mesh, in the order of TunnelRibosome.k_DomainNames.")]
    public int[] domainRings = new int[0];

    [Tooltip("For each ring, all domains in order: how far it sits from its place before anything binds (Å, the subunit's frame).")]
    public Vector3[] apart = new Vector3[0];

    [Tooltip("Three for each ring: the proteins (0 to 19, S2 to S21) that bring it home, or -1.")]
    public int[] held = new int[0];

    [Tooltip("Three for each ring: each of those proteins' share; what is left follows the whole subunit.")]
    public float[] heldWeights = new float[0];

    [Tooltip("Six for each protein, S2 to S21: the rings it touches most (counted through all four domains), or -1.")]
    public int[] anchors = new int[0];

    [Tooltip("Six for each protein: how much it rides each of those rings.")]
    public float[] anchorWeights = new float[0];

    /// <summary>Whether this goes with these domain meshes and this many proteins.</summary>
    public bool Fits(Mesh[] domains, int proteins)
    {
        if (domains == null || domainRings.Length != domains.Length || sides <= 0)
            return false;
        int rings = 0;
        for (int d = 0; d < domains.Length; d++)
        {
            if (domains[d] == null || domains[d].vertexCount != domainRings[d] * sides)
                return false;
            rings += domainRings[d];
        }
        return apart.Length == rings && held.Length == rings * 3 && heldWeights.Length == rings * 3
            && anchors.Length == proteins * 6 && anchorWeights.Length == proteins * 6;
    }
}
