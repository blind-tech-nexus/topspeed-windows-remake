using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        public void HandleRoomJoinRequest(PacketRoomJoinRequest request)
        {
            _roomsFlow.HandleRoomJoinRequest(request);
        }

        public void HandleRoomJoinCancelled(PacketRoomJoinCancelled cancelled)
        {
            HandleRoomJoinCancelledCore(cancelled);
        }
    }
}
