using Dapper;
using GoServer.Data;

namespace GoServer.Hubs
{
    public class MatchRepository(Database db)
    {
        public async Task CreateMatchAsync(Guid matchId, Guid blackId, Guid whiteId,
                                            int boardSize, int mainTimeSeconds, int incrementSeconds)
        {
            using var conn = db.Open();
            await conn.ExecuteAsync(
                """
                INSERT INTO matches (id, black_player_id, white_player_id, board_size, 
                                        main_time_seconds, increment_seconds)
                VALUES (@Id, @Black, @White, @BoardSize, @MainTime, @Inc)
                """,
                new
                {
                    Id = matchId,
                    Black = blackId,
                    White = whiteId,
                    BoardSize = boardSize,
                    MainTime = mainTimeSeconds,
                    Inc = incrementSeconds
                });
        }

        public async Task SaveMoveAsync(Guid matchId, int moveNumber, bool isBlack,
                                            int col, int row, long blackMainMs, long whiteMainMs)
        {
            using var conn = db.Open();
            await conn.ExecuteAsync(
                """
                INSERT INTO moves (match_id, move_number, is_black, col, "row",
                                    black_time_left, white_time_left)
                VALUES (@MatchId, @MoveNumber, @IsBlack, @Col, @Row, @BlackMs, @WhiteMs)
                """,
                new
                {
                    MatchId = matchId,
                    MoveNumber = moveNumber,
                    IsBlack = isBlack,
                    BlackMs = blackMainMs / 1000.0,
                    WhiteMs = whiteMainMs / 1000.0

                });
        }

        public async Task SavePassAsync(Guid matchId, int moveNumber, bool isBlack,
                                        long blackMainMs, long whiteMainMs)
        {
            using var conn = db.Open();
            await conn.ExecuteAsync(
                """
                INSERT INTO moves (match_id, move_number, is_black, is_pass,
                                    black_time_left, white_time_left)
                VALUES (@MatchId, @MoveNumber, @IsBlack, true, @BlackMs, @WhiteMs)
                """,
                new
                {
                    MatchId = matchId,
                    MoveNumber = moveNumber,
                    IsBlack = isBlack,
                    BlackMs = blackMainMs / 1000.0,
                    WhiteMs = whiteMainMs / 1000.0
                });
        }

        public async Task FinishMatchAsync(Guid matchId, string result, Guid? winnerId)
        {
            using var conn = db.Open();
            await conn.ExecuteAsync(
                """
                UPDATE matches
                SET 
                    status='finished',
                    result=@Result,
                    winner_id=@WinnerId,
                    ended_at=NOW()
                WHERE id=@Id
                """,
                new { Id = matchId, Result = result, WinnerId = winnerId });
        }
    }
}