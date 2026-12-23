using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Simple Gaussian models of a DNA and an RNA double helix, and of a single strand of RNA, laid along a capped pentamer's
/// tubes in place of the tubes (the Assembly menu's DNA, RNA and ssRNA, see <see cref="PentamerTubes"/>; the same as in the
/// standalone Capsid Assembly game). Each base pair is a few beads, each adding a
/// Gaussian density, and the surface where the density is 1 is the model. Two levels: light, for the pentamers while
/// they assemble (on phones and in the headset too), a few soft beads a pair (a sugar and a phosphate on each strand
/// melting into two smooth backbones, one bead for each base) on a coarse grid: two smooth strands with the grooves
/// between them, about 145,000 triangles for 12 pentamers as DNA and 185,000 as RNA (the tubes are 190,000); and
/// detailed, for a closed capsid, every base, sugar and phosphate its own bead on a fine grid, so the stacked base
/// pairs show too (about 480,000 and 590,000). DNA is B-form (10 pairs a turn, the pairs across the middle, a wide and a narrow groove); RNA is the A-form
/// double helix (11 pairs a turn, the pairs pushed off the middle and tilted, so it is fatter and hollow down its
/// middle, with a deep narrow groove and a shallow wide one); ssRNA is one strand of that A-form helix on its own, its
/// bases stacked one on the next and pointing in, a single right-handed spiral (about 96,000 triangles light, 335,000
/// detailed). All are right-handed.
///
/// One turn is contoured once for each form, then laid along each tube's centre line a whole number of times (the
/// turn stretched or squeezed a little to fit), in the frame the tube itself was swept in, so at every join a tube's
/// model ends exactly where its neighbour's begins and the helix and its base pairs run on unbroken from tube to tube.
/// A tube's ends are cut flat on its walls, so a loose pentamer's models show closed ends. Made when first wanted and
/// kept (one mesh for each tube and form). u: ångströms along the tube from its + end, as on the tube, so the pulses run
/// along the models the same way.
/// </summary>
public static class HelixModels
{
    /// <summary>The kinds of model: B-DNA and A-RNA double helices, and single-stranded RNA (one strand of A-RNA).</summary>
    public enum Form : byte
    {
        Dna,
        Rna,
        SsRna,
    }

    // Whether a form has only one strand (strand I, +1 in y).
    static bool Single(Form form) => form == Form.SsRna;

    // A form's helix: base pairs a turn, rise between them (Å), how far each pair is from the helix's axis toward its
    // major groove (Å, 3DNA's x-displacement) and its inclination (°), and the radius of the phosphates (Å).
    struct Shape
    {
        public int pairs;
        public float rise, displacement, inclination, phosphates;
    }

    // B-DNA: 10 pairs a turn, 3.38 Å apart, across the axis. A-RNA (and its single strand): 11 pairs a turn, 2.81 Å
    // apart, 4.5 Å off the axis toward the minor groove, inclined 16°.
    static Shape Of(Form form) => form == Form.Dna
        ? new Shape { pairs = 10, rise = 3.38f, displacement = 0f, inclination = 2f, phosphates = 8.9f }
        : new Shape { pairs = 11, rise = 2.81f, displacement = -4.5f, inclination = 16f, phosphates = 8.7f };

    /// <summary>The length of one turn (Å): 33.8 for DNA, 30.9 for RNA (both kinds).</summary>
    public static float Pitch(Form form)
    {
        var shape = Of(form);
        return shape.pairs * shape.rise;
    }

    /// <summary>How many turns a tube this long (Å) carries: the whole number nearest.</summary>
    public static int Turns(float length, Form form) => Mathf.Max(1, Mathf.RoundToInt(length / Pitch(form)));

    // How finely a model is made. Light (for the pentamers while they assemble): soft, fat beads, a sugar and a
    // phosphate on each strand melting into one smooth backbone and one bead for each base, contoured on a coarse grid
    // (every bead wider than two steps, so nothing finer than the grid is left to fold over). Detailed (for a closed
    // capsid): every base, sugar and phosphate its own bead, sharper, on a fine grid. The grid is the turn's (Å): along
    // it, and across it out to reach either side; blobbiness is how sharply each bead's density falls off past its
    // radius; beyond cutoff (in squared radii) a bead adds nothing.
    sealed class Level
    {
        public float step, reach, blobbiness, cutoff;
        public static readonly Level light = new() { step = 3.2f, reach = 16f, blobbiness = 1.2f, cutoff = 6f };
        public static readonly Level detailed = new() { step = 1.7f, reach = 15f, blobbiness = 2f, cutoff = 4f };
        public static Level Of(bool detailed) => detailed ? Level.detailed : light;
    }

