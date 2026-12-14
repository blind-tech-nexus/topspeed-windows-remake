using System;
using TopSpeed.Localization;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private void ApplySideMessageDelivery(PacketSideMessage packet)
        {
            if (packet == null || !PacketValidation.IsValidSideMessage(packet))
                return;

            var session = SessionOrNull();
            var localPlayerId = session?.PlayerId ?? 0u;
            var isOwn = packet.SenderId == localPlayerId;
            var peerId = isOwn ? packet.RecipientId : packet.SenderId;
            if (peerId == 0)
                return;

            var peerName = isOwn ? packet.RecipientName : packet.SenderName;
            var conversation = Messenger.GetOrCreateConversation(peerId, peerName);
            var existing = conversation.Find(packet.MessageId);
            if (existing == null)
            {
                var view = SideMessageView.FromPacket(packet);
                var index = conversation.Messages.Count;
                for (var i = 0; i < conversation.Messages.Count; i++)
                {
                    if (conversation.Messages[i].SentUtcTicks > view.SentUtcTicks)
                    {
                        index = i;
                        break;
                    }
                }

                conversation.Messages.Insert(index, view);
                while (conversation.Messages.Count > SideMessageRules.MaxConversationMessages)
                    conversation.Messages.RemoveAt(0);
            }
            else
            {
                existing.SenderName = packet.SenderName ?? existing.SenderName;
                existing.Text = packet.Text ?? existing.Text;
                existing.FileName = packet.FileName ?? existing.FileName;
                existing.AttachmentBytes = packet.AttachmentBytes;
                existing.TransferId = packet.TransferId;
                existing.ReplyToMessageId = packet.ReplyToMessageId;
                existing.ReplySenderName = packet.ReplySenderName ?? existing.ReplySenderName;
                existing.ReplyPreview = packet.ReplyPreview ?? existing.ReplyPreview;
                existing.ForwardedFrom = packet.ForwardedFrom ?? existing.ForwardedFrom;
                existing.State = packet.State;
                existing.ProgressTotal = packet.AttachmentBytes;
                existing.SeenUtcTicks = packet.SeenUtcTicks;
            }

            var isHistoryReplay = Messenger.HistoryReplayPeers.Contains(peerId);
            if (!isHistoryReplay)
                BeginSideMessageDownload(packet);

            // A sender can download or replay their own attachment later, so
            // remember where the original file lives on this machine.
            if (isOwn && packet.Kind != SideMessageKind.Text && packet.TransferId != 0)
            {
                var upload = Messenger.FindUpload(0, packet.TransferId);
                if (upload != null && !string.IsNullOrWhiteSpace(upload.SourcePath))
                    Messenger.LocalFiles[packet.MessageId] = upload.SourcePath;
            }

            if (Messenger.PeerId == peerId)
                RebuildSideMessengerChatMenu(preserveSelection: true);

            // History replay must stay silent: it re-delivers old messages when
            // the conversation is opened.
            if (!isOwn && !isHistoryReplay)
            {
                PlayMessageReceiveSound();
                var name = string.IsNullOrWhiteSpace(packet.SenderName)
                    ? LocalizationService.Translate(LocalizationService.Mark("A player"))
                    : packet.SenderName.Trim();
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Side Messenger: {0} sent you a message."),
                    name));
            }
        }

        private void ApplySideMessageHistoryBegin(PacketSideMessageHistoryBegin packet)
        {
            if (packet == null || !PacketValidation.IsValidPlayerId(packet.PeerId))
                return;

            var conversation = Messenger.GetOrCreateConversation(packet.PeerId, packet.PeerName);
            conversation.Messages.Clear();
            conversation.HistoryLoaded = false;
            Messenger.HistoryReplayPeers.Add(packet.PeerId);
            if (!string.IsNullOrWhiteSpace(packet.PeerName))
            {
                conversation.PeerName = packet.PeerName.Trim();
                if (Messenger.PeerId == packet.PeerId)
                    Messenger.PeerName = conversation.PeerName;
            }
        }

        private void ApplySideMessageHistoryEnd(uint peerId)
        {
            if (!Messenger.Conversations.TryGetValue(peerId, out var conversation))
                return;

            conversation.HistoryLoaded = true;
            Messenger.HistoryReplayPeers.Remove(peerId);
            if (Messenger.PeerId == peerId)
            {
                Messenger.HistoryPending = false;
                RebuildSideMessengerChatMenu(preserveSelection: true);
            }
        }

        private void ApplySideMessageDeleted(uint peerId, uint messageId)
        {
            if (!Messenger.Conversations.TryGetValue(peerId, out var conversation))
                return;

            for (var i = conversation.Messages.Count - 1; i >= 0; i--)
            {
                if (conversation.Messages[i].MessageId != messageId)
                    continue;

                conversation.Messages.RemoveAt(i);
                if (Messenger.PeerId == peerId)
                    RebuildSideMessengerChatMenu(preserveSelection: true);
                return;
            }
        }

        private void ApplySideMessageAttachmentCancel(PacketSideMessageAttachmentCancel cancel)
        {
            if (cancel == null)
                return;
            if (Messenger.Downloads.Remove(cancel.TransferId) && Messenger.PeerId != 0)
                RebuildSideMessengerChatMenu(preserveSelection: true);
        }

        // The server tells the sender that the recipient has seen messages up to
        // this one. Every own message at or before it becomes "Seen".
        private void ApplySideMessageSeen(uint peerId, uint messageId, long seenUtcTicks)
        {
            if (!Messenger.Conversations.TryGetValue(peerId, out var conversation))
                return;

            var session = SessionOrNull();
            var localPlayerId = session?.PlayerId ?? 0u;
            var ticks = seenUtcTicks > 0 ? seenUtcTicks : DateTime.UtcNow.Ticks;
            var changed = false;
            for (var i = 0; i < conversation.Messages.Count; i++)
            {
                var message = conversation.Messages[i];
                if (message.SenderId != localPlayerId)
                    continue;
                if (message.MessageId > messageId)
                    continue;
                if (message.SeenUtcTicks != 0)
                    continue;

                message.SeenUtcTicks = ticks;
                changed = true;
            }

            if (changed && Messenger.PeerId == peerId)
                RebuildSideMessengerChatMenu(preserveSelection: true);
        }

        // Called when a received message receives focus. It is marked locally
        // at once and the server is told so the sender can show "Seen".
        private void MarkFocusedSideMessageSeen(SideMessageView message)
        {
            if (message == null || message.SeenUtcTicks != 0)
                return;

            var session = SessionOrNull();
            if (session == null || message.SenderId == session.PlayerId)
                return;

            var conversation = Messenger.CurrentConversation;
            if (conversation == null || Messenger.PeerId == 0)
                return;

            var seenAt = DateTime.UtcNow.Ticks;
            var changed = false;
            for (var i = 0; i < conversation.Messages.Count; i++)
            {
                var candidate = conversation.Messages[i];
                if (candidate.SenderId != message.SenderId)
                    continue;
                if (candidate.MessageId > message.MessageId)
                    continue;
                if (candidate.SeenUtcTicks != 0)
                    continue;

                candidate.SeenUtcTicks = seenAt;
                changed = true;
            }

            if (changed)
                session.SendSideMessageSeen(Messenger.PeerId, message.MessageId);
        }
    }
}
