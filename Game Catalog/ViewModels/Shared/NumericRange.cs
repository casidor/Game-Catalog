using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// A "from – to" pair of numeric fields with one error line under them: an error of either field first,
    /// then a reversed range. Equal bounds are allowed and mean exactly that value. The range error follows
    /// the same rule as the fields: it appears on leaving a field or on submit, and goes away once fixed.
    /// </summary>
    public sealed partial class NumericRange : ObservableObject
    {
        private const string ReversedMessage = "Значення «від» не може бути більшим за «до»";

        public NumericField From { get; }
        public NumericField To { get; }

        /// <summary> The reversed range error, while it is shown. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(VisibleError), nameof(HasVisibleError), nameof(IsFromMarked), nameof(IsToMarked))]
        private string? _visibleRangeError;

        /// <summary> The single error line shown under the pair. </summary>
        public string? VisibleError => From.VisibleError ?? To.VisibleError ?? VisibleRangeError;

        public bool HasVisibleError => VisibleError != null;

        /// <summary> Whether the "from" field gets the error frame: its own error or a reversed range. </summary>
        public bool IsFromMarked => From.HasVisibleError || VisibleRangeError != null;

        /// <summary> Whether the "to" field gets the error frame: its own error or a reversed range. </summary>
        public bool IsToMarked => To.HasVisibleError || VisibleRangeError != null;

        /// <summary> Both fields are valid and the range is not reversed. </summary>
        public bool IsValid => From.IsValid && To.IsValid && RangeError == null;

        /// <summary> The reversed range error, shown or not yet; checked only when both bounds are valid numbers. </summary>
        private string? RangeError =>
            From.Value is { } from && To.Value is { } to && from > to ? ReversedMessage : null;

        /// <param name="isInteger"> Whole numbers only; otherwise a fraction is allowed. </param>
        /// <param name="min"> The lowest allowed value of both fields, or null for no bound. </param>
        /// <param name="max"> The highest allowed value of both fields, or null for no bound. </param>
        /// <param name="label"> What the value is, for the bounds message, e.g. "Рік". </param>
        public NumericRange(bool isInteger, double? min, double? max, string label = "Значення")
        {
            From = new NumericField(isInteger, min, max, label);
            To = new NumericField(isInteger, min, max, label);

            foreach (var field in new[] { From, To })
            {
                field.Edited += OnFieldEdited;
                field.ErrorsShown += OnFieldErrorsShown;
                field.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(NumericField.VisibleError))
                    {
                        OnPropertyChanged(nameof(VisibleError));
                        OnPropertyChanged(nameof(HasVisibleError));
                        OnPropertyChanged(nameof(IsFromMarked));
                        OnPropertyChanged(nameof(IsToMarked));
                    }
                };
            }
        }

        /// <summary> Shows all current errors of the pair; called on submit. </summary>
        public void ShowErrors()
        {
            From.ShowErrors();
            To.ShowErrors();
        }

        /// <summary> Puts values into both fields, e.g. the applied filter, and hides the errors. </summary>
        public void SetValues(double? from, double? to)
        {
            From.SetValue(from);
            To.SetValue(to);
            VisibleRangeError = null;
        }

        /// <summary> Empties both fields and hides the errors. </summary>
        public void Clear() => SetValues(null, null);

        // A shown range error follows the edits; a new one waits until the user leaves a field
        private void OnFieldEdited(object? sender, EventArgs e)
        {
            if (VisibleRangeError != null)
                VisibleRangeError = RangeError;
        }

        private void OnFieldErrorsShown(object? sender, EventArgs e) => VisibleRangeError = RangeError;
    }
}
