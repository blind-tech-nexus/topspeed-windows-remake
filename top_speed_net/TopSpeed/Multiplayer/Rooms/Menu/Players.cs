using System;
using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private const string RoomPlayerActionsScreenId = "room_player_actions_main";

        private void RebuildRoomPlayersMenu()
        {
            var items = new List<MenuItem>();
            if (!_state.Rooms.CurrentRoom.InRoom)
            {
                items.Add(new MenuItem(LocalizationService.Mark("You are not currently inside a game room."), MenuAction.None));
                _menu.UpdateItems(MultiplayerMenuKeys.RoomPlayers, items);
                return;
            }

            var players = _state.Rooms.CurrentRoom.Players ?? Array.Empty<RoomParticipant>();
            if (players.Length == 0)
            {
                items.Add(new MenuItem(LocalizationService.Mark("No players are currently in this game room."), MenuAction.None));
            }
            else
            {
                for (var i = 0; i < players.Length; i++)
                {
                    var player = players[i];
                    if (player == null)
                        continue;

                    var name = ResolveRoomParticipantName(player);
                    var label = player.PlayerId == _state.Rooms.CurrentRoom.HostPlayerId
                        ? LocalizationService.Format(LocalizationService.Mark("{0}, host"), name)
                        : name;
                    items.Add(new MenuItem(label, MenuAction.None, onActivate: () => OpenRoomPlayerActionsMenu(player)));
                }
            }

            var preserveSelection = string.Equals(_menu.CurrentId, MultiplayerMenuKeys.RoomPlayers, StringComparison.Ordinal);
            _menu.UpdateItems(MultiplayerMenuKeys.RoomPlayers, items, preserveSelection);
        }

        private void OpenRoomPlayersMenu()
        {
            RebuildRoomPlayersMenu();
            _menu.Push(MultiplayerMenuKeys.RoomPlayers);
        }

        private void OpenRoomPlayerActionsMenu(RoomParticipant player)
        {
            var room = _state.Rooms.CurrentRoom;
            if (!room.InRoom)
                return;

            // Only the room admin may open another player's options. Everyone
            // else is told why the selection did nothing.
            if (!room.IsHost)
            {
                _speech.Speak(LocalizationService.Mark("You can't change options of this room."));
                return;
            }

            var name = ResolveRoomParticipantName(player);
            var items = new List<MenuItem>
            {
                new MenuItem(
                    LocalizationService.Format(LocalizationService.Mark("Player: {0}"), name),
                    MenuAction.None)
            };

            var session = SessionOrNull();
            var localPlayerId = session?.PlayerId ?? 0u;
            if (player.PlayerId != localPlayerId && player.PlayerId != room.HostPlayerId)
            {
                var target = player;
                items.Add(new MenuItem(
                    LocalizationService.Mark("Make room admin"),
                    MenuAction.None,
                    onActivate: () => ConfirmRoomMemberAction(target, RoomMemberAction.MakeAdmin)));
                items.Add(new MenuItem(
                    LocalizationService.Mark("remove from the room"),
                    MenuAction.None,
                    onActivate: () => ConfirmRoomMemberAction(target, RoomMemberAction.Remove)));
                items.Add(new MenuItem(
                    LocalizationService.Mark("Ban for this room"),
                    MenuAction.None,
                    onActivate: () => ConfirmRoomMemberAction(target, RoomMemberAction.Ban)));
            }

            // ScreenSpec.Back appends the single "Go back" item. Adding another
            // one here produced two identical entries.
            _menu.SetScreens(
                MultiplayerMenuKeys.RoomPlayerActions,
                new[]
                {
                    new MenuView(
                        RoomPlayerActionsScreenId,
                        items,
                        LocalizationService.Mark("Player options"),
                        spec: ScreenSpec.Back)
                },
                RoomPlayerActionsScreenId);
            _menu.Push(MultiplayerMenuKeys.RoomPlayerActions);
        }

        private void ConfirmRoomMemberAction(RoomParticipant player, RoomMemberAction action)
        {
            if (action == RoomMemberAction.MakeAdmin)
            {
                SendRoomMemberAction(player, action);
                return;
            }

            var name = ResolveRoomParticipantName(player);
            var title = action == RoomMemberAction.Ban
                ? LocalizationService.Format(LocalizationService.Mark("Ban {0} from this room?"), name)
                : LocalizationService.Format(LocalizationService.Mark("Remove {0} from this room?"), name);
            _questions.Show(new Question(
                title,
                LocalizationService.Mark("This cannot be undone."),
                QuestionId.Cancel,
                result =>
                {
                    if (result == QuestionId.Yes)
                        SendRoomMemberAction(player, action);
                },
                new QuestionButton(QuestionId.Yes, LocalizationService.Mark("Yes"), null, QuestionButtonFlags.Default),
                new QuestionButton(QuestionId.No, LocalizationService.Mark("No"))));
        }

        private void SendRoomMemberAction(RoomParticipant player, RoomMemberAction action)
        {
            var session = SessionOrNull();
            var room = _state.Rooms.CurrentRoom;
            if (session == null || !room.InRoom)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            if (!TrySend(
                    session.SendRoomPlayerAction(room.RoomId, player.PlayerId, action),
                    LocalizationService.Mark("room player action")))
                return;

            if (string.Equals(_menu.CurrentId, MultiplayerMenuKeys.RoomPlayerActions, StringComparison.Ordinal)
                && _menu.CanPop)
            {
                _menu.PopToPrevious();
            }
        }

        private static string ResolveRoomParticipantName(RoomParticipant player)
        {
            return string.IsNullOrWhiteSpace(player.Name)
                ? LocalizationService.Format(LocalizationService.Mark("Player {0}"), player.PlayerNumber + 1)
                : player.Name;
        }
    }
}
