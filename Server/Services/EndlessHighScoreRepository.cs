using Npgsql;

namespace VectorType.Server.Services;

public record LeaderboardEntry(int Rank, string PlayerName, int Score, decimal Wpm, int WavesCleared, DateTimeOffset CreatedAt);

public record LeaderboardSubmitResult(bool MadeLeaderboard, int? Rank, IReadOnlyList<LeaderboardEntry> Entries);

public class EndlessHighScoreRepository
{
    private const int MaxEntries = 5;
    public const int MaxPlayerNameLength = 24;

    private static readonly (string Name, int Score, decimal Wpm, int WavesCleared)[] SeedEntries =
    [
        ("vex", 4800, 58.0m, 8),
        ("null", 3600, 52.0m, 6),
        ("kestrel", 2500, 46.0m, 5),
        ("zero", 1600, 40.0m, 3),
        ("echo", 900, 34.0m, 2)
    ];

    private readonly string? _connectionString;
    private readonly ILogger<EndlessHighScoreRepository> _logger;
    private readonly object _fallbackLock = new();
    private readonly List<(string PlayerName, int Score, decimal Wpm, int WavesCleared, DateTimeOffset CreatedAt)> _fallbackEntries;

    public EndlessHighScoreRepository(IConfiguration configuration, ILogger<EndlessHighScoreRepository> logger)
    {
        _logger = logger;
        var databaseUrl = configuration["DATABASE_URL"] ?? Environment.GetEnvironmentVariable("DATABASE_URL");
        _connectionString = ParseDatabaseUrl(databaseUrl);

        var now = DateTimeOffset.UtcNow;
        _fallbackEntries = SeedEntries
            .Select((e, i) => (e.Name, e.Score, e.Wpm, e.WavesCleared, now.AddMinutes(-(i + 1) * 15)))
            .ToList();

        if (_connectionString is null)
        {
            _logger.LogWarning("DATABASE_URL is not set. Using in-memory fallback for Endless leaderboard.");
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

        // Reset legacy leaderboard table that predates the waves_cleared column
        const string legacyCheckSql = """
            SELECT EXISTS (
                SELECT 1 FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name = 'endless_leaderboard'
            ) AND NOT EXISTS (
                SELECT 1 FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = 'endless_leaderboard' AND column_name = 'waves_cleared'
            );
            """;

        await using (var legacyCmd = new NpgsqlCommand(legacyCheckSql, conn))
        {
            if (Convert.ToBoolean(await legacyCmd.ExecuteScalarAsync(cancellationToken)))
            {
                await using var dropCmd = new NpgsqlCommand("DROP TABLE endless_leaderboard;", conn);
                await dropCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        const string createTableSql = """
            CREATE TABLE IF NOT EXISTS endless_leaderboard (
                id SERIAL PRIMARY KEY,
                player_name VARCHAR(24) NOT NULL,
                score INT NOT NULL,
                wpm DECIMAL(5,1) NOT NULL,
                waves_cleared INT NOT NULL DEFAULT 0,
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            """;

        await using (var createCmd = new NpgsqlCommand(createTableSql, conn))
        {
            await createCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        const string countSql = "SELECT COUNT(*) FROM endless_leaderboard;";
        await using var countCmd = new NpgsqlCommand(countSql, conn);
        var count = Convert.ToInt64(await countCmd.ExecuteScalarAsync(cancellationToken));

        if (count == 0)
        {
            const string insertSql = """
                INSERT INTO endless_leaderboard (player_name, score, wpm, waves_cleared, created_at)
                VALUES (@name, @score, @wpm, @waves, NOW());
                """;

            foreach (var entry in SeedEntries)
            {
                await using var insertCmd = new NpgsqlCommand(insertSql, conn);
                insertCmd.Parameters.AddWithValue("name", entry.Name);
                insertCmd.Parameters.AddWithValue("score", entry.Score);
                insertCmd.Parameters.AddWithValue("wpm", entry.Wpm);
                insertCmd.Parameters.AddWithValue("waves", entry.WavesCleared);
                await insertCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }
    }

    public async Task<IReadOnlyList<LeaderboardEntry>> GetTopEntriesAsync(CancellationToken cancellationToken = default)
    {
        if (_connectionString is null)
        {
            lock (_fallbackLock)
            {
                return BuildRankedEntries(_fallbackEntries);
            }
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        return await FetchTopEntriesFromDbAsync(conn, cancellationToken);
    }

    public async Task<LeaderboardSubmitResult> TrySubmitScoreAsync(
        string? playerName,
        int score,
        decimal wpm,
        int wavesCleared,
        CancellationToken cancellationToken = default)
    {
        var safeName = SanitizeName(playerName);
        var clampedWpm = Math.Round(Math.Clamp(wpm, 0m, 300m), 1);
        var safeWaves = Math.Max(0, wavesCleared);

        if (_connectionString is null)
        {
            lock (_fallbackLock)
            {
                var now = DateTimeOffset.UtcNow;
                var candidate = (PlayerName: safeName, Score: score, Wpm: clampedWpm, WavesCleared: safeWaves, CreatedAt: now);
                _fallbackEntries.Add(candidate);
                _fallbackEntries.Sort((a, b) =>
                {
                    int cmp = b.Score.CompareTo(a.Score);
                    return cmp != 0 ? cmp : a.CreatedAt.CompareTo(b.CreatedAt);
                });

                if (_fallbackEntries.Count > MaxEntries)
                {
                    _fallbackEntries.RemoveRange(MaxEntries, _fallbackEntries.Count - MaxEntries);
                }

                var ranked = BuildRankedEntries(_fallbackEntries);
                var insertedRank = ranked.FirstOrDefault(e => e.CreatedAt == now && e.Score == score && e.PlayerName == safeName)?.Rank;
                return new LeaderboardSubmitResult(insertedRank.HasValue, insertedRank, ranked);
            }
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        const string insertSql = """
            INSERT INTO endless_leaderboard (player_name, score, wpm, waves_cleared, created_at)
            VALUES (@name, @score, @wpm, @waves, NOW())
            RETURNING id;
            """;

        int insertedId;
        await using (var insertCmd = new NpgsqlCommand(insertSql, conn))
        {
            insertCmd.Parameters.AddWithValue("name", safeName);
            insertCmd.Parameters.AddWithValue("score", score);
            insertCmd.Parameters.AddWithValue("wpm", clampedWpm);
            insertCmd.Parameters.AddWithValue("waves", safeWaves);
            insertedId = Convert.ToInt32(await insertCmd.ExecuteScalarAsync(cancellationToken));
        }

        const string topIdsSql = """
            SELECT id, player_name, score, wpm, waves_cleared, created_at
            FROM endless_leaderboard
            ORDER BY score DESC, created_at ASC
            LIMIT @limit;
            """;

        var entries = new List<LeaderboardEntry>();
        var keepIds = new List<int>();
        int? rank = null;

        await using (var topCmd = new NpgsqlCommand(topIdsSql, conn))
        {
            topCmd.Parameters.AddWithValue("limit", MaxEntries);
            await using var reader = await topCmd.ExecuteReaderAsync(cancellationToken);
            int index = 1;
            while (await reader.ReadAsync(cancellationToken))
            {
                int id = reader.GetInt32(0);
                keepIds.Add(id);
                if (id == insertedId)
                {
                    rank = index;
                }

                entries.Add(new LeaderboardEntry(
                    index,
                    reader.GetString(1),
                    reader.GetInt32(2),
                    reader.GetDecimal(3),
                    reader.GetInt32(4),
                    reader.GetFieldValue<DateTimeOffset>(5)));
                index++;
            }
        }

        if (keepIds.Count > 0)
        {
            const string pruneSql = "DELETE FROM endless_leaderboard WHERE id <> ALL(@ids);";
            await using var pruneCmd = new NpgsqlCommand(pruneSql, conn);
            pruneCmd.Parameters.AddWithValue("ids", keepIds.ToArray());
            await pruneCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        return new LeaderboardSubmitResult(rank.HasValue, rank, entries);
    }

    public async Task<LeaderboardSubmitResult> UpdatePlayerNameAsync(
        DateTimeOffset createdAt,
        int score,
        string? playerName,
        CancellationToken cancellationToken = default)
    {
        var safeName = SanitizeName(playerName);

        if (_connectionString is null)
        {
            lock (_fallbackLock)
            {
                int idx = _fallbackEntries.FindIndex(e =>
                    e.Score == score && Math.Abs((e.CreatedAt - createdAt).TotalMilliseconds) < 1000);

                if (idx >= 0)
                {
                    var existing = _fallbackEntries[idx];
                    _fallbackEntries[idx] = (safeName, existing.Score, existing.Wpm, existing.WavesCleared, existing.CreatedAt);
                }

                var ranked = BuildRankedEntries(_fallbackEntries);
                var updatedRank = idx >= 0
                    ? ranked.FirstOrDefault(e => e.Score == score && Math.Abs((e.CreatedAt - createdAt).TotalMilliseconds) < 1000)?.Rank
                    : null;
                return new LeaderboardSubmitResult(updatedRank.HasValue, updatedRank, ranked);
            }
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        const string updateSql = """
            UPDATE endless_leaderboard
            SET player_name = @name
            WHERE id = (
                SELECT id
                FROM endless_leaderboard
                WHERE score = @score
                  AND ABS(EXTRACT(EPOCH FROM (created_at - @createdAt))) < 1.0
                ORDER BY ABS(EXTRACT(EPOCH FROM (created_at - @createdAt))) ASC
                LIMIT 1
            )
            RETURNING id;
            """;

        int? updatedId = null;
        await using (var updateCmd = new NpgsqlCommand(updateSql, conn))
        {
            updateCmd.Parameters.AddWithValue("name", safeName);
            updateCmd.Parameters.AddWithValue("score", score);
            updateCmd.Parameters.AddWithValue("createdAt", createdAt);
            var scalar = await updateCmd.ExecuteScalarAsync(cancellationToken);
            if (scalar is not null && scalar is not DBNull)
            {
                updatedId = Convert.ToInt32(scalar);
            }
        }

        const string topSql = """
            SELECT id, player_name, score, wpm, waves_cleared, created_at
            FROM endless_leaderboard
            ORDER BY score DESC, created_at ASC
            LIMIT @limit;
            """;

        var entries = new List<LeaderboardEntry>();
        int? rank = null;

        await using (var topCmd = new NpgsqlCommand(topSql, conn))
        {
            topCmd.Parameters.AddWithValue("limit", MaxEntries);
            await using var reader = await topCmd.ExecuteReaderAsync(cancellationToken);
            int index = 1;
            while (await reader.ReadAsync(cancellationToken))
            {
                int id = reader.GetInt32(0);
                if (updatedId.HasValue && id == updatedId.Value)
                {
                    rank = index;
                }

                entries.Add(new LeaderboardEntry(
                    index,
                    reader.GetString(1),
                    reader.GetInt32(2),
                    reader.GetDecimal(3),
                    reader.GetInt32(4),
                    reader.GetFieldValue<DateTimeOffset>(5)));
                index++;
            }
        }

        return new LeaderboardSubmitResult(rank.HasValue, rank, entries);
    }

    private static async Task<IReadOnlyList<LeaderboardEntry>> FetchTopEntriesFromDbAsync(
        NpgsqlConnection conn,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT player_name, score, wpm, waves_cleared, created_at
            FROM endless_leaderboard
            ORDER BY score DESC, created_at ASC
            LIMIT @limit;
            """;

        var entries = new List<LeaderboardEntry>();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limit", MaxEntries);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

        int rank = 1;
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new LeaderboardEntry(
                rank++,
                reader.GetString(0),
                reader.GetInt32(1),
                reader.GetDecimal(2),
                reader.GetInt32(3),
                reader.GetFieldValue<DateTimeOffset>(4)));
        }

        return entries;
    }

    private static IReadOnlyList<LeaderboardEntry> BuildRankedEntries(
        IEnumerable<(string PlayerName, int Score, decimal Wpm, int WavesCleared, DateTimeOffset CreatedAt)> source)
    {
        return source
            .OrderByDescending(e => e.Score)
            .ThenBy(e => e.CreatedAt)
            .Take(MaxEntries)
            .Select((e, i) => new LeaderboardEntry(i + 1, e.PlayerName, e.Score, e.Wpm, e.WavesCleared, e.CreatedAt))
            .ToList();
    }

    private static string SanitizeName(string? playerName)
    {
        var trimmed = (playerName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return "anon";
        }

        return trimmed.Length > MaxPlayerNameLength ? trimmed[..MaxPlayerNameLength] : trimmed;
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
