using System;

[Serializable]
public class MatchData
{
    public string matchId;

    public string result;
    public DateTime playTime;

    public PlayerData whitePlayer;
    public PlayerData blackPlayer;
}