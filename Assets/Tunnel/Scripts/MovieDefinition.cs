using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>How a receptor shows that binders are bound to it, in a 3D movie.</summary>
public enum MovieColourEffect : byte
{
    /// <summary>Its own colours shift toward the movie's colour in proportion to the share of its sites taken (the viruses going green).</summary>
    ShiftBySitesTaken,
    /// <summary>It is the movie's colour all the while anything is bound to it (EGFR going light blue).</summary>
    SolidWhileBound,
}

/// <summary>
/// One 3D movie a container can play (see <see cref="TunnelMovie"/>): which molecules bind (a receptor that carries
/// binding sites and the binder that binds to them), how strongly (the capture radius or binding sites' size, and the
/// binding time), how a receptor shows what is bound to it (its colour), the magnification its molecules are made at
/// (choosing it sets the Molecules list's Magnification to it), and, for a movie someone made with the New movie menu,
/// how many of each fill the container and the container's medium and heat to start with.
/// The thirteen built in (Antibody action, Ligand binding, Atorvastatin orbitals, Poliovirus assembly, HK97 assembly, Chiral separation, Click reaction, Click DNA labelling, Piezo channel, Tafamidis and transthyretin, Ribosome assembly, Spike: locked or sprung and Spike: the spring, close up) are always there; the ones people make
/// are stored on the host (see <see cref="MovieLibrary"/>) and shared with everyone.
/// A movie can instead show a molecule's orbitals (<see cref="orbitals"/>, Atorvastatin orbitals): nothing binds; the
/// molecule and one of its molecular orbitals are shown in the container, with their own menu (see
/// <see cref="TunnelOrbitals"/>).
/// A movie can also show pieces assembling (its "assembles" field): Poliovirus assembly, capsid pentamers in the
/// container coming together by the magnets in their rim walls into the 12-pentamer capsid (see
/// <see cref="PentamerAssembly"/>).
/// </summary>
[Serializable]
public class MovieDefinition
{
    public const string k_AntibodyActionId = "antibody-action";
    public const string k_LigandBindingId = "ligand-binding";
    public const string k_AtorvastatinOrbitalsId = "atorvastatin-orbitals";
    public const string k_PoliovirusAssemblyId = "poliovirus-assembly";
    public const string k_HK97AssemblyId = "hk97-assembly";
    public const string k_ChiralSeparationId = "chiral-separation";
    public const string k_ClickReactionId = "click-reaction";
    public const string k_ClickDnaLabellingId = "click-dna-labelling";
    public const string k_PiezoChannelId = "piezo-channel";
    public const string k_TafamidisTransthyretinId = "tafamidis-transthyretin";
    public const string k_RibosomeAssemblyId = "ribosome-assembly";
    public const string k_SpikeLockedOrSprungId = "spike-locked-or-sprung";
    public const string k_SpikeSpringId = "spike-spring";

    [Tooltip("Stays the same for the movie's life: 'antibody-action', 'ligand-binding' or 'user-...'.")]
    public string id;
    public string name;
    public bool builtIn;

    [Tooltip("The receptor's name in the Molecules list; empty for any virus (Antibody action).")]
    public string receptor;
    [Tooltip("The binder's name in the Molecules list (IGG, EGFR ligand).")]
    public string binder;
    [Tooltip("Whether the receptor binds its binder in a pocket with a capture sphere (EGFR) rather than at sites on its surface.")]
    public bool pocket;

    [Tooltip("How many receptors and binders Create puts in the container.")]
    public int receptors = 1;
    public int binders = 15;

    [Tooltip("The magnification its molecules are made at (×1 to ×20, on the Molecules list's stops); 0 in movies saved before it had one: the Molecules list's own value.")]
    public int magnification;

    [Tooltip("The capture sphere's radius (Å at true scale), the binding sites' diameter (fraction of a capsid's) and the binding time (s).")]
    public float captureRadius = TunnelMovie.k_DefaultCaptureRadius;
    public float siteDiameter = TunnelMovie.k_DefaultSiteDiameter;
    public float bindingTime = TunnelMovie.k_DefaultBindingTime;

    public MovieColourEffect colourEffect;
    public Color colour = new(0.18f, 0.85f, 0.25f, 1f);

