using Avalonia.Threading;
using System;
using System.Globalization;
using System.IO;

namespace Game_Catalog.Services
{
    /// <summary>
    /// The last moment the application was known to be running, written to a small file every 30 seconds.
    /// A session never outlives the application, so a session left open by a crash or a power cut
    /// is ended at this moment on the next start.
    /// </summary>
    public static class SessionHeartbeat
    {
        private const string Format = "yyyy-MM-dd HH:mm:ss";

        private static readonly string FilePath = Path.Combine(AppPaths.Root, "heartbeat.txt");

        private static readonly DispatcherTimer Timer = new() { Interval = TimeSpan.FromSeconds(30) };

        static SessionHeartbeat()
        {
            Timer.Tick += (_, _) => Write();
        }

        /// <summary> The moment written by the previous run, or null when there is none or it cannot be read. </summary>
        public static DateTime? ReadLast()
        {
            try
            {
                var text = File.ReadAllText(FilePath).Trim();
                return DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                    ? at
                    : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary> Starts writing the current moment. Called once the moment of the previous run has been used. </summary>
        public static void Start()
        {
            Write();
            Timer.Start();
        }

        /// <summary> Writes through a temporary file, so a power cut never leaves the file half written. </summary>
        private static void Write()
        {
            try
            {
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, DateTime.Now.ToString(Format, CultureInfo.InvariantCulture));
                File.Move(temp, FilePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Without the file a crash only leaves the end of a session to be entered by hand
            }
        }
    }
}
