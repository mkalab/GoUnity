using System.Data;
using Npgsql;

namespace GoServer.Data;

public class Database(IConfiguration config)
{
    private readonly string _conn = config.GetConnectionString("DefaultConnection")!;
    public IDbConnection Open() => new NpgsqlConnection(_conn);
}