    [Tooltip("Whether it sets the container's medium and heat when chosen (movies made with the New movie menu do).")]
    public bool hasStart;
    public float viscosity = 1f;
    [Tooltip("The container's temperature setting (10 is 20 °C, see TunnelContainer.temperature).")]
    public float temperature = TunnelContainer.k_RoomTemperature;
    public string motion = nameof(TunnelContainer.Motion.Random);

    public string created;
    public string createdWith; // the app's version

    [Tooltip("A molecule whose orbitals it shows instead of binding (its data's name, such as Atorvastatin); empty for a binding movie.")]
    public string orbitals;

    /// <summary>Whether it shows a molecule's orbitals (nothing binds; see <see cref="TunnelOrbitals"/>).</summary>
    public bool showsOrbitals => !string.IsNullOrEmpty(orbitals);

    [Tooltip("The molecule whose copies assemble in it (its name in the Molecules list, such as Polio pentamer); empty for any other movie. 'receptors' is how many Start puts in an empty container.")]
    public string assembles;

    /// <summary>Whether pieces assemble in it (see <see cref="PentamerAssembly"/>); nothing binds to sites.</summary>
    public bool selfAssembly => !string.IsNullOrEmpty(assembles);

    [Tooltip("What it shows instead of binding: CuAAC or CuAAC-DNA (the click reaction, see TunnelClick), Piezo (a Piezo channel opening, see TunnelPiezo), TTR (tafamidis holding transthyretin together, see TunnelTransthyretin) 30S (the small ribosomal subunit assembling, see TunnelRibosome) Spike (SARS-CoV-2 spikes springing, or held by prolines, see TunnelSpike) or S2 spring (the spike's spring close up, see TunnelSpring); empty for any other movie.")]
    public string reaction;

    /// <summary>Whether it shows the click reaction (azides and alkynes joining into triazoles, see <see cref="TunnelClick"/>); nothing binds to sites.</summary>
    public bool clicks => !string.IsNullOrEmpty(reaction) && reaction.StartsWith(TunnelClick.k_Reaction, StringComparison.Ordinal);

    /// <summary>Whether it shows a Piezo channel opening as its membrane is stretched (see <see cref="TunnelPiezo"/>); nothing binds to sites.</summary>
    public bool piezo => reaction == TunnelPiezo.k_Reaction;

    /// <summary>Whether it shows transthyretin falling apart into amyloid, and tafamidis holding it together (see <see cref="TunnelTransthyretin"/>); nothing binds to sites.</summary>
    public bool transthyretin => reaction == TunnelTransthyretin.k_Reaction;

    /// <summary>Whether it shows the small ribosomal subunit assembling, one protein a step (see <see cref="TunnelRibosome"/>); nothing binds to sites.</summary>
    public bool ribosome => reaction == TunnelRibosome.k_Reaction;

    /// <summary>Whether it shows SARS-CoV-2 spikes springing from their first shape, or held in it by prolines, with antibodies that grip the RBD (see <see cref="TunnelSpike"/>); nothing binds to sites.</summary>
    public bool spike => reaction == TunnelSpike.k_Reaction;

    /// <summary>Whether it shows the spike's spring close up: S2's HR1 swinging up into one helix with the central helix, or held by prolines (see <see cref="TunnelSpring"/>); nothing binds to sites.</summary>
    public bool spring => reaction == TunnelSpring.k_Reaction;

    /// <summary>Antibodies (IGG) binding the viruses' sites; each virus shifts toward green as its sites are taken.</summary>
    public static MovieDefinition AntibodyAction => new()
    {
        id = k_AntibodyActionId,
        name = TunnelMovie.k_Title,
        builtIn = true,
        receptor = "",
        binder = "IGG",
        pocket = false,
        // At ×1 the capsids are 6 to 8 cm across (2PLV, TBSV, Zika), SARS-CoV-2 32 cm with its spikes, and an IgG
        // 2.6 cm: large enough to watch, and the size the Antibody action has always been played at.
        magnification = 1,
        colourEffect = MovieColourEffect.ShiftBySitesTaken,
        colour = new Color(0.18f, 0.85f, 0.25f, 1f),
    };

