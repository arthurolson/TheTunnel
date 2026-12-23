using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The capped pentamers' outsides, made rather than sculpted: a smooth spherical plate over the pentamer at the cut,
/// and five round tubes lying on it, half sunk (a quarter of their width below the plate). Each tube runs from the
/// "+" magnet of one rim wall to the "−" magnet of another (or the same) wall, straight out of the wall over the
/// magnet, so where two pentamers meet in the capsid one's tube ends exactly where the other's begins, the same
/// circle facing the same way: across the capsid the tubes join into closed loops, each with a direction (+ to −).
/// No two tubes of a pentamer cross. There are 10 ways to do that (patterns, counting turns of the pentamer alike);
/// there is one capped pentamer for each (<see cref="k_CapPatterns"/>); Start puts in all 10 and two of them again,
/// chosen at random (see <see cref="PentamerAssembly.PiecesToStart"/>). Used by
/// <see cref="PentamerBuilder"/>.
/// </summary>
public static class CapTubes
{
    /// <summary>
    /// The 10 patterns: which of the 10 tube ends each tube joins. The ends are numbered round the pentamer, two on each
    /// rim wall (0 and 1 on the first wall, 2 and 3 on the next, ...), alternately "+" and "−", so any two that can be
    /// joined without crossing another tube join a "+" to a "−". 0: five U-turns, each back to its own wall; 9: five
    /// corners, each to the next wall; the rest mix them with tubes across the pentamer.
    /// </summary>
    public static readonly int[][] k_Patterns =
    {
        new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
        new[] { 0, 1, 2, 3, 4, 5, 6, 9, 7, 8 },
        new[] { 0, 1, 2, 3, 4, 9, 5, 6, 7, 8 },
        new[] { 0, 1, 2, 3, 4, 9, 5, 8, 6, 7 },
        new[] { 0, 1, 2, 5, 3, 4, 6, 9, 7, 8 },
        new[] { 0, 1, 2, 9, 3, 4, 5, 6, 7, 8 },
        new[] { 0, 1, 2, 9, 3, 4, 5, 8, 6, 7 },
        new[] { 0, 1, 2, 9, 3, 8, 4, 7, 5, 6 },
        new[] { 0, 3, 1, 2, 4, 9, 5, 6, 7, 8 },
        new[] { 0, 9, 1, 2, 3, 4, 5, 6, 7, 8 },
    };

    /// <summary>
    /// The pattern of each capped pentamer, 1 to 10: one of each. The capsid needs 12, so Start puts in two of them a
    /// second time, two different ones chosen at random each time, so that no pattern is favoured.
    /// </summary>
    public static readonly int[] k_CapPatterns = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

    /// <summary>A tube's width (Å).</summary>
    public const float k_Diameter = 16f;

    /// <summary>
    /// The bevel round the plate's top edge: how far in from the rim walls it starts on the plate, and how far down it
    /// goes at the walls (Å), so where two capped pieces meet a small groove shows their outlines. No deeper than a
    /// tube is sunk, so the tubes crossing there still sit on (in) the plate.
    /// </summary>
    public const float k_BevelWidth = 4f, k_BevelDepth = 3f;

    // How much of a tube's width lies below the plate.
    const float k_Sunk = 0.25f;

    // How far (as a fraction of the plate's radius) a tube's ends run straight out of the wall before curving.
    const float k_Straight = 0.2f;

    // How far round the pentamer's axis (°) each tube end is from its wall's middle.
    const float k_EndAngle = 18f;

    // Round each tube, and along it.
    const int k_Sides = 16, k_Samples = 100;

    /// <summary>One tube: its mesh in the toy's frame (u along it: ångströms from its "+" end), and its ends.</summary>
    public class Tube
    {
        public Vector3[] vertices, normals;
        public Vector2[] uv;
        public int[] triangles;
        public int plusWall, minusWall;
        public float length; // Å
        public Vector3 plusEnd, minusEnd; // its centre line's ends, on the walls
        public Vector3[] line; // its centre line, + to −
        public float[] along; // Å from its + end at each point of its line
    }

