using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Panels: each lab's corner of the tunnel, a group of things with one theme that share one wall of one tunnel segment:
/// its slides, its title sign, and its 3D movies with their signs. The TS Menu's Panels list (under Content) puts a
/// panel on the wall the TS Menu is on, in the segment it was pressed in, in place of what was on that wall.
///
/// A panel shows one stage at a time. The slides and the title sign stay the whole time (the slides keep the slide
/// they are on); each stage has its own 3D movie box, set into the wall with its menu open, and its own sign above it.
/// Under the sign a button, itself a sign saying where it goes ("Next: click a glowing dye onto DNA ►", "◄ Back: the
/// click reaction"), takes away this stage's box and signs and puts the next one's in the same place, for everyone.
/// A panel with one movie has one stage and no buttons.
///
/// The panels are made from the tunnel's reference saved state (see <see cref="MovieContexts"/>): one per segment that
/// has a 3D movie box with slides or a title sign on its wall, its name and person from the first two lines of its title sign. The stages' order, the
/// buttons' words and any sign written for a stage are set here (<see cref="k_Defined"/>): click chemistry (K. Barry
/// Sharpless: the click reaction, then a glowing dye clicked onto DNA) and the SARS-CoV-2 spike (Andrew Ward: the spring
/// close up, then spikes on the virus with antibodies). Other panels take their movies in the built-in order.
///
/// The buttons and stage signs carry the panel in their action (see <see cref="TunnelSign.action"/>), so a saved state
/// keeps a panel at the stage it was on, buttons working, and a late joiner sees the same.
/// </summary>
public static class TunnelPanels
{
    /// <summary>One stage as set here: its movie, a few words for the button that goes to it, and its sign (null: the reference state's).</summary>
    public class StageDefinition
    {
        public string movie;
        public string title;
        public string sign;
    }

    /// <summary>A panel as set here: its stages in order.</summary>
    public class Definition
    {
        public string id;
        public StageDefinition[] stages;
    }

    /// <summary>The panels with stages set here (see the class notes); matched to the reference state by their movies.</summary>
    public static readonly Definition[] k_Defined =
    {
        new()
        {
            id = "click-chemistry",
            stages = new[]
            {
                new StageDefinition
                {
                    movie = MovieDefinition.k_ClickReactionId,
                    title = "the click reaction",
                    sign = "The click reaction: press Start and watch.\nAn alkyne (orange end) picks up a pair of coppers;\nan azide (blue end) that meets it snaps on: click!",
                },
                new StageDefinition
                {
                    movie = MovieDefinition.k_ClickDnaLabellingId,
                    title = "click a glowing dye onto DNA",
                    sign = "Click DNA labelling: press Start and watch.\nHalf the DNA pieces carry an alkyne (orange stick);\na dye azide that meets one, with copper, clicks on\nand lights up: the labelled DNA stands out.\nSalic and Mitchison, PNAS 2008",
                },
            },
        },
        new()
        {
            id = "spike",
            stages = new[]
            {
                new StageDefinition { movie = MovieDefinition.k_SpikeSpringId, title = "the spring, close up" },
                new StageDefinition { movie = MovieDefinition.k_SpikeLockedOrSprungId, title = "spikes on the virus, and antibodies" },
            },
        },
    };

    /// <summary>A panel as made from the reference state, in its home segment's frame, all on its home wall.</summary>
    public class Panel
    {
        public string id;
        /// <summary>What it's about and whose it is: the title sign's first two lines.</summary>
        public string name, who;
        public int homeSegment;
        public bool rightWall;
        public readonly List<PlacedPanel> slides = new();
        public readonly List<PlacedSign> titles = new();
        public readonly List<Stage> stages = new();

        /// <summary>For the list: its stages' movies.</summary>
        public string note => stages.Count > 1 ? $"{stages.Count} movies, one at a time" : stages.Count == 1 ? stages[0].movieName : "";
    }

    /// <summary>One stage of a panel: its box (its movie as the app has it now, its menu open) and its sign, in the slot every stage uses.</summary>
    public class Stage
    {
        public string movie, movieName, title;
        public PlacedContainer box;
        public PlacedSign sign;
    }

    const string k_Prefix = "panel:";

    /// <summary>The action of a button to a stage of a panel.</summary>
    public static string ButtonAction(string panel, int stage) => $"{k_Prefix}{panel}:{stage}";

    /// <summary>The action marking a stage's own sign (no button): it goes when the stage changes.</summary>
    public static string MemberAction(string panel) => k_Prefix + panel;