    /// <summary>EGFR ligands binding EGFR's pocket; EGFR is light blue while its ligand is bound.</summary>
    public static MovieDefinition LigandBinding => new()
    {
        id = k_LigandBindingId,
        name = TunnelMovie.k_LigandTitle,
        builtIn = true,
        receptor = "EGFR",
        binder = "EGFR ligand",
        pocket = true,
        // EGFR is 1.2 cm at ×1 and its ligand 3 mm: at ×20 EGFR is 25 cm across and the ligand 6 cm, easy to watch.
        magnification = 20,
        colourEffect = MovieColourEffect.SolidWhileBound,
        colour = new Color(0.55f, 0.82f, 1f, 1f),
    };

    /// <summary>
    /// The drug atorvastatin as a ball-and-stick model with one of its molecular orbitals round it (blue positive, red
    /// negative), chosen on its own menu by number and isosurface level, as in Mol*'s alpha-orbitals demo.
    /// </summary>
    public static MovieDefinition AtorvastatinOrbitals => new()
    {
        id = k_AtorvastatinOrbitalsId,
        name = "Atorvastatin orbitals",
        builtIn = true,
        receptor = "",
        binder = "",
        orbitals = "Atorvastatin",
        colour = new Color(0.35f, 0.6f, 1f, 1f),
    };

    /// <summary>
    /// Poliovirus capsid pentamers in the container, moved by its heat (or shaken), coming together into the intact
    /// 12-pentamer capsid by the magnets in their rim walls: "+" and "−" attract, like charges repel, and two pentamers
    /// that meet the right way round stay together for the hold time (the second slider), then only their magnets hold
    /// them. The first slider is the charges' size. Start puts 12 in an empty container (opened to 60 cm to find room,
    /// then closing in to 42 cm, where they come together fastest). At ×5 a pentamer is 16 cm across and the capsid 30 cm.
    /// </summary>
    public static MovieDefinition PoliovirusAssembly => new()
    {
        id = k_PoliovirusAssemblyId,
        name = "Poliovirus assembly",
        builtIn = true,
        receptor = "",
        binder = "",
        assembles = PentamerAssembly.k_Molecule,
        receptors = PentamerAssembly.k_Count,
        magnification = 5,
        siteDiameter = PentamerCharges.k_DefaultChargeSize,
        bindingTime = PentamerAssembly.k_DefaultHoldTime,
        colour = new Color(1f, 0.82f, 0.3f, 1f),
    };

    /// <summary>
    /// HK97 assembly: as Poliovirus assembly, with the 12 pentamers of the bacteriophage HK97's capsid (T = 7), each one
    /// penton and the five hexons round it (two colours), whose sides follow the hexons' zigzag. Capped, each capsomer
    /// has its own pattern of tubes, chosen at random each Start (see <see cref="CapsomerTubes"/>). At ×3 a pentamer is
    /// about 20 cm across and the capsid 36 cm (HK97 is about twice polio's size).
    /// </summary>
    public static MovieDefinition HK97Assembly => new()
    {
        id = k_HK97AssemblyId,
        name = "HK97 assembly",
        builtIn = true,
        receptor = "",
        binder = "",
        assembles = PentamerAssembly.k_HK97Molecule,
        receptors = PentamerAssembly.k_Count,
        magnification = 3,
        siteDiameter = PentamerCharges.k_DefaultChargeSize,
        bindingTime = PentamerAssembly.k_DefaultHoldTime,
        colour = new Color(0.55f, 0.85f, 0.7f, 1f),
    };

    /// <summary>
    /// Chiral separation: as Poliovirus assembly at ×3 (a pentamer about 9.5 cm across, the capsid 18 cm), with two
    /// kinds of pentamer told apart by colour, sage green and plum (plain or capped), the plum ones with their magnets
    /// reversed (each + where the green ones have a −): two of a kind hold together, one meeting the other kind is
    /// pushed away, so as they assemble the two kinds sort themselves into capsids of one colour each. Start puts 15 of
    /// each in an empty container (30, in a box as big as for 24) and shakes it; carrying or shaking the container by hand shakes them too.
    /// </summary>
    public static MovieDefinition ChiralSeparation => new()
    {
        id = k_ChiralSeparationId,
        name = "Chiral separation",
        builtIn = true,
        receptor = "",
        binder = "",
        assembles = PentamerAssembly.k_ChiralMolecule,
        receptors = 2 * PentamerAssembly.k_ChiralEach,
        magnification = 3,
        siteDiameter = PentamerCharges.k_DefaultChargeSize,
        bindingTime = PentamerAssembly.k_DefaultHoldTime,
        colour = new Color(0.62f, 0.5f, 0.66f, 1f),
    };

