using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        public void HandleRoomState(PacketRoomState roomState)
        {
            _roomsFlow.HandleRoomState(roomState);
        }

        internal void HandleRoomStateCore(PacketRoomState roomState)
        {
            var change = _roomReducer.ApplyRoomState(roomState);
            if (change.Applied)
                SyncClientStateFromRoomStore();
            // Prompts belong to the room the host was in; drop them when the room is left or swapped
            // so a later room does not inherit a stuck prompt. A pending join dialog is only closed
            // when the state is an actual room change (accepted or left), not by an unrelated lobby
            // snapshot that arrives while the host is still deciding.
            if (!_state.Rooms.CurrentRoom.InRoom || change.PreviousRoomId != _state.Rooms.CurrentRoom.RoomId)
                ResetJoinRequests(closePendingDialog: _state.Rooms.CurrentRoom.InRoom || change.WasInRoom);
            else if (change.PreviousIsHost && !_state.Rooms.CurrentRoom.IsHost)
                ResetJoinRequests(closePendingDialog: false);
            _roomUi.HandleRoomState(change);
        }
    }
}

