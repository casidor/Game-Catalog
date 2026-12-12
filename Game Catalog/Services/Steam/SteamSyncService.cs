using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary> Result of syncing a game with Steam. </summary>
    /// <param name="Achievements"> Number of achievements the game has in Steam. </param>
    /// <param name="FailedIcons"> Number of icons that could not be downloaded; they are tried again on the next sync. </param>
    /// <param name="InstallPath"> Install folder taken from the local Steam, or null when the game kept its folder. </param>
    public sealed record SteamSyncResult(int Achievements, int FailedIcons, string? InstallPath);

    /// <summary>
    /// Syncs one game with Steam: the play time and the achievements are taken together and written
    /// in one transaction, so the time of the last sync holds for both.
    /// </summary>
    public static class SteamSyncService
    {
        /// <summary> Icons downloaded at the same time; a game may have hundreds of achievements. </summary>
        private const int ParallelDownloads = 6;

        /// <summary>
        /// Takes the play time and the achievements of the game from Steam and writes them.
        /// An icon is downloaded only when the achievement is new, its state changed or its file is missing:
        /// a locked achievement keeps the gray icon, an unlocked one the colored icon.
        /// Throws SteamException when Steam cannot be read or the game is not in the library of the profile,
        /// DatabaseException when the data cannot be written; then nothing is changed in the database.
        /// </summary>
        public static async Task<SteamSyncResult> SyncGameAsync(int gameId, uint appId)
        {
            var minutes = await SteamService.GetPlaytimeAsync(appId)
                ?? throw new SteamException("Гри немає в бібліотеці профілю Steam із налаштувань.");
            var achievements = await SteamService.GetAchievementsAsync(appId);

            var stored = SteamRepository.GetAchievementIcons(gameId)
                .ToDictionary(icon => icon.Code, StringComparer.Ordinal);

            var paths = new ConcurrentDictionary<string, string?>(StringComparer.Ordinal);
            var failed = 0;

            await Parallel.ForEachAsync(achievements,
                new ParallelOptions { MaxDegreeOfParallelism = ParallelDownloads },
                async (achievement, ct) =>
                {
                    var isUnlocked = achievement.UnlockedAt != null;
                    if (stored.TryGetValue(achievement.Code, out var old)
                        && old.IsUnlocked == isUnlocked && MediaStore.Exists(old.IconPath))
                    {
                        paths[achievement.Code] = old.IconPath;
                        return;
                    }

                    if (achievement.IconUrl == null)
                    {
                        paths[achievement.Code] = null;
                        return;
                    }

                    try
                    {
                        var temp = await ImageDownloader.DownloadAsync(achievement.IconUrl, ct);
                        paths[achievement.Code] = MediaStore.ImportAchievementIcon(temp, gameId);
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
                    {
                        // Left empty, the icon counts as missing and is downloaded on the next sync
                        Interlocked.Increment(ref failed);
                        paths[achievement.Code] = null;
                    }
                });

            var rows = achievements
                .Select(a => new SyncedAchievement(a.Code, a.Name, a.Description, a.UnlockedAt,
                    paths[a.Code], a.GlobalPercent))
                .ToList();

            SteamRepository.SaveSync(gameId, minutes, rows);

            // A game installed after it was imported gets its folder now; the sync itself does not depend on it
            var local = await Task.Run(LocalSteam.Read);
            var installPath = LocalSteam.FillInstallFolder(local, gameId, appId);
            return new SteamSyncResult(rows.Count, failed, installPath);
        }
    }
}
