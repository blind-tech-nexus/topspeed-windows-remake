using System;
using System.Net;
using TopSpeed.Network;
using TopSpeed.Protocol;
using TopSpeed.Server.Config;
using TopSpeed.Server.Logging;
using TopSpeed.Server.Network;
using TopSpeed.Server.Protocol;
using Xunit;

namespace TopSpeed.Tests;

[Trait("Category", "Behavior")]
public sealed class ServerPlayerRenameBehaviorTests
{
    [Fact]
    public void Rename_ShouldUpdatePlayerNameInLobby()
    {
        using var fixture = new RenameFixture();
        var client = fixture.ConnectPlayer("pilot");

        fixture.Send(client, ClientPacketSerializer.WritePlayerRename("TurboFox"));

        fixture.Server.GetPlayerSnapshotForTest(1).Name.Should().Be("TurboFox");
        fixture.Server.GetPlayersSnapshot().Should().ContainSingle(p => p.Name == "TurboFox");
    }

    [Fact]
    public void Rename_ShouldUpdatePlayerNameWhenInRoomLobby()
    {
        using var fixture = new RenameFixture();
        var client = fixture.ConnectPlayer("pilot");
        fixture.Send(client, ClientPacketSerializer.WriteRoomCreate("TestRoom", GameRoomType.PlayersRace, 2));

        fixture.Send(client, ClientPacketSerializer.WritePlayerRename("Speedy"));

        fixture.Server.GetPlayerSnapshotForTest(1).Name.Should().Be("Speedy");
        fixture.Server.GetPlayersSnapshot().Should().ContainSingle(p => p.Name == "Speedy");
    }

    [Theory]
    [InlineData(RoomRaceState.Preparing)]
    [InlineData(RoomRaceState.Racing)]
    public void Rename_ShouldBeRejectedWhenRaceIsPreparingOrStarted(RoomRaceState raceState)
    {
        using var fixture = new RenameFixture();
        var client = new IPEndPoint(IPAddress.Loopback, 5100);
        var room = new GameRoom(10, "RaceRoom", GameRoomType.PlayersRace, 2)
        {
            HostId = 1,
            RaceState = raceState
        };
        var player = new PlayerConnection(client, 1, 0)
        {
            Name = "pilot",
            Handshake = HandshakeState.Complete,
            ServerPresenceAnnounced = true
        };
        fixture.Server.AddRoomForTest(room, player);

        fixture.Send(client, ClientPacketSerializer.WritePlayerRename("NewName"));

        fixture.Server.GetPlayerSnapshotForTest(1).Name.Should().Be("pilot");
    }

    [Fact]
    public void Rename_ShouldRejectInvalidOrDuplicateNameWithoutDisconnecting()
    {
        using var fixture = new RenameFixture(new ServerModerationSettings
        {
            MaxNameLength = 10,
            BlockRepeatedLettersInName = true,
            AllowDuplicateNames = false
        });
        fixture.ConnectPlayer("alpha", 5001);
        var client2 = fixture.ConnectPlayer("bravo", 5002);

        // Duplicate name
        fixture.Send(client2, ClientPacketSerializer.WritePlayerRename("alpha"));
        fixture.Server.GetPlayerSnapshotForTest(2).Name.Should().Be("bravo");
        fixture.Server.GetPlayerSnapshotForTest(2).LifecycleState.Should().Be(ConnectionLifecycleState.Connected);

        // Empty name
        fixture.Send(client2, ClientPacketSerializer.WritePlayerRename("   "));
        fixture.Server.GetPlayerSnapshotForTest(2).Name.Should().Be("bravo");
        fixture.Server.GetPlayerSnapshotForTest(2).LifecycleState.Should().Be(ConnectionLifecycleState.Connected);

        // Repeated letters
        fixture.Send(client2, ClientPacketSerializer.WritePlayerRename("loool"));
        fixture.Server.GetPlayerSnapshotForTest(2).Name.Should().Be("bravo");
        fixture.Server.GetPlayerSnapshotForTest(2).LifecycleState.Should().Be(ConnectionLifecycleState.Connected);

        // Too long
        fixture.Send(client2, ClientPacketSerializer.WritePlayerRename("abcdefghijk"));
        fixture.Server.GetPlayerSnapshotForTest(2).Name.Should().Be("bravo");
        fixture.Server.GetPlayerSnapshotForTest(2).LifecycleState.Should().Be(ConnectionLifecycleState.Connected);

        // Valid rename succeeds after rejections
        fixture.Send(client2, ClientPacketSerializer.WritePlayerRename("charlie"));
        fixture.Server.GetPlayerSnapshotForTest(2).Name.Should().Be("charlie");
    }

    [Fact]
    public void PlayerRenamePacket_ShouldRoundTripBetweenClientAndServerSerializers()
    {
        var clientBytes = ClientPacketSerializer.WritePlayerRename("RacerOne");
        PacketSerializer.TryReadPlayerRename(clientBytes, out var serverPacket).Should().BeTrue();
        serverPacket.Name.Should().Be("RacerOne");

        var serverBytes = PacketSerializer.WritePlayerRename("RacerTwo");
        ClientPacketSerializer.TryReadPlayerRename(serverBytes, out var clientPacket).Should().BeTrue();
        clientPacket.Name.Should().Be("RacerTwo");
    }

    private sealed class RenameFixture : IDisposable
    {
        private readonly Logger _logger;

        public RenameFixture(ServerModerationSettings? moderation = null)
        {
            _logger = new Logger(LogLevel.None, logFilePath: null, writeToConsole: false);
            Server = new RaceServer(new RaceServerConfig
            {
                MaxPlayers = 8,
                Moderation = moderation ?? new ServerModerationSettings
                {
                    MaxNameLength = 40,
                    BlockRepeatedLettersInName = true,
                    AllowDuplicateNames = true
                }
            }, _logger);
        }

        public RaceServer Server { get; }

        public IPEndPoint ConnectPlayer(string name, int port = 5001)
        {
            var endPoint = new IPEndPoint(IPAddress.Loopback, port);
            Server.InjectPacketForTest(endPoint, ClientPacketSerializer.WriteProtocolHello(new PacketProtocolHello
            {
                ClientVersion = ProtocolProfile.Current,
                MinSupported = ProtocolProfile.ClientSupported.MinSupported,
                MaxSupported = ProtocolProfile.ClientSupported.MaxSupported,
                ResumePlayerId = 0,
                ResumeToken = 0
            }));

            var hello = new byte[2 + ProtocolConstants.MaxPlayerNameLength];
            var helloWriter = new PacketWriter(hello);
            helloWriter.WriteByte(ProtocolConstants.Version);
            helloWriter.WriteByte((byte)Command.PlayerHello);
            helloWriter.WriteFixedString(name, ProtocolConstants.MaxPlayerNameLength);
            Server.InjectPacketForTest(endPoint, hello);
            return endPoint;
        }

        public void Send(IPEndPoint endPoint, byte[] payload)
        {
            Server.InjectPacketForTest(endPoint, payload);
        }

        public void Dispose()
        {
            Server.Dispose();
            _logger.Dispose();
        }
    }
}
