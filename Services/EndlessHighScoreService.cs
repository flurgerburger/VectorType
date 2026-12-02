using System.Net.Http.Json;
using VectorType.Models;

namespace VectorType.Services;

public class EndlessHighScoreService
{
    private readonly HttpClient _http;

    public EndlessHighScoreService(HttpClient http)
    {
        _http = http;
    }

    public async Task<EndlessHighScore?> GetEndlessHighScoreAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<EndlessHighScore>("api/endless-highscore");
        }
        catch
        {
            return null;
        }
    }

    public async Task<EndlessHighScoreUpdateResult?> TryUpdateEndlessHighScoreAsync(long score, double wpm)
    {
        try
        {
            int safeScore = (int)Math.Clamp(score, 0, int.MaxValue);
            decimal safeWpm = Math.Round((decimal)Math.Clamp(wpm, 0, 300), 1);

            var response = await _http.PostAsJsonAsync("api/endless-highscore", new
            {
                score = safeScore,
                wpm = safeWpm
            });

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<EndlessHighScoreUpdateResult>();
        }
        catch
        {
            return null;
        }
    }
}
