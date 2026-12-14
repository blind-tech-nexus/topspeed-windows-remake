using TopSpeed.Network;
using TopSpeed.Protocol;

namespace TopSpeed.Game
{
    internal sealed partial class Game
    {
        private sealed partial class MultiplayerDispatch
        {
            private void RegisterSideMessages()
            {
                _reg.Add("side_messages", Command.SideMessageDelivery, HandleSideMessageDelivery);
                _reg.Add("side_messages", Command.SideMessageHistoryBegin, HandleSideMessageHistoryBegin);
                _reg.Add("side_messages", Command.SideMessageHistoryEnd, HandleSideMessageHistoryEnd);
                _reg.Add("side_messages", Command.SideMessageDeleted, HandleSideMessageDeleted);
                _reg.Add("side_messages", Command.SideMessageAttachmentProgress, HandleSideMessageAttachmentProgress);
                _reg.Add("side_messages", Command.SideMessageAttachmentChunk, HandleSideMessageAttachmentChunk);
                _reg.Add("side_messages", Command.SideMessageAttachmentEnd, HandleSideMessageAttachmentEnd);
                _reg.Add("side_messages", Command.SideMessageAttachmentCancel, HandleSideMessageAttachmentCancel);
                _reg.Add("side_messages", Command.SideMessageSeenState, HandleSideMessageSeenState);
            }

            private bool HandleSideMessageDelivery(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadMessage(packet.Payload, out var message))
                    _owner._multiplayerCoordinator.HandleSideMessageDelivery(message);
                return true;
            }

            private bool HandleSideMessageHistoryBegin(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadHistoryBegin(packet.Payload, out var begin))
                    _owner._multiplayerCoordinator.HandleSideMessageHistoryBegin(begin);
                return true;
            }

            private bool HandleSideMessageHistoryEnd(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadHistoryEnd(packet.Payload, out var peerId))
                    _owner._multiplayerCoordinator.HandleSideMessageHistoryEnd(peerId);
                return true;
            }

            private bool HandleSideMessageDeleted(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadDeleted(packet.Payload, out var peerId, out var messageId))
                    _owner._multiplayerCoordinator.HandleSideMessageDeleted(peerId, messageId);
                return true;
            }

            private bool HandleSideMessageAttachmentProgress(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadAttachmentProgress(packet.Payload, out var progress))
                    _owner._multiplayerCoordinator.HandleSideMessageAttachmentProgress(progress);
                return true;
            }

            private bool HandleSideMessageAttachmentChunk(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadAttachmentChunk(packet.Payload, Command.SideMessageAttachmentChunk, out var chunk))
                    _owner._multiplayerCoordinator.HandleSideMessageAttachmentChunk(chunk);
                return true;
            }

            private bool HandleSideMessageAttachmentEnd(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadAttachmentEnd(packet.Payload, Command.SideMessageAttachmentEnd, out var end))
                    _owner._multiplayerCoordinator.HandleSideMessageAttachmentEnd(end);
                return true;
            }

            private bool HandleSideMessageAttachmentCancel(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadAttachmentCancel(packet.Payload, out var cancel))
                    _owner._multiplayerCoordinator.HandleSideMessageAttachmentCancel(cancel);
                return true;
            }

            private bool HandleSideMessageSeenState(IncomingPacket packet)
            {
                if (SideMessageCodec.TryReadSeenState(packet.Payload, out var seen))
                    _owner._multiplayerCoordinator.HandleSideMessageSeenState(seen);
                return true;
            }
        }
    }
}
