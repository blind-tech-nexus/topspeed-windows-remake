using System;
using TopSpeed.Localization;
using TopSpeed.Protocol;

namespace TopSpeed.Server.Network
{
    internal sealed partial class RaceServer
    {
        private sealed partial class Room
        {
            // Renames a room. Membership is untouched: players already in the room stay in it and
            // keep their numbers, readiness, loadouts and race state.
            public void SetName(PlayerConnection player, PacketRoomSetName packet)
            {
                if (!TryGetHosted(player, out var room))
                    return;

                var name = (packet.RoomName ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(name))
                {
                    _owner.SendProtocolMessage(player, ProtocolMessageCode.Failed, LocalizationService.Mark("Room name cannot be empty."));
                    return;
                }

                if (name.Length > ProtocolConstants.MaxRoomNameLength)
                    name = name.Substring(0, ProtocolConstants.MaxRoomNameLength);

                if (string.Equals(room.Name, name, StringComparison.Ordinal))
                {
                    // Nothing changed; re-announce the authoritative name so the host's menu agrees.
                    _owner._notify.RoomLifecycle(room, RoomEventKind.RoomSummaryUpdated);
                    return;
                }

                var previousName = room.Name;
                room.Name = name;
                TouchVersion(room);
                // RoomNameChanged announces the new name to everyone in the room; RoomSummaryUpdated
                // refreshes the room list, and BroadcastRoomState re-seeds each member's snapshot.
                _owner._notify.RoomLifecycle(room, RoomEventKind.RoomNameChanged);
                _owner._notify.RoomLifecycle(room, RoomEventKind.RoomSummaryUpdated);
                _owner._notify.BroadcastRoomState(room);
                _owner._logger.Info(LocalizationService.Format(
                    LocalizationService.Mark("Room renamed: room={0}, host={1}, previous=\"{2}\", current=\"{3}\", participants={4}."),
                    room.Id,
                    player.Id,
                    previousName,
                    room.Name,
                    room.PlayerIds.Count));
            }
        }
    }
}
