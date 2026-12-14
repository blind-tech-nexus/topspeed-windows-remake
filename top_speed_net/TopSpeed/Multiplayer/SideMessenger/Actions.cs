using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private void OpenSideMessageOptions(uint messageId)
        {
            var conversation = Messenger.CurrentConversation;
            if (conversation == null)
                return;

            var message = conversation.Find(messageId);
            if (message == null)
                return;

            Messenger.SelectedMessageId = messageId;
            var items = new List<MenuItem>
            {
                new MenuItem(() => FormatSideMessageLine(message), MenuAction.None)
            };

            if (message.ReplyToMessageId != 0)
            {
                items.Add(new MenuItem(
                    LocalizationService.Mark("Show the replied message"),
                    MenuAction.None,
                    onActivate: () => ShowSideRepliedMessage(message)));
            }

            var upload = Messenger.FindUpload(message.MessageId, message.TransferId);
            if (upload != null && !upload.Completed && !upload.Cancelled)
            {
                items.Add(new MenuItem(
                    LocalizationService.Mark("Cancel sending this message"),
                    MenuAction.None,
                    onActivate: () => CancelSideMessageUpload(message.MessageId, message.TransferId)));
            }

            items.Add(new MenuItem(
                LocalizationService.Mark("Reply"),
                MenuAction.None,
                onActivate: () => BeginSideMessageReply(message)));
            items.Add(new MenuItem(
                LocalizationService.Mark("Forward"),
                MenuAction.None,
                onActivate: () => OpenSideMessageForward(message)));
            items.Add(new MenuItem(
                LocalizationService.Mark("Delete"),
                MenuAction.None,
                onActivate: () => ConfirmSideMessageDelete(message)));

            _menu.SetScreens(
                MultiplayerMenuKeys.SideMessengerMessage,
                new[]
                {
                    new MenuView(
                        SideMessengerMessageScreenId,
                        items,
                        LocalizationService.Mark("Message options"),
                        spec: ScreenSpec.Back)
                },
                SideMessengerMessageScreenId);
            _menu.Push(MultiplayerMenuKeys.SideMessengerMessage);
        }

        private void ShowSideRepliedMessage(SideMessageView message)
        {
            var conversation = Messenger.CurrentConversation;
            var original = conversation?.Find(message.ReplyToMessageId);
            var text = original != null
                ? FormatSideMessageLine(original)
                : LocalizationService.Format(
                    LocalizationService.Mark("The replied message is: {0}"),
                    string.IsNullOrWhiteSpace(message.ReplyPreview)
                        ? LocalizationService.Mark("a message that is no longer available")
                        : message.ReplyPreview);

            _dialogs.Show(new Dialog(
                LocalizationService.Mark("Replied message"),
                text,
                QuestionId.Ok,
                null,
                null,
                new DialogButton(QuestionId.Ok, LocalizationService.Mark("OK"), null, DialogButtonFlags.Default)));
        }

        private void BeginSideMessageReply(SideMessageView message)
        {
            var session = SessionOrNull();
            var localPlayerId = session?.PlayerId ?? 0u;
            Messenger.ReplyToMessageId = message.MessageId;
            Messenger.ReplyToSenderName = message.SenderId == localPlayerId
                ? string.Empty
                : message.SenderName;
            Messenger.ReplyPreview = SideMessageRules.NormalizeReplyPreview(
                BuildSideMessageBody(message),
                LocalizationService.Mark("a message"));

            if (_menu.CurrentId == MultiplayerMenuKeys.SideMessengerMessage && _menu.CanPop)
                _menu.PopToPrevious();
            if (_menu.CurrentId != MultiplayerMenuKeys.SideMessengerChat)
                return;

            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Format(
                LocalizationService.Mark("Replying to {0}. Write your reply."),
                ResolveReplyTargetName()));
            BeginSideMessageComposer();
        }

        private void CancelSideMessageReply()
        {
            Messenger.ReplyToMessageId = 0;
            Messenger.ReplyToSenderName = string.Empty;
            Messenger.ReplyPreview = string.Empty;
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Mark("Reply cancelled."));
        }
    }
}
