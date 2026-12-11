using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Converters;
using Game_Catalog.Services;
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.ViewModels
{
    /// <summary> One game of the Steam library in the import list. </summary>
    public sealed partial class SteamImportRow : ObservableObject
    {
        public SteamImportCandidate Candidate { get; }

        /// <summary> Steam name with the release year from IGDB, as in "Hades (2020)". </summary>
        public string Title { get; }

        /// <summary> Developer from IGDB and the time played in Steam. </summary>
        public string Subtitle { get; }

        /// <summary> What the import will do with the game. </summary>
        [ObservableProperty]
        private string _badge;

        /// <summary> A game IGDB does not know can be added by hand from its row, until it is added. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsInteractive))]
        private bool _canAddByHand;

        /// <summary> The row reacts to the pointer: it can be chosen or has the button to add the game by hand. </summary>
        public bool IsInteractive => IsSelectable || CanAddByHand;

        /// <summary> Only new games and games to link can be chosen. </summary>
        public bool IsSelectable { get; }

        /// <summary> Chosen for the import; a game that cannot be chosen stays unchecked. </summary>
        [ObservableProperty]
        private bool _isChecked;

        /// <summary> Small cover from IGDB; null until loaded or when there is none. </summary>
        [ObservableProperty]
        private Bitmap? _thumbnail;

        /// <summary> Raised when the row is checked or unchecked, so the totals can be updated. </summary>
        public event Action? CheckedChanged;

        public SteamImportRow(SteamImportCandidate candidate)
        {
            Candidate = candidate;
            var game = candidate.Game;
            var match = candidate.Match;

            Title = match?.Year is { } year ? $"{game.Name} ({year})" : game.Name;

            var played = game.PlaytimeMinutes == 0
                ? "ще не грали"
                : $"{(game.PlaytimeMinutes / 60.0).ToString("0.#", CultureInfo.CurrentCulture)} год у Steam";
            Subtitle = string.Join(" · ", new[] { match?.Developer, played }.Where(p => !string.IsNullOrWhiteSpace(p)));

            _badge = candidate.Kind switch
            {
                SteamImportKind.New => $"Нова · {StatusName(candidate.Status)}",
                SteamImportKind.LinkExisting => $"Буде прив'язано до «{candidate.ExistingTitle}»",
                SteamImportKind.AlreadyLinked => "Вже прив'язано",
                _ => "Немає в IGDB"
            };

            IsSelectable = candidate.Kind is SteamImportKind.New or SteamImportKind.LinkExisting;
            _canAddByHand = candidate.Kind == SteamImportKind.NotInIgdb;
            _isChecked = IsSelectable;
        }

        partial void OnIsCheckedChanged(bool value)
        {
            // A row that cannot be chosen is never checked, whatever the list does with its selection
            if (value && !IsSelectable)
            {
                IsChecked = false;
                return;
            }
            CheckedChanged?.Invoke();
        }

        /// <summary> Marks the game as added by hand: it is in the catalog and linked to Steam now. </summary>
        public void MarkAdded()
        {
            CanAddByHand = false;
            Badge = "Додано вручну";
        }

        /// <summary> Loads the cover in the background; the row stays usable without it. </summary>
        public async Task LoadThumbnailAsync()
        {
            if (Candidate.Match?.CoverImageId is { } imageId)
                Thumbnail = await IgdbService.LoadCoverThumbnailAsync(imageId);
        }

        private static string? StatusName(Models.GameStatus status) =>
            GameStatusConverter.Instance.Convert(status, typeof(string), null, CultureInfo.CurrentCulture) as string;
    }
}