    // The beads' radii (Å). Light: the backbone (sugars and phosphates) and each base. Detailed: each phosphate, sugar
    // and base.
    const float k_BackboneRadius = 2.8f, k_LightBaseRadius = 2.4f;
    const float k_PhosphateRadius = 2.5f, k_SugarRadius = 2.3f, k_BaseRadius = 1.8f;

    // How far a tube's centre line is above the plate (Å: CapTubes' 16 Å tube, a quarter of it sunk), and how far into
    // the plate a model may sink: each model is lifted (out from the capsid) so it rests on the plate, whole.
    const float k_LineAbovePlate = 4f, k_Sunk = 1f;

    // The tube meshes' rings (CapTubes.Sweep): 16 sides, the first vertex repeated, then a disc at each end.
    const int k_RingVertices = 17;

    struct Bead
    {
        public Vector3 at;
        public float radius;
    }

    // One turn, contoured: its vertices (x and y across, z along, Å; z from 0 to the pitch), facing out; quads within
    // the turn; quads across its start (between the last cells of the turn before and its own first cells, or the
    // tube's + end); the flat end where a tube starts or stops, and the quads joining it to the turn.
    class Turn
    {
        public float pitch, lift;
        public readonly List<Vector3> vertices = new(), normals = new();
        public readonly List<int> quads = new(); // 4 vertices each
        public readonly List<(int corner, bool before)> seam = new(); // 4 each: a cell of the turn's first layer, or (before) of the last layer of the turn before
        public int[] firstLayer, lastLayer; // each cell across (x, y) of the first and last layers: its vertex, or -1
        public readonly List<Vector2> ends = new(); // the flat end's vertices (x, y)
        public readonly List<Vector3> endNormals = new(); // their normals as the sides of the helix (for the seam)
        public int[] endCells; // each cell across: its end vertex, or -1
        public readonly List<int> endQuads = new(); // 4 end vertices each
    }

    static readonly Dictionary<(Form, bool), Turn> s_Turns = new();
    static readonly Dictionary<Material, Material> s_TwoSided = new();

    /// <summary>
    /// The tubes' material for the models: the same, drawn from both sides. Where the grid is coarser than a gap
    /// between beads (between stacked bases, across a narrow groove) a few of a model's triangles fold over and face
    /// inward; drawn from both sides they show lit as the surface round them, not as holes.
    /// </summary>
    public static Material TwoSided(Material material)
    {
        if (material == null)
            return null;
        if (s_TwoSided.TryGetValue(material, out var made) && made != null)
            return made;
        made = new Material(material) { name = material.name + " (both sides)" };
        if (made.HasProperty("_Cull"))
            made.SetFloat("_Cull", (float)CullMode.Off);
        s_TwoSided[material] = made;
        return made;
    }
    static readonly Dictionary<(Mesh, Form, bool), Mesh> s_Models = new();

    /// <summary>
    /// The model of this form along a tube (its mesh as Tunnel > Movie > Build Pentamer Assembly made it: rings round its centre
    /// line, u its length in Å along it), in the tube's own frame; made the first time and kept. Null if the mesh can't
    /// be read.
    /// </summary>
    public static Mesh Along(Mesh tube, Form form, float unitsPerAngstrom, bool detailed = false)
    {
        if (tube == null || !tube.isReadable)
            return null;
        if (s_Models.TryGetValue((tube, form, detailed), out var made) && made != null)
            return made;
        var model = Lay(tube, Contour(form, detailed), form, unitsPerAngstrom);
        model.name += detailed ? " (detailed)" : "";
        s_Models[(tube, form, detailed)] = model;
        return model;
    }

    /// <summary>How far (Å) a model of this form is lifted off its tube's centre line, out from the capsid, to rest on the
    /// plate: its own axis is this far above the line.</summary>
    public static float Lift(Form form, bool detailed = false) => Contour(form, detailed).lift;

