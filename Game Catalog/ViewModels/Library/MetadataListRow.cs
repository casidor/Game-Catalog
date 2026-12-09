using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Services;
using System.Collections.Generic;
using System.Linq;

namespace Game_Catalog.ViewModels
{
    /// <summary> A checkbox of a list on the comparison page: an item already in the form, or one offered by IGDB. </summary>
    public sealed partial class MetadataOption : ObservableObject
    {
        public MetadataItem Item { get; }

        /// <summary> Name with a mark for an item that is not in the dictionary yet. </summary>
        public string Text { get; }

        [ObservableProperty]
        private bool _isChecked;

        public MetadataOption(MetadataItem item, string text, bool isChecked)
        {
            Item = item;
            Text = text;
            _isChecked = isChecked;
        }
    }

    /// <summary>
    /// A list on the comparison page (genres, platforms, tags): the items in the form on the left,
    /// the items IGDB adds on the right. The field gets every checked item of both sides.
    /// </summary>
    public sealed class MetadataListRow
    {
        public string Label { get; }
        public IReadOnlyList<MetadataOption> Current { get; }
        public IReadOnlyList<MetadataOption> Offered { get; }

        /// <summary> True when the form has nothing in this field yet. </summary>
        public bool IsCurrentEmpty => Current.Count == 0;

        public MetadataListRow(string label, IReadOnlyList<MetadataOption> current, IReadOnlyList<MetadataOption> offered)
        {
            Label = label;
            Current = current;
            Offered = offered;
        }

        /// <summary> The new selection of the field. </summary>
        public List<MetadataItem> Chosen() =>
            Current.Concat(Offered).Where(o => o.IsChecked).Select(o => o.Item).ToList();
    }
}
