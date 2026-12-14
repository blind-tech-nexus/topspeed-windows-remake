using System;
using System.Collections.Generic;
using System.Globalization;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private const string SideMessengerPlayersScreenId = "side_messenger_players_main";
        private const string SideMessengerChatScreenId = "side_messenger_chat_main";
        private const string SideMessengerMessageScreenId = "side_messenger_message_main";
        private const string SideMessengerForwardScreenId = "side_messenger_forward_main";

        private SideMessengerState Messenger => _state.SideMessenger;

        // Entry point from the main lobby. The server supplies the current player
        // list, then HandleSideMessengerPlayers() opens the picker.
        private void OpenSideMessenger()
        {
            var session = SessionOrNull();
            if (session == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            if (Messenger.OpenPlayersPending)
                return;

            // Already inside the messenger: do not push a second copy.
            if (IsSideMessengerMenuOpen())
                return;

            Messenger.OpenPlayersPending = true;
            if (!TrySend(session.SendOnlinePlayersRequest(), LocalizationService.Mark("online players request")))
                Messenger.OpenPlayersPending = false;
        }

        private bool IsSideMessengerMenuOpen()
        {
            var current = _menu.CurrentId ?? string.Empty;
            return string.Equals(current, MultiplayerMenuKeys.SideMessenger.Value, StringComparison.Ordinal)
                || string.Equals(current, MultiplayerMenuKeys.SideMessengerChat.Value, StringComparison.Ordinal)
                || string.Equals(current, MultiplayerMenuKeys.SideMessengerMessage.Value, StringComparison.Ordinal)
                || string.Equals(current, MultiplayerMenuKeys.SideMessengerForward.Value, StringComparison.Ordinal);
        }

        private void HandleSideMessengerPlayers()
        {
            if (Messenger.RefreshForwardPending)
            {
                Messenger.RefreshForwardPending = false;
                RebuildSideMessageForwardMenu();
            }

            if (Messenger.RefreshPlayersPending)
            {
                Messenger.RefreshPlayersPending = false;
                if (Messenger.PlayersScreenReady)
                    RebuildSideMessengerMenu(preserveSelection: true);
            }

            if (!Messenger.OpenPlayersPending)
                return;

            Messenger.OpenPlayersPending = false;
            RebuildSideMessengerMenu(preserveSelection: false);
            _menu.Push(MultiplayerMenuKeys.SideMessenger);
        }

        // Called when the user backs out of a conversation so the picker shows
        // the current roster instead of the snapshot from when they entered.
        private void RequestSideMessengerPlayersRefresh()
        {
            if (Messenger.RefreshPlayersPending || Messenger.OpenPlayersPending)
                return;

            var session = SessionOrNull();
            if (session == null)
                return;

            if (session.SendOnlinePlayersRequest())
                Messenger.RefreshPlayersPending = true;
        }

        private void RebuildSideMessengerMenu(bool preserveSelection)
        {
            var players = _state.Rooms.OnlinePlayers.Players ?? Array.Empty<OnlinePlayerInfo>();
            var session = SessionOrNull();
            var localPlayerId = session?.PlayerId ?? 0u;
            var withReceived = new List<(OnlinePlayerInfo Player, long LastReceivedTicks, int Unread, bool HasAnyMessages)>();
            var withoutReceived = new List<(OnlinePlayerInfo Player, bool HasAnyMessages)>();

            for (var i = 0; i < players.Length; i++)
            {
                var player = players[i];
                if (player == null || player.PlayerId == 0 || player.PlayerId == localPlayerId)
                    continue;

                if (!Messenger.Conversations.TryGetValue(player.PlayerId, out var conversation)
                    || conversation.Messages.Count == 0)
                {
                    withoutReceived.Add((player, false));
                    continue;
                }

                var lastReceivedTicks = 0L;
                var unread = 0;
                for (var m = 0; m < conversation.Messages.Count; m++)
                {
                    var message = conversation.Messages[m];
                    if (message.SenderId != player.PlayerId)
                        continue;
                    if (message.SentUtcTicks > lastReceivedTicks)
                        lastReceivedTicks = message.SentUtcTicks;
                    if (message.SeenUtcTicks == 0)
                        unread++;
                }

                if (lastReceivedTicks == 0)
                    withoutReceived.Add((player, true));
                else
                    withReceived.Add((player, lastReceivedTicks, unread, true));
            }

            // Newest received message first. Players who have not sent anything
            // stay at the end in the server's (alphabetical) order.
            withReceived.Sort((left, right) => right.LastReceivedTicks.CompareTo(left.LastReceivedTicks));

            var items = new List<MenuItem>();
            for (var i = 0; i < withReceived.Count; i++)
            {
                var entry = withReceived[i];
                var peer = entry.Player;
                items.Add(new MenuItem(
                    FormatSideMessengerPlayerLabel(peer, entry.HasAnyMessages, entry.Unread),
                    MenuAction.None,
                    onActivate: () => OpenSideConversation(peer.PlayerId, peer.Name)));
            }

            for (var i = 0; i < withoutReceived.Count; i++)
            {
                var entry = withoutReceived[i];
                var peer = entry.Player;
                items.Add(new MenuItem(
                    FormatSideMessengerPlayerLabel(peer, entry.HasAnyMessages, 0),
                    MenuAction.None,
                    onActivate: () => OpenSideConversation(peer.PlayerId, peer.Name)));
            }

            if (items.Count == 0)
                items.Add(new MenuItem(LocalizationService.Mark("No other players are connected right now."), MenuAction.None));

            if (Messenger.PlayersScreenReady)
            {
                _menu.UpdateItems(MultiplayerMenuKeys.SideMessenger, SideMessengerPlayersScreenId, items, preserveSelection);
                return;
            }

            _menu.SetScreens(
                MultiplayerMenuKeys.SideMessenger,
                new[]
                {
                    new MenuView(
                        SideMessengerPlayersScreenId,
                        items,
                        LocalizationService.Mark("Side messenger"),
                        spec: ScreenSpec.BackKeepSelection)
                },
                SideMessengerPlayersScreenId);
            Messenger.PlayersScreenReady = true;
        }

        private static string FormatSideMessengerPlayerLabel(OnlinePlayerInfo player, bool hasMessages, int unread)
        {
            var label = FormatMessengerPlayerLabel(player);
            if (unread > 0)
            {
                return LocalizationService.Format(
                    LocalizationService.Mark("{0}, {1}"),
                    label,
                    LocalizationService.Translate(LocalizationService.Mark("Unread messages")));
            }

            if (!hasMessages)
            {
                return LocalizationService.Format(
                    LocalizationService.Mark("{0}, {1}"),
                    label,
                    LocalizationService.Translate(LocalizationService.Mark("No messages")));
            }

            return label;
        }

        private static string FormatMessengerPlayerLabel(OnlinePlayerInfo player)
        {
            var name = string.IsNullOrWhiteSpace(player.Name)
                ? LocalizationService.Format(LocalizationService.Mark("Player {0}"), player.PlayerNumber + 1)
                : player.Name.Trim();

            var presence = player.PresenceState switch
            {
                OnlinePresenceState.PreparingToRace => LocalizationService.Translate(LocalizationService.Mark("preparing to race")),
                OnlinePresenceState.Racing => LocalizationService.Translate(LocalizationService.Mark("racing")),
                _ => LocalizationService.Translate(LocalizationService.Mark("available"))
            };

            return LocalizationService.Format(LocalizationService.Mark("{0}, {1}"), name, presence);
        }

        private void OpenSideConversation(uint peerId, string peerName)
        {
            var session = SessionOrNull();
            if (session == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            if (peerId == 0)
                return;

            _sideMessageVoicePlayer.Stop();
            Messenger.PeerId = peerId;
            Messenger.PeerName = string.IsNullOrWhiteSpace(peerName) ? Messenger.PeerName : peerName.Trim();
            Messenger.ClearComposer();

            var conversation = Messenger.GetOrCreateConversation(peerId, peerName);
            if (string.IsNullOrWhiteSpace(conversation.PeerName))
                conversation.PeerName = Messenger.PeerName;
            Messenger.PeerName = conversation.PeerName;

            // The server owns the history, so always refresh it when the
            // conversation is opened.
            Messenger.HistoryPending = true;
            TrySend(session.SendSideMessageHistoryRequest(peerId), LocalizationService.Mark("message history request"));

            ConfigureSideMessengerChatScreen();
            RebuildSideMessengerChatMenu(preserveSelection: false);
            _menu.Push(MultiplayerMenuKeys.SideMessengerChat);
        }

        private void ConfigureSideMessengerChatScreen()
        {
            _menu.SetScreens(
                MultiplayerMenuKeys.SideMessengerChat,
                new[]
                {
                    new MenuView(
                        SideMessengerChatScreenId,
                        Array.Empty<MenuItem>(),
                        string.Empty,
                        titleProvider: () => LocalizationService.Format(
                            LocalizationService.Mark("Conversation with {0}"),
                            ResolveMessengerPeerName()),
                        spec: ScreenSpec.BackKeepSelection)
                },
                SideMessengerChatScreenId);
        }

        private string ResolveMessengerPeerName()
        {
            var name = Messenger.CurrentConversation?.PeerName ?? Messenger.PeerName;
            if (!string.IsNullOrWhiteSpace(name))
                return name.Trim();
            return LocalizationService.Translate(LocalizationService.Mark("this player"));
        }

        private void RebuildSideMessengerChatMenu(bool preserveSelection)
        {
            if (Messenger.PeerId == 0)
                return;

            var items = new List<MenuItem>();
            var conversation = Messenger.CurrentConversation;
            if (conversation == null || conversation.Messages.Count == 0)
            {
                items.Add(new MenuItem(LocalizationService.Mark("No messages yet."), MenuAction.None));
            }
            else
            {
                for (var i = 0; i < conversation.Messages.Count; i++)
                {
                    var message = conversation.Messages[i];
                    items.Add(new MenuItem(
                        () => FormatSideMessageLine(message),
                        MenuAction.None,
                        onActivate: () => OpenSideMessageOptions(message.MessageId),
                        onFocus: () => MarkFocusedSideMessageSeen(message)));

                    // A download button follows every file, and a Play/Pause
                    // button follows every voice message, once the local copy is
                    // known.
                    if (message.Kind == SideMessageKind.File
                        && Messenger.LocalFiles.ContainsKey(message.MessageId))
                    {
                        items.Add(new MenuItem(
                            () => LocalizationService.Format(
                                LocalizationService.Mark("Download {0}"),
                                message.FileName),
                            MenuAction.None,
                            onActivate: () => DownloadSideMessageFile(message),
                            hintProvider: () => LocalizationService.Mark("Downloads this file to your Downloads folder.")));
                    }
                    else if (message.Kind == SideMessageKind.Voice
                             && Messenger.LocalFiles.ContainsKey(message.MessageId))
                    {
                        items.Add(new MenuItem(
                            () => FormatSideMessagePlayLabel(message),
                            MenuAction.None,
                            onActivate: () => ToggleSideMessageVoicePlayback(message),
                            hintProvider: () => LocalizationService.Mark("Plays or pauses this voice message.")));
                    }
                }
            }

            var peerName = ResolveMessengerPeerName();
            if (Messenger.ReplyToMessageId != 0)
            {
                items.Add(new MenuItem(
                    () => LocalizationService.Format(
                        LocalizationService.Mark("Replying to {0}: {1}. Activate to cancel the reply."),
                        ResolveReplyTargetName(),
                        Messenger.ReplyPreview),
                    MenuAction.None,
                    onActivate: CancelSideMessageReply));
            }

            if (!string.IsNullOrWhiteSpace(Messenger.Draft))
            {
                items.Add(new MenuItem(
                    () => LocalizationService.Format(
                        LocalizationService.Mark("Draft: {0}"),
                        Messenger.Draft),
                    MenuAction.None,
                    onActivate: BeginSideMessageComposer));
            }

            items.Add(new MenuItem(
                () => LocalizationService.Format(
                    LocalizationService.Mark("Write your message to {0}"),
                    peerName),
                MenuAction.None,
                onActivate: BeginSideMessageComposer,
                hintProvider: () => InteractionHints.ForPlatform(
                    LocalizationService.Mark("Enter the message text, then choose Send message."),
                    LocalizationService.Mark("Press ENTER to type a message."),
                    LocalizationService.Mark("Swipe up to type a message."))));

            if (!string.IsNullOrWhiteSpace(Messenger.Draft))
            {
                items.Add(new MenuItem(
                    LocalizationService.Mark("Send message"),
                    MenuAction.None,
                    onActivate: SendSideMessageDraft));
            }

            items.Add(new MenuItem(
                LocalizationService.Mark("Send files"),
                MenuAction.None,
                onActivate: BeginSideMessageFile,
                hintProvider: () => InteractionHints.ForPlatform(
                    LocalizationService.Mark("Choose a document, picture, audio file, or video file to send. Files up to 200 megabytes are supported."),
                    LocalizationService.Mark("Press ENTER to choose a file."),
                    LocalizationService.Mark("Swipe up to choose a file."))));

            if (Messenger.Recording)
            {
                items.Add(new MenuItem(
                    LocalizationService.Mark("Stop voice recording"),
                    MenuAction.None,
                    onActivate: StopSideMessageVoiceRecording));
                items.Add(new MenuItem(
                    LocalizationService.Mark("Cancel voice recording"),
                    MenuAction.None,
                    onActivate: CancelSideMessageVoiceRecording));
            }
            else if (!string.IsNullOrWhiteSpace(Messenger.RecordedVoicePath))
            {
                items.Add(new MenuItem(
                    LocalizationService.Mark("Send voice message"),
                    MenuAction.None,
                    onActivate: SendRecordedSideMessageVoice));
                items.Add(new MenuItem(
                    LocalizationService.Mark("Cancel voice message"),
                    MenuAction.None,
                    onActivate: CancelSideMessageVoiceRecording));
            }
            else
            {
                items.Add(new MenuItem(
                    LocalizationService.Mark("Send voice message"),
                    MenuAction.None,
                    onActivate: StartSideMessageVoiceRecording));
            }

            _menu.UpdateItems(
                MultiplayerMenuKeys.SideMessengerChat,
                SideMessengerChatScreenId,
                items,
                preserveSelection);
        }

        private string ResolveReplyTargetName()
        {
            return string.IsNullOrWhiteSpace(Messenger.ReplyToSenderName)
                ? LocalizationService.Translate(LocalizationService.Mark("this message"))
                : Messenger.ReplyToSenderName.Trim();
        }

        private static string FormatSideMessageTime(long utcTicks)
        {
            if (utcTicks <= 0)
                return string.Empty;

            var local = new DateTime(utcTicks, DateTimeKind.Utc).ToLocalTime();
            return local.ToString("h:mm:ss tt", CultureInfo.CurrentCulture);
        }

        private static string FormatSideMessagePercent(uint bytes, uint total)
        {
            if (total == 0)
                return string.Empty;
            var percent = (int)Math.Min(100, (long)bytes * 100 / total);
            return LocalizationService.Format(LocalizationService.Mark("{0} percent"), percent);
        }

        private string FormatSideMessageLine(SideMessageView message)
        {
            var session = SessionOrNull();
            var isOwn = session != null && message.SenderId == session.PlayerId;
            var time = FormatSideMessageTime(message.SentUtcTicks);
            var sender = isOwn
                ? LocalizationService.Translate(LocalizationService.Mark("You"))
                : (string.IsNullOrWhiteSpace(message.SenderName)
                    ? LocalizationService.Translate(LocalizationService.Mark("This player"))
                    : message.SenderName.Trim());

            var body = BuildSideMessageBody(message);
            var forwarded = string.IsNullOrWhiteSpace(message.ForwardedFrom)
                ? string.Empty
                : LocalizationService.Format(LocalizationService.Mark("forwarded from {0}"), message.ForwardedFrom.Trim());

            var progress = string.Empty;
            var upload = message.Kind != SideMessageKind.Text
                ? Messenger.FindUpload(message.MessageId, message.TransferId)
                : null;
            if (upload != null && !upload.Completed && !upload.Cancelled)
            {
                var percent = FormatSideMessagePercent(
                    upload.ProgressBytes > 0 ? upload.ProgressBytes : (uint)Math.Max(0, upload.Offset),
                    upload.ProgressTotal > 0 ? upload.ProgressTotal : (uint)upload.Data.Length);
                progress = string.IsNullOrWhiteSpace(percent)
                    ? LocalizationService.Translate(LocalizationService.Mark("sending"))
                    : LocalizationService.Format(LocalizationService.Mark("sending, {0}"), percent);
            }

            string line;
            if (message.ReplyToMessageId != 0)
            {
                // A reply shows the reply's own text, voice, or file. The quoted
                // original is available from Message options > Show the replied
                // message.
                line = isOwn
                    ? LocalizationService.Format(
                        LocalizationService.Mark("You replied {0}: {1}, sent at {2}."),
                        string.IsNullOrWhiteSpace(message.ReplySenderName)
                            ? LocalizationService.Translate(LocalizationService.Mark("your message"))
                            : message.ReplySenderName.Trim(),
                        body,
                        time)
                    : LocalizationService.Format(
                        LocalizationService.Mark("{0} replied you: {1}, received at {2}."),
                        sender,
                        body,
                        time);
            }
            else
            {
                line = isOwn
                    ? LocalizationService.Format(
                        LocalizationService.Mark("{0}, {1}, sent at {2}."),
                        sender,
                        body,
                        time)
                    : LocalizationService.Format(
                        LocalizationService.Mark("{0}, {1}, received at {2}."),
                        sender,
                        body,
                        time);
            }

            if (!string.IsNullOrWhiteSpace(forwarded))
                line += " " + forwarded;
            if (!string.IsNullOrWhiteSpace(progress))
                line += " " + progress;
            if (message.State == SideMessageState.Cancelled)
                line += " " + LocalizationService.Translate(LocalizationService.Mark("cancelled"));
            else if (message.State == SideMessageState.Failed)
                line += " " + LocalizationService.Translate(LocalizationService.Mark("failed"));

            // Own messages carry the read state of the other player.
            if (isOwn)
            {
                line += " " + (message.SeenUtcTicks != 0
                    ? LocalizationService.Translate(LocalizationService.Mark("Seen"))
                    : LocalizationService.Translate(LocalizationService.Mark("Unseen")));
            }

            return line;
        }

        private static string BuildSideMessageBody(SideMessageView message)
        {
            switch (message.Kind)
            {
                case SideMessageKind.Voice:
                    return LocalizationService.Translate(LocalizationService.Mark("Voice message"));
                case SideMessageKind.File:
                    return LocalizationService.Format(
                        LocalizationService.Mark("{0}, {1}"),
                        SideMessageRules.DescribeFileType(message.FileName),
                        SideMessageRules.DescribeAttachment(message.Kind, message.FileName));
                default:
                    return string.IsNullOrWhiteSpace(message.Text)
                        ? LocalizationService.Translate(LocalizationService.Mark("Empty message"))
                        : message.Text.Trim();
            }
        }
    }
}
