using Game_Catalog.Models;
using System.Collections.Generic;

namespace Game_Catalog.Services
{
    /// <summary>
    /// A game found by the IGDB search, with what is needed to tell similar results apart.
    /// TypeLabel names the kind of entry (DLC, remaster, update…); it is null for a main game.
    /// </summary>
    public sealed record IgdbSearchResult(long Id, string Name, int? Year, string? CoverImageId, string? Developer,
        string Platforms, string? TypeLabel);

    /// <summary>
    /// Metadata of one IGDB game that the editor can take.
    /// Genres and tags are already our Ukrainian names; platforms keep the IGDB names.
    /// </summary>
    public sealed record IgdbGameData(long Id, string Name, int? Year, string? Summary, string? Url,
        IReadOnlyList<string> Genres, IReadOnlyList<string> Platforms, IReadOnlyList<string> Tags,
        IReadOnlyList<IgdbDeveloper> Developers,
        string? CoverImageId, IReadOnlyList<string> BackgroundImageIds);

    /// <summary> The IGDB game of a Steam app with what the import list shows: release year, cover and developer. </summary>
    public sealed record IgdbSteamMatch(long IgdbId, int? Year, string? CoverImageId, string? Developer);

    /// <summary> A developer of the game in IGDB, with what the studio editor can be filled with. Country is our name for it. </summary>
    public sealed record IgdbDeveloper(string Name, int? FoundationYear, string? Country, string? Website);

    /// <summary> An item of a dictionary (genre, platform, tag): an existing one with its id, or a new one to create (Id is null). </summary>
    public sealed record MetadataItem(int? Id, string Name);

    /// <summary>
    /// Values of the editor form to compare with, and the IGDB game the metadata was taken from before, if any.
    /// The lists are null for a DLC, which has no genres, platforms and tags; it has no background either.
    /// Image paths are as the form keeps them: stored in the media folder or picked and not imported yet.
    /// ParentIgdbId is the IGDB game of the main game when a DLC is edited and the main game has one.
    /// </summary>
    public sealed record IgdbMetadataRequest(string Title, int? Year, string Description, string? IgdbId,
        IReadOnlyList<MetadataItem>? Genres, IReadOnlyList<MetadataItem>? Platforms, IReadOnlyList<MetadataItem>? Tags,
        Studio? Studio, string CoverPath, string BackgroundPath, bool HasBackground, string? ParentIgdbId);

    /// <summary>
    /// What to apply to the form; a null value leaves the field as it is.
    /// A list is the whole new selection of the field, new items included.
    /// Images are temporary files already downloaded; they reach the media folder when the game is saved.
    /// </summary>
    public sealed record IgdbMetadataResult(ExternalLink Link, string? Title, int? Year, string? Description,
        IReadOnlyList<MetadataItem>? Genres, IReadOnlyList<MetadataItem>? Platforms, IReadOnlyList<MetadataItem>? Tags,
        int? StudioId, string? CoverPath, string? BackgroundPath);
}
