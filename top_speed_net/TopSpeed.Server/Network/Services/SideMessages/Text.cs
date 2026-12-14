using System;
using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Server.Protocol;

namespace TopSpeed.Server.Network
{
    internal sealed partial class RaceServer
    {
        private sealed partial class SideMessenger
        {
            private void HandleSend(PlayerConnection player, PacketSideMessageSend packet)
            {
                if (!TryResolveRecipient(player, packet.RecipientId, out var recipient))
                    return;

                var text = (packet.Text ?? string.Empty).Trim();
                if (!SideMessageRules.IsValidText(text))
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("The message is empty or too long."));
                    return;
                }

                var message = new StoredSideMessage
                {
                    MessageId = NextMessageId(),
                    SenderId = player.Id,
                    SenderName = DisplayName(player),
                    RecipientId = recipient.Id,
                    RecipientName = DisplayName(recipient),
                    Kind = SideMessageKind.Text,
                    Text = text,
                    SentUtcTicks = DateTime.UtcNow.Ticks
                };

                ApplyReplyReference(player.Id, recipient.Id, packet.ReplyToMessageId, message);

                AddToHistory(player.Id, recipient.Id, message);
                AddToHistory(recipient.Id, player.Id, message);
                Deliver(player, message);
                if (recipient.Id != player.Id)
                    Deliver(recipient, message);
            }

            private void HandleHistoryRequest(PlayerConnection player, uint peerId)
            {
                var messages = GetConversation(player.Id, peerId);
                var peerName = ResolvePeerName(player.Id, peerId, messages);
                var begin = new PacketSideMessageHistoryBegin
                {
                    PeerId = peerId,
                    PeerName = peerName,
                    Count = (ushort)Math.Min(messages.Count, SideMessageRules.MaxConversationMessages)
                };
                _owner.SendStream(player, SideMessageCodec.WriteHistoryBegin(begin), PacketStream.Chat);

                var start = Math.Max(0, messages.Count - SideMessageRules.MaxConversationMessages);
                for (var i = start; i < messages.Count; i++)
                    Deliver(player, messages[i]);

                _owner.SendStream(player, SideMessageCodec.WriteHistoryEnd(peerId), PacketStream.Chat);
            }

            // The reader focused a message, so mark it and every older message
            // from that sender as seen and tell the sender.
            private void HandleSeen(PlayerConnection player, PacketSideMessageSeen packet)
            {
                if (packet.PeerId == 0 || packet.PeerId == player.Id)
                    return;

                var conversation = GetConversation(player.Id, packet.PeerId);
                if (conversation.Count == 0)
                    return;

                var seenAt = DateTime.UtcNow.Ticks;
                var marked = false;
                for (var i = 0; i < conversation.Count; i++)
                {
                    var message = conversation[i];
                    if (message.SenderId != packet.PeerId)
                        continue;
                    if (message.MessageId > packet.MessageId)
                        continue;
                    if (message.SeenUtcTicks != 0)
                        continue;

                    message.SeenUtcTicks = seenAt;
                    marked = true;
                }

                if (!marked)
                    return;

                if (_owner._players.TryGetValue(packet.PeerId, out var sender)
                    && sender != null
                    && sender.Connected)
                {
                    var state = new PacketSideMessageSeenState
                    {
                        PeerId = player.Id,
                        MessageId = packet.MessageId,
                        SeenUtcTicks = seenAt
                    };
                    _owner.SendStream(sender, SideMessageCodec.WriteSeenState(state), PacketStream.Chat);
                }
            }

            private void HandleDelete(PlayerConnection player, uint peerId, uint messageId)
            {
                var messages = GetConversation(player.Id, peerId);
                for (var i = messages.Count - 1; i >= 0; i--)
                {
                    if (messages[i].MessageId != messageId)
                        continue;

                    messages.RemoveAt(i);
                    _owner.SendStream(player, SideMessageCodec.WriteDeleted(peerId, messageId), PacketStream.Chat);
                    return;
                }
            }

            private void HandleForward(PlayerConnection player, uint messageId, uint recipientId)
            {
                if (!TryResolveRecipient(player, recipientId, out var recipient))
                    return;

                var source = FindMessage(player.Id, messageId);
                if (source == null)
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("That message is no longer available to forward."));
                    return;
                }

                if (source.Kind != SideMessageKind.Text)
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("Only text messages can be forwarded."));
                    return;
                }

                var forwarded = new StoredSideMessage
                {
                    MessageId = NextMessageId(),
                    SenderId = player.Id,
                    SenderName = DisplayName(player),
                    RecipientId = recipient.Id,
                    RecipientName = DisplayName(recipient),
                    Kind = source.Kind,
                    Text = source.Text,
                    FileName = source.FileName,
                    AttachmentBytes = source.AttachmentBytes,
                    TransferId = source.TransferId,
                    SentUtcTicks = DateTime.UtcNow.Ticks,
                    ForwardedFrom = string.IsNullOrWhiteSpace(source.ForwardedFrom)
                        ? source.SenderName
                        : source.ForwardedFrom,
                    AttachmentData = source.AttachmentData
                };

                AddToHistory(player.Id, recipient.Id, forwarded);
                AddToHistory(recipient.Id, player.Id, forwarded);
                Deliver(player, forwarded);
                if (recipient.Id != player.Id)
                    Deliver(recipient, forwarded);
            }

            private bool TryResolveRecipient(PlayerConnection sender, uint recipientId, out PlayerConnection recipient)
            {
                recipient = null!;
                if (recipientId == 0 || recipientId == sender.Id)
                {
                    _owner.SendProtocolMessage(sender, ProtocolMessageCode.Failed, LocalizationService.Mark("Choose another player to message."));
                    return false;
                }

                if (!_owner._players.TryGetValue(recipientId, out var found)
                    || found == null
                    || !found.Connected
                    || found.Handshake != HandshakeState.Complete)
                {
                    _owner.SendProtocolMessage(sender, ProtocolMessageCode.Failed, LocalizationService.Mark("That player is no longer connected."));
                    return false;
                }

                recipient = found;
                return true;
            }

            private void ApplyReplyReference(uint ownerId, uint peerId, uint replyToMessageId, StoredSideMessage target)
            {
                if (replyToMessageId == 0)
                    return;

                var conversation = GetConversation(ownerId, peerId);
                for (var i = conversation.Count - 1; i >= 0; i--)
                {
                    var candidate = conversation[i];
                    if (candidate.MessageId != replyToMessageId)
                        continue;

                    target.ReplyToMessageId = candidate.MessageId;
                    target.ReplySenderName = candidate.SenderId == ownerId
                        ? string.Empty
                        : candidate.SenderName;
                    target.ReplyPreview = BuildReplyPreview(candidate.Kind, candidate.Text, candidate.FileName);
                    return;
                }
            }

            private string ResolvePeerName(uint ownerId, uint peerId, System.Collections.Generic.List<StoredSideMessage> messages)
            {
                if (peerId == 0)
                    return string.Empty;

                if (_owner._players.TryGetValue(peerId, out var peer) && peer != null)
                    return DisplayName(peer);

                for (var i = messages.Count - 1; i >= 0; i--)
                {
                    var message = messages[i];
                    if (message.SenderId == peerId && !string.IsNullOrWhiteSpace(message.SenderName))
                        return message.SenderName;
                    if (message.RecipientId == peerId && !string.IsNullOrWhiteSpace(message.RecipientName))
                        return message.RecipientName;
                }

                return string.Empty;
            }
        }
    }
}
