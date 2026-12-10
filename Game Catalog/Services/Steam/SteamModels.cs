namespace Game_Catalog.Services
{
    /// <summary> A Steam account found by the connection check. </summary>
    /// <param name="SteamId"> SteamID64 of the profile. </param>
    /// <param name="Nickname"> Name shown in the profile. </param>
    /// <param name="AvatarUrl"> Address of the medium avatar, or null when there is none. </param>
    /// <param name="GameCount"> Number of games in the profile. </param>
    public sealed record SteamAccount(ulong SteamId, string Nickname, string? AvatarUrl, int GameCount);
}
