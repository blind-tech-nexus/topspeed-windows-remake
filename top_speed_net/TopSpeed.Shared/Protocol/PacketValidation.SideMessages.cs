namespace TopSpeed.Protocol
{
    public static partial class PacketValidation
    {
        public static bool IsValidSideMessageKind(SideMessageKind kind)
        {
            return kind == SideMessageKind.Text
                || kind == SideMessageKind.Voice
                || kind == SideMessageKind.File;
        }

        public static bool IsValidSideMessageState(SideMessageState state)
        {
            return state == SideMessageState.Delivered
                || state == SideMessageState.Sending
                || state == SideMessageState.Cancelled
                || state == SideMessageState.Failed;
        }

        public static bool IsValidSideMessage(PacketSideMessage packet)
        {
            if (packet == null)
                return false;
            if (packet.MessageId == 0 || !IsValidSideMessageKind(packet.Kind) || !IsValidSideMessageState(packet.State))
                return false;
            if (!IsValidPlayerId(packet.SenderId) || !IsValidPlayerId(packet.RecipientId))
                return false;
            if (!IsValidPlayerNumber(packet.SenderNumber))
                return false;
            if (packet.SentUtcTicks <= 0)
                return false;

            switch (packet.Kind)
            {
                case SideMessageKind.Text:
                    return SideMessageRules.IsValidText(packet.Text);
                case SideMessageKind.Voice:
                case SideMessageKind.File:
                    return SideMessageRules.IsValidFileName(packet.FileName)
                        && SideMessageRules.IsValidAttachmentLength(packet.AttachmentBytes);
                default:
                    return false;
            }
        }

        public static bool IsValidSideMessageHistoryBegin(PacketSideMessageHistoryBegin packet)
        {
            return packet != null
                && IsValidPlayerId(packet.PeerId)
                && packet.Count <= SideMessageRules.MaxConversationMessages;
        }
    }
}
