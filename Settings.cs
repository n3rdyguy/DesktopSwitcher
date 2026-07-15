using System;
using System.Diagnostics;
using System.IO;

namespace DesktopSwitcher
{
    /// <summary>
    /// Tiny persisted settings under %LocalAppData%\DesktopSwitcher\settings.ini
    /// </summary>
    internal static class Settings
    {
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DesktopSwitcher",
            "settings.ini");

        /// <summary>
        /// When true, tray icons are NIM_ADD'd highest number first (N…1).
        /// When false, lowest number first (1…N).
        /// </summary>
        public static bool CreateHighestNumberFirst { get; set; }

        /// <summary>
        /// When true, diagnostic messages are written to the log file.
        /// Default true so freezes can be diagnosed until the user turns it off.
        /// </summary>
        public static bool LoggingEnabled { get; set; } = true;

        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    CreateHighestNumberFirst = false;
                    LoggingEnabled = true;
                    return;
                }

                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    var t = line.Trim();
                    if (t.Length == 0 || t.StartsWith('#') || t.StartsWith(';')) continue;
                    int eq = t.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = t.Substring(0, eq).Trim();
                    string val = t.Substring(eq + 1).Trim();
                    if (key.Equals("CreateHighestNumberFirst", StringComparison.OrdinalIgnoreCase))
                        CreateHighestNumberFirst = ParseBool(val);
                    else if (key.Equals("LoggingEnabled", StringComparison.OrdinalIgnoreCase))
                        LoggingEnabled = ParseBool(val);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Settings load failed: " + ex.Message);
                CreateHighestNumberFirst = false;
                LoggingEnabled = true;
            }
        }

        public static void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(SettingsPath)!;
                Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsPath,
                    "# DesktopSwitcher settings" + Environment.NewLine +
                    "CreateHighestNumberFirst=" + (CreateHighestNumberFirst ? "true" : "false") + Environment.NewLine +
                    "LoggingEnabled=" + (LoggingEnabled ? "true" : "false") + Environment.NewLine);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Settings save failed: " + ex.Message);
            }
        }

        private static bool ParseBool(string val)
        {
            return val.Equals("1") || val.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                   val.Equals("yes", StringComparison.OrdinalIgnoreCase);
        }
    }
}