    /// <summary>Reads a sign's action: the panel it belongs to and, for a button, the stage it goes to (else -1).</summary>
    public static bool Parse(string action, out string panel, out int stage)
    {
        panel = null;
        stage = -1;
        if (string.IsNullOrEmpty(action) || !action.StartsWith(k_Prefix))
            return false;
        var parts = action.Substring(k_Prefix.Length).Split(':');
        panel = parts[0];
        if (parts.Length > 1 && !int.TryParse(parts[1], out stage))
            stage = -1;
        return panel.Length > 0;
    }

    /// <summary>Whether a sign's action is a button (pressing it changes a panel's stage).</summary>
    public static bool IsButton(string action) => Parse(action, out _, out int stage) && stage >= 0;

    /// <summary>How high a button is and the gaps round it (meters).</summary>
    public const float k_ButtonHeight = 0.075f, k_Gap = 0.03f;

    static List<Panel> s_Panels;

    /// <summary>Every panel, in the tunnel's order.</summary>
    public static IReadOnlyList<Panel> all
    {
        get
        {
            if (s_Panels == null)
            {
                var state = MovieContexts.reference;
                s_Panels = state != null ? Make(state) : new List<Panel>();
                Debug.Log($"[Panel] panels: {string.Join("; ", s_Panels.Select(p => $"{p.name} ({p.who}; segment {p.homeSegment + 1}; {string.Join(", then ", p.stages.Select(s => s.movieName))})"))}");
            }
            return s_Panels;
        }
    }

    /// <summary>A panel by its id, or null.</summary>
    public static Panel For(string id) => all.FirstOrDefault(p => p.id == id);

    /// <summary>Reads the reference state again (after the Editor sets a new one).</summary>
    public static void Reload() => s_Panels = null;

    static T Copy<T>(T thing) => JsonUtility.FromJson<T>(JsonUtility.ToJson(thing));

    static bool OnRight(Placement at) => at.position.x > 0f;

    // Across the tunnel onto the other wall, turned to face in from there.
    static void Across(Placement at)
    {
        at.position = new Vector3(-at.position.x, at.position.y, at.position.z);
        at.rotation = Quaternion.Euler(0f, 180f, 0f) * at.rotation;
    }

    static float SlidesHeight(PlacedPanel panel) => panel.width / (panel.aspect > 0.3f ? panel.aspect : 16f / 9f);

    // About half a sign's height and its width (meters), from its lines (measured on Roboto, the signs' font): a sign's
    // own size is known only once it's made.
    public static float SignHalfHeight(SignRecord record)
    {
        int lines = Mathf.Max(1, (record.text ?? "").Split('\n').Length);
        float scale = record.scale > 0f ? record.scale : 1f;
        return (lines * 0.0335f + record.padding + (record.border ? record.borderWidth : 0f)) * scale;
    }

    public static float SignWidth(SignRecord record)
    {
        int longest = (record.text ?? "").Split('\n').Max(l => l.Length);
        float scale = record.scale > 0f ? record.scale : 1f;
        return (longest * 0.0232f + 2f * (record.padding + (record.border ? record.borderWidth : 0f))) * scale;
    }

    /// <summary>
    /// A stage's sign and buttons along the wall: over the box where they can be, else moved along toward the room
    /// there is, between the slides (where they're at the same height) or the TS Menu's button and the segment's end,
    /// and made smaller, keeping their bottoms, if even that isn't room enough.
    /// </summary>
    static void KeepSignsInRoom(List<PlacedSign> signs, float boxZ, List<PlacedPanel> slides, float length, Rect? keepClear)
    {
        if (signs.Count == 0)
            return;
        float bottom = signs.Min(s => s.at.position.y - SignHalfHeight(s.record));
        float top = signs.Max(s => s.at.position.y + SignHalfHeight(s.record));
        float lo = -length * 0.5f + k_Gap, hi = length * 0.5f - k_Gap;
        foreach (var p in slides)
        {
            float half = SlidesHeight(p) * 0.5f, y = p.at.position.y;
            if (y + half < bottom || y - half > top)
                continue;
            if (p.at.position.z < boxZ)
                lo = Mathf.Max(lo, p.at.position.z + p.width * 0.5f + k_Gap);
            else
                hi = Mathf.Min(hi, p.at.position.z - p.width * 0.5f - k_Gap);
        }
        if (keepClear is Rect clear && clear.yMax > bottom && clear.yMin < top)
        {
            if (clear.center.x < boxZ)
                lo = Mathf.Max(lo, clear.xMax + k_Gap);
            else
                hi = Mathf.Min(hi, clear.xMin - k_Gap);
        }
        float room = Mathf.Max(0.3f, hi - lo);
        foreach (var sign in signs)
        {
            float width = SignWidth(sign.record);
            if (width > room)
            {
                float before = SignHalfHeight(sign.record);
                sign.record.scale *= room / width;
                width = room;
                var p = sign.at.position;
                sign.at.position = new Vector3(p.x, p.y - before + SignHalfHeight(sign.record), p.z);
            }
            var at = sign.at.position;
            sign.at.position = new Vector3(at.x, at.y, Mathf.Clamp(boxZ, lo + width * 0.5f, Mathf.Max(lo + width * 0.5f, hi - width * 0.5f)));
        }
    }

