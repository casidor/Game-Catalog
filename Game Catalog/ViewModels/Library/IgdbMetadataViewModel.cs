using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using Game_Catalog.Services;
using Game_Catalog.Validation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using DatabaseException = Game_Catalog.Data.DatabaseException;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// Dialog that takes metadata from IGDB for the game editor.
    /// Search page: find the game. Comparison page: choose, field by field, between the form and IGDB.
    /// Nothing is saved here; the chosen values go to the form, and the editor saves them with the game.
    /// </summary>
    public partial class IgdbMetadataViewModel : ViewModelBase
    {
        private readonly IgdbMetadataRequest _request;

        /// <summary> Grows with every request; a response for an older one is dropped, since requests cannot be cancelled. </summary>
        private int _requestVersion;

        /// <summary> The game shown on the comparison page. </summary>
        private IgdbGameData? _game;

        /// <summary> All fields IGDB would change, including those filled without asking because the form had them empty. </summary>
        private readonly List<MetadataFieldRow> _changes = new();

        public ObservableCollection<IgdbResultRow> Results { get; } = new();

        /// <summary> Fields shown on the comparison page: only those with a different value in the form. </summary>
        public ObservableCollection<MetadataFieldRow> Fields { get; } = new();

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
        private string _query;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ChooseCommand))]
        private IgdbResultRow? _selectedResult;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsSearchPage))]
        private bool _isComparePage;

        public bool IsSearchPage => !IsComparePage;

        /// <summary> True while a request runs; choosing and applying wait for it. </summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ChooseCommand), nameof(ApplyCommand))]
        private bool _isBusy;

        /// <summary> Progress, "nothing found" or an error on the search page; null when the results speak for themselves. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasStatus))]
        private string? _statusText;

        public bool HasStatus => StatusText != null;

        /// <summary> True when IGDB has nothing different from the form. </summary>
        [ObservableProperty]
        private bool _isUpToDate;

        /// <summary> Values to apply to the form; null if cancelled. </summary>
        public IgdbMetadataResult? Result { get; private set; }

        public event Action? CloseRequested;

        public IgdbMetadataViewModel(IgdbMetadataRequest request)
        {
            _request = request;
            _query = request.Title.Trim();
        }

        /// <summary> Opens the known game right away, or searches by the title from the form. </summary>
        public Task StartAsync() =>
            long.TryParse(_request.IgdbId, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                ? OpenGameAsync(id)
                : SearchAsync();

        [RelayCommand(CanExecute = nameof(CanSearch))]
        private async Task SearchAsync()
        {
            var text = Query.Trim();
            if (text.Length == 0) return;

            var version = ++_requestVersion;
            IsComparePage = false;
            Results.Clear();
            SelectedResult = null;
            IsBusy = true;
            StatusText = "Пошук…";

            try
            {
                var found = await IgdbService.SearchAsync(text);
                if (version != _requestVersion) return;

                var ids = found.Select(r => ToIgdbId(r.Id)).ToList();
                var taken = GameRepository.GetTitlesByIgdbIds(ids);

                foreach (var result in found)
                {
                    var igdbId = ToIgdbId(result.Id);
                    // The game being edited may use this IGDB game itself
                    var takenBy = igdbId != _request.IgdbId && taken.TryGetValue(igdbId, out var title) ? title : null;
                    var row = new IgdbResultRow(result, takenBy);
                    Results.Add(row);
                    _ = row.LoadThumbnailAsync();
                }

                StatusText = Results.Count == 0 ? "Нічого не знайдено. Спробуйте іншу назву." : null;
            }
            catch (Exception ex) when (ex is IgdbException or DatabaseException)
            {
                if (version == _requestVersion) StatusText = ex.Message;
            }
            finally
            {
                if (version == _requestVersion) IsBusy = false;
            }
        }

        private bool CanSearch() => !string.IsNullOrWhiteSpace(Query);

        /// <summary> Opens the selected game on the comparison page. </summary>
        [RelayCommand(CanExecute = nameof(CanChoose))]
        private Task ChooseAsync() => OpenGameAsync(SelectedResult!.Result.Id);

        private bool CanChoose() => SelectedResult is { IsTaken: false } && !IsBusy;

        /// <summary> Returns to the search, for the case when the game was chosen by mistake. </summary>
        [RelayCommand]
        private Task SearchAnotherAsync()
        {
            IsComparePage = false;
            return Results.Count == 0 ? SearchAsync() : Task.CompletedTask;
        }

        [RelayCommand(CanExecute = nameof(CanApply))]
        private void Apply()
        {
            var game = _game!;
            var link = new ExternalLink
            {
                ExternalId = ToIgdbId(game.Id),
                PageUrl = game.Url,
                LastSyncedAt = DateTime.Now
            };

            Result = new IgdbMetadataResult(link,
                Chosen(MetadataField.Title),
                Chosen(MetadataField.Year) != null ? game.Year : null,
                Chosen(MetadataField.Description));
            CloseRequested?.Invoke();
        }

        private bool CanApply() => _game != null && !IsBusy;

        [RelayCommand]
        private void Cancel()
        {
            Result = null;
            CloseRequested?.Invoke();
        }

        private async Task OpenGameAsync(long id)
        {
            var version = ++_requestVersion;
            IsBusy = true;
            StatusText = "Завантаження…";

            try
            {
                var game = await IgdbService.GetGameAsync(id);
                if (version != _requestVersion) return;

                StatusText = null;
                ShowComparison(game);
            }
            catch (IgdbException ex)
            {
                if (version == _requestVersion) StatusText = ex.Message;
            }
            finally
            {
                if (version == _requestVersion) IsBusy = false;
            }
        }

        /// <summary>
        /// Collects the fields IGDB would change. Empty fields of the form are filled without asking;
        /// the page is shown only for fields where the form has a different value.
        /// If there is nothing to ask, the result is applied at once, unless nothing changes at all.
        /// </summary>
        private void ShowComparison(IgdbGameData game)
        {
            _game = game;
            _changes.Clear();
            Fields.Clear();

            AddChange(MetadataField.Title, "Назва", _request.Title, game.Name);
            AddChange(MetadataField.Year, "Рік випуску",
                _request.Year?.ToString(CultureInfo.InvariantCulture), game.Year?.ToString(CultureInfo.InvariantCulture));
            // A longer description would not pass the form, so it is shortened before the comparison
            AddChange(MetadataField.Description, "Опис", _request.Description,
                TextRules.Shorten(TextRules.NormalizeFree(game.Summary), AddGameViewModel.DescriptionMaxLength));

            ApplyCommand.NotifyCanExecuteChanged();
            var sameGame = ToIgdbId(game.Id) == _request.IgdbId;

            if (Fields.Count == 0 && (_changes.Count > 0 || !sameGame))
            {
                Apply();
                return;
            }

            IsUpToDate = Fields.Count == 0;
            IsComparePage = true;
        }

        /// <summary> Adds the field if IGDB has a value for it that differs from the form; IGDB never empties a field. </summary>
        private void AddChange(MetadataField field, string label, string? current, string? value)
        {
            current = current?.Trim() ?? string.Empty;
            value = value?.Trim() ?? string.Empty;
            if (value.Length == 0 || value == current) return;

            var row = new MetadataFieldRow(field, label, current, value);
            _changes.Add(row);
            if (current.Length > 0)
                Fields.Add(row);
        }

        /// <summary> The value from IGDB if it is chosen for the field, otherwise null. </summary>
        private string? Chosen(MetadataField field) =>
            _changes.FirstOrDefault(c => c.Field == field && c.UseNew)?.NewValue;

        private static string ToIgdbId(long id) => id.ToString(CultureInfo.InvariantCulture);
    }
}
