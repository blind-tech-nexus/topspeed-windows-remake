using System;
using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Server.Protocol;

namespace TopSpeed.Server.Network
{
    internal sealed partial class RaceServer
    {
        private sealed partial class Room
        {
            // How long a pending join request stays valid before the requester is told the host
            // never answered. Keeps a host who walks away from leaving joiners waiting forever.
            private const double JoinRequestTimeoutSeconds = 60.0;

            // Records the request and asks the host to accept or decline it. The requester stays
            // outside the room until the host answers.
            public void RequestJoin(PlayerConnection player, GameRoom room)
            {
                if (IsPlayerBanned(room, player))
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.RoomJoinDeclined, LocalizationService.Mark("You are banned from this room."));
                    return;
                }

                // Re-requests (an impatient double click, or a client retry) must not stack prompts in
                // front of the host: keep the original request and its timeout, and stay quiet.
                room.PendingJoinRequests.TryGetValue(player.Id, out var pending);
                var alreadyWaiting = pending != null
                    && (DateTime.UtcNow - pending.RequestedUtc).TotalSeconds < JoinRequestTimeoutSeconds;
                var requestedUtc = alreadyWaiting && pending != null ? pending.RequestedUtc : DateTime.UtcNow;

                // A player can be waiting on one room at a time. A re-request for
                // this same room must not cancel its own pending prompt.
                CancelPendingJoins(player.Id, exceptRoomId: room.Id);

                var host = ResolveRoomHost(room);
                if (host == null)
                {
                    // Nobody can approve the request, so answer right away instead of leaving the
                    // requester waiting for a prompt that will never come.
                    DeclineJoin(player);
                    return;
                }

                var name = BuildRoomParticipantName(player);
                room.PendingJoinRequests[player.Id] = new RoomJoinRequest(player.Id, name, requestedUtc);

                if (!alreadyWaiting)
                {
                    _owner.SendStream(host, PacketSerializer.WriteRoomJoinRequest(new PacketRoomJoinRequest
                    {
                        RoomId = room.Id,
                        PlayerId = player.Id,
                        PlayerName = name
                    }), PacketStream.Room);
                }

                _owner._logger.Info(LocalizationService.Format(
                    LocalizationService.Mark("Join requested: room={0} \"{1}\", player={2}, participants={3}/{4}."),
                    room.Id,
                    room.Name,
                    player.Id,
                    GetRoomParticipantCount(room),
                    room.PlayersToStart));
            }

            // Removes a pending request at the requester's own request and tells the
            // host to dismiss the matching prompt.
            public void CancelJoin(PlayerConnection player, PacketRoomJoinCancel cancel)
            {
                if (!_owner._rooms.TryGetValue(cancel.RoomId, out var room))
                    return;
                if (!room.PendingJoinRequests.TryGetValue(player.Id, out var pending))
                    return;

                room.PendingJoinRequests.Remove(player.Id);
                NotifyHostJoinCancelled(room, player.Id, pending.PlayerName);
                _owner._logger.Info(LocalizationService.Format(
                    LocalizationService.Mark("Join request cancelled by player: room={0} \"{1}\", player={2}."),
                    room.Id,
                    room.Name,
                    player.Id));
            }

            // Applies the host's accept/decline answer to a pending request.
            public void ResolveJoin(PlayerConnection host, PacketRoomJoinDecision decision)
            {
                if (!_owner._rooms.TryGetValue(decision.RoomId, out var room))
                {
                    _owner.SendProtocolMessage(host, ProtocolMessageCode.RoomNotFound, LocalizationService.Mark("Game room not found."));
                    return;
                }

                if (room.HostId != host.Id)
                {
                    _owner.SendProtocolMessage(host, ProtocolMessageCode.NotHost, LocalizationService.Mark("Only host can do this."));
                    return;
                }

                if (!room.PendingJoinRequests.Remove(decision.PlayerId))
                {
                    // Already answered, timed out, or the requester is gone. Nothing to do.
                    _owner._logger.Debug(LocalizationService.Format(
                        LocalizationService.Mark("Join decision ignored: room={0}, host={1}, player={2}, reason=no_pending_request."),
                        room.Id,
                        host.Id,
                        decision.PlayerId));
                    return;
                }

                if (!_owner._players.TryGetValue(decision.PlayerId, out var requester))
                    return;

                if (!decision.Accept)
                {
                    DeclineJoin(requester);
                    _owner._logger.Info(LocalizationService.Format(
                        LocalizationService.Mark("Join declined by host: room={0} \"{1}\", player={2}."),
                        room.Id,
                        room.Name,
                        requester.Id));
                    return;
                }

                // The room may have filled up or a race may have started while the host was deciding.
                if (room.RaceStarted || room.PreparingRace)
                {
                    DeclineJoin(requester);
                    _owner.SendProtocolMessage(host, ProtocolMessageCode.Failed, LocalizationService.Mark("This game room is currently in progress."));
                    return;
                }

                if (requester.RoomId == room.Id && room.PlayerIds.Contains(requester.Id))
                {
                    _owner._notify.SendRoomState(requester, room);
                    return;
                }

                if (GetRoomParticipantCount(room) >= room.PlayersToStart)
                {
                    _owner.SendProtocolMessage(requester, ProtocolMessageCode.RoomFull, RoomTexts.RoomUnavailableFull);
                    _owner.SendProtocolMessage(host, ProtocolMessageCode.RoomFull, RoomTexts.RoomUnavailableFull);
                    return;
                }

                JoinPlayer(requester, room);
                _owner._notify.RoomLifecycle(room, RoomEventKind.RoomSummaryUpdated);
                _owner._logger.Info(LocalizationService.Format(
                    LocalizationService.Mark("Player joined room: room={0} \"{1}\", player={2}, participants={3}/{4}."),
                    room.Id,
                    room.Name,
                    requester.Id,
                    GetRoomParticipantCount(room),
                    room.PlayersToStart));
            }

