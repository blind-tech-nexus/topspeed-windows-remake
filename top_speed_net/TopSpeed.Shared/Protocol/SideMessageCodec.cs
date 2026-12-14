using System;

namespace TopSpeed.Protocol
{
    // Wire codec for the private side messenger. The layout is intentionally
    // fixed width so a malformed or truncated packet fails validation instead
    // of reading past the buffer. Both endpoints use this single codec.
    public static class SideMessageCodec
    {
        private const int NameSize = ProtocolConstants.MaxPlayerNameLength;
        private const int TextSize = SideMessageRules.MaxTextLength;
        private const int FileNameSize = SideMessageRules.MaxFileNameLength;
        private const int ReplyPreviewSize = SideMessageRules.MaxReplyPreviewLength;
        private const int MessagePayloadSize =
            4 + 4 + 1 + NameSize + 4 + NameSize + 1 + TextSize + FileNameSize + 4 + 4 + 8 + 8 + 4 + NameSize + ReplyPreviewSize + NameSize + 1;
        private const int SeenPayloadSize = 4 + 4;
        private const int SeenStatePayloadSize = 4 + 4 + 8;
        private const int HistoryBeginPayloadSize = 4 + NameSize + 2;
        private const int HistoryEndPayloadSize = 4;
        private const int SendPayloadSize = 4 + TextSize + 4;
        private const int DeletePayloadSize = 4 + 4;
        private const int ForwardPayloadSize = 4 + 4;
        private const int AttachmentBeginPayloadSize = 4 + 4 + 1 + FileNameSize + 4 + 4 + TextSize;
        private const int AttachmentChunkHeaderSize = 4 + 4 + 4 + 2;
        private const int AttachmentEndPayloadSize = 4 + 4;
        private const int AttachmentProgressPayloadSize = 4 + 4 + 4 + 4 + 1 + 1 + 1;
        private const int AttachmentCancelPayloadSize = 4 + 4;

        public static byte[] WriteMessage(Command command, PacketSideMessage message)
        {
            if (message == null)
                throw new ArgumentNullException(nameof(message));

            var buffer = NewPacket(command, MessagePayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, command);
            writer.WriteUInt32(message.MessageId);
            writer.WriteUInt32(message.SenderId);
            writer.WriteByte(message.SenderNumber);
            writer.WriteFixedString(message.SenderName ?? string.Empty, NameSize);
            writer.WriteUInt32(message.RecipientId);
            writer.WriteFixedString(message.RecipientName ?? string.Empty, NameSize);
            writer.WriteByte((byte)message.Kind);
            writer.WriteFixedString(message.Text ?? string.Empty, TextSize);
            writer.WriteFixedString(message.FileName ?? string.Empty, FileNameSize);
            writer.WriteUInt32(message.AttachmentBytes);
            writer.WriteUInt32(message.TransferId);
            writer.WriteUInt64((ulong)message.SentUtcTicks);
            writer.WriteUInt64((ulong)message.SeenUtcTicks);
            writer.WriteUInt32(message.ReplyToMessageId);
            writer.WriteFixedString(message.ReplySenderName ?? string.Empty, NameSize);
            writer.WriteFixedString(message.ReplyPreview ?? string.Empty, ReplyPreviewSize);
            writer.WriteFixedString(message.ForwardedFrom ?? string.Empty, NameSize);
            writer.WriteByte((byte)message.State);
            return buffer;
        }

        public static bool TryReadMessage(byte[] data, out PacketSideMessage message)
        {
            message = new PacketSideMessage();
            if (!TryOpen(data, Command.SideMessageDelivery, MessagePayloadSize, out var reader))
                return false;

            message.MessageId = reader.ReadUInt32();
            message.SenderId = reader.ReadUInt32();
            message.SenderNumber = reader.ReadByte();
            message.SenderName = reader.ReadFixedString(NameSize);
            message.RecipientId = reader.ReadUInt32();
            message.RecipientName = reader.ReadFixedString(NameSize);
            message.Kind = (SideMessageKind)reader.ReadByte();
            message.Text = reader.ReadFixedString(TextSize);
            message.FileName = reader.ReadFixedString(FileNameSize);
            message.AttachmentBytes = reader.ReadUInt32();
            message.TransferId = reader.ReadUInt32();
            message.SentUtcTicks = (long)reader.ReadUInt64();
            message.SeenUtcTicks = (long)reader.ReadUInt64();
            message.ReplyToMessageId = reader.ReadUInt32();
            message.ReplySenderName = reader.ReadFixedString(NameSize);
            message.ReplyPreview = reader.ReadFixedString(ReplyPreviewSize);
            message.ForwardedFrom = reader.ReadFixedString(NameSize);
            message.State = (SideMessageState)reader.ReadByte();
            return PacketValidation.IsValidSideMessage(message);
        }

