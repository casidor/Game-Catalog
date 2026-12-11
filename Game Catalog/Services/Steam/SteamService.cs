using Avalonia.Media.Imaging;
using Game_Catalog.Models;
using Steam.Models.SteamCommunity;
using SteamWebAPI2.Exceptions;
using SteamWebAPI2.Interfaces;
using SteamWebAPI2.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary> Access to the Steam Web API with the key and the profile from the settings. </summary>
    public static class SteamService
    {
        /// <summary> Host of Steam profile pages, whose links the user may paste. </summary>
        private const string CommunityHost = "steamcommunity.com";

        /// <summary>
        /// Range of SteamID64 of ordinary accounts (public universe, individual type, desktop instance).
        /// A number outside it is taken as a custom profile name.
        /// </summary>
        private const ulong FirstSteamId = 0x0110000100000000UL;
        private const ulong LastSteamId = 0x01100001FFFFFFFFUL;

        private const string HiddenGamesMessage =
            "Список ігор у профілі приховано. У Steam відкрийте «Деталі ігор» у налаштуваннях приватності профілю.";

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

        private static SteamSettings Keys => SettingsService.Current.Steam;

        /// <summary> True when both the key and the profile are filled in. </summary>
        public static bool HasKeys =>
            !string.IsNullOrEmpty(Keys.ApiKey) && !string.IsNullOrEmpty(Keys.Profile);

        /// <summary>
        /// Finds the profile from the settings and checks that its games can be read.
        /// Throws SteamException when the key is wrong, the profile is not found or its games are hidden.
        /// </summary>
        public static async Task<SteamAccount> CheckProfileAsync()
        {
            if (!HasKeys)
                throw new SteamException("Вкажіть API-ключ і профіль у налаштуваннях, вкладка «Інтеграції».");

            var factory = new SteamWebInterfaceFactory(Keys.ApiKey!);
            var steamId = await ResolveSteamIdAsync(factory, Keys.Profile!);

            // A SteamID64 of the right form may belong to no account: then no matching profile comes back
            var user = factory.CreateSteamWebInterface<SteamUser>(Http);
            var summary = (await RunAsync(() => user.GetPlayerSummaryAsync(steamId))).Data;
            if (summary == null || summary.SteamId != steamId)
                throw new SteamException("Профіль Steam не знайдено.");

            // Steam reports a friends-only profile as private to anyone who is not a friend
            if (summary.ProfileVisibility != ProfileVisibility.Public)
                throw new SteamException(
                    "Профіль Steam приватний. Зробіть його відкритим у налаштуваннях приватності профілю.");

            // A profile with hidden game details returns no list at all, without an error
            var player = factory.CreateSteamWebInterface<PlayerService>(Http);
            var owned = (await RunAsync(() => player.GetOwnedGamesAsync(steamId, false, true, null))).Data;
            if (owned?.OwnedGames == null)
                throw new SteamException(HiddenGamesMessage);

            var avatar = string.IsNullOrWhiteSpace(summary.AvatarMediumUrl) ? null : summary.AvatarMediumUrl;
            return new SteamAccount(steamId, summary.Nickname, avatar, (int)owned.GameCount);
        }

        /// <summary>
        /// Lists the games of the profile from the settings, by name.
        /// Free games that were played are included, as Steam shows them in the library.
        /// Throws SteamException when the request fails or the games of the profile are hidden.
        /// </summary>
        public static async Task<IReadOnlyList<SteamOwnedGame>> GetOwnedGamesAsync()
        {
            if (!HasKeys)
                throw new SteamException("Вкажіть API-ключ і профіль у налаштуваннях, вкладка «Інтеграції».");

            var factory = new SteamWebInterfaceFactory(Keys.ApiKey!);
            var steamId = await GetSteamIdAsync(factory);

            var player = factory.CreateSteamWebInterface<PlayerService>(Http);
            var owned = (await RunAsync(() => player.GetOwnedGamesAsync(steamId, true, true, null))).Data;
            if (owned?.OwnedGames == null)
                throw new SteamException(HiddenGamesMessage);

            return owned.OwnedGames
                .Where(g => !string.IsNullOrWhiteSpace(g.Name))
                .Select(g => new SteamOwnedGame(
                    g.AppId,
                    g.Name.Trim(),
                    (int)g.PlaytimeForever.TotalMinutes,
                    g.PlaytimeLastTwoWeeks > TimeSpan.Zero,
                    IconUrl(g.AppId, g.ImgIconUrl),
                    g.HasCommunityVisibleStats))
                .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Returns the play time of one game of the profile from the settings, in minutes,
        /// or null when the profile does not own the game.
        /// Throws SteamException when the request fails or the games of the profile are hidden.
        /// </summary>
        public static async Task<int?> GetPlaytimeAsync(uint appId)
        {
            if (!HasKeys)
                throw new SteamException("Вкажіть API-ключ і профіль у налаштуваннях, вкладка «Інтеграції».");

            var factory = new SteamWebInterfaceFactory(Keys.ApiKey!);
            var steamId = await GetSteamIdAsync(factory);

            // The whole list is asked for: with a filter, a game the profile does not own and hidden
            // game details both come back without a list and could not be told apart
            var player = factory.CreateSteamWebInterface<PlayerService>(Http);
            var owned = (await RunAsync(() => player.GetOwnedGamesAsync(steamId, false, true, null))).Data;
            if (owned?.OwnedGames == null)
                throw new SteamException(HiddenGamesMessage);

            var game = owned.OwnedGames.FirstOrDefault(g => g.AppId == appId);
            return game == null ? null : (int)game.PlaytimeForever.TotalMinutes;
        }

        /// <summary> Address of the store page of a game. </summary>
        public static string StorePageUrl(uint appId) => $"https://store.steampowered.com/app/{appId}/";

        /// <summary> Downloads the avatar to show in the settings only; it is never saved. Returns null on any failure. </summary>
        public static async Task<Bitmap?> LoadAvatarAsync(string url)
        {
            try
            {
                var bytes = await Http.GetByteArrayAsync(url);
                using var stream = new MemoryStream(bytes);
                return new Bitmap(stream);
            }
            catch
            {
                return null;
            }
        }

        /// <summary> The library gives only the hash of the icon; the address is built from it. </summary>
        private static string? IconUrl(uint appId, string? hash) =>
            string.IsNullOrWhiteSpace(hash)
                ? null
                : $"https://media.steampowered.com/steamcommunity/public/images/apps/{appId}/{hash}.jpg";

        /// <summary> The SteamID64 found by the last check; without one, it is found now and remembered. </summary>
        private static async Task<ulong> GetSteamIdAsync(SteamWebInterfaceFactory factory)
        {
            if (Keys.SteamId is { } known) return known;

            var steamId = await ResolveSteamIdAsync(factory, Keys.Profile!);
            Keys.SteamId = steamId;
            SettingsService.Save();
            return steamId;
        }

        /// <summary>
        /// Turns what the user typed into a SteamID64: a profile link, a SteamID64 or a custom profile name.
        /// A custom name is looked up in Steam.
        /// </summary>
        private static async Task<ulong> ResolveSteamIdAsync(SteamWebInterfaceFactory factory, string profile)
        {
            var text = profile.Trim();

            // A link may be pasted without the scheme, as in "steamcommunity.com/id/name"
            if (text.Contains(CommunityHost, StringComparison.OrdinalIgnoreCase)
                && !text.Contains("://", StringComparison.Ordinal))
                text = "https://" + text;

            if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
            {
                if (!uri.Host.Equals(CommunityHost, StringComparison.OrdinalIgnoreCase)
                    && !uri.Host.EndsWith("." + CommunityHost, StringComparison.OrdinalIgnoreCase))
                    throw new SteamException("Це посилання не на профіль Steam.");

                // "/profiles/7656.../" carries the SteamID64, "/id/name/" carries the custom name
                var parts = uri.AbsolutePath.Trim('/').Split('/');
                if (parts.Length >= 2 && parts[0] == "profiles" && IsSteamId(parts[1], out var linked))
                    return linked;
                if (parts.Length >= 2 && parts[0] == "id" && parts[1].Length > 0)
                    text = Uri.UnescapeDataString(parts[1]);
                else
                    throw new SteamException("Не вдалося розпізнати посилання на профіль Steam.");
            }
            else if (IsSteamId(text, out var typed))
            {
                return typed;
            }

            var user = factory.CreateSteamWebInterface<SteamUser>(Http);
            try
            {
                return (await RunAsync(() => user.ResolveVanityUrlAsync(text, null))).Data;
            }
            catch (VanityUrlNotResolvedException ex)
            {
                throw new SteamException("Профіль Steam з такою назвою не знайдено.", ex);
            }
        }

        private static bool IsSteamId(string text, out ulong steamId) =>
            ulong.TryParse(text, out steamId) && steamId is >= FirstSteamId and <= LastSteamId;

        /// <summary> Runs a request and turns its failures into SteamException; other exceptions pass through. </summary>
        private static async Task<T> RunAsync<T>(Func<Task<T>> request)
        {
            try
            {
                return await request();
            }
            catch (HttpRequestException ex) when (ex.StatusCode != null)
            {
                throw new SteamException(ex.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Невірний API-ключ Steam.",
                    HttpStatusCode.TooManyRequests => "Забагато запитів до Steam. Спробуйте трохи пізніше.",
                    _ => "Steam тимчасово недоступний. Спробуйте пізніше."
                }, ex);
            }
            catch (HttpRequestException ex)
            {
                throw new SteamException("Немає з'єднання зі Steam. Перевірте підключення до інтернету.", ex);
            }
            catch (TaskCanceledException ex)
            {
                throw new SteamException("Steam не відповідає. Спробуйте пізніше.", ex);
            }
            catch (Newtonsoft.Json.JsonException ex)
            {
                throw new SteamException("Steam повернув неочікувану відповідь.", ex);
            }
        }
    }
}
