using System;
using TopSpeed.Input;
using TopSpeed.Localization;
using TopSpeed.Speech;

namespace TopSpeed.Game
{
    internal sealed partial class Game
    {
        // A configured title is bounded so it always fits a window title bar and
        // any spoken announcement. An empty title falls back to the default.
        private string GetGameWindowTitle()
        {
            var title = (_settings.GameWindowTitle ?? string.Empty).Trim();
            if (title.Length == 0)
                return DriveSettings.DefaultGameWindowTitle;
            if (title.Length > DriveSettings.MaxGameWindowTitleLength)
                title = title.Substring(0, DriveSettings.MaxGameWindowTitleLength).TrimEnd();
            return title.Length == 0 ? DriveSettings.DefaultGameWindowTitle : title;
        }

        private void ApplyGameWindowTitle()
        {
            _window.SetTitle(GetGameWindowTitle());
        }

        private void EditGameWindowTitle()
        {
            BeginPromptTextInput(
                LocalizationService.Format(
                    LocalizationService.Mark("Enter the game window title, up to {0} characters."),
                    DriveSettings.MaxGameWindowTitleLength),
                GetGameWindowTitle(),
                SpeechService.SpeakFlag.None,
                true,
                result =>
                {
                    if (result.Cancelled)
                        return;

                    var title = (result.Text ?? string.Empty).Trim();
                    if (title.Length == 0)
                    {
                        _speech.Speak(LocalizationService.Mark("The game window title cannot be empty."));
                        return;
                    }

                    var shortened = false;
                    if (title.Length > DriveSettings.MaxGameWindowTitleLength)
                    {
                        title = title.Substring(0, DriveSettings.MaxGameWindowTitleLength).TrimEnd();
                        shortened = true;
                    }

                    if (title.Length == 0)
                    {
                        _speech.Speak(LocalizationService.Mark("The game window title cannot be empty."));
                        return;
                    }

                    var unchanged = string.Equals(title, GetGameWindowTitle(), StringComparison.Ordinal);
                    _settings.GameWindowTitle = title;
                    if (!unchanged)
                        SaveSettings();
                    ApplyGameWindowTitle();
                    _menuRegistry.RefreshGeneralSettingsMenu();

                    if (shortened)
                    {
                        _speech.Speak(LocalizationService.Format(
                            LocalizationService.Mark("The title is limited to {0} characters. Game window title set to {1}."),
                            DriveSettings.MaxGameWindowTitleLength,
                            title));
                        return;
                    }

                    if (unchanged)
                    {
                        _speech.Speak(LocalizationService.Format(
                            LocalizationService.Mark("The game window title remains {0}."),
                            title));
                        return;
                    }

                    _speech.Speak(LocalizationService.Format(
                        LocalizationService.Mark("Game window title set to {0}."),
                        title));
                });
        }
    }
}
