using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        internal bool IsCommunicatorEnabled => _state.Communicator.Enabled;
        internal bool IsCommunicatorVoiceActivationEnabled => _state.Communicator.VoiceActivationEnabled;
        internal ushort CommunicatorFrequencyTenths => _state.Communicator.FrequencyTenths;

        bool IMultiplayerRuntime.CommunicatorEnabled => IsCommunicatorEnabled;
        bool IMultiplayerRuntime.CommunicatorVoiceActivationEnabled => IsCommunicatorVoiceActivationEnabled;
        ushort IMultiplayerRuntime.CommunicatorFrequencyTenths => CommunicatorFrequencyTenths;

        void IMultiplayerRuntime.NextChatCategory()
        {
            NextChatCategory();
        }

        void IMultiplayerRuntime.PreviousChatCategory()
        {
            PreviousChatCategory();
        }

        void IMultiplayerRuntime.NextChatItem()
        {
            NextChatItem();
        }

        void IMultiplayerRuntime.PreviousChatItem()
        {
            PreviousChatItem();
        }

        bool IMultiplayerRuntime.TryHandleRaceLoopHistoryShortcuts(Input.IInputService input)
        {
            return TryHandleRaceLoopHistoryShortcuts(input);
        }

        void IMultiplayerRuntime.CheckPing()
        {
            CheckCurrentPing();
        }

        void IMultiplayerRuntime.OpenGlobalChatHotkey()
        {
            OpenGlobalChatHotkey();
        }

        void IMultiplayerRuntime.OpenRoomChatHotkey()
        {
            OpenRoomChatHotkey();
        }

        void IMultiplayerRuntime.StartConnectingSoundPulse()
        {
            StartConnectingPulse();
        }

        void IMultiplayerRuntime.StopConnectingSoundPulse()
        {
            StopConnectingPulse();
        }

        bool IMultiplayerMenuTouch.HasActiveOverlayQuestion => _questions.HasActiveOverlayQuestion;

        void IMultiplayerMenuTouch.NextChatCategory()
        {
            NextChatCategory();
        }

        void IMultiplayerMenuTouch.PreviousChatCategory()
        {
            PreviousChatCategory();
        }

        void IMultiplayerMenuTouch.NextChatItem()
        {
            NextChatItem();
        }

        void IMultiplayerMenuTouch.PreviousChatItem()
        {
            PreviousChatItem();
        }

        void IMultiplayerMenuTouch.CheckPing()
        {
            CheckCurrentPing();
        }

        void IMultiplayerMenuTouch.OpenGlobalChatHotkey()
        {
            OpenGlobalChatHotkey();
        }

        void IMultiplayerMenuTouch.OpenRoomChatHotkey()
        {
            OpenRoomChatHotkey();
        }

        void IMultiplayerMenuTouch.ToggleCommunicator()
        {
            ToggleCommunicator();
        }

        void IMultiplayerMenuTouch.ToggleCommunicatorVoiceActivation()
        {
            ToggleCommunicatorVoiceActivation();
        }

        void IMultiplayerMenuTouch.BeginCommunicatorFrequencyInput()
        {
            BeginCommunicatorFrequencyInput();
        }

        void IMultiplayerMenuTouch.AnnounceCommunicatorFrequency()
        {
            AnnounceCommunicatorFrequency();
        }

        string IMultiplayerRuntime.ResolvePlayerName(byte playerNumber)
        {
            return ResolvePlayerName(playerNumber);
        }

        void IMultiplayerRuntime.HandlePlayerRenamed(string newName)
        {
            HandlePlayerRenamedCore(newName);
        }

        uint IMultiplayerRuntime.GetCurrentRaceEffectiveGameRules()
        {
            return GetCurrentRaceEffectiveGameRules();
        }

        void IMultiplayerRuntime.HandleSideMessageDelivery(PacketSideMessage message)
        {
            ApplySideMessageDelivery(message);
        }

        void IMultiplayerRuntime.HandleSideMessageHistoryBegin(PacketSideMessageHistoryBegin begin)
        {
            ApplySideMessageHistoryBegin(begin);
        }

        void IMultiplayerRuntime.HandleSideMessageHistoryEnd(uint peerId)
        {
            ApplySideMessageHistoryEnd(peerId);
        }

        void IMultiplayerRuntime.HandleSideMessageDeleted(uint peerId, uint messageId)
        {
            ApplySideMessageDeleted(peerId, messageId);
        }

        void IMultiplayerRuntime.HandleSideMessageAttachmentProgress(PacketSideMessageAttachmentProgress progress)
        {
            if (progress != null)
                ApplySideMessageAttachmentProgress(progress);
        }

        void IMultiplayerRuntime.HandleSideMessageAttachmentChunk(PacketSideMessageAttachmentChunk chunk)
        {
            if (chunk != null)
                ApplySideMessageAttachmentChunk(chunk);
        }

        void IMultiplayerRuntime.HandleSideMessageAttachmentEnd(PacketSideMessageAttachmentEnd end)
        {
            if (end != null)
                ApplySideMessageAttachmentEnd(end);
        }

        void IMultiplayerRuntime.HandleSideMessageAttachmentCancel(PacketSideMessageAttachmentCancel cancel)
        {
            ApplySideMessageAttachmentCancel(cancel);
        }

        void IMultiplayerRuntime.HandleSideMessageSeenState(PacketSideMessageSeenState seen)
        {
            if (seen != null)
                ApplySideMessageSeen(seen.PeerId, seen.MessageId, seen.SeenUtcTicks);
        }
    }
}

