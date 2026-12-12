using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Models;
using System.Globalization;

namespace Game_Catalog.ViewModels
{
    /// <summary> One row of the achievements tab: an achievement plus the texts of its row. </summary>
    public partial class AchievementRow : ObservableObject
    {
        private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");

        /// <summary> The achievement shown in this row. </summary>
        public Achievement Achievement { get; }

        /// <summary> True when the row matches the search; matching rows are highlighted, none are hidden. </summary>
        [ObservableProperty] private bool _isMatch;

        public string Name => Achievement.Name;
        public string? Description => Achievement.Description;
        public bool HasDescription => !string.IsNullOrWhiteSpace(Achievement.Description);
        public string? IconPath => Achievement.IconPath;
        public bool IsUnlocked => Achievement.UnlockedAt != null;

        /// <summary> When it was unlocked, as in Steam: "Здобуто 3 вер. 2026 р., 16:34"; null while locked. </summary>
        public string? UnlockedText => Achievement.UnlockedAt is { } at
            ? "Здобуто " + at.ToString("d MMM yyyy 'р.,' HH:mm", Ukrainian)
            : null;

        /// <summary> Share of Steam players who unlocked it, e.g. "16,6 % гравців"; null when unknown. </summary>
        public string? PercentText => Achievement.GlobalPercent is { } p
            ? p.ToString("0.#", Ukrainian) + " % гравців"
            : null;

        public AchievementRow(Achievement achievement) => Achievement = achievement;
    }
}
