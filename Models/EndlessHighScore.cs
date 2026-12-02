namespace VectorType.Models;

public record LeaderboardEntry(int Rank, string PlayerName, int Score, decimal Wpm, int WavesCleared, DateTimeOffset CreatedAt);

public record LeaderboardSubmitResult(bool MadeLeaderboard, int? Rank, IReadOnlyList<LeaderboardEntry> Entries);
