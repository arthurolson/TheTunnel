using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Each built-in 3D movie's wall setup, as it is in its own segment of the tunnel's reference saved state: its box set
/// into the wall, and on that wall the Viewer with its slides and the signs. With a movie's check box ticked in the TS
/// Menu's 3D movies list, pressing the movie puts this setup on the wall the TS Menu is on, in the segment it was
/// pressed in, so a movie can be shown in full anywhere in the tunnel, on either wall. Movies with no setup in the
/// reference state (the older ones, and those made here) have none, and their check box doesn't show.
///
/// Two movies that share a segment there are a pair (the two click chemistry movies; the two spike movies), and go up
/// together on one wall, whichever of them is pressed: both boxes, the slides and the signs. Things on the other wall
/// in the reference state come across to this one. Where they don't all fit along the wall as they are (the spike
/// pair, whose boxes face each other across the tunnel there, or anything that would cover the TS Menu's button),
/// they are laid out in a row: the slides first, made narrower (and their title sign smaller) as far as needed, then
/// each box with its signs, room kept for its menu on its left and its play buttons on its right. On the TS Menu's own
/// wall the row keeps clear of the menu's TS Menu button.
///
/// The reference state ships in the app as Assets/Tunnel/Resources/MovieContexts.json, set by Tunnel > Movie > Set
/// Movie Contexts from a Saved State. Run that again after a segment's wall changes (new slides, signs or box size).
/// Each box gets the movie as the app has it now, not as it was when the state was saved.
/// </summary>
public static class MovieContexts
{
    /// <summary>The movies that go up together (one, or a pair), all on one wall (see <see cref="Context"/>).</summary>
    public class Group
    {
        /// <summary>The movies' ids, in the built-in order.</summary>
        public List<string> movies = new();
        /// <summary>A name for the setup: the movie's, or both of a pair's.</summary>
        public string name;
        /// <summary>The segment it's in in the reference state, from 0.</summary>
        public int homeSegment;
        /// <summary>The wall its things are on here (the first movie's): true for the right (positive x). Things from the other wall are mirrored onto it.</summary>
        public bool rightWall;
        /// <summary>Some of its things came from the other wall.</summary>
        public bool fromBothWalls;
        public List<PlacedContainer> boxes = new();
        public List<PlacedPanel> panels = new();
        public List<PlacedSign> signs = new();
    }

    /// <summary>One movie's wall setup: its group (itself, or it and its pair), in its own segment's frame (x across, left wall negative).</summary>
    public class Context
    {
        public string movieId;
        public string movieName;
        /// <summary>The movie's own segment in the reference state, from 0.</summary>
        public int homeSegment;
        /// <summary>The other movie of its pair, or null.</summary>
        public string partner;
        public Group group;

        /// <summary>For the list: its pair, if it has one (both go up together on one wall).</summary>
        public string note => partner != null ? $"with {partner}, one wall" : "";
    }

    const string k_Resource = "MovieContexts";
    static Dictionary<string, Context> s_Contexts;
    static TunnelSavedState s_Reference;

    /// <summary>The reference state itself (the tunnel as it ships, its movies' walls), or null if there is none in the app. Panels are made from it (see <see cref="TunnelPanels"/>).</summary>
    public static TunnelSavedState reference
    {
        get
        {
            Load();
            return s_Reference;
        }
    }

    /// <summary>Room kept along the wall beside each box (meters): its menu on its left, its play buttons on its right.</summary>
    public const float k_MenuRoom = 0.3f, k_ButtonsRoom = 0.08f;

    /// <summary>Room kept under each box (meters): its turn slider.</summary>
    public const float k_SliderRoom = 0.08f;

    /// <summary>The gap between things along the wall, and the narrowest the slides go (meters).</summary>
    public const float k_Gap = 0.05f, k_NarrowestSlides = 0.55f;

    /// <summary>The reference state's name, or "" if there is none in the app.</summary>
    public static string source { get; private set; } = "";

    /// <summary>Every movie that has a wall setup, by its id.</summary>
    public static IReadOnlyDictionary<string, Context> all
    {
        get
        {
            Load();
            return s_Contexts;
        }
    }

    /// <summary>A movie's wall setup, or null if it has none.</summary>
    public static Context For(string movieId)
    {
        Load();
        return movieId != null && s_Contexts.TryGetValue(movieId, out var context) ? context : null;
    }

    /// <summary>Reads the reference state again (after the Editor sets a new one).</summary>
    public static void Reload()
    {
        s_Contexts = null;
        s_Reference = null;
        TunnelPanels.Reload();
    }

