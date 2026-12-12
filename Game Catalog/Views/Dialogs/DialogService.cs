using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Game_Catalog.Models;
using Game_Catalog.Services;
using Game_Catalog.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.Views;

/// <summary> Avalonia implementation of <see cref="IDialogService"/> based on the main window. </summary>
public sealed class DialogService : IDialogService
{
    private static Window? Owner
    {
        get
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
                return null;
            return desktop.Windows.LastOrDefault(w => w.IsActive) ?? desktop.MainWindow;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> ConfirmAsync(string title, string message,
        string confirmText, string cancelText = "Скасувати")
    {
        if (Owner is not { } owner) return false;

        var vm = new ConfirmationViewModel(title, message, confirmText, cancelText);
        await new ConfirmationWindow { DataContext = vm }.ShowDialog(owner);
        return vm.Confirmed;
    }

    /// <inheritdoc/>
    public async Task<bool?> ChooseAsync(string title, string message, string confirmText, string declineText)
    {
        if (Owner is not { } owner) return null;

        var vm = new ConfirmationViewModel(title, message, confirmText, declineText) { EscapeDismisses = true };
        await new ConfirmationWindow { DataContext = vm }.ShowDialog(owner);
        return vm.Choice;
    }

    /// <inheritdoc/>
    public async Task AlertAsync(string title, string message)
    {
        if (Owner is not { } owner) return;

        var vm = new ConfirmationViewModel(title, message, isAlert: true);
        await new ConfirmationWindow { DataContext = vm }.ShowDialog(owner);
    }

    /// <inheritdoc/>
    public Task ErrorAsync(string title, string message, Exception ex)
    {
        var details = ex.InnerException?.Message ?? ex.Message;
        return AlertAsync(title, $"{message}\n\nПричина: {details}");
    }

    /// <inheritdoc/>
    public async Task<Genre?> ShowGenreEditorAsync(Genre? genre = null)
    {
        if (Owner is not { } owner) return null;

        var vm = genre == null ? new AddGenreViewModel() : new AddGenreViewModel(genre);
        await new AddGenreWindow { DataContext = vm }.ShowDialog(owner);
        return vm.Confirmed ? vm.BuildGenre() : null;
    }

    /// <inheritdoc/>
    public async Task<Platform?> ShowPlatformEditorAsync(Platform? platform = null)
    {
        if (Owner is not { } owner) return null;

        var vm = platform == null ? new AddPlatformViewModel() : new AddPlatformViewModel(platform);
        await new AddPlatformWindow { DataContext = vm }.ShowDialog(owner);
        return vm.Confirmed ? vm.BuildPlatform() : null;
    }

    /// <inheritdoc/>
    public async Task<Tag?> ShowTagEditorAsync(Tag? tag = null)
    {
        if (Owner is not { } owner) return null;

        var vm = tag == null ? new AddTagViewModel() : new AddTagViewModel(tag);
        await new AddTagWindow { DataContext = vm }.ShowDialog(owner);
        return vm.Confirmed ? vm.BuildTag() : null;
    }

    /// <inheritdoc/>
    public async Task<Studio?> ShowStudioEditorAsync(Studio? studio = null)
    {
        if (Owner is not { } owner) return null;

        var vm = studio == null ? new AddStudioViewModel() : new AddStudioViewModel(studio);
        await new AddStudioWindow { DataContext = vm }.ShowDialog(owner);
        return vm.Confirmed ? vm.BuildStudio() : null;
    }

    /// <inheritdoc/>
    public async Task<string?> PickImageAsync(string title, string? startFolder = null)
    {
        if (Owner is not { } owner) return null;

        var storage = owner.StorageProvider;
        var start = startFolder != null && Directory.Exists(startFolder)
            ? await storage.TryGetFolderFromPathAsync(startFolder)
            : await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Downloads);

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = start,
            FileTypeFilter = [new("Зображення") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"] }]
        });
        if (files.Count == 0) return null;

        var source = files[0].Path.LocalPath;
        if (!ImageInspector.IsReadable(source))
        {
            await AlertAsync("Файл не підтримується",
                "Не вдалося прочитати зображення. Оберіть JPG, PNG або WEBP.");
            return null;
        }

