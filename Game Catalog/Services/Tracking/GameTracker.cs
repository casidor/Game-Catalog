using Avalonia.Threading;
using Game_Catalog.Data;
using Game_Catalog.Data.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Tracks games launched from the application by the processes in their folders, for the whole application,
    /// so the player may leave the page of the game. A session opens when the game is found running
    /// and ends at the moment it was last seen. Everything runs on the UI thread except the process scan.
    /// </summary>
    public static class GameTracker
    {
        /// <summary> Steam may update the game before starting it, so it is waited for longer. </summary>
        public static readonly TimeSpan SteamLaunchTimeout = TimeSpan.FromMinutes(5);

        public static readonly TimeSpan FileLaunchTimeout = TimeSpan.FromMinutes(2);

        /// <summary>
        /// How long the game may have no processes before its session ends: a launcher closing before the game
        /// starts or a game restarting itself leaves the folder empty for a moment.
        /// </summary>
        private static readonly TimeSpan GoneTimeout = TimeSpan.FromSeconds(10);

        private enum Phase { Launching, Running }

        private sealed class TrackedGame
        {
            public required int GameId { get; init; }
            public required string Folder { get; init; }
            public Phase Phase { get; set; }
            public DateTime Deadline { get; init; }
            public int SessionId { get; set; }
            public DateTime LastSeen { get; set; }
        }

        private static readonly Dictionary<int, TrackedGame> Games = new();

        /// <summary> Scans every 2 seconds; runs only while some game is tracked. </summary>
        private static readonly DispatcherTimer Timer = new() { Interval = TimeSpan.FromSeconds(2) };

        private static bool _scanning;

        static GameTracker()
        {
            Timer.Tick += async (_, _) => await ScanAsync();
        }

        /// <summary> Raised when a game starts or stops being tracked or its session opens or ends. </summary>
        public static event Action<int>? Changed;

        /// <summary> Raised when a session was opened because the game was found running. </summary>
        public static event Action<int>? SessionStarted;

        /// <summary> Raised when a launched game was not found running in time; it is no longer tracked. </summary>
        public static event Action<int>? LaunchTimedOut;

        /// <summary> Raised when a session could not be opened or ended, with what failed. </summary>
        public static event Action<string, DatabaseException>? Failed;

        /// <summary> True while the game was launched but its process has not appeared yet. </summary>
        public static bool IsLaunching(int gameId) =>
            Games.TryGetValue(gameId, out var game) && game.Phase == Phase.Launching;

        /// <summary> Starts waiting for a launched game to appear in its folder. Replaces any tracking of the game. </summary>
        public static void Launch(int gameId, string folder, TimeSpan timeout)
        {
            Games[gameId] = new TrackedGame
            {
                GameId = gameId,
                Folder = GameInstall.Normalize(folder),
                Phase = Phase.Launching,
                Deadline = DateTime.Now + timeout
            };
            Timer.Start();
            Changed?.Invoke(gameId);
        }

        /// <summary>
        /// Stops tracking the game without touching its session: the launch was cancelled,
        /// or the player ends the session himself.
        /// </summary>
        public static void Forget(int gameId)
        {
            if (!Games.Remove(gameId)) return;
            StopIfIdle();
            Changed?.Invoke(gameId);
        }

        /// <summary> Tells the pages that the sessions of the game changed outside the tracking. </summary>
        public static void NotifyChanged(int gameId) => Changed?.Invoke(gameId);

        private static async Task ScanAsync()
        {
            if (_scanning || Games.Count == 0) return;
            _scanning = true;

            try
            {
                var folders = Games.Values.Select(game => game.Folder).Distinct().ToList();
                var running = await Task.Run(() => ProcessScanner.FoldersWithProcesses(folders));
                var now = DateTime.Now;

                foreach (var game in Games.Values.ToList())
                {
                    // The game may have been forgotten or launched again while the scan was running
                    if (!Games.TryGetValue(game.GameId, out var current) || !ReferenceEquals(current, game)) continue;

                    var isRunning = running.Contains(game.Folder);
                    if (game.Phase == Phase.Launching)
                    {
                        if (isRunning)
                            StartSession(game, now);
                        else if (now >= game.Deadline)
                            TimeOut(game);
                    }
                    else if (isRunning)
                    {
                        game.LastSeen = now;
                    }
                    else if (now - game.LastSeen >= GoneTimeout)
                    {
                        EndSession(game);
                    }
                }
            }
            finally
            {
                _scanning = false;
                StopIfIdle();
            }
        }

        private static void StartSession(TrackedGame game, DateTime now)
        {
            try
            {
                game.SessionId = SessionRepository.StartAuto(game.GameId);
            }
            catch (DatabaseException ex)
            {
                Games.Remove(game.GameId);
                Changed?.Invoke(game.GameId);
                Failed?.Invoke("Гру запущено, але сесію не розпочато", ex);
                return;
            }

            game.Phase = Phase.Running;
            game.LastSeen = now;
            Changed?.Invoke(game.GameId);
            SessionStarted?.Invoke(game.GameId);
        }

        private static void TimeOut(TrackedGame game)
        {
            Games.Remove(game.GameId);
            Changed?.Invoke(game.GameId);
            LaunchTimedOut?.Invoke(game.GameId);
        }

        private static void EndSession(TrackedGame game)
        {
            Games.Remove(game.GameId);
            try
            {
                SessionRepository.EndAt(game.SessionId, game.LastSeen);
            }
            catch (DatabaseException ex)
            {
                Failed?.Invoke("Не вдалося завершити сесію", ex);
            }
            Changed?.Invoke(game.GameId);
        }

        private static void StopIfIdle()
        {
            if (Games.Count == 0) Timer.Stop();
        }
    }
}
