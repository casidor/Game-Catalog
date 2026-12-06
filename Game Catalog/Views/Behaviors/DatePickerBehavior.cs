using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Game_Catalog.Views;

/// <summary>
/// Calendar date picker behavior, set up from a style through an attached property: a press anywhere
/// on the field opens the calendar, not only on its button. Typing a date is turned off by a style,
/// so the field only shows the picked date.
/// </summary>
public static class DatePickerBehavior
{
    /// <summary> Whether a press on the field opens the calendar. </summary>
    public static readonly AttachedProperty<bool> OpenOnClickProperty =
        AvaloniaProperty.RegisterAttached<CalendarDatePicker, bool>("OpenOnClick", typeof(DatePickerBehavior));

    private static readonly AttachedProperty<bool> IsHookedProperty =
        AvaloniaProperty.RegisterAttached<CalendarDatePicker, bool>("IsHooked", typeof(DatePickerBehavior));

    static DatePickerBehavior()
    {
        OpenOnClickProperty.Changed.AddClassHandler<CalendarDatePicker>((picker, _) => Hook(picker));
    }

    public static bool GetOpenOnClick(CalendarDatePicker picker) => picker.GetValue(OpenOnClickProperty);
    public static void SetOpenOnClick(CalendarDatePicker picker, bool value) => picker.SetValue(OpenOnClickProperty, value);

    /// <summary>
    /// Subscribes once. The calendar opens on release, like a button click: opened on press,
    /// it would be closed again by the release that follows.
    /// </summary>
    private static void Hook(CalendarDatePicker picker)
    {
        if (picker.GetValue(IsHookedProperty))
            return;
        picker.SetValue(IsHookedProperty, true);

        picker.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
    }

    private static void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is not CalendarDatePicker picker || !GetOpenOnClick(picker) || !picker.IsEnabled
            || e.InitialPressMouseButton != MouseButton.Left)
            return;

        // The calendar button opens and closes the calendar itself
        if (e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) != null)
            return;

        picker.IsDropDownOpen = true;
    }
}