    static void Load()
    {
        if (s_Contexts != null)
            return;
        var asset = Resources.Load<TextAsset>(k_Resource);
        var state = asset != null ? TunnelStateStore.Parse(asset.text, k_Resource) : null;
        if (state == null)
        {
            Debug.LogWarning("[Movie] no movie wall setups in the app (Assets/Tunnel/Resources/MovieContexts.json): run Tunnel > Movie > Set Movie Contexts from a Saved State");
            s_Contexts = new Dictionary<string, Context>();
            source = "";
            return;
        }
        source = state.name;
        s_Reference = state;
        s_Contexts = Make(state);
        Debug.Log($"[Movie] movie wall setups from \"{state.name}\": " +
            string.Join("; ", s_Contexts.Values.Select(c => $"{c.movieName} (segment {c.homeSegment + 1}{(c.partner != null ? $", with {c.partner}" : "")})")));
    }

    static bool OnRight(Placement at) => at.position.x > 0f;

    static T Copy<T>(T thing) => JsonUtility.FromJson<T>(JsonUtility.ToJson(thing));

    // Across the tunnel onto the other wall, turned to face in from there.
    static void Across(Placement at)
    {
        at.position = new Vector3(-at.position.x, at.position.y, at.position.z);
        at.rotation = Quaternion.Euler(0f, 180f, 0f) * at.rotation;
    }

    /// <summary>Works out each movie's wall setup from a saved state (see the class notes for pairs).</summary>
    public static Dictionary<string, Context> Make(TunnelSavedState state)
    {
        var result = new Dictionary<string, Context>();
        var order = MovieDefinition.BuiltIn.Select(m => m.id).ToList();
        int Rank(string id) => order.IndexOf(id) is var i && i >= 0 ? i : int.MaxValue;
        string NameOf(MovieDefinition movie) => MovieDefinition.BuiltIn.FirstOrDefault(m => m.id == movie.id)?.name ?? movie.name;

        var boxes = new List<(PlacedContainer box, MovieDefinition movie)>();
        foreach (var box in state.containers)
        {
            if (string.IsNullOrEmpty(box.movie))
                continue;
            var movie = JsonUtility.FromJson<MovieDefinition>(box.movie);
            if (movie == null || string.IsNullOrEmpty(movie.id) || boxes.Any(b => b.movie.id == movie.id))
                continue;
            boxes.Add((box, movie));
        }

        foreach (var together in boxes.GroupBy(b => b.box.at.segment))
        {
            var movies = together.OrderBy(b => Rank(b.movie.id)).ThenBy(b => b.movie.id).ToList();
            int segment = together.Key;
            bool home = OnRight(movies[0].box.at);
            var walls = movies.Select(m => OnRight(m.box.at)).Distinct().ToList();
            var group = new Group
            {
                movies = movies.Select(m => m.movie.id).ToList(),
                name = string.Join(" and ", movies.Select(m => NameOf(m.movie))),
                homeSegment = segment,
                rightWall = home,
                fromBothWalls = walls.Count > 1,
            };
            // The boxes, then on each wall that has one of them its slides (a Viewer showing other things, or a
            // browser, isn't part of it) and its signs; all onto the first movie's wall.
            bool OnAWall(Placement at, bool right) => at.segment == segment && OnRight(at) == right && Mathf.Abs(at.position.x) > TunnelSaveState.k_OnWall;
            foreach (var (box, _) in movies)
            {
                var copy = Copy(box);
                if (OnRight(box.at) != home)
                    Across(copy.at);
                group.boxes.Add(copy);
            }
            foreach (bool wall in walls)
            {
                foreach (var panel in state.panels.Where(p => p.viewer && p.slides != null && p.slides.Count > 0 && OnAWall(p.at, wall)))
                {
                    var copy = Copy(panel);
                    if (wall != home)
                        Across(copy.at);
                    group.panels.Add(copy);
                }
                foreach (var sign in state.signs.Where(s => OnAWall(s.at, wall)))
                {
                    var copy = Copy(sign);
                    if (wall != home)
                        Across(copy.at);
                    group.signs.Add(copy);
                }
            }

            for (int i = 0; i < movies.Count; i++)
            {
                var movie = movies[i].movie;
                result[movie.id] = new Context
                {
                    movieId = movie.id,
                    movieName = NameOf(movie),
                    homeSegment = segment,
                    group = group,
                    partner = movies.Count > 1 ? NameOf(i == 0 ? movies[1].movie : movies[0].movie) : null,
                };
            }
        }
        return result;
    }

