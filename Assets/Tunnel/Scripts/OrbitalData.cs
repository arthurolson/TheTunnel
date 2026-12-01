using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// A molecule and its molecular orbitals, as the Atorvastatin orbitals movie shows them (see <see cref="TunnelOrbitals"/>):
/// its atoms and bonds (for the ball-and-stick model), a Gaussian basis set and each orbital's energy, occupancy and
/// coefficients, read from a small file (Assets/Tunnel/Movie/Orbitals/Atorvastatin.bytes, made from Mol*'s
/// alpha-orbitals demo by make_orbital_data.py in its Source~ folder).
/// It works out an orbital's value on a grid round the molecule (<see cref="Evaluate"/>), the levels Mol* draws its two
/// phases at (<see cref="IsoValues"/>), and the surfaces at a level (<see cref="Surface"/>), all on any thread, so the
/// headset can do it off the main thread when someone moves a slider.
/// The grid, the evaluation and the isovalue rule follow Mol*'s alpha-orbitals extension (molstar/molstar,
/// packages/extensions/alpha-orbitals: data-model.ts, collocation.ts, spherical-functions.ts, orbitals.ts),
/// Copyright (c) 2020 mol* contributors, by David Sehnal, MIT licence (Source~/molstar-LICENSE.txt), so an orbital
/// looks as it does in the Mol* demo.
/// </summary>
public class OrbitalData
{
    public const float k_BohrToAngstrom = 0.529177210859f;

    /// <summary>Mol*'s defaults: values below this share of a shell's peak are left out, and the box's margin (bohr).</summary>
    const float k_CutoffThreshold = 0.0015f, k_BoxExpand = 4.5f;

    /// <summary>The share of the orbital (by its square) inside the surfaces at isovalue ×1, as Mol* draws them.</summary>
    public const float k_CumulativeShare = 0.85f;

    public struct Atom
    {
        public int element;
        /// <summary>Where it is, in bohr (the file's own coordinates).</summary>
        public Vector3 bohr;
    }

    public struct Bond
    {
        public int a, b, order;
    }

    struct Shell
    {
        public int atom, L;
        public float[] exponents, coefficients;
        // The part of the grid it reaches (Mol*'s cutoff box), and exp(-a x²) along each axis there, per primitive.
        public int i0, i1, j0, j1, k0, k1;
        public float cutoffSquared;
        public float[][] ex, ey, ez;
    }

    public struct Orbital
    {
        public float energy, occupancy;
        public float[] coefficients;
    }

    public readonly string name;
    public readonly Atom[] atoms;
    public readonly Bond[] bonds;
    public readonly Orbital[] orbitals;
    readonly Shell[] m_Shells;
    readonly int m_BasisCount;

    /// <summary>The grid: points along x, y and z, the first point and the step between points (bohr).</summary>
    public readonly Vector3Int dims;
    public readonly Vector3 origin, delta;

    /// <summary>The middle of the atoms (bohr): the model is drawn round it.</summary>
    public readonly Vector3 centre;

    /// <summary>The highest occupied orbital (0-based), or -1.</summary>
    public readonly int homo;

    public int pointCount => dims.x * dims.y * dims.z;

    public OrbitalData(string name, byte[] bytes)
    {
        this.name = name;
        using var reader = new BinaryReader(new MemoryStream(bytes));
        if (new string(reader.ReadChars(4)) != "ORB1")
            throw new InvalidDataException("not an orbital file (no ORB1 at its start)");
        atoms = new Atom[reader.ReadInt32()];
        for (int i = 0; i < atoms.Length; i++)
            atoms[i] = new Atom { element = reader.ReadByte(), bohr = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()) };
        bonds = new Bond[reader.ReadInt32()];
        for (int i = 0; i < bonds.Length; i++)
            bonds[i] = new Bond { a = reader.ReadInt16(), b = reader.ReadInt16(), order = reader.ReadByte() };
        m_Shells = new Shell[reader.ReadInt32()];
        for (int i = 0; i < m_Shells.Length; i++)
        {
            var shell = new Shell { atom = reader.ReadInt16(), L = reader.ReadByte() };
            int n = reader.ReadByte();
            shell.exponents = new float[n];
            shell.coefficients = new float[n];
            for (int p = 0; p < n; p++)
                shell.exponents[p] = reader.ReadSingle();
            for (int p = 0; p < n; p++)
                shell.coefficients[p] = reader.ReadSingle();
            if (shell.L > 1)
                throw new InvalidDataException("only s and p shells are supported");
            m_Shells[i] = shell;
        }
        m_BasisCount = reader.ReadInt32();
        orbitals = new Orbital[reader.ReadInt32()];
        homo = -1;
        for (int i = 0; i < orbitals.Length; i++)
        {
            var orbital = new Orbital { energy = reader.ReadSingle(), occupancy = reader.ReadSingle(), coefficients = new float[m_BasisCount] };
            for (int c = 0; c < m_BasisCount; c++)
                orbital.coefficients[c] = reader.ReadSingle();
            orbitals[i] = orbital;
            if (orbital.occupancy > 0f)
                homo = i;
        }

