using Game_Catalog.Models;

namespace Game_Catalog.Services
{
    /// <summary> A game found by the IGDB search, with what is needed to tell similar results apart. </summary>
    public sealed record IgdbSearchResult(long Id, string Name, int? Year, string? CoverImageId, string? Developer, string Platforms);

    /// <summary> Metadata of one IGDB game that the editor can take. </summary>
    public sealed record IgdbGameData(long Id, string Name, int? Year, string? Summary, string? Url);

    /// <summary> Values of the editor form to compare with, and the IGDB game the metadata was taken from before, if any. </summary>
    public sealed record IgdbMetadataRequest(string Title, int? Year, string Description, string? IgdbId);

    /// <summary> What to apply to the form; a null value leaves the field as it is. </summary>
    public sealed record IgdbMetadataResult(ExternalLink Link, string? Title, int? Year, string? Description);
}
