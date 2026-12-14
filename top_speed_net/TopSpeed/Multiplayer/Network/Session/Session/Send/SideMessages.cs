using System;
using TopSpeed.Protocol;

namespace TopSpeed.Network
{
    internal sealed partial class MultiplayerSession
    {
        public bool SendSideMessage(uint recipientId, string text, uint replyToMessageId)
        {
            if (recipientId == 0 || !SideMessageRules.IsValidText(text))
                return false;

            var packet = new PacketSideMessageSend
            {
                RecipientId = recipientId,
                Text = text,
                ReplyToMessageId = replyToMessageId
            };
            return _sender.TrySend(SideMessageCodec.WriteSend(packet), PacketStream.Chat);
        }

        public bool SendSideMessageHistoryRequest(uint peerId)
        {
            if (peerId == 0)
                return false;
            return _sender.TrySend(SideMessageCodec.WriteHistoryRequest(peerId), PacketStream.Chat);
        }

        public bool SendSideMessageDelete(uint peerId, uint messageId)
        {
            if (peerId == 0 || messageId == 0)
                return false;
            return _sender.TrySend(SideMessageCodec.WriteDelete(peerId, messageId), PacketStream.Chat);
        }

        public bool SendSideMessageForward(uint messageId, uint recipientId)
        {
            if (messageId == 0 || recipientId == 0)
                return false;
            return _sender.TrySend(SideMessageCodec.WriteForward(messageId, recipientId), PacketStream.Chat);
        }

        public bool SendSideMessageAttachmentBegin(
            uint transferId,
            uint recipientId,
            SideMessageKind kind,
            string fileName,
            uint totalBytes,
            uint replyToMessageId)
        {
            if (transferId == 0 || recipientId == 0)
                return false;
            if (!SideMessageRules.IsValidFileName(fileName) || !SideMessageRules.IsValidAttachmentLength(totalBytes))
                return false;

            var packet = new PacketSideMessageAttachmentBegin
            {
                TransferId = transferId,
                RecipientId = recipientId,
                Kind = kind,
                FileName = fileName,
                TotalBytes = totalBytes,
                ReplyToMessageId = replyToMessageId
            };
            return _sender.TrySend(SideMessageCodec.WriteAttachmentBegin(packet), PacketStream.Chat);
        }

        public bool SendSideMessageAttachmentChunk(uint transferId, uint chunkIndex, byte[] data)
        {
            if (transferId == 0 || data == null || data.Length == 0)
                return false;

            var packet = new PacketSideMessageAttachmentChunk
            {
                TransferId = transferId,
                ChunkIndex = chunkIndex,
                Data = data
            };
            return _sender.TrySend(
                SideMessageCodec.WriteAttachmentChunk(Command.SideMessageAttachmentChunk, packet),
                PacketStream.Media);
        }

        public bool SendSideMessageAttachmentEnd(uint transferId)
        {
            if (transferId == 0)
                return false;

            var packet = new PacketSideMessageAttachmentEnd { TransferId = transferId };
            return _sender.TrySend(
                SideMessageCodec.WriteAttachmentEnd(Command.SideMessageAttachmentEnd, packet),
                PacketStream.Media);
        }

        public bool SendSideMessageAttachmentCancel(uint transferId)
        {
            if (transferId == 0)
                return false;

            var packet = new PacketSideMessageAttachmentCancel { TransferId = transferId };
            return _sender.TrySend(SideMessageCodec.WriteAttachmentCancel(packet), PacketStream.Chat);
        }

        public bool SendSideMessageSeen(uint peerId, uint messageId)
        {
            if (peerId == 0 || messageId == 0)
                return false;

            var packet = new PacketSideMessageSeen
            {
                PeerId = peerId,
                MessageId = messageId
            };
            return _sender.TrySend(SideMessageCodec.WriteSeen(packet), PacketStream.Chat);
        }
    }
}
