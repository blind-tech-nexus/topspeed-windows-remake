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
        private PacketRoomJoinRequest? _activeJoinRequest;
        private Question? _activeJoinRequestQuestion;

        // Shown to the requester while the host decides. Cancelling it withdraws
        // the request and tells the host to dismiss the matching prompt.
        private Dialog? _joinPendingDialog;
        private bool _closeJoinPendingSilently;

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

        // The server tells the host when a requester withdrew the request (or the
        // request expired), so the prompt is dismissed instead of being answered
        // for a player who is already gone.
        internal void HandleRoomJoinCancelledCore(PacketRoomJoinCancelled cancelled)
        {
            if (cancelled == null || cancelled.RoomId == 0)
                return;

            var removedFromQueue = RemoveQueuedJoinRequest(cancelled.PlayerId);
            var wasActive = _activeJoinRequest != null && _activeJoinRequest.PlayerId == cancelled.PlayerId;
            if (wasActive)
            {
                var question = _activeJoinRequestQuestion;
                _activeJoinRequest = null;
                _activeJoinRequestQuestion = null;
                if (question != null)
                    _questions.CloseIfActive(question);
            }

            if (!removedFromQueue && !wasActive)
                return;

            var playerName = string.IsNullOrWhiteSpace(cancelled.PlayerName)
                ? LocalizationService.Format(LocalizationService.Mark("Player {0}"), cancelled.PlayerId)
                : cancelled.PlayerName;
            _speech.Speak(LocalizationService.Format(
                LocalizationService.Mark("{0} cancelled the request."),
                playerName));
        }

        private bool RemoveQueuedJoinRequest(uint playerId)
        {
            if (_joinRequestQueue.Count == 0)
                return false;

            var kept = new List<PacketRoomJoinRequest>(_joinRequestQueue.Count);
            var removed = false;
            while (_joinRequestQueue.Count > 0)
            {
                var request = _joinRequestQueue.Dequeue();
                if (request.PlayerId == playerId)
                {
                    removed = true;
                    continue;
                }

                kept.Add(request);
            }

            for (var i = 0; i < kept.Count; i++)
                _joinRequestQueue.Enqueue(kept[i]);
            return removed;
        }

        private void ShowNextJoinRequest()
        {
            if (_joinRequestPromptOpen || _joinRequestQueue.Count == 0)
                return;

            var request = _joinRequestQueue.Dequeue();
            var playerName = ResolveRequestPlayerName(request);
            _joinRequestPromptOpen = true;
            _activeJoinRequest = request;
            Question? question = null;
            question = new Question(
                LocalizationService.Format(
                    LocalizationService.Mark("{0} wants to join your room."),
                    playerName),
                LocalizationService.Mark("What do you want to do?"),
                QuestionId.Cancel,
                result =>
                {
                    _joinRequestPromptOpen = false;
                    if (ReferenceEquals(_activeJoinRequestQuestion, question))
                    {
                        _activeJoinRequest = null;
                        _activeJoinRequestQuestion = null;
                    }

                    if (result == QuestionId.Yes)
                        AnswerRoomJoinRequest(request, playerName, accepted: true);
                    else if (result == QuestionId.No)
                        AnswerRoomJoinRequest(request, playerName, accepted: false);
                    // Closing the prompt leaves the request pending on the server, which then expires
                    // it and tells the requester that the host did not accept.
                    ShowNextJoinRequest();
                },
                new QuestionButton(QuestionId.Yes, LocalizationService.Mark("Accept")),
                new QuestionButton(QuestionId.No, LocalizationService.Mark("Decline")));
            _activeJoinRequestQuestion = question;
            _questions.Show(question);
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
        private void ResetJoinRequests(bool closePendingDialog = true)
        {
            _joinRequestQueue.Clear();
            _joinRequestPromptOpen = false;
            _activeJoinRequest = null;
            var question = _activeJoinRequestQuestion;
            _activeJoinRequestQuestion = null;
            if (question != null)
                _questions.CloseIfActive(question);

            if (closePendingDialog)
                CloseJoinPendingDialog();
        }

        // Shown while waiting for the host's decision. Escape and the Cancel
        // button both withdraw the request instead of leaving the player stuck.
        private void ShowJoinPendingDialog(uint roomId)
        {
            CloseJoinPendingDialog();
            Dialog? dialog = null;
            dialog = new Dialog(
                LocalizationService.Mark("Join request pending"),
                null,
                QuestionId.Cancel,
                new[] { new DialogItem(LocalizationService.Mark("Please wait, the request is pending.")) },
                result => HandleJoinPendingDialogClosed(dialog!, roomId),
                new DialogButton(QuestionId.Cancel, LocalizationService.Mark("Cancel"), null, DialogButtonFlags.Default));
            _joinPendingDialog = dialog;
            _dialogs.Show(dialog);
        }

        private void HandleJoinPendingDialogClosed(Dialog dialog, uint roomId)
        {
            if (!ReferenceEquals(_joinPendingDialog, dialog))
                return;

            _joinPendingDialog = null;
            var silent = _closeJoinPendingSilently;
            _closeJoinPendingSilently = false;
            if (silent)
                return;

            var session = SessionOrNull();
            if (session != null)
                TrySend(session.SendRoomJoinCancel(roomId), LocalizationService.Mark("join request cancellation"));
            _speech.Speak(LocalizationService.Mark("Join request cancelled."));
        }

        // Dismisses the pending dialog without withdrawing the request. Used when
        // the host accepted, declined, or the request otherwise ended.
        private void CloseJoinPendingDialog()
        {
            var dialog = _joinPendingDialog;
            if (dialog == null)
                return;

            _closeJoinPendingSilently = true;
            _dialogs.CloseIfActive(dialog);
            if (ReferenceEquals(_joinPendingDialog, dialog))
            {
                _joinPendingDialog = null;
                _closeJoinPendingSilently = false;
            }
        }

        // Shown to a requester whose join was declined: the answer arrives as a dialog with an OK
        // button instead of a line that scrolls past.
        private void ShowJoinDeclinedDialog(string text)
        {
            CloseJoinPendingDialog();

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

