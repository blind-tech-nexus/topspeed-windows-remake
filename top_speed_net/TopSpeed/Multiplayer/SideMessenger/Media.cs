using System;
using System.IO;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;
using TopSpeed.Runtime;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        private const int SideMessageChunkSize = ProtocolConstants.MaxMediaChunkBytes;
        private const int SideMessageChunksPerTick = 128;
        private readonly object _sideMessageFileLock = new object();
        private readonly SideMessengerVoiceRecorder _sideMessageVoiceRecorder = new SideMessengerVoiceRecorder();
        private readonly SideMessengerVoicePlayer _sideMessageVoicePlayer;
        private string? _pendingSideMessageFile;
        private bool _sideMessageFilePickerActive;
        private uint _nextSideMessageTransferId;

        private uint NextSideMessageTransferId()
        {
            _nextSideMessageTransferId++;
            if (_nextSideMessageTransferId == 0)
                _nextSideMessageTransferId = 1;
            return _nextSideMessageTransferId;
        }

        private void BeginSideMessageFile()
        {
            if (Messenger.PeerId == 0)
                return;
            if (_sideMessageFilePickerActive)
                return;

            _sideMessageFilePickerActive = true;
            _fileDialogs.PickMessengerFile(path =>
            {
                lock (_sideMessageFileLock)
                {
                    _pendingSideMessageFile = path;
                    _sideMessageFilePickerActive = false;
                }
            });
        }

        // The platform file dialogs finish on their own thread, so the picker
        // result is handed to the game loop here.
        private void ProcessPendingSideMessageFile()
        {
            string? selectedPath;
            lock (_sideMessageFileLock)
            {
                selectedPath = _pendingSideMessageFile;
                _pendingSideMessageFile = null;
            }

            if (string.IsNullOrWhiteSpace(selectedPath))
                return;
            if (Messenger.PeerId == 0)
            {
                _speech.Speak(LocalizationService.Mark("Open a conversation before sending a file."));
                return;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(selectedPath!);
            }
            catch
            {
                _speech.Speak(LocalizationService.Mark("The selected file path is invalid."));
                return;
            }

            if (!File.Exists(fullPath))
            {
                _speech.Speak(LocalizationService.Mark("The selected file does not exist."));
                return;
            }

            var fileName = Path.GetFileName(fullPath);
            if (!SideMessageRules.IsValidFileName(fileName))
            {
                _speech.Speak(LocalizationService.Mark("That file name cannot be sent."));
                return;
            }

            if (!SideMessageRules.IsSupportedExtension(fileName))
            {
                _speech.Speak(LocalizationService.Mark("That file type is not supported by the messenger."));
                return;
            }

            long length;
            try
            {
                length = new FileInfo(fullPath).Length;
            }
            catch
            {
                _speech.Speak(LocalizationService.Mark("The selected file could not be read."));
                return;
            }

            if (length <= 0 || length > SideMessageRules.MaxAttachmentBytes)
            {
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Files must be between 1 byte and {0}."),
                    SideMessageRules.FormatByteSize(SideMessageRules.MaxAttachmentBytes)));
                return;
            }

            ConfirmSideMessageFile(fullPath, fileName, (uint)length);
        }

        private void ConfirmSideMessageFile(string fullPath, string fileName, uint length)
        {
            var peerName = ResolveMessengerPeerName();
            _questions.Show(new Question(
                LocalizationService.Format(LocalizationService.Mark("Send {0}?"), fileName),
                LocalizationService.Format(
                    LocalizationService.Mark("{0}. The file is sent to {1}."),
                    SideMessageRules.FormatByteSize(length),
                    peerName),
                QuestionId.Cancel,
                result =>
                {
                    if (result == QuestionId.Yes)
                        QueueSideMessageAttachment(fullPath, fileName, SideMessageKind.File);
                },
                new QuestionButton(QuestionId.Yes, LocalizationService.Mark("Send"), null, QuestionButtonFlags.Default),
                new QuestionButton(QuestionId.Cancel, LocalizationService.Mark("Cancel"))));
        }

        private void QueueSideMessageAttachment(string fullPath, string fileName, SideMessageKind kind)
        {
            var session = SessionOrNull();
            if (session == null)
            {
                _speech.Speak(LocalizationService.Mark("Not connected to a server."));
                return;
            }

            byte[] data;
            try
            {
                data = File.ReadAllBytes(fullPath);
            }
            catch
            {
                _speech.Speak(LocalizationService.Mark("The selected file could not be read."));
                return;
            }

            if (data.Length == 0 || data.Length > SideMessageRules.MaxAttachmentBytes)
            {
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Files must be between 1 byte and {0}."),
                    SideMessageRules.FormatByteSize(SideMessageRules.MaxAttachmentBytes)));
                return;
            }

            var upload = new SideAttachmentUpload
            {
                TransferId = NextSideMessageTransferId(),
                RecipientId = Messenger.PeerId,
                Kind = kind,
                FileName = fileName,
                SourcePath = fullPath,
                Data = data,
                ProgressTotal = (uint)data.Length,
                StartedUtcTicks = DateTime.UtcNow.Ticks
            };

            // The begin packet goes out at once so the receiver sees the entry
            // and the sender can cancel before the first chunk.
            upload.Begun = session.SendSideMessageAttachmentBegin(
                upload.TransferId,
                upload.RecipientId,
                upload.Kind,
                upload.FileName,
                upload.ProgressTotal,
                Messenger.ReplyToMessageId);

            if (!upload.Begun)
            {
                _speech.Speak(LocalizationService.Mark("Failed to start the file transfer. Please check your connection."));
                return;
            }

            Messenger.Uploads.Add(upload);
            Messenger.ClearComposer();
            PlayMessageSendSound();
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Format(
                LocalizationService.Mark("Sending {0}."),
                fileName));
        }
    }
}
