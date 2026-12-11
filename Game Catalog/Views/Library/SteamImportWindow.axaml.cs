using Avalonia.Controls;
using Avalonia.Input;
using Game_Catalog.ViewModels;
using System;

namespace Game_Catalog.Views;

public partial class SteamImportWindow : Window
{
    public SteamImportWindow()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is SteamImportViewModel vm)
            vm.CloseRequested += Close;
    }

    /// <summary> While a game is being written the window stays open; closing only asks the import to stop. </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (DataContext is SteamImportViewModel { CanCloseNow: false } vm)
        {
            vm.StopCommand.Execute(null);
            e.Cancel = true;
        }
        base.OnClosing(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is SteamImportViewModel vm)
        {
            vm.CloseCommand.Execute(null);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
}
