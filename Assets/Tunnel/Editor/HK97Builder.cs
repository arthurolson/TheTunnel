using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

/// <summary>
/// Makes the HK97 assembly movie's parts (see <see cref="PentamerAssembly"/> and <see cref="MovieDefinition.HK97Assembly"/>)
/// from the bacteriophage HK97 capsid (Assets/Molecules/viral capsids/HK97/HK97.glb, a Mol* export of its 7 chains and
/// the 420 copies that make the T = 7 capsid). It finds by their shape which chain is the penton's (on the five-fold
/// axes), groups the others into the 60 hexons, and gives each hexon to the one penton it touches, so the capsid falls
/// into 12 "pentamers", each a penton and its five hexons, whose sides follow the hexons' zigzag.
/// <list type="bullet">
/// <item>The plain pentamer (Toy_HK97 pentamer_Networked): the penton in one colour and the hexons in another, made
/// thick toward the capsid's centre (as the poliovirus pentamer is) by a solid base under each capsomer down to
/// <see cref="k_InnerFraction"/> of its width from the centre, with a + and a − peg magnet on each of its five sides
/// (on the hexon edge the capsid's 2-fold axis crosses, so + meets − across every side of the closed capsid), and
/// colliders that follow the zigzag: a convex hull over each capsomer's patch of the capsid (3% narrower) and a narrow
/// keel under the penton as deep as the base.</item>
/// <item>The capped pentamer (Toy_HK97 pentamer capped_Networked): the same, cut off at a sphere and a smooth plate
/// laid over each capsomer, with tubes on the plates chosen at each Start (see <see cref="CapsomerTubes"/>): a mesh
/// for every pair of the penton's ends and of one hexon's ends, so any pattern can be drawn.</item>
/// <item>The frozen capsid (Toy_HK97 capsid_Networked, a <see cref="PolioCapsid"/>).</item>
/// </list>
/// They are network prefabs (in every list the poliovirus pentamer is in), and the movie goes on the Box and Sphere
/// containers beside Poliovirus assembly. Runs from Tunnel > Movie > Build HK97 Assembly (and Build Containers puts
/// the movie on the containers). Log tag [Movie].
/// </summary>
static class HK97Builder
{
    const string k_ModelPath = "Assets/Molecules/viral capsids/HK97/HK97.glb";
    const string k_Folder = "Assets/Tunnel/Movie/Assembly/HK97";
    const string k_ContainerFolder = "Assets/Tunnel/Containers";
    const string k_AssemblyFolder = "Assets/Tunnel/Movie/Assembly";
    public const string k_PlainPath = k_Folder + "/Toy_HK97 pentamer_Networked.prefab";
    public const string k_CappedPath = k_Folder + "/Toy_HK97 pentamer capped_Networked.prefab";
    public const string k_CapsidPath = k_Folder + "/Toy_HK97 capsid_Networked.prefab";
    const string k_Name = PentamerAssembly.k_HK97Molecule;
    const string k_Title = "HK97 assembly";

    /// <summary>The penton's colour and the hexons'.</summary>
    public static readonly Color k_PentonColour = new(0.62f, 0.38f, 0.9f, 1f), k_HexonColour = new(0.4f, 0.78f, 0.62f, 1f);

    /// <summary>How far from the capsid's centre the thickened pentamer reaches, against its width (the poliovirus pentamer's: 65.9 / 178 Å).</summary>
    public const float k_InnerFraction = 0.37f;

    /// <summary>Where along each capsomer edge its two tube ends (and a side's two magnets) are, from each corner.</summary>
    public const float k_EndFraction = 0.26f;

    /// <summary>How far the tubes' arcs are drawn toward straight lines in their middles (see CellFrame.Straightened).</summary>
    public const float k_Straighten = 0.4f;

    /// <summary>The tubes' width (Å).</summary>
    public const float k_TubeDiameter = 14f;

    // How much of a tube's width lies below the plate.
    const float k_Sunk = 0.25f;

    // The colliders' patches, a little narrower than the capsomers' (as the poliovirus pentamer's hull is 3% smaller).
    const float k_ColliderShrink = 0.97f;

    // The molecular surface is kept no finer than this (Å), so the capsid of 12 stays light enough for the headset.
    const float k_SurfaceCell = 5.5f;

    // Meshes with at least this many triangles get simpler versions of themselves, at most this many.
    const int k_MinimumLodTriangles = 2000;
    const int k_MaximumLods = 8;

    // Round each tube, and along it.
    const int k_Sides = 12, k_Samples = 60;

    const float k_UnitsPerAngstrom = MoleculeToyGeometry.k_UnitsPerAngstrom;

    #region The model

    [Serializable] class Gltf { public GNode[] nodes; public GMesh[] meshes; public GAccessor[] accessors; public GView[] bufferViews; }
    [Serializable] class GNode { public int mesh = -1; public float[] matrix; }
    [Serializable] class GMesh { public GPrim[] primitives; }
    [Serializable] class GPrim { public GAttr attributes; public int indices = -1; }
    [Serializable] class GAttr { public int POSITION = -1; public int NORMAL = -1; }
    [Serializable] class GAccessor { public int bufferView; public int byteOffset; public int componentType; public int count; public string type; }
    [Serializable] class GView { public int buffer; public int byteOffset; public int byteLength; public int byteStride; }

    /// <summary>One chain's surface as Unity has it (x negated from the glTF's), in its own frame (Å).</summary>
    class ChainMesh
    {
        public Vector3[] vertices, normals;
        public int[] triangles;
        public Vector3 centroid;
    }

    /// <summary>One copy of a chain in the capsid.</summary>
    class Chain
    {
        public int mesh;
        public Matrix4x4 matrix; // its frame to the capsid's (Unity's handedness, Å)
        public Vector3 centre;
    }

    /// <summary>A penton or a hexon: its direction from the capsid's centre, its chains, and its patch of the capsid.</summary>
    class Capsomer
    {
        public bool penton;
        public Vector3 direction;
        public List<int> chains = new();
        public int tile;
        public int[] neighbours; // in order round it
        public Vector3[] corners; // corner k between neighbours k and k+1 (directions)
        public float top, high; // its base's top and its collider's top (Å from the centre)

        // Edge k is shared with neighbour k: from corner k-1 to corner k.
        public (Vector3 a, Vector3 b) Edge(int k) => (corners[(k + corners.Length - 1) % corners.Length], corners[k]);
    }