    /// <summary>How many vertices each end of a model has (the last 4 times this many of its vertices are, in turn: its
    /// + end's and − end's sides, then its + end's and − end's flat faces).</summary>
    public static int EndVertices(Form form, bool detailed = false) => Contour(form, detailed).ends.Count;

    // The beads of one form's helix (both strands, or strand I alone), from a turn before to a turn after [0, pitch), so the density over a turn
    // is the same at its start as at its end.
    static List<Bead> Beads(Form form, bool detailed)
    {
        var shape = Of(form);
        float twist = 360f / shape.pairs;
        var beads = new List<Bead>();
        float inclination = shape.inclination * Mathf.Deg2Rad;
        // A point of the base pair (3DNA's frame: x toward the major groove, y toward strand I) to the helix's frame.
        Vector3 Place(int pair, float x, float y)
        {
            float px = x + shape.displacement, py = y * Mathf.Cos(inclination), pz = y * Mathf.Sin(inclination);
            // Turned about the axis by the pair's twist, counterclockwise in the right-handed (x, y, along) frame:
            // a right-handed helix.
            float angle = twist * pair * Mathf.Deg2Rad, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            return new Vector3(px * cos - py * sin, px * sin + py * cos, pz + pair * shape.rise);
        }
        var sugars = new Dictionary<(int, int), Vector3>();
        float backbone = detailed ? k_SugarRadius : k_BackboneRadius;
        bool single = Single(form);
        var strands = single ? new[] { 1 } : new[] { 1, -1 };
        for (int pair = -shape.pairs - 1; pair <= 2 * shape.pairs + 1; pair++)
        {
            if (detailed)
            {
                // The bases: two rows of beads from one sugar to the other (one strand: from its sugar to the middle).
                foreach (float x in new[] { -1.2f, 0.9f })
                    foreach (float y in single ? new[] { 4f, 1.35f } : new[] { -4f, -1.35f, 1.35f, 4f })
                        beads.Add(new Bead { at = Place(pair, x, y), radius = k_BaseRadius });
            }
            else
            {
                // The bases: one bead each, the two together a rung from one strand to the other.
                foreach (float y in single ? new[] { 3.2f } : new[] { -3.2f, 3.2f })
                    beads.Add(new Bead { at = Place(pair, -0.2f, y), radius = k_LightBaseRadius });
            }
            // The sugars, just out from each base's C1' (at x -2.48, y ±5.35).
            foreach (int strand in strands)
            {
                var sugar = Place(pair, -2.9f, strand * 6.7f);
                sugars[(pair, strand)] = sugar;
                beads.Add(new Bead { at = sugar, radius = backbone });
            }
        }
        // A phosphate between each sugar and the next along its strand, out at the phosphates' radius (or just
        // outside the sugars): light, with the sugars one smooth strand.
        for (int pair = -shape.pairs - 1; pair <= 2 * shape.pairs; pair++)
            foreach (int strand in strands)
            {
                var a = sugars[(pair, strand)];
                var b = sugars[(pair + 1, strand)];
                var across = new Vector2(a.x + b.x, a.y + b.y);
                float radius = Mathf.Max(shape.phosphates, new Vector2(a.x, a.y).magnitude + 1.2f, new Vector2(b.x, b.y).magnitude + 1.2f);
                var mid = across.normalized * radius;
                beads.Add(new Bead { at = new Vector3(mid.x, mid.y, (a.z + b.z) / 2f), radius = detailed ? k_PhosphateRadius : k_BackboneRadius });
            }
        return beads;
    }

    static float Density(Level level, List<Bead> beads, Vector3 p, out Vector3 gradient)
    {
        float sum = 0f;
        gradient = Vector3.zero;
        foreach (var bead in beads)
        {
            var d = p - bead.at;
            float inverse = 1f / (bead.radius * bead.radius);
            float d2 = d.sqrMagnitude * inverse;
            if (d2 >= level.cutoff)
                continue;
            float w = Mathf.Exp(-level.blobbiness * (d2 - 1f));
            sum += w;
            gradient += w * -2f * level.blobbiness * inverse * d;
        }
        return sum;
    }

