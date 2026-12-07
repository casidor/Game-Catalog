using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Game_Catalog.ViewModels;
using System;

namespace Game_Catalog.Views;

public partial class IgdbMetadataWindow : Window
{
    public IgdbMetadataWindow()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is IgdbMetadataViewModel vm)
            vm.CloseRequested += Close;
    }

    /// <summary> Puts the focus into the search box, so the query can be corrected right away. </summary>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        Dispatcher.UIThread.Post(() => QueryBox.Focus());
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is IgdbMetadataViewModel vm)
        {
            vm.CancelCommand.Execute(null);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <summary> A double click on a result chooses it, like the "Вибрати" button. </summary>
    private void OnResultDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is IgdbMetadataViewModel vm && vm.ChooseCommand.CanExecute(null))
            vm.ChooseCommand.Execute(null);
    }
}
