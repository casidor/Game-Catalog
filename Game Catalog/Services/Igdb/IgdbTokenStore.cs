using IGDB;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Keeps the access token of one IGDB client.
    /// The library's InMemoryTokenStore is static and shared by all clients,
    /// so a token received with old keys would still be used after the keys change.
    /// </summary>
    public sealed class IgdbTokenStore : ITokenStore
    {
        private TwitchAccessToken? _token;

        public Task<TwitchAccessToken> GetTokenAsync() => Task.FromResult(_token!);

        public Task<TwitchAccessToken> StoreTokenAsync(TwitchAccessToken token)
        {
            _token = token;
            return Task.FromResult(token);
        }
    }
}
