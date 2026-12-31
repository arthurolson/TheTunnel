using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Each built-in 3D movie's wall setup, as it is in its own segment of the tunnel's reference saved state: its box set
/// into the wall, and on that wall the Viewer with its slides and the signs. With a movie's check box ticked in the TS
/// Menu's 3D movies list, pressing the movie puts this setup on the same wall of the segment it was pressed in, so a
/// movie can be shown in full anywhere in the tunnel. Movies with no setup in the reference state (the older ones, and
/// those made here) have none, and their check box doesn't show.
///
/// Two movies that share a segment there are a pair: the first in the built-in order keeps its wall with the slides and
/// signs, and the second goes on the opposite wall with its own box and the signs on that wall. If both are on one wall
/// in the reference state, the second is mirrored across to the opposite wall. The list says which wall each goes on.
///
/// The reference state ships in the app as Assets/Tunnel/Resources/MovieContexts.json, set by Tunnel > Movie > Set
/// Movie Contexts from a Saved State. Run that again after a segment's wall changes (new slides, signs or box size).
/// Each box gets the movie as the app has it now, not as it was when the state was saved.
/// </summary>
public static class MovieContexts
{
    /// <summary>One movie's wall setup, in its own segment's frame (x across, left wall negative).</summary>
    public class Context
    {
        public string movieId;
        public string movieName;
        /// <summary>The movie's own segment in the reference state, from 0.</summary>
        public int homeSegment;
        /// <summary>The wall it goes on: true for the right (positive x).</summary>
        public bool rightWall;
        /// <summary>Its things are mirrored across from the other wall (the second of a pair on one wall).</summary>
        public bool mirrored;
        /// <summary>The other movie of its pair, or null.</summary>
        public string partner;
        public PlacedContainer box;
        public List<PlacedPanel> panels = new();
        public List<PlacedSign> signs = new();

        /// <summary>For the list: which wall, and its pair.</summary>
        public string note => (rightWall ? "right wall" : "left wall") + (partner != null ? $", opposite {partner}" : "");
    }

    const string k_Resource = "MovieContexts";
    static Dictionary<string, Context> s_Contexts;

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
    public static void Reload() => s_Contexts = null;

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
        s_Contexts = Make(state);
        Debug.Log($"[Movie] movie wall setups from \"{state.name}\": " +
            string.Join("; ", s_Contexts.Values.Select(c => $"{c.movieName} (segment {c.homeSegment + 1}, {c.note})")));
    }

    static bool OnRight(Placement at) => at.position.x > 0f;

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
            if (movie == null || string.IsNullOrEmpty(movie.id) || result.ContainsKey(movie.id) || boxes.Any(b => b.movie.id == movie.id))
                continue;
            boxes.Add((box, movie));
        }

        foreach (var group in boxes.GroupBy(b => b.box.at.segment))
        {
            var movies = group.OrderBy(b => Rank(b.movie.id)).ThenBy(b => b.movie.id).ToList();
            int segment = group.Key;
            bool firstRight = OnRight(movies[0].box.at);
            for (int i = 0; i < movies.Count; i++)
            {
                var (box, movie) = movies[i];
                var context = new Context
                {
                    movieId = movie.id,
                    movieName = NameOf(movie),
                    homeSegment = segment,
                    box = box,
                    partner = movies.Count > 1 ? NameOf(i == 0 ? movies[1].movie : movies[0].movie) : null,
                };
                bool right = OnRight(box.at);
                // The second of a pair on the first one's wall: its box alone, mirrored to the opposite wall.
                context.mirrored = i > 0 && right == firstRight;
                context.rightWall = context.mirrored ? !right : right;
                if (!context.mirrored)
                {
                    bool Here(Placement at) => at.segment == segment && OnRight(at) == right && Mathf.Abs(at.position.x) > TunnelSaveState.k_OnWall;
                    // The slides on its wall (a Viewer showing other things, or a browser, isn't part of it).
                    context.panels.AddRange(state.panels.Where(p => p.viewer && p.slides != null && p.slides.Count > 0 && Here(p.at)));
                    context.signs.AddRange(state.signs.Where(s => Here(s.at)));
                }
                result[movie.id] = context;
            }
        }
        return result;
    }

    /// <summary>
    /// A copy of a movie's wall setup placed in <paramref name="segment"/> (mirrored if it is the second of a pair on one
    /// wall), its box holding the movie as the app has it now, ready for <see cref="TunnelSaveState.PutOnWall"/>.
    /// </summary>
    public static TunnelSavedState Place(Context context, int segment)
    {
        T Copy<T>(T thing) => JsonUtility.FromJson<T>(JsonUtility.ToJson(thing));
        var mirror = Quaternion.Euler(0f, 180f, 0f);
        void Move(Placement at)
        {
            at.segment = segment;
            if (!context.mirrored)
                return;
            at.position = new Vector3(-at.position.x, at.position.y, at.position.z);
            at.rotation = mirror * at.rotation;
        }

        var part = new TunnelSavedState { id = "movie-context-" + context.movieId, name = context.movieName };
        var box = Copy(context.box);
        Move(box.at);
        var movie = MovieDefinition.BuiltIn.FirstOrDefault(m => m.id == context.movieId);
        if (movie != null)
            box.movie = JsonUtility.ToJson(movie);
        part.containers.Add(box);
        foreach (var panel in context.panels)
        {
            var copy = Copy(panel);
            Move(copy.at);
            part.panels.Add(copy);
        }
        foreach (var sign in context.signs)
        {
            var copy = Copy(sign);
            Move(copy.at);
            part.signs.Add(copy);
        }
        return part;
    }
}
