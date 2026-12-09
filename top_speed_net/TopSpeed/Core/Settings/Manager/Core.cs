using System;
using System.Collections.Generic;
using System.IO;

namespace TopSpeed.Core.Settings
{
    internal sealed partial class SettingsManager
    {
        private static readonly KeyValuePair<string, string>[] BooleanKeys =
        {
            new KeyValuePair<string, string>("hrtfAudio", "audio.hrtfAudio"),
            new KeyValuePair<string, string>("stereoWidening", "audio.stereoWidening"),
            new KeyValuePair<string, string>("autoDetectAudioDeviceFormat", "audio.autoDetectAudioDeviceFormat"),
            new KeyValuePair<string, string>("forceFeedback", "input.forceFeedback"),
            new KeyValuePair<string, string>("randomCustomTracks", "race.randomCustomTracks"),
            new KeyValuePair<string, string>("randomCustomVehicles", "race.randomCustomVehicles"),
            new KeyValuePair<string, string>("singleRaceCustomVehicles", "race.singleRaceCustomVehicles"),
            new KeyValuePair<string, string>("usageHints", "ui.usageHints"),
            new KeyValuePair<string, string>("menuWrapNavigation", "ui.menuWrapNavigation"),
            new KeyValuePair<string, string>("menuNavigatePanning", "ui.menuNavigatePanning"),
            new KeyValuePair<string, string>("shuffleEnabled", "radio.shuffleEnabled")
        };

        private const string SettingsFileName = "settings.json";
        private const int CurrentSchemaVersion = 2;
        private readonly string _settingsPath = string.Empty;

        public SettingsManager(string? settingsPath = null)
        {
            _settingsPath = string.IsNullOrWhiteSpace(settingsPath)
                ? ResolveDefaultSettingsPath()
                : settingsPath!;
        }

        // Settings are user data, so they live under the user's roaming profile
        // instead of next to the executable. Writing them into Program Files is
        // rejected for standard users on Windows 11, and an upgrade installer
        // cannot replace a settings file the running game still has open.
        private static string ResolveDefaultSettingsPath()
        {
            try
            {
                return AppData.File(SettingsFileName);
            }
            catch (IOException)
            {
                return Path.Combine(AppContext.BaseDirectory, SettingsFileName);
            }
            catch (UnauthorizedAccessException)
            {
                return Path.Combine(AppContext.BaseDirectory, SettingsFileName);
            }
        }

        // Older builds kept settings next to the executable. Adopt those once so
        // an upgrade never looks like a fresh install.
        private void MigrateLegacySettingsIfNeeded()
        {
            try
            {
                if (File.Exists(_settingsPath))
                    return;

                var legacyPath = Path.Combine(AppContext.BaseDirectory, SettingsFileName);
                if (string.Equals(legacyPath, _settingsPath, StringComparison.OrdinalIgnoreCase))
                    return;
                if (!File.Exists(legacyPath))
                    return;

                var directory = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                File.Copy(legacyPath, _settingsPath, overwrite: false);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}

