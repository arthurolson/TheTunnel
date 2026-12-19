using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The models of the Click DNA labelling movie (see <see cref="TunnelClick"/>), made in code in ångströms with the
/// helix along x and centred: a stiff piece of B-DNA two turns long (21 base pairs, about 7 nm long and 2 nm wide;
/// 10.5 base pairs a turn, 3.38 Å apart), drawn simply: each strand's backbone a chain of balls (the phosphates), each
/// base pair a rung across the middle, each half its base's colour. The two kinds have different sequences, so they
/// can be told apart. Half of the pieces carry one EdU, the thymidine whose methyl is swapped for an alkyne (Salic and
/// Mitchison, PNAS 2008): an orange stick in the major groove, drawn bigger than life so it can be seen. The dye azide
/// is a ball (the dye, dim until it clicks on) on a short tether with a blue azide on its end. Once they click, the DNA
/// carries the dye, glowing, on a green triazole ring where the alkyne was.
/// </summary>
public static class ClickDna
{
    /// <summary>Base pairs in a piece: two turns.</summary>
    public const int k_BasePairs = 21;

    /// <summary>Rise per base pair and twist per base pair (B-DNA: 10.5 base pairs a turn).</summary>
    public const float k_Rise = 3.38f, k_Twist = 360f / 10.5f;

    /// <summary>How far the phosphates are from the helix axis, and the angle between the two strands' phosphates across the minor groove.</summary>
    public const float k_PhosphateRadius = 8.9f, k_MinorGroove = 144f;

    /// <summary>How far a piece reaches from its axis (its bumps are a capsule this thick).</summary>
    public const float k_Radius = 10f;

    /// <summary>Half a piece's length, end base pair to end base pair.</summary>
    public const float k_HalfLength = (k_BasePairs - 1) * k_Rise * 0.5f;

    /// <summary>The dye's ball (radius, Å), and how far out the alkyne's tip reaches from the axis.</summary>
    public const float k_DyeRadius = 5f, k_TipReach = 13.5f;

    /// <summary>How far a dye azide reaches from its middle, for its bumps.</summary>
    public const float k_DyeAzideRadius = 8.5f;

    // The base pair that carries the EdU: the middle one.
    const int k_TagAt = k_BasePairs / 2;

    static readonly Color k_Backbone = new(0.74f, 0.78f, 0.88f, 1f);

    // The bases, one colour each (none of them the alkyne's orange, the azide's blue, the dye's green or the flash's
    // yellow): A deep red, T deep violet, G pale pink, C pale cyan, so A·T-rich DNA looks dark and G·C-rich light.
    static Color BaseColour(char b) => b switch
    {
        'A' => new Color(0.86f, 0.22f, 0.28f, 1f),
        'T' => new Color(0.46f, 0.3f, 0.88f, 1f),
        'G' => new Color(1f, 0.8f, 0.93f, 1f),
        _ => new Color(0.6f, 0.93f, 1f, 1f),
    };

    static char Pair(char b) => b switch { 'A' => 'T', 'T' => 'A', 'G' => 'C', _ => 'G' };

    /// <summary>
    /// The two sequences (strand A, 5' to 3'), so the two kinds can be told apart by their colours: the DNA with an alkyne
    /// is rich in A·T pairs (deep red and violet), the EdU (a T) in its middle; the DNA without one is rich in G·C pairs
    /// (pale pink and cyan).
    /// </summary>
    public const string k_AlkyneSequence = "ATTAGATATCTAATTACATAT", k_PlainSequence = "GCCGTGCGGCAGCCGCAGGCG";
    static readonly Color k_Alkyne = new(1f, 0.7f, 0.28f, 1f); // as the Click reaction's alkyne end
    static readonly Color k_Azide = new(0.35f, 0.55f, 1f, 1f); // as its azide end
    static readonly Color k_Ring = new(0.35f, 0.82f, 0.6f, 1f); // as its triazole ring
    static readonly Color k_Tether = new(0.62f, 0.64f, 0.68f, 1f);

    /// <summary>A model: its mesh, and (in ångströms, in its own frame) the reactive end, the way out from it, and where the dye's ball goes.</summary>
    public struct Model
    {
        public Mesh mesh;
        public Vector3 end, outward, dye;
    }

