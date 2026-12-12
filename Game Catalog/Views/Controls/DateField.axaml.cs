using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using System;

namespace Game_Catalog.Views;

/// <summary>
/// An optional date picked in a calendar, with a button that clears it. The button shows only
/// when a date is picked. SelectedDate binds two-way by default, like the calendar itself.
/// </summary>
public partial class DateField : UserControl
{
    public static readonly StyledProperty<DateTime?> SelectedDateProperty =
        AvaloniaProperty.Register<DateField, DateTime?>(nameof(SelectedDate), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DateTime?> DisplayDateStartProperty =
        AvaloniaProperty.Register<DateField, DateTime?>(nameof(DisplayDateStart));

    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<DateField, string?>(nameof(PlaceholderText), "дд.мм.рррр");

    /// <summary> The picked date; null when none is picked. </summary>
    public DateTime? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    /// <summary> The earliest date the calendar offers. </summary>
    public DateTime? DisplayDateStart
    {
        get => GetValue(DisplayDateStartProperty);
        set => SetValue(DisplayDateStartProperty, value);
    }

    /// <summary> Text shown while no date is picked. </summary>
    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    public DateField()
    {
        InitializeComponent();
    }

    private void OnClearClick(object? sender, RoutedEventArgs e) => SelectedDate = null;
}
