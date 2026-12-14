using TopSpeed.Localization;
using TopSpeed.Menu;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private void ConfirmSideMessageDelete(SideMessageView message)
        {
            var session = SessionOrNull();
            if (session == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            _questions.Show(new Question(
                LocalizationService.Mark("Delete this message?"),
                LocalizationService.Mark("It is removed from your side of the conversation. This cannot be undone."),
                QuestionId.Cancel,
                result =>
                {
                    if (result != QuestionId.Yes)
                        return;

                    TrySend(
                        session.SendSideMessageDelete(Messenger.PeerId, message.MessageId),
                        LocalizationService.Mark("message delete request"));
                    if (_menu.CurrentId == MultiplayerMenuKeys.SideMessengerMessage && _menu.CanPop)
                        _menu.PopToPrevious();
                },
                new QuestionButton(QuestionId.Yes, LocalizationService.Mark("Delete"), null, QuestionButtonFlags.Default),
                new QuestionButton(QuestionId.No, LocalizationService.Mark("Cancel"))));
        }
    }
}
