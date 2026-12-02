using System.Net.Http.Json;
using VectorType.Models;

namespace VectorType.Services;

public class EndlessHighScoreService
{
    private readonly HttpClient _http;

    public string PlayerName { get; set; } = string.Empty;

    public EndlessHighScoreService(HttpClient http)
    {
        _http = http;
    }

    public async Task<IReadOnlyList<LeaderboardEntry>> GetTopEntriesAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<List<LeaderboardEntry>>("api/endless-leaderboard")
                ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task<LeaderboardSubmitResult?> TrySubmitScoreAsync(long score, double wpm, int wavesCleared, Difficulty difficulty)
    {
        if (difficulty != Difficulty.Hard)
        {
            return null;
        }

        try
        {
            int safeScore = (int)Math.Clamp(score, 0, int.MaxValue);
            decimal safeWpm = Math.Round((decimal)Math.Clamp(wpm, 0, 300), 1);
            int safeWaves = Math.Max(0, wavesCleared);

            var response = await _http.PostAsJsonAsync("api/endless-leaderboard", new
            {
                playerName = PlayerName,
                score = safeScore,
                wpm = safeWpm,
                wavesCleared = safeWaves,
                difficulty = difficulty.ToString()
            });

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<LeaderboardSubmitResult>();
        }
        catch
        {
            return null;
        }
    }

    public async Task<LeaderboardSubmitResult?> UpdateEntryNameAsync(DateTimeOffset createdAt, int score, string playerName)
    {
        PlayerName = playerName;

        try
        {
            var response = await _http.PutAsJsonAsync("api/endless-leaderboard/name", new
            {
                createdAt,
                score,
                playerName
            });

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<LeaderboardSubmitResult>();
        }
        catch
        {
            return null;
        }
    }
}
