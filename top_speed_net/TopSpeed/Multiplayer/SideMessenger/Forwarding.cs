using System;
using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private void OpenSideMessageForward(SideMessageView message)
        {
            if (SessionOrNull() == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            // Attachments are not re-streamed by the server, so forwarding is
            // limited to text messages instead of sending an empty entry.
            if (message.Kind != SideMessageKind.Text)
            {
                _speech.Speak(LocalizationService.Mark("Only text messages can be forwarded."));
                return;
            }

            Messenger.ForwardSourceMessageId = message.MessageId;
            RebuildSideMessageForwardMenu();
            _menu.Push(MultiplayerMenuKeys.SideMessengerForward);

            // Refresh the player list for the forward picker; the menu updates
            // in place when the server answers.
            var session = SessionOrNull();
            if (session != null && session.SendOnlinePlayersRequest())
                Messenger.RefreshForwardPending = true;
        }

        private void RebuildSideMessageForwardMenu()
        {
            var players = _state.Rooms.OnlinePlayers.Players ?? Array.Empty<OnlinePlayerInfo>();
            var session = SessionOrNull();
            var localPlayerId = session?.PlayerId ?? 0u;
            var items = new List<MenuItem>();
            for (var i = 0; i < players.Length; i++)
            {
                var player = players[i];
                if (player == null || player.PlayerId == 0 || player.PlayerId == localPlayerId)
                    continue;

                var target = player;
                items.Add(new MenuItem(
                    FormatMessengerPlayerLabel(target),
                    MenuAction.None,
                    onActivate: () => ForwardSideMessage(target)));
            }

            if (items.Count == 0)
                items.Add(new MenuItem(LocalizationService.Mark("No other players are connected right now."), MenuAction.None));

            _menu.SetScreens(
                MultiplayerMenuKeys.SideMessengerForward,
                new[]
                {
                    new MenuView(
                        SideMessengerForwardScreenId,
                        items,
                        LocalizationService.Mark("Forward message"),
                        spec: ScreenSpec.Back)
                },
                SideMessengerForwardScreenId);
        }

        private void ForwardSideMessage(OnlinePlayerInfo target)
        {
            var session = SessionOrNull();
            if (session == null)
                return;

            if (!TrySend(
                    session.SendSideMessageForward(Messenger.ForwardSourceMessageId, target.PlayerId),
                    LocalizationService.Mark("message forward request")))
                return;

            var name = string.IsNullOrWhiteSpace(target.Name)
                ? LocalizationService.Format(LocalizationService.Mark("Player {0}"), target.PlayerNumber + 1)
                : target.Name.Trim();
            _speech.Speak(LocalizationService.Format(
                LocalizationService.Mark("Message forwarded to {0}."),
                name));

            if (_menu.CanPop)
                _menu.PopToPrevious();
            if (_menu.CurrentId == MultiplayerMenuKeys.SideMessengerChat)
                RebuildSideMessengerChatMenu(preserveSelection: true);
        }
    }
}
