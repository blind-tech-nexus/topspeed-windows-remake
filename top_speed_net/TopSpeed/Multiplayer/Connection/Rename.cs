using System;
using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Runtime;
using TopSpeed.Speech;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private bool CanRenameCallSignCore()
        {
            var session = SessionOrNull();
            if (session == null || !session.IsConnected)
                return false;

            if (_state.Rooms.CurrentRoom.InRoom)
            {
                var raceState = RoomRules.NormalizeRaceState(_state.Rooms.CurrentRoom.RaceState);
                if (raceState == RoomRaceState.Preparing || raceState == RoomRaceState.Racing)
                    return false;
            }

            return true;
        }

        private void OpenRenameCallSignInput()
        {
            var session = SessionOrNull();
            if (session == null || !session.IsConnected)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            if (_state.Rooms.CurrentRoom.InRoom)
            {
                var raceState = RoomRules.NormalizeRaceState(_state.Rooms.CurrentRoom.RaceState);
                if (raceState == RoomRaceState.Preparing || raceState == RoomRaceState.Racing)
                {
                    _speech.Speak(LocalizationService.Mark("Cannot change call sign while a race is starting or in progress."));
                    return;
                }
            }

            _promptTextInput(
                LocalizationService.Mark("Enter your new call sign."),
                session.PlayerName,
                SpeechService.SpeakFlag.None,
                true,
                HandleRenameCallSignInput);
        }

        private void HandleRenameCallSignInput(TextInputResult result)
        {
            if (result.Cancelled)
                return;

            var session = SessionOrNull();
            if (session == null || !session.IsConnected)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            if (_state.Rooms.CurrentRoom.InRoom)
            {
                var raceState = RoomRules.NormalizeRaceState(_state.Rooms.CurrentRoom.RaceState);
                if (raceState == RoomRaceState.Preparing || raceState == RoomRaceState.Racing)
                {
                    _speech.Speak(LocalizationService.Mark("Cannot change call sign while a race is starting or in progress."));
                    return;
                }
            }

            var trimmed = (result.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                _speech.Speak(LocalizationService.Mark("Call sign cannot be empty."));
                return;
            }

            if (trimmed.Length > ProtocolConstants.MaxPlayerNameLength)
            {
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Call sign cannot exceed {0} characters."),
                    ProtocolConstants.MaxPlayerNameLength));
                return;
            }

            if (string.Equals(trimmed, session.PlayerName, StringComparison.Ordinal))
            {
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Call sign is already {0}."),
                    trimmed));
                return;
            }

            TrySend(session.SendPlayerRename(trimmed), LocalizationService.Mark("rename call sign"));
        }

        internal void HandlePlayerRenamedCore(string newName)
        {
            var normalized = (newName ?? string.Empty).Trim();
            _state.Connection.PendingCallSign = normalized;

            var session = SessionOrNull();
            if (session != null && _state.Rooms.OnlinePlayers.Players != null)
            {
                var onlinePlayers = _state.Rooms.OnlinePlayers.Players;
                var updatedOnline = false;
                for (var i = 0; i < onlinePlayers.Length; i++)
                {
                    if (onlinePlayers[i] != null && onlinePlayers[i].PlayerId == session.PlayerId)
                    {
                        onlinePlayers[i].Name = normalized;
                        updatedOnline = true;
                        break;
                    }
                }

                if (updatedOnline && string.Equals(_menu.CurrentId, MultiplayerMenuKeys.OnlinePlayers, StringComparison.Ordinal))
                    RebuildOnlinePlayersMenu();
            }

            if (!string.IsNullOrWhiteSpace(normalized))
            {
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Call sign changed to {0}."),
                    normalized));
            }
        }
    }
}
