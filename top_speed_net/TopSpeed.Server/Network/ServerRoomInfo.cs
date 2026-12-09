namespace TopSpeed.Server.Network
{
    internal readonly struct ServerRoomMemberInfo
    {
        public ServerRoomMemberInfo(string name, byte playerNumber, bool isHost)
        {
            Name = name;
            PlayerNumber = playerNumber;
            IsHost = isHost;
        }

        public string Name { get; }
        public byte PlayerNumber { get; }
        public bool IsHost { get; }
    }

    internal readonly struct ServerRoomInfo
    {
        public ServerRoomInfo(uint roomId, string name, TopSpeed.Protocol.RoomRaceState raceState, byte playersToStart, ServerRoomMemberInfo[] players)
        {
            RoomId = roomId;
            Name = name;
            RaceState = raceState;
            PlayersToStart = playersToStart;
            Players = players;
        }

        public uint RoomId { get; }
        public string Name { get; }
        public TopSpeed.Protocol.RoomRaceState RaceState { get; }
        public byte PlayersToStart { get; }
        public ServerRoomMemberInfo[] Players { get; }
    }
}
