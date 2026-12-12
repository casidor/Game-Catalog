using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DatabaseException = Game_Catalog.Data.DatabaseException;

namespace Game_Catalog.ViewModels
{
    /// <summary> Pages of the import dialog, in the order they follow each other. </summary>
    public enum SteamImportPage { Loading, List, Importing, Summary }

    /// <summary>
    /// Dialog that imports the Steam library: loads the games with what will be done with each,
    /// lets the player choose them, imports the chosen ones and shows what happened.
    /// </summary>
    /// <summary> One total of a finished import: what was done and with how many games. </summary>
    public sealed record ImportSummaryRow(string Label, int Count);

    public partial class SteamImportViewModel : ViewModelBase
    {
        /// <summary> How many covers are downloaded at once; the list can hold hundreds of games. </summary>
        private const int ThumbnailParallelism = 4;

        private List<SteamImportRow> _all = new();
        private CancellationTokenSource? _importCts;

        /// <summary> Rows shown by the search; choosable games first, both parts by name. </summary>
        public ObservableCollection<SteamImportRow> Rows { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsLoadingPage), nameof(IsListPage), nameof(IsImportingPage), nameof(IsSummaryPage))]
        private SteamImportPage _page = SteamImportPage.Loading;

        public bool IsLoadingPage => Page == SteamImportPage.Loading;
        public bool IsListPage => Page == SteamImportPage.List;
        public bool IsImportingPage => Page == SteamImportPage.Importing;
        public bool IsSummaryPage => Page == SteamImportPage.Summary;

        /// <summary> Why the library could not be loaded; null while loading or when it was loaded. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasLoadError))]
        private string? _loadError;

        public bool HasLoadError => LoadError != null;

        [ObservableProperty]
        private string _searchText = string.Empty;

        public int SelectableCount => _all.Count(r => r.IsSelectable);
        public int CheckedCount => _all.Count(r => r.IsChecked);
        public string CountText => $"Вибрано {CheckedCount} з {SelectableCount}";
        public string ImportButtonText => $"Імпортувати ({CheckedCount})";

        /// <summary> True when every game that can be chosen is chosen; setting it checks or unchecks all of them. </summary>
        public bool IsAllChecked
        {
            get => SelectableCount > 0 && CheckedCount == SelectableCount;
            set
            {
                foreach (var row in _all.Where(r => r.IsSelectable))
                    row.IsChecked = value;
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ProgressText))]
        private int _doneCount;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ProgressText))]
        private int _totalCount;

        public string ProgressText => $"Імпорт {Math.Min(DoneCount + 1, TotalCount)} з {TotalCount}…";

        /// <summary> True after the stop was asked, until the current game is finished. </summary>
        [ObservableProperty]
        private bool _isStopping;

        /// <summary> Heading of the summary: finished, or stopped before all chosen games were done. </summary>
        [ObservableProperty]
        private string _summaryTitle = string.Empty;

        /// <summary> Totals of the import; rows of what did not happen are left out, except imported and linked. </summary>
        public ObservableCollection<ImportSummaryRow> SummaryRows { get; } = new();

        /// <summary> True when no Steam client was found on this computer, so no install folders were set. </summary>
        [ObservableProperty]
        private bool _isSteamClientMissing;

        public ObservableCollection<string> SummaryDetails { get; } = new();

        public bool HasSummaryDetails => SummaryDetails.Count > 0;

        /// <summary> True when any game was imported or linked, so the library has to be read again. </summary>
        public bool LibraryChanged { get; private set; }

        public event Action? CloseRequested;

        /// <summary>
        /// Opens the game editor for a Steam game that IGDB does not know, with the Steam link already set.
        /// The editor saves the game itself; the row is then marked as added.
        /// </summary>
        [RelayCommand]
        private async Task AddByHandAsync(SteamImportRow row)
        {
            if (!row.CanAddByHand) return;

            var game = await Dialogs.Current.ShowSteamGameEditorAsync(row.Candidate.Game, row.Candidate.Status);
            if (game == null) return;

            row.MarkAdded();
            LibraryChanged = true;
        }

        /// <summary> Loads the library; called once the window is shown. </summary>
        public Task StartAsync() => LoadAsync();

        partial void OnSearchTextChanged(string value) => ApplySearch();

        [RelayCommand]
        private async Task LoadAsync()
        {
            Page = SteamImportPage.Loading;
            LoadError = null;

            IReadOnlyList<SteamImportCandidate> candidates;
            try
            {
                candidates = await SteamImportService.PrepareAsync();
            }
            catch (Exception ex) when (ex is SteamException or IgdbException or DatabaseException)
            {
                LoadError = ex.Message;
                return;
            }

            _all = candidates
                .Select(c => new SteamImportRow(c))
                .OrderBy(r => r.IsSelectable ? 0 : 1)
                .ToList();
            foreach (var row in _all)
                row.CheckedChanged += OnRowCheckedChanged;

            ApplySearch();
            OnRowCheckedChanged();
            Page = SteamImportPage.List;

            await LoadThumbnailsAsync(_all);
        }

        /// <summary> Downloads the covers a few at a time; the rows are usable while they load. </summary>
        private static async Task LoadThumbnailsAsync(IReadOnlyList<SteamImportRow> rows)
        {
            using var gate = new SemaphoreSlim(ThumbnailParallelism);
            await Task.WhenAll(rows.Select(async row =>
            {
                await gate.WaitAsync();
                try { await row.LoadThumbnailAsync(); }
                finally { gate.Release(); }
            }));
        }

        /// <summary> Shows the rows whose name contains the search text; the choice of hidden rows is kept. </summary>
        private void ApplySearch()
        {
            var text = SearchText.Trim();
            Rows.Clear();
            foreach (var row in _all.Where(r =>
                         text.Length == 0 || r.Candidate.Game.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
                Rows.Add(row);
        }

        private void OnRowCheckedChanged()
        {
            OnPropertyChanged(nameof(CheckedCount));
            OnPropertyChanged(nameof(CountText));
            OnPropertyChanged(nameof(ImportButtonText));
            OnPropertyChanged(nameof(IsAllChecked));
            ImportCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand(CanExecute = nameof(CanImport))]
        private async Task ImportAsync()
        {
            var chosen = _all.Where(r => r.IsChecked).Select(r => r.Candidate).ToList();

            TotalCount = chosen.Count;
            DoneCount = 0;
            IsStopping = false;
            Page = SteamImportPage.Importing;

            _importCts = new CancellationTokenSource();
            var progress = new Progress<int>(done => DoneCount = done);
            var summary = await SteamImportService.ImportAsync(chosen, progress, _importCts.Token);
            _importCts.Dispose();
            _importCts = null;

            LibraryChanged = summary.Imported + summary.Linked > 0;
            ShowSummary(summary);
        }

        private bool CanImport() => CheckedCount > 0;

        private void ShowSummary(SteamImportSummary summary)
        {
            SummaryTitle = summary.NotDone > 0 ? "Імпорт зупинено" : "Імпорт завершено";

            SummaryRows.Clear();
            SummaryRows.Add(new("Імпортовано", summary.Imported));
            SummaryRows.Add(new("Прив'язано", summary.Linked));
            if (summary.FoldersSet > 0) SummaryRows.Add(new("Теку встановлення вказано", summary.FoldersSet));
            if (summary.Skipped.Count > 0) SummaryRows.Add(new("Пропущено", summary.Skipped.Count));
            if (summary.NotDone > 0) SummaryRows.Add(new("Не імпортовано після зупинки", summary.NotDone));
            IsSteamClientMissing = !summary.SteamClientFound;

            SummaryDetails.Clear();
            foreach (var line in summary.Skipped)
                SummaryDetails.Add(line);
            foreach (var name in summary.WithoutImages)
                SummaryDetails.Add($"«{name}»: гру додано, але частину зображень не вдалося завантажити.");
            OnPropertyChanged(nameof(HasSummaryDetails));

            Page = SteamImportPage.Summary;
        }

        /// <summary> Asks the import to stop after the current game. </summary>
        [RelayCommand]
        private void Stop()
        {
            if (_importCts == null) return;
            IsStopping = true;
            _importCts.Cancel();
        }

        /// <summary> Closes the dialog; during the import it only asks it to stop, so no game is left half saved. </summary>
        [RelayCommand]
        private void Close()
        {
            if (IsImportingPage)
            {
                Stop();
                return;
            }
            CloseRequested?.Invoke();
        }

        /// <summary> True when the window may close now: not while a game is being written. </summary>
        public bool CanCloseNow => !IsImportingPage;
    }
}