    // One turn of a form, contoured by surface nets (a vertex in each grid cell the surface crosses, at the mean of
    // its edge crossings; a quad across each grid edge it crosses), round along the helix so its end matches its
    // start.
    static Turn Contour(Form form, bool detailed)
    {
        if (s_Turns.TryGetValue((form, detailed), out var known))
            return known;
        var level = Level.Of(detailed);
        float started = Time.realtimeSinceStartup;
        var beads = Beads(form, detailed);
        var turn = new Turn { pitch = Pitch(form) };
        int layers = Mathf.Max(8, Mathf.RoundToInt(turn.pitch / level.step)); // slices along a turn (and cells: round)
        float along = turn.pitch / layers;
        int n = Mathf.RoundToInt(2f * level.reach / level.step) + 1; // samples across, each way
        float across = 2f * level.reach / (n - 1);
        Vector3 Point(float z, float x, float y) => new(-level.reach + x * across, -level.reach + y * across, z * along);
        var density = new float[layers, n, n];
        for (int z = 0; z < layers; z++)
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                    density[z, x, y] = Density(level, beads, Point(z, x, y), out _) - 1f;
        // Nothing at the grid's sides.
        for (int z = 0; z < layers; z++)
            for (int i = 0; i < n; i++)
            {
                density[z, 0, i] = density[z, n - 1, i] = density[z, i, 0] = density[z, i, n - 1] = -1f;
            }
        float D(int z, int x, int y) => density[(z % layers + layers) % layers, x, y];

        // A vertex in each cell the surface crosses: layer z (between slices z and z + 1), across (x, y).
        int cells = n - 1;
        var cellVertex = new int[layers, cells, cells];
        var corners = new Vector3Int[8];
        for (int c = 0; c < 8; c++)
            corners[c] = new Vector3Int(c & 1, (c >> 1) & 1, (c >> 2) & 1); // (z, x, y)
        int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
        var values = new float[8];
        for (int z = 0; z < layers; z++)
            for (int x = 0; x < cells; x++)
                for (int y = 0; y < cells; y++)
                {
                    cellVertex[z, x, y] = -1;
                    int inside = 0;
                    for (int c = 0; c < 8; c++)
                        if ((values[c] = D(z + corners[c].x, x + corners[c].y, y + corners[c].z)) > 0f)
                            inside++;
                    if (inside == 0 || inside == 8)
                        continue;
                    var sum = Vector3.zero;
                    int crossings = 0;
                    for (int e = 0; e < 12; e++)
                    {
                        float a = values[edges[e, 0]], b = values[edges[e, 1]];
                        if (a > 0f == b > 0f)
                            continue;
                        sum += Vector3.Lerp(corners[edges[e, 0]], corners[edges[e, 1]], a / (a - b));
                        crossings++;
                    }
                    var at = sum / crossings; // (z, x, y) within the cell
                    var p = Point(z + at.x, x + at.y, y + at.z);
                    Density(level, beads, p, out var gradient);
                    cellVertex[z, x, y] = turn.vertices.Count;
                    turn.vertices.Add(p);
                    turn.normals.Add(-gradient.normalized);
                }

        // Quads: across each edge along the helix (z) within the turn, and each edge across it (x, y) at slices 1 to
        // the last; the edges across at slice 0 make the seam with the turn before.
        int V(int z, int x, int y) => cellVertex[z, x, y];
        for (int z = 0; z < layers; z++)
            for (int x = 1; x < n - 1; x++)
                for (int y = 1; y < n - 1; y++)
                {
                    bool here = D(z, x, y) > 0f;
                    if (here != D(z + 1, x, y) > 0f)
                        turn.quads.AddRange(Facing(turn.vertices, here ? Vector3.forward : Vector3.back, V(z, x - 1, y - 1), V(z, x, y - 1), V(z, x, y), V(z, x - 1, y)));
                }
        for (int z = 0; z < layers; z++)
            for (int x = 0; x < n - 1; x++)
                for (int y = 0; y < n - 1; y++)
                {
                    bool here = D(z, x, y) > 0f;
                    // Along x: the cells round it are (layer z - 1 or z, y - 1 or y).
                    if (y > 0 && here != D(z, x + 1, y) > 0f)
                        Quad(turn, z, layers, here ? Vector3.right : Vector3.left, (z - 1, x, y - 1), (z, x, y - 1), (z, x, y), (z - 1, x, y), cellVertex);
                    // Along y: (layer z - 1 or z, x - 1 or x).
                    if (x > 0 && here != D(z, x, y + 1) > 0f)
                        Quad(turn, z, layers, here ? Vector3.up : Vector3.down, (z - 1, x - 1, y), (z - 1, x, y), (z, x, y), (z, x - 1, y), cellVertex);
                }
        turn.firstLayer = new int[cells * cells];
        turn.lastLayer = new int[cells * cells];
        for (int x = 0; x < cells; x++)
            for (int y = 0; y < cells; y++)
            {
                turn.firstLayer[x * cells + y] = cellVertex[0, x, y];
                turn.lastLayer[x * cells + y] = cellVertex[layers - 1, x, y];
            }

        // The flat end (slice 0, where every tube starts and ends): a vertex in each cell across with anything inside,
        // where the surface crosses its sides if it does (so the end's edge is the helix's own), else at its middle;
        // a quad round each point inside.
        turn.endCells = new int[cells * cells];
        for (int x = 0; x < cells; x++)
            for (int y = 0; y < cells; y++)
            {
                turn.endCells[x * cells + y] = -1;
                float a = D(0, x, y), b = D(0, x + 1, y), c = D(0, x + 1, y + 1), d = D(0, x, y + 1);
                if (a <= 0f && b <= 0f && c <= 0f && d <= 0f)
                    continue;
                var sum = Vector2.zero;
                int crossings = 0;
                void Cross(float p, float q, Vector2 from, Vector2 to)
                {
                    if (p > 0f == q > 0f)
                        return;
                    sum += Vector2.Lerp(from, to, p / (p - q));
                    crossings++;
                }
                Cross(a, b, new Vector2(0, 0), new Vector2(1, 0));
                Cross(b, c, new Vector2(1, 0), new Vector2(1, 1));
                Cross(c, d, new Vector2(1, 1), new Vector2(0, 1));
                Cross(d, a, new Vector2(0, 1), new Vector2(0, 0));
                var at = crossings > 0 ? sum / crossings : new Vector2(0.5f, 0.5f);
                var p3 = Point(0f, x + at.x, y + at.y);
                Density(level, beads, p3, out var gradient);
                turn.endCells[x * cells + y] = turn.ends.Count;
                turn.ends.Add(new Vector2(p3.x, p3.y));
                turn.endNormals.Add(-gradient.normalized);
            }
        var ends3 = turn.ends.ConvertAll(e => new Vector3(e.x, e.y, 0f));
        for (int x = 1; x < n - 1; x++)
            for (int y = 1; y < n - 1; y++)
                if (D(0, x, y) > 0f)
                    // Facing back along the helix: the + end's face (the − end's is the same, turned round).
                    turn.endQuads.AddRange(Facing(ends3, Vector3.back, turn.endCells[(x - 1) * cells + y - 1], turn.endCells[x * cells + y - 1], turn.endCells[x * cells + y], turn.endCells[(x - 1) * cells + y]));
        float outer = 0f;
        foreach (var v in turn.vertices)
            outer = Mathf.Max(outer, new Vector2(v.x, v.y).magnitude);
        turn.lift = Mathf.Max(0f, outer - k_LineAbovePlate - k_Sunk);
        s_Turns[(form, detailed)] = turn;
        Debug.Log($"[Movie] {form} model ({(detailed ? "detailed" : "light")}): made in {(Time.realtimeSinceStartup - started) * 1000f:0} ms, one turn of {turn.pitch:0.0} Å, {turn.vertices.Count} vertices, {turn.quads.Count / 2 + turn.seam.Count / 2} triangles, {outer:0.0} Å round, lifted {turn.lift:0.0} Å; its ends {turn.endQuads.Count / 2} triangles");
        return turn;
    }

