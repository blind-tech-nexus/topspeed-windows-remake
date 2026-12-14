using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TopSpeed.Menu;
using TopSpeed.Network;

using TopSpeed.Localization;
namespace TopSpeed.Core.Multiplayer
{
    internal sealed partial class MultiplayerCoordinator
    {
        public void StartServerDiscovery()
        {
            _connectionFlow.StartServerDiscovery();
        }

        internal void StartServerDiscoveryCore()
        {
            if (_state.Connection.DiscoveryTask != null && !_state.Connection.DiscoveryTask.IsCompleted)
                return;

            _speech.Speak(LocalizationService.Mark("Please wait. Scanning for servers on the local network."));
            var discoveryCts = _lifetime.BeginDiscoveryOperation();
            _lifetime.SetDiscoveryTask(Task.Run(async () =>
            {
                using var client = new DiscoveryClient();
                return await client.ScanAsync(ClientProtocol.DefaultDiscoveryPort, TimeSpan.FromSeconds(2), discoveryCts.Token);
            }, discoveryCts.Token));
        }

        private void HandleDiscoveryResult(IReadOnlyList<ServerInfo> servers)
        {
            if (servers == null || servers.Count == 0)
            {
                _speech.Speak(LocalizationService.Mark("No servers were found on the local network. You can enter an address manually."));
                return;
            }

            var items = new List<MenuItem>();
            foreach (var server in servers)
            {
                var info = server;
                var label = FormatDiscoveredServerLabel(info);
                items.Add(new MenuItem(label, MenuAction.None, onActivate: () => SelectDiscoveredServer(info), suppressPostActivateAnnouncement: true));
            }

            _menu.UpdateItems(MultiplayerMenuKeys.DiscoveredServers, items);
            _menu.Push(MultiplayerMenuKeys.DiscoveredServers);
        }

        // The server operator can name a server, so the local network list shows
        // that name instead of a raw address and port. The address is only used
        // when the server did not broadcast a name.
        private static string FormatDiscoveredServerLabel(ServerInfo info)
        {
            var name = (info.Name ?? string.Empty).Trim();
            var label = name.Length == 0
                ? $"{info.Address}:{info.Port}"
                : name;

            var players = LocalizationService.Format(
                LocalizationService.Mark("{0} of {1} players"),
                info.PlayerCount,
                info.MaxPlayers);

            var track = string.Empty;
            if (info.RaceStarted)
                track = LocalizationService.Translate(LocalizationService.Mark("race in progress"));
            else if (info.TrackSelected && !string.IsNullOrWhiteSpace(info.TrackName))
                track = LocalizationService.Format(
                    LocalizationService.Mark("track {0}"),
                    info.TrackName.Trim());

            if (string.IsNullOrWhiteSpace(track))
                return $"{label}, {players}";

            return $"{label}, {players}, {track}";
        }

        private void SelectDiscoveredServer(ServerInfo server)
        {
            _state.Connection.PendingServerAddress = server.Address.ToString();
            _state.Connection.PendingServerPort = server.Port;
            BeginCallSignInput();
        }
    }
}






