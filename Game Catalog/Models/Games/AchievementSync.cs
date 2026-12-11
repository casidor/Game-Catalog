using System;

namespace Game_Catalog.Models
{
    /// <summary> An achievement of a game taken from Steam, ready to be written as one row of Achievement. </summary>
    /// <param name="Code"> API name of the achievement in Steam, unique within the game. </param>
    /// <param name="Name"> Name shown to the player. </param>
    /// <param name="Description"> Description shown to the player, or null when Steam gives none. </param>
    /// <param name="UnlockedAt"> Local time the player unlocked it, or null while it is locked. </param>
    /// <param name="IconPath"> Stored path of the icon for the current state, or null when it could not be downloaded. </param>
    /// <param name="GlobalPercent"> Share of all Steam players who unlocked it, or null when unknown. </param>
    public sealed record SyncedAchievement(string Code, string Name, string? Description, DateTime? UnlockedAt,
        string? IconPath, double? GlobalPercent);

    /// <summary> The icon of a stored achievement and whether the achievement is unlocked, to tell when the icon must change. </summary>
    public sealed class StoredAchievementIcon
    {
        /// <summary> API name of the achievement in Steam. </summary>
        public string Code { get; set; } = string.Empty;

        /// <summary> Stored path of the icon, or null when there is none. </summary>
        public string? IconPath { get; set; }

        /// <summary> True when the stored icon is the one of an unlocked achievement. </summary>
        public bool IsUnlocked { get; set; }
    }
}
