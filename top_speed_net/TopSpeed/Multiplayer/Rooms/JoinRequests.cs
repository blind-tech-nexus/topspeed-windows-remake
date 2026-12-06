using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        // Requests arrive one packet at a time, but several players can ask before the host answers.
        // They are queued so one prompt never replaces another unseen.
        private readonly Queue<PacketRoomJoinRequest> _joinRequestQueue = new Queue<PacketRoomJoinRequest>();
        private bool _joinRequestPromptOpen;

        // Room host control: the server asks the host to accept or decline every join request.
        internal void HandleRoomJoinRequestCore(PacketRoomJoinRequest request)
        {
            if (request == null)
                return;

            var room = _state.Rooms.CurrentRoom;
            if (!room.InRoom || !room.IsHost || room.RoomId != request.RoomId)
                return;

            _joinRequestQueue.Enqueue(request);
            ShowNextJoinRequest();
        }

        private void ShowNextJoinRequest()
        {
            if (_joinRequestPromptOpen || _joinRequestQueue.Count == 0)
                return;

            var request = _joinRequestQueue.Dequeue();
            var playerName = ResolveRequestPlayerName(request);
            _joinRequestPromptOpen = true;
            _questions.Show(new Question(
                LocalizationService.Format(
                    LocalizationService.Mark("{0} wants to join your room."),
                    playerName),
                LocalizationService.Mark("What do you want to do?"),
                QuestionId.Cancel,
                result =>
                {
                    _joinRequestPromptOpen = false;
                    if (result == QuestionId.Yes)
                        AnswerRoomJoinRequest(request, playerName, accepted: true);
                    else if (result == QuestionId.No)
                        AnswerRoomJoinRequest(request, playerName, accepted: false);
                    // Closing the prompt leaves the request pending on the server, which then expires
                    // it and tells the requester that the host did not accept.
                    ShowNextJoinRequest();
                },
                new QuestionButton(QuestionId.Yes, LocalizationService.Mark("Accept")),
                new QuestionButton(QuestionId.No, LocalizationService.Mark("Decline"))));
        }

        private static string ResolveRequestPlayerName(PacketRoomJoinRequest request)
        {
            return string.IsNullOrWhiteSpace(request.PlayerName)
                ? LocalizationService.Format(LocalizationService.Mark("Player {0}"), request.PlayerId)
                : request.PlayerName;
        }

        private void AnswerRoomJoinRequest(PacketRoomJoinRequest request, string playerName, bool accepted)
        {
            var session = SessionOrNull();
            if (session == null)
                return;

            if (!TrySend(
                    session.SendRoomJoinDecision(request.RoomId, request.PlayerId, accepted),
                    LocalizationService.Mark("join request answer")))
                return;

            _speech.Speak(accepted
                ? LocalizationService.Format(LocalizationService.Mark("You accepted {0} into your room."), playerName)
                : LocalizationService.Format(LocalizationService.Mark("You declined {0}."), playerName));
        }

        // Drops anything still queued or on screen when the connection ends, so a later session does
        // not inherit prompts for a room that no longer exists.
        private void ResetJoinRequests()
        {
            _joinRequestQueue.Clear();
            _joinRequestPromptOpen = false;
        }

        // Shown to a requester whose join was declined: the answer arrives as a dialog with an OK
        // button instead of a line that scrolls past.
        private void ShowJoinDeclinedDialog(string text)
        {
            var message = string.IsNullOrWhiteSpace(text)
                ? LocalizationService.Mark("The room host didn't accept you.")
                : text;

            var dialog = new Dialog(
                LocalizationService.Mark("Join request declined"),
                null,
                QuestionId.Ok,
                new[] { new DialogItem(message) },
                null,
                new DialogButton(QuestionId.Ok, LocalizationService.Mark("OK")));
            _dialogs.Show(dialog);
        }
    }
}

