using System;

namespace Game_Catalog.Models
{
    /// <summary> An achievement of a game taken from Steam: one row of Achievement. </summary>
    public class Achievement
    {
        /// <summary> API name of the achievement in Steam, unique within the game. </summary>
        public string Code { get; set; } = string.Empty;

        /// <summary> Name shown to the player. </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary> Description shown to the player, or null when Steam gives none. </summary>
        public string? Description { get; set; }

        /// <summary> Local time the player unlocked it, or null while it is locked. </summary>
        public DateTime? UnlockedAt { get; set; }

        /// <summary> Stored path of the icon for the current state, or null when there is none. </summary>
        public string? IconPath { get; set; }

        /// <summary> Share of all Steam players who unlocked it, or null when unknown. </summary>
        public double? GlobalPercent { get; set; }
    }

    /// <summary> How many achievements the game has and how many of them are unlocked. </summary>
    public class AchievementProgress
    {
        public int Total { get; set; }
        public int Unlocked { get; set; }
    }
}
