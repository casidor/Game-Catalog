using CommunityToolkit.Mvvm.ComponentModel;

namespace Game_Catalog.ViewModels
{
    /// <summary> Field of the form that metadata can change. </summary>
    public enum MetadataField { Title, Year, Description }

    /// <summary> One field on the comparison page: the value in the form and the value from IGDB. </summary>
    public sealed partial class MetadataFieldRow : ObservableObject
    {
        public MetadataField Field { get; }
        public string Label { get; }
        public string CurrentValue { get; }
        public string NewValue { get; }

        /// <summary> True when the value from IGDB is chosen. The new value is preferred by default. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(UseCurrent))]
        private bool _useNew = true;

        /// <summary> The opposite of UseNew, for the radio button of the current value. </summary>
        public bool UseCurrent
        {
            get => !UseNew;
            set => UseNew = !value;
        }

        public MetadataFieldRow(MetadataField field, string label, string currentValue, string newValue)
        {
            Field = field;
            Label = label;
            CurrentValue = currentValue;
            NewValue = newValue;
        }
    }
}
