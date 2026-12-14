using System;
using TopSpeed.Protocol;

namespace TopSpeed.Server.Network
{
    // One private message kept by the server for both sides of a conversation.
    internal sealed class StoredSideMessage
    {
        public uint MessageId;
        public uint SenderId;
        public string SenderName = string.Empty;
        public uint RecipientId;
        public string RecipientName = string.Empty;
        public SideMessageKind Kind;
        public string Text = string.Empty;
        public string FileName = string.Empty;
        public uint AttachmentBytes;
        public uint TransferId;
        public long SentUtcTicks;
        public long SeenUtcTicks;
        public uint ReplyToMessageId;
        public string ReplySenderName = string.Empty;
        public string ReplyPreview = string.Empty;
        public string ForwardedFrom = string.Empty;
        public byte[]? AttachmentData;

        public PacketSideMessage ToPacket()
        {
            return new PacketSideMessage
            {
                MessageId = MessageId,
                SenderId = SenderId,
                SenderName = SenderName,
                RecipientId = RecipientId,
                RecipientName = RecipientName,
                Kind = Kind,
                Text = Text,
                FileName = FileName,
                AttachmentBytes = AttachmentBytes,
                TransferId = TransferId,
                SentUtcTicks = SentUtcTicks,
                SeenUtcTicks = SeenUtcTicks,
                ReplyToMessageId = ReplyToMessageId,
                ReplySenderName = ReplySenderName,
                ReplyPreview = ReplyPreview,
                ForwardedFrom = ForwardedFrom,
                State = SideMessageState.Delivered
            };
        }
    }

    // An attachment upload in flight. Chunks are relayed to the recipient as
    // they arrive, so the recipient can assemble the file without waiting for
    // the whole transfer to land on the server first.
    internal sealed class IncomingSideAttachment
    {
        public uint MessageId;
        public uint TransferId;
        public uint SenderId;
        public uint RecipientId;
        public SideMessageKind Kind;
        public string FileName = string.Empty;
        public uint TotalBytes;
        public uint BytesReceived;
        public uint LastProgressBytes;
        public uint NextChunkIndex;
        public byte[] Buffer = Array.Empty<byte>();
        public StoredSideMessage? Message;

        public bool IsComplete => TotalBytes > 0 && BytesReceived >= TotalBytes;
    }
}