    static Matrix4x4 Mirror => Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));

    static (List<ChainMesh> meshes, List<Chain> chains) Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        int jsonLength = BitConverter.ToInt32(bytes, 12);
        var json = System.Text.Encoding.UTF8.GetString(bytes, 20, jsonLength);
        int binStart = 20 + jsonLength + 8;
        var gltf = JsonUtility.FromJson<Gltf>(json);
        Vector3[] Vec3(int index)
        {
            var a = gltf.accessors[index];
            var view = gltf.bufferViews[a.bufferView];
            int start = binStart + view.byteOffset + a.byteOffset, stride = view.byteStride > 0 ? view.byteStride : 12;
            var result = new Vector3[a.count];
            for (int i = 0; i < a.count; i++)
            {
                int o = start + i * stride;
                // glTF is right-handed, Unity left-handed: x negated, as glTFast imports it.
                result[i] = new Vector3(-BitConverter.ToSingle(bytes, o), BitConverter.ToSingle(bytes, o + 4), BitConverter.ToSingle(bytes, o + 8));
            }
            return result;
        }
        int[] Indices(int index)
        {
            var a = gltf.accessors[index];
            var view = gltf.bufferViews[a.bufferView];
            int start = binStart + view.byteOffset + a.byteOffset;
            var result = new int[a.count];
            for (int i = 0; i < a.count; i++)
                result[i] = a.componentType == 5125 ? (int)BitConverter.ToUInt32(bytes, start + 4 * i)
                    : a.componentType == 5123 ? BitConverter.ToUInt16(bytes, start + 2 * i) : bytes[start + i];
            return result;
        }
        var meshes = new List<ChainMesh>();
        foreach (var m in gltf.meshes)
        {
            var p = m.primitives[0];
            var mesh = new ChainMesh { vertices = Vec3(p.attributes.POSITION), triangles = Indices(p.indices) };
            mesh.normals = p.attributes.NORMAL >= 0 ? Vec3(p.attributes.NORMAL) : null;
            if (mesh.normals == null)
            {
                var temporary = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = mesh.vertices, triangles = mesh.triangles };
                temporary.RecalculateNormals();
                mesh.normals = temporary.normals;
                Object.DestroyImmediate(temporary);
            }
            // Unity draws a triangle's front where its corners turn clockwise: wound to face along the normals.
            double facing = 0;
            for (int t = 0; t < mesh.triangles.Length; t += 3)
            {
                var v = mesh.vertices;
                int a = mesh.triangles[t], b = mesh.triangles[t + 1], c = mesh.triangles[t + 2];
                facing += Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), mesh.normals[a] + mesh.normals[b] + mesh.normals[c]);
            }
            if (facing < 0)
                for (int t = 0; t < mesh.triangles.Length; t += 3)
                    (mesh.triangles[t + 1], mesh.triangles[t + 2]) = (mesh.triangles[t + 2], mesh.triangles[t + 1]);
            mesh.centroid = mesh.vertices.Aggregate(Vector3.zero, (s, v) => s + v) / mesh.vertices.Length;
            meshes.Add(mesh);
        }
        var chains = new List<Chain>();
        foreach (var n in gltf.nodes)
        {
            if (n.mesh < 0 || n.matrix == null || n.matrix.Length != 16)
                continue;
            var g = new Matrix4x4();
            for (int col = 0; col < 4; col++)
                for (int row = 0; row < 4; row++)
                    g[row, col] = n.matrix[col * 4 + row];
            var m = Mirror * g * Mirror;
            chains.Add(new Chain { mesh = n.mesh, matrix = m, centre = m.MultiplyPoint3x4(meshes[n.mesh].centroid) });
        }
        return (meshes, chains);
    }

    static float Degrees(Vector3 a, Vector3 b) => Vector3.Angle(a, b);

    /// <summary>
    /// The capsid as capsomers: the 12 pentons (5 copies of the chain on the five-fold axes each) and the 60 hexons
    /// (the other 6 chains of each copy of the asymmetric unit), each hexon given to the penton it touches. Returns why
    /// not, if the model isn't such a capsid.
    /// </summary>
    static string Capsomers(List<ChainMesh> meshes, List<Chain> chains, out Vector3 centre, List<Capsomer> capsomers, out string report)
    {
        capsomers.Clear();
        report = "";
        centre = chains.Aggregate(Vector3.zero, (s, c) => s + c.centre) / chains.Count;
        var c0 = centre;
        Vector3 Dir(Chain c) => (c.centre - c0).normalized;

        // The penton's chain: the one whose copies lie closest together (5 round each five-fold axis).
        int types = meshes.Count;
        var nearest = new float[types];
        for (int t = 0; t < types; t++)
        {
            var copies = chains.Where(c => c.mesh == t).Select(Dir).ToList();
            nearest[t] = copies.Min(a => copies.Where(b => b != a).Min(b => Degrees(a, b)));
        }
        int pentonType = Enumerable.Range(0, types).OrderBy(t => nearest[t]).First();
        var pentonChains = Enumerable.Range(0, chains.Count).Where(i => chains[i].mesh == pentonType).ToList();
        var left = new List<int>(pentonChains);
        while (left.Count > 0)
        {
            var seed = Dir(chains[left[0]]);
            var ring = left.Where(i => Degrees(Dir(chains[i]), seed) < 20f).ToList();
            left.RemoveAll(ring.Contains);
            var cap = new Capsomer { penton = true, chains = ring, direction = ring.Aggregate(Vector3.zero, (s, i) => s + Dir(chains[i])).normalized };
            capsomers.Add(cap);
        }
        if (capsomers.Count != 12 || capsomers.Any(c => c.chains.Count != 5))
            return $"chain {pentonType + 1}'s copies make {capsomers.Count} rings ({string.Join(", ", capsomers.Select(c => c.chains.Count))}), not 12 pentons of 5";

        // The hexons: the other chains of each copy of the asymmetric unit (copies that share their frame).
        var units = new Dictionary<string, List<int>>();
        for (int i = 0; i < chains.Count; i++)
        {
            if (chains[i].mesh == pentonType)
                continue;
            var m = chains[i].matrix;
            string key = string.Join(",", Enumerable.Range(0, 12).Select(k => Mathf.Round(m[k % 3, k / 3] * 200f)));
            if (!units.TryGetValue(key, out var list))
                units[key] = list = new List<int>();
            list.Add(i);
        }
        float worstSpread = 0f;
        foreach (var unit in units.Values)
        {
            var direction = unit.Aggregate(Vector3.zero, (s, i) => s + Dir(chains[i])).normalized;
            worstSpread = Mathf.Max(worstSpread, unit.Max(i => Degrees(Dir(chains[i]), direction)));
            capsomers.Add(new Capsomer { chains = unit, direction = direction });
        }
        int hexons = capsomers.Count(c => !c.penton);
        if (hexons != 60 || capsomers.Any(c => !c.penton && c.chains.Count != 6) || worstSpread > 15f)
            return $"the other chains make {hexons} groups ({string.Join(", ", capsomers.Where(c => !c.penton).Select(c => c.chains.Count).Distinct())} chains), spread up to {worstSpread:0}°: not 60 hexons";

        // Each hexon's penton: the one it touches.
        var pentons = capsomers.Where(c => c.penton).ToList();
        for (int i = 0; i < 12; i++)
            capsomers[i].tile = i;
        float nearestPenton = 0f, secondPenton = 180f;
        foreach (var hexon in capsomers.Where(c => !c.penton))
        {
            var order = Enumerable.Range(0, 12).OrderBy(k => Degrees(hexon.direction, pentons[k].direction)).ToList();
            hexon.tile = order[0];
            nearestPenton = Mathf.Max(nearestPenton, Degrees(hexon.direction, pentons[order[0]].direction));
            secondPenton = Mathf.Min(secondPenton, Degrees(hexon.direction, pentons[order[1]].direction));
        }
        var perTile = Enumerable.Range(0, 12).Select(t => capsomers.Count(c => !c.penton && c.tile == t)).ToList();
        if (perTile.Any(n => n != 5) || nearestPenton > 0.8f * secondPenton)
            return $"hexons per penton {string.Join(", ", perTile)}; hexons at most {nearestPenton:0.0}° from their penton, the next at least {secondPenton:0.0}°";

        // Each capsomer's neighbours, round it, and the corners of its patch (where three patches meet).
        foreach (var cap in capsomers)
        {
            int count = cap.penton ? 5 : 6;
            var d = cap.direction;
            var e1 = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var e2 = Vector3.Cross(d, e1);
            cap.neighbours = Enumerable.Range(0, capsomers.Count).Where(k => capsomers[k] != cap)
                .OrderBy(k => Degrees(d, capsomers[k].direction)).Take(count)
                .OrderBy(k => Mathf.Atan2(Vector3.Dot(capsomers[k].direction, e2), Vector3.Dot(capsomers[k].direction, e1))).ToArray();
            cap.corners = new Vector3[count];
            for (int k = 0; k < count; k++)
            {
                var n0 = capsomers[cap.neighbours[k]].direction;
                var n1 = capsomers[cap.neighbours[(k + 1) % count]].direction;
                var corner = Vector3.Cross(n0 - d, n1 - d).normalized;
                cap.corners[k] = Vector3.Dot(corner, d) < 0f ? -corner : corner;
            }
        }
        // Every corner is where three patches meet: the same point seen from each.
        float worstCorner = 0f;
        foreach (var cap in capsomers)
            foreach (var corner in cap.corners)
            {
                float best = 180f;
                foreach (int k in cap.neighbours)
                    best = Mathf.Min(best, capsomers[k].corners.Min(c => Degrees(c, corner)));
                worstCorner = Mathf.Max(worstCorner, best);
            }
        float pentonHexon = capsomers.Where(c => c.penton).Min(p => p.neighbours.Min(k => Degrees(p.direction, capsomers[k].direction)));
        float hexonHexon = capsomers.Where(c => !c.penton).Min(h => h.neighbours.Where(k => !capsomers[k].penton).Min(k => Degrees(h.direction, capsomers[k].direction)));
        report = $"{chains.Count} chains of {types} kinds; chain {pentonType + 1} is the penton's (its copies {nearest[pentonType]:0.0}° apart); " +
            $"60 hexons of 6 (each chain within {worstSpread:0.0}° of its hexon's middle), each touching one penton ({nearestPenton:0.0}° away; the next {secondPenton:0.0}°); " +
            $"penton to hexon {pentonHexon:0.0}°, hexon to hexon {hexonHexon:0.0}°; corners agree to {worstCorner * 60f:0.00}'";
        if (worstCorner > 0.5f)
            return $"the capsomers' patches don't meet ({worstCorner:0.0}°): {report}";
        return null;
    }

    #endregion

    #region The tubes' frame on one capsomer

    /// <summary>
    /// A capsomer's patch for its plate and tubes (directions from the capsid's centre): its edges are planes through
    /// the centre, as the poliovirus pentamer's rim walls are (see <see cref="CapTubes"/>), and its tube ends lie two
    /// on each edge, at <see cref="k_EndFraction"/> from each corner, the first (+) from the corner before.
    /// </summary>
    class CellFrame
    {
        public Vector3 axis, e1, e2;
        public Vector3[] walls, corners, slots;
        public float[] cornerAngles, slotAngles;
        public int[] slotWalls;

        // How far the tubes' arcs are drawn toward straight lines (0: arcs, as the poliovirus pentamer's).
        readonly float m_Straighten;

        public CellFrame(Capsomer cap, float endFraction = k_EndFraction, float straighten = k_Straighten)
        {
            m_Straighten = straighten;
            axis = cap.direction;
            e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            e2 = Vector3.Cross(axis, e1);
            int n = cap.corners.Length;
            corners = cap.corners;
            cornerAngles = corners.Select(Angle).ToArray();
            walls = new Vector3[n];
            slots = new Vector3[2 * n];
            slotWalls = new int[2 * n];
            for (int k = 0; k < n; k++)
            {
                var (a, b) = cap.Edge(k);
                var w = Vector3.Cross(a, b).normalized;
                walls[k] = Vector3.Dot(w, axis) > 0f ? -w : w; // outward: away from its middle
                slots[2 * k] = Vector3.Slerp(a, b, endFraction);
                slots[2 * k + 1] = Vector3.Slerp(a, b, 1f - endFraction);
                slotWalls[2 * k] = slotWalls[2 * k + 1] = k;
            }
            slotAngles = slots.Select(Angle).ToArray();
        }

        public float Angle(Vector3 d) => Mathf.Atan2(Vector3.Dot(d, e2), Vector3.Dot(d, e1));

        public Vector3 Round(float angle) => Mathf.Cos(angle) * e1 + Mathf.Sin(angle) * e2;

        /// <summary>The patch's edge at this angle round its axis, and the way in from there (straight in from the edge).</summary>
        public (Vector3 at, Vector3 inward) Edge(float angle)
        {
            var d = Round(angle);
            float nearest = float.MaxValue;
            int wall = 0;
            for (int k = 0; k < walls.Length; k++)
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
            float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fromCorner / 8f));
            var inward = Vector3.Lerp(-walls[wall], toMiddle, blend);
            inward = (inward - at * Vector3.Dot(inward, at)).normalized;
            return (at, inward);
        }

        (Vector3 at, Vector3 inward) Smoothed(float angle, float depth)
        {
            float t = Mathf.Clamp01(depth / 0.6f);
            float span = 30f * Mathf.Deg2Rad * t * t * (3f - 2f * t);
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

        public Vector3 Inside(float depth, float angle)
        {
            var (at, inward) = Smoothed(angle, depth);
            var pull = at + inward * 0.12f;
            var v = (1f - depth) * (1f - depth) * at + 2f * depth * (1f - depth) * pull + depth * depth * axis;
            return v.normalized;
        }

        /// <summary>A tube's centre line between two ends (as <see cref="CapTubes.Frame.Line"/>): such lines never cross unless their ends interleave.</summary>
        public Vector3[] Line(int from, int to, int samples)
        {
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
            line[0] = slots[from];
            line[samples - 1] = slots[to];
            return m_Straighten > 0f ? Straightened(line) : line;
        }

        // The patch seen from the capsid's centre on the plane touching it at its middle: its edges are straight lines there.
        Vector2 Flat(Vector3 d) => new Vector2(Vector3.Dot(d, e1), Vector3.Dot(d, e2)) / Vector3.Dot(d, axis);
        Vector3 Round(Vector2 p) => (axis + p.x * e1 + p.y * e2).normalized;

        /// <summary>
        /// The circular arc between two ends, drawn part of the way toward the straight line between them on that plane
        /// (most in the middle, not at all at the ends, so each still leaves its edge straight in): arcs that pass
        /// near the middle of a hexon crowd together there, straight lines between ends don't.
        /// </summary>
        Vector3[] Straightened(Vector3[] arc)
        {
            int samples = arc.Length;
            Vector2 p0 = Flat(arc[0]), p1 = Flat(arc[samples - 1]);
            var line = new Vector3[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (samples - 1f), bump = 4f * t * (1f - t);
                float w = m_Straighten * bump * bump;
                line[i] = Round(Vector2.Lerp(Flat(arc[i]), Vector2.Lerp(p0, p1, t), w));
            }
            return line;
        }

        /// <summary>The plate: the patch on the sphere of this radius about the centre, facing out (points, Å from the centre's frame).</summary>
        public (List<Vector3> vertices, List<Vector3> normals, List<int> triangles) Plate(Vector3 centre, float radius)
        {
            const int perEdge = 10, rings = 8;
            var angles = new List<float>();
            var order = Enumerable.Range(0, corners.Length).OrderBy(i => cornerAngles[i]).ToArray();
            for (int k = 0; k < order.Length; k++)
            {
                var c0 = corners[order[k]];
                var c1 = corners[order[(k + 1) % order.Length]];
                for (int i = 0; i < perEdge; i++)
                    angles.Add(Angle(Vector3.Slerp(c0, c1, i / (float)perEdge)));
            }
            var directions = new List<Vector3> { axis };
            for (int ring = 1; ring <= rings; ring++)
            {
                float depth = ring / (float)rings;
                foreach (float angle in angles)
                {
                    var (edge, _) = Edge(angle);
                    directions.Add((axis + (edge / Vector3.Dot(edge, axis) - axis) * depth).normalized);
                }
            }
            var vertices = directions.Select(d => centre + d * radius).ToList();
            var normals = directions.ToList();
            var triangles = new List<int>();
            int n = angles.Count;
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
            return (vertices, normals, triangles);
        }
    }

    // A triangle wound to face along its corners' normals (Unity: clockwise seen from the front).
    static void Add(List<int> triangles, IList<Vector3> v, IList<Vector3> n, int a, int b, int c)
    {
        var face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (Vector3.Dot(face, n[a] + n[b] + n[c]) >= 0f)
            triangles.AddRange(new[] { a, b, c });
        else
            triangles.AddRange(new[] { a, c, b });
    }

    /// <summary>One tube, swept round its centre line (+ end first), its ends square on their edges' planes, closed by discs.</summary>
    class Tube
    {
        public List<Vector3> vertices = new(), normals = new();
        public List<Vector2> uv = new();
        public List<int> triangles = new();
        public float length;
        public Vector3[] line;
    }

    static Tube Sweep(Vector3 centre, Vector3[] line, float r, Vector3 plusWall, Vector3 minusWall)
    {
        int n = line.Length;
        var tube = new Tube { line = line };
        var along = new float[n];
        for (int i = 1; i < n; i++)
            along[i] = along[i - 1] + (line[i] - line[i - 1]).magnitude;
        tube.length = along[n - 1];
        var tangents = new Vector3[n];
        for (int i = 0; i < n; i++)
            tangents[i] = (line[Mathf.Min(n - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized;
        tangents[0] = -plusWall;
        tangents[n - 1] = minusWall;
        var rings = new (Vector3 up, Vector3 side)[n];
        for (int i = 0; i < n; i++)
        {
            var radial = (line[i] - centre).normalized;
            var up = (radial - tangents[i] * Vector3.Dot(radial, tangents[i])).normalized;
            rings[i] = (up, Vector3.Cross(tangents[i], up));
            for (int j = 0; j <= k_Sides; j++)
            {
                float angle = 2f * Mathf.PI * j / k_Sides;
                var normal = Mathf.Cos(angle) * up + Mathf.Sin(angle) * rings[i].side;
                tube.vertices.Add(line[i] + normal * r);
                tube.normals.Add(normal);
                tube.uv.Add(new Vector2(along[i], j / (float)k_Sides));
            }
        }
        int row = k_Sides + 1;
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < k_Sides; j++)
            {
                int a = i * row + j, b = (i + 1) * row + j;
                Add(tube.triangles, tube.vertices, tube.normals, a, b, b + 1);
                Add(tube.triangles, tube.vertices, tube.normals, a, b + 1, a + 1);
            }
        foreach (var (i, facing) in new[] { (0, -tangents[0]), (n - 1, tangents[n - 1]) })
        {
            int middle = tube.vertices.Count;
            tube.vertices.Add(line[i]);
            tube.normals.Add(facing);
            tube.uv.Add(new Vector2(along[i], 0f));
            int first = tube.vertices.Count;
            for (int j = 0; j < k_Sides; j++)
            {
                float angle = 2f * Mathf.PI * j / k_Sides;
                tube.vertices.Add(line[i] + (Mathf.Cos(angle) * rings[i].up + Mathf.Sin(angle) * rings[i].side) * r);
                tube.normals.Add(facing);
                tube.uv.Add(new Vector2(along[i], 0f));
            }
            for (int j = 0; j < k_Sides; j++)
                Add(tube.triangles, tube.vertices, tube.normals, middle, first + j, first + (j + 1) % k_Sides);
        }
        return tube;
    }

    #endregion

    /// <summary>A mesh in progress (model frame, Å), turned into the pentamer's own frame when saved.</summary>
    class Part
    {
        public List<Vector3> vertices = new(), normals = new();
        public List<int> triangles = new();

        public void Append(IList<Vector3> v, IList<Vector3> n, IList<int> t)
        {
            int start = vertices.Count;
            vertices.AddRange(v);
            normals.AddRange(n);
            triangles.AddRange(t.Select(i => i + start));
        }
    }

    // A solid under a capsomer's patch, between two radii, flat-faced (each face its own corners).
    static void Prism(Part part, Vector3 centre, Vector3[] corners, float bottom, float top)
    {
        int n = corners.Length;
        var low = corners.Select(c => centre + c * bottom).ToArray();
        var high = corners.Select(c => centre + c * top).ToArray();
        var middle = (low.Aggregate(Vector3.zero, (s, v) => s + v) + high.Aggregate(Vector3.zero, (s, v) => s + v)) / (2 * n);
        void Face(IList<Vector3> polygon)
        {
            var mid = polygon.Aggregate(Vector3.zero, (s, v) => s + v) / polygon.Count;
            var normal = Vector3.Cross(polygon[1] - polygon[0], polygon[2] - polygon[0]).normalized;
            if (Vector3.Dot(normal, mid - middle) < 0f)
                normal = -normal;
            var v = polygon.ToList();
            var ns = Enumerable.Repeat(normal, v.Count).ToList();
            var t = new List<int>();
            for (int k = 1; k + 1 < v.Count; k++)
                Add(t, v, ns, 0, k, k + 1);
            part.Append(v, ns, t);
        }
        Face(low);
        Face(high);
        for (int k = 0; k < n; k++)
            Face(new[] { low[k], low[(k + 1) % n], high[(k + 1) % n], high[k] });
    }

    /// <summary>
    /// For choosing the tube ends' places: for each fraction of an edge, the nearest any two tubes' centre lines of one
    /// pattern come (Å), on the penton (42 ways) and on a hexon (132 ways), on a sphere of this radius.
    /// </summary>
    internal static string ExploreEnds(float[] fractions, float radius, float straighten)
    {
        var (meshes, chains) = Load(k_ModelPath);
        var caps = new List<Capsomer>();
        string problem = Capsomers(meshes, chains, out _, caps, out _);
        if (problem != null)
            return problem;
        var hexon = caps.First(c => !c.penton && c.tile == 0);
        string Nearest(Capsomer cap, float fraction)
        {
            var frame = new CellFrame(cap, fraction, straighten);
            int n = frame.slots.Length;
            var lines = new Dictionary<int, Vector3[]>();
            for (int plus = 0; plus < n; plus += 2)
                for (int minus = 1; minus < n; minus += 2)
                    lines[CapsomerTubes.ChordIndex(plus, minus, n)] = frame.Line(plus, minus, k_Samples).Select(d => d * radius).ToArray();
            float nearest = float.MaxValue;
            string worst = "";
            foreach (var partner in CapsomerTubes.Matchings(n))
            {
                var used = Enumerable.Range(0, n / 2).Select(i => (2 * i, partner[2 * i])).ToList();
                for (int x = 0; x < used.Count; x++)
                    for (int y = x + 1; y < used.Count; y++)
                    {
                        var a = lines[CapsomerTubes.ChordIndex(used[x].Item1, used[x].Item2, n)];
                        var b = lines[CapsomerTubes.ChordIndex(used[y].Item1, used[y].Item2, n)];
                        float d = a.Min(p => b.Min(q => (p - q).magnitude));
                        if (d < nearest)
                        {
                            nearest = d;
                            worst = $"{used[x].Item1}-{used[x].Item2} by {used[y].Item1}-{used[y].Item2}";
                        }
                    }
            }
            float edges = float.MaxValue;
            foreach (var pair in lines)
            {
                int plus = 2 * (pair.Key / (n / 2)), minus = 2 * (pair.Key % (n / 2)) + 1;
                var line = pair.Value;
                for (int s = 0; s < line.Length; s++)
                    for (int k = 0; k < frame.walls.Length; k++)
                        if (!((k == frame.slotWalls[plus] && s < k_Samples / 4) || (k == frame.slotWalls[minus] && s > 3 * k_Samples / 4)))
                            edges = Mathf.Min(edges, -Vector3.Dot(line[s], frame.walls[k]));
            }
            return $"{nearest:0.0} ({worst}), {edges:0.0} from other edges";
        }
        return string.Join("; ", fractions.Select(f => $"{f:0.00}: penton {Nearest(caps[0], f)}, hexon {Nearest(hexon, f)}"));
    }

    [MenuItem("Tunnel/Movie/Build HK97 Assembly")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        string report;
        try
        {
            report = BuildPieces();
        }
        catch (Exception e)
        {
            report = $"failed: {e}";
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { k_ContainerFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AddTo(root))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report += $"; the movie on {root.name}";
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Movie] Build HK97 Assembly: {report}");
        return report;
    });

    /// <summary>
    /// Puts the HK97 assembly movie on a container that has a 3D movie (beside its Poliovirus assembly), with its
    /// settings as the code has them and its pentamers and capsid. True if it has it now.
    /// </summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var assembly = container.GetComponents<PentamerAssembly>().FirstOrDefault(a => a.molecule == PentamerAssembly.k_HK97Molecule);
        if (assembly == null)
            assembly = container.AddComponent<PentamerAssembly>();
        else
        {
            var scratch = new GameObject("HK97 Assembly defaults") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                EditorUtility.CopySerialized(scratch.AddComponent<PentamerAssembly>(), assembly);
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }
        assembly.SetMolecule(PentamerAssembly.k_HK97Molecule, k_Title);
        var capped = AssetDatabase.LoadAssetAtPath<GameObject>(k_CappedPath);
        assembly.Configure(AssetDatabase.LoadAssetAtPath<GameObject>(k_PlainPath), capped != null ? new[] { capped } : new GameObject[0],
            AssetDatabase.LoadAssetAtPath<GameObject>(k_CapsidPath));
        return true;
    }

    static string BuildPieces()
    {
        if (!File.Exists(k_ModelPath))
            return $"no {k_ModelPath}";
        string polioToyPath = MoleculeLibraryBuilder.ToyPath(PentamerAssembly.k_Molecule);
        var polioToy = polioToyPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(polioToyPath) : null;
        if (polioToy == null || polioToy.GetComponent<PentamerCharges>() == null)
            return "no poliovirus pentamer toy to start from (run Tunnel > Movie > Build Pentamer Assembly)";
        var (meshes, chains) = Load(k_ModelPath);
        var caps = new List<Capsomer>();
        string problem = Capsomers(meshes, chains, out var C, caps, out string found);
        if (problem != null)
            return $"{k_ModelPath}: {problem}";

        // Pentamer 0: its penton, and its hexons in order, each the one before turned a fifth of a circle about the axis.
        var penton = caps[0];
        var axis = penton.direction;
        var mine = caps.Where(c => !c.penton && c.tile == 0).ToList();
        var hexonSlots = new List<Capsomer> { mine.OrderBy(h => Vector3.Angle(h.direction, Vector3.forward)).First() };
        float worstTurn = 0f;
        for (int k = 1; k < 5; k++)
        {
            var wanted = Quaternion.AngleAxis(72f * k, axis) * hexonSlots[0].direction;
            var match = mine.OrderBy(h => Vector3.Angle(h.direction, wanted)).First();
            worstTurn = Mathf.Max(worstTurn, Vector3.Angle(match.direction, wanted));
            hexonSlots.Add(match);
        }
        if (worstTurn > 0.5f || hexonSlots.Distinct().Count() != 5)
            return $"the hexons round penton 1 aren't five-fold ({worstTurn:0.0}° off)";
        var tile = new List<Capsomer> { penton };
        tile.AddRange(hexonSlots);

        // Radii (Å from the capsid's centre).
        Vector3 World(Chain c, Vector3 v) => c.matrix.MultiplyPoint3x4(v);
        IEnumerable<Vector3> Points(Capsomer cap) => cap.chains.SelectMany(i => meshes[chains[i].mesh].vertices.Select(v => World(chains[i], v)));
        float Percentile(List<float> sorted, float f) => sorted[Mathf.Clamp(Mathf.RoundToInt(f * (sorted.Count - 1)), 0, sorted.Count - 1)];
        foreach (var cap in tile)
        {
            var radii = Points(cap).Select(p => (p - C).magnitude).OrderBy(r => r).ToList();
            cap.top = Percentile(radii, 0.15f);
            cap.high = Percentile(radii, 0.9f);
        }
        var all = tile.SelectMany(Points).ToList();
        // The outer surface's radius in each direction: the plate goes where most of it reaches.
        var outer = new Dictionary<Vector3Int, float>();
        foreach (var p in all)
        {
            var q = p - C;
            float r = q.magnitude;
            var key = Vector3Int.RoundToInt(q / r * 25f);
            outer[key] = Mathf.Max(outer.TryGetValue(key, out float o) ? o : 0f, r);
        }
        float plateRadius = Percentile(outer.Values.OrderBy(r => r).ToList(), 0.25f);
        float tubeRadius = k_TubeDiameter / 2f;
        float lineRadius = plateRadius + (1f - 2f * k_Sunk) * tubeRadius;
        float rimRadius = all.Max(p => (p - C).magnitude);

        // Its own frame: the axis up, its origin on the axis halfway down the thickened pentamer, in toy units.
        var turn = Quaternion.FromToRotation(axis, Vector3.up);
        var flat = all.Select(p => turn * (p - C)).ToList();
        float width = Mathf.Max(flat.Max(v => v.x) - flat.Min(v => v.x), flat.Max(v => v.z) - flat.Min(v => v.z));
        float inner = k_InnerFraction * width;
        float originRadius = (inner + rimRadius) / 2f;
        var origin = C + axis * originRadius;
        Vector3 Own(Vector3 p) => turn * (p - origin) * k_UnitsPerAngstrom;
        Vector3 OwnDirection(Vector3 d) => turn * d;
        var ownCentre = Own(C);
        var ownAxis = Vector3.up;

        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder(k_AssemblyFolder, "HK97");

        // Its surface: the penton's chains and the hexons', each kept no finer than the surface cell.
        Part Surface(IEnumerable<Capsomer> which, float clip)
        {
            var part = new Part();
            foreach (var cap in which)
                foreach (int i in cap.chains)
                {
                    var m = meshes[chains[i].mesh];
                    var v = m.vertices.Select(x => World(chains[i], x)).ToArray();
                    var n = m.normals.Select(x => chains[i].matrix.MultiplyVector(x).normalized).ToArray();
                    if (clip > 0f)
                    {
                        var kv = new List<Vector3>();
                        var kn = new List<Vector3>();
                        var kt = new List<int>();
                        PentamerBuilder.ClipToSphere(v, n, m.triangles, C, clip, kv, kn, kt);
                        part.Append(kv, kn, kt);
                    }
                    else
                        part.Append(v, n, m.triangles);
                }
            return part;
        }
        Mesh Finish(Part surface, Part solid, string name)
        {
            var raw = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            raw.SetVertices(surface.vertices.Select(Own).ToList());
            raw.SetNormals(surface.normals.Select(n => OwnDirection(n)).ToList());
            raw.SetTriangles(surface.triangles, 0);
            var simple = MoleculeToyGeometry.Simplify(raw, k_SurfaceCell * k_UnitsPerAngstrom);
            Object.DestroyImmediate(raw);
            var v = simple.vertices.ToList();
            var n2 = simple.normals.ToList();
            var t = simple.triangles.ToList();
            Object.DestroyImmediate(simple);
            int start = v.Count;
            v.AddRange(solid.vertices.Select(Own));
            n2.AddRange(solid.normals.Select(OwnDirection));
            t.AddRange(solid.triangles.Select(i => i + start));
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v);
            mesh.SetNormals(n2);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            if (t.Count / 3 >= k_MinimumLodTriangles)
                MeshLodUtility.GenerateMeshLods(mesh, k_MaximumLods);
            return PentamerBuilder.SaveMesh(mesh, $"{k_Folder}/{name}.asset");
        }
        // The base under each capsomer (thickening it toward the centre, as the poliovirus pentamer's walls are).
        Part Base(IEnumerable<Capsomer> which)
        {
            var part = new Part();
            foreach (var cap in which)
                Prism(part, C, cap.corners, inner, cap.top);
            return part;
        }
        var pentonMesh = Finish(Surface(new[] { penton }, 0f), Base(new[] { penton }), $"{k_Name}_Penton");
        var hexonMesh = Finish(Surface(hexonSlots, 0f), Base(hexonSlots), $"{k_Name}_Hexons");

        // Capped: cut at the plate's sphere, a plate over each capsomer.
        Part Plates(IEnumerable<Capsomer> which)
        {
            var part = Base(which);
            foreach (var cap in which)
            {
                var (v, n, t) = new CellFrame(cap).Plate(C, plateRadius);
                part.Append(v, n, t);
            }
            return part;
        }
        var cappedPentonMesh = Finish(Surface(new[] { penton }, plateRadius), Plates(new[] { penton }), $"{k_Name} capped_Penton");
        var cappedHexonMesh = Finish(Surface(hexonSlots, plateRadius), Plates(hexonSlots), $"{k_Name} capped_Hexons");

        // Its weight: as the protein's (the volume its chains' surfaces enclose), as the poliovirus pentamer weighs as unthickened.
        double volume = 0;
        foreach (var cap in tile)
            foreach (int i in cap.chains)
            {
                var m = meshes[chains[i].mesh];
                var v = m.vertices.Select(x => Own(World(chains[i], x))).ToArray();
                volume += PentamerBuilder.SignedVolume(v, m.triangles);
            }
        volume = Math.Abs(volume);

        // Colliders: a convex hull over each capsomer's patch (a little narrower) from its base's top to near its own top,
        // and a narrow keel under the penton as deep as the base.
        var middle = Own(C + axis * ((inner + rimRadius) / 2f));
        Mesh Hull(string name, Vector3[] corners, Vector3 d, float low, float high, float shrink)
        {
            var points = corners.Select(c => Vector3.Slerp(d, c, shrink).normalized)
                .SelectMany(c => new[] { Own(C + c * low), Own(C + c * high) }).ToArray();
            return PentamerBuilder.SaveMesh(PentamerBuilder.ColliderMesh(name, points, middle, 1f), $"{k_Folder}/{name}.asset");
        }
        float cappedTop = plateRadius + (1f - k_Sunk) * k_TubeDiameter;
        var plainHulls = tile.Select((cap, i) => Hull($"{k_Name}_Collider {i}", cap.corners, cap.direction, cap.top, cap.high, k_ColliderShrink)).ToList();
        var cappedHulls = tile.Select((cap, i) => Hull($"{k_Name} capped_Collider {i}", cap.corners, cap.direction, cap.top, cappedTop, k_ColliderShrink)).ToList();
        var keel = Hull($"{k_Name}_Keel", penton.corners, penton.direction, inner, penton.top + 2f, 1f);

        // Its magnets: on each side, the hexon edge the capsid's 2-fold axis crosses, + and − either side of it.
        var pentonAxes = caps.Where(c => c.penton).Select(c => c.direction).ToList();
        var sides = new List<(int tile, Vector3 twoFold, Capsomer cap, int edge)>();
        foreach (var neighbourTile in tile.SelectMany(cap => cap.neighbours.Select(k => caps[k].tile)).Where(t => t != 0).Distinct())
        {
            var twoFold = (axis + pentonAxes[neighbourTile]).normalized;
            Capsomer best = null;
            int bestEdge = -1;
            float bestAngle = 180f;
            foreach (var cap in hexonSlots)
                for (int k = 0; k < cap.neighbours.Length; k++)
                {
                    if (caps[cap.neighbours[k]].tile != neighbourTile)
                        continue;
                    var (a, b) = cap.Edge(k);
                    float angle = Vector3.Angle((a + b).normalized, twoFold);
                    if (angle < bestAngle)
                    {
                        bestAngle = angle;
                        best = cap;
                        bestEdge = k;
                    }
                }
            if (best == null || bestAngle > 0.5f)
                return $"side toward pentamer {neighbourTile + 1}: no hexon edge on its 2-fold axis (nearest {bestAngle:0.0}°)";
            sides.Add((neighbourTile, twoFold, best, bestEdge));
        }
        if (sides.Count != 5)
            return $"pentamer 1 has {sides.Count} neighbours, not 5";
        var e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        var e2 = Vector3.Cross(axis, e1);
        sides = sides.OrderBy(s => Mathf.Atan2(Vector3.Dot(s.twoFold, e2), Vector3.Dot(s.twoFold, e1))).ToList();
        var positions = new List<Vector3>();
        var signs = new List<int>();
        var walls = new List<int>();
        var wallNormals = new List<Vector3>();
        var twoFolds = new List<Vector3>();
        float worstMeet = 0f;
        for (int w = 0; w < 5; w++)
        {
            var (_, twoFold, cap, edge) = sides[w];
            var (a, b) = cap.Edge(edge);
            float radius = (cap.top + cap.high) / 2f;
            var plus = C + Vector3.Slerp(a, b, k_EndFraction) * radius;
            var minus = C + Vector3.Slerp(a, b, 1f - k_EndFraction) * radius;
            var normal = Vector3.Cross(a, b).normalized;
            if (Vector3.Dot(normal, cap.direction) > 0f)
                normal = -normal;
            // Turned half a circle about the 2-fold axis, + lands on −.
            var half = Quaternion.AngleAxis(180f, twoFold);
            worstMeet = Mathf.Max(worstMeet, (C + half * (plus - C) - minus).magnitude);
            positions.Add(Own(plus));
            signs.Add(1);
            walls.Add(w);
            positions.Add(Own(minus));
            signs.Add(-1);
            walls.Add(w);
            wallNormals.Add(OwnDirection(normal));
            twoFolds.Add(OwnDirection(twoFold));
        }

        // The tubes: one for every pair of ends of the penton, and of the first hexon.
        var tubeMaterial = AssetDatabase.LoadAssetAtPath<Material>(k_AssemblyFolder + "/Pentamers/Tube.mat") ?? PentamerBuilder.TubeMaterial();
        (Mesh[] meshes, float[] lengths, Vector3[] ends, List<Tube> tubes, CellFrame frame) Chords(Capsomer cap, string name)
        {
            var frame = new CellFrame(cap);
            int n = frame.slots.Length;
            var result = new Mesh[n * n / 4];
            var lengths = new float[n * n / 4];
            var tubes = new List<Tube>(new Tube[n * n / 4]);
            for (int plus = 0; plus < n; plus += 2)
                for (int minus = 1; minus < n; minus += 2)
                {
                    var line = frame.Line(plus, minus, k_Samples).Select(d => C + d * lineRadius).ToArray();
                    var tube = Sweep(C, line, tubeRadius, frame.walls[frame.slotWalls[plus]], frame.walls[frame.slotWalls[minus]]);
                    int index = CapsomerTubes.ChordIndex(plus, minus, n);
                    var mesh = new Mesh { name = $"{name} tube {plus}-{minus}" };
                    mesh.SetVertices(tube.vertices.Select(Own).ToList());
                    mesh.SetNormals(tube.normals.Select(OwnDirection).ToList());
                    mesh.SetUVs(0, tube.uv);
                    mesh.SetTriangles(tube.triangles, 0);
                    mesh.RecalculateBounds();
                    result[index] = mesh;
                    lengths[index] = tube.length;
                    tubes[index] = tube;
                }
            return (result, lengths, frame.slots.Select(d => Own(C + d * lineRadius)).ToArray(), tubes, frame);
        }
        var pentonChords = Chords(penton, "HK97 penton");
        var hexonChords = Chords(hexonSlots[0], "HK97 hexon");
        // All the tubes in one asset (61 meshes).
        string tubesPath = $"{k_Folder}/HK97 tubes.asset";
        AssetDatabase.DeleteAsset(tubesPath);
        var allChords = pentonChords.meshes.Concat(hexonChords.meshes).ToList();
        AssetDatabase.CreateAsset(allChords[0], tubesPath);
        foreach (var mesh in allChords.Skip(1))
            AssetDatabase.AddObjectToAsset(mesh, tubesPath);

        // How much room the patterns leave: tubes of one pattern apart, and clear of the capsomer's other edges.
        string Room(List<int[]> matchings, (Mesh[] meshes, float[] lengths, Vector3[] ends, List<Tube> tubes, CellFrame frame) chords)
        {
            float between = float.MaxValue, edges = float.MaxValue;
            int n = chords.frame.slots.Length;
            foreach (var partner in matchings)
            {
                var lines = new List<(Tube tube, int plus, int minus)>();
                for (int i = 0; i < n; i++)
                    if (i % 2 == 0)
                        lines.Add((chords.tubes[CapsomerTubes.ChordIndex(i, partner[i], n)], i, partner[i]));
                for (int x = 0; x < lines.Count; x++)
                    for (int y = x + 1; y < lines.Count; y++)
                        foreach (var p in lines[x].tube.line)
                            between = Mathf.Min(between, lines[y].tube.line.Min(q => (p - q).magnitude));
            }
            for (int plus = 0; plus < n; plus += 2)
                for (int minus = 1; minus < n; minus += 2)
                {
                    var tube = chords.tubes[CapsomerTubes.ChordIndex(plus, minus, n)];
                    for (int s = 0; s < tube.line.Length; s++)
                        for (int k = 0; k < chords.frame.walls.Length; k++)
                        {
                            bool ownEnd = (k == chords.frame.slotWalls[plus] && s < k_Samples / 4) || (k == chords.frame.slotWalls[minus] && s > 3 * k_Samples / 4);
                            if (!ownEnd)
                                edges = Mathf.Min(edges, -Vector3.Dot(tube.line[s] - C, chords.frame.walls[k]));
                        }
                }
            return $"tubes at least {between - k_TubeDiameter:0.0} Å apart, {edges - tubeRadius:0.0} Å clear of other edges";
        }
        string pentonRoom = Room(CapsomerTubes.Matchings(CapsomerTubes.k_PentonEnds), pentonChords);
        string hexonRoom = Room(CapsomerTubes.Matchings(CapsomerTubes.k_HexonEnds), hexonChords);

        // Every tube end meets another's across its edge: the same point (the capsid's symmetry checked, not assumed).
        float worstEnd = 0f;
        foreach (var cap in tile)
        {
            var frame = new CellFrame(cap);
            for (int k = 0; k < cap.neighbours.Length; k++)
            {
                var other = caps[cap.neighbours[k]];
                var otherFrame = new CellFrame(other);
                int back = Array.IndexOf(other.neighbours, caps.IndexOf(cap));
                if (back < 0)
                {
                    worstEnd = float.MaxValue;
                    continue;
                }
                // My + (first on my edge) is its − (second on its edge), and the other way round.
                worstEnd = Mathf.Max(worstEnd, (frame.slots[2 * k] - otherFrame.slots[2 * back + 1]).magnitude * lineRadius,
                    (frame.slots[2 * k + 1] - otherFrame.slots[2 * back]).magnitude * lineRadius);
            }
        }

        // The prefabs, from the poliovirus pentamer's toy (its grab, two-hand scaling, network and physics).
        var template = polioToy.GetComponentsInChildren<MeshRenderer>(true).First().sharedMaterial;
        var pentonMaterial = PentamerBuilder.SaveMaterial(MoleculeToyGeometry.ColouredMaterial(template, k_PentonColour, "HK97 Penton"), $"{k_Folder}/HK97 Penton.mat");
        var hexonMaterial = PentamerBuilder.SaveMaterial(MoleculeToyGeometry.ColouredMaterial(template, k_HexonColour, "HK97 Hexon"), $"{k_Folder}/HK97 Hexon.mat");
        var peg = AssetDatabase.LoadAssetAtPath<Mesh>(k_AssemblyFolder + "/Charge Peg.asset");
        var plusMaterial = AssetDatabase.LoadAssetAtPath<Material>(k_AssemblyFolder + "/Charge Plus.mat");
        var minusMaterial = AssetDatabase.LoadAssetAtPath<Material>(k_AssemblyFolder + "/Charge Minus.mat");
        var ownTwoFolds = twoFolds.ToArray();

        void Make(string path, int kind, Mesh pentonDrawn, Mesh hexonDrawn, List<Mesh> hulls, Action<GameObject> extra)
        {
            var root = PrefabUtility.LoadPrefabContents(polioToyPath);
            try
            {
                root.name = Path.GetFileNameWithoutExtension(path);
                foreach (var old in root.GetComponentsInChildren<PentamerTubes>(true))
                    Object.DestroyImmediate(old);
                foreach (var old in root.GetComponentsInChildren<Transform>(true).Where(t => t != null && (t.name.StartsWith("Tube ") || t.name == "Tubes")).ToList())
                    if (old != null)
                        Object.DestroyImmediate(old.gameObject);
                // Drawn: the penton in its colour, the hexons in theirs, each with the toy's hover tint.
                var filter = root.GetComponentsInChildren<MeshFilter>(true).First(f => f.transform.parent != null && f.transform.parent.name.EndsWith("_Visual"));
                var visual = filter.transform.parent;
                visual.name = $"{k_Name}_Visual";
                foreach (Transform extraPart in visual.Cast<Transform>().Where(t => t != filter.transform).ToList())
                    Object.DestroyImmediate(extraPart.gameObject);
                filter.name = $"{k_Name}_Penton";
                filter.sharedMesh = pentonDrawn;
                filter.GetComponent<MeshRenderer>().sharedMaterials = new[] { pentonMaterial };
                var hexons = Object.Instantiate(filter.gameObject, visual, false);
                hexons.name = $"{k_Name}_Hexons";
                hexons.GetComponent<MeshFilter>().sharedMesh = hexonDrawn;
                hexons.GetComponent<MeshRenderer>().sharedMaterials = new[] { hexonMaterial };
                var tint = root.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.AffordanceSystem.Rendering.MaterialPropertyBlockHelper>(true)
                    .FirstOrDefault(h => h.transform.name.StartsWith("ColorAffordance"));
                foreach (var stale in root.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.AffordanceSystem.Rendering.MaterialPropertyBlockHelper>(true)
                    .Where(h => h != tint && h.transform.name.StartsWith("ColorAffordance")).ToList())
                    Object.DestroyImmediate(stale.gameObject);
                if (tint != null)
                {
                    tint.name = "ColorAffordance_Penton";
                    var hexonTint = Object.Instantiate(tint.gameObject, tint.transform.parent, false);
                    hexonTint.name = "ColorAffordance_Hexons";
                    var so = new SerializedObject(hexonTint.GetComponent<UnityEngine.XR.Interaction.Toolkit.AffordanceSystem.Rendering.MaterialPropertyBlockHelper>());
                    so.FindProperty("m_Renderer").objectReferenceValue = hexons.GetComponent<MeshRenderer>();
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                var holder = MoleculeToyGeometry.ColliderHolder(root);
                foreach (var old in holder.GetComponents<Collider>())
                    Object.DestroyImmediate(old);
                holder.transform.localPosition = Vector3.zero;
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localScale = Vector3.one;
                var colliders = new List<Collider>();
                foreach (var hull in hulls.Append(keel))
                {
                    var c = holder.AddComponent<MeshCollider>();
                    c.sharedMesh = hull;
                    c.convex = true;
                    colliders.Add(c);
                }
                if (root.TryGetComponent(out XRGrabInteractable grab))
                {
                    grab.colliders.Clear();
                    grab.colliders.AddRange(colliders);
                }
                if (root.TryGetComponent(out MoleculeGravity physics))
                {
                    var so = new SerializedObject(physics);
                    so.FindProperty("m_Volume").floatValue = (float)volume;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                var charges = root.GetComponent<PentamerCharges>();
                charges.Configure(positions.ToArray(), signs.ToArray(), walls.ToArray(), wallNormals.ToArray(), ownCentre, ownAxis, width, peg, plusMaterial, minusMaterial);
                charges.SetKind(kind);
                charges.SetSides(PentamerAssembly.k_HK97Molecule, ownTwoFolds);
                foreach (var old in root.GetComponents<CapsomerTubes>())
                    Object.DestroyImmediate(old);
                extra?.Invoke(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            PentamerBuilder.NewNetworkId(path);
        }
        Make(k_PlainPath, 0, pentonMesh, hexonMesh, plainHulls, null);
        Make(k_CappedPath, 1, cappedPentonMesh, cappedHexonMesh, cappedHulls, root =>
            root.AddComponent<CapsomerTubes>().Configure(tubeMaterial, ownCentre, ownAxis, pentonChords.ends, hexonChords.ends,
                pentonChords.meshes, pentonChords.lengths, hexonChords.meshes, hexonChords.lengths));
        var plain = AssetDatabase.LoadAssetAtPath<GameObject>(k_PlainPath);
        var capped = AssetDatabase.LoadAssetAtPath<GameObject>(k_CappedPath);

        // Check: walking from neighbour to neighbour closes into 12 places.
        var plainCharges = plain.GetComponent<PentamerCharges>();
        int places = PolioCapsid.Places(plainCharges, 1f).Count;

        string capsid = BuildCapsid(plain, capped, (float)volume);
        string listed = PentamerBuilder.Register(polioToy, new List<GameObject> { plain, capped, AssetDatabase.LoadAssetAtPath<GameObject>(k_CapsidPath) });
        int Triangles(Mesh m) => m.triangles.Length / 3;
        return $"{found}. Pentamer: {width:0} Å across, from {inner:0} Å (its base) to {rimRadius:0} Å from the capsid's centre; " +
            $"drawn {Triangles(pentonMesh) + Triangles(hexonMesh):N0} triangles ({pentonMesh.vertexCount + hexonMesh.vertexCount:N0} vertices, {k_SurfaceCell} Å grid), capped {Triangles(cappedPentonMesh) + Triangles(cappedHexonMesh):N0}; " +
            $"volume {volume / Math.Pow(k_UnitsPerAngstrom, 3):N0} Å³; colliders: 6 capsomer hulls (×{k_ColliderShrink}) and a keel; " +
            $"10 magnets on its 5 sides, + landing on − to {worstMeet:0.000} Å under each side's 2-fold turn; walking its neighbours gives {places} places. " +
            $"Capped: plates at {plateRadius:0} Å, tubes {k_TubeDiameter:0} Å wide, ends {k_EndFraction:0.00} of an edge from its corners; tube ends meet across every capsomer edge to {worstEnd:0.0000} Å; " +
            $"penton (42 ways): {pentonRoom}; hexon (132 ways, {CapsomerTubes.hexagonPatterns.Count} patterns): {hexonRoom}. {capsid}. {listed}";
    }

    /// <summary>The frozen capsid's prefab: as the poliovirus one (see PentamerBuilder.BuildCapsid), drawn from HK97's pentamers.</summary>
    static string BuildCapsid(GameObject plain, GameObject capped, float pentamerVolume)
    {
        var root = PrefabUtility.LoadPrefabContents(k_PlainPath);
        float s0 = Mathf.Abs(plain.transform.localScale.x);
        var charges = plain.GetComponent<PentamerCharges>();
        float[] reach;
        try
        {
            root.name = Path.GetFileNameWithoutExtension(k_CapsidPath);
            Object.DestroyImmediate(root.GetComponent<PentamerCharges>());
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true).ToList())
            {
                if (renderer == null)
                    continue;
                var part = renderer.transform;
                while (part.parent != null && part.parent != root.transform)
                    part = part.parent;
                if (part != root.transform)
                    Object.DestroyImmediate(part.gameObject);
            }
            foreach (var helper in root.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.AffordanceSystem.Rendering.MaterialHelperBase>(true).ToList())
                if (helper != null && helper.transform != root.transform)
                    Object.DestroyImmediate(helper.gameObject);
            root.transform.localScale = Vector3.one;
            reach = new[]
            {
                PentamerBuilder.Reach(plain, charges.capsidCentre, s0),
                Mathf.Max(PentamerBuilder.Reach(capped, charges.capsidCentre, s0), capped.GetComponent<CapsomerTubes>().reach * s0),
            };
            var holder = MoleculeToyGeometry.ColliderHolder(root);
            foreach (var old in holder.GetComponents<Collider>())
                Object.DestroyImmediate(old);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
            var sphere = holder.AddComponent<SphereCollider>();
            sphere.center = Vector3.zero;
            sphere.radius = reach.Max();
            if (root.TryGetComponent(out XRGrabInteractable grab))
            {
                grab.colliders.Clear();
                grab.colliders.Add(sphere);
            }
            if (root.TryGetComponent(out MoleculeGravity physics))
            {
                var so = new SerializedObject(physics);
                so.FindProperty("m_Volume").floatValue = PentamerAssembly.k_Count * pentamerVolume * s0 * s0 * s0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var capsid = root.GetComponent<PolioCapsid>() ?? root.AddComponent<PolioCapsid>();
            capsid.Configure(new[] { plain, capped }, reach);
            capsid.SetTitles("HK97 capsid", "Patterned HK97 capsid", "HK97 capsid");
            PrefabUtility.SaveAsPrefabAsset(root, k_CapsidPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        PentamerBuilder.NewNetworkId(k_CapsidPath);
        float Angstroms(float r) => r / s0 / k_UnitsPerAngstrom;
        return $"capsid {k_CapsidPath}: a sphere collider just round its pentamers ({Angstroms(reach[0]):0} Å plain, {Angstroms(reach[1]):0} Å capped)";
    }
}
