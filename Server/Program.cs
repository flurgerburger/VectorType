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

app.MapGet("/api/endless-highscore", async (EndlessHighScoreRepository repository, CancellationToken ct) =>
{
    var record = await repository.GetEndlessHighScoreAsync(ct);
    return Results.Ok(record);
});

app.MapPost("/api/endless-highscore", async (SubmitHighScoreRequest request, EndlessHighScoreRepository repository, CancellationToken ct) =>
{
    if (request.Score < 0)
    {
        return Results.BadRequest(new { error = "Score must be non-negative." });
    }

    var result = await repository.TryUpdateEndlessHighScoreAsync(request.Score, request.Wpm, ct);
    return Results.Ok(result);
});

app.MapFallbackToFile("index.html");

app.Run();

public record SubmitHighScoreRequest(int Score, decimal Wpm);
