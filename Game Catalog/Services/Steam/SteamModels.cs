using System;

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

    /// <summary> An achievement of a game for the profile, as Steam gives it. </summary>
    /// <param name="Code"> API name of the achievement, unique within the game. </param>
    /// <param name="Name"> Name shown to the player; the code when Steam gives no name. </param>
    /// <param name="Description"> Description shown to the player, or null when there is none. </param>
    /// <param name="UnlockedAt"> Local time the player unlocked it, or null while it is locked. </param>
    /// <param name="IconUrl"> Address of the icon for the current state: gray while locked, colored once unlocked. </param>
    /// <param name="GlobalPercent"> Share of all Steam players who unlocked it, or null when unknown. </param>
    public sealed record SteamAchievement(string Code, string Name, string? Description, DateTime? UnlockedAt,
        string? IconUrl, double? GlobalPercent);
}
