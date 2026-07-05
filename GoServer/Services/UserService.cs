using System.Security.Cryptography;
using System.Text;
using Dapper;
using GoServer.Data;
using GoServer.Models;
using Npgsql;

namespace GoServer.Services;

public class UserService(Database db)
{
    // Bỏ ký tự dễ nhầm: I, O, 0, 1 — 32 ký tự, chia hết 256 nên không bias
    private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // ── Tạo tài khoản mới (lần đầu mở app) ───────────────────────
    public async Task<(PlayerDto Player, string Passcode)> CreateAccountAsync(string username)
    {
        using var conn = db.Open();

        var exists = await conn.QueryFirstOrDefaultAsync<int?>(
            "SELECT 1 FROM users WHERE username = @Username", new { Username = username });
        if (exists == 1)
            throw new UsernameTakenException();

        var id = Guid.NewGuid();
        var code = GenerateRandomCode();
        var hash = HashRecoveryCode(code);

        try
        {
            await conn.ExecuteAsync(
                """
            INSERT INTO users (id, username, rating, wins, losses, draws, avatar_id,
                               recovery_code_hash, recovery_code_created_at)
            VALUES (@Id, @Username, 750, 0, 0, 0, 1, @Hash, NOW())
            """,
                new { Id = id, Username = username, Hash = hash });
        }
        catch (PostgresException ex) when (ex.SqlState == "23505") // unique violation — race condition hiếm
        {
            throw new UsernameTakenException();
        }

        // Đây là LẦN DUY NHẤT server trả passcode dạng plaintext
        return (new PlayerDto(id, username, 750, AvatarId: 1), FormatCode(code));
    }

    public async Task UpdateAvatarAsync(Guid userId, int avatarId)
    {
        // avatarId hợp lệ theo constraint DB: 1–30
        if (avatarId < 1 || avatarId > 30)
            throw new ArgumentOutOfRangeException(nameof(avatarId), "avatarId phải từ 1 đến 30");

        using var conn = db.Open();
        var affected = await conn.ExecuteAsync(
            "UPDATE users SET avatar_id = @AvatarId WHERE id = @Id",
            new { AvatarId = avatarId, Id = userId });

        if (affected == 0)
            throw new InvalidOperationException("Tài khoản không tồn tại");
    }

    // ── Lấy profile theo UserId ───────────────────────────────────
    public async Task<PlayerDto?> GetByIdAsync(Guid id)
    {
        using var conn = db.Open();
        return await conn.QueryFirstOrDefaultAsync<PlayerDto>(
            // Thêm ::int vào sau avatar_id
            "SELECT id, username, rating, avatar_id::int AS AvatarId FROM users WHERE id = @Id",
            new { Id = id });
    }

    // ── Kiểm tra UserId có tồn tại (dùng để xác thực WebSocket) ───
    public async Task<bool> ValidateUserIdAsync(Guid userId)
    {
        using var conn = db.Open();
        var exists = await conn.QueryFirstOrDefaultAsync<int?>(
            "SELECT 1 FROM users WHERE id = @Id", new { Id = userId });
        return exists == 1;
    }

    // ── Sinh Recovery Code mới — mã cũ tự động hết hiệu lực ───────
    public async Task<string> GenerateRecoveryCodeAsync(Guid userId)
    {
        var code = GenerateRandomCode();
        var hash = HashRecoveryCode(code);

        using var conn = db.Open();
        var affected = await conn.ExecuteAsync(
            """
        UPDATE users
        SET recovery_code_hash = @Hash, recovery_code_created_at = NOW()
        WHERE id = @Id
        """,
            new { Hash = hash, Id = userId });

        if (affected == 0) throw new InvalidOperationException("Tài khoản không tồn tại");
        return FormatCode(code);
    }

    // ── Helper format hiển thị (tách dùng chung cho cả 2 nơi trên) ────
    private static string FormatCode(string raw) =>
        string.Join("-", Enumerable.Range(0, 4).Select(i => raw.Substring(i * 4, 4)));

    // ── Khôi phục tài khoản bằng Recovery Code ────────────────────
    public async Task<PlayerDto?> RecoverAccountAsync(string recoveryCode)
    {
        var hash = HashRecoveryCode(recoveryCode);

        using var conn = db.Open();
        return await conn.QueryFirstOrDefaultAsync<PlayerDto>(
            // Thêm ::int vào sau avatar_id
            "SELECT id, username, rating, avatar_id::int AS AvatarId FROM users WHERE recovery_code_hash = @Hash",
            new { Hash = hash });
    }

    // ── Helpers ────────────────────────────────────────────────────
    private static string GenerateRandomCode(int length = 16) // ← sửa từ 10 thành 16
    {
        var bytes = new byte[length];
        RandomNumberGenerator.Fill(bytes);
        var sb = new StringBuilder(length);
        foreach (var b in bytes)
            sb.Append(CodeChars[b % CodeChars.Length]);
        return sb.ToString();
    }

    private static string HashRecoveryCode(string code)
    {
        // Bỏ dấu gạch ngang/khoảng trắng người dùng có thể gõ vào, chuẩn hóa hoa
        var normalized = code.Replace("-", "").Replace(" ", "").ToUpperInvariant();
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes); // 64 ký tự hex, viết hoa
    }
}

public class UsernameTakenException : Exception
{
    public UsernameTakenException() : base("Username đã tồn tại") { }
}