    static float BoxHalfHeight(PlacedContainer box)
    {
        var r = box.at.rotation;
        var s = box.at.scale * 0.5f;
        return Mathf.Abs((r * Vector3.right).y) * s.x + Mathf.Abs((r * Vector3.up).y) * s.y + Mathf.Abs((r * Vector3.forward).y) * s.z;
    }

    /// <summary>Works out the panels from a saved state (see the class notes).</summary>
    public static List<Panel> Make(TunnelSavedState state)
    {
        var result = new List<Panel>();
        var order = MovieDefinition.BuiltIn.Select(m => m.id).ToList();
        int Rank(string id) => order.IndexOf(id) is var i && i >= 0 ? i : int.MaxValue;
        string NameOf(string id, string saved) => MovieDefinition.BuiltIn.FirstOrDefault(m => m.id == id)?.name ?? saved;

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

        foreach (var together in boxes.GroupBy(b => b.box.at.segment).OrderBy(g => g.Key))
        {
            int segment = together.Key;
            var ids = together.Select(b => b.movie.id).ToList();
            var defined = k_Defined.FirstOrDefault(d => d.stages.Length == ids.Count && d.stages.All(s => ids.Contains(s.movie)));
            var stageOrder = defined != null ? defined.stages.Select(s => s.movie).ToList() : ids.OrderBy(Rank).ThenBy(id => id).ToList();
            var walls = together.Select(b => OnRight(b.box.at)).Distinct().ToList();
            bool OnAWall(Placement at, bool right) => at.segment == segment && OnRight(at) == right && Mathf.Abs(at.position.x) > TunnelSaveState.k_OnWall;

            var slides = state.panels.Where(p => p.viewer && p.slides != null && p.slides.Count > 0 && walls.Any(w => OnAWall(p.at, w))).ToList();
            bool home = slides.Count > 0 ? OnRight(slides[0].at) : OnRight(together.First().box.at);
            var panel = new Panel { id = defined != null ? defined.id : stageOrder[0], homeSegment = segment, rightWall = home };

            // The slides, and the signs over them (the title): they stay the whole time.
            bool OverSlides(PlacedSign sign) => slides.Any(p => OnRight(p.at) == OnRight(sign.at)
                && Mathf.Abs(sign.at.position.z - p.at.position.z) < p.width * 0.5f && sign.at.position.y > p.at.position.y + SlidesHeight(p) * 0.5f - 0.05f);
            var signs = state.signs.Where(s => walls.Any(w => OnAWall(s.at, w))).ToList();
            var titles = signs.Where(OverSlides).OrderByDescending(s => s.at.position.y).ToList();
            if (slides.Count == 0 && titles.Count == 0)
                continue; // a box alone (the atorvastatin orbitals) is a 3D movie, not a panel
            var stageSigns = signs.Except(titles).ToList();
            foreach (var p in slides)
            {
                var copy = Copy(p);
                if (OnRight(p.at) != home)
                    Across(copy.at);
                panel.slides.Add(copy);
            }
            foreach (var s in titles)
            {
                var copy = Copy(s);
                copy.record.action = "";
                if (OnRight(s.at) != home)
                    Across(copy.at);
                panel.titles.Add(copy);
            }
            var lines = titles.Count > 0 ? (titles[0].record.text ?? "").Split('\n') : new string[0];
            panel.name = lines.Length > 0 && lines[0].Trim().Length > 0 ? lines[0].Trim() : string.Join(" and ", stageOrder.Select(id => NameOf(id, id)));
            panel.who = lines.Length > 1 ? lines[1].Trim() : "";

            // Each sign that isn't a title goes with the nearest box on its own wall.
            var signOf = new Dictionary<string, PlacedSign>();
            foreach (var sign in stageSigns)
            {
                var nearest = together.Where(b => OnRight(b.box.at) == OnRight(sign.at)).OrderBy(b => Mathf.Abs(b.box.at.position.z - sign.at.position.z)).FirstOrDefault();
                if (nearest.box == null)
                    continue;
                if (!signOf.TryGetValue(nearest.movie.id, out var had) || Mathf.Abs(had.at.position.z - nearest.box.at.position.z) > Mathf.Abs(sign.at.position.z - nearest.box.at.position.z))
                    signOf[nearest.movie.id] = sign;
            }

            // The slot every stage's box goes in: where the box farthest from the slides is; its sign where the sign nearest that is.
            float slidesZ = panel.slides.Count > 0 ? panel.slides.Average(p => p.at.position.z) : 0f;
            var slotBox = together.OrderByDescending(b => Mathf.Abs(b.box.at.position.z - slidesZ)).First().box;
            float slotZ = slotBox.at.position.z;
            PlacedSign slotSign = null;
            foreach (var sign in stageSigns.OrderBy(s => Mathf.Abs(s.at.position.z - slotZ)))
            {
                slotSign = Copy(sign);
                if (OnRight(sign.at) != home)
                    Across(slotSign.at);
                break;
            }

            for (int i = 0; i < stageOrder.Count; i++)
            {
                string id = stageOrder[i];
                var (box, movie) = together.First(b => b.movie.id == id);
                var stage = new Stage
                {
                    movie = id,
                    movieName = NameOf(id, movie.name),
                    title = defined?.stages[i].title ?? NameOf(id, movie.name),
                    box = Copy(box),
                };
                if (OnRight(box.at) != home)
                    Across(stage.box.at);
                stage.box.at.position = new Vector3(stage.box.at.position.x, stage.box.at.position.y, slotZ);
                stage.box.controlsShown = true;
                var current = MovieDefinition.BuiltIn.FirstOrDefault(m => m.id == id);
                if (current != null)
                    stage.box.movie = JsonUtility.ToJson(current);

                // Its sign: the one written here, else its own from the reference state, else none; at the sign slot.
                string text = defined?.stages[i].sign;
                signOf.TryGetValue(id, out var own);
                var style = own ?? slotSign;
                if (style != null && (text != null || own != null))
                {
                    var sign = Copy(style);
                    if (OnRight(style.at) != home)
                        Across(sign.at);
                    if (slotSign != null)
                        sign.at = Copy(slotSign.at);
                    if (text != null)
                        sign.record.text = text;
                    sign.record.action = MemberAction(panel.id);
                    stage.sign = sign;
                }
                panel.stages.Add(stage);
            }
            result.Add(panel);
        }
        return result;
    }

