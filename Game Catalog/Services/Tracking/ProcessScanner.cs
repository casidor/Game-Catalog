using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Finds which folders have a running process whose program lies inside them, at any depth.
    /// The name of the program does not matter, so a launcher handing over to the game stays the same game.
    /// </summary>
    internal static class ProcessScanner
    {
        /// <summary> Windows: right to read the path of a process; granted for most processes, elevated ones too. </summary>
        private const uint ProcessQueryLimitedInformation = 0x1000;

        /// <summary>
        /// Returns the folders, out of the given normalized ones, that have at least one running process.
        /// Processes whose program cannot be read (protected or of another user) are skipped.
        /// </summary>
        public static HashSet<string> FoldersWithProcesses(IReadOnlyCollection<string> folders)
        {
            var found = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            if (folders.Count == 0) return found;

            Process[] processes;
            try
            {
                processes = Process.GetProcesses();
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                return found;
            }

            foreach (var process in processes)
            {
                using (process)
                {
                    var path = ProgramPath(process.Id);
                    if (path == null) continue;

                    foreach (var folder in folders)
                        if (GameInstall.IsInside(path, folder))
                            found.Add(folder);
                }
            }
            return found;
        }

        /// <summary> Full path of the program of the process, or null when it cannot be read. </summary>
        private static string? ProgramPath(int processId)
        {
            if (OperatingSystem.IsWindows()) return WindowsProgramPath(processId);
            if (!OperatingSystem.IsLinux()) return null;

            // A game under Proton runs as a Wine program from the Proton folder, so it is not found here
            try
            {
                return File.ResolveLinkTarget($"/proc/{processId}/exe", false)?.FullName;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static string? WindowsProgramPath(int processId)
        {
            var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
            if (handle == IntPtr.Zero) return null;

            try
            {
                var buffer = new StringBuilder(1024);
                var size = (uint)buffer.Capacity;
                return QueryFullProcessImageName(handle, 0, buffer, ref size) ? buffer.ToString() : null;
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref uint size);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