    /// <summary>A piece of DNA: plain, with an alkyne (an EdU in its middle), or labelled (the dye clicked on there).</summary>
    public static Model Dna(bool alkyne, bool labelled)
    {
        var b = new Builder();
        string sequence = alkyne || labelled ? k_AlkyneSequence : k_PlainSequence;
        float Angle(int i) => i * k_Twist;
        float X(int i) => (i - (k_BasePairs - 1) * 0.5f) * k_Rise;
        for (int i = 0; i < k_BasePairs; i++)
        {
            var pa = Radial(Angle(i), k_PhosphateRadius, X(i));
            var pb = Radial(Angle(i) + k_MinorGroove, k_PhosphateRadius, X(i));
            b.Ball(pa, 2.1f, k_Backbone);
            b.Ball(pb, 2.1f, k_Backbone);
            if (i + 1 < k_BasePairs)
            {
                b.Stick(pa, Radial(Angle(i + 1), k_PhosphateRadius, X(i + 1)), 1.3f, k_Backbone);
                b.Stick(pb, Radial(Angle(i + 1) + k_MinorGroove, k_PhosphateRadius, X(i + 1)), 1.3f, k_Backbone);
            }
            // The base pair: from each strand's sugar in to the middle, one colour a side.
            var ca = Radial(Angle(i) + 14f, 5.6f, X(i));
            var cb = Radial(Angle(i) + k_MinorGroove - 14f, 5.6f, X(i));
            var middle = (ca + cb) * 0.5f;
            char baseA = sequence[i];
            b.Stick(pa, ca, 0.8f, k_Backbone);
            b.Stick(pb, cb, 0.8f, k_Backbone);
            b.Stick(ca, middle, 1.5f, BaseColour(baseA));
            b.Stick(middle, cb, 1.5f, BaseColour(Pair(baseA)));
        }
        var model = new Model();
        // The EdU's alkyne: from strand A's base out into the major groove (the far side from the minor groove).
        float groove = Angle(k_TagAt) + k_MinorGroove * 0.5f + 180f;
        model.outward = Radial(groove, 1f, 0f);
        model.end = Radial(groove, k_TipReach, X(k_TagAt));
        model.dye = Radial(groove, 22f, X(k_TagAt));
        if (alkyne || labelled)
        {
            var baseCa = Radial(Angle(k_TagAt) + 14f, 5.6f, X(k_TagAt));
            var baseMiddle = (baseCa + Radial(Angle(k_TagAt) + k_MinorGroove - 14f, 5.6f, X(k_TagAt))) * 0.5f;
            var from = Vector3.Lerp(baseCa, baseMiddle, 0.4f);
            if (!labelled)
            {
                b.Stick(from, model.end, 0.9f, k_Alkyne);
                b.Ball(model.end, 1.8f, k_Alkyne);
            }
            else
            {
                // The triazole ring where the alkyne's tip was, then the tether out to the dye.
                var ringAt = model.end;
                var across = Vector3.right; // the ring lies in the plane of the way out and the helix axis
                b.Stick(from, ringAt - model.outward * 1.4f, 0.9f, k_Alkyne);
                var ring = new Vector3[5];
                for (int k = 0; k < 5; k++)
                {
                    float a = (k * 72f - 90f) * Mathf.Deg2Rad;
                    ring[k] = ringAt + (model.outward * Mathf.Sin(a) + across * Mathf.Cos(a)) * 1.4f;
                }
                for (int k = 0; k < 5; k++)
                {
                    b.Ball(ring[k], 0.75f, k_Ring);
                    b.Stick(ring[k], ring[(k + 1) % 5], 0.45f, k_Ring);
                }
                b.Stick(ringAt + model.outward * 1.4f, model.dye - model.outward * (k_DyeRadius - 0.5f), 0.7f, k_Tether);
            }
        }
        model.mesh = b.Mesh(labelled ? "DNA, labelled" : alkyne ? "DNA with an alkyne (EdU)" : "DNA");
        return model;
    }

    /// <summary>A dye azide: the dye's ball (drawn apart, glowing) on a tether with an azide (three blue nitrogens) on its end.</summary>
    public static Model DyeAzide()
    {
        var b = new Builder();
        var model = new Model { dye = new Vector3(-6f, 0f, 0f), outward = Vector3.right };
        var tetherFrom = model.dye + Vector3.right * (k_DyeRadius - 0.5f);
        // The azide drawn thick, to be seen at DNA's scale.
        var n1 = new Vector3(5.4f, 0f, 0f);
        var n2 = new Vector3(7.3f, 0f, 0f);
        var n3 = new Vector3(9.2f, 0f, 0f);
        b.Stick(tetherFrom, n1, 0.9f, k_Tether);
        b.Ball(n1, 1.5f, k_Azide);
        b.Ball(n2, 1.5f, k_Azide);
        b.Ball(n3, 1.5f, k_Azide);
        b.Stick(n1, n2, 0.8f, k_Azide);
        b.Stick(n2, n3, 0.8f, k_Azide);
        model.end = n3;
        model.mesh = b.Mesh("Dye azide");
        return model;
    }

    // A point at an angle (degrees) round the helix axis (x), this far from it.
    static Vector3 Radial(float degrees, float radius, float x)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(x, radius * Mathf.Cos(a), radius * Mathf.Sin(a));
    }

    // Balls and sticks into one mesh, coloured by vertex (as the ball-and-stick molecules are).
    class Builder
    {
        readonly List<Vector3> m_Vertices = new(), m_Normals = new();
        readonly List<Color> m_Colours = new();
        readonly List<int> m_Triangles = new();
        static List<Vector3> s_BallVertices;
        static List<int> s_BallTriangles;

        public void Ball(Vector3 at, float radius, Color colour)
        {
            if (s_BallVertices == null)
                (s_BallVertices, s_BallTriangles) = TunnelOrbitals.Icosphere(1);
            int start = m_Vertices.Count;
            foreach (var v in s_BallVertices)
            {
                m_Vertices.Add(at + v * radius);
                m_Normals.Add(v);
                m_Colours.Add(colour);
            }
            foreach (int i in s_BallTriangles)
                m_Triangles.Add(start + i);
        }

        public void Stick(Vector3 from, Vector3 to, float radius, Color colour) =>
            TunnelOrbitals.Stick(m_Vertices, m_Normals, m_Colours, m_Triangles, from, to, radius, colour);

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = m_Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(m_Vertices);
            mesh.SetNormals(m_Normals);
            mesh.SetColors(m_Colours);
            mesh.SetTriangles(m_Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
