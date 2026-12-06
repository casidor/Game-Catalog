using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Validation;
using System;
using System.Globalization;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// A numeric text field with its own validation: the typed text, the parsed value and the error to show.
    /// An error appears only after the user leaves the field or submits the form, not while typing;
    /// once shown, it follows the text and goes away as soon as the value is fixed.
    /// </summary>
    public sealed partial class NumericField : ObservableObject
    {
        private readonly bool _isInteger;
        private readonly double? _min;
        private readonly double? _max;
        private readonly string _label;

        /// <summary> Text of the field as typed. </summary>
        [ObservableProperty] private string _text = string.Empty;

        /// <summary> The error shown under the field; null while there is nothing to show. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasVisibleError))]
        private string? _visibleError;

        public bool HasVisibleError => VisibleError != null;

        /// <summary> The parsed value; null when the field is empty or the text is not a valid number. </summary>
        public double? Value { get; private set; }

        /// <summary> The value as a whole number, for integer fields. </summary>
        public int? IntValue => Value is { } value ? (int)value : null;

        /// <summary> The current error, shown or not yet. </summary>
        public string? Error { get; private set; }

        public bool IsValid => Error == null;

        /// <summary> Raised after the text changes and the value is parsed again. </summary>
        public event EventHandler? Edited;

        /// <summary> Raised when the errors are to be shown: on leaving the field or on submit. </summary>
        public event EventHandler? ErrorsShown;

        /// <param name="isInteger"> Whole numbers only; otherwise a fraction is allowed. </param>
        /// <param name="min"> The lowest allowed value, or null for no bound. </param>
        /// <param name="max"> The highest allowed value, or null for no bound. </param>
        /// <param name="label"> What the value is, for the bounds message, e.g. "Рік". </param>
        public NumericField(bool isInteger, double? min, double? max, string label = "Значення")
        {
            _isInteger = isInteger;
            _min = min;
            _max = max;
            _label = label;
        }

        partial void OnTextChanged(string value)
        {
            Evaluate();
            // A shown error follows the text; a new one waits until the user leaves the field
            if (VisibleError != null)
                VisibleError = Error;
            Edited?.Invoke(this, EventArgs.Empty);
        }

        /// <summary> Called by the view when the user leaves the field. </summary>
        [RelayCommand]
        private void Leave() => ShowErrors();

        /// <summary> Shows the current error, if any; used on leaving the field and on submit. </summary>
        public void ShowErrors()
        {
            VisibleError = Error;
            ErrorsShown?.Invoke(this, EventArgs.Empty);
        }

        /// <summary> Puts a value into the field, e.g. when a form or the applied filters are loaded, and hides the errors. </summary>
        public void SetValue(double? value)
        {
            Text = value is { } v
                ? v.ToString(_isInteger ? "0" : "0.##", CultureInfo.CurrentCulture)
                : string.Empty;
            VisibleError = null;
        }

        /// <summary> Empties the field and hides the errors. </summary>
        public void Clear() => SetValue(null);

        private void Evaluate()
        {
            Value = null;
            Error = null;

            if (string.IsNullOrWhiteSpace(Text))
                return;

            double parsed;
            if (_isInteger)
            {
                if (!NumberParser.TryParseInteger(Text, out int whole))
                {
                    Error = "Введіть ціле число";
                    return;
                }
                parsed = whole;
            }
            else if (!NumberParser.TryParseDecimal(Text, out parsed))
            {
                Error = "Введіть число";
                return;
            }

            if ((_min is { } min && parsed < min) || (_max is { } max && parsed > max))
            {
                Error = BoundsMessage();
                return;
            }

            Value = parsed;
        }

        private string BoundsMessage() => (_min, _max) switch
        {
            ({ } min, { } max) => $"{_label} має бути від {Format(min)} до {Format(max)}",
            ({ } min, null) => $"{_label} не може бути меншим за {Format(min)}",
            (null, { } max) => $"{_label} не може бути більшим за {Format(max)}",
            _ => string.Empty
        };

        private static string Format(double value) => value.ToString("0.##", CultureInfo.CurrentCulture);
    }
}
