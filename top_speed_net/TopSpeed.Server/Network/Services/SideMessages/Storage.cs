using System.Collections.Generic;

namespace TopSpeed.Server.Network
{
    internal sealed partial class RaceServer
    {
        private sealed partial class SideMessenger
        {
            private long GetIncomingBytesTotal()
            {
                long total = 0;
                foreach (var transfers in _incoming.Values)
                {
                    foreach (var transfer in transfers.Values)
                        total += transfer.TotalBytes;
                }

                return total;
            }

            private void MarkAttachmentStored(StoredSideMessage message, byte[] data)
            {
                message.AttachmentData = data;
                _storedAttachmentBytes += data.Length;
                TrimStoredAttachments();
            }

            private void TrimStoredAttachments()
            {
                if (_storedAttachmentBytes <= MaxStoredAttachmentBytes)
                    return;

                // Oldest attachments are dropped first. The message itself stays
                // in history so the conversation still shows what was sent. The
                // same stored message appears in both sides of a conversation,
                // so it must be cleared (and counted) only once.
                var candidates = new List<StoredSideMessage>();
                var seen = new HashSet<uint>();
                foreach (var conversations in _histories.Values)
                {
                    foreach (var list in conversations.Values)
                    {
                        for (var i = 0; i < list.Count; i++)
                        {
                            var message = list[i];
                            if (message.AttachmentData == null || !seen.Add(message.MessageId))
                                continue;
                            candidates.Add(message);
                        }
                    }
                }

                candidates.Sort((left, right) => left.SentUtcTicks.CompareTo(right.SentUtcTicks));
                for (var i = 0; i < candidates.Count && _storedAttachmentBytes > MaxStoredAttachmentBytes; i++)
                {
                    var data = candidates[i].AttachmentData;
                    if (data == null)
                        continue;
                    candidates[i].AttachmentData = null;
                    _storedAttachmentBytes -= data.Length;
                }
            }
        }
    }
}
