using Npgsql;

namespace VectorType.Server.Services;

public record EndlessHighScoreRecord(int HighScore, decimal Wpm, DateTimeOffset UpdatedAt);

public record EndlessHighScoreUpdateResult(bool IsNewRecord, int HighScore, decimal Wpm, DateTimeOffset UpdatedAt);

public class EndlessHighScoreRepository
{
    private const int DefaultSeedScore = 12500;
    private const decimal DefaultSeedWpm = 64.0m;

    private readonly string? _connectionString;
    private readonly ILogger<EndlessHighScoreRepository> _logger;
    private readonly object _fallbackLock = new();
    private EndlessHighScoreRecord _fallbackRecord = new(DefaultSeedScore, DefaultSeedWpm, DateTimeOffset.UtcNow);

    public EndlessHighScoreRepository(IConfiguration configuration, ILogger<EndlessHighScoreRepository> logger)
    {
        _logger = logger;
        var databaseUrl = configuration["DATABASE_URL"] ?? Environment.GetEnvironmentVariable("DATABASE_URL");
        _connectionString = ParseDatabaseUrl(databaseUrl);

        if (_connectionString is null)
        {
            _logger.LogWarning("DATABASE_URL is not set. Using in-memory fallback for Endless high score.");
        }
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        if (_connectionString is null)
        {
            return;
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        const string createTableSql = """
            CREATE TABLE IF NOT EXISTS endless_highscore (
                id INT PRIMARY KEY,
                high_score INT NOT NULL,
                wpm DECIMAL(5,1) NOT NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            """;

        await using (var createCmd = new NpgsqlCommand(createTableSql, conn))
        {
            await createCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string seedSql = """
            INSERT INTO endless_highscore (id, high_score, wpm, updated_at)
            SELECT 1, @score, @wpm, NOW()
            WHERE NOT EXISTS (SELECT 1 FROM endless_highscore);
            """;

        await using var seedCmd = new NpgsqlCommand(seedSql, conn);
        seedCmd.Parameters.AddWithValue("score", DefaultSeedScore);
        seedCmd.Parameters.AddWithValue("wpm", DefaultSeedWpm);
        await seedCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<EndlessHighScoreRecord> GetEndlessHighScoreAsync(CancellationToken cancellationToken = default)
    {
        if (_connectionString is null)
        {
            lock (_fallbackLock)
            {
                return _fallbackRecord;
            }
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        const string sql = """
            SELECT high_score, wpm, updated_at
            FROM endless_highscore
            ORDER BY id
            LIMIT 1;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (await reader.ReadAsync(cancellationToken))
        {
            return new EndlessHighScoreRecord(
                reader.GetInt32(0),
                reader.GetDecimal(1),
                reader.GetFieldValue<DateTimeOffset>(2));
        }

        return new EndlessHighScoreRecord(DefaultSeedScore, DefaultSeedWpm, DateTimeOffset.UtcNow);
    }

    public async Task<EndlessHighScoreUpdateResult> TryUpdateEndlessHighScoreAsync(
        int score,
        decimal wpm,
        CancellationToken cancellationToken = default)
    {
        var clampedWpm = Math.Round(Math.Clamp(wpm, 0m, 300m), 1);

        if (_connectionString is null)
        {
            lock (_fallbackLock)
            {
                if (score > _fallbackRecord.HighScore)
                {
                    _fallbackRecord = new EndlessHighScoreRecord(score, clampedWpm, DateTimeOffset.UtcNow);
                    return new EndlessHighScoreUpdateResult(true, _fallbackRecord.HighScore, _fallbackRecord.Wpm, _fallbackRecord.UpdatedAt);
                }

                return new EndlessHighScoreUpdateResult(false, _fallbackRecord.HighScore, _fallbackRecord.Wpm, _fallbackRecord.UpdatedAt);
            }
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        const string updateSql = """
            UPDATE endless_highscore
            SET high_score = @score,
                wpm = @wpm,
                updated_at = NOW()
            WHERE high_score < @score
            RETURNING high_score, wpm, updated_at;
            """;

        await using (var cmd = new NpgsqlCommand(updateSql, conn))
        {
            cmd.Parameters.AddWithValue("score", score);
            cmd.Parameters.AddWithValue("wpm", clampedWpm);

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return new EndlessHighScoreUpdateResult(
                    true,
                    reader.GetInt32(0),
                    reader.GetDecimal(1),
                    reader.GetFieldValue<DateTimeOffset>(2));
            }
        }

        var current = await GetEndlessHighScoreAsync(cancellationToken);
        return new EndlessHighScoreUpdateResult(false, current.HighScore, current.Wpm, current.UpdatedAt);
    }

    private static string? ParseDatabaseUrl(string? databaseUrl)
    {
        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            return null;
        }

        if (!databaseUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !databaseUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            // Already a standard Npgsql connection string
            return databaseUrl;
        }

        var uri = new Uri(databaseUrl);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty;
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Username = username,
            Password = password,
            Database = uri.AbsolutePath.TrimStart('/'),
            SslMode = SslMode.Prefer,
            TrustServerCertificate = true
        };

        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                if (kv.Length == 2 && kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                {
                    if (Enum.TryParse<SslMode>(kv[1], ignoreCase: true, out var parsedMode))
                    {
                        builder.SslMode = parsedMode;
                    }
                }
            }
        }

        return builder.ConnectionString;
    }
}
