using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Data;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using Game_Catalog.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// Main window ViewModel that manages page navigation.
    /// </summary>
    public partial class MainWindowViewModel : ViewModelBase
    {
        /// <summary> Currently displayed page. </summary>
        [ObservableProperty]
        private ViewModelBase _currentPage;

        /// <summary> The game library page. </summary>
        public GamesListViewModel LibraryPage { get; } = new(isArchive: false);

        /// <summary> The studio management page. </summary>
        public StudioViewModel StudioPage { get; } = new();

        /// <summary> The play sessions page. </summary>
        public SessionsViewModel SessionsPage { get; } = new();

        /// <summary> The goals page. </summary>
        public GoalsViewModel GoalsPage { get; } = new();

        /// <summary> The statistics page. </summary>
        public StatisticsViewModel StatisticsPage { get; } = new();

        /// <summary> The reports page. </summary>
        public ReportsViewModel ReportsPage { get; } = new();

        /// <summary> The archive page. </summary>
        public GamesListViewModel ArchivePage { get; } = new(isArchive: true);

        /// <summary> The dictionaries page. </summary>
        public DictionariesViewModel DictionariesPage { get; } = new();

        /// <summary> The settings page. </summary>
        public SettingsViewModel SettingsPage { get; } = new();

        /// <summary> Sidebar buttons of the main sections, top to bottom. </summary>
        public IReadOnlyList<NavItem> NavItems { get; }

        /// <summary> Sidebar button of the settings, pinned to the bottom. </summary>
        public NavItem SettingsItem { get; }

        /// <summary> True when the sidebar shows captions next to the icons. </summary>
        [ObservableProperty]
        private bool _isSidebarExpanded;

        /// <summary> Icon of the theme toggle: the theme a click switches to. </summary>
        public string ThemeToggleIcon => SettingsPage.SelectedTheme == "Light" ? "🌙" : "☀";

        public MainWindowViewModel()
        {
            _currentPage = LibraryPage;
            _isSidebarExpanded = SettingsService.Current.SidebarExpanded;

            NavItems = new[]
            {
                new NavItem("🎮", "Бібліотека", LibraryPage) { IsActive = true },
                new NavItem("🏢", "Студії", StudioPage),
                new NavItem("⏱", "Сесії", SessionsPage),
                new NavItem("🎯", "Цілі", GoalsPage),
                new NavItem("📊", "Статистика", StatisticsPage),
                new NavItem("📄", "Звіти", ReportsPage),
                new NavItem("📦", "Архів", ArchivePage),
                new NavItem("🏷", "Довідники", DictionariesPage)
            };
            SettingsItem = new NavItem("⚙", "Налаштування", SettingsPage);

            // The theme can also be changed on the settings page: keep the toggle icon in step with it.
            SettingsPage.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SettingsViewModel.SelectedTheme))
                    OnPropertyChanged(nameof(ThemeToggleIcon));
            };

            StudioPage.StudioSelected += studio => NavigateToStudio(studio, StudioPage);
            LibraryPage.GameSelected += game => NavigateToGame(game, LibraryPage);
            ArchivePage.GameSelected += game => NavigateToGame(game, ArchivePage);
            StatisticsPage.GameSelected += gameId => OpenGame(gameId, StatisticsPage);
            StatisticsPage.StudioSelected += studioId => OpenStudio(studioId, StatisticsPage);
            SettingsPage.GameSelected += gameId => OpenGame(gameId, SettingsPage);

            // The tracking runs for the whole application, so its questions come from here, wherever the player is
            GameTracker.SessionStarted += gameId => _ = OfferPlayingAfterLaunchAsync(gameId);
            GameTracker.LaunchTimedOut += gameId => _ = OfferManualSessionAsync(gameId);
            GameTracker.Failed += (title, ex) => _ = Dialogs.Current.ErrorAsync(title, ex.Message, ex);
        }

        /// <summary> Raised when the application cannot continue and the window must close. </summary>
        public event Action? CloseRequested;

        /// <summary>
        /// A session never outlives the application, so the sessions in progress end when it exits.
        /// Returns false if the player chose to stay or the sessions could not be ended.
        /// </summary>
        public async Task<bool> ConfirmExitAsync()
        {
            List<PlaySession> active;
            try
            {
                active = SessionRepository.GetAllActive();
            }
            catch (DatabaseException)
            {
                // Nothing can be ended without the database; do not hold the exit.
                return true;
            }
            if (active.Count == 0) return true;

            var list = string.Join("\n", active.Select(s => $"• {s.GameTitle} (з {s.StartTime:dd.MM HH:mm})"));
            var stop = await Dialogs.Current.ConfirmAsync("Сесія ще триває",
                $"Не завершено:\n{list}\n\nПісля виходу сесію буде завершено.",
                "Завершити й вийти", "Залишитися");
            if (!stop) return false;

            try
            {
                SessionRepository.StopAll();
            }
            catch (DatabaseException ex)
            {
                await Dialogs.Current.AlertAsync("Не вдалося завершити сесію", ex.Message);
                return false;
            }

            // StopAll leaves sessions longer than the limit open: their real end has to be entered by hand.
            var tooLong = active.Where(s => DateTime.Now - s.StartTime > PlaySession.MaxDuration).ToList();
            if (tooLong.Count > 0)
            {
                var longList = string.Join("\n", tooLong.Select(s => $"• {s.GameTitle} (з {s.StartTime:dd.MM HH:mm})"));
                await Dialogs.Current.AlertAsync("Деякі сесії не завершено",
                    $"Ці сесії тривають понад {PlaySession.MaxDuration.Days} діб, тому завершити їх зараз не можна:\n{longList}\n\n" +
                    "Під час наступного запуску буде запропоновано вказати їх фактичне завершення.");
            }
            return true;
        }

        /// <summary> Creates the database if needed and shows the first page. Called once after the window is loaded. </summary>
        public void Start()
        {
            MediaStore.ClearTemp();

            try { DatabaseInitializer.Initialize(); }
            catch (Exception ex)
            {
                _ = FailStartAsync(ex);
                return;
            }

            CurrentPage.OnNavigatedTo();
            _ = EndSessionsLeftOpenAsync();
        }

        /// <summary>
        /// A session never outlives the application, so the sessions still open at the start were left by a crash
        /// or a power cut. They end at the last moment the previous run was alive; a session that cannot end then
        /// (the moment is unknown or the session would break the length limit) gets its end entered by hand.
        /// Only then the heartbeat starts, since it overwrites that moment.
        /// </summary>
        private async Task EndSessionsLeftOpenAsync()
        {
            var lastAlive = SessionHeartbeat.ReadLast();

            List<PlaySession> open;
            try
            {
                open = SessionRepository.GetAllActive();
            }
            catch (DatabaseException ex)
            {
                SessionHeartbeat.Start();
                await Dialogs.Current.ErrorAsync("Не вдалося завершити сесії попереднього запуску", ex.Message, ex);
                return;
            }

            var ended = new List<PlaySession>();
            var byHand = new List<PlaySession>();
            foreach (var session in open)
            {
                if (lastAlive is { } at && at > session.StartTime && at - session.StartTime <= PlaySession.MaxDuration)
                {
                    try
                    {
                        SessionRepository.EndAt(session.PlaySessionId, at);
                        ended.Add(session);
                        continue;
                    }
                    catch (DatabaseException)
                    {
                        // Left to the player below
                    }
                }
                byHand.Add(session);
            }
            SessionHeartbeat.Start();
            if (open.Count == 0) return;

            static string ListOf(IEnumerable<PlaySession> sessions) =>
                string.Join("\n", sessions.Select(s => $"• {s.GameTitle} (з {s.StartTime:dd.MM HH:mm})"));

            if (ended.Count > 0)
                await Dialogs.Current.AlertAsync("Сесії попереднього запуску завершено",
                    "Минулого разу застосунок закрився, не завершивши сесії. " +
                    $"Їх завершено моментом, коли він востаннє працював ({lastAlive:dd.MM HH:mm}):\n{ListOf(ended)}");

            if (byHand.Count > 0)
            {
                await Dialogs.Current.AlertAsync("Вкажіть завершення сесій",
                    $"Минулого разу застосунок закрився, не завершивши сесії, і невідомо, коли їх завершено:\n{ListOf(byHand)}\n\n" +
                    "Вкажіть фактичний час завершення кожної.");
                foreach (var session in byHand)
                    await Dialogs.Current.ShowSessionEditorAsync(session, session.GameId, askForEnd: true);
            }

            CurrentPage.OnNavigatedTo();
        }

        private async Task FailStartAsync(Exception ex)
        {
            await Dialogs.Current.ErrorAsync("Помилка бази даних",
                "Не вдалося ініціалізувати або прочитати базу даних. Застосунок буде закрито.", ex);
            CloseRequested?.Invoke();
        }

        /// <summary> Disposes the previous page when navigating away from it. </summary>
        partial void OnCurrentPageChanging(ViewModelBase value)
        {
            if (CurrentPage is IDisposable disposable && !ReferenceEquals(CurrentPage, value))
                disposable.Dispose();
        }

        /// <summary> Lets the page that was just shown load its data. </summary>
        partial void OnCurrentPageChanged(ViewModelBase value) => value.OnNavigatedTo();

        /// <summary> Remembers the chosen sidebar mode between application runs. </summary>
        partial void OnIsSidebarExpandedChanged(bool value)
        {
            SettingsService.Current.SidebarExpanded = value;
            SettingsService.Save();
        }

        /// <summary> Switches the sidebar between the narrow (icons only) and the wide mode. </summary>
        [RelayCommand]
        private void ToggleSidebar() => IsSidebarExpanded = !IsSidebarExpanded;

        /// <summary> Makes the interface one scale step larger. </summary>
        [RelayCommand]
        private void ZoomIn() => UiScale.StepUp();

        /// <summary> Makes the interface one scale step smaller. </summary>
        [RelayCommand]
        private void ZoomOut() => UiScale.StepDown();

        /// <summary> Returns the interface to 100 %. </summary>
        [RelayCommand]
        private void ZoomReset() => UiScale.Reset();

        /// <summary> Switches between the dark and the light theme. The settings page applies and saves it. </summary>
        [RelayCommand]
        private void ToggleTheme() =>
            SettingsPage.SelectedTheme = SettingsPage.SelectedTheme == "Light" ? "Dark" : "Light";

        /// <summary>
        /// Navigates to the page of a sidebar section and marks that section as active.
        /// Details pages are opened from a section, so they keep its button highlighted.
        /// </summary>
        /// <param name="page">Target page ViewModel.</param>
        [RelayCommand]
        private void NavigateTo(ViewModelBase page)
        {
            CurrentPage = page;

            foreach (var item in NavItems)
                item.IsActive = ReferenceEquals(item.Page, page);
            SettingsItem.IsActive = ReferenceEquals(SettingsItem.Page, page);
        }

        /// <summary> The launched game was found running: offers to mark it as being played, then refreshes its page. </summary>
        private static async Task OfferPlayingAfterLaunchAsync(int gameId)
        {
            await GameStatusRules.OfferPlayingAsync(gameId);
            GameTracker.NotifyChanged(gameId);
        }

        /// <summary> A game launched from the application was not found running in time: offers to time it by hand. </summary>
        private static async Task OfferManualSessionAsync(int gameId)
        {
            string title;
            try
            {
                title = GameRepository.GetById(gameId)?.GameTitle ?? string.Empty;
            }
            catch (DatabaseException)
            {
                title = string.Empty;
            }

            var message = $"Не вдалося виявити запущену гру «{title}», тому сесію не розпочато. Почати сесію вручну?";
            if (!OperatingSystem.IsWindows())
                message += "\n\nНа Linux автовідстеження працює в тестовому режимі: ігри, запущені через Proton, можуть не визначатися.";

            if (await Dialogs.Current.ConfirmAsync("Гру не виявлено", message, "Почати сесію")
                && await ManualSession.StartAsync(gameId))
                GameTracker.NotifyChanged(gameId);
        }

        /// <summary> Navigates to the game details page. "Back" returns to the page the user came from. </summary>
        public void NavigateToGame(Game game, ViewModelBase backPage)
        {
            var detailVm = new GameDetailsViewModel(game);
            detailVm.BackRequested += () => CurrentPage = backPage;
            CurrentPage = detailVm;
        }

        /// <summary>
        /// Opens the details of a game known only by its id.
        /// Reloads the back page instead when the game no longer exists.
        /// </summary>
        private void OpenGame(int gameId, ViewModelBase backPage)
        {
            Game? game;
            try
            {
                game = GameRepository.GetById(gameId);
            }
            catch (DatabaseException ex)
            {
                _ = Dialogs.Current.ErrorAsync("Помилка завантаження гри", ex.Message, ex);
                return;
            }

            if (game == null)
            {
                backPage.OnNavigatedTo();
                return;
            }

            NavigateToGame(game, backPage);
        }

        /// <summary>
        /// Opens the details of a studio known only by its id.
        /// Reloads the back page instead when the studio no longer exists.
        /// </summary>
        private void OpenStudio(int studioId, ViewModelBase backPage)
        {
            Studio? studio;
            try
            {
                studio = StudioRepository.GetById(studioId);
            }
            catch (DatabaseException ex)
            {
                _ = Dialogs.Current.ErrorAsync("Помилка завантаження студії", ex.Message, ex);
                return;
            }

            if (studio == null)
            {
                backPage.OnNavigatedTo();
                return;
            }

            NavigateToStudio(studio, backPage);
        }

        /// <summary> Navigates to the studio details page. "Back" returns to the page the user came from. </summary>
        public void NavigateToStudio(Studio studio, ViewModelBase backPage)
        {
            var detailVm = new StudioDetailsViewModel(studio);
            detailVm.BackRequested += () => CurrentPage = backPage;
            detailVm.GameSelected += gameId => OpenGame(gameId, detailVm);
            CurrentPage = detailVm;
        }
    }
}
