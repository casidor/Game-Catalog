using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.ViewModels
{
    /// <summary> A tile on the media tab: the image in the form, or a picture from IGDB. </summary>
    public sealed partial class ImageOption : ObservableObject
    {
        /// <summary> IGDB image id; null for the tile of the image in the form. </summary>
        public string? ImageId { get; }

        public bool IsCurrent => ImageId == null;

        /// <summary> True for the tile of the form when the form has no image. </summary>
        public bool IsEmpty => IsCurrent && Preview == null;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        private Bitmap? _preview;

        private ImageOption(string? imageId) => ImageId = imageId;

        /// <summary> The tile of the image in the form, decoded through the image cache. </summary>
        public static ImageOption FromForm(string path) =>
            new(null) { Preview = path.Length > 0 ? ImageCache.Get(path, 256) : null };

        /// <summary> A tile of an IGDB picture; its preview is loaded in the background. </summary>
        public static ImageOption FromIgdb(string imageId, Func<string, Task<Bitmap?>> load)
        {
            var option = new ImageOption(imageId);
            _ = option.LoadAsync(load);
            return option;
        }

        private async Task LoadAsync(Func<string, Task<Bitmap?>> load) => Preview = await load(ImageId!);
    }

    /// <summary> An image on the media tab: one row of tiles, the image in the form first, then the pictures from IGDB. </summary>
    public sealed partial class MetadataImageRow : ObservableObject
    {
        public string Label { get; }

        /// <summary> The form tile first, then the IGDB tiles. </summary>
        public IReadOnlyList<ImageOption> Options { get; }

        /// <summary> Size of one tile, so covers stay upright and backgrounds wide. </summary>
        public double TileWidth { get; }
        public double TileHeight { get; }

        [ObservableProperty]
        private ImageOption? _selected;

        public MetadataImageRow(string label, ImageOption current, IReadOnlyList<ImageOption> fromIgdb,
            bool keepCurrent, double tileWidth, double tileHeight)
        {
            Label = label;
            Options = new[] { current }.Concat(fromIgdb).ToList();
            TileWidth = tileWidth;
            TileHeight = tileHeight;

            // IGDB is preferred, unless the form already has an image that most likely came from it
            _selected = keepCurrent && !current.IsEmpty ? current : fromIgdb[0];
        }

        /// <summary> The chosen IGDB picture, or null if the image in the form is kept. </summary>
        public string? Chosen() => Selected?.ImageId;
    }
}