    /// <summary>
    /// Click reaction: K. Barry Sharpless's click chemistry (Nobel Prize in Chemistry 2022, with Morten Meldal and Carolyn
    /// Bertozzi). Ball-and-stick benzyl azides and phenylacetylenes move about in the container; with copper(I) on (the
    /// movie menu's check row), an alkyne picks up a pair of copper atoms and an azide that meets it snaps into the
    /// 1,4-triazole, the ring lighting up green, with a click; with copper off they hardly ever join at room temperature,
    /// and heated (the container's heat) slowly give a mix of the 1,4 and 1,5 triazoles. Made to be watched (a hand can
    /// still take a molecule and move it). See <see cref="TunnelClick"/>.
    /// </summary>
    public static MovieDefinition ClickReaction => new()
    {
        id = k_ClickReactionId,
        name = "Click reaction",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelClick.k_Reaction,
        receptors = TunnelClick.k_Pairs,
        binders = TunnelClick.k_Pairs,
        colour = new Color(0.35f, 0.82f, 0.6f, 1f),
    };

    /// <summary>
    /// Click DNA labelling: the click reaction at work in biology. Stiff pieces of DNA two turns long, half of them
    /// carrying an alkyne (EdU, as cells build it into new DNA), among dye azides and copper(I) pairs; a dye azide that
    /// meets an alkyne holding copper clicks onto that DNA and lights up, so the labelled DNA stands out from the
    /// unlabelled. Start puts in 10 pieces of DNA and 8 dye azides (the Click menu sets how many). See <see cref="TunnelClick"/>.
    /// </summary>
    public static MovieDefinition ClickDnaLabelling => new()
    {
        id = k_ClickDnaLabellingId,
        name = "Click DNA labelling",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelClick.k_DnaReaction,
        receptors = TunnelClick.k_DnaPieces,
        binders = TunnelClick.k_Dyes,
        colour = new Color(0.5f, 1f, 0.45f, 1f),
    };

    /// <summary>
    /// Piezo channel: Ardem Patapoutian's touch sensor (Nobel Prize in Physiology or Medicine 2021). One mouse Piezo1 in a
    /// patch of membrane; stretching the membrane (the Tension slider, or pushing the glass probe into it) flattens the
    /// channel from its curved to its flattened structure (PDB 7WLT, 7WLU), its pore opens, sodium and calcium ions come
    /// in, and enough of them make a nerve signal. The check row is "Piezo1 present" (off: the gene silenced). Start
    /// puts 24 ions above the membrane (the Piezo menu sets how many). See <see cref="TunnelPiezo"/>.
    /// </summary>
    public static MovieDefinition PiezoChannel => new()
    {
        id = k_PiezoChannelId,
        name = "Piezo channel",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelPiezo.k_Reaction,
        receptors = 1,
        binders = TunnelPiezo.k_DefaultIons,
        colour = new Color(0.36f, 0.66f, 1f, 1f),
    };

    /// <summary>
    /// Tafamidis and transthyretin: how the drug from Jeffery W. Kelly's lab at Scripps Research prevents transthyretin
    /// amyloidosis. Transthyretin, four copies of a protein, now and then falls apart, and its copies lose their shape and
    /// join an amyloid fibril; tafamidis goes into its two thyroxine sites and holds the four together (PDB 2QGB, 3TCT,
    /// 9PX6). The check row is "Tafamidis" (off at first: the disease). Start puts in 6 transthyretins (the
    /// Transthyretin menu sets how many). See <see cref="TunnelTransthyretin"/>.
    /// </summary>
    public static MovieDefinition TafamidisTransthyretin => new()
    {
        id = k_TafamidisTransthyretinId,
        name = "Tafamidis and transthyretin",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelTransthyretin.k_Reaction,
        receptors = TunnelTransthyretin.k_DefaultTetramers,
        binders = TunnelTransthyretin.k_DefaultDrugs,
        colour = new Color(0.75f, 0.96f, 0.24f, 1f),
    };

