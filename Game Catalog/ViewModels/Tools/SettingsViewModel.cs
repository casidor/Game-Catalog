using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Services;
using System.Collections.Generic;
using System.Linq;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// ViewModel for the settings page with the general, storage and integrations tabs.
    /// General settings are applied immediately and persisted via SettingsService.
    /// </summary>
    public partial class SettingsViewModel : ViewModelBase
    {
        /// <summary> Index of the selected tab (0 = general, 1 = storage, 2 = integrations). </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsGeneralTab), nameof(IsStorageTab), nameof(IsIntegrationsTab))]
        private int _selectedTabIndex;

        public bool IsGeneralTab => SelectedTabIndex == 0;
        public bool IsStorageTab => SelectedTabIndex == 1;
        public bool IsIntegrationsTab => SelectedTabIndex == 2;

        /// <summary> Storage tab. </summary>
        public StorageSettingsViewModel Storage { get; } = new();

        /// <summary> Integrations tab. </summary>
        public IntegrationSettingsViewModel Integrations { get; } = new();

        /// <summary>Available UI themes.</summary>
        public string[] Themes { get; } = { "Dark", "Light" };

        /// <summary>Currently selected theme.</summary>
        [ObservableProperty]
        private string _selectedTheme = SettingsService.Current.Theme;

        /// <summary> Interface scales to choose from. </summary>
        public IReadOnlyList<ScaleOption> ScaleOptions { get; } = UiScale.Steps.Select(s => new ScaleOption(s)).ToList();

        /// <summary> The current interface scale; also follows the Ctrl+= / Ctrl+- / Ctrl+0 keys. </summary>
        [ObservableProperty]
        private ScaleOption _selectedScale = new(UiScale.Current);

        /// <summary> Raised with the id of a game chosen on a tab, to open its details; "Back" returns here. </summary>
        public event System.Action<int>? GameSelected;

        public SettingsViewModel()
        {
            Integrations.GameSelected += gameId => GameSelected?.Invoke(gameId);
            UiScale.Changed += () => SelectedScale = new ScaleOption(UiScale.Current);
        }

        /// <summary> The local Steam changes outside the application, so it is read each time the tab is shown. </summary>
        public override void OnNavigatedTo()
        {
            if (IsIntegrationsTab)
                _ = Integrations.LoadLocalSteamAsync();
        }

        partial void OnSelectedTabIndexChanged(int value)
        {
            if (IsIntegrationsTab)
                _ = Integrations.LoadLocalSteamAsync();
        }

        partial void OnSelectedScaleChanged(ScaleOption value)
        {
            if (value.Value != UiScale.Current)
                UiScale.Set(value.Value);
        }

        partial void OnSelectedThemeChanged(string value)
        {
            Application.Current!.RequestedThemeVariant =
                value == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            SettingsService.Current.Theme = value;
            SettingsService.Save();
        }
    }

    /// <summary> An interface scale in the settings list, shown as a percentage. </summary>
    public sealed record ScaleOption(double Value)
    {
        public override string ToString() => $"{Value * 100:0} %";
    }
}
