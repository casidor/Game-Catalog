using Game_Catalog.Data;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using Game_Catalog.Validation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary> What the import will do with a game of the Steam library. </summary>
    public enum SteamImportKind
    {
        /// <summary> A new game is created with the metadata from IGDB. </summary>
        New,

        /// <summary> A game of the catalog is linked to Steam; its data stays as it is. </summary>
        LinkExisting,

        /// <summary> The game is already linked to this Steam app: nothing to do. </summary>
        AlreadyLinked,

        /// <summary> IGDB does not know the game, so it can only be added by hand. </summary>
        NotInIgdb
    }

    /// <summary>
    /// A game of the Steam library and what the import will do with it.
    /// ExistingGameId and ExistingTitle name the game of the catalog for LinkExisting and AlreadyLinked.
    /// Status is the status a new game gets.
    /// </summary>
    public sealed record SteamImportCandidate(SteamOwnedGame Game, SteamImportKind Kind, IgdbSteamMatch? Match,
        int? ExistingGameId, string? ExistingTitle, GameStatus Status);

    /// <summary>
    /// Totals of a finished import and the reason for each skipped game.
    /// NotDone counts the games left when the import was stopped; FoldersSet counts the games that got
    /// their install folder from the Steam client on this computer.
    /// </summary>
    public sealed record SteamImportSummary(int Imported, int Linked, int NotDone, IReadOnlyList<string> Skipped,
        IReadOnlyList<string> WithoutImages, int FoldersSet, bool SteamClientFound);

    /// <summary>
    /// Import of the Steam library: matches its games with the catalog and IGDB,
    /// then creates the new games with their IGDB metadata or links the existing ones.
    /// </summary>
    public static class SteamImportService
    {
        private const int TitleMaxLength = 200;
        private const int DescriptionMaxLength = 1000;

        /// <summary>
        /// Lists the games of the Steam library with what the import will do with each.
        /// Throws SteamException, IgdbException or DatabaseException when the data cannot be read.
        /// </summary>
        public static async Task<IReadOnlyList<SteamImportCandidate>> PrepareAsync()
        {
            var owned = await SteamService.GetOwnedGamesAsync();
            var matches = await IgdbService.FindBySteamAppIdsAsync(owned.Select(g => g.AppId).ToList());
            var library = SteamRepository.GetMainGameLinks();

            // Steam and IGDB ids are unique in the catalog; titles are not, so the first game is taken
            var bySteam = library.Where(g => g.SteamAppId != null).ToDictionary(g => g.SteamAppId!);
            var unlinked = library.Where(g => g.SteamAppId == null).ToList();
            var byIgdb = unlinked.Where(g => g.IgdbId != null).ToDictionary(g => g.IgdbId!);
            var byTitle = unlinked
                .GroupBy(g => g.GameTitle, StringComparer.CurrentCultureIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.CurrentCultureIgnoreCase);

            // A game of the catalog can be linked to one Steam app only
            var claimed = new HashSet<int>();
            var candidates = new List<SteamImportCandidate>();

            foreach (var game in owned)
            {
                var appId = game.AppId.ToString();
                matches.TryGetValue(game.AppId, out var match);

                if (bySteam.TryGetValue(appId, out var linked))
                {
                    candidates.Add(new(game, SteamImportKind.AlreadyLinked, match, linked.GameId, linked.GameTitle,
                        GameStatus.Planned));
                    continue;
                }

                var existing = match != null && byIgdb.TryGetValue(match.IgdbId.ToString(), out var byId) ? byId
                    : byTitle.TryGetValue(game.Name, out var byName) ? byName
                    : null;

                if (existing != null && claimed.Add(existing.GameId))
                    candidates.Add(new(game, SteamImportKind.LinkExisting, match, existing.GameId, existing.GameTitle,
                        GameStatus.Planned));
                else if (match == null)
                    candidates.Add(new(game, SteamImportKind.NotInIgdb, null, null, null, InitialStatus(game, null)));
                else
                    candidates.Add(new(game, SteamImportKind.New, match, null, null, InitialStatus(game, match.Year)));
            }
            return candidates;
        }

        /// <summary>
        /// Imports the chosen games one by one, each in its own transaction, so a failed game does not undo the others.
        /// Reports the number of games done after each one. When cancelled, finishes the current game and stops.
        /// </summary>
        public static async Task<SteamImportSummary> ImportAsync(IReadOnlyList<SteamImportCandidate> chosen,
            IProgress<int>? progress = null, CancellationToken ct = default)
        {
            var imported = 0;
            var linked = 0;
            var skipped = new List<string>();
            var withoutImages = new List<string>();

            // Two Steam apps may lead to one IGDB game (a playtest, a test server); only the first one is imported
            var usedIgdbIds = new Dictionary<long, string>();
            var platform = CurrentPlatformName();
            var done = 0;

            // Games installed by the local Steam get their folder; a game without a folder keeps none
            var local = await Task.Run(LocalSteam.Read);
            var foldersSet = 0;

            foreach (var candidate in chosen)
            {
                if (ct.IsCancellationRequested) break;
                var name = candidate.Game.Name;

                try
                {
                    switch (candidate.Kind)
                    {
                        case SteamImportKind.LinkExisting:
                            SteamRepository.LinkGame(candidate.ExistingGameId!.Value, candidate.Game.AppId.ToString(),
                                SteamService.StorePageUrl(candidate.Game.AppId), candidate.Game.PlaytimeMinutes);
                            if (LocalSteam.FillInstallFolder(local, candidate.ExistingGameId.Value, candidate.Game.AppId) != null)
                                foldersSet++;
                            linked++;
                            break;

                        case SteamImportKind.New when usedIgdbIds.TryGetValue(candidate.Match!.IgdbId, out var first):
                            skipped.Add($"«{name}»: це та сама гра в IGDB, що й «{first}».");
                            break;

                        case SteamImportKind.New:
                            usedIgdbIds[candidate.Match!.IgdbId] = name;
                            var (gameId, imagesSaved) = await ImportNewAsync(candidate, platform);
                            if (!imagesSaved)
                                withoutImages.Add(name);
                            if (LocalSteam.FillInstallFolder(local, gameId, candidate.Game.AppId) != null)
                                foldersSet++;
                            imported++;
                            break;
                    }
                }
                catch (Exception ex) when (ex is IgdbException or DatabaseException)
                {
                    skipped.Add($"«{name}»: {ex.Message}");
                }

                progress?.Report(++done);
            }
            return new SteamImportSummary(imported, linked, chosen.Count - done, skipped, withoutImages,
                foldersSet, local.ClientFound);
        }

        /// <summary>
        /// The status a new game starts with: planned when it is not out yet or was never played,
        /// playing when it was played in the last two weeks, on hold otherwise. The player changes it later.
        /// </summary>
        private static GameStatus InitialStatus(SteamOwnedGame game, int? releaseYear) =>
            releaseYear > DateTime.Today.Year || game.PlaytimeMinutes == 0 ? GameStatus.Planned
            : game.PlayedRecently ? GameStatus.Playing
            : GameStatus.OnHold;

        /// <summary> Steam games run on this computer, so its system is the platform, named as in IGDB. </summary>
        public static string CurrentPlatformName() =>
            OperatingSystem.IsWindows() ? "PC (Microsoft Windows)" : "Linux";

        /// <summary>
        /// Loads the IGDB metadata, writes the game and then its images.
        /// Returns the id of the new game and false when the game was saved but some of its images were not.
        /// </summary>
        private static async Task<(int GameId, bool ImagesSaved)> ImportNewAsync(SteamImportCandidate candidate, string platform)
        {
            var steam = candidate.Game;
            var data = await IgdbService.GetGameAsync(candidate.Match!.IgdbId);

            // In the editor the player picks one of several developers; here the first one is taken
            var developer = data.Developers.FirstOrDefault()
                ?? throw new IgdbException("в IGDB не вказано розробника, додайте гру вручну.");

            var year = data.Year ?? candidate.Match.Year;
            var description = TextRules.Shorten(TextRules.NormalizeFree(data.Summary), DescriptionMaxLength);

            var gameId = SteamRepository.ImportGame(new ImportedGame
            {
                Title = TextRules.Shorten(TextRules.NormalizeName(steam.Name), TitleMaxLength),
                Description = description,
                ReleaseYear = year,
                Status = InitialStatus(steam, year),
                Studio = new ImportedStudio(developer.Name, developer.FoundationYear, developer.Country, developer.Website),
                Genres = data.Genres,
                Tags = data.Tags,
                Platforms = new[] { platform },
                SteamAppId = steam.AppId.ToString(),
                SteamPageUrl = SteamService.StorePageUrl(steam.AppId),
                SteamPlaytimeMinutes = steam.PlaytimeMinutes,
                IgdbId = data.Id.ToString(),
                IgdbPageUrl = data.Url
            });

            return (gameId, await SaveImagesAsync(gameId, data, steam));
        }

        /// <summary>
        /// Downloads the cover, the first background and the Steam icon into the folder of the game.
        /// A missing or failed image is skipped; returns false when any image failed.
        /// Stopping the import does not interrupt this, so a game is never left half saved.
        /// </summary>
        private static async Task<bool> SaveImagesAsync(int gameId, IgdbGameData data, SteamOwnedGame steam)
        {
            var allSaved = true;

            async Task<string> SaveAsync(string? url, ImageKind kind)
            {
                if (url == null) return string.Empty;
                try
                {
                    var temp = await ImageDownloader.DownloadAsync(url);
                    return MediaStore.ImportGameImage(temp, gameId, kind);
                }
                catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    allSaved = false;
                    return string.Empty;
                }
            }

            var cover = await SaveAsync(data.CoverImageId is { } c ? IgdbService.CoverUrl(c) : null, ImageKind.Cover);
            var background = await SaveAsync(
                data.BackgroundImageIds.FirstOrDefault() is { } b ? IgdbService.BackgroundUrl(b) : null, ImageKind.Background);
            var icon = await SaveAsync(steam.IconUrl, ImageKind.Icon);

            try
            {
                GameRepository.UpdateImages(gameId, cover, background, icon);
            }
            catch (DatabaseException)
            {
                return false;
            }
            return allSaved;
        }
    }
}
