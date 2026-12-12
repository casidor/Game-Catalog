using Game_Catalog.Data;
using Game_Catalog.Data.Repositories;
using GameFinder.Common;
using GameFinder.RegistryUtils;
using GameFinder.StoreHandlers.Steam;
using GameFinder.StoreHandlers.Steam.Models;
using GameFinder.StoreHandlers.Steam.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NexusMods.Paths;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Game_Catalog.Services
{
    /// <summary> A game installed by the Steam client on this computer: its name, folder and the size Steam counted. </summary>
    public sealed record LocalSteamGame(string Name, string InstallPath, double? SizeGb);

    /// <summary>
    /// Games installed by the Steam client on this computer by app id, and the folder of the client;
    /// empty when the client is not found.
    /// </summary>
    public sealed record LocalSteamLibrary(bool ClientFound, IReadOnlyDictionary<uint, LocalSteamGame> Games,
        string? ClientPath = null);

    /// <summary>
    /// The Steam client installed on this computer, read from its own files (no Steam account or key is needed).
    /// The state changes outside the application, so it is read anew every time instead of being kept.
    /// </summary>
    public static class LocalSteam
    {
        /// <summary>
        /// Finds the Steam client and the games it has fully installed whose folders exist.
        /// Games that are downloading or broken are left out; an unreadable library gives an empty result.
        /// </summary>
        public static LocalSteamLibrary Read()
        {
            IRegistry? registry = OperatingSystem.IsWindows() ? WindowsRegistry.Shared : null;
            var games = new Dictionary<uint, LocalSteamGame>();
            string? clientPath = null;

            try
            {
                if (!SteamLocationFinder.TryFindSteam(FileSystem.Shared, registry, NullLogger.Instance, out var steamPath))
                    return new LocalSteamLibrary(false, games);
                clientPath = steamPath.ToNativeSeparators(OSInformation.Shared);

                var handler = new SteamHandler(FileSystem.Shared, registry, NullLogger<SteamHandler>.Instance);
                foreach (var result in handler.FindAllGames())
                {
                    // A broken manifest of one game is reported as an error and only that game is skipped
                    if (!result.TryGetGame(out var game)) continue;
                    if (!game.AppManifest.StateFlags.HasFlag(StateFlags.FullyInstalled)) continue;

                    var path = GameInstall.Normalize(game.Path.ToNativeSeparators(OSInformation.Shared));
                    if (!Directory.Exists(path)) continue;

                    var bytes = game.AppManifest.SizeOnDisk.Value;
                    games[game.AppId.Value] = new LocalSteamGame(game.Name, path, bytes > 0 ? GameInstall.ToGb(bytes) : null);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new LocalSteamLibrary(false, new Dictionary<uint, LocalSteamGame>());
            }

            return new LocalSteamLibrary(true, games, clientPath);
        }

        /// <summary>
        /// Asks the Steam client to start the game, as its own Play button does: Steam checks updates,
        /// runs the game through Proton on Linux and keeps its overlay and cloud saves.
        /// Fails when no program handles steam: links.
        /// </summary>
        public static LaunchOutcome RunGame(uint appId)
        {
            try
            {
                // Disposing only releases the handle; the shell may not even return a process for a link
                using var process = Process.Start(new ProcessStartInfo($"steam://rungameid/{appId}") { UseShellExecute = true });
                return new(LaunchResult.Started);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                return new(LaunchResult.Failed, ex);
            }
        }

        /// <summary>
        /// Gives the game its folder and size from the local Steam when the game has no folder yet.
        /// Returns the folder that was set, or null when the game is not installed in Steam or was left as it is.
        /// The folder is only a convenience next to an import or a sync, so a database error does not fail them.
        /// </summary>
        public static string? FillInstallFolder(LocalSteamLibrary library, int gameId, uint appId)
        {
            if (!library.Games.TryGetValue(appId, out var game)) return null;

            try
            {
                return GameRepository.SetInstallIfEmpty(gameId, game.InstallPath, game.SizeGb) ? game.InstallPath : null;
            }
            catch (DatabaseException)
            {
                return null;
            }
        }
    }
}
