using Game_Catalog.Models;
using IGDB;
using IGDB.Models;
using RestEase;
using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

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

        private static IGDBClient? _client;
        private static string? _clientId;
        private static string? _clientSecret;

        private static IgdbSettings Keys => SettingsService.Current.Igdb;

        /// <summary> True when both keys are filled in. </summary>
        public static bool HasKeys =>
            !string.IsNullOrEmpty(Keys.ClientId) && !string.IsNullOrEmpty(Keys.ClientSecret);

        /// <summary> Makes the smallest request to IGDB. Throws IgdbException when it fails. </summary>
        public static Task TestConnectionAsync() =>
            RunAsync(client => client.QueryAsync<IGDB.Models.Game>(IGDBClient.Endpoints.Games, "fields id; limit 1;"));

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