    // A quad across an edge at slice z: within the turn, or (at slice 0) on the seam, its cells in layer -1 being the
    // turn before's last layer.
    static void Quad(Turn turn, int z, int layers, Vector3 outward, (int z, int x, int y) a, (int z, int x, int y) b, (int z, int x, int y) c, (int z, int x, int y) d, int[,,] cellVertex)
    {
        int cells = cellVertex.GetLength(1);
        if (z > 0)
        {
            turn.quads.AddRange(Facing(turn.vertices, outward, cellVertex[a.z, a.x, a.y], cellVertex[b.z, b.x, b.y], cellVertex[c.z, c.x, c.y], cellVertex[d.z, d.x, d.y]));
            return;
        }
        // On the seam: the cells of layer -1 are the turn before's last, a turn back.
        var corners = new[] { a, b, c, d };
        var at = new List<Vector3>();
        foreach (var q in corners)
            at.Add(q.z < 0 ? turn.vertices[cellVertex[layers - 1, q.x, q.y]] - new Vector3(0f, 0f, turn.pitch) : turn.vertices[cellVertex[0, q.x, q.y]]);
        var order = Facing(at, outward, 0, 1, 2, 3);
        foreach (int k in order)
            turn.seam.Add((corners[k].x * cells + corners[k].y, corners[k].z < 0));
    }

