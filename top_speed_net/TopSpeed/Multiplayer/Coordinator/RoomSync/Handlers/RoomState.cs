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
            // so a later room does not inherit a stuck prompt.
            if (!_state.Rooms.CurrentRoom.InRoom || change.PreviousRoomId != _state.Rooms.CurrentRoom.RoomId)
                ResetJoinRequests();
            _roomUi.HandleRoomState(change);
        }
    }
}