    /// <summary>A button that is a sign: white bold words on blue, in the style of the stage's sign.</summary>
    static PlacedSign Button(Panel panel, int to, string text, PlacedSign like, Placement at)
    {
        var record = like != null ? Copy(like.record) : new SignRecord();
        record.name = "";
        record.text = text;
        record.bold = true;
        record.italic = false;
        record.shadow = false;
        record.border = true;
        record.align = SignStyle.Align.Center.ToString();
        record.textColor = "#FFFFFFFF";
        record.borderColor = "#DDEEFFFF";
        record.backgroundColor = "#2B62C2FF";
        record.borderWidth = 0.004f;
        record.padding = 0.012f;
        record.scale = 0.85f;
        record.action = ButtonAction(panel.id, to);
        return new PlacedSign { at = Copy(at), record = record };
    }

    /// <summary>A stage's own things (box, sign, buttons) in the home segment's frame on the home wall, the sign raised if need be to leave room for the buttons under it.</summary>
    static TunnelSavedState StageThings(Panel panel, int index)
    {
        var part = new TunnelSavedState();
        var stage = panel.stages[index];
        part.containers.Add(Copy(stage.box));
        float boxTop = stage.box.at.position.y + BoxHalfHeight(stage.box);
        var buttonTexts = new List<(int to, string text)>();
        if (index + 1 < panel.stages.Count)
            buttonTexts.Add((index + 1, $"Next: {panel.stages[index + 1].title}  ►"));
        if (index > 0)
            buttonTexts.Add((index - 1, $"◄  Back: {panel.stages[index - 1].title}"));
        // The buttons stacked up from just over the box (the last one lowest), the sign over them.
        float y = boxTop + k_Gap;
        var at = stage.sign != null ? stage.sign.at : new Placement { position = stage.box.at.position, rotation = stage.box.at.rotation };
        for (int b = buttonTexts.Count - 1; b >= 0; b--)
        {
            var spot = Copy(at);
            spot.position = new Vector3(spot.position.x, y + k_ButtonHeight * 0.5f, spot.position.z);
            part.signs.Add(Button(panel, buttonTexts[b].to, buttonTexts[b].text, stage.sign, spot));
            y += k_ButtonHeight + k_Gap * 0.5f;
        }
        if (stage.sign != null)
        {
            var sign = Copy(stage.sign);
            float lowest = y + k_Gap * 0.5f + SignHalfHeight(sign.record);
            if (sign.at.position.y < lowest)
                sign.at.position = new Vector3(sign.at.position.x, lowest, sign.at.position.z);
            part.signs.Insert(0, sign);
        }
        return part;
    }