    /// <summary>
    /// Ribosome assembly: the order in which the small (30S) subunit of the bacterial ribosome puts itself together, as
    /// James R. Williamson's lab at Scripps Research measured it. The 16S rRNA folds and the proteins S2 to S21 bind one
    /// a step, coloured by their class in the assembly map (primary, secondary, tertiary) and named (PDB 7K00). The
    /// Ribosome menu's Step slider goes through the steps; Start goes through them by itself. The check row shows the
    /// proteins' names. See <see cref="TunnelRibosome"/>.
    /// </summary>
    public static MovieDefinition RibosomeAssembly => new()
    {
        id = k_RibosomeAssemblyId,
        name = "Ribosome assembly",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelRibosome.k_Reaction,
        receptors = 1,
        binders = TunnelRibosome.steps,
        colour = new Color(0.89f, 0.28f, 0.23f, 1f),
    };

    /// <summary>
    /// Spike: locked or sprung. Why the COVID-19 vaccines hold the SARS-CoV-2 spike in its first (prefusion) shape: native
    /// spikes stand on a patch of the virus's envelope, their RBDs swinging up and down, and now and then one springs, S1
    /// drifting away and S2 refolding into a long rod (PDB 6XKL, 6XRA). The Spike menu's Prolines slider gives fresh
    /// spikes with 2P (K986P, V987P) or HexaPro (four more), which hardly spring; the check row lets in antibodies that
    /// grip an up RBD, and only on prefusion spikes. Andrew Ward's lab at Scripps Research solved the cryo-EM structures
    /// of the coronavirus spikes that 2P was designed and tested on (with the McLellan and Graham labs). See
    /// <see cref="TunnelSpike"/>.
    /// </summary>
    public static MovieDefinition SpikeLockedOrSprung => new()
    {
        id = k_SpikeLockedOrSprungId,
        name = "Spike: locked or sprung",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelSpike.k_Reaction,
        receptors = TunnelSpike.k_DefaultSpikes,
        binders = TunnelSpike.k_DefaultAntibodies,
        colour = new Color(0.95f, 0.25f, 0.85f, 1f),
    };

    /// <summary>
    /// Spike: the spring, close up. What makes the SARS-CoV-2 spike spring, and how two prolines stop it: the three S2
    /// chains from residue 912 to 1146 as tubes through their Cα (HR1 orange, the hinge at 986-987, the central helix
    /// blue). Start: an antibody binds S1's RBD, then HR1 swings up at the hinge, pushing S1 and the antibody off, and
    /// joins the central helix in one long helix (PDB 6XKL to 6XRA). With 2P or HexaPro on the Spring menu, the prolines
    /// glow at the hinge, which can't straighten: HR1 strains and falls back, and S1 and the antibody stay on. The check
    /// row shows the parts' names. See <see cref="TunnelSpring"/>.
    /// </summary>
    public static MovieDefinition SpikeSpring => new()
    {
        id = k_SpikeSpringId,
        name = "Spike: the spring, close up",
        builtIn = true,
        receptor = "",
        binder = "",
        reaction = TunnelSpring.k_Reaction,
        receptors = 1,
        binders = 0,
        colour = new Color(0.94f, 0.61f, 0.17f, 1f),
    };

    /// <summary>The thirteen built-in movies, in the order the menu lists them.</summary>
    public static List<MovieDefinition> BuiltIn => new() { AntibodyAction, LigandBinding, AtorvastatinOrbitals, PoliovirusAssembly, HK97Assembly, ChiralSeparation, ClickReaction, ClickDnaLabelling, PiezoChannel, TafamidisTransthyretin, RibosomeAssembly, SpikeLockedOrSprung, SpikeSpring };

    /// <summary>Whether this id is a built-in movie's (they can't be deleted).</summary>
    public static bool IsBuiltInId(string id) => id == k_AntibodyActionId || id == k_LigandBindingId || id == k_AtorvastatinOrbitalsId || id == k_PoliovirusAssemblyId
        || id == k_HK97AssemblyId || id == k_ChiralSeparationId || id == k_ClickReactionId || id == k_ClickDnaLabellingId || id == k_PiezoChannelId || id == k_TafamidisTransthyretinId || id == k_RibosomeAssemblyId || id == k_SpikeLockedOrSprungId || id == k_SpikeSpringId;

