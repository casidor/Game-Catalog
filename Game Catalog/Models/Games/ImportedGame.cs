using System.Collections.Generic;

namespace Game_Catalog.Models
{
    /// <summary>
    /// A new game from the Steam library with its metadata from IGDB, written in one transaction.
    /// Genres, tags, platforms and the studio are given by name: missing ones are created.
    /// </summary>
    public sealed class ImportedGame
    {
        public string Title { get; init; } = string.Empty;
        public string? Description { get; init; }
        public int? ReleaseYear { get; init; }
        public GameStatus Status { get; init; }
        public ImportedStudio Studio { get; init; } = new(string.Empty, null, null, null);
        public IReadOnlyList<string> Genres { get; init; } = new List<string>();
        public IReadOnlyList<string> Tags { get; init; } = new List<string>();
        public IReadOnlyList<string> Platforms { get; init; } = new List<string>();

        /// <summary> Id of the game in Steam, its store page and the time played there. </summary>
        public string SteamAppId { get; init; } = string.Empty;
        public string SteamPageUrl { get; init; } = string.Empty;
        public int SteamPlaytimeMinutes { get; init; }

        /// <summary> Id of the game in IGDB and its page there. </summary>
        public string IgdbId { get; init; } = string.Empty;
        public string? IgdbPageUrl { get; init; }
    }

    /// <summary> The developer of an imported game; used only when no studio with this name exists. </summary>
    public sealed record ImportedStudio(string Name, int? FoundationYear, string? Country, string? Website);

    /// <summary> A main game of the catalog with its Steam and IGDB ids, to match the Steam library against. </summary>
    public sealed class GameLinkRef
    {
        public int GameId { get; set; }
        public string GameTitle { get; set; } = string.Empty;
        public string? SteamAppId { get; set; }
        public string? IgdbId { get; set; }
    }
}