    /// <summary>
    /// A copy of a movie's wall setup (with its pair, if it has one) placed on one wall of <paramref name="segment"/>,
    /// its boxes holding the movies as the app has them now, ready for <see cref="TunnelSaveState.PutOnWall"/>. Keeps
    /// the reference layout where it fits, else lays it out again in a row (see the class notes).
    /// <paramref name="length"/> is the segment's length along the tunnel; <paramref name="keepClear"/> is a part of
    /// that wall to leave free (the TS Menu's button) in the segment's frame (x along the tunnel, y up), or null.
    /// </summary>
    public static TunnelSavedState Place(Context context, int segment, bool rightWall, float length, Rect? keepClear = null)
    {
        var group = context.group;
        var part = new TunnelSavedState { id = "movie-context-" + string.Join("+", group.movies), name = group.name };
        void Move(Placement at)
        {
            at.segment = segment;
            if (rightWall != group.rightWall)
                Across(at);
        }
        foreach (var box in group.boxes)
        {
            var copy = Copy(box);
            Move(copy.at);
            var saved = JsonUtility.FromJson<MovieDefinition>(copy.movie);
            var movie = MovieDefinition.BuiltIn.FirstOrDefault(m => saved != null && m.id == saved.id);
            if (movie != null)
                copy.movie = JsonUtility.ToJson(movie);
            part.containers.Add(copy);
        }
        foreach (var panel in group.panels)
        {
            var copy = Copy(panel);
            Move(copy.at);
            part.panels.Add(copy);
        }
        foreach (var sign in group.signs)
        {
            var copy = Copy(sign);
            Move(copy.at);
            part.signs.Add(copy);
        }
        Fit(part, rightWall, length, keepClear, out string how);
        Debug.Log($"[Movie] {group.name} on the {(rightWall ? "right" : "left")} wall of segment {segment + 1}: {how}");
        return part;
    }

    #region Fitting along the wall

    /// <summary>
    /// One thing along the wall, with the room kept round it, and the signs that go with it: a box (its menu, play
    /// buttons and turn slider beside it) or a Viewer of slides.
    /// </summary>
    public class Block
    {
        public PlacedContainer box;
        public PlacedPanel slides;
        public readonly List<PlacedSign> signs = new();
        /// <summary>Its extent along the tunnel (z) and up (y), meters in the segment's frame.</summary>
        public float lo, hi, bottom, top;
        public float z => box != null ? box.at.position.z : slides.at.position.z;
        public float width => hi - lo;
    }

