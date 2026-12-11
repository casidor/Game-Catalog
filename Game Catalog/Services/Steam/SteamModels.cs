namespace Game_Catalog.Services
{
    /// <summary> A Steam account found by the connection check. </summary>
    /// <param name="SteamId"> SteamID64 of the profile. </param>
    /// <param name="Nickname"> Name shown in the profile. </param>
    /// <param name="AvatarUrl"> Address of the medium avatar, or null when there is none. </param>
    /// <param name="GameCount"> Number of games in the profile. </param>
    public sealed record SteamAccount(ulong SteamId, string Nickname, string? AvatarUrl, int GameCount);

    /// <summary> A game in the Steam library of the profile. </summary>
    /// <param name="AppId"> Id of the game in Steam. </param>
    /// <param name="Name"> Name of the game in Steam. </param>
    /// <param name="PlaytimeMinutes"> Total time played, in minutes. </param>
    /// <param name="PlayedRecently"> True when the game was played in the last two weeks. </param>
    /// <param name="IconUrl"> Address of the small 32×32 icon, or null when there is none. </param>
    /// <param name="HasStats"> True when the game has achievements or other stats in Steam. </param>
    public sealed record SteamOwnedGame(uint AppId, string Name, int PlaytimeMinutes, bool PlayedRecently,
        string? IconUrl, bool HasStats);
}
