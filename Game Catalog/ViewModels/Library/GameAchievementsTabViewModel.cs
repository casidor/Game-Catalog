using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using Game_Catalog.Services;
using Game_Catalog.Validation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using DatabaseException = Game_Catalog.Data.DatabaseException;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// Achievements tab of the game details: the achievements taken from Steam, without editing.
    /// They are synced by the same command as the Steam play time; an archived game may only be viewed.
    /// </summary>
    public partial class GameAchievementsTabViewModel : ObservableObject
    {
        private readonly Game _game;

        /// <summary> Sync of the game with Steam, shared with the button next to the Steam play time. </summary>
        public IAsyncRelayCommand SyncCommand { get; }

        /// <summary> Unlocked achievements shown by the filter, the latest first. </summary>
        public ObservableCollection<AchievementRow> Unlocked { get; } = new();

        /// <summary> Locked achievements shown by the filter, the most common first. </summary>
        public ObservableCollection<AchievementRow> Locked { get; } = new();

        /// <summary> All achievements of the game, whatever the filter shows. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasAchievements), nameof(IsNotConfigured), nameof(IsEmpty),
            nameof(ProgressText), nameof(UnlockedHeader), nameof(LockedHeader))]
        private AchievementProgress _progress = new();

        /// <summary> Which achievements are shown; the filter is applied by the database. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsFilterAll), nameof(IsFilterUnlocked), nameof(IsFilterLocked))]
        private AchievementFilter _filter = AchievementFilter.All;

        /// <summary> Text of the search; matching rows are highlighted, nothing is hidden. </summary>
        [ObservableProperty] private string _searchText = string.Empty;

        /// <summary> "Знайдено: N з M" over the shown rows, or empty when nothing is searched. </summary>
        [ObservableProperty] private string _searchSummary = string.Empty;

        /// <summary> Tip of the sync button with the time of the last sync. </summary>
        [ObservableProperty] private string _syncTip = GameDetailsViewModel.SteamSyncTip(null);

        // Segments of the filter switch, bound two-way to its radio buttons.
        public bool IsFilterAll { get => Filter == AchievementFilter.All; set { if (value) Filter = AchievementFilter.All; } }
        public bool IsFilterUnlocked { get => Filter == AchievementFilter.Unlocked; set { if (value) Filter = AchievementFilter.Unlocked; } }
        public bool IsFilterLocked { get => Filter == AchievementFilter.Locked; set { if (value) Filter = AchievementFilter.Locked; } }

        /// <summary> Sync is offered for an active game while Steam is set up; otherwise it would always fail. </summary>
        public bool CanSync => !_game.IsArchived && SteamService.HasKeys;

        public bool HasAchievements => Progress.Total > 0;

        /// <summary> No achievements and nothing to sync them with: Steam is not set up in the settings. </summary>
        public bool IsNotConfigured => !HasAchievements && !SteamService.HasKeys;

        /// <summary>
        /// No achievements while Steam is set up: either the game has none or it was not synced yet.
        /// The two cannot be told apart, since linking a game already marks it as synced.
        /// </summary>
        public bool IsEmpty => !HasAchievements && SteamService.HasKeys;

        public bool HasUnlocked => Unlocked.Count > 0;
        public bool HasLocked => Locked.Count > 0;

        /// <summary> The game has achievements, but the filter shows none of them. </summary>
        public bool IsFilteredOut => HasAchievements && !HasUnlocked && !HasLocked;

        /// <summary> Progress over all achievements, e.g. "32/43 (74 %)"; the percent is rounded down. </summary>
        public string ProgressText => Progress.Total == 0
            ? string.Empty
            : $"{Progress.Unlocked}/{Progress.Total} ({Progress.Unlocked * 100 / Progress.Total} %)";

        public string UnlockedHeader => $"РОЗБЛОКОВАНІ ДОСЯГНЕННЯ ({Progress.Unlocked})";
        public string LockedHeader => $"ЗАБЛОКОВАНІ ДОСЯГНЕННЯ ({Progress.Total - Progress.Unlocked})";

        public GameAchievementsTabViewModel(Game game, IAsyncRelayCommand syncCommand)
        {
            _game = game;
            SyncCommand = syncCommand;
        }

        partial void OnFilterChanged(AchievementFilter value) => LoadRows();

        partial void OnSearchTextChanged(string value) => UpdateMatches();

        /// <summary> Loads the achievements of the game. Called every time the tab is opened and after a sync. </summary>
        public void Reload(DateTime? lastSyncedAt)
        {
            SyncTip = GameDetailsViewModel.SteamSyncTip(lastSyncedAt);
            OnPropertyChanged(nameof(CanSync));

            try
            {
                Progress = AchievementRepository.GetProgress(_game.GameId);
            }
            catch (DatabaseException ex)
            {
                _ = ShowErrorAsync("Помилка завантаження досягнень", ex);
            }
            LoadRows();
        }

        /// <summary> Loads the rows the filter shows, splits them into the two sections and marks the search matches. </summary>
        private void LoadRows()
        {
            try
            {
                var achievements = AchievementRepository.GetAchievements(_game.GameId, Filter);

                Unlocked.Clear();
                Locked.Clear();
                foreach (var row in achievements.Select(a => new AchievementRow(a)))
                    (row.IsUnlocked ? Unlocked : Locked).Add(row);
            }
            catch (DatabaseException ex)
            {
                _ = ShowErrorAsync("Помилка завантаження досягнень", ex);
            }

            OnPropertyChanged(nameof(HasUnlocked));
            OnPropertyChanged(nameof(HasLocked));
            OnPropertyChanged(nameof(IsFilteredOut));
            UpdateMatches();
        }

        /// <summary> Marks rows found by the database search and updates the "found" counter. </summary>
        private void UpdateMatches()
        {
            var rows = Unlocked.Concat(Locked).ToList();

            // Nothing to search for or nothing to mark: reset without asking the database.
            if (string.IsNullOrWhiteSpace(SearchText) || rows.Count == 0)
            {
                foreach (var row in rows)
                    row.IsMatch = false;
                SearchSummary = string.Empty;
                return;
            }

            HashSet<string> matches;
            try
            {
                matches = AchievementRepository.GetMatchCodes(_game.GameId, TextRules.NormalizeName(SearchText));
            }
            catch (DatabaseException ex)
            {
                matches = new HashSet<string>();
                _ = ShowErrorAsync("Помилка пошуку досягнень", ex);
            }

            foreach (var row in rows)
                row.IsMatch = matches.Contains(row.Achievement.Code);

            SearchSummary = $"Знайдено: {rows.Count(r => r.IsMatch)} з {rows.Count}";
        }

        private static Task ShowErrorAsync(string title, DatabaseException ex) =>
            ex.InnerException == null
                ? Dialogs.Current.AlertAsync(title, ex.Message)
                : Dialogs.Current.ErrorAsync(title, ex.Message, ex);
    }
}
