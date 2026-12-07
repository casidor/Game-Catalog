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

        public ObservableCollection<IgdbResultRow> Results { get; } = new();

        /// <summary> Single-value fields where IGDB has a different value. </summary>
        public ObservableCollection<MetadataFieldRow> Fields { get; } = new();

        /// <summary> Lists where IGDB offers items the form does not have. </summary>
        public ObservableCollection<MetadataListRow> Lists { get; } = new();

        /// <summary> The developer studio, or null if IGDB names none other than the one in the form. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasStudioRow))]
        private MetadataStudioRow? _studioRow;

        public bool HasStudioRow => StudioRow != null;

        /// <summary> Cover and background offered by IGDB, on their own tab. </summary>
        public ObservableCollection<MetadataImageRow> Images { get; } = new();

        /// <summary> Selected tab of the comparison page: 0 = data, 1 = media. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsDataTab), nameof(IsMediaTab))]
        private int _compareTabIndex;

        public bool IsDataTab => CompareTabIndex == 0;
        public bool IsMediaTab => CompareTabIndex == 1;

        /// <summary> True when IGDB has pictures; otherwise there is no media tab. </summary>
        public bool HasMedia => Images.Count > 0;

        /// <summary> Progress or an error of downloading the chosen images. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasApplyStatus))]
        private string? _applyStatus;

        public bool HasApplyStatus => ApplyStatus != null;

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

        /// <summary>
        /// Opens the known game right away. Otherwise lists the DLC of the main game for a DLC,
        /// or searches by the title from the form.
        /// </summary>
        public Task StartAsync()
        {
            if (TryParseId(_request.IgdbId, out var id))
                return OpenGameAsync(id);
            if (TryParseId(_request.ParentIgdbId, out var parentId))
                return ListDlcsAsync(parentId);
            return SearchAsync();
        }

        /// <summary>
        /// Shows the DLC of the main game in IGDB, so the title need not be typed.
        /// If IGDB knows none, falls back to the search by title.
        /// </summary>
        private async Task ListDlcsAsync(long parentId)
        {
            var version = ++_requestVersion;
            IsBusy = true;
            StatusText = "Пошук доповнень…";

            try
            {
                var found = await IgdbService.FindDlcsAsync(parentId);
                if (version != _requestVersion) return;

                if (found.Count == 0)
                {
                    IsBusy = false;
                    await SearchAsync();
                    return;
                }
                ShowResults(found);
                StatusText = null;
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

                ShowResults(found);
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

        /// <summary> Fills the list and marks the games already used by other library games. </summary>
        private void ShowResults(IReadOnlyList<IgdbSearchResult> found)
        {
            Results.Clear();
            SelectedResult = null;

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
        }

        private static bool TryParseId(string? text, out long id) =>
            long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id);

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

        /// <summary>
        /// Downloads the chosen images to temporary files and returns everything chosen to the editor.
        /// If a download fails, the dialog stays open with the error.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanApply))]
        private async Task ApplyAsync()
        {
            var game = _game!;
            var coverId = Images.FirstOrDefault(i => i.Label == CoverLabel)?.Chosen();
            var backgroundId = Images.FirstOrDefault(i => i.Label == BackgroundLabel)?.Chosen();
            string? cover = null, background = null;

            if (coverId != null || backgroundId != null)
            {
                IsBusy = true;
                ApplyStatus = "Завантаження зображень…";
                try
                {
                    if (coverId != null)
                        cover = await ImageDownloader.DownloadAsync(IgdbService.CoverUrl(coverId));
                    if (backgroundId != null)
                        background = await ImageDownloader.DownloadAsync(IgdbService.BackgroundUrl(backgroundId));
                }
                catch (InvalidOperationException ex)
                {
                    ApplyStatus = ex.Message;
                    return;
                }
                finally
                {
                    IsBusy = false;
                }
                ApplyStatus = null;
            }

            var link = new ExternalLink
            {
                ExternalId = ToIgdbId(game.Id),
                PageUrl = game.Url,
                LastSyncedAt = DateTime.Now
            };

            Result = new IgdbMetadataResult(link,
                Chosen(MetadataField.Title),
                Chosen(MetadataField.Year) != null ? game.Year : null,
                Chosen(MetadataField.Description),
                ChosenList(GenresLabel),
                ChosenList(PlatformsLabel),
                ChosenList(TagsLabel),
                StudioRow?.Chosen()?.StudioId,
                cover,
                background);
            CloseRequested?.Invoke();
        }

        private bool CanApply() => _game != null && !IsBusy;

        /// <summary>
        /// Opens the studio editor filled in from IGDB and adds the studio to the studios.
        /// It is added at once, like the studio added from the game editor, and then chosen in the row.
        /// </summary>
        [RelayCommand]
        private async Task AddStudioAsync(StudioOption option)
        {
            var developer = option.Developer;
            var draft = new Studio
            {
                StudioName = developer.Name,
                FoundationYear = developer.FoundationYear,
                Country = developer.Country ?? string.Empty,
                Website = developer.Website ?? string.Empty
            };

            var studio = await Dialogs.Current.ShowStudioEditorAsync(draft);
            if (studio == null) return;

            try
            {
                StudioRepository.Insert(studio);
            }
            catch (DatabaseException ex)
            {
                await Dialogs.Current.AlertAsync("Помилка збереження студії", ex.Message);
                return;
            }

            option.Studio = studio;
            foreach (var other in StudioRow!.Options)
                other.IsSelected = other == option;
            StudioRow.UseCurrent = false;
        }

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

                ShowComparison(game);
                StatusText = null;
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

        private const string GenresLabel = "Жанри";
        private const string PlatformsLabel = "Платформи";
        private const string TagsLabel = "Теги";
        private const string CoverLabel = "Обкладинка";
        private const string BackgroundLabel = "Фон";

        /// <summary>
        /// Fills the comparison page with what IGDB would change.
        /// Found genres and tags are checked; new dictionary items and all platforms wait for the user.
        /// </summary>
        private void ShowComparison(IgdbGameData game)
        {
            // Read before changing anything, so a database error leaves the page as it was
            var genres = GenreRepository.GetAll().Select(g => new MetadataItem(g.GenreId, g.GenreName)).ToList();
            var platforms = PlatformRepository.GetAll().Select(p => new MetadataItem(p.PlatformId, p.PlatformName)).ToList();
            var tags = TagRepository.GetAll().Select(t => new MetadataItem(t.TagId, t.TagName)).ToList();
            var studios = StudioRepository.GetAll(new StudioFilter());

            _game = game;
            Fields.Clear();
            Lists.Clear();

            AddField(MetadataField.Title, "Назва", _request.Title, game.Name);
            AddField(MetadataField.Year, "Рік випуску",
                _request.Year?.ToString(CultureInfo.InvariantCulture), game.Year?.ToString(CultureInfo.InvariantCulture));
            // A longer description would not pass the form, so it is shortened before the comparison
            AddField(MetadataField.Description, "Опис", _request.Description,
                TextRules.Shorten(TextRules.NormalizeFree(game.Summary), AddGameViewModel.DescriptionMaxLength));

            AddList(GenresLabel, _request.Genres, game.Genres, genres, "(новий)", checkFound: true);
            AddList(PlatformsLabel, _request.Platforms, game.Platforms, platforms, "(нова)", checkFound: false);
            AddList(TagsLabel, _request.Tags, game.Tags, tags, "(новий)", checkFound: true);
            StudioRow = BuildStudioRow(game.Developers, studios);
            BuildImageRows(game);

            IsUpToDate = Fields.Count == 0 && Lists.Count == 0 && StudioRow == null;
            CompareTabIndex = 0;
            ApplyStatus = null;
            ApplyCommand.NotifyCanExecuteChanged();
            IsComparePage = true;
        }

        /// <summary> Adds the field if IGDB has a value for it that differs from the form; IGDB never empties a field. </summary>
        private void AddField(MetadataField field, string label, string? current, string? value)
        {
            current = current?.Trim() ?? string.Empty;
            value = value?.Trim() ?? string.Empty;
            if (value.Length == 0 || value == current) return;

            Fields.Add(new MetadataFieldRow(field, label, current, value));
        }

        /// <summary>
        /// Adds the list if IGDB names items the form does not have.
        /// A name is looked up in the dictionary ignoring case; an item missing there is offered as a new one.
        /// </summary>
        private void AddList(string label, IReadOnlyList<MetadataItem>? current, IReadOnlyList<string> names,
            IReadOnlyList<MetadataItem> dictionary, string newMark, bool checkFound)
        {
            if (current == null) return;

            var byName = dictionary
                .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var currentIds = current.Select(c => c.Id).ToHashSet();

            var offered = new List<MetadataOption>();
            foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (byName.TryGetValue(name, out var found))
                {
                    if (!currentIds.Contains(found.Id))
                        offered.Add(new MetadataOption(found, found.Name, checkFound));
                }
                else
                {
                    offered.Add(new MetadataOption(new MetadataItem(null, name), $"{name} {newMark}", false));
                }
            }
            if (offered.Count == 0) return;

            var kept = current.Select(c => new MetadataOption(c, c.Name, true)).ToList();
            Lists.Add(new MetadataListRow(label, kept, offered));
        }

        /// <summary>
        /// The studio row, if IGDB names a developer other than the studio in the form.
        /// A developer is looked up among the studios by name ignoring case; a missing one is offered to add.
        /// </summary>
        private MetadataStudioRow? BuildStudioRow(IReadOnlyList<IgdbDeveloper> developers, IReadOnlyList<Studio> studios)
        {
            var options = new List<StudioOption>();
            foreach (var developer in developers)
            {
                var studio = studios.FirstOrDefault(s =>
                    string.Equals(s.StudioName, developer.Name, StringComparison.OrdinalIgnoreCase));
                if (studio != null && studio.StudioId == _request.Studio?.StudioId) continue;
                options.Add(new StudioOption(developer, studio));
            }
            return options.Count == 0 ? null : new MetadataStudioRow(_request.Studio, options);
        }

        /// <summary>
        /// Rows of the media tab. IGDB pictures are preferred, except when the metadata comes again
        /// from the same IGDB game and the form already has an image: it is most likely that very picture.
        /// </summary>
        private void BuildImageRows(IgdbGameData game)
        {
            Images.Clear();
            var sameGame = ToIgdbId(game.Id) == _request.IgdbId;

            if (game.CoverImageId != null)
                AddImageRow(CoverLabel, _request.CoverPath, new[] { game.CoverImageId }, sameGame,
                    96, 136, IgdbService.LoadCoverThumbnailAsync);

            if (_request.HasBackground && game.BackgroundImageIds.Count > 0)
                AddImageRow(BackgroundLabel, _request.BackgroundPath, game.BackgroundImageIds, sameGame,
                    144, 81, IgdbService.LoadBackgroundThumbnailAsync);

            OnPropertyChanged(nameof(HasMedia));
        }

        private void AddImageRow(string label, string currentPath, IReadOnlyList<string> imageIds, bool keepCurrent,
            double width, double height, Func<string, Task<Avalonia.Media.Imaging.Bitmap?>> load)
        {
            var fromIgdb = imageIds.Select(id => ImageOption.FromIgdb(id, load)).ToList();
            Images.Add(new MetadataImageRow(label, ImageOption.FromForm(currentPath), fromIgdb, keepCurrent, width, height));
        }

        /// <summary> The value from IGDB if it is chosen for the field, otherwise null. </summary>
        private string? Chosen(MetadataField field) =>
            Fields.FirstOrDefault(f => f.Field == field && f.UseNew)?.NewValue;

        /// <summary> The new selection of the list, or null if IGDB had nothing to add to it. </summary>
        private IReadOnlyList<MetadataItem>? ChosenList(string label) =>
            Lists.FirstOrDefault(l => l.Label == label)?.Chosen();

        private static string ToIgdbId(long id) => id.ToString(CultureInfo.InvariantCulture);
    }
}