            // Drops every pending request from a player who reconnected, left, or disconnected so no
            // host is left holding a prompt for someone who can no longer join.
            public void CancelPendingJoins(uint playerId, uint exceptRoomId = 0)
            {
                if (playerId == 0)
                    return;

                foreach (var room in _owner._rooms.Values)
                {
                    if (room.Id == exceptRoomId)
                        continue;
                    if (room.PendingJoinRequests.Count == 0)
                        continue;
                    if (!room.PendingJoinRequests.TryGetValue(playerId, out var pending))
                        continue;

                    room.PendingJoinRequests.Remove(playerId);
                    NotifyHostJoinCancelled(room, playerId, pending.PlayerName);
                }
            }

            // Expires unanswered requests. Called from the server tick so a host who never answers
            // cannot park a requester forever.
            public void ExpireJoinRequests()
            {
                var now = DateTime.UtcNow;
                List<KeyValuePair<GameRoom, uint>>? expired = null;
                foreach (var room in _owner._rooms.Values)
                {
                    foreach (var pair in room.PendingJoinRequests)
                    {
                        if ((now - pair.Value.RequestedUtc).TotalSeconds < JoinRequestTimeoutSeconds)
                            continue;
                        (expired ??= new List<KeyValuePair<GameRoom, uint>>()).Add(
                            new KeyValuePair<GameRoom, uint>(room, pair.Key));
                    }
                }

                if (expired == null)
                    return;

                foreach (var entry in expired)
                {
                    entry.Key.PendingJoinRequests.Remove(entry.Value);
                    if (!_owner._players.TryGetValue(entry.Value, out var requester))
                        continue;

                    NotifyHostJoinCancelled(entry.Key, requester.Id, BuildRoomParticipantName(requester));
                    DeclineJoin(requester);
                    _owner._logger.Info(LocalizationService.Format(
                        LocalizationService.Mark("Join request expired: room={0} \"{1}\", player={2}."),
                        entry.Key.Id,
                        entry.Key.Name,
                        requester.Id));
                }
            }

            private void DeclineJoin(PlayerConnection requester)
            {
                _owner.SendProtocolMessage(requester, ProtocolMessageCode.RoomJoinDeclined, RoomTexts.JoinRequestDeclined);
            }

            // Declines everyone still waiting on this room's host, for cases where they can no longer
            // be admitted at all (for example a race is about to start). Without this a requester
            // would sit until the request timeout for an answer the host cannot usefully give.
            public void DeclinePendingJoins(GameRoom room)
            {
                if (room == null || room.PendingJoinRequests.Count == 0)
                    return;

                var waiting = new List<uint>(room.PendingJoinRequests.Keys);
                room.PendingJoinRequests.Clear();
                foreach (var playerId in waiting)
                {
                    if (_owner._players.TryGetValue(playerId, out var requester))
                    {
                        NotifyHostJoinCancelled(room, requester.Id, BuildRoomParticipantName(requester));
                        DeclineJoin(requester);
                    }
                    _owner._logger.Info(LocalizationService.Format(
                        LocalizationService.Mark("Join request cancelled: room={0} \"{1}\", player={2}, reason=room_unavailable."),
                        room.Id,
                        room.Name,
                        playerId));
                }
            }

            // Re-sends every pending request to the current host. Used when host
            // control moves so requests do not expire unseen.
            public void NotifyHostPendingJoins(GameRoom room)
            {
                if (room == null || room.PendingJoinRequests.Count == 0)
                    return;

                var host = ResolveRoomHost(room);
                if (host == null)
                    return;

                foreach (var pending in room.PendingJoinRequests.Values)
                {
                    _owner.SendStream(
                        host,
                        PacketSerializer.WriteRoomJoinRequest(new PacketRoomJoinRequest
                        {
                            RoomId = room.Id,
                            PlayerId = pending.PlayerId,
                            PlayerName = pending.PlayerName
                        }),
                        PacketStream.Room);
                }
            }

            // Tells the host that a prompt no longer needs an answer.
            private void NotifyHostJoinCancelled(GameRoom room, uint playerId, string playerName)
            {
                var host = ResolveRoomHost(room);
                if (host == null)
                    return;

                _owner._notify.ToHost(
                    room,
                    PacketSerializer.WriteRoomJoinCancelled(new PacketRoomJoinCancelled
                    {
                        RoomId = room.Id,
                        PlayerId = playerId,
                        PlayerName = playerName ?? string.Empty
                    }),
                    PacketStream.Room);
            }

            // Resolves the connected host of a room, or null when the room has no reachable host.
            private PlayerConnection? ResolveRoomHost(GameRoom room)
            {
                if (room == null || room.HostId == 0)
                    return null;
                if (!_owner._players.TryGetValue(room.HostId, out var host))
                    return null;
                if (!host.Connected || host.Handshake != HandshakeState.Complete)
                    return null;

                return host;
            }
        }
    }
}