    // A quad's corners in the order that faces it outward (seen from outside, its corners run counterclockwise in the
    // turn's own right-handed frame).
    static int[] Facing(List<Vector3> at, Vector3 outward, int a, int b, int c, int d)
    {
        var area = Vector3.Cross(at[b] - at[a], at[c] - at[a]) + Vector3.Cross(at[c] - at[a], at[d] - at[a]);
        return Vector3.Dot(area, outward) >= 0f ? new[] { a, b, c, d } : new[] { a, d, c, b };
    }

    // The turn laid along a tube a whole number of times, each end closed flat.
    static Mesh Lay(Mesh tube, Turn turn, Form form, float unitsPerAngstrom)
    {
        // The tube's centre line and frame at each ring, and how far along it each ring is (Å).
        var tubeVertices = tube.vertices;
        var tubeNormals = tube.normals;
        var tubeUv = tube.uv;
        int rings = (tubeVertices.Length - 2 * k_RingVertices) / k_RingVertices;
        if (rings < 2 || tubeNormals.Length != tubeVertices.Length || tubeUv.Length != tubeVertices.Length)
            return null;
        var centres = new Vector3[rings];
        var ups = new Vector3[rings];
        var sides = new Vector3[rings];
        var lengths = new float[rings];
        for (int r = 0; r < rings; r++)
        {
            var sum = Vector3.zero;
            for (int j = 0; j < k_RingVertices - 1; j++)
                sum += tubeVertices[r * k_RingVertices + j];
            centres[r] = sum / (k_RingVertices - 1);
            ups[r] = tubeNormals[r * k_RingVertices];
            sides[r] = tubeNormals[r * k_RingVertices + (k_RingVertices - 1) / 4];
            lengths[r] = tubeUv[r * k_RingVertices].x;
        }
        float length = lengths[rings - 1];
        int turns = Turns(length, form);
        float stretch = length / (turns * turn.pitch);

        // Where along the tube (Å): its centre, and its frame (up, side and along: the tube's own, so the same as its
        // neighbour's where they meet).
        void Frame(float s, out Vector3 centre, out Vector3 up, out Vector3 side, out Vector3 tangent)
        {
            int lo = 0, hi = rings - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (lengths[mid] <= s)
                    lo = mid;
                else
                    hi = mid;
            }
            float t = Mathf.Clamp01((s - lengths[lo]) / Mathf.Max(1e-6f, lengths[hi] - lengths[lo]));
            centre = Vector3.Lerp(centres[lo], centres[hi], t);
            up = Vector3.Lerp(ups[lo], ups[hi], t);
            side = Vector3.Lerp(sides[lo], sides[hi], t);
            tangent = Vector3.Cross(up, side).normalized;
            up = (up - tangent * Vector3.Dot(up, tangent)).normalized;
            side = Vector3.Cross(tangent, up);
        }

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        // A point of the turn (x, y across, z along, Å; its normal too) laid at a place along the tube.
        void Add(float s, Vector3 p, Vector3 normal)
        {
            Frame(s, out var centre, out var up, out var side, out var tangent);
            // x along up and y along -side: the turn's frame (x, y, along) is right-handed, as the helix is.
            vertices.Add(centre + ((p.x + turn.lift) * up - p.y * side) * unitsPerAngstrom);
            normals.Add((normal.x * up - normal.y * side + normal.z / stretch * tangent).normalized);
            uv.Add(new Vector2(s, 0f));
        }