        return source;
    }

    /// <inheritdoc/>
    public async Task<string?> DownloadImageAsync()
    {
        if (Owner is not { } owner) return null;

        string? downloaded = null;
        var dialog = new InputWindow(
            title: "Завантажити за URL",
            prompt: "Адреса зображення",
            placeholder: "https://...",
            confirmText: "Завантажити",
            handler: async url =>
            {
                try
                {
                    downloaded = await ImageDownloader.DownloadAsync(url);
                    return null;
                }
                catch (InvalidOperationException ex)
                {
                    return ex.Message;
                }
            });

        await dialog.ShowDialog(owner);
        return downloaded;
    }

    /// <inheritdoc/>
    public async Task OpenFolderAsync(string path)
    {
        if (Owner is not { } owner) return;

        try
        {
            Directory.CreateDirectory(path);
            if (!await owner.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path)))
                await AlertAsync("Не вдалося відкрити теку", path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await ErrorAsync("Не вдалося відкрити теку", path, ex);
        }
    }

    /// <inheritdoc/>
    public async Task OpenExistingFolderAsync(string path)
    {
        if (Owner is not { } owner) return;

        if (!Directory.Exists(path))
        {
            await AlertAsync("Теку не знайдено", path);
            return;
        }

        if (!await owner.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path)))
            await AlertAsync("Не вдалося відкрити теку", path);
    }

    /// <inheritdoc/>
    public async Task<string?> PickFolderAsync(string title, string? startFolder = null)
    {
        if (Owner is not { } owner) return null;

        var storage = owner.StorageProvider;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = await TryGetFolderAsync(storage, startFolder)
        });

        return folders.Count == 0 ? null : folders[0].Path.LocalPath;
    }

    /// <inheritdoc/>
    public async Task<string?> PickLaunchFileAsync(string? startFolder = null)
    {
        if (Owner is not { } owner) return null;

        var storage = owner.StorageProvider;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Файл запуску гри",
            AllowMultiple = false,
            SuggestedStartLocation = await TryGetFolderAsync(storage, startFolder),
            FileTypeFilter = OperatingSystem.IsWindows()
                ? [new("Програми та ярлики") { Patterns = ["*.exe", "*.bat", "*.cmd", "*.lnk", "*.url"] },
                   FilePickerFileTypes.All]
                : null
        });

        return files.Count == 0 ? null : files[0].Path.LocalPath;
    }

    /// <inheritdoc/>
    public async Task<string?> PickPdfSaveFileAsync(string title, string suggestedName)
    {
        if (Owner is not { } owner) return null;

        var storage = owner.StorageProvider;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = "pdf",
            FileTypeChoices = [new("PDF") { Patterns = ["*.pdf"] }],
            ShowOverwritePrompt = true,
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Documents)
        });

        return file?.Path.LocalPath;
    }

    /// <inheritdoc/>
    public async Task OpenFileAsync(string path)
    {
        if (Owner is not { } owner) return;

        if (!File.Exists(path))
        {
            await AlertAsync("Файл не знайдено", path);
            return;
        }

        if (!await owner.Launcher.LaunchFileInfoAsync(new FileInfo(path)))
            await AlertAsync("Не вдалося відкрити файл", path);
    }

    /// <summary> Returns the folder as a picker start location, or null if it is not set or missing. </summary>
    private static async Task<IStorageFolder?> TryGetFolderAsync(IStorageProvider storage, string? path) =>
        !string.IsNullOrEmpty(path) && Directory.Exists(path)
            ? await storage.TryGetFolderFromPathAsync(path)
            : null;

    /// <inheritdoc/>
    public async Task<Game?> ShowGameEditorAsync(Game? game = null)
    {
        if (Owner is not { } owner) return null;

        var vm = game == null ? new AddGameViewModel() : new AddGameViewModel(game);
        await new AddGameWindow { DataContext = vm }.ShowDialog(owner);
        return vm.SavedGame;
    }

    /// <inheritdoc/>
    public async Task<Game?> ShowSteamGameEditorAsync(SteamOwnedGame steam, GameStatus status)
    {
        if (Owner is not { } owner) return null;

        var vm = AddGameViewModel.ForSteamGame(steam, status);
        await new AddGameWindow { DataContext = vm }.ShowDialog(owner);
        return vm.SavedGame;
    }

    /// <inheritdoc/>
    public async Task<Game?> ShowLocalSteamGameEditorAsync(uint appId, LocalSteamGame installed)
    {
        if (Owner is not { } owner) return null;

        var vm = AddGameViewModel.ForLocalSteamGame(appId, installed);
        await new AddGameWindow { DataContext = vm }.ShowDialog(owner);
        return vm.SavedGame;
    }

    /// <inheritdoc/>
    public async Task<Game?> ShowNewDlcEditorAsync(Game parent)
    {
        if (Owner is not { } owner) return null;

        var vm = AddGameViewModel.ForNewDlc(parent);
        await new AddGameWindow { DataContext = vm }.ShowDialog(owner);
        return vm.SavedGame;
    }

    /// <inheritdoc/>
    public async Task<IgdbMetadataResult?> ShowIgdbMetadataAsync(IgdbMetadataRequest request)
    {
        if (Owner is not { } owner) return null;

        var vm = new IgdbMetadataViewModel(request);
        var shown = new IgdbMetadataWindow { DataContext = vm }.ShowDialog(owner);
        _ = vm.StartAsync();
        await shown;
        return vm.Result;
    }

    /// <inheritdoc/>
    public async Task<bool> ShowSteamImportAsync()
    {
        if (Owner is not { } owner) return false;

        var vm = new SteamImportViewModel();
        var shown = new SteamImportWindow { DataContext = vm }.ShowDialog(owner);
        _ = vm.StartAsync();
        await shown;
        return vm.LibraryChanged;
    }

    /// <inheritdoc/>
    public async Task<PlaySession?> ShowSessionEditorAsync(PlaySession? session = null, int? presetGameId = null, bool askForEnd = false)
    {
        if (Owner is not { } owner) return null;

        var vm = new SessionEditorViewModel(session, presetGameId, askForEnd);
        await new SessionEditorWindow { DataContext = vm }.ShowDialog(owner);
        return vm.SavedSession;
    }

    /// <inheritdoc/>
    public async Task<Goal?> ShowGoalEditorAsync(Goal? goal = null, int? presetGameId = null)
    {
        if (Owner is not { } owner) return null;

        var vm = new GoalEditorViewModel(goal, presetGameId);
        await new GoalEditorWindow { DataContext = vm }.ShowDialog(owner);
        return vm.SavedGoal;
    }
}