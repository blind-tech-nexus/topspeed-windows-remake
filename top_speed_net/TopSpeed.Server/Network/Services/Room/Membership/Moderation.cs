using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Server.Protocol;

namespace TopSpeed.Server.Network
{
    internal sealed partial class RaceServer
    {
        private sealed partial class Room
        {
            // The ban applies to the id for this session and to the call sign so a
            // reconnect cannot slip back into the room under a new id.
            private bool IsPlayerBanned(GameRoom room, PlayerConnection player)
            {
                if (room == null || player == null)
                    return false;
                if (room.BannedPlayerIds.Contains(player.Id))
                    return true;

                var name = (player.Name ?? string.Empty).Trim();
                return name.Length > 0 && room.BannedPlayerNames.Contains(name);
            }

            // Applies a host's administrative action to another room member.
            public void ApplyMemberAction(PlayerConnection actor, PacketRoomPlayerAction packet)
            {
                if (!TryGetHosted(actor, out var room))
                    return;

                if (packet.RoomId != room.Id)
                {
                    _owner.SendProtocolMessage(actor, ProtocolMessageCode.RoomNotFound, LocalizationService.Mark("Game room not found."));
                    return;
                }

                if (packet.PlayerId == actor.Id)
                {
                    _owner.SendProtocolMessage(actor, ProtocolMessageCode.Failed, LocalizationService.Mark("You cannot use that action on yourself."));
                    return;
                }

                if (!room.PlayerIds.Contains(packet.PlayerId)
                    || !_owner._players.TryGetValue(packet.PlayerId, out var target))
                {
                    _owner.SendProtocolMessage(actor, ProtocolMessageCode.Failed, LocalizationService.Mark("That player is not in your room."));
                    return;
                }

                var actorName = BuildRoomParticipantName(actor);
                var targetName = BuildRoomParticipantName(target);

                switch (packet.Action)
                {
                    case RoomMemberAction.MakeAdmin:
                        PromoteToHost(room, target, actorName, targetName);
                        break;

                    case RoomMemberAction.Remove:
                        RemoveMember(room, target, actorName, targetName, RoomEventKind.ParticipantRemoved, banned: false);
                        break;

                    case RoomMemberAction.Ban:
                        BanMember(room, target, actorName, targetName);
                        break;
                }
            }

            private void PromoteToHost(GameRoom room, PlayerConnection target, string actorName, string targetName)
            {
                if (room.HostId == target.Id)
                    return;

                room.HostId = target.Id;
                TouchVersion(room);

                // Requests that were waiting on the previous host are handed to
                // the new one after it has been told it is host; until the room
                // state arrives, its client would ignore the prompts.
                // The event carries the new admin's name so every listener can
                // announce exactly who took over.
                _owner._notify.RoomParticipant(
                    room,
                    RoomEventKind.HostChanged,
                    target.Id,
                    target.PlayerNumber,
                    target.State,
                    targetName,
                    actorName);
                _owner._notify.RoomLifecycle(room, RoomEventKind.RoomSummaryUpdated);
                _owner._notify.BroadcastRoomState(room);
                NotifyHostPendingJoins(room);
                _owner.SendProtocolMessage(target, ProtocolMessageCode.Ok, LocalizationService.Mark("You are now host of this room."));
                _owner._logger.Info(LocalizationService.Format(
                    LocalizationService.Mark("Room host changed by admin: room={0} \"{1}\", actor={2}, newHost={3}."),
                    room.Id,
                    room.Name,
                    actorName,
                    targetName));
            }

            private void BanMember(GameRoom room, PlayerConnection target, string actorName, string targetName)
            {
                room.BannedPlayerIds.Add(target.Id);
                var name = (target.Name ?? string.Empty).Trim();
                if (name.Length > 0)
                    room.BannedPlayerNames.Add(name);

                _owner.SendProtocolMessage(
                    target,
                    ProtocolMessageCode.RoomJoinDeclined,
                    LocalizationService.Format(
                        LocalizationService.Mark("You were banned from this room by {0}."),
                        actorName));

                RemoveMember(room, target, actorName, targetName, RoomEventKind.ParticipantBanned, banned: true);
            }

            private void RemoveMember(
                GameRoom room,
                PlayerConnection target,
                string actorName,
                string targetName,
                RoomEventKind kind,
                bool banned)
            {
                if (!banned)
                {
                    _owner.SendProtocolMessage(
                        target,
                        ProtocolMessageCode.Failed,
                        LocalizationService.Format(
                            LocalizationService.Mark("You were removed from this room by {0}."),
                            actorName));
                }

                CancelPendingJoins(target.Id);
                // The departure event itself says who did it, so suppress the
                // generic "has left the game" line to avoid three messages.
                Leave(target, notify: true, leaveKind: kind, actorName: actorName, announcement: string.Empty);

                _owner._logger.Info(LocalizationService.Format(
                    LocalizationService.Mark("Room member removed: room={0} \"{1}\", actor={2}, player={3}, banned={4}."),
                    room.Id,
                    room.Name,
                    actorName,
                    targetName,
                    banned));
            }
        }
    }
}