    /// <summary>Whether a molecule with binding sites takes part in this movie as its receptor.</summary>
    public bool Includes(CapsidSites capsid)
    {
        if (capsid == null || showsOrbitals || selfAssembly || clicks || piezo || transthyretin || ribosome || spike || spring || capsid.pocket != pocket || !Same(capsid.binds, binder))
            return false;
        return string.IsNullOrEmpty(receptor) || Same(CapsidSites.MoleculeName(capsid.gameObject), receptor);
    }

    /// <summary>Whether a molecule is this movie's binder (by its name in the Molecules list).</summary>
    public bool IsBinder(GameObject molecule) => molecule != null && !showsOrbitals && !selfAssembly && !clicks && !piezo && !transthyretin && !ribosome && !spike && !spring && Same(CapsidSites.MoleculeName(molecule), binder);

    static bool Same(string a, string b) => string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);

    /// <summary>"virus"/"viruses", or the receptor's name, for the movie's messages.</summary>
    public string ReceptorWord(int count) => string.IsNullOrEmpty(receptor)
        ? (count == 1 ? "virus" : "viruses")
        : receptor;

    /// <summary>"antibody"/"antibodies", "ligand"/"ligands", or the binder's name, for the movie's messages.</summary>
    public string BinderWord(int count)
    {
        if (Same(binder, "IGG"))
            return count == 1 ? "antibody" : "antibodies";
        if ((binder ?? "").EndsWith("ligand", StringComparison.OrdinalIgnoreCase))
            return count == 1 ? "ligand" : "ligands";
        return count == 1 ? binder : binder + "s";
    }

    public MovieDefinition Clone() => (MovieDefinition)MemberwiseClone();

    /// <summary>
    /// The magnification its molecules are made at: its own, on the Molecules list's stops, or (a movie saved before it
    /// had one) the Molecules list's value now.
    /// </summary>
    public int sizeToUse => magnification > 0
        ? TunnelMoleculeMenu.MagnificationAt(TunnelMoleculeMenu.StepOf(magnification))
        : Mathf.Max(1, TunnelMoleculeMenu.currentMagnification);

    /// <summary>"×20", or "" for a movie with no magnification of its own.</summary>
    public string sizeLabel => magnification > 0 ? $"×{sizeToUse}" : "";

    public MovieEntry ToEntry() => new()
    {
        id = Fixed64(id),
        name = Fixed64(name),
        receptor = Fixed32(receptor),
        binder = Fixed32(binder),
        builtIn = builtIn,
        pocket = pocket,
        receptors = (byte)Mathf.Clamp(receptors, 0, 255),
        magnification = (byte)Mathf.Clamp(magnification, 0, 255),
        binders = (byte)Mathf.Clamp(binders, 0, 255),
        captureRadius = captureRadius,
        siteDiameter = siteDiameter,
        bindingTime = bindingTime,
        colourEffect = (byte)colourEffect,
        colour = colour,
        hasStart = hasStart,
        viscosity = viscosity,
        temperature = temperature,
        motion = (byte)(Enum.TryParse(motion, out TunnelContainer.Motion m) ? m : TunnelContainer.Motion.Random),
        orbitals = Fixed32(orbitals),
        assembles = Fixed32(assembles),
        reaction = Fixed32(reaction),
    };

    static FixedString64Bytes Fixed64(string text)
    {
        text ??= "";
        // At most 61 bytes of UTF-8 fit: cut by characters until it does.
        while (System.Text.Encoding.UTF8.GetByteCount(text) > 61)
            text = text.Substring(0, text.Length - 1);
        return new FixedString64Bytes(text);
    }

    static FixedString32Bytes Fixed32(string text)
    {
        text ??= "";
        while (System.Text.Encoding.UTF8.GetByteCount(text) > 29)
            text = text.Substring(0, text.Length - 1);
        return new FixedString32Bytes(text);
    }
}

