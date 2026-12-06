using TopSpeed.Localization;
using TopSpeed.Speech;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        // Room host control: the host can rename the room. The server keeps every player who is
        // already in the room in it, so renaming never drops or re-adds anyone.
        private void UpdateRoomName()
        {
            if (!_state.Rooms.CurrentRoom.InRoom)
            {
                _speech.Speak(LocalizationService.Mark("You are not currently inside a game room."));
                return;
            }

            if (!_state.Rooms.CurrentRoom.IsHost)
            {
                _speech.Speak(LocalizationService.Mark("Only the host can change the room name."));
                return;
            }

            var session = SessionOrNull();
            if (session == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            _promptTextInput(
                LocalizationService.Mark("Enter the new room name."),
                _state.Rooms.CurrentRoom.RoomName,
                SpeechService.SpeakFlag.None,
                true,
                result =>
                {
                    if (result.Cancelled)
                        return;

                    var roomName = (result.Text ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(roomName))
                    {
                        _speech.Speak(LocalizationService.Mark("Room name cannot be empty."));
                        return;
                    }

                    if (string.Equals(roomName, _state.Rooms.CurrentRoom.RoomName, System.StringComparison.Ordinal))
                    {
                        _speech.Speak(LocalizationService.Mark("The room already has that name."));
                        return;
                    }

                    if (!TrySend(session.SendRoomSetName(roomName), LocalizationService.Mark("room name change request")))
                        return;
                });
        }
    }
}
