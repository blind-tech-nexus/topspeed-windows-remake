using System;
using System.IO;
using TopSpeed.Localization;
using TopSpeed.Protocol;
using TopSpeed.Runtime;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private void StartSideMessageVoiceRecording()
        {
            if (Messenger.PeerId == 0)
                return;
            if (Messenger.Recording)
                return;

            if (!MicrophonePermissionRuntime.EnsurePermissionGranted())
            {
                _speech.Speak(LocalizationService.Mark("Microphone permission is required to record a voice message."));
                return;
            }

            if (!_sideMessageVoiceRecorder.Start(out var error))
            {
                _speech.Speak(string.IsNullOrWhiteSpace(error)
                    ? LocalizationService.Mark("The microphone could not be started.")
                    : LocalizationService.Format(
                        LocalizationService.Mark("The microphone could not be started: {0}"),
                        error));
                return;
            }

            Messenger.Recording = true;
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Mark("Recording. Choose Stop voice recording when you are finished."));
        }

        private void StopSideMessageVoiceRecording()
        {
            if (!Messenger.Recording)
                return;

            Messenger.Recording = false;
            if (!_sideMessageVoiceRecorder.Stop(out var path, out var error) || string.IsNullOrWhiteSpace(path))
            {
                RebuildSideMessengerChatMenu(preserveSelection: true);
                _speech.Speak(string.IsNullOrWhiteSpace(error)
                    ? LocalizationService.Mark("The recording could not be saved.")
                    : error);
                return;
            }

            Messenger.RecordedVoicePath = path!;
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Mark("Voice message recorded. Choose Send voice message or Cancel voice message."));
        }

        private void CancelSideMessageVoiceRecording()
        {
            _sideMessageVoiceRecorder.Cancel();
            var path = Messenger.RecordedVoicePath;
            Messenger.RecordedVoicePath = string.Empty;
            Messenger.Recording = false;
            TryDeleteVoiceFile(path);
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Mark("Voice message cancelled."));
        }

        private void SendRecordedSideMessageVoice()
        {
            var path = (Messenger.RecordedVoicePath ?? string.Empty).Trim();
            if (path.Length == 0)
                return;

            var fileName = Path.GetFileName(path);
            if (!SideMessageRules.IsValidFileName(fileName) || !SideMessageRules.IsVoiceExtension(fileName))
            {
                _speech.Speak(LocalizationService.Mark("The recorded voice message cannot be sent."));
                return;
            }

            Messenger.RecordedVoicePath = string.Empty;
            QueueSideMessageAttachment(path, fileName, SideMessageKind.Voice);
            RebuildSideMessengerChatMenu(preserveSelection: true);
        }

        private static void TryDeleteVoiceFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        private void ResetSideMessengerSession()
        {
            _sideMessageVoiceRecorder.Cancel();
            _sideMessageVoicePlayer.Stop();
            TryDeleteVoiceFile(Messenger.RecordedVoicePath);
            Messenger.Reset();
            lock (_sideMessageFileLock)
                _pendingSideMessageFile = null;
        }

        private void ToggleSideMessageVoicePlayback(SideMessageView message)
        {
            if (message == null || message.Kind != SideMessageKind.Voice)
                return;

            if (!Messenger.LocalFiles.TryGetValue(message.MessageId, out var path)
                || string.IsNullOrWhiteSpace(path)
                || !File.Exists(path))
            {
                _speech.Speak(LocalizationService.Mark("The voice message is no longer available on this device."));
                return;
            }

            if (!_sideMessageVoicePlayer.Toggle(message.MessageId, path))
            {
                _speech.Speak(LocalizationService.Mark("The voice message could not be played."));
                return;
            }

            RebuildSideMessengerChatMenu(preserveSelection: true);
        }

        // The Play item renames to Pause while the message is playing.
        private string FormatSideMessagePlayLabel(SideMessageView message)
        {
            return _sideMessageVoicePlayer.IsPlaying(message.MessageId)
                ? LocalizationService.Translate(LocalizationService.Mark("Pause"))
                : LocalizationService.Translate(LocalizationService.Mark("Play"));
        }
    }
}
