using VectorType.Server.Services;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddSingleton<EndlessHighScoreRepository>();

var app = builder.Build();

var repo = app.Services.GetRequiredService<EndlessHighScoreRepository>();
await repo.EnsureInitializedAsync();

app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.MapGet("/api/endless-leaderboard", async (EndlessHighScoreRepository repository, CancellationToken ct) =>
{
    var entries = await repository.GetTopEntriesAsync(ct);
    return Results.Ok(entries);
});

app.MapPost("/api/endless-leaderboard", async (SubmitLeaderboardRequest request, EndlessHighScoreRepository repository, CancellationToken ct) =>
{
    if (!string.Equals(request.Difficulty, "Hard", StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new { error = "Only Hard difficulty qualifies for the endless leaderboard." });
    }

    if (request.Score < 0 || request.WavesCleared < 0)
    {
        return Results.BadRequest(new { error = "Score and waves cleared must be non-negative." });
    }

    var result = await repository.TrySubmitScoreAsync(request.PlayerName, request.Score, request.Wpm, request.WavesCleared, ct);
    return Results.Ok(result);
});

app.MapPut("/api/endless-leaderboard/name", async (UpdateLeaderboardNameRequest request, EndlessHighScoreRepository repository, CancellationToken ct) =>
{
    if (request.Score < 0)
    {
        return Results.BadRequest(new { error = "Score must be non-negative." });
    }

    var result = await repository.UpdatePlayerNameAsync(request.CreatedAt, request.Score, request.PlayerName, ct);
    return Results.Ok(result);
});

app.MapFallbackToFile("index.html");

app.Run();

public record SubmitLeaderboardRequest(string? PlayerName, int Score, decimal Wpm, int WavesCleared = 0, string? Difficulty = null);
public record UpdateLeaderboardNameRequest(DateTimeOffset CreatedAt, int Score, string? PlayerName);