    /// <summary>
    /// A panel at one stage placed on one wall of <paramref name="segment"/>, ready for <see cref="TunnelSaveState.PutOnWall"/>:
    /// everything (<paramref name="whole"/>), or only that stage's box, sign and buttons (to change stage, leaving the
    /// slides and title as they are). The layout is worked out once for the panel, the same whichever stage, so the
    /// slides never move and every stage's box takes the same place: as in the reference state where it fits, else in a
    /// row like a movie's wall setup (see <see cref="MovieContexts"/>). <paramref name="keepClear"/> is the TS Menu's
    /// button on that wall, in the segment's frame (x along the tunnel, y up), or null.
    /// </summary>
    public static TunnelSavedState Place(Panel panel, int stageIndex, int segment, bool rightWall, float length, Rect? keepClear, bool whole)
    {
        stageIndex = Mathf.Clamp(stageIndex, 0, panel.stages.Count - 1);
        void Move(Placement at)
        {
            at.segment = segment;
            if (rightWall != panel.rightWall)
                Across(at);
        }

        // The layout: the slides and titles with the first stage, fitted along the wall; how far its box moved.
        var layout = new TunnelSavedState();
        foreach (var p in panel.slides)
            layout.panels.Add(Copy(p));
        foreach (var s in panel.titles)
            layout.signs.Add(Copy(s));
        var first = StageThings(panel, 0);
        layout.containers.AddRange(first.containers);
        layout.signs.AddRange(first.signs);
        foreach (var at in layout.containers.Select(c => c.at).Concat(layout.panels.Select(p => p.at)).Concat(layout.signs.Select(s => s.at)))
            Move(at);
        float before = layout.containers[0].at.position.z;
        MovieContexts.Fit(layout, rightWall, length, keepClear, out string how);
        float shift = layout.containers[0].at.position.z - before;

        var part = new TunnelSavedState { id = $"panel-{panel.id}-{stageIndex + 1}", name = panel.stages.Count > 1 ? $"{panel.name} ({panel.stages[stageIndex].movieName})" : panel.name };
        if (whole)
        {
            part.panels.AddRange(layout.panels);
            part.signs.AddRange(layout.signs.Take(panel.titles.Count));
        }
        var things = StageThings(panel, stageIndex);
        foreach (var box in things.containers)
        {
            Move(box.at);
            box.at.position += new Vector3(0f, 0f, shift);
            part.containers.Add(box);
        }
        foreach (var sign in things.signs)
        {
            Move(sign.at);
            sign.at.position += new Vector3(0f, 0f, shift);
        }
        KeepSignsInRoom(things.signs, things.containers[0].at.position.z, layout.panels, length, keepClear);
        part.signs.AddRange(things.signs);
        Debug.Log($"[Panel] {part.name} on the {(rightWall ? "right" : "left")} wall of segment {segment + 1} ({(whole ? "all of it" : "this stage's things")}): {how}");
        return part;
    }

    /// <summary>Whether something on a wall is one of a panel's stage things (its movie boxes, stage signs and buttons), which a change of stage takes away.</summary>
    public static bool IsStageThing(Panel panel, GameObject go)
    {
        var sign = go.GetComponentInChildren<TunnelSign>(true);
        if (sign != null)
            return Parse(sign.action, out string id, out _) && id == panel.id;
        var box = go.GetComponentInChildren<TunnelContainer>(true);
        if (box != null && box.movie != null && box.movie.definition != null)
            return panel.stages.Any(s => s.movie == box.movie.definition.id);
        return false;
    }
}
