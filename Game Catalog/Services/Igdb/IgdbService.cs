using Avalonia.Media.Imaging;
using Game_Catalog.Models;
using IGDB;
using RestEase;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using CompanyWebsite = IGDB.Models.CompanyWebsite;
using ExternalGame = IGDB.Models.ExternalGame;
using IgdbGame = IGDB.Models.Game;
using InvolvedCompany = IGDB.Models.InvolvedCompany;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Access to IGDB with the keys from the settings.
    /// The client is created on first use and created again when the keys change.
    /// </summary>
    public static class IgdbService
    {
        /// <summary> Host that issues access tokens; failures there mean wrong keys or Twitch being down. </summary>
        private const string TwitchHost = "id.twitch.tv";

        /// <summary> How many games one search returns. </summary>
        private const int SearchLimit = 20;

        /// <summary> How many screenshots are offered as a background, after all artworks. </summary>
        private const int ScreenshotLimit = 10;

        /// <summary> Client for cover thumbnails; they come from the image server, not the API, so the rate limit does not apply. </summary>
        private static readonly HttpClient ImageHttp = new() { Timeout = TimeSpan.FromSeconds(15) };

        private static IGDBClient? _client;
        private static string? _clientId;
        private static string? _clientSecret;

        private static IgdbSettings Keys => SettingsService.Current.Igdb;

        /// <summary> True when both keys are filled in. </summary>
        public static bool HasKeys =>
            !string.IsNullOrEmpty(Keys.ClientId) && !string.IsNullOrEmpty(Keys.ClientSecret);

        /// <summary> Makes the smallest request to IGDB. Throws IgdbException when it fails. </summary>
        public static Task TestConnectionAsync() =>
            RunAsync(client => client.QueryAsync<IgdbGame>(IGDBClient.Endpoints.Games, "fields id; limit 1;"));

        /// <summary> Finds games by name, most relevant first. Throws IgdbException when the request fails. </summary>
        public static Task<IReadOnlyList<IgdbSearchResult>> SearchAsync(string text) =>
            FindAsync($"search \"{RemoveQuotes(text)}\"; {ResultFields} limit {SearchLimit};");

        /// <summary>
        /// Lists the DLC and expansions of the given IGDB game, oldest first.
        /// Throws IgdbException when the request fails; an empty list means IGDB knows none.
        /// </summary>
        public static Task<IReadOnlyList<IgdbSearchResult>> FindDlcsAsync(long parentId) =>
            FindAsync($"{ResultFields} where parent_game = {parentId}; sort first_release_date asc; limit {DlcLimit};");

        /// <summary> Id of Steam among the external game sources of IGDB. </summary>
        private const int SteamSourceId = 1;

        /// <summary>
        /// How many Steam app ids one query asks for; a game may have several records per app id,
        /// so this stays well below the limit of 500 records per query.
        /// </summary>
        private const int SteamBatchSize = 200;

        /// <summary>
        /// Finds the IGDB games of the given Steam apps by their app ids, with the year, cover and developer of each.
        /// Apps that IGDB does not know are absent from the result. Throws IgdbException when a request fails.
        /// </summary>
        public static async Task<IReadOnlyDictionary<uint, IgdbSteamMatch>> FindBySteamAppIdsAsync(
            IReadOnlyCollection<uint> appIds)
        {
            var found = new Dictionary<uint, IgdbSteamMatch>();

            foreach (var batch in appIds.Distinct().Chunk(SteamBatchSize))
            {
                var uids = string.Join(",", batch.Select(id => $"\"{id}\""));
                var records = await RunAsync(client => client.QueryAsync<ExternalGame>(IGDBClient.Endpoints.ExternalGames,
                    "fields uid, game.first_release_date, game.cover.image_id, " +
                    "game.involved_companies.developer, game.involved_companies.porting, " +
                    "game.involved_companies.supporting, game.involved_companies.company.name; " +
                    $"where external_game_source = {SteamSourceId} & uid = ({uids}); limit 500;"));

                // One app id can have several records (per platform or release); the first one is taken
                foreach (var record in records)
                {
                    if (!uint.TryParse(record.Uid, out var appId) || found.ContainsKey(appId)) continue;
                    if (record.Game?.Value is not { Id: long gameId } game) continue;
                    found[appId] = new IgdbSteamMatch(gameId, game.FirstReleaseDate?.Year, game.Cover?.Value?.ImageId,
                        MainDevelopers(game.InvolvedCompanies?.Values)
                            .Select(c => c.Company?.Value?.Name)
                            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)));
                }
            }
            return found;
        }

        /// <summary> Fields of a search result: enough to tell similar games apart. </summary>
        private const string ResultFields =
            "fields name, first_release_date, cover.image_id, platforms.name, game_type.type, " +
            "involved_companies.developer, involved_companies.porting, involved_companies.supporting, " +
            "involved_companies.company.name;";

        /// <summary> How many DLC of one game are listed. </summary>
        private const int DlcLimit = 50;

        private static async Task<IReadOnlyList<IgdbSearchResult>> FindAsync(string query)
        {
            var games = await RunAsync(client => client.QueryAsync<IgdbGame>(IGDBClient.Endpoints.Games, query));

            return games.Select(g => new IgdbSearchResult(
                g.Id ?? 0,
                g.Name ?? string.Empty,
                g.FirstReleaseDate?.Year,
                g.Cover?.Value?.ImageId,
                MainDevelopers(g.InvolvedCompanies?.Values)
                    .Select(c => c.Company?.Value?.Name)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)),
                string.Join(", ", g.Platforms?.Values?
                    .Select(p => p.Name)
                    .Where(name => !string.IsNullOrWhiteSpace(name)) ?? Enumerable.Empty<string>()),
                IgdbTaxonomy.GameTypeLabel(g.GameType?.Value?.Type)))
                .ToList();
        }

        /// <summary> Loads the metadata of one game by its IGDB id. Throws IgdbException when it fails or the game is gone. </summary>
        public static async Task<IgdbGameData> GetGameAsync(long id)
        {
            // Genres, themes and game modes come as ids and are translated by IgdbTaxonomy; platforms keep their names
            var games = await RunAsync(client => client.QueryAsync<IgdbGame>(IGDBClient.Endpoints.Games,
                "fields name, first_release_date, summary, url, genres, themes, game_modes, platforms.name, " +
                "involved_companies.developer, involved_companies.porting, involved_companies.supporting, " +
                "involved_companies.company.name, involved_companies.company.start_date, " +
                "involved_companies.company.country, involved_companies.company.websites.url, " +
                "involved_companies.company.websites.type.type, " +
                "cover.image_id, artworks.image_id, screenshots.image_id; " +
                $"where id = {id};"));

            var game = games.FirstOrDefault()
                ?? throw new IgdbException("Гру не знайдено в IGDB. Можливо, її видалили, тож знайдіть іншу.");

            var platforms = game.Platforms?.Values?
                .Select(p => p.Name?.Trim())
                .Where(name => !string.IsNullOrEmpty(name))
                .Select(name => name!)
                .Distinct()
                .ToList() ?? new List<string>();

            return new IgdbGameData(game.Id ?? id, game.Name ?? string.Empty,
                game.FirstReleaseDate?.Year, game.Summary, game.Url,
                IgdbTaxonomy.GenreNames(game.Genres?.Ids),
                platforms,
                IgdbTaxonomy.TagNames(game.Themes?.Ids, game.GameModes?.Ids),
                MainDevelopers(game.InvolvedCompanies?.Values)
                    .Select(c => c.Company?.Value)
                    .Where(c => !string.IsNullOrWhiteSpace(c?.Name))
                    .Select(c => new IgdbDeveloper(
                        c!.Name.Trim(),
                        c.StartDate?.Year,
                        c.Country is { } code ? Countries.FromIsoCode(code) : null,
                        OfficialWebsite(c.Websites?.Values)))
                    .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList(),
                game.Cover?.Value?.ImageId,
                ImageIds(game.Artworks?.Values?.Select(a => a.ImageId))
                    .Concat(ImageIds(game.Screenshots?.Values?.Select(s => s.ImageId)).Take(ScreenshotLimit))
                    .Distinct()
                    .ToList());
        }

        /// <summary> Downloads a small cover by its image id. Returns null on any failure: a missing thumbnail is not an error. </summary>
        public static Task<Bitmap?> LoadCoverThumbnailAsync(string imageId) =>
            LoadPreviewAsync(imageId, ImageSize.CoverSmall);

        /// <summary> Downloads a small picture for a background option. Returns null on any failure. </summary>
        public static Task<Bitmap?> LoadBackgroundThumbnailAsync(string imageId) =>
            LoadPreviewAsync(imageId, ImageSize.ScreenshotMed);

        /// <summary> Address of the cover in the size kept in the library. </summary>
        public static string CoverUrl(string imageId) => ImageUrl(imageId, ImageSize.CoverBig, retina: true);

        /// <summary> Address of a background in the size kept in the library. </summary>
        public static string BackgroundUrl(string imageId) => ImageUrl(imageId, ImageSize.HD1080, retina: false);

        /// <summary> The library builds addresses without the scheme, as in "//images.igdb.com/...". </summary>
        private static string ImageUrl(string imageId, ImageSize size, bool retina) =>
            "https:" + ImageHelper.GetImageUrl(imageId, size, retina);

        private static IEnumerable<string> ImageIds(IEnumerable<string?>? ids) =>
            ids?.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!) ?? Enumerable.Empty<string>();

        /// <summary> Downloads a picture to show in the dialog only; it is never saved. </summary>
        private static async Task<Bitmap?> LoadPreviewAsync(string imageId, ImageSize size)
        {
            try
            {
                var url = ImageUrl(imageId, size, retina: true);
                var bytes = await ImageHttp.GetByteArrayAsync(url);
                using var stream = new MemoryStream(bytes);
                return new Bitmap(stream);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// The companies that made the game: developers that did not only port it or help with it.
        /// If every developer is marked so, all developers are returned.
        /// </summary>
        private static List<InvolvedCompany> MainDevelopers(IEnumerable<InvolvedCompany>? companies)
        {
            var developers = companies?.Where(c => c.Developer == true).ToList() ?? new List<InvolvedCompany>();
            var main = developers.Where(c => c.Porting != true && c.Supporting != true).ToList();
            return main.Count > 0 ? main : developers;
        }

        /// <summary> The official site among the company links, or null; the type is matched by its name. </summary>
        private static string? OfficialWebsite(IEnumerable<CompanyWebsite>? websites) =>
            websites?
                .Where(w => w.Type?.Value?.Type?.Contains("official", StringComparison.OrdinalIgnoreCase) == true)
                .Select(w => w.Url?.Trim())
                .FirstOrDefault(url => !string.IsNullOrEmpty(url));

        /// <summary> Quotes would end the search string of the query, so they are replaced with spaces. </summary>
        private static string RemoveQuotes(string text) =>
            text.Replace('"', ' ').Replace('\\', ' ').Trim();

        /// <summary> Runs a request with the current client and turns its failures into IgdbException. </summary>
        private static async Task<T> RunAsync<T>(Func<IGDBClient, Task<T>> request)
        {
            if (!HasKeys)
                throw new IgdbException("Вкажіть Client ID і Client Secret у налаштуваннях, вкладка «Інтеграції».");

            try
            {
                return await request(GetClient());
            }
            catch (ApiException ex) when (ex.RequestUri?.Host == TwitchHost)
            {
                throw new IgdbException(ex.StatusCode is HttpStatusCode.BadRequest
                        or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? "Невірний Client ID або Client Secret."
                    : "Сервіс Twitch, через який працює IGDB, тимчасово недоступний.", ex);
            }
            catch (ApiException ex)
            {
                throw new IgdbException(ex.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "IGDB відхилив запит. Перевірте ключі.",
                    HttpStatusCode.TooManyRequests => "Забагато запитів до IGDB. Спробуйте трохи пізніше.",
                    _ => "IGDB тимчасово недоступний. Спробуйте пізніше."
                }, ex);
            }
            catch (HttpRequestException ex)
            {
                throw new IgdbException("Немає з'єднання з IGDB. Перевірте підключення до інтернету.", ex);
            }
            catch (TaskCanceledException ex)
            {
                throw new IgdbException("IGDB не відповідає. Спробуйте пізніше.", ex);
            }
            catch (Newtonsoft.Json.JsonException ex)
            {
                throw new IgdbException("IGDB повернув неочікувану відповідь.", ex);
            }
        }

        /// <summary> Returns the client for the current keys, creating it with an empty token store when they change. </summary>
        private static IGDBClient GetClient()
        {
            var id = Keys.ClientId!;
            var secret = Keys.ClientSecret!;

            if (_client == null || id != _clientId || secret != _clientSecret)
            {
                _client = new IGDBClient(id, secret, new IgdbTokenStore(), ApiPolicy.DefaultApiPolicy);
                _clientId = id;
                _clientSecret = secret;
            }
            return _client;
        }
    }
}
