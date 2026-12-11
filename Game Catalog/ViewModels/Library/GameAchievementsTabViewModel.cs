using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using Game_Catalog.Services;
using System;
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

        /// <summary> Unlocked achievements, the latest first. </summary>
        public ObservableCollection<AchievementRow> Unlocked { get; } = new();

        /// <summary> Locked achievements, the most common first. </summary>
        public ObservableCollection<AchievementRow> Locked { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasAchievements), nameof(IsNotConfigured), nameof(IsEmpty),
            nameof(ProgressText), nameof(UnlockedHeader), nameof(LockedHeader), nameof(HasUnlocked), nameof(HasLocked))]
        private AchievementProgress _progress = new();

        /// <summary> Tip of the sync button with the time of the last sync. </summary>
        [ObservableProperty] private string _syncTip = GameDetailsViewModel.SteamSyncTip(null);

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

        public bool HasUnlocked => Progress.Unlocked > 0;
        public bool HasLocked => Progress.Total > Progress.Unlocked;

        /// <summary> Progress as in Steam, e.g. "32/43 досягнень здобуто (74 %)"; the percent is rounded down. </summary>
        public string ProgressText => Progress.Total == 0
            ? string.Empty
            : $"{Progress.Unlocked}/{Progress.Total} досягнень здобуто ({Progress.Unlocked * 100 / Progress.Total} %)";

        public string UnlockedHeader => $"РОЗБЛОКОВАНІ ДОСЯГНЕННЯ ({Progress.Unlocked})";
        public string LockedHeader => $"ЗАБЛОКОВАНІ ДОСЯГНЕННЯ ({Progress.Total - Progress.Unlocked})";

        public GameAchievementsTabViewModel(Game game, IAsyncRelayCommand syncCommand)
        {
            _game = game;
            SyncCommand = syncCommand;
        }

        /// <summary> Loads the achievements of the game. Called every time the tab is opened and after a sync. </summary>
        public void Reload(DateTime? lastSyncedAt)
        {
            SyncTip = GameDetailsViewModel.SteamSyncTip(lastSyncedAt);
            OnPropertyChanged(nameof(CanSync));

            try
            {
                var achievements = AchievementRepository.GetAchievements(_game.GameId);
                var progress = AchievementRepository.GetProgress(_game.GameId);

                Unlocked.Clear();
                Locked.Clear();
                foreach (var row in achievements.Select(a => new AchievementRow(a)))
                    (row.IsUnlocked ? Unlocked : Locked).Add(row);

                Progress = progress;
            }
            catch (DatabaseException ex)
            {
                _ = ShowErrorAsync("Помилка завантаження досягнень", ex);
            }
        }

        private static Task ShowErrorAsync(string title, DatabaseException ex) =>
            ex.InnerException == null
                ? Dialogs.Current.AlertAsync(title, ex.Message)
                : Dialogs.Current.ErrorAsync(title, ex.Message, ex);
    }
}
