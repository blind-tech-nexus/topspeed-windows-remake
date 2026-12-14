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
            private void HandleAttachmentBegin(PlayerConnection player, PacketSideMessageAttachmentBegin packet)
            {
                if (!TryResolveRecipient(player, packet.RecipientId, out var recipient))
                    return;

                if (packet.Kind == SideMessageKind.Voice && !SideMessageRules.IsVoiceExtension(packet.FileName))
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("Voice messages must be an audio file."));
                    return;
                }

                if (packet.Kind == SideMessageKind.File && !SideMessageRules.IsSupportedExtension(packet.FileName))
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("That file type is not supported by the messenger."));
                    return;
                }

                if (!SideMessageRules.IsValidAttachmentLength(packet.TotalBytes))
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("That attachment is too large."));
                    return;
                }

                if (!_incoming.TryGetValue(player.Id, out var transfers))
                {
                    transfers = new Dictionary<uint, IncomingSideAttachment>();
                    _incoming[player.Id] = transfers;
                }

                // Only a couple of uploads per player may be in flight, and the
                // total staged memory across the server is bounded so a client
                // cannot exhaust the host by opening many large transfers.
                if (transfers.Count >= 2 || GetIncomingBytesTotal() > MaxStoredAttachmentBytes)
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("Too many file transfers are already in progress."));
                    return;
                }

                // A repeated transfer id replaces the previous attempt.
                if (transfers.Remove(packet.TransferId, out var previous))
                    DiscardMessage(previous.MessageId);

                var message = new StoredSideMessage
                {
                    MessageId = NextMessageId(),
                    SenderId = player.Id,
                    SenderName = DisplayName(player),
                    RecipientId = recipient.Id,
                    RecipientName = DisplayName(recipient),
                    Kind = packet.Kind,
                    FileName = packet.FileName.Trim(),
                    Text = (packet.Text ?? string.Empty).Trim(),
                    AttachmentBytes = packet.TotalBytes,
                    TransferId = packet.TransferId,
                    SentUtcTicks = DateTime.UtcNow.Ticks
                };

                ApplyReplyReference(player.Id, recipient.Id, packet.ReplyToMessageId, message);

                AddToHistory(player.Id, recipient.Id, message);
                AddToHistory(recipient.Id, player.Id, message);
                Deliver(player, message);
                if (recipient.Id != player.Id)
                {
                    // The delivery must reach the receiver before the first
                    // chunk. Media and chat use separate ordered channels, so
                    // the attachment delivery travels on the media channel.
                    Deliver(recipient, message, PacketStream.Media);
                }

                transfers[packet.TransferId] = new IncomingSideAttachment
                {
                    MessageId = message.MessageId,
                    TransferId = packet.TransferId,
                    SenderId = player.Id,
                    RecipientId = recipient.Id,
                    Kind = packet.Kind,
                    FileName = message.FileName,
                    TotalBytes = packet.TotalBytes,
                    Buffer = new byte[packet.TotalBytes],
                    Message = message
                };

                SendAttachmentProgress(player, message.MessageId, packet.TransferId, 0, packet.TotalBytes, completed: false, cancelled: false, failed: false);
            }

            private void HandleAttachmentChunk(PlayerConnection player, PacketSideMessageAttachmentChunk packet)
            {
                if (!TryGetIncoming(player.Id, packet.TransferId, out var transfer))
                    return;
                if (packet.ChunkIndex != transfer.NextChunkIndex)
                    return;

                var data = packet.Data ?? Array.Empty<byte>();
                if (data.Length == 0)
                    return;
                if (transfer.BytesReceived + data.Length > transfer.TotalBytes)
                {
                    AbortIncoming(player, transfer, notifyRecipient: true);
                    return;
                }

                Buffer.BlockCopy(data, 0, transfer.Buffer, (int)transfer.BytesReceived, data.Length);
                transfer.BytesReceived += (uint)data.Length;
                transfer.NextChunkIndex++;

                if (_owner._players.TryGetValue(transfer.RecipientId, out var recipient)
                    && recipient != null
                    && recipient.Connected
                    && recipient.Handshake == HandshakeState.Complete)
                {
                    var relay = SideMessageCodec.WriteAttachmentChunk(Command.SideMessageAttachmentChunk, new PacketSideMessageAttachmentChunk
                    {
                        MessageId = transfer.MessageId,
                        TransferId = transfer.TransferId,
                        ChunkIndex = packet.ChunkIndex,
                        Data = data
                    });
                    _owner.SendStream(recipient, relay, PacketStream.Media);
                }

                if (transfer.BytesReceived == transfer.TotalBytes
                    || transfer.BytesReceived - transfer.LastProgressBytes >= ProgressReportStepBytes)
                {
                    transfer.LastProgressBytes = transfer.BytesReceived;
                    SendAttachmentProgress(player, transfer.MessageId, transfer.TransferId, transfer.BytesReceived, transfer.TotalBytes, completed: false, cancelled: false, failed: false);
                }
            }

            private void HandleAttachmentEnd(PlayerConnection player, PacketSideMessageAttachmentEnd packet)
            {
                if (!TryGetIncoming(player.Id, packet.TransferId, out var transfer))
                    return;

                if (!transfer.IsComplete)
                {
                    AbortIncoming(player, transfer, notifyRecipient: true);
                    return;
                }

                var message = transfer.Message;
                if (message != null)
                    MarkAttachmentStored(message, transfer.Buffer);

                if (_owner._players.TryGetValue(transfer.RecipientId, out var recipient)
                    && recipient != null
                    && recipient.Connected
                    && recipient.Handshake == HandshakeState.Complete)
                {
                    var relay = SideMessageCodec.WriteAttachmentEnd(Command.SideMessageAttachmentEnd, new PacketSideMessageAttachmentEnd
                    {
                        MessageId = transfer.MessageId,
                        TransferId = transfer.TransferId
                    });
                    _owner.SendStream(recipient, relay, PacketStream.Media);
                }

                SendAttachmentProgress(player, transfer.MessageId, transfer.TransferId, transfer.TotalBytes, transfer.TotalBytes, completed: true, cancelled: false, failed: false);
                RemoveIncoming(player.Id, transfer.TransferId);
            }

            private void HandleAttachmentCancel(PlayerConnection player, PacketSideMessageAttachmentCancel packet)
            {
                if (!TryGetIncoming(player.Id, packet.TransferId, out var transfer))
                    return;

                AbortIncoming(player, transfer, notifyRecipient: true);
            }

            private void AbortIncoming(PlayerConnection sender, IncomingSideAttachment transfer, bool notifyRecipient)
            {
                if (notifyRecipient
                    && _owner._players.TryGetValue(transfer.RecipientId, out var recipient)
                    && recipient != null
                    && recipient.Connected)
                {
                    var relay = SideMessageCodec.WriteAttachmentCancel(new PacketSideMessageAttachmentCancel
                    {
                        MessageId = transfer.MessageId,
                        TransferId = transfer.TransferId
                    });
                    _owner.SendStream(recipient, relay, PacketStream.Media);
                    _owner.SendStream(recipient, SideMessageCodec.WriteDeleted(transfer.SenderId, transfer.MessageId), PacketStream.Chat);
                }

                SendAttachmentProgress(sender, transfer.MessageId, transfer.TransferId, transfer.BytesReceived, transfer.TotalBytes, completed: false, cancelled: true, failed: false);
                _owner.SendStream(sender, SideMessageCodec.WriteDeleted(transfer.RecipientId, transfer.MessageId), PacketStream.Chat);
                DiscardMessage(transfer.MessageId);
                if (transfer.Message != null)
                    transfer.Message.AttachmentData = null;
                RemoveIncoming(sender.Id, transfer.TransferId);
            }

            private bool TryGetIncoming(uint senderId, uint transferId, out IncomingSideAttachment transfer)
            {
                transfer = null!;
                if (!_incoming.TryGetValue(senderId, out var transfers))
                    return false;
                if (!transfers.TryGetValue(transferId, out var found) || found == null)
                    return false;

                transfer = found;
                return true;
            }

            private void RemoveIncoming(uint senderId, uint transferId)
            {
                if (_incoming.TryGetValue(senderId, out var transfers))
                    transfers.Remove(transferId);
            }

            private void SendAttachmentProgress(
                PlayerConnection player,
                uint messageId,
                uint transferId,
                uint bytesSent,
                uint totalBytes,
                bool completed,
                bool cancelled,
                bool failed)
            {
                var progress = new PacketSideMessageAttachmentProgress
                {
                    MessageId = messageId,
                    TransferId = transferId,
                    BytesSent = bytesSent,
                    TotalBytes = totalBytes,
                    Completed = completed,
                    Cancelled = cancelled,
                    Failed = failed
                };
                _owner.SendStream(player, SideMessageCodec.WriteAttachmentProgress(progress), PacketStream.Chat);
            }
        }
    }
}
