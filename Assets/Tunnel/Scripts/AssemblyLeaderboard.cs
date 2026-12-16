using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using XRMultiplayer;

/// <summary>One capsid of a run on the leaderboard: its kind (Chiral separation's green or plum; "" for a movie with
/// one kind), how many seconds after Start it closed, and with tubes how many loops they made and the longest's length.</summary>
[Serializable]
public class AssemblyCapsidStats
{
    public string kind = "";
    public float seconds;
    public int loops;
    public int longest;
}

/// <summary>One run on the leaderboard: who played, how long it took (Chiral separation: until both kinds had closed
/// a capsid), Original or Capped, when, and each capsid's own numbers.</summary>
[Serializable]
public class AssemblyRun
{
    public string id = "";
    public string name = "";
    public float seconds;
    public bool capped;
    public string when = "";
    public List<AssemblyCapsidStats> capsids = new();
}

/// <summary>A movie's board: its runs, and the id of the newest (lit on the board).</summary>
[Serializable]
public class AssemblyBoard
{
    public List<AssemblyRun> runs = new();
    public string latest = "";
}

/// <summary>
/// The assembly movies' leaderboard (Poliovirus assembly, HK97 assembly, Chiral separation): each finished run, best
/// time first, on an Original board and a Capped one. A run finishes when its capsid closes and freezes, and in Chiral
/// separation when a capsid of each kind has: the board then lists both, each with its time and, capped, its loops
/// and longest tube. The host headset keeps every run in a file of its own (one per movie, in the app's data folder,
/// so the board lasts from one session to the next) and shares the best of them with everyone through the movie's
/// container (see <see cref="PentamerAssembly"/>); the movie menu shows them (see <see cref="TunnelMoviePanel"/>).
/// A run carries the names of everyone in the session. Works when not connected, on this headset's own board.
/// Log tag [Board].
/// </summary>
public static class AssemblyLeaderboard
{
    /// <summary>How many runs each board (Original, Capped) shows and shares.</summary>
    public const int k_Shown = 6;

    /// <summary>The longest a run's names may be.</summary>
    public const int k_MaxName = 40;

    const int k_MaxKept = 500;
    const int k_MaxShared = 4000; // bytes, within the shared FixedString4096Bytes

    /// <summary>Where the boards are kept (the tests use a folder of their own).</summary>
    public static string folder = Path.Combine(Application.persistentDataPath, "Leaderboard");

    static readonly Dictionary<string, AssemblyBoard> s_Boards = new();
    static readonly Dictionary<string, int> s_Versions = new();

    // The last movie asked about and its file, so asking every physics step (PentamerAssembly.ShareBoard) makes no garbage.
    static string s_LastMovie, s_LastFolder, s_LastPath;

    static string PathFor(string movie)
    {
        if (s_LastPath != null && movie == s_LastMovie && folder == s_LastFolder)
            return s_LastPath;
        var safe = new StringBuilder();
        foreach (char c in movie ?? "")
            safe.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        s_LastMovie = movie;
        s_LastFolder = folder;
        s_LastPath = Path.Combine(folder, $"{safe}.json");
        return s_LastPath;
    }

