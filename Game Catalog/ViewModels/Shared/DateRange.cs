using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// A "from – to" pair of dates picked in calendars. A picked date is always complete,
    /// so a reversed range is reported right away. Equal dates are allowed and mean that single day.
    /// </summary>
    public sealed partial class DateRange : ObservableObject
    {
        private const string ReversedMessage = "Дата «від» не може бути пізнішою за «до»";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(VisibleError), nameof(HasVisibleError), nameof(IsValid))]
        private DateTime? _from;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(VisibleError), nameof(HasVisibleError), nameof(IsValid))]
        private DateTime? _to;

        /// <summary> The error shown under the pair, if the range is reversed. </summary>
        public string? VisibleError => From is { } from && To is { } to && from.Date > to.Date ? ReversedMessage : null;

        public bool HasVisibleError => VisibleError != null;

        public bool IsValid => VisibleError == null;

        /// <summary> Empties both dates. </summary>
        public void Clear()
        {
            From = null;
            To = null;
        }
    }
}
