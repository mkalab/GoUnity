using System;

[Serializable]
public class MatchFoundData
{
    public string matchId, room, color;
    public int boardSize;
    public OpponentInfo opponent;
    public TimeConfig time;
}

// GoQuest-style: quỹ cố định + cộng 1s mỗi nước
[Serializable]
public class TimeConfig
{
    public int mainTimeSeconds;   // 180 / 300 / 420 theo board size
    public int incrementSeconds;  // 1
}

[Serializable] public class JoinQueuePayload { public int boardSize; }