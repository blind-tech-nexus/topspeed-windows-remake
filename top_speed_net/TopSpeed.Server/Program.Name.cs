using System;
using TopSpeed.Localization;
using TopSpeed.Server.Commands;
using TopSpeed.Server.Config;
using TopSpeed.Server.Logging;

namespace TopSpeed.Server
{
    internal static partial class Program
    {
        private const int InteractiveServerNameLength = 32;

        // Asks the operator for the name broadcast on the local network before
        // the server starts. Pressing ENTER accepts the configured name (or the
        // built-in default when nothing is configured).
        private static void PromptForServerName(
            ServerSettings settings,
            ServerSettingsStore store,
            string[] args,
            Logger logger)
        {
            if (Console.IsInputRedirected)
                return;

            if (!string.IsNullOrWhiteSpace(GetArgumentValue(args, "--server-name"))
                || !string.IsNullOrWhiteSpace(GetArgumentValue(args, "--name")))
            {
                return;
            }

            var current = (settings.Name ?? string.Empty).Trim();
            var prompt = current.Length == 0
                ? LocalizationService.Format(
                    LocalizationService.Mark("Enter the server name shown on the local network (max {0} characters). Press ENTER to use the default name:"),
                    InteractiveServerNameLength)
                : LocalizationService.Format(
                    LocalizationService.Mark("Enter the server name shown on the local network (max {0} characters). Press ENTER to keep {1}:"),
                    InteractiveServerNameLength,
                    current);

            ConsoleSink.WriteLine(string.Empty);
            if (!CommandInput.TryPromptText(prompt, InteractiveServerNameLength, allowEmpty: true, out var entered))
                return;

            var name = (entered ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                ConsoleSink.WriteLine(LocalizationService.Format(
                    LocalizationService.Mark("Server name: {0}."),
                    current.Length == 0
                        ? LocalizationService.Mark("the default name")
                        : current));
                return;
            }

            settings.Name = name;
            store.Save(settings, logger);
            ConsoleSink.WriteLine(LocalizationService.Format(
                LocalizationService.Mark("Server name set to {0}."),
                name));
        }
    }
}
