using System;
using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Server.Protocol;

namespace TopSpeed.Server.Network
{
    internal sealed partial class RaceServer
    {
        // Server-owned private messenger. Histories live on the server for the
        // lifetime of the process, so reconnecting players get their messages
        // back even if their client restarted.
        private sealed partial class SideMessenger : ISideMessageService
        {
            private const long MaxStoredAttachmentBytes = 256L * 1024 * 1024;
            private const uint ProgressReportStepBytes = 256 * 1024;
            private const int MaxConversationsPerPlayer = 64;

            private readonly RaceServer _owner;
            private readonly Dictionary<uint, Dictionary<uint, List<StoredSideMessage>>> _histories =
                new Dictionary<uint, Dictionary<uint, List<StoredSideMessage>>>();
            private readonly Dictionary<uint, Dictionary<uint, IncomingSideAttachment>> _incoming =
                new Dictionary<uint, Dictionary<uint, IncomingSideAttachment>>();
            private uint _nextMessageId = 1;
            private long _storedAttachmentBytes;

            public SideMessenger(RaceServer owner)
            {
                _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            }

            public void RegisterPackets(ServerPktReg registry)
            {
                registry.Add("side_messenger", Command.SideMessageSend, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadSend(payload, out var send))
                        HandleSend(player, send);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageSend);
                });

                registry.Add("side_messenger", Command.SideMessageHistoryRequest, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadHistoryRequest(payload, out var peerId))
                        HandleHistoryRequest(player, peerId);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageHistoryRequest);
                });

                registry.Add("side_messenger", Command.SideMessageDelete, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadDelete(payload, out var peerId, out var messageId))
                        HandleDelete(player, peerId, messageId);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageDelete);
                });

                registry.Add("side_messenger", Command.SideMessageForward, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadForward(payload, out var messageId, out var recipientId))
                        HandleForward(player, messageId, recipientId);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageForward);
                });

                registry.Add("side_messenger", Command.SideMessageAttachmentBegin, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadAttachmentBegin(payload, out var begin))
                        HandleAttachmentBegin(player, begin);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageAttachmentBegin);
                });

                registry.Add("side_messenger", Command.SideMessageAttachmentChunk, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadAttachmentChunk(payload, Command.SideMessageAttachmentChunk, out var chunk))
                        HandleAttachmentChunk(player, chunk);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageAttachmentChunk);
                });

                registry.Add("side_messenger", Command.SideMessageAttachmentEnd, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadAttachmentEnd(payload, Command.SideMessageAttachmentEnd, out var end))
                        HandleAttachmentEnd(player, end);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageAttachmentEnd);
                });

                registry.Add("side_messenger", Command.SideMessageAttachmentCancel, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadAttachmentCancel(payload, out var cancel))
                        HandleAttachmentCancel(player, cancel);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageAttachmentCancel);
                });

                registry.Add("side_messenger", Command.SideMessageSeen, (player, payload, endPoint) =>
                {
                    if (SideMessageCodec.TryReadSeen(payload, out var seen))
                        HandleSeen(player, seen);
                    else
                        _owner.PacketFail(endPoint, Command.SideMessageSeen);
                });
            }

            // Drops any upload a disconnecting player left behind and keeps
            // cancelled messages out of both histories.
            public void OnPlayerRemoved(uint playerId)
            {
                if (!_incoming.TryGetValue(playerId, out var transfers))
                    return;

                _incoming.Remove(playerId);
                foreach (var transfer in transfers.Values)
                {
                    if (_owner._players.TryGetValue(transfer.RecipientId, out var recipient)
                        && recipient != null
                        && recipient.Connected)
                    {
                        _owner.SendStream(recipient, SideMessageCodec.WriteDeleted(transfer.SenderId, transfer.MessageId), PacketStream.Chat);
                    }

                    DiscardMessage(transfer.MessageId);
                }
            }

            private void AddToHistory(uint ownerId, uint peerId, StoredSideMessage message)
            {
                if (!_histories.TryGetValue(ownerId, out var conversations))
                {
                    conversations = new Dictionary<uint, List<StoredSideMessage>>();
                    _histories[ownerId] = conversations;
                }

                if (!conversations.TryGetValue(peerId, out var list))
                {
                    list = new List<StoredSideMessage>();
                    conversations[peerId] = list;
                }

                list.Add(message);
                while (list.Count > SideMessageRules.MaxConversationMessages)
                    list.RemoveAt(0);

                // Bound the number of distinct conversations kept per player so
                // a busy server cannot grow without limit.
                while (conversations.Count > MaxConversationsPerPlayer)
                {
                    uint oldestPeer = 0;
                    var oldestCount = int.MaxValue;
                    foreach (var pair in conversations)
                    {
                        if (pair.Value.Count < oldestCount)
                        {
                            oldestCount = pair.Value.Count;
                            oldestPeer = pair.Key;
                        }
                    }

                    if (oldestPeer == 0)
                        break;
                    conversations.Remove(oldestPeer);
                }
            }

            private List<StoredSideMessage> GetConversation(uint ownerId, uint peerId)
            {
                if (_histories.TryGetValue(ownerId, out var conversations)
                    && conversations.TryGetValue(peerId, out var list))
                {
                    return list;
                }

                return new List<StoredSideMessage>(0);
            }

            private StoredSideMessage? FindMessage(uint ownerId, uint messageId)
            {
                if (!_histories.TryGetValue(ownerId, out var conversations))
                    return null;

                foreach (var list in conversations.Values)
                {
                    for (var i = 0; i < list.Count; i++)
                    {
                        if (list[i].MessageId == messageId)
                            return list[i];
                    }
                }

                return null;
            }

            private void DiscardMessage(uint messageId)
            {
                foreach (var conversations in _histories.Values)
                {
                    foreach (var list in conversations.Values)
                    {
                        for (var i = list.Count - 1; i >= 0; i--)
                        {
                            if (list[i].MessageId == messageId)
                                list.RemoveAt(i);
                        }
                    }
                }
            }

            private static string DisplayName(PlayerConnection player)
            {
                if (!string.IsNullOrWhiteSpace(player.Name))
                    return player.Name.Trim();
                return LocalizationService.Format(LocalizationService.Mark("Player {0}"), player.PlayerNumber + 1);
            }

            private static string BuildReplyPreview(SideMessageKind kind, string text, string fileName)
            {
                switch (kind)
                {
                    case SideMessageKind.Voice:
                        return LocalizationService.Translate(LocalizationService.Mark("Voice message"));
                    case SideMessageKind.File:
                        return SideMessageRules.DescribeAttachment(kind, fileName);
                    default:
                        return SideMessageRules.NormalizeReplyPreview(text, string.Empty);
                }
            }

            private uint NextMessageId()
            {
                var id = _nextMessageId++;
                if (_nextMessageId == 0)
                    _nextMessageId = 1;
                return id == 0 ? 1 : id;
            }

            private void Deliver(PlayerConnection player, StoredSideMessage message, PacketStream stream = PacketStream.Chat)
            {
                var payload = SideMessageCodec.WriteMessage(Command.SideMessageDelivery, message.ToPacket());
                _owner.SendStream(player, payload, stream);
            }
        }
    }
}
