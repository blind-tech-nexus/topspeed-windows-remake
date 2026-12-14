using TopSpeed.Menu;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private bool HandleLobbyClose(CloseEvent _)
        {
            OpenDisconnectConfirmation();
            return true;
        }

        private bool HandleRoomControlsClose(CloseEvent _)
        {
            if (!_state.Rooms.CurrentRoom.InRoom)
            {
                _menu.ShowRoot(MultiplayerMenuKeys.Lobby);
                return true;
            }

            OpenLeaveRoomConfirmation();
            return true;
        }

        private bool HandleSavedServerFormClose(CloseEvent _)
        {
            CloseSavedServerForm();
            return true;
        }

        private bool HandleRoomOptionsClose(CloseEvent _)
        {
            CancelRoomOptionsChanges();
            return false;
        }

        private bool HandleRoomGameRulesClose(CloseEvent _)
        {
            if (!TryApplyRoomGameRulesDraft(announceNotConnected: true, out var appliedAny))
                return true;
            return false;
        }

        private bool HandleLoadoutVehicleClose(CloseEvent _)
        {
            OpenLoadoutExitConfirmation();
            return true;
        }

        // Leaving the conversation stops an in-progress recording so the
        // microphone is never left open behind another screen.
        private bool HandleSideMessengerChatClose(CloseEvent _)
        {
            if (Messenger.Recording || !string.IsNullOrWhiteSpace(Messenger.RecordedVoicePath))
                CancelSideMessageVoiceRecording();
            _sideMessageVoicePlayer.Stop();
            Messenger.ClearComposer();

            // The player list underneath must reflect who is online now that the
            // user is going back to it.
            RequestSideMessengerPlayersRefresh();
            return false;
        }
    }
}