/// <summary>A <see cref="MovieDefinition"/> as it is shared over the network.</summary>
public struct MovieEntry : INetworkSerializable, IEquatable<MovieEntry>
{
    public FixedString64Bytes id;
    public FixedString64Bytes name;
    public FixedString32Bytes receptor;
    public FixedString32Bytes binder;
    public bool builtIn;
    public bool pocket;
    public byte receptors;
    public byte binders;
    public byte magnification;
    public float captureRadius;
    public float siteDiameter;
    public float bindingTime;
    public byte colourEffect;
    public Color colour;
    public bool hasStart;
    public float viscosity;
    public float temperature;
    public byte motion;
    public FixedString32Bytes orbitals;
    public FixedString32Bytes assembles;
    public FixedString32Bytes reaction;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref id);
        serializer.SerializeValue(ref name);
        serializer.SerializeValue(ref receptor);
        serializer.SerializeValue(ref binder);
        serializer.SerializeValue(ref builtIn);
        serializer.SerializeValue(ref pocket);
        serializer.SerializeValue(ref receptors);
        serializer.SerializeValue(ref binders);
        serializer.SerializeValue(ref magnification);
        serializer.SerializeValue(ref captureRadius);
        serializer.SerializeValue(ref siteDiameter);
        serializer.SerializeValue(ref bindingTime);
        serializer.SerializeValue(ref colourEffect);
        serializer.SerializeValue(ref colour);
        serializer.SerializeValue(ref hasStart);
        serializer.SerializeValue(ref viscosity);
        serializer.SerializeValue(ref temperature);
        serializer.SerializeValue(ref motion);
        serializer.SerializeValue(ref orbitals);
        serializer.SerializeValue(ref assembles);
        serializer.SerializeValue(ref reaction);
    }

    public bool Equals(MovieEntry other) =>
        id.Equals(other.id) && name.Equals(other.name) && receptor.Equals(other.receptor) && binder.Equals(other.binder)
        && builtIn == other.builtIn && pocket == other.pocket && receptors == other.receptors && binders == other.binders && magnification == other.magnification
        && captureRadius == other.captureRadius && siteDiameter == other.siteDiameter && bindingTime == other.bindingTime
        && colourEffect == other.colourEffect && colour == other.colour && hasStart == other.hasStart
        && viscosity == other.viscosity && temperature == other.temperature && motion == other.motion && orbitals.Equals(other.orbitals) && assembles.Equals(other.assembles) && reaction.Equals(other.reaction);

    public override bool Equals(object obj) => obj is MovieEntry other && Equals(other);

    public override int GetHashCode() => id.GetHashCode();

    public MovieDefinition ToDefinition() => new()
    {
        id = id.ToString(),
        name = name.ToString(),
        receptor = receptor.ToString(),
        binder = binder.ToString(),
        builtIn = builtIn,
        pocket = pocket,
        receptors = receptors,
        binders = binders,
        magnification = magnification,
        captureRadius = captureRadius,
        siteDiameter = siteDiameter,
        bindingTime = bindingTime,
        colourEffect = (MovieColourEffect)colourEffect,
        colour = colour,
        hasStart = hasStart,
        viscosity = viscosity,
        temperature = temperature,
        motion = ((TunnelContainer.Motion)motion).ToString(),
        orbitals = orbitals.ToString(),
        assembles = assembles.ToString(),
        reaction = reaction.ToString(),
    };
}

/// <summary>
/// The 3D movies people have made with the New movie menu, kept on this headset (on the host in a session): one small
/// file per movie in the app's own storage (3D Movies/Movie definitions/&lt;id&gt;.json under
/// Application.persistentDataPath), so they are there again after the app restarts. Only the host reads and writes
/// them; the other players see the host's list through each container's movie (see <see cref="TunnelMovie.movies"/>).
/// The built-in movies are not stored here and can't be deleted.
/// </summary>
public static class MovieLibrary
{
    /// <summary>Longest name a movie can have (it is shared over the network and shown on one menu row).</summary>
    public const int k_MaxNameLength = 40;

    /// <summary>Fires on this headset after a movie is added or deleted here.</summary>
    public static event Action changed;

    /// <summary>The folder (changed only by the Editor test, which works in a folder of its own).</summary>
    public static string folder { get; set; } = null;