    /// <summary>A movie's whole board, as this headset keeps it (read from its file the first time).</summary>
    public static AssemblyBoard Load(string movie)
    {
        string path = PathFor(movie);
        if (s_Boards.TryGetValue(path, out var board))
            return board;
        board = new AssemblyBoard();
        try
        {
            if (File.Exists(path))
                board = JsonUtility.FromJson<AssemblyBoard>(File.ReadAllText(path)) ?? new AssemblyBoard();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Board] couldn't read {path}: {e.Message}");
        }
        board.runs ??= new List<AssemblyRun>();
        s_Boards[path] = board;
        return board;
    }

    /// <summary>Goes up each time a movie's board changes, so each container showing it shares it afresh.</summary>
    public static int Version(string movie) => s_Versions.TryGetValue(PathFor(movie), out int v) ? v : 0;

    /// <summary>Forgets the boards read so far (the tests, after choosing another folder).</summary>
    public static void Forget()
    {
        s_Boards.Clear();
        s_Versions.Clear();
    }

    /// <summary>
    /// Puts a finished run on a movie's board and keeps it in the board's file. Returns its place among the runs of
    /// its kind (Original or Capped, 1 the fastest) and how many there are.
    /// </summary>
    public static (int place, int of) Add(string movie, AssemblyRun run)
    {
        var board = Load(movie);
        if (string.IsNullOrEmpty(run.id))
            run.id = Guid.NewGuid().ToString("N").Substring(0, 8);
        run.name = CleanName(run.name);
        if (string.IsNullOrEmpty(run.when))
            run.when = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        board.runs.Add(run);
        if (board.runs.Count > k_MaxKept)
            board.runs = board.runs.OrderBy(r => r.seconds).Take(k_MaxKept).ToList();
        board.latest = run.id;
        string path = PathFor(movie);
        s_Versions[path] = Version(movie) + 1;
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, JsonUtility.ToJson(board));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Board] couldn't keep {path}: {e.Message}");
        }
        var ranked = Ranked(board, run.capped);
        int place = ranked.FindIndex(r => r.id == run.id) + 1;
        Debug.Log($"[Board] {movie}: {run.name} {run.seconds:0} s {(run.capped ? "Capped" : "Original")}" +
            $"{string.Concat(run.capsids.Select(c => $"; {(c.kind.Length > 0 ? c.kind + " " : "")}{c.seconds:0} s{(c.loops > 0 ? $", {c.loops} loops, longest {c.longest}" : "")}"))}: " +
            $"{Ordinal(place)} of {ranked.Count}");
        return (place, ranked.Count);
    }

    /// <summary>A board's Original or Capped runs, fastest first.</summary>
    public static List<AssemblyRun> Ranked(AssemblyBoard board, bool capped) =>
        board.runs.Where(r => r.capped == capped).OrderBy(r => r.seconds).ThenBy(r => r.when, StringComparer.Ordinal).ToList();

    /// <summary>
    /// The part of a board everyone is sent: the best runs of each kind, and the newest wherever it stands, as small
    /// as the shared text allows.
    /// </summary>
    public static string Shared(AssemblyBoard board)
    {
        int shown = k_Shown;
        while (true)
        {
            var part = new AssemblyBoard { latest = board.latest };
            foreach (bool capped in new[] { false, true })
                part.runs.AddRange(Ranked(board, capped).Take(shown));
            var newest = board.runs.FirstOrDefault(r => r.id == board.latest);
            if (newest != null && !part.runs.Contains(newest))
                part.runs.Add(newest);
            string json = JsonUtility.ToJson(part);
            if (Encoding.UTF8.GetByteCount(json) <= k_MaxShared || shown == 0)
                return json;
            shown--;
        }
    }

    /// <summary>A shared board read back, or an empty one.</summary>
    public static AssemblyBoard Read(string shared)
    {
        if (string.IsNullOrEmpty(shared))
            return new AssemblyBoard();
        try
        {
            var board = JsonUtility.FromJson<AssemblyBoard>(shared) ?? new AssemblyBoard();
            board.runs ??= new List<AssemblyRun>();
            return board;
        }
        catch (Exception)
        {
            return new AssemblyBoard();
        }
    }

    /// <summary>
    /// The names to put on a run: everyone in the session ("Art & Sam"), or this headset's player not connected.
    /// </summary>
    public static string PlayersNow()
    {
        var names = new List<string>();
        var network = NetworkManager.Singleton;
        if (network != null && network.IsListening)
            foreach (var player in UnityEngine.Object.FindObjectsByType<XRINetworkPlayer>().OrderBy(p => p.OwnerClientId))
                if (!string.IsNullOrWhiteSpace(player.playerName) && !names.Contains(player.playerName))
                    names.Add(player.playerName);
        if (names.Count == 0)
            names.Add(XRINetworkGameManager.LocalPlayerName.Value);
        return CleanName(string.Join(" & ", names));
    }

    /// <summary>A name as the board keeps it: one line, no markup, at most 40 characters.</summary>
    public static string CleanName(string name)
    {
        var clean = new StringBuilder();
        foreach (char c in name ?? "")
            if (!char.IsControl(c) && c != '<' && c != '>')
                clean.Append(c);
        string s = clean.ToString().Trim();
        if (s.Length == 0)
            s = "Player";
        return s.Length > k_MaxName ? s.Substring(0, k_MaxName).TrimEnd() : s;
    }

    /// <summary>1st, 2nd, 3rd, 4th...</summary>
    public static string Ordinal(int n) =>
        n % 100 is 11 or 12 or 13 ? $"{n}th" : (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" };

    /// <summary>
    /// The board as the movie menu shows it: Original or Capped, best first, the newest run lit; each run's capsids
    /// under it (Chiral separation: each kind's time, and capped its loops and longest tube), each kind's name in its
    /// colour (the usual kind's first, as <paramref name="kindColours"/> has them).
    /// </summary>
    public static string Text(AssemblyBoard board, bool capped, IList<string> kindNames = null, IList<string> kindColours = null)
    {
        var ranked = Ranked(board, capped);
        if (ranked.Count == 0)
            return $"<color=#AAA>No {(capped ? "Capped" : "Original")} runs yet: a run goes on the board when its capsid closes" +
                (kindNames != null && kindNames.Count == 2 ? $", here when a {kindNames[0]} capsid and a {kindNames[1]} one have both closed." : ".") + "</color>";
        var text = new StringBuilder();
        var shown = ranked.Take(k_Shown).ToList();
        var newest = ranked.FirstOrDefault(r => r.id == board.latest);
        bool newestBelow = newest != null && !shown.Contains(newest);
        foreach (var run in shown)
            Line(text, run, ranked.IndexOf(run) + 1, run.id == board.latest, kindNames, kindColours);
        if (newestBelow)
        {
            text.Append("<color=#AAA>…</color>\n");
            Line(text, newest, ranked.IndexOf(newest) + 1, true, kindNames, kindColours);
        }
        return text.ToString().TrimEnd('\n');
    }

    static void Line(StringBuilder text, AssemblyRun run, int place, bool newest, IList<string> kindNames, IList<string> kindColours)
    {
        string date = DateTime.TryParse(run.when, out var when) ? when.ToString("d MMM") : run.when;
        text.Append(newest ? "<color=#FD6>" : "").Append($"<b>{place}.</b> {run.name}  <b>{run.seconds:0} s</b>").Append(newest ? "</color>" : "")
            .Append($"  <color=#AAA>{date}</color>\n");
        var parts = new List<string>();
        foreach (var capsid in run.capsids)
        {
            int k = kindNames != null ? kindNames.IndexOf(capsid.kind) : -1;
            string kind = capsid.kind.Length == 0 ? "" : k >= 0 && kindColours != null && k < kindColours.Count
                ? $"<color={kindColours[k]}>{capsid.kind}</color> "
                : $"{capsid.kind} ";
            string tubes = capsid.loops > 0 ? $"{capsid.loops} loop{(capsid.loops == 1 ? "" : "s")}, longest {capsid.longest} tubes" : "";
            // (A line each: a kind's time and its loops; a movie with one kind has only its loops, its time being the run's.)
            if (kind.Length > 0)
                parts.Add($"{kind}{capsid.seconds:0} s{(tubes.Length > 0 ? $"  ·  {tubes}" : "")}");
            else if (tubes.Length > 0)
                parts.Add(tubes);
        }
        foreach (var part in parts)
            text.Append("<size=85%>      ").Append(part).Append("</size>\n");
    }
}
