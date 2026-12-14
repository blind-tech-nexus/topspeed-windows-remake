namespace TopSpeed.Protocol
{
    public enum CarType : byte
    {
        Vehicle1 = 0,
        Vehicle2 = 1,
        Vehicle3 = 2,
        Vehicle4 = 3,
        Vehicle5 = 4,
        Vehicle6 = 5,
        Vehicle7 = 6,
        Vehicle8 = 7,
        Vehicle9 = 8,
        Vehicle10 = 9,
        Vehicle11 = 10,
        Vehicle12 = 11,
        CustomVehicle = 12
    }

    public enum PlayerState : byte
    {
        Undefined = 0,
        NotReady = 1,
        AwaitingStart = 2,
        Racing = 3,
        Finished = 4,
        Pitting = 5
    }

    public enum OnlinePresenceState : byte
    {
        Available = 0,
        PreparingToRace = 1,
        Racing = 2
    }

    public enum VehicleAction : byte
    {
        Engine = 0,
        Start = 1,
        Horn = 2,
        Throttle = 3,
        Crash = 4,
        Brake = 5,
        Backfire = 6,
        Stop = 7
    }

    public enum LiveCodec : byte
    {
        None = 0,
        Opus = 1
    }

    public enum Command : byte
    {
        Disconnect = 0,
        PlayerNumber = 1,
        PlayerData = 2,
        PlayerState = 3,
        StartRace = 4,
        StopRace = 5,
        RaceAborted = 6,
        PlayerDataToServer = 7,
        PlayerFinalize = 9,
        PlayerStarted = 10,
        PlayerCrashed = 11,
        PlayerBumped = 12,
        PlayerDisconnected = 13,
        LoadCustomTrack = 14,
        PlayerHello = 15,
        ServerInfo = 16,
        KeepAlive = 17,
        Ping = 18,
        Pong = 19,
        PlayerJoined = 20,
        RoomListRequest = 21,
        RoomList = 22,
        RoomCreate = 23,
        RoomJoin = 24,
        RoomLeave = 25,
        RoomState = 26,
        RoomSetTrack = 27,
        RoomSetLaps = 28,
        RoomStartRace = 29,
        ProtocolMessage = 30,
        RoomSetPlayersToStart = 31,
        RoomAddBot = 32,
        RoomRemoveBot = 33,
        RoomPrepareRace = 34,
        RoomPlayerReady = 35,
        PlayerMediaBegin = 36,
        PlayerMediaChunk = 37,
        PlayerMediaEnd = 38,
        RaceSnapshot = 39,
        RoomStateRequest = 40,
        RoomEvent = 41,
        RoomGetRequest = 42,
        RoomGet = 43,
        ProtocolHello = 44,
        ProtocolWelcome = 45,
        PlayerLiveStart = 46,
        PlayerLiveFrame = 47,
        PlayerLiveStop = 48,
        RoomPlayerWithdraw = 49,
        OnlinePlayersRequest = 50,
        OnlinePlayers = 51,
        RoomSetGameRules = 52,
        RoomRaceStateChanged = 53,
        RoomRacePlayerFinished = 54,
        RoomRaceCompleted = 55,
        RoomRaceAborted = 56,
        RoomRaceControl = 57,
        RoomSetTrackV2 = 58,
        TrackPackageUploadBegin = 59,
        TrackPackageUploadChunk = 60,
        TrackPackageUploadEnd = 61,
        TrackPackageUploadResult = 62,
        TrackPackageTransferBegin = 63,
        TrackPackageTransferChunk = 64,
        TrackPackageTransferEnd = 65,
        TrackPackageReady = 66,
        TrackPackageCatalogRequest = 67,
        TrackPackageCatalog = 68,
        ClientHeartbeat = 69,
        ServerHeartbeat = 70,
        PlayerVoiceStart = 71,
        PlayerVoiceFrame = 72,
        PlayerVoiceStop = 73,
        PlayerCommunicatorMediaBegin = 74,
        PlayerCommunicatorMediaChunk = 75,
        PlayerCommunicatorMediaEnd = 76,
        PlayerCommunicatorMediaState = 77,
        VehiclePackageTransferBegin = 78,
        VehiclePackageTransferChunk = 79,
        VehiclePackageTransferEnd = 80,
        VehiclePackageReady = 81,
        VehiclePackageCatalogRequest = 82,
        VehiclePackageCatalog = 83,
        RoomPlayerVehicle = 84,
        // Client asking for a vehicle package it does not already hold. Packages are sent only in
        // reply to this, so a client that already has one never receives it again.
        VehiclePackageRequest = 85,
        PlayerRename = 86,
        // Server -> room host: someone asked to join and is waiting for a decision.
        RoomJoinRequest = 87,
        // Room host -> server: accept or decline a pending join request.
        RoomJoinDecision = 88,
        // Room host -> server: rename the room without changing its membership.
        RoomSetName = 89,
        // Player who is waiting for a host decision -> server: withdraw the request.
        RoomJoinCancel = 90,
        // Server -> room host: a pending request was withdrawn, timed out, or the
        // requester left. The host dismisses the matching prompt.
        RoomJoinCancelled = 91,
        // Room host -> server: promote, remove, or ban a room member.
        RoomPlayerAction = 92,
        // Client -> server: a private text message that is not tied to a room.
        SideMessageSend = 93,
        // Client -> server: ask for the stored history of a private conversation.
        SideMessageHistoryRequest = 94,
        // Server -> client: the next stored conversation is about to be replayed.
        SideMessageHistoryBegin = 95,
        // Server -> client: the stored conversation replay is complete.
        SideMessageHistoryEnd = 96,
        // Server -> client: one private message (new or replayed from history).
        SideMessageDelivery = 97,
        // Client -> server: remove a message from the local side of a conversation.
        SideMessageDelete = 98,
        // Server -> client: acknowledge a delete with the owning conversation.
        SideMessageDeleted = 99,
        // Client -> server: copy an existing message to another player.
        SideMessageForward = 100,
        // Client -> server: start a private attachment transfer (voice or file).
        SideMessageAttachmentBegin = 101,
        // Client -> server: one private attachment chunk.
        SideMessageAttachmentChunk = 102,
        // Client -> server: the private attachment transfer is complete.
        SideMessageAttachmentEnd = 103,
        // Server -> client (sender): upload progress for a private attachment.
        SideMessageAttachmentProgress = 104,
        // Client -> server: abort a private attachment transfer.
        SideMessageAttachmentCancel = 105,
        // Client -> server: a received private message was focused, so the
        // sender can show "Seen".
        SideMessageSeen = 106,
        // Server -> sender: the recipient has seen messages up to this one.
        SideMessageSeenState = 107
    }

    public enum SideMessageKind : byte
    {
        Text = 0,
        Voice = 1,
        File = 2
    }

    public enum SideMessageState : byte
    {
        Delivered = 0,
        Sending = 1,
        Cancelled = 2,
        Failed = 3
    }

    public enum ProtocolMessageCode : byte
    {
        None = 0,
        Ok = 1,
        Failed = 2,
        NotHost = 3,
        RoomFull = 4,
        RoomNotFound = 5,
        InvalidTrack = 6,
        InvalidLaps = 7,
        NotInRoom = 8,
        InvalidPlayersToStart = 9,
        ServerPlayerConnected = 10,
        ServerPlayerDisconnected = 11,
        Chat = 12,
        RoomChat = 13,
        RoomJoinDeclined = 14
    }

    public enum GameRoomType : byte
    {
        BotsRace = 0,
        OneOnOne = 1,
        PlayersRace = 2
    }

    public enum RoomEventKind : byte
    {
        None = 0,
        RoomCreated = 1,
        RoomRemoved = 2,
        RoomSummaryUpdated = 3,
        HostChanged = 4,
        TrackChanged = 5,
        LapsChanged = 6,
        PlayersToStartChanged = 7,
        ParticipantJoined = 8,
        ParticipantLeft = 9,
        ParticipantStateChanged = 10,
        BotAdded = 11,
        BotRemoved = 12,
        PrepareStarted = 13,
        PrepareCancelled = 14,
        RaceStarted = 15,
        RaceStopped = 16,
        GameRulesChanged = 17,
        RacePaused = 18,
        RaceResumed = 19,
        ParticipantRenamed = 20,
        RoomNameChanged = 21,
        // A room admin removed the player. ActorPlayerName holds the admin.
        ParticipantRemoved = 22,
        // A room admin banned the player from this room. ActorPlayerName holds
        // the admin.
        ParticipantBanned = 23
    }

    public enum RoomMemberAction : byte
    {
        None = 0,
        MakeAdmin = 1,
        Remove = 2,
        Ban = 3
    }

    public enum RoomRaceState : byte
    {
        Lobby = 0,
        Preparing = 1,
        Racing = 2,
        Completed = 3,
        Aborted = 4
    }

    public enum RoomRaceResultStatus : byte
    {
        None = 0,
        Pending = 1,
        Finished = 2,
        Dnf = 3
    }

    public enum RoomRaceAbortReason : byte
    {
        None = 0,
        InvalidTrack = 1,
        InternalError = 2
    }

    public enum RoomRaceControlAction : byte
    {
        None = 0,
        CancelPrepare = 1,
        Pause = 2,
        Resume = 3,
        Stop = 4
    }

    public enum MediaTransferState : byte
    {
        Idle = 0,
        Receiving = 1,
        Complete = 2,
        Cancelled = 3,
        Expired = 4
    }

    public enum ConnectionLifecycleState : byte
    {
        TransportConnected = 0,
        ProtocolNegotiated = 1,
        PlayerIdentified = 2,
        SessionReady = 3,
        InRoom = 4,
        Active = 5,
        SuspectedLost = 6,
        Reconnecting = 7,
        Resumed = 8,
        Expired = 9,
        Closed = 10,

        // Backward-compatible aliases for previous lifecycle labels.
        Connected = Active,
        Suspended = SuspectedLost
    }

    public enum MultiplayerConnectionState : byte
    {
        Connecting = 0,
        Connected = 1,
        ConnectionLostSuspected = 2,
        DisconnectedCleanly = 3,
        TimedOut = 4,
        Kicked = 5,
        ServerShutdown = 6,
        ProtocolError = 7
    }

    public enum MultiplayerDisconnectReason : byte
    {
        Unknown = 0,
        DisconnectedCleanly = 1,
        TimedOut = 2,
        Kicked = 3,
        ServerShutdown = 4,
        ProtocolError = 5,
        ConnectionFailed = 6,
        ConnectionRejected = 7,
        NetworkError = 8,
        HostUnreachable = 9,
        UnknownHost = 10,
        PeerNotFound = 11,
        LocalDisconnect = 12,
        ReconnectRequested = 13
    }

    public enum ProtocolCompatStatus : byte
    {
        None = 0,
        Exact = 1,
        CompatibleDowngrade = 2,
        ClientTooOld = 3,
        ClientTooNew = 4,
        NoCommonVersion = 5
    }
}
