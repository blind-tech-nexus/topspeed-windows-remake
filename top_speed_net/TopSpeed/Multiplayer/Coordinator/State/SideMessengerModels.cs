using System;
using System.Collections.Generic;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed class SideConversation
    {
        public uint PeerId;
        public string PeerName = string.Empty;
        public bool HistoryLoaded;
        public readonly List<SideMessageView> Messages = new List<SideMessageView>();

        public SideMessageView? Find(uint messageId)
        {
            for (var i = 0; i < Messages.Count; i++)
            {
                if (Messages[i].MessageId == messageId)
                    return Messages[i];
            }

            return null;
        }
    }

    internal sealed class SideMessageView
    {
        public uint MessageId;
        public uint SenderId;
        public string SenderName = string.Empty;
        public uint RecipientId;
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
        public SideMessageState State;
        public uint ProgressBytes;
        public uint ProgressTotal;

        public static SideMessageView FromPacket(PacketSideMessage packet)
        {
            return new SideMessageView
            {
                MessageId = packet.MessageId,
                SenderId = packet.SenderId,
                SenderName = packet.SenderName ?? string.Empty,
                RecipientId = packet.RecipientId,
                Kind = packet.Kind,
                Text = packet.Text ?? string.Empty,
                FileName = packet.FileName ?? string.Empty,
                AttachmentBytes = packet.AttachmentBytes,
                TransferId = packet.TransferId,
                SentUtcTicks = packet.SentUtcTicks,
                SeenUtcTicks = packet.SeenUtcTicks,
                ReplyToMessageId = packet.ReplyToMessageId,
                ReplySenderName = packet.ReplySenderName ?? string.Empty,
                ReplyPreview = packet.ReplyPreview ?? string.Empty,
                ForwardedFrom = packet.ForwardedFrom ?? string.Empty,
                State = packet.State,
                ProgressTotal = packet.AttachmentBytes
            };
        }
    }

    internal sealed class SideAttachmentUpload
    {
        public uint TransferId;
        public uint MessageId;
        public uint RecipientId;
        public SideMessageKind Kind;
        public string FileName = string.Empty;
        // Original file path on this machine, used so the sender can replay or
        // download their own file from the conversation list.
        public string SourcePath = string.Empty;
        public byte[] Data = Array.Empty<byte>();
        public int Offset;
        public uint NextChunkIndex;
        public bool Cancelled;
        public bool Completed;
        public bool Begun;
        public bool EndSent;
        public long StartedUtcTicks;
        public uint ProgressBytes;
        public uint ProgressTotal;
    }

    internal sealed class SideAttachmentDownload
    {
        public uint MessageId;
        public uint TransferId;
        public uint TotalBytes;
        public uint BytesReceived;
        public uint NextChunkIndex;
        public string FileName = string.Empty;
        public SideMessageKind Kind;
        public byte[] Buffer = Array.Empty<byte>();
    }
}