        // Mol*'s grid (initCubeGrid): the atoms' box grown by 4.5 bohr each way, a spacing by the number of atoms (0.5
        // bohr from 55 atoms up), and the step stretched so the points reach both ends.
        var min = Vector3.positiveInfinity;
        var max = Vector3.negativeInfinity;
        foreach (var atom in atoms)
        {
            min = Vector3.Min(min, atom.bohr);
            max = Vector3.Max(max, atom.bohr);
        }
        centre = (min + max) * 0.5f;
        min -= Vector3.one * k_BoxExpand;
        max += Vector3.one * k_BoxExpand;
        float spacing = atoms.Length >= 55 ? 0.5f : atoms.Length >= 40 ? 0.45f : atoms.Length >= 25 ? 0.4f : 0.35f;
        var size = max - min;
        dims = new Vector3Int(Mathf.CeilToInt(size.x / spacing), Mathf.CeilToInt(size.y / spacing), Mathf.CeilToInt(size.z / spacing));
        origin = min;
        delta = new Vector3(size.x / (dims.x - 1), size.y / (dims.y - 1), size.z / (dims.z - 1));

        // Each shell's cutoff box (Mol*'s getRadiusBox) and its Gaussians along each axis there: these don't depend
        // on the orbital, so working one out is then only multiplications.
        for (int s = 0; s < m_Shells.Length; s++)
        {
            ref var shell = ref m_Shells[s];
            float smallest = float.MaxValue;
            foreach (float a in shell.exponents)
                smallest = Mathf.Min(smallest, a);
            float radius = Mathf.Sqrt(-Mathf.Log(k_CutoffThreshold) / smallest);
            shell.cutoffSquared = radius * radius;
            var c = atoms[shell.atom].bohr;
            shell.i0 = Mathf.Max(0, Mathf.FloorToInt((c.x - radius - origin.x) / delta.x));
            shell.j0 = Mathf.Max(0, Mathf.FloorToInt((c.y - radius - origin.y) / delta.y));
            shell.k0 = Mathf.Max(0, Mathf.FloorToInt((c.z - radius - origin.z) / delta.z));
            shell.i1 = Mathf.Min(dims.x - 1, Mathf.CeilToInt((c.x + radius - origin.x) / delta.x));
            shell.j1 = Mathf.Min(dims.y - 1, Mathf.CeilToInt((c.y + radius - origin.y) / delta.y));
            shell.k1 = Mathf.Min(dims.z - 1, Mathf.CeilToInt((c.z + radius - origin.z) / delta.z));
            int n = shell.exponents.Length;
            shell.ex = new float[n][];
            shell.ey = new float[n][];
            shell.ez = new float[n][];
            for (int p = 0; p < n; p++)
            {
                double a = shell.exponents[p];
                shell.ex[p] = Axis(shell.i0, shell.i1, origin.x, delta.x, c.x, a);
                shell.ey[p] = Axis(shell.j0, shell.j1, origin.y, delta.y, c.y, a);
                shell.ez[p] = Axis(shell.k0, shell.k1, origin.z, delta.z, c.z, a);
            }
        }
    }

    static float[] Axis(int from, int to, float origin, float delta, float centre, double exponent)
    {
        var values = new float[to - from + 1];
        for (int i = from; i <= to; i++)
        {
            double d = origin + delta * i - centre;
            values[i - from] = (float)Math.Exp(-exponent * d * d);
        }
        return values;
    }

    /// <summary>Reads a molecule's orbitals from a file in the app (a TextAsset of bytes).</summary>
    public static OrbitalData Load(TextAsset asset) => asset == null ? null : new OrbitalData(asset.name, asset.bytes);

    /// <summary>A grid point's place in bohr.</summary>
    public Vector3 PointAt(int i, int j, int k) => origin + Vector3.Scale(delta, new Vector3(i, j, k));

    /// <summary>A grid point's index (z fastest, as in Mol*).</summary>
    public int IndexOf(int i, int j, int k) => (i * dims.y + j) * dims.z + k;

    /// <summary>
    /// Works out an orbital's value at every grid point into values (length <see cref="pointCount"/>): the sum over
    /// the basis of each contracted Gaussian times its angular part and the orbital's coefficient, left out beyond each
    /// shell's cutoff, as Mol*'s sphericalCollocation does. Spread over the CPU's cores; thread-safe.
    /// </summary>
    public void Evaluate(int orbital, float[] values)
    {
        if (values == null || values.Length != pointCount)
            throw new ArgumentException("values must have one entry per grid point");
        var coefficients = orbitals[orbital].coefficients;
        // Where each shell's coefficients start.
        var first = new int[m_Shells.Length];
        for (int s = 0, at = 0; s < m_Shells.Length; s++)
        {
            first[s] = at;
            at += m_Shells[s].L == 0 ? 1 : 3;
        }
        // One slab of x per task: no two write the same point.
        Parallel.For(0, dims.x, i =>
        {
            int stride = dims.y * dims.z;
            Array.Clear(values, i * stride, stride);
            float x0 = origin.x + delta.x * i;
            for (int s = 0; s < m_Shells.Length; s++)
            {
                ref readonly var shell = ref m_Shells[s];
                if (i < shell.i0 || i > shell.i1)
                    continue;
                var c = atoms[shell.atom].bohr;
                float x = x0 - c.x;
                float cs = coefficients[first[s]];
                float cx = 0f, cy = 0f, cz = 0f;
                if (shell.L == 1)
                {
                    cx = cs;
                    cy = coefficients[first[s] + 1];
                    cz = coefficients[first[s] + 2];
                }
                if (shell.L == 0 ? cs == 0f : cx == 0f && cy == 0f && cz == 0f)
                    continue;
                int n = shell.exponents.Length;
                float xx = x * x;
                for (int j = shell.j0; j <= shell.j1; j++)
                {
                    float y = origin.y + delta.y * j - c.y;
                    float xy = xx + y * y;
                    if (xy > shell.cutoffSquared)
                        continue;
                    int row = (i * dims.y + j) * dims.z;
                    for (int k = shell.k0; k <= shell.k1; k++)
                    {
                        float z = origin.z + delta.z * k - c.z;
                        if (xy + z * z > shell.cutoffSquared)
                            continue;
                        float radial = 0f;
                        for (int p = 0; p < n; p++)
                            radial += shell.coefficients[p] * shell.ex[p][i - shell.i0] * shell.ey[p][j - shell.j0] * shell.ez[p][k - shell.k0];
                        values[row + k] += shell.L == 0 ? radial * cs : radial * (cx * x + cy * y + cz * z);
                    }
                }
            }
        });
    }

    /// <summary>
    /// The levels Mol* draws an orbital's two phases at (its computeOrbitalIsocontourValues): the surfaces that
    /// together enclose 85% of the orbital's square. Positive is above 0, negative below; NaN for a phase the
    /// orbital hardly has (an orbital of one sign, such as the lowest).
    /// </summary>
    public static (float positive, float negative) IsoValues(float[] values, float share = k_CumulativeShare)
    {
        double sum = 0;
        foreach (float v in values)
            sum += (double)v * v;
        if (sum <= 0 || values.Length == 0)
            return (float.NaN, float.NaN);
        double average = sum / values.Length;
        if (Math.Abs(average - (double)values[0] * values[0]) < 1e-5)
            return (float.NaN, float.NaN);
        // The largest values (by size) that together make up the share, as Mol* finds them by sorting, but sorting
        // only the values in the one bin of a histogram where the running sum reaches it (the whole grid takes too long
        // on the headset): the cutoff is the smallest size taken before the share is reached.
        const int bins = 4096;
        float largest = 0f;
        foreach (float v in values)
            largest = Math.Max(largest, Math.Abs(v));
        if (largest <= 0f)
            return (float.NaN, float.NaN);
        float perBin = (bins - 1) / largest;
        var binSum = new double[bins];
        var binMin = new float[bins];
        for (int b = 0; b < bins; b++)
            binMin[b] = float.MaxValue;
        foreach (float v in values)
        {
            float size = Math.Abs(v);
            int b = (int)(size * perBin);
            binSum[b] += (double)size * size;
            if (size < binMin[b])
                binMin[b] = size;
        }
        double running = 0;
        float cutoff = largest;
        float smallestTaken = largest;
        for (int b = bins - 1; b >= 0; b--)
        {
            if (running + binSum[b] < share * sum)
            {
                running += binSum[b];
                if (binMin[b] < float.MaxValue)
                    smallestTaken = Math.Min(smallestTaken, binMin[b]);
                continue;
            }
            // The share is reached in this bin: its sizes, largest first.
            var inBin = new List<float>();
            foreach (float v in values)
            {
                float size = Math.Abs(v);
                if ((int)(size * perBin) == b)
                    inBin.Add(size);
            }
            inBin.Sort();
            cutoff = smallestTaken;
            for (int i = inBin.Count - 1; i >= 0; i--)
            {
                running += (double)inBin[i] * inBin[i];
                if (running >= share * sum)
                    break;
                cutoff = inBin[i]; // Mol* stops just before the value that reaches the share
            }
            break;
        }
        float positive = float.PositiveInfinity, negative = float.NegativeInfinity;
        foreach (float v in values)
        {
            if (v > 0f && v >= cutoff && v < positive)
                positive = v;
            else if (v < 0f && -v >= cutoff && v > negative)
                negative = v;
        }
        return (float.IsPositiveInfinity(positive) ? float.NaN : positive, float.IsNegativeInfinity(negative) ? float.NaN : negative);
    }

    /// <summary>A surface ready for a mesh: vertices and normals in ångströms round the molecule's middle, in Unity's axes.</summary>
    public class SurfaceMesh
    {
        public readonly List<Vector3> vertices = new();
        public readonly List<Vector3> normals = new();
        public readonly List<int> triangles = new();
    }

    /// <summary>
    /// Where a point in bohr (the file's right-handed axes) goes in the model: ångströms round the molecule's middle,
    /// with x turned round for Unity's left-handed axes, so the molecule keeps its handedness (as glTF does).
    /// </summary>
    public Vector3 ToModel(Vector3 bohr) => new Vector3(-(bohr.x - centre.x), bohr.y - centre.y, bohr.z - centre.z) * k_BohrToAngstrom;

    /// <summary>
    /// The surface where values cross level (sign +1: around the values above it; -1: around those below -level, for
    /// the negative phase, with level given as the positive size), made by surface nets: one vertex in each grid cell
    /// the surface passes through (the mean of the crossings on its edges) and a quad across each grid edge it crosses,
    /// facing out of the phase, with smooth normals from the values' gradient. Thread-safe.
    /// </summary>
    public SurfaceMesh Surface(float[] values, float level, int sign)
    {
        var mesh = new SurfaceMesh();
        if (float.IsNaN(level) || level <= 0f)
            return mesh;
        int nx = dims.x, ny = dims.y, nz = dims.z;
        float F(int i, int j, int k) => sign * values[(i * ny + j) * nz + k] - level;
        // The vertex in each cell (cells are named by their lowest corner), or -1.
        var cellVertex = new int[nx * ny * nz];
        var corner = new float[8];
        for (int i = 0; i < nx - 1; i++)
            for (int j = 0; j < ny - 1; j++)
                for (int k = 0; k < nz - 1; k++)
                {
                    int cell = (i * ny + j) * nz + k;
                    cellVertex[cell] = -1;
                    int inside = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        corner[c] = F(i + (c & 1), j + ((c >> 1) & 1), k + ((c >> 2) & 1));
                        if (corner[c] > 0f)
                            inside++;
                    }
                    if (inside == 0 || inside == 8)
                        continue;
                    // The mean of where the surface crosses the cell's 12 edges.
                    var sum = Vector3.zero;
                    int crossings = 0;
                    for (int c = 0; c < 8; c++)
                        for (int axis = 0; axis < 3; axis++)
                        {
                            int bit = 1 << axis;
                            if ((c & bit) != 0)
                                continue;
                            int d = c | bit;
                            if ((corner[c] > 0f) == (corner[d] > 0f))
                                continue;
                            float t = corner[c] / (corner[c] - corner[d]);
                            var p = new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1);
                            p[axis] += t;
                            sum += p;
                            crossings++;
                        }
                    var local = sum / crossings;
                    cellVertex[cell] = mesh.vertices.Count;
                    var bohr = origin + Vector3.Scale(delta, new Vector3(i + local.x, j + local.y, k + local.z));
                    mesh.vertices.Add(ToModel(bohr));
                    mesh.normals.Add(NormalAt(values, sign, i, j, k, local));
                }

        // A quad across every grid edge the surface crosses, joining the four cells round that edge.
        var quad = new int[4];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                for (int k = 0; k < nz; k++)
                {
                    bool inside = F(i, j, k) > 0f;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int i2 = i + (axis == 0 ? 1 : 0), j2 = j + (axis == 1 ? 1 : 0), k2 = k + (axis == 2 ? 1 : 0);
                        if (i2 >= nx || j2 >= ny || k2 >= nz || (F(i2, j2, k2) > 0f) == inside)
                            continue;
                        // The four cells sharing this edge: offsets by -1 along the other two axes.
                        int u = (axis + 1) % 3, v = (axis + 2) % 3;
                        var at = new Vector3Int(i, j, k);
                        // Cells run 0 to dims - 2 on each axis: an edge on the grid's outer faces has fewer than four.
                        if (at[u] < 1 || at[v] < 1 || at[u] > Dim(u) - 2 || at[v] > Dim(v) - 2)
                            continue;
                        bool ok = true;
                        for (int q = 0; q < 4 && ok; q++)
                        {
                            var cell = at;
                            if (q == 1 || q == 2) cell[u] -= 1;
                            if (q == 2 || q == 3) cell[v] -= 1;
                            quad[q] = cellVertex[(cell.x * ny + cell.y) * nz + cell.z];
                            ok = quad[q] >= 0;
                        }
                        if (!ok)
                            continue;
                        // It faces out of the phase: along the edge, from the inside end to the outside end.
                        var outward = Vector3.zero;
                        outward[axis] = inside ? 1f : -1f;
                        outward.x = -outward.x; // the model's x is turned round
                        AddQuad(mesh, quad, outward);
                    }
                }
        return mesh;
    }

    int Dim(int axis) => axis == 0 ? dims.x : axis == 1 ? dims.y : dims.z;

    static void AddQuad(SurfaceMesh mesh, int[] q, Vector3 outward)
    {
        var v = mesh.vertices;
        // Split along the shorter diagonal, then wind each triangle so it faces outward (Unity: Cross(b - a, c - a)).
        bool split02 = (v[q[0]] - v[q[2]]).sqrMagnitude <= (v[q[1]] - v[q[3]]).sqrMagnitude;
        int a = q[0], b = q[1], c = q[2], d = q[3];
        if (split02)
        {
            AddTriangle(mesh, a, b, c, outward);
            AddTriangle(mesh, a, c, d, outward);
        }
        else
        {
            AddTriangle(mesh, a, b, d, outward);
            AddTriangle(mesh, b, c, d, outward);
        }
    }

    static void AddTriangle(SurfaceMesh mesh, int a, int b, int c, Vector3 outward)
    {
        var v = mesh.vertices;
        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), outward) < 0f)
            (b, c) = (c, b);
        mesh.triangles.Add(a);
        mesh.triangles.Add(b);
        mesh.triangles.Add(c);
    }

    // The surface's outward normal in a cell: down the gradient of the phase's values (they rise inward), from central
    // differences at the cell's corners blended across the cell.
    Vector3 NormalAt(float[] values, int sign, int i, int j, int k, Vector3 local)
    {
        var gradient = Vector3.zero;
        for (int c = 0; c < 8; c++)
        {
            int ci = i + (c & 1), cj = j + ((c >> 1) & 1), ck = k + ((c >> 2) & 1);
            float w = ((c & 1) != 0 ? local.x : 1f - local.x) * (((c >> 1) & 1) != 0 ? local.y : 1f - local.y) * (((c >> 2) & 1) != 0 ? local.z : 1f - local.z);
            gradient += w * GradientAt(values, ci, cj, ck);
        }
        gradient *= sign;
        var normal = new Vector3(gradient.x, -gradient.y, -gradient.z); // outward = -gradient, with x turned round
        return normal.sqrMagnitude > 1e-20f ? normal.normalized : Vector3.up;
    }

    Vector3 GradientAt(float[] values, int i, int j, int k)
    {
        float V(int a, int b, int c) => values[(Mathf.Clamp(a, 0, dims.x - 1) * dims.y + Mathf.Clamp(b, 0, dims.y - 1)) * dims.z + Mathf.Clamp(c, 0, dims.z - 1)];
        return new Vector3(
            (V(i + 1, j, k) - V(i - 1, j, k)) / (2f * delta.x),
            (V(i, j + 1, k) - V(i, j - 1, k)) / (2f * delta.y),
            (V(i, j, k + 1) - V(i, j, k - 1)) / (2f * delta.z));
    }

    /// <summary>An element's symbol (for the panel's text).</summary>
    public static string Symbol(int element) => element switch
    {
        1 => "H", 6 => "C", 7 => "N", 8 => "O", 9 => "F", 15 => "P", 16 => "S", 17 => "Cl", _ => "?",
    };
}
