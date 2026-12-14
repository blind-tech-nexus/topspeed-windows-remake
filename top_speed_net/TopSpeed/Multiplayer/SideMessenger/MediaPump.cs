using System;
using System.IO;
using TopSpeed.Localization;
using TopSpeed.Menu;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        // Called once per frame. Uploads stream in bounded batches so the
        // progress is visible and the transfer can still be cancelled.
        private void UpdateSideMessengerAttachments()
        {
            ProcessPendingSideMessageFile();

            // Reset the Play label once a voice message reaches its end.
            if (_sideMessageVoicePlayer.UpdateCompleted() && Messenger.PeerId != 0)
                RebuildSideMessengerChatMenu(preserveSelection: true);

            if (Messenger.Uploads.Count == 0)
                return;

            var session = SessionOrNull();
            if (session == null)
            {
                Messenger.Uploads.Clear();
                return;
            }

            for (var i = Messenger.Uploads.Count - 1; i >= 0; i--)
            {
                var upload = Messenger.Uploads[i];
                if (upload.Cancelled)
                {
                    Messenger.Uploads.RemoveAt(i);
                    continue;
                }

                // A transfer the server never confirmed must not linger
                // forever (for example, the recipient went offline).
                if (DateTime.UtcNow.Ticks - upload.StartedUtcTicks > TimeSpan.FromMinutes(3).Ticks)
                {
                    upload.Cancelled = true;
                    Messenger.Uploads.RemoveAt(i);
                    session.SendSideMessageAttachmentCancel(upload.TransferId);
                    RebuildSideMessengerChatMenu(preserveSelection: true);
                    _speech.Speak(LocalizationService.Format(
                        LocalizationService.Mark("The transfer of {0} expired."),
                        upload.FileName));
                    continue;
                }

                if (!upload.Begun)
                {
                    upload.Begun = session.SendSideMessageAttachmentBegin(
                        upload.TransferId,
                        upload.RecipientId,
                        upload.Kind,
                        upload.FileName,
                        (uint)upload.Data.Length,
                        Messenger.ReplyToMessageId);
                    if (!upload.Begun)
                        continue;
                }

                var sentThisTick = 0;
                while (upload.Offset < upload.Data.Length && sentThisTick < SideMessageChunksPerTick)
                {
                    var length = Math.Min(SideMessageChunkSize, upload.Data.Length - upload.Offset);
                    var chunk = new byte[length];
                    Buffer.BlockCopy(upload.Data, upload.Offset, chunk, 0, length);
                    if (!session.SendSideMessageAttachmentChunk(upload.TransferId, upload.NextChunkIndex, chunk))
                        break;

                    upload.NextChunkIndex++;
                    upload.Offset += length;
                    sentThisTick++;
                }

                upload.ProgressBytes = (uint)upload.Offset;
                if (upload.Offset >= upload.Data.Length && !upload.EndSent)
                {
                    if (session.SendSideMessageAttachmentEnd(upload.TransferId))
                        upload.EndSent = true;
                }
            }
        }

        private void CancelSideMessageUpload(uint messageId, uint transferId)
        {
            var session = SessionOrNull();
            var upload = Messenger.FindUpload(messageId, transferId);
            if (upload == null)
            {
                _speech.Speak(LocalizationService.Mark("That transfer is no longer running."));
                return;
            }

            upload.Cancelled = true;
            upload.Completed = true;
            session?.SendSideMessageAttachmentCancel(upload.TransferId);
            Messenger.Uploads.Remove(upload);
            if (_menu.CurrentId == MultiplayerMenuKeys.SideMessengerMessage && _menu.CanPop)
                _menu.PopToPrevious();
            RebuildSideMessengerChatMenu(preserveSelection: true);
            _speech.Speak(LocalizationService.Mark("Sending cancelled."));
        }

        private void ApplySideMessageAttachmentProgress(PacketSideMessageAttachmentProgress progress)
        {
            var upload = Messenger.FindUpload(progress.MessageId, progress.TransferId);
            if (upload == null)
                return;

            upload.ProgressBytes = progress.BytesSent;
            upload.ProgressTotal = progress.TotalBytes;
            if (progress.Cancelled || progress.Failed)
            {
                upload.Cancelled = true;
                upload.Completed = true;
                Messenger.Uploads.Remove(upload);
                RebuildSideMessengerChatMenu(preserveSelection: true);
                _speech.Speak(LocalizationService.Mark("The transfer was stopped."));
                return;
            }

            if (progress.Completed)
            {
                upload.Completed = true;
                upload.Offset = upload.Data.Length;
                Messenger.Uploads.Remove(upload);
                RebuildSideMessengerChatMenu(preserveSelection: true);
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Sent {0}."),
                    upload.FileName));
            }
        }

        private void ApplySideMessageAttachmentChunk(PacketSideMessageAttachmentChunk chunk)
        {
            if (!Messenger.Downloads.TryGetValue(chunk.TransferId, out var download))
                return;
            if (download.MessageId != chunk.MessageId || chunk.ChunkIndex != download.NextChunkIndex)
                return;

            var data = chunk.Data ?? Array.Empty<byte>();
            if (data.Length == 0 || download.BytesReceived + data.Length > download.TotalBytes)
            {
                Messenger.Downloads.Remove(chunk.TransferId);
                return;
            }

            Buffer.BlockCopy(data, 0, download.Buffer, (int)download.BytesReceived, data.Length);
            download.BytesReceived += (uint)data.Length;
            download.NextChunkIndex++;
        }

        private void ApplySideMessageAttachmentEnd(PacketSideMessageAttachmentEnd end)
        {
            if (!Messenger.Downloads.TryGetValue(end.TransferId, out var download))
                return;
            if (download.MessageId != end.MessageId || download.BytesReceived < download.TotalBytes)
                return;

            Messenger.Downloads.Remove(end.TransferId);
            SaveReceivedSideMessageAttachment(download);
        }

        private void BeginSideMessageDownload(PacketSideMessage message)
        {
            if (message == null || message.TransferId == 0 || message.AttachmentBytes == 0)
                return;
            if (message.Kind == SideMessageKind.Text)
                return;

            var session = SessionOrNull();
            if (session != null && message.SenderId == session.PlayerId)
                return;

            if (Messenger.Downloads.ContainsKey(message.TransferId))
                return;

            // Keep the number of concurrent receive buffers bounded; a sender
            // cannot force a client to stage more than a few large files.
            if (Messenger.Downloads.Count >= 4)
                return;

            if (!SideMessageRules.IsValidAttachmentLength(message.AttachmentBytes))
                return;

            Messenger.Downloads[message.TransferId] = new SideAttachmentDownload
            {
                MessageId = message.MessageId,
                TransferId = message.TransferId,
                TotalBytes = message.AttachmentBytes,
                FileName = message.FileName,
                Kind = message.Kind,
                Buffer = new byte[message.AttachmentBytes]
            };
        }

        private void SaveReceivedSideMessageAttachment(SideAttachmentDownload download)
        {
            try
            {
                var folder = System.IO.Path.Combine(
                    TopSpeed.Core.AppData.Root(),
                    "Messenger",
                    download.Kind == SideMessageKind.Voice ? "Voice received" : "Files received");
                System.IO.Directory.CreateDirectory(folder);
                var fileName = SanitizeSideMessageFileName(download.FileName);
                var path = System.IO.Path.Combine(folder, fileName);
                var counter = 1;
                while (System.IO.File.Exists(path))
                {
                    var extension = System.IO.Path.GetExtension(fileName);
                    var baseName = System.IO.Path.GetFileNameWithoutExtension(fileName);
                    path = System.IO.Path.Combine(folder, $"{baseName} ({counter}){extension}");
                    counter++;
                }

                System.IO.File.WriteAllBytes(path, download.Buffer);
                Messenger.LocalFiles[download.MessageId] = path;
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Received {0}."),
                    fileName));

                // The Download/Play buttons only exist once the local file is
                // known, so refresh the visible conversation.
                if (Messenger.PeerId != 0)
                    RebuildSideMessengerChatMenu(preserveSelection: true);
            }
            catch
            {
                _speech.Speak(LocalizationService.Mark("A received file could not be saved."));
            }
        }

        private void DownloadSideMessageFile(SideMessageView message)
        {
            if (message == null || message.Kind != SideMessageKind.File)
                return;

            if (!Messenger.LocalFiles.TryGetValue(message.MessageId, out var sourcePath)
                || string.IsNullOrWhiteSpace(sourcePath)
                || !File.Exists(sourcePath))
            {
                _speech.Speak(LocalizationService.Mark("The file is no longer available on this device."));
                return;
            }

            try
            {
                var downloadsFolder = ResolveDownloadsFolder();
                var fileName = SanitizeSideMessageFileName(message.FileName);
                var targetPath = BuildUniqueFilePath(downloadsFolder, fileName);
                File.Copy(sourcePath, targetPath, overwrite: false);
                _speech.Speak(LocalizationService.Format(
                    LocalizationService.Mark("Downloaded {0} to {1}."),
                    fileName,
                    targetPath));
            }
            catch
            {
                _speech.Speak(LocalizationService.Mark("The file could not be downloaded."));
            }
        }

        private static string ResolveDownloadsFolder()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                var downloads = Path.Combine(home, "Downloads");
                try
                {
                    Directory.CreateDirectory(downloads);
                    return downloads;
                }
                catch
                {
                }
            }

            var fallback = Path.Combine(TopSpeed.Core.AppData.Root(), "Messenger", "Downloads");
            Directory.CreateDirectory(fallback);
            return fallback;
        }

        private static string BuildUniqueFilePath(string folder, string fileName)
        {
            var path = Path.Combine(folder, fileName);
            var counter = 1;
            while (File.Exists(path))
            {
                var extension = Path.GetExtension(fileName);
                var baseName = Path.GetFileNameWithoutExtension(fileName);
                path = Path.Combine(folder, $"{baseName} ({counter}){extension}");
                counter++;
            }

            return path;
        }

        private static string SanitizeSideMessageFileName(string fileName)
        {
            var name = string.IsNullOrWhiteSpace(fileName) ? "attachment" : fileName.Trim();
            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            for (var i = 0; i < name.Length; i++)
            {
                var ch = name[i];
                builder.Append(Array.IndexOf(invalid, ch) >= 0 ? '_' : ch);
            }

            return builder.Length == 0 ? "attachment" : builder.ToString();
        }
    }
}
