using System;
using System.IO;
using System.Runtime.InteropServices;

namespace TopSpeed.Server.Config
{
    internal static class ServerDataPath
    {
        private const string AppName = "Top Speed Server";
        private const string SettingsFileName = "settings.json";

        // Server settings are user data. Keeping them next to the executable
        // fails for a standard user when the server lives in Program Files, and
        // it stops the installer from replacing the executable folder cleanly.
        public static string ResolveSettingsPath()
        {
            var legacy = Path.Combine(AppContext.BaseDirectory, SettingsFileName);
            var root = ResolveRoot();
            if (string.IsNullOrWhiteSpace(root))
                return legacy;

            try
            {
                Directory.CreateDirectory(root);
                var path = Path.Combine(root, SettingsFileName);
                if (!File.Exists(path) && File.Exists(legacy))
                    File.Copy(legacy, path, overwrite: false);
                return path;
            }
            catch (IOException)
            {
                return legacy;
            }
            catch (UnauthorizedAccessException)
            {
                return legacy;
            }
        }

        private static string ResolveRoot()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrWhiteSpace(roaming))
                    return Path.Combine(roaming, AppName);

                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrWhiteSpace(local)
                    ? string.Empty
                    : Path.Combine(local, AppName);
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Personal),
                    "Library",
                    "Application Support",
                    AppName);
            }

            var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!string.IsNullOrWhiteSpace(xdg))
                return Path.Combine(xdg!, AppName);

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), ".config", AppName);
        }
    }
}
