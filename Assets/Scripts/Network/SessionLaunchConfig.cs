using System;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace PlushWorld.Networking
{
    public enum SessionLaunchMode
    {
        Host = 0,
        Client = 1
    }

    public enum SessionTransportMode
    {
        Local = 0,
        Lan = 1,
        Relay = 2
    }

    /// <summary>
    /// Global persistent session flags (including Phone Party Mode where the PC acts purely as TV screen).
    /// </summary>
    public static class GameSessionConfig
    {
        public static bool IsPhonePartyMode { get; set; }
    }

    /// <summary>
    /// Static persistent launch intent shared between MainMenu and LobbyArena
    /// supporting Local (same PC), LAN (UDP Broadcast + direct IP), and Online P2P (UGS Relay + Lobby),
    /// with PlayerName persisted in PlayerPrefs ("PlayerName").
    /// </summary>
    public static class SessionLaunchConfig
    {
        public const string PlayerNamePrefsKey = "PlayerName";
        public const string DefaultPlayerName = "Player1";
        public const string DefaultIp = "127.0.0.1";
        public const ushort DefaultPort = 7777;
        public const int MaxPlayerNameLength = 16;

        public static SessionLaunchMode LaunchMode { get; private set; } = SessionLaunchMode.Host;
        public static SessionTransportMode TransportMode { get; private set; } = SessionTransportMode.Local;
        public static string TargetIp { get; private set; } = DefaultIp;
        public static ushort TargetPort { get; private set; } = DefaultPort;
        public static string SelectedRoomLabel { get; private set; } = string.Empty;
        public static string RelayJoinCode { get; private set; } = string.Empty;
        public static Allocation PendingHostAllocation { get; private set; }
        public static JoinAllocation PendingJoinAllocation { get; private set; }
        public static bool PendingAutoLaunch { get; set; } = true;

        public static event Action<string> OnPlayerNameChanged;

        public static string GetSavedPlayerName()
        {
            string stored = PlayerPrefs.GetString(PlayerNamePrefsKey, DefaultPlayerName);
            string clean = SanitizePlayerName(stored);
            OnlineSessionController.LocalPlayerName = clean;
            return clean;
        }

        public static string SavePlayerName(string rawName, bool saveToDisk = true)
        {
            string clean = SanitizePlayerName(rawName);
            OnlineSessionController.LocalPlayerName = clean;
            PlayerPrefs.SetString(PlayerNamePrefsKey, clean);
            if (saveToDisk)
            {
                PlayerPrefs.Save();
            }
            OnPlayerNameChanged?.Invoke(clean);
            return clean;
        }

        public static string SanitizePlayerName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return DefaultPlayerName;
            string trimmed = rawName.Trim();
            if (trimmed.Length > MaxPlayerNameLength)
            {
                trimmed = trimmed.Substring(0, MaxPlayerNameLength).Trim();
            }
            return string.IsNullOrEmpty(trimmed) ? DefaultPlayerName : trimmed;
        }

        public static void ClearRelayAllocations()
        {
            PendingHostAllocation = null;
            PendingJoinAllocation = null;
            RelayJoinCode = string.Empty;
        }

        public static void PrepareHost(ushort port = DefaultPort, string roomLabel = "")
        {
            GameSessionConfig.IsPhonePartyMode = false;
            GetSavedPlayerName();
            ClearRelayAllocations();
            LaunchMode = SessionLaunchMode.Host;
            TransportMode = SessionTransportMode.Local;
            TargetIp = DefaultIp;
            TargetPort = port > 0 ? port : DefaultPort;
            SelectedRoomLabel = roomLabel ?? string.Empty;
            PendingAutoLaunch = true;
            OnlineSessionController.PendingAutoHost = true;
        }

        public static void PreparePhonePartyHost(ushort port = DefaultPort)
        {
            GetSavedPlayerName();
            ClearRelayAllocations();
            GameSessionConfig.IsPhonePartyMode = true;
            LaunchMode = SessionLaunchMode.Host;
            TransportMode = SessionTransportMode.Local;
            TargetIp = DefaultIp;
            TargetPort = port > 0 ? port : DefaultPort;
            SelectedRoomLabel = "Modo Festa (Telemóveis)";
            PendingAutoLaunch = true;
            OnlineSessionController.PendingAutoHost = true;
        }

        public static void PrepareLanHost(ushort port = DefaultPort, string roomLabel = "")
        {
            GameSessionConfig.IsPhonePartyMode = false;
            GetSavedPlayerName();
            ClearRelayAllocations();
            LaunchMode = SessionLaunchMode.Host;
            TransportMode = SessionTransportMode.Lan;
            TargetIp = DefaultIp;
            TargetPort = port > 0 ? port : DefaultPort;
            SelectedRoomLabel = roomLabel ?? string.Empty;
            PendingAutoLaunch = true;
            OnlineSessionController.PendingAutoHost = true;
        }

        public static void PrepareLanClient(string ipOrAddress, ushort port = DefaultPort, string roomLabel = "")
        {
            GameSessionConfig.IsPhonePartyMode = false;
            GetSavedPlayerName();
            ClearRelayAllocations();
            LaunchMode = SessionLaunchMode.Client;
            TransportMode = SessionTransportMode.Lan;
            ParseEndpoint(ipOrAddress, port, out string parsedIp, out ushort parsedPort);
            TargetIp = parsedIp;
            TargetPort = parsedPort;
            SelectedRoomLabel = roomLabel ?? string.Empty;
            PendingAutoLaunch = true;
            OnlineSessionController.PendingAutoHost = false;
        }

        public static void PrepareClient(string ipOrAddress, ushort port = DefaultPort, string roomLabel = "")
        {
            PrepareLanClient(ipOrAddress, port, roomLabel);
        }

        public static void PrepareRelayHost(Allocation hostAllocation, string joinCode, string roomLabel = "")
        {
            GetSavedPlayerName();
            LaunchMode = SessionLaunchMode.Host;
            TransportMode = SessionTransportMode.Relay;
            PendingHostAllocation = hostAllocation;
            PendingJoinAllocation = null;
            RelayJoinCode = joinCode ?? string.Empty;
            SelectedRoomLabel = roomLabel ?? string.Empty;
            PendingAutoLaunch = true;
            OnlineSessionController.PendingAutoHost = true;
        }

        public static void PrepareRelayClient(JoinAllocation joinAllocation, string joinCode, string roomLabel = "")
        {
            GetSavedPlayerName();
            LaunchMode = SessionLaunchMode.Client;
            TransportMode = SessionTransportMode.Relay;
            PendingHostAllocation = null;
            PendingJoinAllocation = joinAllocation;
            RelayJoinCode = joinCode ?? string.Empty;
            SelectedRoomLabel = roomLabel ?? string.Empty;
            PendingAutoLaunch = true;
            OnlineSessionController.PendingAutoHost = false;
        }

        private static void ParseEndpoint(string raw, ushort fallbackPort, out string ip, out ushort port)
        {
            ip = DefaultIp;
            port = fallbackPort > 0 ? fallbackPort : DefaultPort;

            if (string.IsNullOrWhiteSpace(raw)) return;
            string trimmed = raw.Trim();

            int colon = trimmed.LastIndexOf(':');
            if (colon > 0 && colon < trimmed.Length - 1)
            {
                string hostPart = trimmed.Substring(0, colon).Trim();
                string portPart = trimmed.Substring(colon + 1).Trim();
                if (ushort.TryParse(portPart, out ushort parsedPort) && parsedPort > 0)
                {
                    port = parsedPort;
                }
                trimmed = hostPart;
            }

            if (System.Net.IPAddress.TryParse(trimmed, out _) ||
                string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                ip = string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase) ? DefaultIp : trimmed;
            }
        }
    }
}