    // The box's half size along the tunnel and up, from its size (its placement's scale) and turn.
    static Vector2 BoxHalf(PlacedContainer box)
    {
        var r = box.at.rotation;
        var s = box.at.scale * 0.5f;
        Vector3 x = r * Vector3.right * s.x, y = r * Vector3.up * s.y, z = r * Vector3.forward * s.z;
        return new Vector2(Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y));
    }

    static float SlidesHeight(PlacedPanel panel) => panel.width / (panel.aspect > 0.3f ? panel.aspect : 16f / 9f);

    /// <summary>
    /// The things of a wall setup along the wall, each with the room it needs (for the layout and its test). On the
    /// left of someone facing the right wall the tunnel runs toward +z, facing the left wall toward -z: a box's menu
    /// goes on that side, its play buttons on the other.
    /// </summary>
    public static List<Block> Blocks(TunnelSavedState part, bool rightWall)
    {
        float left = rightWall ? 1f : -1f;
        var blocks = new List<Block>();
        foreach (var box in part.containers)
        {
            var half = BoxHalf(box);
            float z = box.at.position.z, y = box.at.position.y;
            float leftEdge = z + left * (half.x + k_MenuRoom), rightEdge = z - left * (half.x + k_ButtonsRoom);
            blocks.Add(new Block { box = box, lo = Mathf.Min(leftEdge, rightEdge), hi = Mathf.Max(leftEdge, rightEdge), bottom = y - half.y - k_SliderRoom, top = y + half.y });
        }
        foreach (var panel in part.panels)
        {
            float z = panel.at.position.z, y = panel.at.position.y, h = SlidesHeight(panel);
            blocks.Add(new Block { slides = panel, lo = z - panel.width * 0.5f, hi = z + panel.width * 0.5f, bottom = y - h * 0.5f, top = y + h * 0.5f });
        }
        // Each sign goes with the slides it's over (their title), else with the nearest box along the tunnel.
        foreach (var sign in part.signs)
        {
            var p = sign.at.position;
            var over = blocks.FirstOrDefault(b => b.slides != null && p.z > b.lo && p.z < b.hi && p.y > b.top - 0.05f);
            var owner = over ?? blocks.Where(b => b.box != null).OrderBy(b => Mathf.Abs(b.z - p.z)).FirstOrDefault()
                ?? blocks.OrderBy(b => Mathf.Abs(b.z - p.z)).FirstOrDefault();
            owner?.signs.Add(sign);
        }
        return blocks;
    }

    static bool Overlap(float lo1, float hi1, float lo2, float hi2) => lo1 < hi2 && lo2 < hi1;

    /// <summary>Whether the blocks lie along the wall (within a couple of cm of its ends) without covering each other or <paramref name="keepClear"/>.</summary>
    public static bool Fits(List<Block> blocks, float length, Rect? keepClear)
    {
        float end = length * 0.5f + 0.02f;
        for (int i = 0; i < blocks.Count; i++)
        {
            var a = blocks[i];
            if (a.lo < -end || a.hi > end)
                return false;
            if (keepClear is Rect c && Overlap(a.lo, a.hi, c.xMin, c.xMax) && Overlap(a.bottom, a.top, c.yMin, c.yMax))
                return false;
            for (int j = i + 1; j < blocks.Count; j++)
            {
                var b = blocks[j];
                if (Overlap(a.lo, a.hi, b.lo, b.hi) && Overlap(a.bottom, a.top, b.bottom, b.top))
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Leaves the things where they are if they fit along the wall; else lays them out in a row (see the class notes).
    /// <paramref name="how"/> says which. Used for panels too (see <see cref="TunnelPanels"/>).
    /// </summary>
    public static void Fit(TunnelSavedState part, bool rightWall, float length, Rect? keepClear, out string how)
    {
        var blocks = Blocks(part, rightWall);
        if (Fits(blocks, length, keepClear))
        {
            how = "as in the reference state";
            return;
        }

        // The free stretch of wall: all of it, or the part past the TS Menu's button (toward the middle).
        float end = length * 0.5f;
        float from = -end + k_Gap * 0.5f, to = end - k_Gap * 0.5f;
        if (keepClear is Rect clear)
        {
            if (clear.center.x < 0f)
                from = Mathf.Max(from, clear.xMax + k_Gap);
            else
                to = Mathf.Min(to, clear.xMin - k_Gap);
        }

        // The boxes, in their order along the tunnel, packed from the far end; the slides in what's left at the near end.
        var boxes = blocks.Where(b => b.box != null).OrderBy(b => b.z).ToList();
        var slideBlocks = blocks.Where(b => b.slides != null).OrderBy(b => b.z).ToList();
        float cursor = to;
        for (int i = boxes.Count - 1; i >= 0; i--)
        {
            MoveAlong(boxes[i], cursor - boxes[i].hi);
            cursor = boxes[i].lo - k_Gap;
        }
        float room = cursor - from;
        float wanted = slideBlocks.Sum(b => b.width) + k_Gap * Mathf.Max(0, slideBlocks.Count - 1);
        float scale = 1f;
        if (wanted > 0f)
        {
            float narrowest = Mathf.Min(1f, k_NarrowestSlides / slideBlocks.Max(b => b.width));
            scale = Mathf.Clamp(room / wanted, narrowest, 1f);
        }
        float at = from + Mathf.Max(0f, room - wanted * scale) * 0.5f;
        foreach (var b in slideBlocks)
        {
            float width = b.width * scale, height = b.top - b.bottom;
            float centre = at + width * 0.5f;
            MoveAlong(b, centre - b.z);
            b.slides.width *= scale;
            foreach (var sign in b.signs)
            {
                // Its title: over the slides' middle, smaller with them, as far above their (now lower) top as before.
                sign.record.scale *= scale;
                var p = sign.at.position;
                sign.at.position = new Vector3(p.x, p.y - height * (1f - scale) * 0.5f, centre);
            }
            at += width + k_Gap;
        }
        // Two boxes' signs side by side: each no wider than its box's stretch of wall.
        if (boxes.Count > 1)
            foreach (var b in boxes)
                foreach (var sign in b.signs)
                    sign.record.scale *= Mathf.Min(1f, (b.width + k_Gap) / Mathf.Max(0.1f, SignWidth(sign)));
        how = $"laid out in a row from {from:0.00} to {to:0.00} m along the tunnel, the slides at {scale * 100f:0}% of their width";
    }

    // Moves a block along the tunnel, with its signs (a slides block's title signs are placed by the caller).
    static void MoveAlong(Block b, float shift)
    {
        var by = new Vector3(0f, 0f, shift);
        if (b.box != null)
        {
            b.box.at.position += by;
            foreach (var sign in b.signs)
                sign.at.position += by;
        }
        if (b.slides != null)
            b.slides.at.position += by;
        b.lo += shift;
        b.hi += shift;
    }

    // About how wide a sign is (meters), from its longest line: a sign's own size is known only once it's made.
    static float SignWidth(PlacedSign sign)
    {
        var lines = (sign.record.text ?? "").Split('\n');
        int longest = lines.Length == 0 ? 0 : lines.Max(l => l.Length);
        return longest * 0.0125f * Mathf.Max(0.1f, sign.record.scale) + 2f * sign.record.padding;
    }

    #endregion
}
