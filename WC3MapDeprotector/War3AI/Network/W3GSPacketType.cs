namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Known Warcraft III Game Server (W3GS) packet message IDs.
    /// W3GS packets begin with magic byte 0xF7.
    /// </summary>
    public enum W3GSPacketType : byte
    {
        Unknown = 0x00,
        Ping = 0x01,
        SlotInfoJoin = 0x04,
        RejectJoin = 0x05,
        PlayerInfo = 0x06,
        PlayerLeft = 0x07,
        PlayerLoaded = 0x08,
        SlotInfo = 0x09,
        CountdownStart = 0x0A,
        CountdownEnd = 0x0B,
        GameOver = 0x0C,
        StartLag = 0x10,
        StopLag = 0x11,
        HostCounter = 0x12,
        PeerInfo = 0x15,
        GameLoaded = 0x17,
        CreateGameResult = 0x1C,
        ChatMessage = 0x1E,
        PauseGame = 0x22,
        ResumeGame = 0x23,
        SetTeam = 0x25,
        SetColor = 0x26,
        PongTournament = 0x26,
        SearchGame = 0x27,
        ChatOthers = 0x28,
        GameInfo = 0x2F,
        CreateGame = 0x30,
        RefreshGame = 0x31,
        Deassociate = 0x32,
        DropRequest = 0x33,
        DropPlayer = 0x35,
        MapCheck = 0x37,
        Pong = 0x42,
        Action = 0x48,
        MapSize = 0x51,
        MapPart = 0x53,
        MapPartOk = 0x54,
        MksSearchGame = 0x55,
        MksGameInfo = 0x56,
        SyncData = 0x60,
        SyncDataModern = 0x77
    }

    /// <summary>
    /// Chat target mode for W3GS Chat Message packets.
    /// </summary>
    public enum W3GSChatTarget : byte
    {
        All = 0x20,
        Allies = 0x21,
        Observers = 0x22,
        Private = 0x23
    }
}
