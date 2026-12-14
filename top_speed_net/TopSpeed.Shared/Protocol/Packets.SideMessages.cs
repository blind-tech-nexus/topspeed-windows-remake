namespace TopSpeed.Protocol
{
    // One stored private message. The same shape is used for new deliveries,
    // history replays, and attachment entries so the messenger has a single
    // rendering path.
    public sealed class PacketSideMessage
    {
        public uint MessageId;
        public uint SenderId;
        public byte SenderNumber;
        public string SenderName = string.Empty;
        public uint RecipientId;
        public string RecipientName = string.Empty;
        public SideMessageKind Kind;
        public string Text = string.Empty;
        public string FileName = string.Empty;
        public uint AttachmentBytes;
        public uint TransferId;
        public long SentUtcTicks;
        // When the recipient first saw this message. Zero means unseen.
        public long SeenUtcTicks;
        public uint ReplyToMessageId;
        public string ReplySenderName = string.Empty;
        public string ReplyPreview = string.Empty;
        public string ForwardedFrom = string.Empty;
        public SideMessageState State;
    }

    // Client -> server: send a text message.
    public sealed class PacketSideMessageSend
    {
        public uint RecipientId;
        public string Text = string.Empty;
        public uint ReplyToMessageId;
    }

    // Server -> client: a stored conversation is about to be replayed.
    public sealed class PacketSideMessageHistoryBegin
    {
        public uint PeerId;
        public string PeerName = string.Empty;
        public ushort Count;
    }

    // Client -> server: an attachment upload starts. The server assigns the
    // message id and relays the metadata to the recipient before any chunk.
    public sealed class PacketSideMessageAttachmentBegin
    {
        public uint TransferId;
        public uint RecipientId;
        public SideMessageKind Kind;
        public string FileName = string.Empty;
        public uint TotalBytes;
        public uint ReplyToMessageId;
        public string Text = string.Empty;
    }

    // Client -> server and server -> recipient: one attachment chunk.
    public sealed class PacketSideMessageAttachmentChunk
    {
        public uint MessageId;
        public uint TransferId;
        // 32-bit so a 200 megabyte attachment (about 233000 chunks of 900
        // bytes) fits without wrapping.
        public uint ChunkIndex;
        public byte[] Data = System.Array.Empty<byte>();
    }

    public sealed class PacketSideMessageAttachmentEnd
    {
        public uint MessageId;
        public uint TransferId;
    }

    // Server -> sender: attachment upload progress.
    public sealed class PacketSideMessageAttachmentProgress
    {
        public uint MessageId;
        public uint TransferId;
        public uint BytesSent;
        public uint TotalBytes;
        public bool Completed;
        public bool Cancelled;
        public bool Failed;
    }

    public sealed class PacketSideMessageAttachmentCancel
    {
        public uint MessageId;
        public uint TransferId;
    }

    // Client -> server: the player focused a received message. The server marks
    // that message and every older message from the same sender as seen.
    public sealed class PacketSideMessageSeen
    {
        public uint PeerId;
        public uint MessageId;
    }

    // Server -> original sender: the recipient has seen messages up to this one.
    public sealed class PacketSideMessageSeenState
    {
        public uint PeerId;
        public uint MessageId;
        public long SeenUtcTicks;
    }
}
