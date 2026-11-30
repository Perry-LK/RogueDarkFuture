using Godot;
using FutureDark.Rules;

namespace FutureDark.Presentation;

/// <summary>What the street down the middle of the board is made of. Also picks the surface detail of the blocks either side.</summary>
public enum StreetStyle { Dirt, Water, Paving, Lane, Rails, Cable, Boulevard, Inlay, Tarmac, Conveyor, Carpet }
public enum StructureStyle { Shack, Pipes, Tenement, Containers, Carriage, Mast, Booth, Pillar, Bunker, Press, Pylon }
public enum CoverStyle { Scrap, Sandbags, Crates, Barrier }
public enum Skyline { Slum, Tunnel, Blocks, Trusses, Canopy, Masts, Civic, Glass, Fence, Stacks, Citadel }
public enum Weather { Motes, Rain, Drips, Embers, Ash }

/// <summary>
/// How a zone type looks: its ground, its one accent light, what stands on a blocked tile, what is on the horizon and
/// what is in the air. The rules decide what a zone is; this decides only how the board is dressed.
/// The accents are muted on purpose, so cyan and amber still belong to combinations.
/// </summary>
public sealed record ZoneTheme(string GroundHex, string StreetHex, string AccentHex, string SkyHex, StreetStyle Street,
    StructureStyle Structure, CoverStyle Cover, Skyline Skyline, Weather Weather, bool Lamps, string Hazard)
{
    public Color Ground { get; } = new(GroundHex);
    public Color StreetColour { get; } = new(StreetHex);
    public Color Accent { get; } = new(AccentHex);
    public Color Sky { get; } = new(SkyHex);

    private static readonly Dictionary<ZoneId, ZoneTheme> Themes = new()
    {
        [ZoneId.Shanty] = new("#35312b", "#29251f", "#d98f4e", "#0f0d0c", StreetStyle.Dirt, StructureStyle.Shack, CoverStyle.Scrap, Skyline.Slum, Weather.Rain, true, "Burning oil"),
        [ZoneId.Sewers] = new("#27342f", "#17403d", "#7fd08a", "#070b0a", StreetStyle.Water, StructureStyle.Pipes, CoverStyle.Scrap, Skyline.Tunnel, Weather.Drips, false, "Toxic runoff"),
        [ZoneId.Tenements] = new("#34353c", "#24252a", "#e2c27a", "#0b0c12", StreetStyle.Paving, StructureStyle.Tenement, CoverStyle.Sandbags, Skyline.Blocks, Weather.Rain, true, "Exposed wiring"),
        [ZoneId.Warehouse] = new("#39362d", "#2b2922", "#d8b53c", "#0d0c0a", StreetStyle.Lane, StructureStyle.Containers, CoverStyle.Crates, Skyline.Trusses, Weather.Motes, false, "Leaking drums"),
        [ZoneId.Transit] = new("#2d343c", "#1d2125", "#d2594a", "#0a0d11", StreetStyle.Rails, StructureStyle.Carriage, CoverStyle.Barrier, Skyline.Canopy, Weather.Motes, true, "Live rail"),
        [ZoneId.Relay] = new("#28333d", "#1d252d", "#6fa8dc", "#080c12", StreetStyle.Cable, StructureStyle.Mast, CoverStyle.Crates, Skyline.Masts, Weather.Ash, false, "Arcing cable"),
        [ZoneId.Checkpoint] = new("#3b3c3f", "#2a2b2d", "#c9d2d8", "#0d0e10", StreetStyle.Boulevard, StructureStyle.Booth, CoverStyle.Barrier, Skyline.Civic, Weather.Rain, true, "Tear gas"),
        [ZoneId.Arcology] = new("#2c3b3d", "#213033", "#63c7bd", "#070d0f", StreetStyle.Inlay, StructureStyle.Pillar, CoverStyle.Barrier, Skyline.Glass, Weather.Motes, false, "Security grid"),
        [ZoneId.Garrison] = new("#34382d", "#262921", "#b9c26a", "#0b0d09", StreetStyle.Tarmac, StructureStyle.Bunker, CoverStyle.Sandbags, Skyline.Fence, Weather.Ash, true, "Minefield"),
        [ZoneId.Foundry] = new("#3b302b", "#2a201c", "#f08a3c", "#110a08", StreetStyle.Conveyor, StructureStyle.Press, CoverStyle.Crates, Skyline.Stacks, Weather.Embers, false, "Slag"),
        [ZoneId.Command] = new("#2f2b31", "#3b1f25", "#d24b55", "#0c090d", StreetStyle.Carpet, StructureStyle.Pylon, CoverStyle.Barrier, Skyline.Citadel, Weather.Ash, true, "Defence grid")
    };

    public static ZoneTheme Of(ZoneId id) => Themes[id];
}