    /// <summary>
    /// A pentamer's frame for its cap, in the toy's frame: the capsid's centre, the pentamer's axis (out from the
    /// capsid's centre), its rim walls' outward normals, and its magnets (positions, signs, walls).
    /// </summary>
    public class Frame
    {
        public Vector3 centre, axis, e1, e2;
        public Vector3[] walls;
        public Vector3[] corners; // directions from the centre
        public float[] cornerAngles; // round the axis (radians)
        public float[] slotAngles; // the 10 tube ends round the axis, in order
        public Vector3[] slots; // directions from the centre
        public int[] slotWalls, slotSigns;

        public Frame(Vector3 centre, Vector3 axis, Vector3[] walls, Vector3[] charges, int[] signs, int[] chargeWalls)
        {
            this.centre = centre;
            if (Vector3.Dot(charges[0] - centre, axis) < 0f)
                axis = -axis;
            this.axis = axis.normalized;
            e1 = Vector3.Cross(this.axis, Mathf.Abs(this.axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            e2 = Vector3.Cross(this.axis, e1);
            // Outward: away from the pentamer's own axis.
            this.walls = walls.Select(w => Vector3.Dot(w, this.axis) > 0f ? -w.normalized : w.normalized).ToArray();
            var cornerList = new List<Vector3>();
            for (int i = 0; i < 5; i++)
                for (int j = i + 1; j < 5; j++)
                {
                    var c = Vector3.Cross(this.walls[i], this.walls[j]).normalized;
                    if (Vector3.Dot(c, this.axis) < 0f)
                        c = -c;
                    if (this.walls.All(w => Vector3.Dot(c, w) < 1e-4f))
                        cornerList.Add(c);
                }
            corners = cornerList.ToArray();
            cornerAngles = corners.Select(Angle).ToArray();
            // Two tube ends on each wall, on its magnets' sides of its middle: evenly round the pentamer (18° either side
            // of each wall's middle, 36° apart), so the ends are the same on both sides of every edge.
            var ends = new List<(float angle, Vector3 at, int wall, int sign)>();
            for (int i = 0; i < charges.Length; i++)
            {
                var w = this.walls[chargeWalls[i]];
                float middle = Angle(w); // the wall's middle is round the axis where its outward normal points
                var d = charges[i] - centre;
                d = (d - w * Vector3.Dot(d, w)).normalized;
                float side = Mathf.Sign(Mathf.DeltaAngle(middle * Mathf.Rad2Deg, Angle(d) * Mathf.Rad2Deg));
                float angle = middle + side * k_EndAngle * Mathf.Deg2Rad;
                ends.Add((angle, Edge(angle).at, chargeWalls[i], signs[i]));
            }
            ends.Sort((x, y) => x.angle.CompareTo(y.angle));
            // Numbered so that 0 and 1 share a wall.
            if (ends[0].wall != ends[1].wall)
            {
                ends.Add(ends[0]);
                ends.RemoveAt(0);
            }
            slotAngles = ends.Select(e => e.angle).ToArray();
            slots = ends.Select(e => e.at).ToArray();
            slotWalls = ends.Select(e => e.wall).ToArray();
            slotSigns = ends.Select(e => e.sign).ToArray();
        }

        public float Angle(Vector3 d) => Mathf.Atan2(Vector3.Dot(d, e2), Vector3.Dot(d, e1));

        public Vector3 Round(float angle) => Mathf.Cos(angle) * e1 + Mathf.Sin(angle) * e2;

        /// <summary>The edge of the pentamer (a direction from the capsid's centre) at this angle round its axis, and
        /// the way in from there: straight in from the wall, turning toward the middle near the corners.</summary>
        public (Vector3 at, Vector3 inward) Edge(float angle)
        {
            var d = Round(angle);
            float nearest = float.MaxValue;
            int wall = 0;
            for (int k = 0; k < 5; k++)
            {
                float out_ = Vector3.Dot(d, walls[k]);
                if (out_ <= 1e-6f)
                    continue;
                float t = -Vector3.Dot(axis, walls[k]) / out_;
                if (t < nearest)
                {
                    nearest = t;
                    wall = k;
                }
            }
            var at = (axis + d * nearest).normalized;
            var toMiddle = (axis - at * Vector3.Dot(axis, at)).normalized;
            float fromCorner = cornerAngles.Min(c => Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, c * Mathf.Rad2Deg)));
            float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fromCorner / 14f));
            var inward = Vector3.Lerp(-walls[wall], toMiddle, blend);
            inward = (inward - at * Vector3.Dot(inward, at)).normalized;
            return (at, inward);
        }

        /// <summary>The plate's edge inset this far (on the plane touching it at its middle, about radians) from the rim walls, at this angle.</summary>
        public Vector3 Inset(float angle, float inset) => CapTubes.Inset(this.axis, e1, e2, walls, angle, inset);

        // The edge smoothed over a span of angles that grows away from it, so lines inside don't kink at the corners.
        (Vector3 at, Vector3 inward) Smoothed(float angle, float depth)
        {
            float t = Mathf.Clamp01(depth / 0.6f);
            float span = 36f * Mathf.Deg2Rad * t * t * (3f - 2f * t);
            if (span < 1e-4f)
                return Edge(angle);
            Vector3 at = Vector3.zero, inward = Vector3.zero;
            for (int i = 0; i < 9; i++)
            {
                var (a, n) = Edge(angle + span * (i / 4f - 1f));
                at += a;
                inward += n;
            }
            at.Normalize();
            inward = (inward - at * Vector3.Dot(inward, at)).normalized;
            return (at, inward);
        }

        /// <summary>A point of the pentamer's face (a direction from the capsid's centre): <paramref name="depth"/> 0 on
        /// its edge at that angle, 1 at its middle, leaving the edge along <see cref="Edge"/>'s way in.</summary>
        public Vector3 Inside(float depth, float angle)
        {
            var (at, inward) = Smoothed(angle, depth);
            var pull = at + inward * k_Straight;
            var v = (1f - depth) * (1f - depth) * at + 2f * depth * (1f - depth) * pull + depth * depth * axis;
            return v.normalized;
        }

        /// <summary>
        /// A tube's centre line between two ends: drawn as the arc a disc's two edge points would make if they were
        /// joined at right angles to its rim (as lines in the hyperbolic plane are: such arcs never cross unless their
        /// ends interleave), the disc then laid on the pentamer's face. Directions from the capsid's centre.
        /// </summary>
        public Vector3[] Line(int from, int to, int samples)
        {
            if (slotWalls[from] == slotWalls[to])
                return UTurn(this, slots[from], slots[to], walls[slotWalls[from]], samples);
            float a = slotAngles[from], b = slotAngles[to];
            float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            var line = new Vector3[samples];
            if (Mathf.Abs(Mathf.Abs(d) - Mathf.PI) < 1e-3f)
            {
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (samples - 1f);
                    float rho = Mathf.Abs(1f - 2f * t);
                    line[i] = rho < 1e-4f ? axis : Inside(1f - rho, t < 0.5f ? a : b);
                }
            }
            else
            {
                float half = Mathf.Abs(d) / 2f, mid = a + d / 2f;
                var c = new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) / Mathf.Cos(half);
                float r = Mathf.Tan(half);
                var p0 = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) - c;
                var p1 = new Vector2(Mathf.Cos(b), Mathf.Sin(b)) - c;
                float a0 = Mathf.Atan2(p0.y, p0.x), a1 = Mathf.Atan2(p1.y, p1.x);
                float turn = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (samples - 1f);
                    var q = c + r * new Vector2(Mathf.Cos(a0 + turn * t), Mathf.Sin(a0 + turn * t));
                    float rho = Mathf.Min(1f, q.magnitude);
                    line[i] = Inside(1f - rho, Mathf.Atan2(q.y, q.x));
                }
            }
            // Its ends exactly over the magnets.
            line[0] = slots[from];
            line[samples - 1] = slots[to];
            return line;
        }
    }

    /// <summary>
    /// The plate: the pentamer's face on the sphere of this radius (toy units) about the capsid's centre, out to a little
    /// inside its rim walls, and a bevel from there down to the walls (<paramref name="bevelWidth"/> and
    /// <paramref name="bevelDepth"/> in toy units), facing out.
    /// </summary>
    public static (Vector3[] vertices, Vector3[] normals, int[] triangles) Plate(Frame f, float radius, float bevelWidth = 0f, float bevelDepth = 0f,
        int perWall = 24, int rings = 16)
    {
        var order = Enumerable.Range(0, f.corners.Length).OrderBy(i => f.cornerAngles[i]).ToArray();
        var outline = Enumerable.Range(0, order.Length).Select(k => f.corners[order[k]]).ToArray();
        return BevelledPlate(f.centre, f.axis, f.e1, f.e2, outline, a => f.Edge(a).at, a => f.Inset(a, bevelWidth / radius), radius, bevelDepth, perWall, rings);
    }

    /// <summary>
    /// A plate over a cell of the capsid (for the poliovirus pentamer and HK97's capsomers): its corners
    /// (<paramref name="outline"/>, directions in order round <paramref name="axis"/>), its edge and its edge inset by
    /// the bevel at each angle round the axis; the plate on the sphere of <paramref name="radius"/> out to the inset
    /// edge, then the bevel down by <paramref name="bevelDepth"/> to the edge.
    /// </summary>
    public static (Vector3[] vertices, Vector3[] normals, int[] triangles) BevelledPlate(Vector3 centre, Vector3 axis, Vector3 e1, Vector3 e2,
        Vector3[] outline, System.Func<float, Vector3> edge, System.Func<float, Vector3> inset, float radius, float bevelDepth, int perWall = 24, int rings = 16)
    {
        // Round the edge: every corner, and points between along each wall.
        float Angle(Vector3 d) => Mathf.Atan2(Vector3.Dot(d, e2), Vector3.Dot(d, e1));
        var angles = new List<float>();
        for (int k = 0; k < outline.Length; k++)
            for (int i = 0; i < perWall; i++)
                angles.Add(Angle(Vector3.Slerp(outline[k], outline[(k + 1) % outline.Length], i / (float)perWall)));
        int n = angles.Count;
        bool bevelled = bevelDepth > 0f;
        var rim = angles.Select(a => bevelled ? inset(a) : edge(a)).ToArray();
        var vertices = new List<Vector3> { centre + axis * radius };
        foreach (int ring in Enumerable.Range(1, rings))
        {
            float depth = ring / (float)rings;
            for (int i = 0; i < n; i++)
            {
                // Straight out from the middle to the edge (on the gnomonic plane), so the rings keep its shape.
                var flat = axis + (rim[i] / Vector3.Dot(rim[i], axis) - axis) * depth;
                vertices.Add(centre + flat.normalized * radius);
            }
        }
        var normals = vertices.Select(v => (v - centre).normalized).ToList();
        var triangles = new List<int>();
        for (int i = 0; i < n; i++)
            Add(triangles, vertices, normals, 0, 1 + i, 1 + (i + 1) % n);
        for (int ring = 1; ring < rings; ring++)
        {
            int inner = 1 + (ring - 1) * n, outer = 1 + ring * n;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Add(triangles, vertices, normals, inner + i, outer + i, outer + j);
                Add(triangles, vertices, normals, inner + i, outer + j, inner + j);
            }
        }
        if (bevelled)
        {
            // The bevel: its own corners (a sharp crease where it leaves the plate), facing up and out.
            int top = vertices.Count;
            var up = rim.Select(d => centre + d * radius).ToArray();
            var down = angles.Select(a => centre + edge(a) * (radius - bevelDepth)).ToArray();
            for (int i = 0; i < n; i++)
            {
                var along = up[(i + 1) % n] - up[(i + n - 1) % n];
                var normal = Vector3.Cross(down[i] - up[i], along).normalized;
                if (Vector3.Dot(normal, (up[i] - centre).normalized) < 0f)
                    normal = -normal;
                vertices.Add(up[i]);
                normals.Add(normal);
            }
            for (int i = 0; i < n; i++)
            {
                vertices.Add(down[i]);
                normals.Add(normals[top + i]);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Add(triangles, vertices, normals, top + i, top + n + i, top + n + j);
                Add(triangles, vertices, normals, top + i, top + n + j, top + j);
            }
        }
        return (vertices.ToArray(), normals.ToArray(), triangles.ToArray());
    }

    /// <summary>
    /// A cell's edge inset this far (on the plane touching the sphere at its middle; about radians) from its walls
    /// (planes through the capsid's centre, normals outward), at this angle round its axis: a direction from the centre.
    /// </summary>
    public static Vector3 Inset(Vector3 axis, Vector3 e1, Vector3 e2, IList<Vector3> walls, float angle, float inset)
    {
        var d = Mathf.Cos(angle) * e1 + Mathf.Sin(angle) * e2;
        float nearest = float.MaxValue;
        foreach (var w in walls)
        {
            float outward = Vector3.Dot(d, w);
            if (outward <= 1e-6f)
                continue;
            float across = new Vector2(Vector3.Dot(w, e1), Vector3.Dot(w, e2)).magnitude;
            nearest = Mathf.Min(nearest, (-Vector3.Dot(axis, w) - inset * across) / outward);
        }
        return (axis + d * Mathf.Max(0f, nearest)).normalized;
    }

    /// <summary>
    /// A tube's centre line from one end back to the other end on the same wall: a half circle on the plane touching
    /// the capsid at the cell's middle (its edges straight lines there), the ends' distance across, leaving and coming
    /// back square to the wall: round, rather than the tight hairpin the arcs between other ends would make.
    /// Directions from the capsid's centre.
    /// </summary>
    public static Vector3[] UTurn(Vector3 axis, Vector3 e1, Vector3 e2, Vector3 from, Vector3 to, Vector3 wall, int samples)
    {
        Vector2 Flat(Vector3 d) => new Vector2(Vector3.Dot(d, e1), Vector3.Dot(d, e2)) / Vector3.Dot(d, axis);
        Vector2 p0 = Flat(from), p1 = Flat(to);
        var middle = (p0 + p1) * 0.5f;
        float r = (p1 - p0).magnitude * 0.5f;
        var u = (p0 - middle) / r;
        var inward = -new Vector2(Vector3.Dot(wall, e1), Vector3.Dot(wall, e2));
        inward = (inward - u * Vector2.Dot(inward, u)).normalized;
        // Square to the wall on the sphere, not only on the flat plane (which is not quite the same away from the
        // middle): the flat direction that goes straight along the wall's normal at each end, and the half circle bent
        // a little near its ends to leave and arrive that way (Hermite terms that are zero at both ends).
        Vector2 Square(Vector2 at, float sign)
        {
            var d = sign * (wall - Vector3.Dot(wall, axis) * (axis + at.x * e1 + at.y * e2));
            return new Vector2(Vector3.Dot(d, e1), Vector3.Dot(d, e2)).normalized;
        }
        var leave = r * Square(p0, -1f) - r * inward;
        var arrive = r * Square(p1, 1f) + r * inward;
        var line = new Vector3[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = Mathf.PI * i / (samples - 1f), s = t / Mathf.PI;
            var p = middle + r * (Mathf.Cos(t) * u + Mathf.Sin(t) * inward)
                + Mathf.PI * (s * s * s - 2f * s * s + s) * leave + Mathf.PI * (s * s * s - s * s) * arrive;
            line[i] = (axis + p.x * e1 + p.y * e2).normalized;
        }
        line[0] = from;
        line[samples - 1] = to;
        return line;
    }

    static Vector3[] UTurn(Frame f, Vector3 from, Vector3 to, Vector3 wall, int samples) => UTurn(f.axis, f.e1, f.e2, from, to, wall, samples);

    // A triangle wound to face along its corners' normals (Unity: clockwise seen from the front).
    static void Add(List<int> triangles, IList<Vector3> v, IList<Vector3> n, int a, int b, int c)
    {
        var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (Vector3.Dot(face, n[a] + n[b] + n[c]) >= 0f)
            triangles.AddRange(new[] { a, b, c });
        else
            triangles.AddRange(new[] { a, c, b });
    }

    /// <summary>
    /// The pentamer's five tubes for a pattern, on the plate of this radius (toy units). Says how much room they leave
    /// (between tubes, and between a tube and walls other than where it ends).
    /// </summary>
    public static List<Tube> Tubes(Frame f, int pattern, float plateRadius, float unitsPerAngstrom, out string room, float diameter = k_Diameter)
    {
        float r = diameter * unitsPerAngstrom / 2f;
        float lineRadius = plateRadius + (1f - 2f * k_Sunk) * r; // its centre a quarter of its width above the plate
        var pairs = k_Patterns[pattern];
        var tubes = new List<Tube>();
        for (int i = 0; i < pairs.Length; i += 2)
        {
            int from = pairs[i], to = pairs[i + 1];
            if (f.slotSigns[from] < 0)
                (from, to) = (to, from); // from + to −
            var line = f.Line(from, to, k_Samples).Select(d => f.centre + d * lineRadius).ToArray();
            var along = new float[line.Length];
            for (int s = 1; s < line.Length; s++)
                along[s] = along[s - 1] + (line[s] - line[s - 1]).magnitude / unitsPerAngstrom;
            tubes.Add(Sweep(f, line, along, r, f.slotWalls[from], f.slotWalls[to], k_Sides, true));
        }
        // Room: centre lines at least a width apart, and clear of the walls but where they end.
        float between = float.MaxValue, walls = float.MaxValue;
        for (int i = 0; i < tubes.Count; i++)
        {
            for (int j = i + 1; j < tubes.Count; j++)
                foreach (var p in tubes[i].line)
                    between = Mathf.Min(between, tubes[j].line.Min(q => (p - q).magnitude));
            var t = tubes[i];
            for (int s = 0; s < t.line.Length; s++)
                for (int k = 0; k < 5; k++)
                {
                    bool ownEnd = (k == t.plusWall && s < k_Samples / 4) || (k == t.minusWall && s > 3 * k_Samples / 4);
                    if (!ownEnd)
                        walls = Mathf.Min(walls, -Vector3.Dot(t.line[s] - f.centre, f.walls[k]));
                }
        }
        room = $"tubes {between / unitsPerAngstrom - diameter:0.0} Å apart at least, {walls / unitsPerAngstrom - diameter / 2f:0.0} Å clear of other walls";
        return tubes;
    }

    /// <summary>
    /// A simpler copy of a tube, for a capsid seen from further off (see <see cref="PentamerLods"/>): this many sides
    /// round it, and this many points of its centre line (its own, evenly picked, ends kept), with no discs at its ends
    /// (in a closed capsid each end meets the next tube's). Its u is the same ångströms from its + end, so a loop's pulse
    /// runs along it as along the full tube.
    /// </summary>
    public static Tube Simplified(Frame f, Tube tube, int sides, int samples, float unitsPerAngstrom, float diameter = k_Diameter)
    {
        int n = tube.line.Length;
        samples = Mathf.Clamp(samples, 2, n);
        var picked = Enumerable.Range(0, samples).Select(i => Mathf.RoundToInt(i * (n - 1) / (samples - 1f))).ToArray();
        return Sweep(f, picked.Select(i => tube.line[i]).ToArray(), picked.Select(i => tube.along[i]).ToArray(), diameter * unitsPerAngstrom / 2f,
            tube.plusWall, tube.minusWall, sides, false);
    }

    // A round tube along a line (+ end first), its ends cut square on the walls, closed by flat discs (if discs).
    static Tube Sweep(Frame f, Vector3[] line, float[] along, float r, int plusIndex, int minusIndex, int sides, bool discs)
    {
        int n = line.Length;
        var plusWall = f.walls[plusIndex];
        var minusWall = f.walls[minusIndex];
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var tangents = new Vector3[n];
        for (int i = 0; i < n; i++)
            tangents[i] = (line[Mathf.Min(n - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized;
        // Square on the walls: in at the + end, out at the − end, so a neighbour's tube carries straight on.
        tangents[0] = -plusWall;
        tangents[n - 1] = minusWall;
        var rings = new (Vector3 up, Vector3 side)[n];
        for (int i = 0; i < n; i++)
        {
            var radial = (line[i] - f.centre).normalized;
            var up = (radial - tangents[i] * Vector3.Dot(radial, tangents[i])).normalized;
            rings[i] = (up, Vector3.Cross(tangents[i], up));
            for (int j = 0; j <= sides; j++)
            {
                float angle = 2f * Mathf.PI * j / sides;
                var normal = Mathf.Cos(angle) * up + Mathf.Sin(angle) * rings[i].side;
                vertices.Add(line[i] + normal * r);
                normals.Add(normal);
                uv.Add(new Vector2(along[i], j / (float)sides));
            }
        }
        var triangles = new List<int>();
        int row = sides + 1;
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * row + j, b = (i + 1) * row + j;
                Add(triangles, vertices, normals, a, b, b + 1);
                Add(triangles, vertices, normals, a, b + 1, a + 1);
            }
        // The discs at its ends.
        foreach (var (i, facing) in discs ? new[] { (0, -tangents[0]), (n - 1, tangents[n - 1]) } : new (int, Vector3)[0])
        {
            int middle = vertices.Count;
            vertices.Add(line[i]);
            normals.Add(facing);
            uv.Add(new Vector2(along[i], 0f));
            int first = vertices.Count;
            for (int j = 0; j < sides; j++)
            {
                float angle = 2f * Mathf.PI * j / sides;
                vertices.Add(line[i] + (Mathf.Cos(angle) * rings[i].up + Mathf.Sin(angle) * rings[i].side) * r);
                normals.Add(facing);
                uv.Add(new Vector2(along[i], 0f));
            }
            for (int j = 0; j < sides; j++)
                Add(triangles, vertices, normals, middle, first + j, first + (j + 1) % sides);
        }
        return new Tube
        {
            vertices = vertices.ToArray(),
            normals = normals.ToArray(),
            uv = uv.ToArray(),
            triangles = triangles.ToArray(),
            plusWall = plusIndex,
            minusWall = minusIndex,
            length = along[n - 1],
            plusEnd = line[0],
            minusEnd = line[n - 1],
            line = line,
            along = along,
        };
    }

    /// <summary>The pulse along a loop: dark behind, rising to its brightest at its head, which moves on (+ to −).</summary>
    public static Texture2D Pulse()
    {
        const int width = 256;
        var texture = new Texture2D(width, 4, TextureFormat.RGBA32, false) { name = "Tube pulse", wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color[width * 4];
        for (int x = 0; x < width; x++)
        {
            float t = (x + 0.5f) / width;
            // Rising over most of a period, then dropping quickly: a head with a tail behind it.
            float v = t < 0.85f ? Mathf.Pow(t / 0.85f, 3f) : Mathf.SmoothStep(1f, 0f, (t - 0.85f) / 0.15f);
            for (int y = 0; y < 4; y++)
                pixels[y * width + x] = new Color(v, v, v, 1f);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
}