    static string Folder => folder ?? Path.Combine(TunnelMovie.folder, "Movie definitions");

    static string PathOf(string id) => Path.Combine(Folder, id + ".json");

    static List<MovieDefinition> s_Cache;

    /// <summary>The movies made here, A to Z by name.</summary>
    public static List<MovieDefinition> All()
    {
        if (s_Cache != null)
            return s_Cache.Select(m => m.Clone()).ToList();
        var result = new List<MovieDefinition>();
        try
        {
            if (Directory.Exists(Folder))
                foreach (string file in Directory.GetFiles(Folder, "*.json"))
                {
                    try
                    {
                        var movie = JsonUtility.FromJson<MovieDefinition>(File.ReadAllText(file));
                        if (movie != null && !string.IsNullOrEmpty(movie.id) && !movie.builtIn)
                            result.Add(movie);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[Movie] couldn't read the movie {file}: {e.Message}");
                    }
                }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Movie] can't list the movies in {Folder}: {e.Message}");
        }
        s_Cache = result.OrderBy(m => m.name, StringComparer.OrdinalIgnoreCase).ToList();
        return s_Cache.Select(m => m.Clone()).ToList();
    }

    /// <summary>A movie made here, or null.</summary>
    public static MovieDefinition Find(string id) => All().FirstOrDefault(m => m.id == id);

    /// <summary>A movie's name cleaned up (no line breaks or characters a file can't hold, at most 40 characters).</summary>
    public static string CleanName(string name)
    {
        name = TunnelMovie.CleanName(name);
        return name.Length > k_MaxNameLength ? name.Substring(0, k_MaxNameLength).Trim() : name;
    }

    /// <summary>A name no other movie (built in or made here) has: the name itself, or with " 2", " 3"... added.</summary>
    public static string UniqueName(string name)
    {
        name = CleanName(name);
        if (name.Length == 0)
            name = "New movie";
        var taken = new HashSet<string>(MovieDefinition.BuiltIn.Concat(All()).Select(m => m.name), StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name))
            return name;
        for (int i = 2; ; i++)
        {
            string candidate = $"{name} {i}";
            if (candidate.Length > k_MaxNameLength)
                candidate = $"{name.Substring(0, k_MaxNameLength - 1 - i.ToString().Length).Trim()} {i}";
            if (!taken.Contains(candidate))
                return candidate;
        }
    }

    /// <summary>
    /// Stores a new movie: gives it an id of its own and a name no other movie has, and writes it. Returns the stored
    /// movie, or null if it couldn't be written.
    /// </summary>
    public static MovieDefinition Add(MovieDefinition movie)
    {
        if (movie == null)
            return null;
        movie = movie.Clone();
        movie.builtIn = false;
        movie.id = "user-" + Guid.NewGuid().ToString("N").Substring(0, 12);
        movie.name = UniqueName(movie.name);
        movie.hasStart = true;
        movie.created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        movie.createdWith = Application.version;
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PathOf(movie.id), JsonUtility.ToJson(movie, true));
            Debug.Log($"[Movie] stored the movie \"{movie.name}\" ({movie.receptors} {movie.receptor}, {movie.binders} {movie.binder}) in {Folder}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Movie] couldn't store the movie \"{movie.name}\": {e.Message}");
            return null;
        }
        s_Cache = null;
        changed?.Invoke();
        return movie;
    }

    /// <summary>Removes a movie made here (never a built-in one). True if there was one.</summary>
    public static bool Delete(string id)
    {
        if (string.IsNullOrEmpty(id) || MovieDefinition.IsBuiltInId(id))
            return false;
        var movie = Find(id);
        string path = PathOf(id);
        if (!File.Exists(path))
            return false;
        try
        {
            File.Delete(path);
            Debug.Log($"[Movie] deleted the movie \"{movie?.name ?? id}\"");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Movie] couldn't delete the movie \"{movie?.name ?? id}\": {e.Message}");
            return false;
        }
        s_Cache = null;
        changed?.Invoke();
        return true;
    }

    /// <summary>Forgets what it read, so the next look reads the folder again (after the folder is changed).</summary>
    public static void Reload() => s_Cache = null;
}
