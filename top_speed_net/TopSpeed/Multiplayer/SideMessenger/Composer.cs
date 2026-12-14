using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Speech;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private void BeginSideMessageComposer()
        {
            if (Messenger.PeerId == 0)
                return;

            var peerName = ResolveMessengerPeerName();
            _promptTextInput(
                LocalizationService.Format(
                    LocalizationService.Mark("Write your message to {0}."),
                    peerName),
                Messenger.Draft,
                SpeechService.SpeakFlag.None,
                true,
                result =>
                {
                    if (result.Cancelled)
                        return;

                    var text = (result.Text ?? string.Empty).Trim();
                    if (text.Length > SideMessageRules.MaxTextLength)
                    {
                        text = text.Substring(0, SideMessageRules.MaxTextLength);
                        _speech.Speak(LocalizationService.Mark("The message was shortened to the maximum length."));
                    }

                    Messenger.Draft = text;
                    RebuildSideMessengerChatMenu(preserveSelection: true);
                    if (Messenger.Draft.Length > 0)
                        _speech.Speak(LocalizationService.Mark("Message ready. Choose Send message."));
                });
        }

        private void SendSideMessageDraft()
        {
            var session = SessionOrNull();
            if (session == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            var text = (Messenger.Draft ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                _speech.Speak(LocalizationService.Mark("Type a message before sending."));
                return;
            }

            if (!TrySend(
                    session.SendSideMessage(Messenger.PeerId, text, Messenger.ReplyToMessageId),
                    LocalizationService.Mark("message")))
                return;

            PlayMessageSendSound();
            Messenger.ClearComposer();
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Mark("Message sent."));
        }
    }
}
