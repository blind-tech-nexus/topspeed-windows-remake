using System.Collections.Generic;
using TopSpeed.Localization;
using TopSpeed.Network;
using TopSpeed.Protocol;

namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        public void HandleProtocolMessage(PacketProtocolMessage message)
        {
            _chatFlow.HandleProtocolMessage(message);
        }

        internal void HandleProtocolMessageCore(PacketProtocolMessage message)
        {
            if (message == null)
                return;

            var effects = new List<PacketEffect>();

            // A pending join ends as soon as the server answers with anything other
            // than success; the answer itself is announced below.
            if (message.Code == ProtocolMessageCode.RoomJoinDeclined
                || message.Code == ProtocolMessageCode.Failed
                || message.Code == ProtocolMessageCode.RoomFull
                || message.Code == ProtocolMessageCode.RoomNotFound
                || message.Code == ProtocolMessageCode.NotInRoom)
            {
                CloseJoinPendingDialog();
            }

            if (_state.RoomDrafts.RoomTrackTypeOpenPending && message.Code == ProtocolMessageCode.Failed)
            {
                _state.RoomDrafts.RoomTrackTypeOpenPending = false;
                var authoritativeFlags = NormalizeRoomOptionsGameRulesFlags(_state.Rooms.CurrentRoom.GameRulesFlags);
                _state.RoomDrafts.RoomOptionsGameRulesFlags = authoritativeFlags;
                _state.RoomDrafts.RoomOptionsAppliedGameRulesFlags = authoritativeFlags;
                effects.Add(PacketEffect.RebuildRoomOptions());
                effects.Add(PacketEffect.RebuildRoomGameRules());
            }

            var localizedMessage = string.IsNullOrWhiteSpace(message.Message)
                ? string.Empty
                : LocalizationService.Translate(message.Message);

            AddProtocolMessageEffects(message, localizedMessage, effects);

            // The decline owns its own dialog, which already announces the text; speaking it again
            // here would read the message twice.
            if (!string.IsNullOrWhiteSpace(localizedMessage) && message.Code != ProtocolMessageCode.RoomJoinDeclined)
                effects.Add(PacketEffect.Speak(localizedMessage));

            DispatchPacketEffects(effects);
        }

        private static void AddProtocolMessageEffects(PacketProtocolMessage message, string localizedMessage, List<PacketEffect> effects)
        {
            switch (message.Code)
            {
                case ProtocolMessageCode.ServerPlayerConnected:
                    effects.Add(PacketEffect.PlaySound("online.ogg"));
                    effects.Add(PacketEffect.AddConnectionHistory(localizedMessage));
                    break;

                case ProtocolMessageCode.ServerPlayerDisconnected:
                    effects.Add(PacketEffect.PlaySound("offline.ogg"));
                    effects.Add(PacketEffect.AddConnectionHistory(localizedMessage));
                    break;

                case ProtocolMessageCode.Chat:
                    effects.Add(PacketEffect.PlaySound("chat.ogg"));
                    effects.Add(PacketEffect.AddGlobalChatHistory(localizedMessage));
                    break;

                case ProtocolMessageCode.RoomChat:
                    effects.Add(PacketEffect.PlaySound("room_chat.ogg"));
                    effects.Add(PacketEffect.AddRoomChatHistory(localizedMessage));
                    break;

                case ProtocolMessageCode.RoomJoinDeclined:
                    effects.Add(PacketEffect.ShowJoinDeclinedDialog(localizedMessage));
                    break;

                default:
                    effects.Add(PacketEffect.AddRoomEventHistory(localizedMessage));
                    break;
            }
        }
    }
}

