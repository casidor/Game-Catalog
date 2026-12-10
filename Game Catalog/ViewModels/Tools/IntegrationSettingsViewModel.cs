using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Services;
using System.Threading.Tasks;

namespace Game_Catalog.ViewModels
{
    /// <summary> Result of the last connection check. </summary>
    public enum ConnectionState { Unknown, Checking, Connected, Failed }

    /// <summary>
    /// Integrations tab of the settings: keys for IGDB and a connection check.
    /// Keys are saved as they are typed, like the other settings; the check is optional.
    /// </summary>
    public partial class IntegrationSettingsViewModel : ViewModelBase
    {
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CheckIgdbCommand))]
        [NotifyPropertyChangedFor(nameof(IgdbStatusText))]
        private string _igdbClientId = SettingsService.Current.Igdb.ClientId ?? "";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CheckIgdbCommand))]
        [NotifyPropertyChangedFor(nameof(IgdbStatusText))]
        private string _igdbClientSecret = SettingsService.Current.Igdb.ClientSecret ?? "";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IgdbStatusText), nameof(IgdbErrorText), nameof(IsIgdbConnected), nameof(IsIgdbFailed))]
        private ConnectionState _igdbState;

        /// <summary> Message of the last failed check; set before the state changes to Failed. </summary>
        private string? _igdbError;

        /// <summary> Short state shown in the header of the IGDB card. </summary>
        public string IgdbStatusText => IgdbState switch
        {
            ConnectionState.Checking => "Перевірка…",
            ConnectionState.Connected => "✓ Підключено",
            ConnectionState.Failed => "Помилка",
            _ => CanCheckIgdb() ? "Не перевірено" : "Не налаштовано"
        };

        /// <summary> Full message of the failed check, shown under the keys. </summary>
        public string? IgdbErrorText => IgdbState == ConnectionState.Failed ? _igdbError : null;

        public bool IsIgdbConnected => IgdbState == ConnectionState.Connected;
        public bool IsIgdbFailed => IgdbState == ConnectionState.Failed;

        partial void OnIgdbClientIdChanged(string value) => SaveIgdbKeys();
        partial void OnIgdbClientSecretChanged(string value) => SaveIgdbKeys();

        /// <summary> Saves both keys and forgets the result of the previous check, since it was for other keys. </summary>
        private void SaveIgdbKeys()
        {
            SettingsService.Current.Igdb.ClientId = Normalize(IgdbClientId);
            SettingsService.Current.Igdb.ClientSecret = Normalize(IgdbClientSecret);
            SettingsService.Save();
            IgdbState = ConnectionState.Unknown;
        }

        /// <summary>
        /// Checks the connection with the saved keys.
        /// If the keys are edited while the check runs, its result is dropped.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanCheckIgdb))]
        private async Task CheckIgdbAsync()
        {
            var keys = (IgdbClientId, IgdbClientSecret);
            IgdbState = ConnectionState.Checking;

            try
            {
                await IgdbService.TestConnectionAsync();
                if (keys != (IgdbClientId, IgdbClientSecret)) return;
                IgdbState = ConnectionState.Connected;
            }
            catch (IgdbException ex)
            {
                if (keys != (IgdbClientId, IgdbClientSecret)) return;
                _igdbError = ex.Message;
                IgdbState = ConnectionState.Failed;
            }
        }

        private bool CanCheckIgdb() =>
            !string.IsNullOrWhiteSpace(IgdbClientId) && !string.IsNullOrWhiteSpace(IgdbClientSecret);

        private static string? Normalize(string value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
