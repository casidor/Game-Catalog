using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Services;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.ViewModels
{
    /// <summary> One game in the IGDB search results. </summary>
    public sealed partial class IgdbResultRow : ObservableObject
    {
        public IgdbSearchResult Result { get; }

        /// <summary> Name with the release year, as in "Hades (2020)". </summary>
        public string Title { get; }

        /// <summary> Kind of the entry if it is not a main game, developer and platforms; null if there is none of them. </summary>
        public string? Subtitle { get; }

        /// <summary> Title of the library game that already uses this IGDB game, or null. </summary>
        public string? TakenBy { get; }

        public bool IsTaken => TakenBy != null;
        public string? TakenText => IsTaken ? $"Уже в бібліотеці: {TakenBy}" : null;

        /// <summary> Small cover; null until loaded or if the game has none. </summary>
        [ObservableProperty]
        private Bitmap? _thumbnail;

        public IgdbResultRow(IgdbSearchResult result, string? takenBy)
        {
            Result = result;
            TakenBy = takenBy;
            Title = result.Year is { } year ? $"{result.Name} ({year})" : result.Name;

            var parts = new[] { result.TypeLabel, result.Developer, result.Platforms }
                .Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            Subtitle = parts.Count > 0 ? string.Join(" · ", parts) : null;
        }

        /// <summary> Loads the thumbnail in the background; the row stays usable without it. </summary>
        public async Task LoadThumbnailAsync()
        {
            if (Result.CoverImageId is { } imageId)
                Thumbnail = await IgdbService.LoadCoverThumbnailAsync(imageId);
        }
    }
}