        public static byte[] WriteSend(PacketSideMessageSend packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageSend, SendPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageSend);
            writer.WriteUInt32(packet.RecipientId);
            writer.WriteFixedString(packet.Text ?? string.Empty, TextSize);
            writer.WriteUInt32(packet.ReplyToMessageId);
            return buffer;
        }

        public static bool TryReadSend(byte[] data, out PacketSideMessageSend packet)
        {
            packet = new PacketSideMessageSend();
            if (!TryOpen(data, Command.SideMessageSend, SendPayloadSize, out var reader))
                return false;

            packet.RecipientId = reader.ReadUInt32();
            packet.Text = reader.ReadFixedString(TextSize);
            packet.ReplyToMessageId = reader.ReadUInt32();
            return PacketValidation.IsValidPlayerId(packet.RecipientId)
                && SideMessageRules.IsValidText(packet.Text);
        }

        public static byte[] WriteHistoryRequest(uint peerId)
        {
            var buffer = NewPacket(Command.SideMessageHistoryRequest, 4);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageHistoryRequest);
            writer.WriteUInt32(peerId);
            return buffer;
        }

        public static bool TryReadHistoryRequest(byte[] data, out uint peerId)
        {
            peerId = 0;
            if (!TryOpen(data, Command.SideMessageHistoryRequest, 4, out var reader))
                return false;

            peerId = reader.ReadUInt32();
            return PacketValidation.IsValidPlayerId(peerId);
        }

        public static byte[] WriteHistoryBegin(PacketSideMessageHistoryBegin packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageHistoryBegin, HistoryBeginPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageHistoryBegin);
            writer.WriteUInt32(packet.PeerId);
            writer.WriteFixedString(packet.PeerName ?? string.Empty, NameSize);
            writer.WriteUInt16(packet.Count);
            return buffer;
        }

        public static bool TryReadHistoryBegin(byte[] data, out PacketSideMessageHistoryBegin packet)
        {
            packet = new PacketSideMessageHistoryBegin();
            if (!TryOpen(data, Command.SideMessageHistoryBegin, HistoryBeginPayloadSize, out var reader))
                return false;

            packet.PeerId = reader.ReadUInt32();
            packet.PeerName = reader.ReadFixedString(NameSize);
            packet.Count = reader.ReadUInt16();
            return PacketValidation.IsValidPlayerId(packet.PeerId);
        }

        public static byte[] WriteHistoryEnd(uint peerId)
        {
            var buffer = NewPacket(Command.SideMessageHistoryEnd, HistoryEndPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageHistoryEnd);
            writer.WriteUInt32(peerId);
            return buffer;
        }

        public static bool TryReadHistoryEnd(byte[] data, out uint peerId)
        {
            peerId = 0;
            if (!TryOpen(data, Command.SideMessageHistoryEnd, HistoryEndPayloadSize, out var reader))
                return false;

            peerId = reader.ReadUInt32();
            return PacketValidation.IsValidPlayerId(peerId);
        }

        public static byte[] WriteDelete(uint peerId, uint messageId)
        {
            var buffer = NewPacket(Command.SideMessageDelete, DeletePayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageDelete);
            writer.WriteUInt32(peerId);
            writer.WriteUInt32(messageId);
            return buffer;
        }

        public static bool TryReadDelete(byte[] data, out uint peerId, out uint messageId)
        {
            peerId = 0;
            messageId = 0;
            if (!TryOpen(data, Command.SideMessageDelete, DeletePayloadSize, out var reader))
                return false;

            peerId = reader.ReadUInt32();
            messageId = reader.ReadUInt32();
            return PacketValidation.IsValidPlayerId(peerId) && messageId != 0;
        }

        public static byte[] WriteDeleted(uint peerId, uint messageId)
        {
            var buffer = NewPacket(Command.SideMessageDeleted, DeletePayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageDeleted);
            writer.WriteUInt32(peerId);
            writer.WriteUInt32(messageId);
            return buffer;
        }

        public static bool TryReadDeleted(byte[] data, out uint peerId, out uint messageId)
        {
            peerId = 0;
            messageId = 0;
            if (!TryOpen(data, Command.SideMessageDeleted, DeletePayloadSize, out var reader))
                return false;

            peerId = reader.ReadUInt32();
            messageId = reader.ReadUInt32();
            return messageId != 0;
        }

        public static byte[] WriteForward(uint messageId, uint recipientId)
        {
            var buffer = NewPacket(Command.SideMessageForward, ForwardPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageForward);
            writer.WriteUInt32(messageId);
            writer.WriteUInt32(recipientId);
            return buffer;
        }

        public static bool TryReadForward(byte[] data, out uint messageId, out uint recipientId)
        {
            messageId = 0;
            recipientId = 0;
            if (!TryOpen(data, Command.SideMessageForward, ForwardPayloadSize, out var reader))
                return false;

            messageId = reader.ReadUInt32();
            recipientId = reader.ReadUInt32();
            return messageId != 0 && PacketValidation.IsValidPlayerId(recipientId);
        }

        public static byte[] WriteAttachmentBegin(PacketSideMessageAttachmentBegin packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageAttachmentBegin, AttachmentBeginPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageAttachmentBegin);
            writer.WriteUInt32(packet.TransferId);
            writer.WriteUInt32(packet.RecipientId);
            writer.WriteByte((byte)packet.Kind);
            writer.WriteFixedString(packet.FileName ?? string.Empty, FileNameSize);
            writer.WriteUInt32(packet.TotalBytes);
            writer.WriteUInt32(packet.ReplyToMessageId);
            writer.WriteFixedString(packet.Text ?? string.Empty, TextSize);
            return buffer;
        }

        public static bool TryReadAttachmentBegin(byte[] data, out PacketSideMessageAttachmentBegin packet)
        {
            packet = new PacketSideMessageAttachmentBegin();
            if (!TryOpen(data, Command.SideMessageAttachmentBegin, AttachmentBeginPayloadSize, out var reader))
                return false;

            packet.TransferId = reader.ReadUInt32();
            packet.RecipientId = reader.ReadUInt32();
            packet.Kind = (SideMessageKind)reader.ReadByte();
            packet.FileName = reader.ReadFixedString(FileNameSize);
            packet.TotalBytes = reader.ReadUInt32();
            packet.ReplyToMessageId = reader.ReadUInt32();
            packet.Text = reader.ReadFixedString(TextSize);
            return packet.TransferId != 0
                && PacketValidation.IsValidPlayerId(packet.RecipientId)
                && (packet.Kind == SideMessageKind.Voice || packet.Kind == SideMessageKind.File)
                && SideMessageRules.IsValidFileName(packet.FileName)
                && SideMessageRules.IsValidAttachmentLength(packet.TotalBytes)
                && (packet.Kind == SideMessageKind.Voice
                    ? SideMessageRules.IsVoiceExtension(packet.FileName)
                    : SideMessageRules.IsSupportedExtension(packet.FileName));
        }

        public static byte[] WriteAttachmentChunk(Command command, PacketSideMessageAttachmentChunk packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var data = packet.Data ?? Array.Empty<byte>();
            if (data.Length > ProtocolConstants.MaxMediaChunkBytes)
                throw new ArgumentOutOfRangeException(nameof(packet), "Attachment chunk exceeds the protocol limit.");

            var buffer = NewPacket(command, AttachmentChunkHeaderSize + data.Length);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, command);
            writer.WriteUInt32(packet.MessageId);
            writer.WriteUInt32(packet.TransferId);
            writer.WriteUInt32(packet.ChunkIndex);
            writer.WriteUInt16((ushort)data.Length);
            if (data.Length > 0)
                Array.Copy(data, 0, buffer, 2 + AttachmentChunkHeaderSize, data.Length);
            return buffer;
        }

        public static bool TryReadAttachmentChunk(byte[] data, Command command, out PacketSideMessageAttachmentChunk packet)
        {
            packet = new PacketSideMessageAttachmentChunk();
            if (!TryOpen(data, command, AttachmentChunkHeaderSize, out var reader))
                return false;

            packet.MessageId = reader.ReadUInt32();
            packet.TransferId = reader.ReadUInt32();
            packet.ChunkIndex = reader.ReadUInt32();
            var length = reader.ReadUInt16();
            if (length > ProtocolConstants.MaxMediaChunkBytes)
                return false;
            if (data.Length < 2 + AttachmentChunkHeaderSize + length)
                return false;

            if (length > 0)
            {
                packet.Data = new byte[length];
                Array.Copy(data, 2 + AttachmentChunkHeaderSize, packet.Data, 0, length);
            }

            return packet.TransferId != 0;
        }

        public static byte[] WriteAttachmentEnd(Command command, PacketSideMessageAttachmentEnd packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(command, AttachmentEndPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, command);
            writer.WriteUInt32(packet.MessageId);
            writer.WriteUInt32(packet.TransferId);
            return buffer;
        }

        public static bool TryReadAttachmentEnd(byte[] data, Command command, out PacketSideMessageAttachmentEnd packet)
        {
            packet = new PacketSideMessageAttachmentEnd();
            if (!TryOpen(data, command, AttachmentEndPayloadSize, out var reader))
                return false;

            packet.MessageId = reader.ReadUInt32();
            packet.TransferId = reader.ReadUInt32();
            return packet.TransferId != 0;
        }

        public static byte[] WriteAttachmentProgress(PacketSideMessageAttachmentProgress packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageAttachmentProgress, AttachmentProgressPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageAttachmentProgress);
            writer.WriteUInt32(packet.MessageId);
            writer.WriteUInt32(packet.TransferId);
            writer.WriteUInt32(packet.BytesSent);
            writer.WriteUInt32(packet.TotalBytes);
            writer.WriteBool(packet.Completed);
            writer.WriteBool(packet.Cancelled);
            writer.WriteBool(packet.Failed);
            return buffer;
        }

        public static bool TryReadAttachmentProgress(byte[] data, out PacketSideMessageAttachmentProgress packet)
        {
            packet = new PacketSideMessageAttachmentProgress();
            if (!TryOpen(data, Command.SideMessageAttachmentProgress, AttachmentProgressPayloadSize, out var reader))
                return false;

            packet.MessageId = reader.ReadUInt32();
            packet.TransferId = reader.ReadUInt32();
            packet.BytesSent = reader.ReadUInt32();
            packet.TotalBytes = reader.ReadUInt32();
            packet.Completed = reader.ReadBool();
            packet.Cancelled = reader.ReadBool();
            packet.Failed = reader.ReadBool();
            return packet.TransferId != 0;
        }

        public static byte[] WriteAttachmentCancel(PacketSideMessageAttachmentCancel packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageAttachmentCancel, AttachmentCancelPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageAttachmentCancel);
            writer.WriteUInt32(packet.MessageId);
            writer.WriteUInt32(packet.TransferId);
            return buffer;
        }

        public static bool TryReadAttachmentCancel(byte[] data, out PacketSideMessageAttachmentCancel packet)
        {
            packet = new PacketSideMessageAttachmentCancel();
            if (!TryOpen(data, Command.SideMessageAttachmentCancel, AttachmentCancelPayloadSize, out var reader))
                return false;

            packet.MessageId = reader.ReadUInt32();
            packet.TransferId = reader.ReadUInt32();
            return packet.TransferId != 0;
        }

        public static byte[] WriteSeen(PacketSideMessageSeen packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageSeen, SeenPayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageSeen);
            writer.WriteUInt32(packet.PeerId);
            writer.WriteUInt32(packet.MessageId);
            return buffer;
        }

        public static bool TryReadSeen(byte[] data, out PacketSideMessageSeen packet)
        {
            packet = new PacketSideMessageSeen();
            if (!TryOpen(data, Command.SideMessageSeen, SeenPayloadSize, out var reader))
                return false;

            packet.PeerId = reader.ReadUInt32();
            packet.MessageId = reader.ReadUInt32();
            return PacketValidation.IsValidPlayerId(packet.PeerId) && packet.MessageId != 0;
        }

        public static byte[] WriteSeenState(PacketSideMessageSeenState packet)
        {
            if (packet == null)
                throw new ArgumentNullException(nameof(packet));

            var buffer = NewPacket(Command.SideMessageSeenState, SeenStatePayloadSize);
            var writer = new PacketWriter(buffer);
            WriteHeader(ref writer, Command.SideMessageSeenState);
            writer.WriteUInt32(packet.PeerId);
            writer.WriteUInt32(packet.MessageId);
            writer.WriteUInt64((ulong)packet.SeenUtcTicks);
            return buffer;
        }

        public static bool TryReadSeenState(byte[] data, out PacketSideMessageSeenState packet)
        {
            packet = new PacketSideMessageSeenState();
            if (!TryOpen(data, Command.SideMessageSeenState, SeenStatePayloadSize, out var reader))
                return false;

            packet.PeerId = reader.ReadUInt32();
            packet.MessageId = reader.ReadUInt32();
            packet.SeenUtcTicks = (long)reader.ReadUInt64();
            return PacketValidation.IsValidPlayerId(packet.PeerId) && packet.MessageId != 0;
        }

        private static byte[] NewPacket(Command command, int payloadSize)
        {
            var buffer = new byte[2 + payloadSize];
            buffer[0] = ProtocolConstants.Version;
            buffer[1] = (byte)command;
            return buffer;
        }

        private static void WriteHeader(ref PacketWriter writer, Command command)
        {
            writer.WriteByte(ProtocolConstants.Version);
            writer.WriteByte((byte)command);
        }

        private static bool TryOpen(byte[] data, Command command, int payloadSize, out PacketReader reader)
        {
            reader = default;
            if (data == null || data.Length < 2 + payloadSize)
                return false;
            if (data[0] != ProtocolConstants.Version || data[1] != (byte)command)
                return false;

            reader = new PacketReader(data);
            reader.ReadByte();
            reader.ReadByte();
            return true;
        }
    }
}
