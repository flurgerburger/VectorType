namespace VectorType.Models;

public record EndlessHighScore(int HighScore, decimal Wpm, DateTimeOffset UpdatedAt);

public record EndlessHighScoreUpdateResult(bool IsNewRecord, int HighScore, decimal Wpm, DateTimeOffset UpdatedAt);