        // The turns.
        int perTurn = turn.vertices.Count;
        for (int t = 0; t < turns; t++)
            for (int v = 0; v < perTurn; v++)
            {
                var p = turn.vertices[v];
                Add((t * turn.pitch + p.z) * stretch, p, turn.normals[v]);
            }
        // Each end: its sides (as the helix's sides, joined to the turns) and its face (flat, facing out of the tube).
        int ends = turn.ends.Count;
        int plusSides = vertices.Count;
        for (int e = 0; e < ends; e++)
            Add(0f, turn.ends[e], turn.endNormals[e]);
        int minusSides = vertices.Count;
        for (int e = 0; e < ends; e++)
            Add(length, turn.ends[e], turn.endNormals[e]);
        int plusFace = vertices.Count;
        Frame(0f, out _, out _, out _, out var plusTangent);
        for (int e = 0; e < ends; e++)
        {
            Add(0f, turn.ends[e], Vector3.zero);
            normals[^1] = -plusTangent;
        }
        int minusFace = vertices.Count;
        Frame(length, out _, out _, out _, out var minusTangent);
        for (int e = 0; e < ends; e++)
        {
            Add(length, turn.ends[e], Vector3.zero);
            normals[^1] = minusTangent;
        }

        var triangles = new List<int>(perTurn * turns * 6);
        // The turn's quads face out in its own right-handed frame; laid along the tube in Unity's (x up, y -side, z
        // along: its handedness turned round, as Unity's coordinates are left-handed), each is wound the other way round
        // to face out (Unity: front faces' corners clockwise seen from outside).
        Frame(0f, out _, out var up0, out var side0, out var along0);
        bool turnedRound = Vector3.Dot(Vector3.Cross(up0, -side0), along0) < 0f;
        void Quad(int a, int b, int c, int d, bool back = false)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0)
                return;
            if (back != turnedRound)
                triangles.AddRange(new[] { a, c, b, a, d, c });
            else
                triangles.AddRange(new[] { a, b, c, a, c, d });
        }
        for (int t = 0; t < turns; t++)
        {
            int at = t * perTurn;
            for (int q = 0; q < turn.quads.Count; q += 4)
                Quad(at + turn.quads[q], at + turn.quads[q + 1], at + turn.quads[q + 2], at + turn.quads[q + 3]);
        }
        // The seams: between each turn and the one before, at the + end between the end and the first turn, and at
        // the − end between the last turn and the end.
        int Corner(int t, (int cell, bool before) corner, bool minusEnd)
        {
            if (minusEnd)
                return corner.before ? Turned(t - 1, turn.lastLayer[corner.cell]) : Ended(minusSides, corner.cell);
            if (!corner.before)
                return Turned(t, turn.firstLayer[corner.cell]);
            return t == 0 ? Ended(plusSides, corner.cell) : Turned(t - 1, turn.lastLayer[corner.cell]);
        }
        int Turned(int t, int v) => v < 0 ? -1 : t * perTurn + v;
        int Ended(int first, int cell) => turn.endCells[cell] < 0 ? -1 : first + turn.endCells[cell];
        for (int t = 0; t <= turns; t++)
            for (int q = 0; q < turn.seam.Count; q += 4)
            {
                bool minusEnd = t == turns;
                Quad(Corner(t, turn.seam[q], minusEnd), Corner(t, turn.seam[q + 1], minusEnd), Corner(t, turn.seam[q + 2], minusEnd), Corner(t, turn.seam[q + 3], minusEnd));
            }
        for (int q = 0; q < turn.endQuads.Count; q += 4)
        {
            Quad(plusFace + turn.endQuads[q], plusFace + turn.endQuads[q + 1], plusFace + turn.endQuads[q + 2], plusFace + turn.endQuads[q + 3]);
            Quad(minusFace + turn.endQuads[q], minusFace + turn.endQuads[q + 1], minusFace + turn.endQuads[q + 2], minusFace + turn.endQuads[q + 3], true);
        }

        var mesh = new Mesh { name = $"{tube.name} {form} model", indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
