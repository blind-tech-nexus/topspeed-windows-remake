namespace TopSpeed.Protocol
{
    // Edit release versioning values here (client/server app builds).
    public static class ReleaseVersionInfo
    {
        // Client release version used by updater checks and release packaging.
        public const ushort ClientYear = 2026;
        public const byte ClientMonth = 8;
        public const byte ClientDay = 29;
        public const byte ClientRevision = 1;

        // Server release version used by updater checks and packaging.
        public const ushort ServerYear = 2026;
        public const byte ServerMonth = 11;
        public const byte ServerDay = 19;
        public const byte ServerRevision = 1;
    }

    // Edit protocol compatibility values here (network handshake only).
    public static class ProtocolVersionInfo
    {
        // Packet envelope version (header byte). Only changes when the frame layout itself changes;
        // new commands and event kinds ride on the negotiated version below, so that an outdated
        // client still reaches the handshake and is told to update instead of being dropped as a
        // malformed frame.
        public const byte PacketVersion = 0x20;

        // Current protocol implementation version (year.month.day.revision).
        // Raised for room host control (join approval, room rename).
        public const ushort CurrentYear = 2026;
        public const byte CurrentMonth = 12;
        public const byte CurrentDay = 6;
        public const byte CurrentRevision = 1;

        // Client supported protocol range (explicit values by design).
        // Minimum raised with the current version: older clients do not implement room host
        // approval, so they would either never answer a join request or wait on one forever.
        public const ushort ClientMinYear = 2026;
        public const byte ClientMinMonth = 12;
        public const byte ClientMinDay = 6;
        public const byte ClientMinRevision = 1;
        public const ushort ClientMaxYear = 2026;
        public const byte ClientMaxMonth = 12;
        public const byte ClientMaxDay = 6;
        public const byte ClientMaxRevision = 1;

        // Server supported protocol range (explicit values by design).
        public const ushort ServerMinYear = 2026;
        public const byte ServerMinMonth = 12;
        public const byte ServerMinDay = 6;
        public const byte ServerMinRevision = 1;
        public const ushort ServerMaxYear = 2026;
        public const byte ServerMaxMonth = 12;
        public const byte ServerMaxDay = 6;
        public const byte ServerMaxRevision = 1;
    }
}
