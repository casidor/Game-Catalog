using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using System;
using System.Windows.Input;

namespace Game_Catalog.Views;

/// <summary> What a numeric text box accepts while typing. </summary>
public enum NumericInputMode
{
    /// <summary> Any text; the box is not filtered. </summary>
    None,

    /// <summary> Digits only. </summary>
    Integer,

    /// <summary> Digits and a single comma or dot. </summary>
    Decimal
}

/// <summary>
/// Numeric text box behavior, set up from XAML through attached properties: drops characters that cannot
/// be part of a number while typing, and tells the ViewModel when the user leaves the box.
/// Pasted text is not filtered: the ViewModel parses whatever ends up in the box and reports it if it is not a number.
/// </summary>
public static class NumericInput
{
    /// <summary> Which characters may be typed into the box. </summary>
    public static readonly AttachedProperty<NumericInputMode> ModeProperty =
        AvaloniaProperty.RegisterAttached<TextBox, NumericInputMode>("Mode", typeof(NumericInput));

    /// <summary> Command run when the box loses focus, so the ViewModel can show the error of the field. </summary>
    public static readonly AttachedProperty<ICommand?> LeaveCommandProperty =
        AvaloniaProperty.RegisterAttached<TextBox, ICommand?>("LeaveCommand", typeof(NumericInput));

    private static readonly AttachedProperty<bool> IsHookedProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("IsHooked", typeof(NumericInput));

    private static readonly char[] Separators = [',', '.'];

    static NumericInput()
    {
        ModeProperty.Changed.AddClassHandler<TextBox>((box, _) => Hook(box));
        LeaveCommandProperty.Changed.AddClassHandler<TextBox>((box, _) => Hook(box));
    }

    public static NumericInputMode GetMode(TextBox box) => box.GetValue(ModeProperty);
    public static void SetMode(TextBox box, NumericInputMode value) => box.SetValue(ModeProperty, value);

    public static ICommand? GetLeaveCommand(TextBox box) => box.GetValue(LeaveCommandProperty);
    public static void SetLeaveCommand(TextBox box, ICommand? value) => box.SetValue(LeaveCommandProperty, value);

    /// <summary> Subscribes to the box events once. Typed text is caught while tunneling, before the box inserts it. </summary>
    private static void Hook(TextBox box)
    {
        if (box.GetValue(IsHookedProperty))
            return;
        box.SetValue(IsHookedProperty, true);

        box.AddHandler(InputElement.TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) =>
        {
            if (GetLeaveCommand(box) is { } command && command.CanExecute(null))
                command.Execute(null);
        };
    }

    private static void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (sender is not TextBox box || string.IsNullOrEmpty(e.Text))
            return;

        var mode = GetMode(box);
        if (mode != NumericInputMode.None && !IsAllowed(box, e.Text, mode))
            e.Handled = true;
    }

    /// <summary>
    /// Whether the typed text may go into the box: digits, and for a fraction a single separator
    /// in the whole box. The selected part is replaced by the typed text, so its separator does not count.
    /// </summary>
    private static bool IsAllowed(TextBox box, string input, NumericInputMode mode)
    {
        int separators = 0;
        foreach (char c in input)
        {
            if (char.IsAsciiDigit(c))
                continue;
            if (mode == NumericInputMode.Decimal && Array.IndexOf(Separators, c) >= 0)
            {
                separators++;
                continue;
            }
            return false;
        }

        if (separators == 0)
            return true;

        string text = box.Text ?? string.Empty;
        int start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, text.Length);
        int end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), 0, text.Length);
        string kept = text.Remove(start, end - start);
        return separators == 1 && kept.IndexOfAny(Separators) < 0;
    }
}
