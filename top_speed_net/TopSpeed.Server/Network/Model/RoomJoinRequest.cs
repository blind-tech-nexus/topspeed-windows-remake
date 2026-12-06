using System;

namespace TopSpeed.Server.Network
{
    // A player who asked to join a room and is waiting for the host's accept/decline decision.
    internal sealed class RoomJoinRequest
    {
        public RoomJoinRequest(uint playerId, string playerName, DateTime requestedUtc)
        {
            PlayerId = playerId;
            PlayerName = playerName ?? string.Empty;
            RequestedUtc = requestedUtc;
        }

        public uint PlayerId { get; }
        public string PlayerName { get; }
        public DateTime RequestedUtc { get; }
    }
}