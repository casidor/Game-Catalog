using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using Game_Catalog.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DatabaseException = Game_Catalog.Data.DatabaseException;

namespace Game_Catalog.ViewModels
{
    /// <summary> A page of the game in an external source, shown as a link with the source name. </summary>
    public sealed record GameLink(string Name, Uri Uri);

    /// <summary> ViewModel for the game details page. </summary>
    public partial class GameDetailsViewModel : ViewModelBase, IDisposable
    {
        /// <summary> The game being displayed. </summary>
        public Game Game { get; private set; }

        /// <summary> Raised when the user leaves the page: back, or after archiving, restoring or deleting. </summary>
        public event Action? BackRequested;

        /// <summary> Index of the selected page tab: 0 details, 1 sessions, 2 goals, 3 DLC, 4 achievements. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsDetailsTab), nameof(IsSessionsTab), nameof(IsGoalsTab), nameof(IsDlcTab),
            nameof(IsAchievementsTab))]
        private int _selectedTabIndex;

        /// <summary> True when the details tab is selected. </summary>
        public bool IsDetailsTab => SelectedTabIndex == 0;

        /// <summary> True when the sessions tab is selected. </summary>
        public bool IsSessionsTab => SelectedTabIndex == 1;

        /// <summary> True when the goals tab is selected. </summary>
        public bool IsGoalsTab => SelectedTabIndex == 2;

        /// <summary> True when the DLC tab is selected. </summary>
        public bool IsDlcTab => SelectedTabIndex == 3;

        /// <summary> True when the achievements tab is selected. </summary>
        public bool IsAchievementsTab => SelectedTabIndex == 4;

        /// <summary> Sessions tab of the game. Loaded every time the tab is opened. </summary>
        public GameSessionsTabViewModel Sessions { get; }

        /// <summary> Goals tab of the game. Loaded every time the tab is opened. </summary>
        public GameGoalsTabViewModel Goals { get; }

        /// <summary> DLC tab of the game. Loaded every time the tab is opened. </summary>
        public GameDlcTabViewModel Dlc { get; }

        /// <summary> Achievements tab of the game, shown only for games in Steam. Loaded every time the tab is opened. </summary>
        public GameAchievementsTabViewModel Achievements { get; }

        public string Title => Game.GameTitle;
        public bool IsArchived => Game.IsArchived;
        public GameStatus Status => Game.GameStatus;
        public string? RatingText => Game.PersonalRating is { } r ? $"{r}/10" : null;
        public string DeveloperName => Game.DeveloperName;
        public string? YearText => Game.ReleaseYear?.ToString();
        public string? SizeText => Game.SizeGB is { } s ? $"{s:0.0} ГБ" : null;
        public double TotalHours => Game.TotalHours;
        public string DaysInLibraryText => $"{Game.DaysInLibrary} дн.";
        public DateTime AddedAt => Game.AddedAt;

        public string? GenresText => Game.Genres.Count == 0
            ? null
            : string.Join(", ", Game.Genres.Select(g => g.GenreName));

        public System.Collections.Generic.IReadOnlyList<Tag> Tags => Game.Tags;
        public System.Collections.Generic.IReadOnlyList<Platform> Platforms => Game.Platforms;
        public bool HasTags => Game.Tags.Count > 0;
        public bool HasPlatforms => Game.Platforms.Count > 0;

        public string Description => Game.GameDescription;
        public bool HasDescription => !string.IsNullOrWhiteSpace(Game.GameDescription);

        public Bitmap? CoverImage => ImageCache.Get(Game.CoverImagePath, 640);
        public bool HasCover => MediaStore.Exists(Game.CoverImagePath);

        public Bitmap? BackgroundImage => ImageCache.Get(Game.BackgroundImagePath, 1920);

        /// <summary> Small copy of the background used under the blur effect. </summary>
        public Bitmap? BlurImage => ImageCache.Get(Game.BackgroundImagePath, 400);
        public bool HasBackground => MediaStore.Exists(Game.BackgroundImagePath);

        public Bitmap? IconImage => ImageCache.Get(Game.IconPath, 128);
        public bool HasIcon => MediaStore.Exists(Game.IconPath);

        /// <summary> Session in progress for this game, or null. Loaded when the page is shown and after every change. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsPlaying), nameof(ShowPlay), nameof(ShowStartSession), nameof(ElapsedText))]
        private PlaySession? _activeSession;

        /// <summary> Updates the elapsed time of the running session once a second. Runs only while a session is open. </summary>
        private readonly DispatcherTimer _ticker = new() { Interval = TimeSpan.FromSeconds(1) };

        /// <summary> The main button is shown for active standalone games: archived games are read-only, DLC has no sessions. </summary>
        public bool HasMainAction => !Game.IsArchived && Game.ParentGameId == null;

        /// <summary> True while a session of this game is in progress. </summary>
        public bool IsPlaying => ActiveSession != null;

        /// <summary> True while the game was launched and its process is being waited for. </summary>
        public bool IsLaunching => GameTracker.IsLaunching(Game.GameId);

        /// <summary> "Play" is offered when the game is installed in Steam or has a launch file. </summary>
        public bool ShowPlay => HasMainAction && !IsPlaying && !IsLaunching && !Game.IsUnreleased
            && (IsInstalledInSteam || Game.ExecutablePath.Length > 0);

        /// <summary> Otherwise the same place offers to start a session by hand. </summary>
        public bool ShowStartSession => HasMainAction && !IsPlaying && !IsLaunching && !Game.IsUnreleased
            && !IsInstalledInSteam && Game.ExecutablePath.Length == 0;

        /// <summary> Tells how "Play" starts the game: Steam goes first, the launch file is the fallback. </summary>
        public string PlayTip => IsInstalledInSteam ? "Запустити через Steam" : "Запустити файл гри";

        /// <summary>
        /// The game as installed by the Steam client on this computer; null when it is not installed there.
        /// Read when the page is shown, because the game may be installed or removed in Steam at any time.
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsInstalledInSteam), nameof(ShowPlay), nameof(ShowStartSession), nameof(PlayTip))]
        private LocalSteamGame? _steamInstall;

        /// <summary> True when the game is installed by the local Steam, so "Play" starts it through Steam. </summary>
        public bool IsInstalledInSteam => SteamInstall != null;

        /// <summary> True when the Steam client was found on this computer, so the Steam badge can open the game in it. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SteamClientUri), nameof(SteamBadgeTip))]
        private bool _hasSteamClient;

        /// <summary> An unreleased game cannot be played yet: the place of the main button says when it comes out. </summary>
        public bool ShowUnreleased => HasMainAction && Game.IsUnreleased;

        public string UnreleasedText => $"Виходить у {Game.ReleaseYear} році";

        /// <summary> Elapsed time of the running session as h:mm:ss, or empty if nothing is running. </summary>
        public string ElapsedText
        {
            get
            {
                if (ActiveSession is not { } session) return string.Empty;

                var elapsed = DateTime.Now - session.StartTime;
                if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
                return $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
            }
        }

        /// <summary> True if the install folder is set, so it can be opened. </summary>
        public bool HasInstallFolder => Game.InstallPath.Length > 0;

        public GameDetailsViewModel(Game game)
        {
            Game = game;
            Goals = new GameGoalsTabViewModel(game);
            Sessions = new GameSessionsTabViewModel(game);
            Dlc = new GameDlcTabViewModel(game);
            Achievements = new GameAchievementsTabViewModel(game, SyncSteamCommand);

            // The total play time of the game depends on its sessions.
            Sessions.SessionsChanged += () => _ = ReloadAsync();

            _ticker.Tick += (_, _) => OnPropertyChanged(nameof(ElapsedText));
            GameTracker.Changed += OnTrackerChanged;
        }

        /// <summary> The tracking of this game changed: the launch state, the running session and the play time. </summary>
        private void OnTrackerChanged(int gameId)
        {
            if (gameId != Game.GameId) return;
            OnPropertyChanged(nameof(IsLaunching));
            OnPropertyChanged(nameof(ShowPlay));
            OnPropertyChanged(nameof(ShowStartSession));
            _ = AfterSessionChangeAsync();
        }

        /// <summary> Loads the running session when the page is shown. </summary>
        public override void OnNavigatedTo()
        {
            LoadLinks();
            LoadSteamLink();
            _ = LoadActiveSessionAsync();
            _ = LoadLocalSteamAsync();
        }

        /// <summary> Reads whether the Steam client is on this computer and has the game installed. </summary>
        private async Task LoadLocalSteamAsync()
        {
            var local = await Task.Run(LocalSteam.Read);
            HasSteamClient = local.ClientFound;
            SteamInstall = uint.TryParse(Game.SteamAppId, out var appId) && local.Games.TryGetValue(appId, out var game)
                ? game
                : null;
        }

        /// <summary> Pages of the game in IGDB and Steam; an address that is not a valid link is skipped. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasLinks))]
        private System.Collections.Generic.IReadOnlyList<GameLink> _links = System.Array.Empty<GameLink>();

        public bool HasLinks => Links.Count > 0;

        public bool IsInSteam => Game.IsInSteam;

        /// <summary>
        /// Store page of the game in the Steam client, opened from the Steam badge; null when the game is not in Steam
        /// or there is no client on this computer. Then the badge only marks the game; the web page stays among the links.
        /// </summary>
        public Uri? SteamClientUri =>
            HasSteamClient && Game.SteamAppId is { } appId ? new Uri($"steam://store/{appId}") : null;

        /// <summary> Tip of the Steam badge: what a click does, or why it does nothing. </summary>
        public string SteamBadgeTip =>
            HasSteamClient ? "Відкрити гру в клієнті Steam" : "Клієнт Steam на цьому комп'ютері не знайдено";

        /// <summary> Steam record of the game with its play time; null when the game is not in Steam. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSteamPlayTime))]
        [NotifyPropertyChangedFor(nameof(SteamPlayTime))]
        [NotifyPropertyChangedFor(nameof(SteamRefreshTip))]
        private ExternalLink? _steamLink;

        /// <summary> True when Steam gave a play time for the game. </summary>
        public bool HasSteamPlayTime => SteamLink?.SourcePlaytimeMinutes != null;

        /// <summary> Play time in Steam, for reference only: it is not counted in the play time or the statistics. </summary>
        public TimeSpan? SteamPlayTime =>
            SteamLink?.SourcePlaytimeMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : null;

        /// <summary> Tip of the sync button with the time of the last sync, so it is clear the values are a snapshot. </summary>
        public string SteamRefreshTip => SteamSyncTip(SteamLink?.LastSyncedAt);

        /// <summary> Tip of a Steam sync button, shared by the details and the achievements tab. </summary>
        public static string SteamSyncTip(DateTime? syncedAt) =>
            syncedAt is { } at
                ? $"Синхронізувати зі Steam\nСтаном на {at:dd.MM.yyyy HH:mm}"
                : "Синхронізувати зі Steam";

        /// <summary>
        /// Takes the play time and the achievements of the game from Steam together. On a failure nothing changes;
        /// icons that could not be downloaded stay empty and are tried again on the next sync.
        /// </summary>
        [RelayCommand]
        private async Task SyncSteamAsync()
        {
            const string errorTitle = "Не вдалося синхронізувати зі Steam";
            if (!uint.TryParse(Game.SteamAppId, out var appId)) return;

            SteamSyncResult result;
            try
            {
                result = await SteamSyncService.SyncGameAsync(Game.GameId, appId);
            }
            catch (SteamException ex)
            {
                await Dialogs.Current.AlertAsync(errorTitle, ex.Message);
                return;
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync(errorTitle, ex);
                return;
            }

            LoadSteamLink();
            Achievements.Reload(SteamLink?.LastSyncedAt);

            var notes = new List<string>();
            if (result.InstallPath != null)
            {
                await ReloadAsync();
                notes.Add($"Теку встановлення взято зі Steam:\n{result.InstallPath}");
            }
            if (result.FailedIcons > 0)
                notes.Add($"Не вдалося завантажити іконок досягнень: {result.FailedIcons}. " +
                    "Їх буде завантажено під час наступної синхронізації.");
            if (notes.Count > 0)
                await Dialogs.Current.AlertAsync("Синхронізацію зі Steam завершено", string.Join("\n\n", notes));
        }

        /// <summary> Reads the Steam record of the game. A failure only hides the Steam play time. </summary>
        private void LoadSteamLink()
        {
            if (!Game.IsInSteam)
            {
                SteamLink = null;
                return;
            }

            try
            {
                SteamLink = GameRepository.GetSteamLink(Game.GameId);
            }
            catch (DatabaseException)
            {
                SteamLink = null;
            }
        }

        /// <summary> Reads the pages of the game. A failure only hides the links, the rest of the page stays. </summary>
        private void LoadLinks()
        {
            try
            {
                Links = GameRepository.GetPageLinks(Game.GameId)
                    .Select(l => Uri.TryCreate(l.Url, UriKind.Absolute, out var uri) ? new GameLink(l.Provider, uri) : null)
                    .OfType<GameLink>()
                    .ToList();
            }
            catch (DatabaseException)
            {
                Links = System.Array.Empty<GameLink>();
            }
        }

        /// <summary> Stops the timer when the page is left. </summary>
        public void Dispose()
        {
            _ticker.Stop();
            GameTracker.Changed -= OnTrackerChanged;
        }

        partial void OnActiveSessionChanged(PlaySession? value)
        {
            if (value != null)
                _ticker.Start();
            else
                _ticker.Stop();
        }

        /// <summary> Reads the open session of the game from the database. </summary>
        private async Task LoadActiveSessionAsync()
        {
            try
            {
                ActiveSession = SessionRepository.GetActive(Game.GameId);
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Помилка завантаження поточної сесії", ex);
            }
        }

        partial void OnSelectedTabIndexChanged(int value)
        {
            if (value == 1)
                Sessions.Reload();
            else if (value == 2)
                Goals.Reload();
            else if (value == 3)
                Dlc.Reload();
            else if (value == 4)
                Achievements.Reload(SteamLink?.LastSyncedAt);
        }

        /// <summary> Raises change notifications for everything shown on the page. </summary>
        private void RefreshAll()
        {
            OnPropertyChanged(string.Empty);
        }

        /// <summary> Reloads the game from the database. Goes back if it no longer exists. </summary>
        private async Task ReloadAsync()
        {
            Game? fresh;
            try
            {
                fresh = GameRepository.GetById(Game.GameId);
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Помилка завантаження гри", ex);
                return;
            }

            if (fresh == null)
            {
                BackRequested?.Invoke();
                return;
            }

            Game = fresh;
            LoadLinks();
            Sessions.TotalHours = fresh.TotalHours;
            Sessions.IsUnreleased = fresh.IsUnreleased;
            RefreshAll();
            await LoadActiveSessionAsync();
        }

        /// <summary>
        /// Launches the game through Steam or by its launch file and waits for it to appear: the session opens
        /// only once the game is found running. Steam goes first, the launch file is the fallback.
        /// </summary>
        [RelayCommand]
        private async Task PlayAsync()
        {
            if (SteamInstall != null && uint.TryParse(Game.SteamAppId, out var appId))
            {
                var steam = LocalSteam.RunGame(appId);
                if (steam.Result == LaunchResult.Started)
                    GameTracker.Launch(Game.GameId,
                        Game.InstallPath.Length > 0 ? Game.InstallPath : SteamInstall.InstallPath,
                        GameTracker.SteamLaunchTimeout);
                else
                    await Dialogs.Current.ErrorAsync("Не вдалося запустити гру через Steam", string.Empty, steam.Error!);
                return;
            }

            var path = Game.ExecutablePath;
            var outcome = GameInstall.Launch(path);

            if (outcome.Result == LaunchResult.NotExecutable && await InstallPrompts.AllowExecutionAsync(path))
                outcome = GameInstall.Launch(path);

            switch (outcome.Result)
            {
                case LaunchResult.Started:
                    // A launch file may lie outside the install folder; without a folder its own folder is watched
                    GameTracker.Launch(Game.GameId,
                        Game.InstallPath.Length > 0 ? Game.InstallPath : Path.GetDirectoryName(path) ?? path,
                        GameTracker.FileLaunchTimeout);
                    break;

                case LaunchResult.NotFound:
                    if (await Dialogs.Current.ConfirmAsync("Файл запуску не знайдено",
                            $"Файлу немає на цьому комп'ютері:\n{path}\n\nВідкрити редактор, щоб вказати його заново?",
                            "Відкрити редактор"))
                        await EditAsync();
                    break;

                case LaunchResult.WrongPlatform:
                    if (await Dialogs.Current.ConfirmAsync("Гра не запуститься на цій системі",
                            "Файл запуску є програмою Windows. Почати сесію без запуску гри?",
                            "Почати сесію"))
                        await BeginManualSessionAsync();
                    break;

                case LaunchResult.Failed:
                    await Dialogs.Current.ErrorAsync("Не вдалося запустити гру", path, outcome.Error!);
                    break;

                case LaunchResult.Cancelled:      // the player declined the administrator prompt

                case LaunchResult.NotExecutable:  // the player declined the execute permission
                    break;
            }
        }

        /// <summary> Starts a session by hand for a game that is not launched from the application. </summary>
        [RelayCommand]
        private Task StartSessionAsync() => BeginManualSessionAsync();

        /// <summary> Stops waiting for the launched game; no session was opened yet. </summary>
        [RelayCommand]
        private void CancelLaunch() => GameTracker.Forget(Game.GameId);

        /// <summary>
        /// Ends the running session now. A session that has run longer than allowed cannot end now,
        /// so the editor opens instead to enter its real end.
        /// </summary>
        [RelayCommand]
        private async Task StopSessionAsync()
        {
            if (ActiveSession is not { } session) return;

            // The player ends the session himself, so the tracking must not end it again later
            GameTracker.Forget(session.GameId);

            if (DateTime.Now - session.StartTime > PlaySession.MaxDuration)
            {
                if (await Dialogs.Current.ShowSessionEditorAsync(session, session.GameId, askForEnd: true) != null)
                    await AfterSessionChangeAsync();
                return;
            }

            try
            {
                SessionRepository.Stop(session.PlaySessionId);
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Не вдалося завершити сесію", ex);
                return;
            }

            await AfterSessionChangeAsync();
        }

        /// <summary> Opens the install folder in the file manager. </summary>
        [RelayCommand]
        private Task OpenInstallFolderAsync() => Dialogs.Current.OpenExistingFolderAsync(Game.InstallPath);

        /// <summary> Starts a session by hand (see <see cref="ManualSession.StartAsync"/>) and reloads the page. </summary>
        private async Task BeginManualSessionAsync()
        {
            if (await ManualSession.StartAsync(Game.GameId))
                await AfterSessionChangeAsync();
        }

        /// <summary> Reloads the game (total time, running session) and the sessions tab if it is open. </summary>
        private async Task AfterSessionChangeAsync()
        {
            await ReloadAsync();
            if (IsSessionsTab)
                Sessions.Reload();
        }

        /// <summary> Opens the editor (it saves the game itself) and reloads the page. </summary>
        [RelayCommand]
        private async Task EditAsync()
        {
            var edited = await Dialogs.Current.ShowGameEditorAsync(Game);
            if (edited == null) return;

            await ReloadAsync();
        }

        /// <summary>
        /// Moves the game to the archive after confirmation.
        /// A session in progress blocks archiving, so the player is offered to end it in the same step.
        /// </summary>
        [RelayCommand]
        private async Task ArchiveAsync()
        {
            PlaySession? active;
            try
            {
                active = SessionRepository.GetActive(Game.GameId);
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Помилка архівації гри", ex);
                return;
            }

            if (active != null)
            {
                await ArchiveEndingSessionAsync(active);
                return;
            }

            var confirmed = await Dialogs.Current.ConfirmAsync(
                "Архівування гри",
                $"Перенести «{Game.GameTitle}» в архів?\n" +
                "Гра зникне з бібліотеки та статистики, але її можна відновити в розділі «Архів».",
                "В архів");
            if (!confirmed) return;

            await SetArchivedAsync(true);
        }

        /// <summary> Returns the game from the archive to the library after confirmation. </summary>
        [RelayCommand]
        private async Task RestoreAsync()
        {
            var confirmed = await Dialogs.Current.ConfirmAsync(
                "Відновлення гри",
                $"Повернути «{Game.GameTitle}» в бібліотеку?\n" +
                "Гра знову з'явиться в бібліотеці та статистиці.",
                "Відновити");
            if (!confirmed) return;

            await SetArchivedAsync(false);
        }

        private async Task ArchiveEndingSessionAsync(PlaySession active)
        {
            var confirmed = await Dialogs.Current.ConfirmAsync(
                "Архівування гри",
                $"У «{Game.GameTitle}» триває сесія (з {active.StartTime:dd.MM.yyyy HH:mm}).\n" +
                "Завершити її зараз і перенести гру в архів?\n" +
                "Гра зникне з бібліотеки та статистики, але її можна відновити в розділі «Архів».",
                "Завершити й архівувати");
            if (!confirmed) return;

            try
            {
                GameRepository.Archive(new[] { Game.GameId });
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Помилка архівації гри", ex);
                return;
            }

            BackRequested?.Invoke();
        }

        private async Task SetArchivedAsync(bool archived)
        {
            try
            {
                if (archived)
                    GameRepository.Archive(new[] { Game.GameId });
                else
                    GameRepository.Restore(new[] { Game.GameId });
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Помилка архівації гри", ex);
                return;
            }

            BackRequested?.Invoke();
        }

        /// <summary> Deletes the game after confirmation. Sessions, goals, achievements and DLC are removed by the database. </summary>
        [RelayCommand]
        private async Task DeleteAsync()
        {
            var confirmed = await Dialogs.Current.ConfirmAsync(
                "Видалення гри",
                $"Видалити «{Game.GameTitle}»?\n" +
                "Разом із грою буде видалено її сесії, цілі, досягнення та доповнення. " +
                "Цю дію не можна скасувати.",
                "Видалити");
            if (!confirmed) return;

            try
            {
                GameRepository.Delete(new[] { Game.GameId });
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync("Помилка видалення гри", ex);
                return;
            }

            BackRequested?.Invoke();
        }

        /// <summary> Navigates back to the previous page. </summary>
        [RelayCommand]
        private void GoBack() => BackRequested?.Invoke();

        /// <summary> Shows a plain alert for our own errors and a detailed one for database failures. </summary>
        private static Task ShowErrorAsync(string title, DatabaseException ex) =>
            ex.InnerException == null
                ? Dialogs.Current.AlertAsync(title, ex.Message)
                : Dialogs.Current.ErrorAsync(title, ex.Message, ex);
    }
}