using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.ViewModels
{
    /// <summary>
    /// A game installed by the local Steam client, as listed on the integrations tab.
    /// GameId names the game of the library linked to the same Steam app, or is null when there is none.
    /// </summary>
    public sealed record InstalledSteamRow(uint AppId, LocalSteamGame Game, string? SizeText, int? GameId)
    {
        public bool IsInLibrary => GameId != null;

        /// <summary> What a click does, with the folder of the game. </summary>
        public string Tip => (IsInLibrary ? "Відкрити гру" : "Додати гру до бібліотеки") + "\n" + Game.InstallPath;
    }

    /// <summary> Result of the last connection check. </summary>
    public enum ConnectionState { Unknown, Checking, Connected, Failed }

    /// <summary>
    /// Integrations tab of the settings: keys for IGDB and Steam and a connection check for each.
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

        // Steam

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CheckSteamCommand))]
        [NotifyPropertyChangedFor(nameof(SteamStatusText))]
        private string _steamApiKey = SettingsService.Current.Steam.ApiKey ?? "";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CheckSteamCommand))]
        [NotifyPropertyChangedFor(nameof(SteamStatusText))]
        private string _steamProfile = SettingsService.Current.Steam.Profile ?? "";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SteamStatusText), nameof(SteamErrorText), nameof(IsSteamConnected), nameof(IsSteamFailed))]
        private ConnectionState _steamState;

        /// <summary> Message of the last failed check; set before the state changes to Failed. </summary>
        private string? _steamError;

        /// <summary> Profile found by the last successful check in this session; set before the state changes to Connected. </summary>
        private SteamAccount? _steamFound;

        /// <summary> Avatar of the found profile, or null while it loads or when there is none. </summary>
        [ObservableProperty]
        private Bitmap? _steamAvatar;

        /// <summary> Short state shown in the header of the Steam card; after a check, the name and games of the profile. </summary>
        public string SteamStatusText => SteamState switch
        {
            ConnectionState.Checking => "Перевірка…",
            ConnectionState.Connected when _steamFound != null =>
                $"✓ {_steamFound.Nickname} · {Plural.Count(_steamFound.GameCount, "гра", "гри", "ігор")}",
            ConnectionState.Failed => "Помилка",
            _ => CanCheckSteam() ? "Не перевірено" : "Не налаштовано"
        };

        /// <summary> Full message of the failed check, shown under the fields. </summary>
        public string? SteamErrorText => SteamState == ConnectionState.Failed ? _steamError : null;

        public bool IsSteamConnected => SteamState == ConnectionState.Connected;
        public bool IsSteamFailed => SteamState == ConnectionState.Failed;

        /// <summary> State of the Steam client on this computer; empty until it has been read. Needs no key. </summary>
        [ObservableProperty]
        private string _localSteamText = string.Empty;

        /// <summary> Games installed by the local Steam client, by name; only shown, nothing is done with them here. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(InstalledHeader), nameof(HasLocalSteamGames))]
        private IReadOnlyList<InstalledSteamRow> _localSteamGames = Array.Empty<InstalledSteamRow>();

        public string InstalledHeader => $"Встановлені ігри ({LocalSteamGames.Count})";

        public bool HasLocalSteamGames => LocalSteamGames.Count > 0;

        /// <summary> Raised with the id of a game of the library chosen in the list, to open its details. </summary>
        public event Action<int>? GameSelected;

        /// <summary>
        /// Reads the local Steam client: where it is and which games it has installed, each matched with the game
        /// of the library linked to the same Steam app. Without the library the list is still shown, just unmatched.
        /// </summary>
        public async Task LoadLocalSteamAsync()
        {
            var local = await Task.Run(LocalSteam.Read);

            Dictionary<string, int> inLibrary;
            try
            {
                inLibrary = SteamRepository.GetMainGameLinks()
                    .Where(link => link.SteamAppId != null)
                    .GroupBy(link => link.SteamAppId!)
                    .ToDictionary(group => group.Key, group => group.First().GameId);
            }
            catch (Data.DatabaseException)
            {
                inLibrary = new Dictionary<string, int>();
            }

            LocalSteamText = local.ClientFound
                ? $"Клієнт Steam: {local.ClientPath}"
                : "Клієнт Steam не знайдено: запуск ігор через Steam і теки встановлення зі Steam недоступні.";
            LocalSteamGames = local.Games
                .OrderBy(pair => pair.Value.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(pair => new InstalledSteamRow(pair.Key, pair.Value,
                    pair.Value.SizeGb is { } s ? $"{s:0.0} ГБ" : null,
                    inLibrary.TryGetValue(pair.Key.ToString(), out var gameId) ? gameId : null))
                .ToList();
        }

        /// <summary>
        /// Opens the details of a game that is in the library; for any other game opens the editor to add it
        /// with its Steam link, folder and size, then reads the list again.
        /// </summary>
        [RelayCommand]
        private async Task OpenInstalledGameAsync(InstalledSteamRow row)
        {
            if (row.GameId is { } gameId)
            {
                GameSelected?.Invoke(gameId);
                return;
            }

            if (await Dialogs.Current.ShowLocalSteamGameEditorAsync(row.AppId, row.Game) != null)
                await LoadLocalSteamAsync();
        }

        /// <summary> SteamID64 found for the profile, shown read-only; null until a successful check. </summary>
        public string? SteamId => SettingsService.Current.Steam.SteamId?.ToString();

        public bool HasSteamId => SettingsService.Current.Steam.SteamId != null;

        partial void OnSteamApiKeyChanged(string value)
        {
            SettingsService.Current.Steam.ApiKey = Normalize(value);
            SettingsService.Save();
            ResetSteamCheck();
        }

        /// <summary> A new profile makes the found SteamID64 belong to another one, so it is forgotten. </summary>
        partial void OnSteamProfileChanged(string value)
        {
            SettingsService.Current.Steam.Profile = Normalize(value);
            SettingsService.Current.Steam.SteamId = null;
            SettingsService.Save();
            OnPropertyChanged(nameof(SteamId));
            OnPropertyChanged(nameof(HasSteamId));
            ResetSteamCheck();
        }

        /// <summary> Forgets the result of the previous check, since it was for other values. </summary>
        private void ResetSteamCheck()
        {
            _steamFound = null;
            SteamAvatar = null;
            SteamState = ConnectionState.Unknown;
        }

        /// <summary>
        /// Finds the profile, remembers its SteamID64 and shows its name and avatar.
        /// If the fields are edited while the check runs, its result is dropped.
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanCheckSteam))]
        private async Task CheckSteamAsync()
        {
            var values = (SteamApiKey, SteamProfile);
            ResetSteamCheck();
            SteamState = ConnectionState.Checking;

            try
            {
                var account = await SteamService.CheckProfileAsync();
                if (values != (SteamApiKey, SteamProfile)) return;

                SettingsService.Current.Steam.SteamId = account.SteamId;
                SettingsService.Save();
                OnPropertyChanged(nameof(SteamId));
                OnPropertyChanged(nameof(HasSteamId));

                _steamFound = account;
                SteamState = ConnectionState.Connected;

                if (account.AvatarUrl == null) return;
                var avatar = await SteamService.LoadAvatarAsync(account.AvatarUrl);
                if (values == (SteamApiKey, SteamProfile) && _steamFound == account)
                    SteamAvatar = avatar;
            }
            catch (SteamException ex)
            {
                if (values != (SteamApiKey, SteamProfile)) return;
                _steamError = ex.Message;
                SteamState = ConnectionState.Failed;
            }
        }

        private bool CanCheckSteam() =>
            !string.IsNullOrWhiteSpace(SteamApiKey) && !string.IsNullOrWhiteSpace(SteamProfile);

        private static string? Normalize(string value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
