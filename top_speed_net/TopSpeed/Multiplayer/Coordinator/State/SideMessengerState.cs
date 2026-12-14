using System.Collections.Generic;
using TopSpeed.Localization;

namespace TopSpeed.Core.Multiplayer
{
    // Client-side store for the private side messenger. The server owns the
    // authoritative history; this is the rendered view of it plus any upload
    // that is still streaming.
    internal sealed class SideMessengerState
    {
        public bool OpenPlayersPending;
        public bool HistoryPending;
        public bool RefreshForwardPending;
        public bool RefreshPlayersPending;
        public bool PlayersScreenReady;
        public uint PeerId;
        public string PeerName = string.Empty;
        public string Draft = string.Empty;
        public uint ReplyToMessageId;
        public string ReplyToSenderName = string.Empty;
        public string ReplyPreview = string.Empty;
        public uint SelectedMessageId;
        public uint ForwardSourceMessageId;
        public bool Recording;
        public string RecordedVoicePath = string.Empty;
        public readonly Dictionary<uint, SideConversation> Conversations = new Dictionary<uint, SideConversation>();
        public readonly List<SideAttachmentUpload> Uploads = new List<SideAttachmentUpload>();
        public readonly Dictionary<uint, SideAttachmentDownload> Downloads = new Dictionary<uint, SideAttachmentDownload>();
        // Peers whose history is currently being replayed. History deliveries
        // describe attachments that are not streamed again, so no receive
        // buffer is created for them.
        public readonly HashSet<uint> HistoryReplayPeers = new HashSet<uint>();
        // Local files backing sent or received file and voice messages, keyed by
        // message id. Used by the Download and Play buttons in the list.
        public readonly Dictionary<uint, string> LocalFiles = new Dictionary<uint, string>();

        public SideConversation GetOrCreateConversation(uint peerId, string peerName)
        {
            if (!Conversations.TryGetValue(peerId, out var conversation))
            {
                conversation = new SideConversation { PeerId = peerId };
                Conversations[peerId] = conversation;
            }

            if (!string.IsNullOrWhiteSpace(peerName))
                conversation.PeerName = peerName.Trim();

            return conversation;
        }

        public SideConversation? CurrentConversation
        {
            get
            {
                if (PeerId == 0)
                    return null;
                return Conversations.TryGetValue(PeerId, out var conversation) ? conversation : null;
            }
        }

        public SideAttachmentUpload? FindUpload(uint messageId, uint transferId)
        {
            for (var i = 0; i < Uploads.Count; i++)
            {
                var upload = Uploads[i];
                if (upload.TransferId != transferId)
                    continue;
                if (messageId == 0 || upload.MessageId == messageId)
                    return upload;
            }

            return null;
        }

        public void ClearComposer()
        {
            Draft = string.Empty;
            ReplyToMessageId = 0;
            ReplyToSenderName = string.Empty;
            ReplyPreview = string.Empty;
        }

        public void Reset()
        {
            OpenPlayersPending = false;
            HistoryPending = false;
            RefreshForwardPending = false;
            RefreshPlayersPending = false;
            PlayersScreenReady = false;
            PeerId = 0;
            PeerName = string.Empty;
            SelectedMessageId = 0;
            ForwardSourceMessageId = 0;
            Recording = false;
            RecordedVoicePath = string.Empty;
            ClearComposer();
            Conversations.Clear();
            Uploads.Clear();
            Downloads.Clear();
            HistoryReplayPeers.Clear();
            LocalFiles.Clear();
        }
    }
}
